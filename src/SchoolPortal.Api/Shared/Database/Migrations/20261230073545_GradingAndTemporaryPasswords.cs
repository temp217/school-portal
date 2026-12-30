using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolPortal.Api.Shared.Database.Migrations;

/// <inheritdoc />
public partial class _20261230073545_GradingAndTemporaryPasswords : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "TemporaryPasswordUntil",
            table: "Users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TestPart",
            table: "TermResults",
            type: "integer",
            nullable: false,
            defaultValue: 40);

        migrationBuilder.AddColumn<string>(
            name: "Grading",
            table: "Schools",
            type: "jsonb",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TemporaryPasswordUntil",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "TestPart",
            table: "TermResults");

        migrationBuilder.DropColumn(
            name: "Grading",
            table: "Schools");
    }
}
