using Microsoft.Extensions.Logging;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Exceptions;
using VisitorManagement.Application.Interfaces.Repositories;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Application.Services;

public class FeatureFlagService : IFeatureFlagService
{
    private readonly IFeatureFlagRepository _flags;
    private readonly TimeProvider _clock;
    private readonly ILogger<FeatureFlagService> _logger;

    public FeatureFlagService(IFeatureFlagRepository flags, TimeProvider clock, ILogger<FeatureFlagService> logger)
    {
        _flags = flags;
        _clock = clock;
        _logger = logger;
    }

    public async Task<IReadOnlyList<FeatureFlagResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var flags = await _flags.GetAllAsync(cancellationToken);
        return flags.Select(ToResponse).ToList();
    }

    public async Task<bool> IsEnabledAsync(string featureName, CancellationToken cancellationToken)
    {
        var flag = await _flags.GetByNameAsync(featureName, cancellationToken);
        return flag?.IsEnabled ?? false;
    }

    public async Task<FeatureFlagResponse> SetAsync(string featureName, bool isEnabled, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Api, "SetFeatureFlag");
        var flag = await _flags.GetByNameAsync(featureName, cancellationToken)
            ?? throw new NotFoundException("Feature flag was not found.");

        flag.IsEnabled = isEnabled;
        flag.UpdatedAtUtc = _clock.GetUtcNow().UtcDateTime;
        await _flags.SaveAsync(flag, cancellationToken);

        _logger.LogInformation("Feature flag {FeatureName} set to {IsEnabled}", flag.FeatureName, flag.IsEnabled);
        return ToResponse(flag);
    }

    private static FeatureFlagResponse ToResponse(Entities.FeatureFlag f) =>
        new(f.FeatureName, f.IsEnabled, f.Description, DateTime.SpecifyKind(f.UpdatedAtUtc, DateTimeKind.Utc));
}
