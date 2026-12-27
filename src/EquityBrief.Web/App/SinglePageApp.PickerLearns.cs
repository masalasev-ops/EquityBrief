using System.Globalization;
using System.Text;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// One cell of a grid the trained partner wrote: the first reading's fifth down and the second's across, the stock-days of 2005
// to 2018 in it and their mean move over the span the fit read.
public sealed record PartnerGridCell(int Down, int Across, int Cases, double? Mean);

// A grid of two readings the trained partner wrote, its first reading down and its second across.
public sealed record PartnerGridView(string First, string Second, IReadOnlyList<PartnerGridCell> Cells);

// One fit of the trained partner as the page draws it: the sessions its return was read over, the stock-days it learned on
// and was checked on, its best-scored fifth of the check years less the other fifths', the shuffled scorings it was judged
// against and how many did as well, its top fifth less its bottom fifth, each reading's share of its trees' decisions and its
// grids.
public sealed record PartnerFitView(
    string RunId,
    int Horizon,
    int Trained,
    int Checked,
    double? TopLessRest,
    int? Shuffles,
    int? Beaten,
    double? Spread,
    IReadOnlyList<(string Reading, double Share)> Shares,
    IReadOnlyList<PartnerGridView> Grids);

// One of the picker's own rules on the index: its words, what became of it and why, the partner findings its line reads, none
// recorded on a rule written before they were, and its test over 2005 to 2018 with the later years in one word.
public sealed record PickerRuleView(string Words, string Outcome, string? Why, string? Findings, int? EarlyPicks, double? EarlyEdge, string? Verdict)
{
    // The rule's line, none where its row holds none.
    public string? Line { get; init; }
}

// What the picker learns on an index: the partner's newest fit over the 2 weeks after, the newest read over the month after,
// and the picker's own rules.
public sealed record PickerLearnsView(string Index, PartnerFitView? Fit, PartnerFitView? Earlier, IReadOnlyList<PickerRuleView> Rules)
{
    // The newest fit over the stocks' own readings alone, which the picker never reads, none before it is fitted.
    public PartnerFitView? StockReadings { get; init; }

    // The AI judge's weekly reviews of the picker, every index's, the newest of the index drawn under its part.
    public IReadOnlyList<EquityBrief.Core.Judge.ReviewStored> Reviews { get; init; } = [];
}

// What it learns, the third page of the AI stock picker's menu, on the index chosen, one section at a time: how the parts
// connect; how the trained partner held up on the years it never saw, the readings that mattered most and its grids; the
// picker's own rules with the findings each read; and the weekly reviews. No figure of the partner's names a stock or a date
// from 2019 on.
// see: The trained partner learns the 2 weeks after each session and is judged against a thousand shuffled scorings of the years it never saw
// see: Each of the picker's own rules records the partner findings its line reads, worked by code from the line
public sealed partial class SinglePageApp
{
    public const string LearnsPartKey = "part";

    public const string LearnsPairKey = "pair";

    public static IReadOnlyList<(string Key, string Words)> LearnsParts { get; } =
    [
        ("partner", Core.Paper.StrategyNames.Of(Core.Paper.StrategyNames.Partner)),
        ("rules", "Its own rules"),
        ("reviews", "Weekly reviews"),
    ];

    // What the picker is told of the partner's check, on an index where it beat luck and on one where it did not.
    public const string FoundTold = "<p class=\"pp-note\" data-told=\"found\">If it cannot beat luck on the years it never saw, its findings are noise, and the picker is told so. Here it did, and the picker's ask states this verdict and how many shuffled scorings did as well.</p>";

    public const string LuckTold = "<p class=\"pp-note\" data-told=\"luck\">It did not beat luck on the years it never saw, so its findings may be noise, and the picker is told so: its ask states this verdict and how many shuffled scorings did as well, and hands over each finding labelled as not shown to beat luck.</p>";

    public const string NoReviewsYet = "No weekly review of the picker on this index yet. The first is written after the first Sunday run that reads its picks here.";

    static string LearnsHref(UniverseChoice chosen, string part, int pair = 1) =>
        string.Create(CultureInfo.InvariantCulture, $"{PickerLearnsRoute}?{Universes.Query}={chosen.Word}&amp;{LearnsPartKey}={part}{(pair > 1 ? $"&amp;{LearnsPairKey}={pair}" : string.Empty)}");

    // A reading in a few plain words, and where its value is the market's, the same for every stock on a day, said so.
    // see: Every reading the AI stock picker's pages name is said in plain words, and the market-wide readings are named as such
    static string ReadingWords(string column) =>
        ReadingNames.Of(column) + (ReadingNames.MarketWide.Contains(column) ? " (the same for every stock that day)" : string.Empty);

    static string SignedShare(double fraction) => (fraction * 100).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "%";

    static string Whole(int count) => count.ToString("#,##0", CultureInfo.InvariantCulture);

    public string PickerLearnsRegion(PickerLearnsView view, UniverseChoice chosen, string? part, int pair, string selector = "")
    {
        var shown = LearnsParts.FirstOrDefault(one => one.Key == part).Key ?? LearnsParts[0].Key;
        var html = new StringBuilder();

        html.Append(CultureInfo.InvariantCulture, $"<section class=\"picker-learns\" data-index=\"{Escaped(view.Index)}\" data-part=\"{shown}\">");
        var heading = PickerMenu + " · " + PickerLearnsEntry + ": " + chosen.Titled;

        html.Append(Cards.Masthead(heading, $"<span class=\"m-screen\">{Escaped(heading)}</span>", view.Fit is null ? Core.Paper.OldResults.Now is null ? "No 2-week fit yet" : "No new 2-week fit yet" : "The newest 2-week fit"));
        html.Append(selector);
        html.Append(CultureInfo.InvariantCulture, $"<div class=\"ap-title\"><div><div class=\"lbl\">{PickerMenu}</div><h1>{PickerLearnsEntry}, {Escaped(chosen.Name)}</h1>");
        html.Append("<p class=\"lede\">How the picker gets better: what the statistics found in the history from 2005 to 2018, the rules the picker wrote from it, and the weekly review that grades its picks. Each index learns on its own.</p></div>");
        html.Append("<nav class=\"ap-ver\" aria-label=\"Which part\">");

        foreach (var (key, words) in LearnsParts)
        {
            html.Append(CultureInfo.InvariantCulture, $"<a class=\"ap-ver-b{(key == shown ? " on" : string.Empty)}\" data-part=\"{key}\" href=\"{LearnsHref(chosen, key)}\"{(key == shown ? " aria-current=\"true\"" : string.Empty)}>{Escaped(words)}</a>");
        }

        html.Append("</nav></div>");
        html.Append(Flow());

        switch (shown)
        {
            case "partner":
                html.Append(CheckCard(view, chosen));
                html.Append(SharesCard(view.Fit));
                html.Append(GridCard(view.Fit, chosen, pair));
                html.Append(RulesCard(view, chosen));
                break;
            case "rules":
                html.Append(RulesCard(view, chosen));
                break;
            default:
                var newest = view.Reviews.Where(review => review.Index == chosen.Code).OrderByDescending(review => review.Week).FirstOrDefault();
                var every = $"<p class=\"lm-small\"><a href=\"{ReviewRoute}?{Universes.Query}={chosen.Word}\">Every week's review, newest first</a></p>";

                html.Append(newest is null
                    ? $"<section class=\"card\" data-region=\"reviews\"><div class=\"card-h\"><div><div class=\"lbl\">The weekly review</div><h2>Weekly reviews</h2></div></div><div class=\"card-b\"><p class=\"empty\">{Escaped(NoReviewsYet)}</p></div></section>"
                    : $"<section class=\"card\" data-region=\"reviews\"><div class=\"card-h\"><div><div class=\"lbl\">The weekly review</div><h2>The week of Sunday {Day(newest.Week)}</h2></div></div><div class=\"card-b\">{ReviewBody(newest, chosen)}{every}</div></section>");
                break;
        }

        return html.Append("</section>").ToString();
    }

    // The four parts and how they connect.
    static string Flow() =>
        "<section class=\"ap-flow\" data-region=\"flow\">"
        + "<div class=\"fl p\"><b>Statistics only, no AI</b>a statistical model. Studies 2005 to 2014, checks itself on 2015 to 2018, and reports what mattered.</div><i aria-hidden=\"true\">&#8594;</i>"
        + "<div class=\"fl a\"><b>The AI stock picker</b>your local model. Reads what the statistics found and writes rules of its own.</div><i aria-hidden=\"true\">&#8594;</i>"
        + "<div class=\"fl c\"><b>Code</b>tests each rule on 2005 to 2018. A rule that holds up becomes a new picker version on paper.</div><i aria-hidden=\"true\">&#8594;</i>"
        + "<div class=\"fl j\"><b>The weekly review</b>your local model grades the live picks, finds where they lose, and asks for changes.</div>"
        + "</section>";

    static string Card(string region, string label, string heading, string? lede, string body) =>
        $"<section class=\"card\" data-region=\"{region}\"><div class=\"card-h\"><div><div class=\"lbl\">{Escaped(label)}</div><h2>{Escaped(heading)}</h2>{(lede is null ? string.Empty : $"<p class=\"lede\">{Escaped(lede)}</p>")}</div></div><div class=\"card-b\">{body}</div></section>";

    // How the partner's newest fit held up on the check years, and the fit read over the month after as it was written.
    static string CheckCard(PickerLearnsView view, UniverseChoice chosen)
    {
        var body = new StringBuilder();

        if (view.Fit is { } fit)
        {
            var verdict = Partner.Verdict(fit.TopLessRest, fit.Shuffles, fit.Beaten);

            body.Append("<div class=\"ap-tiles four\" data-tiles>");
            body.Append(CultureInfo.InvariantCulture, $"<div class=\"t\" data-tile=\"trained\"><span class=\"k\">Trained on {Partner.TrainFrom} to {Partner.TrainThrough}</span><b>{Whole(fit.Trained)}</b><span class=\"s\">stock-days of the index's members, one every 2 weeks</span></div>");
            body.Append(CultureInfo.InvariantCulture, $"<div class=\"t\" data-tile=\"checked\"><span class=\"k\">Checked on {Partner.CheckFrom} to {Partner.CheckThrough}</span><b>{Whole(fit.Checked)}</b><span class=\"s\">stock-days it never trained on</span></div>");
            body.Append(CultureInfo.InvariantCulture, $"<div class=\"t\" data-tile=\"top\"><span class=\"k\">Its top fifth against the rest</span><b>{(fit.TopLessRest is { } top ? SignedShare(top) : "None")}</b><span class=\"s\">average 2-week move, its best-scored fifth minus the others, {Partner.CheckFrom} to {Partner.CheckThrough}</span></div>");
            body.Append(CultureInfo.InvariantCulture, $"<div class=\"t\" data-tile=\"verdict\" data-verdict=\"{(verdict == Partner.FoundSomething ? "found" : "luck")}\"><span class=\"k\">Verdict</span><b>{Escaped(verdict)}</b><span class=\"s\">against {Whole(fit.Shuffles ?? Partner.Shuffles)} shuffled scorings of the same years: {Whole(fit.Beaten ?? 0)} did as well</span></div>");
            // see: The picker's ask states the trained partner's verdict and shuffle count, and labels findings not shown to beat luck
            body.Append("</div>").Append(verdict == Partner.FoundSomething ? FoundTold : LuckTold);
        }
        else
        {
            body.Append(CultureInfo.InvariantCulture, $"<p class=\"empty\" data-fit=\"none\">{Escaped(Core.Paper.OldResults.ByHandOr($"The {chosen.Name} has no fit of Statistics only, no AI over the 2 weeks after a pick yet."))}</p>");
        }

        // The two verdicts side by side: every reading, which the picker reads, and the stocks' own readings alone, the readings
        // the same for every stock on a day left out.
        // see: The trained partner is fitted once more without the market-wide readings, and the picker reads none of that fit
        // see: What it learns says the two verdicts in plain words and marks a picker rule resting on market-wide readings alone
        if (view.Fit is { } every)
        {
            var (everySaid, stocksSaid) = VerdictsSaid(every, view.StockReadings);

            string Side(string key, string label, string said, PartnerFitView? side) => side is null
                ? $"<div class=\"t\" data-fit-side=\"{key}\"><span class=\"k\">{Escaped(label)}</span><p class=\"fit-said\" data-fit-said>{Escaped(said)}</p><span class=\"s\">its fit runs on your word</span></div>"
                : string.Create(CultureInfo.InvariantCulture, $"<div class=\"t\" data-fit-side=\"{key}\"><span class=\"k\">{Escaped(label)}</span><p class=\"fit-said\" data-fit-said>{Escaped(said)}</p><span class=\"s\">top fifth against the rest {(side.TopLessRest is { } top ? SignedShare(top) : "none")}; {Whole(side.Beaten ?? 0)} of {Whole(side.Shuffles ?? Partner.Shuffles)} shuffled scorings did as well</span></div>");

            body.Append("<h3 class=\"lm-h\">With and without the market's readings</h3><div class=\"ap-tiles two\" data-fit-sides>")
                .Append(Side("every", "Every reading (what the picker reads)", everySaid, every))
                .Append(Side("stocks", "The stocks' own readings alone", stocksSaid, view.StockReadings))
                .Append("</div><p class=\"pp-note\" data-fit-sides-note>The market's readings are the same for every stock on a day: the VIX, stocks at a year's high less those at a year's low, the index funds against each other and against their averages, and breadth. A fit that leans on them says which days were good to buy, not which stocks.</p>");
        }

        if (view.Earlier is { } earlier)
        {
            body.Append(CultureInfo.InvariantCulture, $"<p class=\"pp-note\" data-fit=\"earlier\">The earlier fit, read over the month after, stands as it was written: trained on {Whole(earlier.Trained)} stock-days and checked on {Whole(earlier.Checked)}, its top fifth's month {(earlier.Spread is { } spread ? SignedShare(spread) : "none")} against its bottom fifth's.</p>");
        }

        return Card("partner-check", "Statistics only, no AI · did it find anything real?", "How it held up on years it never saw", null, body.ToString());
    }

    public const string EveryReadingSaid = "With every reading: ";

    public const string StockReadingsSaid = "With the stock's own readings alone: ";

    public const string MarketRoseSaid = "found something, but almost all of it was when the whole market rose";

    public const string MarketTiming = "a market-timing rule: picks no stock over another";

    // The two verdicts in plain words: every reading's found something said to have come from the whole market rising where
    // the stocks' own readings alone were not told apart from luck.
    public static (string Every, string Stocks) VerdictsSaid(PartnerFitView every, PartnerFitView? stocks)
    {
        static string Plain(string verdict) => verdict == Partner.FoundSomething ? "found something" : "not told apart from luck";

        var everyVerdict = Partner.Verdict(every.TopLessRest, every.Shuffles, every.Beaten);
        var stocksVerdict = stocks is null ? null : Partner.Verdict(stocks.TopLessRest, stocks.Shuffles, stocks.Beaten);

        return (
            EveryReadingSaid + (everyVerdict == Partner.FoundSomething && stocksVerdict == Partner.NotToldFromLuck ? MarketRoseSaid : Plain(everyVerdict)),
            StockReadingsSaid + (stocksVerdict is null ? "not fitted yet" : Plain(stocksVerdict)));
    }

    // A picker rule whose every band and whose ranking read a market-wide reading, the same for every stock on a night, so it
    // picks no stock over another; a line that does not parse is none.
    public static bool IsMarketTiming(string? line) =>
        line is not null && PickerRules.Parse(line).Rule is { } rule
        && rule.Conditions.All(condition => ReadingNames.MarketWide.Contains(condition.Reading)) && ReadingNames.MarketWide.Contains(rule.Ranking);

    // The readings that mattered most by their share of the trees' decisions, as a ranked bar list.
    static string SharesCard(PartnerFitView? fit)
    {
        if (fit is null || fit.Shares.Count == 0)
        {
            return Card("partner-shares", "Statistics only, no AI · what mattered", "The readings that mattered most", null, $"<p class=\"empty\">{Escaped(Core.Paper.OldResults.ByHandOr("No fit over the 2 weeks after holds its trees yet."))}</p>");
        }

        var most = fit.Shares.Max(one => one.Share);
        var bars = new StringBuilder("<div class=\"imp\">");

        foreach (var (reading, share) in fit.Shares)
        {
            bars.Append(CultureInfo.InvariantCulture, $"<div data-reading=\"{Escaped(reading)}\"><span>{Escaped(ReadingWords(reading))}</span><i style=\"width:{(most > 0 ? share / most * 100 : 0).ToString("0.#", CultureInfo.InvariantCulture)}%\"></i><b>{Figures.Share(share)}</b></div>");
        }

        bars.Append("</div><p class=\"pp-note\">The share of the model's decisions each reading carried. It says which readings help, not which way: the grid below shows the way.</p>");

        return Card(
            "partner-shares",
            "Statistics only, no AI · what mattered",
            "The readings that mattered most",
            string.Create(CultureInfo.InvariantCulture, $"How much each reading helped it tell the stocks that rose over the next 2 weeks from those that did not, the top {fit.Shares.Count} by their share of its trees' decisions."),
            bars.ToString());
    }

    public static readonly string[] FifthWords = ["Lowest fifth", "2nd", "3rd", "4th", "Highest fifth"];

    // A cell's shade: red where its mean fell and green where it rose, the deeper of each for a mean over half the grid's
    // largest move either way; none where it holds none.
    public static int Shade(double? mean, double largest) =>
        mean is not { } value || largest <= 0 ? 3
        : value < 0 ? (-value > largest / 2 ? 1 : 2)
        : value > 0 ? (value > largest / 2 ? 5 : 4)
        : 3;

    // Each grid the partner wrote as 5 by 5 fifths, the pair chosen drawn and a choice over the rest.
    static string GridCard(PartnerFitView? fit, UniverseChoice chosen, int pair)
    {
        if (fit is null || fit.Grids.Count == 0)
        {
            return Card("partner-grid", "Statistics only, no AI · the best combination", "The best combination", null, $"<p class=\"empty\">{Escaped(Core.Paper.OldResults.ByHandOr("No grid over the 2 weeks after is stored yet."))}</p>");
        }

        var at = Math.Clamp(pair, 1, fit.Grids.Count);
        var grid = fit.Grids[at - 1];
        var largest = grid.Cells.Select(cell => cell.Mean).OfType<double>().Select(Math.Abs).DefaultIfEmpty(0).Max();
        var body = new StringBuilder($"<div class=\"grid5\" data-grid=\"{Escaped(grid.First)}|{Escaped(grid.Second)}\"><span></span>");

        foreach (var words in FifthWords)
        {
            body.Append(CultureInfo.InvariantCulture, $"<span class=\"gh\">{words}</span>");
        }

        for (var down = 1; down <= Partner.Parts; down++)
        {
            body.Append(CultureInfo.InvariantCulture, $"<span class=\"rh\">{FifthWords[down - 1]}</span>");

            for (var across = 1; across <= Partner.Parts; across++)
            {
                var cell = grid.Cells.FirstOrDefault(one => one.Down == down && one.Across == across);
                var mean = cell?.Mean;

                body.Append(CultureInfo.InvariantCulture, $"<span class=\"c s{Shade(mean, largest)}\" data-down=\"{down}\" data-across=\"{across}\" data-cases=\"{cell?.Cases ?? 0}\">{(mean is { } made ? SignedShare(made) : "none")}<small>{Whole(cell?.Cases ?? 0)} {(cell?.Cases == 1 ? "case" : "cases")}</small></span>");
            }
        }

        body.Append("</div>");
        body.Append(CultureInfo.InvariantCulture, $"<p class=\"pp-note\">Across: {Escaped(Uncapitalised(ReadingWords(grid.Second)))}. Down: {Escaped(Uncapitalised(ReadingWords(grid.First)))}.</p>");

        if (fit.Grids.Count > 1)
        {
            body.Append("<nav class=\"ap-ver\" aria-label=\"Choose another pair\"><span class=\"pp-note\">Choose another pair:</span>");

            for (var other = 1; other <= fit.Grids.Count; other++)
            {
                var named = fit.Grids[other - 1];

                body.Append(CultureInfo.InvariantCulture, $"<a class=\"ap-ver-b{(other == at ? " on" : string.Empty)}\" data-pair=\"{other}\" href=\"{LearnsHref(chosen, "partner", other)}\"{(other == at ? " aria-current=\"true\"" : string.Empty)}>{Escaped(ReadingWords(named.First))} × {Escaped(Uncapitalised(ReadingWords(named.Second)))}</a>");
            }

            body.Append("</nav>");
        }

        return Card(
            "partner-grid",
            "Statistics only, no AI · the best combination",
            "Two readings together",
            ReadingWords(grid.First) + " against " + Uncapitalised(ReadingWords(grid.Second)) + ". Each cell: the average move over the next 2 weeks of every stock-day in it, 2005 to 2018, with how many there were. Greener did better.",
            body.ToString());
    }

    // A rule's findings in words: each reading the partner ranked with its rank, and each grid it reads both readings of, each
    // reading by its name alone, since what each is and what its rank means are said once above the rules.
    // see: Each reading the picker's rules read is explained once above them, and each rule keeps its own readings and ranks
    public static string FindingsWords(string? findings)
    {
        if (findings is null)
        {
            return "Written before the rules recorded which of the statistics' findings they read.";
        }

        var parts = Findings(findings).Select(one => one[0] switch
        {
            PickerRules.RankedFinding => string.Create(CultureInfo.InvariantCulture, $"{Uncapitalised(ReadingNames.Of(one[1]))}, ranked {Ordinal(int.Parse(one[2], CultureInfo.InvariantCulture))}"),
            _ => $"the grid of {Uncapitalised(ReadingNames.Of(one[1]))} against {Uncapitalised(ReadingNames.Of(one[2]))}",
        }).ToArray();

        return parts.Length == 0 ? "It reads none of the statistics' findings." : "It reads " + string.Join("; ", parts) + ".";
    }

    static IEnumerable<string[]> Findings(string findings) =>
        findings.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(one => one.Split(':')).Where(one => one.Length == 3 && one[0] is PickerRules.RankedFinding or PickerRules.GridFinding);

    public const string ReadingsOpening = "The readings these rules read. A rank is where the statistics placed the reading among those that mattered most to the move over the next 2 weeks, 1st mattering most; a grid is the statistics' table of two readings together.";

    // Each reading any rule reads, said once with what it is, in the order the rules first name them.
    public static string ReadingsOnce(IEnumerable<string?> findings)
    {
        string[] columns = [.. findings.OfType<string>().SelectMany(Findings).SelectMany(one => one[0] == PickerRules.RankedFinding ? [one[1]] : new[] { one[1], one[2] }).Distinct(StringComparer.Ordinal)];

        return columns.Length == 0
            ? string.Empty
            : string.Create(CultureInfo.InvariantCulture, $"<div class=\"pr-readings\" data-readings=\"{columns.Length}\"><p class=\"lm-p\">{Escaped(ReadingsOpening)}</p><ul>{string.Concat(columns.Select(column => $"<li data-reading=\"{Escaped(column)}\">{Escaped(ReadingWords(column))}</li>"))}</ul></div>");
    }

    static string Ordinal(int rank) => rank switch
    {
        1 => "1st",
        2 => "2nd",
        3 => "3rd",
        _ => rank.ToString(CultureInfo.InvariantCulture) + "th",
    };

    // Each of the picker's own rules on the index, newest first, with the partner findings it read and its test.
    static string RulesCard(PickerLearnsView view, UniverseChoice chosen)
    {
        if (view.Rules.Count == 0)
        {
            return Card(
                "picker-rules",
                "What the picker took from it",
                "Its own rules built on what the statistics found",
                (Core.Paper.OldResults.Now is null ? "Filled once the picker writes its first rules. " : string.Empty) + "Each rule names the findings it used and how code's test on 2005 to 2018 went.",
                $"<p class=\"empty\" data-rules=\"none\">{Escaped(Core.Paper.OldResults.OnSundayOr($"No rule of its own yet on the {chosen.Name}."))}</p>");
        }

        var body = new StringBuilder(ReadingsOnce(view.Rules.Select(rule => rule.Findings)));

        body.Append("<ol class=\"picker-rules\">");

        foreach (var rule in view.Rules)
        {
            var test = rule.Outcome == "tested"
                ? rule.EarlyPicks is { } picks
                    ? string.Create(CultureInfo.InvariantCulture, $"Its test on 2005 to 2018: {Whole(picks)} picks, {(rule.EarlyEdge is { } edge ? EquityBrief.Core.SignedFigure.Loss(edge, EquityBrief.Core.SignedFigure.Cents) : "no edge read")} per $1 risked against the index's fund. From 2019: {Escaped(rule.Verdict is { } said ? PickerRules.Told(said) : "not yet told")}.")
                    : "Its test on 2005 to 2018 is waiting."
                : $"Not tested: {Escaped(rule.Why ?? rule.Outcome)}.";

            var timing = IsMarketTiming(rule.Line) ? $"<p class=\"pr-timing\" data-market-timing>{Escaped(MarketTiming)}</p>" : string.Empty;

            body.Append(CultureInfo.InvariantCulture, $"<li data-outcome=\"{Escaped(rule.Outcome)}\"><p class=\"pr-words\">{Escaped(IdeaWords.Plain(rule.Words))}</p>{timing}<p class=\"pr-found\">{Escaped(FindingsWords(rule.Findings))}</p><p class=\"pr-test\">{test}</p></li>");
        }

        body.Append("</ol>");

        return Card("picker-rules", "What the picker took from it", "Its own rules built on what the statistics found", "Each rule names the findings it used and how code's test on 2005 to 2018 went.", body.ToString());
    }
}
