using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyPortal.Infrastructure.Persistence.Migrations;

/// <summary>
/// The full-text index (SQLite FTS5). EF doesn't model virtual tables, so it is plain SQL and the model snapshot
/// doesn't change. Rows are written by SearchIndexWriter; fill it with `rebuild-search` after migrating.
/// </summary>
/// <remarks>
/// Title, Context and Body are searched (ranked in that order of weight); the UNINDEXED columns are only stored.
/// Tokenizer: porter stems English ("solutions" finds "solution"), unicode61 folds case and accents ("cafe" finds
/// "café"), and adding the M* categories keeps Devanagari vowel signs inside a word instead of splitting on them.
/// </remarks>
public partial class _20261127145840_AddSearchIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE VIRTUAL TABLE SearchIndex USING fts5(
                Title,
                Context,
                Body,
                CategoryId UNINDEXED,
                ResourceTypeId UNINDEXED,
                Slug UNINDEXED,
                tokenize = "porter unicode61 remove_diacritics 2 categories 'L* N* Co M*'"
            );
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE SearchIndex;");
    }
}