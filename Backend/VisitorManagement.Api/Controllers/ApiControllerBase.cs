using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace VisitorManagement.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Token does not contain a valid user id.");
}
