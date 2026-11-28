using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RuneReign.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRoundReplayDetail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DamageToA",
                table: "CombatRounds",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DamageToB",
                table: "CombatRounds",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ManaA",
                table: "CombatRounds",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ManaB",
                table: "CombatRounds",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PickedFormA",
                table: "CombatRounds",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PickedFormB",
                table: "CombatRounds",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RerolledA",
                table: "CombatRounds",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RerolledB",
                table: "CombatRounds",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ShieldA",
                table: "CombatRounds",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShieldB",
                table: "CombatRounds",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShiftA",
                table: "CombatRounds",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ShiftB",
                table: "CombatRounds",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "TalismanFiredA",
                table: "CombatRounds",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TalismanFiredB",
                table: "CombatRounds",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DamageToA",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "DamageToB",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "ManaA",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "ManaB",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "PickedFormA",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "PickedFormB",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "RerolledA",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "RerolledB",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "ShieldA",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "ShieldB",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "ShiftA",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "ShiftB",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "TalismanFiredA",
                table: "CombatRounds");

            migrationBuilder.DropColumn(
                name: "TalismanFiredB",
                table: "CombatRounds");
        }
    }
}
