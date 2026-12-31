using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScrumPulse.Migrations.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261230170240_AddWorkItemParent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ParentBoardState",
            table: "WorkItems",
            type: "TEXT",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ParentKey",
            table: "WorkItems",
            type: "TEXT",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ParentStatus",
            table: "WorkItems",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ParentType",
            table: "WorkItems",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TitleFingerprint",
            table: "WorkItems",
            type: "TEXT",
            maxLength: 32,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_TeamId_ParentKey",
            table: "WorkItems",
            columns: new[] { "TeamId", "ParentKey" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_WorkItems_TeamId_ParentKey",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "ParentBoardState",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "ParentKey",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "ParentStatus",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "ParentType",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "TitleFingerprint",
            table: "WorkItems");
    }
}
