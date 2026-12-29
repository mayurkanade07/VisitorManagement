using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace VisitorManagement.Infrastructure.Data;

/// <summary>
/// Used only by `dotnet ef` at design time, so migrations can be created without starting the API.
/// The connection string never needs to be reachable to add a migration; override it with the
/// VISITOR_DB_CONNECTION environment variable when running `dotnet ef database update` without the API.
/// </summary>
public class VisitorDbContextFactory : IDesignTimeDbContextFactory<VisitorDbContext>
{
    public VisitorDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("VISITOR_DB_CONNECTION")
            ?? "Server=localhost\\SQLEXPRESS;Database=VisitorManagement;Trusted_Connection=True;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<VisitorDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new VisitorDbContext(options);
    }
}
