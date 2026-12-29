using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Entities;
using VisitorManagement.Application.Exceptions;
using VisitorManagement.Application.Interfaces.Repositories;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Application.Services;

public class VisitorService : IVisitorService
{
    private const int MaxExportRows = 5000;
    private static readonly Regex IdempotencyKeyPattern = new("^[A-Za-z0-9\\-]{8,64}$", RegexOptions.Compiled);

    private readonly IVisitorRepository _visitors;
    private readonly IHostRepository _hosts;
    private readonly IPurposeRepository _purposes;
    private readonly IAuditEventRepository _auditEvents;
    private readonly IAuditEventPublisher _publisher;
    private readonly ICorrelationIdAccessor _correlation;
    private readonly TimeProvider _clock;
    private readonly ILogger<VisitorService> _logger;

    public VisitorService(
        IVisitorRepository visitors,
        IHostRepository hosts,
        IPurposeRepository purposes,
        IAuditEventRepository auditEvents,
        IAuditEventPublisher publisher,
        ICorrelationIdAccessor correlation,
        TimeProvider clock,
        ILogger<VisitorService> logger)
    {
        _visitors = visitors;
        _hosts = hosts;
        _purposes = purposes;
        _auditEvents = auditEvents;
        _publisher = publisher;
        _correlation = correlation;
        _clock = clock;
        _logger = logger;
    }

    public async Task<CreateVisitorResult> CreateAsync(
        CreateVisitorRequest request, int actorUserId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Api, "CreateVisitor");

        var key = NormalizeIdempotencyKey(idempotencyKey);
        if (key is not null)
        {
            var existing = await _visitors.GetByIdempotencyKeyAsync(key, cancellationToken);
            if (existing is not null)
            {
                if (existing.CreatedByUserId != actorUserId)
                {
                    throw new ConflictException("The idempotency key has already been used.");
                }

                _logger.LogInformation("Duplicate create request replayed for visitor {VisitorId}", existing.Id);
                return new CreateVisitorResult(ToResponse(existing), true);
            }
        }

        var (host, purpose, visitDateUtc) = await ValidateBusinessRulesAsync(request, currentVisitDateUtc: null, cancellationToken);

        var now = _clock.GetUtcNow().UtcDateTime;
        var visitor = new Visitor
        {
            VisitorName = request.VisitorName.Trim(),
            CompanyName = request.CompanyName.Trim(),
            MobileNumber = request.MobileNumber.Trim(),
            Email = request.Email.Trim(),
            VisitDateTimeUtc = visitDateUtc,
            HostId = host.Id,
            PurposeId = purpose.Id,
            Remarks = NormalizeRemarks(request.Remarks),
            Status = VisitorStatus.Scheduled,
            CreatedByUserId = actorUserId,
            CreatedAtUtc = now,
            IdempotencyKey = key
        };
        var auditEvent = NewAuditEvent(AuditEventTypes.VisitorCreated, visitor, actorUserId, now);

        await _visitors.AddAsync(visitor, auditEvent, cancellationToken);
        _logger.LogInformation("Visitor {VisitorId} created by user {UserId}", visitor.Id, actorUserId);

        await PublishSafelyAsync(auditEvent, visitor.Id);

        return new CreateVisitorResult(ToResponse(visitor, host.FullName, purpose.Name), false);
    }

    public async Task<VisitorResponse> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Api, "GetVisitor");
        var visitor = await _visitors.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Visitor record was not found.");
        return ToResponse(visitor);
    }

    public async Task<PagedResult<VisitorListItemResponse>> SearchAsync(VisitorListQuery query, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Api, "ListVisitors");
        var normalized = Normalize(query);
        var (items, total) = await _visitors.SearchAsync(normalized, cancellationToken);
        var rows = items
            .Select(v => new VisitorListItemResponse(v.Id, v.VisitorName, v.CompanyName, v.Host.FullName, v.VisitDateTimeUtc, v.Status))
            .ToList();
        return new PagedResult<VisitorListItemResponse>(rows, normalized.Page, normalized.PageSize, total);
    }

    public async Task<VisitorResponse> UpdateAsync(
        int id, UpdateVisitorRequest request, int actorUserId, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Api, "UpdateVisitor");

        var visitor = await _visitors.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Visitor record was not found.");

        if (visitor.Status != VisitorStatus.Scheduled)
        {
            throw new ConflictException("Completed or cancelled visitor records cannot be modified.");
        }

        if (request.Status is null)
        {
            throw new ValidationException("status", "Status is required.");
        }

        var (host, purpose, visitDateUtc) = await ValidateBusinessRulesAsync(request, visitor.VisitDateTimeUtc, cancellationToken);
        var now = _clock.GetUtcNow().UtcDateTime;

        visitor.VisitorName = request.VisitorName.Trim();
        visitor.CompanyName = request.CompanyName.Trim();
        visitor.MobileNumber = request.MobileNumber.Trim();
        visitor.Email = request.Email.Trim();
        visitor.VisitDateTimeUtc = visitDateUtc;
        visitor.HostId = host.Id;
        visitor.PurposeId = purpose.Id;
        visitor.Remarks = NormalizeRemarks(request.Remarks);
        visitor.Status = request.Status.Value;
        visitor.UpdatedByUserId = actorUserId;
        visitor.UpdatedAtUtc = now;

        var auditEvent = NewAuditEvent(AuditEventTypes.VisitorUpdated, visitor, actorUserId, now);
        await _visitors.UpdateAsync(visitor, auditEvent, cancellationToken);
        _logger.LogInformation("Visitor {VisitorId} updated by user {UserId}", visitor.Id, actorUserId);

        await PublishSafelyAsync(auditEvent, visitor.Id);

        return ToResponse(visitor, host.FullName, purpose.Name);
    }

    public async Task<string> ExportCsvAsync(VisitorListQuery query, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Api, "ExportVisitors");
        var rows = await _visitors.ExportAsync(Normalize(query), MaxExportRows, cancellationToken);

        var csv = new StringBuilder();
        csv.AppendLine("Id,VisitorName,CompanyName,Host,VisitDateUtc,Status");
        foreach (var v in rows)
        {
            csv.AppendLine(string.Join(',',
                v.Id.ToString(CultureInfo.InvariantCulture),
                CsvCell(v.VisitorName),
                CsvCell(v.CompanyName),
                CsvCell(v.Host.FullName),
                v.VisitDateTimeUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                v.Status.ToString()));
        }

        _logger.LogInformation("Exported {RowCount} visitor rows", rows.Count);
        return csv.ToString();
    }

    private async Task<(Host Host, Purpose Purpose, DateTime VisitDateUtc)> ValidateBusinessRulesAsync(
        CreateVisitorRequest request, DateTime? currentVisitDateUtc, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var nowUtc = _clock.GetUtcNow().UtcDateTime;

        DateTime visitDateUtc = default;
        if (request.VisitDateTime is null)
        {
            errors["visitDateTime"] = new[] { "Visit date and time is required." };
        }
        else
        {
            visitDateUtc = request.VisitDateTime.Value.UtcDateTime;
            // Policy: future dates only. On update the rule applies only when the date was actually changed
            // (compared to the minute, because the UI date picker has no seconds).
            var unchanged = currentVisitDateUtc is not null
                && TruncateToMinute(currentVisitDateUtc.Value) == TruncateToMinute(visitDateUtc);
            if (unchanged)
            {
                visitDateUtc = currentVisitDateUtc!.Value;
            }
            else if (visitDateUtc <= nowUtc)
            {
                errors["visitDateTime"] = new[] { "Visit date and time must be in the future." };
            }
        }

        Host? host = null;
        if (request.HostId is null)
        {
            errors["hostId"] = new[] { "Host is required." };
        }
        else
        {
            host = await _hosts.GetActiveByIdAsync(request.HostId.Value, cancellationToken);
            if (host is null)
            {
                errors["hostId"] = new[] { "The selected host does not exist." };
            }
        }

        Purpose? purpose = null;
        if (request.PurposeId is null)
        {
            errors["purposeId"] = new[] { "Purpose of visit is required." };
        }
        else
        {
            purpose = await _purposes.GetActiveByIdAsync(request.PurposeId.Value, cancellationToken);
            if (purpose is null)
            {
                errors["purposeId"] = new[] { "The selected purpose does not exist." };
            }
        }

        if (errors.Count > 0)
        {
            _logger.LogWarning("Visitor validation failed for fields {Fields}", string.Join(',', errors.Keys));
            throw new ValidationException(errors);
        }

        return (host!, purpose!, visitDateUtc);
    }

    /// <summary>
    /// The visitor is already committed at this point. A queue failure must not fail the request:
    /// it is logged with the correlation id and the AuditEvent row keeps PublishedAtUtc = null so a
    /// background publisher (transactional-outbox style) could retry it. That publisher is a documented future improvement.
    /// </summary>
    private async Task PublishSafelyAsync(AuditEvent auditEvent, int visitorId)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Api, "PublishAuditEvent");
        try
        {
            var message = new AuditEventMessage(
                auditEvent.Id, auditEvent.EventType, visitorId, auditEvent.CorrelationId, auditEvent.ActorUserId, auditEvent.OccurredAtUtc);
            if (await _publisher.PublishAsync(message, CancellationToken.None))
            {
                await _auditEvents.MarkPublishedAsync(auditEvent.Id, _clock.GetUtcNow().UtcDateTime, CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Audit event {EventId} for visitor {VisitorId} was saved but could not be published", auditEvent.Id, visitorId);
        }
    }

    private AuditEvent NewAuditEvent(string eventType, Visitor visitor, int actorUserId, DateTime nowUtc) => new()
    {
        Id = Guid.NewGuid(),
        EventType = eventType,
        Visitor = visitor,
        ActorUserId = actorUserId,
        CorrelationId = _correlation.CorrelationId,
        OccurredAtUtc = nowUtc
    };

    private static VisitorListQuery Normalize(VisitorListQuery query)
    {
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        if (search is { Length: > 100 })
        {
            search = search[..100];
        }

        return new VisitorListQuery
        {
            Search = search,
            SortBy = string.IsNullOrWhiteSpace(query.SortBy) ? "visitDate" : query.SortBy.Trim(),
            SortDirection = string.Equals(query.SortDirection, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc",
            Page = Math.Max(1, query.Page),
            PageSize = Math.Clamp(query.PageSize, 1, 100)
        };
    }

    private static string? NormalizeIdempotencyKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var trimmed = key.Trim();
        if (!IdempotencyKeyPattern.IsMatch(trimmed))
        {
            throw new ValidationException("idempotencyKey", "Idempotency-Key must be 8-64 letters, digits or hyphens.");
        }

        return trimmed;
    }

    private static string? NormalizeRemarks(string? remarks) =>
        string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();

    private static DateTime TruncateToMinute(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, DateTimeKind.Utc);

    // Prefixing a quote stops spreadsheet formula injection (=, +, -, @ at the start of a cell).
    private static string CsvCell(string value)
    {
        var safe = value.Length > 0 && "=+-@\t\r".Contains(value[0]) ? "'" + value : value;
        return "\"" + safe.Replace("\"", "\"\"") + "\"";
    }

    private static VisitorResponse ToResponse(Visitor v) => ToResponse(v, v.Host.FullName, v.Purpose.Name);

    private static VisitorResponse ToResponse(Visitor v, string hostName, string purposeName) => new(
        v.Id, v.VisitorName, v.CompanyName, v.MobileNumber, v.Email,
        DateTime.SpecifyKind(v.VisitDateTimeUtc, DateTimeKind.Utc),
        v.HostId, hostName, v.PurposeId, purposeName, v.Remarks, v.Status,
        DateTime.SpecifyKind(v.CreatedAtUtc, DateTimeKind.Utc),
        v.UpdatedAtUtc is null ? null : DateTime.SpecifyKind(v.UpdatedAtUtc.Value, DateTimeKind.Utc));
}
