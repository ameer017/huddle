using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LowerImpostorMinPlayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Activities",
                keyColumn: "Id",
                keyValue: new Guid("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa3"),
                column: "MinPlayers",
                value: 2
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Activities",
                keyColumn: "Id",
                keyValue: new Guid("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa3"),
                column: "MinPlayers",
                value: 4
            );
        }
    }
}
