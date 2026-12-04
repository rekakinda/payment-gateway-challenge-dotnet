using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PaymentGateway.Api.Bank;

public sealed class BankClient(HttpClient httpClient) : IBankClient
{
    public async Task<BankAuthorizationResult> AuthorizeAsync(BankAuthorizationRequest request, CancellationToken cancellationToken)
    {
        BankPaymentRequest body = new(
            request.CardNumber,
            $"{request.ExpiryMonth:D2}/{request.ExpiryYear}",
            request.Currency,
            request.Amount,
            request.Cvv);

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync("payments", body, cancellationToken);

            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw new BankUnavailableException($"The bank responded with status code {(int)response.StatusCode}.");
            }

            BankPaymentResponse? bankResponse = await response.Content.ReadFromJsonAsync<BankPaymentResponse>(cancellationToken);

            if (bankResponse?.Authorized is not bool authorized)
            {
                throw new BankUnavailableException("The bank's response did not say whether the payment was authorized.");
            }

            return new BankAuthorizationResult(authorized);
        }
        catch (HttpRequestException exception)
        {
            throw new BankUnavailableException("The bank could not be reached.", exception);
        }
        catch (JsonException exception)
        {
            throw new BankUnavailableException("The bank's response was not valid JSON.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BankUnavailableException("The bank did not respond in time.", exception);
        }
    }

    private sealed record BankPaymentRequest(
        [property: JsonPropertyName("card_number")] string CardNumber,
        [property: JsonPropertyName("expiry_date")] string ExpiryDate,
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("amount")] int Amount,
        [property: JsonPropertyName("cvv")] string Cvv);

    private sealed record BankPaymentResponse(
        [property: JsonPropertyName("authorized")] bool? Authorized);
}
