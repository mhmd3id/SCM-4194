using EnrolmentService.Models;
using EnrolmentService.Services;
using Microsoft.Extensions.Configuration;
using SeatCapacityService.Storage;
using Xunit;

namespace UnitTests;

public sealed class CapacityAndBusinessRulesTests
{
    private static InMemoryCapacityStore CreateStore()
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Resources:4194-R1"] = "4214",
            ["Resources:4194-R2"] = "4219",
            ["Resources:4194-R3"] = "4224"
        }).Build();
        return new InMemoryCapacityStore(cfg);
    }

    [Fact]
    public void InitialCapacities_MatchAssignment4194()
    {
        var store = CreateStore();
        Assert.Equal(4214, store.GetAvailability("4194-R1").Snapshot!.AvailableCapacity);
        Assert.Equal(4219, store.GetAvailability("4194-R2").Snapshot!.AvailableCapacity);
        Assert.Equal(4224, store.GetAvailability("4194-R3").Snapshot!.AvailableCapacity);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    [InlineData(0, false)]
    [InlineData(-2, false)]
    public void ReserveSeats_EnforcesBoundary_1To5(int seats, bool expectedSuccess)
    {
        var store = CreateStore();
        var res = store.ReserveSeats("RES-1", "4194-R1", seats);
        Assert.Equal(expectedSuccess, res.Success);
        if (!expectedSuccess)
        {
            Assert.Equal(4214, store.GetAvailability("4194-R1").Snapshot!.AvailableCapacity);
        }
    }

    [Fact]
    public void ReleaseSeats_PreventsDuplicateRelease_AndKeepsStateConsistent()
    {
        var store = CreateStore();
        store.ReserveSeats("RES-10", "4194-R1", 4);
        Assert.Equal(4210, store.GetAvailability("4194-R1").Snapshot!.AvailableCapacity);

        var firstRelease = store.ReleaseSeats("RES-10", "4194-R1");
        Assert.True(firstRelease.Success);
        Assert.False(firstRelease.AlreadyReleased);
        Assert.Equal(4214, store.GetAvailability("4194-R1").Snapshot!.AvailableCapacity);

        var secondRelease = store.ReleaseSeats("RES-10", "4194-R1");
        Assert.False(secondRelease.Success);
        Assert.True(secondRelease.AlreadyReleased);
        Assert.Equal(4214, store.GetAvailability("4194-R1").Snapshot!.AvailableCapacity);
    }

    [Fact]
    public void EnrolmentStore_EnforcesOneActivePerTeamPerCourse_AllowsDifferentCourse_AndAllowsAfterCancel()
    {
        var store = new EnrolmentStore();
        var e1 = new Enrolment
        {
            Id = "ENR-1", ReservationId = "RES-1", TeamId = "TEAM-A", CourseId = "COURSE-1",
            ResourceId = "4194-R1", Seats = 3, Status = EnrolmentStatus.Active,
            CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
        };
        Assert.True(store.TryAdd(e1));

        var dup = new Enrolment
        {
            Id = "ENR-2", ReservationId = "RES-2", TeamId = "TEAM-A", CourseId = "COURSE-1",
            ResourceId = "4194-R1", Seats = 2, Status = EnrolmentStatus.Active,
            CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
        };
        Assert.False(store.TryAdd(dup));

        var diffCourse = new Enrolment
        {
            Id = "ENR-3", ReservationId = "RES-3", TeamId = "TEAM-A", CourseId = "COURSE-2",
            ResourceId = "4194-R1", Seats = 2, Status = EnrolmentStatus.Active,
            CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
        };
        Assert.True(store.TryAdd(diffCourse));

        Assert.True(store.TryCancel("ENR-1", out _));
        var reEnrol = new Enrolment
        {
            Id = "ENR-4", ReservationId = "RES-4", TeamId = "TEAM-A", CourseId = "COURSE-1",
            ResourceId = "4194-R1", Seats = 4, Status = EnrolmentStatus.Active,
            CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
        };
        Assert.True(store.TryAdd(reEnrol));
    }
}
