using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RuneReign.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMasteryAndSeasonRewards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MasteryLevelUpA",
                table: "CombatMatches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MasteryLevelUpB",
                table: "CombatMatches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MasteryXpA",
                table: "CombatMatches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MasteryXpB",
                table: "CombatMatches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "PlayerMasteries",
                columns: table => new
                {
                    PlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Xp = table.Column<int>(type: "integer", nullable: false),
                    FrameKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerMasteries", x => new { x.PlayerId, x.ClassName });
                });

            migrationBuilder.CreateTable(
                name: "SeasonRewards",
                columns: table => new
                {
                    PlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    League = table.Column<int>(type: "integer", nullable: false),
                    Matches = table.Column<int>(type: "integer", nullable: false),
                    Coins = table.Column<int>(type: "integer", nullable: false),
                    Gems = table.Column<int>(type: "integer", nullable: false),
                    BadgeKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PaidAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeasonRewards", x => new { x.PlayerId, x.Season });
                });

            migrationBuilder.CreateIndex(
                name: "IX_SeasonRewards_Season",
                table: "SeasonRewards",
                column: "Season");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerMasteries");

            migrationBuilder.DropTable(
                name: "SeasonRewards");

            migrationBuilder.DropColumn(
                name: "MasteryLevelUpA",
                table: "CombatMatches");

            migrationBuilder.DropColumn(
                name: "MasteryLevelUpB",
                table: "CombatMatches");

            migrationBuilder.DropColumn(
                name: "MasteryXpA",
                table: "CombatMatches");

            migrationBuilder.DropColumn(
                name: "MasteryXpB",
                table: "CombatMatches");
        }
    }
}
