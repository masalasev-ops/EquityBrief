using System.Text;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Web.Marks;

// The operator's own trades on their page: what each cost and came to in dollars and per cent from the shares they recorded, the two
// lists with a total under each, and the two lists' totals added in the line over them.
// see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
public sealed partial class MarkRenderer
{
    public const string SharesNotRecorded = "Shares not recorded";

    public const string NoCostsNoDividends = "Trading costs and dividends are not counted.";

    // Said where a trade was bought after the close the page is drawn at, so nothing of it can be read yet.
    public const string FromItsFirstClose = "from its first close";

    static string OwnShares(decimal shares) => Escaped(OwnTrades.SharesSaid(shares));

    // The press that records how many shares a trade is of, or puts them right.
    static string SharesPress(string ticker, string takenAt, decimal? shares) =>
        Formatted($"<form class=\"card-press\" method=\"post\" action=\"{App.SinglePageApp.SharesPostRoute}{Escaped(ticker)}/{Escaped(takenAt)}\"><label>Shares <input name=\"shares\" inputmode=\"decimal\" value=\"{shares?.ToString(Invariant)}\" required></label> <button type=\"submit\">{(shares is null ? "Record shares" : "Correct shares")}</button></form>");

    // An open trade you took closes by the same press its card draws.
    static string ExitPress(PaperBoughtView trade) =>
        trade.TakenAt is not { } taken
            ? string.Empty
            : Formatted($"<form class=\"card-press\" method=\"post\" action=\"{App.SinglePageApp.ExitPostRoute}{Escaped(trade.Ticker)}/{Escaped(taken)}\"><label>Exit price <input name=\"price\" inputmode=\"decimal\" required></label> <label>on <input name=\"date\" type=\"date\" required></label> <button type=\"submit\">Record exit</button></form>");

    // What a trade cost and came to: at what it sold for, or at the night's close while it is held. None with no shares recorded, and
    // none while the night's close comes before the buy or is not read.
    static OwnMoney? OwnMoneyOf(PaperBoughtView trade, DateOnly night) =>
        trade.Closed is { } ended ? OwnTrades.Money(trade.OwnShares, trade.Buy, ended.Sale)
        : trade.Bought > night ? null
        : OwnTrades.Money(trade.OwnShares, trade.Buy, trade.Open?.Now);

    static string OwnGain(decimal made) => SignedFigure(Statistic.FromPrice(made), 2, Figures.SignedDollars(made));

    static string OwnPercent(OwnMoney money) => money.Cost > 0m ? PaperPercent(Statistic.FromRatio(money.Made / money.Cost)) : string.Empty;

    // Your trades on the page: their money together, then the open ones and the closed ones, each list with its total.
    public static string YourRows(IReadOnlyList<PaperBoughtView> yours, DateOnly night)
    {
        if (yours.Count == 0)
        {
            return string.Empty;
        }

        PaperBoughtView[] held = [.. yours.Where(trade => trade.Open is not null).OrderByDescending(trade => trade.Bought).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)];
        PaperBoughtView[] sold = [.. yours.Where(trade => trade.Closed is not null).OrderByDescending(trade => trade.Ended).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)];

        // What a press on a row answered stands in the line beneath the money.
        return YourMoney(held, sold, night)
            + "<div class=\"account-said\" role=\"status\"></div>"
            + YourList(OpenTab, "Open", held, night)
            + YourList(ClosedTab, "Closed", sold, night);
    }

    // The trades' money together and on each side, and how many trades are in no total and why.
    static string YourMoney(PaperBoughtView[] held, PaperBoughtView[] sold, DateOnly night)
    {
        OwnMoney[] MoneyOn(PaperBoughtView[] trades) => [.. trades.Select(trade => OwnMoneyOf(trade, night)).OfType<OwnMoney>()];

        var open = MoneyOn(held);
        var closed = MoneyOn(sold);
        var all = OwnTrades.Total([.. open, .. closed]);
        PaperBoughtView[] every = [.. held, .. sold];
        var bare = every.Count(trade => trade.OwnShares is null);
        var early = held.Count(trade => trade.OwnShares is not null && trade.Bought > night);
        var unread = every.Length - open.Length - closed.Length - bare - early;
        var html = new StringBuilder(Formatted($"<div class=\"yours-money\" data-own-counted=\"{open.Length + closed.Length}\" data-own-cost=\"{all.Cost.ToString("0.00", Invariant)}\" data-own-worth=\"{all.Worth.ToString("0.00", Invariant)}\" data-own-made=\"{all.Made.ToString("0.00", Invariant)}\">"));

        if (open.Length + closed.Length > 0)
        {
            html.Append(Formatted($"<p><b>Gain or loss in all: {OwnGain(all.Made)}</b>, {OwnPercent(all)}. {Escaped(Many(open.Length + closed.Length, "trade", "trades"))} cost {Figures.Dollars(all.Cost)} and came to {Figures.Dollars(all.Worth)}.</p>"));
            html.Append("<p>");
            html.Append(string.Join(" ", new[]
            {
                closed.Length > 0 ? Formatted($"On {CountedOf(closed.Length, sold.Length)} sold: {OwnGain(OwnTrades.Total(closed).Made)}.") : null,
                open.Length > 0 ? Formatted($"On {CountedOf(open.Length, held.Length)} still open, at the last closing prices: {OwnGain(OwnTrades.Total(open).Made)}.") : null,
            }.OfType<string>()));
            html.Append("</p>");
        }

        html.Append(Formatted($"<p class=\"degraded\">{NoCostsNoDividends}"));
        html.Append(bare > 0 ? Formatted($" {Escaped(Many(bare, "trade has", "trades have"))} no shares recorded and {(bare == 1 ? "is" : "are")} in no dollar total.") : string.Empty);
        html.Append(early > 0 ? Formatted($" {Escaped(Many(early, "trade", "trades"))} bought since the last close {(early == 1 ? "counts from its" : "count from their")} first close.") : string.Empty);
        html.Append(unread > 0 ? Formatted($" The price of {Escaped(Many(unread, "trade", "trades"))} could not be read and {(unread == 1 ? "it is" : "they are")} in no dollar total.") : string.Empty);

        return html.Append("</p></div>").ToString();
    }

    // How many trades a sum of money is of, and out of how many where some are in no dollar total.
    static string CountedOf(int counted, int every) => counted == every ? Formatted($"the {every:#,0}") : Formatted($"{counted:#,0} of the {every:#,0}");

    static string YourList(string name, string words, PaperBoughtView[] rows, DateOnly night)
    {
        var counted = "paper-yours-" + name;
        var closed = name == ClosedTab;
        var html = new StringBuilder(Formatted($"<section class=\"rule-list\" data-list=\"{name}\"><div class=\"rule-list-h\"><h3>{words}</h3><em class=\"count\" data-count-of=\"{counted}\" data-count=\"{rows.Length}\">{rows.Length}</em></div>"));

        if (rows.Length == 0)
        {
            return html.Append(Formatted($"<p class=\"degraded\" data-none-of=\"{counted}\">None.</p></section>")).ToString();
        }

        html.Append(Formatted($"<div class=\"tbl-wrap\"><table class=\"list-table yours-tbl stack\"><thead><tr><th>Stock</th><th>Rule</th><th class=\"r\">You bought</th>{(closed ? "<th class=\"r\">You sold</th>" : string.Empty)}<th class=\"r\">Shares</th><th class=\"r\">Cost</th><th class=\"r\">{(closed ? "Sold for" : "Worth now")}</th><th class=\"r\">Gain or loss</th>{(closed ? "<th class=\"r\">How it ended</th>" : "<th class=\"r\">Stop</th><th class=\"r\">Take profit</th><th class=\"r\">Sold it?</th>")}</tr></thead><tbody>"));

        foreach (var trade in rows)
        {
            html.Append(Formatted($"<tr data-ticker=\"{Escaped(trade.Ticker)}\" data-listed=\"{trade.Listed.ToString("yyyy-MM-dd", Invariant)}\" data-row-of=\"{counted}\" data-own-shares=\"{trade.OwnShares?.ToString(Invariant) ?? "none"}\">"));
            html.Append(StockTd(trade.Ticker, trade.Company));
            html.Append(Labelled("Rule", Formatted($"<td>{Escaped(FamilyName(trade.Family))}</td>")));
            html.Append(Labelled("You bought", MoneyTd(trade.Buy, trade.Bought.ToString("d MMM", Invariant))));
            html.Append(trade.Closed is { } ended ? Labelled("You sold", MoneyTd(ended.Sale, trade.Ended?.ToString("d MMM", Invariant))) : string.Empty);
            html.Append(Labelled("Shares", Formatted($"<td class=\"r num\">{OwnSharesCell(trade)}</td>")));
            html.Append(YourMoneyCells(trade, night, closed));
            html.Append(trade.Closed is { } how
                ? Labelled("How it ended", Formatted($"<td class=\"r\">{(trade.SoldByYou ? "You sold it" : Escaped(Capitalised(how.Said)))}</td>"))
                : Labelled("Stop", MoneyTd(trade.Stop)) + Labelled("Take profit", TakesProfitTd(trade)) + Labelled("Sold it?", Formatted($"<td class=\"r\">{ExitPress(trade)}</td>")));
            html.Append("</tr>");
        }

        return html.Append(YourTotal(rows, night, closed)).Append("</tbody></table></div></section>").ToString();
    }

    // The shares a trade is of with the press that puts them right folded beneath, or that none are recorded with the press that adds them.
    static string OwnSharesCell(PaperBoughtView trade)
    {
        var shown = trade.OwnShares is { } shares ? Formatted($"{shares.ToString(OwnTrades.SharesForm, Invariant)}") : Formatted($"<span class=\"degraded\">{SharesNotRecorded}</span>");

        return trade.TakenAt is { } taken
            ? Formatted($"<div>{shown}<details class=\"yours-fix\"><summary>{(trade.OwnShares is null ? "Add them" : "Correct")}</summary>{SharesPress(trade.Ticker, taken, trade.OwnShares)}</details></div>")
            : shown;
    }

    // What a trade cost, what it came to and the two's difference, its price's move in per cent standing whether its shares are recorded
    // or not.
    static string YourMoneyCells(PaperBoughtView trade, DateOnly night, bool closed)
    {
        var money = OwnMoneyOf(trade, night);
        var early = !closed && trade.Bought > night;
        var moved = early ? null : closed ? trade.Closed!.Fraction : trade.Open?.Fraction;
        var percent = early ? Formatted($"<span class=\"degraded\">{FromItsFirstClose}</span>") : moved is { } fraction ? InPrice(fraction, !closed) : "<span class=\"degraded\">not read</span>";
        var cost = trade.OwnShares is { } shares ? Figures.Dollars(Math.Round(shares * trade.Buy, 2, MidpointRounding.AwayFromZero)) : "-";

        return Labelled("Cost", Formatted($"<td class=\"r num\"{(money is { } paid ? Formatted($" data-own-cost=\"{paid.Cost.ToString("0.00", Invariant)}\"") : string.Empty)}>{cost}</td>"))
            + Labelled(closed ? "Sold for" : "Worth now", money is { } at ? Formatted($"<td class=\"r num\" data-own-worth=\"{at.Worth.ToString("0.00", Invariant)}\">{Figures.Dollars(at.Worth)}</td>") : "<td class=\"r\">-</td>")
            + Labelled("Gain or loss", money is { } own
                ? Formatted($"<td class=\"r num\" data-own-made=\"{own.Made.ToString("0.00", Invariant)}\">{OwnGain(own.Made)}<span class=\"row-note\">{percent}</span></td>")
                : Formatted($"<td class=\"r num\">{percent}</td>"));
    }

    // The list's total, the sum of the rows over it that hold money; none where no row does.
    static string YourTotal(PaperBoughtView[] rows, DateOnly night, bool closed)
    {
        OwnMoney[] counted = [.. rows.Select(trade => OwnMoneyOf(trade, night)).OfType<OwnMoney>()];

        if (counted.Length == 0)
        {
            return string.Empty;
        }

        var total = OwnTrades.Total(counted);
        var words = counted.Length == rows.Length ? "Total" : Formatted($"Total of the {counted.Length:#,0} counted in dollars");

        return Formatted($"<tr class=\"yours-total\" data-total><td colspan=\"{(closed ? 5 : 4)}\">{words}</td>")
            + Labelled("Cost", Formatted($"<td class=\"r num\" data-own-cost=\"{total.Cost.ToString("0.00", Invariant)}\">{Figures.Dollars(total.Cost)}</td>"))
            + Labelled(closed ? "Sold for" : "Worth now", Formatted($"<td class=\"r num\" data-own-worth=\"{total.Worth.ToString("0.00", Invariant)}\">{Figures.Dollars(total.Worth)}</td>"))
            + Labelled("Gain or loss", Formatted($"<td class=\"r num\" data-own-made=\"{total.Made.ToString("0.00", Invariant)}\">{OwnGain(total.Made)}<span class=\"row-note\">{OwnPercent(total)}</span></td>"))
            + Formatted($"<td colspan=\"{(closed ? 1 : 3)}\" class=\"yours-rest\"></td></tr>");
    }

    // A cell with its column's heading on it, which a narrow screen draws beside it in the heading row's place.
    static string Labelled(string heading, string cell) => cell.Insert("<td".Length, Formatted($" data-l=\"{heading}\""));
}
