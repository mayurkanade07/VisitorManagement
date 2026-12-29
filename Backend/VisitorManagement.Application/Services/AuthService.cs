using Microsoft.Extensions.Logging;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Exceptions;
using VisitorManagement.Application.Interfaces.Repositories;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Application.Services;

public class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordService _passwords;
    private readonly ITokenService _tokens;
    private readonly ILogger<AuthService> _logger;

    public AuthService(IUserRepository users, IPasswordService passwords, ITokenService tokens, ILogger<AuthService> logger)
    {
        _users = users;
        _passwords = passwords;
        _tokens = tokens;
        _logger = logger;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginSourceScope(LogSources.Api, "Login");

        var user = await _users.GetByUsernameAsync(request.Username.Trim(), cancellationToken);

        // Same exception for unknown user, inactive user and wrong password so callers cannot tell which one failed.
        if (user is null || !user.IsActive || !_passwords.Verify(user.PasswordHash, request.Password))
        {
            _logger.LogWarning("Authentication failed: invalid credentials");
            throw new InvalidCredentialsException();
        }

        var (token, expiresAtUtc) = _tokens.CreateToken(user);
        _logger.LogInformation("User {UserId} authenticated with role {Role}", user.Id, user.Role.Name);
        return new LoginResponse(token, expiresAtUtc, user.Username, user.Role.Name);
    }
}
