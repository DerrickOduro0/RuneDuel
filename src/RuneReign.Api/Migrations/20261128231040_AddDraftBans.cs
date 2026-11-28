using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RuneReign.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDraftBans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "BanDeadlineUtc",
                table: "CombatMatches",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BannedRuneA",
                table: "CombatMatches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BannedRuneB",
                table: "CombatMatches",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BanDeadlineUtc",
                table: "CombatMatches");

            migrationBuilder.DropColumn(
                name: "BannedRuneA",
                table: "CombatMatches");

            migrationBuilder.DropColumn(
                name: "BannedRuneB",
                table: "CombatMatches");
        }
    }
}
