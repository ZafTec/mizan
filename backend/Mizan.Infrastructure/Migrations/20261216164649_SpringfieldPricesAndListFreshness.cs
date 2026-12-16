using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261216164649_SpringfieldPricesAndListFreshness : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "added_by_hand",
            table: "shopping_list_items",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "entries_changed_at",
            table: "meal_plans",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.InsertData(
            table: "price_regions",
            columns: new[] { "code", "created_at", "currency", "enabled", "name" },
            values: new object[] { "US-SGF", new DateTime(2026, 12, 16, 0, 0, 0, 0, DateTimeKind.Utc), "USD", true, "Springfield, Missouri" });

        migrationBuilder.InsertData(
            table: "price_sources",
            columns: new[] { "id", "created_at", "enabled", "kind", "last_error", "last_run_at", "last_status", "name", "region_code", "schedule", "scraper_key", "updated_at", "url" },
            values: new object[] { new Guid("6b1c9d3e-5f0a-4c62-9b7e-0d4a2e8f1c51"), new DateTime(2026, 12, 16, 0, 0, 0, 0, DateTimeKind.Utc), true, "Scraper", null, null, null, "BLS average prices, Midwest cities", "US-SGF", "0 15 20 * *", "bls", new DateTime(2026, 12, 16, 0, 0, 0, 0, DateTimeKind.Utc), "https://api.bls.gov/publicAPI/v1/timeseries/data/?area=0200" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "price_sources",
            keyColumn: "id",
            keyValue: new Guid("6b1c9d3e-5f0a-4c62-9b7e-0d4a2e8f1c51"));

        migrationBuilder.DeleteData(
            table: "price_regions",
            keyColumn: "code",
            keyValue: "US-SGF");

        migrationBuilder.DropColumn(
            name: "added_by_hand",
            table: "shopping_list_items");

        migrationBuilder.DropColumn(
            name: "entries_changed_at",
            table: "meal_plans");
    }
}
