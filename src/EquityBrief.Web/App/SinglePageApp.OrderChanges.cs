using System.Globalization;
using System.Text;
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

        name = version.Success ? Core.Judge.PickerNames.OnPaper(int.Parse(version.Groups[1].Value, CultureInfo.InvariantCulture)) : name;

        return (System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'), name, true);
    }

    public static string OrderTabOf(string who) => OrderTabFor(who).Key;

    static readonly string[] OrderIndices = ["GSPC", "MID", "SML"];

    static string IndexName(string code) => Universes.ByCode(code)?.Name ?? code;

    public const string CopyAllLabel = "Copy all three indices";

    // The open tab's lines for a broker on each of the three indices, each index's under its name and one with none left out,
    // which the one control joining the three copies.
    // see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
    public static string AllIndicesLines(IEnumerable<OrderChange> own) =>
        string.Join("\n\n", OrderIndices
            .Select(code => (Code: code, Lines: own.Where(change => change.Index == code).SelectMany(change => RowOf(change).BrokerLines(change.Ticker)).Where(line => line.Length > 0).ToArray()))
            .Where(index => index.Lines.Length > 0)
            .Select(index => IndexName(index.Code) + "\n" + string.Join("\n", index.Lines)));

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

    // The night's order changes on the index the page reads.
    public static string OrderChangesCard(OrderSummary? written, DateOnly? night, string index, OrderStatusBook? book = null)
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
        body.Append("<p class=\"lede oc-lede\">Every figure read from the paper accounts, each sized on its own account's worth at its risk a trade and at most 10% in one stock.</p>");
        body.Append(Invariant($"<div class=\"oc-actions\"><button type=\"button\" class=\"oc-btn\" data-oc-copy>{Escaped(CopyLabel)}</button><button type=\"button\" class=\"oc-btn\" data-oc-copy-all>{Escaped(CopyAllLabel)}</button><button type=\"button\" class=\"oc-btn\" data-oc-print{ReaderText.AsWordedMark}>{Escaped(PrintLabel)}</button><span class=\"oc-copied\" data-oc-copied hidden>Copied</span></div>"));

        (string Key, string Name, bool PaperOnly)[] tabs =
        [
            .. OrderTabs,
            .. written!.Changes.Select(change => OrderTabFor(change.Who)).Where(tab => !OrderTabs.Any(fixedTab => fixedTab.Key == tab.Key)).Distinct().OrderBy(tab => tab.Name, StringComparer.Ordinal),
        ];

        body.Append("<div class=\"oc-tabs\" role=\"tablist\">");

        foreach (var (key, name, paper) in tabs)
        {
            var own = summary.Changes.Where(change => OrderTabOf(change.Who) == key).ToArray();

            body.Append(Invariant($"<button type=\"button\" role=\"tab\" class=\"oc-tab{(key == tabs[0].Key ? " on" : string.Empty)}\" data-oc-tab=\"{key}\" aria-selected=\"{(key == tabs[0].Key ? "true" : "false")}\"><span class=\"oc-tab-n\"{ReaderText.AsWordedMark}>{Escaped(name)}{(paper && !name.Contains(" on paper", StringComparison.Ordinal) ? "<span class=\"oc-paper\">(paper only)</span>" : string.Empty)}</span><small>{Escaped(TabLine(own))}</small></button>"));
        }

        body.Append("</div>");

        foreach (var (key, _, _) in tabs)
        {
            body.Append(OrderPanel(key, [.. summary.Changes.Where(change => OrderTabOf(change.Who) == key)], summary, key != tabs[0].Key, AllIndicesLines(written.Changes.Where(change => OrderTabOf(change.Who) == key)), book));
        }

        return Invariant($"<section class=\"card oc-card\" id=\"order-changes\" data-card=\"order-changes\" data-changes=\"{summary.Changes.Count.ToString(CultureInfo.InvariantCulture)}\"><div class=\"card-h\"><div><h2>Order changes</h2></div></div><div class=\"card-b\">{body}</div></section>");
    }

    // A tab's small line: its orders to place, fills to set and sales, each order once.
    static string TabLine(IReadOnlyList<OrderChange> own)
    {
        int Count(string list) => own.Where(change => change.List == list).Select(change => (change.Index, change.Who, change.Ticker)).Distinct().Count();

        var parts = new List<string>();

        if (Count(OrderChanges.NewOrders) is var placing and > 0)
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

    static string OrderPanel(string key, IReadOnlyList<OrderChange> own, OrderSummary summary, bool hidden, string allIndices, OrderStatusBook? book)
    {
        var html = new StringBuilder();

        int Count(string list) => own.Where(change => change.List == list).Select(change => (change.Index, change.Who, change.Ticker)).Distinct().Count();

        // From the operator's order of 2026-12-02, Stage C: every count the panel draws names what it counts, and every row it
        // counts the same name, so the site sweep holds each to the rows drawn.
        // see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
        string Counting(string list) => Invariant($" data-count-of=\"oc-{key}-{list}\" data-count=\"{Count(list)}\"");

        html.Append(Invariant($"<div class=\"oc-panel\" role=\"tabpanel\" data-oc-panel=\"{key}\" data-oc-all=\"{Escaped(allIndices)}\"{(hidden ? " hidden" : string.Empty)}>"));
        html.Append("<div class=\"oc-strip\">");

        foreach (var (list, words) in Strip)
        {
            html.Append(Invariant($"<div class=\"oc-n oc-n-{list}\" data-oc-count=\"{list}\"{Counting(list)}><b>{Count(list)}</b><span>{Escaped(words)}</span></div>"));
        }

        html.Append("</div>");

        var nones = new List<(string List, string Heading)>();

        string Section(string list) => Invariant($"<div class=\"oc-list\" data-oc-list=\"{list}\">");

        string Row(OrderChange change, OrderRow row) => RowOpen(change, row, Invariant($"oc-{key} oc-{key}-{change.List}"), OrderMarks(change, summary.Night, book));

        string Group(string? tag, string heading, string list, string? lede) => GroupOf(tag, heading, Counting(list), Count(list), lede);

        // New orders.
        var placing = own.Where(change => change.List == OrderChanges.NewOrders).ToArray();

        if (placing.Length > 0)
        {
            html.Append(Section(OrderChanges.NewOrders));
            html.Append(Group("Place", "New orders", OrderChanges.NewOrders, "Buy orders to put in before the open. Each fills only if the price comes down to it, or for a ranged buy, opens in its range."));
            html.Append("<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-new\"><thead><tr><th>Stock</th><th>Rule</th><th>Order</th><th class=\"r\">Shares</th>" + Meanings.Short("Cost", CostMeaning, "r") + "<th class=\"r\">At risk if sold at its stop</th><th>Good until</th></tr></thead><tbody>");

            foreach (var change in placing)
            {
                var row = RowOf(change);

                html.Append(Row(change, row));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td>"));
                html.Append(row.Order is { } order
                    ? Invariant($"<td data-label=\"Order\" class=\"oc-order\">{Escaped(order)}{(row.Price is { } price ? Invariant($"<b>{OrderRow.Money(price)}</b>") : string.Empty)}{(row.OrderNote is { } note ? Invariant($"<small>{Escaped(note)}</small>") : string.Empty)}</td>")
                    : Invariant($"<td data-label=\"Order\" class=\"oc-order\">{Escaped(row.Note ?? string.Empty)}</td>"));
                html.Append(Invariant($"<td data-label=\"Shares\" class=\"r num\" data-shares{FactMark(SharesFact)}>{(row.Shares is { } shares ? shares.ToString("#,0", CultureInfo.InvariantCulture) : "not sized")}{(row.AtTheTop && row.Shares is not null ? "<small>at the top</small>" : string.Empty)}</td>"));
                html.Append(Invariant($"<td data-label=\"Cost\" class=\"r num\"{FactMark(CostFact)}>{(row.Cost is { } cost ? OrderChanges.Dollars(cost) : string.Empty)}{(row.Capped ? "<small>capped at 10%</small>" : string.Empty)}</td>"));
                html.Append(Invariant($"<td data-label=\"At risk if sold at its stop\" class=\"r num\">{(row.AtRisk is { } risk ? OrderChanges.Dollars(risk) : Escaped(row.AtRiskWords ?? string.Empty))}</td>"));
                html.Append(Invariant($"<td data-label=\"Good until\">{(row.GoodUntil is { } until ? OrderChanges.Day(until) : "the open")}</td></tr>"));
            }

            html.Append("</tbody></table></div></div>");
        }

        nones.Add((OrderChanges.NewOrders, "New orders"));

        // Fills, with the exits to set.
        var filled = own.Where(change => change.List == OrderChanges.Filled).ToArray();

        if (filled.Length > 0)
        {
            html.Append(Section(OrderChanges.Filled));
            // see: One function states how an account sells and every page states an exit by it
            html.Append(Group("Its exits", "Filled on " + OrderChanges.Day(summary.Night), OrderChanges.Filled, "Bought during the session. " + HowItSells.ToTradeAsItDoes(filled.Any(change => SetupNames.IsBook(change.Who)), filled.Any(change => !SetupNames.IsBook(change.Who)))));
            html.Append("<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-filled\"><thead><tr><th>Stock</th><th>Rule</th><th class=\"r\">Bought</th><th class=\"r\">Shares</th>" + Meanings.Short("Stop", "Stop: sells on a close below") + Meanings.Short("Take-profit", "Take-profit: sells on a close at or above") + "</tr></thead><tbody>");

            foreach (var change in filled)
            {
                var row = RowOf(change);
                var sells = "<small>" + HowItSells.Short(SetupNames.IsBook(change.Who)) + "</small>";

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
                    : list == OrderChanges.Sold ? OrderChanges.LineAsDrawn(row.Note ?? string.Empty, SetupNames.IsBook(change.Who))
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

                html.Append(Row(change, row));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td><td data-label=\"How far\">{Escaped(row.Note ?? string.Empty)}</td></tr>"));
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
        change.Row is { } row ? Core.Judge.PickerNames.Skips(change.Who) ? row with { Rule = OrderChanges.RuleOf(change.Who) } : row : new OrderRow { Rule = OrderChanges.RuleOf(change.Who), Note = OrderChanges.NoteOf(change.Shown, change.Ticker, change.Who) };

    static string GroupOf(string? tag, string heading, string counting, int count, string? lede) =>
        Invariant($"<div class=\"oc-group\">{(tag is null ? string.Empty : Invariant($"<span class=\"oc-tag\">{Escaped(tag)}</span>"))}<h3>{Escaped(heading)}</h3><span class=\"oc-count\" data-oc-tally{counting}>{count}</span></div>")
        + (lede is null ? string.Empty : Invariant($"<p class=\"oc-glede\">{Escaped(lede)}</p>"));

    // A row with its index and the lines a broker is given for it, which the copy reads, and the counts it falls under.
    static string RowOpen(OrderChange change, OrderRow row, string counted, string marks) =>
        Invariant($"<tr class=\"oc-row\"{marks} data-index=\"{Escaped(change.Index)}\" data-ticker=\"{Escaped(change.Ticker)}\" data-broker=\"{Escaped(string.Join("\n", row.BrokerLines(change.Ticker)))}\" data-row-of=\"{counted}\" data-row-key=\"{Escaped(change.Index + "|" + change.Who + "|" + change.Ticker)}\">");

    static string StockCell(OrderChange change) =>
        Invariant($"<td class=\"oc-stock\" data-label=\"Stock\"><a class=\"name-link\" href=\"#/chart/{Uri.EscapeDataString(change.Ticker)}\">{Escaped(change.Ticker)}</a><small>{(change.Company is { Length: > 0 } company ? Marks.CompanyName.Drawn(company) + " · " : string.Empty)}{Escaped(IndexName(change.Index))}</small></td>");
}
