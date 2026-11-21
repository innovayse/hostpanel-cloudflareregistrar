using System.Globalization;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// The one place that turns the prices of a domain check, which Cloudflare writes as decimal texts such as
/// <c>8.57</c>, into the exact amounts of the contract. Nothing is rounded.
/// </summary>
internal static class CloudflarePricing
{
    /// <summary>The length of an ISO 4217 currency code.</summary>
    private const int CurrencyLength = 3;

    /// <summary>Reads the prices of a name.</summary>
    /// <param name="currency">The ISO 4217 code of the currency.</param>
    /// <param name="registration">The price of a registration, as a decimal text.</param>
    /// <param name="renewal">The price of a renewal, as a decimal text, or null when Cloudflare gives none.</param>
    /// <returns>
    /// The price, or null when the currency is not three letters, or a cost is not a plain non negative decimal
    /// number.
    /// </returns>
    public static RegistrarPremiumPrice? TryRead(string? currency, string? registration, string? renewal)
    {
        if (currency is not { Length: CurrencyLength } || !currency.All(char.IsAsciiLetter))
        {
            return null;
        }

        if (Amount(registration) is not { } register)
        {
            return null;
        }

        if (renewal is null)
        {
            return new RegistrarPremiumPrice(currency.ToUpperInvariant(), register, null);
        }

        return Amount(renewal) is { } renew
            ? new RegistrarPremiumPrice(currency.ToUpperInvariant(), register, renew)
            : null;
    }

    /// <summary>Reads one amount.</summary>
    /// <param name="text">The amount as a decimal text, or null.</param>
    /// <returns>The amount, or null when the text is not a plain non negative decimal number.</returns>
    private static decimal? Amount(string? text)
    {
        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            ? amount
            : null;
    }
}
