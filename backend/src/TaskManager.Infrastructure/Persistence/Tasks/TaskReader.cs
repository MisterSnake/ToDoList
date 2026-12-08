using Dapper;
using TaskManager.Application.Abstractions.Data;
using TaskManager.Application.Abstractions.Tasks;
using TaskManager.Application.Common;
using TaskManager.Application.Tasks;
using TaskManager.Domain.Tasks;

namespace TaskManager.Infrastructure.Persistence.Tasks;

internal sealed class TaskReader(IDbConnectionFactory connectionFactory) : ITaskReader
{
    private const string Columns =
        """
        id AS Id, title AS Title, description AS Description, status AS Status, due_date AS DueDate,
        created_at AS CreatedAt, updated_at AS UpdatedAt
        """;

    // The cast gives PostgreSQL the type of the parameter when it is null.
    private const string ListFilter = "owner_id = @ownerId AND (@status::text IS NULL OR status = @status::text)";

    public async Task<TaskDto?> GetByIdAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<TaskRow>(new CommandDefinition(
            $"SELECT {Columns} FROM tasks WHERE id = @id AND owner_id = @ownerId",
            new { id, ownerId },
            cancellationToken: cancellationToken));

        return row?.ToDto();
    }

    public async Task<PagedResult<TaskDto>> ListAsync(
        Guid ownerId,
        TaskItemStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        // The count is a statement of its own, so that a page beyond the end still reports the total.
        await using var results = await connection.QueryMultipleAsync(new CommandDefinition(
            $"""
            SELECT count(*) FROM tasks WHERE {ListFilter};
            SELECT {Columns}
            FROM tasks
            WHERE {ListFilter}
            ORDER BY due_date, created_at, id
            LIMIT @pageSize OFFSET @offset;
            """,
            // A 64-bit offset, so that a very large page number cannot overflow.
            new { ownerId, status = status?.ToString(), pageSize, offset = (page - 1L) * pageSize },
            cancellationToken: cancellationToken));

        var totalCount = await results.ReadSingleAsync<int>();
        var rows = await results.ReadAsync<TaskRow>();

        return new PagedResult<TaskDto>(rows.Select(row => row.ToDto()).ToArray(), page, pageSize, totalCount);
    }

    /// <summary>A row as the database returns it: the status by name, and times in UTC.</summary>
    private sealed record TaskRow(
        Guid Id,
        string Title,
        string? Description,
        string Status,
        DateOnly DueDate,
        DateTime CreatedAt,
        DateTime UpdatedAt)
    {
        public TaskDto ToDto() =>
            new(
                Id,
                Title,
                Description,
                Enum.Parse<TaskItemStatus>(Status),
                DueDate,
                new DateTimeOffset(CreatedAt, TimeSpan.Zero),
                new DateTimeOffset(UpdatedAt, TimeSpan.Zero));
    }
}
