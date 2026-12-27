using HelpDesk.Api.Controllers;
using HelpDesk.Api.Models;
using HelpDesk.Api.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace HelpDesk.Tests
{
    public class TicketControllerTests
    {
        private readonly Mock<ITicketRepository> _mockRepo;
        private readonly TicketController _controller;

        public TicketControllerTests()
        {
            _mockRepo = new Mock<ITicketRepository>();
            _controller = new TicketController(_mockRepo.Object);
        }

        // Test 1: GetAllTickets_ReturnsOkResult_WhenTicketsExist
        [Fact]
        public async Task GetAllTickets_ReturnsOkResult_WhenTicketsExist()
        {
            var mockTickets = new List<Ticket>
            {
                new Ticket { Id = 1, Title = "Software Issue", Priority = "High", Status = "Open" }
            };
            _mockRepo.Setup(repo => repo.GetAllTicketsAsync()).ReturnsAsync(mockTickets);

            var result = await _controller.GetAllTickets();

            var okResult = Assert.IsType<OkObjectResult>(result);
            var tickets = Assert.IsType<List<Ticket>>(okResult.Value);
            var ticket = Assert.Single(tickets);
            Assert.Equal(1, ticket.Id);
            Assert.Equal("Software Issue", ticket.Title);
            Assert.Equal("High", ticket.Priority);
            Assert.Equal("Open", ticket.Status);
            _mockRepo.Verify(repo => repo.GetAllTicketsAsync(), Times.Once);
        }

        // Test 2: GetTicketById_ReturnsOkResult_WhenTicketExists
        [Fact]
        public async Task GetTicketById_ReturnsOkResult_WhenTicketExists()
        {
            var mockTicket = new Ticket { Id = 1, Title = "Hardware Issue" };
            _mockRepo.Setup(repo => repo.GetTicketByIdAsync(1)).ReturnsAsync(mockTicket);

            var result = await _controller.GetTicketById(1);

            var okResult = Assert.IsType<OkObjectResult>(result);
            var ticket = Assert.IsType<Ticket>(okResult.Value);
            Assert.Equal(1, ticket.Id);
            Assert.Equal("Hardware Issue", ticket.Title);
            _mockRepo.Verify(repo => repo.GetTicketByIdAsync(1), Times.Once);
        }

        // Test 3: GetTicketById_ReturnsNotFound_WhenTicketDoesNotExist
        [Fact]
        public async Task GetTicketById_ReturnsNotFound_WhenTicketDoesNotExist()
        {
            _mockRepo.Setup(repo => repo.GetTicketByIdAsync(99)).ReturnsAsync((Ticket?)null);

            var result = await _controller.GetTicketById(99);

            Assert.IsType<NotFoundResult>(result);
            _mockRepo.Verify(repo => repo.GetTicketByIdAsync(99), Times.Once);
        }

        // Test 4: CreateTicket_ReturnsOkResult_WhenTicketIsCreatedSuccessfully
        [Fact]
        public async Task CreateTicket_ReturnsOkResult_WhenTicketIsCreatedSuccessfully()
        {
            var newTicket = new Ticket { Title = "Network Crash", Priority = "Medium" };
            _mockRepo.Setup(repo => repo.CreateTicketAsync(newTicket)).ReturnsAsync(1);

            var result = await _controller.CreateTicket(newTicket);

            Assert.IsType<OkResult>(result);
            _mockRepo.Verify(repo => repo.CreateTicketAsync(newTicket), Times.Once);
        }

        // Test 5: CreateTicket_ReturnsBadRequest_WhenTicketIsNull
        [Fact]
        public async Task CreateTicket_ReturnsBadRequest_WhenTicketIsNull()
        {
            var result = await _controller.CreateTicket(null!);

            Assert.IsType<BadRequestResult>(result);
            _mockRepo.Verify(repo => repo.CreateTicketAsync(It.IsAny<Ticket>()), Times.Never);
        }

        // Test 6: GetTicketsByStatus_ReturnsOkResult_WhenMatchingTicketsExist
        [Fact]
        public async Task GetTicketsByStatus_ReturnsOkResult_WhenMatchingTicketsExist()
        {
            var mockTickets = new List<Ticket>
            {
                new Ticket { Id = 1, Title = "Printer Offline", Status = "Open" }
            };
            _mockRepo.Setup(repo => repo.GetTicketsByStatusAsync("Open")).ReturnsAsync(mockTickets);

            var result = await _controller.GetTicketsByStatus("Open");

            var okResult = Assert.IsType<OkObjectResult>(result);
            var tickets = Assert.IsType<List<Ticket>>(okResult.Value);
            var ticket = Assert.Single(tickets);
            Assert.Equal(1, ticket.Id);
            Assert.Equal("Open", ticket.Status);
            _mockRepo.Verify(repo => repo.GetTicketsByStatusAsync("Open"), Times.Once);
        }
    }
}
