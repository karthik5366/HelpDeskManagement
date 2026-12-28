using HelpDesk.Contracts;
using HelpDesk.Mvc.Controllers;
using HelpDesk.Mvc.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HelpDesk.Tests;

public class HomeControllerTests
{
    private readonly Mock<ITicketService> _mockService;
    private readonly HomeController _controller;

    public HomeControllerTests()
    {
        _mockService = new Mock<ITicketService>();
        _controller = new HomeController(_mockService.Object, NullLogger<HomeController>.Instance)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>())
        };
    }

    [Fact]
    public async Task Dashboard_UsesSummaryCounts()
    {
        _mockService.Setup(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TicketSummaryResponse(12, 5, 4, 3));

        var result = await _controller.Dashboard();

        Assert.IsType<ViewResult>(result);
        Assert.Equal(12, _controller.ViewBag.TotalTickets);
        Assert.Equal(5, _controller.ViewBag.OpenTickets);
        Assert.Equal(4, _controller.ViewBag.InProgressTickets);
        Assert.Equal(3, _controller.ViewBag.ClosedTickets);
        _mockService.Verify(s => s.GetAllTicketsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Dashboard_HandlesApiOutageGracefully()
    {
        _mockService.Setup(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Connection refused"));

        var result = await _controller.Dashboard();

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, _controller.ViewBag.TotalTickets);
        Assert.NotNull(_controller.TempData["ErrorMessage"]);
    }

    [Fact]
    public async Task Index_InvalidStatusFilter_FallsBackToAllWithoutCallingStatusEndpoint()
    {
        var allTickets = new List<TicketResponse>
        {
            new(1, "T1", "D1", "High", "Open", "Karthik", DateTime.UtcNow)
        };
        _mockService.Setup(s => s.GetAllTicketsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(allTickets);

        var result = await _controller.Index("InvalidStatus");

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal(allTickets, view.Model);
        Assert.Equal("All", _controller.ViewBag.CurrentFilter);
        Assert.NotNull(_controller.TempData["ErrorMessage"]);
        _mockService.Verify(s => s.GetTicketsByStatusAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Details_ReturnsNotFound_WhenTicketMissing()
    {
        _mockService.Setup(s => s.GetTicketByIdAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync((TicketResponse?)null);

        Assert.IsType<NotFoundResult>(await _controller.Details(99));
    }

    [Fact]
    public async Task CreatePost_ReturnsView_WhenModelStateInvalid()
    {
        _controller.ModelState.AddModelError("Title", "Required");

        var result = await _controller.Create(new CreateTicketRequest());

        Assert.IsType<ViewResult>(result);
        _mockService.Verify(s => s.CreateTicketAsync(It.IsAny<CreateTicketRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreatePost_RedirectsToIndexWithSuccessBanner_WhenCreated()
    {
        var created = new TicketResponse(7, "VPN", "Down", "High", "Open", "Karthik", DateTime.UtcNow);
        _mockService.Setup(s => s.CreateTicketAsync(It.IsAny<CreateTicketRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(created);

        var result = await _controller.Create(new CreateTicketRequest
        {
            Title = "VPN",
            Description = "Down",
            Priority = "High",
            RaisedBy = "Karthik"
        });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(HomeController.Index), redirect.ActionName);
        Assert.Contains("#7", _controller.TempData["SuccessMessage"]?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditPost_ReturnsBadRequest_OnIdMismatch()
    {
        var result = await _controller.Edit(1, new UpdateTicketRequest { Id = 2 });

        Assert.IsType<BadRequestResult>(result);
        _mockService.Verify(s => s.UpdateTicketAsync(It.IsAny<int>(), It.IsAny<UpdateTicketRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EditPost_ReturnsNotFound_WithoutPreCheckGet_WhenApiReturnsFalse()
    {
        _mockService.Setup(s => s.UpdateTicketAsync(5, It.IsAny<UpdateTicketRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _controller.Edit(5, new UpdateTicketRequest
        {
            Id = 5,
            Title = "T",
            Description = "D",
            Priority = "Low",
            Status = "Open",
            RaisedBy = "Karthik"
        });

        Assert.IsType<NotFoundResult>(result);
        _mockService.Verify(s => s.GetTicketByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeletePost_ReturnsNotFound_WithoutPreCheckGet_WhenApiReturnsFalse()
    {
        _mockService.Setup(s => s.DeleteTicketAsync(8, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _controller.Delete(8);

        Assert.IsType<NotFoundResult>(result);
        _mockService.Verify(s => s.GetTicketByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
