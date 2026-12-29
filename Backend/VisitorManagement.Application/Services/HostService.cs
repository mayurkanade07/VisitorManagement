using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Interfaces.Repositories;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Application.Services;

public class HostService : IHostService
{
    private const int MaxResults = 20;
    private readonly IHostRepository _hosts;

    public HostService(IHostRepository hosts) => _hosts = hosts;

    public async Task<IReadOnlyList<HostResponse>> SearchAsync(string? term, CancellationToken cancellationToken)
    {
        var trimmed = string.IsNullOrWhiteSpace(term) ? null : term.Trim();
        if (trimmed is { Length: > 100 })
        {
            trimmed = trimmed[..100];
        }

        var hosts = await _hosts.SearchAsync(trimmed, MaxResults, cancellationToken);
        return hosts.Select(h => new HostResponse(h.Id, h.FullName, h.Department)).ToList();
    }
}
