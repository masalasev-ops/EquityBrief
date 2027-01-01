using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// The operator's own trades as their page draws them, read off the figures a reader sees: each row's gain or loss is what it came to
// less what it cost, its cost is its shares at the price beside them, each list's total is the sum of its rows and the line over both
// is the sum of the two, and a trade with no shares recorded draws no dollars of its own.
// see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
public static partial class SiteSweep
{
    public const int YourTradesAssertions = 4;

    static readonly Regex YourList = new("<section class=\"rule-list\" data-list=\"(?<list>[a-z]+)\">(?<body>.*?)</section>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    static readonly Regex YourRow = new("<tr data-ticker=\"(?<ticker>[^\"]+)\"[^>]*? data-own-shares=\"(?<shares>[^\"]+)\">(?<cells>.*?)</tr>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    static readonly Regex YourTotalRow = new("<tr class=\"yours-total\" data-total>(?<cells>.*?)</tr>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    static readonly Regex YourMoneyLine = new("<div class=\"yours-money\"[^>]*>(?<said>.*?)</div>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    static readonly Regex DollarsDrawn = new("(?<sign>[+-]?)\\$(?<amount>[\\d,]+\\.\\d{2})", RegexOptions.CultureInvariant);

    public static bool IsYourTradesPage(string html) => html.Contains("<div class=\"yours-money\"", StringComparison.Ordinal);

    public static IEnumerable<string> YourTradesAdd(string html)
    {
        var every = new List<OwnMoney>();

        foreach (Match list in YourList.Matches(html))
        {
            var rows = new List<OwnMoney>();

            foreach (Match row in YourRow.Matches(list.Groups["body"].Value))
            {
                var ticker = WebUtility.HtmlDecode(row.Groups["ticker"].Value);
                var cells = row.Groups["cells"].Value;
                var (cost, worth, made) = (DollarsIn(cells, "Cost"), WorthIn(cells), DollarsIn(cells, "Gain or loss"));

                if (!decimal.TryParse(row.Groups["shares"].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var shares))
                {
                    if (cost is not null || worth is not null || made is not null)
                    {
                        yield return $"Your trades draws dollars for {ticker}, whose shares are not recorded";
                    }

                    continue;
                }

                // A price is drawn to the cent, so the shares at it are within half a cent a share of what the trade cost.
                if (cost is { } paid && DollarsIn(cells, "You bought") is { } price && Math.Abs(paid - (shares * price)) > (shares * 0.005m) + 0.01m)
                {
                    yield return $"Your trades draws {ticker}'s cost as {Cents(paid)}, where {OwnTrades.SharesSaid(shares)} at {Cents(price)} cost {Cents(shares * price)}";
                }

                if (cost is not { } from || worth is not { } to)
                {
                    continue;
                }

                if (made != to - from)
                {
                    yield return $"Your trades draws {ticker}'s gain or loss as {(made is { } drawn ? Cents(drawn) : "nothing")}, where what it came to less what it cost is {Cents(to - from)}";
                }

                rows.Add(new OwnMoney(from, to));
            }

            var sum = OwnTrades.Total(rows);

            every.AddRange(rows);

            if (YourTotalRow.Match(list.Groups["body"].Value) is { Success: true } total)
            {
                var cells = total.Groups["cells"].Value;

                if ((DollarsIn(cells, "Cost"), WorthIn(cells), DollarsIn(cells, "Gain or loss")) != (sum.Cost, sum.Worth, sum.Made))
                {
                    yield return $"Your trades' {list.Groups["list"].Value} list draws a total its rows do not add up to: they cost {Cents(sum.Cost)} and came to {Cents(sum.Worth)}";
                }
            }
            else if (rows.Count > 0)
            {
                yield return $"Your trades' {list.Groups["list"].Value} list draws no total beneath its rows";
            }
        }

        var all = OwnTrades.Total(every);
        decimal[] said = [.. DollarsDrawn.Matches(Regex.Match(YourMoneyLine.Match(html).Groups["said"].Value, "<p>(?<first>.*?)</p>", RegexOptions.Singleline).Groups["first"].Value).Select(Amount)];

        if (every.Count > 0 && !said.SequenceEqual([all.Made, all.Cost, all.Worth]))
        {
            yield return $"Your trades says its trades made {string.Join(", ", said.Select(Cents))}, where the two lists' rows cost {Cents(all.Cost)} and came to {Cents(all.Worth)}";
        }
    }

    // The dollars a column's cell draws first, none where it draws none.
    static decimal? DollarsIn(string cells, string heading) =>
        Regex.Match(cells, $"<td data-l=\"{Regex.Escape(heading)}\"[^>]*>(?<said>.*?)</td>", RegexOptions.Singleline) is { Success: true } cell
        && DollarsDrawn.Match(cell.Groups["said"].Value) is { Success: true } drawn
            ? Amount(drawn)
            : null;

    static decimal? WorthIn(string cells) => DollarsIn(cells, "Worth now") ?? DollarsIn(cells, "Sold for");

    static decimal Amount(Match drawn) =>
        decimal.Parse(drawn.Groups["amount"].Value, NumberStyles.Number, CultureInfo.InvariantCulture) * (drawn.Groups["sign"].Value == "-" ? -1m : 1m);

    static string Cents(decimal money) => EquityBrief.Web.Marks.Figures.Dollars(money);
}
