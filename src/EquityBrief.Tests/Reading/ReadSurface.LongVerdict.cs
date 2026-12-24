using System.Net;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// 23.7's scorecard part: a rule's verdict over the long history from its family's first test year, the years its setting
// never saw apart from those it was chosen on with each side's mean edge after costs, the rules summed across the three
// over the same history, a rule the long walk does not reach saying why, and a rule no long test has read saying so.
// see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
public partial class ReadSurface
{
    internal static string[] LongVerdictRows => [CheckReach.Key("15.21 Paper trading", "An account's verdict over the long history")];

    [Fact]
    public void TheScorecardDrawsTheRuleOverTheLongHistoryWithTheYearsItsSettingNeverSawApart()
    {
        // The pullback from 2008: 400 trades over 2008 to 2018 making $40 more than the index's other stocks with $1 risked on each,
        // $0.100 each, and 150 from 2019 making $15 less, $0.100 each.
        var own = new PaperLongVerdict("pullback", "live", false, 0.0123, 9, 18, 550, null, 2008, 400, 40.0, 150, -15.0, false);
        var pooled = new LoopPooledRow("loop-pooled-long-1", "2026-11", "pullback", PooledJudge.Own, ["GSPC", "MID"], ["a", "b"], "risks", 900, 60, 0.2, false, true, 18, 10, 1.5, true, false, null, null);
        var drawn = WebUtility.HtmlDecode(MarkRenderer.LongPart(own, pooled));

        Assert.Contains($"<h4>{MarkRenderer.LongHeading}</h4>", drawn, StringComparison.Ordinal);
        Assert.Contains("data-long=\"did not pass\"", drawn, StringComparison.Ordinal);
        Assert.Contains($"did not pass</span> from 2008: {ChanceMark.Draw(0.0123, LoopGate.Bar)} better in 9 of 18 years, 550 trades.", drawn, StringComparison.Ordinal);
        Assert.Contains("about 1 in 81, needs about 1 in 240</span>", drawn, StringComparison.Ordinal);
        Assert.Contains("<p data-long-years=\"never seen\">The years its setting never saw, 2008 to 2018: 400 trades, each making $0.100 more per $1 risked than the index's other stocks bought the same way, after costs.</p>", drawn, StringComparison.Ordinal);
        Assert.Contains("<p data-long-years=\"chosen on\">The years it was chosen on, 2019 on: 150 trades, each making $0.100 less per $1 risked than the index's other stocks bought the same way, after costs.</p>", drawn, StringComparison.Ordinal);
        Assert.Contains($"<p data-long-pooled=\"did not pass\">{MarkRenderer.PooledHeading}:", drawn, StringComparison.Ordinal);

        var why = WebUtility.HtmlDecode(MarkRenderer.LongPart(own with { Why = "read on the standing years alone, the long history's walk not reaching it: its book" }, null));

        Assert.Contains("data-long=\"not walked\"", why, StringComparison.Ordinal);
        Assert.Contains("<p class=\"degraded\" data-long-line=\"why\">Read on the standing years alone, the long history's walk not reaching it: its book.</p>", why, StringComparison.Ordinal);
        Assert.DoesNotContain("data-long-years", why, StringComparison.Ordinal);

        Assert.Contains("No monthly run has tested this rule over the long history yet.", MarkRenderer.LongPart(null, null), StringComparison.Ordinal);
    }

    // How much more or less a rule made a trade or a month over the long history than the stocks it is compared with, in the unit
    // its years' bars are drawn in: a swing rule's per $1 risked with its dollar sign, and a book's, whose stored years are shares
    // of the buy, in points of it. Worked by hand: 24 months totalling 0.192 of the buy are 0.008 each, 0.80 points, and 95
    // totalling -0.475 are -0.005 each, 0.50 less.
    [Fact]
    public void ARulesMeanOverTheLongHistoryIsInTheUnitItsYearsAreDrawnIn()
    {
        static string Drawn(string family, int unseen, double unseenTotal, int chosen, double chosenTotal, bool book) =>
            WebUtility.HtmlDecode(MarkRenderer.LongRecord(new PaperLongVerdict(family, "live", false, 0.4, 5, 10, unseen + chosen, null, 2017, unseen, unseenTotal, chosen, chosenTotal, book), null));

        var swing = Drawn("pullback", 400, 40, 150, -15, false);

        Assert.Contains("From 2017 to 2018, years its settings were not chosen on: 400 trades, each making $0.100 more per $1 risked than the index's other stocks bought the same way, after costs.</p>", swing, StringComparison.Ordinal);
        Assert.Contains("From 2019 on: 150 trades, each making $0.100 less per $1 risked than the index's other stocks bought the same way, after costs. Its settings were chosen", swing, StringComparison.Ordinal);

        var book = Drawn("improving", 24, 0.192, 95, -0.475, true);

        Assert.Contains("From 2017 to 2018, years its settings were not chosen on: 24 months, each making 0.80 points more than the index's stocks over the same days, after costs.</p>", book, StringComparison.Ordinal);
        Assert.Contains("From 2019 on: 95 months, each making 0.50 points less than the index's stocks over the same days, after costs. Its settings were chosen", book, StringComparison.Ordinal);

        // The sector heavyweights are compared with their own sector's largest stocks, and a rule of one month is said as one.
        Assert.Contains("1 month, making 0.80 points more than its own sector's largest stocks over the same days, after costs.</p>", Drawn("heavyweight", 1, 0.008, 0, 0, true), StringComparison.Ordinal);

        // A mean that rounds to nought is neither more nor less, and none is drawn over no month.
        Assert.Contains("24 months, each making no more and no less than the index's stocks over the same days, after costs.</p>", Drawn("quality", 24, -0.0009, 0, 0, true), StringComparison.Ordinal);
        Assert.Contains("From 2019 on: 0 months. Its settings", Drawn("quality", 24, -0.0009, 0, 0, true), StringComparison.Ordinal);

        // The scorecard draws the same means in the same units.
        Assert.Contains("2017 to 2018: 24 months, each making 0.80 points more than the index's stocks over the same days, after costs.</p>", WebUtility.HtmlDecode(MarkRenderer.LongPart(new PaperLongVerdict("improving", "live", false, 0.4, 5, 10, 119, null, 2017, 24, 0.192, 95, -0.475, true), null)), StringComparison.Ordinal);
    }

    [Fact]
    public void ARuleThatFailedTheLongHistoryNamesTheChecksItsStoredRowMissedAndOneThatPassedNamesNone()
    {
        static string Drawn(bool passed, bool? gate, bool? stable, double? trimmed, bool? counts) =>
            WebUtility.HtmlDecode(MarkRenderer.LongPart(
                new PaperLongVerdict("pullback", "live", passed, 0.0123, 9, 18, 550, null, 2008, 400, 40.0, 150, -15.0, false) { Missed = RuleVerdict.Missed(gate, stable, trimmed, counts) },
                null));

        // Luck alone missed, then each of the others beside it: ahead by nothing once its best trades are left out is missed, and a
        // check the row never read is one the rule did not meet.
        Assert.Contains("<p data-long-missed=\"1\">The check it failed: Unlikely to be luck.</p>", Drawn(false, false, true, 2.5, true), StringComparison.Ordinal);
        Assert.Contains("<p data-long-missed=\"2\">The checks it failed: Unlikely to be luck, better in most years.</p>", Drawn(false, false, false, 2.5, true), StringComparison.Ordinal);
        Assert.Contains("<p data-long-missed=\"2\">The checks it failed: Not down to a few lucky trades, enough history.</p>", Drawn(false, true, true, 0, false), StringComparison.Ordinal);
        Assert.Contains("<p data-long-missed=\"4\">The checks it failed: Unlikely to be luck, better in most years, not down to a few lucky trades, enough history.</p>", Drawn(false, null, null, null, null), StringComparison.Ordinal);
        Assert.DoesNotContain("data-long-missed", Drawn(true, true, true, 2.5, true), StringComparison.Ordinal);

        // Better in 11 of 17 years, three in five, and short of that check all the same, by its latest full year; 10 of 17 is too few years itself.
        static string Better(int better, int counted) =>
            WebUtility.HtmlDecode(MarkRenderer.LongRecord(
                new PaperLongVerdict("pullback", "live", false, 0.0123, better, counted, 550, null, 2008, 400, 40.0, 150, -15.0, false) { Missed = RuleVerdict.Missed(true, false, 2.5, true) },
                null));

        Assert.Contains("<p data-long-missed=\"1\">The check it failed: Better in most years (its latest full year has to be better too).</p>", Better(11, 17), StringComparison.Ordinal);
        Assert.Contains("<p data-long-missed=\"1\">The check it failed: Better in most years.</p>", Better(10, 17), StringComparison.Ordinal);

        // A rule that passed names no check failed, whatever its stored row holds.
        Assert.DoesNotContain("data-long-missed", Drawn(true, false, true, 2.5, true), StringComparison.Ordinal);
    }
}
