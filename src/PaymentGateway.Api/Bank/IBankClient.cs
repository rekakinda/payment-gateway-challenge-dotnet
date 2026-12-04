namespace PaymentGateway.Api.Bank;

public interface IBankClient
{
    Task<BankAuthorizationResult> AuthorizeAsync(BankAuthorizationRequest request, CancellationToken cancellationToken);
}

public sealed record BankAuthorizationRequest(
    string CardNumber,
    int ExpiryMonth,
    int ExpiryYear,
    string Currency,
    int Amount,
    string Cvv);

public sealed record BankAuthorizationResult(bool Authorized);

public sealed class BankUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
