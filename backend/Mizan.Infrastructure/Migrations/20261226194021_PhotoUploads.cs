using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261226194021_PhotoUploads : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "photo_uploads",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                uploaded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                storage_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_photo_uploads", x => x.id);
                table.ForeignKey(
                    name: "FK_photo_uploads_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_photo_uploads_token_hash",
            table: "photo_uploads",
            column: "token_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_photo_uploads_user_id_created_at",
            table: "photo_uploads",
            columns: new[] { "user_id", "created_at" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "photo_uploads");
    }
}
