namespace HelpDesk.Contracts;

public sealed class TicketQueryParameters
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;

    public const string SortNewest = "newest";
    public const string SortOldest = "oldest";
    public const string SortPriority = "priority";
    public const string SortStatus = "status";
    public const string SortTitle = "title";

    public static readonly IReadOnlyList<string> AllowedSorts =
    [
        SortNewest,
        SortOldest,
        SortPriority,
        SortStatus,
        SortTitle
    ];

    public string? Q { get; set; }
    public string? Status { get; set; }
    public string? Priority { get; set; }
    public string? Sort { get; set; } = SortNewest;
    public int Page { get; set; } = DefaultPage;
    public int PageSize { get; set; } = DefaultPageSize;

    public int GetNormalizedPage() => Page < 1 ? DefaultPage : Page;

    public int GetNormalizedPageSize() => PageSize switch
    {
        < 1 => DefaultPageSize,
        > MaxPageSize => MaxPageSize,
        _ => PageSize
    };

    public string GetNormalizedSort()
    {
        if (string.IsNullOrWhiteSpace(Sort))
        {
            return SortNewest;
        }

        var candidate = Sort.Trim().ToLowerInvariant();
        return AllowedSorts.Contains(candidate, StringComparer.Ordinal)
            ? candidate
            : SortNewest;
    }

    public string? GetNormalizedStatus()
    {
        if (string.IsNullOrWhiteSpace(Status) || string.Equals(Status.Trim(), "All", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Status.Trim();
    }

    public string? GetNormalizedPriority()
    {
        if (string.IsNullOrWhiteSpace(Priority) || string.Equals(Priority.Trim(), "All", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Priority.Trim();
    }

    public string? GetNormalizedSearchTerm() =>
        string.IsNullOrWhiteSpace(Q) ? null : Q.Trim();

    public string ToQueryString(bool includePaging = true)
    {
        var parts = new List<string>();

        var search = GetNormalizedSearchTerm();
        if (search is not null)
        {
            parts.Add($"q={Uri.EscapeDataString(search)}");
        }

        var status = GetNormalizedStatus();
        if (status is not null)
        {
            parts.Add($"status={Uri.EscapeDataString(status)}");
        }

        var priority = GetNormalizedPriority();
        if (priority is not null)
        {
            parts.Add($"priority={Uri.EscapeDataString(priority)}");
        }

        parts.Add($"sort={Uri.EscapeDataString(GetNormalizedSort())}");

        if (includePaging)
        {
            parts.Add($"page={GetNormalizedPage()}");
            parts.Add($"pageSize={GetNormalizedPageSize()}");
        }

        return string.Join("&", parts);
    }
}
