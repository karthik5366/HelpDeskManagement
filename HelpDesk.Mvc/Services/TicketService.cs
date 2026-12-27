using HelpDesk.Api.Models;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace HelpDesk.Mvc.Services
{
    public class TicketService
    {
        private readonly HttpClient _httpClient;

        public TicketService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<Ticket>> GetAllTicketsAsync()
        {
            return await _httpClient.GetFromJsonAsync<List<Ticket>>("api/Ticket/All") ?? new List<Ticket>();
        }

        public async Task<Ticket?> GetTicketByIdAsync(int id)
        {
            using var response = await _httpClient.GetAsync($"api/Ticket/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<Ticket>();
        }

        public async Task CreateTicketAsync(Ticket ticket)
        {
            using var response = await _httpClient.PostAsJsonAsync("api/Ticket", ticket);
            response.EnsureSuccessStatusCode();
        }

        public async Task UpdateTicketAsync(int id, Ticket ticket)
        {
            using var response = await _httpClient.PutAsJsonAsync($"api/Ticket/{id}", ticket);
            response.EnsureSuccessStatusCode();
        }

        public async Task DeleteTicketAsync(int id)
        {
            using var response = await _httpClient.DeleteAsync($"api/Ticket/{id}");
            response.EnsureSuccessStatusCode();
        }

        public async Task<List<Ticket>> GetTicketsByStatusAsync(string status)
        {
            return await _httpClient.GetFromJsonAsync<List<Ticket>>($"api/Ticket/Status/{status}") ?? new List<Ticket>();
        }
    }
}
