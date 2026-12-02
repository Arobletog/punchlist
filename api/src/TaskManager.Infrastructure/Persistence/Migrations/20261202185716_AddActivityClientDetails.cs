using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskManager.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202185716_AddActivityClientDetails : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "browser",
            table: "activity_log",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "country_code",
            table: "activity_log",
            type: "character varying(2)",
            maxLength: 2,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "device_type",
            table: "activity_log",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ip_address",
            table: "activity_log",
            type: "character varying(45)",
            maxLength: 45,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "operating_system",
            table: "activity_log",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "user_agent",
            table: "activity_log",
            type: "character varying(512)",
            maxLength: 512,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "browser",
            table: "activity_log");

        migrationBuilder.DropColumn(
            name: "country_code",
            table: "activity_log");

        migrationBuilder.DropColumn(
            name: "device_type",
            table: "activity_log");

        migrationBuilder.DropColumn(
            name: "ip_address",
            table: "activity_log");

        migrationBuilder.DropColumn(
            name: "operating_system",
            table: "activity_log");

        migrationBuilder.DropColumn(
            name: "user_agent",
            table: "activity_log");
    }
}
