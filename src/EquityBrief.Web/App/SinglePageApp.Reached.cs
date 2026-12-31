using System.Globalization;
using System.Text;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// One order or trade on Reached today: what it watched, who placed it, the stock and its company, the night that picked it,
// the session a trade was bought on, its price, the day's low, high or delayed price that reached it or stands under it,
// the check that first saw it, and whether a live rule placed it, whose plan it links to.
public sealed record ReachedRowView(string Kind, string Who, string Ticker, string? Company, DateOnly Listed, DateOnly? HeldSince, decimal Price, decimal? Seen, TimeOnly Slot, bool Rule)
{
    // The key a page remembers a row by, so its light glows only the first time it is drawn lit.
    public string Key => FormattableString.Invariant($"{Kind}|{Who}|{Ticker}|{Listed:yyyy-MM-dd}");

    // A ranged buy's floor on its first session, the day's open, the delayed price when the check read it, and what an order
    // placed before the open paid, none where it opened under its floor.
    public decimal? Floor { get; init; }

    public decimal? Open { get; init; }

    public decimal? AtCheck { get; init; }

    public decimal? FilledAt { get; init; }

    // What the night recorded for it once it has written the day, none before; and whether the picker or the trained partner
    // placed it, whose trades are on their own page.
    public ReachRecord? Recorded { get; init; }

    public bool Account { get; init; }

    // A trade's shares and money as the newest night the account recorded left it, which the row states until the night has
    // written the day and its Recorded column states them.
    // see: Each rule's account states its cash in its header, and Reached today states an open trade's shares before the night writes the day
    public string? Holding { get; init; }

    // Whether its open, its day's low or high and what it paid were read from the day's bar and the night's fill, once the night
    // has written the day, or from the delayed quote before it.
    public bool FromBar { get; init; }

    // The day's close a trade's exit is decided on, none while the session still trades.
    public decimal? Close { get; init; }

    // The trading day the checks read, which a take-profit reached and held on through the close names.
    public DateOnly? Day { get; init; }

    // What the day's reads found of an order's news, none for a trade and none before a morning's read stopped any buy.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public Core.OrderNews.OrderNewsSaid? News { get; init; }

    // What the close decided for an open trade watched at its take-profit or its stop, none for a buy and before the close; a
    // take-profit the day's high reached that the close stood under says what a sell order at a broker would have done. A trade
    // the night recorded sold that day was not held after its open, so the day's close decides nothing for it.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
    public string? ClosedWords => Close is not { } closed || HeldSince is null || Recorded is { Sold: true }
        ? null
        : AtThatClose ? SoldAtTheCloseWords(closed)
        : Kind switch
        {
            ReachChecks.TakeProfit => closed >= Price
                ? $"Closed at ${Figures.Price(closed)}, at or over it: sells at tomorrow's open"
                : HeldOn(closed),
            ReachChecks.Stop => closed < Price
                ? $"Closed at ${Figures.Price(closed)}, under it: sells at tomorrow's open"
                : $"Closed at ${Figures.Price(closed)}, at or over its stop: still held",
            _ => null,
        };

    // A take-profit the day's high reached that the close stood under, whoever holds the trade: the close, then what a sell order
    // at a broker would have done that day and that the account still holds.
    // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
    string HeldOn(decimal closed) =>
        Day is { } day
            ? $"Closed at ${Figures.Price(closed)}. " + EquityBrief.Core.Paper.TakeProfitDue.BrokerWords(Price, day)
            : $"Closed at ${Figures.Price(closed)}, under its take-profit: still held";

    // What the row says before the close decides it.
    public const string BeforeTheClose = "Not closed yet: the close decides";

    // The one line a stock's page and Accounts state for an open trade a check saw past its take-profit or under its stop, until
    // the night records what the close decided.
    // see: A take-profit or stop a check saw is stated on the stock's page and on Accounts as on Reached today until the night records it
    public string? TradeWords => Kind switch
    {
        ReachChecks.TakeProfit => $"Rose past its take-profit at the {ReachChecks.Words(Slot)} check · ${Figures.Price(Price)} · " + (ClosedWords ?? (AtThatClose ? "sells only at a close at or above it, at that close" : "sells only after a close at or above it, at the next open")),
        ReachChecks.Stop => $"Fell under its stop at the {ReachChecks.Words(Slot)} check · ${Figures.Price(Price)} · " + (ClosedWords ?? (AtThatClose ? "sells only at a close below it, at that close" : "sells only after a close below it, at the next open")),
        _ => null,
    };

    // A holding its book sells at the close of the day past its stop or its take-profit and never at the next open, by the night it was
    // listed on.
    // see: A fill check watches a book's holding at its stop and its take-profit, and Reached today says it sells at that close
    public bool AtThatClose => EquityBrief.Core.Paper.HowItSells.WhoAtThatClose(Who, Listed);

    string? SoldAtTheCloseWords(decimal closed) => Kind switch
    {
        ReachChecks.TakeProfit => closed >= Price
            ? $"Closed at ${Figures.Price(closed)}, at or over it: sells at that close"
            : HeldOn(closed),
        ReachChecks.Stop => closed < Price
            ? $"Closed at ${Figures.Price(closed)}, under it: sells at that close"
            : $"Closed at ${Figures.Price(closed)}, at or over its stop: still held",
        _ => null,
    };
}

// Reached today on one index: the New York day, whether the exchange trades it, the newest night the store holds, the newest
// check of the day and the next check, how many orders and trades the newest check read, and the four groups.
public sealed record ReachedView(
    DateOnly Day,
    bool Session,
    DateOnly? Newest,
    TimeOnly? Last,
    (DateOnly Day, TimeOnly Slot) Next,
    int Orders,
    int Trades,
    IReadOnlyList<ReachedRowView> Buys,
    IReadOnlyList<ReachedRowView> TakeProfits,
    IReadOnlyList<ReachedRowView> Below,
    IReadOnlyList<ReachedRowView> NotYet)
{
    // The ranged buys that opened under their floor on their first session: no trade, a group of their own.
    public IReadOnlyList<ReachedRowView> Outside { get; init; } = [];

    // The buys whose price was reached on a morning the news kept their account from buying: a group of their own.
    public IReadOnlyList<ReachedRowView> HeldBack { get; init; } = [];

    // The night's run has written the day, so each row shows what it recorded; the rows stay.
    public bool Written => Newest is { } newest && newest >= Day;

    // The New York day it is; whether the day shown is the current day, the newest any check read; the first day any check
    // read; and the trading days the picker offers.
    public DateOnly? Today { get; init; }

    public bool Current { get; init; } = true;

    public DateOnly? First { get; init; }

    public IReadOnlyList<DateOnly> Days { get; init; } = [];

    // Whether the heading names the day: once the night has written it, or on any day but today.
    public bool Named => Written || (Today is { } today && Day != today);

    // The stocks that reached their price today, a buy price, bought or held back, or a take-profit, each once.
    public int Reached => Buys.Concat(HeldBack).Concat(TakeProfits).Select(row => row.Ticker).Distinct(StringComparer.Ordinal).Count();
}

// A page of its own under the latest ideas for every stock that reached its price
// during the session, drawn to their approved mockup: the last and the next check and how many orders and trades were read,
// then a group for each state with its count, each row with its light and a link to its plan or trade; the group of those not
// reached closed until clicked. The night's run stays the record of every fill and sale. A day's rows stay until the next
// trading day's first check, and once the night has written the day each row says what it recorded; a picker at the top
// opens any earlier trading day as its checks saw it, the day in the page's address.
// see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
public sealed partial class SinglePageApp
{
    public const string ReachedTitle = "Reached today";

    public const string NothingYet = "Nothing reached its price yet today.";

    // The address key naming the day shown, and the line in place of the last check's once the night has written the day.
    public const string ReachedDayKey = "day";

    public const string RecordedLine = "Recorded by the night's run.";

    // see: Reached today says which check saw a price reached and what an order placed before the open paid beside the price at the check
    public const string CheckSees = "A check sees the day's low and high so far, not the time they happened.";

    public static string TwoPrices(DateOnly day) => $"Order filled at is what an order placed before the open paid, and what the paper accounts record. Price at the check is what the stock traded at when the check read it. The accounts sell only at the next open after a close past the stop or the take-profit; {EquityBrief.Core.Paper.HowItSells.ThoseAtThatClose(day)} sell at that close.";

    public const string FilledHeading = "Order filled at";

    // A buy's own fill, its heading covering one the account bought and one it did not, and each cell saying which it is.
    // see: Reached today says what an order the account did not buy would have filled at, and its lights are the height of the capitals beside them
    public const string FillHeading = "Fill price";

    public const string WouldHaveFilled = "Would have filled at";

    public const string AtCheckHeading = "Price at the check";

    // Where a row's open, its day's low or high and what it paid were read from, said at the end of its small line.
    // see: Once the night has written the day every figure Reached today draws for a row is read from the day's bar and the night's fill
    public const string FromQuoteWords = " · from the delayed quote";

    public const string FromBarWords = " · from the day's bar";

    public const string SeenByHeading = "Seen by";

    public const string OutsideTitle = "Opened outside its range";

    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public const string HeldBackTitle = "Reached its price, held back by the news";

    public const string HeldBackMeaning = "The day's low came down to the buy price, and that morning's read of its news, its industry's, its filings and its results date kept the account from buying. Each order is read again every trading morning until its last day.";

    public const string SoldOnStopTitle = "Sold on its stop";

    // The accounts the day's rows belong to, the rules first, the AI stock picker's next, then each other in its order.
    static IReadOnlyList<string> AccountsOf(ReachedView view)
    {
        var named = view.Buys.Concat(view.HeldBack).Concat(view.Outside).Concat(view.TakeProfits).Concat(view.Below).Select(row => Core.Paper.OrderChanges.AccountOf(row.Who)).Distinct(StringComparer.Ordinal).ToArray();

        return
        [
            .. new[] { Core.Paper.OrderChanges.RulesHeading, Core.Paper.OrderChanges.PickerHeading }.Where(named.Contains),
            .. named.Where(account => account is not (Core.Paper.OrderChanges.RulesHeading or Core.Paper.OrderChanges.PickerHeading)).OrderBy(account => account == Core.Paper.OrderChanges.PartnerHeading ? 0 : 1).ThenBy(account => account, StringComparer.Ordinal),
        ];
    }

    public const string OutsideWords = "No trade: it opened under its floor";

    public static string NextWords((DateOnly Day, TimeOnly Slot) next, DateOnly today) =>
        next.Day == today
            ? ReachChecks.Words(next.Slot)
            : next.Day.ToString("d MMM", CultureInfo.InvariantCulture) + " at " + ReachChecks.Words(next.Slot) + " ET";

    public static string ClosedWords((DateOnly Day, TimeOnly Slot) next) =>
        "The market is closed today; the next check is " + next.Day.ToString("d MMM", CultureInfo.InvariantCulture) + " at " + ReachChecks.Words(next.Slot) + " ET.";

    // Home's one line under the night's summary, none where nothing reached its price today.
    public static string HomeReachedLine(ReachedView? view, UniverseChoice reading) =>
        view is { Session: true, Named: false, Reached: > 0 } shown
            ? Invariant($"<p class=\"home-reached\" data-reached=\"{shown.Reached}\"><i class=\"lamp\" style=\"--d:12px\" aria-hidden=\"true\"></i>{shown.Reached} {(shown.Reached == 1 ? "stock" : "stocks")} reached {(shown.Reached == 1 ? "its" : "their")} price today. <a href=\"{ReachedRoute}?{Universes.Query}={reading.Word}\">See Reached today</a></p>")
            : string.Empty;

    // Home's one line naming the decision due at the monthly run, from two weeks before it until it is decided; the
    // decision is pressed on the case for promotion, whose press that run enables.
    // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
    public static string HomeDueLine(DateOnly? today, bool decided = false) =>
        today is { } day && EquityBrief.Core.Paper.TakeProfitDue.OnHome(day, decided)
            ? Invariant($"<p class=\"home-due\" data-due=\"{EquityBrief.Core.Paper.TakeProfitDue.DecidedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\">{Escaped(EquityBrief.Core.Paper.TakeProfitDue.HomeLine)} <a href=\"{CaseRoute}?{OpensAtKey}={TakeProfitDueAt}\">See the case.</a></p>")
            : string.Empty;

    static string Short(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    static string Long(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    // The index's part of an address on the page.
    static string IndexPart(UniverseChoice chosen, char joined) =>
        joined + Universes.Query + "=" + chosen.Word;

    // The address of a day on the page, the current day's being the page's own.
    public static string ReachedDayRoute(DateOnly? day, UniverseChoice chosen) =>
        day is { } shown
            ? ReachedRoute + "?" + ReachedDayKey + "=" + Cards.Day(shown) + IndexPart(chosen, '&')
            : ReachedRoute + IndexPart(chosen, '?');

    public string ReachedRegion(ReachedView view, UniverseChoice chosen, string selector = "")
    {
        var html = new StringBuilder();
        var day = Short(view.Day);

        html.Append(Invariant($"<section class=\"reached\" data-index=\"{Escaped(chosen.Code)}\" data-day=\"{view.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\" data-reached=\"{view.Reached}\" data-written=\"{(view.Written ? "true" : "false")}\" data-current=\"{(view.Current ? "true" : "false")}\" data-reached-days=\"{view.Days.Count}\">"));

        // The picker at the top, in the date line: the trading day before and after, and a calendar of the days offered, the
        // current day's link the page's own.
        html.Append(Cards.Masthead(
            ReachedTitle + ": " + chosen.Titled,
            $"<span class=\"m-screen\">{ReachedTitle}: {Escaped(chosen.Titled)}</span>",
            "<span class=\"asof-words\">The session's checks, from delayed quotes</span>" + Cards.NightPicker(view.Day, view.Days, ReachedRoute + "?" + ReachedDayKey + "=", ReachedDayRoute(null, chosen), IndexPart(chosen, '&'), "trading day", kept: true)));
        html.Append(selector);
        html.Append(Invariant($"<h1 class=\"rt-h\">{(view.Named ? "Reached on " + day : ReachedTitle)}</h1>"));
        html.Append(Invariant($"<p class=\"rt-sees\" data-reached-sees>{Escaped(CheckSees)}</p>"));
        html.Append(Invariant($"<p class=\"lede\">Every stock that reached its price during {(view.Named ? "the session of " + day : "today's session")}, on the {Escaped(chosen.Name)}. Checked at 10 am, 3 pm and 4:30 pm ET, from quotes delayed about 15 minutes. The evening run stays the record of what was bought and sold.</p>"));

        // On a day before a strategy's running settings began the page says so once, and counts the settings running now alone.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        var newer = MarkRenderer.NewSettingsLine(chosen.Code, view.Day);

        html.Append(newer);

        if (view.Last is not { } last)
        {
            var (state, words) =
                view.First is { } began && view.Day < began ? ("before", "Checks began on " + Long(began) + ".")
                : view.Today is { } today && view.Day == today && view.Session ? ("waiting", "No check has run yet today; the first is at " + NextWords(view.Next, view.Day) + ".")
                : view.First is null && view.Current && !view.Session ? ("closed", ClosedWords(view.Next))
                : ("none-ran", "No checks ran on " + Long(view.Day) + ".");

            html.Append(Invariant($"<p class=\"rt-none\" data-reached-state=\"{state}\">{Escaped(words)}</p></section>"));

            return html.ToString();
        }

        if (view.Written)
        {
            html.Append(Invariant($"<div class=\"rt-status\" data-reached-state=\"written\"><i class=\"lamp off\" style=\"--d:{RowLight}\" aria-hidden=\"true\"></i><span>{RecordedLine}{(view.Current ? " The next check is " + Short(view.Next.Day) + " at " + ReachChecks.Words(view.Next.Slot) + " ET." : string.Empty)}</span></div>"));
        }
        else
        {
            html.Append(Invariant($"<div class=\"rt-status\"><i class=\"lamp\" style=\"--d:{RowLight}\" aria-hidden=\"true\"></i><span>Last checked at <b>{ReachChecks.Words(last)}</b>{(view.Current && view.Next.Day == view.Day ? " · next check at " + ReachChecks.Words(view.Next.Slot) : string.Empty)} · {view.Orders} waiting {(view.Orders == 1 ? "order" : "orders")} and {view.Trades} open {(view.Trades == 1 ? "trade" : "trades")} checked</span></div>"));
        }

        if (view.Buys.Count + view.HeldBack.Count + view.TakeProfits.Count + view.Below.Count + view.Outside.Count == 0)
        {
            html.Append(Invariant($"<p class=\"rt-none\" data-reached-state=\"none\">{(view.Named ? (newer.Length == 0 ? "Nothing" : "Nothing the settings running now placed") + " reached its price on " + day + "." : NothingYet)} Last checked at {ReachChecks.Words(last)}.</p>"));
        }

        var written = view.Written;

        // Each account in a section of its own, the rules first, each with its own states.
        // see: The order changes and Reached today draw each account in a section of its own, the rules first
        foreach (var account in AccountsOf(view))
        {
            bool Of(ReachedRowView row) => Core.Paper.OrderChanges.AccountOf(row.Who) == account;

            ReachedRowView[] buys = [.. view.Buys.Where(Of)];
            ReachedRowView[] heldBack = [.. view.HeldBack.Where(Of)];
            ReachedRowView[] outside = [.. view.Outside.Where(Of)];
            ReachedRowView[] takeProfits = [.. view.TakeProfits.Where(Of)];

            // A trade under its stop that the night sold stands in a group of its own, sold and never still below.
            // see: A trade the night sold is drawn as sold on every page and never as below its stop
            ReachedRowView[] soldOnStop = [.. view.Below.Where(Of).Where(row => row.Recorded is { Sold: true })];
            ReachedRowView[] below = [.. view.Below.Where(Of).Where(row => row.Recorded is not { Sold: true })];

            if (buys.Length + heldBack.Length + outside.Length + takeProfits.Length + soldOnStop.Length + below.Length == 0)
            {
                continue;
            }

            html.Append(Invariant($"<h2 class=\"rt-acct\" data-account=\"{Escaped(account)}\">{Escaped(Core.Paper.OrderChanges.AsDrawn(account).Replace("'s orders", "'s", StringComparison.Ordinal).Replace("' orders", "'", StringComparison.Ordinal))}</h2>"));

            if (buys.Length > 0)
            {
                html.Append(Group("buy", "lamp", string.Empty, "Reached its buy price", "The day's low came down to the buy price. An order placed before the open would have filled.", buys.Length, buys.Length == 1 ? "stock" : "stocks",
                    ["Stock", "Picked", FillHeading, AtCheckHeading, SeenByHeading], buys, chosen, row => Picked(row, chosen), row => BuyWords(row, "day low"), "See the plan", written, fill: FillWords));
            }

            if (heldBack.Length > 0)
            {
                html.Append(Group("held-back", "lamp amber", " warnline", HeldBackTitle, HeldBackMeaning, heldBack.Length, heldBack.Length == 1 ? "stock" : "stocks",
                    ["Stock", "Picked", FillHeading, AtCheckHeading, SeenByHeading], heldBack, chosen, row => Picked(row, chosen), row => BuyWords(row, "day low"), "See the plan", written, unbought: view.Named ? "Not bought that day" : "Not bought today"));
            }

            if (outside.Length > 0)
            {
                html.Append(Group(ReachChecks.Outside, "lamp off", string.Empty, OutsideTitle, OutsideWords + ", so an order placed before the open bought nothing.", outside.Length, outside.Length == 1 ? "stock" : "stocks",
                    ["Stock", "Picked", "Opened at", AtCheckHeading, SeenByHeading], outside, chosen, row => Picked(row, chosen), row => BuyWords(row, "day low"), "See the plan", written, opened: true));
            }

            if (takeProfits.Length > 0)
            {
                html.Append(Group("take-profit", "lamp", string.Empty, "Reached its take-profit", TakeProfitMeaning(view.Day), takeProfits.Length, takeProfits.Length == 1 ? "trade" : "trades",
                    ["Stock", "Held since", "Take-profit", AtCheckHeading, SeenByHeading, AtTheCloseHeading], takeProfits, chosen, row => Held(row, chosen), row => PriceWords("Day high", row, null, row.Seen), "See the trade", written, exit: true));
            }

            if (soldOnStop.Length > 0)
            {
                html.Append(Group("sold-on-stop", "lamp off", string.Empty, SoldOnStopTitle, "Closed under its stop, and the night's run sold it.", soldOnStop.Length, soldOnStop.Length == 1 ? "trade" : "trades",
                    ["Stock", "Held since", FilledHeading, AtCheckHeading, SeenByHeading], soldOnStop, chosen, row => Held(row, chosen), row => PriceWords("Stop", row, null), "See the trade", written));
            }

            if (below.Length > 0)
            {
                html.Append(Group("stop", "lamp amber", " warnline", "Below its stop now", StopMeaning(view.Day), below.Length, below.Length == 1 ? "trade" : "trades",
                    ["Stock", "Held since", "Stop", AtCheckHeading, SeenByHeading, AtTheCloseHeading], below, chosen, row => Held(row, chosen), _ => "Sells only after a close below it", "See the trade", written, exit: true));
            }
        }

        html.Append(Invariant($"<p class=\"rt-two\" data-reached-two>{Escaped(TwoPrices(view.Day))}</p>"));

        // Everything else checked that day, closed until clicked.
        html.Append(Invariant($"<details class=\"grp quiet\" data-group=\"not-yet\"><summary class=\"gh\"><i class=\"lamp off\" style=\"--d:{GroupLight}\" aria-hidden=\"true\"></i><div><b>Not reached yet</b><span>Everything else checked {(view.Named ? "on " + day : "today")}, still away from its price. Opens on a click.</span></div><em>{view.NotYet.Count} not reached</em></summary>"));

        if (view.NotYet.Count > 0)
        {
            html.Append(Invariant($"<div class=\"tbl-wrap\"><table class=\"rt\"><thead><tr><th></th><th>Stock</th><th>Picked or held</th><th>Watching</th><th>Price</th>{(written ? "<th>" + ReachRecords.Heading + "</th>" : string.Empty)}</tr></thead><tbody>"));

            foreach (var row in view.NotYet)
            {
                html.Append(Invariant($"<tr data-ticker=\"{Escaped(row.Ticker)}\"><td></td><td>{Stock(row, "lamp off")}</td><td>{Escaped(row.HeldSince is null ? Picked(row, chosen) : Held(row, chosen))}{HoldingWords(row)}</td><td>{Escaped(Watching(row.Kind))}</td><td class=\"num\">${Figures.Price(row.Price)}</td>{(written ? RecordedCell(row, chosen) : string.Empty)}</tr>"));
                html.Append(NewsRow(row, written ? 5 : 4));
            }

            html.Append("</tbody></table></div>");
        }

        html.Append("</details></section>");

        return html.ToString();
    }

    // What the account recorded for a row, as the one read of each order's state answers it: a buy or a sale linking to its
    // trade, an order not bought by the account's reason, one still waiting, a trade still open, or not recorded yet while the
    // night writes; and where the account read it otherwise than the checks, the words saying so.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    static string RecordedCell(ReachedRowView row, UniverseChoice chosen)
    {
        if (row.Recorded is not { } recorded)
        {
            return Invariant($"<td class=\"rt-rec\" data-recorded=\"none\">{NoFigure}</td>");
        }

        var state = recorded.Recorded;
        var words = recorded.Price is not null
            ? Invariant($"<a href=\"{Escaped(TradeLink(row, chosen))}\">{Escaped(recorded.Words)}</a>")
            : Escaped(recorded.Words);
        var otherwise = recorded.Otherwise is { } said ? Invariant($"<small class=\"rt-differs\" data-differs>{Escaped(said)}</small>") : string.Empty;

        return Invariant($"<td class=\"rt-rec\" data-recorded=\"{state}\" data-state=\"{Escaped(DrawnState(recorded))}\" data-key=\"{Escaped(StateKey(row.Who, row.Ticker, row.Listed))}\">{words}{otherwise}</td>");
    }

    // A trade the night recorded opens Paper trading's last five trading days on the index, and one of an account of the AI stock
    // picker's page its own row in that account.
    // see: A trade's link opens the page of the account that holds it, at that trade
    static string TradeLink(ReachedRowView row, UniverseChoice chosen) =>
        row.Account
            ? PickersTrade(chosen.Word, row.Who, row.Ticker, row.Listed)
            : new PaperLink(chosen.Word) { Tab = MarkRenderer.RecentTab }.Href;

    static string Watching(string kind) => kind switch
    {
        ReachChecks.TakeProfit => "its take-profit",
        ReachChecks.Stop => "its stop",
        _ => "its buy price",
    };

    // A buy's own prices in the row's small line: its buy price, or a ranged buy's range on its first session, and the day's
    // low that reached it.
    static string BuyWords(ReachedRowView row, string seen) =>
        (row.Floor is { } floor ? $"Buys ${Figures.Price(floor)} to ${Figures.Price(row.Price)}" : $"Buy price ${Figures.Price(row.Price)}")
        + (row.Seen is { } at ? $" · {seen} ${Figures.Price(at)}" : string.Empty);

    static string PriceWords(string named, ReachedRowView row, string? seen, decimal? shown = null) =>
        shown is { } figure
            ? $"{named} ${Figures.Price(figure)}"
            : $"{named} ${Figures.Price(row.Price)}" + (seen is not null && row.Seen is { } at ? $" · {seen} ${Figures.Price(at)}" : string.Empty);

    // What the take-profit and stop groups say: an exit sells only on a close past it, at the next open, and at that close for the
    // accounts that sell there on the day drawn.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    // see: A fill check watches a book's holding at its stop and its take-profit, and Reached today says it sells at that close
    public static string TakeProfitMeaning(DateOnly day) => $"Rose past its take-profit during the day. The account sells only after a close at or above it, at the next open; {EquityBrief.Core.Paper.HowItSells.ThoseAtThatClose(day)} sell at that close.";

    public static string StopMeaning(DateOnly day) => $"Fell under its stop during the day. The account sells only after a close below it, at the next open; {EquityBrief.Core.Paper.HowItSells.ThoseAtThatClose(day)} sell at that close.";

    public const string AtTheCloseHeading = "At the close";

    static string Dollars(decimal? price) => price is { } held ? "$" + Figures.Price(held) : NoFigure;

    // An order's news in a row of its own beneath the order's, under every column but the light's.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    static string NewsRow(ReachedRowView row, int columns) =>
        row.News is { } news ? Invariant($"<tr class=\"rt-news\" data-news-of=\"{Escaped(row.Ticker)}\"><td></td><td colspan=\"{columns}\">{OrderNewsLine.Drawn(news)}</td></tr>") : string.Empty;

    string Group(string key, string lamp, string tone, string title, string meaning, int count, string unit, IReadOnlyList<string> headings, IReadOnlyList<ReachedRowView> rows, UniverseChoice chosen, Func<ReachedRowView, string> when, Func<ReachedRowView, string> small, string go, bool written, bool opened = false, Func<ReachedRowView, string>? fill = null, bool exit = false, string? unbought = null)
    {
        var html = new StringBuilder();

        html.Append(Invariant($"<section class=\"grp{tone}\" data-group=\"{key}\"><div class=\"gh\"><i class=\"{lamp}\" style=\"--d:{GroupLight}\" aria-hidden=\"true\"></i><div><b>{Escaped(title)}</b><span>{Escaped(meaning)}</span></div><em>{count} {unit}</em></div>"));
        html.Append("<div class=\"tbl-wrap\"><table class=\"rt\"><thead><tr><th></th>");

        foreach (var heading in written ? headings.Append(ReachRecords.Heading) : headings)
        {
            html.Append(Invariant($"<th>{Escaped(heading)}</th>"));
        }

        html.Append("<th></th></tr></thead><tbody>");

        foreach (var row in rows)
        {
            html.Append(Invariant($"<tr data-ticker=\"{Escaped(row.Ticker)}\" data-key=\"{Escaped(row.Key)}\"><td></td><td>{Stock(row, lamp)}</td><td>{Escaped(when(row))}{HoldingWords(row)}</td>"));
            html.Append(exit
                ? Invariant($"<td class=\"num\" data-exit=\"{Figures.Price(row.Price)}\" data-from=\"{(row.FromBar ? "bar" : "quote")}\">{Dollars(row.Price)}<small>{Escaped(small(row) + (row.FromBar ? FromBarWords : FromQuoteWords))}</small><small class=\"rt-at-phone\">{Escaped(AtCheckHeading)} {Dollars(row.AtCheck)}</small></td><td class=\"num\" data-at-check>{Dollars(row.AtCheck)}</td><td>{Escaped(ReachChecks.SeenBy(row.Slot))}</td><td data-at-close=\"{(row.Close is { } closed ? Figures.Price(closed) : "none")}\">{Escaped(row.ClosedWords ?? ReachedRowView.BeforeTheClose)}</td>")
                : Invariant($"<td class=\"num\" data-filled=\"{(unbought is null && row.FilledAt is { } paid ? Figures.Price(paid) : "none")}\" data-from=\"{(row.FromBar ? "bar" : "quote")}\"{(fill is not null && row.FilledAt is not null ? Invariant($" data-fill-words>{Escaped(fill(row))} ") : ">")}{unbought ?? Dollars(opened ? row.Open : row.FilledAt)}<small>{Escaped(small(row) + (row.FromBar ? FromBarWords : FromQuoteWords))}</small><small class=\"rt-at-phone\">{Escaped(AtCheckHeading)} {Dollars(row.AtCheck)}</small></td><td class=\"num\" data-at-check>{Dollars(row.AtCheck)}</td><td>{Escaped(ReachChecks.SeenBy(row.Slot))}</td>"));
            html.Append(written ? RecordedCell(row, chosen) : string.Empty);
            html.Append(Invariant($"<td><a href=\"{Escaped(LinkOf(row, chosen))}\">{go}</a></td></tr>"));
            html.Append(NewsRow(row, headings.Count + (written ? 2 : 1)));
        }

        html.Append("</tbody></table></div></section>");

        return html.ToString();
    }

    // The height of a row's capital letters and of a group's heading's.
    const string RowLight = "11px";

    const string GroupLight = "13px";

    // What a buy's fill was: the account's own, or, where the night recorded that the account did not buy it, what an order placed
    // before the open would have paid.
    static string FillWords(ReachedRowView row) =>
        row.Recorded is { Price: null } recorded && recorded.Status != Core.Paper.OrderStatus.NotRecorded ? WouldHaveFilled : FilledHeading;

    // The stock's name with its light beside it, the light's centre on the name's own line however many lines the row holds.
    static string Stock(ReachedRowView row, string lamp) =>
        Invariant($"<b><i class=\"{lamp}\" style=\"--d:{RowLight}\" aria-hidden=\"true\"></i>{Escaped(row.Ticker)}</b>{Marks.CompanyName.Drawn(row.Company, tag: "small")}");

    // Who placed it in the page's words: its setup without the index the page already names, or the AI stock picker or the
    // trained partner named as such.
    static string WhoWords(string who, UniverseChoice chosen)
    {
        var bare = who.Replace(" on the " + chosen.Name, string.Empty, StringComparison.Ordinal);

        return bare.Length == 0 ? who : char.ToUpperInvariant(bare[0]) + bare[1..];
    }

    static string Picked(ReachedRowView row, UniverseChoice chosen) =>
        row.Listed.ToString("d MMM", CultureInfo.InvariantCulture) + " · " + WhoWords(row.Who, chosen);

    static string Held(ReachedRowView row, UniverseChoice chosen) =>
        (row.HeldSince ?? row.Listed).ToString("d MMM", CultureInfo.InvariantCulture) + " · " + WhoWords(row.Who, chosen);

    // An open trade's shares and money beneath when it was bought, which the read gives until the night has written the day and
    // the Recorded column states them.
    static string HoldingWords(ReachedRowView row) =>
        row.Holding is { } held ? Invariant($"<small class=\"rt-holding\" data-holding>{Escaped(held)}</small>") : string.Empty;

    // A live rule's order opens its plan, one of an account of the AI stock picker's page the night that account picked it, and a
    // trade its stock's own page.
    // see: A trade's link opens the page of the account that holds it, at that trade
    static string LinkOf(ReachedRowView row, UniverseChoice chosen) =>
        row.HeldSince is not null ? MarkRenderer.WithQuery(MarkRenderer.ChartOf(row.Ticker), MarkRenderer.PlanKey, Core.Paper.OrderStatuses.PlanWord(row.Who, row.Listed))
        : row.Rule ? MarkRenderer.PlanHref(row.Ticker, chosen.Word)
        : PickersNight(chosen.Word, row.Who, row.Ticker, row.Listed);
}
