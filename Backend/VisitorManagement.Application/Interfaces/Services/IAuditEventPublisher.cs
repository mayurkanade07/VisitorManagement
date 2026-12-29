using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;

namespace VisitorManagement.Application.Interfaces.Services;

/// <summary>Publishes an audit event to the queue (Azure Storage Queue in the real implementation).</summary>
public interface IAuditEventPublisher
{
    /// <returns>true when the message was handed to the queue; false when publishing is disabled by configuration.</returns>
    Task<bool> PublishAsync(AuditEventMessage message, CancellationToken cancellationToken);
}
