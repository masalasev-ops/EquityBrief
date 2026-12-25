using System.Text;
using EquityBrief.Core.Families;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// A strategy's account beside the same account with no news read before a buy, on the strategy's own page: what each holds since the
// first morning whose read stops a buy, the things the difference comes from, each buy the news stopped with what it made without the
// check, the buys made with the money that kept free, and the picks lost while a stock was locked out, which neither account made.
// see: Each strategy runs on paper without the news check beside its account
// see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
public sealed partial class MarkRenderer
{
    public const string NewsCheckTitle = "With and without the news check";

    // What a page says of a variant's comparison, whose own orders no morning reads: on its strategy's page, naming the revision it
    // stands beside, and wherever the two are read over the same nights.
    public static string VariantsUnread(string revision) =>
        "No news is read for a variant's orders, so each is set beside " + revision + " as it stands without the news check.";

    public const string BothUnread = "Both are read without the news check, since no news is read for a variant's orders.";

    // The picks of a running revision whose buys the news stopped, which it chose as its variants did.
    static IReadOnlySet<(string Ticker, DateOnly Listed)> StoppedByTheNews(PaperPageView page, PaperAccountView head) =>
        (page.News?.Each.GetValueOrDefault(head.Family)?.Stopped ?? []).Select(buy => (buy.Order.Ticker, buy.Order.Listed)).ToHashSet();

    // The rows of a list drawn at once, the ones before them behind a press.
    const int NewsRowsDrawn = 10;

    const string NewsStopped = "news-stopped";

    const string NewsInstead = "news-instead";

    const string NewsPassed = "news-passed";

    const string NewsLost = "news-lost";

    static readonly string NewsCheckWhat = Formatted(
        $"Before each open the news, the SEC filings and the next results date of every stock a strategy could buy are read. A buy with bad company news behind it, with a fall of {FirstClose.Large:0} typical days' moves or more on its own news, or with results due within {OrderNewsDays.ResultsWithin} trading days, waits for a clear morning.");

    public static string NewsCheckCard(NewsComparisons news, PaperAccountView head, DateOnly night)
    {
        var what = Formatted($"<p class=\"sh-line\">{Escaped(NewsCheckWhat)}</p>");

        if (news.From is not { } from || from > night)
        {
            return CardSummary(news.From is { } begins
                ? Formatted($"The first morning whose news could stop a buy was {Short(begins)}. Once that night has run, the account stands here beside the same account with no news read.")
                : "The news check has stopped no buy yet, because no morning's news has been read for it. From the first one, the account stands here beside the same account with no news read.") + what;
        }

        if (news.Each.GetValueOrDefault(head.Family) is not { } one)
        {
            return CardSummary(Formatted($"This strategy's account has no day to compare since the news check started on {Short(from)}.")) + what + NewsOverAll(news.Every, from);
        }

        var html = new StringBuilder(CardSummary(NewsSaid(one)));

        html.Append(what);
        html.Append(Formatted($"<div class=\"news-check\"{ReaderText.AsWordedMark} data-news-check=\"{Escaped(head.Family)}\" data-from=\"{DayOf(one.From)}\" data-net=\"{one.Net.ToString("0.00", Invariant)}\">"));
        html.Append(NewsAccounts(one, from));

        string? Company(string ticker) => news.Companies.GetValueOrDefault(ticker);

        if (one.Stopped.Count + one.Instead.Count + one.Passed.Count + one.Resized.Count > 0)
        {
            html.Append(NewsParts(one, head.Family));
            html.Append(NewsList(
                NewsStopped,
                "The buys the news stopped",
                ["Without the news check", "With it", "What the check made"],
                [.. one.Stopped.OrderByDescending(buy => buy.Without.Trade.Bought).ThenBy(buy => buy.Order.Ticker, StringComparer.Ordinal).Select(buy => (buy.Order.Ticker, buy.Order.Listed, NewsCheckRow(
                    NewsStopped,
                    buy.Order.Ticker,
                    buy.Order.Listed,
                    Company(buy.Order.Ticker),
                    Formatted($"picked {Short(buy.Order.Listed)}"),
                    ("Without the news check", NewsTrade(buy.Without) + NewsMoney(buy.Without)),
                    ("With it", NewsWith(buy)),
                    ("What the check made", SignedMoney(buy.Made) + (buy.Without.Open || buy.With is { Open: true } ? SoFar : string.Empty)))))]));
            html.Append(NewsBuys(NewsInstead, "Bought with the money it kept free", [.. one.Instead.Select(trade => new PassedOver(trade, null))], Company));
            html.Append(NewsBuys(NewsPassed, "Bought only without the check", one.Passed, Company));
        }

        html.Append(one.Stopped.Count + one.Lost.Count > 0 ? NewsLostPicks(one, head.Family, Company) : string.Empty);
        html.Append(NewsOverAll(news.Every, from));

        return html.Append("</div>").ToString();
    }

    const string SoFar = " so far";

    static string NewsSaid(NewsCompared one)
    {
        var stopped = Formatted($"The news stopped {(one.Stopped.Count == 0 ? "none" : one.Stopped.Count.ToString(Invariant))} of this strategy's buys since {Short(one.From)}");
        var net = Math.Round(one.Net, 0, MidpointRounding.AwayFromZero);

        return one.Stopped.Count == 0 && net == 0m
            ? stopped + ", so its account holds what the same account with no news read does."
            : stopped + ". Its account holds " + (net == 0m ? "as much as" : Money(Math.Abs(net)) + (net > 0m ? " more than" : " less than")) + " the same account with no news read.";
    }

    static string NewsAccounts(NewsCompared one, DateOnly from)
    {
        var first = one.From == from
            ? Formatted($"At the close of {Short(OrderNewsDays.Step(from, -1))}, before the first morning")
            : Formatted($"When this revision started, {Short(one.From)}");

        static string Row(string said, decimal with, decimal without, string mark) =>
            Formatted($"<tr data-news-at=\"{mark}\"><td>{Escaped(said)}</td>{MoneyCell(with, "with")}{MoneyCell(without, "without")}{ResultCell(with - without, "net")}</tr>");

        return "<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl news-two\" data-news-accounts><thead><tr><th></th><th class=\"r\">With the news check</th><th class=\"r\">Without it</th><th class=\"r\">Difference</th></tr></thead><tbody>"
            + Row(first, one.Stood, one.Stood, "start") + Row("Now", one.With, one.Without, "now") + "</tbody></table></div>";
    }

    // The things the difference comes from, each a line with its count, and the difference they add up to. One that does not is marked as
    // a statement's row is, which the sweep after each night fails on.
    // see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
    static string NewsParts(NewsCompared one, string family)
    {
        static string Row(string of, int count, string words, decimal made) =>
            count == 0 ? string.Empty
            : Formatted($"<tr data-news-part=\"{of}\"><td>{(of.Length == 0 ? Escaped(words) : Formatted($"<span data-count-of=\"{of}\" data-count=\"{count}\">{Escaped(words)}</span>"))}</td>{ResultCell(made, "made")}</tr>");

        var together = one.Saved + one.MadeInstead + one.MadeByPassing + one.MadeBySize;
        var named = one.AddsUp
            ? Formatted($"<tr class=\"st-total\" data-news-adds=\"yes\"><td>Together")
            : Formatted($"<tr data-statement=\"{Escaped(FamilyName(family) + ", with and without the news check")}\" data-adds=\"no\" class=\"st-total adds-no\"><td>Together<span class=\"adds-miss\">Does not add up: the lines come to {SignedMoneyPlain(together)}, not {SignedMoneyPlain(one.Net)}.</span>");

        return "<h4>Where the difference comes from</h4><div class=\"tbl-wrap\"><table class=\"list-table sums-tbl statement news-parts\" data-news-parts><tbody>"
            + Row(NewsStopped, one.Stopped.Count, Counted(one.Stopped.Count, "buy", "buys") + " the news stopped", one.Saved)
            + Row(NewsInstead, one.Instead.Count, Counted(one.Instead.Count, "buy", "buys") + " made with the money it kept free", one.MadeInstead)
            + Row(NewsPassed, one.Passed.Count, Counted(one.Passed.Count, "buy", "buys") + " it then had no money or room for", one.MadeByPassing)
            + Row(string.Empty, one.Resized.Count, Counted(one.Resized.Count, "buy of the same stock", "buys of the same stocks") + " in another size", one.MadeBySize)
            + named + "</td>" + ResultCell(one.Net, "net") + "</tr></tbody></table></div>";
    }

    static string SignedMoneyPlain(decimal money) => EquityBrief.Core.SignedFigure.Of(money, EquityBrief.Core.SignedFigure.Cents);

    // A trade in words: its shares, what it paid and when, and its sale where it has sold.
    static string NewsTrade(StatementTrade trade) =>
        Formatted($"{trade.Shares:#,0} {(trade.Shares == 1 ? "share" : "shares")} at ${Figures.Price(trade.Trade.Buy)} on {Short(trade.Trade.Bought)}{(!trade.Open && trade.Trade.Ended is { } sold ? Formatted($", sold {Short(sold)} at ${Figures.Price(trade.Price)}") : string.Empty)}");

    static string NewsMoney(StatementTrade trade) =>
        Formatted($"<span class=\"row-note\">{SignedMoney(trade.Result)}{(trade.Open ? SoFar : string.Empty)}</span>");

    // What the account made of a buy the news stopped: a later buy, one its walk had no money for once the morning was clear, none in the
    // end and why, or still waiting.
    static string NewsWith(StoppedBuy buy) => buy switch
    {
        { With: { } own } => NewsTrade(own) + NewsMoney(own),
        { Order.FilledOn: { } clear } => Escaped(Formatted($"Clear on {Short(clear)}, not bought{(buy.PassedWhy is { } why ? ": " + OrderStatuses.ReasonOf(why) : string.Empty)}")),
        { Order: { State: HeldFill.Ended, Reason: { } ended } } => Escaped("Never bought: " + NeverBoughtWhy(ended)),
        { Order.HeldBy: { } last } => Escaped(Formatted($"Still waiting, last {EquityBrief.Core.OrderNews.HeldWords.Opening} on {Short(last)}")),
        _ => "Still waiting",
    };

    static string NeverBoughtWhy(string ended) => OrderStatuses.ReasonOf(EquityBrief.Core.OrderNews.HeldWords.Because(ended));

    static string NewsCheckRow(string of, string ticker, DateOnly listed, string? company, string note, params (string Head, string Said)[] cells) =>
        Formatted($"<tr data-row-of=\"{of}\" data-row-key=\"{Escaped(ticker)}|{DayOf(listed)}\">")
        + StockTd(ticker, company).Replace("</td>", Formatted($"<span class=\"row-note\">{Escaped(note)}</span></td>"), StringComparison.Ordinal)
        + string.Concat(cells.Select((cell, at) => Formatted($"<td{(at == cells.Length - 1 ? " class=\"r num\"" : string.Empty)} data-h=\"{Escaped(cell.Head)}\">{cell.Said}</td>")))
        + "</tr>";

    // A list under its heading, the newest ten drawn and the rest behind a press; nothing where it holds none.
    static string NewsList(string of, string heading, IReadOnlyList<string> heads, IReadOnlyList<(string Ticker, DateOnly Listed, string Row)> rows)
    {
        if (rows.Count == 0)
        {
            return string.Empty;
        }

        string Table(IEnumerable<(string Ticker, DateOnly Listed, string Row)> drawn) =>
            Formatted($"<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl news-list\" data-news-rows=\"{of}\"><thead><tr><th>Stock</th>{string.Concat(heads.Select((head, at) => Formatted($"<th{(at == heads.Count - 1 ? " class=\"r\"" : string.Empty)}>{Escaped(head)}</th>")))}</tr></thead><tbody>{string.Concat(drawn.Select(row => row.Row))}</tbody></table></div>");

        return Formatted($"<h4>{Escaped(heading)}</h4>") + Table(rows.Take(NewsRowsDrawn))
            + (rows.Count > NewsRowsDrawn ? Formatted($"<details class=\"news-more\"><summary>The {rows.Count - NewsRowsDrawn} before them</summary>{Table(rows.Skip(NewsRowsDrawn))}</details>") : string.Empty);
    }

    // Buys one of the two accounts alone made, each with why the other did not where its walk says.
    static string NewsBuys(string of, string heading, IReadOnlyList<PassedOver> buys, Func<string, string?> company) =>
        NewsList(
            of,
            heading,
            ["What it bought", "Made"],
            [.. buys.OrderByDescending(buy => buy.Without.Trade.Bought).ThenBy(buy => buy.Without.Trade.Ticker, StringComparer.Ordinal).Select(buy => (buy.Without.Trade.Ticker, buy.Without.Trade.ListedOn, NewsCheckRow(
                of,
                buy.Without.Trade.Ticker,
                buy.Without.Trade.ListedOn,
                company(buy.Without.Trade.Ticker),
                Formatted($"picked {Short(buy.Without.Trade.ListedOn)}"),
                ("What it bought", NewsTrade(buy.Without) + (buy.Why is { } why ? Formatted($"<span class=\"row-note\">With the check: {Escaped(OrderStatuses.ReasonOf(why))}</span>") : string.Empty)),
                ("Made", SignedMoney(buy.Without.Result) + (buy.Without.Open ? SoFar : string.Empty)))))]);

    // The picks lost while a stock was locked out, each as it would have gone, those finished and those still open counted apart, beside
    // what the check saved. A strategy that buys at a monthly reshuffle loses none, since its next one places the order again.
    // see: A book buys at its next reshuffle a stock the news kept out on both its mornings
    static string NewsLostPicks(NewsCompared one, string family, Func<string, string?> company)
    {
        const string Heading = "Picks lost while a stock was locked out";

        if (family is HeavyweightRule.Name or QualityRule.Name)
        {
            return Formatted($"<h4>{Heading}</h4><p class=\"sh-line\" data-none-of=\"{NewsLost}\">This strategy loses none: where it still wants a stock whose buy the news stopped, its next monthly reshuffle places the order again.</p>");
        }

        var totals = NewsTotals.Of([one]);
        var said = "A stock whose buy the news stopped is not picked again until the trade it missed would have ended. "
            + "Each time this strategy's rule chose such a stock in that time is worked here as if its order had been placed, one at a time for a stock and with no news read for it. "
            + "Neither account made these trades, so the difference above leaves them out.";

        if (one.Lost.Count == 0)
        {
            return Formatted($"<h4>{Heading}</h4><p class=\"sh-line\">{Escaped(said)}</p><p class=\"sh-line\" data-none-of=\"{NewsLost}\">No pick has been lost so far.</p>");
        }

        static string LockedBy(LostPick pick) =>
            Formatted($"locked out by {(pick.To is { } to ? FamilyName(to.Family) + "'s" : "the")} buy picked {Short(pick.Pick.LostTo!.Value)}");

        static string Went(LostPick pick) => pick switch
        {
            { Trade: { } trade } => NewsTrade(trade),
            { Pick.State: HeldFill.Waiting } => "Still waiting to buy",
            { Pick: { State: HeldFill.Ended, Reason: { } why } } => Escaped("Never bought: " + NeverBoughtWhy(why)),
            _ => "Never bought: its size came to no whole share",
        };

        var list = NewsList(
            NewsLost,
            Heading,
            ["Chosen again", "What it would have done", "Made"],
            [.. one.Lost.OrderByDescending(pick => pick.Pick.Listed).ThenBy(pick => pick.Pick.Ticker, StringComparer.Ordinal).Select(pick => (pick.Pick.Ticker, pick.Pick.Listed, NewsCheckRow(
                NewsLost,
                pick.Pick.Ticker,
                pick.Pick.Listed,
                company(pick.Pick.Ticker),
                LockedBy(pick),
                ("Chosen again", Short(pick.Pick.Listed)),
                ("What it would have done", Went(pick)),
                ("Made", pick.Trade is { } trade ? SignedMoney(trade.Result) + (trade.Open ? SoFar : string.Empty) : "-"))))]);

        string?[] counts =
        [
            totals.Finished == 0 ? null : Formatted($"{totals.Finished} finished, which {Came(totals.FinishedMade, "made", "lost")}{(totals.Finished == 1 ? string.Empty : " together")}."),
            totals.Open == 0 ? null : Formatted($"{totals.Open} still open, {Came(totals.OpenMade, "up", "down", "level")} so far."),
            totals.Waiting == 0 ? null : Formatted($"{totals.Waiting} still {(totals.Waiting == 1 ? "waits" : "wait")} to buy."),
            totals.NeverBought == 0 ? null : Formatted($"{totals.NeverBought} never bought."),
            Formatted($"Beside them, the check {Came(totals.Saved, "saved", "cost")} on the buys it stopped."),
        ];

        return list
            + Formatted($"<p class=\"sh-line\" data-count-of=\"{NewsLost}\" data-count=\"{one.Lost.Count}\" data-lost-made=\"{totals.LostMade.ToString("0.00", Invariant)}\" data-saved=\"{totals.Saved.ToString("0.00", Invariant)}\">{Escaped(string.Join(" ", counts.OfType<string>()))}</p>")
            + (totals.LostMore ? "<p class=\"sh-line\" data-lost-more=\"strategy\"><b>The picks lost made more than the check saved.</b></p>" : string.Empty)
            + Formatted($"<p class=\"sh-line\">{Escaped(said)}</p>");
    }

    // A sum of money in words, by whether it is over nought or under it: "saved $108", "cost $56".
    static string Came(decimal money, string gained, string lost, string nothing = "came to $0") =>
        Math.Round(money, 0, MidpointRounding.AwayFromZero) switch
        {
            > 0m and var made => gained + " " + Money(made),
            < 0m and var made => lost + " " + Money(-made),
            _ => nothing,
        };

    // What the check made over every strategy on the three indexes, and whether the picks lost made more than it saved.
    static string NewsOverAll(NewsTotals every, DateOnly from)
    {
        var said = every.Stopped + every.Lost == 0
            ? Formatted($"Over every strategy on the three indexes the news has stopped no buy since {Short(from)}.")
            : Formatted($"Over every strategy on the three indexes since {Short(from)}, the news stopped {Counted(every.Stopped, "buy", "buys")}, which {Came(every.Saved, "saved", "cost")} so far. ")
                + (every.Lost == 0
                    ? "No pick was lost while a stock was locked out."
                    : Formatted($"{Counted(every.Lost, "pick was", "picks were")} lost while a stock was locked out, which {Came(every.LostMade, "would have made", "would have lost")} so far."));

        return Formatted($"<p class=\"sh-line\" data-news-every data-stopped=\"{every.Stopped}\" data-lost=\"{every.Lost}\">{Escaped(said)}</p>")
            + (every.LostMore ? "<p class=\"sh-line\" data-lost-more=\"every\"><b>Over every strategy, the picks lost made more than the check saved.</b></p>" : string.Empty);
    }
}
