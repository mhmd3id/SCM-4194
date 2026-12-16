using SeatCapacityService.Models;

namespace SeatCapacityService.Storage;

public sealed class InMemoryCapacityStore
{
    private readonly object _sync = new();
    private readonly Dictionary<string, (string ResourceId, int InitialCapacity)> _seedResources;
    private Dictionary<string, ResourceCapacityState> _resources;

    public InMemoryCapacityStore(IConfiguration configuration)
    {
        var r1 = configuration.GetValue<int?>("Resources:4194-R1") ?? 4214;
        var r2 = configuration.GetValue<int?>("Resources:4194-R2") ?? 4219;
        var r3 = configuration.GetValue<int?>("Resources:4194-R3") ?? 4224;

        _seedResources = new Dictionary<string, (string, int)>(StringComparer.OrdinalIgnoreCase)
        {
            ["4194-R1"] = ("4194-R1", r1),
            ["4194-R2"] = ("4194-R2", r2),
            ["4194-R3"] = ("4194-R3", r3)
        };

        _resources = BuildInitialState();
    }

    private Dictionary<string, ResourceCapacityState> BuildInitialState()
    {
        var map = new Dictionary<string, ResourceCapacityState>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, (id, cap)) in _seedResources)
        {
            map[id] = new ResourceCapacityState
            {
                ResourceId = id,
                InitialCapacity = cap,
                AvailableCapacity = cap
            };
        }
        return map;
    }

    public (bool Found, ResourceCapacityState? Snapshot) GetAvailability(string resourceId)
    {
        lock (_sync)
        {
            if (!_resources.TryGetValue(resourceId, out var res))
                return (false, null);

            var copy = new ResourceCapacityState
            {
                ResourceId = res.ResourceId,
                InitialCapacity = res.InitialCapacity,
                AvailableCapacity = res.AvailableCapacity
            };
            return (true, copy);
        }
    }

    public (bool Success, string ErrorCode, string ErrorMessage, int AvailableCapacity) ReserveSeats(
        string reservationId, string resourceId, int seats)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(reservationId))
                return (false, "INVALID_RESERVATION_ID", "Reservation ID is required.", 0);

            if (seats <= 0 || seats > 5)
                return (false, "INVALID_SEAT_COUNT", "Seats must be between 1 and 5.", 0);

            if (!_resources.TryGetValue(resourceId, out var res))
                return (false, "RESOURCE_NOT_FOUND", $"Resource '{resourceId}' does not exist.", 0);

            if (res.ActiveReservations.ContainsKey(reservationId))
                return (false, "DUPLICATE_RESERVATION", $"Reservation '{reservationId}' already exists.", res.AvailableCapacity);

            if (res.AvailableCapacity < seats)
                return (false, "INSUFFICIENT_CAPACITY", $"Insufficient capacity on '{resourceId}'. Available: {res.AvailableCapacity}, Requested: {seats}.", res.AvailableCapacity);

            res.AvailableCapacity -= seats;
            res.ActiveReservations[reservationId] = seats;
            res.ReleasedReservations.Remove(reservationId);

            return (true, string.Empty, string.Empty, res.AvailableCapacity);
        }
    }

    public (bool Success, string ErrorCode, string ErrorMessage, int AvailableCapacity) AdjustReservation(
        string reservationId, string resourceId, int newSeats)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(reservationId))
                return (false, "INVALID_RESERVATION_ID", "Reservation ID is required.", 0);

            if (newSeats <= 0 || newSeats > 5)
                return (false, "INVALID_SEAT_COUNT", "Seats must be between 1 and 5.", 0);

            if (!_resources.TryGetValue(resourceId, out var res))
                return (false, "RESOURCE_NOT_FOUND", $"Resource '{resourceId}' does not exist.", 0);

            if (!res.ActiveReservations.TryGetValue(reservationId, out var currentSeats))
                return (false, "RESERVATION_NOT_FOUND", $"Active reservation '{reservationId}' not found.", res.AvailableCapacity);

            var delta = newSeats - currentSeats;
            if (delta > 0 && res.AvailableCapacity < delta)
                return (false, "INSUFFICIENT_CAPACITY", $"Insufficient capacity to increase reservation by {delta}. Available: {res.AvailableCapacity}.", res.AvailableCapacity);

            res.AvailableCapacity -= delta;
            res.ActiveReservations[reservationId] = newSeats;

            return (true, string.Empty, string.Empty, res.AvailableCapacity);
        }
    }

    public (bool Success, bool AlreadyReleased, string ErrorCode, string ErrorMessage, int AvailableCapacity) ReleaseSeats(
        string reservationId, string resourceId)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(reservationId))
                return (false, false, "INVALID_RESERVATION_ID", "Reservation ID is required.", 0);

            if (!_resources.TryGetValue(resourceId, out var res))
                return (false, false, "RESOURCE_NOT_FOUND", $"Resource '{resourceId}' does not exist.", 0);

            if (!res.ActiveReservations.TryGetValue(reservationId, out var reservedSeats))
            {
                if (res.ReleasedReservations.Contains(reservationId))
                    return (false, true, "DUPLICATE_RELEASE", $"Reservation '{reservationId}' has already been released.", res.AvailableCapacity);

                return (false, false, "RESERVATION_NOT_FOUND", $"Active reservation '{reservationId}' not found.", res.AvailableCapacity);
            }

            res.ActiveReservations.Remove(reservationId);
            res.ReleasedReservations.Add(reservationId);
            res.AvailableCapacity = Math.Min(res.InitialCapacity, res.AvailableCapacity + reservedSeats);

            return (true, false, string.Empty, string.Empty, res.AvailableCapacity);
        }
    }

    public List<ResourceCapacityState> Reset()
    {
        lock (_sync)
        {
            _resources = BuildInitialState();
            return _resources.Values.Select(r => new ResourceCapacityState
            {
                ResourceId = r.ResourceId,
                InitialCapacity = r.InitialCapacity,
                AvailableCapacity = r.AvailableCapacity
            }).ToList();
        }
    }
}
