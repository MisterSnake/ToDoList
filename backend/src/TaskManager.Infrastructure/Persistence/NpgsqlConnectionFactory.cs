using System.Data.Common;
using Npgsql;
using TaskManager.Application.Abstractions.Data;

namespace TaskManager.Infrastructure.Persistence;

internal sealed class NpgsqlConnectionFactory(NpgsqlDataSource dataSource) : IDbConnectionFactory
{
    public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
        await dataSource.OpenConnectionAsync(cancellationToken);
}
