using HelpDesk.Api.Data;
using HelpDesk.Api.Models;
using HelpDesk.Api.Repositories;
using HelpDesk.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HelpDesk.Tests;

public sealed class TicketRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly HelpDeskContext _context;
    private readonly TicketRepository _repository;

    public TicketRepositoryTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<HelpDeskContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new HelpDeskContext(options);
        _context.Database.EnsureCreated();
        _repository = new TicketRepository(_context, NullLogger<TicketRepository>.Instance);
    }

    [Fact]
    public async Task CreateTicketAsync_ForcesOpenStatusUtcDateAndTrimsStrings()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);
        var ticket = new Ticket
        {
            Id = 999,
            Title = "  VPN down  ",
            Description = "  Error 809  ",
            Priority = "  High ",
            Status = TicketConstants.StatusClosed, // Should be overridden server-side
            RaisedBy = "  Karthik  ",
            CreatedDate = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        var id = await _repository.CreateTicketAsync(ticket);
        var stored = await _repository.GetTicketByIdAsync(id);

        Assert.True(id > 0);
        Assert.NotNull(stored);
        Assert.Equal("VPN down", stored.Title);
        Assert.Equal("Error 809", stored.Description);
        Assert.Equal("High", stored.Priority);
        Assert.Equal(TicketConstants.StatusOpen, stored.Status);
        Assert.Equal("Karthik", stored.RaisedBy);
        Assert.True(stored.CreatedDate >= before);
    }

    [Fact]
    public async Task UpdateTicketAsync_AfterAsNoTrackingRead_PreservesImmutableCreatedDate()
    {
        var id = await _repository.CreateTicketAsync(new Ticket
        {
            Title = "Initial",
            Description = "Initial desc",
            Priority = TicketConstants.PriorityLow,
            RaisedBy = "Karthik"
        });

        var read = await _repository.GetTicketByIdAsync(id);
        Assert.NotNull(read);
        var originalCreated = read.CreatedDate;

        var updated = await _repository.UpdateTicketAsync(new Ticket
        {
            Id = id,
            Title = "  Updated  ",
            Description = "Updated desc",
            Priority = TicketConstants.PriorityHigh,
            Status = TicketConstants.StatusInProgress,
            RaisedBy = "Karthik",
            CreatedDate = new DateTime(1999, 1, 1, 0, 0, 0, DateTimeKind.Utc) // Attempted tamper
        });

        Assert.True(updated);
        var reloaded = await _repository.GetTicketByIdAsync(id);
        Assert.NotNull(reloaded);
        Assert.Equal("Updated", reloaded.Title);
        Assert.Equal(TicketConstants.StatusInProgress, reloaded.Status);
        Assert.Equal(originalCreated, reloaded.CreatedDate);
    }

    [Fact]
    public async Task UpdateAndDelete_ReturnFalse_WhenTicketMissing()
    {
        var updateResult = await _repository.UpdateTicketAsync(new Ticket
        {
            Id = 404,
            Title = "Missing",
            Description = "Missing",
            Priority = "Low",
            Status = "Open",
            RaisedBy = "Karthik"
        });

        var deleteResult = await _repository.DeleteTicketAsync(404);

        Assert.False(updateResult);
        Assert.False(deleteResult);
    }

    [Fact]
    public async Task GetAllAndByStatus_ReturnDeterministicNewestFirstOrder()
    {
        var first = await _repository.CreateTicketAsync(new Ticket
        {
            Title = "First",
            Description = "Desc 1",
            Priority = "Low",
            RaisedBy = "Karthik"
        });
        var second = await _repository.CreateTicketAsync(new Ticket
        {
            Title = "Second",
            Description = "Desc 2",
            Priority = "High",
            RaisedBy = "Karthik"
        });
        await _repository.UpdateTicketAsync(new Ticket
        {
            Id = second,
            Title = "Second",
            Description = "Desc 2",
            Priority = "High",
            Status = TicketConstants.StatusClosed,
            RaisedBy = "Karthik"
        });

        var all = await _repository.GetAllTicketsAsync();
        Assert.Equal([second, first], all.Select(t => t.Id).ToList());

        var closed = await _repository.GetTicketsByStatusAsync(TicketConstants.StatusClosed);
        Assert.Equal([second], closed.Select(t => t.Id).ToList());
    }

    [Fact]
    public async Task GetSummaryAsync_ComputesCountsInSql()
    {
        var id1 = await _repository.CreateTicketAsync(new Ticket { Title = "T1", Description = "D", Priority = "Low", RaisedBy = "K" });
        var id2 = await _repository.CreateTicketAsync(new Ticket { Title = "T2", Description = "D", Priority = "Medium", RaisedBy = "K" });
        await _repository.CreateTicketAsync(new Ticket { Title = "T3", Description = "D", Priority = "High", RaisedBy = "K" });

        await _repository.UpdateTicketAsync(new Ticket { Id = id1, Title = "T1", Description = "D", Priority = "Low", Status = TicketConstants.StatusInProgress, RaisedBy = "K" });
        await _repository.UpdateTicketAsync(new Ticket { Id = id2, Title = "T2", Description = "D", Priority = "Medium", Status = TicketConstants.StatusClosed, RaisedBy = "K" });

        var summary = await _repository.GetSummaryAsync();

        Assert.Equal(
            new TicketSummaryResponse(
                Total: 3,
                Open: 1,
                InProgress: 1,
                Closed: 1,
                LowPriority: 1,
                MediumPriority: 1,
                HighPriority: 1),
            summary);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
