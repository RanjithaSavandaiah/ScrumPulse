using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScrumPulse.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261231165556_AddPublicHolidays : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PublicHolidays",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Location = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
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
                table.PrimaryKey("PK_PublicHolidays", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PublicHolidays_TeamId_Date_Location",
            table: "PublicHolidays",
            columns: new[] { "TeamId", "Date", "Location" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PublicHolidays");
    }
}
