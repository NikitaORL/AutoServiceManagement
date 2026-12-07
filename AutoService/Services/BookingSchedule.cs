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
            minutes >= 15 && minutes <= 480 && minutes % 5 == 0;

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

        public async Task<CalendarDay> GetCalendarDayAsync(DateTime date, int minutes)
        {
            var day = new CalendarDay();
            if (!IsDurationValid(minutes)) return day;

            date = date.Date;
            var now = TallinnNow();
            if (date < now.Date || date > now.Date.AddYears(1) ||
                date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                return day;

            // One database query for the entire day, including possible older long appointments.
            var busy = await _db.Appointments.AsNoTracking()
                .Where(a => (a.Status == "Pending" || a.Status == "Confirmed") &&
                            a.RequestedAt < date.AddDays(1) &&
                            a.RequestedAt >= date.AddDays(-1))
                .Select(a => new { a.RequestedAt, a.DurationMinutes })
                .ToListAsync();

            foreach (var b in busy.OrderBy(b => b.RequestedAt))
            {
                day.BusyRanges.Add(new BusyRange
                {
                    Start = b.RequestedAt.ToString("HH:mm"),
                    End = b.RequestedAt.AddMinutes(b.DurationMinutes).ToString("HH:mm"),
                    StartValue = b.RequestedAt.ToString("yyyy-MM-ddTHH:mm"),
                    EndValue = b.RequestedAt.AddMinutes(b.DurationMinutes).ToString("yyyy-MM-ddTHH:mm")
                });
            }

            for (var start = date.AddHours(OpenHour);
                 start.AddMinutes(minutes) <= date.AddHours(CloseHour);
                 start = start.AddMinutes(30))
            {
                bool past = start < now.AddMinutes(30);
                bool occupied = busy.Any(a =>
                    IntervalsOverlap(start, minutes, a.RequestedAt, a.DurationMinutes));

                day.Slots.Add(new CalendarSlot
                {
                    Value = start.ToString("yyyy-MM-ddTHH:mm"),
                    Label = start.ToString("HH:mm"),
                    State = past ? "past" : occupied ? "busy" : "free"
                });
            }

            return day;
        }

        public async Task<List<DateTime>> AvailableStartsAsync(DateTime date, int minutes)
        {
            var day = await GetCalendarDayAsync(date, minutes);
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
