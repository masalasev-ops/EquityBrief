using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The pages held to each other. Each figure a page draws of a strategy's account is read off the page as it is drawn, out of the element
// marked as holding it, and set beside the same figure on every other page, and so are the shares each page draws of one order. A page
// that owes a figure and draws none is a difference too, since a figure that left a page would otherwise agree with every other. And a
// total whose own rows on the page do not come to it is one.
// see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
// see: The total of what the accounts made over their fund is the sum of the rows above it, on every page
public static partial class FiguresProof
{
    // The pages as a difference names them.
    public const string Accounts = "Accounts";

    public const string Home = "Home";

    public const string Own = "its own page";

    public const string Worth = "\"Is each strategy worth running?\"";

    public const string Orders = "Orders";

    public const string Plans = "Plans";

    public const string Closed = "Closed trades";

    // It gives a strategy's day and its trades where it lists that strategy, and owes neither: it lists no monthly book on every index.
    public const string Run = "the Run page";

    public sealed record Figure(string Index, string Strategy, string Name, string Drawn);

    // Without is a page that says it has no list of orders to draw, so it owes nothing of any that wait.
    public sealed record Page(string Name, IReadOnlyList<Figure> Figures)
    {
        public bool Without { get; init; }
    }

    // What an index's pages drew on a night: every strategy's own page, and the page on whether each is worth running, which draws every
    // index.
    public sealed record DrawnPages(string Accounts, IReadOnlyList<string> Own, string Home, string Worth, string Orders, string Plans, string Closed, string Run);

    // Every difference between an index's pages: each strategy's figures first, then each total its rows do not come to, and after them
    // each order's shares.
    public static IReadOnlyList<PicksProofLine> Of(string index, IReadOnlyList<string> strategies, DrawnPages drawn)
    {
        Page[] pages = [Read(Accounts, drawn.Accounts), Read(Own, string.Concat(drawn.Own)), Read(Home, drawn.Home), Read(Worth, drawn.Worth), Read(Orders, drawn.Orders), Read(Plans, drawn.Plans), Read(Run, drawn.Run)];

        return
        [
            .. Differences(index, strategies, pages),
            .. Totals(index, strategies, pages),
            .. Shares(index, [(Accounts, drawn.Accounts), (Own, string.Concat(drawn.Own)), (Home, drawn.Home), (Orders, drawn.Orders), (Plans, drawn.Plans), (Closed, drawn.Closed)]),
        ];
    }

    // Orders draws no list until its night's order changes are written, and Plans none for a night that kept no strategy's card.
    static bool WithoutAList(string name, string html) => name switch
    {
        Orders => html.Contains("data-card=\"order-changes\" data-changes=\"none\"", StringComparison.Ordinal),
        Plans => !html.Contains("data-card=\"plans\"", StringComparison.Ordinal),
        _ => false,
    };

    // Every figure a strategy's account is compared by, in the order a difference is told in, and what each is called.
    static readonly (string Figure, string Words)[] Compared =
    [
        (SameFigures.Since, "the day it counts from"),
        (SameFigures.Trades, "trades in all"),
        (SameFigures.Open, "open trades"),
        (SameFigures.Closed, "closed trades"),
        (SameFigures.Waiting, "orders waiting"),
        (SameFigures.Now, "account now"),
        (SameFigures.Made, "money made or lost"),
        (SameFigures.Return, "return"),
        (SameFigures.RuleReturn, "the rule's own result"),
        (SameFigures.Fund, "the fund over the same days"),
        (SameFigures.StocksAgainst, "its stocks against the fund"),
        (SameFigures.AccountAgainst, "its whole account against the fund"),
        (SameFigures.Cash, "free cash"),
        (SameFigures.WaitingCost, "what its waiting orders would all cost"),
    ];

    // A page's figures as it draws them.
    public static Page Read(string name, string html)
    {
        var figures = new List<Figure>();

        foreach (Match mark in Marked().Matches(html))
        {
            if (WebUtility.HtmlDecode(mark.Groups["of"].Value).Split(' ') is [var index, var strategy, var figure]
                && FigureIn(figure, SiteSweep.Plain(Inside(html, mark.Groups["tag"].Value, mark.Index + mark.Length))) is { } drawn)
            {
                figures.Add(new Figure(index, strategy, figure, drawn));
            }
        }

        return new Page(name, figures) { Without = WithoutAList(name, html) };
    }

    // The markup between an element's opening tag and its own closing one, an element of the same kind inside it passed over.
    internal static string Inside(string html, string tag, int from)
    {
        var depth = 1;

        for (var next = AnyTag().Match(html, from); next.Success; next = next.NextMatch())
        {
            if (next.Groups["tag"].Value != tag)
            {
                continue;
            }

            depth += next.Groups["close"].Success ? -1 : 1;

            if (depth == 0)
            {
                return html[from..next.Index];
            }
        }

        return html[from..];
    }

    // The figure alone out of the words around it: a count, nought where the words state none, a per cent, a day or an amount of money.
    // None where the place draws no figure, such as a fund whose closes start later.
    static string? FigureIn(string figure, string words) => figure switch
    {
        SameFigures.Open or SameFigures.Closed or SameFigures.Trades or SameFigures.Waiting => Count().Match(words) is { Success: true } count ? count.Value : "0",
        SameFigures.Return or SameFigures.RuleReturn or SameFigures.Fund => PerCent().Match(words) is { Success: true } moved ? moved.Value : null,
        SameFigures.Since => DayIn().Match(words) is { Success: true } day ? day.Value : null,
        _ => Money().Match(words) is { Success: true } money ? money.Value : null,
    };

    // Every figure two pages draw apart, or a page that owes it does not draw, for each strategy on an index and for them together.
    public static IReadOnlyList<PicksProofLine> Differences(string index, IReadOnlyList<string> strategies, IReadOnlyList<Page> pages)
    {
        var lines = new List<PicksProofLine>();
        var on = Universes.ByCode(index)?.Name ?? index;

        // The page on whether each is worth running covers every index and draws no row of any strategy until one has bought. With no
        // figure on it at all it owes one only where another page says a strategy of this index has, and a page with no list of orders
        // owes none of any.
        var bought = pages.Any(page => page.Figures.Any(one => one.Index == index && one.Name is SameFigures.Trades or SameFigures.Open or SameFigures.Closed && one.Drawn != "0"));
        Page[] owing = [.. pages.Where(page => page.Figures.Count > 0 || !page.Without && (page.Name != Worth || bought))];

        foreach (var strategy in strategies.Append(SameFigures.Together))
        {
            var together = strategy == SameFigures.Together;
            (string Page, Dictionary<string, string[]> Figures)[] drawn = [.. owing.Select(page => (page.Name, FiguresOf(page, index, strategy)))];

            foreach (var (figure, words) in Compared)
            {
                if (Apart(drawn, figure, together) is { } apart)
                {
                    lines.Add(new PicksProofLine(index, string.Empty, $"{(together ? "The strategies together" : StrategyNames.Of(strategy))} on the {on}, {words}: {apart}."));
                }
            }
        }

        return lines;
    }

    // A page's figures of one strategy, each with every way the page draws it. A page that states its open and its closed trades has
    // said how many there are, one that states no trade has said none is open or closed, and Accounts names waiting orders only where one waits.
    static Dictionary<string, string[]> FiguresOf(Page page, string index, string strategy)
    {
        var own = page.Figures.Where(one => one.Index == index && one.Strategy == strategy)
            .GroupBy(one => one.Name, StringComparer.Ordinal)
            .ToDictionary(one => one.Key, one => one.Select(figure => figure.Drawn).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);

        if (own.GetValueOrDefault(SameFigures.Trades) is ["0"])
        {
            own.TryAdd(SameFigures.Open, ["0"]);
            own.TryAdd(SameFigures.Closed, ["0"]);
        }
        else if (own.GetValueOrDefault(SameFigures.Open) is [var open] && own.GetValueOrDefault(SameFigures.Closed) is [var closed])
        {
            own.TryAdd(SameFigures.Trades, [(Counted(open) + Counted(closed)).ToString("#,0", CultureInfo.InvariantCulture)]);
        }

        if (page.Name == Accounts && strategy != SameFigures.Together && own.Count > 0)
        {
            own.TryAdd(SameFigures.Waiting, ["0"]);
        }

        return own;
    }

    static int Counted(string count) => int.Parse(count, NumberStyles.AllowThousands, CultureInfo.InvariantCulture);

    // What each page says of a figure where they do not all say one thing, and which of them do not say; none where they agree. How many
    // trades there are is owed whatever the pages draw, and any other figure once one page draws it.
    static string? Apart((string Page, Dictionary<string, string[]> Figures)[] drawn, string figure, bool together)
    {
        string[] Said((string Page, Dictionary<string, string[]> Figures) page) => page.Figures.GetValueOrDefault(figure) ?? [];

        string[] values = [.. drawn.SelectMany(Said).Distinct(StringComparer.Ordinal)];
        var waits = drawn.Any(page => page.Figures.GetValueOrDefault(SameFigures.Waiting) is { } counted && counted.Any(count => count != "0"));
        string[] silent = [.. drawn.Where(page => Said(page).Length == 0 && Owes(page.Page, figure, together, page.Figures.GetValueOrDefault(SameFigures.Trades) is [not "0"], waits)).Select(page => page.Page)];

        if (values.Length < 2 && silent.Length == 0 || values.Length == 0 && figure != SameFigures.Trades)
        {
            return null;
        }

        return string.Join("; ", values
            .Select(value => Saying([.. drawn.Where(page => Said(page).Contains(value, StringComparer.Ordinal)).Select(page => page.Page)], value))
            .Concat(silent.Length == 0 ? Array.Empty<string>() : [Listed(silent) + (silent.Length == 1 ? " does not say" : " do not say")]));
    }

    // Whether a page draws a figure on every night: what Home says of a strategy that has bought nothing is that alone, and the page on
    // whether each is worth running draws no money for one. A strategy with an order waiting has its free cash beside what they would
    // all cost on every page that lists them, and Accounts its cash and their count.
    static bool Owes(string page, string figure, bool together, bool traded, bool waits) => (together, figure) switch
    {
        (true, SameFigures.Since or SameFigures.Closed) => page is Accounts or Home,
        (true, SameFigures.Trades or SameFigures.AccountAgainst) => page is Accounts or Worth,
        (true, SameFigures.Made) => page == Accounts || page == Worth && traded,
        (true, SameFigures.StocksAgainst) => page is Accounts or Worth && traded,
        (true, _) => page == Accounts,
        (false, SameFigures.Trades) => page is Accounts or Own or Home or Worth,
        (false, SameFigures.Waiting or SameFigures.Cash) => page is Accounts or Own || waits && page is Home or Orders or Plans,
        (false, SameFigures.WaitingCost) => waits && page is Own or Home or Orders or Plans,
        (false, SameFigures.Now or SameFigures.RuleReturn) => page is Accounts or Own,
        (false, SameFigures.Made) => page is Accounts or Own || page is Home or Worth && traded,
        (false, SameFigures.StocksAgainst) => page is Accounts or Own or Home or Worth && traded,
        (false, SameFigures.AccountAgainst) => page is Accounts or Own or Worth || page == Home && traded,
        (false, SameFigures.Since or SameFigures.Return or SameFigures.Fund or SameFigures.Open or SameFigures.Closed) => page is Accounts or Own || page == Home && traded,
        _ => false,
    };

    // Every total a page draws that its rows do not come to: the strategies' on an index, and, on the page that draws all three, the
    // indexes', told with the first of them. A count and what the whole accounts made over the fund are added to the unit; any other money
    // is rounded once on each row and once more on its total, so the two may stand half a dollar apart for each.
    // see: The total of what the accounts made over their fund is the sum of the rows above it, on every page
    public static IReadOnlyList<PicksProofLine> Totals(string index, IReadOnlyList<string> strategies, IReadOnlyList<Page> pages)
    {
        var lines = new List<PicksProofLine>();

        void Add(string whose, string over, IReadOnlyList<(string Index, string Strategy)> rows)
        {
            foreach (var (figure, words) in Compared.Where(one => one.Figure is not (SameFigures.Since or SameFigures.Return or SameFigures.RuleReturn or SameFigures.Fund)))
            {
                foreach (var page in pages)
                {
                    string[] each = [.. rows.Select(row => Drawn(page, row.Index, row.Strategy, figure)).OfType<string>()];

                    if (each.Length == 0 || Drawn(page, over, SameFigures.Together, figure) is not { } total)
                    {
                        continue;
                    }

                    var sum = each.Sum(Amount);
                    var apart = Math.Abs(sum - Amount(total));

                    if (apart > (total.Contains('$', StringComparison.Ordinal) && figure != SameFigures.AccountAgainst ? (each.Length + 1) / 2m : 0m))
                    {
                        lines.Add(new PicksProofLine(index, string.Empty, $"{whose}, {words}: the total on {page.Name} says {total}, and its rows come to {Worded(sum, total)}."));
                    }
                }
            }
        }

        Add($"The strategies together on the {Universes.ByCode(index)?.Name ?? index}", index, [.. strategies.Select(strategy => (index, strategy))]);

        if (index == Universes.Offered[0].Code)
        {
            Add("The strategies together on all three indexes", SameFigures.EveryIndex, [.. Universes.Offered.Select(size => (size.Code, SameFigures.Together))]);
        }

        return lines;
    }

    static string? Drawn(Page page, string index, string strategy, string figure) =>
        page.Figures.FirstOrDefault(one => one.Index == index && one.Strategy == strategy && one.Name == figure)?.Drawn;

    static decimal Amount(string drawn) =>
        decimal.Parse(drawn.Replace("$", string.Empty, StringComparison.Ordinal), NumberStyles.AllowLeadingSign | NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    // A sum as its total is written: a count, an amount that says which way it went, or one that is held.
    static string Worded(decimal sum, string total) =>
        !total.Contains('$', StringComparison.Ordinal) ? sum.ToString("#,0", CultureInfo.InvariantCulture)
        : total[0] is '+' or '-' ? SignedFigure.Of(sum, SignedFigure.Whole)
        : sum.ToString(SignedFigure.Whole, CultureInfo.InvariantCulture);

    // The shares two pages draw of one order or trade where they are not the same, each named by the stock, who placed it and when.
    public static IReadOnlyList<PicksProofLine> Shares(string index, IReadOnlyList<(string Page, string Html)> pages)
    {
        var lines = new List<PicksProofLine>();
        var drawn = pages.SelectMany(page => SiteSweep.FactsDrawn(page.Html).Select(fact => (page.Page, fact.Key, Shares: SiteSweep.SharesIn(fact))))
            .Where(one => one.Shares is not null)
            .Distinct();

        foreach (var order in drawn.GroupBy(one => one.Key, StringComparer.Ordinal))
        {
            var said = order.GroupBy(one => one.Shares!, StringComparer.Ordinal).ToArray();

            if (said.Length < 2 || order.Key.Split('|') is not [var who, var ticker, var placed]
                || !DateOnly.TryParseExact(placed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var listed))
            {
                continue;
            }

            lines.Add(new PicksProofLine(index, ticker, FormattableString.Invariant($"{ticker}, {who}, placed {listed:d MMM}: ")
                + string.Join("; ", said.Select(one => Saying([.. one.Select(page => page.Page)], one.Key + (one.Key == "1" ? " share" : " shares"))))));
        }

        return lines;
    }

    static string Saying(string[] pages, string value) => Listed(pages) + (pages.Length == 1 ? " says " : " say ") + value;

    static string Listed(string[] pages) =>
        pages.Length == 1 ? pages[0] : string.Join(", ", pages[..^1]) + " and " + pages[^1];

    [GeneratedRegex("<(?<tag>[a-z][a-z0-9]*)\\b[^<>]*\\b" + SameFigures.Mark + "=\"(?<of>[^\"]*)\"[^<>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Marked();

    [GeneratedRegex("<(?<close>/)?(?<tag>[a-z][a-z0-9]*)\\b[^<>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex AnyTag();

    [GeneratedRegex("\\d+(?:,\\d{3})*", RegexOptions.CultureInvariant)]
    private static partial Regex Count();

    [GeneratedRegex("[+-]?\\d+(?:,\\d{3})*(?:\\.\\d+)?%", RegexOptions.CultureInvariant)]
    private static partial Regex PerCent();

    [GeneratedRegex("[+-]?\\$\\d+(?:,\\d{3})*(?:\\.\\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex Money();

    [GeneratedRegex("\\d{1,2} [A-Z][a-z]{2}", RegexOptions.CultureInvariant)]
    private static partial Regex DayIn();
}
