using Microsoft.AspNetCore.Identity;
using VisitorManagement.Application.Entities;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Infrastructure.Hashing;

/// <summary>PBKDF2 hashing with a per-password salt (ASP.NET Core Identity's PasswordHasher).</summary>
public class CredentialHasher : IPasswordService
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public bool Verify(string passwordHash, string password)
    {
        if (string.IsNullOrEmpty(passwordHash))
        {
            return false;
        }

        return _hasher.VerifyHashedPassword(null!, passwordHash, password) != PasswordVerificationResult.Failed;
    }
}
