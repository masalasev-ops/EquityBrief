using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// Why a stock qualified: each check it passed in plain words with what the stock read, and what the rule needed of it opening on
// that reading by a hover, a focus or a tap. The night stores a check as one sentence holding both, "strength 0.69 at or above its
// floor of 0.50", so the two are told apart here by the words between them, and every figure is the stored sentence's own. A
// sentence stating no threshold stands as it is.
// see: A check a stock passed is said in plain words and what its rule needed opens on the figure it read
public static partial class CheckWords
{
    // What marks a reading that opens what its rule needed.
    public const string Mark = "data-needs";

    // A check's stored words that hold a threshold, with the words drawn in their place: what stands before the reading, the
    // reading, what stands after it, and what the rule needed. A part of the stored words is named in braces, and one named after a
    // "%" is a share of one drawn out of a hundred.
    sealed record Check(Regex Stored, string Before, string Read, string After, string Needs);

    const string WhoseByDefault = "its index's";

    static readonly Check[] Checks =
    [
        // The market check, as its night read it and as an index's settings state it.
        new(Breadth(), string.Empty, "{m}", " of {who} stocks stand above their 200-day average", "Needs at least {f}"),
        new(BreadthSet(), string.Empty, "enough of {who} stocks stand above their 200-day average", string.Empty, "Needs at least {f}"),
        new(VixSet(), string.Empty, "the VIX stands above its usual level", string.Empty, "Needs it above {f}"),

        // The trend's strength, a place among the index's stocks.
        new(Strength(), "stronger than about ", "{%m}%", " of its index's stocks", "Needs at least {%f}%"),

        // A report day's move, a day's volume, the ranges before a new high and how long ago a signal came.
        new(Reaction(), string.Empty, "{m}", string.Empty, "Needs at least {f} up"),
        new(Volume(), string.Empty, "{m} times", " its 50-day average", "Needs at least {f} times"),
        new(Ranges(), string.Empty, "{m} of the close", ", against {o} over the {n} before them", "Needs no wider than {f} times theirs"),
        new(Arrived(), string.Empty, "{m}", string.Empty, "Needs to be within {f}"),

        // The plan's reward and where its stop stands.
        new(Reward(), "it can make ", "${m}", " for every $1 at risk", "Needs at least ${f}"),
        new(StopPlaced(), string.Empty, "{m}", " below the entry", "Needs between {f} and {t}"),
    ];

    // A check whose stored words are what it needed and nothing the stock read: its plain name is drawn and the rest opens on it.
    static readonly (Regex Stored, string Needs)[] Thresholds =
    [
        (Floors(), "Needs {f}"),
        (IndexFloors(), "Needs the price and the daily trading every strategy asks on its index"),
        (Fall(), "Needs {f}"),
    ];

    // A check in the page's words, marked up. One saying nothing the stock read reads alike on every card, so it stands as a label,
    // without a full stop.
    // see: A fact many cards state alike stays on each card as a label without its full stop
    public static string Drawn(string said)
    {
        foreach (var (stored, needs) in Thresholds)
        {
            if (stored.Match(said) is { Success: true } found)
            {
                return Opens(found.Groups["name"].Value, Filled(needs, found));
            }
        }

        if (Settings().Match(said) is { Success: true } rule)
        {
            return Opens("Passed every setting its strategy runs with on its index", "Its settings: " + rule.Groups["f"].Value);
        }

        var drawn = new StringBuilder();
        var from = 0;
        (Check By, Match Found)[] held = [.. Checks.SelectMany(check => check.Stored.Matches(said).Select(found => (check, found))).OrderBy(one => one.found.Index)];
        var alike = held.Length > 0 && !held.Any(one => one.Found.Groups["m"].Success);

        foreach (var (by, found) in held)
        {
            if (found.Index < from)
            {
                continue;
            }

            drawn.Append(MarkRenderer.WithSignedFigures(said[from..found.Index] + Filled(by.Before, found)));
            drawn.Append(Opens(Filled(by.Read, found), Filled(by.Needs, found)));
            drawn.Append(MarkRenderer.WithSignedFigures(Filled(by.After, found)));
            from = found.Index + found.Length;
        }

        return drawn.Append(MarkRenderer.WithSignedFigures(alike ? said[from..].TrimEnd('.') : said[from..])).ToString();
    }

    static string Opens(string read, string needs) =>
        $"<span class=\"{Meanings.Class}\" tabindex=\"0\" {Mark}>{App.Cards.Escaped(read)}<span class=\"head-tip\" role=\"tooltip\">{App.Cards.Escaped(needs)}</span></span>";

    static string Filled(string words, Match found) =>
        Named().Replace(words, named =>
        {
            var held = found.Groups[named.Groups["name"].Value].Value;

            return named.Groups["share"].Length > 0
                ? (decimal.Parse(held, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) * 100m).ToString("0.#", CultureInfo.InvariantCulture)
                : held.Length > 0 ? held : WhoseByDefault;
        });

    [GeneratedRegex(@"\{(?<share>%?)(?<name>\w+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex Named();

    [GeneratedRegex(@"(?:(?<who>the (?:index|S&P \d+)'s(?: own)?) )?share above the 200-day average (?<m>[\d.]+%) at or above its floor of (?<f>[\d.]+%)", RegexOptions.CultureInvariant)]
    private static partial Regex Breadth();

    [GeneratedRegex(@"(?:its own setting, )?(?<who>the (?:index|S&P \d+)'s(?: own)?) share above the 200-day average at (?:or above )?(?<f>\d[\d.]*%)", RegexOptions.CultureInvariant)]
    private static partial Regex BreadthSet();

    [GeneratedRegex(@"(?:its own setting, )?the VIX above (?<f>its own median of the \d+ trading days before)", RegexOptions.CultureInvariant)]
    private static partial Regex VixSet();

    [GeneratedRegex(@"strength (?<m>\d\.\d+) at or above its floor of (?<f>\d\.\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex Strength();

    [GeneratedRegex(@"(?<m>\d[\d.]* typical days' moves), at or above (?<f>\d+(?:\.\d+)?) up", RegexOptions.CultureInvariant)]
    private static partial Regex Reaction();

    [GeneratedRegex(@"(?<m>\d[\d.]*) times its 50-day average, at or above (?<f>\d+(?:\.\d+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex Volume();

    [GeneratedRegex(@"(?<m>\d[\d.]*%) of the close, no wider than (?<f>\d+(?:\.\d+)?) of the (?<o>\d[\d.]*%) of the (?<n>\d+) before them", RegexOptions.CultureInvariant)]
    private static partial Regex Ranges();

    [GeneratedRegex(@"(?<m>\d+ trading days? before (?:tonight|that night)), within (?<f>\d+ trading days?)", RegexOptions.CultureInvariant)]
    private static partial Regex Arrived();

    [GeneratedRegex(@"reward against the risk (?<m>\d[\d,]*(?:\.\d+)?) at or above (?<f>\d+(?:\.\d+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex Reward();

    [GeneratedRegex(@"(?<m>\d[\d.]* typical days' moves) below the entry, inside (?<f>\d+(?:\.\d+)?) to (?<t>\d+(?:\.\d+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex StopPlaced();

    [GeneratedRegex(@"^(?<name>[^:]+): (?<f>a close of at least .+?)\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex Floors();

    [GeneratedRegex(@"^(?<name>[^:]+): those the index \w+ read on its index\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex IndexFloors();

    [GeneratedRegex(@"^(?<name>[^:]+): (?<f>(?:a fall of at least|its \d+-day RSI under) .+?)\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex Fall();

    [GeneratedRegex(@"^Its (?:rule|setting), (?<f>.+?)\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex Settings();
}
