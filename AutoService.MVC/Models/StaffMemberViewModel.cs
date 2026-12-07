namespace AutoService.MVC.Models
{
    public class StaffMemberViewModel
    {
        public int Id { get; set; }
        public string DisplayName { get; set; } = "";
        public string Email { get; set; } = "";
        public decimal? HourlyGrossRate { get; set; }
        public int ActiveBookings { get; set; }
        public List<string> Services { get; set; } = new();

        public string Portrait => Email.ToLowerInvariant() switch
        {
            "illia@orlrepair.com" => "/images/illia.webp",
            "martin@orlrepair.com" => "/images/martin.webp",
            "nikita@orlrepair.com" => "/images/nikita.webp",
            _ => "/images/illia.webp"
        };
    }
}
