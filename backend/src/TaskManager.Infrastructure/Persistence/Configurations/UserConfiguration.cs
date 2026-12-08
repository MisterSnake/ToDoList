using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManager.Domain.Users;

namespace TaskManager.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="User"/>. The Dapper queries use the same table and column names.</summary>
internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    /// <summary>The unique index that makes an email identify one account.</summary>
    public const string NormalizedEmailIndex = "ix_users_normalized_email";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        builder.HasKey(user => user.Id).HasName("pk_users");
        builder.Property(user => user.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(user => user.Email).HasColumnName("email").HasMaxLength(254);
        // Compared byte by byte: EmailNormalizer alone decides which emails are the same account.
        builder.Property(user => user.NormalizedEmail).HasColumnName("normalized_email").HasMaxLength(254)
            .UseCollation("Latin1_General_100_BIN2");
        builder.Property(user => user.DisplayName).HasColumnName("display_name").HasMaxLength(100);
        builder.Property(user => user.PasswordHash).HasColumnName("password_hash").HasMaxLength(255);
        builder.Property(user => user.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(user => user.NormalizedEmail).IsUnique().HasDatabaseName(NormalizedEmailIndex);
    }
}
