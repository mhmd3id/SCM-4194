namespace SeatCapacityService.Models;

public sealed class ResourceCapacityState
{
    public required string ResourceId { get; init; }
    public int InitialCapacity { get; init; }
    public int AvailableCapacity { get; set; }
    public Dictionary<string, int> ActiveReservations { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ReleasedReservations { get; } = new(StringComparer.OrdinalIgnoreCase);
}
