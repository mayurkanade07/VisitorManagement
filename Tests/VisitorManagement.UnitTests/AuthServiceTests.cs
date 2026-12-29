using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Entities;
using VisitorManagement.Application.Exceptions;
using VisitorManagement.Application.Interfaces.Repositories;
using VisitorManagement.Application.Interfaces.Services;
using VisitorManagement.Application.Services;
using VisitorManagement.Infrastructure.Hashing;

namespace VisitorManagement.UnitTests;

public class AuthServiceTests
{
    private readonly CredentialHasher _hasher = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ITokenService> _tokens = new();

    private AuthService CreateSut() => new(_users.Object, _hasher, _tokens.Object, NullLogger<AuthService>.Instance);

    private User ActiveUser(string password) => new()
    {
        Id = 1, Username = "admin", PasswordHash = _hasher.Hash(password), IsActive = true,
        Role = new Role { Id = 1, Name = "Admin" }
    };

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsTokenAndRole()
    {
        var user = ActiveUser("Correct#Pass1");
        _users.Setup(u => u.GetByUsernameAsync("admin", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _tokens.Setup(t => t.CreateToken(user)).Returns(("jwt-value", DateTime.UtcNow.AddHours(1)));

        var response = await CreateSut().LoginAsync(new LoginRequest { Username = "admin", Password = "Correct#Pass1" }, CancellationToken.None);

        Assert.Equal("jwt-value", response.Token);
        Assert.Equal("Admin", response.Role);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ThrowsInvalidCredentials()
    {
        _users.Setup(u => u.GetByUsernameAsync("admin", It.IsAny<CancellationToken>())).ReturnsAsync(ActiveUser("Correct#Pass1"));

        await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
            CreateSut().LoginAsync(new LoginRequest { Username = "admin", Password = "wrong" }, CancellationToken.None));
    }

    [Fact]
    public async Task Login_WithUnknownUser_ThrowsSameInvalidCredentialsException()
    {
        _users.Setup(u => u.GetByUsernameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
            CreateSut().LoginAsync(new LoginRequest { Username = "nobody", Password = "x" }, CancellationToken.None));
    }

    [Fact]
    public async Task Login_WithInactiveUser_ThrowsInvalidCredentials()
    {
        var user = ActiveUser("Correct#Pass1");
        user.IsActive = false;
        _users.Setup(u => u.GetByUsernameAsync("admin", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() =>
            CreateSut().LoginAsync(new LoginRequest { Username = "admin", Password = "Correct#Pass1" }, CancellationToken.None));
    }

    [Fact]
    public void PasswordHash_IsSaltedAndNeverEqualsThePlainPassword()
    {
        var first = _hasher.Hash("Same#Password1");
        var second = _hasher.Hash("Same#Password1");

        Assert.NotEqual("Same#Password1", first);
        Assert.NotEqual(first, second);
        Assert.True(_hasher.Verify(first, "Same#Password1"));
        Assert.False(_hasher.Verify(first, "other"));
    }
}
