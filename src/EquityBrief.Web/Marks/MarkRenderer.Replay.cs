using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// A finished trade as its replay's page draws it: its days, the company, the account that held it, what the index's fund made over
// the same days, the trading days its plan let it be held, none where its plan set none, and its account in words, none where none
// was asked for yet.
public sealed record ReplayView(TradeReplay Replay, string? Company, string Account, string IndexName, double? IndexMoved, int? Limit, StoredTradeStory? Story)
{
    // The result and the cost at the price paid as the rule's account holds them, which Closed trades draws; none for a trade no
    // rule's statement holds, which draws its night's own figure.
    // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
    public decimal? Result { get; init; }

    public decimal? Cost { get; init; }

    // The trade as its account's statement holds it, whose per cent of cost the result is drawn with.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    public StatementTrade? Stated { get; init; }
}

// A finished trade's three cards: how it ended with its chart stepped day by day, every day in a table, and its account in words.
// see: A finished trade is replayed day by day from the stored prices and the stops its nights stored
public sealed partial class MarkRenderer
{
    const int ReplayWide = 760;

    const int ReplayTall = 300;

    const int ReplayLeft = 58;

    const int ReplayRight = 12;

    const int ReplayTop = 16;

    const int ReplayFoot = 268;

    // The most days the chart names beneath it.
    const int ReplayDatesNamed = 14;

    public const string StoryWaits = "Not written yet. A finished trade's account is written at the 4:40 pm run, Monday to Saturday, newest trade first. The chart and the day-by-day table above are complete without it.";

    public string ReplayCards(ReplayView view)
    {
        var state = view.Replay.State;

        return App.Cards.Computed(
                "A finished trade",
                ReplayTiles(view) + ReplayWhy(view) + ReplayChart(view.Replay, view.Stated?.Cost),
                title: FormattableString.Invariant($"Bought {ShortDay(state.BoughtOn!.Value)} at {Dollars(state.Paid!.Value)}, sold {ShortDay(state.On!.Value)} at {Dollars(state.SoldAt!.Value)}"),
                lede: "The trade day by day: where it was bought, where its stop and take-profit stood each day, and how it ended. Move the slider, or press play, to step through it.",
                stamp: FormattableString.Invariant($"<span class=\"pill\">Closed {ShortDay(state.On!.Value)}</span>"),
                region: "replay-days")
            + App.Cards.Computed("Day by day", ReplayTable(view.Replay, view.Stated?.Cost), title: "Each day of the trade", region: "replay-table")
            + App.Cards.Computed(
                "In words",
                ReplayStory(view.Story),
                title: "What happened, and why it went this way",
                lede: "Written by the local model at the 4:40 pm run after the trade closed, from figures the code supplied. Every figure in it is checked against those figures before it is shown.",
                region: "replay-story");
    }

    // What the line beneath the four figures says of the money they state.
    public const string PricesNote = "Prices are drawn to the cent; costs, proceeds and results are worked from the exact prices the trade was bought and sold at.";

    // The trade's result as every page draws it: the account's, or the night's own figure where no rule's statement holds it.
    static decimal? ResultOf(ReplayView view) => view.Result ?? NightsResult(view.Replay.State);

    // The money the night's own words say a sold trade made, as a sum.
    static decimal? NightsResult(OrderStatus state) =>
        TradeWords.Made(state) is { } said && decimal.TryParse(said.Replace("$", string.Empty, StringComparison.Ordinal), System.Globalization.NumberStyles.Number | System.Globalization.NumberStyles.AllowLeadingSign, Invariant, out var made) ? made : null;

    // Its shares at the price paid, as its account holds them.
    static decimal? CostOf(ReplayView view) =>
        view.Cost ?? (view.Replay.State is { Shares: { } held, Paid: { } paid } ? held * paid : null);

    static bool Lost(ReplayView view) => ResultOf(view) is { } result ? result < 0m : (TradeWords.Moved(view.Replay.State, null) ?? 0) < 0;

    // The four figures, the result the trade's own account states on every page.
    static string ReplayTiles(ReplayView view)
    {
        var state = view.Replay.State;
        var moved = TradeWords.Moved(state, null) ?? 0;
        var lost = Lost(view);

        // A book's holding risked what its account stores, the figure its rule's page draws for it.
        // see: A replay draws what its account says a holding risked
        var each = TradeWords.PerDollar(state) ?? (state.Books ? view.Stated?.PerDollar : null);
        var days = TradeWords.Days(state, state.On!.Value) ?? 0;

        static string Tile(string label, string figure, string? hue, string beneath) =>
            FormattableString.Invariant($"<div><span>{label}</span><b{(hue is null ? string.Empty : FormattableString.Invariant($" class=\"{hue}\""))}>{figure}</b><span>{beneath}</span></div>");

        var risk = state is { Shares: { } shares, Paid: { } paid, Stop: { } stop } && DrawnPrices.Risk(shares, paid, stop) is { } atRisk ? Money(atRisk) : null;
        // The stock's move in price stands beside the index's over the same days, apart from the result, whose per cent is of its cost.
        // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
        var stock = FormattableString.Invariant($"; the stock moved {ChangedPercent(moved)} in price");
        var index = view.IndexMoved is { } over
            ? Tile("The index, same days", ChangedPercent(over), null, FormattableString.Invariant($"buying the {Escaped(view.IndexName)} fund instead, at the close before this was bought") + (view.Stated is null ? string.Empty : stock))
            : Tile("The index, same days", "not read", "soft", FormattableString.Invariant($"the {Escaped(view.IndexName)} fund's closes are not held for these days") + (view.Stated is null ? string.Empty : stock));
        var spent = CostOf(view) is { } atItsPrice ? FormattableString.Invariant($"on {Money(atItsPrice)}") : string.Empty;

        return FormattableString.Invariant($"<div class=\"rpl-tiles\"{App.SinglePageApp.StateMarks(OrderStatus.Sold, state)}>")
            + Tile(
                "Result",
                ResultOf(view) is { } result ? Core.SignedFigure.Of(Math.Round(result, 0, MidpointRounding.AwayFromZero), Core.SignedFigure.Whole) : ChangedPercent(moved),
                lost ? "loss" : "gain",
                view.Stated is { Fraction: not null } stated
                    ? OfCost(stated, OfCostKey(state), string.Empty) + (spent.Length == 0 ? string.Empty : ", " + spent + (stated.ToTrade > 0m ? FormattableString.Invariant($" and {(stated.ToTrade < 0.5m ? "under $1" : Money(stated.ToTrade))} to trade") : string.Empty))
                    : ChangedPercent(moved) + " in price" + (spent.Length == 0 ? string.Empty : ", " + spent))
            + (each is { } one
                ? Tile("Per $1 it put at risk", Core.SignedFigure.Of(one, Core.SignedFigure.Cents), one < 0 ? "loss" : "gain", "at risk if sold at its stop" + (risk is null ? string.Empty : ": " + risk))
                : Tile("Per $1 it put at risk", "none", "soft", "its strategy sets no amount at risk"))
            + Tile("Held", days.ToString("#,0", Invariant), null, "trading " + (days == 1 ? "day" : "days") + (view.Limit is not { } most ? string.Empty : days <= most ? FormattableString.Invariant($" of its {most:#,0}") : FormattableString.Invariant($", sold at the open after its limit of {most:#,0}")))
            + index
            + "</div>"
            + FormattableString.Invariant($"<p class=\"rpl-note\" data-prices-note>{PricesNote}</p>");
    }

    static string ReplayWhy(ReplayView view)
    {
        var lost = Lost(view);

        return FormattableString.Invariant($"<p class=\"rpl-why {(lost ? "lost" : "made")}\" data-why-sold{ReaderText.AsWordedMark}><b>Why it sold:</b> {Escaped(view.Replay.Why)}</p>");
    }

    // How wide a day of the chart stands.
    static double DayWide(int days) => (double)(ReplayWide - ReplayLeft - ReplayRight) / days;

    // The days' candles with the stop and the take-profit as each day stood, the buy, the close that decided the sale and the sale,
    // a line on the day stepped to, the steps beneath it and that day beside it, opened on the day it sold.
    static string ReplayChart(TradeReplay replay, decimal? cost)
    {
        var days = replay.Days;
        var opened = days.TakeWhile(day => day.Part != ReplayDay.Held).Count() + days.Count(day => day.Part == ReplayDay.Held) - 1;
        var axis = ChartScale.Fit([.. days.SelectMany(day => new decimal?[] { day.Prices.High, day.Prices.Low, day.Stop, day.TakeProfit }.OfType<decimal>()).Select(Core.Prices.Statistic.FromPrice)]);
        var slot = DayWide(days.Count);
        var body = Math.Clamp(slot * 0.6, 1, 14);
        var svg = new StringBuilder();

        double X(int at) => ReplayLeft + (slot * at) + (slot / 2);
        double Y(decimal price) => ReplayTop + ((axis.High - Core.Prices.Statistic.FromPrice(price)) / (axis.High - axis.Low) * (ReplayFoot - ReplayTop));

        svg.Append(FormattableString.Invariant($"<svg viewBox=\"0 0 {ReplayWide} {ReplayTall}\" role=\"img\" aria-label=\"{Escaped(replay.State.Ticker)}'s price range each day with the trade's stop, its take-profit, its buy and its sale\" data-days=\"{days.Count}\">"));

        var step = ChartScale.Step(axis.Low, axis.High);

        foreach (var price in ChartScale.Lines(axis.Low, axis.High, step))
        {
            var y = Number(ReplayTop + ((axis.High - price) / (axis.High - axis.Low) * (ReplayFoot - ReplayTop)));

            svg.Append(FormattableString.Invariant($"<line class=\"rpl-grid\" x1=\"{ReplayLeft}\" x2=\"{ReplayWide - ReplayRight}\" y1=\"{y}\" y2=\"{y}\"/><text class=\"rpl-axis\" x=\"{ReplayLeft - 8}\" y=\"{y}\" dy=\"4\" text-anchor=\"end\">${ChartScale.Label(price, step)}</text>"));
        }

        var named = (days.Count + ReplayDatesNamed - 1) / ReplayDatesNamed;

        for (var at = 0; at < days.Count; at++)
        {
            var (session, x) = (days[at].Prices, X(at));
            var (open, close) = (Y(session.Open), Y(session.Close));

            svg.Append(FormattableString.Invariant($"<g class=\"rpl-candle{(session.Close < session.Open ? " fell" : string.Empty)}\" data-day=\"{session.Day:yyyy-MM-dd}\"><line x1=\"{Number(x)}\" x2=\"{Number(x)}\" y1=\"{Number(Y(session.High))}\" y2=\"{Number(Y(session.Low))}\"/><rect x=\"{Number(x - (body / 2))}\" y=\"{Number(Math.Min(open, close))}\" width=\"{Number(body)}\" height=\"{Number(Math.Max(1, Math.Abs(open - close)))}\"/></g>"));
            svg.Append(at % named == 0 ? FormattableString.Invariant($"<text class=\"rpl-axis\" x=\"{Number(x)}\" y=\"{ReplayTall - 8}\" text-anchor=\"middle\">{(days.Count <= ReplayDatesNamed && at > 0 && session.Day.Month == days[at - 1].Prices.Day.Month ? session.Day.Day.ToString(Invariant) : ShortDay(session.Day))}</text>") : string.Empty);
        }

        var (stops, stopSaid) = LevelSteps(days, day => day.Stop, "its stop", "rpl-stop", slot, X, Y);
        var (takes, takeSaid) = LevelSteps(days, day => day.TakeProfit, "its take-profit", "rpl-take", slot, X, Y);

        svg.Append(stops + takes);

        var (state, bought, sold) = (replay.State, Place(days, replay.State.BoughtOn), Place(days, replay.State.On));

        svg.Append(FormattableString.Invariant($"<path class=\"rpl-bought\" d=\"M{Number(X(bought))} {Number(Y(state.Paid!.Value))} l6 10 h-12Z\"/>"));
        svg.Append(replay is { Decided: { } decided, DecidedAt: { } past } ? FormattableString.Invariant($"<circle class=\"rpl-decided\" cx=\"{Number(X(Place(days, decided)))}\" cy=\"{Number(Y(past))}\" r=\"6\"/>") : string.Empty);
        svg.Append(string.Concat(replay.Parts.Select(part => SoldMark(X(Place(days, part.On)), Y(part.Price)))) + SoldMark(X(sold), Y(replay.RestAt)));
        svg.Append(FormattableString.Invariant($"<line class=\"rpl-cursor\" data-rpl-cursor x1=\"{Number(X(opened))}\" x2=\"{Number(X(opened))}\" y1=\"{ReplayTop}\" y2=\"{ReplayFoot}\"/></svg>"));

        return FormattableString.Invariant($"<div class=\"rpl\"><div><div class=\"rpl-chart\"><div class=\"rpl-plot\">{svg}{stopSaid}{takeSaid}</div></div>{ReplayLegend(replay)}<div class=\"rpl-steps\"><button type=\"button\" class=\"btn\" data-rpl-play>Play</button><button type=\"button\" class=\"btn\" data-rpl-step=\"-1\" aria-label=\"One day back\">&#8249;</button><input type=\"range\" data-rpl-slide min=\"0\" max=\"{days.Count - 1}\" value=\"{opened}\" aria-label=\"Day\"><button type=\"button\" class=\"btn\" data-rpl-step=\"1\" aria-label=\"One day on\">&#8250;</button><span class=\"soft\" data-rpl-place aria-live=\"polite\">{DayLabel(days[opened])}</span></div></div>{ReplayBox(days[opened], cost)}</div>");
    }

    static string SoldMark(double x, double y) => FormattableString.Invariant($"<path class=\"rpl-sold\" d=\"M{Number(x)} {Number(y)} l6 -10 h-12Z\"/>");

    static int Place(IReadOnlyList<ReplayDay> days, DateOnly? on) => Math.Max(0, days.ToList().FindIndex(day => day.Prices.Day == on));

    // A level over the days it stood, a line a run of days it stood at one price, and the first named beside the drawing at its
    // height: a label of the page's over the chart, held at the left of what is in view however a narrow screen's chart is scrolled.
    static (string Lines, string Said) LevelSteps(IReadOnlyList<ReplayDay> days, Func<ReplayDay, decimal?> of, string name, string mark, double slot, Func<int, double> x, Func<decimal, double> y)
    {
        var html = new StringBuilder();
        var said = string.Empty;

        for (var at = 0; at < days.Count; at++)
        {
            if (of(days[at]) is not { } price)
            {
                continue;
            }

            var (first, last) = (at, at);

            while (last + 1 < days.Count && of(days[last + 1]) == price)
            {
                last++;
            }

            var height = Number(y(price));

            html.Append(FormattableString.Invariant($"<line class=\"{mark}\" data-level=\"{price.ToString(Invariant)}\" x1=\"{Number(x(first) - (slot / 2))}\" x2=\"{Number(x(last) + (slot / 2))}\" y1=\"{height}\" y2=\"{height}\"/>"));

            // The stop's name stands under its line and the take-profit's over it, each as a share of the drawing's height.
            if (said.Length == 0)
            {
                var top = (y(price) + (mark == "rpl-stop" ? 3 : -16)) / ReplayTall * 100;

                said = FormattableString.Invariant($"<span class=\"rpl-said {mark}-said\" data-rpl-said=\"{mark}\" style=\"top:{Number(top)}%;left:calc(var(--rpl-scroll, 0px) + {Number(ReplayLeft * 100.0 / ReplayWide)}% + 6px)\">{name} {Dollars(price)}</span>");
            }

            at = last;
        }

        return (html.ToString(), said);
    }

    // What each mark of the chart is, those it draws alone.
    static string ReplayLegend(TradeReplay replay)
    {
        static string Key(string picture, string words) => $"<span><svg width=\"18\" height=\"12\" aria-hidden=\"true\">{picture}</svg>{words}</span>";

        return "<div class=\"rpl-legend\">"
            + (replay.Days.Any(day => day.Stop is not null) ? Key("<line class=\"rpl-stop\" x1=\"0\" x2=\"18\" y1=\"6\" y2=\"6\"/>", "its stop") : string.Empty)
            + (replay.Days.Any(day => day.TakeProfit is not null) ? Key("<line class=\"rpl-take\" x1=\"0\" x2=\"18\" y1=\"6\" y2=\"6\"/>", "its take-profit") : string.Empty)
            + Key("<path class=\"rpl-bought\" d=\"M9 1 l6 10 h-12Z\"/>", "bought")
            + (replay is { Decided: { } on, DecidedAt: { } close } ? Key("<circle class=\"rpl-decided\" cx=\"9\" cy=\"6\" r=\"4.5\"/>", replay.Days.First(day => day.Prices.Day == on) is { Stop: { } stop } && close < stop ? "closed under its stop" : "closed at or over its take-profit") : string.Empty)
            + Key("<path class=\"rpl-sold\" d=\"M9 11 l6 -10 h-12Z\"/>", replay.Parts.Count == 0 ? "sold" : "sold, " + replay.Parts[0].Share + " of it first")
            + "</div>";
    }

    static string DayLabel(ReplayDay day) =>
        day.Number is { } number ? FormattableString.Invariant($"Day {number} of the trade") : day.Part == ReplayDay.Before ? "Before the buy" : "After the sale";

    static string OnDay(DateOnly day) => day.ToString("ddd d MMM", Invariant);

    // A day's money before trading costs and that money over the trade's cost with trading costs where its account's statement
    // holds it, else over its cost at the price paid, the two tallying; its price's move alone where no money is worked.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    static string? Then(ReplayDay day, decimal? cost) =>
        day.Share is not { } share ? null
        : day.Money is { } money ? Core.SignedFigure.Of(money, Core.SignedFigure.Money) + " · " + Core.SignedFigure.Of(cost is > 0m ? Core.Prices.Statistic.FromRatio(money / cost.Value) * 100 : share * 100, "0.0") + "% of cost"
        : Core.SignedFigure.Of(share * 100, "0.0") + "% in price";

    static string? ThenHue(ReplayDay day) => day.Share is not { } share ? null : share < 0 ? "loss" : "gain";

    // The day the steps stand on, which the script fills from the table's row of each day after it.
    static string ReplayBox(ReplayDay day, decimal? cost)
    {
        var then = Then(day, cost) ?? string.Empty;
        var events = string.Join(" · ", day.Events);

        return FormattableString.Invariant($"<aside class=\"rpl-box\" data-rpl-box><h3 data-rpl-said=\"head\">{DayLabel(day)} · {OnDay(day.Prices.Day)}</h3><dl><dt>Opened</dt><dd data-rpl-said=\"open\">{Dollars(day.Prices.Open)}</dd><dt>Low · high</dt><dd data-rpl-said=\"range\">{Dollars(day.Prices.Low)} · {Dollars(day.Prices.High)}</dd><dt>Closed</dt><dd data-rpl-said=\"close\">{Dollars(day.Prices.Close)}</dd>")
            + FormattableString.Invariant($"<dt data-rpl-held>Its stop</dt><dd class=\"loss\" data-rpl-held data-rpl-said=\"stop\">{LevelSaid(day.Stop)}</dd><dt data-rpl-held>Its take-profit</dt><dd class=\"gain\" data-rpl-held data-rpl-said=\"take-profit\">{LevelSaid(day.TakeProfit)}</dd>")
            + FormattableString.Invariant($"<dt data-rpl-held>The trade then<small>{App.SinglePageApp.BeforeCosts}</small></dt><dd class=\"{ThenHue(day)}\" data-rpl-held data-rpl-said=\"then\">{then}</dd></dl><p data-rpl-said=\"events\">{Escaped(events)}</p></aside>");
    }

    static string LevelSaid(decimal? price) => price is { } at ? Dollars(at) : "none";

    static string ReplayTable(TradeReplay replay, decimal? cost)
    {
        var days = replay.Days;
        var slot = DayWide(days.Count);
        var sold = replay.State.On;
        var html = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"list-table rpl-log\"" + RepeatedRows.Records(RepeatedRows.ReplayDays) + "><thead><tr><th>Day</th><th class=\"r\">Open</th><th class=\"r\">Low</th><th class=\"r\">High</th><th class=\"r\">Close</th><th class=\"r\">Stop</th><th class=\"r\">Take-profit</th><th>What happened</th></tr></thead><tbody>");

        for (var at = 0; at < days.Count; at++)
        {
            var day = days[at];
            var part = day.Number is { } number ? FormattableString.Invariant($"day {number}") : day.Part;

            static string Cell(string name, string words) => $"<td class=\"r num\" data-rpl-cell=\"{name}\">{words}</td>";

            html.Append(FormattableString.Invariant($"<tr data-rpl-day=\"{DayLabel(day)}\" data-on=\"{day.Prices.Day:yyyy-MM-dd}\" data-x=\"{Number(ReplayLeft + (slot * at) + (slot / 2))}\"{(Then(day, cost) is { } then ?FormattableString.Invariant($" data-rpl-then=\"{then}\" data-rpl-hue=\"{ThenHue(day)}\"") : string.Empty)}{(day.Prices.Day == sold ? " class=\"cur\"" : string.Empty)}>"));
            html.Append(FormattableString.Invariant($"<td>{part} · <span data-rpl-cell=\"on\">{OnDay(day.Prices.Day)}</span></td>"));
            html.Append(Cell("open", Dollars(day.Prices.Open)) + Cell("low", Dollars(day.Prices.Low)) + Cell("high", Dollars(day.Prices.High)) + Cell("close", Dollars(day.Prices.Close)));
            html.Append(Cell("stop", day.Number is null ? "-" : LevelSaid(day.Stop)) + Cell("take-profit", day.Number is null ? "-" : LevelSaid(day.TakeProfit)));
            html.Append(FormattableString.Invariant($"<td data-rpl-cell=\"events\">{Escaped(string.Join(" · ", day.Events))}</td></tr>"));
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    // The account in one of its three states: its sentences with the facts each rests on numbered beneath, not written yet, or why
    // none could be written.
    // see: A finished trade's account is written by the local model from figures code supplies
    static string ReplayStory(StoredTradeStory? story)
    {
        if (story is null)
        {
            return $"<p class=\"rpl-empty\" data-story=\"waits\">{StoryWaits}</p>";
        }

        if (story.Words is not { } words)
        {
            return FormattableString.Invariant($"<p class=\"rpl-empty\" data-story=\"not-written\">No account could be written for this trade. The local model was asked {story.Tries} {(story.Tries == 1 ? "time" : "times")}, and its last answer was refused for {Escaped(story.Cause ?? "no reason kept")}, so none is shown. The chart and the day-by-day table above are complete without it.</p>");
        }

        // The model's sentences stand as the check passed them, never put into the reader's words after it; the facts beneath are
        // the page's own and are read as every page's words are.
        static string Sentences(IEnumerable<TradeStorySentence> held) =>
            "<p" + ReaderText.AsFiledMark + ">" + string.Join(" ", held.Select(one => Escaped(one.Text) + "&nbsp;<sup>" +string.Concat(one.Facts.Select(fact => FormattableString.Invariant($"[{fact}]"))) + "</sup>")) + "</p>";

        var figures = words.All.Sum(one => TradeStoryPrompt.Figures(one.Text).Count);

        return FormattableString.Invariant($"<div class=\"rpl-story\" data-story=\"written\" data-figures=\"{figures}\"{ReaderText.AsWordedMark}>")
            + Sentences(words.Happened) + Sentences(words.Why)
            + "<ol class=\"rpl-facts\">" + string.Concat(story.Facts.Select(fact => "<li>" + Escaped(fact) + "</li>")) + "</ol></div>"
            + FormattableString.Invariant($"<p class=\"card-note\" data-story-written>Written {DateWords.On(story.WrittenAt)} by the local model · {figures:#,0} {(figures == 1 ? "figure" : "figures")}, each checked.</p>");
    }
}
