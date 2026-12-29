using VisitorManagement.Application.Dtos;

namespace VisitorManagement.Application.Interfaces.Services;

public interface IPurposeService
{
    Task<IReadOnlyList<PurposeResponse>> GetAllAsync(CancellationToken cancellationToken);
}
