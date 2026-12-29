using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Entities;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Infrastructure.Data;

/// <summary>Local demo credentials come from user-secrets / environment variables, never from source control.</summary>
public class SeedSettings
{
    public const string SectionName = "Seed";

    public string AdminUsername { get; set; } = "admin";
    public string? AdminPassword { get; set; }
    public string UserUsername { get; set; } = "user";
    public string? UserPassword { get; set; }
}

/// <summary>
/// Applies migrations (or creates the schema for tests) and seeds the demo users.
/// Reference data (roles, hosts, purposes, feature flags) is seeded by the EF migration itself.
/// </summary>
public class DatabaseInitializer
{
    private readonly VisitorDbContext _db;
    private readonly IPasswordService _passwords;
    private readonly SeedSettings _seed;
    private readonly TimeProvider _clock;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(
        VisitorDbContext db,
        IPasswordService passwords,
        IOptions<SeedSettings> seed,
        TimeProvider clock,
        ILogger<DatabaseInitializer> logger)
    {
        _db = db;
        _passwords = passwords;
        _seed = seed.Value;
        _clock = clock;
        _logger = logger;
    }

    public async Task InitializeAsync(bool applyMigrations, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Db, "InitializeDatabase");

        if (applyMigrations)
        {
            await _db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await _db.Database.EnsureCreatedAsync(cancellationToken);
        }

        await SeedUserAsync(_seed.AdminUsername, _seed.AdminPassword, roleName: "Admin", cancellationToken);
        await SeedUserAsync(_seed.UserUsername, _seed.UserPassword, roleName: "User", cancellationToken);
    }

    private async Task SeedUserAsync(string username, string? password, string roleName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            _logger.LogWarning("No seed password configured for the {Role} demo account; it was not created", roleName);
            return;
        }

        if (await _db.Users.AnyAsync(u => u.Username == username, cancellationToken))
        {
            return;
        }

        var role = await _db.Roles.SingleAsync(r => r.Name == roleName, cancellationToken);
        _db.Users.Add(new User
        {
            Username = username,
            PasswordHash = _passwords.Hash(password),
            RoleId = role.Id,
            IsActive = true,
            CreatedAtUtc = _clock.GetUtcNow().UtcDateTime
        });
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Seeded {Role} demo account", roleName);
    }
}
