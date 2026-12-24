using System.Globalization;
using System.Text.RegularExpressions;

namespace TaoExif.Core;

/// <summary>
/// Orders exiftool's printed values the way people read them: "1/250" before "1/60", "9.0 mm" before "10.0 mm",
/// "900 kB" before "2.1 MB", "IMG_2" before "IMG_10". Numbers come before text, and empty values last.
/// </summary>
public sealed partial class TagValueComparer : IComparer<string?>
{
    public static readonly TagValueComparer Instance = new();

    // a number or fraction at the start; "01/02/2024" is a date, not a fraction
    [GeneratedRegex(@"^\s*([+-]?[0-9]+(?:\.[0-9]+)?)(?:/([0-9]+(?:\.[0-9]+)?)(?![0-9./]))?", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingNumber();

    public int Compare(string? x, string? y)
    {
        bool emptyX = string.IsNullOrWhiteSpace(x), emptyY = string.IsNullOrWhiteSpace(y);
        if (emptyX || emptyY)
            return emptyX.CompareTo(emptyY);

        var (isNumberX, numberX, restX) = Split(x!);
        var (isNumberY, numberY, restY) = Split(y!);
        if (isNumberX != isNumberY)
            return isNumberX ? -1 : 1;
        int c = numberX.CompareTo(numberY);
        return c != 0 ? c : CompareNatural(restX, restY);
    }

    private static (bool IsNumber, double Number, string Remainder) Split(string s)
    {
        var m = LeadingNumber().Match(s);
        if (!m.Success)
            return (false, 0, s.Trim());
        double n = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        if (m.Groups[2].Success)
        {
            double d = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            n = d > 0 ? n / d : double.PositiveInfinity;
        }
        string rest = s[m.Length..].Trim();
        double scale = rest switch
        {
            "kB" or "KB" or "KiB" => 1e3,
            "MB" or "MiB" => 1e6,
            "GB" or "GiB" => 1e9,
            _ => 1,
        };
        return (true, n * scale, rest);
    }

    /// <summary>
    /// Text comparison that ignores case and compares runs of digits by value; punctuation, then digits, then letters.
    /// </summary>
    public static int CompareNatural(string a, string b)
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            int kind = Kind(a[i]), kindB = Kind(b[j]);
            if (kind != kindB)
                return kind.CompareTo(kindB);
            var runA = Run(a, ref i);
            var runB = Run(b, ref j);
            int c = kind == Digit
                ? CompareDigits(runA, runB)
                : runA.CompareTo(runB, StringComparison.CurrentCultureIgnoreCase);
            if (c != 0)
                return c;
        }
        return (a.Length - i).CompareTo(b.Length - j); // at least one is used up: the shorter one first
    }

    private const int Digit = 1;

    private static int Kind(char c)
    {
        if (char.IsAsciiDigit(c))
            return Digit;
        return char.IsLetter(c) ? 2 : 0;
    }

    private static ReadOnlySpan<char> Run(string s, ref int pos)
    {
        int start = pos;
        int kind = Kind(s[start]);
        while (pos < s.Length && Kind(s[pos]) == kind)
            pos++;
        return s.AsSpan(start, pos - start);
    }

    private static int CompareDigits(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        a = a.TrimStart('0');
        b = b.TrimStart('0');
        return a.Length != b.Length ? a.Length.CompareTo(b.Length) : a.SequenceCompareTo(b);
    }
}
