namespace AutoService.Core.Entities
{
    public class Appointment
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public int CarId { get; set; }
        public string Service { get; set; } = "";
        public DateTime RequestedAt { get; set; }
        public int DurationMinutes { get; set; } = 0; // 0 until mechanic determines end
        public string Notes { get; set; } = "";
        public string Status { get; set; } = "Pending";
        public int? AssignedMechanicUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
