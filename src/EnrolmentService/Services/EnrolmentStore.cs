using EnrolmentService.Models;

namespace EnrolmentService.Services;

public sealed class EnrolmentStore
{
    private readonly object _sync = new();
    private readonly Dictionary<string, Enrolment> _enrolments = new(StringComparer.OrdinalIgnoreCase);

    public bool HasActiveEnrolmentForTeamAndCourse(string teamId, string courseId)
    {
        lock (_sync)
        {
            return _enrolments.Values.Any(e =>
                e.Status == EnrolmentStatus.Active &&
                string.Equals(e.TeamId, teamId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(e.CourseId, courseId, StringComparison.OrdinalIgnoreCase));
        }
    }

    public Enrolment? GetById(string id)
    {
        lock (_sync)
        {
            return _enrolments.TryGetValue(id, out var e) ? Clone(e) : null;
        }
    }

    public bool TryAdd(Enrolment enrolment)
    {
        lock (_sync)
        {
            var duplicateActive = _enrolments.Values.Any(e =>
                e.Status == EnrolmentStatus.Active &&
                string.Equals(e.TeamId, enrolment.TeamId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(e.CourseId, enrolment.CourseId, StringComparison.OrdinalIgnoreCase));

            if (duplicateActive)
                return false;

            _enrolments[enrolment.Id] = Clone(enrolment);
            return true;
        }
    }

    public bool TryUpdateSeats(string id, int newSeats, out Enrolment? updated)
    {
        lock (_sync)
        {
            updated = null;
            if (!_enrolments.TryGetValue(id, out var existing) || existing.Status != EnrolmentStatus.Active)
                return false;

            existing.Seats = newSeats;
            existing.UpdatedAtUtc = DateTime.UtcNow;
            updated = Clone(existing);
            return true;
        }
    }

    public bool TryCancel(string id, out Enrolment? cancelled)
    {
        lock (_sync)
        {
            cancelled = null;
            if (!_enrolments.TryGetValue(id, out var existing))
                return false;

            if (existing.Status == EnrolmentStatus.Cancelled)
                return false;

            existing.Status = EnrolmentStatus.Cancelled;
            existing.UpdatedAtUtc = DateTime.UtcNow;
            cancelled = Clone(existing);
            return true;
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            _enrolments.Clear();
        }
    }

    private static Enrolment Clone(Enrolment e) => new()
    {
        Id = e.Id,
        ReservationId = e.ReservationId,
        TeamId = e.TeamId,
        CourseId = e.CourseId,
        ResourceId = e.ResourceId,
        Seats = e.Seats,
        Status = e.Status,
        CreatedAtUtc = e.CreatedAtUtc,
        UpdatedAtUtc = e.UpdatedAtUtc
    };
}
