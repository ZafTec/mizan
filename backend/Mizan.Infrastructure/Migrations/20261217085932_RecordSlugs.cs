using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mizan.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261217085932_RecordSlugs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "users",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "shopping_lists",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "recipes",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "notification_schedules",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "meal_plans",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "households",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "foods",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "email_messages",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "contact_submissions",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "ai_chat_threads",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "slug",
            table: "achievements",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            defaultValue: "");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000001"),
            column: "slug",
            value: "first-meal");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000002"),
            column: "slug",
            value: "getting-started");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000003"),
            column: "slug",
            value: "century-club");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000004"),
            column: "slug",
            value: "half-grand");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000005"),
            column: "slug",
            value: "three-day-runner");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000006"),
            column: "slug",
            value: "one-week-warrior");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000007"),
            column: "slug",
            value: "two-week-titan");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000008"),
            column: "slug",
            value: "monthly-master");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000009"),
            column: "slug",
            value: "quarter-year-habit");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000010"),
            column: "slug",
            value: "first-rep");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000011"),
            column: "slug",
            value: "gym-regular");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000012"),
            column: "slug",
            value: "iron-habit");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000013"),
            column: "slug",
            value: "workout-week");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000014"),
            column: "slug",
            value: "baseline-set");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000015"),
            column: "slug",
            value: "body-tracker");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000016"),
            column: "slug",
            value: "kitchen-opener");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000017"),
            column: "slug",
            value: "chef-s-shelf");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000018"),
            column: "slug",
            value: "bronze-badge");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000019"),
            column: "slug",
            value: "silver-badge");

        migrationBuilder.UpdateData(
            table: "achievements",
            keyColumn: "id",
            keyValue: new Guid("ac000000-0000-0000-0000-000000000020"),
            column: "slug",
            value: "gold-badge");

        migrationBuilder.CreateIndex(
            name: "IX_users_slug",
            table: "users",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_shopping_lists_slug",
            table: "shopping_lists",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_recipes_slug",
            table: "recipes",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_notification_schedules_slug",
            table: "notification_schedules",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_meal_plans_slug",
            table: "meal_plans",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_households_slug",
            table: "households",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_foods_slug",
            table: "foods",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_email_messages_slug",
            table: "email_messages",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_contact_submissions_slug",
            table: "contact_submissions",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_ai_chat_threads_slug",
            table: "ai_chat_threads",
            column: "slug",
            unique: true,
            filter: "slug <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_achievements_slug",
            table: "achievements",
            column: "slug",
            unique: true,
            filter: "slug <> ''");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_users_slug",
            table: "users");

        migrationBuilder.DropIndex(
            name: "IX_shopping_lists_slug",
            table: "shopping_lists");

        migrationBuilder.DropIndex(
            name: "IX_recipes_slug",
            table: "recipes");

        migrationBuilder.DropIndex(
            name: "IX_notification_schedules_slug",
            table: "notification_schedules");

        migrationBuilder.DropIndex(
            name: "IX_meal_plans_slug",
            table: "meal_plans");

        migrationBuilder.DropIndex(
            name: "IX_households_slug",
            table: "households");

        migrationBuilder.DropIndex(
            name: "IX_foods_slug",
            table: "foods");

        migrationBuilder.DropIndex(
            name: "IX_email_messages_slug",
            table: "email_messages");

        migrationBuilder.DropIndex(
            name: "IX_contact_submissions_slug",
            table: "contact_submissions");

        migrationBuilder.DropIndex(
            name: "IX_ai_chat_threads_slug",
            table: "ai_chat_threads");

        migrationBuilder.DropIndex(
            name: "IX_achievements_slug",
            table: "achievements");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "users");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "shopping_lists");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "recipes");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "notification_schedules");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "meal_plans");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "households");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "foods");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "email_messages");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "contact_submissions");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "ai_chat_threads");

        migrationBuilder.DropColumn(
            name: "slug",
            table: "achievements");
    }
}
