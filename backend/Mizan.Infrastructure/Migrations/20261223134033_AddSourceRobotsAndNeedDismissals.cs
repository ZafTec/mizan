using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261223134033_AddSourceRobotsAndNeedDismissals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "ignore_robots",
            table: "price_sources",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "admin_need_dismissals",
            columns: table => new
            {
                need_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                failed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                dismissed_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                dismissed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_admin_need_dismissals", x => x.need_key);
            });

        migrationBuilder.UpdateData(
            table: "price_sources",
            keyColumn: "id",
            keyValue: new Guid("6b1c9d3e-5f0a-4c62-9b7e-0d4a2e8f1c51"),
            column: "ignore_robots",
            value: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "admin_need_dismissals");

        migrationBuilder.DropColumn(
            name: "ignore_robots",
            table: "price_sources");
    }
}
