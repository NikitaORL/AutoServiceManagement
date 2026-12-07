using AutoService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoService.Services
{
    // One workshop service bay: a pending/confirmed booking reserves the whole interval.
    // Time values are interpreted in the Tallinn workshop's local time zone.
    public class BookingSchedule
    {
        public const int DefaultDurationMinutes = 60;
        public const int OpenHour = 9;
        public const int CloseHour = 18;

        private readonly AppDbContext _db;

        public BookingSchedule(AppDbContext db) => _db = db;

        public static DateTime TallinnNow() =>
            TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Tallinn"));

        public static bool IsDurationValid(int minutes) =>
            minutes >= 30 && minutes <= 480 && minutes % 30 == 0;

        public static bool IntervalsOverlap(
            DateTime firstStart, int firstMinutes,
            DateTime secondStart, int secondMinutes) =>
            firstStart < secondStart.AddMinutes(secondMinutes) &&
            secondStart < firstStart.AddMinutes(firstMinutes);

        public static bool IsWithinWorkshopHours(DateTime start, int minutes)
        {
            if (!IsDurationValid(minutes) ||
                start.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                return false;

            var open = start.Date.AddHours(OpenHour);
            var close = start.Date.AddHours(CloseHour);
            return start >= open && start.AddMinutes(minutes) <= close;
        }

        public static bool IsValidBookingStart(DateTime start, int minutes) =>
            start.Minute % 30 == 0 && start.Second == 0 &&
            IsWithinWorkshopHours(start, minutes);

        public async Task<bool> IsOccupiedAsync(
            DateTime start, int minutes, int? exceptAppointmentId = null)
        {
            var end = start.AddMinutes(minutes);
            return await _db.Appointments.AsNoTracking().AnyAsync(a =>
                a.Id != exceptAppointmentId &&
                (a.Status == "Pending" || a.Status == "Confirmed") &&
                a.RequestedAt < end &&
                a.RequestedAt.AddMinutes(a.DurationMinutes) > start);
        }

        public async Task<List<DateTime>> AvailableStartsAsync(DateTime date, int minutes)
        {
            var starts = new List<DateTime>();
            if (!IsDurationValid(minutes)) return starts;

            date = date.Date;
            var now = TallinnNow();
            if (date < now.Date || date > now.Date.AddYears(1) ||
                date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                return starts;

            // One database query for the entire day, including possible older long appointments.
            var busy = await _db.Appointments.AsNoTracking()
                .Where(a => (a.Status == "Pending" || a.Status == "Confirmed") &&
                            a.RequestedAt < date.AddDays(1) &&
                            a.RequestedAt >= date.AddDays(-1))
                .Select(a => new { a.RequestedAt, a.DurationMinutes })
                .ToListAsync();

            for (var start = date.AddHours(OpenHour);
                 start.AddMinutes(minutes) <= date.AddHours(CloseHour);
                 start = start.AddMinutes(30))
            {
                if (start < now.AddMinutes(30)) continue;
                if (!busy.Any(a => IntervalsOverlap(start, minutes, a.RequestedAt, a.DurationMinutes)))
                    starts.Add(start);
            }

            return starts;
        }

        // Must be called inside a database transaction for consistent scheduling.
        public Task LockCalendarAsync() =>
            _db.Database.ExecuteSqlRawAsync(
                "DECLARE @lockResult int; " +
                "EXEC @lockResult = sp_getapplock " +
                "@Resource = 'ORLrepairBookingCalendar', @LockMode = 'Exclusive', " +
                "@LockOwner = 'Transaction', @LockTimeout = 5000; " +
                "IF @lockResult < 0 THROW 51001, 'Calendar is busy', 1;");
    }
}
