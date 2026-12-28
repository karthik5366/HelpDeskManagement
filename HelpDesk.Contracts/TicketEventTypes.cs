namespace HelpDesk.Contracts;

public static class TicketEventTypes
{
    public const string Created = "Created";
    public const string StatusChanged = "StatusChanged";
    public const string PriorityChanged = "PriorityChanged";
    public const string Updated = "Updated";
    public const string Comment = "Comment";

    public const int EventTypeMaxLength = 30;
    public const int MessageMaxLength = 2000;
    public const int ActorMaxLength = 100;

    public static readonly IReadOnlyList<string> All =
    [
        Created,
        StatusChanged,
        PriorityChanged,
        Updated,
        Comment
    ];

    public static bool IsValid(string? eventType) =>
        eventType is not null && All.Contains(eventType, StringComparer.Ordinal);
}
