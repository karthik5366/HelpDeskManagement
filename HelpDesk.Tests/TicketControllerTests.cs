using HelpDesk.Api.Controllers;
using HelpDesk.Api.Models;
using HelpDesk.Api.Repositories;
using HelpDesk.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HelpDesk.Tests;

public class TicketControllerTests
{
    private readonly Mock<ITicketRepository> _mockRepo;
    private readonly TicketController _controller;

    public TicketControllerTests()
    {
        _mockRepo = new Mock<ITicketRepository>();
        _controller = new TicketController(_mockRepo.Object, NullLogger<TicketController>.Instance);
    }

    // Test 1: GetAllTickets_ReturnsOkResult_WhenTicketsExist
    [Fact]
    public async Task GetAllTickets_ReturnsOkResult_WhenTicketsExist()
    {
        var mockTickets = new List<Ticket>
        {
            new() { Id = 1, Title = "Software Issue", Priority = "High", Status = "Open" }
        };
        _mockRepo.Setup(repo => repo.GetAllTicketsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTickets);

        var result = await _controller.GetAllTickets();

        var okResult = Assert.IsType<OkObjectResult>(result);
        var tickets = Assert.IsType<List<TicketResponse>>(okResult.Value);
        var ticket = Assert.Single(tickets);
        Assert.Equal(1, ticket.Id);
        Assert.Equal("Software Issue", ticket.Title);
        Assert.Equal("High", ticket.Priority);
        Assert.Equal("Open", ticket.Status);
        _mockRepo.Verify(repo => repo.GetAllTicketsAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAllTickets_ReturnsEmptyList_WhenNoTicketsExist()
    {
        _mockRepo.Setup(repo => repo.GetAllTicketsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await _controller.GetAllTickets();

        var okResult = Assert.IsType<OkObjectResult>(result);
        var tickets = Assert.IsType<List<TicketResponse>>(okResult.Value);
        Assert.Empty(tickets);
    }

    [Fact]
    public async Task GetSummary_ReturnsOkResult_WithCounts()
    {
        var expected = new TicketSummaryResponse(10, 4, 3, 3);
        _mockRepo.Setup(repo => repo.GetSummaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _controller.GetSummary();

        var okResult = Assert.IsType<OkObjectResult>(result);
        var summary = Assert.IsType<TicketSummaryResponse>(okResult.Value);
        Assert.Equal(expected, summary);
    }

    // Test 2: GetTicketById_ReturnsOkResult_WhenTicketExists
    [Fact]
    public async Task GetTicketById_ReturnsOkResult_WhenTicketExists()
    {
        var mockTicket = new Ticket { Id = 1, Title = "Hardware Issue" };
        _mockRepo.Setup(repo => repo.GetTicketByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTicket);

        var result = await _controller.GetTicketById(1);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var ticket = Assert.IsType<TicketResponse>(okResult.Value);
        Assert.Equal(1, ticket.Id);
        Assert.Equal("Hardware Issue", ticket.Title);
        _mockRepo.Verify(repo => repo.GetTicketByIdAsync(1, It.IsAny<CancellationToken>()), Times.Once);
    }

    // Test 3: GetTicketById_ReturnsNotFound_WhenTicketDoesNotExist
    [Fact]
    public async Task GetTicketById_ReturnsNotFound_WhenTicketDoesNotExist()
    {
        _mockRepo.Setup(repo => repo.GetTicketByIdAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Ticket?)null);

        var result = await _controller.GetTicketById(99);

        Assert.IsType<NotFoundResult>(result);
        _mockRepo.Verify(repo => repo.GetTicketByIdAsync(99, It.IsAny<CancellationToken>()), Times.Once);
    }

    // Test 4: CreateTicket_ReturnsCreatedAtAction_WhenTicketIsCreatedSuccessfully
    [Fact]
    public async Task CreateTicket_ReturnsCreatedAtAction_WhenTicketIsCreatedSuccessfully()
    {
        var request = new CreateTicketRequest
        {
            Title = "Network Crash",
            Description = "Core switch rebooted.",
            Priority = "Medium",
            RaisedBy = "Karthik"
        };
        _mockRepo.Setup(repo => repo.CreateTicketAsync(It.IsAny<Ticket>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(42);

        var result = await _controller.CreateTicket(request);

        var created = Assert.IsType<CreatedAtActionResult>(result);
        Assert.Equal(nameof(TicketController.GetTicketById), created.ActionName);
        var response = Assert.IsType<TicketResponse>(created.Value);
        Assert.Equal(42, response.Id);
        Assert.Equal("Network Crash", response.Title);
        Assert.Equal(TicketConstants.StatusOpen, response.Status);
        _mockRepo.Verify(repo => repo.CreateTicketAsync(It.IsAny<Ticket>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // Test 5: CreateTicket_ReturnsBadRequest_WhenRequestIsNull
    [Fact]
    public async Task CreateTicket_ReturnsBadRequest_WhenRequestIsNull()
    {
        var result = await _controller.CreateTicket(null);

        Assert.IsType<BadRequestResult>(result);
        _mockRepo.Verify(repo => repo.CreateTicketAsync(It.IsAny<Ticket>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Test 6: GetTicketsByStatus_ReturnsOkResult_WhenMatchingTicketsExist
    [Fact]
    public async Task GetTicketsByStatus_ReturnsOkResult_WhenMatchingTicketsExist()
    {
        var mockTickets = new List<Ticket>
        {
            new() { Id = 1, Title = "Printer Offline", Status = "Open" }
        };
        _mockRepo.Setup(repo => repo.GetTicketsByStatusAsync("Open", It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTickets);

        var result = await _controller.GetTicketsByStatus("Open");

        var okResult = Assert.IsType<OkObjectResult>(result);
        var tickets = Assert.IsType<List<TicketResponse>>(okResult.Value);
        var ticket = Assert.Single(tickets);
        Assert.Equal(1, ticket.Id);
        Assert.Equal("Open", ticket.Status);
        _mockRepo.Verify(repo => repo.GetTicketsByStatusAsync("Open", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetTicketsByStatus_ReturnsBadRequest_WhenStatusIsInvalid()
    {
        var result = await _controller.GetTicketsByStatus("Archived");

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        _mockRepo.Verify(repo => repo.GetTicketsByStatusAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateTicket_ReturnsNoContent_WhenUpdateSucceeds()
    {
        var request = new UpdateTicketRequest
        {
            Id = 5,
            Title = "Updated",
            Description = "Updated description",
            Priority = "High",
            Status = "In Progress",
            RaisedBy = "Karthik"
        };
        _mockRepo.Setup(repo => repo.UpdateTicketAsync(It.IsAny<Ticket>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _controller.UpdateTicket(5, request);

        Assert.IsType<NoContentResult>(result);
        _mockRepo.Verify(repo => repo.UpdateTicketAsync(It.IsAny<Ticket>(), It.IsAny<CancellationToken>()), Times.Once);
        _mockRepo.Verify(repo => repo.GetTicketByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateTicket_ReturnsBadRequest_WhenIdMismatchOrNull()
    {
        var request = new UpdateTicketRequest { Id = 2, Title = "A", Description = "B", Priority = "Low", Status = "Open", RaisedBy = "C" };

        Assert.IsType<BadRequestResult>(await _controller.UpdateTicket(1, request));
        Assert.IsType<BadRequestResult>(await _controller.UpdateTicket(1, null));
        _mockRepo.Verify(repo => repo.UpdateTicketAsync(It.IsAny<Ticket>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateTicket_ReturnsNotFound_WhenTicketDoesNotExist()
    {
        var request = new UpdateTicketRequest
        {
            Id = 99,
            Title = "Missing",
            Description = "Missing description",
            Priority = "Low",
            Status = "Open",
            RaisedBy = "Karthik"
        };
        _mockRepo.Setup(repo => repo.UpdateTicketAsync(It.IsAny<Ticket>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _controller.UpdateTicket(99, request);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task DeleteTicket_ReturnsNoContent_WhenDeleteSucceeds()
    {
        _mockRepo.Setup(repo => repo.DeleteTicketAsync(7, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _controller.DeleteTicket(7);

        Assert.IsType<NoContentResult>(result);
        _mockRepo.Verify(repo => repo.DeleteTicketAsync(7, It.IsAny<CancellationToken>()), Times.Once);
        _mockRepo.Verify(repo => repo.GetTicketByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteTicket_ReturnsNotFound_WhenTicketDoesNotExist()
    {
        _mockRepo.Setup(repo => repo.DeleteTicketAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _controller.DeleteTicket(999);

        Assert.IsType<NotFoundResult>(result);
    }
}
