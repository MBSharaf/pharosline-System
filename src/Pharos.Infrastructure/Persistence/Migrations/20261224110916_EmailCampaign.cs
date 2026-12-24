using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pharos.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224110916_EmailCampaign : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EmailCampaignLeads",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                LeadId = table.Column<Guid>(type: "uuid", nullable: true),
                Code = table.Column<string>(type: "text", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Country = table.Column<string>(type: "text", nullable: false),
                Company = table.Column<string>(type: "text", nullable: false),
                PersonName = table.Column<string>(type: "text", nullable: false),
                JobTitle = table.Column<string>(type: "text", nullable: false),
                Department = table.Column<string>(type: "text", nullable: false),
                Email = table.Column<string>(type: "text", nullable: false),
                EmailStatus = table.Column<string>(type: "text", nullable: false),
                Phone = table.Column<string>(type: "text", nullable: false),
                LinkedIn = table.Column<string>(type: "text", nullable: false),
                Website = table.Column<string>(type: "text", nullable: false),
                Subject = table.Column<string>(type: "text", nullable: false),
                Body = table.Column<string>(type: "text", nullable: false),
                FollowUp = table.Column<string>(type: "text", nullable: false),
                Review = table.Column<string>(type: "text", nullable: false),
                ContentHash = table.Column<string>(type: "text", nullable: false),
                ApprovedHash = table.Column<string>(type: "text", nullable: true),
                InSheet = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                MessageId = table.Column<string>(type: "text", nullable: true),
                FollowUpSentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FollowUpMessageId = table.Column<string>(type: "text", nullable: true),
                RepliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                BouncedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UnsubscribeTokenHash = table.Column<string>(type: "text", nullable: true),
                FollowUpTokenHash = table.Column<string>(type: "text", nullable: true),
                LastError = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmailCampaignLeads", x => x.Id);
                table.ForeignKey(
                    name: "FK_EmailCampaignLeads_Leads_WorkspaceId_LeadId",
                    columns: x => new { x.WorkspaceId, x.LeadId },
                    principalSchema: "pharos",
                    principalTable: "Leads",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EmailCampaignStates",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                IsRunning = table.Column<bool>(type: "boolean", nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                StopReason = table.Column<string>(type: "text", nullable: true),
                SheetSource = table.Column<string>(type: "text", nullable: true),
                LastSyncAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastSyncError = table.Column<string>(type: "text", nullable: true),
                LastChangeAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastChangeSummary = table.Column<string>(type: "text", nullable: true),
                LastMailboxCheckAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastMailboxError = table.Column<string>(type: "text", nullable: true),
                LastSentCode = table.Column<string>(type: "text", nullable: true),
                FailuresInARow = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmailCampaignStates", x => x.Id);
                table.ForeignKey(
                    name: "FK_EmailCampaignStates_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalSchema: "pharos",
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EmailCampaignLeads_FollowUpTokenHash",
            schema: "pharos",
            table: "EmailCampaignLeads",
            column: "FollowUpTokenHash");

        migrationBuilder.CreateIndex(
            name: "IX_EmailCampaignLeads_UnsubscribeTokenHash",
            schema: "pharos",
            table: "EmailCampaignLeads",
            column: "UnsubscribeTokenHash");

        migrationBuilder.CreateIndex(
            name: "IX_EmailCampaignLeads_WorkspaceId_Code",
            schema: "pharos",
            table: "EmailCampaignLeads",
            columns: new[] { "WorkspaceId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EmailCampaignLeads_WorkspaceId_LeadId",
            schema: "pharos",
            table: "EmailCampaignLeads",
            columns: new[] { "WorkspaceId", "LeadId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmailCampaignStates_WorkspaceId",
            schema: "pharos",
            table: "EmailCampaignStates",
            column: "WorkspaceId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EmailCampaignLeads",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "EmailCampaignStates",
            schema: "pharos");
    }
}
