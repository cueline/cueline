using System.Globalization;

namespace Cueline.Render.Scan;

internal static partial class SecretDetectors
{
    /// <summary>Whether a card number's digits pass the Luhn check and start like a card's.</summary>
    public static bool IsCard(string text)
    {
        var digits = Digits(text);

        if (digits.Length is < 13 or > 19)
            return false;

        // Visa, Mastercard (both ranges), American Express, Discover and the rest of 6, JCB, Diners.
        var issuer = digits[0] switch
        {
            '4' => true,
            '5' => digits[1] is >= '1' and <= '5',
            '2' => int.Parse(digits.AsSpan(0, 4), CultureInfo.InvariantCulture) is >= 2221 and <= 2720,
            '3' => digits[1] is '4' or '7' or '5' or '0' or '6' or '8',
            '6' => true,
            _ => false,
        };

        return issuer && Luhn(digits);
    }

    /// <summary>The Luhn check: every second digit from the right doubled, the sum a multiple of ten.</summary>
    public static bool Luhn(string digits)
    {
        ArgumentNullException.ThrowIfNull(digits);

        var sum = 0;

        for (var i = 0; i < digits.Length; i++)
        {
            var d = digits[digits.Length - 1 - i] - '0';

            if (d is < 0 or > 9)
                return false;

            if (i % 2 == 1)
            {
                d *= 2;

                if (d > 9)
                    d -= 9;
            }

            sum += d;
        }

        return digits.Length > 0 && sum % 10 == 0;
    }

    /// <summary>
    /// Whether an IBAN's check digits are right: the first four characters moved to the end, letters
    /// turned into numbers (A = 10), and the whole taken modulo 97 must leave 1.
    /// </summary>
    public static bool IsIban(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var iban = new string([.. text.Where(c => !char.IsWhiteSpace(c))]).ToUpperInvariant();

        if (iban.Length is < 15 or > 34 || !char.IsAsciiLetter(iban[0]) || !char.IsAsciiLetter(iban[1])
            || !char.IsAsciiDigit(iban[2]) || !char.IsAsciiDigit(iban[3]) || !iban.All(char.IsAsciiLetterOrDigit))
            return false;

        var remainder = 0;

        foreach (var c in iban[4..] + iban[..4])
        {
            var value = char.IsAsciiDigit(c) ? c - '0' : c - 'A' + 10;

            remainder = value > 9 ? ((remainder * 100) + value) % 97 : ((remainder * 10) + value) % 97;
        }

        return remainder == 1;
    }

    /// <summary>
    /// Whether eleven digits are a PESEL: a real date of birth in the first six (the month carries the
    /// century) and the check digit right — weights 1, 3, 7, 9 repeated.
    /// </summary>
    public static bool IsPesel(string text)
    {
        var digits = Digits(text);

        if (digits.Length != 11)
            return false;

        int[] weights = [1, 3, 7, 9, 1, 3, 7, 9, 1, 3];
        var sum = weights.Select((w, i) => w * (digits[i] - '0')).Sum();

        if ((10 - (sum % 10)) % 10 != digits[10] - '0')
            return false;

        var year = int.Parse(digits.AsSpan(0, 2), CultureInfo.InvariantCulture);
        var month = int.Parse(digits.AsSpan(2, 2), CultureInfo.InvariantCulture);
        var day = int.Parse(digits.AsSpan(4, 2), CultureInfo.InvariantCulture);
        var (century, realMonth) = month switch
        {
            > 80 => (1800, month - 80),
            > 60 => (2200, month - 60),
            > 40 => (2100, month - 40),
            > 20 => (2000, month - 20),
            _ => (1900, month),
        };

        return realMonth is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(century + year, realMonth);
    }

    /// <summary>Whether ten digits are a NIP: weights 6, 5, 7, 2, 3, 4, 5, 6, 7, the sum modulo 11 the last digit.</summary>
    public static bool IsNip(string text)
    {
        var digits = Digits(text);

        if (digits.Length != 10 || digits.Distinct().Count() == 1)
            return false;

        int[] weights = [6, 5, 7, 2, 3, 4, 5, 6, 7];
        var check = weights.Select((w, i) => w * (digits[i] - '0')).Sum() % 11;

        return check != 10 && check == digits[9] - '0';
    }
}
