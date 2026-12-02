using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskManager.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201003249_AddUserManagementAndAuditFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "created_by",
            table: "users",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "email_confirmation_token_expires_at",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "email_confirmation_token_hash",
            table: "users",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "email_confirmed_at",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "modified_at",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "modified_by",
            table: "users",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "photo_key",
            table: "users",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "role",
            table: "users",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "User");

        migrationBuilder.AddColumn<Guid>(
            name: "created_by",
            table: "tasks",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "modified_at",
            table: "tasks",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "modified_by",
            table: "tasks",
            type: "uuid",
            nullable: true);

        // Data fixes written by hand (EF only scaffolds the schema changes).
        // "updated_at" becomes the nullable "modified_at": carry over real modifications only.
        migrationBuilder.Sql("UPDATE tasks SET modified_at = updated_at WHERE updated_at <> created_at;");

        // Accounts that existed before email confirmation was introduced must not be locked out.
        migrationBuilder.Sql("UPDATE users SET email_confirmed_at = created_at WHERE email_confirmed_at IS NULL;");

        migrationBuilder.DropColumn(
            name: "updated_at",
            table: "tasks");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "updated_at",
            table: "tasks",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

        migrationBuilder.Sql("UPDATE tasks SET updated_at = COALESCE(modified_at, created_at);");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "users");

        migrationBuilder.DropColumn(
            name: "email_confirmation_token_expires_at",
            table: "users");

        migrationBuilder.DropColumn(
            name: "email_confirmation_token_hash",
            table: "users");

        migrationBuilder.DropColumn(
            name: "email_confirmed_at",
            table: "users");

        migrationBuilder.DropColumn(
            name: "modified_at",
            table: "users");

        migrationBuilder.DropColumn(
            name: "modified_by",
            table: "users");

        migrationBuilder.DropColumn(
            name: "photo_key",
            table: "users");

        migrationBuilder.DropColumn(
            name: "role",
            table: "users");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "tasks");

        migrationBuilder.DropColumn(
            name: "modified_at",
            table: "tasks");

        migrationBuilder.DropColumn(
            name: "modified_by",
            table: "tasks");

    }
}
