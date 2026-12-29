using System.Text.Json;
using Azure.Storage.Queues;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Infrastructure.Messaging;

public class QueueSettings
{
    public const string SectionName = "Queue";

    public bool Enabled { get; set; }
    public string ConnectionString { get; set; } = string.Empty;
    public string QueueName { get; set; } = "visitor-audit-events";
}

/// <summary>
/// Publishes audit events to an Azure Storage Queue (Azurite locally, a real Storage account in Azure).
/// The message is Base64 encoded because the Azure Functions queue trigger expects that by default.
/// </summary>
public class QueueAuditEventPublisher : IAuditEventPublisher
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly QueueSettings _settings;
    private readonly ILogger<QueueAuditEventPublisher> _logger;
    private readonly Lazy<QueueClient> _client;

    public QueueAuditEventPublisher(IOptions<QueueSettings> settings, ILogger<QueueAuditEventPublisher> logger)
    {
        _settings = settings.Value;
        _logger = logger;
        _client = new Lazy<QueueClient>(CreateClient);
    }

    public async Task<bool> PublishAsync(AuditEventMessage message, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Api, "QueuePublish");

        var client = _client.Value;
        await client.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
        var payload = JsonSerializer.Serialize(message, JsonOptions);
        await client.SendMessageAsync(payload, cancellationToken);

        _logger.LogInformation("Audit event {EventId} ({EventType}) published to queue {QueueName}",
            message.EventId, message.EventType, _settings.QueueName);
        return true;
    }

    private QueueClient CreateClient()
    {
        var options = new QueueClientOptions
        {
            MessageEncoding = QueueMessageEncoding.Base64,
            Retry = { MaxRetries = 2, NetworkTimeout = TimeSpan.FromSeconds(10) }
        };
        return new QueueClient(_settings.ConnectionString, _settings.QueueName, options);
    }
}

/// <summary>Used when Queue:Enabled is false (for example when Azurite is not running).</summary>
public class DisabledAuditEventPublisher : IAuditEventPublisher
{
    private readonly ILogger<DisabledAuditEventPublisher> _logger;

    public DisabledAuditEventPublisher(ILogger<DisabledAuditEventPublisher> logger) => _logger = logger;

    public Task<bool> PublishAsync(AuditEventMessage message, CancellationToken cancellationToken)
    {
        _logger.LogWarning("Queue publishing is disabled; audit event {EventId} stays unpublished", message.EventId);
        return Task.FromResult(false);
    }
}
