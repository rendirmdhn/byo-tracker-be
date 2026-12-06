using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ByoTracker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RenameParticipantStatusAndCompleteDataStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "RsvpStatus",
                table: "EventParticipants",
                newName: "ParticipantStatus");

            migrationBuilder.Sql(
                "UPDATE EventParticipants SET DataStatus = 'Complete' WHERE DataStatus = 'Completed';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE EventParticipants SET DataStatus = 'Completed' WHERE DataStatus = 'Complete';");

            migrationBuilder.RenameColumn(
                name: "ParticipantStatus",
                table: "EventParticipants",
                newName: "RsvpStatus");
        }
    }
}
