using HelpDesk.Api.Models;
using HelpDesk.Contracts;

namespace HelpDesk.Api.Repositories;

public interface ITicketRepository
{
    Task<List<Ticket>> GetAllTicketsAsync(CancellationToken cancellationToken = default);
    Task<Ticket?> GetTicketByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<List<Ticket>> GetTicketsByStatusAsync(string status, CancellationToken cancellationToken = default);
    Task<TicketSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<PagedResponse<Ticket>> SearchTicketsAsync(TicketQueryParameters query, CancellationToken cancellationToken = default);
    Task<List<Ticket>> GetFilteredTicketsAsync(TicketQueryParameters query, CancellationToken cancellationToken = default);
    Task<int> CreateTicketAsync(Ticket ticket, CancellationToken cancellationToken = default);
    Task<bool> UpdateTicketAsync(Ticket ticket, CancellationToken cancellationToken = default);
    Task<bool> DeleteTicketAsync(int id, CancellationToken cancellationToken = default);
    Task<List<TicketEvent>?> GetEventsAsync(int ticketId, CancellationToken cancellationToken = default);
    Task<TicketEvent?> AddCommentAsync(int ticketId, string message, string actor, CancellationToken cancellationToken = default);
}
