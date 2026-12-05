using Dawiny.BuildingBlocks.Auditing;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.PhoneNumber).HasMaxLength(20);
        builder.Property(x => x.GoogleId).HasMaxLength(128);
        builder.Property(x => x.AvatarUrl).HasMaxLength(500);

        builder.HasQueryFilter(x => !x.IsDeleted);

        builder.HasIndex(x => x.Email)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = FALSE");

        builder.HasIndex(x => x.PhoneNumber)
            .IsUnique()
            .HasFilter("\"PhoneNumber\" IS NOT NULL AND \"IsDeleted\" = FALSE");

        builder.HasIndex(x => x.GoogleId)
            .IsUnique()
            .HasFilter("\"GoogleId\" IS NOT NULL AND \"IsDeleted\" = FALSE");
    }
}

public sealed class UserAddressConfiguration : IEntityTypeConfiguration<UserAddress>
{
    public void Configure(EntityTypeBuilder<UserAddress> builder)
    {
        builder.ToTable("UserAddresses");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FormattedAddress).HasMaxLength(300).IsRequired();
        builder.Property(x => x.BuildingName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Floor).HasMaxLength(20).IsRequired();
        builder.Property(x => x.ApartmentNo).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Street).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(300);

        builder.HasQueryFilter(x => !x.IsDeleted && !x.User.IsDeleted);

        builder.HasOne(x => x.User)
            .WithMany(u => u.Addresses)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Token).HasMaxLength(500).IsRequired();
        builder.HasIndex(x => x.Token).IsUnique();

        builder.HasQueryFilter(x => !x.User.IsDeleted);

        builder.HasOne(x => x.User)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class OtpVerificationConfiguration : IEntityTypeConfiguration<OtpVerification>
{
    public void Configure(EntityTypeBuilder<OtpVerification> builder)
    {
        builder.ToTable("OtpVerifications");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Target).HasMaxLength(256).IsRequired();
        builder.Property(x => x.CodeHash).HasMaxLength(256).IsRequired();
        builder.Property(x => x.ResetTokenHash).HasMaxLength(256);

        builder.HasIndex(x => new { x.Target, x.Purpose, x.CreatedAt });
        builder.HasIndex(x => x.ResetTokenHash).HasFilter("\"ResetTokenHash\" IS NOT NULL");

        builder.HasOne(x => x.User)
            .WithMany(u => u.OtpVerifications)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.UserEmail).HasMaxLength(256);
        builder.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(30).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(64);

        builder.HasIndex(x => new { x.EntityName, x.EntityId });
        builder.HasIndex(x => new { x.UserId, x.Timestamp });
    }
}
