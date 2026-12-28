namespace HelpDesk.Contracts;

public sealed record TicketSummaryResponse(
    int Total,
    int Open,
    int InProgress,
    int Closed);
