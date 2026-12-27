using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Api.Controllers;

[Route("api/feature-flags")]
[Authorize]
public class FeatureFlagsController : ApiControllerBase
{
    private readonly IFeatureFlagService _flags;

    public FeatureFlagsController(IFeatureFlagService flags) => _flags = flags;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FeatureFlagResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await _flags.GetAllAsync(cancellationToken));

    [HttpPut("{featureName}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<FeatureFlagResponse>> Set(
        string featureName, [FromBody] UpdateFeatureFlagRequest request, CancellationToken cancellationToken) =>
        Ok(await _flags.SetAsync(featureName, request.IsEnabled!.Value, cancellationToken));
}
