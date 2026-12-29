using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Infrastructure.Messaging;

namespace VisitorManagement.Functions;

public class ProcessAuditEventFunction
{
    private readonly AuditEventProcessor _processor;
    private readonly ILogger<ProcessAuditEventFunction> _logger;

    public ProcessAuditEventFunction(AuditEventProcessor processor, ILogger<ProcessAuditEventFunction> logger)
    {
        _processor = processor;
        _logger = logger;
    }

    /// <summary>
    /// Trigger: a message arrives on the Storage Queue named by the AuditQueueName app setting.
    /// Failure handling: any exception makes the runtime retry the message; after maxDequeueCount (host.json)
    /// it is moved to the "&lt;queue&gt;-poison" queue for inspection.
    /// </summary>
    [Function("ProcessAuditEvent")]
    public async Task Run(
        [QueueTrigger("%AuditQueueName%", Connection = "AzureWebJobsStorage")] string messageText,
        FunctionContext context)
    {
        AuditEventMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<AuditEventMessage>(messageText, QueueAuditEventPublisher.JsonOptions);
        }
        catch (JsonException)
        {
            using var scope = _logger.BeginSourceScope(LogSources.Function, "ProcessAuditEvent");
            _logger.LogError("Queue message is not valid JSON and will be moved to the poison queue (payload not logged)");
            throw;
        }

        if (message is null)
        {
            throw new InvalidOperationException("Queue message was empty.");
        }

        await _processor.ProcessAsync(message, context.CancellationToken);
    }
}
