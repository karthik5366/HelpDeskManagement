namespace HelpDesk.Contracts;

public static class TicketConstants
{
    public const string PriorityLow = "Low";
    public const string PriorityMedium = "Medium";
    public const string PriorityHigh = "High";

    public const string StatusOpen = "Open";
    public const string StatusInProgress = "In Progress";
    public const string StatusClosed = "Closed";

    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 4000;
    public const int PriorityMaxLength = 20;
    public const int StatusMaxLength = 20;
    public const int RaisedByMaxLength = 100;

    public const string ApiKeyHeaderName = "X-Api-Key";

    public static readonly IReadOnlyList<string> Priorities =
    [
        PriorityLow,
        PriorityMedium,
        PriorityHigh
    ];

    public static readonly IReadOnlyList<string> Statuses =
    [
        StatusOpen,
        StatusInProgress,
        StatusClosed
    ];

    public static bool IsValidPriority(string? priority) =>
        priority is not null && Priorities.Contains(priority, StringComparer.Ordinal);

    public static bool IsValidStatus(string? status) =>
        status is not null && Statuses.Contains(status, StringComparer.Ordinal);
}
