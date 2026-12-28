using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HelpDesk.Contracts;

namespace HelpDesk.Mvc.Services;

public sealed class TicketService : ITicketService
{
    private readonly HttpClient _httpClient;

    public TicketService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<TicketResponse>> GetAllTicketsAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync("api/Ticket/All", cancellationToken);
        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<TicketResponse>>(cancellationToken) ?? [];
    }

    public async Task<TicketSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync("api/Ticket/Summary", cancellationToken);
        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TicketSummaryResponse>(cancellationToken)
            ?? new TicketSummaryResponse(0, 0, 0, 0);
    }

    public async Task<PagedResponse<TicketResponse>> SearchTicketsAsync(
        TicketQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var queryString = query.ToQueryString(includePaging: true);
        using var response = await _httpClient.GetAsync($"api/Ticket/Search?{queryString}", cancellationToken);
        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<PagedResponse<TicketResponse>>(cancellationToken)
            ?? new PagedResponse<TicketResponse>([], query.GetNormalizedPage(), query.GetNormalizedPageSize(), 0);
    }

    public async Task<byte[]> ExportTicketsCsvAsync(
        TicketQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var queryString = query.ToQueryString(includePaging: false);
        using var response = await _httpClient.GetAsync($"api/Ticket/Export?{queryString}", cancellationToken);
        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    public async Task<TicketResponse?> GetTicketByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync($"api/Ticket/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TicketResponse>(cancellationToken);
    }

    public async Task<List<TicketResponse>> GetTicketsByStatusAsync(string status, CancellationToken cancellationToken = default)
    {
        var encodedStatus = Uri.EscapeDataString(status);
        using var response = await _httpClient.GetAsync($"api/Ticket/Status/{encodedStatus}", cancellationToken);
        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<TicketResponse>>(cancellationToken) ?? [];
    }

    public async Task<TicketResponse> CreateTicketAsync(CreateTicketRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/Ticket", request, cancellationToken);
        await EnsureSuccessOrThrowAsync(response, cancellationToken);

        return await response.Content.ReadFromJsonAsync<TicketResponse>(cancellationToken)
            ?? throw new ApiRequestException(response.StatusCode, "The API returned an empty response when creating the ticket.");
    }

    public async Task<bool> UpdateTicketAsync(int id, UpdateTicketRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/Ticket/{id}", request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return true;
    }

    public async Task<bool> DeleteTicketAsync(int id, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.DeleteAsync($"api/Ticket/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return true;
    }

    public async Task<List<TicketEventResponse>> GetEventsAsync(int id, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync($"api/Ticket/{id}/Events", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return [];
        }

        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<TicketEventResponse>>(cancellationToken) ?? [];
    }

    public async Task<TicketEventResponse?> AddCommentAsync(
        int id,
        CreateCommentRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync($"api/Ticket/{id}/Comments", request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessOrThrowAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TicketEventResponse>(cancellationToken);
    }

    private static async Task EnsureSuccessOrThrowAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = await TryExtractProblemMessageAsync(response, cancellationToken)
            ?? $"The help desk API returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).";

        throw new ApiRequestException(response.StatusCode, message);
    }

    private static async Task<string?> TryExtractProblemMessageAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.Content is null)
        {
            return null;
        }

        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;

            if (root.TryGetProperty("errors", out var errorsElement) && errorsElement.ValueKind == JsonValueKind.Object)
            {
                var messages = new List<string>();
                foreach (var property in errorsElement.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in property.Value.EnumerateArray())
                        {
                            var text = item.GetString();
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                messages.Add(text);
                            }
                        }
                    }
                }

                if (messages.Count > 0)
                {
                    return string.Join(" ", messages);
                }
            }

            if (root.TryGetProperty("detail", out var detailElement) && detailElement.ValueKind == JsonValueKind.String)
            {
                var detail = detailElement.GetString();
                if (!string.IsNullOrWhiteSpace(detail))
                {
                    return detail;
                }
            }

            if (root.TryGetProperty("title", out var titleElement) && titleElement.ValueKind == JsonValueKind.String)
            {
                var title = titleElement.GetString();
                if (!string.IsNullOrWhiteSpace(title))
                {
                    return title;
                }
            }
        }
        catch (JsonException)
        {
            // Non-JSON error body; fall back to HTTP status message.
        }

        return null;
    }
}
