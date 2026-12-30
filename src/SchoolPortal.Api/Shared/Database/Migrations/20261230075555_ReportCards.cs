using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolPortal.Api.Shared.Database.Migrations;

/// <inheritdoc />
public partial class _20261230075555_ReportCards : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Behaviour",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TermResultId = table.Column<Guid>(type: "uuid", nullable: false),
                Trait = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Rating = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Behaviour", x => x.Id);
                table.CheckConstraint("CK_Behaviour_Rating", "\"Rating\" BETWEEN 1 AND 5");
                table.ForeignKey(
                    name: "FK_Behaviour_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Behaviour_TermResults_TermResultId",
                    column: x => x.TermResultId,
                    principalTable: "TermResults",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ReportTemplates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Html = table.Column<string>(type: "text", maxLength: 1048576, nullable: false),
                UploadedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReportTemplates", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReportTemplates_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Behaviour_SchoolId",
            table: "Behaviour",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_Behaviour_TermResultId_Trait",
            table: "Behaviour",
            columns: new[] { "TermResultId", "Trait" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReportTemplates_SchoolId",
            table: "ReportTemplates",
            column: "SchoolId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Behaviour");

        migrationBuilder.DropTable(
            name: "ReportTemplates");
    }
}
