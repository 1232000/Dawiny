namespace Dawiny.BuildingBlocks.Auditing;

[AttributeUsage(AttributeTargets.Property)]
public sealed class AuditIgnoreAttribute : Attribute;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    string? IpAddress { get; }
}

public sealed class AuditLog
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? UserId { get; private set; }
    public string? UserEmail { get; private set; }
    public string EntityName { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string? OldValues { get; private set; }
    public string? NewValues { get; private set; }
    public string? ChangedColumns { get; private set; }
    public string? IpAddress { get; private set; }
    public DateTime Timestamp { get; private set; } = DateTime.UtcNow;

    private AuditLog() { }

    public static AuditLog Create(
        Guid? userId,
        string? userEmail,
        string entityName,
        string entityId,
        string action,
        string? oldValues,
        string? newValues,
        string? changedColumns,
        string? ipAddress)
    {
        return new AuditLog
        {
            UserId = userId,
            UserEmail = userEmail,
            EntityName = entityName,
            EntityId = entityId,
            Action = action,
            OldValues = oldValues,
            NewValues = newValues,
            ChangedColumns = changedColumns,
            IpAddress = ipAddress,
            Timestamp = DateTime.UtcNow
        };
    }
}
