using System.Security.Cryptography;
using System.Text;
using HelpDesk.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.Api.Middleware;

public sealed class ApiKeyMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ApiKeyMiddleware> _logger;

    public ApiKeyMiddleware(
        RequestDelegate next,
        IConfiguration configuration,
        ILogger<ApiKeyMiddleware> logger)
    {
        _next = next;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var configuredApiKey = _configuration["ApiAuth:ApiKey"];
        if (string.IsNullOrWhiteSpace(configuredApiKey) || IsExemptPath(context.Request.Path))
        {
            await _next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(TicketConstants.ApiKeyHeaderName, out var providedValues) ||
            providedValues.Count != 1)
        {
            _logger.LogWarning(
                "API request rejected due to missing {HeaderName} header for {Method} {Path}.",
                TicketConstants.ApiKeyHeaderName,
                context.Request.Method,
                context.Request.Path);

            await WriteUnauthorizedAsync(context);
            return;
        }

        var providedApiKey = providedValues[0] ?? string.Empty;
        var expectedBytes = Encoding.UTF8.GetBytes(configuredApiKey);
        var providedBytes = Encoding.UTF8.GetBytes(providedApiKey);

        if (!CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
        {
            _logger.LogWarning(
                "API request rejected due to invalid {HeaderName} header for {Method} {Path}.",
                TicketConstants.ApiKeyHeaderName,
                context.Request.Method,
                context.Request.Path);

            await WriteUnauthorizedAsync(context);
            return;
        }

        await _next(context);
    }

    private static bool IsExemptPath(PathString path) =>
        path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);

    private static async Task WriteUnauthorizedAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized",
            Detail = $"A valid '{TicketConstants.ApiKeyHeaderName}' header is required."
        };

        await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", context.RequestAborted);
    }
}
