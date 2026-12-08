using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManager.Infrastructure.Persistence;

namespace TaskManager.UnitTests.Infrastructure;

public class AppDbContextTests
{
    [Fact]
    public void Configurations_are_discovered_in_the_infrastructure_assembly()
    {
        using var context = new ExposingDbContext(Options<ExposingDbContext>());

        context.DiscoveryAssembly.ShouldBe(typeof(AppDbContext).Assembly);
    }

    [Fact]
    public void Entity_type_configurations_in_the_discovery_assembly_are_applied_to_the_model()
    {
        using var context = new ProbeDbContext(Options<ProbeDbContext>());

        var entityType = context.Model.FindEntityType(typeof(ProbeEntity));

        entityType.ShouldNotBeNull();
        entityType.GetTableName().ShouldBe("probe_entities");
    }

    // The model is built without ever connecting to this server.
    private static DbContextOptions<TContext> Options<TContext>()
        where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>().UseSqlServer("Server=unused").Options;

    private sealed class ExposingDbContext(DbContextOptions<ExposingDbContext> options) : AppDbContext(options)
    {
        public Assembly DiscoveryAssembly => ConfigurationsAssembly;
    }

    private sealed class ProbeDbContext(DbContextOptions<ProbeDbContext> options) : AppDbContext(options)
    {
        protected override Assembly ConfigurationsAssembly => typeof(ProbeEntityConfiguration).Assembly;
    }
}

public sealed class ProbeEntity
{
    public int Id { get; set; }
}

public sealed class ProbeEntityConfiguration : IEntityTypeConfiguration<ProbeEntity>
{
    public void Configure(EntityTypeBuilder<ProbeEntity> builder) => builder.ToTable("probe_entities");
}
