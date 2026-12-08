using AutoService.Core.Services;
using AutoService.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoService.Controllers
{
    public class UpdateGrossRateRequest
    {
        public decimal HourlyGrossRate { get; set; }
    }

    [ApiController]
    [Authorize(Roles = "Admin")]
    [Route("api/staff")]
    public class StaffController : ControllerBase
    {
        private readonly AppDbContext _db;

        public StaffController(AppDbContext db) => _db = db;

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var mechanics = await _db.Users.AsNoTracking()
                .Where(u => u.Role == "Mechanic")
                .OrderBy(u => u.DisplayName)
                .Select(u => new
                {
                    u.Id,
                    u.DisplayName,
                    u.Email,
                    u.HourlyGrossRate,
                    ActiveBookings = _db.Appointments.Count(a =>
                        a.AssignedMechanicUserId == u.Id &&
                        (a.Status == "Pending" || a.Status == "Confirmed"))
                })
                .ToListAsync();

            return Ok(mechanics.Select(u => new
            {
                u.Id,
                u.DisplayName,
                u.Email,
                u.HourlyGrossRate,
                u.ActiveBookings,
                Services = WorkshopServices.ForMechanic(u.Email)
            }));
        }

        [HttpPut("{id:int}/gross-rate")]
        public async Task<IActionResult> SetGrossRate(int id, UpdateGrossRateRequest request)
        {
            if (request.HourlyGrossRate < 0.01m || request.HourlyGrossRate > 1000m ||
                decimal.Round(request.HourlyGrossRate, 2) != request.HourlyGrossRate)
                return BadRequest(new
                {
                    message = "Brutotunnitasu peab olema 0,01–1000 € ja kuni kahe komakohaga."
                });

            var mechanic = await _db.Users.SingleOrDefaultAsync(
                u => u.Id == id && u.Role == "Mechanic");
            if (mechanic == null) return NotFound();

            mechanic.HourlyGrossRate = request.HourlyGrossRate;
            await _db.SaveChangesAsync();

            return Ok(new { mechanic.Id, mechanic.HourlyGrossRate });
        }
    }
}
