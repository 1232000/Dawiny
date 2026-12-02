using System.Reflection;
using System.Text.Json;
using Dawiny.BuildingBlocks.Auditing;
using Dawiny.BuildingBlocks.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext(
    DbContextOptions<IdentityDbContext> options,
    ICurrentUserService? currentUserService = null)
    : DbContext(options), IUnitOfWork
{
    public DbSet<User> Users => Set<User>();
    public DbSet<UserAddress> UserAddresses => Set<UserAddress>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<OtpVerification> OtpVerifications => Set<OtpVerification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplySoftDelete();
        var auditEntries = BuildAuditEntries();
        if (auditEntries.Count > 0)
            AuditLogs.AddRange(auditEntries);

        return base.SaveChangesAsync(cancellationToken);
    }

    private void ApplySoftDelete()
    {
        foreach (var entry in ChangeTracker.Entries<ISoftDeletable>())
        {
            if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.SoftDelete();
            }
        }
    }

    private List<AuditLog> BuildAuditEntries()
    {
        ChangeTracker.DetectChanges();
        var logs = new List<AuditLog>();

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog ||
                entry.State is EntityState.Detached or EntityState.Unchanged)
            {
                continue;
            }

            var entityName = entry.Metadata.ClrType.Name;
            var entityId = GetPrimaryKeyString(entry);
            var (action, oldValues, newValues, changedColumns) = ExtractChanges(entry);

            if (action == "Updated" && changedColumns.Count == 0)
                continue;

            logs.Add(AuditLog.Create(
                currentUserService?.UserId,
                currentUserService?.Email,
                entityName,
                entityId,
                action,
                oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues) : null,
                newValues.Count > 0 ? JsonSerializer.Serialize(newValues) : null,
                changedColumns.Count > 0 ? JsonSerializer.Serialize(changedColumns) : null,
                currentUserService?.IpAddress));
        }

        return logs;
    }

    private static string GetPrimaryKeyString(EntityEntry entry)
    {
        var pk = entry.Metadata.FindPrimaryKey();
        if (pk is null)
            return string.Empty;

        var values = pk.Properties
            .Select(p => entry.Property(p.Name).CurrentValue?.ToString() ?? string.Empty);

        return string.Join(",", values);
    }

    private static (string Action, Dictionary<string, object?> OldValues, Dictionary<string, object?> NewValues, List<string> ChangedColumns)
        ExtractChanges(EntityEntry entry)
    {
        var oldValues = new Dictionary<string, object?>();
        var newValues = new Dictionary<string, object?>();
        var changedColumns = new List<string>();
        var isSoftDeleted = false;

        foreach (var prop in entry.Properties)
        {
            if (prop.Metadata.IsPrimaryKey())
                continue;

            var clrProp = prop.Metadata.PropertyInfo;
            if (clrProp?.GetCustomAttribute<AuditIgnoreAttribute>() is not null)
                continue;

            var name = prop.Metadata.Name;

            switch (entry.State)
            {
                case EntityState.Added:
                    newValues[name] = prop.CurrentValue;
                    break;

                case EntityState.Deleted:
                    oldValues[name] = prop.OriginalValue;
                    break;

                case EntityState.Modified when prop.IsModified:
                    if (Equals(prop.OriginalValue, prop.CurrentValue))
                        continue;

                    if (name == nameof(ISoftDeletable.IsDeleted) &&
                        prop.OriginalValue is false &&
                        prop.CurrentValue is true)
                    {
                        isSoftDeleted = true;
                    }

                    oldValues[name] = prop.OriginalValue;
                    newValues[name] = prop.CurrentValue;
                    changedColumns.Add(name);
                    break;
            }
        }

        var action = entry.State switch
        {
            EntityState.Added => "Created",
            EntityState.Deleted => "Deleted",
            EntityState.Modified when isSoftDeleted => "SoftDeleted",
            _ => "Updated"
        };

        return (action, oldValues, newValues, changedColumns);
    }
}
