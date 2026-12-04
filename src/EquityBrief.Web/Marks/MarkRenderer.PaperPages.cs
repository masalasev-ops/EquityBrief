using System.Text;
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
        [.. (page.Traded.GetValueOrDefault(head.Key) ?? []).Concat(page.EarlierTraded.GetValueOrDefault(head.Key) ?? []).Where(trade => trade.Open is not null)];

    // What a card says of the trades its rule holds: every one whatever revision bought it, those an earlier revision bought
    // named by it, "9 open (2 bought under revision 2)".
    public static string TileHeldWords(IReadOnlyList<PaperBoughtView> held)
    {
        var earlier = held.Where(trade => trade.Version is not null).GroupBy(trade => trade.Version!, StringComparer.Ordinal).OrderByDescending(group => group.Key, StringComparer.Ordinal).ToArray();

        return FormattableString.Invariant($"{held.Count} open") + (earlier.Length == 0
            ? string.Empty
            : " (" + string.Join(", ", earlier.Select(group => FormattableString.Invariant($"{group.Count()} bought under {group.Key.ToLowerInvariant()}"))) + ")");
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
                + string.Concat(pickers.Select(one => FormattableString.Invariant($"<a class=\"revision-tile picker-tile\" data-account=\"{Escaped(one.Key)}\" data-open=\"{one.Open}\" data-return=\"{(one.Return is { } held ? held.ToString("R", Invariant) : "none")}\" href=\"{App.SinglePageApp.PickerTradesRoute}?universe={Uri.EscapeDataString(universe)}&amp;account={Uri.EscapeDataString(one.Key)}\"><span class=\"picker-name\">{Escaped(one.Name)}</span><b>{(one.Return is { } made ? PaperPercent(made) : "no return yet")}</b><span>{(one.PaperOnly ? "paper only · " : string.Empty)}{one.Open} open</span><span class=\"tile-open\">Its trades</span></a>")))
                + "</div>";

    // A trade's shares as its account bought them, off its own walk or the one read of the accounts.
    static long? SharesOf(PaperBoughtView trade) => trade.Shares ?? trade.Status?.Shares;

    static string SharesTd(long? shares) =>
        shares is { } held ? FormattableString.Invariant($"<td class=\"r num\" data-shares=\"{held}\">{held:#,0}</td>") : "<td class=\"r\">-</td>";

    // What a trade's shares would lose were it sold at its stop from the price it paid.
    static string AtRiskTd(long? shares, decimal paid, decimal? stop) =>
        shares is { } held && stop is { } under && paid > under ? FormattableString.Invariant($"<td class=\"r num\">${held * (paid - under):#,0}</td>") : "<td class=\"r\">-</td>";

    // Every trade open now across the rules, newest first: the stock, its rule and the earlier revision that bought it where one
    // did, what it paid and when, its shares and what they cost, its stop and take-profit or how its rule sells it, and how it
    // stands.
    public static string OpenNow(PaperPageView page)
    {
        var held = page.Accounts.Where(account => account.Head)
            .SelectMany(head => HeldNow(page, head).Select(trade => page.Statuses is { } statuses ? trade with { Status = statuses.OfFamily(head.Family, trade.Ticker, trade.Listed) } : trade))
            .OrderByDescending(trade => trade.Bought)
            .ThenBy(trade => SetupFamilies.OrderOf(trade.Family))
            .ThenBy(trade => trade.Ticker, StringComparer.Ordinal)
            .ToArray();

        if (held.Length == 0)
        {
            return FormattableString.Invariant($"<p class=\"degraded\" data-none-of=\"{OpenNowCounted}\">No rule holds a trade tonight.</p>");
        }

        var html = new StringBuilder(FormattableString.Invariant($"<p class=\"list-count\" data-count-of=\"{OpenNowCounted}\" data-count=\"{held.Length}\" data-count-shown=\"{held.Length}\">Showing {held.Length} of {held.Length} {(held.Length == 1 ? "trade" : "trades")}, newest first.</p>"));

        html.Append("<div class=\"tbl-wrap\"><table class=\"list-table open-now\"><thead><tr><th>Stock</th><th>Rule</th><th class=\"r\">Bought</th><th class=\"r\">Shares</th><th class=\"r\">Cost</th><th class=\"r\">Stop</th><th class=\"r\">Take profit</th><th class=\"r\">So far</th></tr></thead><tbody>");

        foreach (var trade in held)
        {
            var shares = SharesOf(trade);

            html.Append(FormattableString.Invariant($"<tr class=\"held-now\" data-ticker=\"{Escaped(trade.Ticker)}\" data-family=\"{Escaped(trade.Family)}\" data-listed=\"{trade.Listed:yyyy-MM-dd}\" data-version=\"{Escaped(trade.Version ?? string.Empty)}\"{App.SinglePageApp.StateMarks(trade.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.NotRecorded } ? EquityBrief.Core.Paper.OrderStatus.NotRecorded : EquityBrief.Core.Paper.OrderStatus.Bought, trade.Status)} data-row-of=\"{OpenNowCounted}\">"));
            html.Append(StockTd(trade.Ticker, trade.Company));
            html.Append(FormattableString.Invariant($"<td><span class=\"fam-tag\" data-family=\"{Escaped(trade.Family)}\"><span class=\"fam-swatch\" data-family=\"{Escaped(trade.Family)}\"></span>{Escaped(FamilyName(trade.Family))}</span>{(trade.Version is { } version ? FormattableString.Invariant($"<span class=\"row-note\">{Escaped(version.ToLowerInvariant())}</span>") : string.Empty)}</td>"));
            html.Append(MoneyTd(trade.Buy, trade.Bought.ToString("d MMM", Invariant)));
            html.Append(SharesTd(shares));
            html.Append(shares is { } count ? FormattableString.Invariant($"<td class=\"r num\">${count * trade.Buy:#,0}</td>") : "<td class=\"r\">-</td>");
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
