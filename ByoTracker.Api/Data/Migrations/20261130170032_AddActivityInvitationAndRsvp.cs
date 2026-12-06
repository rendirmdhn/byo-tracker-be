using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ByoTracker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityInvitationAndRsvp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AdditionalGuestDietary",
                table: "EventActivityParticipants",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdditionalGuestName",
                table: "EventActivityParticipants",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ConfirmedPax",
                table: "EventActivityParticipants",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DietaryRequirements",
                table: "EventActivityParticipants",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InvitationSentAt",
                table: "EventActivityParticipants",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsInvitedRecipient",
                table: "EventActivityParticipants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "RespondedAt",
                table: "EventActivityParticipants",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RespondedBy",
                table: "EventActivityParticipants",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RsvpToken",
                table: "EventActivityParticipants",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "EventActivities",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvitationArtworkDriveFileId",
                table: "EventActivities",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvitationArtworkName",
                table: "EventActivities",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvitationArtworkPath",
                table: "EventActivities",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvitationArtworkStorageType",
                table: "EventActivities",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvitationArtworkUrl",
                table: "EventActivities",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvitationMessage",
                table: "EventActivities",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvitationStatus",
                table: "EventActivities",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Not Prepared");

            migrationBuilder.AddColumn<string>(
                name: "InvitationTitle",
                table: "EventActivities",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxAttendeesPerInvitation",
                table: "EventActivities",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTime>(
                name: "RsvpDeadline",
                table: "EventActivities",
                type: "datetime2",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE EventActivityParticipants SET RsvpToken = LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', '')) WHERE RsvpToken = '' OR RsvpToken IS NULL;");

            migrationBuilder.CreateIndex(
                name: "IX_EventActivityParticipants_RsvpToken",
                table: "EventActivityParticipants",
                column: "RsvpToken");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EventActivityParticipants_RsvpToken",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "AdditionalGuestDietary",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "AdditionalGuestName",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "ConfirmedPax",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "DietaryRequirements",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "InvitationSentAt",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "IsInvitedRecipient",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "RespondedAt",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "RespondedBy",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "RsvpToken",
                table: "EventActivityParticipants");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "InvitationArtworkDriveFileId",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "InvitationArtworkName",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "InvitationArtworkPath",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "InvitationArtworkStorageType",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "InvitationArtworkUrl",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "InvitationMessage",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "InvitationStatus",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "InvitationTitle",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "MaxAttendeesPerInvitation",
                table: "EventActivities");

            migrationBuilder.DropColumn(
                name: "RsvpDeadline",
                table: "EventActivities");
        }
    }
}
