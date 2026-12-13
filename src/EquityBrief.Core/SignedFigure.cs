using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Core;

// A figure written with its sign, as a stored finding and a page's line state a gain or a loss. One that rounds to nought at its
// places carries no sign: a format of two sections prints a small loss as "-+0.000", since a value under nought that rounds to
// nought is written by the gain's section with the loss's sign kept before it.
public static class SignedFigure
{
    public static string Of(double value, string places) => value.ToString(Sections(places), CultureInfo.InvariantCulture);

    // A figure never read is written as nothing.
    public static string Of(double? value, string places) => value is { } read ? Of(read, places) : string.Empty;

    public static string Of(decimal value, string places) => value.ToString(Sections(places), CultureInfo.InvariantCulture);

    static string Sections(string places) => "+" + places + ";-" + places + ";" + places;

    // A stored sentence as it reads: a doubled sign before a nought is the nought it stands for, and one before any other figure
    // stands as it was stored.
    public static string AsRead(string text) =>
        text.Contains("-+", StringComparison.Ordinal) ? Doubled.Replace(text, "$1") : text;

    static readonly Regex Doubled = new(@"-\+(0(?:\.0+)?)(?!\.?\d)", RegexOptions.CultureInvariant);
}
