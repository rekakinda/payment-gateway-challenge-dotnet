using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Services;
using PaymentGateway.Api.Tests.Services;

namespace PaymentGateway.Api.Tests;

public sealed class PaymentsControllerTests : IDisposable
{
    private const string AuthorizedCard = "2222405343248877";
    private const string DeclinedCard = "2222405343248878";
    private const string BankUnavailableCard = "2222405343248870";

    private readonly PaymentsRepository _repository = new();
    private readonly WebApplicationFactory<PaymentsController> _factory = new();

    private HttpClient CreateClient(FakeBankClient bank) =>
        _factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(_repository);
                services.AddSingleton<IBankClient>(bank);
            }))
            .CreateClient();

    private static object ValidPayment(string cardNumber) => new
    {
        cardNumber,
        expiryMonth = 4,
        expiryYear = 2030,
        currency = "GBP",
        amount = 1050,
        cvv = "123"
    };

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    [Fact]
    public async Task RetrievesAPaymentSuccessfully()
    {
        // Arrange
        using HttpClient client = CreateClient(FakeBankClient.Authorizes());
        Payment payment = new(Guid.NewGuid(), PaymentStatus.Authorized, "0123", 4, 2030, "GBP", 1050);
        _repository.Add(payment);

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/Payments/{payment.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await ReadJsonAsync(response);
        Assert.Equal(payment.Id, body.GetProperty("id").GetGuid());
        Assert.Equal("Authorized", body.GetProperty("status").GetString());
        Assert.Equal("0123", body.GetProperty("cardNumberLastFour").GetString());
        Assert.Equal(4, body.GetProperty("expiryMonth").GetInt32());
        Assert.Equal(2030, body.GetProperty("expiryYear").GetInt32());
        Assert.Equal("GBP", body.GetProperty("currency").GetString());
        Assert.Equal(1050, body.GetProperty("amount").GetInt32());
    }

    [Fact]
    public async Task Returns404IfPaymentNotFound()
    {
        // Arrange
        using HttpClient client = CreateClient(FakeBankClient.Authorizes());

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/Payments/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PostAuthorizedPayment_Returns200WithThePayment()
    {
        // Arrange
        using HttpClient client = CreateClient(FakeBankClient.Authorizes());

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/payments", ValidPayment(AuthorizedCard));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string rawBody = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(AuthorizedCard, rawBody);
        JsonElement body = await ReadJsonAsync(response);
        Assert.Equal("Authorized", body.GetProperty("status").GetString());
        Assert.Equal("8877", body.GetProperty("cardNumberLastFour").GetString());
        Assert.Equal(4, body.GetProperty("expiryMonth").GetInt32());
        Assert.Equal(2030, body.GetProperty("expiryYear").GetInt32());
        Assert.Equal("GBP", body.GetProperty("currency").GetString());
        Assert.Equal(1050, body.GetProperty("amount").GetInt32());
        Assert.NotNull(_repository.Get(body.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task PostDeclinedPayment_Returns200DeclinedAndStoresIt()
    {
        // Arrange
        using HttpClient client = CreateClient(FakeBankClient.Declines());

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/payments", ValidPayment(DeclinedCard));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await ReadJsonAsync(response);
        Assert.Equal("Declined", body.GetProperty("status").GetString());
        Assert.NotNull(_repository.Get(body.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task PostedPayment_CanBeRetrieved()
    {
        // Arrange
        using HttpClient client = CreateClient(FakeBankClient.Authorizes());
        HttpResponseMessage posted = await client.PostAsJsonAsync("/api/payments", ValidPayment(AuthorizedCard));
        JsonElement postedBody = await ReadJsonAsync(posted);
        Guid id = postedBody.GetProperty("id").GetGuid();

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/payments/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await ReadJsonAsync(response);
        Assert.Equal(postedBody.ToString(), body.ToString());
    }

    [Fact]
    public async Task PostInvalidPayment_Returns400RejectedWithoutCallingTheBank()
    {
        // Arrange
        FakeBankClient bank = FakeBankClient.Authorizes();
        using HttpClient client = CreateClient(bank);
        object payment = new
        {
            cardNumber = "1234 5678",
            expiryMonth = 13,
            expiryYear = 2030,
            currency = "JPY",
            amount = 0,
            cvv = "12"
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/payments", payment);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        JsonElement body = await ReadJsonAsync(response);
        Assert.Equal("Rejected", body.GetProperty("paymentStatus").GetString());
        Assert.Equal("Payment rejected", body.GetProperty("title").GetString());
        Assert.Equivalent(
            new[] { "cardNumber", "expiryMonth", "currency", "amount", "cvv" },
            body.GetProperty("errors").EnumerateObject().Select(error => error.Name));
        Assert.Empty(bank.Requests);
        Assert.Equal(0, _repository.Count);
    }

    [Theory]
    [InlineData("""{ "cardNumber": "2222405343248877", "expiryMonth": 4, "expiryYear": 2030, "currency": "GBP", "amount": 10.50, "cvv": "123" }""")]
    [InlineData("""{ "cardNumber": "2222405343248877", "expiryMonth": 4, "expiryYear": 2030, "currency": "GBP", "amount": "abc", "cvv": "123" }""")]
    [InlineData("not json")]
    [InlineData("")]
    public async Task PostUnreadableBody_Returns400RejectedWithoutInternals(string requestBody)
    {
        // Arrange
        FakeBankClient bank = FakeBankClient.Authorizes();
        using HttpClient client = CreateClient(bank);
        StringContent content = new(requestBody, Encoding.UTF8, "application/json");

        // Act
        HttpResponseMessage response = await client.PostAsync("/api/payments", content);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string rawBody = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("System.", rawBody);
        JsonElement body = await ReadJsonAsync(response);
        Assert.Equal("Rejected", body.GetProperty("paymentStatus").GetString());
        Assert.Empty(bank.Requests);
    }

    [Fact]
    public async Task PostWhenBankUnavailable_Returns502AndStoresNothing()
    {
        // Arrange
        using HttpClient client = CreateClient(FakeBankClient.IsUnavailable());

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/payments", ValidPayment(BankUnavailableCard));

        // Assert
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        JsonElement body = await ReadJsonAsync(response);
        Assert.Equal("Acquiring bank unavailable", body.GetProperty("title").GetString());
        Assert.False(body.TryGetProperty("id", out _));
        Assert.Equal(0, _repository.Count);
    }

    [Fact]
    public void BankHttpClient_IsConfiguredFromAppSettings()
    {
        // Arrange
        IHttpClientFactory httpClientFactory = _factory.Services.GetRequiredService<IHttpClientFactory>();

        // Act
        HttpClient bankHttpClient = httpClientFactory.CreateClient(nameof(IBankClient));

        // Assert
        Assert.Equal(new Uri("http://localhost:8080/"), bankHttpClient.BaseAddress);
        Assert.Equal(TimeSpan.FromSeconds(10), bankHttpClient.Timeout);
    }

    public void Dispose()
    {
        _factory.Dispose();
    }
}
