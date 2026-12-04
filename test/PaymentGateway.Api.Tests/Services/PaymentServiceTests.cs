using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Services;
using PaymentGateway.Api.Tests.Fakes;
using PaymentGateway.Api.Validation;

namespace PaymentGateway.Api.Tests.Services;

public sealed class PaymentServiceTests
{
    private const string AuthorizedCard = "2222405343248877";
    private const string DeclinedCard = "2222405343248878";
    private const string BankUnavailableCard = "2222405343248870";

    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    private readonly PaymentsRepository _repository = new();

    private PaymentService CreateService(FakeBankClient bank) =>
        new(new PaymentRequestValidator(new FixedTimeProvider(Now)), bank, _repository);

    private static PostPaymentRequest Request(string cardNumber = AuthorizedCard, string cvv = "123") => new()
    {
        CardNumber = cardNumber,
        ExpiryMonth = 4,
        ExpiryYear = 2030,
        Currency = "GBP",
        Amount = 1050,
        Cvv = cvv
    };

    [Fact]
    public async Task AuthorizedPayment_IsStoredAndReturnedAsAuthorized()
    {
        // Arrange
        PaymentService service = CreateService(FakeBankClient.Authorizes());
        PostPaymentRequest request = Request(AuthorizedCard);

        // Act
        PaymentProcessingResult result = await service.ProcessAsync(request, CancellationToken.None);

        // Assert
        Assert.NotNull(result.Payment);
        Assert.Equal(PaymentStatus.Authorized, result.Payment.Status);
        Assert.Equal(result.Payment, _repository.Get(result.Payment.Id));
    }

    [Fact]
    public async Task DeclinedPayment_IsStoredAndReturnedAsDeclined()
    {
        // Arrange
        PaymentService service = CreateService(FakeBankClient.Declines());
        PostPaymentRequest request = Request(DeclinedCard);

        // Act
        PaymentProcessingResult result = await service.ProcessAsync(request, CancellationToken.None);

        // Assert
        Assert.NotNull(result.Payment);
        Assert.Equal(PaymentStatus.Declined, result.Payment.Status);
        Assert.Equal(result.Payment, _repository.Get(result.Payment.Id));
    }

    [Fact]
    public async Task ProcessedPayment_KeepsOnlyTheLastFourCardDigits()
    {
        // Arrange
        PaymentService service = CreateService(FakeBankClient.Authorizes());
        PostPaymentRequest request = Request(cardNumber: "22224053432401237");

        // Act
        PaymentProcessingResult result = await service.ProcessAsync(request, CancellationToken.None);

        // Assert
        Assert.NotNull(result.Payment);
        Assert.Equal("1237", result.Payment.CardNumberLastFour);
        Assert.Equal(4, result.Payment.ExpiryMonth);
        Assert.Equal(2030, result.Payment.ExpiryYear);
        Assert.Equal("GBP", result.Payment.Currency);
        Assert.Equal(1050, result.Payment.Amount);
    }

    [Fact]
    public async Task ValidPayment_SendsTheFullCardDetailsToTheBank()
    {
        // Arrange
        FakeBankClient bank = FakeBankClient.Authorizes();
        PaymentService service = CreateService(bank);
        PostPaymentRequest request = Request(AuthorizedCard);

        // Act
        await service.ProcessAsync(request, CancellationToken.None);

        // Assert
        BankAuthorizationRequest sent = Assert.Single(bank.Requests);
        Assert.Equal(new BankAuthorizationRequest(AuthorizedCard, 4, 2030, "GBP", 1050, "123"), sent);
    }

    [Fact]
    public async Task EachPayment_GetsItsOwnId()
    {
        // Arrange
        PaymentService service = CreateService(FakeBankClient.Authorizes());
        PaymentProcessingResult first = await service.ProcessAsync(Request(), CancellationToken.None);

        // Act
        PaymentProcessingResult second = await service.ProcessAsync(Request(), CancellationToken.None);

        // Assert
        Assert.NotEqual(first.Payment!.Id, second.Payment!.Id);
        Assert.Equal(2, _repository.Count);
    }

    [Fact]
    public async Task InvalidPayment_IsRejectedWithoutCallingTheBankOrStoringIt()
    {
        // Arrange
        FakeBankClient bank = FakeBankClient.Authorizes();
        PaymentService service = CreateService(bank);
        PostPaymentRequest request = Request(cvv: "12");

        // Act
        PaymentProcessingResult result = await service.ProcessAsync(request, CancellationToken.None);

        // Assert
        Assert.Null(result.Payment);
        Assert.Equal(["cvv"], result.Errors.Keys);
        Assert.Empty(bank.Requests);
        Assert.Equal(0, _repository.Count);
    }

    [Fact]
    public async Task BankUnavailable_PropagatesAndStoresNothing()
    {
        // Arrange
        PaymentService service = CreateService(FakeBankClient.IsUnavailable());
        PostPaymentRequest request = Request(BankUnavailableCard);

        // Act
        Task act() => service.ProcessAsync(request, CancellationToken.None);

        // Assert
        await Assert.ThrowsAsync<BankUnavailableException>(act);
        Assert.Equal(0, _repository.Count);
    }
}
