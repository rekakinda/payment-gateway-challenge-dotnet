using System.Net;
using System.Text;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Tests.Fakes;

namespace PaymentGateway.Api.Tests.Logging;

public sealed class CardDataLoggingTests : IDisposable
{
    private const string CardNumber = "4242424242424241";

    private const string AuthorizedResponse = """{ "authorized": true, "authorization_code": "0bb07405-6d44-4b50-a14f-7ae0beff13ad" }""";
    private const string DeclinedResponse = """{ "authorized": false, "authorization_code": "" }""";

    private WebApplicationFactory<PaymentsController>? _factory;

    private HttpClient CreateClient(HttpStatusCode bankStatusCode, string bankResponseBody)
    {
        _factory = new WebApplicationFactory<PaymentsController>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Logging:LogLevel:Default", "Trace");
            builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Trace");
            builder.ConfigureLogging(logging => logging.ClearProviders().AddFakeLogging());
            builder.ConfigureTestServices(services => services
                .AddHttpClient<IBankClient, BankClient>()
                .ConfigurePrimaryHttpMessageHandler(() => new StubHttpMessageHandler((_, _) =>
                    Task.FromResult(new HttpResponseMessage(bankStatusCode)
                    {
                        Content = new StringContent(bankResponseBody, Encoding.UTF8, "application/json")
                    }))));
        });
        return _factory.CreateClient();
    }

    private static StringContent PaymentBody(string json) => new(json, Encoding.UTF8, "application/json");

    private IReadOnlyList<string> CapturedLogs()
    {
        return _factory!.Services.GetFakeLogCollector().GetSnapshot()
            .Select(record => string.Join(
                " ",
                record.Message,
                record.Exception?.ToString(),
                string.Join(" ", record.StructuredState?.Select(pair => $"{pair.Key}={pair.Value}") ?? [])))
            .ToList();
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, AuthorizedResponse)]
    [InlineData(HttpStatusCode.OK, DeclinedResponse)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "{}")]
    public async Task ProcessedPayment_NeverLogsCardNumberOrCvv(HttpStatusCode bankStatusCode, string bankResponseBody)
    {
        // Arrange
        using HttpClient client = CreateClient(bankStatusCode, bankResponseBody);
        StringContent payment = PaymentBody($$"""{ "cardNumber": "{{CardNumber}}", "expiryMonth": 4, "expiryYear": 2030, "currency": "GBP", "amount": 1050, "cvv": "123" }""");

        // Act
        await client.PostAsync("/api/payments", payment);

        // Assert
        IReadOnlyList<string> logs = CapturedLogs();
        Assert.NotEmpty(logs);
        Assert.DoesNotContain(logs, log => log.Contains(CardNumber));
        Assert.DoesNotContain(logs, log => log.Contains("cvv", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData($$"""{ "cardNumber": "{{CardNumber}}", "expiryMonth": 13, "expiryYear": 2030, "currency": "JPY", "amount": 0, "cvv": "12" }""")]
    [InlineData($$"""{ "cardNumber": "{{CardNumber}}", "expiryMonth": 4, "expiryYear": 2030, "currency": "GBP", "amount": 10.50, "cvv": "123" }""")]
    public async Task RejectedPayment_NeverLogsCardNumberOrCvv(string requestBody)
    {
        // Arrange
        using HttpClient client = CreateClient(HttpStatusCode.OK, AuthorizedResponse);

        // Act
        await client.PostAsync("/api/payments", PaymentBody(requestBody));

        // Assert
        IReadOnlyList<string> logs = CapturedLogs();
        Assert.NotEmpty(logs);
        Assert.DoesNotContain(logs, log => log.Contains(CardNumber));
        Assert.DoesNotContain(logs, log => log.Contains("cvv", StringComparison.OrdinalIgnoreCase));
    }

    public void Dispose()
    {
        _factory?.Dispose();
    }
}
