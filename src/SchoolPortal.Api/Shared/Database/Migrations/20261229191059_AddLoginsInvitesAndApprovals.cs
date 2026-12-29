using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolPortal.Api.Shared.Database.Migrations;

/// <inheritdoc />
public partial class _20261229191059_AddLoginsInvitesAndApprovals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Tests_ClassId_TermId_SubjectId",
            table: "Tests");

        migrationBuilder.DropIndex(
            name: "IX_Alerts_SchoolId",
            table: "Alerts");

        migrationBuilder.DropIndex(
            name: "IX_Alerts_Status_CreatedAt",
            table: "Alerts");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ApprovedAt",
            table: "TermResults",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ApprovedById",
            table: "TermResults",
            type: "uuid",
            nullable: true);

        migrationBuilder.AlterColumn<decimal>(
            name: "ExamScore",
            table: "ResultLines",
            type: "numeric(6,2)",
            precision: 6,
            scale: 2,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(6,2)",
            oldPrecision: 6,
            oldScale: 2);

        migrationBuilder.AddColumn<bool>(
            name: "CanPickUp",
            table: "Invites",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CancelledAt",
            table: "Invites",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "EditedAt",
            table: "Invites",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "FullName",
            table: "Invites",
            type: "character varying(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "Relationship",
            table: "Invites",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "NextAttemptAt",
            table: "Alerts",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.CreateTable(
            name: "RefreshTokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: true),
                SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_RefreshTokens_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RegisterConfirmations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClassId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ConfirmedById = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RegisterConfirmations", x => x.Id);
                table.ForeignKey(
                    name: "FK_RegisterConfirmations_Classes_ClassId",
                    column: x => x.ClassId,
                    principalTable: "Classes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RegisterConfirmations_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RegisterConfirmations_Users_ConfirmedById",
                    column: x => x.ConfirmedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Tests_ClassId_TermId_SubjectId_Title",
            table: "Tests",
            columns: new[] { "ClassId", "TermId", "SubjectId", "Title" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TermResults_ApprovedById",
            table: "TermResults",
            column: "ApprovedById");

        migrationBuilder.CreateIndex(
            name: "IX_SchoolMembers_OneTeacherSchool",
            table: "SchoolMembers",
            column: "UserId",
            unique: true,
            filter: "\"Role\" = 'Teacher' AND \"Status\" <> 'Removed'");

        migrationBuilder.CreateIndex(
            name: "IX_Alerts_SchoolId_Status_NextAttemptAt",
            table: "Alerts",
            columns: new[] { "SchoolId", "Status", "NextAttemptAt" });

        migrationBuilder.CreateIndex(
            name: "IX_RefreshTokens_SessionId",
            table: "RefreshTokens",
            column: "SessionId");

        migrationBuilder.CreateIndex(
            name: "IX_RefreshTokens_TokenHash",
            table: "RefreshTokens",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RefreshTokens_UserId",
            table: "RefreshTokens",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_RegisterConfirmations_ClassId_Date",
            table: "RegisterConfirmations",
            columns: new[] { "ClassId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RegisterConfirmations_ConfirmedById",
            table: "RegisterConfirmations",
            column: "ConfirmedById");

        migrationBuilder.CreateIndex(
            name: "IX_RegisterConfirmations_SchoolId",
            table: "RegisterConfirmations",
            column: "SchoolId");

        migrationBuilder.AddForeignKey(
            name: "FK_TermResults_Users_ApprovedById",
            table: "TermResults",
            column: "ApprovedById",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_TermResults_Users_ApprovedById",
            table: "TermResults");

        migrationBuilder.DropTable(
            name: "RefreshTokens");

        migrationBuilder.DropTable(
            name: "RegisterConfirmations");

        migrationBuilder.DropIndex(
            name: "IX_Tests_ClassId_TermId_SubjectId_Title",
            table: "Tests");

        migrationBuilder.DropIndex(
            name: "IX_TermResults_ApprovedById",
            table: "TermResults");

        migrationBuilder.DropIndex(
            name: "IX_SchoolMembers_OneTeacherSchool",
            table: "SchoolMembers");

        migrationBuilder.DropIndex(
            name: "IX_Alerts_SchoolId_Status_NextAttemptAt",
            table: "Alerts");

        migrationBuilder.DropColumn(
            name: "ApprovedAt",
            table: "TermResults");

        migrationBuilder.DropColumn(
            name: "ApprovedById",
            table: "TermResults");

        migrationBuilder.DropColumn(
            name: "CanPickUp",
            table: "Invites");

        migrationBuilder.DropColumn(
            name: "CancelledAt",
            table: "Invites");

        migrationBuilder.DropColumn(
            name: "EditedAt",
            table: "Invites");

        migrationBuilder.DropColumn(
            name: "FullName",
            table: "Invites");

        migrationBuilder.DropColumn(
            name: "Relationship",
            table: "Invites");

        migrationBuilder.DropColumn(
            name: "NextAttemptAt",
            table: "Alerts");

        migrationBuilder.AlterColumn<decimal>(
            name: "ExamScore",
            table: "ResultLines",
            type: "numeric(6,2)",
            precision: 6,
            scale: 2,
            nullable: false,
            defaultValue: 0m,
            oldClrType: typeof(decimal),
            oldType: "numeric(6,2)",
            oldPrecision: 6,
            oldScale: 2,
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Tests_ClassId_TermId_SubjectId",
            table: "Tests",
            columns: new[] { "ClassId", "TermId", "SubjectId" });

        migrationBuilder.CreateIndex(
            name: "IX_Alerts_SchoolId",
            table: "Alerts",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_Alerts_Status_CreatedAt",
            table: "Alerts",
            columns: new[] { "Status", "CreatedAt" });
    }
}
