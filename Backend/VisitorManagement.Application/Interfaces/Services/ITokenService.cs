using VisitorManagement.Application.Entities;

namespace VisitorManagement.Application.Interfaces.Services;

/// <summary>Creates a signed JWT for an authenticated user.</summary>
public interface ITokenService
{
    (string Token, DateTime ExpiresAtUtc) CreateToken(User user);
}
