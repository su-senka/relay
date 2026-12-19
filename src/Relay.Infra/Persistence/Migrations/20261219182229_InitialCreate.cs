using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.SqlServer.Types;

#nullable disable

namespace Relay.Infra.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261219182229_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AssignmentChangeLog",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AssignmentId = table.Column<int>(type: "int", nullable: false),
                CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ActorGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
                IsSystemGenerated = table.Column<bool>(type: "bit", nullable: false),
                Note = table.Column<string>(type: "nvarchar(max)", maxLength: 10000, nullable: true),
                Fields = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentChangeLog", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Departments",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<int>(type: "int", nullable: false),
                DepartmentName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Abbreviation = table.Column<string>(type: "nvarchar(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Departments", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Outbox",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                Type = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Payload = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Attempts = table.Column<int>(type: "int", nullable: false),
                Error = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                NotBeforeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CoalesceKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Outbox", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Tags",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tags", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WopiLocks",
            columns: table => new
            {
                AttachmentId = table.Column<int>(type: "int", nullable: false),
                LockId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WopiLocks", x => x.AttachmentId);
            });

        migrationBuilder.CreateTable(
            name: "Categories",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                Name = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categories", x => x.Id);
                table.ForeignKey(
                    name: "FK_Categories_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Configuration",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                AuthorizeAssignmentAccess = table.Column<bool>(type: "bit", nullable: false),
                AuthorizeAssignmentEdit = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Configuration", x => x.Id);
                table.ForeignKey(
                    name: "FK_Configuration_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "People",
            columns: table => new
            {
                GUID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DepartmentId = table.Column<int>(type: "int", nullable: true),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Username = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                LastSignInAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeputyGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                MentionNoticesOff = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_People", x => x.GUID);
                table.ForeignKey(
                    name: "FK_People_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_People_People_DeputyGuid",
                    column: x => x.DeputyGuid,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Sections",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                Name = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sections", x => x.Id);
                table.ForeignKey(
                    name: "FK_Sections_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Teams",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                CreatedByGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Teams", x => x.Id);
                table.ForeignKey(
                    name: "FK_Teams_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DepartmentPerson",
            columns: table => new
            {
                AdministratedDepartmentsId = table.Column<int>(type: "int", nullable: false),
                AdminsGUID = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DepartmentPerson", x => new { x.AdministratedDepartmentsId, x.AdminsGUID });
                table.ForeignKey(
                    name: "FK_DepartmentPerson_Departments_AdministratedDepartmentsId",
                    column: x => x.AdministratedDepartmentsId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_DepartmentPerson_People_AdminsGUID",
                    column: x => x.AdminsGUID,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Positions",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                ManagerGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Abbreviation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                PositionName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Positions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Positions_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Positions_People_ManagerGuid",
                    column: x => x.ManagerGuid,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProfilePhotos",
            columns: table => new
            {
                PersonGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Bytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Version = table.Column<int>(type: "int", nullable: false),
                UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfilePhotos", x => x.PersonGuid);
                table.ForeignKey(
                    name: "FK_ProfilePhotos_People_PersonGuid",
                    column: x => x.PersonGuid,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TeamMembers",
            columns: table => new
            {
                TeamId = table.Column<int>(type: "int", nullable: false),
                PersonGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AddedByGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AddedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamMembers", x => new { x.TeamId, x.PersonGuid });
                table.ForeignKey(
                    name: "FK_TeamMembers_People_PersonGuid",
                    column: x => x.PersonGuid,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TeamMembers_Teams_TeamId",
                    column: x => x.TeamId,
                    principalTable: "Teams",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Assignments",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedByGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ResponsibleGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ParentId = table.Column<int>(type: "int", nullable: true),
                PrimaryDepartmentId = table.Column<int>(type: "int", nullable: false),
                PositionId = table.Column<int>(type: "int", nullable: true),
                CategoryId = table.Column<int>(type: "int", nullable: true),
                DateCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                HierarchyPath = table.Column<SqlHierarchyId>(type: "hierarchyid", nullable: false),
                Year = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Name = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                DateStarted = table.Column<DateTime>(type: "datetime2", nullable: false),
                DateOfExpectedCompletion = table.Column<DateTime>(type: "datetime2", nullable: false),
                PercentFinished = table.Column<int>(type: "int", nullable: false),
                State = table.Column<int>(type: "int", nullable: false),
                Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                Level = table.Column<int>(type: "int", nullable: false),
                DateClosed = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                CanceledByAncestorId = table.Column<int>(type: "int", nullable: true),
                StateBeforeAncestorCancel = table.Column<int>(type: "int", nullable: true),
                LockedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LockedByGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                IsTransfered = table.Column<bool>(type: "bit", nullable: false),
                TransferedFromId = table.Column<int>(type: "int", nullable: true),
                LastModifiedByGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodEndColumn", true),
                PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodStartColumn", true),
                Priority = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Assignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Assignments_Assignments_ParentId",
                    column: x => x.ParentId,
                    principalTable: "Assignments",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_Assignments_Assignments_TransferedFromId",
                    column: x => x.TransferedFromId,
                    principalTable: "Assignments",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_Assignments_Categories_CategoryId",
                    column: x => x.CategoryId,
                    principalTable: "Categories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Assignments_Departments_PrimaryDepartmentId",
                    column: x => x.PrimaryDepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Assignments_People_CreatedByGuid",
                    column: x => x.CreatedByGuid,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Assignments_People_ResponsibleGuid",
                    column: x => x.ResponsibleGuid,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Assignments_Positions_PositionId",
                    column: x => x.PositionId,
                    principalTable: "Positions",
                    principalColumn: "Id");
            })
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentsHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.CreateTable(
            name: "AssignmentDepartments",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AssignmentId = table.Column<int>(type: "int", nullable: false),
                DepartmentId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentDepartments", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssignmentDepartments_Assignments_AssignmentId",
                    column: x => x.AssignmentId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AssignmentDepartments_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AssignmentLinks",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AssignmentAId = table.Column<int>(type: "int", nullable: false),
                AssignmentBId = table.Column<int>(type: "int", nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
                CreatedByGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentLinks", x => x.Id);
                table.CheckConstraint("CK_AssignmentLinks_Order", "[AssignmentAId] < [AssignmentBId]");
                table.ForeignKey(
                    name: "FK_AssignmentLinks_Assignments_AssignmentAId",
                    column: x => x.AssignmentAId,
                    principalTable: "Assignments",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_AssignmentLinks_Assignments_AssignmentBId",
                    column: x => x.AssignmentBId,
                    principalTable: "Assignments",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "AssignmentPeople",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AssignmentId = table.Column<int>(type: "int", nullable: false),
                PersonGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Relationship = table.Column<int>(type: "int", nullable: false),
                PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodEndColumn", true),
                PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodStartColumn", true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentPeople", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssignmentPeople_Assignments_AssignmentId",
                    column: x => x.AssignmentId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AssignmentPeople_People_PersonGuid",
                    column: x => x.PersonGuid,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Cascade);
            })
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentPeopleHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.CreateTable(
            name: "AssignmentPinnedBy",
            columns: table => new
            {
                PinnedAssignmentsId = table.Column<int>(type: "int", nullable: false),
                PinnedByGUID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodEndColumn", true),
                PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodStartColumn", true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentPinnedBy", x => new { x.PinnedAssignmentsId, x.PinnedByGUID });
                table.ForeignKey(
                    name: "FK_AssignmentPinnedBy_Assignments_PinnedAssignmentsId",
                    column: x => x.PinnedAssignmentsId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AssignmentPinnedBy_People_PinnedByGUID",
                    column: x => x.PinnedByGUID,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Cascade);
            })
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentPinnedByHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.CreateTable(
            name: "AssignmentSection",
            columns: table => new
            {
                AssignmentsId = table.Column<int>(type: "int", nullable: false),
                SectionsId = table.Column<int>(type: "int", nullable: false),
                PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodEndColumn", true),
                PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodStartColumn", true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentSection", x => new { x.AssignmentsId, x.SectionsId });
                table.ForeignKey(
                    name: "FK_AssignmentSection_Assignments_AssignmentsId",
                    column: x => x.AssignmentsId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AssignmentSection_Sections_SectionsId",
                    column: x => x.SectionsId,
                    principalTable: "Sections",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            })
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentSectionHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.CreateTable(
            name: "AssignmentTag",
            columns: table => new
            {
                AssignmentId = table.Column<int>(type: "int", nullable: false),
                TagsId = table.Column<int>(type: "int", nullable: false),
                PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodEndColumn", true),
                PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false)
                    .Annotation("SqlServer:TemporalIsPeriodStartColumn", true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentTag", x => new { x.AssignmentId, x.TagsId });
                table.ForeignKey(
                    name: "FK_AssignmentTag_Assignments_AssignmentId",
                    column: x => x.AssignmentId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AssignmentTag_Tags_TagsId",
                    column: x => x.TagsId,
                    principalTable: "Tags",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            })
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentTagHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.CreateTable(
            name: "AssignmentViews",
            columns: table => new
            {
                PersonGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AssignmentId = table.Column<int>(type: "int", nullable: false),
                LastViewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentViews", x => new { x.PersonGuid, x.AssignmentId });
                table.ForeignKey(
                    name: "FK_AssignmentViews_Assignments_AssignmentId",
                    column: x => x.AssignmentId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Attachments",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AssignmentId = table.Column<int>(type: "int", nullable: false),
                AuthorGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                ContentType = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                DateInserted = table.Column<DateTime>(type: "datetime2", nullable: false),
                DateDeleted = table.Column<DateTime>(type: "datetime2", nullable: true),
                DateModified = table.Column<DateTime>(type: "datetime2", nullable: true),
                ModifiedByGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                FilePath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                Note = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsHidden = table.Column<bool>(type: "bit", nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Attachments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Attachments_Assignments_AssignmentId",
                    column: x => x.AssignmentId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Attachments_People_AuthorGuid",
                    column: x => x.AuthorGuid,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Comments",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AssignmentId = table.Column<int>(type: "int", nullable: false),
                AuthorGuid = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DateCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                Text = table.Column<string>(type: "nvarchar(max)", maxLength: 10000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Comments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Comments_Assignments_AssignmentId",
                    column: x => x.AssignmentId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Comments_People_AuthorGuid",
                    column: x => x.AuthorGuid,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Notifications",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<int>(type: "int", nullable: false),
                Message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                AssignmentId = table.Column<int>(type: "int", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                DispatchKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                ReadAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notifications", x => x.Id);
                table.ForeignKey(
                    name: "FK_Notifications_Assignments_AssignmentId",
                    column: x => x.AssignmentId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Notifications_People_UserId",
                    column: x => x.UserId,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReservedNumbers",
            columns: table => new
            {
                ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                AssignmentId = table.Column<int>(type: "int", nullable: true),
                OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Number = table.Column<short>(type: "smallint", nullable: false),
                Year = table.Column<int>(type: "int", nullable: false),
                Note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReservedNumbers", x => x.ReservationId);
                table.ForeignKey(
                    name: "FK_ReservedNumbers_Assignments_AssignmentId",
                    column: x => x.AssignmentId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_ReservedNumbers_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReservedNumbers_People_OwnerId",
                    column: x => x.OwnerId,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TaskUserNotifications",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TaskId = table.Column<int>(type: "int", nullable: false),
                Settings = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TaskUserNotifications", x => new { x.UserId, x.TaskId });
                table.ForeignKey(
                    name: "FK_TaskUserNotifications_Assignments_TaskId",
                    column: x => x.TaskId,
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TaskUserNotifications_People_UserId",
                    column: x => x.UserId,
                    principalTable: "People",
                    principalColumn: "GUID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentChangeLog_ActorGuid_OccurredAtUtc",
            table: "AssignmentChangeLog",
            columns: new[] { "ActorGuid", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentChangeLog_AssignmentId_OccurredAtUtc",
            table: "AssignmentChangeLog",
            columns: new[] { "AssignmentId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentChangeLog_CorrelationId",
            table: "AssignmentChangeLog",
            column: "CorrelationId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentDepartments_AssignmentId",
            table: "AssignmentDepartments",
            column: "AssignmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentDepartments_DepartmentId",
            table: "AssignmentDepartments",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentLinks_AssignmentAId_AssignmentBId_Kind",
            table: "AssignmentLinks",
            columns: new[] { "AssignmentAId", "AssignmentBId", "Kind" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentLinks_AssignmentBId",
            table: "AssignmentLinks",
            column: "AssignmentBId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentPeople_AssignmentId",
            table: "AssignmentPeople",
            column: "AssignmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentPeople_PersonGuid",
            table: "AssignmentPeople",
            column: "PersonGuid");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentPinnedBy_PinnedByGUID",
            table: "AssignmentPinnedBy",
            column: "PinnedByGUID");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_CanceledByAncestorId",
            table: "Assignments",
            column: "CanceledByAncestorId",
            filter: "[CanceledByAncestorId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_CategoryId",
            table: "Assignments",
            column: "CategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_Code",
            table: "Assignments",
            column: "Code",
            unique: true,
            filter: "[DeletedAtUtc] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_CreatedByGuid",
            table: "Assignments",
            column: "CreatedByGuid");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_HierarchyPath",
            table: "Assignments",
            column: "HierarchyPath",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_Id",
            table: "Assignments",
            column: "Id");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_LockedAtUtc",
            table: "Assignments",
            column: "LockedAtUtc",
            filter: "[LockedAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_ParentId",
            table: "Assignments",
            column: "ParentId");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_PositionId",
            table: "Assignments",
            column: "PositionId");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_PrimaryDepartmentId",
            table: "Assignments",
            column: "PrimaryDepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_PublicId",
            table: "Assignments",
            column: "PublicId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_ResponsibleGuid",
            table: "Assignments",
            column: "ResponsibleGuid");

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_TransferedFromId",
            table: "Assignments",
            column: "TransferedFromId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentSection_SectionsId",
            table: "AssignmentSection",
            column: "SectionsId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentTag_TagsId",
            table: "AssignmentTag",
            column: "TagsId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentViews_AssignmentId",
            table: "AssignmentViews",
            column: "AssignmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentViews_PersonGuid_LastViewedAtUtc",
            table: "AssignmentViews",
            columns: new[] { "PersonGuid", "LastViewedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Attachments_AssignmentId_Name_Active",
            table: "Attachments",
            columns: new[] { "AssignmentId", "Name" },
            unique: true,
            filter: "[IsHidden] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_Attachments_AuthorGuid",
            table: "Attachments",
            column: "AuthorGuid");

        migrationBuilder.CreateIndex(
            name: "IX_Categories_DepartmentId",
            table: "Categories",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Comments_AssignmentId",
            table: "Comments",
            column: "AssignmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Comments_AuthorGuid",
            table: "Comments",
            column: "AuthorGuid");

        migrationBuilder.CreateIndex(
            name: "IX_Configuration_DepartmentId",
            table: "Configuration",
            column: "DepartmentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DepartmentPerson_AdminsGUID",
            table: "DepartmentPerson",
            column: "AdminsGUID");

        migrationBuilder.CreateIndex(
            name: "IX_Departments_Code",
            table: "Departments",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_AssignmentId",
            table: "Notifications",
            column: "AssignmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_DispatchKey_UserId",
            table: "Notifications",
            columns: new[] { "DispatchKey", "UserId" },
            unique: true,
            filter: "[DispatchKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_UserId_ReadAt",
            table: "Notifications",
            columns: new[] { "UserId", "ReadAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Outbox_CoalesceKey",
            table: "Outbox",
            column: "CoalesceKey",
            filter: "[CoalesceKey] IS NOT NULL AND [ProcessedAtUtc] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Outbox_ProcessedAtUtc_Id",
            table: "Outbox",
            columns: new[] { "ProcessedAtUtc", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_People_DepartmentId",
            table: "People",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_People_DeputyGuid",
            table: "People",
            column: "DeputyGuid");

        migrationBuilder.CreateIndex(
            name: "IX_Positions_DepartmentId",
            table: "Positions",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Positions_ManagerGuid",
            table: "Positions",
            column: "ManagerGuid");

        migrationBuilder.CreateIndex(
            name: "IX_ReservedNumbers_AssignmentId",
            table: "ReservedNumbers",
            column: "AssignmentId");

        migrationBuilder.CreateIndex(
            name: "IX_ReservedNumbers_DepartmentId_Year_Number",
            table: "ReservedNumbers",
            columns: new[] { "DepartmentId", "Year", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReservedNumbers_OwnerId",
            table: "ReservedNumbers",
            column: "OwnerId");

        migrationBuilder.CreateIndex(
            name: "IX_Sections_DepartmentId",
            table: "Sections",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_TaskUserNotifications_TaskId",
            table: "TaskUserNotifications",
            column: "TaskId");

        migrationBuilder.CreateIndex(
            name: "IX_TeamMembers_PersonGuid",
            table: "TeamMembers",
            column: "PersonGuid");

        migrationBuilder.CreateIndex(
            name: "IX_Teams_DepartmentId_Name",
            table: "Teams",
            columns: new[] { "DepartmentId", "Name" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AssignmentChangeLog");

        migrationBuilder.DropTable(
            name: "AssignmentDepartments");

        migrationBuilder.DropTable(
            name: "AssignmentLinks");

        migrationBuilder.DropTable(
            name: "AssignmentPeople")
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentPeopleHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.DropTable(
            name: "AssignmentPinnedBy")
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentPinnedByHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.DropTable(
            name: "AssignmentSection")
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentSectionHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.DropTable(
            name: "AssignmentTag")
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentTagHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.DropTable(
            name: "AssignmentViews");

        migrationBuilder.DropTable(
            name: "Attachments");

        migrationBuilder.DropTable(
            name: "Comments");

        migrationBuilder.DropTable(
            name: "Configuration");

        migrationBuilder.DropTable(
            name: "DepartmentPerson");

        migrationBuilder.DropTable(
            name: "Notifications");

        migrationBuilder.DropTable(
            name: "Outbox");

        migrationBuilder.DropTable(
            name: "ProfilePhotos");

        migrationBuilder.DropTable(
            name: "ReservedNumbers");

        migrationBuilder.DropTable(
            name: "TaskUserNotifications");

        migrationBuilder.DropTable(
            name: "TeamMembers");

        migrationBuilder.DropTable(
            name: "WopiLocks");

        migrationBuilder.DropTable(
            name: "Sections");

        migrationBuilder.DropTable(
            name: "Tags");

        migrationBuilder.DropTable(
            name: "Assignments")
            .Annotation("SqlServer:IsTemporal", true)
            .Annotation("SqlServer:TemporalHistoryTableName", "AssignmentsHistory")
            .Annotation("SqlServer:TemporalHistoryTableSchema", null)
            .Annotation("SqlServer:TemporalPeriodEndColumnName", "PeriodEnd")
            .Annotation("SqlServer:TemporalPeriodStartColumnName", "PeriodStart");

        migrationBuilder.DropTable(
            name: "Teams");

        migrationBuilder.DropTable(
            name: "Categories");

        migrationBuilder.DropTable(
            name: "Positions");

        migrationBuilder.DropTable(
            name: "People");

        migrationBuilder.DropTable(
            name: "Departments");
    }
}
