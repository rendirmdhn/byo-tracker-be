using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ByoTracker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEventActivities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "ActivityCodeSeq",
                schema: "dbo");

            migrationBuilder.CreateTable(
                name: "EventActivities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ActivityCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EventCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    ActivityDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    StartTime = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    EndTime = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ActivityType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    PicUserCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    GoogleMapsLink = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RsvpEnabled = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventActivities", x => x.Id);
                    table.UniqueConstraint("AK_EventActivities_ActivityCode", x => x.ActivityCode);
                    table.ForeignKey(
                        name: "FK_EventActivities_Events_EventCode",
                        column: x => x.EventCode,
                        principalTable: "Events",
                        principalColumn: "EventCode",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EventActivities_Users_PicUserCode",
                        column: x => x.PicUserCode,
                        principalTable: "Users",
                        principalColumn: "UserCode",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "EventActivityParticipants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ActivityCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ContactCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    RsvpStatus = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventActivityParticipants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EventActivityParticipants_Contacts_ContactCode",
                        column: x => x.ContactCode,
                        principalTable: "Contacts",
                        principalColumn: "ContactCode",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EventActivityParticipants_EventActivities_ActivityCode",
                        column: x => x.ActivityCode,
                        principalTable: "EventActivities",
                        principalColumn: "ActivityCode",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EventActivities_EventCode",
                table: "EventActivities",
                column: "EventCode");

            migrationBuilder.CreateIndex(
                name: "IX_EventActivities_PicUserCode",
                table: "EventActivities",
                column: "PicUserCode");

            migrationBuilder.CreateIndex(
                name: "IX_EventActivityParticipants_ActivityCode_ContactCode",
                table: "EventActivityParticipants",
                columns: new[] { "ActivityCode", "ContactCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EventActivityParticipants_ContactCode",
                table: "EventActivityParticipants",
                column: "ContactCode");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EventActivityParticipants");

            migrationBuilder.DropTable(
                name: "EventActivities");

            migrationBuilder.DropSequence(
                name: "ActivityCodeSeq",
                schema: "dbo");
        }
    }
}
