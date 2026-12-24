using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261224185840_RecipeSources : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        RecipeSourceMotion.Before(migrationBuilder);

        migrationBuilder.DropColumn(
            name: "source_url",
            table: "recipes");

        migrationBuilder.CreateTable(
            name: "recipe_sources",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                recipe_id = table.Column<Guid>(type: "uuid", nullable: false),
                url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_recipe_sources", x => x.id);
                table.ForeignKey(
                    name: "FK_recipe_sources_recipes_recipe_id",
                    column: x => x.recipe_id,
                    principalTable: "recipes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_recipe_sources_recipe_id",
            table: "recipe_sources",
            column: "recipe_id");

        RecipeSourceMotion.After(migrationBuilder);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        RecipeSourceMotion.BeforeDown(migrationBuilder);

        migrationBuilder.DropTable(
            name: "recipe_sources");

        migrationBuilder.AddColumn<string>(
            name: "source_url",
            table: "recipes",
            type: "text",
            nullable: true);

        RecipeSourceMotion.AfterDown(migrationBuilder);
    }
}
