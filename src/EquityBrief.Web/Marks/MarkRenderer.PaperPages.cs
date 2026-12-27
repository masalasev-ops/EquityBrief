using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;

namespace EquityBrief.Web.Marks;

// One of the AI accounts as Accounts draws its card: its key on its own page, its name, its return, the fund's over the same
// days, the trades it holds open, and whether its orders are on paper only.
public sealed record PickerCardView(string Key, string Name, double? Return, double? Fund, int Open, bool PaperOnly);

// Accounts' cards and its table of every trade open now, and your trades' rows, from 24.57.
// see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
public sealed partial class MarkRenderer
{
    // Every trade a rule holds open tonight: its running revision's account's and those its earlier revisions still hold.
    public static IReadOnlyList<PaperBoughtView> HeldNow(PaperPageView page, PaperAccountView head) =>
        [.. (page.Traded.GetValueOrDefault(head.Key) ?? []).Concat(page.EarlierTraded.GetValueOrDefault(head.Key) ?? []).Where(trade => trade.Open is not null).Select(trade => Stated(page, trade))];

    // A trade with its account's state from the one read.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    static PaperBoughtView Stated(PaperPageView page, PaperBoughtView trade) =>
        page.Statuses?.OfFamily(trade.Family, trade.Ticker, trade.Listed) is { } status
            ? trade with { Status = status, HalfSold = trade.HalfSold ?? (trade.Open is null ? null : EquityBrief.Core.Paper.OrderStatuses.SoldSoFar(status.Words)) }
            : trade;

    // The trades an earlier revision bought, by the revision: "2 bought under revision 2, 1 bought before its first
    // registration"; empty where every trade is the running revision's.
    public static string EarlierWords(IReadOnlyList<PaperBoughtView> held)
    {
        static bool Before(string version) => version == Core.Paper.PaperBooks.BeforeRegistration;

        var earlier = held.Where(trade => trade.Version is not null).GroupBy(trade => trade.Version!, StringComparer.Ordinal).OrderBy(group => Before(group.Key)).ThenByDescending(group => group.Key, StringComparer.Ordinal);

        return string.Join(", ", earlier.Select(group => FormattableString.Invariant($"{group.Count()} bought {(Before(group.Key) ? string.Empty : "under ")}{group.Key.ToLowerInvariant()}")));
    }

    // The note a list of every strategy ends at, which the sweep reads it to.
    public const string StrategyListEnd = "<!-- the strategies end -->";

    // Every strategy beneath the chart of the running revisions, each with a line drawn named and each with none saying why, so
    // a reader sees all seven whether or not each has traded.
    // see: A loop page stands under one status line, and a list of strategies says why one holds nothing
    public static string StrategiesOnTheChart(IReadOnlyList<PaperAccountView> accounts, string indexName)
    {
        var html = new StringBuilder("<p class=\"paper-keys strategy-key\" data-strategy-list>");

        foreach (var family in EquityBrief.Core.Loop.LoopDecisions.LoopFamilies)
        {
            var head = accounts.FirstOrDefault(account => account.Head && account.Family == family);
            var name = FamilyName(family);
            var why = head is null ? $"it trades no account on the {indexName}"
                : head.NewFrom is { } newer ? $"its new settings run from {ShortDay(newer)}, so it draws no line yet"
                : head.Walk is not { Values.Count: > 0 } || head.Walk.Taken == 0 ? "it has bought nothing since its revision began, so it draws no line yet"
                : null;

            html.Append(why is null
                ? $"<span class=\"sk-one\" data-strategy=\"{Escaped(family)}\">{Escaped(name)}</span> "
                : $"<span class=\"sk-one\" data-strategy=\"{Escaped(family)}\" data-empty=\"true\" data-empty-why=\"{Escaped(why)}\">{Escaped(name)}: {Escaped(why)}.</span> ");
        }

        return html.Append("</p>").Append(StrategyListEnd).ToString();
    }

    // Why a rule with no trade and no order since its revision started is quiet: how many of the nights it was read on its market
    // check let it buy. None where it holds one, where no night of it is read, or where no night has run its settings yet.
    public static string? QuietWords(PaperAccountView head, int held, int closed, int waiting, IReadOnlyList<(DateOnly Night, bool LetBuy)>? nights)
    {
        if (held + closed + waiting > 0 || nights is null || head.NewFrom is not null || (head.Revision?.From ?? head.Since) is not { } since)
        {
            return null;
        }

        var read = nights.Where(night => night.Night >= since).ToArray();
        var let = read.Count(night => night.LetBuy);

        return read.Length == 0
            ? null
            : FormattableString.Invariant($"No pick since {since:d MMM}: its market check let it buy on {let} of {read.Length} {(read.Length == 1 ? "night" : "nights")}, and no stock met the rest of its rule.");
    }

    // The AI accounts' cards, each opening its trades on its own page.
    public static string PickerCards(IReadOnlyList<PickerCardView> pickers, string universe) =>
        pickers.Count == 0
            ? string.Empty
            : "<div class=\"setup-tiles picker-tiles\" data-as-worded>"
                + string.Concat(pickers.Select(one => FormattableString.Invariant($"<a class=\"revision-tile picker-tile\" data-account=\"{Escaped(one.Key)}\" data-open=\"{one.Open}\" data-return=\"{(one.Return is { } held ? held.ToString("R", Invariant) : "none")}\" href=\"{App.SinglePageApp.PickerTradesRoute}?universe={Uri.EscapeDataString(universe)}&amp;account={Uri.EscapeDataString(one.Key)}\"><span class=\"picker-name\">{Escaped(one.Name)}</span><b>{(one.Return is { } made ? PaperPercent(made) : "no return yet")}</b><span>{(one.PaperOnly && !one.Name.Contains(" on paper", StringComparison.Ordinal) ? "paper only · " : string.Empty)}{App.SinglePageApp.CountAt(App.SinglePageApp.OpenCounted, one.Open, FormattableString.Invariant($"{App.SinglePageApp.PickerTradesRoute}?universe={Uri.EscapeDataString(universe)}&amp;account={Uri.EscapeDataString(one.Key)}"), FormattableString.Invariant($"{one.Open} open"))}</span><span class=\"tile-open\">Its trades</span></a>")))
                + "</div>";

    // A trade's shares as its account bought them, off its own walk or the one read of the accounts.
    static long? SharesOf(PaperBoughtView trade) => trade.Shares ?? trade.Status?.Shares;

    static string SharesTd(long? shares, long? left = null) =>
        shares is { } held ? FormattableString.Invariant($"<td class=\"r num\" data-shares=\"{held}\"{App.SinglePageApp.FactMark(App.SinglePageApp.SharesFact)}>{held:#,0}{(left is { } rest && rest < held ? FormattableString.Invariant($"<span class=\"row-note\" data-half-left>{held - rest:#,0} sold, {rest:#,0} left</span>") : string.Empty)}</td>") : "<td class=\"r\">-</td>";

    // The shares a trade still holds once the parts it sold had, every share of one held whole.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    static long? LeftOf(PaperBoughtView trade) => SharesOf(trade) is { } shares ? shares - PartSales.SoldOf(shares, trade.SoldPart) : null;

    // What the shares a trade still holds would lose were they sold at its stop from the price it paid.
    static string AtRiskTd(long? shares, decimal paid, decimal? stop) =>
        shares is { } held && stop is { } under && EquityBrief.Core.Paper.DrawnPrices.Risk(held, paid, under) is { } risk ? FormattableString.Invariant($"<td class=\"r num\">${risk:#,0}</td>") : "<td class=\"r\">-</td>";

    // The name a rule's picks its account never bought are counted under, a reason at a time.
    static string UntakenCounted(string family, int at) => FormattableString.Invariant($"paper-not-taken-{family}-{at + 1}");

    static string UntakenWords(string why, int count) => why switch
    {
        PaperAccount.UnderTheCash => FormattableString.Invariant($"{count} {(count == 1 ? "pick" : "picks")} it had no cash to buy"),
        PaperAccount.HeldAlready => FormattableString.Invariant($"{count} {(count == 1 ? "pick" : "picks")} of a stock it held already"),
        _ => FormattableString.Invariant($"{count} {(count == 1 ? "pick" : "picks")} it did not buy: {EquityBrief.Core.Paper.OrderStatuses.ReasonOf(why)}"),
    };

    // Beneath a rule's open trades, its picks no account bought whose plan has not ended, a line a reason opening to its rows: in
    // no count, no total and no return.
    // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
    static string UntakenLines(string family, IReadOnlyList<PaperBoughtView> untaken)
    {
        var html = new StringBuilder();

        foreach (var (reason, at) in untaken.GroupBy(trade => trade.NotBought!, StringComparer.Ordinal).OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal).Select((group, at) => (group, at)))
        {
            PaperBoughtView[] rows = [.. reason.OrderByDescending(trade => trade.Listed).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)];
            var counted = UntakenCounted(family, at);

            html.Append(FormattableString.Invariant($"<details class=\"on-untaken\" data-untaken=\"{rows.Length}\"><summary data-count-of=\"{counted}\" data-count=\"{rows.Length}\" data-count-shown=\"{rows.Length}\">{Escaped(UntakenWords(reason.Key, rows.Length))}</summary>"));
            html.Append("<div class=\"tbl-wrap\"><table class=\"list-table not-taken\"><thead><tr><th>Stock</th><th>Rule</th><th>Picked</th><th class=\"r\">Its plan's price</th></tr></thead><tbody>");

            foreach (var trade in rows)
            {
                html.Append(FormattableString.Invariant($"<tr class=\"not-taken\" data-ticker=\"{Escaped(trade.Ticker)}\" data-family=\"{Escaped(trade.Family)}\" data-listed=\"{trade.Listed:yyyy-MM-dd}\"{App.SinglePageApp.StateMarks(trade.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.NotRecorded } ? EquityBrief.Core.Paper.OrderStatus.NotRecorded : EquityBrief.Core.Paper.OrderStatuses.Unbought(trade.Status), trade.Status)} data-row-of=\"{counted}\">"));
                html.Append(StockTd(trade.Ticker, trade.Company));
                html.Append(FormattableString.Invariant($"<td>{Escaped(FamilyName(trade.Family))}{(trade.Version is { } version ? FormattableString.Invariant($"<span class=\"row-note\">{Escaped(version.ToLowerInvariant())}</span>") : string.Empty)}</td>"));
                html.Append(FormattableString.Invariant($"<td>{trade.Listed:d MMM}</td>{MoneyTd(trade.Buy, trade.Bought.ToString("d MMM", Invariant))}</tr>"));
            }

            html.Append("</tbody></table></div></details>");
        }

        return html.ToString();
    }

    static readonly string[] SmallCounts = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"];

    // What an account's header says where it holds a stock on two trades, the second bought while it held the first.
    // see: A second trade an account bought of a stock it held keeps both trades, and every page says it was bought while held
    public static string? HeldTwice(IReadOnlyList<PaperBoughtView> held)
    {
        string[] twice =
        [
            .. held.Where(trade => trade.Open is not null && trade.Status?.BoughtAgain == true && held.Any(other => other.Open is not null && other.Ticker == trade.Ticker && other.Listed < trade.Listed))
                .Select(trade => trade.Ticker)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        return twice.Length == 0
            ? null
            : FormattableString.Invariant($"Holds {(twice.Length < SmallCounts.Length ? SmallCounts[twice.Length] : twice.Length.ToString(Invariant))} {(twice.Length == 1 ? "stock" : "stocks")} twice: {string.Join(", ", twice.Take(twice.Length - 1))}{(twice.Length > 1 ? " and " : string.Empty)}{twice[^1]}");
    }

    // An open trade you took closes by the same press its card draws.
    static string ExitPress(PaperBoughtView trade) =>
        trade.TakenAt is not { } taken
            ? string.Empty
            : FormattableString.Invariant($"<form class=\"card-press\" method=\"post\" action=\"{App.SinglePageApp.ExitPostRoute}{Escaped(trade.Ticker)}/{Escaped(taken)}\"><label>Exit price <input name=\"price\" inputmode=\"decimal\" required></label> <label>on <input name=\"date\" type=\"date\" required></label> <button type=\"submit\">Record exit</button></form><p class=\"card-said\" aria-live=\"polite\"></p>");

    // Your trades' rows, open first and then closed, each with what you paid, your shares and how it stands.
    public static string YourRows(IReadOnlyList<PaperBoughtView> yours)
    {
        if (yours.Count == 0)
        {
            return string.Empty;
        }

        string Table(string name, string words, PaperBoughtView[] rows)
        {
            var counted = "paper-yours-" + name;
            var html = new StringBuilder(FormattableString.Invariant($"<section class=\"rule-list\" data-list=\"{name}\"><div class=\"rule-list-h\"><h3>{words}</h3><em class=\"count\" data-count-of=\"{counted}\" data-count=\"{rows.Length}\">{rows.Length}</em></div>"));

            if (rows.Length == 0)
            {
                return html.Append(FormattableString.Invariant($"<p class=\"degraded\" data-none-of=\"{counted}\">None.</p></section>")).ToString();
            }

            html.Append(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table yours-{name}\"><thead><tr><th>Stock</th><th>Rule</th><th class=\"r\">You bought</th><th class=\"r\">Shares</th><th class=\"r\">{(name == ClosedTab ? "Sold" : "Stop")}</th><th class=\"r\">{(name == ClosedTab ? "How it ended" : "Take profit")}</th><th class=\"r\">{(name == ClosedTab ? "Result" : "So far")}</th></tr></thead><tbody>"));

            foreach (var trade in rows)
            {
                html.Append(FormattableString.Invariant($"<tr data-ticker=\"{Escaped(trade.Ticker)}\" data-listed=\"{trade.Listed:yyyy-MM-dd}\" data-row-of=\"{counted}\">{StockTd(trade.Ticker, trade.Company)}<td>{Escaped(FamilyName(trade.Family))}</td>{MoneyTd(trade.Buy, trade.Bought.ToString("d MMM", Invariant))}{SharesTd(SharesOf(trade), LeftOf(trade))}"));
                html.Append(trade.Closed is { } ended
                    ? MoneyTd(ended.Sale, trade.Ended?.ToString("d MMM", Invariant)) + FormattableString.Invariant($"<td class=\"r\">{Escaped(Capitalised(ended.Said))}</td><td class=\"r num\">{(ended.Fraction is { } made ? InPrice(made) : "<span class=\"degraded\">not read</span>")}</td></tr>")
                    : MoneyTd(trade.Stop) + TakesProfitTd(trade) + FormattableString.Invariant($"<td class=\"r num\">{(trade.Open?.Fraction is { } so ? InPrice(so, true) : "<span class=\"degraded\">not read</span>")}{ExitPress(trade)}</td></tr>"));
            }

            return html.Append("</tbody></table></div></section>").ToString();
        }

        return Table(OpenTab, "Open", [.. yours.Where(trade => trade.Open is not null).OrderByDescending(trade => trade.Bought).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)])
            + Table(ClosedTab, "Closed", [.. yours.Where(trade => trade.Closed is not null).OrderByDescending(trade => trade.Ended).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)]);
    }
}
