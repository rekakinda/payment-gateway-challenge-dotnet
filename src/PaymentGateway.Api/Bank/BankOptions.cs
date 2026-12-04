namespace PaymentGateway.Api.Bank;

public sealed class BankOptions
{
    public const string SectionName = "Bank";

    public required Uri BaseUrl { get; init; }
    public required TimeSpan Timeout { get; init; }
}
