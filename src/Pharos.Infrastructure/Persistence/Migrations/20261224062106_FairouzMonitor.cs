using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pharos.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224062106_FairouzMonitor : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "FawzyExamRuns",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Total = table.Column<int>(type: "integer", nullable: false),
                Answered = table.Column<int>(type: "integer", nullable: false),
                Passed = table.Column<int>(type: "integer", nullable: false),
                ResultsJson = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FawzyExamRuns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "FawzyTraces",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Channel = table.Column<string>(type: "text", nullable: false),
                Question = table.Column<string>(type: "text", nullable: false),
                Answer = table.Column<string>(type: "text", nullable: false),
                Model = table.Column<string>(type: "text", nullable: false),
                UsedAi = table.Column<bool>(type: "boolean", nullable: false),
                TotalMs = table.Column<int>(type: "integer", nullable: false),
                StepsJson = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FawzyTraces", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_FawzyExamRuns_CreatedAt",
            schema: "pharos",
            table: "FawzyExamRuns",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_FawzyTraces_CreatedAt",
            schema: "pharos",
            table: "FawzyTraces",
            column: "CreatedAt");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "FawzyExamRuns",
            schema: "pharos");

        migrationBuilder.DropTable(
            name: "FawzyTraces",
            schema: "pharos");
    }
}
