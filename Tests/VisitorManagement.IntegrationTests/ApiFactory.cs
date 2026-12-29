using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Interfaces.Services;
using VisitorManagement.Infrastructure.Data;

namespace VisitorManagement.IntegrationTests;

public class RecordingAuditEventPublisher : IAuditEventPublisher
{
    public ConcurrentQueue<AuditEventMessage> Messages { get; } = new();

    public Task<bool> PublishAsync(AuditEventMessage message, CancellationToken cancellationToken)
    {
        Messages.Enqueue(message);
        return Task.FromResult(true);
    }
}

/// <summary>
/// Boots the real API pipeline (middleware, JWT, authorization, controllers, services, repositories) against
/// an in-memory SQLite database. Only the database provider and the queue publisher are replaced.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminPassword = "Admin#Test12345";
    public const string UserPassword = "User#Test12345";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public RecordingAuditEventPublisher Publisher { get; } = new();

    public ApiFactory()
    {
        // Environment variables are read by WebApplication.CreateBuilder, so they are visible to Program.cs.
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", "Server=unused;Database=unused");
        Environment.SetEnvironmentVariable("Jwt__SigningKey", "integration-test-signing-key-0123456789-abcdef");
        Environment.SetEnvironmentVariable("Seed__AdminPassword", AdminPassword);
        Environment.SetEnvironmentVariable("Seed__UserPassword", UserPassword);
        Environment.SetEnvironmentVariable("Swagger__Enabled", "true");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            _connection.Open();
            services.RemoveAll(typeof(DbContextOptions<VisitorDbContext>));
            services.AddDbContext<VisitorDbContext>(options => options.UseSqlite(_connection));
            services.RemoveAll<IAuditEventPublisher>();
            services.AddSingleton<IAuditEventPublisher>(Publisher);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DatabaseInitializer>()
            .InitializeAsync(applyMigrations: false, CancellationToken.None).GetAwaiter().GetResult();
        return host;
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string username, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Username = username, Password = password });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        return client;
    }

    public Task<HttpClient> AdminClientAsync() => CreateAuthenticatedClientAsync("admin", AdminPassword);

    public Task<HttpClient> UserClientAsync() => CreateAuthenticatedClientAsync("user", UserPassword);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
