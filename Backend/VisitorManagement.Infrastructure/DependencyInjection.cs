using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VisitorManagement.Application.Interfaces.Repositories;
using VisitorManagement.Application.Interfaces.Services;
using VisitorManagement.Infrastructure.Data;
using VisitorManagement.Infrastructure.Messaging;
using VisitorManagement.Infrastructure.Repositories;
using VisitorManagement.Infrastructure.Hashing;
using VisitorManagement.Infrastructure.Storage;

namespace VisitorManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is not configured. Set it with user-secrets or the ConnectionStrings__DefaultConnection environment variable.");
        }

        // EnableRetryOnFailure handles transient faults, which matter for Azure SQL Database.
        services.AddDbContext<VisitorDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

        services.Configure<SeedSettings>(configuration.GetSection(SeedSettings.SectionName));
        services.Configure<QueueSettings>(configuration.GetSection(QueueSettings.SectionName));
        services.Configure<BlobStorageSettings>(configuration.GetSection(BlobStorageSettings.SectionName));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IHostRepository, HostRepository>();
        services.AddScoped<IPurposeRepository, PurposeRepository>();
        services.AddScoped<IVisitorRepository, VisitorRepository>();
        services.AddScoped<IAuditEventRepository, AuditEventRepository>();
        services.AddScoped<IFeatureFlagRepository, FeatureFlagRepository>();

        services.AddSingleton<IPasswordService, CredentialHasher>();
        services.AddSingleton<IBlobStorageService, AzureBlobStorageService>();
        services.AddScoped<DatabaseInitializer>();

        var queueEnabled = configuration.GetValue<bool>($"{QueueSettings.SectionName}:Enabled");
        if (queueEnabled)
        {
            services.AddSingleton<IAuditEventPublisher, QueueAuditEventPublisher>();
        }
        else
        {
            services.AddSingleton<IAuditEventPublisher, DisabledAuditEventPublisher>();
        }

        return services;
    }
}
