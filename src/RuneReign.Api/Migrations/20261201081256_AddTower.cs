using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RuneReign.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTower : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TowerClears",
                columns: table => new
                {
                    PlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Floor = table.Column<int>(type: "integer", nullable: false),
                    FirstClearedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Wins = table.Column<int>(type: "integer", nullable: false),
                    CarriedOver = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TowerClears", x => new { x.PlayerId, x.Floor });
                });

            migrationBuilder.CreateTable(
                name: "TowerDuels",
                columns: table => new
                {
                    MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Floor = table.Column<int>(type: "integer", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    SettledAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Won = table.Column<bool>(type: "boolean", nullable: false),
                    FirstClear = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TowerDuels", x => x.MatchId);
                });

            migrationBuilder.CreateTable(
                name: "TowerFloors",
                columns: table => new
                {
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Difficulty = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Modifier = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ShadeShield = table.Column<int>(type: "integer", nullable: false),
                    ShadeMana = table.Column<int>(type: "integer", nullable: false),
                    ShadeGear = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PlayerHpPenalty = table.Column<int>(type: "integer", nullable: false),
                    RewardCoins = table.Column<int>(type: "integer", nullable: false),
                    RewardGems = table.Column<int>(type: "integer", nullable: false),
                    RewardMaterials = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TowerFloors", x => x.Number);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TowerDuels_PlayerId_StartedAtUtc",
                table: "TowerDuels",
                columns: new[] { "PlayerId", "StartedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TowerClears");

            migrationBuilder.DropTable(
                name: "TowerDuels");

            migrationBuilder.DropTable(
                name: "TowerFloors");
        }
    }
}
