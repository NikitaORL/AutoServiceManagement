using AutoService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AutoService.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261207180000_AddAppointmentDurations")]
    public class AddAppointmentDurations : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DurationMinutes",
                table: "Appointments",
                type: "int",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_RequestedAt",
                table: "Appointments",
                column: "RequestedAt");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Appointments_RequestedAt",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "DurationMinutes",
                table: "Appointments");
        }
    }
}
