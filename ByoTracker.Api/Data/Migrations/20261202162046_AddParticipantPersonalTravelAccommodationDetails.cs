using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ByoTracker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddParticipantPersonalTravelAccommodationDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccommodationNotes",
                table: "EventParticipants",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArrivalAirport",
                table: "EventParticipants",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DepartureAirport",
                table: "EventParticipants",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Gender",
                table: "EventParticipants",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityDocumentType",
                table: "EventParticipants",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InboundTravelMode",
                table: "EventParticipants",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InboundTravelNotes",
                table: "EventParticipants",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OutboundTravelMode",
                table: "EventParticipants",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OutboundTravelNotes",
                table: "EventParticipants",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreferredArrivalTime",
                table: "EventParticipants",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreferredDepartureTime",
                table: "EventParticipants",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresAccommodation",
                table: "EventParticipants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresInboundTravel",
                table: "EventParticipants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresOutboundTravel",
                table: "EventParticipants",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccommodationNotes",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "ArrivalAirport",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "DepartureAirport",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "Gender",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "IdentityDocumentType",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "InboundTravelMode",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "InboundTravelNotes",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "OutboundTravelMode",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "OutboundTravelNotes",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "PreferredArrivalTime",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "PreferredDepartureTime",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "RequiresAccommodation",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "RequiresInboundTravel",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "RequiresOutboundTravel",
                table: "EventParticipants");
        }
    }
}
