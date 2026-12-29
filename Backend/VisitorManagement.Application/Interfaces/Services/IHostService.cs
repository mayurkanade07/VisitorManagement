using VisitorManagement.Application.Dtos;

namespace VisitorManagement.Application.Interfaces.Services;

public interface IHostService
{
    Task<IReadOnlyList<HostResponse>> SearchAsync(string? term, CancellationToken cancellationToken);
}
