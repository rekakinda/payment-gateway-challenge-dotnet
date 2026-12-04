using PaymentGateway.Api.Bank;

namespace PaymentGateway.Api.Tests.Services;

public sealed class FakeBankClient(Func<BankAuthorizationRequest, BankAuthorizationResult> respond) : IBankClient
{
    public List<BankAuthorizationRequest> Requests { get; } = [];

    public static FakeBankClient Authorizes() => new(_ => new BankAuthorizationResult(Authorized: true));

    public static FakeBankClient Declines() => new(_ => new BankAuthorizationResult(Authorized: false));

    public static FakeBankClient IsUnavailable() => new(_ => throw new BankUnavailableException("The bank responded with status code 503."));

    public Task<BankAuthorizationResult> AuthorizeAsync(BankAuthorizationRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.FromResult(respond(request));
    }
}
