using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace TaskManager.Infrastructure.Persistence;

/// <summary>
/// The write-side database context. Entities are mapped only through <see cref="IEntityTypeConfiguration{TEntity}"/>
/// classes, so that the Domain stays free of Entity Framework.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    protected AppDbContext(DbContextOptions options)
        : base(options)
    {
    }

    /// <summary>The assembly scanned for entity type configurations.</summary>
    protected virtual Assembly ConfigurationsAssembly => typeof(AppDbContext).Assembly;

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(ConfigurationsAssembly);
}
