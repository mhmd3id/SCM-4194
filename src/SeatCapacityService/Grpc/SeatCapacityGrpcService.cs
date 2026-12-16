using Grpc.Core;
using SeatCapacityService.Storage;

namespace SeatCapacityService.Grpc;

public sealed class SeatCapacityGrpcService : SeatCapacityGrpc.SeatCapacityGrpcBase
{
    private readonly InMemoryCapacityStore _store;

    public SeatCapacityGrpcService(InMemoryCapacityStore store)
    {
        _store = store;
    }

    public override Task<GetAvailabilityResponse> GetAvailability(GetAvailabilityRequest request, ServerCallContext context)
    {
        var (found, res) = _store.GetAvailability(request.ResourceId);
        if (!found || res is null)
        {
            return Task.FromResult(new GetAvailabilityResponse
            {
                Found = false,
                ResourceId = request.ResourceId,
                ErrorMessage = $"Resource '{request.ResourceId}' not found."
            });
        }

        return Task.FromResult(new GetAvailabilityResponse
        {
            Found = true,
            ResourceId = res.ResourceId,
            InitialCapacity = res.InitialCapacity,
            AvailableCapacity = res.AvailableCapacity
        });
    }

    public override Task<ReservationResultResponse> ReserveSeats(ReserveSeatsRequest request, ServerCallContext context)
    {
        var result = _store.ReserveSeats(request.ReservationId, request.ResourceId, request.Seats);
        return Task.FromResult(new ReservationResultResponse
        {
            Success = result.Success,
            ErrorCode = result.ErrorCode,
            ErrorMessage = result.ErrorMessage,
            ReservationId = request.ReservationId,
            ResourceId = request.ResourceId,
            AvailableCapacity = result.AvailableCapacity
        });
    }

    public override Task<ReservationResultResponse> AdjustReservation(AdjustReservationRequest request, ServerCallContext context)
    {
        var result = _store.AdjustReservation(request.ReservationId, request.ResourceId, request.NewSeats);
        return Task.FromResult(new ReservationResultResponse
        {
            Success = result.Success,
            ErrorCode = result.ErrorCode,
            ErrorMessage = result.ErrorMessage,
            ReservationId = request.ReservationId,
            ResourceId = request.ResourceId,
            AvailableCapacity = result.AvailableCapacity
        });
    }

    public override Task<ReleaseSeatsResponse> ReleaseSeats(ReleaseSeatsRequest request, ServerCallContext context)
    {
        var result = _store.ReleaseSeats(request.ReservationId, request.ResourceId);
        return Task.FromResult(new ReleaseSeatsResponse
        {
            Success = result.Success,
            AlreadyReleased = result.AlreadyReleased,
            ErrorCode = result.ErrorCode,
            ErrorMessage = result.ErrorMessage,
            ResourceId = request.ResourceId,
            AvailableCapacity = result.AvailableCapacity
        });
    }

    public override Task<ResetStateResponse> ResetState(ResetStateRequest request, ServerCallContext context)
    {
        var list = _store.Reset();
        var response = new ResetStateResponse { Success = true };
        foreach (var item in list)
        {
            response.Resources.Add(new ResourceSnapshot
            {
                ResourceId = item.ResourceId,
                InitialCapacity = item.InitialCapacity,
                AvailableCapacity = item.AvailableCapacity
            });
        }
        return Task.FromResult(response);
    }
}
