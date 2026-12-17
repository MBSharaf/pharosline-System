using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pharos.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217205823_OwnerDevices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "OwnerDevices",
            schema: "pharos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Endpoint = table.Column<string>(type: "text", nullable: false),
                P256dh = table.Column<string>(type: "text", nullable: false),
                Auth = table.Column<string>(type: "text", nullable: false),
                Label = table.Column<string>(type: "text", nullable: false),
                LastDeliveredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OwnerDevices", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OwnerDevices_Endpoint",
            schema: "pharos",
            table: "OwnerDevices",
            column: "Endpoint",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "OwnerDevices",
            schema: "pharos");
    }
}
