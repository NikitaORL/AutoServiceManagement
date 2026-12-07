using System.ComponentModel.DataAnnotations;

namespace AutoService.MVC.Models
{
    public class AppointmentFormViewModel
    {
        [Required, StringLength(60)]
        public string Brand { get; set; } = "";

        [Required, StringLength(60)]
        public string Model { get; set; } = "";

        [Range(1990, 2100)]
        public int Year { get; set; } = DateTime.Now.Year;

        [Required, StringLength(20)]
        public string LicensePlate { get; set; } = "";

        [Required]
        public string Service { get; set; } = "Hooldus";

        [Required]
        public DateTime RequestedAt { get; set; } = DateTime.Now.AddDays(1);

        [StringLength(1000)]
        public string Notes { get; set; } = "";
    }

    public class AppointmentViewModel
    {
        public int Id { get; set; }
        public string Brand { get; set; } = "";
        public string Model { get; set; } = "";
        public string LicensePlate { get; set; } = "";
        public string CustomerEmail { get; set; } = "";
        public string MechanicEmail { get; set; } = "";
        public string MechanicName { get; set; } = "";
        public string Service { get; set; } = "";
        public DateTime RequestedAt { get; set; }
        public int DurationMinutes { get; set; } = 0;
        public string Notes { get; set; } = "";
        public string Status { get; set; } = "";
        public int? AssignedMechanicUserId { get; set; }
    }

    public class MechanicOption
    {
        public int Id { get; set; }
        public string Email { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public class AvailableSlotsViewModel
    {
        public string Date { get; set; } = "";
        public string Service { get; set; } = "";
        public string MechanicName { get; set; } = "";
        public string Message { get; set; } = "";
        public List<AvailableSlot> AvailableSlots { get; set; } = new();
        public List<CalendarSlotViewModel> Slots { get; set; } = new();
        public List<BusyRangeViewModel> BusyRanges { get; set; } = new();
    }

    public class AvailableSlot
    {
        public string Value { get; set; } = "";
        public string Label { get; set; } = "";
    }

    public class CalendarSlotViewModel
    {
        public string Value { get; set; } = "";
        public string Label { get; set; } = "";
        public string State { get; set; } = "";
    }

    public class BusyRangeViewModel
    {
        public string Start { get; set; } = "";
        public string End { get; set; } = "";
    }

    public class AppointmentListViewModel
    {
        public List<AppointmentViewModel> Items { get; set; } = new();
        public List<MechanicOption> Mechanics { get; set; } = new();
        public string Role { get; set; } = "";
        public bool CanClearTestBookings { get; set; }
    }
}
