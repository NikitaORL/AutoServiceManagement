using AutoService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AutoService.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261207190000_UnscheduledAppointmentStarts")]
    public class UnscheduledAppointmentStarts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing appointments retain their saved durations.
            migrationBuilder.AlterColumn<int>(
                name: "DurationMinutes", table: "Appointments",
                type: "int", nullable: false, defaultValue: 0,
                oldClrType: typeof(int), oldType: "int", oldDefaultValue: 60);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "DurationMinutes", table: "Appointments",
                type: "int", nullable: false, defaultValue: 60,
                oldClrType: typeof(int), oldType: "int", oldDefaultValue: 0);
        }
    }
}
