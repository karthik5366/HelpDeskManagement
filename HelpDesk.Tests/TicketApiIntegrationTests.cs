extern alias ApiApp;

using System.Net;
using System.Net.Http.Json;
using HelpDesk.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace HelpDesk.Tests;

public sealed class TicketApiFactory : WebApplicationFactory<ApiApp::Program>, IDisposable
{
    private readonly string _dbPath;
    private readonly string? _apiKey;

    public TicketApiFactory(string? apiKey = null)
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"helpdesk-test-{Guid.NewGuid():N}.db");
        _apiKey = apiKey;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Sqlite",
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
                ["ApiAuth:ApiKey"] = _apiKey ?? string.Empty,
                ["RateLimiting:PermitLimit"] = "500",
                ["RateLimiting:WindowSeconds"] = "60"
            };
            config.AddInMemoryCollection(settings);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(_dbPath))
        {
            try
            {
                File.Delete(_dbPath);
            }
            catch (IOException)
            {
                // Best-effort cleanup of temp SQLite file.
            }
        }
    }
}

public class TicketApiIntegrationTests
{
    [Fact]
    public async Task FullCrudLifecycle_SummaryAndHealth_WorkEndToEnd()
    {
        using var factory = new TicketApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        // Health endpoint
        using var healthResponse = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);
        Assert.Equal("nosniff", healthResponse.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", healthResponse.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("strict-origin-when-cross-origin", healthResponse.Headers.GetValues("Referrer-Policy"));
        Assert.True(healthResponse.Headers.Contains("Permissions-Policy"));

        // Create (201 Created)
        var createRequest = new CreateTicketRequest
        {
            Title = "Cannot print invoices",
            Description = "Thermal printer fails to respond.",
            Priority = TicketConstants.PriorityHigh,
            RaisedBy = "Karthik Polisetti"
        };
        using var createResponse = await client.PostAsJsonAsync("/api/Ticket", createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.NotNull(createResponse.Headers.Location);

        var created = await createResponse.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(created);
        Assert.Equal(TicketConstants.StatusOpen, created.Status);
        var originalCreatedDate = created.CreatedDate;

        // Summary after create
        var summary1 = await client.GetFromJsonAsync<TicketSummaryResponse>("/api/Ticket/Summary");
        Assert.Equal(new TicketSummaryResponse(1, 1, 0, 0), summary1);

        // Update (204 NoContent) and verify CreatedDate remains immutable
        var updateRequest = new UpdateTicketRequest
        {
            Id = created.Id,
            Title = "Printer spooler reset",
            Description = "Restarting spooler service.",
            Priority = TicketConstants.PriorityMedium,
            Status = TicketConstants.StatusInProgress,
            RaisedBy = "Karthik Polisetti",
            CreatedDate = new DateTime(1999, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };
        using var updateResponse = await client.PutAsJsonAsync($"/api/Ticket/{created.Id}", updateRequest);
        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

        var fetched = await client.GetFromJsonAsync<TicketResponse>($"/api/Ticket/{created.Id}");
        Assert.NotNull(fetched);
        Assert.Equal("Printer spooler reset", fetched.Title);
        Assert.Equal(TicketConstants.StatusInProgress, fetched.Status);
        Assert.Equal(originalCreatedDate, fetched.CreatedDate);

        // Summary after update
        var summary2 = await client.GetFromJsonAsync<TicketSummaryResponse>("/api/Ticket/Summary");
        Assert.Equal(new TicketSummaryResponse(1, 0, 1, 0), summary2);

        // Delete (204 NoContent) -> subsequent GET is 404
        using var deleteResponse = await client.DeleteAsync($"/api/Ticket/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        using var afterDelete = await client.GetAsync($"/api/Ticket/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task InvalidCreateAndStatusFilter_Return400ProblemDetails()
    {
        using var factory = new TicketApiFactory();
        using var client = factory.CreateClient();

        using var badCreate = await client.PostAsJsonAsync("/api/Ticket", new CreateTicketRequest
        {
            Title = "   ",
            Description = "",
            Priority = "Urgent",
            RaisedBy = ""
        });
        Assert.Equal(HttpStatusCode.BadRequest, badCreate.StatusCode);
        Assert.Equal("application/problem+json", badCreate.Content.Headers.ContentType?.MediaType);

        using var badStatus = await client.GetAsync("/api/Ticket/Status/NotAStatus");
        Assert.Equal(HttpStatusCode.BadRequest, badStatus.StatusCode);
        Assert.Equal("application/problem+json", badStatus.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ApiKeyMiddleware_EnforcesKeyWhenConfigured_AndExemptsHealth()
    {
        using var factory = new TicketApiFactory(apiKey: "unit-test-api-key-123");
        using var client = factory.CreateClient();

        // /health stays accessible without API key
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        // Missing key -> 401
        using var missing = await client.GetAsync("/api/Ticket/All");
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);

        // Wrong key -> 401
        using var wrongRequest = new HttpRequestMessage(HttpMethod.Get, "/api/Ticket/All");
        wrongRequest.Headers.Add(TicketConstants.ApiKeyHeaderName, "wrong-key");
        using var wrong = await client.SendAsync(wrongRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        // Valid key -> 200
        using var validRequest = new HttpRequestMessage(HttpMethod.Get, "/api/Ticket/All");
        validRequest.Headers.Add(TicketConstants.ApiKeyHeaderName, "unit-test-api-key-123");
        using var valid = await client.SendAsync(validRequest);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
    }
}
