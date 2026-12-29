namespace VisitorManagement.Application.Interfaces.Services;

public interface IPasswordService
{
    string Hash(string password);
    bool Verify(string passwordHash, string password);
}
