using System.Globalization;
using System.Text;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// A change the monthly run put to the operator, as it has traded on paper beside today's rule: its case over the same nights,
// its account and today's rule's, the index's fund over those days, and the day the rule freeze ends.
public sealed record PaperSince(
    PromotionCaseView Case,
    PaperAccountView Variant,
    PaperAccountView Today,
    IReadOnlyList<(DateOnly Session, decimal Close)> Fund,
    string FundName,
    DateOnly? FrozenUntil);

// "Since it started on paper", under a change's years on the Improvement loop page: the change and today's rule over the same
// nights, the trades each opened and closed, each one's result and its account's return, a small chart of both accounts with
// the index's fund, where the change stands against the count a case needs and the first monthly run that can put it to the
// operator, and links to its trade log and the case for promotion. A change not trading on paper says so.
// see: Each change the monthly run puts to the operator draws what it has done on paper beside today's rule since it started
public sealed partial class SinglePageApp
{
    public const string SinceOnPaperHeading = "Since it started on paper";

    // The key a change's paper view is read under: its setup and its proposal.
    public static string PaperSinceKey(string family, string proposal) => family + "|" + proposal;

    public string SinceOnPaper(MarkRenderer marks, UniverseChoice reading, PaperSince? since)
    {
        if (since is null)
        {
            return $"<div class=\"cu-paper\" data-paper-since=\"none\"><h4>{SinceOnPaperHeading}</h4><p class=\"degraded\">It is not trading on paper: no variant registered from this change runs beside today's rule on the {Escaped(reading.Name)}.</p></div>";
        }

        var one = since.Case;
        var book = one.Book;
        var html = new StringBuilder();
        var from = one.Same.From;

        html.Append(Invariant($"<div class=\"cu-paper\" data-paper-since=\"{Escaped(since.Variant.Key)}\" data-from=\"{from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\"><h4>{SinceOnPaperHeading}</h4>"));
        html.Append(Invariant($"<p class=\"lm-small\">From {Day(from)} the change has traded on paper as a variant of today's rule, never as picks. Both are read over the same {one.Sessions} trading day{(one.Sessions == 1 ? string.Empty : "s")}.</p>"));
        html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table lm-narrow\" data-paper-since-table><thead><tr><th></th><th class=\"r\">The change</th><th class=\"r\">Today's rule</th></tr></thead><tbody>");
        html.Append(Invariant($"<tr data-row=\"opened\"><td>{(book ? "Holdings bought" : "Trades opened")}</td><td class=\"r num\" data-h=\"The change\">{one.Same.Listed}</td><td class=\"r num\" data-h=\"Today's rule\">{one.RunningSame.Listed}</td></tr>"));
        html.Append(Invariant($"<tr data-row=\"closed\"><td>{(book ? "Holdings sold" : "Trades closed")}</td><td class=\"r num\" data-h=\"The change\">{one.Same.Closed}</td><td class=\"r num\" data-h=\"Today's rule\">{one.RunningSame.Closed}</td></tr>"));
        html.Append(Invariant($"<tr data-row=\"result\"><td>Result, {(book ? "points a month" : "per $1 risked")}</td><td class=\"r num\" data-h=\"The change\">{Escaped(Record(book, one.Same))}</td><td class=\"r num\" data-h=\"Today's rule\">{Escaped(Record(book, one.RunningSame))}</td></tr>"));
        html.Append(Invariant($"<tr data-row=\"return\"><td>The account's return so far</td><td class=\"r num\" data-h=\"The change\">{Escaped(Percent(since.Variant.Walk?.Return))}</td><td class=\"r num\" data-h=\"Today's rule\">{Escaped(Percent(since.Today.Walk?.Return))}</td></tr>"));
        html.Append("</tbody></table></div>");
        html.Append(marks.PaperChart([since.Today, since.Variant], one.Family, fund: since.Fund, fundName: since.FundName));
        html.Append(Invariant($"<p class=\"lm-p\" data-paper-stands>{Escaped(Stands(since))}</p>"));
        html.Append(Invariant($"<p class=\"lm-small\"><a class=\"paper-log\" href=\"#/picks?universe={reading.Word}&amp;account={Uri.EscapeDataString(since.Variant.Key)}\">Its trade log</a> · <a href=\"{CaseRoute}\">The case for promotion</a></p></div>"));

        return html.ToString();
    }

    // Where the change stands in one sentence: ahead of today's rule or not so far, its count against the count a case needs,
    // and the first monthly run that can put it to the operator, none before the rule freeze ends.
    public static string Stands(PaperSince since)
    {
        var one = since.Case;
        var against = one.Same.Figure is { } own && one.RunningSame.Figure is { } ran
            ? own > ran ? "So far it is ahead of today's rule over the same nights. " : own < ran ? "So far it is behind today's rule over the same nights. " : "So far it is level with today's rule over the same nights. "
            : "Neither has a result to compare yet. ";
        var freeze = since.FrozenUntil is { } until ? Invariant($", and none before the rule freeze ends on {Day(until)}") : string.Empty;

        if (one.Book)
        {
            // The monthly run is the first Saturday of a month: the first on or after the day its months are complete, and on
            // or after the day the freeze ends.
            var ready = one.Same.From.AddMonths(PromotionRule.Months);

            if (since.FrozenUntil is { } frozen && frozen > ready)
            {
                ready = frozen;
            }

            var first = FirstSaturday(ready.Year, ready.Month) >= ready ? ready : ready.AddMonths(1);

            return against + Invariant($"It has {one.Same.Months} of the {PromotionRule.Months} months a book needs before it can be put to you, so the first monthly run that can put it to you is the one in {first.ToString("MMMM yyyy", CultureInfo.InvariantCulture)}{freeze}, and only if it is then ahead over the same nights and over the long history.");
        }

        return against + Invariant($"It has {one.Same.Closed} of the {PromotionRule.Trades} closed trades a case needs, so it can be put to you at the first monthly run after its {PromotionRule.Trades}th trade closes{freeze}, and only if it is then ahead over the same nights and over the long history.");
    }

    static DateOnly FirstSaturday(int year, int month)
    {
        var day = new DateOnly(year, month, 1);

        return day.AddDays(((int)DayOfWeek.Saturday - (int)day.DayOfWeek + 7) % 7);
    }

    static string Percent(double? fraction) =>
        fraction is { } made ? (made >= 0 ? "+" : "-") + Math.Abs(made * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%" : "none yet";
}
