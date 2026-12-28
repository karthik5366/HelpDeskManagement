namespace HelpDesk.Contracts;

public sealed record TicketEventResponse(
    int Id,
    int TicketId,
    string EventType,
    string Message,
    string Actor,
    DateTime CreatedAtUtc);
