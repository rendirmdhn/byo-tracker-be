using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ByoTracker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase3ContentSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "ContentCodeSeq",
                schema: "dbo");

            migrationBuilder.CreateTable(
                name: "Contents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ContentCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Platform = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Pillar = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Format = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ContentSource = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    RelatedEventId = table.Column<int>(type: "int", nullable: true),
                    RelatedProjectName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PublishDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PicUserId = table.Column<int>(type: "int", nullable: true),
                    Brief = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Contents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Contents_Events_RelatedEventId",
                        column: x => x.RelatedEventId,
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Contents_Users_PicUserId",
                        column: x => x.PicUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Contents_ContentCode",
                table: "Contents",
                column: "ContentCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Contents_PicUserId",
                table: "Contents",
                column: "PicUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Contents_RelatedEventId",
                table: "Contents",
                column: "RelatedEventId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Contents");

            migrationBuilder.DropSequence(
                name: "ContentCodeSeq",
                schema: "dbo");
        }
    }
}
