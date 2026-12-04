using PaymentGateway.Api.Models.Requests;

namespace PaymentGateway.Api.Validation;

public sealed class PaymentRequestValidator(TimeProvider timeProvider)
{
    private static readonly string[] SupportedCurrencies = ["GBP", "USD", "EUR"];

    public IReadOnlyDictionary<string, string> Validate(PostPaymentRequest request)
    {
        Dictionary<string, string> errors = new();

        if (ValidateDigits(request.CardNumber, 14, 19, "Card number") is string cardNumberError)
        {
            errors["cardNumber"] = cardNumberError;
        }

        bool expiryMonthIsValid = request.ExpiryMonth is >= 1 and <= 12;
        if (request.ExpiryMonth is null)
        {
            errors["expiryMonth"] = "Expiry month is required.";
        }
        else if (!expiryMonthIsValid)
        {
            errors["expiryMonth"] = "Expiry month must be between 1 and 12.";
        }

        if (request.ExpiryYear is null)
        {
            errors["expiryYear"] = "Expiry year is required.";
        }
        else if (expiryMonthIsValid && HasExpired(request.ExpiryMonth!.Value, request.ExpiryYear.Value))
        {
            errors["expiryYear"] = "The card has expired: expiry month and year must not be in the past.";
        }

        if (string.IsNullOrEmpty(request.Currency))
        {
            errors["currency"] = "Currency is required.";
        }
        else if (!SupportedCurrencies.Contains(request.Currency))
        {
            errors["currency"] = $"Currency must be one of: {string.Join(", ", SupportedCurrencies)}.";
        }

        if (request.Amount is null)
        {
            errors["amount"] = "Amount is required.";
        }
        else if (request.Amount <= 0)
        {
            errors["amount"] = "Amount must be greater than zero.";
        }

        if (ValidateDigits(request.Cvv, 3, 4, "CVV") is string cvvError)
        {
            errors["cvv"] = cvvError;
        }

        return errors;
    }

    private bool HasExpired(int expiryMonth, int expiryYear)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        return expiryYear < now.Year || (expiryYear == now.Year && expiryMonth < now.Month);
    }

    private static string? ValidateDigits(string? value, int minLength, int maxLength, string fieldName)
    {
        if (string.IsNullOrEmpty(value))
        {
            return $"{fieldName} is required.";
        }

        if (!value.All(char.IsAsciiDigit))
        {
            return $"{fieldName} must contain only digits.";
        }

        if (value.Length < minLength || value.Length > maxLength)
        {
            return $"{fieldName} must be between {minLength} and {maxLength} digits long.";
        }

        return null;
    }
}
