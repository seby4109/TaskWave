using Microsoft.EntityFrameworkCore;
using TaskWave.Application.Abstractions;

namespace TaskWave.Persistence;

public sealed class PostgresSearchProvider(AppDbContext db) : ISearchProvider
{
    public async Task<IReadOnlyList<SearchHit>> SearchAsync(string query, Guid organizationId, int limit, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        var term = query.Trim();
        if (limit < 1)
        {
            limit = 20;
        }

        if (limit > 100)
        {
            limit = 100;
        }

        var projects = await db.Database.SqlQuery<SearchHit>($"""
            SELECT p.id AS "EntityId",
                   'project' AS "Kind",
                   p.name AS "Title",
                   left(coalesce(p.description, ''), 180) AS "Snippet"
            FROM projects p
            WHERE p.organization_id = {organizationId}
              AND p.is_deleted = false
              AND to_tsvector('english', coalesce(p.name, '') || ' ' || coalesce(p.description, ''))
                  @@ plainto_tsquery('english', {term})
            LIMIT {limit}
            """).ToListAsync(cancellationToken);

        var workItems = await db.Database.SqlQuery<SearchHit>($"""
            SELECT w.id AS "EntityId",
                   'workitem' AS "Kind",
                   w.title AS "Title",
                   left(coalesce(w.description, ''), 180) AS "Snippet"
            FROM work_items w
            INNER JOIN projects p ON p.id = w.project_id
            WHERE p.organization_id = {organizationId}
              AND w.is_deleted = false
              AND p.is_deleted = false
              AND to_tsvector('english', coalesce(w.title, '') || ' ' || coalesce(w.description, ''))
                  @@ plainto_tsquery('english', {term})
            LIMIT {limit}
            """).ToListAsync(cancellationToken);

        var comments = await db.Database.SqlQuery<SearchHit>($"""
            SELECT c.id AS "EntityId",
                   'comment' AS "Kind",
                   left(c.body, 120) AS "Title",
                   left(c.body, 180) AS "Snippet"
            FROM comments c
            INNER JOIN work_items w ON w.id = c.work_item_id
            INNER JOIN projects p ON p.id = w.project_id
            WHERE p.organization_id = {organizationId}
              AND c.is_deleted = false
              AND w.is_deleted = false
              AND p.is_deleted = false
              AND to_tsvector('english', coalesce(c.body, '')) @@ plainto_tsquery('english', {term})
            LIMIT {limit}
            """).ToListAsync(cancellationToken);

        return projects.Concat(workItems).Concat(comments).Take(limit).ToList();
    }
}
