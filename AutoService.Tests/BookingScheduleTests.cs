using System;
using AutoService.Services;
using AutoService.Core.Services;
using Xunit;

namespace AutoService.Tests
{
    public class BookingScheduleTests
    {
        [Fact]
        public void AdjacentIntervalsDoNotOverlap()
        {
            var start = new DateTime(2026, 12, 8, 10, 0, 0);
            Assert.False(BookingSchedule.IntervalsOverlap(start, 60, start.AddHours(1), 60));
        }

        [Fact]
        public void OverlappingIntervalsAreDetected()
        {
            var start = new DateTime(2026, 12, 8, 10, 0, 0);
            Assert.True(BookingSchedule.IntervalsOverlap(start, 90, start.AddHours(1), 60));
        }

        [Fact]
        public void ExactFiveMinuteDurationsAreSupported()
        {
            var start = new DateTime(2026, 12, 8, 13, 0, 0);
            Assert.True(BookingSchedule.IsDurationValid(140));
            Assert.True(BookingSchedule.IsWithinWorkshopHours(start, 140));
            Assert.True(BookingSchedule.IntervalsOverlap(
                start, 140, new DateTime(2026, 12, 8, 15, 0, 0), 60));
            Assert.False(BookingSchedule.IntervalsOverlap(
                start, 140, new DateTime(2026, 12, 8, 15, 20, 0), 60));
            Assert.False(BookingSchedule.IsDurationValid(141));
        }

        [Fact]
        public void UnknownDurationReservesOnlyTheStart()
        {
            var start = new DateTime(2026, 12, 8, 13, 0, 0);
            Assert.True(BookingSchedule.IsValidBookingStart(start));
            Assert.True(BookingSchedule.IsValidBookingStart(start.AddHours(4)));
            Assert.True(BookingSchedule.HasConflict(start, 0, start, 0));
            Assert.False(BookingSchedule.HasConflict(start.AddMinutes(30), 0, start, 0));
            Assert.False(BookingSchedule.HasConflict(start.AddHours(1), 0, start, 0));
        }

        [Fact]
        public void MechanicsRealEndBlocksOccupiedStarts()
        {
            var start = new DateTime(2026, 12, 8, 13, 0, 0);
            Assert.True(BookingSchedule.HasConflict(start.AddHours(1), 0, start, 140));
            Assert.True(BookingSchedule.HasConflict(start.AddHours(2), 0, start, 140));
            Assert.False(BookingSchedule.HasConflict(start.AddMinutes(140), 0, start, 140));
            Assert.True(BookingSchedule.HasConflict(start, 140, start.AddHours(1), 0));
        }

        [Fact]
        public void SpecialistsHaveIndependentCalendars()
        {
            var start = new DateTime(2026, 12, 8, 13, 0, 0);
            Assert.True(BookingSchedule.IsMechanicConflict(
                10, start, 120, 10, start.AddMinutes(30), 0));
            Assert.False(BookingSchedule.IsMechanicConflict(
                10, start, 120, 11, start.AddMinutes(30), 0));
            Assert.False(BookingSchedule.IsMechanicConflict(
                10, start, 0, 11, start, 0));
        }

        [Theory]
        [InlineData("Diagnostika", "illia@orlrepair.com")]
        [InlineData("Hooldus", "illia@orlrepair.com")]
        [InlineData("Rehvid", "martin@orlrepair.com")]
        [InlineData("Pidurid", "martin@orlrepair.com")]
        [InlineData("Mootor", "nikita@orlrepair.com")]
        public void ServiceIsAutomaticallyRouted(string service, string email)
        {
            Assert.Equal(email, WorkshopServices.Find(service)?.MechanicEmail);
        }

        [Fact]
        public void UnassignedServiceIsNotBookable()
        {
            Assert.Null(WorkshopServices.Find("Muu"));
        }

        [Fact]
        public void WorkshopHoursRejectLateFinishesAndWeekends()
        {
            Assert.True(BookingSchedule.IsWithinWorkshopHours(
                new DateTime(2026, 12, 8, 16, 0, 0), 120));
            Assert.False(BookingSchedule.IsWithinWorkshopHours(
                new DateTime(2026, 12, 8, 17, 0, 0), 120));
            Assert.False(BookingSchedule.IsWithinWorkshopHours(
                new DateTime(2026, 12, 12, 10, 0, 0), 60));
            // Legacy bookings made before the 30-minute grid must remain editable.
            Assert.True(BookingSchedule.IsWithinWorkshopHours(
                new DateTime(2026, 12, 31, 16, 48, 0), 60));
            Assert.False(BookingSchedule.IsValidBookingStart(
                new DateTime(2026, 12, 31, 16, 48, 0)));
        }
    }
}
