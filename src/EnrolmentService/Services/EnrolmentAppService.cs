using EnrolmentService.DTOs;
using EnrolmentService.Models;
using EnrolmentService.WebSockets;
using Grpc.Core;
using SeatCapacityService.Grpc;

namespace EnrolmentService.Services;

public sealed class EnrolmentAppService
{
    private static readonly HashSet<string> ValidResources = new(StringComparer.OrdinalIgnoreCase)
    {
        "4194-R1", "4194-R2", "4194-R3"
    };

    private readonly EnrolmentStore _store;
    private readonly SeatCapacityGrpc.SeatCapacityGrpcClient _grpcClient;
    private readonly CapacityNotificationHub _hub;
    private readonly ILogger<EnrolmentAppService> _logger;

    public EnrolmentAppService(
        EnrolmentStore store,
        SeatCapacityGrpc.SeatCapacityGrpcClient grpcClient,
        CapacityNotificationHub hub,
        ILogger<EnrolmentAppService> logger)
    {
        _store = store;
        _grpcClient = grpcClient;
        _hub = hub;
        _logger = logger;
    }

    public async Task<(int StatusCode, object Body)> CreateAsync(CreateEnrolmentRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.TeamId) || string.IsNullOrWhiteSpace(req.CourseId) || string.IsNullOrWhiteSpace(req.ResourceId))
            return (400, new { error = "TeamId, CourseId, and ResourceId are required." });

        if (req.Seats < 1 || req.Seats > 5)
            return (400, new { error = "Seats must be between 1 and 5." });

        var normalizedResourceId = req.ResourceId.Trim().ToUpperInvariant();
        if (!ValidResources.Contains(normalizedResourceId))
            return (400, new { error = $"Invalid resource ID '{req.ResourceId}'." });

        if (_store.HasActiveEnrolmentForTeamAndCourse(req.TeamId.Trim(), req.CourseId.Trim()))
            return (409, new { error = "Team already has an active enrolment for this course." });

        var enrolmentId = $"ENR-{Guid.NewGuid():N}"[..12];
        var reservationId = $"RES-{Guid.NewGuid():N}"[..12];

        ReservationResultResponse reserveResp;
        try
        {
            reserveResp = await _grpcClient.ReserveSeatsAsync(new ReserveSeatsRequest
            {
                ReservationId = reservationId,
                TransactionId = enrolmentId,
                ResourceId = normalizedResourceId,
                Seats = req.Seats
            }, deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: ct);
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "gRPC ReserveSeats failed for enrolment {EnrolmentId}", enrolmentId);
            return (503, new { error = "Seat capacity service unavailable or timed out.", detail = ex.Status.Detail });
        }

        if (!reserveResp.Success)
        {
            var code = reserveResp.ErrorCode == "INSUFFICIENT_CAPACITY" ? 409 : 400;
            return (code, new { error = reserveResp.ErrorMessage, code = reserveResp.ErrorCode });
        }

        var enrolment = new Enrolment
        {
            Id = enrolmentId,
            ReservationId = reservationId,
            TeamId = req.TeamId.Trim(),
            CourseId = req.CourseId.Trim(),
            ResourceId = normalizedResourceId,
            Seats = req.Seats,
            Status = EnrolmentStatus.Active,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        if (!_store.TryAdd(enrolment))
        {
            try
            {
                await _grpcClient.ReleaseSeatsAsync(new ReleaseSeatsRequest
                {
                    ReservationId = reservationId,
                    TransactionId = enrolmentId,
                    ResourceId = normalizedResourceId
                }, deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: ct);
            }
            catch (Exception compEx)
            {
                _logger.LogCritical(compEx, "Compensating release failed for reservation {ReservationId}", reservationId);
            }

            return (409, new { error = "Conflict while persisting enrolment; reservation rolled back." });
        }

        await _hub.PublishAsync(new CapacityEventNotification(
            enrolment.Id, enrolment.ResourceId, "Created", reserveResp.AvailableCapacity, DateTime.UtcNow), ct);

        return (201, EnrolmentResponse.FromEntity(enrolment));
    }

    public (int StatusCode, object Body) GetById(string id)
    {
        var item = _store.GetById(id);
        if (item is null)
            return (404, new { error = $"Enrolment '{id}' not found." });

        return (200, EnrolmentResponse.FromEntity(item));
    }

    public async Task<(int StatusCode, object Body)> UpdateAsync(string id, UpdateEnrolmentRequest req, CancellationToken ct = default)
    {
        if (req.Seats < 1 || req.Seats > 5)
            return (400, new { error = "Seats must be between 1 and 5." });

        var existing = _store.GetById(id);
        if (existing is null)
            return (404, new { error = $"Enrolment '{id}' not found." });

        if (existing.Status != EnrolmentStatus.Active)
            return (400, new { error = "Cannot update a cancelled enrolment." });

        if (!string.IsNullOrWhiteSpace(req.ResourceId) &&
            !string.Equals(req.ResourceId.Trim(), existing.ResourceId, StringComparison.OrdinalIgnoreCase))
            return (400, new { error = "Changing resourceId on update is not supported." });

        ReservationResultResponse adjResp;
        try
        {
            adjResp = await _grpcClient.AdjustReservationAsync(new AdjustReservationRequest
            {
                ReservationId = existing.ReservationId,
                TransactionId = existing.Id,
                ResourceId = existing.ResourceId,
                NewSeats = req.Seats
            }, deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: ct);
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "gRPC AdjustReservation failed for enrolment {EnrolmentId}", id);
            return (503, new { error = "Seat capacity service unavailable.", detail = ex.Status.Detail });
        }

        if (!adjResp.Success)
        {
            var code = adjResp.ErrorCode == "INSUFFICIENT_CAPACITY" ? 409 : 400;
            return (code, new { error = adjResp.ErrorMessage, code = adjResp.ErrorCode });
        }

        if (!_store.TryUpdateSeats(id, req.Seats, out var updated) || updated is null)
            return (404, new { error = $"Enrolment '{id}' could not be updated." });

        await _hub.PublishAsync(new CapacityEventNotification(
            updated.Id, updated.ResourceId, "Updated", adjResp.AvailableCapacity, DateTime.UtcNow), ct);

        return (200, EnrolmentResponse.FromEntity(updated));
    }

    public async Task<(int StatusCode, object Body)> CancelAsync(string id, CancellationToken ct = default)
    {
        var existing = _store.GetById(id);
        if (existing is null)
            return (404, new { error = $"Enrolment '{id}' not found." });

        if (existing.Status == EnrolmentStatus.Cancelled)
            return (400, new { error = $"Enrolment '{id}' is already cancelled." });

        ReleaseSeatsResponse releaseResp;
        try
        {
            releaseResp = await _grpcClient.ReleaseSeatsAsync(new ReleaseSeatsRequest
            {
                ReservationId = existing.ReservationId,
                TransactionId = existing.Id,
                ResourceId = existing.ResourceId
            }, deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: ct);
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "gRPC ReleaseSeats failed for enrolment {EnrolmentId}", id);
            return (503, new { error = "Seat capacity service unavailable.", detail = ex.Status.Detail });
        }

        if (!releaseResp.Success && !releaseResp.AlreadyReleased)
            return (400, new { error = releaseResp.ErrorMessage, code = releaseResp.ErrorCode });

        if (!_store.TryCancel(id, out var cancelled) || cancelled is null)
            return (404, new { error = $"Enrolment '{id}' not found." });

        await _hub.PublishAsync(new CapacityEventNotification(
            cancelled.Id, cancelled.ResourceId, "Cancelled", releaseResp.AvailableCapacity, DateTime.UtcNow), ct);

        return (200, EnrolmentResponse.FromEntity(cancelled));
    }

    public async Task<(int StatusCode, object Body)> ResetAsync(CancellationToken ct = default)
    {
        try
        {
            var resp = await _grpcClient.ResetStateAsync(new ResetStateRequest(), deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: ct);
            _store.Reset();
            return (200, new { message = "State reset to initial configuration.", resources = resp.Resources });
        }
        catch (RpcException ex)
        {
            return (503, new { error = "Failed to reset capacity state via gRPC.", detail = ex.Status.Detail });
        }
    }
}
