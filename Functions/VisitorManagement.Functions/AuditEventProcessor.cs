using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Infrastructure.Data;

namespace VisitorManagement.Functions;

public enum AuditProcessingResult
{
    Processed,
    DuplicateSkipped
}

/// <summary>
/// Business logic of the Azure Function, kept out of the trigger method so it can be unit tested.
/// Idempotency: the AuditEvents row is claimed with a single conditional UPDATE (ProcessedAtUtc IS NULL),
/// so a message delivered twice (queues are at-least-once) is processed exactly once.
/// </summary>
public class AuditEventProcessor
{
    private readonly VisitorDbContext _db;
    private readonly TimeProvider _clock;
    private readonly ILogger<AuditEventProcessor> _logger;

    public AuditEventProcessor(VisitorDbContext db, TimeProvider clock, ILogger<AuditEventProcessor> logger)
    {
        _db = db;
        _clock = clock;
        _logger = logger;
    }

    public async Task<AuditProcessingResult> ProcessAsync(AuditEventMessage message, CancellationToken cancellationToken)
    {
        if (message.EventId == Guid.Empty || string.IsNullOrWhiteSpace(message.CorrelationId))
        {
            throw new InvalidOperationException("Audit event message is missing its event id or correlation id.");
        }

        // The correlation id comes from the original API request, so one id spans UI -> API -> queue -> Function.
        using var correlationScope = _logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = message.CorrelationId });
        using var sourceScope = _logger.BeginSourceScope(LogSources.Function, "ProcessAuditEvent");

        _logger.LogInformation("Processing audit event {EventId} ({EventType}) for visitor {VisitorId}",
            message.EventId, message.EventType, message.VisitorId);

        var now = _clock.GetUtcNow().UtcDateTime;
        var claimed = await _db.AuditEvents
            .Where(a => a.Id == message.EventId && a.ProcessedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ProcessedAtUtc, now), cancellationToken);

        if (claimed == 1)
        {
            // A real deployment would send the host a notification here (email/Teams). Only identifiers are logged.
            _logger.LogInformation("Audit event {EventId} processed; host notification would be sent for visitor {VisitorId}",
                message.EventId, message.VisitorId);
            return AuditProcessingResult.Processed;
        }

        if (await _db.AuditEvents.AnyAsync(a => a.Id == message.EventId, cancellationToken))
        {
            _logger.LogInformation("Audit event {EventId} was already processed; duplicate delivery skipped", message.EventId);
            return AuditProcessingResult.DuplicateSkipped;
        }

        // Unknown event: throw so the runtime retries; after maxDequeueCount the message lands in the poison queue.
        throw new InvalidOperationException($"Audit event {message.EventId} was not found in the database.");
    }
}
