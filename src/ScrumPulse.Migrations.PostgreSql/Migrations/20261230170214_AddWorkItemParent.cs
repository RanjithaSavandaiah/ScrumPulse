using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScrumPulse.Migrations.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261230170214_AddWorkItemParent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ParentBoardState",
            table: "WorkItems",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ParentKey",
            table: "WorkItems",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ParentStatus",
            table: "WorkItems",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ParentType",
            table: "WorkItems",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TitleFingerprint",
            table: "WorkItems",
            type: "character varying(32)",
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
