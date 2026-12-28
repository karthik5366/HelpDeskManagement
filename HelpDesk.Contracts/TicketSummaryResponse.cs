namespace HelpDesk.Contracts;

public sealed record TicketSummaryResponse(
    int Total,
    int Open,
    int InProgress,
    int Closed,
    int LowPriority = 0,
    int MediumPriority = 0,
    int HighPriority = 0);
