using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RuneReign.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRuneEffects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EffectsA",
                table: "CombatRounds",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EffectsB",
                table: "CombatRounds",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EffectsA",
                table: "CombatMatches",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "EffectsB",
                table: "CombatMatches",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EffectsA",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "EffectsB",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "EffectsA",
                table: "CombatMatches");

            migrationBuilder.DropColumn(
                name: "EffectsB",
                table: "CombatMatches");
        }
    }
}
