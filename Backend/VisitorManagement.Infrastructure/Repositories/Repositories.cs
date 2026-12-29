using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Entities;
using VisitorManagement.Application.Exceptions;
using VisitorManagement.Application.Interfaces.Repositories;
using VisitorManagement.Infrastructure.Data;

namespace VisitorManagement.Infrastructure.Repositories;

public class UserRepository : IUserRepository
{
    private readonly VisitorDbContext _db;

    public UserRepository(VisitorDbContext db) => _db = db;

    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken) =>
        _db.Users.AsNoTracking().Include(u => u.Role).FirstOrDefaultAsync(u => u.Username == username, cancellationToken);
}

public class HostRepository : IHostRepository
{
    private readonly VisitorDbContext _db;

    public HostRepository(VisitorDbContext db) => _db = db;

    public async Task<IReadOnlyList<Host>> SearchAsync(string? term, int take, CancellationToken cancellationToken)
    {
        var query = _db.Hosts.AsNoTracking().Where(h => h.IsActive);
        if (term is not null)
        {
            query = query.Where(h => h.FullName.Contains(term) || h.Department.Contains(term));
        }

        return await query.OrderBy(h => h.FullName).Take(take).ToListAsync(cancellationToken);
    }

    public Task<Host?> GetActiveByIdAsync(int id, CancellationToken cancellationToken) =>
        _db.Hosts.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id && h.IsActive, cancellationToken);
}

public class PurposeRepository : IPurposeRepository
{
    private readonly VisitorDbContext _db;

    public PurposeRepository(VisitorDbContext db) => _db = db;

    public async Task<IReadOnlyList<Purpose>> GetActiveAsync(CancellationToken cancellationToken) =>
        await _db.Purposes.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.SortOrder).ToListAsync(cancellationToken);

    public Task<Purpose?> GetActiveByIdAsync(int id, CancellationToken cancellationToken) =>
        _db.Purposes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && p.IsActive, cancellationToken);
}

public class VisitorRepository : IVisitorRepository
{
    private readonly VisitorDbContext _db;
    private readonly ILogger<VisitorRepository> _logger;

    public VisitorRepository(VisitorDbContext db, ILogger<VisitorRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public Task<Visitor?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        _db.Visitors.Include(v => v.Host).Include(v => v.Purpose).FirstOrDefaultAsync(v => v.Id == id, cancellationToken);

    public Task<Visitor?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken) =>
        _db.Visitors.AsNoTracking().Include(v => v.Host).Include(v => v.Purpose)
            .FirstOrDefaultAsync(v => v.IdempotencyKey == key, cancellationToken);

    public async Task<(IReadOnlyList<Visitor> Items, int TotalCount)> SearchAsync(VisitorListQuery query, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Db, "QueryVisitors");
        var filtered = ApplyFilter(query);
        var total = await filtered.CountAsync(cancellationToken);
        var items = await ApplySort(filtered, query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<Visitor>> ExportAsync(VisitorListQuery query, int maxRows, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Db, "ExportVisitors");
        return await ApplySort(ApplyFilter(query), query).Take(maxRows).ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Visitor visitor, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Db, "InsertVisitor");
        _db.Visitors.Add(visitor);
        _db.AuditEvents.Add(auditEvent);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (visitor.IdempotencyKey is not null
                                           && ex.InnerException?.Message.Contains("IdempotencyKey", StringComparison.OrdinalIgnoreCase) == true)
        {
            _logger.LogWarning("Concurrent duplicate create detected for an idempotency key");
            throw new ConflictException("A request with this idempotency key is already being processed.");
        }

        _logger.LogInformation("Visitor {VisitorId} and audit event {EventId} committed", visitor.Id, auditEvent.Id);
    }

    public async Task UpdateAsync(Visitor visitor, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Db, "UpdateVisitor");
        _db.AuditEvents.Add(auditEvent);
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Visitor {VisitorId} update and audit event {EventId} committed", visitor.Id, auditEvent.Id);
    }

    private IQueryable<Visitor> ApplyFilter(VisitorListQuery query)
    {
        var visitors = _db.Visitors.AsNoTracking().Include(v => v.Host).AsQueryable();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search;
            visitors = visitors.Where(v =>
                v.VisitorName.Contains(term) || v.CompanyName.Contains(term) || v.Host.FullName.Contains(term));
        }

        return visitors;
    }

    // Whitelisted sort columns only - user input never reaches the query text.
    private static IOrderedQueryable<Visitor> ApplySort(IQueryable<Visitor> source, VisitorListQuery query)
    {
        var desc = string.Equals(query.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        return query.SortBy.ToLowerInvariant() switch
        {
            "visitorname" => Order(source, v => v.VisitorName, desc),
            "companyname" => Order(source, v => v.CompanyName, desc),
            "hostname" => Order(source, v => v.Host.FullName, desc),
            "status" => Order(source, v => v.Status, desc),
            "createdat" => Order(source, v => v.CreatedAtUtc, desc),
            _ => Order(source, v => v.VisitDateTimeUtc, desc)
        };
    }

    private static IOrderedQueryable<Visitor> Order<TKey>(
        IQueryable<Visitor> source, System.Linq.Expressions.Expression<Func<Visitor, TKey>> key, bool desc) =>
        (desc ? source.OrderByDescending(key) : source.OrderBy(key)).ThenBy(v => v.Id);
}

public class AuditEventRepository : IAuditEventRepository
{
    private readonly VisitorDbContext _db;

    public AuditEventRepository(VisitorDbContext db) => _db = db;

    public Task MarkPublishedAsync(Guid eventId, DateTime publishedAtUtc, CancellationToken cancellationToken) =>
        _db.AuditEvents.Where(a => a.Id == eventId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.PublishedAtUtc, publishedAtUtc), cancellationToken);
}

public class FeatureFlagRepository : IFeatureFlagRepository
{
    private readonly VisitorDbContext _db;

    public FeatureFlagRepository(VisitorDbContext db) => _db = db;

    public async Task<IReadOnlyList<FeatureFlag>> GetAllAsync(CancellationToken cancellationToken) =>
        await _db.FeatureFlags.AsNoTracking().OrderBy(f => f.FeatureName).ToListAsync(cancellationToken);

    public Task<FeatureFlag?> GetByNameAsync(string featureName, CancellationToken cancellationToken) =>
        _db.FeatureFlags.FirstOrDefaultAsync(f => f.FeatureName == featureName, cancellationToken);

    public Task SaveAsync(FeatureFlag flag, CancellationToken cancellationToken) => _db.SaveChangesAsync(cancellationToken);
}
