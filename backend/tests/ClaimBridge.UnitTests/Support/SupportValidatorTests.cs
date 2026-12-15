using ClaimBridge.Application.Support;
using ClaimBridge.Domain.Enums;

namespace ClaimBridge.UnitTests.Support;

public sealed class SupportValidatorTests
{
    [Fact]
    public void AddMessageValidator_ShouldRejectInternalCustomerSimulatedMessage()
    {
        var validator = new AddTicketMessageRequestValidator();
        var invalid = new AddTicketMessageRequest(TicketSenderType.CustomerSimulated, true, "Customer message");

        var result = validator.Validate(invalid);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void AddMessageValidator_ShouldAcceptEmployeeInternalNoteAndCustomerReply()
    {
        var validator = new AddTicketMessageRequestValidator();

        var internalNote = new AddTicketMessageRequest(TicketSenderType.Employee, true, "Checked claim file");
        var customerReply = new AddTicketMessageRequest(TicketSenderType.CustomerSimulated, false, "Attached updated bill");

        Assert.True(validator.Validate(internalNote).IsValid);
        Assert.True(validator.Validate(customerReply).IsValid);
    }
}
