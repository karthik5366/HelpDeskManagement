using System.ComponentModel.DataAnnotations;

namespace HelpDesk.Contracts;

public sealed class CreateCommentRequest : IValidatableObject
{
    [Required(ErrorMessage = "Comment message is required.")]
    [StringLength(TicketEventTypes.MessageMaxLength, ErrorMessage = "Comment must not exceed 2000 characters.")]
    public string Message { get; set; } = string.Empty;

    [StringLength(TicketEventTypes.ActorMaxLength, ErrorMessage = "Author name must not exceed 100 characters.")]
    public string? Actor { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Message))
        {
            yield return new ValidationResult(
                "Comment message cannot be empty or whitespace.",
                [nameof(Message)]);
        }
    }
}
