using System.ComponentModel.DataAnnotations;
using EnrolmentService.Models;

namespace EnrolmentService.DTOs;

public sealed class CreateEnrolmentRequest
{
    [Required]
    public string TeamId { get; set; } = string.Empty;

    [Required]
    public string CourseId { get; set; } = string.Empty;

    [Required]
    public string ResourceId { get; set; } = string.Empty;

    [Range(1, 5)]
    public int Seats { get; set; }
}

public sealed class UpdateEnrolmentRequest
{
    [Range(1, 5)]
    public int Seats { get; set; }

    public string? ResourceId { get; set; }
}

public sealed class EnrolmentResponse
{
    public required string Id { get; init; }
    public required string ReservationId { get; init; }
    public required string TeamId { get; init; }
    public required string CourseId { get; init; }
    public required string ResourceId { get; init; }
    public int Seats { get; init; }
    public required string Status { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; init; }

    public static EnrolmentResponse FromEntity(Enrolment e) => new()
    {
        Id = e.Id,
        ReservationId = e.ReservationId,
        TeamId = e.TeamId,
        CourseId = e.CourseId,
        ResourceId = e.ResourceId,
        Seats = e.Seats,
        Status = e.Status.ToString(),
        CreatedAtUtc = e.CreatedAtUtc,
        UpdatedAtUtc = e.UpdatedAtUtc
    };
}
