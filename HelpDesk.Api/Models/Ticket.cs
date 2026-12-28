using System.ComponentModel.DataAnnotations;
using HelpDesk.Contracts;

namespace HelpDesk.Api.Models;

public class Ticket
{
    public int Id { get; set; }

    [Required]
    [MaxLength(TicketConstants.TitleMaxLength)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(TicketConstants.DescriptionMaxLength)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [MaxLength(TicketConstants.PriorityMaxLength)]
    public string Priority { get; set; } = string.Empty;

    [Required]
    [MaxLength(TicketConstants.StatusMaxLength)]
    public string Status { get; set; } = TicketConstants.StatusOpen;

    [Required]
    [MaxLength(TicketConstants.RaisedByMaxLength)]
    public string RaisedBy { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; }

    public ICollection<TicketEvent> Events { get; set; } = new List<TicketEvent>();
}
