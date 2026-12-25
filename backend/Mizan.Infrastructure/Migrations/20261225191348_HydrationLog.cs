using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261225191348_HydrationLog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "water_target_ml",
            table: "users",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "drink_entries",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                diary_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                entry_date = table.Column<DateOnly>(type: "date", nullable: false),
                name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                volume_ml = table.Column<int>(type: "integer", nullable: false),
                logged_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_drink_entries", x => x.id);
                table.ForeignKey(
                    name: "FK_drink_entries_food_diary_entries_diary_entry_id",
                    column: x => x.diary_entry_id,
                    principalTable: "food_diary_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_drink_entries_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_drink_entries_diary_entry_id",
            table: "drink_entries",
            column: "diary_entry_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_drink_entries_user_id_entry_date",
            table: "drink_entries",
            columns: new[] { "user_id", "entry_date" });

        migrationBuilder.CreateIndex(
            name: "IX_drink_entries_user_id_updated_at",
            table: "drink_entries",
            columns: new[] { "user_id", "updated_at" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "drink_entries");

        migrationBuilder.DropColumn(
            name: "water_target_ml",
            table: "users");
    }
}
