using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Aetheris.Combat.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBattle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "combat_battle",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    sector_id = table.Column<long>(type: "bigint", nullable: false),
                    x = table.Column<double>(type: "double precision", nullable: false),
                    y = table.Column<double>(type: "double precision", nullable: false),
                    z = table.Column<double>(type: "double precision", nullable: false),
                    seed = table.Column<long>(type: "bigint", nullable: false),
                    state = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    cycle = table.Column<int>(type: "integer", nullable: false),
                    phase = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    phase_ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_battle", x => x.id);
                    table.CheckConstraint("ck_combat_battle_phase", "phase IN ('deploy','orders','resolve','finished')");
                    table.CheckConstraint("ck_combat_battle_state", "state IN ('active','finished')");
                });

            migrationBuilder.CreateTable(
                name: "combat_field_object",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    battle_id = table.Column<long>(type: "bigint", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    x = table.Column<double>(type: "double precision", nullable: false),
                    y = table.Column<double>(type: "double precision", nullable: false),
                    z = table.Column<double>(type: "double precision", nullable: false),
                    radius = table.Column<double>(type: "double precision", nullable: false),
                    body_ref = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_field_object", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "combat_fleet",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    battle_id = table.Column<long>(type: "bigint", nullable: false),
                    side_id = table.Column<long>(type: "bigint", nullable: false),
                    fleet_id = table.Column<long>(type: "bigint", nullable: false),
                    player_id = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    entered_cycle = table.Column<int>(type: "integer", nullable: false),
                    left_cycle = table.Column<int>(type: "integer", nullable: true),
                    ready = table.Column<bool>(type: "boolean", nullable: false),
                    last_order_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_fleet", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "combat_side",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    battle_id = table.Column<long>(type: "bigint", nullable: false),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    zone_json = table.Column<string>(type: "text", nullable: false),
                    winner = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_side", x => x.id);
                    table.CheckConstraint("ck_combat_side_role", "role IN ('attacker','defender')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_combat_battle_sector_id_state",
                table: "combat_battle",
                columns: new[] { "sector_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_combat_battle_state",
                table: "combat_battle",
                column: "state");

            migrationBuilder.CreateIndex(
                name: "ix_combat_field_object_battle_id",
                table: "combat_field_object",
                column: "battle_id");

            migrationBuilder.CreateIndex(
                name: "ix_combat_fleet_battle_id_fleet_id",
                table: "combat_fleet",
                columns: new[] { "battle_id", "fleet_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_combat_fleet_fleet_id",
                table: "combat_fleet",
                column: "fleet_id");

            migrationBuilder.CreateIndex(
                name: "ix_combat_fleet_player_id",
                table: "combat_fleet",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_combat_side_battle_id",
                table: "combat_side",
                column: "battle_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "combat_battle");

            migrationBuilder.DropTable(
                name: "combat_field_object");

            migrationBuilder.DropTable(
                name: "combat_fleet");

            migrationBuilder.DropTable(
                name: "combat_side");
        }
    }
}
