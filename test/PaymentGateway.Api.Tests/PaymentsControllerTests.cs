using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests;

public sealed class PaymentsControllerTests : IDisposable
{
    private readonly PaymentsRepository _repository = new();
    private readonly WebApplicationFactory<PaymentsController> _factory = new();
    private readonly HttpClient _client;

    public PaymentsControllerTests()
    {
        _client = _factory
            .WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton(_repository)))
            .CreateClient();
    }

    [Fact]
    public async Task RetrievesAPaymentSuccessfully()
    {
        // Arrange
        Payment payment = new(Guid.NewGuid(), PaymentStatus.Authorized, "0123", 4, 2030, "GBP", 1050);
        _repository.Add(payment);

        // Act
        HttpResponseMessage response = await _client.GetAsync($"/api/Payments/{payment.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement body = json.RootElement;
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
        // Act
        HttpResponseMessage response = await _client.GetAsync($"/api/Payments/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
