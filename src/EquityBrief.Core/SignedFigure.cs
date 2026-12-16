using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Core;

// A figure written with its sign, as a stored finding and a page's line state a gain or a loss. One that rounds to nought at its
// places carries no sign: a format of two sections prints a small loss as "-+0.000", since a value under nought that rounds to
// nought is written by the gain's section with the loss's sign kept before it. Every sign before a sum of dollars is written here
// or, where the sum is read in its scale, beside it in the page's figures.
// see: A sign before dollars is written by the one signed-figure function or the one scaled-money function and by no other line of the source
public static class SignedFigure
{
    public static string Of(double value, string places) => value.ToString(Sections(places), CultureInfo.InvariantCulture);

    // A figure never read is written as nothing.
    public static string Of(double? value, string places) => value is { } read ? Of(read, places) : string.Empty;

    public static string Of(decimal value, string places) => value.ToString(Sections(places), CultureInfo.InvariantCulture);

    // The same with a loss's sign alone, a gain written as it stands.
    public static string Loss(double value, string places) => value.ToString(places + ";-" + places + ";" + places, CultureInfo.InvariantCulture);

    // Dollars and cents per $1 risked, and a sum of money with its thousands comma.
    public const string Cents = "$0.00";

    public const string Money = "$#,0.00";

    // A sum of money in whole dollars with its thousands comma.
    public const string Whole = "$#,0";

    static string Sections(string places) => "+" + places + ";-" + places + ";" + places;

    // A stored sentence as it reads: a doubled sign before a nought, or a loss's sign before a nought in dollars, is the nought it
    // stands for, and one before any other figure stands as it was stored.
    // see: A signed figure that rounds to nought is written with no sign and the sweep fails a page drawing a signed nought in dollars
    public static string AsRead(string text)
    {
        var single = text.Contains("-+", StringComparison.Ordinal) ? Doubled.Replace(text, "$1") : text;

        return single.Contains("-$0.00", StringComparison.Ordinal) ? NoughtDollars.Replace(single, "$$0.00") : single;
    }

    static readonly Regex NoughtDollars = new(@"-\$0\.00(?!\d)", RegexOptions.CultureInvariant);

    static readonly Regex Doubled = new(@"-\+(0(?:\.0+)?)(?!\.?\d)", RegexOptions.CultureInvariant);
}
