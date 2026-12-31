using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TightenModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ModerationReports_ReporterGuestSessionId",
                table: "ModerationReports");

            migrationBuilder.CreateTable(
                name: "RoomHostMutes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                    GuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomHostMutes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoomHostMutes_GuestSessions_GuestSessionId",
                        column: x => x.GuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomHostMutes_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ModerationReports_ReporterGuestSessionId_TargetGuestSessionId_RoomId",
                table: "ModerationReports",
                columns: new[] { "ReporterGuestSessionId", "TargetGuestSessionId", "RoomId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoomHostMutes_GuestSessionId",
                table: "RoomHostMutes",
                column: "GuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomHostMutes_RoomId_GuestSessionId",
                table: "RoomHostMutes",
                columns: new[] { "RoomId", "GuestSessionId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoomHostMutes");

            migrationBuilder.DropIndex(
                name: "IX_ModerationReports_ReporterGuestSessionId_TargetGuestSessionId_RoomId",
                table: "ModerationReports");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationReports_ReporterGuestSessionId",
                table: "ModerationReports",
                column: "ReporterGuestSessionId");
        }
    }
}
