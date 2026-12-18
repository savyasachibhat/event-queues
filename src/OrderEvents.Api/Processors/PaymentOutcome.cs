namespace OrderEvents.Api.Processors;

public enum PaymentOutcome
{
    Succeeded,
    TransientFailure,
    PermanentFailure,
}
