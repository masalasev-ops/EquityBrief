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
    // The night's run has written the day, so its rows leave the page.
    public bool Written => Newest is { } newest && newest >= Day;

    // The stocks that reached their price today, a buy price or a take-profit, each once.
    public int Reached => Buys.Concat(TakeProfits).Select(row => row.Ticker).Distinct(StringComparer.Ordinal).Count();
}

// A page of its own under the latest ideas for every stock that reached its price
// during the session, drawn to their approved mockup: the last and the next check and how many orders and trades were read,
// then a group for each state with its count, each row with its light and a link to its plan or trade; the group of those not
// reached closed until clicked. The night's run stays the record of every fill and sale, and a day's rows leave the page once
// it has written the day.
// see: Reached today lists each order and trade the day's checks saw reach its price with its light until the night writes the day
public sealed partial class SinglePageApp
{
    public const string ReachedTitle = "Reached today";

    public const string NothingYet = "Nothing reached its price yet today.";

    public static string NextWords((DateOnly Day, TimeOnly Slot) next, DateOnly today) =>
        next.Day == today
            ? ReachChecks.Words(next.Slot)
            : next.Day.ToString("d MMM", CultureInfo.InvariantCulture) + " at " + ReachChecks.Words(next.Slot) + " ET";

    public static string ClosedWords((DateOnly Day, TimeOnly Slot) next) =>
        "The market is closed today; the next check is " + next.Day.ToString("d MMM", CultureInfo.InvariantCulture) + " at " + ReachChecks.Words(next.Slot) + " ET.";

    // Home's one line under the night's summary, none where nothing reached its price today.
    public static string HomeReachedLine(ReachedView? view, UniverseChoice reading) =>
        view is { Session: true, Written: false, Reached: > 0 } shown
            ? Invariant($"<p class=\"home-reached\" data-reached=\"{shown.Reached}\"><i class=\"lamp\" style=\"--d:12px\" aria-hidden=\"true\"></i>{shown.Reached} {(shown.Reached == 1 ? "stock" : "stocks")} reached {(shown.Reached == 1 ? "its" : "their")} price today. <a href=\"{ReachedRoute}{(reading == Universes.Large ? string.Empty : "?" + Universes.Query + "=" + reading.Word)}\">See Reached today</a></p>")
            : string.Empty;

    public string ReachedRegion(ReachedView view, UniverseChoice chosen, string selector = "")
    {
        var html = new StringBuilder();

        html.Append(Invariant($"<section class=\"reached\" data-index=\"{Escaped(chosen.Code)}\" data-day=\"{view.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\" data-reached=\"{view.Reached}\" data-written=\"{(view.Written ? "true" : "false")}\">"));
        html.Append(Cards.Masthead(ReachedTitle + ": " + chosen.Titled, $"<span class=\"m-screen\">{ReachedTitle}: {Escaped(chosen.Titled)}</span>", "The session's checks, from delayed quotes"));
        html.Append(selector);
        html.Append(Invariant($"<h1 class=\"rt-h\">{ReachedTitle}</h1>"));
        html.Append(Invariant($"<p class=\"lede\">Every stock that reached its price during today's session, on the {Escaped(chosen.Name)}. Checked at 10 am, 3 pm and 4:30 pm ET, from quotes delayed about 15 minutes. The evening run stays the record of what was bought and sold.</p>"));

        if (!view.Session)
        {
            html.Append(Invariant($"<p class=\"rt-none\" data-reached-state=\"closed\">{Escaped(ClosedWords(view.Next))}</p></section>"));

            return html.ToString();
        }

        if (view.Written)
        {
            html.Append(Invariant($"<p class=\"rt-none\" data-reached-state=\"written\">The night's run has written {view.Day.ToString("d MMM", CultureInfo.InvariantCulture)}, so its fills and sales are on Paper trading; the next check is {Escaped(NextWords(view.Next, view.Day))}.</p></section>"));

            return html.ToString();
        }

        if (view.Last is not { } last)
        {
            html.Append(Invariant($"<p class=\"rt-none\" data-reached-state=\"waiting\">No check has run yet today; the first is at {Escaped(NextWords(view.Next, view.Day))}.</p></section>"));

            return html.ToString();
        }

        html.Append(Invariant($"<div class=\"rt-status\"><i class=\"lamp\" style=\"--d:16px\" aria-hidden=\"true\"></i><span>Last checked at <b>{ReachChecks.Words(last)}</b>{(view.Next.Day == view.Day ? " · next check at " + ReachChecks.Words(view.Next.Slot) : string.Empty)} · {view.Orders} waiting {(view.Orders == 1 ? "order" : "orders")} and {view.Trades} open {(view.Trades == 1 ? "trade" : "trades")} checked</span></div>"));

        if (view.Buys.Count + view.TakeProfits.Count + view.Below.Count == 0)
        {
            html.Append(Invariant($"<p class=\"rt-none\" data-reached-state=\"none\">{NothingYet} Last checked at {ReachChecks.Words(last)}.</p>"));
        }

        if (view.Buys.Count > 0)
        {
            html.Append(Group("buy", "lamp", string.Empty, "Reached its buy price", "The day's low came down to the buy price. An order placed before the open would have filled.", view.Buys.Count, view.Buys.Count == 1 ? "stock" : "stocks",
                ["Stock", "Picked", "Buy price", "Day low", "Reached at"], view.Buys, chosen, row => Picked(row, chosen), "See the plan"));
        }

        if (view.TakeProfits.Count > 0)
        {
            html.Append(Group("take-profit", "lamp", string.Empty, "Reached its take-profit", "An open trade's day high reached its take-profit. A sell order at that price would have filled.", view.TakeProfits.Count, view.TakeProfits.Count == 1 ? "trade" : "trades",
                ["Stock", "Held since", "Take-profit", "Day high", "Reached at"], view.TakeProfits, chosen, row => Held(row, chosen), "See the trade"));
        }

        if (view.Below.Count > 0)
        {
            html.Append(Group("stop", "lamp amber", " warnline", "Below its stop now", "Trading under the stop during the day. It sells only if it closes below, so nothing is sold yet.", view.Below.Count, view.Below.Count == 1 ? "trade" : "trades",
                ["Stock", "Held since", "Stop", "Now, delayed", "Seen at"], view.Below, chosen, row => Held(row, chosen), "See the trade"));
        }

        // Everything else checked today, closed until clicked.
        html.Append(Invariant($"<details class=\"grp quiet\" data-group=\"not-yet\"><summary class=\"gh\"><i class=\"lamp off\" style=\"--d:22px\" aria-hidden=\"true\"></i><div><b>Not reached yet</b><span>Everything else checked today, still away from its price. Opens on a click.</span></div><em>{view.NotYet.Count} not reached</em></summary>"));

        if (view.NotYet.Count > 0)
        {
            html.Append("<div class=\"tbl-wrap\"><table class=\"rt\"><thead><tr><th></th><th>Stock</th><th>Picked or held</th><th>Watching</th><th>Price</th></tr></thead><tbody>");

            foreach (var row in view.NotYet)
            {
                html.Append(Invariant($"<tr data-ticker=\"{Escaped(row.Ticker)}\"><td><i class=\"lamp off\" style=\"--d:16px\" aria-hidden=\"true\"></i></td><td>{Stock(row)}</td><td>{Escaped(row.HeldSince is null ? Picked(row, chosen) : Held(row, chosen))}</td><td>{Escaped(Watching(row.Kind))}</td><td class=\"num\">${Figures.Price(row.Price)}</td></tr>"));
            }

            html.Append("</tbody></table></div>");
        }

        html.Append("</details></section>");

        return html.ToString();
    }

    static string Watching(string kind) => kind switch
    {
        ReachChecks.TakeProfit => "its take-profit",
        ReachChecks.Stop => "its stop",
        _ => "its buy price",
    };

    string Group(string key, string lamp, string tone, string title, string meaning, int count, string unit, IReadOnlyList<string> headings, IReadOnlyList<ReachedRowView> rows, UniverseChoice chosen, Func<ReachedRowView, string> when, string go)
    {
        var html = new StringBuilder();

        html.Append(Invariant($"<section class=\"grp{tone}\" data-group=\"{key}\"><div class=\"gh\"><i class=\"{lamp}\" style=\"--d:22px\" aria-hidden=\"true\"></i><div><b>{Escaped(title)}</b><span>{Escaped(meaning)}</span></div><em>{count} {unit}</em></div>"));
        html.Append("<div class=\"tbl-wrap\"><table class=\"rt\"><thead><tr><th></th>");

        foreach (var heading in headings)
        {
            html.Append(Invariant($"<th>{Escaped(heading)}</th>"));
        }

        html.Append("<th></th></tr></thead><tbody>");

        foreach (var row in rows)
        {
            html.Append(Invariant($"<tr data-ticker=\"{Escaped(row.Ticker)}\" data-key=\"{Escaped(row.Key)}\"><td><i class=\"{lamp}\" style=\"--d:18px\" aria-hidden=\"true\"></i></td><td>{Stock(row)}</td><td>{Escaped(when(row))}</td>"));
            html.Append(Invariant($"<td class=\"num\">${Figures.Price(row.Price)}</td><td class=\"num\">{(row.Seen is { } seen ? "$" + Figures.Price(seen) : NoFigure)}</td><td>{ReachChecks.Words(row.Slot)}</td>"));
            html.Append(Invariant($"<td><a href=\"{Escaped(LinkOf(row, chosen))}\">{go}</a></td></tr>"));
        }

        html.Append("</tbody></table></div></section>");

        return html.ToString();
    }

    static string Stock(ReachedRowView row) =>
        Invariant($"<b>{Escaped(row.Ticker)}</b>{(row.Company is { Length: > 0 } company ? Invariant($"<small>{Escaped(company)}</small>") : string.Empty)}");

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

    // A live rule's order opens its plan, the picker's and the partner's their page, and a trade its stock's own page.
    static string LinkOf(ReachedRowView row, UniverseChoice chosen) =>
        row.HeldSince is not null ? "#/name/" + Uri.EscapeDataString(row.Ticker)
        : row.Rule ? MarkRenderer.PlanHref(row.Ticker, chosen.Word)
        : PickerTabRoute + (chosen == Universes.Large ? string.Empty : "?" + Universes.Query + "=" + chosen.Word);
}
