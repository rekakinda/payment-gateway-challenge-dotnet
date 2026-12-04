using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Tests.Fakes;
using PaymentGateway.Api.Validation;

namespace PaymentGateway.Api.Tests.Validation;

public sealed class PaymentRequestValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    private readonly PaymentRequestValidator _validator = new(new FixedTimeProvider(Now));

    private static PostPaymentRequest Request(
        string? cardNumber = "2222405343248877",
        int? expiryMonth = 4,
        int? expiryYear = 2030,
        string? currency = "GBP",
        int? amount = 100,
        string? cvv = "123") => new()
    {
        CardNumber = cardNumber,
        ExpiryMonth = expiryMonth,
        ExpiryYear = expiryYear,
        Currency = currency,
        Amount = amount,
        Cvv = cvv
    };

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        // Arrange
        PostPaymentRequest request = Request();

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void EmptyRequest_ReportsEveryField()
    {
        // Arrange
        PostPaymentRequest request = new();

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Equivalent(
            new[] { "cardNumber", "expiryMonth", "expiryYear", "currency", "amount", "cvv" },
            errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1234567890123")]
    [InlineData("12345678901234567890")]
    [InlineData("1234 5678 9012 3456")]
    [InlineData("123456789012345a")]
    [InlineData("١٢٣٤٥٦٧٨٩٠١٢٣٤")]
    public void InvalidCardNumber_IsRejected(string? cardNumber)
    {
        // Arrange
        PostPaymentRequest request = Request(cardNumber: cardNumber);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Equal(["cardNumber"], errors.Keys);
    }

    [Theory]
    [InlineData("12345678901234")]
    [InlineData("1234567890123456789")]
    [InlineData("0000000000000001")]
    public void ValidCardNumber_IsAccepted(string cardNumber)
    {
        // Arrange
        PostPaymentRequest request = Request(cardNumber: cardNumber);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public void InvalidExpiryMonth_IsRejected(int? expiryMonth)
    {
        // Arrange
        PostPaymentRequest request = Request(expiryMonth: expiryMonth);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Equal(["expiryMonth"], errors.Keys);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    public void ValidExpiryMonth_IsAccepted(int expiryMonth)
    {
        // Arrange
        PostPaymentRequest request = Request(expiryMonth: expiryMonth);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void MissingExpiryYear_IsRejected()
    {
        // Arrange
        PostPaymentRequest request = Request(expiryYear: null);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Equal(["expiryYear"], errors.Keys);
    }

    [Theory]
    [InlineData(11, 2026)]
    [InlineData(12, 2025)]
    [InlineData(4, 26)]
    public void ExpiryInThePast_IsRejected(int expiryMonth, int expiryYear)
    {
        // Arrange
        PostPaymentRequest request = Request(expiryMonth: expiryMonth, expiryYear: expiryYear);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Equal(["expiryYear"], errors.Keys);
    }

    [Theory]
    [InlineData(12, 2026)]
    [InlineData(1, 2027)]
    public void ExpiryThisMonthOrLater_IsAccepted(int expiryMonth, int expiryYear)
    {
        // Arrange
        PostPaymentRequest request = Request(expiryMonth: expiryMonth, expiryYear: expiryYear);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void CardExpiringThisMonth_IsAcceptedOnLastSecondOfMonth()
    {
        // Arrange
        PaymentRequestValidator validator = new(new FixedTimeProvider(new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero)));
        PostPaymentRequest request = Request(expiryMonth: 12, expiryYear: 2026);

        // Act
        IReadOnlyDictionary<string, string> errors = validator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void CardExpiringLastMonth_IsRejectedOnFirstSecondOfNextMonth()
    {
        // Arrange
        PaymentRequestValidator validator = new(new FixedTimeProvider(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        PostPaymentRequest request = Request(expiryMonth: 12, expiryYear: 2026);

        // Act
        IReadOnlyDictionary<string, string> errors = validator.Validate(request);

        // Assert
        Assert.Equal(["expiryYear"], errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("gbp")]
    [InlineData("JPY")]
    [InlineData("GBPX")]
    [InlineData("GB")]
    public void InvalidCurrency_IsRejected(string? currency)
    {
        // Arrange
        PostPaymentRequest request = Request(currency: currency);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Equal(["currency"], errors.Keys);
    }

    [Theory]
    [InlineData("GBP")]
    [InlineData("USD")]
    [InlineData("EUR")]
    public void SupportedCurrency_IsAccepted(string currency)
    {
        // Arrange
        PostPaymentRequest request = Request(currency: currency);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidAmount_IsRejected(int? amount)
    {
        // Arrange
        PostPaymentRequest request = Request(amount: amount);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Equal(["amount"], errors.Keys);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void PositiveAmount_IsAccepted(int amount)
    {
        // Arrange
        PostPaymentRequest request = Request(amount: amount);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12")]
    [InlineData("12345")]
    [InlineData("12a")]
    [InlineData(" 123")]
    public void InvalidCvv_IsRejected(string? cvv)
    {
        // Arrange
        PostPaymentRequest request = Request(cvv: cvv);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Equal(["cvv"], errors.Keys);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("1234")]
    [InlineData("012")]
    public void ValidCvv_IsAccepted(string cvv)
    {
        // Arrange
        PostPaymentRequest request = Request(cvv: cvv);

        // Act
        IReadOnlyDictionary<string, string> errors = _validator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }
}
