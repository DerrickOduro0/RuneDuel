using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RuneReign.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomTalismans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Charges",
                table: "Talismans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HpCost",
                table: "Talismans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ManaCost",
                table: "Talismans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rule",
                table: "Talismans",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StartHp",
                table: "Talismans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StartManaChange",
                table: "Talismans",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Charges",
                table: "Talismans");

            migrationBuilder.DropColumn(
                name: "HpCost",
                table: "Talismans");

            migrationBuilder.DropColumn(
                name: "ManaCost",
                table: "Talismans");

            migrationBuilder.DropColumn(
                name: "Rule",
                table: "Talismans");

            migrationBuilder.DropColumn(
                name: "StartHp",
                table: "Talismans");

            migrationBuilder.DropColumn(
                name: "StartManaChange",
                table: "Talismans");
        }
    }
}
