using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Verdicts;

namespace EquityBrief.Web.Marks;

// The shared account's parts: what it made and where its money is, beside the fund; which strategy its trades came from; what it holds,
// each between its stop and its take-profit; what waits; what it sold; and what it passed over, for want of cash or because it held the
// stock. Every figure is marked with what it is, so the sweep holds each total to the rows beneath it.
// see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
public sealed partial class MarkRenderer
{
    // The most rows each list draws at once.
    public const int SharedPassedPage = 5;

    public const int SharedListPage = 10;

    internal static string Whole(decimal money) => Money(money);

    internal static string Cents(decimal money) => money.ToString("0.00", Invariant);

    internal static string Many(int count, string one, string many) => count.ToString("#,0", Invariant) + " " + (count == 1 ? one : many);

    internal static string OfStart(decimal made, decimal started) =>
        started <= 0m ? string.Empty : SignedFigure(Core.Prices.Statistic.FromRatio(made / started) * 100, 1, SignedPercent(made / started));

    // The operator's own word on this page, where it says what the account has and names no step of a setup's rule.
    internal static readonly string SharedHeld = ReaderText.AsWritten("held");

    static string SignedPercent(decimal share) => Figures.Signed(share, (Math.Abs(share) * 100m).ToString("0.0", Invariant) + "%");

    static decimal FundMade(PaperStatement statement) => statement.Made - (statement.AccountAgainst ?? 0m);

    // A stock with its company, opening its page at the account's own order or trade where the row is one, and the plain page for an order it
    // did not buy.
    // see: A trade's link opens the page of the account that holds it, at that trade
    static string SharedStock(SharedPaper shared, string ticker, (string Family, DateOnly Listed)? own = null, string cell = "small") =>
        $"<a class=\"name-link\" href=\"{Escaped(ChartAt(ticker, own is { } its ? shared.StateOf(its.Family, ticker, its.Listed) : null))}\">{Escaped(ticker)}</a>"
        + (CompanyName.Drawn(shared.Companies.GetValueOrDefault(ticker)) is { Length: > 0 } company ? $"<{cell}>{company}</{cell}>" : string.Empty);

    // What the runs of the test over past prices came to, the middle one beside the lowest and the highest, which stand first on the page
    // with why they are no proof.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    // see: A test of an account is judged by the middle of at least 100 runs and never by one
    public static string SharedPastNotice(string index) =>
        "<div class=\"notice\" data-shared-past><p>" + (SharedPaper.PastOn(index) is { } past
            ? FormattableString.Invariant($"In a test over past prices, from {SharedPaper.PastFrom:MMMM yyyy} to {SharedPaper.PastThrough:d MMMM yyyy}, an account like this one was run {past.Runs.Count:#,0} times, each time with the cash handed out in a different random order. The middle run turned {Whole(SharedPaper.PastStart)} into <b>{Whole(past.Runs.Middle)}</b>. The lowest came to {Whole(past.Runs.Low)} and the highest to {Whole(past.Runs.High)}. The fund, {Escaped(PaperBooks.Fund(index))}, turned it into <b>{Whole(past.Fund)}</b>. The strategies' picks were chosen using these same years, so this past result is not proof. Those runs did not test giving the cash to the stock that rose most over 6 months first, as this account does.")
            : "A strategy's settings have changed since an account like this one was tested over past prices, so that result is not shown.")
        + " The paper account is the real test.</p></div>";

    // The account's figures as its page and its card on Accounts each carry them, so the two are held to one.
    public static string SharedSays(SharedPaper shared) =>
        FormattableString.Invariant($" data-shared-says=\"now {shared.Statement.Now:0.00}, sold {shared.Statement.ClosedCount} for {shared.Statement.Closed:0.00}, held {shared.Statement.OpenCount} at {shared.Statement.OpenResult:0.00}, cash {shared.Statement.Cash:0.00}, passed over {shared.Passed.Count}, waiting {shared.Waiting.Count}\"");

    // Is it making money: the answer first, how it got there, where the money is and the fund beside it.
    public static string SharedVerdict(SharedPaper shared)
    {
        var statement = shared.Statement;
        var opened = ShortDay(SharedPaper.Opens);
        var bought = statement.Trades.Count > 0;
        var made = Math.Round(statement.Made, 0, MidpointRounding.AwayFromZero);
        var title = shared.Night == SharedPaper.Opens ? $"It opened tonight with {Whole(statement.Started)}"
            : !bought ? "It has bought nothing yet"
            : made == 0m ? $"It is where it started on {opened}"
            : FormattableString.Invariant($"It is {(made > 0m ? "up" : "down")} <span class=\"{(made > 0m ? "gain" : "loss")}\">{Whole(Math.Abs(made))}</span> since {opened}");
        var beneath = bought
            ? $"That is {OfStart(statement.Made, statement.Started)} on the {Whole(statement.Started)} it started with, after trading costs and with dividends."
            : (shared.Night == SharedPaper.Opens
                ? $"It has bought nothing yet. It takes the orders placed from tonight on, so its first buys can come at the open of {WeekDay(PlanOrderWords.LastDay(SharedPaper.Opens, 1))}."
                : $"It opened on {opened} with {Whole(statement.Started)}. It takes the orders placed from that night on, and none has bought yet.")
                + " It does not take over what the six accounts already hold.";
        var (gained, sold, open) = (statement.Trades.Count(trade => !trade.Open && trade.Result > 0m), statement.ClosedCount, statement.OpenCount);
        var inStocks = statement.InOpen;
        var share = statement.Now > 0m ? (int)Math.Clamp(Math.Round(inStocks / statement.Now * 100m, 0, MidpointRounding.AwayFromZero), 0m, 100m) : 0;

        return $"<h2 class=\"pk-verdict\" data-summary>{title}</h2><p class=\"pk-sub\">{beneath}</p>"
            + "<div class=\"pk-doing\"><div><h3 class=\"pk-h\">How it got there</h3><dl class=\"pk-tally\">"
            + $"<dt>Started with<small>on {opened}</small></dt><dd data-shared-started=\"{Cents(statement.Started)}\">{Whole(statement.Started)}</dd>"
            + $"<dt>Finished trades<small>{(sold == 0 ? "none yet" : FormattableString.Invariant($"{sold:#,0} sold, {gained:#,0} of them for a gain"))}</small></dt><dd data-shared-closed=\"{Cents(statement.Closed)}\">{SignedMoney(statement.Closed)}</dd>"
            + $"<dt>Open trades<small>{(open == 0 ? "none yet" : FormattableString.Invariant($"{open:#,0} still {SharedHeld}, at the last close"))}</small></dt><dd data-shared-still=\"{Cents(statement.OpenResult)}\">{SignedMoney(statement.OpenResult)}</dd>"
            + $"<dt class=\"sum\">Worth now</dt><dd class=\"sum\" data-shared-now=\"{Cents(statement.Now)}\">{Whole(statement.Now)}</dd></dl></div>"
            + "<div><h3 class=\"pk-h\">Where the money is now</h3>"
            + $"<div class=\"pk-bar\" role=\"img\" aria-label=\"{(share == 0 ? "All of the account is in cash" : FormattableString.Invariant($"{share}% of the account is in stocks, the rest is cash"))}\"><i style=\"flex:{share}\"></i><i style=\"flex:{100 - share}\"></i></div>"
            + $"<div class=\"pk-where\"><i></i><span>{(open == 0 ? "In stocks" : "In " + Many(open, "stock", "stocks"))}</span><b data-shared-stocks=\"{Cents(inStocks)}\">{Whole(inStocks)}</b><i class=\"c\"></i><span>Cash left</span><b data-shared-cash=\"{Cents(statement.Cash)}\">{Whole(statement.Cash)}</b><span class=\"t\">Worth now</span><b>{Whole(statement.Now)}</b></div>"
            + (bought ? "<p class=\"pk-note\">When the cash runs out, an order that reaches its price is passed over. It is then listed under Passed over.</p>" : string.Empty)
            + "</div></div><div class=\"pk-against\"><h3 class=\"pk-h\">Is it better than the fund?</h3>" + SharedAgainst(shared) + "</div>";
    }

    static string SharedAgainst(SharedPaper shared)
    {
        var (statement, fund, opened) = (shared.Statement, PaperBooks.Fund(shared.Index), ShortDay(SharedPaper.Opens));

        if (shared.Night == SharedPaper.Opens)
        {
            return $"<p class=\"pk-note\">The fund, {Escaped(fund)}, is counted from the same close of {opened}, with {Whole(statement.Started)} and its dividends. The two stand side by side here from tomorrow night.</p>";
        }

        if (statement.AccountAgainst is not { } apart)
        {
            return $"<p class=\"pk-note\">The fund's close, {Escaped(fund)}, is not read yet, so the two can't be compared tonight.</p>";
        }

        var made = FundMade(statement);

        return $"<div class=\"tbl-wrap\"><table class=\"list-table\"><thead><tr><th>{Whole(statement.Started)} from the close of {opened}</th><th class=\"r\">Now</th><th class=\"r\">Made</th></tr></thead><tbody>"
            + $"<tr class=\"me\"><td>This account</td><td class=\"r num\">{Whole(statement.Now)}</td><td class=\"r num\">{SignedMoney(statement.Made)}</td></tr>"
            + $"<tr><td>Just holding the fund, {Escaped(fund)}</td><td class=\"r num\">{Whole(statement.Started + made)}</td><td class=\"r num\" data-shared-fund=\"{Cents(made)}\">{SignedMoney(made)}</td></tr>"
            + $"<tr><td><b>This account against the fund</b></td><td></td><td class=\"r num\" data-shared-against=\"{Cents(apart)}\"><b>{SignedMoney(apart)}</b></td></tr></tbody></table></div>"
            + $"<p class=\"pk-note\">{SharedWait(shared.Weeks)}</p>";
    }

    static string SharedWait(int weeks) =>
        weeks < VerdictArithmetic.LiveLineWait
            ? FormattableString.Invariant($"Too early to judge: it has run {(weeks == 0 ? "less than a week" : Many(weeks, "week", "weeks"))} of the {VerdictArithmetic.LiveLineWait} a verdict needs.")
            : FormattableString.Invariant($"It has run {weeks:#,0} weeks, and a verdict needs {VerdictArithmetic.LiveLineWait}. It is one account over one stretch of time, so part of the gap can still be luck.");

    // Which strategy its trades came from: how many of each one's orders reached their price, and what became of them.
    public static string SharedStrategies(SharedPaper shared)
    {
        var rows = shared.Rows;
        var news = shared.Stopped == 0 ? string.Empty
            : $"<p class=\"pk-note\" data-shared-stopped=\"{shared.Stopped}\">The morning's news stopped {Many(shared.Stopped, "more order", "more orders")}. Neither this account nor the strategy's own bought {(shared.Stopped == 1 ? "it" : "them")}.</p>";

        if (rows.Sum(row => row.Reached) == 0)
        {
            return CardSummary("No order has reached its price yet.") + news;
        }

        static string Cell(string label, string body, bool number = true) => $"<td data-l=\"{label}\"{(number ? " class=\"r num\"" : string.Empty)}><span class=\"cell\">{body}</span></td>";

        static string Row(string first, string mark, int[] counts, decimal made, string classes = "") =>
            $"<tr data-shared-of=\"{mark}\" data-shared-counts=\"{string.Join(' ', counts)}\" data-shared-made=\"{Cents(made)}\"{classes}>" + Cell("Strategy", first, number: false)
            + string.Concat(new[] { "Orders that reached their price", "Bought", "Passed over, no cash", "Passed over, held already", "Sold since", "Still held" }.Zip(counts.Take(6), (label, count) => Cell(label, count.ToString("#,0", Invariant))))
            + Cell("Made so far", SignedMoney(made)) + "</tr>";

        static int[] Counts(SharedRow row) => [row.Reached, row.Bought, row.NoCash, row.Held, row.Sold, row.Open, row.NoShares];

        int[] totals = [.. rows.Select(Counts).Aggregate((one, other) => [.. one.Zip(other, (a, b) => a + b)])];

        var (reached, bought) = (totals[0], totals[1]);

        return CardSummary(bought == reached ? $"It bought {(reached == 1 ? "the one order that reached its" : $"all {Many(reached, "order", "orders")} that reached their")} price."
                : FormattableString.Invariant($"It bought {bought:#,0} of the {Many(reached, "order", "orders")} that reached {(reached == 1 ? "its" : "their")} price and passed over {reached - bought:#,0}."))
            + $"<div class=\"tbl-wrap\"><table class=\"list-table statement stack\"><thead><tr><th>Strategy</th><th class=\"r\">Orders that reached their price</th><th class=\"r\">Bought</th><th class=\"r\">Passed over, no cash</th><th class=\"r\">Passed over, {SharedHeld} already</th><th class=\"r\">Sold since</th><th class=\"r\">Still {SharedHeld}</th><th class=\"r\">Made so far</th></tr></thead><tbody>"
            + string.Concat(rows.Select(row => Row(FamilyMark(row.Family), row.Family, Counts(row), row.Made)))
            + Row("All six", "all", totals, rows.Sum(row => row.Made), " class=\"st-sub st-total\"") + "</tbody></table></div>"
            + (totals[6] == 0 ? string.Empty : $"<p class=\"pk-note\">{Many(totals[6], "order was", "orders were")} passed over because {(totals[6] == 1 ? "its size" : "their size")} came to less than one share.</p>")
            + news;
    }

    static string SharedColumns(string between, string third) =>
        $"<div class=\"pk-cols\" role=\"row\"><span role=\"columnheader\">Stock</span><span role=\"columnheader\">{between}</span><span role=\"columnheader\">Cost</span><span role=\"columnheader\">{third}</span><span role=\"columnheader\">Gain or loss</span></div>";

    static string SharedNumber(string label, decimal money, string figure) =>
        $"<span class=\"pk-n\" role=\"cell\" data-l=\"{label}\" data-shared-{figure}=\"{Cents(money)}\">{Whole(money)}</span>";

    static string SharedResult(StatementTrade trade) =>
        $"<span class=\"pk-n pk-res\" role=\"cell\" data-l=\"Gain or loss\" data-shared-result=\"{Cents(trade.Result)}\">{SignedMoney(trade.Result)}<small>{(trade.Cost > 0m ? OfStart(trade.Result, trade.Cost) + " of cost" : string.Empty)}</small></span>";

    static string SharesOf(StatementTrade trade) => $"<b>{Many((int)trade.Shares, "share", "shares")}</b>";

    public static string SharedOpen(SharedPaper shared)
    {
        SharedTrade[] open = [.. shared.Trades.Where(trade => trade.Stated.Open).OrderBy(trade => SetupFamilies.OrderOf(trade.Family)).ThenBy(trade => SharedPaper.TurnOf(trade.Family)).ThenBy(trade => trade.Stated.Trade.Bought).ThenBy(trade => trade.Stated.Trade.Ticker, StringComparer.Ordinal)];

        if (open.Length == 0)
        {
            return CardSummary(shared.Trades.Count == 0 ? "It holds nothing yet." : "It holds nothing tonight.");
        }

        var (above, below) = (open.Count(trade => trade.Stated.Result > 0m), open.Count(trade => trade.Stated.Result < 0m));
        var even = open.Length - above - below;
        var html = new StringBuilder(CardSummary(FormattableString.Invariant($"Up so far: {above:#,0}. Down so far: {below:#,0}.") + (even > 0 ? FormattableString.Invariant($" Level: {even:#,0}.") : string.Empty)));

        html.Append("<p class=\"ot-legend\"><span><i class=\"ot-now\"></i>the last close</span><span><i class=\"ot-buy\"></i>the price it paid</span><span>The nearer the dot is to the left, the nearer the trade is to selling at its stop.</span></p>");

        html.Append("<div role=\"table\" aria-label=\"Open trades\">" + SharedColumns("Between its stop and its take-profit", "Worth now"));
        html.Append(string.Concat(open.Select(trade => SharedOpenLine(shared, trade))));

        var statement = shared.Statement;
        var paid = open.Sum(trade => trade.Stated.Paid + trade.Stated.Dividends);

        html.Append($"<div class=\"pk-foot first\"><span class=\"pk-fl\">Every open trade, {open.Length}</span><span class=\"pk-n\">{Whole(open.Sum(trade => trade.Stated.Cost))}</span><span class=\"pk-n\">{Whole(statement.InOpen)}</span><span class=\"pk-n\">{SignedMoney(statement.OpenResult)}</span></div>");
        html.Append($"<div class=\"pk-foot plain\"><span class=\"pk-fl\">Cash left</span><span class=\"pk-n\"></span><span class=\"pk-n\">{Whole(statement.Cash)}</span><span class=\"pk-n\"></span></div>");
        html.Append($"<div class=\"pk-foot sum\"><span class=\"pk-fl\">Worth now</span><span class=\"pk-n\"></span><span class=\"pk-n\">{Whole(statement.Now)}</span><span class=\"pk-n\"></span></div></div>");
        html.Append(paid > 0m ? $"<p class=\"pk-note\">Gain or loss also counts {Whole(paid)} these trades have already paid into its cash, from parts sold and from dividends.</p>" : string.Empty);

        return html.ToString();
    }

    static string SharedOpenLine(SharedPaper shared, SharedTrade held)
    {
        var (trade, own) = (held.Stated, held.Stated.Trade.AsSold());
        var stop = PaperAccount.StopNow(own);
        var days = PaperAccount.HeldDays(own.Bought, shared.Night);
        decimal? atItsStop = stop is { } at ? trade.Left * (at - own.Buy) : null;

        // Only a strategy that reshuffles monthly holds with no time limit, and Sector heavyweights may sell on its average instead.
        var until = (own.Cap ?? (held.Family == ImprovingRule.Name ? shared.FundamentalsDays : null)) is { } cap && days is { } day ? FormattableString.Invariant($"day {day} of {cap}")
            : held.Family == HeavyweightRule.Name && shared.HeavyweightSales.UnderItsAverage ? SharedHeld + " until " + shared.HeavyweightSales.When
            : EquityBrief.Core.Loop.PlanOdds.SellsWithNoTimeLimit(held.Family) ? SharedHeld + " to the next monthly reshuffle"
            : days is { } count ? FormattableString.Invariant($"day {count}") : null;
        string?[] said =
        [
            $"{SharesOf(trade)} bought at {DollarsOf(own.Buy)}",
            trade.Marked ? $"last close {DollarsOf(trade.Price)}" : "its last close not read",
            OrderStatuses.HalfSoldNote(own, trade.Shares) is { } half ? char.ToLowerInvariant(half[0]) + half[1..] : OrderStatuses.PartsSoldNote(own, trade.Shares),
            until,
            atItsStop is { } result ? (result == 0m ? "its stop now at the price it paid" : result < 0m ? $"at risk if sold at its stop {Whole(-result)}" : $"a sale at its stop would still make {Whole(result)}") : null,
            trade.Dividends > 0m ? $"dividends {Whole(trade.Dividends)}" : null,
        ];

        return $"<div class=\"pk-line\" role=\"row\" data-shared-row=\"open\" data-shared-family=\"{Escaped(held.Family)}\" data-ticker=\"{Escaped(own.Ticker)}\"><span class=\"pk-stock\" role=\"cell\">{SharedStock(shared, own.Ticker, (held.Family, own.ListedOn))}</span>"
            + Track(trade, stop, own.HalfSoldOn is null ? own.Target : null, own.Trail is null ? "stop" : "give-up price", held.TakesPartFirst ? "take-profit half at" : "take-profit", " role=\"cell\"")
            + SharedNumber("Cost", trade.Cost, "cost") + SharedNumber("Worth now", trade.Worth, "worth") + SharedResult(trade)
            + $"<p class=\"pk-more\">{FamilyMark(held.Family)} {string.Join(", ", said.OfType<string>())}</p></div>";
    }

    public static string SharedFinished(SharedPaper shared, int page, Func<int, string> href)
    {
        SharedTrade[] sold = [.. shared.Trades.Where(trade => !trade.Stated.Open).OrderByDescending(trade => trade.Stated.Trade.Ended).ThenByDescending(trade => trade.Stated.Trade.Bought).ThenBy(trade => trade.Stated.Trade.Ticker, StringComparer.Ordinal)];

        if (sold.Length == 0)
        {
            return CardSummary("It has sold nothing yet.");
        }

        var (gained, lost) = (sold.Count(trade => trade.Stated.Result > 0m), sold.Count(trade => trade.Stated.Result < 0m));
        var level = sold.Length - gained - lost;

        return CardSummary($"{gained:#,0} made money and {lost:#,0} lost money{(level > 0 ? $", and {level:#,0} came out level" : string.Empty)}. Newest first.")
            + "<div role=\"table\" aria-label=\"Finished trades\">" + SharedColumns("Why it sold", "Got back")
            + string.Concat(PageOfShared(sold, page, SharedListPage).Select(trade => SharedFinishedLine(shared, trade)))
            + $"<div class=\"pk-foot first sum\" data-shared-finished=\"{sold.Length}\"><span class=\"pk-fl\">Every finished trade, {sold.Length:#,0}</span><span class=\"pk-n\">{Whole(sold.Sum(trade => trade.Stated.Cost))}</span><span class=\"pk-n\">{Whole(sold.Sum(trade => trade.Stated.Worth + trade.Stated.Dividends))}</span><span class=\"pk-n\">{SignedMoney(shared.Statement.Closed)}</span></div></div>"
            + SharedPager(sold.Length, page, SharedListPage, href);
    }

    static string SharedFinishedLine(SharedPaper shared, SharedTrade sold)
    {
        var (trade, own) = (sold.Stated, sold.Stated.Trade.AsSold());
        var ended = own.Ended!.Value;
        var days = PaperAccount.HeldDays(own.Bought, ended);

        return $"<div class=\"pk-line\" role=\"row\" data-shared-row=\"sold\" data-shared-family=\"{Escaped(sold.Family)}\" data-ticker=\"{Escaped(own.Ticker)}\"><span class=\"pk-stock\" role=\"cell\">{SharedStock(shared, own.Ticker, (sold.Family, own.ListedOn))}</span>"
            + $"<span class=\"pk-why\" role=\"cell\"><b>{Escaped(WhySold(trade.Trade, sold.Why))}</b><small>Bought {ShortDay(own.Bought)} at {DollarsOf(own.Buy)}, sold {ShortDay(ended)} at {DollarsOf(PartSales.RestOf(own) ?? trade.Price)}{(days is { } held ? $", {SharedHeld} " + Many(held, "trading day", "trading days") : string.Empty)}</small></span>"
            + SharedNumber("Cost", trade.Cost, "cost") + SharedNumber("Got back", trade.Worth + trade.Dividends, "worth") + SharedResult(trade)
            + $"<p class=\"pk-more\">{FamilyMark(sold.Family)} {SharesOf(trade)}{(trade.Dividends > 0m ? $", with {Whole(trade.Dividends)} in dividends" : string.Empty)}</p></div>";
    }

    // Why a trade sold, with the price its close was read against, and when it sold.
    // see: A sale on a close says when it sold and names the stop it closed under
    static string WhySold(PaperTrade stored, string? reason, bool atItsLastClose = false)
    {
        var trade = stored.AsSold();
        var why = reason ?? string.Empty;
        var atTheClose = atItsLastClose || PaperAccount.SellsAtTheClose(stored);
        var then = atTheClose ? ", sold at that close" : ", sold at the next open";
        const string Trailing = "its trailing stop";
        const string OnAClose = "on a close ";

        if (why == "its stop")
        {
            return "Closed under its stop" + (PaperAccount.StopAtSale(trade) is { } stop ? $" of {DollarsOf(stop)}" : string.Empty) + then;
        }

        if (why.StartsWith(Trailing, StringComparison.Ordinal))
        {
            return "Closed under its stop, which had risen" + (why.Length > Trailing.Length ? " to" + why[(Trailing.Length + " of".Length)..] : string.Empty) + then;
        }

        if (why == "its take-profit")
        {
            return "Closed at or above its take-profit" + (trade.Target is { } target ? $" of {DollarsOf(target)}" : string.Empty) + then;
        }

        var words = OrderChanges.SoldOn(why, PaperAccount.StopAtSale(trade), atTheClose);

        return words.StartsWith("as ", StringComparison.Ordinal) ? char.ToUpperInvariant(words[3]) + words[4..] + then
            : words == "on its time limit" ? "Reached its time limit" + then
            : words.StartsWith(OnAClose, StringComparison.Ordinal) ? "Closed " + words[OnAClose.Length..] + then
            : "Sold " + words;
    }

    public static string SharedWaitingHeading(SharedPaper shared) =>
        shared.Waiting.Count == 0 ? "No orders waiting" : Many(shared.Waiting.Count, "order waiting for its price", "orders waiting for their price");

    public static string SharedWaiting(SharedPaper shared, int page, Func<int, string> href)
    {
        if (shared.Waiting.Count == 0)
        {
            return CardSummary($"No order placed from the night of {ShortDay(SharedPaper.Opens)} is waiting for its price.");
        }

        static string Cell(string label, string body) => $"<td data-l=\"{label}\"><span class=\"cell\">{body}</span></td>";

        static string BuysAt(SharedWaiting order) =>
            order.Price is not { } price ? "the next open"
            : order.Floor is { } floor ? DollarsOf(floor) == DollarsOf(price) ? $"at {DollarsOf(price)}" : $"between {DollarsOf(floor)} and {DollarsOf(price)}"
            : $"{DollarsOf(price)} or less";

        static string WouldBuy(SharedWaiting order) =>
            order.HeldAlready ? "Nothing: it holds this stock already"
            : order.Shares == 0 ? "Nothing: its size is under one share"
            : $"{Many((int)order.Shares, "share", "shares")}, {Whole(order.Cost)}";

        static string Rose(SharedWaiting order) => order.Rise is { } rise ? RiseOf(rise) : "not known";

        var rows = string.Concat(PageOfShared(shared.Waiting, page, SharedListPage).Select(order =>
            $"<tr data-shared-row=\"waiting\" data-shared-cost=\"{Cents(order.Cost)}\">" + Cell("Stock", SharedStock(shared, order.Ticker, (order.Family, order.Listed))) + Cell("Strategy", FamilyMark(order.Family)) + Cell("6-month rise", Rose(order)) + Cell("Buys at", BuysAt(order)) + Cell("What it would buy today", WouldBuy(order))
            + Cell("Last day", order.LastDay is { } last ? WeekDay(last) : "-") + "</tr>"));

        return $"<p class=\"card-summary\" data-summary>{SharedNeeds(shared)}</p><div class=\"tbl-wrap\"><table class=\"list-table ap-tbl stack\"><thead><tr><th>Stock</th><th>Strategy</th><th>6-month rise</th><th>Buys at</th><th>What it would buy today</th><th>Last day</th></tr></thead><tbody>" + rows + "</tbody></table></div>"
            + SharedPager(shared.Waiting.Count, page, SharedListPage, href);
    }

    // A stock's rise over six months, a fall with its minus.
    static string RiseOf(double rise) => SignedFigure(rise * 100, 1, EquityBrief.Core.SignedFigure.Of(rise, "0.0%"));

    // What the waiting orders would cost beside the cash, and which buys first where the cash cannot buy them all.
    // see: A shared account's short cash goes to the stock that rose most over six months first
    static string SharedNeeds(SharedPaper shared)
    {
        var buys = shared.Waiting.Where(order => order.Shares > 0).ToArray();
        var (need, cash) = (buys.Sum(order => order.Cost), shared.Statement.Cash);

        if (buys.Length == 0)
        {
            return $"It would buy none of them today. It has {Whole(cash)}.";
        }

        var some = buys.Length < shared.Waiting.Count;
        var all = buys.Length == 1 ? (some ? "The one it would buy costs" : "It would cost")
            : some ? FormattableString.Invariant($"The {buys.Length:#,0} it would buy come to")
            : buys.Length == 2 ? "The two together would cost" : FormattableString.Invariant($"All {buys.Length:#,0} together would cost");
        var said = $"{all} {Whole(need)} and it has {Whole(cash)}";

        return need <= cash
            ? said + (buys.Length == 1 ? ", so it can buy it." : ", so it can buy them all.")
            : said + "." + (buys.Length == 1 ? string.Empty : " Where two reach their price on one day, the stock that rose most over 6 months buys first." + (shared.FirstInLine is { Rise: { } rise } first ? $" First in line is {Escaped(first.Ticker)}, {RiseOf(rise)}." : string.Empty));
    }

    public static string SharedPassedHeading(SharedPaper shared) =>
        shared.Passed.Count == 0 ? "No orders passed over" : Many(shared.Passed.Count, "order it did not buy", "orders it did not buy");

    public static string SharedPassed(SharedPaper shared, int cashPage, int heldPage, Func<int, string> cashHref, Func<int, string> heldHref)
    {
        if (shared.Passed.Count == 0)
        {
            return CardSummary("No order has come up while it had no cash, or for a stock it had already bought.");
        }

        SharedPass[] Of(string why) => [.. shared.Passed.Where(pass => pass.Why == why).OrderByDescending(pass => pass.Trade.Bought).ThenBy(pass => SharedPaper.TurnOf(pass.Family)).ThenBy(pass => pass.Trade.Ticker, StringComparer.Ordinal)];

        static string Cell(string label, string body, bool number = false) => $"<td data-l=\"{label}\"{(number ? " class=\"r num\"" : string.Empty)}><span class=\"cell\">{body}</span></td>";

        var html = new StringBuilder(CardSummary(shared.Passed.Count == 1
            ? "It reached its price. This account did not buy it, though the strategy's own account may have."
            : "Each one reached its price. This account did not buy it, though the strategy's own account may have."));
        var (short_, held, small) = (Of(PaperAccount.UnderTheCash), Of(PaperAccount.HeldAlready), Of(PaperAccount.NotSized));

        if (short_.Length > 0)
        {
            html.Append($"<div data-shared-list=\"cash\" data-count=\"{short_.Length}\"><h3 class=\"pk-h\">No cash left, {short_.Length:#,0}</h3><div class=\"tbl-wrap\"><table class=\"list-table stack\"><thead><tr><th>Day</th><th>Stock</th><th>Strategy</th><th class=\"r\">It would have cost</th><th class=\"r\">Cash left then</th></tr></thead><tbody>");
            html.Append(string.Concat(PageOfShared(short_, cashPage, SharedPassedPage).Select(pass => "<tr data-shared-row=\"cash\">" + Cell("Day", WeekDay(pass.Trade.Bought)) + Cell("Stock", SharedStock(shared, pass.Trade.Ticker)) + Cell("Strategy", FamilyMark(pass.Family)) + Cell("It would have cost", Whole(pass.Cost), number: true) + Cell("Cash left then", Whole(pass.Cash), number: true) + "</tr>")));
            html.Append("</tbody></table></div>" + SharedPager(short_.Length, cashPage, SharedPassedPage, cashHref) + "</div>");
        }

        if (held.Length > 0)
        {
            html.Append($"<div data-shared-list=\"held\" data-count=\"{held.Length}\"><h3 class=\"pk-h\">It {SharedHeld} the stock already, {held.Length:#,0}</h3><div class=\"tbl-wrap\"><table class=\"list-table stack\"><thead><tr><th>Day</th><th>Stock</th><th>Strategy that ordered it</th><th>Already bought for</th></tr></thead><tbody>");
            html.Append(string.Concat(PageOfShared(held, heldPage, SharedPassedPage).Select(pass => "<tr data-shared-row=\"held\">" + Cell("Day", WeekDay(pass.Trade.Bought)) + Cell("Stock", SharedStock(shared, pass.Trade.Ticker)) + Cell("Strategy that ordered it", FamilyMark(pass.Family))
                + Cell("Already bought for", pass is { Holder: { } holder, HeldSince: { } since } ? $"{FamilyMark(holder)} <small>bought {ShortDay(since)}</small>" : "-") + "</tr>")));
            html.Append("</tbody></table></div>" + SharedPager(held.Length, heldPage, SharedPassedPage, heldHref) + "</div>");
        }

        if (small.Length > 0)
        {
            html.Append($"<p class=\"pk-note\" data-shared-list=\"small\" data-count=\"{small.Length}\">Its size came to less than one share: {string.Join(", ", small.Select(pass => $"{Escaped(pass.Trade.Ticker)} on {ShortDay(pass.Trade.Bought)}"))}.</p>");
        }

        return html.ToString();
    }

    static IEnumerable<T> PageOfShared<T>(IReadOnlyList<T> rows, int page, int size) => rows.Skip((SharedPageAt(rows.Count, page, size) - 1) * size).Take(size);

    static int SharedPageAt(int count, int page, int size) => Math.Clamp(page, 1, Math.Max(1, (count + size - 1) / size));

    static string SharedPager(int count, int asked, int size, Func<int, string> href)
    {
        if (count <= size)
        {
            return string.Empty;
        }

        var (page, pages) = (SharedPageAt(count, asked, size), (count + size - 1) / size);

        string Arrow(int other, string words, string mark) =>
            other >= 1 && other <= pages
                ? $"<a class=\"ap-arrow\" href=\"{Escaped(href(other))}\" aria-label=\"{words}\">{mark}</a>"
                : $"<span class=\"ap-arrow off\" aria-hidden=\"true\">{mark}</span>";

        return FormattableString.Invariant($"<div class=\"ap-pager\"><span>{((page - 1) * size) + 1:#,0} to {Math.Min(count, page * size):#,0} of {count:#,0}</span>")
            + Arrow(page - 1, "Previous page", "&#8249;") + Arrow(page + 1, "Next page", "&#8250;") + "</div>";
    }

    // How the account works, a line each.
    public static string SharedHow(string indexName) =>
        "<ul class=\"how\">"
        + string.Concat(new (string Lead, string Words)[]
        {
            ("What it buys.", $"Every order the six strategies place on the {indexName} from the night it opened. It buys at the same prices and sells by the same stops, take-profits and time limits."),
            ("How much.", "Each strategy's own size, worked from what this account is worth on the day: up to 10% a trade for Bounce in an uptrend, Breakout and Strong earnings, and an equal share of its places for the other three."),
            ("When cash runs short.", "The stock that rose most over the last 6 months buys first, whichever strategy picked it. An order with no cash on its day is passed over and not tried again."),
            ("The same stock twice.", "Never. While it holds a stock, another strategy's order for it is passed over."),
            ("The order of a day.", "Sales and buys at the open first, then the orders that reach their price, then sales at the close. Money from a sale at the close can buy from the next day."),
            ("The morning's news.", "An order the morning's news stops is not bought here, as it is not in the strategy's own account."),
            ("Dividends and costs", "are counted, as they are in the other accounts, and the fund's dividends too."),
            ("It stands apart.", "The six accounts trade as before, and this one is in none of their totals."),
        }.Select((line, at) => $"<li{(at == 0 ? " data-summary" : string.Empty)}><b>{Escaped(line.Lead)}</b> {Escaped(line.Words)}</li>"))
        + "</ul>";

    // The account's row on Accounts, beneath the six and in none of their totals.
    public static string SharedOnAccounts(SharedPaper shared, string indexName, string href)
    {
        var (statement, fund, opened) = (shared.Statement, PaperBooks.Fund(shared.Index), ShortDay(SharedPaper.Opens));
        var tonight = shared.Night == SharedPaper.Opens;
        var said = statement.Trades.Count == 0
            ? $"It opened {(tonight ? "tonight" : "on " + opened)} with {Whole(statement.Started)}. It has bought nothing yet, and {(shared.Waiting.Count == 0 ? "no order waits" : Many(shared.Waiting.Count, "order waits", "orders wait"))} for {(shared.Waiting.Count > 1 ? "their" : "its")} price."
            : $"It has made {SignedMoney(statement.Made)} since {opened}." + (statement.AccountAgainst is null ? string.Empty : $" The fund, {Escaped(fund)}, made {SignedMoney(FundMade(statement))} over the same days.");
        var noCash = shared.Passed.Count(pass => pass.Why == PaperAccount.UnderTheCash);
        var adds = statement.AddsUp;

        static string Note(string words) => $"<span class=\"row-note\">{words}</span>";

        static string Cell(string label, string body, string classes = " class=\"r num\"") => $"<td data-l=\"{label}\"{classes}><span class=\"cell\">{body}</span></td>";

        return $"<p class=\"card-summary\" data-summary>{said}</p><div class=\"tbl-wrap\"><table class=\"list-table statement stack\"><thead><tr><th>Account</th><th class=\"r\">Started with</th><th class=\"r\">Finished trades</th><th class=\"r\">Open trades</th><th class=\"r\">Worth now</th><th class=\"r\">Up or down</th><th class=\"r\">The fund, same days</th><th class=\"r\">Cash left</th><th class=\"r\">Orders passed over</th></tr></thead><tbody>"
            + $"<tr data-statement=\"Shared account\" data-adds=\"{(adds ? "yes" : "no")}\"{(adds ? string.Empty : " class=\"adds-no\"")}{SharedSays(shared)}>"
            + Cell("Account", $"<a class=\"st-rule\" href=\"{Escaped(href)}\">Shared account, {Escaped(indexName)}</a>" + (adds ? string.Empty : $"<span class=\"adds-miss\">{Escaped(MissWords(statement))}</span>"), string.Empty)
            + Cell("Started with", Whole(statement.Started))
            + Cell("Finished trades", SignedMoney(statement.Closed) + Note(statement.ClosedCount == 0 ? "none sold" : FormattableString.Invariant($"{statement.ClosedCount:#,0} sold")))
            + Cell("Open trades", SignedMoney(statement.OpenResult) + Note(ReaderText.AsWritten(statement.OpenCount == 0 ? "none held" : FormattableString.Invariant($"{statement.OpenCount:#,0} held"))))
            + Cell("Worth now", $"<b>{Whole(statement.Now)}</b>")
            + Cell("Up or down", SignedMoney(statement.Made) + (statement.Trades.Count == 0 ? string.Empty : Note(OfStart(statement.Made, statement.Started))))
            + Cell("The fund, same days", statement.AccountAgainst is null ? "not read" : SignedMoney(FundMade(statement)) + (tonight ? string.Empty : Note(OfStart(FundMade(statement), statement.Started))))
            + Cell("Cash left", Whole(statement.Cash))
            + Cell("Orders passed over", shared.Passed.Count.ToString("#,0", Invariant) + (shared.Passed.Count == 0 ? string.Empty : Note(FormattableString.Invariant($"{noCash:#,0} of them for lack of cash"))))
            + $"</tr></tbody></table></div><p class=\"pk-note\">It buys from the same orders as the six accounts above, with one lot of cash. It is an account of its own and is in none of their totals. <a href=\"{Escaped(href)}\">Open the shared account</a></p>";
    }

    // Why an index runs none, by what the runs of the test over past prices came to.
    public static string SharedNone(string index, string indexName) =>
        CardSummary("The shared account runs on the S&P 400 and the S&P 600 only."
            + (SharedPaper.PastOn(index) is { } past && past.Fund > past.Runs.Middle
                ? FormattableString.Invariant($" In a test over past prices, from {SharedPaper.PastFrom:MMMM yyyy}, one on the {indexName} was run {past.Runs.Count:#,0} times. The middle run turned {Whole(SharedPaper.PastStart)} into {Whole(past.Runs.Middle)}, the lowest into {Whole(past.Runs.Low)} and the highest into {Whole(past.Runs.High)}. The fund, {PaperBooks.Fund(index)}, turned it into {Whole(past.Fund)}.")
                : string.Empty));

    // Before the night it opens.
    public static string SharedNotYet(decimal started) =>
        CardSummary($"It opens on the night of {WeekDay(SharedPaper.Opens)} with {Whole(started)}, and takes the orders the six strategies place from that night on.");
}
