using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RuneReign.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTurnTimer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MissedTurnsA",
                table: "CombatMatches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MissedTurnsB",
                table: "CombatMatches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "TurnStartedUtc",
                table: "CombatMatches",
                type: "timestamp without time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MissedTurnsA",
                table: "CombatMatches");

            migrationBuilder.DropColumn(
                name: "MissedTurnsB",
                table: "CombatMatches");

            migrationBuilder.DropColumn(
                name: "TurnStartedUtc",
                table: "CombatMatches");
        }
    }
}
