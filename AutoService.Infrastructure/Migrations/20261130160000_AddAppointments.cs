using System;
using AutoService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AutoService.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261130160000_AddAppointments")]
    public class AddAppointments : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Appointments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    CarId = table.Column<int>(type: "int", nullable: false),
                    Service = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AssignedMechanicUserId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Appointments", x => x.Id);
                    table.ForeignKey("FK_Appointments_Cars_CarId", x => x.CarId,
                        "Cars", "Id", onDelete: ReferentialAction.Restrict);
                    table.ForeignKey("FK_Appointments_Customers_CustomerId", x => x.CustomerId,
                        "Customers", "Id", onDelete: ReferentialAction.Restrict);
                    table.ForeignKey("FK_Appointments_Users_AssignedMechanicUserId", x => x.AssignedMechanicUserId,
                        "Users", "Id", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex("IX_Appointments_CarId", "Appointments", "CarId");
            migrationBuilder.CreateIndex("IX_Appointments_CustomerId", "Appointments", "CustomerId");
            migrationBuilder.CreateIndex("IX_Appointments_AssignedMechanicUserId", "Appointments", "AssignedMechanicUserId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "Appointments");
        }
    }
}
