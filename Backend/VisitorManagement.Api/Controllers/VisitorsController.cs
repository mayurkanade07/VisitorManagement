using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Exceptions;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Api.Controllers;

[Route("api/visitors")]
[Authorize]
public class VisitorsController : ApiControllerBase
{
    private readonly IVisitorService _visitors;
    private readonly IFeatureFlagService _flags;

    public VisitorsController(IVisitorService visitors, IFeatureFlagService flags)
    {
        _visitors = visitors;
        _flags = flags;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<VisitorListItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<VisitorListItemResponse>>> List(
        [FromQuery] VisitorListQuery query, CancellationToken cancellationToken) =>
        Ok(await _visitors.SearchAsync(query, cancellationToken));

    [HttpGet("{id:int}", Name = "GetVisitorById")]
    [ProducesResponseType(typeof(VisitorResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VisitorResponse>> GetById(int id, CancellationToken cancellationToken) =>
        Ok(await _visitors.GetByIdAsync(id, cancellationToken));

    /// <summary>Admin only. Send an Idempotency-Key header to make retries of the same submit safe.</summary>
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(VisitorResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(VisitorResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<VisitorResponse>> Create(
        [FromBody] CreateVisitorRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var result = await _visitors.CreateAsync(request, CurrentUserId, idempotencyKey, cancellationToken);
        return result.IsReplay
            ? Ok(result.Visitor)
            : CreatedAtRoute("GetVisitorById", new { id = result.Visitor.Id }, result.Visitor);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(VisitorResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<VisitorResponse>> Update(
        int id, [FromBody] UpdateVisitorRequest request, CancellationToken cancellationToken) =>
        Ok(await _visitors.UpdateAsync(id, request, CurrentUserId, cancellationToken));

    /// <summary>Behaviour controlled by the VisitorCsvExport feature flag; returns 404 while the flag is off.</summary>
    [HttpGet("export")]
    [Produces("text/csv")]
    public async Task<IActionResult> Export([FromQuery] VisitorListQuery query, CancellationToken cancellationToken)
    {
        if (!await _flags.IsEnabledAsync(FeatureNames.VisitorCsvExport, cancellationToken))
        {
            throw new NotFoundException("This feature is not available.");
        }

        var csv = await _visitors.ExportCsvAsync(query, cancellationToken);
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv", "visitors.csv");
    }
}
