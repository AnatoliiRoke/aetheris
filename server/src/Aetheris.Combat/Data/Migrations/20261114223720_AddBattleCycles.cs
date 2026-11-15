using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Aetheris.Combat.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBattleCycles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "approach_bearing",
                table: "combat_fleet",
                type: "double precision",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "combat_order",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    battle_id = table.Column<long>(type: "bigint", nullable: false),
                    cycle = table.Column<int>(type: "integer", nullable: false),
                    squadron_id = table.Column<long>(type: "bigint", nullable: false),
                    order_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    player_id = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_order", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "combat_segment",
                columns: table => new
                {
                    battle_id = table.Column<long>(type: "bigint", nullable: false),
                    cycle = table.Column<int>(type: "integer", nullable: false),
                    tracks_json = table.Column<string>(type: "jsonb", nullable: false),
                    log_json = table.Column<string>(type: "jsonb", nullable: false),
                    outcome = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_segment", x => new { x.battle_id, x.cycle });
                });

            migrationBuilder.CreateTable(
                name: "combat_ship_hold",
                columns: table => new
                {
                    battle_id = table.Column<long>(type: "bigint", nullable: false),
                    ship_id = table.Column<long>(type: "bigint", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    part_type_id = table.Column<int>(type: "integer", nullable: false),
                    quantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_ship_hold", x => new { x.battle_id, x.ship_id, x.kind, x.part_type_id });
                });

            migrationBuilder.CreateTable(
                name: "combat_squadron",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    battle_id = table.Column<long>(type: "bigint", nullable: false),
                    side_id = table.Column<long>(type: "bigint", nullable: false),
                    fleet_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    behavior_code = table.Column<string>(type: "text", nullable: false),
                    target_rule_code = table.Column<string>(type: "text", nullable: false),
                    deploy_x = table.Column<float>(type: "real", nullable: false),
                    deploy_y = table.Column<float>(type: "real", nullable: false),
                    ship_ids = table.Column<long[]>(type: "bigint[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_squadron", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "combat_state",
                columns: table => new
                {
                    battle_id = table.Column<long>(type: "bigint", nullable: false),
                    cycle = table.Column<int>(type: "integer", nullable: false),
                    state_compressed = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_state", x => new { x.battle_id, x.cycle });
                });

            migrationBuilder.CreateIndex(
                name: "ix_combat_order_battle_id_cycle_squadron_id",
                table: "combat_order",
                columns: new[] { "battle_id", "cycle", "squadron_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_combat_squadron_battle_id",
                table: "combat_squadron",
                column: "battle_id");

            migrationBuilder.CreateIndex(
                name: "ix_combat_squadron_fleet_id",
                table: "combat_squadron",
                column: "fleet_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "combat_order");

            migrationBuilder.DropTable(
                name: "combat_segment");

            migrationBuilder.DropTable(
                name: "combat_ship_hold");

            migrationBuilder.DropTable(
                name: "combat_squadron");

            migrationBuilder.DropTable(
                name: "combat_state");

            migrationBuilder.DropColumn(
                name: "approach_bearing",
                table: "combat_fleet");
        }
    }
}
