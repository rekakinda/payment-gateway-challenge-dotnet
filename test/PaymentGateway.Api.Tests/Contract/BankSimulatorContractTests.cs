using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using PaymentGateway.Api.Controllers;

namespace PaymentGateway.Api.Tests.Contract;

[Trait("Category", "Contract")]
public sealed class BankSimulatorContractTests : IClassFixture<BankSimulatorFixture>, IDisposable
{
    private readonly WebApplicationFactory<PaymentsController> _factory;
    private readonly HttpClient _client;

    public BankSimulatorContractTests(BankSimulatorFixture simulator)
    {
        _factory = new WebApplicationFactory<PaymentsController>()
            .WithWebHostBuilder(builder => builder.UseSetting("Bank:BaseUrl", simulator.BaseUrl.ToString()));
        _client = _factory.CreateClient();
    }

    private static object Payment(string cardNumber) => new
    {
        cardNumber,
        expiryMonth = 4,
        expiryYear = 2030,
        currency = "GBP",
        amount = 1050,
        cvv = "123"
    };

    [Fact]
    public async Task CardEndingInOddDigit_IsAuthorizedByTheBank()
    {
        // Arrange
        object payment = Payment("2222405343248877");

        // Act
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/payments", payment);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Authorized", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task CardEndingInEvenDigit_IsDeclinedByTheBank()
    {
        // Arrange
        object payment = Payment("2222405343248878");

        // Act
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/payments", payment);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Declined", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task CardEndingInZero_Returns502BecauseTheBankIsUnavailable()
    {
        // Arrange
        object payment = Payment("2222405343248870");

        // Act
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/payments", payment);

        // Assert
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
