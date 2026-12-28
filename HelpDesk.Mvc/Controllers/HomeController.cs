using System.Diagnostics;
using System.Net;
using HelpDesk.Contracts;
using HelpDesk.Mvc.Models;
using HelpDesk.Mvc.Services;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.Mvc.Controllers;

public class HomeController : Controller
{
    private readonly ITicketService _ticketService;
    private readonly ILogger<HomeController> _logger;

    public HomeController(ITicketService ticketService, ILogger<HomeController> logger)
    {
        _ticketService = ticketService;
        _logger = logger;
    }

    // 1. Dashboard
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken = default)
    {
        try
        {
            var summary = await _ticketService.GetSummaryAsync(cancellationToken);
            ViewBag.TotalTickets = summary.Total;
            ViewBag.OpenTickets = summary.Open;
            ViewBag.InProgressTickets = summary.InProgress;
            ViewBag.ClosedTickets = summary.Closed;
            ViewBag.LowPriorityTickets = summary.LowPriority;
            ViewBag.MediumPriorityTickets = summary.MediumPriority;
            ViewBag.HighPriorityTickets = summary.HighPriority;
            return View();
        }
        catch (Exception ex) when (IsApiUnavailable(ex))
        {
            _logger.LogError(ex, "Failed to load dashboard summary from API.");
            ViewBag.TotalTickets = 0;
            ViewBag.OpenTickets = 0;
            ViewBag.InProgressTickets = 0;
            ViewBag.ClosedTickets = 0;
            ViewBag.LowPriorityTickets = 0;
            ViewBag.MediumPriorityTickets = 0;
            ViewBag.HighPriorityTickets = 0;
            TempData["ErrorMessage"] = "The help desk API is currently unavailable. Please try again shortly.";
            return View();
        }
    }

    // 2. View Tickets with SQL-backed Search, Filter, Sort & Pagination
    public async Task<IActionResult> Index(
        string? q,
        string? statusFilter,
        string? status,
        string? priority,
        string? sort,
        int page = TicketQueryParameters.DefaultPage,
        int pageSize = TicketQueryParameters.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var effectiveStatus = !string.IsNullOrWhiteSpace(status) ? status : statusFilter;
        var query = new TicketQueryParameters
        {
            Q = q,
            Status = effectiveStatus,
            Priority = priority,
            Sort = sort,
            Page = page,
            PageSize = pageSize
        };

        var normalizedStatus = query.GetNormalizedStatus();
        if (normalizedStatus is not null && !TicketConstants.IsValidStatus(normalizedStatus))
        {
            _logger.LogWarning("Rejected invalid MVC status filter: {StatusFilter}.", normalizedStatus);
            TempData["ErrorMessage"] = "Invalid status filter. Showing all statuses.";
            query.Status = null;
        }

        var normalizedPriority = query.GetNormalizedPriority();
        if (normalizedPriority is not null && !TicketConstants.IsValidPriority(normalizedPriority))
        {
            _logger.LogWarning("Rejected invalid MVC priority filter: {Priority}.", normalizedPriority);
            TempData["ErrorMessage"] = "Invalid priority filter. Showing all priorities.";
            query.Priority = null;
        }

        query.Sort = query.GetNormalizedSort();
        query.Page = query.GetNormalizedPage();
        query.PageSize = query.GetNormalizedPageSize();

        try
        {
            var results = await _ticketService.SearchTicketsAsync(query, cancellationToken);
            ViewBag.CurrentFilter = query.GetNormalizedStatus() ?? "All";
            return View(new TicketListViewModel
            {
                Results = results,
                Query = query
            });
        }
        catch (Exception ex) when (IsApiUnavailable(ex))
        {
            _logger.LogError(ex, "Failed to load tickets from API.");
            TempData["ErrorMessage"] = "Unable to retrieve tickets from the help desk API right now.";
            ViewBag.CurrentFilter = query.GetNormalizedStatus() ?? "All";
            return View(new TicketListViewModel
            {
                Results = new PagedResponse<TicketResponse>([], query.Page, query.PageSize, 0),
                Query = query
            });
        }
    }

    // 2b. Export filtered tickets as formula-safe CSV
    [HttpGet]
    public async Task<IActionResult> Export(
        string? q,
        string? status,
        string? priority,
        string? sort,
        CancellationToken cancellationToken = default)
    {
        var query = new TicketQueryParameters
        {
            Q = q,
            Status = status,
            Priority = priority,
            Sort = sort
        };

        try
        {
            var csvBytes = await _ticketService.ExportTicketsCsvAsync(query, cancellationToken);
            return File(csvBytes, "text/csv; charset=utf-8", "tickets-export.csv");
        }
        catch (ApiRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            _logger.LogWarning(ex, "Export request rejected due to invalid filters.");
            TempData["ErrorMessage"] = "Invalid export filters. Please check your status or priority selection.";
            return RedirectToAction(nameof(Index), new { q, status, priority, sort });
        }
        catch (Exception ex) when (IsApiUnavailable(ex))
        {
            _logger.LogError(ex, "Failed to export tickets CSV from API.");
            TempData["ErrorMessage"] = "Unable to export tickets right now. Please try again.";
            return RedirectToAction(nameof(Index), new { q, status, priority, sort });
        }
    }

    // 3. View Ticket Details + Activity Timeline
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var ticket = await _ticketService.GetTicketByIdAsync(id, cancellationToken);
            if (ticket is null)
            {
                return NotFound();
            }

            var events = await _ticketService.GetEventsAsync(id, cancellationToken);
            var viewModel = new TicketDetailsViewModel
            {
                Ticket = ticket,
                Events = events,
                NewComment = new CreateCommentRequest()
            };

            return View(viewModel);
        }
        catch (Exception ex) when (IsApiUnavailable(ex))
        {
            _logger.LogError(ex, "Failed to load details for ticket {TicketId}.", id);
            TempData["ErrorMessage"] = "Unable to load ticket details from the help desk API right now.";
            return RedirectToAction(nameof(Index));
        }
    }

    // 3b. Add Comment to Ticket (POST)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(
        int id,
        [Bind(Prefix = "NewComment")] CreateCommentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            try
            {
                var ticket = await _ticketService.GetTicketByIdAsync(id, cancellationToken);
                if (ticket is null)
                {
                    return NotFound();
                }

                var events = await _ticketService.GetEventsAsync(id, cancellationToken);
                return View(nameof(Details), new TicketDetailsViewModel
                {
                    Ticket = ticket,
                    Events = events,
                    NewComment = request
                });
            }
            catch (Exception ex) when (IsApiUnavailable(ex))
            {
                _logger.LogError(ex, "Failed to reload ticket {TicketId} after invalid comment submission.", id);
                TempData["ErrorMessage"] = "Unable to load ticket details right now.";
                return RedirectToAction(nameof(Index));
            }
        }

        try
        {
            var created = await _ticketService.AddCommentAsync(id, request, cancellationToken);
            if (created is null)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] = "Comment added to the ticket timeline.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (ApiRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            _logger.LogWarning(ex, "API rejected comment for ticket {TicketId} with validation error.", id);
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (Exception ex) when (IsApiUnavailable(ex))
        {
            _logger.LogError(ex, "Failed to add comment for ticket {TicketId}.", id);
            TempData["ErrorMessage"] = "Unable to add the comment right now. Please try again.";
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    // 4. Raise New Ticket (GET)
    public IActionResult Create()
    {
        return View(new CreateTicketRequest());
    }

    // 4. Raise New Ticket (POST)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateTicketRequest request, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return View(request);
        }

        try
        {
            var created = await _ticketService.CreateTicketAsync(request, cancellationToken);
            TempData["SuccessMessage"] = $"Ticket #{created.Id} was created successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (ApiRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            _logger.LogWarning(ex, "API rejected create ticket request with validation error.");
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(request);
        }
        catch (Exception ex) when (IsApiUnavailable(ex))
        {
            _logger.LogError(ex, "Failed to create ticket via API.");
            ModelState.AddModelError(string.Empty, "Unable to reach the help desk API. Please try again.");
            return View(request);
        }
    }

    // 5. Edit Ticket (GET)
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var ticket = await _ticketService.GetTicketByIdAsync(id, cancellationToken);
            if (ticket is null)
            {
                return NotFound();
            }

            var model = new UpdateTicketRequest
            {
                Id = ticket.Id,
                Title = ticket.Title,
                Description = ticket.Description,
                Priority = ticket.Priority,
                Status = ticket.Status,
                RaisedBy = ticket.RaisedBy,
                CreatedDate = ticket.CreatedDate
            };

            return View(model);
        }
        catch (Exception ex) when (IsApiUnavailable(ex))
        {
            _logger.LogError(ex, "Failed to load ticket {TicketId} for editing.", id);
            TempData["ErrorMessage"] = "Unable to load ticket for editing right now.";
            return RedirectToAction(nameof(Index));
        }
    }

    // 5. Edit Ticket (POST)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, UpdateTicketRequest request, CancellationToken cancellationToken = default)
    {
        if (id != request.Id)
        {
            _logger.LogWarning("Rejected edit ticket POST due to route id {RouteId} != body id {BodyId}.", id, request.Id);
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(request);
        }

        try
        {
            var updated = await _ticketService.UpdateTicketAsync(id, request, cancellationToken);
            if (!updated)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] = $"Ticket #{id} was updated successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (ApiRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            _logger.LogWarning(ex, "API rejected update for ticket {TicketId} with validation error.", id);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(request);
        }
        catch (Exception ex) when (IsApiUnavailable(ex))
        {
            _logger.LogError(ex, "Failed to update ticket {TicketId} via API.", id);
            ModelState.AddModelError(string.Empty, "Unable to reach the help desk API. Please try again.");
            return View(request);
        }
    }

    // 6. Delete Ticket (POST only to prevent accidental deletes via GET links)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var deleted = await _ticketService.DeleteTicketAsync(id, cancellationToken);
            if (!deleted)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] = $"Ticket #{id} was deleted successfully.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (IsApiUnavailable(ex))
        {
            _logger.LogError(ex, "Failed to delete ticket {TicketId} via API.", id);
            TempData["ErrorMessage"] = "Unable to delete the ticket right now. Please try again.";
            return RedirectToAction(nameof(Index));
        }
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    private static bool IsApiUnavailable(Exception ex) =>
        ex is HttpRequestException or TaskCanceledException or ApiRequestException;
}
