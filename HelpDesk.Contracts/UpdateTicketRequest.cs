using System.ComponentModel.DataAnnotations;

namespace HelpDesk.Contracts;

public sealed class UpdateTicketRequest : IValidatableObject
{
    [Range(1, int.MaxValue, ErrorMessage = "Ticket Id must be a positive integer.")]
    public int Id { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [StringLength(TicketConstants.TitleMaxLength, ErrorMessage = "Title must not exceed {1} characters.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(TicketConstants.DescriptionMaxLength, ErrorMessage = "Description must not exceed {1} characters.")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Priority is required.")]
    [StringLength(TicketConstants.PriorityMaxLength, ErrorMessage = "Priority must not exceed {1} characters.")]
    [AllowedValues(
        TicketConstants.PriorityLow,
        TicketConstants.PriorityMedium,
        TicketConstants.PriorityHigh,
        ErrorMessage = "Priority must be Low, Medium, or High.")]
    public string Priority { get; set; } = string.Empty;

    [Required(ErrorMessage = "Status is required.")]
    [StringLength(TicketConstants.StatusMaxLength, ErrorMessage = "Status must not exceed {1} characters.")]
    [AllowedValues(
        TicketConstants.StatusOpen,
        TicketConstants.StatusInProgress,
        TicketConstants.StatusClosed,
        ErrorMessage = "Status must be Open, In Progress, or Closed.")]
    public string Status { get; set; } = string.Empty;

    [Required(ErrorMessage = "Raised By is required.")]
    [StringLength(TicketConstants.RaisedByMaxLength, ErrorMessage = "Raised By must not exceed {1} characters.")]
    [Display(Name = "Raised By")]
    public string RaisedBy { get; set; } = string.Empty;

    [Display(Name = "Created Date")]
    public DateTime CreatedDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult("Title cannot be empty or whitespace.", [nameof(Title)]);
        }

        if (string.IsNullOrWhiteSpace(Description))
        {
            yield return new ValidationResult("Description cannot be empty or whitespace.", [nameof(Description)]);
        }

        if (string.IsNullOrWhiteSpace(RaisedBy))
        {
            yield return new ValidationResult("Raised By cannot be empty or whitespace.", [nameof(RaisedBy)]);
        }
    }
}
