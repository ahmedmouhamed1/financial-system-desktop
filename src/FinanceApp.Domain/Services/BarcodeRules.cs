namespace FinanceApp.Domain.Services;

/// <summary>
/// GS1 check-digit rules and generation of in-store EAN-13 barcodes.
/// GS1 reserves the prefixes 20–29 for restricted (in-store) use, so generated codes never clash with a
/// manufacturer barcode. The app uses prefix "20" followed by a 10-digit sequence and the check digit.
/// </summary>
public static class BarcodeRules
{
    public const string InStorePrefix = "20";

    /// <summary>GS1 mod-10 check digit for the digits given (without the check digit).</summary>
    public static int CheckDigit(string digitsWithoutCheck)
    {
        ArgumentException.ThrowIfNullOrEmpty(digitsWithoutCheck);
        var sum = 0;
        // Weights alternate 3,1,3,1... starting from the rightmost digit.
        for (var i = 0; i < digitsWithoutCheck.Length; i++)
        {
            var c = digitsWithoutCheck[digitsWithoutCheck.Length - 1 - i];
            if (c is < '0' or > '9')
            {
                throw new ArgumentException("Only digits are allowed.", nameof(digitsWithoutCheck));
            }

            sum += (c - '0') * (i % 2 == 0 ? 3 : 1);
        }

        return (10 - (sum % 10)) % 10;
    }

    /// <summary>True for a numeric GS1 code (EAN-8, UPC-A, EAN-13, GTIN-14) whose check digit is correct.</summary>
    public static bool IsValidGs1(string code)
    {
        if (string.IsNullOrEmpty(code) || code.Length is not (8 or 12 or 13 or 14) || !code.All(char.IsAsciiDigit))
        {
            return false;
        }

        return CheckDigit(code[..^1]) == code[^1] - '0';
    }

    /// <summary>Builds the in-store EAN-13 for a sequence number (1 .. 9,999,999,999).</summary>
    public static string InStoreEan13(long sequence)
    {
        if (sequence is < 1 or > 9_999_999_999)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence));
        }

        var body = InStorePrefix + sequence.ToString("D10", System.Globalization.CultureInfo.InvariantCulture);
        return body + CheckDigit(body);
    }

    /// <summary>Recovers the sequence of an in-store EAN-13, or null for any other code.</summary>
    public static long? InStoreSequence(string? code)
    {
        if (code is null || code.Length != 13 || !code.StartsWith(InStorePrefix, StringComparison.Ordinal) || !IsValidGs1(code))
        {
            return null;
        }

        return long.Parse(code.AsSpan(2, 10), System.Globalization.CultureInfo.InvariantCulture);
    }
}
