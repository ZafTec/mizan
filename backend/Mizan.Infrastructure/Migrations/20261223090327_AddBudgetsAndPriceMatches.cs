using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261223090327_AddBudgetsAndPriceMatches : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "budget",
            table: "shopping_lists",
            type: "numeric(12,2)",
            precision: 12,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "budget_currency",
            table: "shopping_lists",
            type: "character varying(3)",
            maxLength: 3,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "budget_from_plan",
            table: "shopping_lists",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "have_at_home",
            table: "shopping_list_items",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "paid_at",
            table: "shopping_list_items",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "paid_currency",
            table: "shopping_list_items",
            type: "character varying(3)",
            maxLength: 3,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "paid_price",
            table: "shopping_list_items",
            type: "numeric(12,2)",
            precision: 12,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "last_ignored",
            table: "price_sources",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "last_queued",
            table: "price_sources",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "last_stored",
            table: "price_sources",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "auto_matched_at",
            table: "price_source_aliases",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "last_seen_currency",
            table: "price_source_aliases",
            type: "character varying(3)",
            maxLength: 3,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "last_seen_pack",
            table: "price_source_aliases",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "last_seen_quantity",
            table: "price_source_aliases",
            type: "numeric(10,3)",
            precision: 10,
            scale: 3,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "last_seen_unit",
            table: "price_source_aliases",
            type: "character varying(10)",
            maxLength: 10,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "needs_hand",
            table: "price_source_aliases",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "people",
            table: "meal_plans",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "alias_id",
            table: "food_prices",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "food_purchases",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                food_id = table.Column<Guid>(type: "uuid", nullable: false),
                region_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                unit = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                price_per_kg = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                shopping_list_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                paid_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_food_purchases", x => x.id);
                table.ForeignKey(
                    name: "FK_food_purchases_foods_food_id",
                    column: x => x.food_id,
                    principalTable: "foods",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_food_purchases_price_regions_region_code",
                    column: x => x.region_code,
                    principalTable: "price_regions",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_food_purchases_shopping_list_items_shopping_list_item_id",
                    column: x => x.shopping_list_item_id,
                    principalTable: "shopping_list_items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_food_purchases_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.UpdateData(
            table: "price_sources",
            keyColumn: "id",
            keyValue: new Guid("6b1c9d3e-5f0a-4c62-9b7e-0d4a2e8f1c51"),
            columns: new[] { "last_ignored", "last_queued", "last_stored" },
            values: new object[] { null, null, null });

        migrationBuilder.CreateIndex(
            name: "ix_food_prices_alias",
            table: "food_prices",
            column: "alias_id");

        migrationBuilder.CreateIndex(
            name: "IX_food_purchases_food_id",
            table: "food_purchases",
            column: "food_id");

        migrationBuilder.CreateIndex(
            name: "ix_food_purchases_region_food",
            table: "food_purchases",
            columns: new[] { "region_code", "food_id" });

        migrationBuilder.CreateIndex(
            name: "ix_food_purchases_user_region_food_paid",
            table: "food_purchases",
            columns: new[] { "user_id", "region_code", "food_id", "paid_at" });

        migrationBuilder.CreateIndex(
            name: "ux_food_purchases_list_item",
            table: "food_purchases",
            column: "shopping_list_item_id",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_food_prices_price_source_aliases_alias_id",
            table: "food_prices",
            column: "alias_id",
            principalTable: "price_source_aliases",
            principalColumn: "id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_food_prices_price_source_aliases_alias_id",
            table: "food_prices");

        migrationBuilder.DropTable(
            name: "food_purchases");

        migrationBuilder.DropIndex(
            name: "ix_food_prices_alias",
            table: "food_prices");

        migrationBuilder.DropColumn(
            name: "budget",
            table: "shopping_lists");

        migrationBuilder.DropColumn(
            name: "budget_currency",
            table: "shopping_lists");

        migrationBuilder.DropColumn(
            name: "budget_from_plan",
            table: "shopping_lists");

        migrationBuilder.DropColumn(
            name: "have_at_home",
            table: "shopping_list_items");

        migrationBuilder.DropColumn(
            name: "paid_at",
            table: "shopping_list_items");

        migrationBuilder.DropColumn(
            name: "paid_currency",
            table: "shopping_list_items");

        migrationBuilder.DropColumn(
            name: "paid_price",
            table: "shopping_list_items");

        migrationBuilder.DropColumn(
            name: "last_ignored",
            table: "price_sources");

        migrationBuilder.DropColumn(
            name: "last_queued",
            table: "price_sources");

        migrationBuilder.DropColumn(
            name: "last_stored",
            table: "price_sources");

        migrationBuilder.DropColumn(
            name: "auto_matched_at",
            table: "price_source_aliases");

        migrationBuilder.DropColumn(
            name: "last_seen_currency",
            table: "price_source_aliases");

        migrationBuilder.DropColumn(
            name: "last_seen_pack",
            table: "price_source_aliases");

        migrationBuilder.DropColumn(
            name: "last_seen_quantity",
            table: "price_source_aliases");

        migrationBuilder.DropColumn(
            name: "last_seen_unit",
            table: "price_source_aliases");

        migrationBuilder.DropColumn(
            name: "needs_hand",
            table: "price_source_aliases");

        migrationBuilder.DropColumn(
            name: "people",
            table: "meal_plans");

        migrationBuilder.DropColumn(
            name: "alias_id",
            table: "food_prices");
    }
}
