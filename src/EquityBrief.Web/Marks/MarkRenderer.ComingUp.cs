using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// What is due over the next ten trading days from a night, with each account's name, each stock's company and its close on the night.
public sealed record ComingUpView(
    DateOnly Night,
    IReadOnlyList<ComingDay> Days,
    Func<OrderStatus, string> Account,
    IReadOnlyDictionary<string, string?> Companies,
    Func<string, decimal?> Close)
{
    // The trade an open order stands for as its account's statement holds it, whose money the line draws.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    public Func<OrderStatus, StatementTrade?>? Stated { get; init; }

    // What the next morning's news says of a waiting order, so none it holds back is said to buy at the next open.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public Func<OrderStatus, EquityBrief.Core.OrderNews.OrderNewsSaid?>? News { get; init; }
}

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

        html.Append(FormattableString.Invariant($"<div data-choices data-coming=\"{due.Length}\" data-night=\"{view.Night:yyyy-MM-dd}\" data-whose-shown=\"{ComingUp.Yours}\"><div class=\"rule-links on-chips cg-whose\" role=\"group\" aria-label=\"Whose items to show\"{ReaderText.AsWordedMark}>"));
        html.Append(string.Concat(ComingUp.Whose.Select(one => FormattableString.Invariant($"<button type=\"button\" class=\"rule-link\" data-whose-choice=\"{one.Whose}\" data-due=\"{due.Count(each => ComingUp.Is(each, one.Whose))}\" aria-pressed=\"{Flag(one.Whose == ComingUp.Yours)}\">{Escaped(one.Choice)} {due.Count(each => ComingUp.Is(each, one.Whose)):#,0}</button>"))));
        html.Append("</div>");
        html.Append(ComingBoth(due));
        html.Append("<div class=\"cg-strip\">");

        foreach (var day in view.Days)
        {
            ComingEvent[] Of(string whose) => [.. day.Events.Where(one => ComingUp.Is(one, whose))];

            var counts = string.Concat(ComingUp.Whose.Select(one => FormattableString.Invariant($" data-due-{one.Whose}=\"{Of(one.Whose).Length}\"")));
            var said = day.Trades
                ? ComingEach(whose => $"<span{ComingFor(whose)}>{(Of(whose).Length is > 0 and var count ? FormattableString.Invariant($"{count:#,0} due") : "nothing due")}</span>")
                : "<span>market closed</span>";
            var dots = ComingEach(whose => $"<span class=\"cg-dots\" aria-hidden=\"true\"{ComingFor(whose)}>{string.Concat(Of(whose).Take(ComingDots).Select(one => $"<i class=\"cg-{one.Kind}\"></i>"))}</span>");

            html.Append(FormattableString.Invariant($"<button type=\"button\" class=\"cg-cell{(day.Trades ? string.Empty : " closed")}\" data-coming-day=\"{day.On:yyyy-MM-dd}\"{counts}><b>{WeekDay(day.On)}</b>{said}{dots}</button>"));
        }

        html.Append("</div><p class=\"cg-keys\">");
        html.Append(string.Concat(ComingUp.Kinds.Select(kind => $"<span><i class=\"cg-{kind.Kind}\"></i>{Escaped(kind.Key)}</span> ")));
        html.Append("</p><div class=\"rule-links on-chips\" role=\"group\" aria-label=\"Show\">");
        html.Append(ComingChoice(string.Empty, ComingEveryKind, due));
        html.Append(string.Concat(ComingUp.Kinds.Select(kind => ComingChoice(kind.Kind, kind.Choice, [.. due.Where(one => one.Kind == kind.Kind)]))));
        html.Append("</div>");

        // The days that stand open are counted over the items shown first.
        var fifth = view.Days.Where(day => day.Events.Any(one => ComingUp.Is(one, ComingUp.Yours))).Select(day => (DateOnly?)day.On).Skip(ComingDaysOpen - 1).FirstOrDefault();
        ComingDay[] open = [.. view.Days.Where(day => fifth is not { } last || day.On <= last)];
        ComingDay[] folded = [.. view.Days.Skip(open.Length)];

        html.Append(string.Concat(open.Select(day => ComingDayOf(view, day, next))));

        if (folded.Length > 0)
        {
            html.Append(FormattableString.Invariant($"<details class=\"cg-more\" data-opens><summary>The other {(folded.Length == 1 ? "day" : folded.Length + " days")}, {ComingEach(whose => $"<span{ComingFor(whose)}>{folded.Sum(day => day.Events.Count(one => ComingUp.Is(one, whose))).ToString("#,0", Invariant)}</span>")} due</summary>{string.Concat(folded.Select(day => ComingDayOf(view, day, next)))}</details>"));
        }

        return html.Append("</div><p class=\"card-note\">" + Escaped(ComingUpFoot) + "</p>").ToString();
    }

    public const string ComingEveryKind = "Every kind";

    // A part drawn once for each choice of whose items to show, the one shown first drawn and the others hidden until pressed.
    // An item held under both the running accounts and the paper-only ones is in each choice and counted once in Everything, so
    // the three counts tally only with how many are in both said beside them.
    // see: What is coming up says how many items both choices hold, so the counts tally as drawn
    public static string ComingBoth(IReadOnlyCollection<ComingEvent> due)
    {
        var both = due.Count(one => ComingUp.Is(one, ComingUp.Yours) && ComingUp.Is(one, ComingUp.PaperOnly));

        return both == 0
            ? string.Empty
            : FormattableString.Invariant($"<p class=\"cg-both\" data-both=\"{both}\">{(both == 1 ? "1 item is" : $"{both:#,0} items are")} in both, so Everything counts {(both == 1 ? "it" : "each")} once.</p>");
    }

    static string ComingEach(Func<string, string> part) => string.Concat(ComingUp.Whose.Select(one => part(one.Whose)));

    static string ComingFor(string whose) => $" data-whose=\"{whose}\"{(whose == ComingUp.Yours ? string.Empty : " hidden")}";

    static string ComingChoice(string kind, string words, ComingEvent[] due) =>
        $"<button type=\"button\" class=\"rule-link\" data-nc-choice=\"{kind}\" aria-pressed=\"{Flag(kind.Length == 0)}\">{Escaped(words)} {ComingEach(whose => $"<span{ComingFor(whose)}>{due.Count(one => ComingUp.Is(one, whose)).ToString("#,0", Invariant)}</span>")}</button>";

    public const string ComingUpFoot = "Report dates are the earnings calendar's, and one it does not hold is estimated from the company's report a year before and says so. Ex-dividend dates are the declared ones, and a stock opens lower that day by about its dividend. A trade whose time limit ends sells at the next open, unless its stop or take-profit sells it first. An order that has not bought by the close of its last day ends unfilled.";

    static string ComingDayOf(ComingUpView view, ComingDay day, DateOnly? next)
    {
        var aside = !day.Trades ? " <small>market closed</small>" : day.On == next ? " <small>the next trading day</small>" : string.Empty;
        var nothing = !day.Trades ? $"<p class=\"cg-nothing\" data-nc-of=\"none\">{MarketClosedDay}</p>" : ComingEach(whose => day.Events.Any(one => ComingUp.Is(one, whose)) ? string.Empty : $"<p class=\"cg-nothing\" data-nc-of=\"none\"{ComingFor(whose)}>{NothingDue}</p>");

        return FormattableString.Invariant($"<section class=\"cg-day\" data-day=\"{day.On:yyyy-MM-dd}\"><h3>{WeekDay(day.On)}{aside}</h3>{nothing}{string.Concat(day.Events.Select(one => ComingLine(view, one)))}</section>");
    }

    static string ComingLine(ComingUpView view, ComingEvent one)
    {
        var (what, beneath) = ComingWords(view, one);
        var stands = one.Kind switch
        {
            ComingUp.Limit => ComingStands(view, one.Held),
            ComingUp.LastDay => BuysNext(view, one) && HeldBack(view, one) is null ? string.Empty : view.Close(one.Ticker!) is { } now ? Escaped("Its price now is " + DollarsOf(now)) : string.Empty,
            _ => beneath,
        };
        var company = one.Ticker is { } ticker ? CompanyName.Drawn(view.Companies.GetValueOrDefault(ticker), tag: "small", marks: " data-copy-company") : string.Empty;
        var stock = one.Ticker is { } of ? $"<a class=\"name-link\" href=\"#/chart/{Uri.EscapeDataString(of)}\">{Escaped(of)}</a>{company}" : $"<b>{Escaped(Holdings(one.Held.Count))}</b>";
        var accounts = one.Family is { } family ? FamilyMark(family) : ComingAccounts(view, one.Held);
        var keys = string.Join('\n', one.Held.Select(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed)));

        var whose = string.Join(' ', ComingUp.Whose.Where(each => ComingUp.Is(one, each.Whose)).Select(each => each.Whose));

        return FormattableString.Invariant($"<div class=\"cg-line\" data-nc-of=\"{one.Kind}\" data-on=\"{one.On:yyyy-MM-dd}\" data-keys=\"{Escaped(keys)}\" data-whose=\"{whose}\"{(ComingUp.Is(one, ComingUp.Yours) ? string.Empty : " hidden")}><i class=\"cg-{one.Kind}\"></i><div class=\"cg-stock\">{stock}</div><div class=\"cg-account\">{accounts}</div><div class=\"cg-said\">{Escaped(what)}{(stands.Length == 0 ? string.Empty : $"<small>{stands}</small>")}</div></div>");
    }

    static string Holdings(int count) => count switch { 0 => "No holding", 1 => "1 holding", _ => FormattableString.Invariant($"{count:#,0} holdings") };

    // Each account holding or waiting on the stock once: a strategy its mark, and the picker's accounts their names.
    static string ComingAccounts(ComingUpView view, IReadOnlyList<OrderStatus> held) =>
        string.Join("<br>", held.Select(state => state.Family is { } family ? FamilyMark(family) : Escaped(view.Account(state))).Distinct(StringComparer.Ordinal));

    // What is due and the line beneath it, that line as markup. A trade sells as its plan says it does, and nothing here says more
    // than its plan holds.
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
            Escaped("It sells at the next open, unless its stop or take-profit sells it first")),
        ComingUp.LastDay when HeldBack(view, one) is { } held && held.Day >= one.On => (
            EquityBrief.Core.OrderNews.HeldWords.OnItsLastDay(held.Day).TrimEnd('.'),
            Escaped("The order ends unfilled at the close")),
        ComingUp.LastDay when BuysNext(view, one) && HeldBack(view, one) is { } held => (
            EquityBrief.Core.Loop.BookRanges.AfterHeldWords(one.Held[0].Price!.Value, null, held.Day, one.On).TrimEnd('.'),
            Escaped("If it has not bought by the close of its last day, the order ends unfilled")),
        ComingUp.LastDay when BuysNext(view, one) => (
            $"Buys at the next open if it opens at or under {DollarsOf(one.Held[0].Price!.Value)}; its price now is {DollarsOf(view.Close(one.Ticker!)!.Value)}",
            Escaped("If it has not bought by the close of its last day, the order ends unfilled")),
        ComingUp.LastDay => (
            one.Held[0] is { Price: { } price, Ranged: var ranged } ? $"Last day of its order to buy {(ranged ? "up to" : "at")} {DollarsOf(price)}" : "Last day of its order to buy",
            Escaped("If it has not bought by the close, the order ends unfilled")),
        _ => (
            "Its reshuffle, at this close",
            Escaped("A holding its rule no longer keeps is sold, and a stock its rule now picks is bought")),
    };

    // Whether an order reaching its last day stands to buy at the next open: one buying at the open up to a price its stock is
    // already at or under, which is no order about to lapse.
    static bool BuysNext(ComingUpView view, ComingEvent one) =>
        one is { Kind: ComingUp.LastDay, Ticker: { } ticker } && one.Held[0] is { Ranged: true, Price: { } top } && view.Close(ticker) is { } now && now <= top;

    // What the news says of an order reaching its last day where it holds it back on the next morning, none where it does not.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    static EquityBrief.Core.OrderNews.OrderNewsSaid? HeldBack(ComingUpView view, ComingEvent one) =>
        one.Kind == ComingUp.LastDay && view.News?.Invoke(one.Held[0]) is { Held: true } held ? held : null;

    // How what an account holds or waits on stands, as markup: one trade's money and per cent of cost as its account's statement
    // holds them, or its price's move where none does, and its prices; one order's price; and several in words.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    static string ComingStands(ComingUpView view, IReadOnlyList<OrderStatus> held)
    {
        if (held is [var state])
        {
            if (state.Kind == OrderStatus.Waiting)
            {
                return Escaped(state.Price is { } at ? $"Waiting to buy {(state.Ranged ? "up to" : "at")} {DollarsOf(at)}" + (view.Close(state.Ticker) is { } now ? " \u00b7 now " + DollarsOf(now) : string.Empty) : "Waiting to buy at the next open");
            }

            var open = view.Stated?.Invoke(state) is { Open: true, Fraction: not null } stated
                ? "Open trade, " + SignedMoney(stated.Result) + " " + OfCost(stated, OfCostKey(state), string.Empty)
                : Escaped(TradeWords.Moved(state, view.Close(state.Ticker)) is { } moved ? "Open trade, " + Core.SignedFigure.Of(moved * 100, "0.0") + "% in price, so far" : "Open trade");

            return string.Join(" \u00b7 ", new[]
            {
                open,
                state.Stop is { } stop ? Escaped("stop " + DollarsOf(stop)) : null,
                state.TakeProfit is { } take ? Escaped("take-profit " + DollarsOf(take)) : null,
            }.OfType<string>());
        }

        return held.All(one => one.Kind == OrderStatus.Bought) ? "An open trade in each account"
            : held.All(one => one.Kind == OrderStatus.Waiting) ? "A waiting order in each account"
            : "An open trade or a waiting order in each account";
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

                return FormattableString.Invariant($"<li data-due-kind=\"{one.Kind}\" data-on=\"{one.On:yyyy-MM-dd}\"><i class=\"cg-{one.Kind}\"></i><b>{WeekDay(one.On)}</b> <span>{Escaped(what)}<small>{string.Join(" \u00b7 ", ComingWhose(view, one).Select(Escaped).Append(one.Kind == ComingUp.ExDividend ? Escaped("It opens lower that day by about its dividend") : beneath))}</small></span></li>");
            }))
            + "</ul>";
    }
}
