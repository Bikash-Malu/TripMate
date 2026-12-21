using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TripMateAI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemovePlaceVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GooglePlaceId",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "PhotoReference",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "Rating",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "Verification",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "VerificationNote",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "VerifiedAtUtc",
                table: "ItineraryItems");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GooglePlaceId",
                table: "ItineraryItems",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "ItineraryItems",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "ItineraryItems",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhotoReference",
                table: "ItineraryItems",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Rating",
                table: "ItineraryItems",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Verification",
                table: "ItineraryItems",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "VerificationNote",
                table: "ItineraryItems",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAtUtc",
                table: "ItineraryItems",
                type: "datetime2",
                nullable: true);
        }
    }
}
