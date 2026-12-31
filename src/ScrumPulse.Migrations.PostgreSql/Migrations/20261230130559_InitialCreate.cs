using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScrumPulse.Migrations.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261230130559_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BoardConnections",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Provider = table.Column<int>(type: "integer", nullable: false),
                OrganizationUrl = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                ProjectName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TeamOrAreaPath = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                EncryptedCredential = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                StateMappingJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                LastSyncedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastSyncStatus = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                LastSyncItemCount = table.Column<int>(type: "integer", nullable: false),
                AssigneeFilter = table.Column<int>(type: "integer", nullable: false),
                ContentPolicy = table.Column<int>(type: "integer", nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BoardConnections", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Sprints",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Goal = table.Column<string>(type: "text", nullable: false),
                StartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                EndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CommittedStoryPoints = table.Column<int>(type: "integer", nullable: false),
                DeliveredStoryPoints = table.Column<int>(type: "integer", nullable: false),
                ConfidenceScore = table.Column<int>(type: "integer", nullable: false),
                ConfidenceNotes = table.Column<string>(type: "text", nullable: true),
                DailyWorkingHours = table.Column<double>(type: "double precision", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sprints", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TeamMembers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Role = table.Column<int>(type: "integer", nullable: false),
                Location = table.Column<string>(type: "text", nullable: false),
                TimeZone = table.Column<string>(type: "text", nullable: false),
                Avatar = table.Column<string>(type: "text", nullable: false),
                ActiveWipLimit = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamMembers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Teams",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                JoinCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                DorChecklistJson = table.Column<string>(type: "text", nullable: true),
                DodChecklistJson = table.Column<string>(type: "text", nullable: true),
                LastWorkItemNumber = table.Column<int>(type: "integer", nullable: false),
                FailedPinAttempts = table.Column<int>(type: "integer", nullable: false),
                PinLockedUntilUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Teams", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DailyStandups",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamMemberId = table.Column<Guid>(type: "uuid", nullable: false),
                SprintId = table.Column<Guid>(type: "uuid", nullable: true),
                StandupDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                YesterdaySummary = table.Column<string>(type: "text", nullable: false),
                TodayPlan = table.Column<string>(type: "text", nullable: false),
                BlockersText = table.Column<string>(type: "text", nullable: true),
                MoodScore = table.Column<int>(type: "integer", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DailyStandups", x => x.Id);
                table.ForeignKey(
                    name: "FK_DailyStandups_Sprints_SprintId",
                    column: x => x.SprintId,
                    principalTable: "Sprints",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_DailyStandups_TeamMembers_TeamMemberId",
                    column: x => x.TeamMemberId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "KudosCards",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SenderId = table.Column<Guid>(type: "uuid", nullable: false),
                ReceiverId = table.Column<Guid>(type: "uuid", nullable: false),
                Badge = table.Column<int>(type: "integer", nullable: false),
                Message = table.Column<string>(type: "text", nullable: false),
                ReactionEmojisJson = table.Column<string>(type: "text", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KudosCards", x => x.Id);
                table.ForeignKey(
                    name: "FK_KudosCards_TeamMembers_ReceiverId",
                    column: x => x.ReceiverId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_KudosCards_TeamMembers_SenderId",
                    column: x => x.SenderId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "MemberSignInCodes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamMemberId = table.Column<Guid>(type: "uuid", nullable: false),
                CodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MemberSignInCodes", x => x.Id);
                table.ForeignKey(
                    name: "FK_MemberSignInCodes_TeamMembers_TeamMemberId",
                    column: x => x.TeamMemberId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Monthly1on1Feedbacks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamMemberId = table.Column<Guid>(type: "uuid", nullable: false),
                MonthYear = table.Column<string>(type: "text", nullable: false),
                ScrumMasterFeedback = table.Column<string>(type: "text", nullable: false),
                CdlFeedback = table.Column<string>(type: "text", nullable: false),
                ClientFeedback = table.Column<string>(type: "text", nullable: false),
                SelfReflection = table.Column<string>(type: "text", nullable: false),
                SmRating = table.Column<int>(type: "integer", nullable: false),
                HappinessIndex = table.Column<int>(type: "integer", nullable: false),
                ActionItems = table.Column<string>(type: "text", nullable: false),
                NextMonthGoals = table.Column<string>(type: "text", nullable: false),
                AiSynthesizedStrengths = table.Column<string>(type: "text", nullable: true),
                AiGrowthRecommendations = table.Column<string>(type: "text", nullable: true),
                AiBurnoutRiskAssessment = table.Column<string>(type: "text", nullable: true),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Monthly1on1Feedbacks", x => x.Id);
                table.ForeignKey(
                    name: "FK_Monthly1on1Feedbacks_TeamMembers_TeamMemberId",
                    column: x => x.TeamMemberId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RetroActionItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SprintId = table.Column<Guid>(type: "uuid", nullable: true),
                Title = table.Column<string>(type: "text", nullable: false),
                AssigneeId = table.Column<Guid>(type: "uuid", nullable: true),
                DueDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                IsCompleted = table.Column<bool>(type: "boolean", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RetroActionItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_RetroActionItems_Sprints_SprintId",
                    column: x => x.SprintId,
                    principalTable: "Sprints",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_RetroActionItems_TeamMembers_AssigneeId",
                    column: x => x.AssigneeId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "RetroCards",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SprintId = table.Column<Guid>(type: "uuid", nullable: true),
                Category = table.Column<int>(type: "integer", nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                AuthorId = table.Column<Guid>(type: "uuid", nullable: true),
                IsAnonymous = table.Column<bool>(type: "boolean", nullable: false),
                UpvotesCount = table.Column<int>(type: "integer", nullable: false),
                UpvoterMemberIdsJson = table.Column<string>(type: "text", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RetroCards", x => x.Id);
                table.ForeignKey(
                    name: "FK_RetroCards_Sprints_SprintId",
                    column: x => x.SprintId,
                    principalTable: "Sprints",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_RetroCards_TeamMembers_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "TeamLeaves",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamMemberId = table.Column<Guid>(type: "uuid", nullable: false),
                StartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                EndDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Reason = table.Column<string>(type: "text", nullable: false),
                LeaveType = table.Column<string>(type: "text", nullable: false),
                LeaveSlot = table.Column<string>(type: "text", nullable: false),
                Location = table.Column<string>(type: "text", nullable: false),
                IsApproved = table.Column<bool>(type: "boolean", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamLeaves", x => x.Id);
                table.ForeignKey(
                    name: "FK_TeamLeaves_TeamMembers_TeamMemberId",
                    column: x => x.TeamMemberId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TechDebtItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                Severity = table.Column<int>(type: "integer", nullable: false),
                EstimatedHours = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                PayoffSprintId = table.Column<Guid>(type: "uuid", nullable: true),
                AssigneeId = table.Column<Guid>(type: "uuid", nullable: true),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TechDebtItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_TechDebtItems_TeamMembers_AssigneeId",
                    column: x => x.AssigneeId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "TechTalkLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Topic = table.Column<string>(type: "text", nullable: false),
                PresenterId = table.Column<Guid>(type: "uuid", nullable: false),
                TalkDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                KeyTakeaways = table.Column<string>(type: "text", nullable: true),
                SlidesUrl = table.Column<string>(type: "text", nullable: true),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TechTalkLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_TechTalkLogs_TeamMembers_PresenterId",
                    column: x => x.PresenterId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WorkItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Priority = table.Column<int>(type: "integer", nullable: false),
                StoryPoints = table.Column<int>(type: "integer", nullable: false),
                EstimatedHours = table.Column<double>(type: "double precision", nullable: true),
                AssigneeId = table.Column<Guid>(type: "uuid", nullable: true),
                SprintId = table.Column<Guid>(type: "uuid", nullable: true),
                PrNumber = table.Column<string>(type: "text", nullable: true),
                PrUrl = table.Column<string>(type: "text", nullable: true),
                PrBranch = table.Column<string>(type: "text", nullable: true),
                TargetBranch = table.Column<string>(type: "text", nullable: true),
                PrReviewerId = table.Column<Guid>(type: "uuid", nullable: true),
                PickedUpAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                PrCreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                PrApprovedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                PrMergedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                QaStartedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CompletedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                DorAcceptanceCriteriaDefined = table.Column<bool>(type: "boolean", nullable: false),
                DorDependenciesIdentified = table.Column<bool>(type: "boolean", nullable: false),
                DorWireframeAvailable = table.Column<bool>(type: "boolean", nullable: false),
                DodUnitTestsPassed = table.Column<bool>(type: "boolean", nullable: false),
                DodPeerReviewCompleted = table.Column<bool>(type: "boolean", nullable: false),
                DodMergedToMaster = table.Column<bool>(type: "boolean", nullable: false),
                DodStagingVerified = table.Column<bool>(type: "boolean", nullable: false),
                QualityGateResultsJson = table.Column<string>(type: "text", nullable: true),
                IsEscapedDefect = table.Column<bool>(type: "boolean", nullable: false),
                DefectRootCause = table.Column<string>(type: "text", nullable: true),
                Origin = table.Column<int>(type: "integer", nullable: false),
                ExternalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ExternalUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                BoardState = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                LastSyncedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_WorkItems_Sprints_SprintId",
                    column: x => x.SprintId,
                    principalTable: "Sprints",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_WorkItems_TeamMembers_AssigneeId",
                    column: x => x.AssigneeId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_WorkItems_TeamMembers_PrReviewerId",
                    column: x => x.PrReviewerId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "Blockers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                Category = table.Column<int>(type: "integer", nullable: false),
                SlaHoursLimit = table.Column<int>(type: "integer", nullable: false),
                WorkItemId = table.Column<Guid>(type: "uuid", nullable: true),
                RaisedById = table.Column<Guid>(type: "uuid", nullable: true),
                SprintId = table.Column<Guid>(type: "uuid", nullable: true),
                RaisedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ResolvedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ResolutionNotes = table.Column<string>(type: "text", nullable: true),
                WasSlaBreachedOnResolution = table.Column<bool>(type: "boolean", nullable: false),
                BlockedHours = table.Column<double>(type: "double precision", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Blockers", x => x.Id);
                table.ForeignKey(
                    name: "FK_Blockers_Sprints_SprintId",
                    column: x => x.SprintId,
                    principalTable: "Sprints",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Blockers_TeamMembers_RaisedById",
                    column: x => x.RaisedById,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Blockers_WorkItems_WorkItemId",
                    column: x => x.WorkItemId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "PullRequestReviewLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkItemId = table.Column<Guid>(type: "uuid", nullable: true),
                AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                ReviewerId = table.Column<Guid>(type: "uuid", nullable: true),
                SprintId = table.Column<Guid>(type: "uuid", nullable: true),
                PrNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                PrTitle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                PrUrl = table.Column<string>(type: "text", nullable: false),
                TotalCommentsCount = table.Column<int>(type: "integer", nullable: false),
                ActionableCommentsCount = table.Column<int>(type: "integer", nullable: false),
                ReviewSummary = table.Column<string>(type: "text", nullable: false),
                ReviewStatus = table.Column<int>(type: "integer", nullable: false),
                MergedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                TeamId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PullRequestReviewLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_PullRequestReviewLogs_Sprints_SprintId",
                    column: x => x.SprintId,
                    principalTable: "Sprints",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_PullRequestReviewLogs_TeamMembers_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PullRequestReviewLogs_TeamMembers_ReviewerId",
                    column: x => x.ReviewerId,
                    principalTable: "TeamMembers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_PullRequestReviewLogs_WorkItems_WorkItemId",
                    column: x => x.WorkItemId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Blockers_RaisedAtUtc",
            table: "Blockers",
            column: "RaisedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Blockers_RaisedById",
            table: "Blockers",
            column: "RaisedById");

        migrationBuilder.CreateIndex(
            name: "IX_Blockers_SprintId_ResolvedAtUtc",
            table: "Blockers",
            columns: new[] { "SprintId", "ResolvedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Blockers_TeamId",
            table: "Blockers",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_Blockers_WorkItemId",
            table: "Blockers",
            column: "WorkItemId");

        migrationBuilder.CreateIndex(
            name: "IX_BoardConnections_TeamId",
            table: "BoardConnections",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_DailyStandups_SprintId_StandupDate",
            table: "DailyStandups",
            columns: new[] { "SprintId", "StandupDate" });

        migrationBuilder.CreateIndex(
            name: "IX_DailyStandups_TeamId",
            table: "DailyStandups",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_DailyStandups_TeamMemberId_StandupDate",
            table: "DailyStandups",
            columns: new[] { "TeamMemberId", "StandupDate" });

        migrationBuilder.CreateIndex(
            name: "IX_KudosCards_ReceiverId",
            table: "KudosCards",
            column: "ReceiverId");

        migrationBuilder.CreateIndex(
            name: "IX_KudosCards_SenderId",
            table: "KudosCards",
            column: "SenderId");

        migrationBuilder.CreateIndex(
            name: "IX_KudosCards_TeamId",
            table: "KudosCards",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_MemberSignInCodes_CodeHash",
            table: "MemberSignInCodes",
            column: "CodeHash");

        migrationBuilder.CreateIndex(
            name: "IX_MemberSignInCodes_TeamId",
            table: "MemberSignInCodes",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_MemberSignInCodes_TeamMemberId",
            table: "MemberSignInCodes",
            column: "TeamMemberId");

        migrationBuilder.CreateIndex(
            name: "IX_Monthly1on1Feedbacks_TeamId",
            table: "Monthly1on1Feedbacks",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_Monthly1on1Feedbacks_TeamMemberId",
            table: "Monthly1on1Feedbacks",
            column: "TeamMemberId");

        migrationBuilder.CreateIndex(
            name: "IX_PullRequestReviewLogs_AuthorId",
            table: "PullRequestReviewLogs",
            column: "AuthorId");

        migrationBuilder.CreateIndex(
            name: "IX_PullRequestReviewLogs_ReviewerId",
            table: "PullRequestReviewLogs",
            column: "ReviewerId");

        migrationBuilder.CreateIndex(
            name: "IX_PullRequestReviewLogs_SprintId",
            table: "PullRequestReviewLogs",
            column: "SprintId");

        migrationBuilder.CreateIndex(
            name: "IX_PullRequestReviewLogs_TeamId",
            table: "PullRequestReviewLogs",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_PullRequestReviewLogs_WorkItemId",
            table: "PullRequestReviewLogs",
            column: "WorkItemId");

        migrationBuilder.CreateIndex(
            name: "IX_RetroActionItems_AssigneeId",
            table: "RetroActionItems",
            column: "AssigneeId");

        migrationBuilder.CreateIndex(
            name: "IX_RetroActionItems_SprintId",
            table: "RetroActionItems",
            column: "SprintId");

        migrationBuilder.CreateIndex(
            name: "IX_RetroActionItems_TeamId",
            table: "RetroActionItems",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_RetroCards_AuthorId",
            table: "RetroCards",
            column: "AuthorId");

        migrationBuilder.CreateIndex(
            name: "IX_RetroCards_SprintId",
            table: "RetroCards",
            column: "SprintId");

        migrationBuilder.CreateIndex(
            name: "IX_RetroCards_TeamId",
            table: "RetroCards",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_Sprints_TeamId",
            table: "Sprints",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_TeamLeaves_IsApproved_StartDate_EndDate",
            table: "TeamLeaves",
            columns: new[] { "IsApproved", "StartDate", "EndDate" });

        migrationBuilder.CreateIndex(
            name: "IX_TeamLeaves_TeamId",
            table: "TeamLeaves",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_TeamLeaves_TeamMemberId_StartDate_EndDate",
            table: "TeamLeaves",
            columns: new[] { "TeamMemberId", "StartDate", "EndDate" });

        migrationBuilder.CreateIndex(
            name: "IX_TeamMembers_TeamId",
            table: "TeamMembers",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_Teams_IsActive",
            table: "Teams",
            column: "IsActive");

        migrationBuilder.CreateIndex(
            name: "IX_Teams_JoinCode",
            table: "Teams",
            column: "JoinCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Teams_Slug",
            table: "Teams",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TechDebtItems_AssigneeId",
            table: "TechDebtItems",
            column: "AssigneeId");

        migrationBuilder.CreateIndex(
            name: "IX_TechDebtItems_TeamId",
            table: "TechDebtItems",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_TechTalkLogs_PresenterId",
            table: "TechTalkLogs",
            column: "PresenterId");

        migrationBuilder.CreateIndex(
            name: "IX_TechTalkLogs_TeamId",
            table: "TechTalkLogs",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_AssigneeId",
            table: "WorkItems",
            column: "AssigneeId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_CreatedAtUtc",
            table: "WorkItems",
            column: "CreatedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_PrReviewerId",
            table: "WorkItems",
            column: "PrReviewerId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_SprintId_Status",
            table: "WorkItems",
            columns: new[] { "SprintId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_TeamId_Origin_ExternalId",
            table: "WorkItems",
            columns: new[] { "TeamId", "Origin", "ExternalId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Blockers");

        migrationBuilder.DropTable(
            name: "BoardConnections");

        migrationBuilder.DropTable(
            name: "DailyStandups");

        migrationBuilder.DropTable(
            name: "KudosCards");

        migrationBuilder.DropTable(
            name: "MemberSignInCodes");

        migrationBuilder.DropTable(
            name: "Monthly1on1Feedbacks");

        migrationBuilder.DropTable(
            name: "PullRequestReviewLogs");

        migrationBuilder.DropTable(
            name: "RetroActionItems");

        migrationBuilder.DropTable(
            name: "RetroCards");

        migrationBuilder.DropTable(
            name: "TeamLeaves");

        migrationBuilder.DropTable(
            name: "Teams");

        migrationBuilder.DropTable(
            name: "TechDebtItems");

        migrationBuilder.DropTable(
            name: "TechTalkLogs");

        migrationBuilder.DropTable(
            name: "WorkItems");

        migrationBuilder.DropTable(
            name: "Sprints");

        migrationBuilder.DropTable(
            name: "TeamMembers");
    }
}
