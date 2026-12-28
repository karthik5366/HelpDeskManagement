using HelpDesk.Api.Data;
using HelpDesk.Api.Models;
using HelpDesk.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Repositories;

public sealed class TicketRepository : ITicketRepository
{
    private readonly HelpDeskContext _context;
    private readonly ILogger<TicketRepository> _logger;

    public TicketRepository(HelpDeskContext context, ILogger<TicketRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<Ticket>> GetAllTicketsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Tickets
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedDate)
            .ThenByDescending(t => t.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<Ticket?> GetTicketByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    public async Task<List<Ticket>> GetTicketsByStatusAsync(string status, CancellationToken cancellationToken = default)
    {
        return await _context.Tickets
            .AsNoTracking()
            .Where(t => t.Status == status)
            .OrderByDescending(t => t.CreatedDate)
            .ThenByDescending(t => t.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<TicketSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var counts = await _context.Tickets
            .AsNoTracking()
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var open = 0;
        var inProgress = 0;
        var closed = 0;
        var total = 0;

        foreach (var entry in counts)
        {
            total += entry.Count;
            switch (entry.Status)
            {
                case TicketConstants.StatusOpen:
                    open = entry.Count;
                    break;
                case TicketConstants.StatusInProgress:
                    inProgress = entry.Count;
                    break;
                case TicketConstants.StatusClosed:
                    closed = entry.Count;
                    break;
            }
        }

        return new TicketSummaryResponse(total, open, inProgress, closed);
    }

    public async Task<int> CreateTicketAsync(Ticket ticket, CancellationToken cancellationToken = default)
    {
        // Enforce server-assigned fields regardless of what callers populate.
        ticket.Id = 0;
        ticket.Title = ticket.Title.Trim();
        ticket.Description = ticket.Description.Trim();
        ticket.Priority = ticket.Priority.Trim();
        ticket.Status = TicketConstants.StatusOpen;
        ticket.RaisedBy = ticket.RaisedBy.Trim();
        ticket.CreatedDate = DateTime.UtcNow;

        _context.Tickets.Add(ticket);
        await _context.SaveChangesAsync(cancellationToken);
        return ticket.Id;
    }

    public async Task<bool> UpdateTicketAsync(Ticket ticket, CancellationToken cancellationToken = default)
    {
        var existing = await _context.Tickets
            .FirstOrDefaultAsync(t => t.Id == ticket.Id, cancellationToken);

        if (existing is null)
        {
            return false;
        }

        existing.Title = ticket.Title.Trim();
        existing.Description = ticket.Description.Trim();
        existing.Priority = ticket.Priority.Trim();
        existing.Status = ticket.Status.Trim();
        existing.RaisedBy = ticket.RaisedBy.Trim();
        // CreatedDate is intentionally immutable and preserved from the stored row.

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict while updating ticket {TicketId}.", ticket.Id);
            return false;
        }
    }

    public async Task<bool> DeleteTicketAsync(int id, CancellationToken cancellationToken = default)
    {
        var existing = await _context.Tickets
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (existing is null)
        {
            return false;
        }

        _context.Tickets.Remove(existing);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict while deleting ticket {TicketId}.", id);
            return false;
        }
    }
}
