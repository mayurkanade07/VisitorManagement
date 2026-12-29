using Microsoft.EntityFrameworkCore;
using VisitorManagement.Application.Entities;

namespace VisitorManagement.Infrastructure.Data;

public class VisitorDbContext : DbContext
{
    public VisitorDbContext(DbContextOptions<VisitorDbContext> options) : base(options)
    {
    }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Host> Hosts => Set<Host>();
    public DbSet<Purpose> Purposes => Set<Purpose>();
    public DbSet<Visitor> Visitors => Set<Visitor>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VisitorDbContext).Assembly);
    }
}
