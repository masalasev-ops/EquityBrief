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
    ];

    // The facts of a stock that are a price or an amount a share, each by its whole label.
    static readonly HashSet<string> Facts = new(StringComparer.Ordinal)
    {
        "Close", "Year's high", "Year's low", "Typical daily move", "20-day average", "50-day average", "200-day average", "Fill",
        "Paid in its last whole year", "Rate a share a year, forward",
    };

    const string Number = @"(?<sign>(?<![\w$.,%+-])[+-]?)(?<![\w$.,%])(?<n>\d{1,3}(?:,\d{3})+\.\d\d|\d+\.\d\d)(?!\d|[%]|,\d| ?(?:%|R\b|per cent|typical|times|points|percentage|moves|days|x\b|of\b))";

    // What a sentence says of the figure after it where that figure is a price.
    const string Priced =
        @"\b(?:resistance|[Ss]upport|retracement|[Ss]wing (?:high|low)|volume shelf|[Tt]ouch|[Ii]nvalidation,?|"
        + @"[Cc]los(?:e|es|ed|ing)(?: (?:at or )?(?:below|above|under|over))?|"
        + @"[Ss]tops?(?: raised| rising)?|[Rr]ising stop from|[Tt]argets?|[Tt]akes? profit(?: on half)?|take-profit(?: of)?|"
        + @"[Bb]uys?(?: lower,)?|[Bb]uy if it dips|[Ss]ells?(?: on half)?|[Bb]ought|[Ss]old|[Ee]nters?|[Ee]xit,?|"
        + @"shares|dips to|[Pp]rice(?: now| drawn)?|[Oo]pens?|[Hh]igh|[Ll]ow|year's (?:high|low),?|[Tt]rail from|[Tt]rail begins,|(?<=stop: )from|"
        + @"day average (?:of|at)|session average|mean target|their median|[Yy]ield|[Dd]ividend of|[Ee]stimate(?: before it)?|in a day, from|back to|"
        + @"[Ee]arnings (?:a|per) share|trading days before it,|(?:This|Next) fiscal year:?|Tranche \d+(?: \(trail\))?,?|at risk a share:|struck at|[Aa]nswer's close for \d+ \w+ \d+|"
        + @"forward rate of|a year at|Reward to risk to|bounced before,|band at|zone at|first sale|low edge; from|risk budget divided by|as fetched on \d+ \w+ \d+:|\d+% (?:below|above)|^\d+\.\d\d on)"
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

        said = Unrounded().Replace(said, found => Figures.Dollars(decimal.Parse(found.Groups["n"].Value, NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture)));

        var priced = IsPriced(table, column, row);

        // A range's far end and a list's later prices take their sign from the one before them, so the figures are read in order.
        var put = new System.Text.StringBuilder(said.Length + 16);
        var from = 0;

        foreach (Match figure in Figure().Matches(said))
        {
            var upTo = said[from..figure.Index];

            put.Append(upTo);

            var ahead = before + put;
            var behind = said[(figure.Index + figure.Length)..] + after;

            put.Append(!IndexLevel().IsMatch(ahead) && (priced || PricedBefore().IsMatch(ahead) || Following().IsMatch(ahead) || Behind().IsMatch(behind))
                ? figure.Groups["sign"].Value + "$" + Commas(figure.Groups["n"].Value)
                : figure.Value);
            from = figure.Index + figure.Length;
        }

        return put.Append(said, from, said.Length - from).ToString();
    }

    // A price of a thousand dollars or more with its thousands commas, as every other page draws one.
    static string Commas(string figure) =>
        figure.Contains(',', StringComparison.Ordinal)
            ? figure
            : decimal.Parse(figure, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture).ToString("#,0.00", CultureInfo.InvariantCulture);

    // An index's level, which is in points and never a price.
    [GeneratedRegex(@"\bindex closed (?:at )?$", RegexOptions.CultureInvariant)]
    private static partial Regex IndexLevel();

    static bool IsPriced(string? table, string? column, string? row) =>
        (column is not null && (Columns.Contains(column) || (table is not null && ColumnsOf.Any(one => one.Column == column && table.Contains(one.Table, StringComparison.Ordinal)))))
        || (row is not null && (Facts.Contains(row) || Rows.Any(words => row.StartsWith(words, StringComparison.Ordinal))));

    // A loss's sign before a figure of nought, in dollars or a percentage, which a page draws with no sign.
    [GeneratedRegex(@"(?<![\w.,])[-−](?=\$?0(?:\.0+)?(?:%|(?![\d.,]*\d)))", RegexOptions.CultureInvariant)]
    private static partial Regex NoughtSigned();

    [GeneratedRegex(@"(?<![\w.,])[-−]\$?0(?:\.0+)?(?:%|(?![\d.,]*\d))|\d\.\d\d|\d (?:per cent|percent)\b|\d(?: (?:million|billion|thousand))? dollars\b|(?:mean target of|day's low,|day's low of|[Tt]he close of|\bclosed) \d", RegexOptions.CultureInvariant)]
    private static partial Regex Any();

    // A price a stored sentence says at the places it was filed at, which a page draws at two as every other.
    [GeneratedRegex(@"(?<=mean target of |report day's low, |report day's low of |[Tt]he close of (?=\d[\d,]*(?:\.\d+)? (?:is|with|leaves|beside)\b)|\bclosed (?=\d+(?:\.\d+)? against its ))(?<n>\d[\d,]*\d(?:\.\d+)?|\d(?:\.\d+)?)(?=[,; ]|\.?$)", RegexOptions.CultureInvariant)]
    private static partial Regex Unrounded();

    [GeneratedRegex(@"(?<n>\d[\d,]*(?:\.\d+)?) (?:per cent|percent)\b", RegexOptions.CultureInvariant)]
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

    // Before what only an amount of money is said of.
    [GeneratedRegex(@"^\s*(?:per \$1 risked|at risk\b(?! a share)|a share\b|a year at\b|at risk a share\b|up to its take-profit\b|down to its stop\b|\([+-]?\d[\d,]*\.\d\d%\)|against [+-]?\$?\d+\.\d\d per \$1 risked)", RegexOptions.CultureInvariant)]
    private static partial Regex Behind();
}
