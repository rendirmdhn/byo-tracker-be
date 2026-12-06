using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ByoTracker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskDetailsAndMeetings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EventTasks_TaskCode",
                table: "EventTasks");

            migrationBuilder.CreateSequence<int>(
                name: "AttachmentCodeSeq",
                schema: "dbo");

            migrationBuilder.CreateSequence<int>(
                name: "MeetingCodeSeq",
                schema: "dbo");

            migrationBuilder.AddColumn<bool>(
                name: "GoogleCalendarConnected",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "GoogleRefreshToken",
                table: "Users",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "EventTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompletionSummary",
                table: "EventTasks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresMeeting",
                table: "EventTasks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_EventTasks_TaskCode",
                table: "EventTasks",
                column: "TaskCode");

            migrationBuilder.CreateTable(
                name: "TaskMeetings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MeetingCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TaskCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    MeetingDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StartTime = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    EndTime = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Timezone = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    MeetingType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    GenerateGoogleMeet = table.Column<bool>(type: "bit", nullable: false),
                    GoogleMeetLink = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    GoogleCalendarEventId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LocationName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    VenueAddress = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    GoogleMapsLink = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Agenda = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SupportingDocLink = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskMeetings", x => x.Id);
                    table.UniqueConstraint("AK_TaskMeetings_MeetingCode", x => x.MeetingCode);
                    table.ForeignKey(
                        name: "FK_TaskMeetings_EventTasks_TaskCode",
                        column: x => x.TaskCode,
                        principalTable: "EventTasks",
                        principalColumn: "TaskCode",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TaskUpdates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TaskCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AuthorUserCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskUpdates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaskUpdates_EventTasks_TaskCode",
                        column: x => x.TaskCode,
                        principalTable: "EventTasks",
                        principalColumn: "TaskCode",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TaskUpdates_Users_AuthorUserCode",
                        column: x => x.AuthorUserCode,
                        principalTable: "Users",
                        principalColumn: "UserCode",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TaskAttachments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AttachmentCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TaskCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    MeetingCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    StorageType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StoredPath = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    DriveFolderPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DriveFileId = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DriveUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskAttachments", x => x.Id);
                    table.UniqueConstraint("AK_TaskAttachments_AttachmentCode", x => x.AttachmentCode);
                    table.ForeignKey(
                        name: "FK_TaskAttachments_EventTasks_TaskCode",
                        column: x => x.TaskCode,
                        principalTable: "EventTasks",
                        principalColumn: "TaskCode",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TaskAttachments_TaskMeetings_MeetingCode",
                        column: x => x.MeetingCode,
                        principalTable: "TaskMeetings",
                        principalColumn: "MeetingCode");
                });

            migrationBuilder.CreateTable(
                name: "TaskMeetingAttendees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MeetingCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AttendeeType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    UserCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ContactCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskMeetingAttendees", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaskMeetingAttendees_Contacts_ContactCode",
                        column: x => x.ContactCode,
                        principalTable: "Contacts",
                        principalColumn: "ContactCode");
                    table.ForeignKey(
                        name: "FK_TaskMeetingAttendees_TaskMeetings_MeetingCode",
                        column: x => x.MeetingCode,
                        principalTable: "TaskMeetings",
                        principalColumn: "MeetingCode",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TaskMeetingAttendees_Users_UserCode",
                        column: x => x.UserCode,
                        principalTable: "Users",
                        principalColumn: "UserCode");
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaskAttachments_MeetingCode",
                table: "TaskAttachments",
                column: "MeetingCode");

            migrationBuilder.CreateIndex(
                name: "IX_TaskAttachments_TaskCode",
                table: "TaskAttachments",
                column: "TaskCode");

            migrationBuilder.CreateIndex(
                name: "IX_TaskMeetingAttendees_ContactCode",
                table: "TaskMeetingAttendees",
                column: "ContactCode");

            migrationBuilder.CreateIndex(
                name: "IX_TaskMeetingAttendees_MeetingCode",
                table: "TaskMeetingAttendees",
                column: "MeetingCode");

            migrationBuilder.CreateIndex(
                name: "IX_TaskMeetingAttendees_UserCode",
                table: "TaskMeetingAttendees",
                column: "UserCode");

            migrationBuilder.CreateIndex(
                name: "IX_TaskMeetings_TaskCode",
                table: "TaskMeetings",
                column: "TaskCode");

            migrationBuilder.CreateIndex(
                name: "IX_TaskUpdates_AuthorUserCode",
                table: "TaskUpdates",
                column: "AuthorUserCode");

            migrationBuilder.CreateIndex(
                name: "IX_TaskUpdates_TaskCode",
                table: "TaskUpdates",
                column: "TaskCode");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaskAttachments");

            migrationBuilder.DropTable(
                name: "TaskMeetingAttendees");

            migrationBuilder.DropTable(
                name: "TaskUpdates");

            migrationBuilder.DropTable(
                name: "TaskMeetings");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_EventTasks_TaskCode",
                table: "EventTasks");

            migrationBuilder.DropColumn(
                name: "GoogleCalendarConnected",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "GoogleRefreshToken",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "EventTasks");

            migrationBuilder.DropColumn(
                name: "CompletionSummary",
                table: "EventTasks");

            migrationBuilder.DropColumn(
                name: "RequiresMeeting",
                table: "EventTasks");

            migrationBuilder.DropSequence(
                name: "AttachmentCodeSeq",
                schema: "dbo");

            migrationBuilder.DropSequence(
                name: "MeetingCodeSeq",
                schema: "dbo");

            migrationBuilder.CreateIndex(
                name: "IX_EventTasks_TaskCode",
                table: "EventTasks",
                column: "TaskCode",
                unique: true);
        }
    }
}
