using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ModerationAuditEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ActorGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    TargetGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModerationAuditEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModerationAuditEvents_GuestSessions_ActorGuestSessionId",
                        column: x => x.ActorGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModerationAuditEvents_GuestSessions_TargetGuestSessionId",
                        column: x => x.TargetGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModerationAuditEvents_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ModerationReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ReporterGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TargetGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Reason = table.Column<int>(type: "INTEGER", nullable: false),
                    Details = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModerationReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModerationReports_GuestSessions_ReporterGuestSessionId",
                        column: x => x.ReporterGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModerationReports_GuestSessions_TargetGuestSessionId",
                        column: x => x.TargetGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModerationReports_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoomBans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                    GuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomBans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoomBans_GuestSessions_GuestSessionId",
                        column: x => x.GuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoomBans_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserBlocks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    BlockerGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BlockedGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserBlocks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserBlocks_GuestSessions_BlockedGuestSessionId",
                        column: x => x.BlockedGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserBlocks_GuestSessions_BlockerGuestSessionId",
                        column: x => x.BlockerGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserMutes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MuterGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MutedGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserMutes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserMutes_GuestSessions_MutedGuestSessionId",
                        column: x => x.MutedGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserMutes_GuestSessions_MuterGuestSessionId",
                        column: x => x.MuterGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserMutes_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ModerationAuditEvents_ActorGuestSessionId",
                table: "ModerationAuditEvents",
                column: "ActorGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationAuditEvents_CreatedAt",
                table: "ModerationAuditEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationAuditEvents_RoomId",
                table: "ModerationAuditEvents",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationAuditEvents_TargetGuestSessionId",
                table: "ModerationAuditEvents",
                column: "TargetGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationReports_CreatedAt",
                table: "ModerationReports",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationReports_ReporterGuestSessionId",
                table: "ModerationReports",
                column: "ReporterGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationReports_RoomId",
                table: "ModerationReports",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationReports_TargetGuestSessionId",
                table: "ModerationReports",
                column: "TargetGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomBans_GuestSessionId",
                table: "RoomBans",
                column: "GuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_RoomBans_RoomId_GuestSessionId",
                table: "RoomBans",
                columns: new[] { "RoomId", "GuestSessionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserBlocks_BlockedGuestSessionId",
                table: "UserBlocks",
                column: "BlockedGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_UserBlocks_BlockerGuestSessionId_BlockedGuestSessionId",
                table: "UserBlocks",
                columns: new[] { "BlockerGuestSessionId", "BlockedGuestSessionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserMutes_MutedGuestSessionId",
                table: "UserMutes",
                column: "MutedGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_UserMutes_MuterGuestSessionId",
                table: "UserMutes",
                column: "MuterGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_UserMutes_RoomId_MuterGuestSessionId_MutedGuestSessionId",
                table: "UserMutes",
                columns: new[] { "RoomId", "MuterGuestSessionId", "MutedGuestSessionId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ModerationAuditEvents");

            migrationBuilder.DropTable(
                name: "ModerationReports");

            migrationBuilder.DropTable(
                name: "RoomBans");

            migrationBuilder.DropTable(
                name: "UserBlocks");

            migrationBuilder.DropTable(
                name: "UserMutes");
        }
    }
}
