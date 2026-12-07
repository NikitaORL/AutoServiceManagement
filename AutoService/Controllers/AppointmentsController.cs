using System.ComponentModel.DataAnnotations;
using System.Data;
using AutoService.Services;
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
        [Range(30, 480)]
        public int DurationMinutes { get; set; }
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

        [HttpGet("availability")]
        [AllowAnonymous]
        public async Task<IActionResult> Availability([FromQuery] DateTime date, [FromQuery] int durationMinutes = 60)
        {
            if (!BookingSchedule.IsDurationValid(durationMinutes) ||
                date == default || date.Date > BookingSchedule.TallinnNow().Date.AddYears(1))
                return BadRequest(new { message = "Vali sobiv kuupäev ja kestus." });

            var free = await _schedule.AvailableStartsAsync(date.Date, durationMinutes);
            return Ok(new
            {
                date = date.Date.ToString("yyyy-MM-dd"),
                durationMinutes,
                open = "09:00",
                close = "18:00",
                availableSlots = free.Select(d => new
                {
                    value = d.ToString("yyyy-MM-ddTHH:mm"),
                    label = d.ToString("HH:mm") + "–" + d.AddMinutes(durationMinutes).ToString("HH:mm")
                }).ToList(),
                message = free.Count == 0
                    ? "Selleks päevaks vabu aegu ei ole. Vali teine kuupäev."
                    : "Vali üks vabadest aegadest."
            });
        }

        [HttpPost]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> Book(BookAppointmentRequest request)
        {
            int customerId = CustomerId();
            if (customerId <= 0) return Forbid();

            string[] services = { "Hooldus", "Diagnostika", "Pidurid", "Rehvid", "Mootor", "Muu" };
            if (!services.Contains(request.Service))
                return BadRequest(new { message = "Vali sobiv teenus." });

            if (request.RequestedAt < BookingSchedule.TallinnNow().AddMinutes(30) ||
                request.RequestedAt > BookingSchedule.TallinnNow().AddYears(1) ||
                !BookingSchedule.IsWithinWorkshopHours(request.RequestedAt, 60))
                return BadRequest(new { message = "Vali vaba aeg tööpäeval kell 09:00–18:00." });

            var plate = request.LicensePlate.Trim().ToUpperInvariant();
            if (plate.Length < 3)
                return BadRequest(new { message = "Lisa sõiduki registreerimisnumber." });

            try
            {
                await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                await _schedule.LockCalendarAsync();

                if (await _schedule.IsOccupiedAsync(request.RequestedAt, 60))
                    return Conflict(new { message = "See aeg on juba broneeritud. Vali teine vaba aeg." });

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
                    DurationMinutes = 60,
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
            if (!BookingSchedule.IsDurationValid(request.DurationMinutes))
                return BadRequest(new { message = "Kestus peab olema 30 minuti sammuga (30–480 min)." });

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

                if (!BookingSchedule.IsWithinWorkshopHours(
                        appointment.RequestedAt, request.DurationMinutes))
                    return BadRequest(new { message = "Töö peab lõppema enne 18:00." });

                if (await _schedule.IsOccupiedAsync(
                        appointment.RequestedAt, request.DurationMinutes, id))
                    return Conflict(new { message = "Aja pikendamine kattub teise broneeringuga." });

                appointment.DurationMinutes = request.DurationMinutes;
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
            var appointment = await _db.Appointments.FindAsync(id);
            if (appointment == null) return NotFound();

            if ((appointment.Status == "Cancelled" || appointment.Status == "Completed")
                && request.Status != appointment.Status)
                return Conflict(new { message = "Broneering on juba suletud." });

            // Preserve an existing assignment when only its status is updated.
            int? mechanicId = request.MechanicUserId ?? appointment.AssignedMechanicUserId;

            if (mechanicId.HasValue && !await _db.Users.AnyAsync(
                    u => u.Id == mechanicId.Value && u.Role == "Mechanic"))
                return BadRequest(new { message = "Mehaanikut ei leitud." });

            if ((request.Status == "Confirmed" || request.Status == "Completed") && !mechanicId.HasValue)
                return BadRequest(new { message = "Vali enne kinnitamist mehaanik." });

            appointment.AssignedMechanicUserId = mechanicId;
            appointment.Status = request.Status;
            await _db.SaveChangesAsync();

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

        [HttpPut("{id:int}/assign")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Assign(int id, AppointmentAssignRequest request)
        {
            var appointment = await _db.Appointments.FindAsync(id);
            if (appointment == null) return NotFound();

            if (!await _db.Users.AnyAsync(u => u.Id == request.MechanicUserId && u.Role == "Mechanic"))
                return BadRequest(new { message = "Mechanic not found" });

            appointment.AssignedMechanicUserId = request.MechanicUserId;
            await _db.SaveChangesAsync();
            return NoContent();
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

            appointment.Status = request.Status;
            await _db.SaveChangesAsync();
            return NoContent();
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
