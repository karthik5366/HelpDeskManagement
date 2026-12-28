using System.Text;
using HelpDesk.Api.Models;
using HelpDesk.Api.Repositories;
using HelpDesk.Api.Services;
using HelpDesk.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class TicketController : ControllerBase
{
    private readonly ITicketRepository _repository;
    private readonly ILogger<TicketController> _logger;

    public TicketController(ITicketRepository repository, ILogger<TicketController> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    // GET: /api/Ticket/All
    [HttpGet("All")]
    [ProducesResponseType<List<TicketResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllTickets(CancellationToken cancellationToken = default)
    {
        var tickets = await _repository.GetAllTicketsAsync(cancellationToken);
        return Ok(tickets.Select(ToResponse).ToList());
    }

    // GET: /api/Ticket/Summary
    [HttpGet("Summary")]
    [ProducesResponseType<TicketSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken = default)
    {
        var summary = await _repository.GetSummaryAsync(cancellationToken);
        return Ok(summary);
    }

    // GET: /api/Ticket/Search?q=&status=&priority=&sort=&page=&pageSize=
    [HttpGet("Search")]
    [ProducesResponseType<PagedResponse<TicketResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SearchTickets(
        [FromQuery] TicketQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateFilterParameters(query);
        if (validationError is not null)
        {
            return validationError;
        }

        var result = await _repository.SearchTicketsAsync(query, cancellationToken);
        var mapped = new PagedResponse<TicketResponse>(
            result.Items.Select(ToResponse).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);

        return Ok(mapped);
    }

    // GET: /api/Ticket/Export?q=&status=&priority=&sort=
    [HttpGet("Export")]
    [Produces("text/csv")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportTickets(
        [FromQuery] TicketQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateFilterParameters(query);
        if (validationError is not null)
        {
            return validationError;
        }

        var tickets = await _repository.GetFilteredTicketsAsync(query, cancellationToken);
        var csv = TicketCsvExporter.BuildCsv(tickets);
        var bytes = Encoding.UTF8.GetBytes(csv);

        _logger.LogInformation("Exported {Count} ticket(s) as CSV.", tickets.Count);
        return File(bytes, "text/csv; charset=utf-8", "tickets-export.csv");
    }

    // GET: /api/Ticket/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType<TicketResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTicketById(int id, CancellationToken cancellationToken = default)
    {
        var ticket = await _repository.GetTicketByIdAsync(id, cancellationToken);
        if (ticket is null)
        {
            _logger.LogInformation("Ticket {TicketId} was not found.", id);
            return NotFound();
        }

        return Ok(ToResponse(ticket));
    }

    // GET: /api/Ticket/Status/{status}
    [HttpGet("Status/{status}")]
    [ProducesResponseType<List<TicketResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetTicketsByStatus(string status, CancellationToken cancellationToken = default)
    {
        if (!TicketConstants.IsValidStatus(status))
        {
            _logger.LogWarning("Rejected invalid ticket status filter: {Status}.", status);
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["status"] = [$"Status must be one of: {string.Join(", ", TicketConstants.Statuses)}."]
            })
            {
                Title = "Invalid status filter",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var tickets = await _repository.GetTicketsByStatusAsync(status, cancellationToken);
        return Ok(tickets.Select(ToResponse).ToList());
    }

    // POST: /api/Ticket
    [HttpPost]
    [ProducesResponseType<TicketResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateTicket(
        [FromBody] CreateTicketRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            _logger.LogWarning("Rejected create ticket request with null body.");
            return BadRequest();
        }

        var entity = new Ticket
        {
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Priority = request.Priority.Trim(),
            Status = TicketConstants.StatusOpen,
            RaisedBy = request.RaisedBy.Trim(),
            CreatedDate = DateTime.UtcNow
        };

        var id = await _repository.CreateTicketAsync(entity, cancellationToken);
        entity.Id = id;

        _logger.LogInformation(
            "Created ticket {TicketId} with priority {Priority} and status {Status}.",
            entity.Id,
            entity.Priority,
            entity.Status);

        return CreatedAtAction(nameof(GetTicketById), new { id = entity.Id }, ToResponse(entity));
    }

    // PUT: /api/Ticket/{id}
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTicket(
        int id,
        [FromBody] UpdateTicketRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || id != request.Id)
        {
            _logger.LogWarning("Rejected update ticket request for route id {RouteId} due to null body or id mismatch.", id);
            return BadRequest();
        }

        var entity = new Ticket
        {
            Id = request.Id,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Priority = request.Priority.Trim(),
            Status = request.Status.Trim(),
            RaisedBy = request.RaisedBy.Trim(),
            CreatedDate = request.CreatedDate
        };

        var updated = await _repository.UpdateTicketAsync(entity, cancellationToken);
        if (!updated)
        {
            _logger.LogInformation("Update skipped because ticket {TicketId} was not found.", id);
            return NotFound();
        }

        _logger.LogInformation(
            "Updated ticket {TicketId} to priority {Priority} and status {Status}.",
            entity.Id,
            entity.Priority,
            entity.Status);

        return NoContent();
    }

    // DELETE: /api/Ticket/{id}
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteTicket(int id, CancellationToken cancellationToken = default)
    {
        var deleted = await _repository.DeleteTicketAsync(id, cancellationToken);
        if (!deleted)
        {
            _logger.LogInformation("Delete skipped because ticket {TicketId} was not found.", id);
            return NotFound();
        }

        _logger.LogInformation("Deleted ticket {TicketId}.", id);
        return NoContent();
    }

    // GET: /api/Ticket/{id}/Events
    [HttpGet("{id:int}/Events")]
    [ProducesResponseType<List<TicketEventResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEvents(int id, CancellationToken cancellationToken = default)
    {
        var events = await _repository.GetEventsAsync(id, cancellationToken);
        if (events is null)
        {
            _logger.LogInformation("Events requested for missing ticket {TicketId}.", id);
            return NotFound();
        }

        return Ok(events.Select(ToEventResponse).ToList());
    }

    // POST: /api/Ticket/{id}/Comments
    [HttpPost("{id:int}/Comments")]
    [ProducesResponseType<TicketEventResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddComment(
        int id,
        [FromBody] CreateCommentRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            _logger.LogWarning("Rejected add comment request for ticket {TicketId} with null body.", id);
            return BadRequest();
        }

        var actor = string.IsNullOrWhiteSpace(request.Actor) ? "Agent" : request.Actor.Trim();
        var created = await _repository.AddCommentAsync(id, request.Message.Trim(), actor, cancellationToken);
        if (created is null)
        {
            _logger.LogInformation("Comment skipped because ticket {TicketId} was not found.", id);
            return NotFound();
        }

        _logger.LogInformation("Added comment event {EventId} to ticket {TicketId}.", created.Id, id);
        return CreatedAtAction(nameof(GetEvents), new { id }, ToEventResponse(created));
    }

    private IActionResult? ValidateFilterParameters(TicketQueryParameters query)
    {
        var errors = new Dictionary<string, string[]>();

        var status = query.GetNormalizedStatus();
        if (status is not null && !TicketConstants.IsValidStatus(status))
        {
            errors["status"] = [$"Status must be one of: {string.Join(", ", TicketConstants.Statuses)}."];
        }

        var priority = query.GetNormalizedPriority();
        if (priority is not null && !TicketConstants.IsValidPriority(priority))
        {
            errors["priority"] = [$"Priority must be one of: {string.Join(", ", TicketConstants.Priorities)}."];
        }

        if (errors.Count == 0)
        {
            return null;
        }

        _logger.LogWarning("Rejected invalid ticket filter parameters: {Keys}.", string.Join(", ", errors.Keys));
        return ValidationProblem(new ValidationProblemDetails(errors)
        {
            Title = "Invalid filter parameter",
            Status = StatusCodes.Status400BadRequest
        });
    }

    private static TicketResponse ToResponse(Ticket ticket) =>
        new(
            ticket.Id,
            ticket.Title,
            ticket.Description,
            ticket.Priority,
            ticket.Status,
            ticket.RaisedBy,
            DateTime.SpecifyKind(ticket.CreatedDate, DateTimeKind.Utc));

    private static TicketEventResponse ToEventResponse(TicketEvent ticketEvent) =>
        new(
            ticketEvent.Id,
            ticketEvent.TicketId,
            ticketEvent.EventType,
            ticketEvent.Message,
            ticketEvent.Actor,
            DateTime.SpecifyKind(ticketEvent.CreatedAtUtc, DateTimeKind.Utc));
}
