using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Interfaces.Repositories;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Application.Services;

public class PurposeService : IPurposeService
{
    private readonly IPurposeRepository _purposes;

    public PurposeService(IPurposeRepository purposes) => _purposes = purposes;

    public async Task<IReadOnlyList<PurposeResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var purposes = await _purposes.GetActiveAsync(cancellationToken);
        return purposes.Select(p => new PurposeResponse(p.Id, p.Name)).ToList();
    }
}
