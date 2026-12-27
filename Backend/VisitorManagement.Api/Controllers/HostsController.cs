using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Api.Controllers;

[Route("api/hosts")]
[Authorize]
public class HostsController : ApiControllerBase
{
    private readonly IHostService _hosts;

    public HostsController(IHostService hosts) => _hosts = hosts;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<HostResponse>>> Search([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await _hosts.SearchAsync(search, cancellationToken));
}
