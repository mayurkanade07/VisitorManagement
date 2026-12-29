namespace VisitorManagement.Application.Entities;

public enum VisitorStatus
{
    Scheduled = 1,
    Completed = 2,
    Cancelled = 3
}

public class Role
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ICollection<User> Users { get; set; } = new List<User>();
}

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
}

public class Host
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class Purpose
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Visitor
{
    public int Id { get; set; }
    public string VisitorName { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime VisitDateTimeUtc { get; set; }
    public int HostId { get; set; }
    public Host Host { get; set; } = null!;
    public int PurposeId { get; set; }
    public Purpose Purpose { get; set; } = null!;
    public string? Remarks { get; set; }
    public VisitorStatus Status { get; set; } = VisitorStatus.Scheduled;
    public int CreatedByUserId { get; set; }
    public User CreatedBy { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; }
    public int? UpdatedByUserId { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public string? IdempotencyKey { get; set; }
}

/// <summary>
/// Written in the same SaveChanges as the visitor (outbox style). PublishedAtUtc is set after the queue
/// publish succeeds; ProcessedAtUtc is set by the Azure Function and is the duplicate-processing guard.
/// </summary>
public class AuditEvent
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = string.Empty;
    public int VisitorId { get; set; }
    public Visitor Visitor { get; set; } = null!;
    public int? ActorUserId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
}

public class FeatureFlag
{
    public int Id { get; set; }
    public string FeatureName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
}
