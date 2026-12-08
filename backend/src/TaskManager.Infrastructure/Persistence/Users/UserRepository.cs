using Microsoft.EntityFrameworkCore;
using Npgsql;
using TaskManager.Application.Abstractions.Users;
using TaskManager.Domain.Users;
using TaskManager.Infrastructure.Persistence.Configurations;

namespace TaskManager.Infrastructure.Persistence.Users;

internal sealed class UserRepository(AppDbContext context) : IUserRepository
{
    public async Task<bool> TryAddAsync(User user, CancellationToken cancellationToken = default)
    {
        var entry = context.Set<User>().Add(user);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        // The unique index decides, not a prior read, so concurrent inserts cannot both succeed.
        catch (DbUpdateException exception) when (IsDuplicateEmail(exception))
        {
            // Otherwise the next save on this context would retry the insert.
            entry.State = EntityState.Detached;
            return false;
        }
    }

    private static bool IsDuplicateEmail(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: UserConfiguration.NormalizedEmailIndex,
        };
}
