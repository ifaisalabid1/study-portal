using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyPortal.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261126184922_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                UserId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                EntityType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                EntityId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Action = table.Column<int>(type: "INTEGER", nullable: false),
                OccurredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                ChangesJson = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Categories",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ParentId = table.Column<int>(type: "INTEGER", nullable: true),
                Kind = table.Column<int>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                Slug = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Path = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                Depth = table.Column<int>(type: "INTEGER", nullable: false),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                IsPublished = table.Column<bool>(type: "INTEGER", nullable: false),
                IntroHtml = table.Column<string>(type: "TEXT", nullable: true),
                SeoTitle = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                SeoDescription = table.Column<string>(type: "TEXT", maxLength: 320, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categories", x => x.Id);
                table.ForeignKey(
                    name: "FK_Categories_Categories_ParentId",
                    column: x => x.ParentId,
                    principalTable: "Categories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Redirects",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                FromPath = table.Column<string>(type: "TEXT", maxLength: 600, nullable: false),
                ToPath = table.Column<string>(type: "TEXT", maxLength: 600, nullable: true),
                Kind = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Redirects", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ResourceTypes",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                Slug = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Questions",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                CategoryId = table.Column<int>(type: "INTEGER", nullable: false),
                Type = table.Column<int>(type: "INTEGER", nullable: false),
                StemHtml = table.Column<string>(type: "TEXT", maxLength: 20000, nullable: false),
                ExplanationHtml = table.Column<string>(type: "TEXT", maxLength: 20000, nullable: true),
                Difficulty = table.Column<int>(type: "INTEGER", nullable: false),
                Source = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Questions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Questions_Categories_CategoryId",
                    column: x => x.CategoryId,
                    principalTable: "Categories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Resources",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                CategoryId = table.Column<int>(type: "INTEGER", nullable: false),
                ResourceTypeId = table.Column<int>(type: "INTEGER", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Slug = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                IntroHtml = table.Column<string>(type: "TEXT", nullable: true),
                BodyHtml = table.Column<string>(type: "TEXT", nullable: true),
                Language = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                Year = table.Column<int>(type: "INTEGER", nullable: true),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                PublishedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                SeoTitle = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                SeoDescription = table.Column<string>(type: "TEXT", maxLength: 320, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Resources", x => x.Id);
                table.ForeignKey(
                    name: "FK_Resources_Categories_CategoryId",
                    column: x => x.CategoryId,
                    principalTable: "Categories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Resources_ResourceTypes_ResourceTypeId",
                    column: x => x.ResourceTypeId,
                    principalTable: "ResourceTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "QuestionOptions",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                QuestionId = table.Column<int>(type: "INTEGER", nullable: false),
                TextHtml = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                IsCorrect = table.Column<bool>(type: "INTEGER", nullable: false),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuestionOptions", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuestionOptions_Questions_QuestionId",
                    column: x => x.QuestionId,
                    principalTable: "Questions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ResourceFiles",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ResourceId = table.Column<int>(type: "INTEGER", nullable: false),
                StorageKey = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                FileName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                ContentType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                SizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                Sha256 = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 64, nullable: false),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                PageCount = table.Column<int>(type: "INTEGER", nullable: true),
                ThumbnailKey = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                ProcessedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceFiles", x => x.Id);
                table.ForeignKey(
                    name: "FK_ResourceFiles_Resources_ResourceId",
                    column: x => x.ResourceId,
                    principalTable: "Resources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_EntityType_EntityId",
            table: "AuditLogs",
            columns: new[] { "EntityType", "EntityId" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_OccurredAt",
            table: "AuditLogs",
            column: "OccurredAt");

        migrationBuilder.CreateIndex(
            name: "IX_Categories_ParentId_Slug",
            table: "Categories",
            columns: new[] { "ParentId", "Slug" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Categories_Path",
            table: "Categories",
            column: "Path",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QuestionOptions_QuestionId",
            table: "QuestionOptions",
            column: "QuestionId");

        migrationBuilder.CreateIndex(
            name: "IX_Questions_CategoryId_Status",
            table: "Questions",
            columns: new[] { "CategoryId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Redirects_FromPath",
            table: "Redirects",
            column: "FromPath",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Redirects_ToPath",
            table: "Redirects",
            column: "ToPath");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceFiles_ProcessedAt",
            table: "ResourceFiles",
            column: "ProcessedAt");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceFiles_ResourceId",
            table: "ResourceFiles",
            column: "ResourceId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceFiles_Sha256",
            table: "ResourceFiles",
            column: "Sha256");

        migrationBuilder.CreateIndex(
            name: "IX_Resources_CategoryId_ResourceTypeId_Slug",
            table: "Resources",
            columns: new[] { "CategoryId", "ResourceTypeId", "Slug" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Resources_ResourceTypeId",
            table: "Resources",
            column: "ResourceTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_Resources_Status_PublishedAt",
            table: "Resources",
            columns: new[] { "Status", "PublishedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ResourceTypes_Slug",
            table: "ResourceTypes",
            column: "Slug",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "QuestionOptions");

        migrationBuilder.DropTable(
            name: "Redirects");

        migrationBuilder.DropTable(
            name: "ResourceFiles");

        migrationBuilder.DropTable(
            name: "Questions");

        migrationBuilder.DropTable(
            name: "Resources");

        migrationBuilder.DropTable(
            name: "Categories");

        migrationBuilder.DropTable(
            name: "ResourceTypes");
    }
}
