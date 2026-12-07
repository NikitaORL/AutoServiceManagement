using AutoService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoService.Services
{
    public class CalendarDay
    {
        public List<CalendarSlot> Slots { get; set; } = new();
        public List<BusyRange> BusyRanges { get; set; } = new();
    }

    public class CalendarSlot
    {
        public string Value { get; set; } = "";
        public string Label { get; set; } = "";
        public string State { get; set; } = "";
    }

    public class BusyRange
    {
        public string Start { get; set; } = "";
        public string End { get; set; } = "";
        public string StartValue { get; set; } = "";
        public string EndValue { get; set; } = "";
    }

    // Each mechanic has an independent calendar: only jobs assigned to that mechanic conflict.
    // Time values are interpreted in the Tallinn workshop's local time zone.
    public class BookingSchedule
    {
        public const int UnscheduledDurationMinutes = 0;
        public const int OpenHour = 9;
        public const int CloseHour = 18;

        private readonly AppDbContext _db;

        public BookingSchedule(AppDbContext db) => _db = db;

        public static DateTime TallinnNow() =>
            TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Tallinn"));

        public static bool IsDurationValid(int minutes) =>
            minutes >= 15 && minutes <= 480 && minutes % 5 == 0;

        public static bool IntervalsOverlap(
            DateTime firstStart, int firstMinutes,
            DateTime secondStart, int secondMinutes) =>
            firstStart < secondStart.AddMinutes(secondMinutes) &&
            secondStart < firstStart.AddMinutes(firstMinutes);

        // 0 means the end has not been determined: only that exact start is reserved.
        public static bool HasConflict(DateTime start, int minutes,
            DateTime otherStart, int otherMinutes)
        {
            if (start == otherStart) return true;
            if (minutes == 0)
                return otherMinutes > 0 &&
                    start > otherStart && start < otherStart.AddMinutes(otherMinutes);
            if (otherMinutes == 0)
                return otherStart > start && otherStart < start.AddMinutes(minutes);
            return IntervalsOverlap(start, minutes, otherStart, otherMinutes);
        }

        public static bool IsWithinWorkshopHours(DateTime start, int minutes)
        {
            if (!IsDurationValid(minutes) ||
                start.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                return false;

            var open = start.Date.AddHours(OpenHour);
            var close = start.Date.AddHours(CloseHour);
            return start >= open && start.AddMinutes(minutes) <= close;
        }

        public static bool IsValidBookingStart(DateTime start) =>
            start.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) &&
            start.Hour >= OpenHour && start.Hour < CloseHour &&
            start.Minute % 30 == 0 && start.Second == 0;

        public static bool IsMechanicConflict(int? mechanicId, DateTime start, int durationMinutes,
            int? otherMechanicId, DateTime otherStart, int otherMinutes) =>
            mechanicId.HasValue && mechanicId == otherMechanicId &&
            HasConflict(start, durationMinutes, otherStart, otherMinutes);

        public async Task<bool> IsOccupiedAsync(
            DateTime start, int durationMinutes, int mechanicUserId, int? exceptAppointmentId = null)
        {
            var reservations = await _db.Appointments.AsNoTracking()
                .Where(a => a.Id != exceptAppointmentId &&
                    a.AssignedMechanicUserId == mechanicUserId &&
                    (a.Status == "Pending" || a.Status == "Confirmed") &&
                    a.RequestedAt >= start.Date && a.RequestedAt < start.Date.AddDays(1))
                .Select(a => new { a.RequestedAt, a.DurationMinutes })
                .ToListAsync();

            return reservations.Any(a => HasConflict(
                start, durationMinutes, a.RequestedAt, a.DurationMinutes));
        }

        public async Task<CalendarDay> GetCalendarDayAsync(DateTime date, int mechanicUserId)
        {
            var day = new CalendarDay();
            date = date.Date;
            var now = TallinnNow();
            if (date < now.Date || date > now.Date.AddYears(1) ||
                date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                return day;

            var busy = await _db.Appointments.AsNoTracking()
                .Where(a => a.AssignedMechanicUserId == mechanicUserId &&
                    (a.Status == "Pending" || a.Status == "Confirmed") &&
                    a.RequestedAt >= date && a.RequestedAt < date.AddDays(1))
                .Select(a => new { a.RequestedAt, a.DurationMinutes })
                .ToListAsync();

            foreach (var b in busy.OrderBy(b => b.RequestedAt))
            {
                day.BusyRanges.Add(new BusyRange
                {
                    Start = b.RequestedAt.ToString("HH:mm"),
                    End = b.DurationMinutes > 0
                        ? b.RequestedAt.AddMinutes(b.DurationMinutes).ToString("HH:mm") : "",
                    StartValue = b.RequestedAt.ToString("yyyy-MM-ddTHH:mm"),
                    EndValue = b.DurationMinutes > 0
                        ? b.RequestedAt.AddMinutes(b.DurationMinutes).ToString("yyyy-MM-ddTHH:mm") : ""
                });
            }

            for (var start = date.AddHours(OpenHour);
                start < date.AddHours(CloseHour);
                start = start.AddMinutes(30))
            {
                bool past = start < now.AddMinutes(30);
                bool occupied = busy.Any(a => HasConflict(
                    start, UnscheduledDurationMinutes, a.RequestedAt, a.DurationMinutes));
                day.Slots.Add(new CalendarSlot
                {
                    Value = start.ToString("yyyy-MM-ddTHH:mm"),
                    Label = start.ToString("HH:mm"),
                    State = past ? "past" : occupied ? "busy" : "free"
                });
            }
            return day;
        }

        public async Task<List<DateTime>> AvailableStartsAsync(DateTime date, int mechanicUserId)
        {
            var day = await GetCalendarDayAsync(date, mechanicUserId);
            return day.Slots.Where(x => x.State == "free")
                .Select(x => DateTime.ParseExact(x.Value, "yyyy-MM-ddTHH:mm",
                    System.Globalization.CultureInfo.InvariantCulture))
                .ToList();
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
