using System.Data.Common;

namespace TaskManager.Application.Abstractions.Data;

/// <summary>Provides database connections to the read side (queries).</summary>
public interface IDbConnectionFactory
{
    /// <summary>Returns a new, already open connection. The caller owns it and must dispose it.</summary>
    Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}
