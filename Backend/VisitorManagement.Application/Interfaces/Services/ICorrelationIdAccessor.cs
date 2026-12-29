namespace VisitorManagement.Application.Interfaces.Services;

/// <summary>Exposes the single end-to-end correlation id of the current request.</summary>
public interface ICorrelationIdAccessor
{
    string CorrelationId { get; }
}
