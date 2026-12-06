using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ByoTracker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class MigrateForeignKeysToCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Create MenuCode sequence & add new *Code columns (nullable initially for zero-data-loss backfill)
            migrationBuilder.CreateSequence<int>(
                name: "MenuCodeSeq",
                schema: "dbo");

            migrationBuilder.AddColumn<string>(
                name: "MenuCode",
                table: "Menus",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ParentCode",
                table: "Menus",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoleCode",
                table: "Users",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoleCode",
                table: "RoleMenuPermissions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MenuCode",
                table: "RoleMenuPermissions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PicUserCode",
                table: "Events",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EventCode",
                table: "EventTasks",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssigneeUserCode",
                table: "EventTasks",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EventCode",
                table: "EventMilestones",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EventCode",
                table: "EventParticipants",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactCode",
                table: "EventParticipants",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RelatedEventCode",
                table: "Contents",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PicUserCode",
                table: "Contents",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UserCode",
                table: "Notifications",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EventCode",
                table: "Notifications",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ParticipantCode",
                table: "Notifications",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            // 2. Backfill Menus.MenuCode & advance MenuCodeSeq without losing any rows
            migrationBuilder.Sql(@"
;WITH OrderedMenus AS (
    SELECT Id, ROW_NUMBER() OVER (ORDER BY Id) AS rn
    FROM dbo.Menus
)
UPDATE m
SET m.MenuCode = 'MNU-' + RIGHT('0000' + CAST(o.rn AS varchar(10)), 4)
FROM dbo.Menus m
INNER JOIN OrderedMenus o ON m.Id = o.Id;

DECLARE @menuCount int = ISNULL((SELECT COUNT(*) FROM dbo.Menus), 0);
DECLARE @i int = 0;
WHILE @i < @menuCount
BEGIN
    DECLARE @seq int = NEXT VALUE FOR dbo.[MenuCodeSeq];
    SET @i += 1;
END

UPDATE m
SET m.ParentCode = p.MenuCode
FROM dbo.Menus m
INNER JOIN dbo.Menus p ON m.ParentId = p.Id;

UPDATE u
SET u.RoleCode = r.RoleCode
FROM dbo.Users u
INNER JOIN dbo.Roles r ON u.RoleId = r.Id;

UPDATE rmp
SET rmp.RoleCode = r.RoleCode,
    rmp.MenuCode = m.MenuCode
FROM dbo.RoleMenuPermissions rmp
INNER JOIN dbo.Roles r ON rmp.RoleId = r.Id
INNER JOIN dbo.Menus m ON rmp.MenuId = m.Id;

UPDATE e
SET e.PicUserCode = u.UserCode
FROM dbo.Events e
INNER JOIN dbo.Users u ON e.PicUserId = u.Id;

UPDATE t
SET t.EventCode = e.EventCode
FROM dbo.EventTasks t
INNER JOIN dbo.Events e ON t.EventId = e.Id;

UPDATE t
SET t.AssigneeUserCode = u.UserCode
FROM dbo.EventTasks t
INNER JOIN dbo.Users u ON t.AssigneeUserId = u.Id;

UPDATE m
SET m.EventCode = e.EventCode
FROM dbo.EventMilestones m
INNER JOIN dbo.Events e ON m.EventId = e.Id;

UPDATE p
SET p.EventCode = e.EventCode
FROM dbo.EventParticipants p
INNER JOIN dbo.Events e ON p.EventId = e.Id;

UPDATE p
SET p.ContactCode = c.ContactCode
FROM dbo.EventParticipants p
INNER JOIN dbo.Contacts c ON p.ContactId = c.Id;

UPDATE c
SET c.RelatedEventCode = e.EventCode
FROM dbo.Contents c
INNER JOIN dbo.Events e ON c.RelatedEventId = e.Id;

UPDATE c
SET c.PicUserCode = u.UserCode
FROM dbo.Contents c
INNER JOIN dbo.Users u ON c.PicUserId = u.Id;

UPDATE n
SET n.UserCode = u.UserCode
FROM dbo.Notifications n
INNER JOIN dbo.Users u ON n.UserId = u.Id;

UPDATE n
SET n.EventCode = e.EventCode
FROM dbo.Notifications n
INNER JOIN dbo.Events e ON n.EventId = e.Id;

UPDATE n
SET n.ParticipantCode = p.ParticipantCode
FROM dbo.Notifications n
INNER JOIN dbo.EventParticipants p ON n.ParticipantId = p.Id;
");

            // 3. Enforce NOT NULL on required *Code columns now that data is populated
            migrationBuilder.AlterColumn<string>(
                name: "MenuCode",
                table: "Menus",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "RoleCode",
                table: "Users",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "RoleCode",
                table: "RoleMenuPermissions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "MenuCode",
                table: "RoleMenuPermissions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "EventCode",
                table: "EventTasks",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "EventCode",
                table: "EventMilestones",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "EventCode",
                table: "EventParticipants",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "UserCode",
                table: "Notifications",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            // 4. Drop old *Id foreign keys, old indexes, old PK_RoleMenuPermissions, and old *Id columns
            migrationBuilder.DropForeignKey(
                name: "FK_Contents_Events_RelatedEventId",
                table: "Contents");

            migrationBuilder.DropForeignKey(
                name: "FK_Contents_Users_PicUserId",
                table: "Contents");

            migrationBuilder.DropForeignKey(
                name: "FK_EventMilestones_Events_EventId",
                table: "EventMilestones");

            migrationBuilder.DropForeignKey(
                name: "FK_EventParticipants_Contacts_ContactId",
                table: "EventParticipants");

            migrationBuilder.DropForeignKey(
                name: "FK_EventParticipants_Events_EventId",
                table: "EventParticipants");

            migrationBuilder.DropForeignKey(
                name: "FK_Events_Users_PicUserId",
                table: "Events");

            migrationBuilder.DropForeignKey(
                name: "FK_EventTasks_Events_EventId",
                table: "EventTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_EventTasks_Users_AssigneeUserId",
                table: "EventTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Menus_Menus_ParentId",
                table: "Menus");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_EventParticipants_ParticipantId",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Events_EventId",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Users_UserId",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_RoleMenuPermissions_Menus_MenuId",
                table: "RoleMenuPermissions");

            migrationBuilder.DropForeignKey(
                name: "FK_RoleMenuPermissions_Roles_RoleId",
                table: "RoleMenuPermissions");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Roles_RoleId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_RoleId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_UserCode",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Roles_RoleCode",
                table: "Roles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RoleMenuPermissions",
                table: "RoleMenuPermissions");

            migrationBuilder.DropIndex(
                name: "IX_RoleMenuPermissions_MenuId",
                table: "RoleMenuPermissions");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_EventId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_ParticipantId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_UserId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Menus_ParentId",
                table: "Menus");

            migrationBuilder.DropIndex(
                name: "IX_EventTasks_AssigneeUserId",
                table: "EventTasks");

            migrationBuilder.DropIndex(
                name: "IX_EventTasks_EventId",
                table: "EventTasks");

            migrationBuilder.DropIndex(
                name: "IX_Events_EventCode",
                table: "Events");

            migrationBuilder.DropIndex(
                name: "IX_Events_PicUserId",
                table: "Events");

            migrationBuilder.DropIndex(
                name: "IX_EventParticipants_ContactId",
                table: "EventParticipants");

            migrationBuilder.DropIndex(
                name: "IX_EventParticipants_EventId",
                table: "EventParticipants");

            migrationBuilder.DropIndex(
                name: "IX_EventParticipants_ParticipantCode",
                table: "EventParticipants");

            migrationBuilder.DropIndex(
                name: "IX_EventMilestones_EventId",
                table: "EventMilestones");

            migrationBuilder.DropIndex(
                name: "IX_Contents_PicUserId",
                table: "Contents");

            migrationBuilder.DropIndex(
                name: "IX_Contents_RelatedEventId",
                table: "Contents");

            migrationBuilder.DropIndex(
                name: "IX_Contacts_ContactCode",
                table: "Contacts");

            migrationBuilder.DropColumn(
                name: "RoleId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RoleId",
                table: "RoleMenuPermissions");

            migrationBuilder.DropColumn(
                name: "MenuId",
                table: "RoleMenuPermissions");

            migrationBuilder.DropColumn(
                name: "EventId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ParticipantId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ParentId",
                table: "Menus");

            migrationBuilder.DropColumn(
                name: "AssigneeUserId",
                table: "EventTasks");

            migrationBuilder.DropColumn(
                name: "EventId",
                table: "EventTasks");

            migrationBuilder.DropColumn(
                name: "PicUserId",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "ContactId",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "EventId",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "EventId",
                table: "EventMilestones");

            migrationBuilder.DropColumn(
                name: "PicUserId",
                table: "Contents");

            migrationBuilder.DropColumn(
                name: "RelatedEventId",
                table: "Contents");

            // 5. Add Alternate Keys, new PK_RoleMenuPermissions, indexes, and *Code Foreign Keys

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Users_UserCode",
                table: "Users",
                column: "UserCode");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Roles_RoleCode",
                table: "Roles",
                column: "RoleCode");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RoleMenuPermissions",
                table: "RoleMenuPermissions",
                columns: new[] { "RoleCode", "MenuCode" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Menus_MenuCode",
                table: "Menus",
                column: "MenuCode");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Events_EventCode",
                table: "Events",
                column: "EventCode");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_EventParticipants_ParticipantCode",
                table: "EventParticipants",
                column: "ParticipantCode");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Contacts_ContactCode",
                table: "Contacts",
                column: "ContactCode");

            migrationBuilder.CreateIndex(
                name: "IX_Users_RoleCode",
                table: "Users",
                column: "RoleCode");

            migrationBuilder.CreateIndex(
                name: "IX_RoleMenuPermissions_MenuCode",
                table: "RoleMenuPermissions",
                column: "MenuCode");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_EventCode",
                table: "Notifications",
                column: "EventCode");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_ParticipantCode",
                table: "Notifications",
                column: "ParticipantCode");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserCode",
                table: "Notifications",
                column: "UserCode");

            migrationBuilder.CreateIndex(
                name: "IX_Menus_ParentCode",
                table: "Menus",
                column: "ParentCode");

            migrationBuilder.CreateIndex(
                name: "IX_EventTasks_AssigneeUserCode",
                table: "EventTasks",
                column: "AssigneeUserCode");

            migrationBuilder.CreateIndex(
                name: "IX_EventTasks_EventCode",
                table: "EventTasks",
                column: "EventCode");

            migrationBuilder.CreateIndex(
                name: "IX_Events_PicUserCode",
                table: "Events",
                column: "PicUserCode");

            migrationBuilder.CreateIndex(
                name: "IX_EventParticipants_ContactCode",
                table: "EventParticipants",
                column: "ContactCode");

            migrationBuilder.CreateIndex(
                name: "IX_EventParticipants_EventCode",
                table: "EventParticipants",
                column: "EventCode");

            migrationBuilder.CreateIndex(
                name: "IX_EventMilestones_EventCode",
                table: "EventMilestones",
                column: "EventCode");

            migrationBuilder.CreateIndex(
                name: "IX_Contents_PicUserCode",
                table: "Contents",
                column: "PicUserCode");

            migrationBuilder.CreateIndex(
                name: "IX_Contents_RelatedEventCode",
                table: "Contents",
                column: "RelatedEventCode");

            migrationBuilder.AddForeignKey(
                name: "FK_Contents_Events_RelatedEventCode",
                table: "Contents",
                column: "RelatedEventCode",
                principalTable: "Events",
                principalColumn: "EventCode",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Contents_Users_PicUserCode",
                table: "Contents",
                column: "PicUserCode",
                principalTable: "Users",
                principalColumn: "UserCode",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EventMilestones_Events_EventCode",
                table: "EventMilestones",
                column: "EventCode",
                principalTable: "Events",
                principalColumn: "EventCode",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EventParticipants_Contacts_ContactCode",
                table: "EventParticipants",
                column: "ContactCode",
                principalTable: "Contacts",
                principalColumn: "ContactCode",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EventParticipants_Events_EventCode",
                table: "EventParticipants",
                column: "EventCode",
                principalTable: "Events",
                principalColumn: "EventCode",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Events_Users_PicUserCode",
                table: "Events",
                column: "PicUserCode",
                principalTable: "Users",
                principalColumn: "UserCode",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EventTasks_Events_EventCode",
                table: "EventTasks",
                column: "EventCode",
                principalTable: "Events",
                principalColumn: "EventCode",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EventTasks_Users_AssigneeUserCode",
                table: "EventTasks",
                column: "AssigneeUserCode",
                principalTable: "Users",
                principalColumn: "UserCode",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Menus_Menus_ParentCode",
                table: "Menus",
                column: "ParentCode",
                principalTable: "Menus",
                principalColumn: "MenuCode",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_EventParticipants_ParticipantCode",
                table: "Notifications",
                column: "ParticipantCode",
                principalTable: "EventParticipants",
                principalColumn: "ParticipantCode");

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Events_EventCode",
                table: "Notifications",
                column: "EventCode",
                principalTable: "Events",
                principalColumn: "EventCode",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Users_UserCode",
                table: "Notifications",
                column: "UserCode",
                principalTable: "Users",
                principalColumn: "UserCode",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RoleMenuPermissions_Menus_MenuCode",
                table: "RoleMenuPermissions",
                column: "MenuCode",
                principalTable: "Menus",
                principalColumn: "MenuCode",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RoleMenuPermissions_Roles_RoleCode",
                table: "RoleMenuPermissions",
                column: "RoleCode",
                principalTable: "Roles",
                principalColumn: "RoleCode",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Roles_RoleCode",
                table: "Users",
                column: "RoleCode",
                principalTable: "Roles",
                principalColumn: "RoleCode",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Contents_Events_RelatedEventCode",
                table: "Contents");

            migrationBuilder.DropForeignKey(
                name: "FK_Contents_Users_PicUserCode",
                table: "Contents");

            migrationBuilder.DropForeignKey(
                name: "FK_EventMilestones_Events_EventCode",
                table: "EventMilestones");

            migrationBuilder.DropForeignKey(
                name: "FK_EventParticipants_Contacts_ContactCode",
                table: "EventParticipants");

            migrationBuilder.DropForeignKey(
                name: "FK_EventParticipants_Events_EventCode",
                table: "EventParticipants");

            migrationBuilder.DropForeignKey(
                name: "FK_Events_Users_PicUserCode",
                table: "Events");

            migrationBuilder.DropForeignKey(
                name: "FK_EventTasks_Events_EventCode",
                table: "EventTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_EventTasks_Users_AssigneeUserCode",
                table: "EventTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_Menus_Menus_ParentCode",
                table: "Menus");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_EventParticipants_ParticipantCode",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Events_EventCode",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Users_UserCode",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_RoleMenuPermissions_Menus_MenuCode",
                table: "RoleMenuPermissions");

            migrationBuilder.DropForeignKey(
                name: "FK_RoleMenuPermissions_Roles_RoleCode",
                table: "RoleMenuPermissions");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Roles_RoleCode",
                table: "Users");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Users_UserCode",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_RoleCode",
                table: "Users");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Roles_RoleCode",
                table: "Roles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RoleMenuPermissions",
                table: "RoleMenuPermissions");

            migrationBuilder.DropIndex(
                name: "IX_RoleMenuPermissions_MenuCode",
                table: "RoleMenuPermissions");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_EventCode",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_ParticipantCode",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_UserCode",
                table: "Notifications");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Menus_MenuCode",
                table: "Menus");

            migrationBuilder.DropIndex(
                name: "IX_Menus_ParentCode",
                table: "Menus");

            migrationBuilder.DropIndex(
                name: "IX_EventTasks_AssigneeUserCode",
                table: "EventTasks");

            migrationBuilder.DropIndex(
                name: "IX_EventTasks_EventCode",
                table: "EventTasks");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Events_EventCode",
                table: "Events");

            migrationBuilder.DropIndex(
                name: "IX_Events_PicUserCode",
                table: "Events");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_EventParticipants_ParticipantCode",
                table: "EventParticipants");

            migrationBuilder.DropIndex(
                name: "IX_EventParticipants_ContactCode",
                table: "EventParticipants");

            migrationBuilder.DropIndex(
                name: "IX_EventParticipants_EventCode",
                table: "EventParticipants");

            migrationBuilder.DropIndex(
                name: "IX_EventMilestones_EventCode",
                table: "EventMilestones");

            migrationBuilder.DropIndex(
                name: "IX_Contents_PicUserCode",
                table: "Contents");

            migrationBuilder.DropIndex(
                name: "IX_Contents_RelatedEventCode",
                table: "Contents");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Contacts_ContactCode",
                table: "Contacts");

            migrationBuilder.DropColumn(
                name: "RoleCode",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RoleCode",
                table: "RoleMenuPermissions");

            migrationBuilder.DropColumn(
                name: "MenuCode",
                table: "RoleMenuPermissions");

            migrationBuilder.DropColumn(
                name: "EventCode",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ParticipantCode",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "UserCode",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "MenuCode",
                table: "Menus");

            migrationBuilder.DropColumn(
                name: "ParentCode",
                table: "Menus");

            migrationBuilder.DropColumn(
                name: "AssigneeUserCode",
                table: "EventTasks");

            migrationBuilder.DropColumn(
                name: "EventCode",
                table: "EventTasks");

            migrationBuilder.DropColumn(
                name: "PicUserCode",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "ContactCode",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "EventCode",
                table: "EventParticipants");

            migrationBuilder.DropColumn(
                name: "EventCode",
                table: "EventMilestones");

            migrationBuilder.DropColumn(
                name: "PicUserCode",
                table: "Contents");

            migrationBuilder.DropColumn(
                name: "RelatedEventCode",
                table: "Contents");

            migrationBuilder.DropSequence(
                name: "MenuCodeSeq",
                schema: "dbo");

            migrationBuilder.AddColumn<int>(
                name: "RoleId",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RoleId",
                table: "RoleMenuPermissions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MenuId",
                table: "RoleMenuPermissions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "EventId",
                table: "Notifications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ParticipantId",
                table: "Notifications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UserId",
                table: "Notifications",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ParentId",
                table: "Menus",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AssigneeUserId",
                table: "EventTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EventId",
                table: "EventTasks",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PicUserId",
                table: "Events",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ContactId",
                table: "EventParticipants",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EventId",
                table: "EventParticipants",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "EventId",
                table: "EventMilestones",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PicUserId",
                table: "Contents",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RelatedEventId",
                table: "Contents",
                type: "int",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_RoleMenuPermissions",
                table: "RoleMenuPermissions",
                columns: new[] { "RoleId", "MenuId" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_RoleId",
                table: "Users",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_UserCode",
                table: "Users",
                column: "UserCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_RoleCode",
                table: "Roles",
                column: "RoleCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleMenuPermissions_MenuId",
                table: "RoleMenuPermissions",
                column: "MenuId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_EventId",
                table: "Notifications",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_ParticipantId",
                table: "Notifications",
                column: "ParticipantId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId",
                table: "Notifications",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Menus_ParentId",
                table: "Menus",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_EventTasks_AssigneeUserId",
                table: "EventTasks",
                column: "AssigneeUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EventTasks_EventId",
                table: "EventTasks",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_Events_EventCode",
                table: "Events",
                column: "EventCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Events_PicUserId",
                table: "Events",
                column: "PicUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EventParticipants_ContactId",
                table: "EventParticipants",
                column: "ContactId");

            migrationBuilder.CreateIndex(
                name: "IX_EventParticipants_EventId",
                table: "EventParticipants",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_EventParticipants_ParticipantCode",
                table: "EventParticipants",
                column: "ParticipantCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EventMilestones_EventId",
                table: "EventMilestones",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_Contents_PicUserId",
                table: "Contents",
                column: "PicUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Contents_RelatedEventId",
                table: "Contents",
                column: "RelatedEventId");

            migrationBuilder.CreateIndex(
                name: "IX_Contacts_ContactCode",
                table: "Contacts",
                column: "ContactCode",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Contents_Events_RelatedEventId",
                table: "Contents",
                column: "RelatedEventId",
                principalTable: "Events",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Contents_Users_PicUserId",
                table: "Contents",
                column: "PicUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EventMilestones_Events_EventId",
                table: "EventMilestones",
                column: "EventId",
                principalTable: "Events",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EventParticipants_Contacts_ContactId",
                table: "EventParticipants",
                column: "ContactId",
                principalTable: "Contacts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EventParticipants_Events_EventId",
                table: "EventParticipants",
                column: "EventId",
                principalTable: "Events",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Events_Users_PicUserId",
                table: "Events",
                column: "PicUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EventTasks_Events_EventId",
                table: "EventTasks",
                column: "EventId",
                principalTable: "Events",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EventTasks_Users_AssigneeUserId",
                table: "EventTasks",
                column: "AssigneeUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Menus_Menus_ParentId",
                table: "Menus",
                column: "ParentId",
                principalTable: "Menus",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_EventParticipants_ParticipantId",
                table: "Notifications",
                column: "ParticipantId",
                principalTable: "EventParticipants",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Events_EventId",
                table: "Notifications",
                column: "EventId",
                principalTable: "Events",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Users_UserId",
                table: "Notifications",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RoleMenuPermissions_Menus_MenuId",
                table: "RoleMenuPermissions",
                column: "MenuId",
                principalTable: "Menus",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RoleMenuPermissions_Roles_RoleId",
                table: "RoleMenuPermissions",
                column: "RoleId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Roles_RoleId",
                table: "Users",
                column: "RoleId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
