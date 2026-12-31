using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Web.Marks;

// Accounts as a statement: a row a rule's running account and the running accounts together, each what it started with, its closed and
// open results, what it holds now, its cash and what its open trades are worth, what it made in all in per cent and in money, and its two
// comparisons with its index's fund; then every open trade a group a row, each group's subtotal its row's open figures, and every closed
// trade, whose total is the closed result. A row that does not add up is marked and says by how much.
// see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
// see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
public sealed partial class MarkRenderer
{
    // The names the statement's open and closed trades are counted under.
    public const string StatementOpenCounted = "statement-open";

    public const string StatementClosedCounted = "statement-closed";

    // The total row of every rule's running revision, and the line beneath it of every replaced revision's account.
    public const string RunningTogether = "The running revisions together";

    public const string ReplacedTogether = "The replaced revisions' accounts together";

    // A sum of money with its sign written, "+$1,234", "-$56" or "$0", in the class its sign gives.
    public static string SignedMoney(decimal money)
    {
        var whole = Math.Round(money, 0, MidpointRounding.AwayFromZero);

        return SignedFigure(Statistic.FromPrice(whole), 0, SignedPlain(whole));
    }

    static string Money(decimal money) => FormattableString.Invariant($"${Math.Round(money, 0, MidpointRounding.AwayFromZero):#,0}");

    static string MoneyCell(decimal money, string mark, string same = "") => FormattableString.Invariant($"<td class=\"r num\" data-{mark}=\"{money.ToString("0.00", Invariant)}\"{same}>{Money(money)}</td>");

    static string ResultCell(decimal money, string mark) => FormattableString.Invariant($"<td class=\"r num\" data-{mark}=\"{money.ToString("0.00", Invariant)}\">{SignedMoney(money)}</td>");

    // What a statement row's monthly test column says: the per-rule test's verdict in its short words.
    static string TestWords(string verdict) =>
        verdict.StartsWith(RuleVerdict.NotTestablePrefix, StringComparison.Ordinal) ? "not testable"
        : verdict == RuleVerdict.Chosen ? "chosen on these years"
        : VerdictWord(verdict);

    // What the column of the monthly test says when its heading is pointed at or tapped.
    const string MonthlyTestSaid = "Once a month each rule is tested over past years against the easy alternative. Passed: it did better by more than luck would give. Within luck: it did better, but a rule picking at random could have done as well. Not testable: the store does not hold what it reads for those years.";

    // The same with what it means beside it, under the run that worked it, which the sweep reads.
    // see: A word's meaning opens where the word stands from its page's own glossary
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    static string TestCell(string index, PaperAccountView head)
    {
        var past = head.TestRun is { } ran ? PastResult.Of(index, head.Family, ran) : null;

        return FormattableString.Invariant($"<span class=\"st-test\"{past?.Attributes}>{VerdictMeant(head.Verdict, TestWords(head.Verdict), "st-verdict")}</span>");
    }

    // When the column of the monthly test fills again, once beneath the table while no strategy in it holds a result.
    static string TestsComing(PaperPageView page) =>
        OldResults.Waits() && page.Statement.All(row => row.Earlier || page.Accounts.FirstOrDefault(account => account.Key == row.Key) is not { TestRun: not null })
            ? FormattableString.Invariant($"<p class=\"sh-line\" data-none-yet>Its monthly test: no strategy has a result for now. {Escaped(OldResults.Or(string.Empty))}</p>")
            : string.Empty;

    // How a row that does not add up misses: by its sums, and by its cash.
    public static string MissWords(PaperStatement statement)
    {
        var sums = statement.Started + statement.Closed + statement.OpenResult + statement.LeftOut;
        var held = statement.Cash + statement.InOpen;
        var said = new List<string>();

        if (Math.Abs(sums - statement.Now) > PaperStatement.Tolerance)
        {
            said.Add(FormattableString.Invariant($"started with plus its results comes to ${sums:#,0.00}, not ${statement.Now:#,0.00}"));
        }

        if (Math.Abs(held - statement.Now) > PaperStatement.Tolerance)
        {
            said.Add(FormattableString.Invariant($"cash plus its open trades comes to ${held:#,0.00}, not ${statement.Now:#,0.00}"));
        }

        return "Does not add up: " + string.Join("; ", said) + ".";
    }

    // A statement's row: its first cell opened by the caller, its figures, what it is set against, and its monthly test where
    // the statement draws one. A strategy's row, or its index's strategies together, carries each figure under the mark the night's
    // check reads, what it made in money beneath its return, and its two comparisons with the fund.
    public static string StatementTr(string named, PaperStatement statement, string first, string? fund, string? test, string extra = "", (string Index, string Strategy)? same = null)
    {
        var adds = statement.AddsUp;

        string Marks(string figure) => same is { } one ? SameFigures.Marked(one.Index, one.Strategy, figure) : string.Empty;

        return FormattableString.Invariant($"<tr data-statement=\"{Escaped(named)}\" data-adds=\"{(adds ? "yes" : "no")}\"{extra}{(adds ? string.Empty : " class=\"adds-no\"")}>")
            + first + (adds ? string.Empty : FormattableString.Invariant($"<span class=\"adds-miss\">{Escaped(MissWords(statement))}</span>")) + "</td>"
            + MoneyCell(statement.Started, "started") + ResultCell(statement.Closed, "closed-result") + ResultCell(statement.OpenResult, "open-result")
            + MoneyCell(statement.Now, "now", Marks(SameFigures.Now)) + MoneyCell(statement.Cash, "cash", Marks(SameFigures.Cash)) + MoneyCell(statement.InOpen, "in-open")
            + FormattableString.Invariant($"<td class=\"r num\">{(same is { } of ? SameFigures.ReturnOf(of.Index, of.Strategy, statement) + FormattableString.Invariant($"<span class=\"row-note\">{SameFigures.MadeOf(of.Index, of.Strategy, statement)}</span>") : statement.Return is { } made ? PaperPercent(made) : "-")}</td><td class=\"r num\"{Marks(SameFigures.Fund)}>{fund ?? "-"}</td>")
            + (same is { } set ? FormattableString.Invariant($"<td class=\"r num\">{SameFigures.Stocks(set.Index, set.Strategy, statement)}</td><td class=\"r num\">{SameFigures.Account(set.Index, set.Strategy, statement)}</td>") : string.Empty)
            + (test is null ? string.Empty : $"<td>{test}</td>") + "</tr>";
    }

    public static string StatementMoney(decimal money, string mark) => MoneyCell(money, mark);

    // What a trade cost: its shares at the price paid, the cost its cards state on every page, and beneath it what the buy cost to
    // trade. The two together are what the account paid, which the cell's mark keeps so the statement's sums are held to it.
    // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
    public static string CostCell(StatementTrade trade) =>
        CostCell(trade.AtItsPrice, trade.ToTrade, App.SinglePageApp.FactMark(App.SinglePageApp.CostFact));

    public static string CostCell(IReadOnlyCollection<StatementTrade> trades) =>
        CostCell(trades.Sum(trade => trade.AtItsPrice), trades.Sum(trade => trade.ToTrade), string.Empty);

    static string CostCell(decimal atItsPrice, decimal toTrade, string fact) =>
        FormattableString.Invariant($"<td class=\"r num\" data-cost=\"{(atItsPrice + toTrade).ToString("0.00", Invariant)}\"{fact}>{Money(atItsPrice)}{(toTrade > 0m ? FormattableString.Invariant($"<span class=\"row-note\" data-to-trade>+ {(toTrade < 0.5m ? "under $1" : Money(toTrade))} to trade</span>") : string.Empty)}</td>");

    public const string OfCostWords = StatementTrade.OfCostWords;

    public const string OfCostBeforeWords = StatementTrade.OfCostBeforeWords;

    public const string SoFarWords = ", so far";

    // The words a trade's per cent of its cost reads, by whether its own account's walk priced it a round trip, "so far" while it
    // is held. A round trip priced at nothing is a charge of nothing and reads with trading costs.
    // see: A trade its account charged no trading cost has its per cent read as before trading costs on every page
    public static string OfCostSaid(StatementTrade trade) =>
        (trade.Trade.RoundTrip is null ? OfCostBeforeWords : OfCostWords) + (trade.Open ? SoFarWords : string.Empty);

    // A trade's per cent of its cost, "so far" while it is held, marked with the money, cost, buy and sale it is worked from and
    // the key of the trade, so the sweep holds the per cent to its money and each figure to every other page drawing the trade.
    public static string OfCost(StatementTrade trade, string? key, string classes = "row-note") => OfCost(trade, key, classes, OfCostSaid(trade));

    // The same on a line whose own heading says what the money is, so its per cent says "of cost" and no more, and still that it is before
    // trading costs where its account charged it none.
    public static string OfCostShort(StatementTrade trade, string? key) =>
        OfCost(trade, key, string.Empty, trade.Trade.RoundTrip is null ? OfCostBeforeWords : OfCostWords[..OfCostWords.IndexOf(',', StringComparison.Ordinal)]);

    // The same beside a heading that says "So far" itself.
    static string OfCostHeaded(StatementTrade trade, string? key, string classes) =>
        OfCost(trade, key, classes, trade.Trade.RoundTrip is null ? OfCostBeforeWords : OfCostWords);

    static string OfCost(StatementTrade trade, string? key, string classes, string said) =>
        trade.Fraction is not { } share ? string.Empty
        : FormattableString.Invariant($"<span{(classes.Length == 0 ? string.Empty : FormattableString.Invariant($" class=\"{classes}\""))} data-oc{(key is null ? string.Empty : FormattableString.Invariant($" data-oc-key=\"{Escaped(key)}\""))} data-oc-result=\"{trade.Result.ToString("0.00", Invariant)}\" data-oc-cost=\"{trade.Cost.ToString("0.00", Invariant)}\" data-oc-buy=\"{trade.Trade.Buy.ToString("0.00", Invariant)}\"{(trade.Open ? string.Empty : FormattableString.Invariant($" data-oc-sale=\"{trade.Price.ToString("0.00", Invariant)}\""))}>{PaperPercent(share)} {said}</span>");

    // The key one trade's figures are held under on every page: its account's, its stock's and its listing night's.
    public static string? OfCostKey(OrderStatus? state) => state is null ? null : OrderStatuses.Key(state.Who, state.Ticker, state.Listed);

    // A trade's money and its per cent of cost as its account's statement holds them, the per cent keyed beside the money.
    public static string MoneyOfCost(StatementTrade trade, string? key, string classes = "") =>
        SignedMoney(trade.Result) + " " + OfCost(trade, key, classes);

    // A price's move standing alone, named so, "so far" while the trade is held.
    public static string InPrice(double fraction, bool open = false) =>
        PaperPercent(fraction) + " in price" + (open ? SoFarWords : string.Empty);

    public static string CostHead(string? classes = null) => Meanings.Short("Cost", App.SinglePageApp.CostMeaning, classes);

    public static string StatementResult(decimal money, string mark) => ResultCell(money, mark);

    // The name a statement row's open or closed trades are counted under beside the name every row's are, so the sweep holds
    // each row's counts to the trades drawn beneath.
    static string RowOf(PaperStatementRow row, string counted) =>
        Escaped(counted + "-" + row.Key + (row.Earlier ? "-earlier" : string.Empty));

    // A sum of money with its sign written, as plain words.
    static string SignedPlain(decimal money) =>
        EquityBrief.Core.SignedFigure.Of(Math.Round(money, 0, MidpointRounding.AwayFromZero), EquityBrief.Core.SignedFigure.Whole);

    // The line a row carries where its account holds trades left out of the rule's results: what they made or lost and their
    // stocks, so the row still adds up; none where it holds none.
    // see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
    public static string? HeldTwiceLeftOut(PaperStatement statement)
    {
        var count = statement.Trades.Count(trade => trade.LeftOut);
        string[] tickers = [.. statement.Trades.Where(trade => trade.LeftOut).Select(trade => trade.Trade.Ticker).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

        return count == 0
            ? null
            : FormattableString.Invariant($"{Capitalised(Core.Paper.OrderStatuses.LeftOutWords)}: {SignedPlain(statement.LeftOut)}, its {count} {(count == 1 ? "trade" : "trades")} of {Listed(tickers)} bought while it already held {(tickers.Length == 1 ? "the stock" : "each")}");
    }

    static string LeftOutNote(PaperStatement statement) =>
        HeldTwiceLeftOut(statement) is { } line
            ? FormattableString.Invariant($"<span class=\"row-note\" data-left-out=\"{statement.LeftOut.ToString("0.00", Invariant)}\"{ReaderText.AsWordedMark}>{Escaped(line)}</span>")
            : string.Empty;

    // Its closed trades stand on Closed trades, so their count opens that page and is held to its rows there; none closed opens nothing.
    // see: Closed trades is a page of its own whose tabs and pages turn with no server and whose sums are the statement's own rows
    static string RowCounts(PaperStatementRow row, string universe)
    {
        string Same(string figure, string drawn) => row.Earlier ? drawn : SameFigures.Of(SameFigures.IndexOf(universe), row.Family, figure, drawn);

        if (row.Statement.Trades.Count == 0)
        {
            return Same(SameFigures.Trades, "no trades yet");
        }

        return Same(SameFigures.Open, FormattableString.Invariant($"<span data-count-of=\"{RowOf(row, StatementOpenCounted)}\" data-count=\"{row.Statement.OpenCount}\">{row.Statement.OpenCount} open</span>")) + ", "
            + Same(SameFigures.Closed, ClosedCount(RowOf(row, StatementClosedCounted), row.Statement.ClosedCount, universe));
    }

    static string ClosedCount(string counted, int closed, string universe)
    {
        var words = FormattableString.Invariant($"{closed} closed");

        return closed == 0
            ? FormattableString.Invariant($"<span data-count-of=\"{counted}\" data-count=\"0\">{words}</span>")
            : App.SinglePageApp.CountAt(counted, closed, ClosedAt(universe), words);
    }

    public static string ClosedAt(string universe) => App.SinglePageApp.PaperClosedRoute + "?" + App.Universes.Query + "=" + Uri.EscapeDataString(universe);

    // The line Accounts draws where its lists of closed trades stood, one press from them on the same index.
    public static string ClosedTradesAt(PaperPageView page, string universe)
    {
        var closed = page.Statement.Sum(row => row.Statement.ClosedCount);

        return FormattableString.Invariant($"<p class=\"st-closed-at\" data-closed-trades=\"{closed}\">{App.SinglePageApp.CountAt(StatementClosedCounted, closed, ClosedAt(universe), FormattableString.Invariant($"{closed:#,0} closed {(closed == 1 ? "trade" : "trades")}"))}, every strategy: see <a href=\"{Escaped(ClosedAt(universe))}\">{App.SinglePageApp.PaperClosedEntry}</a></p>");
    }

    // The summary: a row an account, and every rule together.
    public static string StatementSummary(PaperPageView page, PaperLink link)
    {
        if (page.Statement.Count == 0)
        {
            return "<p class=\"degraded\" data-statement=\"none\">No rule's account is walked yet.</p>";
        }

        var fundName = page.Fund?.Fund ?? "The index's fund";
        var index = SameFigures.IndexOf(link.Universe);
        var html = new StringBuilder(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table statement\"{RepeatedRows.Records(RepeatedRows.Statement)} data-statement-summary><thead><tr><th>Rule, revision</th><th class=\"r\">Started with</th><th class=\"r\">Closed result</th><th class=\"r\">Open result</th><th class=\"r\">Account now</th><th class=\"r\">Cash</th><th class=\"r\">In open trades</th><th class=\"r\">Return</th><th class=\"r\">{Escaped(fundName)}, same days</th>{SameFigures.Heads}{Meanings.Heading("Its monthly test", MonthlyTestSaid)}</tr></thead><tbody>"));

        foreach (var row in page.Statement)
        {
            var head = page.Accounts.FirstOrDefault(account => account.Key == row.Key);
            var opens = Escaped((link with { Rule = row.Family, Pick = null, Tab = null, Page = 1 }).Href);
            var waiting = row.Earlier ? 0 : (page.Waiting.GetValueOrDefault(row.Key) ?? []).Count;
            var quiet = row.Earlier || head is null ? null : QuietWords(head, row.Statement.OpenCount, row.Statement.ClosedCount, waiting, page.MarketNights.GetValueOrDefault(row.Family));
            var account = row.Earlier ? row.Statement : page.Standings?.Of(row.Family) ?? row.Statement;
            var began = row.Earlier ? string.Empty
                : head?.Since is { } day ? ", since " + SameFigures.SinceDay(index, row.Family, day)
                : head?.NewFrom is { } newer ? ", " + Uncapitalised(RunningSettings.NewWords(newer))
                : string.Empty;
            var waits = waiting == 0 ? string.Empty : ", " + SameFigures.Of(index, row.Family, SameFigures.Waiting, App.SinglePageApp.CountAt(TabCount(WaitingTab), waiting, opens, FormattableString.Invariant($"{waiting} waiting")));

            // see: A second trade an account bought of a stock it held keeps both trades, and every page says it was bought while held
            var twice = row.Earlier || head is null ? null : HeldTwice(HeldNow(page, head));
            var first = row.Earlier
                ? FormattableString.Invariant($"<td class=\"st-earlier\"><span class=\"st-rule\">{Escaped(Capitalised(row.Covers))}</span><span class=\"row-note\">{RowCounts(row, link.Universe)}</span>")
                : FormattableString.Invariant($"<td><a class=\"st-rule\" href=\"{opens}\"{(head is null ? string.Empty : FormattableString.Invariant($" title=\"{Escaped(head.Words)}\""))}><span class=\"fam-swatch\" data-family=\"{Escaped(row.Family)}\"></span>{Escaped(FamilyName(row.Family))}</a><span class=\"row-note\">{Escaped(row.Covers)}{began} · {RowCounts(row, link.Universe)}{waits}</span>{(twice is null ? string.Empty : FormattableString.Invariant($"<span class=\"row-note\" data-held-twice{ReaderText.AsWordedMark}>{Escaped(twice)}</span>"))}{LeftOutNote(row.Statement)}{(SameFigures.RuleSaid(index, row.Family, account) is { } own ? FormattableString.Invariant($"<span class=\"row-note\" data-rule-result{ReaderText.AsWordedMark}>{own}</span>") : string.Empty)}{(quiet is null ? string.Empty : FormattableString.Invariant($"<span class=\"row-note\" data-quiet>{Escaped(quiet)}</span>"))}");
            // The index's fund over the account's own days, and where its closes start after the account's first day, so.
            var fund = row.Earlier ? null
                : row.Statement.Fund is { } made ? PaperPercent(made)
                : head?.Walk?.FundFrom is { } starts ? FormattableString.Invariant($"<span class=\"degraded\" data-fund-from=\"{DayOf(starts)}\">its closes start on <span class=\"day\">{DayOf(starts)}</span>, after this account's first day</span>")
                : null;

            // A running revision's row carries what its account's walk counts, every trade it holds whatever revision bought it
            // and since when, as each figure the page and the worker are held to.
            var marks = row.Earlier || head is null
                ? FormattableString.Invariant($" data-family=\"{Escaped(row.Family)}\"{(row.Earlier ? " data-earlier" : string.Empty)}")
                : FormattableString.Invariant($" data-family=\"{Escaped(row.Family)}\" data-standing=\"{head.Standing}\" data-account=\"{Escaped(head.Key)}\" data-return=\"{(head.Walk?.Return is { } walkedReturn ? walkedReturn.ToString("R", Invariant) : "none")}\" data-open=\"{HeldNow(page, head).Count}\" data-closed=\"{head.Closed}\" data-since=\"{(head.Since is { } start ? DayOf(start) : "none")}\"");

            html.Append(StatementTr(row.Named, account, first, fund, row.Earlier || head is null ? "-" : TestCell(index, head), marks, row.Earlier ? null : (index, row.Family)));
        }

        // The running accounts together, counted with the fund from the first day any of them began.
        // see: The accounts together count from the first day any of them began, for the strategies and the fund alike
        var running = page.Standings?.Together ?? PaperStatement.Together(page.Statement.Where(row => !row.Earlier).Select(row => row.Statement));
        var from = page.Standings?.From ?? page.Fund?.From;
        var open = App.SinglePageApp.CountSame(StatementOpenCounted, running.OpenCount, FormattableString.Invariant($"{running.OpenCount} open"));
        var counts = FormattableString.Invariant($"<span class=\"row-note\">{SameFigures.Of(index, SameFigures.Together, SameFigures.Open, open)}, {SameFigures.Of(index, SameFigures.Together, SameFigures.Closed, ClosedCount(StatementClosedCounted, running.ClosedCount, link.Universe))}{(from is { } earliest ? ", since " + SameFigures.SinceDay(index, SameFigures.Together, earliest) : string.Empty)}</span>");

        html.Append(StatementTr(RunningTogether, running, FormattableString.Invariant($"<td class=\"st-total\">{RunningTogether}{counts}{LeftOutNote(running)}"), (page.Standings?.Together.Fund ?? page.Fund?.Return) is { } fundMade ? PaperPercent(fundMade) : null, string.Empty, " data-total", (index, SameFigures.Together)));

        if (page.Statement.Any(row => row.Earlier))
        {
            var replaced = PaperStatement.Together(page.Statement.Where(row => row.Earlier).Select(row => row.Statement));

            html.Append(StatementTr(ReplacedTogether, replaced, FormattableString.Invariant($"<td class=\"st-total st-earlier\">{Escaped(ReplacedTogether)}<span class=\"row-note\">each runs its trades to their own exits and counts in its own revision's record</span>"), null, string.Empty, " data-total-replaced"));
        }

        html.Append("</tbody></table></div>");
        html.Append(TogetherFrom(page, fundName));
        html.Append(SameFigures.Apart);
        html.Append(TestsComing(page));
        html.Append("<p class=\"statement-check\">Checks itself: every row's started with, plus its closed result, plus its open result, plus what any trade left out of the rule's results made or lost, is its account now, and its cash plus its open trades is its account now, the last row included. A row that does not add up is marked red and the night's check of every page fails.</p>");

        return html.ToString();
    }

    // Which day the accounts together and the fund beside them count from, and what an account that began later held until its own
    // first day, with what the one total that counts each from its own adds up; none before one began.
    // see: The accounts together count from the first day any of them began, for the strategies and the fund alike
    // see: The total of what the accounts made over their fund is the sum of the rows above it, on every page
    static string TogetherFrom(PaperPageView page, string fundName)
    {
        DateOnly[] starts = [.. page.Accounts.Where(account => account.Head).Select(account => account.Since).OfType<DateOnly>().Distinct()];

        return starts.Length == 0
            ? string.Empty
            : FormattableString.Invariant($"<p class=\"sh-line\" data-together-from>The last row counts every account, and {Escaped(fundName)}, from {starts.Min():d MMM}{(starts.Length == 1 ? "." : ", the day the first of them began. An account that began later held its start in cash until its own first day. Its whole account against the fund is the sum of the rows above, each from its own first day.")}</p>");
    }

    // A trade's page row, which its stop, take-profit, sessions and company are drawn from.
    static PaperBoughtView? DrawnOf(PaperPageView page, PaperStatementRow row, StatementTrade trade) =>
        (page.Traded.GetValueOrDefault(row.Key) ?? []).Concat(page.EarlierTraded.GetValueOrDefault(row.Key) ?? [])
            .FirstOrDefault(one => one.Ticker == trade.Trade.Ticker && one.Listed == trade.Trade.ListedOn);

    // Every open trade, a group a statement row with its subtotal, and every open trade together.
    // see: Every open trade states the shares and money of the account that bought it, an earlier revision's walked as its own
    public static string StatementOpen(PaperPageView page)
    {
        var groups = page.Statement.Where(row => row.Statement.OpenCount > 0).ToArray();
        var all = groups.Sum(row => row.Statement.OpenCount);
        var html = new StringBuilder("<h3 class=\"st-h\">Open trades</h3>");

        if (all == 0)
        {
            return html.Append(FormattableString.Invariant($"<p class=\"degraded\" data-none-of=\"{StatementOpenCounted}\">No rule holds a trade tonight.</p>")).ToString();
        }

        var families = groups.GroupBy(row => row.Family, StringComparer.Ordinal).Select(family => (Family: family.Key, Open: family.Sum(row => row.Statement.OpenCount))).ToArray();

        html.Append(FormattableString.Invariant($"<div data-open-now><div class=\"rule-links on-chips\" role=\"group\" aria-label=\"The rules shown\" data-as-worded><button type=\"button\" class=\"rule-link\" data-on-rule=\"\" aria-pressed=\"true\">Every rule {all}</button>"));
        html.Append(string.Concat(families.Select(one => FormattableString.Invariant($"<button type=\"button\" class=\"rule-link\" data-on-rule=\"{Escaped(one.Family)}\" aria-pressed=\"false\"><span class=\"fam-swatch\" data-family=\"{Escaped(one.Family)}\"></span>{Escaped(FamilyName(one.Family))} {one.Open}</button>"))));
        html.Append(FormattableString.Invariant($"</div><p class=\"list-count\" data-on-line aria-live=\"polite\" data-count-of=\"{StatementOpenCounted}\" data-count=\"{all}\" data-count-shown=\"{all}\">Showing {all} of {all:#,0} open {(all == 1 ? "trade" : "trades")}</p>"));
        html.Append("<div class=\"tbl-wrap\"><table class=\"list-table statement st-open\"" + RepeatedRows.Records(RepeatedRows.OpenTrades) + "><thead><tr><th>Stock</th><th class=\"r\">Bought</th><th class=\"r\">Shares</th>" + CostHead("r") + "<th class=\"r\">Price now</th><th class=\"r\">Value now</th><th class=\"r\">Profit or loss</th><th class=\"r\">Stop</th><th class=\"r\">Take profit</th><th class=\"r\">Day</th></tr></thead><tbody>");

        foreach (var row in groups)
        {
            StatementTrade[] open = [.. row.Statement.Trades.Where(trade => trade.Open).OrderByDescending(trade => trade.Trade.Bought).ThenBy(trade => trade.Trade.Ticker, StringComparer.Ordinal)];
            var part = FormattableString.Invariant($" data-on-group=\"{Escaped(row.Family)}\"");

            html.Append(FormattableString.Invariant($"<tr class=\"st-group\"{part}><th scope=\"rowgroup\" colspan=\"3\"><span class=\"fam-swatch\" data-family=\"{Escaped(row.Family)}\"></span>{Escaped(FamilyName(row.Family))}</th><td colspan=\"7\">{Escaped(row.Covers)}<span class=\"row-note\">{App.SinglePageApp.CountSame(RowOf(row, StatementOpenCounted), open.Length, FormattableString.Invariant($"{open.Length} open"))}</span></td></tr>"));

            foreach (var trade in open)
            {
                var drawn = DrawnOf(page, row, trade) is { } found ? Stated(page, found) : null;

                html.Append(FormattableString.Invariant($"<tr class=\"st-trade\"{part} data-ticker=\"{Escaped(trade.Trade.Ticker)}\" data-family=\"{Escaped(row.Family)}\" data-listed=\"{trade.Trade.ListedOn:yyyy-MM-dd}\"{RunningFlag(trade)}{HalvedFlag(trade)}{(drawn is null ? string.Empty : App.SinglePageApp.StateMarks(drawn.Status is { Kind: OrderStatus.NotRecorded } ? OrderStatus.NotRecorded : OrderStatus.Bought, drawn.Status) + (drawn.Status is { } walked ? App.SinglePageApp.ExitMarks(App.SinglePageApp.StateKey(walked.Who, walked.Ticker, walked.Listed), drawn.Stop, drawn.Target) : string.Empty))} data-row-of=\"{StatementOpenCounted} {RowOf(row, StatementOpenCounted)}\">"));
                html.Append(StockTd(trade.Trade.Ticker, drawn?.Company, drawn?.Status).Replace("</td>", HalvedMark(trade) + (trade.Version is { } version ? FormattableString.Invariant($"<span class=\"row-note\">{Escaped(version == PaperBooks.BeforeRegistration ? "bought " + version : version.ToLowerInvariant())}</span>") : string.Empty) + AgainNote(drawn?.Status?.AgainNote) + "</td>", StringComparison.Ordinal));
                html.Append(MoneyTd(trade.Trade.Buy, trade.Trade.Bought.ToString("d MMM", Invariant)));
                html.Append(FormattableString.Invariant($"<td class=\"r num\" data-shares=\"{trade.Shares}\"{App.SinglePageApp.FactMark(App.SinglePageApp.SharesFact)}>{trade.Shares:#,0}{(OrderStatuses.HalfLeft(trade.Trade, trade.Shares) is { } left ? FormattableString.Invariant($"<span class=\"row-note\" data-half-left>{Escaped(left)}</span>") : string.Empty)}</td>"));
                html.Append(CostCell(trade));
                html.Append(trade.Marked ? MoneyTd(trade.Price) : "<td class=\"r\"><span class=\"degraded\">not read</span></td>");
                html.Append(MoneyCell(trade.Worth, "value").Replace("</td>", PaidNote(trade) + "</td>", StringComparison.Ordinal));
                html.Append(FormattableString.Invariant($"<td class=\"r num\" data-result=\"{trade.Result.ToString("0.00", Invariant)}\">{SignedMoney(trade.Result)}{OfCost(trade, OfCostKey(drawn?.Status))}{DividendsNote(trade)}</td>"));
                html.Append(drawn is null ? "<td class=\"r\">-</td><td class=\"r\">-</td>"
                    : drawn.Stop is null && drawn.Sells is { } sells ? FormattableString.Invariant($"<td colspan=\"2\">{Escaped(sells)}</td>")
                    : MoneyTd(drawn.Stop, fact: App.SinglePageApp.StopFact) + TakesProfitTd(drawn));
                html.Append(FormattableString.Invariant($"<td class=\"r num\">{DayWords(drawn)}</td></tr>"));
            }

            // A subtotal is every open trade listed above it, those left out of the rule's results said apart.
            var leftOpen = open.Where(trade => trade.LeftOut).Sum(trade => trade.Result);
            var apart = open.Any(trade => trade.LeftOut) ? FormattableString.Invariant($"<span class=\"row-note\">{Escaped(SignedPlain(leftOpen))} of it {Escaped(Core.Paper.OrderStatuses.LeftOutWords)}</span>") : string.Empty;

            html.Append(FormattableString.Invariant($"<tr class=\"st-sub\"{part} data-subtotal-of=\"{Escaped(row.Named)}\"><td colspan=\"3\">{Escaped(FamilyName(row.Family))}, {App.SinglePageApp.CountSame(RowOf(row, StatementOpenCounted), open.Length, FormattableString.Invariant($"{open.Length} open"))}</td>{CostCell(open)}<td></td>{MoneyCell(row.Statement.InOpen, "in-open")}{ResultCell(row.Statement.OpenResult + leftOpen, "open-result").Replace("</td>", apart + "</td>", StringComparison.Ordinal)}<td colspan=\"3\"></td></tr>"));
        }

        StatementTrade[] every = [.. groups.SelectMany(row => row.Statement.Trades.Where(trade => trade.Open))];

        html.Append(FormattableString.Invariant($"<tr class=\"st-sub st-total\" data-total><td colspan=\"3\">Every open trade, {every.Length:#,0}</td>{CostCell(every)}<td></td>{MoneyCell(every.Sum(trade => trade.Worth), "in-open")}{ResultCell(every.Sum(trade => trade.Result), "open-result")}<td colspan=\"3\"></td></tr>"));
        html.Append("</tbody></table></div></div><p class=\"statement-check\">Each subtotal is its row's open result, plus what its open trades left out of the rule's results made or lost, and what its open trades are worth in the summary above.</p>");

        return html.ToString();
    }

    // What an open trade's sold part paid into the account's cash, beneath what the shares left are worth; none for one holding
    // the whole.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    static string PaidNote(StatementTrade trade) =>
        trade.Paid > 0m ? FormattableString.Invariant($"<span class=\"row-note\" data-paid-in=\"{trade.Paid.ToString("0.00", Invariant)}\">and ${trade.Paid:#,0} in cash from what it sold</span>") : string.Empty;

    // What the dividends its stock paid while it was held came to, which its profit or loss counts; none for one paid none.
    // see: Paper trades count their dividends as the funds do
    public static string DividendsNote(StatementTrade trade) =>
        trade.Dividends > 0m ? FormattableString.Invariant($"<span class=\"row-note\" data-dividends-in=\"{trade.Dividends.ToString("0.00", Invariant)}\">with {(trade.Dividends < 0.5m ? "under $1" : Money(trade.Dividends))} in dividends</span>") : string.Empty;

    // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
    static string HalvedFlag(StatementTrade trade) => trade.Trade.Halved ? " data-halved=\"true\"" : string.Empty;

    // A trade the running revision bought, which the sweep holds the report's page to.
    static string RunningFlag(StatementTrade trade) => trade.Version is null ? " data-by-running" : string.Empty;

    static string HalvedMark(StatementTrade trade) =>
        trade.Trade.Halved ? " <span class=\"pill\" title=\"The market check held one of its two signals that night, so the trade risked half the usual amount\">half size</span>" : string.Empty;

    static string DayWords(PaperBoughtView? trade) =>
        trade?.Open?.Held is not { } held ? "-"
        : trade.Cap is { } cap ? FormattableString.Invariant($"{held} of {cap}")
        : FormattableString.Invariant($"day {held}");

    // Every closed trade under its tabs, the newest sold first, and their total, which is the closed result of every rule together.
    // The read-only copy names no revision, which is the method.
    public static string StatementClosed(PaperPageView page, PaperLink link, bool plain = false)
    {
        var closed = page.Statement
            .SelectMany(row => row.Statement.Trades.Where(trade => !trade.Open).Select(trade => (Row: row, Trade: trade)))
            .OrderByDescending(one => one.Trade.Trade.Ended)
            .ThenBy(one => one.Trade.Trade.Ticker, StringComparer.Ordinal)
            .ToArray();
        var rows = new List<TabbedRow>();

        foreach (var (row, trade) in closed)
        {
            var html = new StringBuilder();
            var drawn = DrawnOf(page, row, trade) is { } found ? Stated(page, found) : null;
            var revision = trade.Version is { } version ? (version == PaperBooks.BeforeRegistration ? "before its first registration" : version.ToLowerInvariant()) : row.Covers;

            html.Append(FormattableString.Invariant($"<tr class=\"st-trade\" data-ticker=\"{Escaped(trade.Trade.Ticker)}\" data-family=\"{Escaped(row.Family)}\" data-listed=\"{trade.Trade.ListedOn:yyyy-MM-dd}\"{RunningFlag(trade)}{HalvedFlag(trade)}{(drawn?.Status is { Kind: OrderStatus.Sold } sale ? App.SinglePageApp.StateMarks(OrderStatus.Sold, sale) : string.Empty)} data-row-of=\"{StatementClosedCounted} {RowOf(row, StatementClosedCounted)}\">"));
            html.Append(StockTd(trade.Trade.Ticker, drawn?.Company, drawn?.Status).Replace("</td>", HalvedMark(trade) + (trade.LeftOut ? AgainNote(Core.Paper.OrderStatuses.AgainLeftOut) : string.Empty) + "</td>", StringComparison.Ordinal));
            html.Append(FormattableString.Invariant($"<td>{Escaped(FamilyName(row.Family))}{(plain ? string.Empty : FormattableString.Invariant($"<span class=\"row-note\">{Escaped(revision)}</span>"))}</td>"));
            html.Append(MoneyTd(trade.Trade.Buy, trade.Trade.Bought.ToString("d MMM", Invariant)));
            html.Append(MoneyTd(trade.Price, trade.Trade.Ended?.ToString("d MMM", Invariant)));
            html.Append(FormattableString.Invariant($"<td class=\"r num\" data-shares=\"{trade.Shares}\"{App.SinglePageApp.FactMark(App.SinglePageApp.SharesFact)}>{trade.Shares:#,0}</td>"));
            html.Append(CostCell(trade) + MoneyCell(trade.Worth, "proceeds"));
            html.Append(FormattableString.Invariant($"<td class=\"r num\" data-result=\"{trade.Result.ToString("0.00", Invariant)}\">{SignedMoney(trade.Result)}{OfCost(trade, OfCostKey(drawn?.Status))}{DividendsNote(trade)}{CutNote(row, trade)}</td>"));
            // see: One piece says when a trade was bought and sold and why on every page, and its card links to its own row
            html.Append(App.SinglePageApp.WhyCell(drawn?.Status, drawn?.Closed is { } ended ? Capitalised(ended.Said) : "Sold") + "</tr>");
            rows.Add(new TabbedRow(row.Family, trade, false, html.ToString()));
        }

        var table = "<table class=\"list-table statement st-closed\"" + RepeatedRows.Records(RepeatedRows.ClosedTrades) + "><thead><tr><th>Stock</th><th>Rule</th><th class=\"r\">Bought</th><th class=\"r\">Sold</th><th class=\"r\">Shares</th>" + CostHead("r") + "<th class=\"r\">Proceeds</th><th class=\"r\">Profit or loss</th><th>Why it sold</th></tr></thead>";
        var total = closed.Length == 0
            ? string.Empty
            : FormattableString.Invariant($"<tr class=\"st-sub st-total\" data-total data-ct-total><td colspan=\"5\">Every closed trade, {closed.Length:#,0}</td>{CostCell([.. closed.Select(one => one.Trade)])}{MoneyCell(closed.Sum(one => one.Trade.Worth), "proceeds")}{ResultCell(closed.Sum(one => one.Trade.Result), "closed-result")}<td></td></tr>");

        return FormattableString.Invariant($"<h3 class=\"st-h\" data-count-of=\"{StatementClosedCounted}\" data-count=\"{closed.Length}\">Closed trades, every rule, {closed.Length:#,0}</h3>")
            + Tabbed(ClosedList, rows, TabFamilies(page), table, NoClosed, link.Show, link.Trade, total)
            + (plain || closed.Length == 0 ? string.Empty : "<p class=\"statement-check\">The total under Every strategy is the closed result of the running revisions together on Accounts, with what any closed trade left out of the rule's results made or lost.</p>");
    }

    const string NoClosed = "No trade closed yet";

    // A sector heavyweights holding's edge after costs over its size cut, a fraction of the buy as its fill stored it; the edge
    // a swing trade or another book stores is against another benchmark and is not drawn here.
    static string CutNote(PaperStatementRow row, StatementTrade trade) =>
        row.Family != Core.Families.HeavyweightRule.Name || trade.Trade.Edge is not { } edge
            ? string.Empty
            : FormattableString.Invariant($"<span class=\"row-note\" data-cut-edge=\"{edge.ToString("R", Invariant)}\">{PaperPercent(edge)} against its size cut, after costs</span>");

    // The picks no account bought whose plan has not ended, a line a reason under each rule: in no count, total or return.
    // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
    public static string StatementUntaken(PaperPageView page)
    {
        var html = new StringBuilder();

        foreach (var head in page.Accounts.Where(account => account.Head).OrderBy(head => Core.Families.SetupFamilies.OrderOf(head.Family)))
        {
            PaperBoughtView[] untaken = [.. (page.NotTaken.GetValueOrDefault(head.Key) ?? []).Where(trade => trade.Open is not null).Select(trade => Stated(page, trade))];

            if (untaken.Length > 0)
            {
                html.Append(FormattableString.Invariant($"<div class=\"st-untaken\" data-family=\"{Escaped(head.Family)}\"><span class=\"st-rule\">{Escaped(FamilyName(head.Family))}</span>{UntakenLines(head.Family, untaken)}</div>"));
            }
        }

        return html.Length == 0
            ? string.Empty
            : "<h3 class=\"st-h\">Picks no account bought</h3><p class=\"statement-check\">Each line says why its account bought none. None has a result, and none is counted above.</p>" + html;
    }
}
