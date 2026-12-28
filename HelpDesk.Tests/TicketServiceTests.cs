using System.Net;
using System.Net.Http.Json;
using System.Text;
using HelpDesk.Contracts;
using HelpDesk.Mvc.Services;

namespace HelpDesk.Tests;

public class TicketServiceTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            _handler(request, cancellationToken);
    }

    private static TicketService CreateService(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler,
        string? apiKey = null)
    {
        var client = new HttpClient(new StubHandler(handler))
        {
            BaseAddress = new Uri("https://localhost:7059/")
        };

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation(TicketConstants.ApiKeyHeaderName, apiKey);
        }

        return new TicketService(client);
    }

    [Theory]
    [InlineData("In Progress", "In%20Progress")]
    [InlineData("Open/../../x?y=1", "Open%2F..%2F..%2Fx%3Fy%3D1")]
    public async Task GetTicketsByStatusAsync_EscapesStatusSegment(string rawStatus, string expectedEncoded)
    {
        Uri? capturedUri = null;
        var service = CreateService((req, _) =>
        {
            capturedUri = req.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new List<TicketResponse>())
            });
        });

        await service.GetTicketsByStatusAsync(rawStatus);

        Assert.NotNull(capturedUri);
        Assert.Equal($"/api/Ticket/Status/{expectedEncoded}", capturedUri.AbsolutePath);
    }

    [Fact]
    public async Task GetTicketByIdAsync_ReturnsNull_On404()
    {
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));

        var result = await service.GetTicketByIdAsync(42);

        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAndDelete_ReturnFalse_On404()
    {
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));

        Assert.False(await service.UpdateTicketAsync(10, new UpdateTicketRequest
        {
            Id = 10,
            Title = "T",
            Description = "D",
            Priority = "Low",
            Status = "Open",
            RaisedBy = "K"
        }));
        Assert.False(await service.DeleteTicketAsync(10));
    }

    [Fact]
    public async Task CreateTicketAsync_ThrowsApiRequestExceptionWithProblemDetails_On400()
    {
        const string problemJson = """{"title":"Validation failed","status":400,"errors":{"Title":["Title is required."]}}""";
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent(problemJson, Encoding.UTF8, "application/problem+json")
        }));

        var ex = await Assert.ThrowsAsync<ApiRequestException>(() => service.CreateTicketAsync(new CreateTicketRequest()));
        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
        Assert.Contains("Title is required.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ForwardsApiKeyHeader_WhenConfigured()
    {
        string? receivedKey = null;
        var service = CreateService((req, _) =>
        {
            if (req.Headers.TryGetValues(TicketConstants.ApiKeyHeaderName, out var values))
            {
                receivedKey = values.FirstOrDefault();
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new List<TicketResponse>())
            });
        }, apiKey: "test-secret-key");

        await service.GetAllTicketsAsync();

        Assert.Equal("test-secret-key", receivedKey);
    }

    [Fact]
    public async Task GetSummaryAsync_PropagatesTimeoutCancellation()
    {
        var service = CreateService((_, _) => throw new TaskCanceledException("Timed out"));

        await Assert.ThrowsAsync<TaskCanceledException>(() => service.GetSummaryAsync());
    }

    [Fact]
    public async Task GetSummaryAsync_ThrowsApiRequestException_On500()
    {
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("""{"title":"Internal Error","detail":"Database offline"}""", Encoding.UTF8, "application/problem+json")
        }));

        var ex = await Assert.ThrowsAsync<ApiRequestException>(() => service.GetSummaryAsync());
        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
        Assert.Equal("Database offline", ex.Message);
    }
}
