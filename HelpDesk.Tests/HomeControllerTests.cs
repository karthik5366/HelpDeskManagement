using HelpDesk.Contracts;
using HelpDesk.Mvc.Controllers;
using HelpDesk.Mvc.Models;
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
            .ReturnsAsync(new TicketSummaryResponse(12, 5, 4, 3, LowPriority: 2, MediumPriority: 6, HighPriority: 4));

        var result = await _controller.Dashboard();

        Assert.IsType<ViewResult>(result);
        Assert.Equal(12, _controller.ViewBag.TotalTickets);
        Assert.Equal(5, _controller.ViewBag.OpenTickets);
        Assert.Equal(4, _controller.ViewBag.InProgressTickets);
        Assert.Equal(3, _controller.ViewBag.ClosedTickets);
        Assert.Equal(2, _controller.ViewBag.LowPriorityTickets);
        Assert.Equal(6, _controller.ViewBag.MediumPriorityTickets);
        Assert.Equal(4, _controller.ViewBag.HighPriorityTickets);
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
        var paged = new PagedResponse<TicketResponse>(allTickets, 1, 10, 1);
        _mockService.Setup(s => s.SearchTicketsAsync(It.IsAny<TicketQueryParameters>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(paged);

        var result = await _controller.Index(null, "InvalidStatus", null, null, null);

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<TicketListViewModel>(view.Model);
        Assert.Equal(allTickets, model.Results.Items);
        Assert.Equal("All", _controller.ViewBag.CurrentFilter);
        Assert.Null(model.Query.Status);
        Assert.NotNull(_controller.TempData["ErrorMessage"]);
        _mockService.Verify(s => s.GetTicketsByStatusAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Export_ReturnsCsvFileWithAttachmentName()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes("Id,Title\r\n1,Test\r\n");
        _mockService.Setup(s => s.ExportTicketsCsvAsync(It.IsAny<TicketQueryParameters>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(bytes);

        var result = await _controller.Export("Test", "Open", "High", "priority");

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("text/csv; charset=utf-8", file.ContentType);
        Assert.Equal("tickets-export.csv", file.FileDownloadName);
        Assert.Equal(bytes, file.FileContents);
    }

    [Fact]
    public async Task AddComment_RedirectsToDetails_WhenValid()
    {
        _mockService.Setup(s => s.AddCommentAsync(4, It.IsAny<CreateCommentRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TicketEventResponse(10, 4, TicketEventTypes.Comment, "Checking logs", "Karthik", DateTime.UtcNow));

        var result = await _controller.AddComment(4, new CreateCommentRequest { Actor = "Karthik", Message = "Checking logs" });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(HomeController.Details), redirect.ActionName);
        Assert.Equal(4, redirect.RouteValues?["id"]);
        Assert.NotNull(_controller.TempData["SuccessMessage"]);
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
