using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChessLab.Data.Migrations
{
    public partial class AddPlayerRatings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRated",
                table: "GameRecords",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RatingPool",
                table: "GameRecords",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RatingBefore",
                table: "GameRecordPlayers",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RatingDelta",
                table: "GameRecordPlayers",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PlayerRatings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Pool = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Rating = table.Column<double>(type: "double precision", nullable: false),
                    Deviation = table.Column<double>(type: "double precision", nullable: false),
                    Volatility = table.Column<double>(type: "double precision", nullable: false),
                    Games = table.Column<int>(type: "integer", nullable: false),
                    Wins = table.Column<int>(type: "integer", nullable: false),
                    Losses = table.Column<int>(type: "integer", nullable: false),
                    Draws = table.Column<int>(type: "integer", nullable: false),
                    LastPlayedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerRatings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerRatings_Kind_Pool_Rating",
                table: "PlayerRatings",
                columns: new[] { "Kind", "Pool", "Rating" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerRatings_UserId_Kind_Pool",
                table: "PlayerRatings",
                columns: new[] { "UserId", "Kind", "Pool" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerRatings");

            migrationBuilder.DropColumn(
                name: "IsRated",
                table: "GameRecords");

            migrationBuilder.DropColumn(
                name: "RatingPool",
                table: "GameRecords");

            migrationBuilder.DropColumn(
                name: "RatingBefore",
                table: "GameRecordPlayers");

            migrationBuilder.DropColumn(
                name: "RatingDelta",
                table: "GameRecordPlayers");
        }
    }
}
