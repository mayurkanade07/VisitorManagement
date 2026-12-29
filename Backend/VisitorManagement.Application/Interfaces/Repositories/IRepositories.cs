using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Entities;

namespace VisitorManagement.Application.Interfaces.Repositories;

public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken);
}

public interface IHostRepository
{
    Task<IReadOnlyList<Host>> SearchAsync(string? term, int take, CancellationToken cancellationToken);
    Task<Host?> GetActiveByIdAsync(int id, CancellationToken cancellationToken);
}

public interface IPurposeRepository
{
    Task<IReadOnlyList<Purpose>> GetActiveAsync(CancellationToken cancellationToken);
    Task<Purpose?> GetActiveByIdAsync(int id, CancellationToken cancellationToken);
}

public interface IVisitorRepository
{
    Task<Visitor?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<Visitor?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Visitor> Items, int TotalCount)> SearchAsync(VisitorListQuery query, CancellationToken cancellationToken);
    Task<IReadOnlyList<Visitor>> ExportAsync(VisitorListQuery query, int maxRows, CancellationToken cancellationToken);

    /// <summary>Saves the visitor and its audit event in a single SaveChanges (one transaction).</summary>
    Task AddAsync(Visitor visitor, AuditEvent auditEvent, CancellationToken cancellationToken);

    /// <summary>Tracked visitor is modified by the caller; this persists it together with the audit event.</summary>
    Task UpdateAsync(Visitor visitor, AuditEvent auditEvent, CancellationToken cancellationToken);
}

public interface IAuditEventRepository
{
    Task MarkPublishedAsync(Guid eventId, DateTime publishedAtUtc, CancellationToken cancellationToken);
}

public interface IFeatureFlagRepository
{
    Task<IReadOnlyList<FeatureFlag>> GetAllAsync(CancellationToken cancellationToken);
    Task<FeatureFlag?> GetByNameAsync(string featureName, CancellationToken cancellationToken);
    Task SaveAsync(FeatureFlag flag, CancellationToken cancellationToken);
}
