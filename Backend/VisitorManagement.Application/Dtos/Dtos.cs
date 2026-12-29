using System.ComponentModel.DataAnnotations;
using VisitorManagement.Application.Entities;

namespace VisitorManagement.Application.Dtos;

public class LoginRequest
{
    [Required(ErrorMessage = "Username is required.")]
    [StringLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(200)]
    public string Password { get; set; } = string.Empty;
}

public record LoginResponse(string Token, DateTime ExpiresAtUtc, string Username, string Role);

public class CreateVisitorRequest
{
    [Required(ErrorMessage = "Visitor name is required.")]
    [StringLength(100, ErrorMessage = "Visitor name must be at most 100 characters.")]
    public string VisitorName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Company name is required.")]
    [StringLength(150, ErrorMessage = "Company name must be at most 150 characters.")]
    public string CompanyName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mobile number is required.")]
    [RegularExpression(@"^(?:\+91[\s-]?)?[6-9][0-9]{9}$", ErrorMessage = "Enter a valid mobile number.")]
    public string MobileNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(254, ErrorMessage = "Email must be at most 254 characters.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Visit date and time is required.")]
    public DateTimeOffset? VisitDateTime { get; set; }

    [Required(ErrorMessage = "Host is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Host is required.")]
    public int? HostId { get; set; }

    [Required(ErrorMessage = "Purpose of visit is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Purpose of visit is required.")]
    public int? PurposeId { get; set; }

    [StringLength(500, ErrorMessage = "Remarks must be at most 500 characters.")]
    public string? Remarks { get; set; }
}

public class UpdateVisitorRequest : CreateVisitorRequest
{
    [Required(ErrorMessage = "Status is required.")]
    [EnumDataType(typeof(VisitorStatus), ErrorMessage = "Status must be Scheduled, Completed or Cancelled.")]
    public VisitorStatus? Status { get; set; }
}

public record VisitorResponse(
    int Id,
    string VisitorName,
    string CompanyName,
    string MobileNumber,
    string Email,
    DateTime VisitDateTimeUtc,
    int HostId,
    string HostName,
    int PurposeId,
    string PurposeName,
    string? Remarks,
    VisitorStatus Status,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public record VisitorListItemResponse(
    int Id,
    string VisitorName,
    string CompanyName,
    string HostName,
    DateTime VisitDateTimeUtc,
    VisitorStatus Status);

public record VisitorImageResponse(string BlobName, string Uri, string ContentType);

public record CreateVisitorResult(VisitorResponse Visitor, bool IsReplay);

public class VisitorListQuery
{
    public string? Search { get; set; }
    public string SortBy { get; set; } = "visitDate";
    public string SortDirection { get; set; } = "desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public record HostResponse(int Id, string FullName, string Department);

public record PurposeResponse(int Id, string Name);

public record FeatureFlagResponse(string FeatureName, bool IsEnabled, string Description, DateTime UpdatedAtUtc);

public class UpdateFeatureFlagRequest
{
    [Required]
    public bool? IsEnabled { get; set; }
}

public record ErrorResponse(
    int Status,
    string Code,
    string Message,
    string CorrelationId,
    IDictionary<string, string[]>? Errors = null);

/// <summary>Queue payload. Contains identifiers only - no visitor personal data.</summary>
public record AuditEventMessage(
    Guid EventId,
    string EventType,
    int VisitorId,
    string CorrelationId,
    int? ActorUserId,
    DateTime OccurredAtUtc);
