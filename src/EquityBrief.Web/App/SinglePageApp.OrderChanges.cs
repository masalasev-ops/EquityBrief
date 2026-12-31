using System.Globalization;
using System.Text;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using static System.FormattableString;

namespace EquityBrief.Web.App;

// The night's order changes as the operator's approved mockup of 2026-12-01 lays them out: a tab an account, the rules', the
// AI stock picker's, the trained partner's and the picker's variants', each with its counts beneath its name; chips for every
// index or one, each with its count; the open tab's count strip; new orders in a broker's words with their shares, cost,
// money at risk and last day; fills with the stop and the take-profit to set, or a book's own exit and no order to place;
// sales, orders to remove and the 4:30 pm check's differences a table each where they hold a row and one line where they do
// not; and the orders that could fill at the next open closed until clicked. "Copy as a list for my broker" copies the open
// tab's rows as plain lines and Print prints the open tab; at phone width each row is a small card with its labels.
// see: The order changes are drawn a tab an account with each order in a broker's words, and copied as a list for a broker
public sealed partial class SinglePageApp
{
    public const string CopyLabel = "Copy as a list for my broker";

    public const string PrintLabel = "Print";

    // The tabs always drawn, their keys and whether their orders are on paper only; every other paper account a tab of its own
    // after them where it holds a line.
    // see: The order changes draw a tab for each account and each paper version, and no line above the tabs
    public static IReadOnlyList<(string Key, string Name, bool PaperOnly)> OrderTabs { get; } =
    [
        ("rules", "The rules", false),
        ("picker", "The AI stock picker", false),
        ("partner", StrategyNames.Read(Core.Judge.PickerNames.Partner), true),
    ];

    // The tab a line belongs to, by its account: the rules', the picker's running version's, the partner's, a version of the
    // picker's by the name of what it tests, its fixed 5 and a version it replaced by theirs, and any other paper account under its
    // own name.
    public static (string Key, string Name, bool PaperOnly) OrderTabFor(string who)
    {
        var name = who.Contains(", a fixed 5 under prompt ", StringComparison.Ordinal) ? Core.Judge.PickerNames.FixedFive(null)
            : who.Contains(", its version under prompt ", StringComparison.Ordinal) ? Core.Judge.PickerNames.Replaced(null, null)
            : null;

        if (name is null)
        {
            switch (OrderChanges.AccountOf(who))
            {
                case OrderChanges.RulesHeading:
                    return OrderTabs[0];
                case OrderChanges.PickerHeading:
                    return OrderTabs[1];
                case OrderChanges.PartnerHeading:
                    return OrderTabs[2];
            }

            name = OrderChanges.RuleOf(who);
        }

        var version = System.Text.RegularExpressions.Regex.Match(name, "^Version (\\d+) of the AI stock picker$");

        name = version.Success ? Core.Judge.PickerNames.OnPaper(null, int.Parse(version.Groups[1].Value, CultureInfo.InvariantCulture)) : name;

        return (System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'), name, true);
    }

    public static string OrderTabOf(string who) => OrderTabFor(who).Key;

    static readonly string[] OrderIndices = ["GSPC", "MID", "SML"];

    static string IndexName(string code) => Universes.ByCode(code)?.Name ?? code;

    public const string CopyAllLabel = "Copy all three indices";

    // The open tab's lines for a broker on each of the three indices, each index's under its name and one with none left out,
    // which the one control joining the three copies: what the morning's news takes back and what it lets stand again first.
    // see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
    public static string AllIndicesLines(IEnumerable<OrderChange> own, MorningOrders? morning = null, string tab = "") =>
        string.Join("\n\n", OrderIndices
            .Select(code => (Code: code, Lines: (string[])
            [
                .. OfTab(morning?.Held, code, tab).Select(one => one.Row.CancelLine(one.Order.Ticker) ?? string.Empty).Where(line => line.Length > 0),
                .. OfTab(morning?.ClearAgain, code, tab).SelectMany(one => one.Row.BrokerLines(one.Order.Ticker)),
                .. own.Where(change => change.Index == code).SelectMany(change => RowOf(change).BrokerLines(change.Ticker)).Where(line => line.Length > 0),
            ]))
            .Where(index => index.Lines.Length > 0)
            .Select(index => IndexName(index.Code) + "\n" + string.Join("\n", index.Lines)));

    static MorningOrder[] OfTab(IEnumerable<MorningOrder>? orders, string index, string tab) =>
        [.. (orders ?? []).Where(one => one.Order.Index == index && OrderTabOf(one.Order.Who) == tab)];

    // The lists the morning's news adds above the night's own, drawn only on a day whose read before the open stops buys: the orders
    // it takes back, and those it held the trading day before and nothing stops now.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public const string HeldList = "held-back";

    public static string HeldHeading { get; } = char.ToUpperInvariant(ByTheNews[0]) + ByTheNews[1..];

    const string ByTheNews = Core.OrderNews.HeldWords.Opening;

    public const string AgainList = "clear-again";

    public const string AgainHeading = "Clear again";

    public static string HeldLede(DateOnly morning) =>
        $"Each was stopped on the morning of {OrderChanges.Day(morning)} by the read of its news, its industry's, its filings and its results date, so it buys nothing that day. Cancel it at your broker before the open if you have placed it. It is read again every trading morning until its last day.";

    // The same on the AI stock picker's tab and Statistics only's, whose orders a buyout alone stops, and for good.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    public static string BuyoutLede(DateOnly morning) =>
        $"The company of each was being bought out on the morning of {OrderChanges.Day(morning)}, so the account buys nothing of it and the order ends. Cancel it at your broker before the open if you have placed it.";

    public static string AgainLede(DateOnly morning) =>
        $"Each was {ByTheNews} the trading day before, and nothing stops it on {OrderChanges.Day(morning)}. Place it again before the open.";

    // Whether a line of the night still stands on its list: a new order and one that could fill leave theirs on the day the news
    // keeps them from buying, and stand among the orders held back.
    static bool Stands(OrderChange change, MorningOrders? morning) =>
        change.List is not (OrderChanges.NewOrders or OrderChanges.CouldFill) || morning?.HeldFor(change.Index, change.Who, change.Ticker) is null;

    static OrderChange Listed(MorningOrder one, string list) => new(list, one.Order.Index, one.Order.Who, one.Order.Ticker, string.Empty) { Row = one.Row, Company = one.Company };

    // The one record of the order or trade a line names: the order its night placed, the trade it bought or the one it sold, by the
    // day the list is of, and the newest its account holds of the stock where none falls on that day.
    static OrderStatus? RecordOf(OrderChange change, DateOnly night, OrderStatusBook? book)
    {
        var held = (book?.States ?? []).Where(state => state.Who == change.Who && state.Ticker == change.Ticker).OrderByDescending(state => state.Listed).ToArray();

        return held.FirstOrDefault(state => change.List switch
        {
            OrderChanges.NewOrders => state.Listed == night,
            OrderChanges.Filled => state.BoughtOn == night,
            OrderChanges.Sold => state.BoughtOn is not null && state.On == night,
            OrderChanges.CouldFill => state.StillToBuy,
            _ => state.Unbought && state.On == night,
        }) ?? (change.List is OrderChanges.NewOrders or OrderChanges.Filled or OrderChanges.CouldFill ? held.FirstOrDefault() : null);
    }

    // The state each list draws its line in, with its record's key: a new order and one that could fill waiting, a fill bought, a
    // sale sold or, where a part of it alone sold, still bought, and one to remove not bought. A line only naming its stock, with
    // no shares and no money on it, is marked as naming alone.
    // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
    static string OrderMarks(OrderChange change, DateOnly night, OrderStatusBook? book)
    {
        if (RecordOf(change, night, book) is not { } status)
        {
            return string.Empty;
        }

        return change.List switch
        {
            OrderChanges.NewOrders => WaitingMarks(status),
            OrderChanges.CouldFill => WaitingMarks(status) + NamesOnly,
            OrderChanges.Filled => StateMarks(change.Row is { Bought: null } ? OrderStatuses.Unbought(status) : status.Kind == OrderStatus.NotRecorded ? status.Kind : OrderStatus.Bought, status),
            OrderChanges.Sold => StateMarks(status.Kind == OrderStatus.Bought && OrderStatuses.SoldSoFar(status.Words) is not null ? OrderStatus.Bought : OrderStatus.Sold, status) + NamesOnly,
            _ => StateMarks(OrderStatuses.Unbought(status), status) + NamesOnly,
        };
    }

    // What marks an element naming a trade whose shares and money stand elsewhere on its page.
    public const string NamesOnly = " data-names-only";

    // The night's order changes on the index the page reads, with what the next morning's news changes at a broker above them.
    public static string OrderChangesCard(OrderSummary? written, DateOnly? night, string index, OrderStatusBook? book = null, MorningOrders? morning = null, IReadOnlyList<WaitingCash>? cash = null)
    {
        var summary = written is null ? null : written with { Changes = [.. written.Changes.Where(change => change.Index == index)] };

        if (summary is null)
        {
            return Invariant($"<section class=\"card oc-card\" id=\"order-changes\" data-card=\"order-changes\" data-changes=\"none\"><div class=\"card-h\"><div><h2>Order changes</h2></div></div><div class=\"card-b\">{MarkRenderer.CardSummary("Tonight's order changes are not written yet.")}<p class=\"oc-none\" data-order-changes=\"none\">No order changes are written for {(night is { } day ? day.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : "this night")} yet. They are written after the AI stock picker's picks, at the end of each night.</p></div></section>");
        }

        var body = new StringBuilder();
        var open = NextOpen(summary.Night);

        // The heading naming the night and the open is the card's sentence; each tab's counts stand beneath its name.
        // see: The order changes draw a tab for each account and each paper version, and no line above the tabs
        body.Append(MarkRenderer.CardSummary(Invariant($"From the night of {OrderChanges.Day(summary.Night)}, for {OrderChanges.Day(open)}'s open.")));
        body.Append(Invariant($"<p class=\"lede oc-lede\">Every figure is read from the paper accounts. Each order has the shares its own account buys, at most {RuleLimit} of that account in one stock.</p>"));
        body.Append(Invariant($"<div class=\"oc-actions\"><button type=\"button\" class=\"oc-btn\" data-oc-copy>{Escaped(CopyLabel)}</button><button type=\"button\" class=\"oc-btn\" data-oc-copy-all>{Escaped(CopyAllLabel)}</button><button type=\"button\" class=\"oc-btn\" data-oc-print{ReaderText.AsWordedMark}>{Escaped(PrintLabel)}</button><span class=\"oc-copied\" data-oc-copied hidden>Copied</span></div>"));

        (string Key, string Name, bool PaperOnly)[] tabs =
        [
            .. OrderTabs,
            .. written!.Changes.Select(change => OrderTabFor(change.Who)).Where(tab => !OrderTabs.Any(fixedTab => fixedTab.Key == tab.Key)).Distinct().OrderBy(tab => tab.Name, StringComparer.Ordinal),
        ];

        body.Append("<div class=\"oc-tabs\" role=\"tablist\">");

        OrderChange[] Of(OrderSummary from, string key) => [.. from.Changes.Where(change => OrderTabOf(change.Who) == key && Stands(change, morning))];

        foreach (var (key, name, paper) in tabs)
        {
            var line = TabLine(Of(summary, key), OfTab(morning?.Held, index, key).Length, OfTab(morning?.ClearAgain, index, key).Length);

            body.Append(Invariant($"<button type=\"button\" role=\"tab\" class=\"oc-tab{(key == tabs[0].Key ? " on" : string.Empty)}\" data-oc-tab=\"{key}\" aria-selected=\"{(key == tabs[0].Key ? "true" : "false")}\"><span class=\"oc-tab-n\"{ReaderText.AsWordedMark}>{Escaped(name)}{(paper && !name.Contains(" on paper", StringComparison.Ordinal) ? "<span class=\"oc-paper\">(paper only)</span>" : string.Empty)}</span><small>{Escaped(line)}</small></button>"));
        }

        body.Append("</div>");

        foreach (var (key, _, _) in tabs)
        {
            // The strategies' free cash beside what their waiting orders would cost stands on the rules' tab alone, whose accounts they are.
            var beneath = key == OrderTabs[0].Key ? MarkRenderer.WaitingCashLines(cash ?? [], index) : string.Empty;

            body.Append(OrderPanel(key, index, Of(summary, key), summary, key != tabs[0].Key, AllIndicesLines(Of(written, key), morning, key), book, morning, beneath));
        }

        return Invariant($"<section class=\"card oc-card\" id=\"order-changes\" data-card=\"order-changes\" data-changes=\"{summary.Changes.Count.ToString(CultureInfo.InvariantCulture)}\"><div class=\"card-h\"><div><h2>Order changes</h2></div></div><div class=\"card-b\">{body}</div></section>");
    }

    // A tab's small line: its orders the news holds back to cancel, those to place, the ones clear again among them, fills to set and
    // sales, each order once.
    static string TabLine(IReadOnlyList<OrderChange> own, int held, int again)
    {
        int Count(string list) => own.Where(change => change.List == list).Select(change => (change.Index, change.Who, change.Ticker)).Distinct().Count();

        var parts = new List<string>();

        if (held > 0)
        {
            parts.Add(Invariant($"{held} to cancel"));
        }

        if (Count(OrderChanges.NewOrders) + again is var placing and > 0)
        {
            parts.Add(Invariant($"{placing} to place"));
        }

        if (Count(OrderChanges.Filled) is var setting and > 0)
        {
            parts.Add(Invariant($"{setting} to set"));
        }

        if (Count(OrderChanges.Sold) is var sold and > 0)
        {
            parts.Add(Invariant($"{sold} sold"));
        }

        return parts.Count == 0 ? "nothing tonight" : string.Join(" · ", parts);
    }

    // The session after the night, whose open the orders are for.
    static DateOnly NextOpen(DateOnly night)
    {
        var day = night.AddDays(1);

        while (!EquityBrief.Core.Bars.ExchangeClosures.IsSession(day))
        {
            day = day.AddDays(1);
        }

        return day;
    }

    static readonly (string List, string Words)[] Strip =
    [
        (OrderChanges.NewOrders, "new orders to place"),
        (OrderChanges.Filled, "filled: set their exits"),
        (OrderChanges.Sold, "sold"),
        (OrderChanges.Ended, "to remove"),
        (OrderChanges.CouldFill, "could fill at the next open"),
    ];

    static string OrderPanel(string key, string index, IReadOnlyList<OrderChange> own, OrderSummary summary, bool hidden, string allIndices, OrderStatusBook? book, MorningOrders? morning, string freeCash)
    {
        var html = new StringBuilder();
        var held = OfTab(morning?.Held, index, key);
        var again = OfTab(morning?.ClearAgain, index, key);

        int Count(string list) => list switch
        {
            HeldList => held.Length,
            AgainList => again.Length,
            _ => own.Where(change => change.List == list).Select(change => (change.Index, change.Who, change.Ticker)).Distinct().Count(),
        };

        // From the operator's order of 2026-12-02, Stage C: every count the panel draws names what it counts, and every row it
        // counts the same name, so the site sweep holds each to the rows drawn.
        // see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
        string Counting(string list) => Invariant($" data-count-of=\"oc-{key}-{list}\" data-count=\"{Count(list)}\"");

        html.Append(Invariant($"<div class=\"oc-panel\" role=\"tabpanel\" data-oc-panel=\"{key}\" data-oc-all=\"{Escaped(allIndices)}\"{(hidden ? " hidden" : string.Empty)}>"));
        html.Append("<div class=\"oc-strip\">");

        // The rules' tab names the orders the news holds back once the morning has answered for every one, none among them said so.
        var answered = key == OrderTabs[0].Key && morning is { Answered: true };

        foreach (var (list, words) in (IEnumerable<(string List, string Words)>)
        [
            .. held.Length > 0 || answered ? [(HeldList, ByTheNews + ": cancel")] : Array.Empty<(string, string)>(),
            .. again.Length > 0 ? [(AgainList, "clear again: place these")] : Array.Empty<(string, string)>(),
            .. Strip,
        ])
        {
            html.Append(Invariant($"<div class=\"oc-n oc-n-{list}\" data-oc-count=\"{list}\"{Counting(list)}><b>{Count(list)}</b><span>{Escaped(words)}</span></div>"));
        }

        html.Append("</div>").Append(freeCash);

        var nones = new List<(string List, string Heading)>();

        string Section(string list) => Invariant($"<div class=\"oc-list\" data-oc-list=\"{list}\">");

        // A row of the table, its order's news in a row of its own beneath it where one is read.
        string Row(OrderChange change, OrderRow row, OrderNewsSaid? told = null) =>
            RowOpen(change, string.Join("\n", row.BrokerLines(change.Ticker)), Invariant($"oc-{key} oc-{key}-{change.List}"), OrderMarks(change, summary.Night, book), told is not null);

        string Group(string? tag, string heading, string list, string? lede) => GroupOf(tag, heading, Counting(list), Count(list), lede, list);

        // What the morning's news takes back at the broker, above everything the night asks for.
        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        if (held.Length > 0)
        {
            html.Append(Section(HeldList));
            html.Append(Group("Cancel", HeldHeading, HeldList, key == OrderTabs[0].Key ? HeldLede(morning!.News.Day) : BuyoutLede(morning!.News.Day)));
            html.Append("<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-held-back\"><thead><tr><th>Stock</th><th>Rule</th><th>Order</th><th>Good until</th></tr></thead><tbody>");

            foreach (var one in held)
            {
                var change = Listed(one, HeldList);

                html.Append(RowOpen(change, one.Row.CancelLine(change.Ticker) ?? string.Empty, Invariant($"oc-{key} oc-{key}-{HeldList}"), WaitingMarks(one.Order) + NamesOnly, told: true));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(one.Row.Rule)}</td>"));
                html.Append(OrderCell(one.Row with { OrderNote = null }));
                html.Append(Invariant($"<td data-label=\"Good until\">{UntilWords(one.Row)}</td></tr>"));
                html.Append(NewsRow(one.News, change.Ticker, 4));
            }

            html.Append("</tbody></table></div></div>");
        }

        if (answered)
        {
            nones.Add((HeldList, HeldHeading));
        }

        // Orders to place: each in a broker's words with its shares, its cost, the money at risk and its last day.
        string Placing(IEnumerable<(string Open, OrderChange Change, OrderNewsSaid? Told)> orders)
        {
            var table = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-new\"><thead><tr><th>Stock</th><th>Rule</th><th>Order</th><th class=\"r\">Shares</th>" + Meanings.Short("Cost", CostMeaning, "r") + "<th class=\"r\">At risk if sold at its stop</th><th>Good until</th></tr></thead><tbody>");

            foreach (var (open, change, told) in orders)
            {
                var row = RowOf(change);

                table.Append(open);
                table.Append(StockCell(change));
                table.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td>"));
                table.Append(OrderCell(row));
                table.Append(Invariant($"<td data-label=\"Shares\" class=\"r num\" data-shares{FactMark(SharesFact)}>{(row.Shares is { } shares ? shares.ToString("#,0", CultureInfo.InvariantCulture) : "not sized")}{(row.AtTheTop && row.Shares is not null ? "<small>at the top</small>" : string.Empty)}</td>"));
                table.Append(Invariant($"<td data-label=\"Cost\" class=\"r num\"{FactMark(CostFact)}>{(row.Cost is { } cost ? OrderChanges.Dollars(cost) : string.Empty)}{(row.Capped ? "<small>capped at 10%</small>" : string.Empty)}</td>"));
                table.Append(Invariant($"<td data-label=\"At risk if sold at its stop\" class=\"r num\">{(row.AtRisk is { } risk ? OrderChanges.Dollars(risk) : Escaped(row.AtRiskWords ?? string.Empty))}</td>"));
                table.Append(Invariant($"<td data-label=\"Good until\">{UntilWords(row)}</td></tr>"));
                table.Append(NewsRow(told, change.Ticker, 7));
            }

            return table.Append("</tbody></table></div>").ToString();
        }

        if (again.Length > 0)
        {
            html.Append(Section(AgainList));
            html.Append(Group("Place", AgainHeading, AgainList, AgainLede(morning!.News.Day)));
            html.Append(Placing(again.Select(one => (One: one, Change: Listed(one, AgainList))).Select(one => (
                RowOpen(one.Change, string.Join("\n", one.One.Row.BrokerLines(one.Change.Ticker)), Invariant($"oc-{key} oc-{key}-{AgainList}"), WaitingMarks(one.One.Order), told: true),
                one.Change,
                (OrderNewsSaid?)one.One.News))));
            html.Append("</div>");
        }

        // New orders.
        var placing = own.Where(change => change.List == OrderChanges.NewOrders).ToArray();

        if (placing.Length > 0)
        {
            html.Append(Section(OrderChanges.NewOrders));
            html.Append(Group("Place", "New orders", OrderChanges.NewOrders, "Buy orders to put in before the open. Each fills only if the price comes down to it, or for a ranged buy, opens in its range."));
            html.Append(Placing(placing.Select(change => (Change: change, Told: morning?.News.Of(change.Index, change.Who, change.Ticker, summary.Night))).Select(one => (Row(one.Change, RowOf(one.Change), one.Told), one.Change, one.Told))));
            html.Append("</div>");
        }

        nones.Add((OrderChanges.NewOrders, "New orders"));

        // Fills, with the exits to set.
        var filled = own.Where(change => change.List == OrderChanges.Filled).ToArray();

        if (filled.Length > 0)
        {
            html.Append(Section(OrderChanges.Filled));
            // see: One function states how an account sells and every page states an exit by it
            html.Append(Group("Its exits", "Filled on " + OrderChanges.Day(summary.Night), OrderChanges.Filled, "Bought during the session. " + HowItSells.ToTradeAsItDoes(filled.Any(change => HowItSells.WhoAtThatClose(change.Who, summary.Night)), filled.Any(change => !HowItSells.WhoAtThatClose(change.Who, summary.Night)), summary.Night)));
            html.Append("<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-filled\"><thead><tr><th>Stock</th><th>Rule</th><th class=\"r\">Bought</th><th class=\"r\">Shares</th>" + Meanings.Short("Stop", "Stop: sells on a close below") + Meanings.Short("Take-profit", "Take-profit: sells on a close at or above") + "</tr></thead><tbody>");

            foreach (var change in filled)
            {
                var row = RowOf(change);
                var sells = "<small>" + HowItSells.Short(HowItSells.WhoAtThatClose(change.Who, summary.Night)) + "</small>";

                html.Append(Row(change, row));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td>"));
                html.Append(Invariant($"<td data-label=\"Bought\" class=\"r num\">{(row.Bought is { } paid ? OrderRow.Money(paid) : string.Empty)}</td>"));
                html.Append(Invariant($"<td data-label=\"Shares\" class=\"r num\" data-shares{FactMark(SharesFact)}>{(row.Shares is { } shares ? shares.ToString("#,0", CultureInfo.InvariantCulture) : string.Empty)}</td>"));
                html.Append(row.ExitWords is { } exit
                    ? Invariant($"<td data-label=\"Its exit\" colspan=\"2\" class=\"oc-exit\">{Escaped(exit)}</td></tr>")
                    : row.Bought is null
                        ? Invariant($"<td data-label=\"Its exit\" colspan=\"2\" class=\"oc-exit\">{Escaped(row.Note ?? string.Empty)}</td></tr>")
                        : Invariant($"<td data-label=\"Stop: sell if it closes below\" class=\"oc-stop\"{FactMark(StopFact)}>{(row.Stop is { } stop ? OrderRow.Money(stop) + sells : "none")}</td><td data-label=\"Take profit\" class=\"oc-aim\"{FactMark(TakeProfitFact)}>{(row.TakeProfit is { } aim ? (row.TakeProfitPart is { } part ? Escaped(part) + " at " : string.Empty) + OrderRow.Money(aim) + sells : "none")}</td></tr>"));
            }

            html.Append("</tbody></table></div></div>");
        }

        nones.Add((OrderChanges.Filled, "Filled"));

        // Sales, orders to remove and the check's differences, a table each where they hold a row.
        foreach (var (list, heading, column) in new[]
        {
            (OrderChanges.Sold, "Sold", "What it sold at"),
            (OrderChanges.Ended, "To remove", "Why"),
            (OrderChanges.Differs, OrderChanges.DiffersHeading, "What the check read"),
        })
        {
            var lines = own.Where(change => change.List == list).ToArray();

            nones.Add((list, heading));

            if (lines.Length == 0)
            {
                continue;
            }

            // An order to remove says what happened and what to do at the broker, under a line saying what the list is.
            // see: Each order to remove says in a plain sentence what happened and what to do at the broker
            var removing = list == OrderChanges.Ended;

            html.Append(Section(list));
            html.Append(Group(null, heading, list, removing ? RemoveReasons.Lede : null));
            html.Append(Invariant($"<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-{list}\"><thead><tr><th>Stock</th><th>Rule</th><th>{Escaped(column)}</th></tr></thead><tbody>"));

            foreach (var change in lines)
            {
                var row = RowOf(change);
                // see: A sale on a close says when it sold and names the stop it closed under
                var note = removing ? RemoveReasons.Sentence(row.Note ?? string.Empty, summary.Night, row.Price)
                    : list == OrderChanges.Sold ? OrderChanges.LineAsDrawn(row.Note ?? string.Empty, HowItSells.WhoAtThatClose(change.Who, summary.Night))
                    : row.Note ?? string.Empty;

                html.Append(Row(change, row));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td><td data-label=\"{Escaped(column)}\"{(removing ? Invariant($" data-reason=\"{Escaped(row.Note ?? string.Empty)}\"") : string.Empty)}>{Escaped(note)}</td></tr>"));
            }

            html.Append("</tbody></table></div></div>");
        }

        // A line naming each list that holds nothing on the index.
        var without = nones.Where(none => Count(none.List) == 0).ToArray();

        if (without.Length > 0)
        {
            html.Append("<p class=\"oc-nones\" data-oc-nones>");
            html.Append(string.Concat(without.Select(none => Invariant($"<span class=\"oc-none\" data-oc-none=\"{none.List}\" data-none-of=\"oc-{key}-{none.List}\"><b>{Escaped(none.Heading)}:</b> none</span>"))));
            html.Append("</p>");
        }

        // The orders that could fill at the next open, closed until clicked.
        var near = own.Where(change => change.List == OrderChanges.CouldFill).ToArray();

        html.Append(Invariant($"<details class=\"oc-could\" data-oc-could=\"{near.Length}\"><summary><b>Could fill at the next open (<span data-oc-tally{Counting(OrderChanges.CouldFill)}>{Count(OrderChanges.CouldFill)}</span>)</b> · waiting orders within one typical day's move of their buy price, nearest first. Opens on a click.</summary>"));

        if (near.Length > 0)
        {
            html.Append(Section(OrderChanges.CouldFill));
            html.Append("<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-could-fill\"><thead><tr><th>Stock</th><th>Rule</th><th>How far</th></tr></thead><tbody>");

            foreach (var change in near)
            {
                var row = RowOf(change);
                var told = RecordOf(change, summary.Night, book) is { } waiting ? morning?.News.Of(change.Index, change.Who, change.Ticker, waiting.Listed) : null;

                html.Append(Row(change, row, told));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td><td data-label=\"How far\">{Escaped(row.Note ?? string.Empty)}</td></tr>"));
                html.Append(NewsRow(told, change.Ticker, 3));
            }

            html.Append("</tbody></table></div></div>");
        }

        if (near.Length == 0)
        {
            html.Append(Invariant($"<p class=\"empty\" data-oc-none=\"{OrderChanges.CouldFill}\" data-none-of=\"oc-{key}-{OrderChanges.CouldFill}\">None tonight.</p>"));
        }

        html.Append("</details></div>");

        return html.ToString();
    }

    // A line's row, or for a line written before the tables, its rule and its words.
    static OrderRow RowOf(OrderChange change) =>
        change.Row is { } row ? Core.Judge.PickerNames.Tested(change.Who) is not null ? row with { Rule = OrderChanges.RuleOf(change.Who) } : row : new OrderRow { Rule = OrderChanges.RuleOf(change.Who), Note = OrderChanges.NoteOf(change.Shown, change.Ticker, change.Who) };

    static string GroupOf(string? tag, string heading, string counting, int count, string? lede, string list) =>
        Invariant($"<div class=\"oc-group\">{(tag is null ? string.Empty : Invariant($"<span class=\"oc-tag{(list == HeldList ? " oc-tag-back" : string.Empty)}\">{Escaped(tag)}</span>"))}<h3>{Escaped(heading)}</h3><span class=\"oc-count\" data-oc-tally{counting}>{count}</span></div>")
        + (lede is null ? string.Empty : Invariant($"<p class=\"oc-glede\">{Escaped(lede)}</p>"));

    // A row with its index and the lines a broker is given for it, which the copy reads, and the counts it falls under; one whose
    // news stands in the row beneath is drawn as one with it.
    static string RowOpen(OrderChange change, string broker, string counted, string marks, bool told) =>
        Invariant($"<tr class=\"oc-row{(told ? " oc-told" : string.Empty)}\"{marks} data-index=\"{Escaped(change.Index)}\" data-ticker=\"{Escaped(change.Ticker)}\" data-broker=\"{Escaped(broker)}\" data-row-of=\"{counted}\" data-row-key=\"{Escaped(change.Index + "|" + change.Who + "|" + change.Ticker)}\">");

    static string NewsRow(OrderNewsSaid? told, string ticker, int columns) =>
        told is null ? string.Empty : Invariant($"<tr class=\"oc-news\" data-news-of=\"{Escaped(ticker)}\"><td colspan=\"{columns}\">{OrderNewsLine.Drawn(told)}</td></tr>");

    // An order in a broker's words with its price, and the small line beneath it; a line written before the tables its words alone.
    static string OrderCell(OrderRow row) =>
        row.Order is { } order
            ? Invariant($"<td data-label=\"Order\" class=\"oc-order\">{Escaped(order)}{(row.Price is { } price ? Invariant($"<b>{OrderRow.Money(price)}</b>") : string.Empty)}{(row.OrderNote is { } note ? Invariant($"<small>{Escaped(note)}</small>") : string.Empty)}</td>")
            : Invariant($"<td data-label=\"Order\" class=\"oc-order\">{Escaped(row.Note ?? string.Empty)}</td>");

    static string UntilWords(OrderRow row) => row.GoodUntil is { } until ? OrderChanges.Day(until) : "the open";

    static string StockCell(OrderChange change) =>
        Invariant($"<td class=\"oc-stock\" data-label=\"Stock\"><a class=\"name-link\" href=\"#/chart/{Uri.EscapeDataString(change.Ticker)}\">{Escaped(change.Ticker)}</a><small>{(change.Company is { Length: > 0 } company ? Marks.CompanyName.Drawn(company) + " · " : string.Empty)}{Escaped(IndexName(change.Index))}</small></td>");
}
