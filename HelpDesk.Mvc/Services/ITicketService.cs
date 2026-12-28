using HelpDesk.Contracts;

namespace HelpDesk.Mvc.Services;

public interface ITicketService
{
    Task<List<TicketResponse>> GetAllTicketsAsync(CancellationToken cancellationToken = default);
    Task<TicketSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<PagedResponse<TicketResponse>> SearchTicketsAsync(TicketQueryParameters query, CancellationToken cancellationToken = default);
    Task<byte[]> ExportTicketsCsvAsync(TicketQueryParameters query, CancellationToken cancellationToken = default);
    Task<TicketResponse?> GetTicketByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<List<TicketResponse>> GetTicketsByStatusAsync(string status, CancellationToken cancellationToken = default);
    Task<TicketResponse> CreateTicketAsync(CreateTicketRequest request, CancellationToken cancellationToken = default);
    Task<bool> UpdateTicketAsync(int id, UpdateTicketRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteTicketAsync(int id, CancellationToken cancellationToken = default);
    Task<List<TicketEventResponse>> GetEventsAsync(int id, CancellationToken cancellationToken = default);
    Task<TicketEventResponse?> AddCommentAsync(int id, CreateCommentRequest request, CancellationToken cancellationToken = default);
}
