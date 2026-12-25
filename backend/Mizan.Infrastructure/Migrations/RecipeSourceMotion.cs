using Microsoft.EntityFrameworkCore.Migrations;

namespace Mizan.Infrastructure.Migrations;

/// <summary>
/// Moves the links of saved recipes into recipe_sources (#356): the old source_url column, and the
/// "Source: https://..." that imports wrote at the end of a description. <see cref="Before"/> keeps the column
/// before the migration drops it, and <see cref="After"/> writes the rows. updated_at does not change, because
/// nobody edited the recipe.
/// </summary>
public static class RecipeSourceMotion
{
    public static void Before(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(KeepColumnSql);

    public static void After(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(MoveSql);

    public static void BeforeDown(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(KeepFirstSql);

    public static void AfterDown(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(RestoreSql);

    public const string KeepColumnSql = """
        CREATE TABLE IF NOT EXISTS _legacy_recipe_source_urls AS
        SELECT id, source_url FROM recipes WHERE source_url IS NOT NULL AND source_url <> '';
        """;

    /// <summary>
    /// The name comes from the words an import starts a description with, "From Amna. Makes 4 wraps." Those
    /// words go too when the name moved, because the source row now says them. A name in a longer sentence
    /// ("From Rick Martinez, an iconic tapa.") is copied and the sentence stays.
    /// </summary>
    public const string MoveSql = """
        CREATE TEMP TABLE _recipe_links ON COMMIT DROP AS
        SELECT r.id,
               r.description,
               substring(r.description FROM '\mSource: *https?://.*$') AS tail,
               substring(r.description FROM '^From (.{2,118}?)(?:[.,] |[.,]?$)') AS maker
        FROM recipes r
        WHERE r.description ~ '\mSource: *https?://';

        INSERT INTO recipe_sources (id, recipe_id, url, label, sort_order)
        SELECT gen_random_uuid(), found.id, found.url,
               CASE WHEN found.maker !~* '(^| )(dr|mr|mrs|ms|st)$' THEN found.maker END,
               (row_number() OVER (PARTITION BY found.id ORDER BY found.position) - 1)::int
        FROM (
            SELECT DISTINCT ON (links.id, links.url) links.id, links.url, links.maker, links.position
            FROM (
                SELECT l.id, l.maker, rtrim(m.url[1], '.,;') AS url, m.position
                FROM _recipe_links l
                CROSS JOIN LATERAL regexp_matches(l.tail, 'https?://[^\s)]+', 'g') WITH ORDINALITY AS m(url, position)
                UNION ALL
                SELECT k.id, NULL, k.source_url, 0 FROM _legacy_recipe_source_urls k
                JOIN recipes r ON r.id = k.id
                WHERE k.source_url ~ '^https?://' AND length(k.source_url) <= 2048
            ) AS links
            ORDER BY links.id, links.url, links.maker NULLS LAST
        ) AS found
        WHERE NOT EXISTS (SELECT 1 FROM recipe_sources s WHERE s.recipe_id = found.id AND s.url = found.url);

        UPDATE recipes r
        SET description = NULLIF(btrim(regexp_replace(
                CASE
                    WHEN l.maker IS NOT NULL AND l.maker !~* '(^| )(dr|mr|mrs|ms|st)$'
                         AND left(l.description, length(l.maker) + 7) = 'From ' || l.maker || '. '
                    THEN substr(l.description, length(l.maker) + 8)
                    ELSE l.description
                END,
                '\s*\mSource: *https?://\S+(?: \([^)]*https?://[^)]*\))?', '')), '')
        FROM _recipe_links l
        WHERE r.id = l.id;

        DROP TABLE _legacy_recipe_source_urls;
        """;

    /// <summary>Back to one column: the first source, and none of the names.</summary>
    public const string KeepFirstSql = """
        CREATE TABLE IF NOT EXISTS _legacy_recipe_source_urls AS
        SELECT DISTINCT ON (recipe_id) recipe_id AS id, url AS source_url FROM recipe_sources ORDER BY recipe_id, sort_order;
        """;

    public const string RestoreSql = """
        UPDATE recipes r SET source_url = s.source_url FROM _legacy_recipe_source_urls s WHERE s.id = r.id;
        DROP TABLE _legacy_recipe_source_urls;
        """;
}
