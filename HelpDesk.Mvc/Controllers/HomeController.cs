using HelpDesk.Api.Models;
using HelpDesk.Mvc.Services;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace HelpDesk.Mvc.Controllers
{
    public class HomeController : Controller
    {
        private readonly TicketService _ticketService;

        public HomeController(TicketService ticketService)
        {
            _ticketService = ticketService;
        }

        // 1. Dashboard
        public async Task<IActionResult> Dashboard()
        {
            var tickets = await _ticketService.GetAllTicketsAsync();
            ViewBag.TotalTickets = tickets.Count;
            ViewBag.OpenTickets = tickets.Count(t => t.Status == "Open");
            ViewBag.ClosedTickets = tickets.Count(t => t.Status == "Closed");
            return View();
        }

        // 2. View All Tickets & Filter Tickets by Status
        public async Task<IActionResult> Index(string statusFilter)
        {
            ViewBag.CurrentFilter = statusFilter;
            if (string.IsNullOrEmpty(statusFilter) || statusFilter == "All")
            {
                var tickets = await _ticketService.GetAllTicketsAsync();
                return View(tickets);
            }
            else
            {
                var filteredTickets = await _ticketService.GetTicketsByStatusAsync(statusFilter);
                return View(filteredTickets);
            }
        }

        // 3. View Ticket Details
        public async Task<IActionResult> Details(int id)
        {
            var ticket = await _ticketService.GetTicketByIdAsync(id);
            if (ticket == null) return NotFound();
            return View(ticket);
        }

        // 4. Raise New Ticket (GET)
        public IActionResult Create()
        {
            var ticket = new Ticket
            {
                Status = "Open",
                CreatedDate = DateTime.Now
            };
            return View(ticket);
        }

        // 4. Raise New Ticket (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Ticket ticket)
        {
            ticket.Status = "Open"; // Hardcoded rule as per assignment prompt
            ticket.CreatedDate = DateTime.Now;
            await _ticketService.CreateTicketAsync(ticket);
            return RedirectToAction(nameof(Index));
        }

        // 5. Edit Ticket (GET)
        public async Task<IActionResult> Edit(int id)
        {
            var ticket = await _ticketService.GetTicketByIdAsync(id);
            if (ticket == null) return NotFound();
            return View(ticket);
        }

        // 5. Edit Ticket (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Ticket ticket)
        {
            await _ticketService.UpdateTicketAsync(ticket.Id, ticket);
            return RedirectToAction(nameof(Index));
        }

        // 6. Delete Ticket
        public async Task<IActionResult> Delete(int id)
        {
            await _ticketService.DeleteTicketAsync(id);
            return RedirectToAction(nameof(Index));
        }
    }
}