using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManager.Domain.Tasks;
using TaskManager.Domain.Users;

namespace TaskManager.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="TaskItem"/>. The Dapper queries use the same table and column names.</summary>
internal sealed class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    /// <summary>The foreign key that keeps every task owned by an existing account.</summary>
    public const string OwnerForeignKey = "fk_tasks_users_owner_id";

    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable("tasks", table => table.HasCheckConstraint(
            "ck_tasks_status",
            $"status IN ({string.Join(", ", Enum.GetNames<TaskItemStatus>().Select(name => $"'{name}'"))})"));

        builder.HasKey(task => task.Id).HasName("pk_tasks");
        builder.Property(task => task.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(task => task.OwnerId).HasColumnName("owner_id");
        builder.Property(task => task.Title).HasColumnName("title").HasMaxLength(200);
        builder.Property(task => task.Description).HasColumnName("description").HasMaxLength(2000);
        // Stored by name, which is readable in SQL and the same text that Dapper reads.
        builder.Property(task => task.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(task => task.DueDate).HasColumnName("due_date");
        builder.Property(task => task.CreatedAt).HasColumnName("created_at");
        builder.Property(task => task.UpdatedAt).HasColumnName("updated_at");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(task => task.OwnerId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName(OwnerForeignKey);

        // Serves one owner's list in its sort order. The id makes that order, and so the pages, deterministic.
        builder.HasIndex(task => new { task.OwnerId, task.DueDate, task.CreatedAt, task.Id })
            .HasDatabaseName("ix_tasks_owner_id_due_date_created_at");
    }
}
