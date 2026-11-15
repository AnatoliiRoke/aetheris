using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Aetheris.Fleet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddShipCombatState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "shipyard_order",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "build");

            migrationBuilder.AddColumn<long>(
                name: "repair_ship_id",
                table: "shipyard_order",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "armor_points",
                table: "ship",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "hull_points",
                table: "ship",
                type: "double precision",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_shipyard_order_repair_ship_id",
                table: "shipyard_order",
                column: "repair_ship_id",
                unique: true,
                filter: "repair_ship_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_shipyard_order_kind",
                table: "shipyard_order",
                sql: "kind IN ('build', 'repair')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_shipyard_order_repair_ship",
                table: "shipyard_order",
                sql: "(kind = 'repair') = (repair_ship_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ship_armor_points",
                table: "ship",
                sql: "armor_points IS NULL OR armor_points >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ship_hull_points",
                table: "ship",
                sql: "hull_points IS NULL OR hull_points >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_shipyard_order_repair_ship_id",
                table: "shipyard_order");

            migrationBuilder.DropCheckConstraint(
                name: "ck_shipyard_order_kind",
                table: "shipyard_order");

            migrationBuilder.DropCheckConstraint(
                name: "ck_shipyard_order_repair_ship",
                table: "shipyard_order");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ship_armor_points",
                table: "ship");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ship_hull_points",
                table: "ship");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "shipyard_order");

            migrationBuilder.DropColumn(
                name: "repair_ship_id",
                table: "shipyard_order");

            migrationBuilder.DropColumn(
                name: "armor_points",
                table: "ship");

            migrationBuilder.DropColumn(
                name: "hull_points",
                table: "ship");
        }
    }
}
