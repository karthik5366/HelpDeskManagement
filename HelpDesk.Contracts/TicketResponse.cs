namespace HelpDesk.Contracts;

public sealed record TicketResponse(
    int Id,
    string Title,
    string Description,
    string Priority,
    string Status,
    string RaisedBy,
    DateTime CreatedDate);
