using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Aetheris.Fleet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCombatFlightFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "intercept",
                table: "flight_plan",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "fleet_attack_watch",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    attacker_fleet_id = table.Column<long>(type: "bigint", nullable: false),
                    target_fleet_id = table.Column<long>(type: "bigint", nullable: false),
                    flight_plan_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fleet_attack_watch", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "player_protection",
                columns: table => new
                {
                    player_id = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    protected_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_player_protection", x => x.player_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_fleet_attack_watch_attacker_fleet_id_target_fleet_id",
                table: "fleet_attack_watch",
                columns: new[] { "attacker_fleet_id", "target_fleet_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_fleet_attack_watch_target_fleet_id",
                table: "fleet_attack_watch",
                column: "target_fleet_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fleet_attack_watch");

            migrationBuilder.DropTable(
                name: "player_protection");

            migrationBuilder.DropColumn(
                name: "intercept",
                table: "flight_plan");
        }
    }
}
