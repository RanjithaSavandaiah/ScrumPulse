using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScrumPulse.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261230130616_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BoardConnections",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Provider = table.Column<int>(type: "INTEGER", nullable: false),
                OrganizationUrl = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                ProjectName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                TeamOrAreaPath = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                EncryptedCredential = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                StateMappingJson = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                LastSyncedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                LastSyncStatus = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                LastSyncItemCount = table.Column<int>(type: "INTEGER", nullable: false),
                AssigneeFilter = table.Column<int>(type: "INTEGER", nullable: false),
                ContentPolicy = table.Column<int>(type: "INTEGER", nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BoardConnections", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Sprints",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Goal = table.Column<string>(type: "TEXT", nullable: false),
                StartDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                EndDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                CommittedStoryPoints = table.Column<int>(type: "INTEGER", nullable: false),
                DeliveredStoryPoints = table.Column<int>(type: "INTEGER", nullable: false),
                ConfidenceScore = table.Column<int>(type: "INTEGER", nullable: false),
                ConfidenceNotes = table.Column<string>(type: "TEXT", nullable: true),
                DailyWorkingHours = table.Column<double>(type: "REAL", nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sprints", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TeamMembers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Role = table.Column<int>(type: "INTEGER", nullable: false),
                Location = table.Column<string>(type: "TEXT", nullable: false),
                TimeZone = table.Column<string>(type: "TEXT", nullable: false),
                Avatar = table.Column<string>(type: "TEXT", nullable: false),
                ActiveWipLimit = table.Column<int>(type: "INTEGER", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamMembers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Teams",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                Slug = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                JoinCode = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                DorChecklistJson = table.Column<string>(type: "TEXT", nullable: true),
                DodChecklistJson = table.Column<string>(type: "TEXT", nullable: true),
                LastWorkItemNumber = table.Column<int>(type: "INTEGER", nullable: false),
                FailedPinAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                PinLockedUntilUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Teams", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DailyStandups",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TeamMemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                SprintId = table.Column<Guid>(type: "TEXT", nullable: true),
                StandupDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                YesterdaySummary = table.Column<string>(type: "TEXT", nullable: false),
                TodayPlan = table.Column<string>(type: "TEXT", nullable: false),
                BlockersText = table.Column<string>(type: "TEXT", nullable: true),
                MoodScore = table.Column<int>(type: "INTEGER", nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SenderId = table.Column<Guid>(type: "TEXT", nullable: false),
                ReceiverId = table.Column<Guid>(type: "TEXT", nullable: false),
                Badge = table.Column<int>(type: "INTEGER", nullable: false),
                Message = table.Column<string>(type: "TEXT", nullable: false),
                ReactionEmojisJson = table.Column<string>(type: "TEXT", nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TeamMemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                CodeHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TeamMemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                MonthYear = table.Column<string>(type: "TEXT", nullable: false),
                ScrumMasterFeedback = table.Column<string>(type: "TEXT", nullable: false),
                CdlFeedback = table.Column<string>(type: "TEXT", nullable: false),
                ClientFeedback = table.Column<string>(type: "TEXT", nullable: false),
                SelfReflection = table.Column<string>(type: "TEXT", nullable: false),
                SmRating = table.Column<int>(type: "INTEGER", nullable: false),
                HappinessIndex = table.Column<int>(type: "INTEGER", nullable: false),
                ActionItems = table.Column<string>(type: "TEXT", nullable: false),
                NextMonthGoals = table.Column<string>(type: "TEXT", nullable: false),
                AiSynthesizedStrengths = table.Column<string>(type: "TEXT", nullable: true),
                AiGrowthRecommendations = table.Column<string>(type: "TEXT", nullable: true),
                AiBurnoutRiskAssessment = table.Column<string>(type: "TEXT", nullable: true),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SprintId = table.Column<Guid>(type: "TEXT", nullable: true),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                AssigneeId = table.Column<Guid>(type: "TEXT", nullable: true),
                DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                IsCompleted = table.Column<bool>(type: "INTEGER", nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SprintId = table.Column<Guid>(type: "TEXT", nullable: true),
                Category = table.Column<int>(type: "INTEGER", nullable: false),
                Content = table.Column<string>(type: "TEXT", nullable: false),
                AuthorId = table.Column<Guid>(type: "TEXT", nullable: true),
                IsAnonymous = table.Column<bool>(type: "INTEGER", nullable: false),
                UpvotesCount = table.Column<int>(type: "INTEGER", nullable: false),
                UpvoterMemberIdsJson = table.Column<string>(type: "TEXT", nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TeamMemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                StartDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                EndDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                Reason = table.Column<string>(type: "TEXT", nullable: false),
                LeaveType = table.Column<string>(type: "TEXT", nullable: false),
                LeaveSlot = table.Column<string>(type: "TEXT", nullable: false),
                Location = table.Column<string>(type: "TEXT", nullable: false),
                IsApproved = table.Column<bool>(type: "INTEGER", nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                Severity = table.Column<int>(type: "INTEGER", nullable: false),
                EstimatedHours = table.Column<int>(type: "INTEGER", nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                PayoffSprintId = table.Column<Guid>(type: "TEXT", nullable: true),
                AssigneeId = table.Column<Guid>(type: "TEXT", nullable: true),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Topic = table.Column<string>(type: "TEXT", nullable: false),
                PresenterId = table.Column<Guid>(type: "TEXT", nullable: false),
                TalkDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                DurationMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                KeyTakeaways = table.Column<string>(type: "TEXT", nullable: true),
                SlidesUrl = table.Column<string>(type: "TEXT", nullable: true),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Key = table.Column<string>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                Type = table.Column<int>(type: "INTEGER", nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                Priority = table.Column<int>(type: "INTEGER", nullable: false),
                StoryPoints = table.Column<int>(type: "INTEGER", nullable: false),
                EstimatedHours = table.Column<double>(type: "REAL", nullable: true),
                AssigneeId = table.Column<Guid>(type: "TEXT", nullable: true),
                SprintId = table.Column<Guid>(type: "TEXT", nullable: true),
                PrNumber = table.Column<string>(type: "TEXT", nullable: true),
                PrUrl = table.Column<string>(type: "TEXT", nullable: true),
                PrBranch = table.Column<string>(type: "TEXT", nullable: true),
                TargetBranch = table.Column<string>(type: "TEXT", nullable: true),
                PrReviewerId = table.Column<Guid>(type: "TEXT", nullable: true),
                PickedUpAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                PrCreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                PrApprovedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                PrMergedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                QaStartedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CompletedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                DorAcceptanceCriteriaDefined = table.Column<bool>(type: "INTEGER", nullable: false),
                DorDependenciesIdentified = table.Column<bool>(type: "INTEGER", nullable: false),
                DorWireframeAvailable = table.Column<bool>(type: "INTEGER", nullable: false),
                DodUnitTestsPassed = table.Column<bool>(type: "INTEGER", nullable: false),
                DodPeerReviewCompleted = table.Column<bool>(type: "INTEGER", nullable: false),
                DodMergedToMaster = table.Column<bool>(type: "INTEGER", nullable: false),
                DodStagingVerified = table.Column<bool>(type: "INTEGER", nullable: false),
                QualityGateResultsJson = table.Column<string>(type: "TEXT", nullable: true),
                IsEscapedDefect = table.Column<bool>(type: "INTEGER", nullable: false),
                DefectRootCause = table.Column<string>(type: "TEXT", nullable: true),
                Origin = table.Column<int>(type: "INTEGER", nullable: false),
                ExternalId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                ExternalUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                BoardState = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                LastSyncedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                Category = table.Column<int>(type: "INTEGER", nullable: false),
                SlaHoursLimit = table.Column<int>(type: "INTEGER", nullable: false),
                WorkItemId = table.Column<Guid>(type: "TEXT", nullable: true),
                RaisedById = table.Column<Guid>(type: "TEXT", nullable: true),
                SprintId = table.Column<Guid>(type: "TEXT", nullable: true),
                RaisedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                ResolvedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                ResolutionNotes = table.Column<string>(type: "TEXT", nullable: true),
                WasSlaBreachedOnResolution = table.Column<bool>(type: "INTEGER", nullable: false),
                BlockedHours = table.Column<double>(type: "REAL", nullable: false),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                WorkItemId = table.Column<Guid>(type: "TEXT", nullable: true),
                AuthorId = table.Column<Guid>(type: "TEXT", nullable: false),
                ReviewerId = table.Column<Guid>(type: "TEXT", nullable: true),
                SprintId = table.Column<Guid>(type: "TEXT", nullable: true),
                PrNumber = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                PrTitle = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                PrUrl = table.Column<string>(type: "TEXT", nullable: false),
                TotalCommentsCount = table.Column<int>(type: "INTEGER", nullable: false),
                ActionableCommentsCount = table.Column<int>(type: "INTEGER", nullable: false),
                ReviewSummary = table.Column<string>(type: "TEXT", nullable: false),
                ReviewStatus = table.Column<int>(type: "INTEGER", nullable: false),
                MergedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: true),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", rowVersion: true, nullable: true)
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
