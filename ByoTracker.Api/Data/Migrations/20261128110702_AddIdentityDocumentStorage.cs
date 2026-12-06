using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ByoTracker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIdentityDocumentStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdentityDocumentContentType",
                table: "EventParticipants",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityDocumentDriveFileId",
                table: "EventParticipants",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityDocumentPath",
                table: "EventParticipants",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityDocumentStorageType",
                table: "EventParticipants",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityDocumentUrl",
                table: "EventParticipants",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IdentityDocumentContentType",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "IdentityDocumentDriveFileId",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "IdentityDocumentPath",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "IdentityDocumentStorageType",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "IdentityDocumentUrl",
                table: "EventParticipants");
        }
    }
}
