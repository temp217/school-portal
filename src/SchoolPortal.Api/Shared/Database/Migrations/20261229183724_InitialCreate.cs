using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolPortal.Api.Shared.Database.Migrations;

/// <inheritdoc />
public partial class _20261229183724_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FullName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                PasswordHash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                PhotoKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                LastLoginAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Devices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                PushToken = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Platform = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Devices", x => x.Id);
                table.ForeignKey(
                    name: "FK_Devices_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Schools",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                JoinCode = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                Address = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                LogoKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                ProprietorId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Schools", x => x.Id);
                table.ForeignKey(
                    name: "FK_Schools_Users_ProprietorId",
                    column: x => x.ProprietorId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                Action = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Record = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Details = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_AuditLogs_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AuditLogs_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Classes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Arm = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Classes", x => x.Id);
                table.ForeignKey(
                    name: "FK_Classes_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SchoolMembers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                AddedById = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SchoolMembers", x => x.Id);
                table.ForeignKey(
                    name: "FK_SchoolMembers_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SchoolMembers_Users_AddedById",
                    column: x => x.AddedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SchoolMembers_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Subjects",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(31)", maxLength: 31, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Subjects", x => x.Id);
                table.ForeignKey(
                    name: "FK_Subjects_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Terms",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Session = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                Name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                EndsOn = table.Column<DateOnly>(type: "date", nullable: false),
                IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Terms", x => x.Id);
                table.CheckConstraint("CK_Terms_Dates", "\"EndsOn\" > \"StartsOn\"");
                table.ForeignKey(
                    name: "FK_Terms_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Notices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                ClassId = table.Column<Guid>(type: "uuid", nullable: true),
                NeedsReply = table.Column<bool>(type: "boolean", nullable: false),
                SentById = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notices", x => x.Id);
                table.ForeignKey(
                    name: "FK_Notices_Classes_ClassId",
                    column: x => x.ClassId,
                    principalTable: "Classes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Notices_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Notices_Users_SentById",
                    column: x => x.SentById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ClassTeachers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClassId = table.Column<Guid>(type: "uuid", nullable: false),
                TeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                SubjectId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClassTeachers", x => x.Id);
                table.ForeignKey(
                    name: "FK_ClassTeachers_Classes_ClassId",
                    column: x => x.ClassId,
                    principalTable: "Classes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ClassTeachers_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ClassTeachers_Subjects_SubjectId",
                    column: x => x.SubjectId,
                    principalTable: "Subjects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ClassTeachers_Users_TeacherId",
                    column: x => x.TeacherId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ScoreUploads",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ClassId = table.Column<Guid>(type: "uuid", nullable: false),
                TermId = table.Column<Guid>(type: "uuid", nullable: false),
                UploadedById = table.Column<Guid>(type: "uuid", nullable: false),
                SheetCount = table.Column<int>(type: "integer", nullable: false),
                RowsSent = table.Column<int>(type: "integer", nullable: false),
                RowsSkipped = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScoreUploads", x => x.Id);
                table.ForeignKey(
                    name: "FK_ScoreUploads_Classes_ClassId",
                    column: x => x.ClassId,
                    principalTable: "Classes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ScoreUploads_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ScoreUploads_Terms_TermId",
                    column: x => x.TermId,
                    principalTable: "Terms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ScoreUploads_Users_UploadedById",
                    column: x => x.UploadedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Tests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClassId = table.Column<Guid>(type: "uuid", nullable: false),
                SubjectId = table.Column<Guid>(type: "uuid", nullable: false),
                TermId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                MaxScore = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                ScoreUploadId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tests", x => x.Id);
                table.CheckConstraint("CK_Tests_MaxScore", "\"MaxScore\" > 0");
                table.ForeignKey(
                    name: "FK_Tests_Classes_ClassId",
                    column: x => x.ClassId,
                    principalTable: "Classes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Tests_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Tests_ScoreUploads_ScoreUploadId",
                    column: x => x.ScoreUploadId,
                    principalTable: "ScoreUploads",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Tests_Subjects_SubjectId",
                    column: x => x.SubjectId,
                    principalTable: "Subjects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Tests_Terms_TermId",
                    column: x => x.TermId,
                    principalTable: "Terms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Alerts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ParentId = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: true),
                Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Alerts", x => x.Id);
                table.ForeignKey(
                    name: "FK_Alerts_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Alerts_Users_ParentId",
                    column: x => x.ParentId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Attendance",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                ClassId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                MarkedById = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Attendance", x => x.Id);
                table.ForeignKey(
                    name: "FK_Attendance_Classes_ClassId",
                    column: x => x.ClassId,
                    principalTable: "Classes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Attendance_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Attendance_Users_MarkedById",
                    column: x => x.MarkedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Enrolments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                ClassId = table.Column<Guid>(type: "uuid", nullable: false),
                TermId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Enrolments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Enrolments_Classes_ClassId",
                    column: x => x.ClassId,
                    principalTable: "Classes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Enrolments_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Enrolments_Terms_TermId",
                    column: x => x.TermId,
                    principalTable: "Terms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "GateScans",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                Direction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ScannedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ScannedById = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GateScans", x => x.Id);
                table.ForeignKey(
                    name: "FK_GateScans_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_GateScans_Users_ScannedById",
                    column: x => x.ScannedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Invites",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: true),
                InvitedById = table.Column<Guid>(type: "uuid", nullable: false),
                CodeHash = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invites", x => x.Id);
                table.ForeignKey(
                    name: "FK_Invites_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Invites_Users_InvitedById",
                    column: x => x.InvitedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "NoticeReplies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                NoticeId = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                ParentId = table.Column<Guid>(type: "uuid", nullable: false),
                Answer = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NoticeReplies", x => x.Id);
                table.ForeignKey(
                    name: "FK_NoticeReplies_Notices_NoticeId",
                    column: x => x.NoticeId,
                    principalTable: "Notices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_NoticeReplies_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_NoticeReplies_Users_ParentId",
                    column: x => x.ParentId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ResultLines",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TermResultId = table.Column<Guid>(type: "uuid", nullable: false),
                SubjectId = table.Column<Guid>(type: "uuid", nullable: false),
                TestTotal = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                ExamScore = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                Grade = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResultLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_ResultLines_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResultLines_Subjects_SubjectId",
                    column: x => x.SubjectId,
                    principalTable: "Subjects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StudentParents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                ParentId = table.Column<Guid>(type: "uuid", nullable: false),
                Relationship = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CanPickUp = table.Column<bool>(type: "boolean", nullable: false),
                GetsSms = table.Column<bool>(type: "boolean", nullable: false),
                AddedById = table.Column<Guid>(type: "uuid", nullable: false),
                ConsentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StudentParents", x => x.Id);
                table.ForeignKey(
                    name: "FK_StudentParents_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StudentParents_Users_AddedById",
                    column: x => x.AddedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StudentParents_Users_ParentId",
                    column: x => x.ParentId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StudentPhotos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                FileKey = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Caption = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                TakenOn = table.Column<DateOnly>(type: "date", nullable: true),
                UploadedById = table.Column<Guid>(type: "uuid", nullable: false),
                IsHidden = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StudentPhotos", x => x.Id);
                table.ForeignKey(
                    name: "FK_StudentPhotos_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StudentPhotos_Users_UploadedById",
                    column: x => x.UploadedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Students",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AdmissionNo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                FirstName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                LastName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                Gender = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                CardCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                MainPhotoId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Students", x => x.Id);
                table.ForeignKey(
                    name: "FK_Students_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Students_StudentPhotos_MainPhotoId",
                    column: x => x.MainPhotoId,
                    principalTable: "StudentPhotos",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TermResults",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                TermId = table.Column<Guid>(type: "uuid", nullable: false),
                Average = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                TeacherComment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                HeadComment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                ReleasedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TermResults", x => x.Id);
                table.ForeignKey(
                    name: "FK_TermResults_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TermResults_Students_StudentId",
                    column: x => x.StudentId,
                    principalTable: "Students",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TermResults_Terms_TermId",
                    column: x => x.TermId,
                    principalTable: "Terms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TestScores",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TestId = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                Score = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                Comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TestScores", x => x.Id);
                table.CheckConstraint("CK_TestScores_Score", "\"Score\" >= 0");
                table.ForeignKey(
                    name: "FK_TestScores_Schools_SchoolId",
                    column: x => x.SchoolId,
                    principalTable: "Schools",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TestScores_Students_StudentId",
                    column: x => x.StudentId,
                    principalTable: "Students",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TestScores_Tests_TestId",
                    column: x => x.TestId,
                    principalTable: "Tests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Alerts_ParentId_CreatedAt",
            table: "Alerts",
            columns: new[] { "ParentId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Alerts_SchoolId",
            table: "Alerts",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_Alerts_Status_CreatedAt",
            table: "Alerts",
            columns: new[] { "Status", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Alerts_StudentId",
            table: "Alerts",
            column: "StudentId");

        migrationBuilder.CreateIndex(
            name: "IX_Attendance_ClassId_Date",
            table: "Attendance",
            columns: new[] { "ClassId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_Attendance_MarkedById",
            table: "Attendance",
            column: "MarkedById");

        migrationBuilder.CreateIndex(
            name: "IX_Attendance_SchoolId",
            table: "Attendance",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_Attendance_StudentId_Date",
            table: "Attendance",
            columns: new[] { "StudentId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_SchoolId_CreatedAt",
            table: "AuditLogs",
            columns: new[] { "SchoolId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_UserId",
            table: "AuditLogs",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Classes_SchoolId_Name_Arm",
            table: "Classes",
            columns: new[] { "SchoolId", "Name", "Arm" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ClassTeachers_ClassId_TeacherId_SubjectId",
            table: "ClassTeachers",
            columns: new[] { "ClassId", "TeacherId", "SubjectId" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_ClassTeachers_SchoolId",
            table: "ClassTeachers",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_ClassTeachers_SubjectId",
            table: "ClassTeachers",
            column: "SubjectId");

        migrationBuilder.CreateIndex(
            name: "IX_ClassTeachers_TeacherId",
            table: "ClassTeachers",
            column: "TeacherId");

        migrationBuilder.CreateIndex(
            name: "IX_Devices_PushToken",
            table: "Devices",
            column: "PushToken",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Devices_UserId",
            table: "Devices",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Enrolments_ClassId",
            table: "Enrolments",
            column: "ClassId");

        migrationBuilder.CreateIndex(
            name: "IX_Enrolments_SchoolId",
            table: "Enrolments",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_Enrolments_StudentId_TermId",
            table: "Enrolments",
            columns: new[] { "StudentId", "TermId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Enrolments_TermId",
            table: "Enrolments",
            column: "TermId");

        migrationBuilder.CreateIndex(
            name: "IX_GateScans_ScannedById",
            table: "GateScans",
            column: "ScannedById");

        migrationBuilder.CreateIndex(
            name: "IX_GateScans_SchoolId_ScannedAt",
            table: "GateScans",
            columns: new[] { "SchoolId", "ScannedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_GateScans_StudentId_ScannedAt",
            table: "GateScans",
            columns: new[] { "StudentId", "ScannedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Invites_CodeHash",
            table: "Invites",
            column: "CodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Invites_InvitedById",
            table: "Invites",
            column: "InvitedById");

        migrationBuilder.CreateIndex(
            name: "IX_Invites_SchoolId_Phone",
            table: "Invites",
            columns: new[] { "SchoolId", "Phone" });

        migrationBuilder.CreateIndex(
            name: "IX_Invites_StudentId",
            table: "Invites",
            column: "StudentId");

        migrationBuilder.CreateIndex(
            name: "IX_NoticeReplies_NoticeId_StudentId",
            table: "NoticeReplies",
            columns: new[] { "NoticeId", "StudentId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NoticeReplies_ParentId",
            table: "NoticeReplies",
            column: "ParentId");

        migrationBuilder.CreateIndex(
            name: "IX_NoticeReplies_SchoolId",
            table: "NoticeReplies",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_NoticeReplies_StudentId",
            table: "NoticeReplies",
            column: "StudentId");

        migrationBuilder.CreateIndex(
            name: "IX_Notices_ClassId",
            table: "Notices",
            column: "ClassId");

        migrationBuilder.CreateIndex(
            name: "IX_Notices_SchoolId_CreatedAt",
            table: "Notices",
            columns: new[] { "SchoolId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Notices_SentById",
            table: "Notices",
            column: "SentById");

        migrationBuilder.CreateIndex(
            name: "IX_ResultLines_SchoolId",
            table: "ResultLines",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_ResultLines_SubjectId",
            table: "ResultLines",
            column: "SubjectId");

        migrationBuilder.CreateIndex(
            name: "IX_ResultLines_TermResultId_SubjectId",
            table: "ResultLines",
            columns: new[] { "TermResultId", "SubjectId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SchoolMembers_AddedById",
            table: "SchoolMembers",
            column: "AddedById");

        migrationBuilder.CreateIndex(
            name: "IX_SchoolMembers_SchoolId_UserId_Role",
            table: "SchoolMembers",
            columns: new[] { "SchoolId", "UserId", "Role" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SchoolMembers_UserId",
            table: "SchoolMembers",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Schools_JoinCode",
            table: "Schools",
            column: "JoinCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Schools_ProprietorId",
            table: "Schools",
            column: "ProprietorId");

        migrationBuilder.CreateIndex(
            name: "IX_ScoreUploads_ClassId",
            table: "ScoreUploads",
            column: "ClassId");

        migrationBuilder.CreateIndex(
            name: "IX_ScoreUploads_SchoolId",
            table: "ScoreUploads",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_ScoreUploads_TermId",
            table: "ScoreUploads",
            column: "TermId");

        migrationBuilder.CreateIndex(
            name: "IX_ScoreUploads_UploadedById",
            table: "ScoreUploads",
            column: "UploadedById");

        migrationBuilder.CreateIndex(
            name: "IX_StudentParents_AddedById",
            table: "StudentParents",
            column: "AddedById");

        migrationBuilder.CreateIndex(
            name: "IX_StudentParents_ParentId",
            table: "StudentParents",
            column: "ParentId");

        migrationBuilder.CreateIndex(
            name: "IX_StudentParents_SchoolId",
            table: "StudentParents",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_StudentParents_StudentId_ParentId",
            table: "StudentParents",
            columns: new[] { "StudentId", "ParentId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StudentPhotos_SchoolId",
            table: "StudentPhotos",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_StudentPhotos_StudentId",
            table: "StudentPhotos",
            column: "StudentId");

        migrationBuilder.CreateIndex(
            name: "IX_StudentPhotos_UploadedById",
            table: "StudentPhotos",
            column: "UploadedById");

        migrationBuilder.CreateIndex(
            name: "IX_Students_MainPhotoId",
            table: "Students",
            column: "MainPhotoId");

        migrationBuilder.CreateIndex(
            name: "IX_Students_SchoolId_AdmissionNo",
            table: "Students",
            columns: new[] { "SchoolId", "AdmissionNo" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Students_SchoolId_CardCode",
            table: "Students",
            columns: new[] { "SchoolId", "CardCode" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Subjects_SchoolId_Name",
            table: "Subjects",
            columns: new[] { "SchoolId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TermResults_SchoolId",
            table: "TermResults",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_TermResults_StudentId_TermId",
            table: "TermResults",
            columns: new[] { "StudentId", "TermId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TermResults_TermId",
            table: "TermResults",
            column: "TermId");

        migrationBuilder.CreateIndex(
            name: "IX_Terms_OneCurrentPerSchool",
            table: "Terms",
            column: "SchoolId",
            unique: true,
            filter: "\"IsCurrent\"");

        migrationBuilder.CreateIndex(
            name: "IX_Terms_SchoolId_Session_Name",
            table: "Terms",
            columns: new[] { "SchoolId", "Session", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Tests_ClassId_TermId_SubjectId",
            table: "Tests",
            columns: new[] { "ClassId", "TermId", "SubjectId" });

        migrationBuilder.CreateIndex(
            name: "IX_Tests_SchoolId",
            table: "Tests",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_Tests_ScoreUploadId",
            table: "Tests",
            column: "ScoreUploadId");

        migrationBuilder.CreateIndex(
            name: "IX_Tests_SubjectId",
            table: "Tests",
            column: "SubjectId");

        migrationBuilder.CreateIndex(
            name: "IX_Tests_TermId",
            table: "Tests",
            column: "TermId");

        migrationBuilder.CreateIndex(
            name: "IX_TestScores_SchoolId",
            table: "TestScores",
            column: "SchoolId");

        migrationBuilder.CreateIndex(
            name: "IX_TestScores_StudentId",
            table: "TestScores",
            column: "StudentId");

        migrationBuilder.CreateIndex(
            name: "IX_TestScores_TestId_StudentId",
            table: "TestScores",
            columns: new[] { "TestId", "StudentId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_Phone",
            table: "Users",
            column: "Phone",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Alerts_Students_StudentId",
            table: "Alerts",
            column: "StudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Attendance_Students_StudentId",
            table: "Attendance",
            column: "StudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Enrolments_Students_StudentId",
            table: "Enrolments",
            column: "StudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_GateScans_Students_StudentId",
            table: "GateScans",
            column: "StudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Invites_Students_StudentId",
            table: "Invites",
            column: "StudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_NoticeReplies_Students_StudentId",
            table: "NoticeReplies",
            column: "StudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_ResultLines_TermResults_TermResultId",
            table: "ResultLines",
            column: "TermResultId",
            principalTable: "TermResults",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_StudentParents_Students_StudentId",
            table: "StudentParents",
            column: "StudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_StudentPhotos_Students_StudentId",
            table: "StudentPhotos",
            column: "StudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_StudentPhotos_Schools_SchoolId",
            table: "StudentPhotos");

        migrationBuilder.DropForeignKey(
            name: "FK_Students_Schools_SchoolId",
            table: "Students");

        migrationBuilder.DropForeignKey(
            name: "FK_StudentPhotos_Students_StudentId",
            table: "StudentPhotos");

        migrationBuilder.DropTable(
            name: "Alerts");

        migrationBuilder.DropTable(
            name: "Attendance");

        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "ClassTeachers");

        migrationBuilder.DropTable(
            name: "Devices");

        migrationBuilder.DropTable(
            name: "Enrolments");

        migrationBuilder.DropTable(
            name: "GateScans");

        migrationBuilder.DropTable(
            name: "Invites");

        migrationBuilder.DropTable(
            name: "NoticeReplies");

        migrationBuilder.DropTable(
            name: "ResultLines");

        migrationBuilder.DropTable(
            name: "SchoolMembers");

        migrationBuilder.DropTable(
            name: "StudentParents");

        migrationBuilder.DropTable(
            name: "TestScores");

        migrationBuilder.DropTable(
            name: "Notices");

        migrationBuilder.DropTable(
            name: "TermResults");

        migrationBuilder.DropTable(
            name: "Tests");

        migrationBuilder.DropTable(
            name: "ScoreUploads");

        migrationBuilder.DropTable(
            name: "Subjects");

        migrationBuilder.DropTable(
            name: "Classes");

        migrationBuilder.DropTable(
            name: "Terms");

        migrationBuilder.DropTable(
            name: "Schools");

        migrationBuilder.DropTable(
            name: "Students");

        migrationBuilder.DropTable(
            name: "StudentPhotos");

        migrationBuilder.DropTable(
            name: "Users");
    }
}
