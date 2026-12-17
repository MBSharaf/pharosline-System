using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Pharos.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217203747_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "pharos");

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: true),
                Actor = table.Column<string>(type: "text", nullable: false),
                Action = table.Column<string>(type: "text", nullable: false),
                TargetType = table.Column<string>(type: "text", nullable: false),
                TargetId = table.Column<string>(type: "text", nullable: true),
                DetailsJson = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DailyBriefs",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DateCairo = table.Column<string>(type: "text", nullable: false),
                MetricsJson = table.Column<string>(type: "text", nullable: false),
                SummaryAr = table.Column<string>(type: "text", nullable: false),
                VerifiedMatch = table.Column<bool>(type: "boolean", nullable: false),
                GeneratedBy = table.Column<string>(type: "text", nullable: false),
                GeneratedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DailyBriefs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FawzyConversations",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                RollingSummary = table.Column<string>(type: "text", nullable: false),
                MessageCount = table.Column<int>(type: "integer", nullable: false),
                LastActiveAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FawzyConversations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FawzyKnowledgeDocuments",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SourceType = table.Column<string>(type: "text", nullable: false),
                FileName = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                WorkspaceSlug = table.Column<string>(type: "text", nullable: true),
                ContentHash = table.Column<string>(type: "text", nullable: false),
                RawContent = table.Column<string>(type: "text", nullable: false),
                ChunkCount = table.Column<int>(type: "integer", nullable: false),
                LastTrainedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FawzyKnowledgeDocuments", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FawzyMemoryEntries",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Category = table.Column<string>(type: "text", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                Importance = table.Column<int>(type: "integer", nullable: false),
                Source = table.Column<string>(type: "text", nullable: false),
                IsPinned = table.Column<bool>(type: "boolean", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FawzyMemoryEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MarketingSkills",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Category = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<string>(type: "text", nullable: false),
                SourceRef = table.Column<string>(type: "text", nullable: false),
                License = table.Column<string>(type: "text", nullable: false),
                InstructionsMarkdown = table.Column<string>(type: "text", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MarketingSkills", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OwnerUsers",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "text", nullable: false),
                DisplayName = table.Column<string>(type: "text", nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: false),
                Role = table.Column<string>(type: "text", nullable: false),
                PreferredLanguage = table.Column<string>(type: "text", nullable: false),
                PreferredTheme = table.Column<string>(type: "text", nullable: false),
                TotpEnabled = table.Column<bool>(type: "boolean", nullable: false),
                TotpSecretCipherText = table.Column<string>(type: "text", nullable: true),
                TotpConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FailedLoginAttempts = table.Column<int>(type: "integer", nullable: false),
                LockedOutUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastLoginAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OwnerUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RunBatches",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Trigger = table.Column<string>(type: "text", nullable: false),
                RequestedBy = table.Column<string>(type: "text", nullable: false),
                IdempotencyKey = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RunBatches", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SeasonalEvents",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "text", nullable: false),
                NameAr = table.Column<string>(type: "text", nullable: false),
                NameEn = table.Column<string>(type: "text", nullable: false),
                Category = table.Column<string>(type: "text", nullable: false),
                StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                EndsOn = table.Column<DateOnly>(type: "date", nullable: false),
                IsDateEstimated = table.Column<bool>(type: "boolean", nullable: false),
                AlertDaysBefore = table.Column<int>(type: "integer", nullable: false),
                NotesAr = table.Column<string>(type: "text", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SeasonalEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Suppressions",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "text", nullable: false),
                NormalizedHash = table.Column<string>(type: "text", nullable: false),
                Reason = table.Column<string>(type: "text", nullable: false),
                SourceWorkspaceId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Suppressions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SystemSettings",
            schema: "pharos",
            columns: table => new
            {
                Key = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SystemSettings", x => x.Key);
            });

        migrationBuilder.CreateTable(
            name: "Workspaces",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "text", nullable: false),
                NameAr = table.Column<string>(type: "text", nullable: false),
                NameEn = table.Column<string>(type: "text", nullable: false),
                DescriptionAr = table.Column<string>(type: "text", nullable: false),
                AccentHex = table.Column<string>(type: "text", nullable: false),
                SecondaryAccentHex = table.Column<string>(type: "text", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Workspaces", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FawzyActionCards",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                ActionType = table.Column<string>(type: "text", nullable: false),
                TitleAr = table.Column<string>(type: "text", nullable: false),
                DescriptionAr = table.Column<string>(type: "text", nullable: false),
                WorkspaceSlug = table.Column<string>(type: "text", nullable: true),
                PayloadJson = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                ExecutionResultAr = table.Column<string>(type: "text", nullable: true),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FawzyActionCards", x => x.Id);
                table.ForeignKey(
                    name: "FK_FawzyActionCards_FawzyConversations_ConversationId",
                    column: x => x.ConversationId,
                    principalSchema: "pharos",
                    principalTable: "FawzyConversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "FawzyMessages",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                Role = table.Column<string>(type: "text", nullable: false),
                Language = table.Column<string>(type: "text", nullable: false),
                InputMode = table.Column<string>(type: "text", nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                CitedSourcesJson = table.Column<string>(type: "text", nullable: false),
                ModelUsed = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FawzyMessages", x => x.Id);
                table.ForeignKey(
                    name: "FK_FawzyMessages_FawzyConversations_ConversationId",
                    column: x => x.ConversationId,
                    principalSchema: "pharos",
                    principalTable: "FawzyConversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "FawzyKnowledgeChunks",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                ChunkIndex = table.Column<int>(type: "integer", nullable: false),
                Heading = table.Column<string>(type: "text", nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                SearchTerms = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FawzyKnowledgeChunks", x => x.Id);
                table.ForeignKey(
                    name: "FK_FawzyKnowledgeChunks_FawzyKnowledgeDocuments_DocumentId",
                    column: x => x.DocumentId,
                    principalSchema: "pharos",
                    principalTable: "FawzyKnowledgeDocuments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AgentRuns",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceSlug = table.Column<string>(type: "text", nullable: false),
                Trigger = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                LeadsDiscovered = table.Column<int>(type: "integer", nullable: false),
                LeadsAudited = table.Column<int>(type: "integer", nullable: false),
                LeadsQualified = table.Column<int>(type: "integer", nullable: false),
                LeadsPendingOwner = table.Column<int>(type: "integer", nullable: false),
                LeadsDiscarded = table.Column<int>(type: "integer", nullable: false),
                Error = table.Column<string>(type: "text", nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentRuns", x => x.Id);
                table.UniqueConstraint("AK_AgentRuns_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_AgentRuns_RunBatches_BatchId",
                    column: x => x.BatchId,
                    principalSchema: "pharos",
                    principalTable: "RunBatches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AgentRuns_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AiUsageRecords",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                StepId = table.Column<Guid>(type: "uuid", nullable: true),
                Purpose = table.Column<string>(type: "text", nullable: false),
                Provider = table.Column<string>(type: "text", nullable: false),
                Model = table.Column<string>(type: "text", nullable: false),
                InputTokens = table.Column<int>(type: "integer", nullable: false),
                OutputTokens = table.Column<int>(type: "integer", nullable: false),
                CostUsd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AiUsageRecords", x => x.Id);
                table.ForeignKey(
                    name: "FK_AiUsageRecords_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BrandProfiles",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                DisplayName = table.Column<string>(type: "text", nullable: false),
                WebsiteUrl = table.Column<string>(type: "text", nullable: false),
                OfficialEmail = table.Column<string>(type: "text", nullable: false),
                OfficialPhone = table.Column<string>(type: "text", nullable: false),
                PrimaryColorHex = table.Column<string>(type: "text", nullable: false),
                ToneAr = table.Column<string>(type: "text", nullable: false),
                TaglineAr = table.Column<string>(type: "text", nullable: false),
                WhoWeAreAr = table.Column<string>(type: "text", nullable: false),
                WhatWeDoAr = table.Column<string>(type: "text", nullable: false),
                ProductModulesJson = table.Column<string>(type: "text", nullable: false),
                PortfolioItemsJson = table.Column<string>(type: "text", nullable: false),
                TargetPainPointsJson = table.Column<string>(type: "text", nullable: false),
                DefaultDeckTemplate = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BrandProfiles", x => x.Id);
                table.ForeignKey(
                    name: "FK_BrandProfiles_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BudgetLimits",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Period = table.Column<string>(type: "text", nullable: false),
                LimitUsd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                AlertPercent = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BudgetLimits", x => x.Id);
                table.ForeignKey(
                    name: "FK_BudgetLimits_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ContentItems",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Topic = table.Column<string>(type: "text", nullable: false),
                TargetPlatform = table.Column<string>(type: "text", nullable: false),
                CurrentStage = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                PlannedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ApprovedVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                ApprovedContentHash = table.Column<string>(type: "text", nullable: true),
                ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ApprovedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentItems", x => x.Id);
                table.UniqueConstraint("AK_ContentItems_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ContentItems_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "IcpVersions",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                CriteriaJson = table.Column<string>(type: "text", nullable: false),
                WeightsJson = table.Column<string>(type: "text", nullable: false),
                PassThreshold = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IcpVersions", x => x.Id);
                table.UniqueConstraint("AK_IcpVersions_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_IcpVersions_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "IntegrationCredentials",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: true),
                Provider = table.Column<string>(type: "text", nullable: false),
                Label = table.Column<string>(type: "text", nullable: false),
                CipherText = table.Column<string>(type: "text", nullable: false),
                LastFour = table.Column<string>(type: "text", nullable: false),
                EndpointUrl = table.Column<string>(type: "text", nullable: true),
                MetadataJson = table.Column<string>(type: "text", nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                LastTestMessage = table.Column<string>(type: "text", nullable: true),
                LastTestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IntegrationCredentials", x => x.Id);
                table.ForeignKey(
                    name: "FK_IntegrationCredentials_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Leads",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                BusinessName = table.Column<string>(type: "text", nullable: false),
                Industry = table.Column<string>(type: "text", nullable: false),
                City = table.Column<string>(type: "text", nullable: false),
                WebsiteUrl = table.Column<string>(type: "text", nullable: true),
                WebsiteDomain = table.Column<string>(type: "text", nullable: true),
                DedupeKey = table.Column<string>(type: "text", nullable: false),
                SourceType = table.Column<string>(type: "text", nullable: false),
                PreferredChannel = table.Column<string>(type: "text", nullable: false),
                Stage = table.Column<string>(type: "text", nullable: false),
                CurrentScore = table.Column<int>(type: "integer", nullable: true),
                Notes = table.Column<string>(type: "text", nullable: true),
                NextAction = table.Column<string>(type: "text", nullable: true),
                NextActionAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Leads", x => x.Id);
                table.UniqueConstraint("AK_Leads_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_Leads_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeadSourceConfigs",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                SourceKey = table.Column<string>(type: "text", nullable: false),
                DisplayNameAr = table.Column<string>(type: "text", nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                DailyQuota = table.Column<int>(type: "integer", nullable: false),
                ConfigJson = table.Column<string>(type: "text", nullable: false),
                HealthStatus = table.Column<string>(type: "text", nullable: false),
                LastRunAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeadSourceConfigs", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeadSourceConfigs_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MarketingPlans",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                PrimarySkillId = table.Column<Guid>(type: "uuid", nullable: true),
                SeasonalEventId = table.Column<Guid>(type: "uuid", nullable: true),
                PlanType = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                TargetObjective = table.Column<string>(type: "text", nullable: false),
                BudgetEgp = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ContentJson = table.Column<string>(type: "text", nullable: false),
                SkillsUsedJson = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                ModelUsed = table.Column<string>(type: "text", nullable: false),
                ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ApprovedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MarketingPlans", x => x.Id);
                table.UniqueConstraint("AK_MarketingPlans_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_MarketingPlans_MarketingSkills_PrimarySkillId",
                    column: x => x.PrimarySkillId,
                    principalSchema: "pharos",
                    principalTable: "MarketingSkills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_MarketingPlans_SeasonalEvents_SeasonalEventId",
                    column: x => x.SeasonalEventId,
                    principalSchema: "pharos",
                    principalTable: "SeasonalEvents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_MarketingPlans_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OutreachSequences",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Channel = table.Column<string>(type: "text", nullable: false),
                MaxFollowUps = table.Column<int>(type: "integer", nullable: false),
                StopOnReply = table.Column<bool>(type: "boolean", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutreachSequences", x => x.Id);
                table.UniqueConstraint("AK_OutreachSequences_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_OutreachSequences_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ServiceOffers",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                NameAr = table.Column<string>(type: "text", nullable: false),
                NameEn = table.Column<string>(type: "text", nullable: false),
                PriceAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CurrencyCode = table.Column<string>(type: "text", nullable: false),
                BillingCycle = table.Column<string>(type: "text", nullable: false),
                SummaryAr = table.Column<string>(type: "text", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ServiceOffers", x => x.Id);
                table.UniqueConstraint("AK_ServiceOffers_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ServiceOffers_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WorkspaceMembers",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Role = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkspaceMembers", x => x.Id);
                table.ForeignKey(
                    name: "FK_WorkspaceMembers_OwnerUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "pharos",
                    principalTable: "OwnerUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkspaceMembers_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WorkspaceSettings",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ApprovalRequired = table.Column<bool>(type: "boolean", nullable: false),
                CorporateOutreachEnabled = table.Column<bool>(type: "boolean", nullable: false),
                LegalReviewNote = table.Column<string>(type: "text", nullable: true),
                LegalReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DailyRunTimeCairo = table.Column<string>(type: "text", nullable: false),
                DailyLeadLimit = table.Column<int>(type: "integer", nullable: false),
                DailySendLimit = table.Column<int>(type: "integer", nullable: false),
                SendingPaused = table.Column<bool>(type: "boolean", nullable: false),
                DefaultLeadPassThreshold = table.Column<int>(type: "integer", nullable: false),
                DefaultAiModelRoute = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkspaceSettings", x => x.Id);
                table.ForeignKey(
                    name: "FK_WorkspaceSettings_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AgentEvents",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                RunId = table.Column<Guid>(type: "uuid", nullable: false),
                Sequence = table.Column<int>(type: "integer", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: true),
                LeadName = table.Column<string>(type: "text", nullable: true),
                FromStage = table.Column<string>(type: "text", nullable: false),
                ToStage = table.Column<string>(type: "text", nullable: false),
                AgentName = table.Column<string>(type: "text", nullable: false),
                EventType = table.Column<string>(type: "text", nullable: false),
                Score = table.Column<int>(type: "integer", nullable: true),
                CostUsd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                Summary = table.Column<string>(type: "text", nullable: false),
                PayloadJson = table.Column<string>(type: "text", nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentEvents_AgentRuns_WorkspaceId_RunId",
                    columns: x => new { x.WorkspaceId, x.RunId },
                    principalSchema: "pharos",
                    principalTable: "AgentRuns",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ContentStageRecords",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ContentItemId = table.Column<Guid>(type: "uuid", nullable: false),
                StageOrder = table.Column<int>(type: "integer", nullable: false),
                StageKey = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                ProgressPercent = table.Column<int>(type: "integer", nullable: false),
                Notes = table.Column<string>(type: "text", nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentStageRecords", x => x.Id);
                table.ForeignKey(
                    name: "FK_ContentStageRecords_ContentItems_WorkspaceId_ContentItemId",
                    columns: x => new { x.WorkspaceId, x.ContentItemId },
                    principalSchema: "pharos",
                    principalTable: "ContentItems",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ContentVersions",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ContentItemId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Language = table.Column<string>(type: "text", nullable: false),
                HookText = table.Column<string>(type: "text", nullable: false),
                ScriptOrSlidesJson = table.Column<string>(type: "text", nullable: false),
                CaptionText = table.Column<string>(type: "text", nullable: false),
                HashtagsCsv = table.Column<string>(type: "text", nullable: false),
                FlowVideoPrompt = table.Column<string>(type: "text", nullable: true),
                ContentHash = table.Column<string>(type: "text", nullable: false),
                ModelUsed = table.Column<string>(type: "text", nullable: false),
                OwnerFeedbackNote = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentVersions", x => x.Id);
                table.UniqueConstraint("AK_ContentVersions_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ContentVersions_ContentItems_WorkspaceId_ContentItemId",
                    columns: x => new { x.WorkspaceId, x.ContentItemId },
                    principalSchema: "pharos",
                    principalTable: "ContentItems",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "IcpChangeProposals",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                BaseVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                BaseVersionNumber = table.Column<int>(type: "integer", nullable: false),
                AppliedVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                AppliedVersionNumber = table.Column<int>(type: "integer", nullable: true),
                SampleSize = table.Column<int>(type: "integer", nullable: false),
                WonCount = table.Column<int>(type: "integer", nullable: false),
                LostCount = table.Column<int>(type: "integer", nullable: false),
                ExplorationBudgetPercent = table.Column<int>(type: "integer", nullable: false),
                ProposedWeightsJson = table.Column<string>(type: "text", nullable: false),
                ProposedCriteriaJson = table.Column<string>(type: "text", nullable: false),
                DiffJson = table.Column<string>(type: "text", nullable: false),
                SummaryAr = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                DecidedBy = table.Column<string>(type: "text", nullable: true),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IcpChangeProposals", x => x.Id);
                table.UniqueConstraint("AK_IcpChangeProposals_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_IcpChangeProposals_IcpVersions_WorkspaceId_BaseVersionId",
                    columns: x => new { x.WorkspaceId, x.BaseVersionId },
                    principalSchema: "pharos",
                    principalTable: "IcpVersions",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_IcpChangeProposals_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ConnectedAccounts",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                CredentialId = table.Column<Guid>(type: "uuid", nullable: true),
                Platform = table.Column<string>(type: "text", nullable: false),
                ComposioConnectionId = table.Column<string>(type: "text", nullable: true),
                ExternalAccountId = table.Column<string>(type: "text", nullable: false),
                DisplayName = table.Column<string>(type: "text", nullable: false),
                HandleOrEmail = table.Column<string>(type: "text", nullable: true),
                ProfileAvatarUrl = table.Column<string>(type: "text", nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                OwnerConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TokenExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastCheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastError = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ConnectedAccounts", x => x.Id);
                table.UniqueConstraint("AK_ConnectedAccounts_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ConnectedAccounts_IntegrationCredentials_CredentialId",
                    column: x => x.CredentialId,
                    principalSchema: "pharos",
                    principalTable: "IntegrationCredentials",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ConnectedAccounts_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AgentSteps",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                RunId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                Agent = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                ModelUsed = table.Column<string>(type: "text", nullable: false),
                InputTokens = table.Column<int>(type: "integer", nullable: false),
                OutputTokens = table.Column<int>(type: "integer", nullable: false),
                CostUsd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                Summary = table.Column<string>(type: "text", nullable: true),
                Error = table.Column<string>(type: "text", nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentSteps", x => x.Id);
                table.ForeignKey(
                    name: "FK_AgentSteps_AgentRuns_WorkspaceId_RunId",
                    columns: x => new { x.WorkspaceId, x.RunId },
                    principalSchema: "pharos",
                    principalTable: "AgentRuns",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AgentSteps_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Conversations",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: true),
                AccountId = table.Column<Guid>(type: "uuid", nullable: true),
                Platform = table.Column<string>(type: "text", nullable: false),
                ExternalThreadId = table.Column<string>(type: "text", nullable: false),
                ParticipantAddress = table.Column<string>(type: "text", nullable: false),
                ParticipantName = table.Column<string>(type: "text", nullable: false),
                Subject = table.Column<string>(type: "text", nullable: false),
                Intent = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                DraftReplyText = table.Column<string>(type: "text", nullable: true),
                UnreadCount = table.Column<int>(type: "integer", nullable: false),
                LastMessageAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastInboundAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                MetaWindowExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Conversations", x => x.Id);
                table.UniqueConstraint("AK_Conversations_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_Conversations_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Conversations_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeadAnalyses",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                WeaknessesJson = table.Column<string>(type: "text", nullable: false),
                RecommendedOfferId = table.Column<Guid>(type: "uuid", nullable: true),
                RecommendedOfferName = table.Column<string>(type: "text", nullable: false),
                Rationale = table.Column<string>(type: "text", nullable: false),
                Model = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeadAnalyses", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeadAnalyses_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeadAudits",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetUrl = table.Column<string>(type: "text", nullable: false),
                HasHttps = table.Column<bool>(type: "boolean", nullable: false),
                HttpStatus = table.Column<int>(type: "integer", nullable: false),
                TtfbMs = table.Column<int>(type: "integer", nullable: false),
                HasMobileViewport = table.Column<bool>(type: "boolean", nullable: false),
                HasSeoMeta = table.Column<bool>(type: "boolean", nullable: false),
                HasOnlineOrderingOrBooking = table.Column<bool>(type: "boolean", nullable: false),
                DetectedSocialJson = table.Column<string>(type: "text", nullable: false),
                FindingsJson = table.Column<string>(type: "text", nullable: false),
                AuditedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeadAudits", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeadAudits_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeadContacts",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                Channel = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
                NormalizedHash = table.Column<string>(type: "text", nullable: false),
                PersonName = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeadContacts", x => x.Id);
                table.UniqueConstraint("AK_LeadContacts_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_LeadContacts_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeadDecisions",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                Decision = table.Column<string>(type: "text", nullable: false),
                Reason = table.Column<string>(type: "text", nullable: true),
                DecidedBy = table.Column<string>(type: "text", nullable: false),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeadDecisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeadDecisions_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeadFacts",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                FactType = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
                SourceUrl = table.Column<string>(type: "text", nullable: false),
                SourceName = table.Column<string>(type: "text", nullable: false),
                CollectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeadFacts", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeadFacts_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeadLinks",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                Platform = table.Column<string>(type: "text", nullable: false),
                Url = table.Column<string>(type: "text", nullable: false),
                Label = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeadLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeadLinks_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeadScores",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                IcpVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                Total = table.Column<int>(type: "integer", nullable: false),
                Summary = table.Column<string>(type: "text", nullable: false),
                Model = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeadScores", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeadScores_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Campaigns",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                MarketingPlanId = table.Column<Guid>(type: "uuid", nullable: true),
                SeasonalEventId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "text", nullable: false),
                Channel = table.Column<string>(type: "text", nullable: false),
                Objective = table.Column<string>(type: "text", nullable: false),
                StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                EndsOn = table.Column<DateOnly>(type: "date", nullable: false),
                BudgetEgp = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CreativeAnglesJson = table.Column<string>(type: "text", nullable: false),
                OfferDiscountAr = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Campaigns", x => x.Id);
                table.ForeignKey(
                    name: "FK_Campaigns_MarketingPlans_WorkspaceId_MarketingPlanId",
                    columns: x => new { x.WorkspaceId, x.MarketingPlanId },
                    principalSchema: "pharos",
                    principalTable: "MarketingPlans",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Campaigns_SeasonalEvents_SeasonalEventId",
                    column: x => x.SeasonalEventId,
                    principalSchema: "pharos",
                    principalTable: "SeasonalEvents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Campaigns_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OutreachSequenceSteps",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SequenceId = table.Column<Guid>(type: "uuid", nullable: false),
                StepOrder = table.Column<int>(type: "integer", nullable: false),
                DelayDays = table.Column<int>(type: "integer", nullable: false),
                PromptTemplate = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutreachSequenceSteps", x => x.Id);
                table.ForeignKey(
                    name: "FK_OutreachSequenceSteps_OutreachSequences_SequenceId",
                    column: x => x.SequenceId,
                    principalSchema: "pharos",
                    principalTable: "OutreachSequences",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Deals",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                ServiceOfferId = table.Column<Guid>(type: "uuid", nullable: true),
                Title = table.Column<string>(type: "text", nullable: false),
                Stage = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CurrencyCode = table.Column<string>(type: "text", nullable: false),
                NextAction = table.Column<string>(type: "text", nullable: true),
                NextActionAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Deals", x => x.Id);
                table.UniqueConstraint("AK_Deals_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_Deals_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Deals_ServiceOffers_WorkspaceId_ServiceOfferId",
                    columns: x => new { x.WorkspaceId, x.ServiceOfferId },
                    principalSchema: "pharos",
                    principalTable: "ServiceOffers",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Deals_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Pitches",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                ServiceOfferId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                ApprovedVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                ApprovedContentHash = table.Column<string>(type: "text", nullable: true),
                ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ApprovedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Pitches", x => x.Id);
                table.UniqueConstraint("AK_Pitches_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_Pitches_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Pitches_ServiceOffers_WorkspaceId_ServiceOfferId",
                    columns: x => new { x.WorkspaceId, x.ServiceOfferId },
                    principalSchema: "pharos",
                    principalTable: "ServiceOffers",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Pitches_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BridgeJobs",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ContentItemId = table.Column<Guid>(type: "uuid", nullable: false),
                ContentVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                SkillName = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                PromptText = table.Column<string>(type: "text", nullable: false),
                ParametersJson = table.Column<string>(type: "text", nullable: false),
                OwnerApprovedStepAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ClaimedByWorker = table.Column<string>(type: "text", nullable: true),
                OutputAssetId = table.Column<Guid>(type: "uuid", nullable: true),
                OutputLog = table.Column<string>(type: "text", nullable: true),
                ErrorMessage = table.Column<string>(type: "text", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BridgeJobs", x => x.Id);
                table.ForeignKey(
                    name: "FK_BridgeJobs_ContentItems_WorkspaceId_ContentItemId",
                    columns: x => new { x.WorkspaceId, x.ContentItemId },
                    principalSchema: "pharos",
                    principalTable: "ContentItems",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BridgeJobs_ContentVersions_WorkspaceId_ContentVersionId",
                    columns: x => new { x.WorkspaceId, x.ContentVersionId },
                    principalSchema: "pharos",
                    principalTable: "ContentVersions",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ContentAssets",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ContentVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                FileName = table.Column<string>(type: "text", nullable: false),
                ContentType = table.Column<string>(type: "text", nullable: false),
                SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                StoragePath = table.Column<string>(type: "text", nullable: false),
                Source = table.Column<string>(type: "text", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContentAssets", x => x.Id);
                table.ForeignKey(
                    name: "FK_ContentAssets_ContentVersions_WorkspaceId_ContentVersionId",
                    columns: x => new { x.WorkspaceId, x.ContentVersionId },
                    principalSchema: "pharos",
                    principalTable: "ContentVersions",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProposalEvidences",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ProposalId = table.Column<Guid>(type: "uuid", nullable: false),
                DealId = table.Column<Guid>(type: "uuid", nullable: false),
                Result = table.Column<string>(type: "text", nullable: false),
                Industry = table.Column<string>(type: "text", nullable: false),
                City = table.Column<string>(type: "text", nullable: false),
                FinalValue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PersuasionApproach = table.Column<string>(type: "text", nullable: false),
                SignalSummaryAr = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProposalEvidences", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProposalEvidences_IcpChangeProposals_WorkspaceId_ProposalId",
                    columns: x => new { x.WorkspaceId, x.ProposalId },
                    principalSchema: "pharos",
                    principalTable: "IcpChangeProposals",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PublishJobs",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ContentItemId = table.Column<Guid>(type: "uuid", nullable: false),
                ContentVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                Platform = table.Column<string>(type: "text", nullable: false),
                IdempotencyKey = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                ScheduledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExternalPostId = table.Column<string>(type: "text", nullable: true),
                ExternalPostUrl = table.Column<string>(type: "text", nullable: true),
                ErrorMessage = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublishJobs", x => x.Id);
                table.ForeignKey(
                    name: "FK_PublishJobs_ConnectedAccounts_WorkspaceId_AccountId",
                    columns: x => new { x.WorkspaceId, x.AccountId },
                    principalSchema: "pharos",
                    principalTable: "ConnectedAccounts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PublishJobs_ContentItems_WorkspaceId_ContentItemId",
                    columns: x => new { x.WorkspaceId, x.ContentItemId },
                    principalSchema: "pharos",
                    principalTable: "ContentItems",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PublishJobs_ContentVersions_WorkspaceId_ContentVersionId",
                    columns: x => new { x.WorkspaceId, x.ContentVersionId },
                    principalSchema: "pharos",
                    principalTable: "ContentVersions",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SendingQuotas",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                DateCairo = table.Column<string>(type: "text", nullable: false),
                WarmUpStage = table.Column<int>(type: "integer", nullable: false),
                DailyLimit = table.Column<int>(type: "integer", nullable: false),
                SentCount = table.Column<int>(type: "integer", nullable: false),
                BounceCount = table.Column<int>(type: "integer", nullable: false),
                ComplaintCount = table.Column<int>(type: "integer", nullable: false),
                AutoPaused = table.Column<bool>(type: "boolean", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SendingQuotas", x => x.Id);
                table.ForeignKey(
                    name: "FK_SendingQuotas_ConnectedAccounts_WorkspaceId_AccountId",
                    columns: x => new { x.WorkspaceId, x.AccountId },
                    principalSchema: "pharos",
                    principalTable: "ConnectedAccounts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Messages",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                OutreachMessageId = table.Column<Guid>(type: "uuid", nullable: true),
                Direction = table.Column<string>(type: "text", nullable: false),
                SenderAddress = table.Column<string>(type: "text", nullable: false),
                BodyText = table.Column<string>(type: "text", nullable: false),
                ExternalMessageId = table.Column<string>(type: "text", nullable: true),
                SentOrReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Messages", x => x.Id);
                table.ForeignKey(
                    name: "FK_Messages_Conversations_WorkspaceId_ConversationId",
                    columns: x => new { x.WorkspaceId, x.ConversationId },
                    principalSchema: "pharos",
                    principalTable: "Conversations",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ContactPermissions",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                ContactId = table.Column<Guid>(type: "uuid", nullable: false),
                Basis = table.Column<string>(type: "text", nullable: false),
                EvidenceText = table.Column<string>(type: "text", nullable: false),
                EvidenceUrl = table.Column<string>(type: "text", nullable: true),
                GrantedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ContactPermissions", x => x.Id);
                table.ForeignKey(
                    name: "FK_ContactPermissions_LeadContacts_WorkspaceId_ContactId",
                    columns: x => new { x.WorkspaceId, x.ContactId },
                    principalSchema: "pharos",
                    principalTable: "LeadContacts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeadScoreItems",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ScoreId = table.Column<Guid>(type: "uuid", nullable: false),
                FactId = table.Column<Guid>(type: "uuid", nullable: true),
                Criterion = table.Column<string>(type: "text", nullable: false),
                RawScore = table.Column<int>(type: "integer", nullable: false),
                Weight = table.Column<int>(type: "integer", nullable: false),
                Reason = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeadScoreItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeadScoreItems_LeadScores_ScoreId",
                    column: x => x.ScoreId,
                    principalSchema: "pharos",
                    principalTable: "LeadScores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DealActivities",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                DealId = table.Column<Guid>(type: "uuid", nullable: false),
                ActivityType = table.Column<string>(type: "text", nullable: false),
                Summary = table.Column<string>(type: "text", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DealActivities", x => x.Id);
                table.ForeignKey(
                    name: "FK_DealActivities_Deals_WorkspaceId_DealId",
                    columns: x => new { x.WorkspaceId, x.DealId },
                    principalSchema: "pharos",
                    principalTable: "Deals",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DealOutcomes",
            schema: "pharos",
            columns: table => new
            {
                DealId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Result = table.Column<string>(type: "text", nullable: false),
                Industry = table.Column<string>(type: "text", nullable: false),
                PersuasionApproach = table.Column<string>(type: "text", nullable: false),
                BudgetRange = table.Column<string>(type: "text", nullable: false),
                FinalValue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                LossReason = table.Column<string>(type: "text", nullable: true),
                LeadSnapshotJson = table.Column<string>(type: "text", nullable: false),
                ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DealOutcomes", x => x.DealId);
                table.ForeignKey(
                    name: "FK_DealOutcomes_Deals_WorkspaceId_DealId",
                    columns: x => new { x.WorkspaceId, x.DealId },
                    principalSchema: "pharos",
                    principalTable: "Deals",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DealStageHistories",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                DealId = table.Column<Guid>(type: "uuid", nullable: false),
                FromStage = table.Column<string>(type: "text", nullable: false),
                ToStage = table.Column<string>(type: "text", nullable: false),
                ChangedBy = table.Column<string>(type: "text", nullable: false),
                Note = table.Column<string>(type: "text", nullable: true),
                ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DealStageHistories", x => x.Id);
                table.ForeignKey(
                    name: "FK_DealStageHistories_Deals_WorkspaceId_DealId",
                    columns: x => new { x.WorkspaceId, x.DealId },
                    principalSchema: "pharos",
                    principalTable: "Deals",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PitchVersions",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                PitchId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Language = table.Column<string>(type: "text", nullable: false),
                Channel = table.Column<string>(type: "text", nullable: false),
                Subject = table.Column<string>(type: "text", nullable: false),
                BodyContent = table.Column<string>(type: "text", nullable: false),
                WhatsAppScript = table.Column<string>(type: "text", nullable: false),
                CallScript = table.Column<string>(type: "text", nullable: false),
                ContentHash = table.Column<string>(type: "text", nullable: false),
                EvidenceFactIdsJson = table.Column<string>(type: "text", nullable: false),
                OfferPriceSnapshotJson = table.Column<string>(type: "text", nullable: false),
                ModelUsed = table.Column<string>(type: "text", nullable: false),
                OwnerFeedbackNote = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PitchVersions", x => x.Id);
                table.UniqueConstraint("AK_PitchVersions_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_PitchVersions_Pitches_WorkspaceId_PitchId",
                    columns: x => new { x.WorkspaceId, x.PitchId },
                    principalSchema: "pharos",
                    principalTable: "Pitches",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OutreachMessages",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                PitchVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                SequenceId = table.Column<Guid>(type: "uuid", nullable: true),
                ContactId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: true),
                DeliveryMode = table.Column<string>(type: "text", nullable: false),
                Channel = table.Column<string>(type: "text", nullable: false),
                SequenceStep = table.Column<int>(type: "integer", nullable: false),
                IdempotencyKey = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                BlockReason = table.Column<string>(type: "text", nullable: true),
                PermissionBasis = table.Column<string>(type: "text", nullable: false),
                ApprovedContentHash = table.Column<string>(type: "text", nullable: false),
                UnsubscribeTokenHash = table.Column<string>(type: "text", nullable: true),
                AssistedOutcome = table.Column<string>(type: "text", nullable: true),
                AssistedNotes = table.Column<string>(type: "text", nullable: true),
                ScheduledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExternalThreadId = table.Column<string>(type: "text", nullable: true),
                ExternalMessageId = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutreachMessages", x => x.Id);
                table.UniqueConstraint("AK_OutreachMessages_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_OutreachMessages_ConnectedAccounts_WorkspaceId_AccountId",
                    columns: x => new { x.WorkspaceId, x.AccountId },
                    principalSchema: "pharos",
                    principalTable: "ConnectedAccounts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OutreachMessages_LeadContacts_WorkspaceId_ContactId",
                    columns: x => new { x.WorkspaceId, x.ContactId },
                    principalSchema: "pharos",
                    principalTable: "LeadContacts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OutreachMessages_PitchVersions_WorkspaceId_PitchVersionId",
                    columns: x => new { x.WorkspaceId, x.PitchVersionId },
                    principalSchema: "pharos",
                    principalTable: "PitchVersions",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OutreachMessages_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Presentations",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                PitchVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                ThemeAccentHex = table.Column<string>(type: "text", nullable: false),
                TemplateKey = table.Column<string>(type: "text", nullable: false),
                SlidesJson = table.Column<string>(type: "text", nullable: false),
                PublicTokenHash = table.Column<string>(type: "text", nullable: false),
                PublicTokenCipherText = table.Column<string>(type: "text", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ViewCount = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Presentations", x => x.Id);
                table.UniqueConstraint("AK_Presentations_WorkspaceId_Id", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_Presentations_PitchVersions_WorkspaceId_PitchVersionId",
                    columns: x => new { x.WorkspaceId, x.PitchVersionId },
                    principalSchema: "pharos",
                    principalTable: "PitchVersions",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PresentationViews",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                PresentationId = table.Column<Guid>(type: "uuid", nullable: false),
                SessionFingerprintHash = table.Column<string>(type: "text", nullable: false),
                MaxSlideReached = table.Column<int>(type: "integer", nullable: false),
                DurationSeconds = table.Column<int>(type: "integer", nullable: false),
                ViewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PresentationViews", x => x.Id);
                table.ForeignKey(
                    name: "FK_PresentationViews_Presentations_WorkspaceId_PresentationId",
                    columns: x => new { x.WorkspaceId, x.PresentationId },
                    principalSchema: "pharos",
                    principalTable: "Presentations",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AgentEvents_RunId_Sequence",
            schema: "pharos",
            table: "AgentEvents",
            columns: new[] { "RunId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentEvents_WorkspaceId_RunId",
            schema: "pharos",
            table: "AgentEvents",
            columns: new[] { "WorkspaceId", "RunId" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentRuns_BatchId",
            schema: "pharos",
            table: "AgentRuns",
            column: "BatchId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentRuns_WorkspaceId_Status",
            schema: "pharos",
            table: "AgentRuns",
            columns: new[] { "WorkspaceId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentSteps_WorkspaceId_LeadId",
            schema: "pharos",
            table: "AgentSteps",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_AgentSteps_WorkspaceId_RunId",
            schema: "pharos",
            table: "AgentSteps",
            columns: new[] { "WorkspaceId", "RunId" });

        migrationBuilder.CreateIndex(
            name: "IX_AiUsageRecords_WorkspaceId",
            schema: "pharos",
            table: "AiUsageRecords",
            column: "WorkspaceId");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_CreatedAt",
            schema: "pharos",
            table: "AuditLogs",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_WorkspaceId_CreatedAt",
            schema: "pharos",
            table: "AuditLogs",
            columns: new[] { "WorkspaceId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_BrandProfiles_WorkspaceId",
            schema: "pharos",
            table: "BrandProfiles",
            column: "WorkspaceId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BridgeJobs_Status_CreatedAt",
            schema: "pharos",
            table: "BridgeJobs",
            columns: new[] { "Status", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_BridgeJobs_WorkspaceId_ContentItemId",
            schema: "pharos",
            table: "BridgeJobs",
            columns: new[] { "WorkspaceId", "ContentItemId" });

        migrationBuilder.CreateIndex(
            name: "IX_BridgeJobs_WorkspaceId_ContentVersionId",
            schema: "pharos",
            table: "BridgeJobs",
            columns: new[] { "WorkspaceId", "ContentVersionId" });

        migrationBuilder.CreateIndex(
            name: "IX_BudgetLimits_WorkspaceId_Period",
            schema: "pharos",
            table: "BudgetLimits",
            columns: new[] { "WorkspaceId", "Period" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Campaigns_SeasonalEventId",
            schema: "pharos",
            table: "Campaigns",
            column: "SeasonalEventId");

        migrationBuilder.CreateIndex(
            name: "IX_Campaigns_WorkspaceId_MarketingPlanId",
            schema: "pharos",
            table: "Campaigns",
            columns: new[] { "WorkspaceId", "MarketingPlanId" });

        migrationBuilder.CreateIndex(
            name: "IX_Campaigns_WorkspaceId_StartsOn_EndsOn",
            schema: "pharos",
            table: "Campaigns",
            columns: new[] { "WorkspaceId", "StartsOn", "EndsOn" });

        migrationBuilder.CreateIndex(
            name: "IX_ConnectedAccounts_CredentialId",
            schema: "pharos",
            table: "ConnectedAccounts",
            column: "CredentialId");

        migrationBuilder.CreateIndex(
            name: "IX_ContactPermissions_WorkspaceId_ContactId",
            schema: "pharos",
            table: "ContactPermissions",
            columns: new[] { "WorkspaceId", "ContactId" });

        migrationBuilder.CreateIndex(
            name: "IX_ContentAssets_WorkspaceId_ContentVersionId",
            schema: "pharos",
            table: "ContentAssets",
            columns: new[] { "WorkspaceId", "ContentVersionId" });

        migrationBuilder.CreateIndex(
            name: "IX_ContentItems_WorkspaceId_PlannedAt",
            schema: "pharos",
            table: "ContentItems",
            columns: new[] { "WorkspaceId", "PlannedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ContentItems_WorkspaceId_Status",
            schema: "pharos",
            table: "ContentItems",
            columns: new[] { "WorkspaceId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_ContentStageRecords_ContentItemId_StageOrder",
            schema: "pharos",
            table: "ContentStageRecords",
            columns: new[] { "ContentItemId", "StageOrder" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ContentStageRecords_WorkspaceId_ContentItemId",
            schema: "pharos",
            table: "ContentStageRecords",
            columns: new[] { "WorkspaceId", "ContentItemId" });

        migrationBuilder.CreateIndex(
            name: "IX_ContentVersions_ContentItemId_Version",
            schema: "pharos",
            table: "ContentVersions",
            columns: new[] { "ContentItemId", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ContentVersions_WorkspaceId_ContentItemId",
            schema: "pharos",
            table: "ContentVersions",
            columns: new[] { "WorkspaceId", "ContentItemId" });

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_WorkspaceId_ExternalThreadId",
            schema: "pharos",
            table: "Conversations",
            columns: new[] { "WorkspaceId", "ExternalThreadId" });

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_WorkspaceId_LastMessageAt",
            schema: "pharos",
            table: "Conversations",
            columns: new[] { "WorkspaceId", "LastMessageAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_WorkspaceId_LeadId",
            schema: "pharos",
            table: "Conversations",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_DailyBriefs_DateCairo",
            schema: "pharos",
            table: "DailyBriefs",
            column: "DateCairo",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DealActivities_WorkspaceId_DealId",
            schema: "pharos",
            table: "DealActivities",
            columns: new[] { "WorkspaceId", "DealId" });

        migrationBuilder.CreateIndex(
            name: "IX_DealOutcomes_WorkspaceId_DealId",
            schema: "pharos",
            table: "DealOutcomes",
            columns: new[] { "WorkspaceId", "DealId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Deals_WorkspaceId_LeadId",
            schema: "pharos",
            table: "Deals",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_Deals_WorkspaceId_NextActionAt",
            schema: "pharos",
            table: "Deals",
            columns: new[] { "WorkspaceId", "NextActionAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Deals_WorkspaceId_ServiceOfferId",
            schema: "pharos",
            table: "Deals",
            columns: new[] { "WorkspaceId", "ServiceOfferId" });

        migrationBuilder.CreateIndex(
            name: "IX_Deals_WorkspaceId_Stage",
            schema: "pharos",
            table: "Deals",
            columns: new[] { "WorkspaceId", "Stage" });

        migrationBuilder.CreateIndex(
            name: "IX_DealStageHistories_WorkspaceId_DealId",
            schema: "pharos",
            table: "DealStageHistories",
            columns: new[] { "WorkspaceId", "DealId" });

        migrationBuilder.CreateIndex(
            name: "IX_FawzyActionCards_ConversationId",
            schema: "pharos",
            table: "FawzyActionCards",
            column: "ConversationId");

        migrationBuilder.CreateIndex(
            name: "IX_FawzyActionCards_Status_CreatedAt",
            schema: "pharos",
            table: "FawzyActionCards",
            columns: new[] { "Status", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_FawzyConversations_LastActiveAt",
            schema: "pharos",
            table: "FawzyConversations",
            column: "LastActiveAt");

        migrationBuilder.CreateIndex(
            name: "IX_FawzyKnowledgeChunks_DocumentId_ChunkIndex",
            schema: "pharos",
            table: "FawzyKnowledgeChunks",
            columns: new[] { "DocumentId", "ChunkIndex" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FawzyKnowledgeDocuments_FileName",
            schema: "pharos",
            table: "FawzyKnowledgeDocuments",
            column: "FileName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FawzyMemoryEntries_Category_Importance",
            schema: "pharos",
            table: "FawzyMemoryEntries",
            columns: new[] { "Category", "Importance" });

        migrationBuilder.CreateIndex(
            name: "IX_FawzyMemoryEntries_Key",
            schema: "pharos",
            table: "FawzyMemoryEntries",
            column: "Key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FawzyMessages_ConversationId_CreatedAt",
            schema: "pharos",
            table: "FawzyMessages",
            columns: new[] { "ConversationId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_IcpChangeProposals_WorkspaceId_BaseVersionId",
            schema: "pharos",
            table: "IcpChangeProposals",
            columns: new[] { "WorkspaceId", "BaseVersionId" });

        migrationBuilder.CreateIndex(
            name: "IX_IcpChangeProposals_WorkspaceId_Status_CreatedAt",
            schema: "pharos",
            table: "IcpChangeProposals",
            columns: new[] { "WorkspaceId", "Status", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_IcpVersions_WorkspaceId_Version",
            schema: "pharos",
            table: "IcpVersions",
            columns: new[] { "WorkspaceId", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_IntegrationCredentials_WorkspaceId_Id",
            schema: "pharos",
            table: "IntegrationCredentials",
            columns: new[] { "WorkspaceId", "Id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_IntegrationCredentials_WorkspaceId_Provider",
            schema: "pharos",
            table: "IntegrationCredentials",
            columns: new[] { "WorkspaceId", "Provider" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LeadAnalyses_WorkspaceId_LeadId",
            schema: "pharos",
            table: "LeadAnalyses",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeadAudits_WorkspaceId_LeadId",
            schema: "pharos",
            table: "LeadAudits",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeadContacts_NormalizedHash",
            schema: "pharos",
            table: "LeadContacts",
            column: "NormalizedHash");

        migrationBuilder.CreateIndex(
            name: "IX_LeadContacts_WorkspaceId_LeadId",
            schema: "pharos",
            table: "LeadContacts",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeadDecisions_WorkspaceId_LeadId",
            schema: "pharos",
            table: "LeadDecisions",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeadFacts_WorkspaceId_LeadId",
            schema: "pharos",
            table: "LeadFacts",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeadLinks_WorkspaceId_LeadId",
            schema: "pharos",
            table: "LeadLinks",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_Leads_WorkspaceId_DedupeKey",
            schema: "pharos",
            table: "Leads",
            columns: new[] { "WorkspaceId", "DedupeKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Leads_WorkspaceId_Stage_CurrentScore",
            schema: "pharos",
            table: "Leads",
            columns: new[] { "WorkspaceId", "Stage", "CurrentScore" });

        migrationBuilder.CreateIndex(
            name: "IX_LeadScoreItems_ScoreId",
            schema: "pharos",
            table: "LeadScoreItems",
            column: "ScoreId");

        migrationBuilder.CreateIndex(
            name: "IX_LeadScores_WorkspaceId_LeadId",
            schema: "pharos",
            table: "LeadScores",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeadSourceConfigs_WorkspaceId_SourceKey",
            schema: "pharos",
            table: "LeadSourceConfigs",
            columns: new[] { "WorkspaceId", "SourceKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MarketingPlans_PrimarySkillId",
            schema: "pharos",
            table: "MarketingPlans",
            column: "PrimarySkillId");

        migrationBuilder.CreateIndex(
            name: "IX_MarketingPlans_SeasonalEventId",
            schema: "pharos",
            table: "MarketingPlans",
            column: "SeasonalEventId");

        migrationBuilder.CreateIndex(
            name: "IX_MarketingPlans_WorkspaceId_PlanType_Status",
            schema: "pharos",
            table: "MarketingPlans",
            columns: new[] { "WorkspaceId", "PlanType", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_MarketingSkills_Slug",
            schema: "pharos",
            table: "MarketingSkills",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Messages_ConversationId_SentOrReceivedAt",
            schema: "pharos",
            table: "Messages",
            columns: new[] { "ConversationId", "SentOrReceivedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Messages_WorkspaceId_ConversationId",
            schema: "pharos",
            table: "Messages",
            columns: new[] { "WorkspaceId", "ConversationId" });

        migrationBuilder.CreateIndex(
            name: "IX_Messages_WorkspaceId_ExternalMessageId",
            schema: "pharos",
            table: "Messages",
            columns: new[] { "WorkspaceId", "ExternalMessageId" });

        migrationBuilder.CreateIndex(
            name: "IX_OutreachMessages_IdempotencyKey",
            schema: "pharos",
            table: "OutreachMessages",
            column: "IdempotencyKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutreachMessages_UnsubscribeTokenHash",
            schema: "pharos",
            table: "OutreachMessages",
            column: "UnsubscribeTokenHash");

        migrationBuilder.CreateIndex(
            name: "IX_OutreachMessages_WorkspaceId_AccountId",
            schema: "pharos",
            table: "OutreachMessages",
            columns: new[] { "WorkspaceId", "AccountId" });

        migrationBuilder.CreateIndex(
            name: "IX_OutreachMessages_WorkspaceId_ContactId",
            schema: "pharos",
            table: "OutreachMessages",
            columns: new[] { "WorkspaceId", "ContactId" });

        migrationBuilder.CreateIndex(
            name: "IX_OutreachMessages_WorkspaceId_PitchVersionId",
            schema: "pharos",
            table: "OutreachMessages",
            columns: new[] { "WorkspaceId", "PitchVersionId" });

        migrationBuilder.CreateIndex(
            name: "IX_OutreachMessages_WorkspaceId_Status_ScheduledAt",
            schema: "pharos",
            table: "OutreachMessages",
            columns: new[] { "WorkspaceId", "Status", "ScheduledAt" });

        migrationBuilder.CreateIndex(
            name: "IX_OutreachSequenceSteps_SequenceId_StepOrder",
            schema: "pharos",
            table: "OutreachSequenceSteps",
            columns: new[] { "SequenceId", "StepOrder" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OwnerUsers_Email",
            schema: "pharos",
            table: "OwnerUsers",
            column: "Email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Pitches_WorkspaceId_LeadId",
            schema: "pharos",
            table: "Pitches",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_Pitches_WorkspaceId_ServiceOfferId",
            schema: "pharos",
            table: "Pitches",
            columns: new[] { "WorkspaceId", "ServiceOfferId" });

        migrationBuilder.CreateIndex(
            name: "IX_Pitches_WorkspaceId_Status",
            schema: "pharos",
            table: "Pitches",
            columns: new[] { "WorkspaceId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_PitchVersions_PitchId_Version",
            schema: "pharos",
            table: "PitchVersions",
            columns: new[] { "PitchId", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PitchVersions_WorkspaceId_PitchId",
            schema: "pharos",
            table: "PitchVersions",
            columns: new[] { "WorkspaceId", "PitchId" });

        migrationBuilder.CreateIndex(
            name: "IX_Presentations_PublicTokenHash",
            schema: "pharos",
            table: "Presentations",
            column: "PublicTokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Presentations_WorkspaceId_PitchVersionId",
            schema: "pharos",
            table: "Presentations",
            columns: new[] { "WorkspaceId", "PitchVersionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PresentationViews_PresentationId_SessionFingerprintHash",
            schema: "pharos",
            table: "PresentationViews",
            columns: new[] { "PresentationId", "SessionFingerprintHash" });

        migrationBuilder.CreateIndex(
            name: "IX_PresentationViews_WorkspaceId_PresentationId",
            schema: "pharos",
            table: "PresentationViews",
            columns: new[] { "WorkspaceId", "PresentationId" });

        migrationBuilder.CreateIndex(
            name: "IX_ProposalEvidences_WorkspaceId_ProposalId",
            schema: "pharos",
            table: "ProposalEvidences",
            columns: new[] { "WorkspaceId", "ProposalId" });

        migrationBuilder.CreateIndex(
            name: "IX_PublishJobs_IdempotencyKey",
            schema: "pharos",
            table: "PublishJobs",
            column: "IdempotencyKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PublishJobs_WorkspaceId_AccountId",
            schema: "pharos",
            table: "PublishJobs",
            columns: new[] { "WorkspaceId", "AccountId" });

        migrationBuilder.CreateIndex(
            name: "IX_PublishJobs_WorkspaceId_ContentItemId",
            schema: "pharos",
            table: "PublishJobs",
            columns: new[] { "WorkspaceId", "ContentItemId" });

        migrationBuilder.CreateIndex(
            name: "IX_PublishJobs_WorkspaceId_ContentVersionId",
            schema: "pharos",
            table: "PublishJobs",
            columns: new[] { "WorkspaceId", "ContentVersionId" });

        migrationBuilder.CreateIndex(
            name: "IX_PublishJobs_WorkspaceId_Status_ScheduledAt",
            schema: "pharos",
            table: "PublishJobs",
            columns: new[] { "WorkspaceId", "Status", "ScheduledAt" });

        migrationBuilder.CreateIndex(
            name: "IX_RunBatches_IdempotencyKey",
            schema: "pharos",
            table: "RunBatches",
            column: "IdempotencyKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SeasonalEvents_Slug",
            schema: "pharos",
            table: "SeasonalEvents",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SeasonalEvents_StartsOn",
            schema: "pharos",
            table: "SeasonalEvents",
            column: "StartsOn");

        migrationBuilder.CreateIndex(
            name: "IX_SendingQuotas_WorkspaceId_AccountId_DateCairo",
            schema: "pharos",
            table: "SendingQuotas",
            columns: new[] { "WorkspaceId", "AccountId", "DateCairo" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Suppressions_Channel_NormalizedHash",
            schema: "pharos",
            table: "Suppressions",
            columns: new[] { "Channel", "NormalizedHash" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WorkspaceMembers_UserId",
            schema: "pharos",
            table: "WorkspaceMembers",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkspaceMembers_WorkspaceId_UserId",
            schema: "pharos",
            table: "WorkspaceMembers",
            columns: new[] { "WorkspaceId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Workspaces_Slug",
            schema: "pharos",
            table: "Workspaces",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WorkspaceSettings_WorkspaceId",
            schema: "pharos",
            table: "WorkspaceSettings",
            column: "WorkspaceId",
            unique: true);

        // An account may only use a key of its own workspace, enforced by the database itself
        migrationBuilder.Sql("""
            CREATE FUNCTION pharos.check_account_credential() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW."CredentialId" IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM pharos."IntegrationCredentials" c
                    WHERE c."Id" = NEW."CredentialId" AND c."WorkspaceId" = NEW."WorkspaceId")
                THEN RAISE EXCEPTION 'CROSS_WORKSPACE_CREDENTIAL_FK';
                END IF;
                RETURN NEW;
            END $$;

            CREATE TRIGGER trg_connected_accounts_same_workspace_credential
            BEFORE INSERT OR UPDATE ON pharos."ConnectedAccounts"
            FOR EACH ROW EXECUTE FUNCTION pharos.check_account_credential();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP FUNCTION IF EXISTS pharos.check_account_credential() CASCADE;");

        migrationBuilder.DropTable(
            name: "AgentEvents",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "AgentSteps",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "AiUsageRecords",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "AuditLogs",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "BrandProfiles",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "BridgeJobs",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "BudgetLimits",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "Campaigns",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "ContactPermissions",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "ContentAssets",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "ContentStageRecords",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "DailyBriefs",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "DealActivities",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "DealOutcomes",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "DealStageHistories",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "FawzyActionCards",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "FawzyKnowledgeChunks",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "FawzyMemoryEntries",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "FawzyMessages",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "LeadAnalyses",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "LeadAudits",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "LeadDecisions",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "LeadFacts",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "LeadLinks",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "LeadScoreItems",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "LeadSourceConfigs",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "Messages",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "OutreachMessages",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "OutreachSequenceSteps",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "PresentationViews",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "ProposalEvidences",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "PublishJobs",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "SendingQuotas",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "Suppressions",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "SystemSettings",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "WorkspaceMembers",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "WorkspaceSettings",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "AgentRuns",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "MarketingPlans",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "Deals",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "FawzyKnowledgeDocuments",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "FawzyConversations",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "LeadScores",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "Conversations",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "LeadContacts",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "OutreachSequences",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "Presentations",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "IcpChangeProposals",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "ContentVersions",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "ConnectedAccounts",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "OwnerUsers",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "RunBatches",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "MarketingSkills",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "SeasonalEvents",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "PitchVersions",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "IcpVersions",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "ContentItems",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "IntegrationCredentials",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "Pitches",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "Leads",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "ServiceOffers",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "Workspaces",
            schema: "pharos");
    }
}
