using System.Text;

namespace EquityBrief.Web.Marks;

// One candle the chart page draws: the first and the last session it rolls up, its prices and volume, and the 20, 50
// and 200 session averages at its last session as the name page reads them, none where neither the indicator rows nor
// the chart's averages hold one.
public sealed record ChartCandle(DateOnly First, DateOnly Last, decimal Open, decimal High, decimal Low, decimal Close, long Volume, double? Sma20, double? Sma50, double? Sma200);

// A rule listing the stock tonight as the chart's lines: the rule's name, the evening's close its plan is set at, which
// the pick buys from at the next open, and its stop and its target where it sets them.
public sealed record ChartPlan(string Rule, decimal Buy, decimal? Stop, decimal? Target)
{
    // From 24.58 the word of the stock's plan or trade the lines belong to, whose card shows and hides them, none where no card
    // does; whether they are the ones shown; and what the line it buys at says.
    // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
    public string? Key { get; init; }

    public bool Shown { get; init; } = true;

    public string? BuyWords { get; init; }
}

// From 24.58 one time a rule or an account picked the stock, as the chart flags it: the word of its plan, the night, what the flag
// says beside its day, and the lines a press draws faintly, the price it buys or bought at, its stop and its take-profit up to the
// day it ended, or the newest candle's where it has not.
public sealed record ChartFlag(string Key, DateOnly Session, string Words, string Kind, decimal? Buy, decimal? Stop, decimal? Target, DateOnly? Until)
{
    // The account whose tab shows it, none where the page has no tab for it; whether that tab is the one open; and whether its plan is
    // the one chosen, so its lines are drawn as the page opens.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    public string? Account { get; init; }

    public bool Shown { get; init; } = true;

    public bool Drawn { get; init; }
}

// The chart page's chart, drawn on the server as every mark is.
// see: Marks are defined once and every screen draws from that list
public sealed partial class MarkRenderer
{
    // The chart page's route, which every link that opens a stock opens first.
    // see: Every link that opens a stock opens its chart page first, and the chart page links to its report with the controls that write it again
    public const string ChartRoute = "#/chart/";

    // A link opening a stock's chart page.
    public static string ChartOf(string ticker) => ChartRoute + Uri.EscapeDataString(ticker);

    // The averages the chart page draws, each with the words its legend names it by.
    static readonly (string Name, string Words)[] PageAverages =
    [
        ("sma20", "20-session average"),
        ("sma50", "50-session average"),
        ("sma200", "200-session average"),
    ];

    // How each average is drawn, its line and its legend's swatch alike, each told apart by its dashes and its weight so it
    // reads without colour in both palettes.
    // see: The chart page's scale fits the candles and the plan's lines and the levels shown, and an average never widens it
    static string AverageStroke(int line) => line switch
    {
        0 => "stroke=\"var(--ink, #1c1c1c)\" stroke-opacity=\"0.6\" stroke-width=\"1.2\"",
        1 => "stroke=\"var(--ink, #1c1c1c)\" stroke-opacity=\"0.8\" stroke-width=\"1.6\" stroke-dasharray=\"8 4\"",
        _ => "stroke=\"var(--ink, #1c1c1c)\" stroke-opacity=\"1\" stroke-width=\"2.4\" stroke-dasharray=\"1.5 3.5\" stroke-linecap=\"round\"",
    };

    // Where a value stands against the scale, in the words a legend adds to it.
    static string OffChart(PriceAxis axis, double value) =>
        value > axis.High ? ", off the chart above" : value < axis.Low ? ", off the chart below" : string.Empty;

    static double? AverageOf(ChartCandle candle, string name) => name switch
    {
        "sma20" => candle.Sma20,
        "sma50" => candle.Sma50,
        _ => candle.Sma200,
    };

    // The candle's change on the one before it, in price and in per cent, none for the first.
    static (decimal Change, double Percent)? ChangeOf(IReadOnlyList<ChartCandle> candles, int at) =>
        at > 0 && candles[at - 1].Close > 0
            ? (candles[at].Close - candles[at - 1].Close, EquityBrief.Core.Prices.Statistic.FromRatio(((candles[at].Close / candles[at - 1].Close) - 1) * 100))
            : null;

    // What the pointer reads of one candle, which the line above the chart states for the newest candle and the shell's
    // script states again for the candle under the pointer: its sessions, its open, high, low, close and volume, its
    // change on the candle before it, and each average at its last session.
    public static string ChartReading(IReadOnlyList<ChartCandle> candles, int at)
    {
        var candle = candles[at];
        var change = ChangeOf(candles, at) is { } moved
            ? Formatted($", {SignedFigure(moved.Percent, 2, ChangeSaid(moved))}")
            : string.Empty;
        var lines = string.Join(" · ", PageAverages.Select(average => LegendWords(average.Words, AverageOf(candle, average.Name))));

        return Formatted($"{SessionsOf(candle)}: open {Figures.Dollars(candle.Open)}, high {Figures.Dollars(candle.High)}, low {Figures.Dollars(candle.Low)}, close {Figures.Dollars(candle.Close)}, volume {candle.Volume.ToString("N0", Invariant)}{change}. {lines}");
    }

    // A candle's session, or the first and last of a week's or a month's.
    static string SessionsOf(ChartCandle candle) =>
        candle.First == candle.Last ? DateWords.Of(candle.Last) : DateWords.Of(candle.First) + " to " + DateWords.Of(candle.Last);

    static string ChangeSaid((decimal Change, double Percent) moved) =>
        Formatted($"{Figures.SignedDollars(moved.Change)} ({Change2(moved.Percent)})");

    // Where a label in the column starts, past the plot's right edge.
    const int ColumnLabelAt = 9;

    // The column's width: the longest of the newest close and each plan price beside its kind at the legend's measure of
    // a character, set the label's start in from the plot and a margin past its end, and never narrower than the name
    // page's column, so no price it names runs past the chart's edge.
    public static int PriceColumn(decimal close, IReadOnlyList<ChartPlan> plans)
    {
        var longest = plans
            .SelectMany(plan => new (string Kind, decimal? Price)[] { ("buy", plan.Buy), ("stop", plan.Stop), ("target", plan.Target) })
            .Where(named => named.Price is not null)
            .Select(named => Formatted($"{named.Kind} {Figures.Dollars(named.Price!.Value)}").Length)
            .Append(Figures.Dollars(close).Length)
            .Max();

        return Math.Max(AxisWidth, (int)Math.Ceiling(ColumnLabelAt + (longest * LegendCharacter) + 4));
    }

    // The chart page's chart: candles at the interval shown in neutral ink, hollow closing up and filled closing down;
    // the three averages; volume beneath in the gain's green on a candle closing up on the one before and the loss's red
    // on one closing down; the report and ex-dividend marks on the candle holding their session; the night's level bands
    // in a group the page's toggle shows; and a listing rule's buy, stop and target as rules across the plot with the
    // rule's name in the column. Each candle carries what the pointer reads of it.
    // see: Green means support or a gain and red a stop or a loss, with orange for resistance
    // see: The chart marks each report and each ex-dividend date over its sessions, the ex-dates a kept dividend's and before the first kept one the steps the dividends leave in the bars
    public string CandleChart(
        string ticker,
        string interval,
        IReadOnlyList<ChartCandle> candles,
        IReadOnlyList<ChartBand> bands,
        IReadOnlyList<ChartPlan> plans,
        IReadOnlyList<ChartEvent> events,
        IReadOnlyList<ChartFlag>? flags = null)
    {
        if (candles.Count < FewestBars)
        {
            return Degraded(ticker, candles.Count);
        }

        // One scale over the candles and every price a plan draws, so a stop or a target past the candles' range is still a
        // line on the pane, with a small margin. An average never widens it: one outside it is clipped at the pane's edge and
        // named so in the legend, since a sharp fall leaves the long averages far above the price and the candles squashed.
        // see: The chart page's scale fits the candles and the plan's lines and the levels shown, and an average never widens it
        var prices = candles
            .SelectMany(candle => new[] { PlotValue(candle.High), PlotValue(candle.Low) })
            .Concat(plans.SelectMany(plan => new decimal?[] { plan.Buy, plan.Stop, plan.Target }).OfType<decimal>().Select(PlotValue))
            .ToArray();
        var axis = ChartScale.Fit(prices);

        // The levels widen it only when they are shown: where a band reaches past that scale a second drawing holds them, and
        // the page's toggle shows it in the first's place.
        var edges = bands.SelectMany(band => new[] { PlotValue(band.LowEdge), PlotValue(band.HighEdge) }).ToArray();
        var withLevels = ChartScale.Fit([.. prices, .. edges]);

        return edges.Any(edge => edge < axis.Low || edge > axis.High)
            ? Drawn(ticker, interval, candles, bands, plans, events, flags ?? [], axis, "candle-chart candle-chart-plain") + Drawn(ticker, interval, candles, bands, plans, events, flags ?? [], withLevels, "candle-chart candle-chart-levels")
            : Drawn(ticker, interval, candles, bands, plans, events, flags ?? [], axis, "candle-chart");
    }

    // The flags a chart draws the words of beside their poles, the newest; every other's words are its title's alone.
    const int FlagsNamed = 6;

    string Drawn(
        string ticker,
        string interval,
        IReadOnlyList<ChartCandle> candles,
        IReadOnlyList<ChartBand> bands,
        IReadOnlyList<ChartPlan> plans,
        IReadOnlyList<ChartEvent> events,
        IReadOnlyList<ChartFlag> flags,
        PriceAxis axis,
        string classes)
    {
        var loudest = candles.Max(candle => candle.Volume);
        var busiest = loudest > 0 ? loudest : 1;
        var slot = (Width - (2.0 * Margin)) / candles.Count;
        var body = Math.Max(1, Math.Min(11, slot * 0.62));

        double Centre(int index) => Margin + (slot * index) + (slot / 2);

        var wide = Width + PriceColumn(candles[^1].Close, plans);

        // The legend: each average with its value at the newest candle, or at the left edge where the line starts off the
        // chart, and room for the longest words the pointer sets it to, a further row where they do not fit on one.
        var rest = PageAverages.Select(average =>
        {
            var left = candles.Select(candle => AverageOf(candle, average.Name)).FirstOrDefault(value => value is not null);
            var newest = AverageOf(candles[^1], average.Name);

            return left is { } start && OffChart(axis, start) is { Length: > 0 } off
                ? Formatted($"{average.Words} {AverageSaid(start)} at the left edge{off}")
                : newest is { } at
                    ? Formatted($"{LegendWords(average.Words, at)}{OffChart(axis, at)}")
                    : LegendWords(average.Words, null);
        }).ToArray();
        var longest = PageAverages.Select((average, line) => candles
            .Select(candle => CandleLegend(average.Words, AverageOf(candle, average.Name), axis).Length)
            .Append(rest[line].Length)
            .Max()).ToArray();
        var legendSlots = new List<(double X, double Y)>();
        double legendAt = Margin;
        double legendY = 16;

        for (var line = 0; line < PageAverages.Length; line++)
        {
            var slotWidth = 34 + (longest[line] * LegendCharacter) + 18;

            if (line > 0 && legendAt + slotWidth > wide)
            {
                legendAt = Margin;
                legendY += 20;
            }

            legendSlots.Add((legendAt, legendY));
            legendAt += slotWidth;
        }

        var legendExtra = (int)(legendY - 16);
        var svg = new StringBuilder();

        svg.Append(Invariant, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {wide} {ChartHeight + legendExtra}\" width=\"{wide}\" height=\"{ChartHeight + legendExtra}\" ");
        svg.Append(Invariant, $"role=\"img\" tabindex=\"0\" aria-label=\"{Escaped(ticker)}'s {Escaped(interval)} chart: the arrow keys step from candle to candle\" class=\"{classes}\" data-ticker=\"{Escaped(ticker)}\" data-interval=\"{Escaped(interval)}\" data-candles=\"{candles.Count}\" ");
        svg.Append(Invariant, $"data-axis-low=\"{Number(axis.Low)}\" data-axis-high=\"{Number(axis.High)}\">");
        svg.Append(Invariant, $"<title>{Escaped(ticker)}, {candles.Count} {Escaped(interval)} candles from {candles[0].First:yyyy-MM-dd} to {candles[^1].Last:yyyy-MM-dd}</title>");
        svg.Append(Invariant, $"<desc>{Escaped(interval)} candles with the 20, 50 and 200 session averages over a volume pane on a shared time axis, the night's level bands shown by the page's toggle and a listing rule's buy, stop and target as lines.</desc>");

        // The averages named above the picture, which the shell's script sets to the candle under the pointer and back to
        // these words when it leaves.
        svg.Append("<g class=\"m-legend\">");

        for (var line = 0; line < PageAverages.Length; line++)
        {
            var (name, _) = PageAverages[line];
            var (x, y) = legendSlots[line];

            svg.Append(Invariant, $"<line class=\"m-legend-swatch\" x1=\"{Number(x)}\" y1=\"{Number(y - 4)}\" x2=\"{Number(x + 28)}\" y2=\"{Number(y - 4)}\" {AverageStroke(line)}/>");
            svg.Append(Invariant, $"<text class=\"m-legend-t\" data-legend=\"{name}\" data-rest=\"{Escaped(rest[line])}\" x=\"{Number(x + 34)}\" y=\"{Number(y)}\">{Escaped(rest[line])}</text>");
        }

        svg.Append("</g>");
        svg.Append(Invariant, $"<g class=\"m-body\" transform=\"translate(0,{LegendRow + legendExtra})\">");

        var clip = Formatted($"chart-pane-{Escaped(ticker)}-{Escaped(interval)}-{(classes.EndsWith("levels", StringComparison.Ordinal) ? "levels" : "plain")}");

        svg.Append(Invariant, $"<clipPath id=\"{clip}\"><rect x=\"{Margin}\" y=\"0\" width=\"{Width - (2 * Margin)}\" height=\"{PriceHeight}\"/></clipPath>");
        svg.Append(Invariant, $"<rect class=\"m-plot\" x=\"{Margin}\" y=\"0\" width=\"{Width - (2 * Margin)}\" height=\"{PriceHeight}\"/>");

        // The price's gridlines behind everything, each labelled in the column once the plan's prices have their places.
        var step = ChartScale.Step(axis.Low, axis.High);
        var gridlines = ChartScale.Lines(axis.Low, axis.High, step);

        svg.Append(Invariant, $"<g class=\"price-grid\" data-step=\"{Number(step)}\" data-lines=\"{gridlines.Count}\">");

        foreach (var price in gridlines)
        {
            svg.Append(Invariant, $"<line class=\"m-gridline\" data-price=\"{price.ToString("R", Invariant)}\" x1=\"{Margin}\" y1=\"{Number(At(axis, price))}\" x2=\"{Width - Margin}\" y2=\"{Number(At(axis, price))}\"/>");
        }

        svg.Append("</g>");

        // The night's bands, in a group the page's toggle shows and hides, behind everything else.
        if (bands.Count > 0)
        {
            svg.Append(Invariant, $"<g class=\"level-bands\" data-bands=\"{bands.Count}\">");

            foreach (var band in bands)
            {
                var top = At(axis, PlotValue(band.HighEdge));
                var bottom = At(axis, PlotValue(band.LowEdge));
                var support = band.Role == "support";

                svg.Append(Invariant, $"<rect class=\"level-band\" data-role=\"{Escaped(band.Role)}\" data-low-edge=\"{band.LowEdge.ToString(Invariant)}\" data-high-edge=\"{band.HighEdge.ToString(Invariant)}\" ");
                svg.Append(Invariant, $"x=\"{Margin}\" y=\"{Number(Math.Min(top, bottom))}\" width=\"{Width - (2 * Margin)}\" height=\"{Number(Math.Max(Math.Abs(bottom - top), 1))}\" ");
                svg.Append(Invariant, $"fill=\"{(support ? SupportHue : ResistanceHue)}\" fill-opacity=\"{Number(band.Immediate ? 0.22 : 0.12)}\"/>");
            }

            svg.Append("</g>");
        }

        // The averages beneath the candles, one path a run of values, so a candle with no stored average breaks the line.
        for (var line = 0; line < PageAverages.Length; line++)
        {
            var (name, _) = PageAverages[line];
            var run = new StringBuilder();

            svg.Append(Invariant, $"<g class=\"moving-average\" data-average=\"{name}\" data-values=\"{candles.Count(candle => AverageOf(candle, name) is not null)}\" clip-path=\"url(#{clip})\">");

            for (var index = 0; index <= candles.Count; index++)
            {
                if (index < candles.Count && AverageOf(candles[index], name) is { } point)
                {
                    run.Append(run.Length == 0 ? 'M' : 'L').Append(Number(Centre(index))).Append(' ').Append(Number(At(axis, point))).Append(' ');

                    continue;
                }

                if (run.Length > 0)
                {
                    svg.Append(Invariant, $"<path d=\"{run.ToString().Trim()}\" fill=\"none\" {AverageStroke(line)}/>");
                    run.Clear();
                }
            }

            svg.Append("</g>");
        }

        // Each candle with what the pointer reads of it, and a column the height of the pane the pointer finds it by.
        for (var index = 0; index < candles.Count; index++)
        {
            var candle = candles[index];
            var centre = Centre(index);
            var openY = At(axis, PlotValue(candle.Open));
            var closeY = At(axis, PlotValue(candle.Close));
            var height = Math.Abs(openY - closeY);
            var left = centre - (body / 2);

            svg.Append(Invariant, $"<g class=\"candle\" data-at=\"{index}\" data-first=\"{candle.First:yyyy-MM-dd}\" data-last=\"{candle.Last:yyyy-MM-dd}\" ");
            svg.Append(Invariant, $"data-open=\"{candle.Open.ToString(Invariant)}\" data-high=\"{candle.High.ToString(Invariant)}\" data-low=\"{candle.Low.ToString(Invariant)}\" data-close=\"{candle.Close.ToString(Invariant)}\" data-volume=\"{candle.Volume}\" ");
            svg.Append(Invariant, $"data-average20=\"{(candle.Sma20 is { } a20 ? a20.ToString("R", Invariant) : "none")}\" data-average50=\"{(candle.Sma50 is { } a50 ? a50.ToString("R", Invariant) : "none")}\" data-average200=\"{(candle.Sma200 is { } a200 ? a200.ToString("R", Invariant) : "none")}\" ");
            svg.Append(Invariant, $"data-reading=\"{Escaped(ChartReading(candles, index))}\" data-box=\"{Escaped(ChartBox(candles, index))}\" ");
            svg.Append(Invariant, $"data-x=\"{Number(centre)}\" data-close-y=\"{Number(closeY)}\" data-close-shown=\"{Figures.Dollars(candle.Close)}\"");

            foreach (var (name, words) in PageAverages)
            {
                svg.Append(Invariant, $" data-{name}=\"{Escaped(CandleLegend(words, AverageOf(candle, name), axis))}\"");
            }

            svg.Append('>');
            svg.Append(Invariant, $"<rect class=\"candle-hit\" x=\"{Number(centre - (slot / 2))}\" y=\"0\" width=\"{Number(slot)}\" height=\"{PriceHeight + Gap + VolumeHeight}\" fill=\"transparent\"/>");
            svg.Append(Invariant, $"<line x1=\"{Number(centre)}\" y1=\"{Number(At(axis, PlotValue(candle.High)))}\" x2=\"{Number(centre)}\" y2=\"{Number(At(axis, PlotValue(candle.Low)))}\" stroke=\"var(--ink, #1c1c1c)\" stroke-width=\"1\"/>");
            svg.Append(height < 1
                ? Formatted($"<line x1=\"{Number(left)}\" y1=\"{Number(closeY)}\" x2=\"{Number(left + body)}\" y2=\"{Number(closeY)}\" stroke=\"var(--ink, #1c1c1c)\" stroke-width=\"1\"/>")
                : Formatted($"<rect x=\"{Number(left)}\" y=\"{Number(Math.Min(openY, closeY))}\" width=\"{Number(body)}\" height=\"{Number(height)}\" fill=\"{(candle.Close > candle.Open ? "none" : "var(--ink, #1c1c1c)")}\" stroke=\"var(--ink, #1c1c1c)\" stroke-width=\"1\"/>"));
            svg.Append("</g>");
        }

        // A listing rule's plan as rules across the pane, the buy and the target in the gain's green and the stop in the
        // loss's red, each named in the column with the rule's name.
        var named = new List<(double Y, string Text, string Kind, ChartPlan Plan)>();

        static string SetOf(ChartPlan plan) =>
            Formatted($"<g class=\"plan-set{(plan.Shown ? " on" : string.Empty)}\"{(plan.Key is { } key ? Formatted($" data-plan-lines=\"{Escaped(key)}\"") : string.Empty)}>");

        foreach (var plan in plans)
        {
            svg.Append(SetOf(plan));

            foreach (var (kind, price, words) in new (string Kind, decimal? Price, string Words)[]
            {
                ("buy", plan.Buy, plan.BuyWords ?? Formatted($"{plan.Rule} buys at the next open, planned from {Figures.Dollars(plan.Buy)}")),
                ("stop", plan.Stop, plan.Stop is { } stop ? Formatted($"{plan.Rule} stop {Price(stop)}") : string.Empty),
                ("target", plan.Target, plan.Target is { } target ? Formatted($"{plan.Rule} target {Price(target)}") : string.Empty),
            })
            {
                if (price is not { } at)
                {
                    continue;
                }

                var y = At(axis, PlotValue(at));

                svg.Append(Invariant, $"<line class=\"plan-line plan-{kind}\" data-rule=\"{Escaped(plan.Rule)}\" data-kind=\"{kind}\" data-price=\"{at.ToString(Invariant)}\" ");
                svg.Append(Invariant, $"x1=\"{Margin}\" y1=\"{Number(y)}\" x2=\"{Width - Margin}\" y2=\"{Number(y)}\"{(kind == "buy" ? " stroke-dasharray=\"6 3\"" : string.Empty)}><title>{Escaped(words)}</title></line>");
                named.Add((y, Formatted($"{(kind == "buy" ? "buy" : kind)} {Price(at)}"), kind, plan));
            }

            svg.Append("</g>");
        }

        // A flag on each night a rule or an account picked the stock, over the candle holding it, the newest few named beside their
        // poles; and behind each the lines a press draws faintly, from that candle to the one it ended on.
        var flagged = flags
            .Select(flag => (Flag: flag, At: IndexHolding(candles, flag.Session)))
            .Where(pair => pair.At >= 0)
            .OrderByDescending(pair => pair.Flag.Session)
            .ToArray();

        if (flagged.Length > 0)
        {
            svg.Append(Invariant, $"<g class=\"pick-flags\" data-flags=\"{flagged.Length}\">");

            var wordsOf = new Dictionary<string, List<(double X, double Y)>>(StringComparer.Ordinal);

            foreach (var (flag, at) in flagged)
            {
                // One account's flags stand shown at a time, so each account's words make room for its own alone.
                if (!wordsOf.TryGetValue(flag.Account ?? string.Empty, out var wordsAt))
                {
                    wordsOf[flag.Account ?? string.Empty] = wordsAt = [];
                }

                var off = flag.Shown ? string.Empty : " off";
                var whose = flag.Account is { } account ? Formatted($" data-flag-acct=\"{Escaped(account)}\"") : string.Empty;
                var x = Centre(at);
                var foot = At(axis, PlotValue(candles[at].High)) - 4;
                var top = Math.Max(10, foot - 24);
                var until = flag.Until is { } ended && IndexHolding(candles, ended) is >= 0 and var endedAt ? Math.Max(Centre(endedAt), x + slot) : Width - Margin;
                var words = flag.Session.ToString("d MMM", Invariant) + " · " + flag.Words;

                svg.Append(Invariant, $"<g class=\"pick-faint{(flag.Drawn ? " on" : string.Empty)}{off}\" data-flag-lines=\"{Escaped(flag.Key)}\"{whose} clip-path=\"url(#{clip})\">");

                foreach (var (kind, price) in new (string, decimal?)[] { ("buy", flag.Buy), ("stop", flag.Stop), ("target", flag.Target) })
                {
                    if (price is { } drawnAt)
                    {
                        var y = At(axis, PlotValue(drawnAt));

                        svg.Append(Invariant, $"<line class=\"plan-{kind}\" data-price=\"{drawnAt.ToString(Invariant)}\" x1=\"{Number(x)}\" y1=\"{Number(y)}\" x2=\"{Number(until)}\" y2=\"{Number(y)}\" stroke-dasharray=\"3 4\"><title>{Escaped(words)}: {(kind == "target" ? "take profit" : kind)} {Price(drawnAt)}</title></line>");
                    }
                }

                // Two flags' words never over one another: one whose place is taken is its pole and its title alone.
                var said = wordsAt.Count < FlagsNamed && !wordsAt.Any(other => Math.Abs(other.Y - top) < 14 && Math.Abs(other.X - x) < (words.Length * LegendCharacter) + 14);

                if (said)
                {
                    wordsAt.Add((x, top));
                }

                var left = x + 12 + (words.Length * LegendCharacter) > Width - Margin;

                svg.Append(Invariant, $"</g><g class=\"pick-flag{off}\" data-flag=\"{Escaped(flag.Key)}\"{whose} data-kind=\"{Escaped(flag.Kind)}\" data-session=\"{flag.Session:yyyy-MM-dd}\" data-at=\"{at}\" role=\"button\" tabindex=\"0\" aria-pressed=\"{(flag.Drawn ? "true" : "false")}\"><title>{Escaped(words)}. Press to draw its plan faintly.</title>");
                svg.Append(Invariant, $"<rect class=\"pick-hit\" x=\"{Number(x - 8)}\" y=\"{Number(top - 4)}\" width=\"22\" height=\"{Number(foot - top + 8)}\" fill=\"transparent\"/>");
                svg.Append(Invariant, $"<line x1=\"{Number(x)}\" y1=\"{Number(foot)}\" x2=\"{Number(x)}\" y2=\"{Number(top)}\"/><path d=\"M{Number(x)} {Number(top)}l9 4l-9 4z\"/>");
                svg.Append(said ? Formatted($"<text class=\"pick-flag-t\" x=\"{Number(left ? x - 5 : x + 12)}\" y=\"{Number(top + 8)}\" text-anchor=\"{(left ? "end" : "start")}\">{Escaped(words)}</text>") : string.Empty);
                svg.Append("</g>");
            }

            svg.Append("</g>");
        }

        // Each report and ex-dividend date on the candle whose sessions hold it.
        var marked = events
            .Select(item => (Item: item, At: IndexHolding(candles, item.Session)))
            .Where(pair => pair.At >= 0)
            .OrderBy(pair => pair.Item.Session)
            .ToArray();

        if (marked.Length > 0)
        {
            svg.Append(Invariant, $"<g class=\"chart-events\" data-events=\"{marked.Length}\">");

            foreach (var (item, at) in marked)
            {
                var x = Centre(at);
                var (kind, tag) = item.Kind switch
                {
                    ChartEvent.Report => ("ev-report", "R"),
                    ChartEvent.BadPrint => ("ev-bad", "!"),
                    _ => ("ev-dividend", "D"),
                };

                svg.Append(Invariant, $"<g class=\"ev-mark {kind}\" data-kind=\"{Escaped(item.Kind)}\" data-session=\"{item.Session:yyyy-MM-dd}\" data-at=\"{at}\"><title>{Escaped(item.Says)}</title>");
                svg.Append(Invariant, $"<rect class=\"ev-tag\" x=\"{Number(x - 6)}\" y=\"{PriceHeight - 15}\" width=\"12\" height=\"12\" rx=\"2\"/>");
                svg.Append(Invariant, $"<text class=\"ev-tag-t\" x=\"{Number(x)}\" y=\"{PriceHeight - 5.5}\" text-anchor=\"middle\">{tag}</text></g>");
            }

            svg.Append("</g>");
        }

        // The newest close as a rule and a tag in the column, and the plan's prices named beside it.
        var now = At(axis, PlotValue(candles[^1].Close));

        svg.Append(Invariant, $"<line class=\"m-now\" x1=\"{Margin}\" y1=\"{Number(now)}\" x2=\"{Width - Margin}\" y2=\"{Number(now)}\" stroke-dasharray=\"4 3\"/>");
        svg.Append(Invariant, $"<g class=\"price-column\" data-close=\"{candles[^1].Close.ToString(Invariant)}\">");
        svg.Append(Invariant, $"<line class=\"m-axisline\" x1=\"{Width + 1}\" y1=\"0\" x2=\"{Width + 1}\" y2=\"{PriceHeight}\"/>");
        svg.Append(Invariant, $"<rect class=\"m-nowtag\" x=\"{Width + 4}\" y=\"{Number(now - 11)}\" width=\"{AxisWidth - 6}\" height=\"22\" rx=\"2\"/>");
        svg.Append(Invariant, $"<text class=\"m-nowtag-t\" x=\"{Width + ColumnLabelAt}\" y=\"{Number(now + 5)}\">{Figures.Dollars(candles[^1].Close)}</text>");

        var placed = new List<double> { now };

        // The prices of the plan shown keep their places from the gridlines'; a plan its card has yet to show keeps its own from the
        // close's and its others' alone, since the two are never drawn together.
        foreach (var plan in plans)
        {
            var taken = plan.Shown ? placed : [now];

            svg.Append(SetOf(plan));

            foreach (var (y, text, kind, _) in named.Where(price => price.Plan == plan).OrderBy(price => Math.Abs(price.Y - now)))
            {
                if (y < 8 || y > PriceHeight - 4 || taken.Any(other => Math.Abs(other - y) < 18))
                {
                    continue;
                }

                taken.Add(y);
                svg.Append(Invariant, $"<text class=\"m-tick plan-tick-{kind}\" x=\"{Width + ColumnLabelAt}\" y=\"{Number(y + 5)}\">{Escaped(text)}</text>");
            }

            svg.Append("</g>");
        }

        // Each gridline's price, where no price named above stands in its place.
        foreach (var price in gridlines)
        {
            var y = At(axis, price);

            if (y >= 8 && y <= PriceHeight - 4 && !placed.Any(other => Math.Abs(other - y) < 18))
            {
                svg.Append(Invariant, $"<text class=\"m-tick price-grid-t\" data-price=\"{price.ToString("R", Invariant)}\" x=\"{Width + ColumnLabelAt}\" y=\"{Number(y + 5)}\">${ChartScale.Label(price, step)}</text>");
            }
        }

        svg.Append("</g>");

        // Volume beneath, each bar in the hue of its candle's close on the one before it.
        var volumeTop = PriceHeight + Gap;

        svg.Append(Invariant, $"<g class=\"volume-pane\" data-candles=\"{candles.Count}\">");
        svg.Append(Invariant, $"<line x1=\"{Margin}\" y1=\"{volumeTop}\" x2=\"{Width - Margin}\" y2=\"{volumeTop}\" stroke=\"var(--rule, #d8d8d8)\" stroke-width=\"1\"/>");

        for (var index = 0; index < candles.Count; index++)
        {
            var candle = candles[index];
            var height = candle.Volume * 1.0 / busiest * (VolumeHeight - Margin);
            var side = ChangeOf(candles, index) is { } moved ? moved.Change > 0 ? "up" : moved.Change < 0 ? "down" : "flat" : "flat";

            svg.Append(Invariant, $"<rect class=\"volume vol-{side}\" data-last=\"{candle.Last:yyyy-MM-dd}\" x=\"{Number(Centre(index) - (body / 2))}\" ");
            svg.Append(Invariant, $"y=\"{Number(volumeTop + VolumeHeight - Margin - height)}\" width=\"{Number(body)}\" height=\"{Number(height)}\"/>");
        }

        svg.Append(Invariant, $"<text class=\"m-cap\" x=\"{Margin}\" y=\"{volumeTop - 6}\">Volume, the tallest bar {loudest.ToString("N0", Invariant)} shares</text>");
        svg.Append("</g>");

        // The shared time axis: the first and last candles and three between, each by its last session.
        svg.Append("<g class=\"time-axis\">");

        var dateY = PriceHeight + Gap + VolumeHeight + DateRow - 3;

        foreach (var tick in new[] { 0, candles.Count / 4, candles.Count / 2, candles.Count * 3 / 4, candles.Count - 1 }.Distinct())
        {
            var anchor = tick == 0 ? "start" : tick == candles.Count - 1 ? "end" : "middle";
            var x = tick == 0 ? Margin : tick == candles.Count - 1 ? Width - Margin : Centre(tick);

            svg.Append(Invariant, $"<text class=\"m-tick\" x=\"{Number(x)}\" y=\"{dateY}\" text-anchor=\"{anchor}\">{candles[tick].Last:yyyy-MM-dd}</text>");
        }

        svg.Append("</g>");

        // What the pointer, a tap or the arrow keys set on a candle: a thin line through it and its volume bar, and its close
        // marked in the price column. The shell's script places and shows them.
        svg.Append(Invariant, $"<g class=\"chart-cross\"><line class=\"chart-cross-line\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"{PriceHeight + Gap + VolumeHeight}\"/>");
        svg.Append(Invariant, $"<g class=\"chart-cross-close\"><rect class=\"chart-cross-tag\" x=\"{Width + 4}\" y=\"-11\" width=\"{AxisWidth - 6}\" height=\"22\" rx=\"2\"/>");
        svg.Append(Invariant, $"<text class=\"m-nowtag-t chart-cross-t\" x=\"{Width + ColumnLabelAt}\" y=\"5\"></text></g></g>");
        svg.Append("</g></svg>");

        return svg.ToString();
    }

    // The box the shell's script shows beside a candle: its session, or the week's or month's first and last; its open, high,
    // low and close; its change on the candle before in price and per cent in the gain's or the loss's colour with its sign;
    // its volume in full; and each average at its last session.
    // see: The chart page draws a box beside the candle under the pointer or a tap or the arrow keys, and rests on the newest candle's line
    public static string ChartBox(IReadOnlyList<ChartCandle> candles, int at)
    {
        var candle = candles[at];
        var change = ChangeOf(candles, at) is { } moved ? SignedFigure(moved.Percent, 2, ChangeSaid(moved)) : "no candle before";
        var box = new StringBuilder();

        box.Append(Invariant, $"<div class=\"chart-box-when\">{SessionsOf(candle)}</div><dl>");

        var rows = new List<(string Label, string Value)>
        {
            ("Open", Figures.Dollars(candle.Open)),
            ("High", Figures.Dollars(candle.High)),
            ("Low", Figures.Dollars(candle.Low)),
            ("Close", Figures.Dollars(candle.Close)),
            ("Change", change),
            ("Volume", candle.Volume.ToString("N0", Invariant)),
        };

        rows.AddRange(PageAverages.Select(average => (average.Words, AverageOf(candle, average.Name) is { } held ? AverageSaid(held) : "not stored")));

        foreach (var (label, value) in rows)
        {
            box.Append(Invariant, $"<dt>{label}</dt><dd>{value}</dd>");
        }

        return box.Append("</dl>").ToString();
    }

    // An average as the legend names it under the pointer, and whether it stands off the chart at that candle.
    static string CandleLegend(string words, double? value, PriceAxis axis) =>
        Formatted($"{LegendWords(words, value)}{(value is { } at ? OffChart(axis, at) : string.Empty)}");

    // An average as the legend names it at a candle: its words and its value there, or that none is stored.
    static string LegendWords(string words, double? value) =>
        value is { } at ? Formatted($"{words} {AverageSaid(at)}") : Formatted($"{words} not stored");

    // An average of closes, which is a statistic, drawn as the price it stands at.
    static string AverageSaid(double value) => "$" + value.ToString("#,##0.00", Invariant);

    // The candle whose first and last sessions hold a day, or none.
    static int IndexHolding(IReadOnlyList<ChartCandle> candles, DateOnly session)
    {
        for (var at = 0; at < candles.Count; at++)
        {
            if (candles[at].First <= session && session <= candles[at].Last)
            {
                return at;
            }
        }

        return -1;
    }
}
