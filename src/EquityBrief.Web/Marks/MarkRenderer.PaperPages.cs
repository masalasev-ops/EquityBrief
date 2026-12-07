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
    // The name every trade open now is counted under.
    public const string OpenNowCounted = "paper-open-now";

    // Every trade a rule holds open tonight: its running revision's account's and those its earlier revisions still hold.
    public static IReadOnlyList<PaperBoughtView> HeldNow(PaperPageView page, PaperAccountView head) =>
        [.. (page.Traded.GetValueOrDefault(head.Key) ?? []).Concat(page.EarlierTraded.GetValueOrDefault(head.Key) ?? []).Where(trade => trade.Open is not null).Select(trade => Stated(page, trade))];

    // A trade with its account's state from the one read.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    static PaperBoughtView Stated(PaperPageView page, PaperBoughtView trade) =>
        page.Statuses is { } statuses ? trade with { Status = statuses.OfFamily(trade.Family, trade.Ticker, trade.Listed) } : trade;

    // What a card says of the trades its rule holds: every one whatever revision bought it, those an earlier revision bought
    // named by it, "9 open (2 bought under revision 2)", and those bought before its rule was registered last.
    public static string TileHeldWords(IReadOnlyList<PaperBoughtView> held) =>
        FormattableString.Invariant($"{held.Count} open") + (EarlierWords(held) is { Length: > 0 } earlier ? " (" + earlier + ")" : string.Empty);

    // The trades an earlier revision bought, by the revision: "2 bought under revision 2, 1 bought before its first
    // registration"; empty where every trade is the running revision's.
    public static string EarlierWords(IReadOnlyList<PaperBoughtView> held)
    {
        static bool Before(string version) => version == Core.Paper.PaperBooks.BeforeRegistration;

        var earlier = held.Where(trade => trade.Version is not null).GroupBy(trade => trade.Version!, StringComparer.Ordinal).OrderBy(group => Before(group.Key)).ThenByDescending(group => group.Key, StringComparer.Ordinal);

        return string.Join(", ", earlier.Select(group => FormattableString.Invariant($"{group.Count()} bought {(Before(group.Key) ? string.Empty : "under ")}{group.Key.ToLowerInvariant()}")));
    }

    // Why a rule with no trade and no order since its revision started is quiet: how many of the nights it was read on its market
    // check let it buy. None where it holds one, or where no night of it is read.
    public static string? QuietWords(PaperAccountView head, int held, int closed, int waiting, IReadOnlyList<(DateOnly Night, bool LetBuy)>? nights)
    {
        if (held + closed + waiting > 0 || nights is null || (head.Revision?.From ?? head.Since) is not { } since)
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
                + string.Concat(pickers.Select(one => FormattableString.Invariant($"<a class=\"revision-tile picker-tile\" data-account=\"{Escaped(one.Key)}\" data-open=\"{one.Open}\" data-return=\"{(one.Return is { } held ? held.ToString("R", Invariant) : "none")}\" href=\"{App.SinglePageApp.PickerTradesRoute}?universe={Uri.EscapeDataString(universe)}&amp;account={Uri.EscapeDataString(one.Key)}\"><span class=\"picker-name\">{Escaped(one.Name)}</span><b>{(one.Return is { } made ? PaperPercent(made) : "no return yet")}</b><span>{(one.PaperOnly ? "paper only · " : string.Empty)}{App.SinglePageApp.CountAt(App.SinglePageApp.OpenCounted, one.Open, FormattableString.Invariant($"{App.SinglePageApp.PickerTradesRoute}?universe={Uri.EscapeDataString(universe)}&amp;account={Uri.EscapeDataString(one.Key)}"), FormattableString.Invariant($"{one.Open} open"))}</span><span class=\"tile-open\">Its trades</span></a>")))
                + "</div>";

    // A trade's shares as its account bought them, off its own walk or the one read of the accounts.
    static long? SharesOf(PaperBoughtView trade) => trade.Shares ?? trade.Status?.Shares;

    static string SharesTd(long? shares) =>
        shares is { } held ? FormattableString.Invariant($"<td class=\"r num\" data-shares=\"{held}\">{held:#,0}</td>") : "<td class=\"r\">-</td>";

    // What a trade's shares would lose were it sold at its stop from the price it paid.
    static string AtRiskTd(long? shares, decimal paid, decimal? stop) =>
        shares is { } held && stop is { } under && paid > under ? FormattableString.Invariant($"<td class=\"r num\">${held * (paid - under):#,0}</td>") : "<td class=\"r\">-</td>";

    // The rows of a rule shown before its "Show all" is pressed.
    public const int OpenNowFirst = 5;

    static string OpenTradesWords(int count) => FormattableString.Invariant($"{count:#,0} open {(count == 1 ? "trade" : "trades")}");

    // Every trade open now, a group a rule in the menu's order of rules: its heading with its trades, what they cost, how they
    // stand together and its own page; its trades newest first, the first five shown and the rest in place behind a press; a rule
    // holding none saying so; and above them the rules as chips, one or all shown.
    // see: Every open trade states the shares and money of the account that bought it, an earlier revision's walked as its own
    public static string OpenNow(PaperPageView page, PaperLink link)
    {
        var groups = page.Accounts.Where(account => account.Head)
            .OrderBy(head => SetupFamilies.OrderOf(head.Family))
            .Select(head => (head.Family,
                Held: HeldNow(page, head)
                    .OrderByDescending(trade => trade.Bought)
                    .ThenBy(trade => trade.Ticker, StringComparer.Ordinal)
                    .ToArray(),
                Untaken: (page.NotTaken.GetValueOrDefault(head.Key) ?? []).Where(trade => trade.Open is not null).Select(trade => Stated(page, trade)).ToArray()))
            .ToArray();
        var all = groups.Sum(group => group.Held.Length);

        if (all == 0 && groups.All(group => group.Untaken.Length == 0))
        {
            return FormattableString.Invariant($"<p class=\"degraded\" data-none-of=\"{OpenNowCounted}\">No rule holds a trade tonight.</p>");
        }

        static string Swatch(string family) => FormattableString.Invariant($"<span class=\"fam-swatch\" data-family=\"{Escaped(family)}\"></span>");

        var shown = groups.Sum(group => Math.Min(OpenNowFirst, group.Held.Length));
        var html = new StringBuilder("<div class=\"on-box\" data-open-now><div class=\"rule-links on-chips\" role=\"group\" aria-label=\"The rules shown\" data-as-worded><button type=\"button\" class=\"rule-link\" data-on-rule=\"\" aria-pressed=\"true\">All rules</button>");

        foreach (var (family, _, _) in groups)
        {
            html.Append(FormattableString.Invariant($"<button type=\"button\" class=\"rule-link\" data-on-rule=\"{Escaped(family)}\" aria-pressed=\"false\">{Swatch(family)}{Escaped(FamilyName(family))}</button>"));
        }

        html.Append(FormattableString.Invariant($"</div><p class=\"list-count\" data-on-line aria-live=\"polite\" data-count-of=\"{OpenNowCounted}\" data-count=\"{all}\" data-count-shown=\"{all}\">Showing {shown} of {OpenTradesWords(all)}</p>"));

        foreach (var (family, held, untaken) in groups)
        {
            var bought = held.Select(trade => (Cost: SharesOf(trade) * trade.Buy, trade.Open?.Fraction)).Where(one => one.Cost is not null).ToArray();
            var invested = bought.Sum(one => one.Cost!.Value);
            var marked = bought.Where(one => one.Fraction is not null).ToArray();
            var made = marked.Sum(one => Core.Prices.Statistic.FromPrice(one.Cost!.Value) * one.Fraction!.Value);
            var cost = Core.Prices.Statistic.FromPrice(marked.Sum(one => one.Cost!.Value));

            html.Append(FormattableString.Invariant($"<section class=\"on-group\" data-on-group=\"{Escaped(family)}\" data-open=\"{held.Length}\"><div class=\"on-h\"><h3>{Swatch(family)}{Escaped(FamilyName(family))}</h3>"));

            if (held.Length == 0)
            {
                html.Append(FormattableString.Invariant($"<span class=\"on-none\" data-count-of=\"{HeldCounted(family)}\" data-count=\"0\">No open trades</span>"));
            }
            else
            {
                html.Append(FormattableString.Invariant($"<span data-count-of=\"{HeldCounted(family)}\" data-count=\"{held.Length}\">{OpenTradesWords(held.Length)}</span>{(EarlierWords(held) is { Length: > 0 } earlier ? FormattableString.Invariant($"<span data-earlier>{Escaped(earlier)}</span>") : string.Empty)}<span data-invested=\"{invested.ToString(Invariant)}\">${invested:#,0} invested</span>"));
                html.Append(HeldTwice(held) is { } twice ? FormattableString.Invariant($"<span data-held-twice>{Escaped(twice)}</span>") : string.Empty);
                html.Append(cost > 0 ? FormattableString.Invariant($"<span data-result=\"{made.ToString("R", Invariant)}\">{SignedFigure(made, 0, FormattableString.Invariant($"{(made < 0 ? "-" : "+")}${Math.Abs(made):#,0}"))} ({PaperPercent(made / cost)}) so far</span>") : string.Empty);
            }

            html.Append(FormattableString.Invariant($"<a href=\"{Escaped((link with { Rule = family, Pick = null, Tab = null, Page = 1 }).Href)}\">This rule's page</a></div>"));
            html.Append(held.Length == 0 ? string.Empty : OpenNowRows(held));
            html.Append(held.Length > OpenNowFirst ? FormattableString.Invariant($"<button type=\"button\" class=\"on-all\" data-on-all aria-expanded=\"false\" data-all=\"Show all {held.Length}\" data-few=\"Show the newest {OpenNowFirst}\">Show all {held.Length}</button>") : string.Empty);
            html.Append(UntakenLines(family, untaken));
            html.Append("</section>");
        }

        return html.Append("</div>").ToString();
    }

    // The name a rule's open trades are counted under in its group, and on its card above.
    static string HeldCounted(string family) => "held-" + family;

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
                html.Append(FormattableString.Invariant($"<tr class=\"not-taken\" data-ticker=\"{Escaped(trade.Ticker)}\" data-family=\"{Escaped(trade.Family)}\" data-listed=\"{trade.Listed:yyyy-MM-dd}\"{App.SinglePageApp.StateMarks(trade.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.NotRecorded } ? EquityBrief.Core.Paper.OrderStatus.NotRecorded : EquityBrief.Core.Paper.OrderStatus.NotBought, trade.Status)} data-row-of=\"{counted}\">"));
                html.Append(StockTd(trade.Ticker, trade.Company));
                html.Append(FormattableString.Invariant($"<td>{Escaped(FamilyName(trade.Family))}{(trade.Version is { } version ? FormattableString.Invariant($"<span class=\"row-note\">{Escaped(version.ToLowerInvariant())}</span>") : string.Empty)}</td>"));
                html.Append(FormattableString.Invariant($"<td>{trade.Listed:d MMM}</td>{MoneyTd(trade.Buy, trade.Bought.ToString("d MMM", Invariant))}</tr>"));
            }

            html.Append("</tbody></table></div></details>");
        }

        return html.ToString();
    }

    static readonly string[] SmallCounts = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"];

    // What an account's header says where it holds a stock on two trades, the second bought before the check that stops one.
    // see: A stock an account bought twice before the check began keeps both trades, and every page says so on the second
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

    // A rule's open trades: the stock, its rule and the earlier revision that bought it where one did, what it paid and when, its
    // shares and what they cost, its stop and take-profit or how its rule sells it, and how it stands.
    static string OpenNowRows(IReadOnlyList<PaperBoughtView> held)
    {
        var html = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"list-table open-now\"><thead><tr><th>Stock</th><th>Rule</th><th class=\"r\">Bought</th><th class=\"r\">Shares</th><th class=\"r\">Cost</th><th class=\"r\">Stop</th><th class=\"r\">Take profit</th><th class=\"r\">So far</th></tr></thead><tbody>");

        for (var at = 0; at < held.Count; at++)
        {
            var trade = held[at];
            var shares = SharesOf(trade);

            html.Append(FormattableString.Invariant($"<tr class=\"held-now\" data-ticker=\"{Escaped(trade.Ticker)}\" data-family=\"{Escaped(trade.Family)}\" data-listed=\"{trade.Listed:yyyy-MM-dd}\" data-version=\"{Escaped(trade.Version ?? string.Empty)}\"{App.SinglePageApp.StateMarks(trade.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.NotRecorded } ? EquityBrief.Core.Paper.OrderStatus.NotRecorded : EquityBrief.Core.Paper.OrderStatus.Bought, trade.Status)} data-row-of=\"{OpenNowCounted} {HeldCounted(trade.Family)}\"{(at >= OpenNowFirst ? " data-on-more hidden" : string.Empty)}>"));
            html.Append(StockTd(trade.Ticker, trade.Company));
            html.Append(FormattableString.Invariant($"<td><span class=\"fam-tag\" data-family=\"{Escaped(trade.Family)}\"><span class=\"fam-swatch\" data-family=\"{Escaped(trade.Family)}\"></span>{Escaped(FamilyName(trade.Family))}</span>{(trade.Version is { } version ? FormattableString.Invariant($"<span class=\"row-note\">{Escaped(version.ToLowerInvariant())}</span>") : string.Empty)}{AgainNote(trade.Status?.AgainNote)}</td>"));
            html.Append(MoneyTd(trade.Buy, trade.Bought.ToString("d MMM", Invariant)));
            html.Append(SharesTd(shares) + (shares is { } count ? FormattableString.Invariant($"<td class=\"r num\">${count * trade.Buy:#,0}</td>") : "<td class=\"r\">-</td>"));
            html.Append(trade.Stop is null && trade.Sells is { } sells ? FormattableString.Invariant($"<td colspan=\"2\">{Escaped(sells)}</td>") : MoneyTd(trade.Stop) + TakesProfitTd(trade));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">{(trade.Open?.Fraction is { } fraction ? PaperPercent(fraction) : "<span class=\"degraded\">not read</span>")}</td></tr>"));
        }

        return html.Append("</tbody></table></div>").ToString();
    }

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
                html.Append(FormattableString.Invariant($"<tr data-ticker=\"{Escaped(trade.Ticker)}\" data-listed=\"{trade.Listed:yyyy-MM-dd}\" data-row-of=\"{counted}\">{StockTd(trade.Ticker, trade.Company)}<td>{Escaped(FamilyName(trade.Family))}</td>{MoneyTd(trade.Buy, trade.Bought.ToString("d MMM", Invariant))}{SharesTd(SharesOf(trade))}"));
                html.Append(trade.Closed is { } ended
                    ? MoneyTd(ended.Sale, trade.Ended?.ToString("d MMM", Invariant)) + FormattableString.Invariant($"<td class=\"r\">{Escaped(Capitalised(ended.Ending))}</td><td class=\"r num\">{(ended.Fraction is { } made ? PaperPercent(made) : "<span class=\"degraded\">not read</span>")}</td></tr>")
                    : MoneyTd(trade.Stop) + TakesProfitTd(trade) + FormattableString.Invariant($"<td class=\"r num\">{(trade.Open?.Fraction is { } so ? PaperPercent(so) : "<span class=\"degraded\">not read</span>")}</td></tr>"));
            }

            return html.Append("</tbody></table></div></section>").ToString();
        }

        return Table(OpenTab, "Open", [.. yours.Where(trade => trade.Open is not null).OrderByDescending(trade => trade.Bought).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)])
            + Table(ClosedTab, "Closed", [.. yours.Where(trade => trade.Closed is not null).OrderByDescending(trade => trade.Ended).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)]);
    }
}
