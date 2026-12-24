using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMatchmaking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Activities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Slug = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    MinPlayers = table.Column<int>(type: "INTEGER", nullable: false),
                    MaxPlayers = table.Column<int>(type: "INTEGER", nullable: false),
                    Enabled = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Activities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MatchmakingTickets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    GuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Mode = table.Column<int>(type: "INTEGER", nullable: false),
                    ActivityId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PreferredGroupSize = table.Column<int>(type: "INTEGER", nullable: true),
                    Language = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    MatchedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchmakingTickets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MatchmakingTickets_Activities_ActivityId",
                        column: x => x.ActivityId,
                        principalTable: "Activities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MatchmakingTickets_GuestSessions_GuestSessionId",
                        column: x => x.GuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MatchmakingTickets_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MatchmakingPreferences",
                columns: table => new
                {
                    TicketId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InterestKey = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchmakingPreferences", x => new { x.TicketId, x.InterestKey });
                    table.ForeignKey(
                        name: "FK_MatchmakingPreferences_MatchmakingTickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "MatchmakingTickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Activities",
                columns: new[] { "Id", "Enabled", "MaxPlayers", "MinPlayers", "Name", "Slug" },
                values: new object[,]
                {
                    { new Guid("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1"), true, 8, 2, "Trivia Battle", "trivia" },
                    { new Guid("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2"), true, 8, 2, "Would You Rather", "would-you-rather" },
                    { new Guid("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa3"), true, 8, 4, "Find the Impostor", "impostor" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Activities_Slug",
                table: "Activities",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MatchmakingTickets_ActivityId",
                table: "MatchmakingTickets",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchmakingTickets_ExpiresAt",
                table: "MatchmakingTickets",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_MatchmakingTickets_GuestSessionId_Open",
                table: "MatchmakingTickets",
                column: "GuestSessionId",
                unique: true,
                filter: "Status IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_MatchmakingTickets_GuestSessionId_Status",
                table: "MatchmakingTickets",
                columns: new[] { "GuestSessionId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MatchmakingTickets_RoomId",
                table: "MatchmakingTickets",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchmakingTickets_Status",
                table: "MatchmakingTickets",
                column: "Status");

            migrationBuilder.AddForeignKey(
                name: "FK_Rooms_Activities_ActivityId",
                table: "Rooms",
                column: "ActivityId",
                principalTable: "Activities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Rooms_Activities_ActivityId",
                table: "Rooms");

            migrationBuilder.DropTable(
                name: "MatchmakingPreferences");

            migrationBuilder.DropTable(
                name: "MatchmakingTickets");

            migrationBuilder.DropTable(
                name: "Activities");
        }
    }
}
