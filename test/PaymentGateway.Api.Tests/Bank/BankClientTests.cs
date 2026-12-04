using System.Net;
using System.Text;
using System.Text.Json;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Tests.Fakes;

namespace PaymentGateway.Api.Tests.Bank;

public sealed class BankClientTests
{
    private const string AuthorizedCard = "2222405343248877";
    private const string DeclinedCard = "2222405343248878";
    private const string BankUnavailableCard = "2222405343248870";

    private static BankAuthorizationRequest Request(string cardNumber = AuthorizedCard) =>
        new(cardNumber, 4, 2030, "GBP", 100, "123");

    private static StubHttpMessageHandler Respond(HttpStatusCode statusCode, string body) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        }));

    private static BankClient CreateClient(StubHttpMessageHandler handler, TimeSpan? timeout = null) =>
        new(new HttpClient(handler)
        {
            BaseAddress = new Uri("http://bank.test/"),
            Timeout = timeout ?? TimeSpan.FromSeconds(10)
        });

    [Fact]
    public async Task SendsThePaymentToTheBankInItsFormat()
    {
        // Arrange
        StubHttpMessageHandler handler = Respond(HttpStatusCode.OK, """{ "authorized": true, "authorization_code": "abc" }""");
        BankClient client = CreateClient(handler);

        // Act
        await client.AuthorizeAsync(Request(), CancellationToken.None);

        // Assert
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal(new Uri("http://bank.test/payments"), handler.LastRequest.RequestUri);
        using JsonDocument json = JsonDocument.Parse(handler.LastRequestBody!);
        JsonElement body = json.RootElement;
        Assert.Equal(5, body.EnumerateObject().Count());
        Assert.Equal(AuthorizedCard, body.GetProperty("card_number").GetString());
        Assert.Equal("04/2030", body.GetProperty("expiry_date").GetString());
        Assert.Equal("GBP", body.GetProperty("currency").GetString());
        Assert.Equal(100, body.GetProperty("amount").GetInt32());
        Assert.Equal("123", body.GetProperty("cvv").GetString());
    }

    [Fact]
    public async Task AuthorizedResponse_ReturnsAuthorized()
    {
        // Arrange
        BankAuthorizationRequest request = Request(AuthorizedCard);
        BankClient client = CreateClient(Respond(HttpStatusCode.OK, """{ "authorized": true, "authorization_code": "0bb07405-6d44-4b50-a14f-7ae0beff13ad" }"""));

        // Act
        BankAuthorizationResult result = await client.AuthorizeAsync(request, CancellationToken.None);

        // Assert
        Assert.True(result.Authorized);
    }

    [Fact]
    public async Task DeclinedResponse_ReturnsNotAuthorized()
    {
        // Arrange
        BankAuthorizationRequest request = Request(DeclinedCard);
        BankClient client = CreateClient(Respond(HttpStatusCode.OK, """{ "authorized": false, "authorization_code": "" }"""));

        // Act
        BankAuthorizationResult result = await client.AuthorizeAsync(request, CancellationToken.None);

        // Assert
        Assert.False(result.Authorized);
    }

    [Fact]
    public async Task ServiceUnavailableResponse_ThrowsBankUnavailable()
    {
        // Arrange
        BankAuthorizationRequest request = Request(BankUnavailableCard);
        BankClient client = CreateClient(Respond(HttpStatusCode.ServiceUnavailable, "{}"));

        // Act
        Task act() => client.AuthorizeAsync(request, CancellationToken.None);

        // Assert
        await Assert.ThrowsAsync<BankUnavailableException>(act);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task OtherNonSuccessResponse_ThrowsBankUnavailable(HttpStatusCode statusCode)
    {
        // Arrange
        BankClient client = CreateClient(Respond(statusCode, "{}"));

        // Act
        Task act() => client.AuthorizeAsync(Request(), CancellationToken.None);

        // Assert
        await Assert.ThrowsAsync<BankUnavailableException>(act);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{ "authorized": null }""")]
    public async Task UnexpectedResponseBody_ThrowsBankUnavailable(string body)
    {
        // Arrange
        BankClient client = CreateClient(Respond(HttpStatusCode.OK, body));

        // Act
        Task act() => client.AuthorizeAsync(Request(), CancellationToken.None);

        // Assert
        await Assert.ThrowsAsync<BankUnavailableException>(act);
    }

    [Fact]
    public async Task NetworkFailure_ThrowsBankUnavailable()
    {
        // Arrange
        StubHttpMessageHandler handler = new((_, _) => throw new HttpRequestException("Connection refused"));
        BankClient client = CreateClient(handler);

        // Act
        Task act() => client.AuthorizeAsync(Request(), CancellationToken.None);

        // Assert
        await Assert.ThrowsAsync<BankUnavailableException>(act);
    }

    [Fact]
    public async Task Timeout_ThrowsBankUnavailable()
    {
        // Arrange
        StubHttpMessageHandler handler = new(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        BankClient client = CreateClient(handler, timeout: TimeSpan.FromMilliseconds(50));

        // Act
        Task act() => client.AuthorizeAsync(Request(), CancellationToken.None);

        // Assert
        await Assert.ThrowsAsync<BankUnavailableException>(act);
    }

    [Fact]
    public async Task CallerCancellation_IsNotReportedAsBankUnavailable()
    {
        // Arrange
        StubHttpMessageHandler handler = new(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        BankClient client = CreateClient(handler);
        using CancellationTokenSource cancellation = new(TimeSpan.FromMilliseconds(50));

        // Act
        Task act() => client.AuthorizeAsync(Request(), cancellation.Token);

        // Assert
        Exception exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(act);
        Assert.IsNotType<BankUnavailableException>(exception);
    }
}
