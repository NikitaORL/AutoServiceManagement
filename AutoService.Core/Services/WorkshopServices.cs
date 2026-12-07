namespace AutoService.Core.Services
{
    // One owner per service, one independent booking calendar per mechanic.
    // These are demo account login identifiers, NOT external mailboxes.
    public record WorkshopSpecialty(string Key, string Name, string MechanicName, string MechanicEmail);

    public static class WorkshopServices
    {
        public static readonly IReadOnlyList<WorkshopSpecialty> All = new[]
        {
            new WorkshopSpecialty("Diagnostika", "Autodiagnostika", "Ilja", "illia@orlrepair.com"),
            new WorkshopSpecialty("Hooldus", "Korraline hooldus", "Ilja", "illia@orlrepair.com"),
            new WorkshopSpecialty("Rehvid", "Rehviteenus", "Martin", "martin@orlrepair.com"),
            new WorkshopSpecialty("Pidurid", "Pidurite remont", "Martin", "martin@orlrepair.com"),
            new WorkshopSpecialty("Mootor", "Mootoriremont", "Nikita", "nikita@orlrepair.com")
        };

        public static WorkshopSpecialty? Find(string? key) =>
            All.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.Ordinal));

        public static IReadOnlyList<string> ForMechanic(string email) =>
            All.Where(x => string.Equals(x.MechanicEmail, email, StringComparison.OrdinalIgnoreCase))
               .Select(x => x.Name).ToList();
    }
}
