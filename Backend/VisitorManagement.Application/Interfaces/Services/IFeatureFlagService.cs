using VisitorManagement.Application.Dtos;

namespace VisitorManagement.Application.Interfaces.Services;

public interface IFeatureFlagService
{
    Task<IReadOnlyList<FeatureFlagResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<bool> IsEnabledAsync(string featureName, CancellationToken cancellationToken);
    Task<FeatureFlagResponse> SetAsync(string featureName, bool isEnabled, CancellationToken cancellationToken);
}
