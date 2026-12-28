using HelpDesk.Contracts;

namespace HelpDesk.Mvc.Models;

public sealed class TicketListViewModel
{
    public required PagedResponse<TicketResponse> Results { get; init; }
    public required TicketQueryParameters Query { get; init; }
}
