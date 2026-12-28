using System.ComponentModel.DataAnnotations;
using HelpDesk.Contracts;

namespace HelpDesk.Api.Models;

public class TicketEvent
{
    public int Id { get; set; }

    public int TicketId { get; set; }

    public Ticket? Ticket { get; set; }

    [Required]
    [MaxLength(TicketEventTypes.EventTypeMaxLength)]
    public string EventType { get; set; } = string.Empty;

    [Required]
    [MaxLength(TicketEventTypes.MessageMaxLength)]
    public string Message { get; set; } = string.Empty;

    [Required]
    [MaxLength(TicketEventTypes.ActorMaxLength)]
    public string Actor { get; set; } = "System";

    public DateTime CreatedAtUtc { get; set; }
}
