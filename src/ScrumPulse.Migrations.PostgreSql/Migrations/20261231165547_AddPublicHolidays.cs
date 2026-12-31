using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScrumPulse.Migrations.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261231165547_AddPublicHolidays : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PublicHolidays",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Location = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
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
