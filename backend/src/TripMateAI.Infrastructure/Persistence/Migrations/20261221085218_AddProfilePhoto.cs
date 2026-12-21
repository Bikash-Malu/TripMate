using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TripMateAI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProfilePhoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhotoContentType",
                table: "UserProfiles",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhotoKey",
                table: "UserProfiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PhotoUpdatedAtUtc",
                table: "UserProfiles",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PhotoContentType",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "PhotoKey",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "PhotoUpdatedAtUtc",
                table: "UserProfiles");
        }
    }
}
