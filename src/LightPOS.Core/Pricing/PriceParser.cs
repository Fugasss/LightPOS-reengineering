using System.Globalization;
using System.Text.RegularExpressions;

namespace LightPOS.Core.Pricing;

/// <summary>Why a price text was rejected.</summary>
public enum PriceError
{
    Empty,
    InvalidFormat,
    TooManyDecimals,
    NotPositive,
    TooLarge,
}

public sealed record PriceParseError(PriceError Reason, string Message);

public readonly record struct PriceParseResult(decimal Value, PriceParseError? Error)
{
    public bool IsSuccess => Error is null;
}

/// <summary>
/// Reads a price typed by a user. Accepts a dot or a comma as the decimal separator and at most two
/// decimals; rejects thousands separators, signs other than a leading minus, zero and negative
/// prices. Never throws for bad input.
/// </summary>
/// <remarks>
/// The legacy product form validated with the comma replaced but saved the raw text, which the
/// invariant culture read as a thousands separator: "1,50" became 150 (F3). Validation and saving
/// now use this one parser.
/// </remarks>
public static partial class PriceParser
{
    private const int MaxIntegerDigits = 9;

    public static PriceParseResult Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Fail(PriceError.Empty, "Enter a price.");

        var match = PricePattern().Match(text.Trim());
        if (!match.Success)
            return Fail(PriceError.InvalidFormat, "Use digits with at most one decimal separator, for example 1.50 or 1,50.");

        var integerPart = match.Groups["integer"].Value;
        var fraction = match.Groups["fraction"].Value;
        if (fraction.Length > 2)
            return Fail(PriceError.TooManyDecimals, "A price has at most two decimals.");

        var value = decimal.Parse(
            match.Groups["sign"].Value + integerPart + (fraction.Length > 0 ? "." + fraction : string.Empty),
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture);
        if (value <= 0m)
            return Fail(PriceError.NotPositive, "A price must be greater than zero.");
        if (integerPart.TrimStart('0').Length > MaxIntegerDigits)
            return Fail(PriceError.TooLarge, "The price is too large.");

        return new PriceParseResult(value, null);
    }

    /// <summary>Formats a price for an input field so that <see cref="Parse"/> reads it back.</summary>
    public static string Format(decimal price) => price.ToString("0.00", CultureInfo.InvariantCulture);

    private static PriceParseResult Fail(PriceError reason, string message) => new(0m, new PriceParseError(reason, message));

    [GeneratedRegex(@"^(?<sign>-?)(?<integer>[0-9]+)(?:[.,](?<fraction>[0-9]+))?$", RegexOptions.CultureInvariant)]
    private static partial Regex PricePattern();
}
