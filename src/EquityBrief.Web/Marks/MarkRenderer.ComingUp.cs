using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// What is due over the next ten trading days from a night, with each account's name, each stock's company and its close on the night.
public sealed record ComingUpView(
    DateOnly Night,
    IReadOnlyList<ComingDay> Days,
    Func<OrderStatus, string> Account,
    IReadOnlyDictionary<string, string?> Companies,
    Func<string, decimal?> Close);

// Accounts' card of what is coming up: the ten trading days in a strip, a choice for each kind, and each day's lines beneath with a
// day holding none saying so; and a stock's own page drawing its own days from the same.
// see: What is coming up for the open trades and waiting orders is worked by one function that Accounts and a stock's page both draw
public sealed partial class MarkRenderer
{
    public const string ComingUpHeading = "The next 10 trading days for the open trades and waiting orders";

    public const string ComingUpOwnHeading = "What is coming up for it";

    // The days holding something that stand open before the rest are folded, and the dots a day of the strip draws.
    public const int ComingDaysOpen = 5;

    public const int ComingDots = 6;

    // Labels of a day and no sentences, since as many days say one as hold nothing.
    public const string NothingDue = "Nothing due for an open trade or a waiting order";

    public const string MarketClosedDay = "No trade can buy or sell, and a time limit does not count the day";

    public static string ComingUpCard(ComingUpView view)
    {
        ComingEvent[] due = [.. view.Days.SelectMany(day => day.Events)];
        var next = view.Days.FirstOrDefault(day => day.Trades)?.On;
        var html = new StringBuilder(CardSummary("Earnings reports, ex-dividend dates, time limits ending, orders reaching their last day and reshuffles, for every stock an account holds or is waiting to buy. Press a day to go to it."));

        html.Append(FormattableString.Invariant($"<div data-choices data-coming=\"{due.Length}\" data-night=\"{view.Night:yyyy-MM-dd}\"><div class=\"cg-strip\">"));

        foreach (var day in view.Days)
        {
            var said = !day.Trades ? "market closed" : day.Events.Count == 0 ? "nothing due" : FormattableString.Invariant($"{day.Events.Count:#,0} due");
            var dots = string.Concat(day.Events.Take(ComingDots).Select(one => $"<i class=\"cg-{one.Kind}\"></i>"));

            html.Append(FormattableString.Invariant($"<button type=\"button\" class=\"cg-cell{(day.Trades ? string.Empty : " closed")}\" data-coming-day=\"{day.On:yyyy-MM-dd}\" data-due=\"{day.Events.Count}\"><b>{WeekDay(day.On)}</b><span>{said}</span><span class=\"cg-dots\" aria-hidden=\"true\">{dots}</span></button>"));
        }

        html.Append("</div><p class=\"cg-keys\">");
        html.Append(string.Concat(ComingUp.Kinds.Select(kind => $"<span><i class=\"cg-{kind.Kind}\"></i>{Escaped(kind.Key)}</span> ")));
        html.Append("</p><div class=\"rule-links on-chips\" role=\"group\" aria-label=\"Show\">");
        html.Append(ChangeChoice(string.Empty, ChangesEverything, due.Length));
        html.Append(string.Concat(ComingUp.Kinds.Select(kind => ChangeChoice(kind.Kind, kind.Choice, due.Count(one => one.Kind == kind.Kind)))));
        html.Append("</div>");

        var fifth = view.Days.Where(day => day.Events.Count > 0).Select(day => (DateOnly?)day.On).Skip(ComingDaysOpen - 1).FirstOrDefault();
        ComingDay[] open = [.. view.Days.Where(day => fifth is not { } last || day.On <= last)];
        ComingDay[] folded = [.. view.Days.Skip(open.Length)];

        html.Append(string.Concat(open.Select(day => ComingDayOf(view, day, next))));

        if (folded.Length > 0)
        {
            html.Append(FormattableString.Invariant($"<details class=\"cg-more\" data-opens><summary>The other {(folded.Length == 1 ? "day" : folded.Length + " days")}, {folded.Sum(day => day.Events.Count):#,0} due</summary>{string.Concat(folded.Select(day => ComingDayOf(view, day, next)))}</details>"));
        }

        return html.Append("</div><p class=\"card-note\">" + Escaped(ComingUpFoot) + "</p>").ToString();
    }

    public const string ComingUpFoot = "Report dates are the earnings calendar's, and one it does not hold is estimated from the company's report a year before and says so. Ex-dividend dates are the declared ones, and a stock opens lower that day by about its dividend. A trade whose time limit ends sells at the next open, unless its stop or take-profit sells it first. An order that has not bought by the close of its last day ends unfilled.";

    static string ComingDayOf(ComingUpView view, ComingDay day, DateOnly? next)
    {
        var aside = !day.Trades ? " <small>market closed</small>" : day.On == next ? " <small>the next trading day</small>" : string.Empty;
        var nothing = !day.Trades ? $"<p class=\"cg-nothing\" data-nc-of=\"none\">{MarketClosedDay}</p>" : day.Events.Count == 0 ? $"<p class=\"cg-nothing\" data-nc-of=\"none\">{NothingDue}</p>" : string.Empty;

        return FormattableString.Invariant($"<section class=\"cg-day\" data-day=\"{day.On:yyyy-MM-dd}\"><h3>{WeekDay(day.On)}{aside}</h3>{nothing}{string.Concat(day.Events.Select(one => ComingLine(view, one)))}</section>");
    }

    static string ComingLine(ComingUpView view, ComingEvent one)
    {
        var (what, beneath) = ComingWords(view, one);
        var stands = one.Kind switch
        {
            ComingUp.Limit => ComingStands(view, one.Held),
            ComingUp.LastDay => view.Close(one.Ticker!) is { } now ? "Its price now is " + DollarsOf(now) : string.Empty,
            _ => beneath,
        };
        var company = one.Ticker is { } ticker && view.Companies.GetValueOrDefault(ticker) is { Length: > 0 } named ? FormattableString.Invariant($"<small data-copy-company>{Escaped(named)}</small>") : string.Empty;
        var stock = one.Ticker is { } of ? $"<a class=\"name-link\" href=\"#/chart/{Uri.EscapeDataString(of)}\">{Escaped(of)}</a>{company}" : $"<b>{Escaped(Holdings(one.Held.Count))}</b>";
        var accounts = one.Family is { } family ? FamilyMark(family) : ComingAccounts(view, one.Held);
        var keys = string.Join('\n', one.Held.Select(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed)));

        return FormattableString.Invariant($"<div class=\"cg-line\" data-nc-of=\"{one.Kind}\" data-on=\"{one.On:yyyy-MM-dd}\" data-keys=\"{Escaped(keys)}\"><i class=\"cg-{one.Kind}\"></i><div class=\"cg-stock\">{stock}</div><div class=\"cg-account\">{accounts}</div><div class=\"cg-said\">{Escaped(what)}{(stands.Length == 0 ? string.Empty : $"<small>{Escaped(stands)}</small>")}</div></div>");
    }

    static string Holdings(int count) => count switch { 0 => "No holding", 1 => "1 holding", _ => FormattableString.Invariant($"{count:#,0} holdings") };

    // Each account holding or waiting on the stock once: a strategy its mark, and the picker's accounts their names.
    static string ComingAccounts(ComingUpView view, IReadOnlyList<OrderStatus> held) =>
        string.Join("<br>", held.Select(state => state.Family is { } family ? FamilyMark(family) : Escaped(view.Account(state))).Distinct(StringComparer.Ordinal));

    // What is due and the line beneath it. A trade sells as its plan says it does, and nothing here says more than its plan holds.
    static (string What, string Beneath) ComingWords(ComingUpView view, ComingEvent one) => one.Kind switch
    {
        ComingUp.Earnings => (
            one.Report switch
            {
                { EstimatedFrom: { } from } => "Reports earnings about this day, estimated from its report of " + DateWords.Of(from) + " a year on",
                { Timing: "before" } => "Reports earnings before the open",
                { Timing: "after" } => "Reports earnings after the close",
                _ => "Reports earnings, the time of day not filed",
            },
            ComingStands(view, one.Held)),
        ComingUp.ExDividend => ("Goes ex-dividend", ComingStands(view, one.Held)),
        ComingUp.Limit when one.EndsOn < one.On => (
            FormattableString.Invariant($"Sells at this open: its time limit of {one.Days:#,0} trading days ended on {ShortDay(one.EndsOn.Value)}"),
            ComingStands(view, one.Held)),
        ComingUp.Limit => (
            FormattableString.Invariant($"Its time limit of {one.Days:#,0} trading days ends at this close"),
            "It sells at the next open, unless its stop or take-profit sells it first"),
        ComingUp.LastDay => (
            one.Held[0] is { Price: { } price, Ranged: var ranged } ? $"Last day of its order to buy {(ranged ? "up to" : "at")} {DollarsOf(price)}" : "Last day of its order to buy",
            "If it has not bought by the close, the order ends unfilled"),
        _ => (
            "Its reshuffle, at this close",
            "A holding its rule no longer keeps is sold, and a stock its rule now picks is bought"),
    };

    // How what an account holds or waits on stands: one trade's move and prices, one order's price, and more than one counted.
    static string ComingStands(ComingUpView view, IReadOnlyList<OrderStatus> held)
    {
        if (held is [var state])
        {
            return state.Kind == OrderStatus.Waiting
                ? state.Price is { } at ? $"Waiting to buy {(state.Ranged ? "up to" : "at")} {DollarsOf(at)}" + (view.Close(state.Ticker) is { } now ? " \u00b7 now " + DollarsOf(now) : string.Empty) : "Waiting to buy at the next open"
                : string.Join(" \u00b7 ", new[]
                {
                    TradeWords.Moved(state, view.Close(state.Ticker)) is { } moved ? "Open trade, " + Core.SignedFigure.Of(moved * 100, "0.0") + "% so far" : "Open trade",
                    state.Stop is { } stop ? "stop " + DollarsOf(stop) : null,
                    state.TakeProfit is { } take ? "take-profit " + DollarsOf(take) : null,
                }.OfType<string>());
        }

        var (open, waiting) = (held.Count(one => one.Kind == OrderStatus.Bought), held.Count(one => one.Kind == OrderStatus.Waiting));

        return string.Join(", ", new[]
        {
            open == 0 ? null : FormattableString.Invariant($"{open:#,0} open {(open == 1 ? "trade" : "trades")}"),
            waiting == 0 ? null : FormattableString.Invariant($"{waiting:#,0} waiting {(waiting == 1 ? "order" : "orders")}"),
        }.OfType<string>());
    }

    // Whose time limit, order or reshuffle it is, which a stock's own line names; a report and a dividend are the stock's own.
    static IEnumerable<string> ComingWhose(ComingUpView view, ComingEvent one) => one.Kind switch
    {
        ComingUp.Earnings or ComingUp.ExDividend => [],
        ComingUp.Reshuffle => [FamilyName(one.Family!)],
        _ => [string.Join(", ", one.Held.Select(state => state.Family is { } family ? FamilyName(family) : view.Account(state)).Distinct(StringComparer.Ordinal))],
    };

    // A stock's own lines: each day holding something for a trade or an order of it, and that none does where none does.
    public static string ComingUpOwn(ComingUpView view)
    {
        ComingEvent[] due = [.. view.Days.SelectMany(day => day.Events)];
        var through = view.Days.Count > 0 ? view.Days[^1].On : view.Night;

        if (due.Length == 0)
        {
            return $"<p class=\"degraded\" data-coming-own=\"0\">Nothing is due for its trades and orders by {ShortDay(through)}, 10 trading days on.</p>";
        }

        return FormattableString.Invariant($"<ul class=\"cg-own\" data-coming-own=\"{due.Length}\">")
            + string.Concat(due.Select(one =>
            {
                var (what, beneath) = ComingWords(view, one);

                return FormattableString.Invariant($"<li data-due-kind=\"{one.Kind}\" data-on=\"{one.On:yyyy-MM-dd}\"><i class=\"cg-{one.Kind}\"></i><b>{WeekDay(one.On)}</b> <span>{Escaped(what)}<small>{Escaped(string.Join(" \u00b7 ", ComingWhose(view, one).Append(one.Kind == ComingUp.ExDividend ? "It opens lower that day by about its dividend" : beneath)))}</small></span></li>");
            }))
            + "</ul>";
    }
}
