using System.Globalization;
using System.Text;
using HelpDesk.Api.Models;

namespace HelpDesk.Api.Services;

public static class TicketCsvExporter
{
    private const string Header = "Id,Title,Description,Priority,Status,RaisedBy,CreatedDateUtc";

    public static string BuildCsv(IEnumerable<Ticket> tickets)
    {
        var sb = new StringBuilder();
        sb.AppendLine(Header);

        foreach (var ticket in tickets)
        {
            sb.Append(ticket.Id.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(EscapeCsvField(ticket.Title)).Append(',');
            sb.Append(EscapeCsvField(ticket.Description)).Append(',');
            sb.Append(EscapeCsvField(ticket.Priority)).Append(',');
            sb.Append(EscapeCsvField(ticket.Status)).Append(',');
            sb.Append(EscapeCsvField(ticket.RaisedBy)).Append(',');
            sb.Append(EscapeCsvField(DateTime.SpecifyKind(ticket.CreatedDate, DateTimeKind.Utc)
                .ToString("O", CultureInfo.InvariantCulture)));
            sb.AppendLine();
        }

        return sb.ToString();
    }

    /// <summary>
    /// Neutralizes spreadsheet formula injection (CWE-1236) and applies RFC-4180 quoting.
    /// </summary>
    public static string EscapeCsvField(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sanitized = NeutralizeFormula(value);
        var needsQuotes = sanitized.Contains(',')
            || sanitized.Contains('"')
            || sanitized.Contains('\r')
            || sanitized.Contains('\n');

        if (!needsQuotes)
        {
            return sanitized;
        }

        return $"\"{sanitized.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private static string NeutralizeFormula(string value)
    {
        if (value.Length == 0)
        {
            return value;
        }

        var first = value[0];
        if (first is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n')
        {
            return "'" + value;
        }

        var trimmed = value.TrimStart();
        if (trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@')
        {
            return "'" + value;
        }

        return value;
    }
}
