using VisitorManagement.Application.Dtos;

namespace VisitorManagement.Application.Interfaces.Services;

public interface IVisitorService
{
    Task<CreateVisitorResult> CreateAsync(CreateVisitorRequest request, int actorUserId, string? idempotencyKey, CancellationToken cancellationToken);
    Task<VisitorResponse> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<PagedResult<VisitorListItemResponse>> SearchAsync(VisitorListQuery query, CancellationToken cancellationToken);
    Task<VisitorResponse> UpdateAsync(int id, UpdateVisitorRequest request, int actorUserId, CancellationToken cancellationToken);
    Task<string> ExportCsvAsync(VisitorListQuery query, CancellationToken cancellationToken);
}
