using System.Globalization;
using System.Text;
using EquityBrief.Core.Judge;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// The AI judge's review, under the Improvement loop: for the index the bar's menu reads, each week's review newest first, the
// newest open and the earlier ones folded. Each leads with a version failing live and its replacement asked, then its three
// parts: where the picker loses, whether its stated reasons held and how its own rules do live against what 2005 to 2018
// promised, then what the judge asks the picker for and whether a Sunday run has answered it. Code wrote every figure; the
// judge's sentence holds none.
// see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
public sealed partial class SinglePageApp
{
    public const string ReviewRoute = "#/loop/review";

    public const string ReviewName = "The AI judge's review";

    public const string ReviewLede = "After each Sunday run the AI judge, the monitor alone, reads the picker's closed picks in this index. Code works out every figure below; the judge writes the sentence, and it holds no number. What it asks for goes into next Sunday's ideas with \"The AI judge's review\" as its reason, and a version failing live is asked to be replaced with \"failing live\" as its reason.";

    public string ReviewRegion(IReadOnlyList<ReviewStored> reviews, UniverseChoice reading, string selector, LoopFrame? frame = null)
    {
        var those = reviews.Where(review => review.Index == reading.Code).OrderByDescending(review => review.Week).ToArray();
        var region = new StringBuilder($"<section class=\"review-page\" data-universe=\"{reading.Word}\" data-reviews=\"{those.Length.ToString(CultureInfo.InvariantCulture)}\">");

        region.Append(Cards.Masthead(
            ReviewName,
            $"<span class=\"m-screen\">{ReviewName}</span>",
            those.Length == 0 ? "No review written yet" : $"The week of Sunday {Day(those[0].Week)}, newest first"));
        region.Append(selector);
        region.Append(LoopTop(reading, LoopReviewTab, frame ?? new LoopFrame([], [])));

        if (those.Length == 0)
        {
            region.Append(Cards.Computed(
                "Improvement loop · " + ReviewName,
                $"<p class=\"lm-p\">No review of the {Escaped(reading.Name)} is written yet. The first is written after the first Sunday run that reads the picker's picks on this index.</p>",
                title: "No review yet",
                lede: Escaped(ReviewLede),
                region: "review-none"));
        }
        else
        {
            region.Append(Cards.Computed(
                "Improvement loop · " + ReviewName,
                ReviewBody(those[0], reading),
                title: $"The week of Sunday {Day(those[0].Week)}: where the picker loses, and what the judge asks of it",
                lede: Escaped(ReviewLede),
                region: "review",
                id: "review-" + reading.Code + "-" + Cards.Day(those[0].Week)));
        }

        if (those.Length > 1)
        {
            region.Append(Cards.Computed(
                "Improvement loop · " + ReviewName,
                string.Concat(those.Skip(1).Select(review =>
                    $"<details class=\"pm-sum\" data-week=\"{Cards.Day(review.Week)}\"><summary>The week of Sunday {Day(review.Week)}</summary>{ReviewBody(review, reading)}</details>")),
                title: $"Earlier reviews ({(those.Length - 1).ToString(CultureInfo.InvariantCulture)})",
                region: "review-earlier"));
        }

        region.Append("</section>");

        return region.ToString();
    }

    // One week's review: its tiles, a version failing live first, its three parts and its asks.
    static string ReviewBody(ReviewStored review, UniverseChoice reading)
    {
        var figures = review.Figures;
        var html = new StringBuilder($"<div class=\"review-week\" data-week=\"{Cards.Day(review.Week)}\" data-outcome=\"{Escaped(review.Outcome)}\"{StoredFigures.Mark(StoredFigures.Row(StoredFigures.Review, reading.Code, Cards.Day(review.Week)), ("closed", figures.Closed))}>");

        html.Append("<div class=\"cu-tiles\">");
        html.Append(ReviewTile(figures.Closed.ToString("N0", CultureInfo.InvariantCulture), figures.Closed == 1 ? "pick closed to date" : "picks closed to date"));
        html.Append(ReviewTile(figures.Won.ToString("N0", CultureInfo.InvariantCulture), "made money"));
        html.Append(ReviewTile(figures.Mean is { } mean ? SignedDollars(mean) : "none yet", "per $1 risked, before trading costs"));
        html.Append(ReviewTile(figures.Closed < JudgeReview.ClosedPicks ? string.Create(CultureInfo.InvariantCulture, $"{figures.Closed} of {JudgeReview.ClosedPicks}") : "Reached", $"closed picks before a pattern can count{(figures.Closed < JudgeReview.ClosedPicks ? string.Empty : ": " + JudgeReview.ClosedPicks.ToString(CultureInfo.InvariantCulture))}"));
        html.Append(ReviewTile(review.Asks.Count.ToString(CultureInfo.InvariantCulture), review.Asks.Count == 1 ? "ask for next Sunday" : "asks for next Sunday"));
        html.Append("</div>");

        if (figures.Failing is { } failing)
        {
            html.Append($"<p class=\"judge-since\" data-failing=\"{(figures.FailingMade ?? 0).ToString(CultureInfo.InvariantCulture)}\"><b>Version {(figures.FailingMade ?? 0).ToString(CultureInfo.InvariantCulture)} is failing live on the {Escaped(reading.Name)}.</b> {Escaped(failing)} The judge asks the picker to replace it, with \"failing live\" as the reason.</p>");
        }

        html.Append("<h3 class=\"lm-h\">1. Where it loses</h3>");
        html.Append(review switch
        {
            { Outcome: JudgeReview.Written, Sentence: { } sentence } => $"<p class=\"ai-quote\" data-sentence>\"{ReaderText.AsWritten(Escaped(sentence))}\"<small>The judge's sentence, as the local model wrote it.</small></p>",
            { Outcome: JudgeReview.Refused } => $"<p class=\"lm-p\" data-refused=\"{Escaped(review.Cause ?? string.Empty)}\">The judge's answer was refused on its last try ({Escaped(review.Cause ?? "no cause stored")}), so no sentence stands this week; the figures and code's asks below stand.</p>",
            _ => $"<p class=\"lm-p\" data-not-asked>{Escaped(JudgeReview.ShortWords(reading.Name, figures.Closed, review.Counted.Count == 0 ? 0 : review.Counted.Max(one => one.Weeks)))} So the judge was not asked this week.</p>",
        });

        if (figures.Loses.Count == 0)
        {
            html.Append("<p class=\"lm-p\">No reading's middle tenth among its losers sits two tenths or more from its middle among its winners.</p>");
        }
        else
        {
            var counted = review.Counted.ToDictionary(one => one.Field, StringComparer.Ordinal);

            html.Append("<p class=\"lm-p\">Each reading is placed in tenths among the index's stocks that night, the first tenth the lowest. A reading counts as a failure pattern only where it has leaned the same way 4 weekly reviews in a row over at least 30 closed picks.</p>");
            html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table\" data-part=\"loses\"><thead><tr><th>Reading</th><th class=\"r\">Its losers, typically</th><th class=\"r\">Its winners, typically</th><th class=\"r\">Picks</th><th>Counts?</th></tr></thead><tbody>");

            foreach (var lean in figures.Loses)
            {
                var held = counted.GetValueOrDefault(lean.Field);
                var counts = held is { Counts: true }
                    ? "Yes, a failure pattern"
                    : $"Not yet: held {(held?.Weeks ?? 1).ToString(CultureInfo.InvariantCulture)} of {JudgeReview.Weeks.ToString(CultureInfo.InvariantCulture)} weeks";

                html.Append($"<tr data-reading=\"{Escaped(lean.Field)}\" data-counts=\"{(held is { Counts: true } ? "true" : "false")}\"><td data-h=\"Reading\">{Escaped(lean.Label)}</td><td data-h=\"Its losers, typically\" class=\"r\">tenth {lean.Losers.ToString(CultureInfo.InvariantCulture)} of 10</td><td data-h=\"Its winners, typically\" class=\"r\">tenth {lean.Winners.ToString(CultureInfo.InvariantCulture)} of 10</td><td data-h=\"Picks\" class=\"r\">{lean.Picks.ToString("N0", CultureInfo.InvariantCulture)}</td><td data-h=\"Counts?\">{WeeksHeld(held?.Weeks ?? 1)} {counts}</td></tr>");
            }

            html.Append("</tbody></table></div>");
        }

        html.Append("<h3 class=\"lm-h\">2. Whether its reasons held</h3>");

        if (figures.Reasons.Count == 0)
        {
            html.Append("<p class=\"lm-p\">None of its picks named a fact yet.</p>");
        }
        else
        {
            html.Append("<p class=\"lm-p\">Each fact the picker named as deciding a pick, and how the picks that named it turned out.</p>");
            html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table\" data-part=\"reasons\"><thead><tr><th>Fact it named</th><th class=\"r\">Picks naming it</th><th class=\"r\">Closed</th><th class=\"r\">Per $1 risked</th></tr></thead><tbody>");

            var widest = figures.Reasons.Max(one => Math.Abs(one.Mean ?? 0));

            foreach (var reason in figures.Reasons.OrderBy(one => one.Closed == 0))
            {
                html.Append($"<tr data-fact=\"{Escaped(reason.Field)}\"><td data-h=\"Fact it named\">{Escaped(reason.Label)}</td><td data-h=\"Picks naming it\" class=\"r\">{reason.Naming.ToString("N0", CultureInfo.InvariantCulture)}</td><td data-h=\"Closed\" class=\"r\">{reason.Closed.ToString("N0", CultureInfo.InvariantCulture)}</td><td data-h=\"Per $1 risked\" class=\"r\">{(reason.Mean is { } held ? MeanBar(held, widest) + SignedDollars(held) : "none closed")}</td></tr>");
            }

            html.Append("</tbody></table></div>");
            html.Append(CultureInfo.InvariantCulture, $"<p class=\"lm-small\" data-facts=\"{figures.Reasons.Count}\">All {figures.Reasons.Count} facts are listed, those with closed picks first.</p>");
        }

        html.Append("<h3 class=\"lm-h\">3. Its own rules live, against what 2005 to 2018 promised</h3>");

        if (figures.Rules.Count == 0)
        {
            html.Append("<p class=\"lm-p\">The picker has no version running on a rule of its own on this index yet.</p>");
        }
        else
        {
            html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table\" data-part=\"rules\"><thead><tr><th>Its rule</th><th class=\"r\">2005 to 2018</th><th class=\"r\">Live so far</th><th class=\"r\">Closed</th></tr></thead><tbody>");

            foreach (var rule in figures.Rules)
            {
                html.Append($"<tr data-made=\"{rule.Made.ToString(CultureInfo.InvariantCulture)}\"><td data-h=\"Its rule\">Version {rule.Made.ToString(CultureInfo.InvariantCulture)}: {Escaped(rule.Words)}</td><td data-h=\"2005 to 2018\" class=\"r\">{(rule.Promised is { } promised ? SignedDollars(promised) + " per $1 risked over " + rule.PromisedTrades.ToString("N0", CultureInfo.InvariantCulture) + " trades" : OldResults.Now is null ? "not tested" : OldResults.NoneYet)}</td><td data-h=\"Live so far\" class=\"r\">{(rule.Live is { } live ? SignedDollars(live) + " per $1 risked" : "none closed")}</td><td data-h=\"Closed\" class=\"r\">{rule.Closed.ToString("N0", CultureInfo.InvariantCulture)}</td></tr>");
            }

            html.Append("</tbody></table></div>");
        }

        html.Append("<h3 class=\"lm-h\">What the judge asks the picker for</h3>");

        if (review.Asks.Count == 0)
        {
            html.Append("<p class=\"lm-p\">Nothing this week: it asks only on a reading that counts as a failure pattern, or for a version failing live.</p>");
        }
        else
        {
            var next = review.Week.AddDays(7);

            html.Append("<ol class=\"pm-asks\">");

            foreach (var ask in review.Asks.OrderBy(one => one.Place))
            {
                var state = ask.AnsweredBy is { } answer
                    ? $"Answered on Sunday {Day(ask.AnsweredOn ?? next)}: \"{Escaped(answer)}\", {Escaped(ask.AnsweredOutcome ?? "written")}."
                    : $"Enters Sunday {Day(next)}'s ideas.";

                html.Append($"<li data-kind=\"{Escaped(ask.Kind)}\" data-reason=\"{Escaped(ask.Reason)}\"><b>{Escaped(char.ToUpperInvariant(ask.Kind[0]) + ask.Kind[1..])}:</b> {Escaped(ask.Words)} <span class=\"on\">Its reason: {Escaped(ask.Reason)}. {state}</span></li>");
            }

            html.Append("</ol>");
        }

        html.Append("</div>");

        return html.ToString();

        static string ReviewTile(string figure, string label) =>
            $"<div class=\"cu-tile\"><b class=\"cu-figure\">{Escaped(figure)}</b><span class=\"cu-label\">{Escaped(label)}</span></div>";
    }

    // The weeks a reading has leaned the same way, as marks against the weeks it must hold.
    static string WeeksHeld(int weeks) =>
        "<span class=\"lp-weeks\" aria-hidden=\"true\">" + string.Concat(Enumerable.Range(1, JudgeReview.Weeks).Select(week => week <= weeks ? "<i data-held></i>" : "<i></i>")) + "</span>";

    // A fact's stored figure as a bar against the widest on its list.
    static string MeanBar(double mean, double widest) =>
        $"<span class=\"lp-hbar\"{(mean < 0 ? " data-loss" : string.Empty)} style=\"width:{(widest == 0 ? 0 : Math.Abs(mean) / widest * 100).ToString("0.#", CultureInfo.InvariantCulture)}%\"></span>";

    static string SignedDollars(double mean) => EquityBrief.Core.SignedFigure.Of(mean, EquityBrief.Core.SignedFigure.Cents);
}
