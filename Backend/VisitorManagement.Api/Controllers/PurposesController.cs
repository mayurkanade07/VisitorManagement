using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Api.Controllers;

[Route("api/purposes")]
[Authorize]
public class PurposesController : ApiControllerBase
{
    private readonly IPurposeService _purposes;

    public PurposesController(IPurposeService purposes) => _purposes = purposes;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PurposeResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await _purposes.GetAllAsync(cancellationToken));
}
