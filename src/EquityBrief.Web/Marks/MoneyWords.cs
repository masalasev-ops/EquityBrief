using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// Every price and amount of money a page draws, with its dollar sign, and every percentage with its own: "$629.38", "-$0.25",
// "+$0.10 per $1 risked", "1%" and "$20 million". A stored sentence says a price bare, as "the stop at 48.00", and a table says once
// in its header that a column holds prices, so a figure takes its sign where its words, its column or its row say it is a price,
// and any other figure stands as it was composed.
// see: Every date and price on a page reads in one form, put there as the page is sent
public static partial class MoneyWords
{
    // The columns of prices and amounts a share, by the words each header opens with.
    static readonly HashSet<string> Columns = new(StringComparer.Ordinal)
    {
        "Close", "Last close", "Closed at", "Needs to close above", "Price", "Buy", "Bought", "Sold", "Entry", "Stop", "Sold below",
        "Target", "Take-profit", "Zone", "Band", "Edges", "Carried at", "Risk a share", "One-day move, in price",
        "Earnings per share", "Earnings a share", "Forward annual rate", "The days around it",
        "Result, per $1 risked", "Gain, per $1 risked",
    };

    // The same where a column's words are a price's on that table alone, by the table's class.
    static readonly HashSet<(string Table, string Column)> ColumnsOf =
    [
        ("arithmetic-table", "Risk"), ("arithmetic-table", "Reward"),
        ("reactions-table", "Actual"), ("reactions-table", "Estimate"),
        ("consensus-table", "Range"),
    ];

    // The rows of a table of readings that hold a price, by the words each opens with.
    static readonly string[] Rows =
    [
        "Earnings a share", "Earnings per share", "Its close as traded", "The high Breakout reads", "Highest high", "Lowest low", "Dividend, a share a year",
        "High of its last", "Low of its last",
    ];

    // The facts of a stock that are a price or an amount a share, each by its whole label.
    static readonly HashSet<string> Facts = new(StringComparer.Ordinal)
    {
        "Close", "Year's high", "Year's low", "Typical daily move", "20-day average", "50-day average", "200-day average", "Fill",
        "Paid in its last whole year", "Rate a share a year, forward",
    };

    const string Number = @"(?<sign>(?<![\w$.,%+-])[+-]?)(?<![\w$.,%])(?<n>\d{1,3}(?:,\d{3})+\.\d\d|\d+\.\d\d)(?<finer>\d*)(?!\d|[%]|,\d| ?(?:%|R\b|per cent|typical|times|points|percentage|moves|days|x\b|of\b|to 1(?!\d|[.,]\d)))";

    // What a sentence says of the figure after it where that figure is a price.
    const string Priced =
        @"\b(?:resistance|[Ss]upport|retracement|[Ss]wing (?:high|low)|volume shelf|[Tt]ouch|[Ii]nvalidation,?|"
        + @"[Cc]los(?:e|es|ed|ing)(?: (?:at or )?(?:below|above|under|over))?|[Cc]lose of \d+ \w+(?: \d{4})?|"
        + @"[Ss]tops?(?: raised| rising)?|[Rr]ising stop from|[Tt]argets?|[Tt]akes? profit(?: on half)?|take-profit(?: of)?|"
        + @"[Bb]uys?(?: lower,)?|[Bb]uy if it dips|[Ss]ells?(?: on half)?|[Bb]ought(?: it)?(?: (?:on )?\d+ \w+(?: \d{4})?)?|[Ss]old(?: (?:on )?\d+ \w+(?: \d{4})?)?|sold \d+ \w+ \d+(?:, at \$[\d,]+\.\d\d and)?|Filled at the open of \d+ \w+ \d+|[Ee]nters?|[Ee]xit,?|"
        + @"shares|dips to|[Pp]rice(?: now| drawn)?|[Oo]pens?|[Hh]igh|[Ll]ow|year's (?:high|low),?|[Tt]rail from|[Tt]rail begins,|(?<=stop: )from|"
        + @"day average (?:of|at)|session average|mean target|their median|[Yy]ield|[Dd]ividend of|[Ee]stimate(?: before it)?|in a day, from|back to|"
        + @"[Ee]arnings (?:a|per) share|(?:trading days|sessions) before it,|(?:This|Next) fiscal year:?|Tranche \d+(?: \(trail\))?,?|at risk a share:|struck at|[Aa]nswer's close for \d+ \w+ \d+|"
        + @"forward rate of|a year at|raw close going from|Reward to risk to|bounced before,|band at|zone at|first sale|low edge; from|risk budget divided by|as fetched on \d+ \w+ \d+:|\d+% (?:below|above)|^\d+\.\d\d on|"
        + @"(?<=: )in at|entry|band above it that has,|\d+-day's|not above the one before it,|to that close less|typical (?:days' )?moves of)"
        + @"(?:,|:)?(?: (?:at|is|to|from|about|now|below|above|by|near|around|under|over|or above|or below|at or above|at or below|of))*,? ?$";

    // Whether a text holds anything the step reads.
    public static bool Holds(string text) => Any().IsMatch(text);

    public static string Read(string text, string before = "", string after = "", string? table = null, string? column = null, string? row = null)
    {
        if (!Any().IsMatch(text))
        {
            return text;
        }

        // see: A signed figure that rounds to nought is written with no sign and the sweep fails a page drawing a signed nought in dollars
        var said = Dollars().Replace(Percents().Replace(NoughtSigned().Replace(text, string.Empty), "${n}%"), found => "$" + found.Groups["n"].Value + found.Groups["scale"].Value);

        said = Unrounded().Replace(said, found => Figures.Dollars(Amount(found.Groups["n"].Value)));
        said = Shares().Replace(said, found => (Amount(found.Groups["n"].Value) * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%");

        var priced = IsPriced(table, column, row);

        // A range's far end and a list's later prices take their sign from the one before them, so the figures are read in order.
        var put = new System.Text.StringBuilder(said.Length + 16);
        var from = 0;

        foreach (Match figure in Figure().Matches(said))
        {
            var upTo = said[from..figure.Index];

            put.Append(upTo);

            var ahead = Joined(before, put.ToString());
            var behind = said[(figure.Index + figure.Length)..] + after;

            // A stored finding states a gain or a loss per $1 risked to three places, the one amount drawn to more than two.
            var perRisked = PerRisked().IsMatch(behind) || AgainstTheRules().IsMatch(ahead);
            var price = figure.Groups["finer"].Length == 0 && (priced || PricedBefore().IsMatch(ahead) || Following().IsMatch(ahead) || Behind().IsMatch(behind));

            put.Append((perRisked || price) && !NeverAPrice(ahead)
                ? figure.Groups["sign"].Value + "$" + Commas(figure.Groups["n"].Value) + figure.Groups["finer"].Value
                : figure.Value);
            from = figure.Index + figure.Length;
        }

        return put.Append(said, from, said.Length - from).ToString();
    }

    // Two texts of one block as their reader sees them, a space between where one ends and the next opens on a letter or a figure: two
    // lines of a card stand apart on the page with nothing between them in it.
    public static string Joined(string first, string second) =>
        first.Length > 0 && second.Length > 0 && char.IsLetterOrDigit(first[^1]) && char.IsLetterOrDigit(second[0]) ? first + " " + second : first + second;

    // The least figure drawn with no dollar sign that is held against the page's prices; one under it is most often a ratio, a count
    // of typical moves or an amount a share its words name.
    public const decimal LeastUnsigned = 10;

    // Each figure of ten or more, at two places, that a text already put leaves with no sign, with its thousands commas and the words
    // about it, less one its words, its row or its column say is a reading: a relative strength, an index's level, the averages'
    // momentum, a reward to risk or a book's points a month. A figure drawn with a gain's or a loss's sign is a change, in points as
    // often as in money.
    public static IEnumerable<(string Figure, string About)> Unsigned(string text, string before = "", string after = "", params string?[] labels)
    {
        var read = text + after;

        foreach (var figure in Figure().Matches(read).TakeWhile(found => found.Index < text.Length))
        {
            var ahead = Joined(before, read[..figure.Index]);

            if (figure.Groups["sign"].Length == 0 && figure.Groups["finer"].Length == 0 && Amount(figure.Groups["n"].Value) >= LeastUnsigned && !AReading().IsMatch(ahead) && !labels.Any(label => label is not null && AReading().IsMatch(label)) && !ARatioDrawn().IsMatch(read[(figure.Index + figure.Length)..]))
            {
                yield return (Commas(figure.Groups["n"].Value), (ahead[^Math.Min(ahead.Length, 40)..] + read[figure.Index..Math.Min(read.Length, figure.Index + figure.Length + 30)]).Trim());
            }
        }
    }

    // The figures a page draws with a dollar sign anywhere on it, whoever wrote them, at two places with their thousands commas.
    public static IReadOnlySet<string> Signed(string markup) => SignedFigure().Matches(markup).Select(found => Commas(found.Groups["n"].Value)).ToHashSet(StringComparer.Ordinal);

    static decimal Amount(string figure) => decimal.Parse(figure, NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    // A price of a thousand dollars or more with its thousands commas, as every other page draws one.
    static string Commas(string figure) =>
        figure.Contains(',', StringComparison.Ordinal)
            ? figure
            : decimal.Parse(figure, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture).ToString("#,0.00", CultureInfo.InvariantCulture);

    // The words of every reading a rule can ask a level of, its name ending on an average, a high or a close as often as not.
    static readonly string[] Readings = [.. FieldWords.Fields.Select(field => field.Words), ReaderText.Breadth];

    // What is never a price: an index's level and the VIX's, which are in points, and the level a rule asks of a reading, which is a
    // ratio, a share or a count.
    static bool NeverAPrice(string ahead) =>
        IndexLevel().IsMatch(ahead)
        || (Asked().Match(ahead) is { Success: true } asked && Readings.Any(reading => ahead.AsSpan(0, asked.Index).EndsWith(reading, StringComparison.OrdinalIgnoreCase)));

    [GeneratedRegex(@"\b(?:index|VIX) closed (?:at )?$", RegexOptions.CultureInvariant)]
    private static partial Regex IndexLevel();

    [GeneratedRegex(@" at or (?:above|under) $", RegexOptions.CultureInvariant)]
    private static partial Regex Asked();

    // What a figure is a reading or a count of, by the words before it or its label: none is a price.
    [GeneratedRegex(@"\b(?:[Rr]elative strength(?: over \d+ sessions)?|VIX|Dollar|S&P 500|(?:index|VIX) closed|of its \d+ closes to the night,|its close \d+ sessions before,|[Rr]eward to risk(?: of| to \$?[\d,]+\.\d\d)?|Trend momentum|points a month against|Shares|depth)(?::| at)? ?$", RegexOptions.CultureInvariant)]
    private static partial Regex AReading();

    // What the note of a reward to risk bar says after the ratio of one longer than its axis.
    [GeneratedRegex(@"^, past the axis's end", RegexOptions.CultureInvariant)]
    private static partial Regex ARatioDrawn();

    [GeneratedRegex(@"\$(?<n>\d[\d,]*\.\d\d)(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex SignedFigure();

    static bool IsPriced(string? table, string? column, string? row) =>
        (column is not null && (Columns.Contains(column) || (table is not null && ColumnsOf.Any(one => one.Column == column && table.Contains(one.Table, StringComparison.Ordinal)))))
        || (row is not null && (Facts.Contains(row) || Rows.Any(words => row.StartsWith(words, StringComparison.Ordinal))));

    // A loss's sign before a figure of nought, in dollars or a percentage, which a page draws with no sign.
    [GeneratedRegex(@"(?<![\w.,])[-−](?=\$?0(?:\.0+)?(?:%|(?![\d.,]*\d)))", RegexOptions.CultureInvariant)]
    private static partial Regex NoughtSigned();

    [GeneratedRegex(@"(?<![\w.,])[-−]\$?0(?:\.0+)?(?:%|(?![\d.,]*\d))|\d\.\d\d|\d (?:(?:per cent|percent)\b|%)|\d(?: (?:million|billion|thousand))? dollars\b|(?:mean target of|day's low,|day's low of|[Tt]he close of|\bclosed|daily close above|print opens above|days and inside|with the stop at|and the target at|-day average (?:at|of)|(?:trading days|sessions) before it,|[Aa]nswer's close for \d+ \w+ \d+,|a quarter from the stored) \d|\d as of \d+ \w+ \d+, \d+:\d\d [ap]m ET, \d+ minutes before it was asked", RegexOptions.CultureInvariant)]
    private static partial Regex Any();

    // A price a stored sentence says at the places it was filed at, which a page draws at two as every other, a delayed quote's among
    // them by the words saying when it was asked.
    [GeneratedRegex(@"(?<=mean target of |report day's low, |report day's low of |[Tt]he close of (?=\d[\d,]*(?:\.\d+)? (?:is|with|leaves|beside)\b)|\bclosed (?=\d+(?:\.\d+)? against its )|"
        + @"daily close above |print opens above |days and inside (?:\d[\d,]*(?:\.\d+)? to )?|with the stop at |and the target at |"
        + @"against its \d+-(?:day|session) average of |(?:trading days|sessions) before it, |[Aa]nswer's close for \d+ \w+ \d+, |a quarter from the stored )(?<n>\d[\d,]*\d(?:\.\d+)?|\d(?:\.\d+)?)(?=[,; ]|\.?$)(?! (?:times|typical)\b)|"
        + @"(?<![\w$.,])(?<n>\d[\d,]*(?:\.\d+)?)(?= as of \d+ \w+ \d+, \d+:\d\d [ap]m ET, \d+ minutes before it was asked)", RegexOptions.CultureInvariant)]
    private static partial Regex Unrounded();

    [GeneratedRegex(@"(?<n>\d[\d,]*(?:\.\d+)?) (?:(?:per cent|percent)\b|%)", RegexOptions.CultureInvariant)]
    private static partial Regex Percents();

    [GeneratedRegex(@"(?<![\w$.,])(?<n>\d[\d,]*(?:\.\d+)?)(?<scale> (?:million|billion|thousand))? dollars\b", RegexOptions.CultureInvariant)]
    private static partial Regex Dollars();

    [GeneratedRegex(Number, RegexOptions.CultureInvariant)]
    private static partial Regex Figure();

    [GeneratedRegex(Priced, RegexOptions.CultureInvariant)]
    private static partial Regex PricedBefore();

    // After a price already put: the far end of its range, the next of a list of prices, or the price on its other side.
    [GeneratedRegex(@"\$\d[\d,]*\.\d\d(?:,| to| and|, and| or|, or)(?: at or (?:above|below))? $", RegexOptions.CultureInvariant)]
    private static partial Regex Following();

    // Before what a gain or a loss per $1 risked is said of.
    [GeneratedRegex(@"^\s*per \$1 risked\b", RegexOptions.CultureInvariant)]
    private static partial Regex PerRisked();

    // After a gain per $1 risked the Loop's findings hold against the rule's own, and after the rule's own what shuffling reached.
    [GeneratedRegex(@"\bper \$1 risked a (?:trade|pick)\b[^.;]*? against the rule's(?: own)? (?:[+-]?\$[\d.,]+, above what shuffling the same nights' picks reached 1 time in 20, )?$", RegexOptions.CultureInvariant)]
    private static partial Regex AgainstTheRules();

    // A share of an index's stocks the store keeps as a fraction, which a page draws as the percentage every other share is.
    [GeneratedRegex(@"(?<=\bshare above the \d+-day average at )(?<n>0\.\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex Shares();

    // Before what only an amount of money is said of.
    [GeneratedRegex(@"^\s*(?:per \$1 risked|at risk\b(?! a share)|a share\b|a year at\b|at risk a share\b|the plan was worked at\b|up to its take-profit\b|down to its stop\b|\([+-]?\d[\d,]*\.\d\d%\)|against [+-]?\$?\d+\.\d\d per \$1 risked)", RegexOptions.CultureInvariant)]
    private static partial Regex Behind();
}
