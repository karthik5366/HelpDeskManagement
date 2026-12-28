using System.ComponentModel.DataAnnotations;
using HelpDesk.Contracts;

namespace HelpDesk.Tests;

public class TicketContractsTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(model);
        Validator.TryValidateObject(model, context, results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void CreateTicketRequest_ValidPayload_HasNoValidationErrors()
    {
        var request = new CreateTicketRequest
        {
            Title = "VPN Error 809",
            Description = "Cannot connect from remote network.",
            Priority = TicketConstants.PriorityHigh,
            RaisedBy = "Karthik Polisetti"
        };

        Assert.Empty(Validate(request));
    }

    [Theory]
    [InlineData("", "Desc", "High", "Karthik")]
    [InlineData("   ", "Desc", "High", "Karthik")]
    [InlineData("Title", "   ", "High", "Karthik")]
    [InlineData("Title", "Desc", "Urgent", "Karthik")]
    [InlineData("Title", "Desc", "Low", "  ")]
    public void CreateTicketRequest_InvalidFields_FailValidation(
        string title,
        string description,
        string priority,
        string raisedBy)
    {
        var request = new CreateTicketRequest
        {
            Title = title,
            Description = description,
            Priority = priority,
            RaisedBy = raisedBy
        };

        Assert.NotEmpty(Validate(request));
    }

    [Fact]
    public void CreateTicketRequest_ExceedingMaxLengths_FailValidation()
    {
        var request = new CreateTicketRequest
        {
            Title = new string('A', TicketConstants.TitleMaxLength + 1),
            Description = new string('B', TicketConstants.DescriptionMaxLength + 1),
            Priority = TicketConstants.PriorityMedium,
            RaisedBy = new string('C', TicketConstants.RaisedByMaxLength + 1)
        };

        var errors = Validate(request);
        Assert.Equal(3, errors.Count);
    }

    [Fact]
    public void UpdateTicketRequest_ValidPayload_HasNoValidationErrors()
    {
        var request = new UpdateTicketRequest
        {
            Id = 1,
            Title = "Updated Title",
            Description = "Updated Description",
            Priority = TicketConstants.PriorityMedium,
            Status = TicketConstants.StatusInProgress,
            RaisedBy = "Karthik Polisetti",
            CreatedDate = DateTime.UtcNow
        };

        Assert.Empty(Validate(request));
    }

    [Theory]
    [InlineData(0, "High", "Open")]
    [InlineData(-1, "High", "Open")]
    [InlineData(1, "Critical", "Open")]
    [InlineData(1, "High", "Pending")]
    public void UpdateTicketRequest_InvalidIdPriorityOrStatus_FailValidation(
        int id,
        string priority,
        string status)
    {
        var request = new UpdateTicketRequest
        {
            Id = id,
            Title = "Valid Title",
            Description = "Valid Description",
            Priority = priority,
            Status = status,
            RaisedBy = "Karthik Polisetti"
        };

        Assert.NotEmpty(Validate(request));
    }

    [Fact]
    public void TicketConstants_ValidationHelpers_EnforceExactValues()
    {
        Assert.True(TicketConstants.IsValidPriority("Low"));
        Assert.True(TicketConstants.IsValidPriority("Medium"));
        Assert.True(TicketConstants.IsValidPriority("High"));
        Assert.False(TicketConstants.IsValidPriority("high"));
        Assert.False(TicketConstants.IsValidPriority(null));

        Assert.True(TicketConstants.IsValidStatus("Open"));
        Assert.True(TicketConstants.IsValidStatus("In Progress"));
        Assert.True(TicketConstants.IsValidStatus("Closed"));
        Assert.False(TicketConstants.IsValidStatus("open"));
        Assert.False(TicketConstants.IsValidStatus("Deleted"));
    }
}
