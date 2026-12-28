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
        var now = DateTime.UtcNow;
        ticket.CreatedDate = now;

        ticket.Events.Add(new TicketEvent
        {
            EventType = TicketEventTypes.Created,
            Message = $"Ticket created with priority '{ticket.Priority}' and status '{ticket.Status}'.",
            Actor = ticket.RaisedBy,
            CreatedAtUtc = now
        });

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

        var newTitle = ticket.Title.Trim();
        var newDescription = ticket.Description.Trim();
        var newPriority = ticket.Priority.Trim();
        var newStatus = ticket.Status.Trim();
        var newRaisedBy = ticket.RaisedBy.Trim();
        var now = DateTime.UtcNow;

        if (!string.Equals(existing.Status, newStatus, StringComparison.Ordinal))
        {
            _context.TicketEvents.Add(new TicketEvent
            {
                TicketId = existing.Id,
                EventType = TicketEventTypes.StatusChanged,
                Message = $"Status changed from '{existing.Status}' to '{newStatus}'.",
                Actor = "System",
                CreatedAtUtc = now
            });
        }

        if (!string.Equals(existing.Priority, newPriority, StringComparison.Ordinal))
        {
            _context.TicketEvents.Add(new TicketEvent
            {
                TicketId = existing.Id,
                EventType = TicketEventTypes.PriorityChanged,
                Message = $"Priority changed from '{existing.Priority}' to '{newPriority}'.",
                Actor = "System",
                CreatedAtUtc = now
            });
        }

        var updatedFields = new List<string>();
        if (!string.Equals(existing.Title, newTitle, StringComparison.Ordinal))
        {
            updatedFields.Add("Title");
        }
        if (!string.Equals(existing.Description, newDescription, StringComparison.Ordinal))
        {
            updatedFields.Add("Description");
        }
        if (!string.Equals(existing.RaisedBy, newRaisedBy, StringComparison.Ordinal))
        {
            updatedFields.Add("RaisedBy");
        }

        if (updatedFields.Count > 0)
        {
            _context.TicketEvents.Add(new TicketEvent
            {
                TicketId = existing.Id,
                EventType = TicketEventTypes.Updated,
                Message = $"Updated ticket fields: {string.Join(", ", updatedFields)}.",
                Actor = "System",
                CreatedAtUtc = now
            });
        }

        existing.Title = newTitle;
        existing.Description = newDescription;
        existing.Priority = newPriority;
        existing.Status = newStatus;
        existing.RaisedBy = newRaisedBy;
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

    public async Task<List<TicketEvent>?> GetEventsAsync(int ticketId, CancellationToken cancellationToken = default)
    {
        var exists = await _context.Tickets
            .AsNoTracking()
            .AnyAsync(t => t.Id == ticketId, cancellationToken);

        if (!exists)
        {
            return null;
        }

        return await _context.TicketEvents
            .AsNoTracking()
            .Where(e => e.TicketId == ticketId)
            .OrderBy(e => e.CreatedAtUtc)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<TicketEvent?> AddCommentAsync(
        int ticketId,
        string message,
        string actor,
        CancellationToken cancellationToken = default)
    {
        var exists = await _context.Tickets
            .AsNoTracking()
            .AnyAsync(t => t.Id == ticketId, cancellationToken);

        if (!exists)
        {
            return null;
        }

        var ticketEvent = new TicketEvent
        {
            TicketId = ticketId,
            EventType = TicketEventTypes.Comment,
            Message = message.Trim(),
            Actor = string.IsNullOrWhiteSpace(actor) ? "Agent" : actor.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.TicketEvents.Add(ticketEvent);
        await _context.SaveChangesAsync(cancellationToken);
        return ticketEvent;
    }
}
