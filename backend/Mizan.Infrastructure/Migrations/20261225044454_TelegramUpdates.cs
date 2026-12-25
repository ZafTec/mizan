using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261225044454_TelegramUpdates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "telegram_updates",
            columns: table => new
            {
                update_id = table.Column<long>(type: "bigint", nullable: false),
                chat_id = table.Column<long>(type: "bigint", nullable: false),
                payload = table.Column<string>(type: "jsonb", nullable: true),
                attempts = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                received_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                held_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_telegram_updates", x => x.update_id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_telegram_updates_received_at",
            table: "telegram_updates",
            column: "received_at");

        migrationBuilder.CreateIndex(
            name: "ix_telegram_updates_waiting",
            table: "telegram_updates",
            columns: new[] { "chat_id", "update_id" },
            filter: "completed_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "telegram_updates");
    }
}
