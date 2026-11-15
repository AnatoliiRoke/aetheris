using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Aetheris.Combat.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddScenarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "formation_squadron_id",
                table: "combat_squadron",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "combat_scenario",
                columns: table => new
                {
                    fleet_id = table.Column<long>(type: "bigint", nullable: false),
                    template_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    last_check_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_scenario", x => x.fleet_id);
                });

            migrationBuilder.CreateTable(
                name: "scenario_action",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    logic_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    description_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    image_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scenario_action", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "scenario_condition",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    logic_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    description_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    image_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scenario_condition", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "scenario_template",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    logic_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    description_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    image_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scenario_template", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "combat_scenario_rule",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    fleet_id = table.Column<long>(type: "bigint", nullable: false),
                    position = table.Column<short>(type: "smallint", nullable: false),
                    condition_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    @operator = table.Column<string>(name: "operator", type: "character varying(2)", maxLength: 2, nullable: false),
                    value = table.Column<double>(type: "double precision", nullable: false),
                    action_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    action_params_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_combat_scenario_rule", x => x.id);
                    table.CheckConstraint("ck_combat_scenario_rule_operator", "operator IN ('<','<=','>','>=','=')");
                    table.ForeignKey(
                        name: "fk_combat_scenario_rule_combat_scenario_fleet_id",
                        column: x => x.fleet_id,
                        principalTable: "combat_scenario",
                        principalColumn: "fleet_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "scenario_template_rule",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    template_id = table.Column<int>(type: "integer", nullable: false),
                    position = table.Column<short>(type: "smallint", nullable: false),
                    condition_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    @operator = table.Column<string>(name: "operator", type: "character varying(2)", maxLength: 2, nullable: false),
                    value = table.Column<double>(type: "double precision", nullable: false),
                    action_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    action_params_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scenario_template_rule", x => x.id);
                    table.CheckConstraint("ck_scenario_template_rule_operator", "operator IN ('<','<=','>','>=','=')");
                    table.ForeignKey(
                        name: "fk_scenario_template_rule_scenario_template_template_id",
                        column: x => x.template_id,
                        principalTable: "scenario_template",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_combat_scenario_rule_fleet_id",
                table: "combat_scenario_rule",
                column: "fleet_id");

            migrationBuilder.CreateIndex(
                name: "ix_combat_scenario_rule_fleet_id_position",
                table: "combat_scenario_rule",
                columns: new[] { "fleet_id", "position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenario_action_code",
                table: "scenario_action",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenario_action_logic_code",
                table: "scenario_action",
                column: "logic_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenario_condition_code",
                table: "scenario_condition",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenario_condition_logic_code",
                table: "scenario_condition",
                column: "logic_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenario_template_code",
                table: "scenario_template",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenario_template_logic_code",
                table: "scenario_template",
                column: "logic_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenario_template_rule_template_id_position",
                table: "scenario_template_rule",
                columns: new[] { "template_id", "position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "combat_scenario_rule");

            migrationBuilder.DropTable(
                name: "scenario_action");

            migrationBuilder.DropTable(
                name: "scenario_condition");

            migrationBuilder.DropTable(
                name: "scenario_template_rule");

            migrationBuilder.DropTable(
                name: "combat_scenario");

            migrationBuilder.DropTable(
                name: "scenario_template");

            migrationBuilder.DropColumn(
                name: "formation_squadron_id",
                table: "combat_squadron");
        }
    }
}
