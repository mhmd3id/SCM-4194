namespace EnrolmentService.Models;

public enum EnrolmentStatus
{
    Active,
    Cancelled
}

public sealed class Enrolment
{
    public required string Id { get; init; }
    public required string ReservationId { get; init; }
    public required string TeamId { get; init; }
    public required string CourseId { get; init; }
    public required string ResourceId { get; init; }
    public int Seats { get; set; }
    public EnrolmentStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; set; }
}
