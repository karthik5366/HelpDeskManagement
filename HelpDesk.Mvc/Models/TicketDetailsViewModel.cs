using HelpDesk.Contracts;

namespace HelpDesk.Mvc.Models;

public sealed class TicketDetailsViewModel
{
    public required TicketResponse Ticket { get; init; }
    public List<TicketEventResponse> Events { get; init; } = [];
    public CreateCommentRequest NewComment { get; init; } = new();
}
