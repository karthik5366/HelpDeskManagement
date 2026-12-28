using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using HelpDesk.Api.Data;
using HelpDesk.Api.Models;
using HelpDesk.Api.Repositories;
using HelpDesk.Api.Services;
using HelpDesk.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HelpDesk.Tests;

public sealed class Round2FeatureTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly HelpDeskContext _context;
    private readonly TicketRepository _repository;

    public Round2FeatureTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        _connection.Open();

        var options = new DbContextOptionsBuilder<HelpDeskContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new HelpDeskContext(options);
        _context.Database.EnsureCreated();
        _repository = new TicketRepository(_context, NullLogger<TicketRepository>.Instance);
    }

    [Fact]
    public async Task TicketEvents_AuditTrailLogsCreateChangesAndSkipsNoOpUpdates()
    {
        var id = await _repository.CreateTicketAsync(new Ticket
        {
            Title = "VPN outage",
            Description = "Cannot connect from home.",
            Priority = TicketConstants.PriorityLow,
            RaisedBy = "Karthik"
        });

        // No-op update should NOT emit any extra event
        var noOp = await _repository.UpdateTicketAsync(new Ticket
        {
            Id = id,
            Title = "VPN outage",
            Description = "Cannot connect from home.",
            Priority = TicketConstants.PriorityLow,
            Status = TicketConstants.StatusOpen,
            RaisedBy = "Karthik"
        });
        Assert.True(noOp);

        // Status + Priority + Title change should emit 3 distinct events in the same transaction
        var changed = await _repository.UpdateTicketAsync(new Ticket
        {
            Id = id,
            Title = "VPN gateway outage",
            Description = "Cannot connect from home.",
            Priority = TicketConstants.PriorityHigh,
            Status = TicketConstants.StatusInProgress,
            RaisedBy = "Karthik"
        });
        Assert.True(changed);

        var events = await _repository.GetEventsAsync(id);
        Assert.NotNull(events);
        Assert.Equal(4, events.Count);
        Assert.Equal(TicketEventTypes.Created, events[0].EventType);
        Assert.Contains(events, e => e.EventType == TicketEventTypes.StatusChanged && e.Message.Contains("Open", StringComparison.Ordinal) && e.Message.Contains("In Progress", StringComparison.Ordinal));
        Assert.Contains(events, e => e.EventType == TicketEventTypes.PriorityChanged && e.Message.Contains("Low", StringComparison.Ordinal) && e.Message.Contains("High", StringComparison.Ordinal));
        Assert.Contains(events, e => e.EventType == TicketEventTypes.Updated && e.Message.Contains("Title", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddCommentAndCascadeDelete_RemovesChildTicketEvents()
    {
        var id = await _repository.CreateTicketAsync(new Ticket
        {
            Title = "Printer jam",
            Description = "Tray 2",
            Priority = TicketConstants.PriorityMedium,
            RaisedBy = "Ananya"
        });

        var comment = await _repository.AddCommentAsync(id, "Cleared roller jam", "Tech Support");
        Assert.NotNull(comment);
        Assert.Equal(TicketEventTypes.Comment, comment.EventType);
        Assert.Equal("Tech Support", comment.Actor);

        Assert.Equal(2, await _context.TicketEvents.CountAsync(e => e.TicketId == id));

        var deleted = await _repository.DeleteTicketAsync(id);
        Assert.True(deleted);
        Assert.Equal(0, await _context.TicketEvents.CountAsync(e => e.TicketId == id));
    }

    [Fact]
    public async Task GetEventsAndAddComment_ReturnNull_WhenTicketMissing()
    {
        Assert.Null(await _repository.GetEventsAsync(9999));
        Assert.Null(await _repository.AddCommentAsync(9999, "Hello", "Agent"));
    }

    [Fact]
    public async Task SearchTicketsAsync_SupportsCaseInsensitiveSearchFilterSortAndPaging()
    {
        await _repository.CreateTicketAsync(new Ticket { Title = "Alpha VPN", Description = "Network issue", Priority = TicketConstants.PriorityLow, RaisedBy = "Alice" });
        var id2 = await _repository.CreateTicketAsync(new Ticket { Title = "Beta printer", Description = "USB failure", Priority = TicketConstants.PriorityHigh, RaisedBy = "Bob" });
        await _repository.CreateTicketAsync(new Ticket { Title = "Gamma vpn", Description = "Timeout error", Priority = TicketConstants.PriorityMedium, RaisedBy = "Charlie" });

        await _repository.UpdateTicketAsync(new Ticket { Id = id2, Title = "Beta printer", Description = "USB failure", Priority = TicketConstants.PriorityHigh, Status = TicketConstants.StatusClosed, RaisedBy = "Bob" });

        // Case-insensitive search on Title/Description/RaisedBy
        var vpnResults = await _repository.SearchTicketsAsync(new TicketQueryParameters { Q = "VPN" });
        Assert.Equal(2, vpnResults.TotalCount);

        // Priority sort places High first
        var byPriority = await _repository.SearchTicketsAsync(new TicketQueryParameters { Sort = TicketQueryParameters.SortPriority });
        Assert.Equal(TicketConstants.PriorityHigh, byPriority.Items[0].Priority);
        Assert.Equal(TicketConstants.PriorityLow, byPriority.Items[^1].Priority);

        // Status filter
        var closedOnly = await _repository.SearchTicketsAsync(new TicketQueryParameters { Status = TicketConstants.StatusClosed });
        Assert.Single(closedOnly.Items);
        Assert.Equal(id2, closedOnly.Items[0].Id);

        // Pagination metadata and page clamping
        var page1 = await _repository.SearchTicketsAsync(new TicketQueryParameters { Page = 1, PageSize = 2, Sort = TicketQueryParameters.SortTitle });
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.False(page1.HasPreviousPage);
        Assert.True(page1.HasNextPage);
        Assert.Equal(["Alpha VPN", "Beta printer"], page1.Items.Select(t => t.Title).ToList());

        var pageOutOfRange = await _repository.SearchTicketsAsync(new TicketQueryParameters { Page = 99, PageSize = 2 });
        Assert.Empty(pageOutOfRange.Items);
        Assert.Equal(3, pageOutOfRange.TotalCount);

        var pageOverflow = await _repository.SearchTicketsAsync(new TicketQueryParameters { Page = int.MaxValue, PageSize = 100 });
        Assert.Empty(pageOverflow.Items);
        Assert.Equal(3, pageOverflow.TotalCount);
    }

    [Theory]
    [InlineData("=CMD|' /C calc'!A0", "'=CMD|' /C calc'!A0")]
    [InlineData("+1+1", "'+1+1")]
    [InlineData("-2+3", "'-2+3")]
    [InlineData("@SUM(A1:A2)", "'@SUM(A1:A2)")]
    [InlineData("\t=1", "'\t=1")]
    [InlineData("\n=SUM(1,2)", "\"'\n=SUM(1,2)\"")]
    [InlineData(" =1+1", "' =1+1")]
    [InlineData("Normal, \"quoted\"", "\"Normal, \"\"quoted\"\"\"")]
    public void CsvExporter_NeutralizesFormulasAndQuotesRfc4180(string input, string expected)
    {
        Assert.Equal(expected, TicketCsvExporter.EscapeCsvField(input));
    }

    [Fact]
    public void CreateCommentRequest_RejectsWhitespaceOnly()
    {
        var request = new CreateCommentRequest { Message = "   \t  " };
        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.False(valid);
        Assert.NotEmpty(results);
    }

    [Fact]
    public void TicketQueryParameters_ClampsBoundsAndAllowlistsSort()
    {
        var query = new TicketQueryParameters { Page = -5, PageSize = 500, Sort = "DROP TABLE Tickets" };

        Assert.Equal(1, query.GetNormalizedPage());
        Assert.Equal(TicketQueryParameters.MaxPageSize, query.GetNormalizedPageSize());
        Assert.Equal(TicketQueryParameters.SortNewest, query.GetNormalizedSort());
    }

    [Fact]
    public async Task DemoDataSeeder_IsIdempotent()
    {
        var first = await DemoDataSeeder.SeedIfEmptyAsync(_context);
        var second = await DemoDataSeeder.SeedIfEmptyAsync(_context);

        Assert.Equal(12, first);
        Assert.Equal(0, second);
        Assert.Equal(12, await _context.Tickets.CountAsync());
        Assert.True(await _context.TicketEvents.CountAsync() > 12);
    }

    [Fact]
    public async Task ApiEndToEnd_EventsCommentsSearchAndFormulaSafeExport_Work()
    {
        using var factory = new TicketApiFactory();
        using var client = factory.CreateClient();

        // Create ticket containing a spreadsheet formula payload
        var createRes = await client.PostAsJsonAsync("/api/Ticket", new CreateTicketRequest
        {
            Title = "=HYPERLINK(\"http://evil.example\")",
            Description = "Line1, \"quoted\"",
            Priority = TicketConstants.PriorityHigh,
            RaisedBy = "@attacker"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(created);

        // Add comment -> 201 Created
        var commentRes = await client.PostAsJsonAsync($"/api/Ticket/{created.Id}/Comments", new CreateCommentRequest
        {
            Actor = "Reviewer",
            Message = "Verified formula neutralization"
        });
        Assert.Equal(HttpStatusCode.Created, commentRes.StatusCode);

        // Events timeline -> 2 events (Created + Comment)
        var events = await client.GetFromJsonAsync<List<TicketEventResponse>>($"/api/Ticket/{created.Id}/Events");
        Assert.NotNull(events);
        Assert.Equal(2, events.Count);
        Assert.Equal(TicketEventTypes.Created, events[0].EventType);
        Assert.Equal(TicketEventTypes.Comment, events[1].EventType);

        // Search -> returns PagedResponse
        var search = await client.GetFromJsonAsync<PagedResponse<TicketResponse>>("/api/Ticket/Search?q=evil&page=1&pageSize=10");
        Assert.NotNull(search);
        Assert.Equal(1, search.TotalCount);
        Assert.Single(search.Items);

        // Export CSV -> attachment header + formula neutralized with leading single quote
        using var exportRes = await client.GetAsync("/api/Ticket/Export?priority=High");
        Assert.Equal(HttpStatusCode.OK, exportRes.StatusCode);
        Assert.Equal("text/csv", exportRes.Content.Headers.ContentType?.MediaType);
        Assert.Equal("tickets-export.csv", exportRes.Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        var csv = await exportRes.Content.ReadAsStringAsync();
        Assert.Contains("'=HYPERLINK(", csv, StringComparison.Ordinal);
        Assert.Contains("'@attacker", csv, StringComparison.Ordinal);
        Assert.Contains("\"Line1, \"\"quoted\"\"\"", csv, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ApiKeyMiddleware_ProtectsNewEndpoints()
    {
        using var factory = new TicketApiFactory(apiKey: "round2-secret-key");
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/Ticket/Search")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/Ticket/Export")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/Ticket/1/Events")).StatusCode);
    }

    [Theory]
    [InlineData(TicketEventTypes.Created, true)]
    [InlineData(TicketEventTypes.StatusChanged, true)]
    [InlineData(TicketEventTypes.PriorityChanged, true)]
    [InlineData(TicketEventTypes.Updated, true)]
    [InlineData(TicketEventTypes.Comment, true)]
    [InlineData("Deleted", false)]
    [InlineData(null, false)]
    public void TicketEventTypes_IsValid_MatchesAllowlist(string? value, bool expected)
    {
        Assert.Equal(expected, TicketEventTypes.IsValid(value));
    }

    [Fact]
    public void TicketQueryParameters_ToQueryString_EncodesFiltersAndOptionalPaging()
    {
        var query = new TicketQueryParameters
        {
            Q = "VPN error",
            Status = TicketConstants.StatusInProgress,
            Priority = TicketConstants.PriorityHigh,
            Sort = TicketQueryParameters.SortPriority,
            Page = 2,
            PageSize = 25
        };

        var withPaging = query.ToQueryString(includePaging: true);
        Assert.Contains("q=VPN%20error", withPaging, StringComparison.Ordinal);
        Assert.Contains("status=In%20Progress", withPaging, StringComparison.Ordinal);
        Assert.Contains("priority=High", withPaging, StringComparison.Ordinal);
        Assert.Contains("sort=priority", withPaging, StringComparison.Ordinal);
        Assert.Contains("page=2&pageSize=25", withPaging, StringComparison.Ordinal);

        var withoutPaging = query.ToQueryString(includePaging: false);
        Assert.DoesNotContain("page=", withoutPaging, StringComparison.Ordinal);
        Assert.DoesNotContain("pageSize=", withoutPaging, StringComparison.Ordinal);
    }

    [Fact]
    public void CsvExporter_BuildCsv_IncludesHeaderAndNeutralizesCarriageReturnFormula()
    {
        var csv = TicketCsvExporter.BuildCsv(
        [
            new Ticket
            {
                Id = 7,
                Title = "\r=SUM(1,2)",
                Description = "",
                Priority = TicketConstants.PriorityLow,
                Status = TicketConstants.StatusOpen,
                RaisedBy = "Karthik",
                CreatedDate = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc)
            }
        ]);

        Assert.StartsWith("Id,Title,Description,Priority,Status,RaisedBy,CreatedDateUtc", csv, StringComparison.Ordinal);
        Assert.Contains("\"'\r=SUM(1,2)\"", csv, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SearchTicketsAsync_SortsByOldestAndStatus()
    {
        var first = await _repository.CreateTicketAsync(new Ticket { Title = "First", Description = "D", Priority = TicketConstants.PriorityLow, RaisedBy = "A" });
        var second = await _repository.CreateTicketAsync(new Ticket { Title = "Second", Description = "D", Priority = TicketConstants.PriorityLow, RaisedBy = "A" });
        await _repository.UpdateTicketAsync(new Ticket { Id = first, Title = "First", Description = "D", Priority = TicketConstants.PriorityLow, Status = TicketConstants.StatusClosed, RaisedBy = "A" });

        var oldest = await _repository.SearchTicketsAsync(new TicketQueryParameters { Sort = TicketQueryParameters.SortOldest });
        Assert.Equal([first, second], oldest.Items.Select(t => t.Id).ToList());

        var byStatus = await _repository.SearchTicketsAsync(new TicketQueryParameters { Sort = TicketQueryParameters.SortStatus });
        Assert.Equal([second, first], byStatus.Items.Select(t => t.Id).ToList());
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
