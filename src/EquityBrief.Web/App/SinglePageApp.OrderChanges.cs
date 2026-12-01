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
        ("partner", "The trained partner", true),
    ];

    // The tab a line belongs to, by its account: the rules', the picker's running version's, the partner's, a version of the
    // picker's as "AI picker version n", another of the picker's paper accounts as "AI picker" and its own name, and any other
    // paper account under its own name.
    public static (string Key, string Name, bool PaperOnly) OrderTabFor(string who)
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

        var name = OrderChanges.RuleOf(who);
        var version = System.Text.RegularExpressions.Regex.Match(name, "^Version (\\d+) of the AI stock picker$");

        name = version.Success ? "AI picker version " + version.Groups[1].Value
            : name.Contains("AI stock picker", StringComparison.Ordinal) ? "AI picker " + name.Replace("of the AI stock picker", string.Empty, StringComparison.Ordinal).Replace("the AI stock picker", string.Empty, StringComparison.Ordinal).Trim()
            : name;

        return (System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'), name, true);
    }

    public static string OrderTabOf(string who) => OrderTabFor(who).Key;

    static readonly string[] OrderIndices = ["GSPC", "MID", "SML"];

    static string IndexName(string code) => Universes.ByCode(code)?.Name ?? code;

    public static string OrderChangesCard(OrderSummary? summary, DateOnly? night)
    {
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
        body.Append(Invariant($"<div class=\"oc-actions\"><button type=\"button\" class=\"oc-btn\" data-oc-copy>{Escaped(CopyLabel)}</button><button type=\"button\" class=\"oc-btn\" data-oc-print{ReaderText.AsWordedMark}>{Escaped(PrintLabel)}</button><span class=\"oc-copied\" data-oc-copied hidden>Copied</span></div>"));

        (string Key, string Name, bool PaperOnly)[] tabs =
        [
            .. OrderTabs,
            .. summary.Changes.Select(change => OrderTabFor(change.Who)).Where(tab => !OrderTabs.Any(fixedTab => fixedTab.Key == tab.Key)).Distinct().OrderBy(tab => tab.Name, StringComparer.Ordinal),
        ];

        body.Append("<div class=\"oc-tabs\" role=\"tablist\">");

        foreach (var (key, name, paper) in tabs)
        {
            var own = summary.Changes.Where(change => OrderTabOf(change.Who) == key).ToArray();

            body.Append(Invariant($"<button type=\"button\" role=\"tab\" class=\"oc-tab{(key == tabs[0].Key ? " on" : string.Empty)}\" data-oc-tab=\"{key}\" aria-selected=\"{(key == tabs[0].Key ? "true" : "false")}\"><span class=\"oc-tab-n\"{ReaderText.AsWordedMark}>{Escaped(name)}{(paper ? "<span class=\"oc-paper\">(paper only)</span>" : string.Empty)}</span><small>{Escaped(TabLine(own))}</small></button>"));
        }

        body.Append("</div>");

        foreach (var (key, _, _) in tabs)
        {
            body.Append(OrderPanel(key, [.. summary.Changes.Where(change => OrderTabOf(change.Who) == key)], summary, key != tabs[0].Key));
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

    static string OrderPanel(string key, IReadOnlyList<OrderChange> own, OrderSummary summary, bool hidden)
    {
        var html = new StringBuilder();

        int Count(string list, string? index) => own.Where(change => change.List == list && (index is null || change.Index == index)).Select(change => (change.Index, change.Who, change.Ticker)).Distinct().Count();

        html.Append(Invariant($"<div class=\"oc-panel\" role=\"tabpanel\" data-oc-panel=\"{key}\"{(hidden ? " hidden" : string.Empty)}>"));

        // The index chips, each with how many lines of the tab it holds.
        html.Append("<div class=\"oc-chips\">");
        html.Append(Invariant($"<button type=\"button\" class=\"oc-chip on\" data-oc-index=\"all\">All indices</button>"));

        foreach (var code in OrderIndices)
        {
            html.Append(Invariant($"<button type=\"button\" class=\"oc-chip\" data-oc-index=\"{code}\">{Escaped(IndexName(code))} · {own.Count(change => change.Index == code).ToString(CultureInfo.InvariantCulture)}</button>"));
        }

        html.Append("</div><div class=\"oc-strip\">");

        foreach (var (list, words) in Strip)
        {
            var byIndex = string.Concat(OrderIndices.Select(code => Invariant($" data-{code.ToLowerInvariant()}=\"{Count(list, code)}\"")));

            html.Append(Invariant($"<div class=\"oc-n oc-n-{list}\" data-oc-count=\"{list}\" data-all=\"{Count(list, null)}\"{byIndex}><b>{Count(list, null)}</b><span>{Escaped(words)}</span></div>"));
        }

        html.Append("</div>");

        var nones = new List<string>();

        // New orders.
        var placing = own.Where(change => change.List == OrderChanges.NewOrders).ToArray();

        if (placing.Length > 0)
        {
            html.Append(Group("Place", "New orders", placing.Length, "Buy orders to put in before the open. Each fills only if the price comes down to it, or for a ranged buy, opens in its range."));
            html.Append("<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-new\"><thead><tr><th>Stock</th><th>Rule</th><th>Order</th><th class=\"r\">Shares</th><th class=\"r\">Cost</th><th class=\"r\">At risk</th><th>Good until</th></tr></thead><tbody>");

            foreach (var change in placing)
            {
                var row = RowOf(change);

                html.Append(RowOpen(change, row));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td>"));
                html.Append(row.Order is { } order
                    ? Invariant($"<td data-label=\"Order\" class=\"oc-order\">{Escaped(order)}{(row.Price is { } price ? Invariant($"<b>{OrderRow.Money(price)}</b>") : string.Empty)}{(row.OrderNote is { } note ? Invariant($"<small>{Escaped(note)}</small>") : string.Empty)}</td>")
                    : Invariant($"<td data-label=\"Order\" class=\"oc-order\">{Escaped(row.Note ?? string.Empty)}</td>"));
                html.Append(Invariant($"<td data-label=\"Shares\" class=\"r num\">{(row.Shares is { } shares ? shares.ToString("#,0", CultureInfo.InvariantCulture) : "not sized")}{(row.AtTheTop && row.Shares is not null ? "<small>at the top</small>" : string.Empty)}</td>"));
                html.Append(Invariant($"<td data-label=\"Cost\" class=\"r num\">{(row.Cost is { } cost ? OrderChanges.Dollars(cost) : string.Empty)}{(row.Capped ? "<small>capped at 10%</small>" : string.Empty)}</td>"));
                html.Append(Invariant($"<td data-label=\"At risk\" class=\"r num\">{(row.AtRisk is { } risk ? OrderChanges.Dollars(risk) : Escaped(row.AtRiskWords ?? string.Empty))}</td>"));
                html.Append(Invariant($"<td data-label=\"Good until\">{(row.GoodUntil is { } until ? OrderChanges.Day(until) : "the open")}</td></tr>"));
            }

            html.Append("</tbody></table></div>");
        }
        else
        {
            nones.Add("New orders");
        }

        // Fills, with the exits to set.
        var filled = own.Where(change => change.List == OrderChanges.Filled).ToArray();

        if (filled.Length > 0)
        {
            html.Append(Group("Set exits", "Filled on " + OrderChanges.Day(summary.Night), filled.Length, "Bought during the session. Put in the stop and the take-profit as sell orders."));
            html.Append("<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-filled\"><thead><tr><th>Stock</th><th>Rule</th><th class=\"r\">Bought</th><th class=\"r\">Shares</th><th>Stop: sell if it closes below</th><th>Take profit</th></tr></thead><tbody>");

            foreach (var change in filled)
            {
                var row = RowOf(change);

                html.Append(RowOpen(change, row));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td>"));
                html.Append(Invariant($"<td data-label=\"Bought\" class=\"r num\">{(row.Bought is { } paid ? OrderRow.Money(paid) : string.Empty)}</td>"));
                html.Append(Invariant($"<td data-label=\"Shares\" class=\"r num\">{(row.Shares is { } shares ? shares.ToString("#,0", CultureInfo.InvariantCulture) : string.Empty)}</td>"));
                html.Append(row.ExitWords is { } exit
                    ? Invariant($"<td data-label=\"Its exit\" colspan=\"2\" class=\"oc-exit\">{Escaped(exit)}</td></tr>")
                    : row.Bought is null
                        ? Invariant($"<td data-label=\"Its exit\" colspan=\"2\" class=\"oc-exit\">{Escaped(row.Note ?? string.Empty)}</td></tr>")
                        : Invariant($"<td data-label=\"Stop: sell if it closes below\" class=\"oc-stop\">{(row.Stop is { } stop ? OrderRow.Money(stop) : "none")}</td><td data-label=\"Take profit\" class=\"oc-aim\">{(row.TakeProfit is { } aim ? OrderRow.Money(aim) : "none")}</td></tr>"));
            }

            html.Append("</tbody></table></div>");
        }
        else
        {
            nones.Add("Filled");
        }

        // Sales, orders to remove and the check's differences, a table each where they hold a row.
        foreach (var (list, heading, column) in new[]
        {
            (OrderChanges.Sold, "Sold", "What it sold at"),
            (OrderChanges.Ended, "To remove", "Why"),
            (OrderChanges.Differs, OrderChanges.DiffersHeading, "What the check read"),
        })
        {
            var lines = own.Where(change => change.List == list).ToArray();

            if (lines.Length == 0)
            {
                nones.Add(heading);

                continue;
            }

            html.Append(Group(null, heading, lines.Length, null));
            html.Append(Invariant($"<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-{list}\"><thead><tr><th>Stock</th><th>Rule</th><th>{Escaped(column)}</th></tr></thead><tbody>"));

            foreach (var change in lines)
            {
                var row = RowOf(change);

                html.Append(RowOpen(change, row));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td><td data-label=\"{Escaped(column)}\">{Escaped(row.Note ?? string.Empty)}</td></tr>"));
            }

            html.Append("</tbody></table></div>");
        }

        if (nones.Count > 0)
        {
            html.Append(Invariant($"<p class=\"oc-nones\" data-oc-nones>{string.Join(" · ", nones.Select(name => Invariant($"<b>{Escaped(name)}:</b> none")))}</p>"));
        }

        // The orders that could fill at the next open, closed until clicked.
        var near = own.Where(change => change.List == OrderChanges.CouldFill).ToArray();

        html.Append(Invariant($"<details class=\"oc-could\" data-oc-could=\"{near.Length}\"><summary><b>Could fill at the next open ({near.Length})</b> · waiting orders within one typical day's move of their buy price, nearest first. Opens on a click.</summary>"));

        if (near.Length > 0)
        {
            html.Append("<div class=\"tbl-wrap\"><table class=\"oc-tbl oc-could-fill\"><thead><tr><th>Stock</th><th>Rule</th><th>How far</th></tr></thead><tbody>");

            foreach (var change in near)
            {
                var row = RowOf(change);

                html.Append(RowOpen(change, row));
                html.Append(StockCell(change));
                html.Append(Invariant($"<td data-label=\"Rule\" data-as-worded>{Escaped(row.Rule)}</td><td data-label=\"How far\">{Escaped(row.Note ?? string.Empty)}</td></tr>"));
            }

            html.Append("</tbody></table></div>");
        }
        else
        {
            html.Append("<p class=\"empty\">None tonight.</p>");
        }

        html.Append("</details></div>");

        return html.ToString();
    }

    // A line's row, or for a line written before the tables, its rule and its words.
    static OrderRow RowOf(OrderChange change) =>
        change.Row ?? new OrderRow { Rule = OrderChanges.RuleOf(change.Who), Note = OrderChanges.NoteOf(change.Shown, change.Ticker, change.Who) };

    static string Group(string? tag, string heading, int count, string? lede) =>
        Invariant($"<div class=\"oc-group\">{(tag is null ? string.Empty : Invariant($"<span class=\"oc-tag\">{Escaped(tag)}</span>"))}<h3>{Escaped(heading)}</h3><span class=\"oc-count\">{count}</span></div>")
        + (lede is null ? string.Empty : Invariant($"<p class=\"oc-glede\">{Escaped(lede)}</p>"));

    // A row with its index and the lines a broker is given for it, which the copy reads.
    static string RowOpen(OrderChange change, OrderRow row) =>
        Invariant($"<tr class=\"oc-row\" data-index=\"{Escaped(change.Index)}\" data-ticker=\"{Escaped(change.Ticker)}\" data-broker=\"{Escaped(string.Join("\n", row.BrokerLines(change.Ticker)))}\">");

    static string StockCell(OrderChange change) =>
        Invariant($"<td class=\"oc-stock\" data-label=\"Stock\"><a class=\"name-link\" href=\"#/chart/{Uri.EscapeDataString(change.Ticker)}\">{Escaped(change.Ticker)}</a><small>{(change.Company is { Length: > 0 } company ? Escaped(company) + " · " : string.Empty)}{Escaped(IndexName(change.Index))}</small></td>");
}
