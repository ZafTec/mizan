using Microsoft.EntityFrameworkCore.Migrations;
using Mizan.Infrastructure.Data.Seed;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261230220409_SetKindsAndExerciseGuides : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "kind",
            table: "exercise_sets",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Working");

        migrationBuilder.AddColumn<decimal>(
            name: "rpe",
            table: "exercise_sets",
            type: "numeric(3,1)",
            precision: 3,
            scale: 1,
            nullable: true);

        migrationBuilder.Sql(ExerciseGuides.Sql);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "kind",
            table: "exercise_sets");

        migrationBuilder.DropColumn(
            name: "rpe",
            table: "exercise_sets");
    }
}
