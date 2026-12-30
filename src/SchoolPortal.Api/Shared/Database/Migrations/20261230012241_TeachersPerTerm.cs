using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolPortal.Api.Shared.Database.Migrations;

/// <inheritdoc />
public partial class _20261230012241_TeachersPerTerm : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ClassTeachers_ClassId_TeacherId_SubjectId",
            table: "ClassTeachers");

        migrationBuilder.AddColumn<Guid>(
            name: "TermId",
            table: "ClassTeachers",
            type: "uuid",
            nullable: true);

        // Teachers so far belong to the current term, or to the newest one when no term is current.
        // A school with teachers in classes but no term at all stops the migration. Add a term for it first.
        migrationBuilder.Sql("""
            UPDATE "ClassTeachers" AS row SET "TermId" = (
                SELECT term."Id" FROM "Terms" AS term WHERE term."SchoolId" = row."SchoolId"
                ORDER BY term."IsCurrent" DESC, term."StartsOn" DESC LIMIT 1);
            """);

        migrationBuilder.AlterColumn<Guid>(
            name: "TermId",
            table: "ClassTeachers",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_ClassTeachers_ClassId_TermId_TeacherId_SubjectId",
            table: "ClassTeachers",
            columns: new[] { "ClassId", "TermId", "TeacherId", "SubjectId" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_ClassTeachers_TermId",
            table: "ClassTeachers",
            column: "TermId");

        migrationBuilder.AddForeignKey(
            name: "FK_ClassTeachers_Terms_TermId",
            table: "ClassTeachers",
            column: "TermId",
            principalTable: "Terms",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Without terms, only the teachers of the current term can be kept.
        migrationBuilder.Sql("""
            DELETE FROM "ClassTeachers" AS row USING "Terms" AS term
            WHERE term."Id" = row."TermId" AND NOT term."IsCurrent";
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_ClassTeachers_Terms_TermId",
            table: "ClassTeachers");

        migrationBuilder.DropIndex(
            name: "IX_ClassTeachers_ClassId_TermId_TeacherId_SubjectId",
            table: "ClassTeachers");

        migrationBuilder.DropIndex(
            name: "IX_ClassTeachers_TermId",
            table: "ClassTeachers");

        migrationBuilder.DropColumn(
            name: "TermId",
            table: "ClassTeachers");

        migrationBuilder.CreateIndex(
            name: "IX_ClassTeachers_ClassId_TeacherId_SubjectId",
            table: "ClassTeachers",
            columns: new[] { "ClassId", "TeacherId", "SubjectId" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);
    }
}
