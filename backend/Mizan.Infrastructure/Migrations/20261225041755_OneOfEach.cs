using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261225041755_OneOfEach : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        OneOfEachMotion.Before(migrationBuilder);

        migrationBuilder.CreateIndex(
            name: "ux_body_measurements_user_date",
            table: "body_measurements",
            columns: new[] { "user_id", "measurement_date" },
            unique: true);

        OneOfEachMotion.After(migrationBuilder);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        OneOfEachMotion.BeforeDown(migrationBuilder);

        migrationBuilder.DropIndex(
            name: "ux_body_measurements_user_date",
            table: "body_measurements");
    }
}
