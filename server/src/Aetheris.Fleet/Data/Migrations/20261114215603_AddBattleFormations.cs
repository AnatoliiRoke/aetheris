using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Aetheris.Fleet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBattleFormations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fleet_battle_formation",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    fleet_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    position = table.Column<short>(type: "smallint", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fleet_battle_formation", x => x.id);
                    table.CheckConstraint("ck_fleet_battle_formation_position", "position >= 1");
                    table.ForeignKey(
                        name: "fk_fleet_battle_formation_fleet_fleet_id",
                        column: x => x.fleet_id,
                        principalTable: "fleet",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "fleet_battle_squadron",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    formation_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    position = table.Column<short>(type: "smallint", nullable: false),
                    behavior_code = table.Column<string>(type: "text", nullable: false),
                    target_rule_code = table.Column<string>(type: "text", nullable: false),
                    deploy_x = table.Column<float>(type: "real", nullable: false),
                    deploy_y = table.Column<float>(type: "real", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fleet_battle_squadron", x => x.id);
                    table.CheckConstraint("ck_fleet_battle_squadron_deploy", "deploy_x >= 0 AND deploy_x <= 1 AND deploy_y >= 0 AND deploy_y <= 1");
                    table.ForeignKey(
                        name: "fk_fleet_battle_squadron_fleet_battle_formation_formation_id",
                        column: x => x.formation_id,
                        principalTable: "fleet_battle_formation",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "fleet_battle_hold_share",
                columns: table => new
                {
                    squadron_id = table.Column<long>(type: "bigint", nullable: false),
                    cargo_kind = table.Column<string>(type: "text", nullable: false),
                    part_type_id = table.Column<int>(type: "integer", nullable: false),
                    share = table.Column<float>(type: "real", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fleet_battle_hold_share", x => new { x.squadron_id, x.cargo_kind, x.part_type_id });
                    table.CheckConstraint("ck_fleet_battle_hold_share_share", "share >= 0 AND share <= 1");
                    table.ForeignKey(
                        name: "fk_fleet_battle_hold_share_fleet_battle_squadron_squadron_id",
                        column: x => x.squadron_id,
                        principalTable: "fleet_battle_squadron",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "fleet_battle_squadron_ship",
                columns: table => new
                {
                    squadron_id = table.Column<long>(type: "bigint", nullable: false),
                    ship_id = table.Column<long>(type: "bigint", nullable: false),
                    formation_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fleet_battle_squadron_ship", x => new { x.squadron_id, x.ship_id });
                    table.ForeignKey(
                        name: "fk_fleet_battle_squadron_ship_fleet_battle_squadron_squadron_id",
                        column: x => x.squadron_id,
                        principalTable: "fleet_battle_squadron",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_fleet_battle_squadron_ship_ship_ship_id",
                        column: x => x.ship_id,
                        principalTable: "ship",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_fleet_battle_formation_fleet_id_position",
                table: "fleet_battle_formation",
                columns: new[] { "fleet_id", "position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_fleet_battle_formation_default",
                table: "fleet_battle_formation",
                column: "fleet_id",
                unique: true,
                filter: "is_default");

            migrationBuilder.CreateIndex(
                name: "ix_fleet_battle_squadron_formation_id_position",
                table: "fleet_battle_squadron",
                columns: new[] { "formation_id", "position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_fleet_battle_squadron_ship_formation_id_ship_id",
                table: "fleet_battle_squadron_ship",
                columns: new[] { "formation_id", "ship_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_fleet_battle_squadron_ship_ship_id",
                table: "fleet_battle_squadron_ship",
                column: "ship_id");

            // The formations of the fleets that exist are data, so the start of the server writes them
            // (FleetBootstrapService).
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fleet_battle_hold_share");

            migrationBuilder.DropTable(
                name: "fleet_battle_squadron_ship");

            migrationBuilder.DropTable(
                name: "fleet_battle_squadron");

            migrationBuilder.DropTable(
                name: "fleet_battle_formation");
        }
    }
}
