using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Duo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReminderPreferencesV1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BillReminderEnabled",
                table: "AspNetUsers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastReminderAttempt",
                table: "AspNetUsers",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BillReminderEnabled",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "LastReminderAttempt",
                table: "AspNetUsers");
        }
    }
}
