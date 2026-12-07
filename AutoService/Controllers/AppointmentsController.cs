using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Data;
using AutoService.Services;
using AutoService.Core.Services;
using Microsoft.Data.SqlClient;
using System.Security.Claims;
using AutoService.Core.Entities;
using AutoService.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoService.Controllers
{
    public class BookAppointmentRequest
    {
        [Required, StringLength(60, MinimumLength = 2)]
        public string Brand { get; set; } = "";

        [Required, StringLength(60, MinimumLength = 2)]
        public string Model { get; set; } = "";

        [Range(1990, 2100)]
        public int Year { get; set; }

        [Required, StringLength(20, MinimumLength = 3)]
        public string LicensePlate { get; set; } = "";

        [Required, StringLength(80)]
        public string Service { get; set; } = "";

        public DateTime RequestedAt { get; set; }

        [StringLength(1000)]
        public string Notes { get; set; } = "";
    }

    public class UpdateDurationRequest
    {
        public int? DurationMinutes { get; set; }
        public string? EndTime { get; set; }
    }

    public class AppointmentStatusRequest
    {
        [Required, RegularExpression("Pending|Confirmed|Completed|Cancelled")]
        public string Status { get; set; } = "";
    }

    public class AppointmentAssignRequest
    {
        [Range(1, int.MaxValue)]
        public int MechanicUserId { get; set; }
    }

    public class ManageAppointmentRequest
    {
        [Range(1, int.MaxValue)]
        public int? MechanicUserId { get; set; }

        [Required, RegularExpression("Pending|Confirmed|Completed|Cancelled")]
        public string Status { get; set; } = "";
    }

    public class ClearTestBookingsRequest
    {
        public string Confirmation { get; set; } = "";
    }

    [ApiController]
    [Authorize]
    [Route("api/appointments")]
    public class AppointmentsController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly BookingSchedule _schedule;

        public AppointmentsController(AppDbContext db)
        {
            _db = db;
            _schedule = new BookingSchedule(db);
        }

        private int UserId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) ? id : 0;

        private int CustomerId() =>
            int.TryParse(User.FindFirstValue("customerId"), out int id) ? id : 0;

        private IQueryable<object> AppointmentList(IQueryable<Appointment> appointments)
        {
            return appointments.OrderByDescending(a => a.RequestedAt).Take(200).Select(a => new
            {
                a.Id,
                a.CarId,
                a.CustomerId,
                a.Service,
                a.RequestedAt,
                a.DurationMinutes,
                a.Notes,
                a.Status,
                a.AssignedMechanicUserId,
                a.CreatedAt,
                Brand = _db.Cars.Where(c => c.Id == a.CarId).Select(c => c.Brand).FirstOrDefault(),
                Model = _db.Cars.Where(c => c.Id == a.CarId).Select(c => c.Model).FirstOrDefault(),
                LicensePlate = _db.Cars.Where(c => c.Id == a.CarId).Select(c => c.LicensePlate).FirstOrDefault(),
                CustomerEmail = _db.Customers.Where(c => c.Id == a.CustomerId).Select(c => c.Email).FirstOrDefault(),
                MechanicEmail = _db.Users.Where(u => u.Id == a.AssignedMechanicUserId).Select(u => u.Email).FirstOrDefault(),
                MechanicName = _db.Users.Where(u => u.Id == a.AssignedMechanicUserId).Select(u => u.DisplayName).FirstOrDefault()
            });
        }

        private async Task<AppUser?> FindMechanicForServiceAsync(string? service)
        {
            var specialty = WorkshopServices.Find(service);
            if (specialty == null) return null;
            var email = specialty.MechanicEmail.ToUpperInvariant();
            return await _db.Users.AsNoTracking().SingleOrDefaultAsync(
                u => u.NormalizedEmail == email && u.Role == "Mechanic");
        }

        [HttpGet("services")]
        [AllowAnonymous]
        public IActionResult Services() =>
            Ok(WorkshopServices.All.Select(s => new
            {
                key = s.Key,
                name = s.Name,
                mechanicName = s.MechanicName
            }));

        [HttpGet("availability")]
        [AllowAnonymous]
        public async Task<IActionResult> Availability([FromQuery] DateTime date, [FromQuery] string service)
        {
            if (date == default || date.Date > BookingSchedule.TallinnNow().Date.AddYears(1))
                return BadRequest(new { message = "Vali sobiv kuupäev." });

            var specialty = WorkshopServices.Find(service);
            if (specialty == null)
                return BadRequest(new { message = "Vali sobiv teenus." });

            var mechanic = await FindMechanicForServiceAsync(service);
            if (mechanic == null)
                return StatusCode(503, new { message = "Selle teenuse mehaanik pole saadaval." });

            var calendar = await _schedule.GetCalendarDayAsync(date.Date, mechanic.Id);
            var free = calendar.Slots.Where(s => s.State == "free").ToList();

            return Ok(new
            {
                date = date.Date.ToString("yyyy-MM-dd"),
                service = specialty.Key,
                mechanicName = specialty.MechanicName,
                open = "09:00",
                close = "18:00",
                slots = calendar.Slots,
                busyRanges = calendar.BusyRanges,
                availableSlots = free.Select(d => new
                {
                    value = d.Value,
                    label = d.Label
                }).ToList(),
                message = free.Count == 0
                    ? "Selleks päevaks vabu aegu ei ole. Vali teine kuupäev."
                    : "Vali üks rohelistest algusaegadest."
            });
        }

        [HttpPost]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> Book(BookAppointmentRequest request)
        {
            int customerId = CustomerId();
            if (customerId <= 0) return Forbid();

            var specialty = WorkshopServices.Find(request.Service);
            if (specialty == null)
                return BadRequest(new { message = "Vali teenus, millel on määratud mehaanik." });

            if (request.RequestedAt < BookingSchedule.TallinnNow().AddMinutes(30) ||
                request.RequestedAt > BookingSchedule.TallinnNow().AddYears(1) ||
                !BookingSchedule.IsValidBookingStart(request.RequestedAt))
                return BadRequest(new { message = "Vali vaba aeg tööpäeval kell 09:00–18:00." });

            var plate = request.LicensePlate.Trim().ToUpperInvariant();
            if (plate.Length < 3)
                return BadRequest(new { message = "Lisa sõiduki registreerimisnumber." });

            try
            {
                await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                await _schedule.LockCalendarAsync();

                // Resolve inside the transaction. Bookings go straight to their specialist.
                var mechanic = await FindMechanicForServiceAsync(request.Service);
                if (mechanic == null)
                    return Conflict(new { message = "Teenuse mehaanik pole praegu saadaval." });

                if (await _schedule.IsOccupiedAsync(request.RequestedAt, 0, mechanic.Id))
                    return Conflict(new { message = "Valitud mehaaniku aeg on hõivatud. Vali teine aeg." });

                var car = await _db.Cars.FirstOrDefaultAsync(c =>
                    c.CustomerId == customerId && c.LicensePlate == plate);
                if (car == null)
                {
                    car = new Car
                    {
                        CustomerId = customerId,
                        Brand = request.Brand.Trim(),
                        Model = request.Model.Trim(),
                        Year = request.Year,
                        LicensePlate = plate
                    };
                    _db.Cars.Add(car);
                    await _db.SaveChangesAsync();
                }

                var appointment = new Appointment
                {
                    CustomerId = customerId,
                    CarId = car.Id,
                    Service = request.Service,
                    RequestedAt = request.RequestedAt,
                    DurationMinutes = 0,
                    AssignedMechanicUserId = mechanic.Id,
                    Notes = request.Notes?.Trim() ?? ""
                };

                _db.Appointments.Add(appointment);
                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { appointment.Id, appointment.Status });
            }
            catch (SqlException ex) when (ex.Number is 1205 or 51001)
            {
                return Conflict(new { message = "Kalender on hõivatud. Proovi mõne hetke pärast uuesti." });
            }
        }

        [HttpGet("mine")]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> Mine()
        {
            int customerId = CustomerId();
            if (customerId <= 0) return Forbid();
            return Ok(await AppointmentList(_db.Appointments.AsNoTracking()
                .Where(a => a.CustomerId == customerId)).ToListAsync());
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> All()
        {
            return Ok(await AppointmentList(_db.Appointments.AsNoTracking()).ToListAsync());
        }

        [HttpGet("assigned")]
        [Authorize(Roles = "Mechanic")]
        public async Task<IActionResult> Assigned()
        {
            return Ok(await AppointmentList(_db.Appointments.AsNoTracking()
                .Where(a => a.AssignedMechanicUserId == UserId())).ToListAsync());
        }

        [HttpGet("mechanics")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Mechanics()
        {
            var mechanics = await _db.Users.AsNoTracking()
                .Where(u => u.Role == "Mechanic")
                .OrderBy(u => u.Email)
                .Select(u => new { u.Id, u.Email, Name = u.DisplayName }).ToListAsync();

            return Ok(mechanics);
        }

        [HttpPut("{id:int}/duration")]
        [Authorize(Roles = "Admin,Mechanic")]
        public async Task<IActionResult> SetDuration(int id, UpdateDurationRequest request)
        {
            if (request.EndTime == null && !request.DurationMinutes.HasValue)
                return BadRequest(new { message = "Vali töö lõppkellaaeg." });

            try
            {
                await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                await _schedule.LockCalendarAsync();

                var appointment = await _db.Appointments.FindAsync(id);
                if (appointment == null) return NotFound();
                if (User.IsInRole("Mechanic") && appointment.AssignedMechanicUserId != UserId())
                    return Forbid();
                if (appointment.Status is "Completed" or "Cancelled")
                    return Conflict(new { message = "Suletud broneeringut ei saa muuta." });

                if (!appointment.AssignedMechanicUserId.HasValue)
                    return BadRequest(new { message = "Määra broneeringule mehaanik enne lõppaja valimist." });

                int durationMinutes;
                if (!string.IsNullOrWhiteSpace(request.EndTime))
                {
                    if (!TimeOnly.TryParseExact(request.EndTime, "HH:mm",
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out var endTime))
                        return BadRequest(new { message = "Lõppkellaaeg peab olema kujul HH:mm." });

                    var end = appointment.RequestedAt.Date.Add(endTime.ToTimeSpan());
                    durationMinutes = (int)(end - appointment.RequestedAt).TotalMinutes;
                }
                else
                {
                    durationMinutes = request.DurationMinutes ?? 0;
                }

                if (!BookingSchedule.IsDurationValid(durationMinutes))
                    return BadRequest(new { message = "Vali vähemalt 15 minutit, kuni 8 tundi, 5 minuti sammuga." });

                if (!BookingSchedule.IsWithinWorkshopHours(
                        appointment.RequestedAt, durationMinutes))
                    return BadRequest(new { message = "Töö lõpp peab olema pärast algust ja hiljemalt 18:00." });

                if (await _schedule.IsOccupiedAsync(
                        appointment.RequestedAt, durationMinutes,
                        appointment.AssignedMechanicUserId.Value, id))
                    return Conflict(new { message = "See ajavahemik on juba hõivatud. Vali varasem lõpp või muuda teist broneeringut." });

                appointment.DurationMinutes = durationMinutes;
                if (User.IsInRole("Mechanic") && appointment.Status == "Pending")
                    appointment.Status = "Confirmed";

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return Ok(new { appointment.Id, appointment.Status, appointment.DurationMinutes });
            }
            catch (SqlException ex) when (ex.Number is 1205 or 51001)
            {
                return Conflict(new { message = "Kalender on hõivatud. Proovi uuesti." });
            }
        }

        [HttpPut("{id:int}/manage")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Manage(int id, ManageAppointmentRequest request)
        {
            try
            {
                await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                await _schedule.LockCalendarAsync();

                var appointment = await _db.Appointments.FindAsync(id);
                if (appointment == null) return NotFound();
                if (appointment.Status is "Cancelled" or "Completed" &&
                    appointment.Status != request.Status)
                    return Conflict(new { message = "Suletud broneeringut ei saa uuesti avada." });

                // New bookings have the owner assigned automatically. Admin can still
                // manage legacy rows, but never silently route a job to the wrong specialist.
                int? mechanicId = request.MechanicUserId ?? appointment.AssignedMechanicUserId;
                if (mechanicId.HasValue)
                {
                    var chosen = await _db.Users.AsNoTracking().FirstOrDefaultAsync(
                        u => u.Id == mechanicId.Value && u.Role == "Mechanic");
                    if (chosen == null)
                        return BadRequest(new { message = "Mehaanikut ei leitud." });

                    var owner = WorkshopServices.Find(appointment.Service);
                    if (owner != null && !string.Equals(
                            owner.MechanicEmail, chosen.Email, StringComparison.OrdinalIgnoreCase))
                        return BadRequest(new { message = "Valitud teenust teeb teine mehaanik." });
                }

                if (request.Status is "Confirmed" or "Completed" && !mechanicId.HasValue)
                    return BadRequest(new { message = "Määra esmalt mehaanik." });

                if (request.Status == "Completed" && appointment.DurationMinutes <= 0)
                    return BadRequest(new { message = "Enne töö lõpetamist tuleb määrata lõppkellaaeg." });

                if (mechanicId.HasValue && request.Status is "Pending" or "Confirmed" &&
                    await _schedule.IsOccupiedAsync(
                        appointment.RequestedAt, appointment.DurationMinutes, mechanicId.Value, id))
                    return Conflict(new { message = "Selle mehaaniku kalender on valitud ajal hõivatud." });

                appointment.AssignedMechanicUserId = mechanicId;
                appointment.Status = request.Status;
                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                var mechanic = mechanicId.HasValue
                    ? await _db.Users.AsNoTracking().Where(u => u.Id == mechanicId.Value)
                        .Select(u => new { u.DisplayName, u.Email }).FirstOrDefaultAsync()
                    : null;
                return Ok(new
                {
                    appointment.Id,
                    appointment.Status,
                    appointment.AssignedMechanicUserId,
                    MechanicName = mechanic?.DisplayName,
                    MechanicEmail = mechanic?.Email
                });
            }
            catch (SqlException ex) when (ex.Number is 1205 or 51001)
            {
                return Conflict(new { message = "Kalender on hõivatud. Proovi uuesti." });
            }
        }

        [HttpPut("{id:int}/assign")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Assign(int id, AppointmentAssignRequest request)
        {
            var currentStatus = await _db.Appointments.AsNoTracking()
                .Where(a => a.Id == id).Select(a => a.Status).FirstOrDefaultAsync();
            if (currentStatus == null) return NotFound();

            return await Manage(id, new ManageAppointmentRequest
            {
                MechanicUserId = request.MechanicUserId,
                Status = currentStatus
            });
        }

        [HttpPatch("{id:int}/status")]
        [Authorize(Roles = "Admin,Mechanic")]
        public async Task<IActionResult> Status(int id, AppointmentStatusRequest request)
        {
            var appointment = await _db.Appointments.FindAsync(id);
            if (appointment == null) return NotFound();

            if (User.IsInRole("Mechanic") && appointment.AssignedMechanicUserId != UserId())
                return Forbid();

            if (appointment.Status == "Cancelled" || appointment.Status == "Completed")
                return Conflict(new { message = "This booking is already closed" });

            if (User.IsInRole("Mechanic") && request.Status != "Completed")
                return Forbid();

            if (request.Status == "Completed" && appointment.DurationMinutes <= 0)
                return BadRequest(new { message = "Enne töö lõpetamist tuleb määrata lõppkellaaeg." });

            appointment.Status = request.Status;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        [HttpPost("clear-test-bookings")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ClearTestBookings(
            [FromBody] ClearTestBookingsRequest request,
            [FromServices] IWebHostEnvironment environment)
        {
            // Intentionally unavailable on production systems.
            if (!environment.IsDevelopment())
                return NotFound();

            if (request.Confirmation != "DELETE ALL TEST APPOINTMENTS")
                return BadRequest(new { message = "Kinnitustekst ei sobi." });

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            await _schedule.LockCalendarAsync();

            // Delete ONLY appointment records, not customers, cars, repairs or staff.
            int removed = await _db.Appointments.ExecuteDeleteAsync();
            await tx.CommitAsync();

            return Ok(new { removed, message = $"Kustutatud {removed} testbroneeringut." });
        }

        [HttpPost("{id:int}/cancel")]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> Cancel(int id)
        {
            var appointment = await _db.Appointments.FirstOrDefaultAsync(
                a => a.Id == id && a.CustomerId == CustomerId());

            if (appointment == null) return NotFound();
            if (appointment.Status != "Pending")
                return Conflict(new { message = "Only pending requests can be cancelled" });

            appointment.Status = "Cancelled";
            await _db.SaveChangesAsync();
            return NoContent();
        }
    }
}
