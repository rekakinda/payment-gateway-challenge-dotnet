using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Validation;

namespace PaymentGateway.Api.Services;

public sealed class PaymentService(
    PaymentRequestValidator validator,
    IBankClient bankClient,
    PaymentsRepository repository)
{
    public async Task<PaymentProcessingResult> ProcessAsync(PostPaymentRequest request, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, string> errors = validator.Validate(request);
        if (errors.Count > 0)
        {
            return PaymentProcessingResult.Rejected(errors);
        }

        string cardNumber = request.CardNumber!;
        int expiryMonth = request.ExpiryMonth!.Value;
        int expiryYear = request.ExpiryYear!.Value;
        string currency = request.Currency!;
        int amount = request.Amount!.Value;

        BankAuthorizationResult authorization = await bankClient.AuthorizeAsync(
            new BankAuthorizationRequest(cardNumber, expiryMonth, expiryYear, currency, amount, request.Cvv!),
            cancellationToken);

        Payment payment = new(
            Guid.NewGuid(),
            authorization.Authorized ? PaymentStatus.Authorized : PaymentStatus.Declined,
            cardNumber[^4..],
            expiryMonth,
            expiryYear,
            currency,
            amount);

        repository.Add(payment);

        return PaymentProcessingResult.Processed(payment);
    }
}

public sealed record PaymentProcessingResult(Payment? Payment, IReadOnlyDictionary<string, string> Errors)
{
    public static PaymentProcessingResult Processed(Payment payment) => new(payment, new Dictionary<string, string>());

    public static PaymentProcessingResult Rejected(IReadOnlyDictionary<string, string> errors) => new(null, errors);
}
