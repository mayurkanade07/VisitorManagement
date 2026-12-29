using VisitorManagement.Application.Dtos;

namespace VisitorManagement.Application.Interfaces.Services;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
}
