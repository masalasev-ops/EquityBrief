using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Analysts;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.EntryCheck;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.History;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Report;
using EquityBrief.Core.Shortlist;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, sentences that set two figures side by side or say a figure once: no line says a figure rose from itself, lies between
// itself and itself or is nothing where it is small, and what one job, one night or one account did is never told of another.
public partial class ReadSurface
{
    // Worked by hand: a share beside a year ago's takes as many more places as the two need to read apart, three more at most, and two
    // that are the same read alike.
    [Fact]
    public void TwoFiguresSetSideBySideAreDrawnToThePlacesThatTellThemApart()
    {
        Assert.Equal(("59.4%", "59.1%"), Figures.SharesApart(0.5941, 0.5909));
        Assert.Equal(("59.42%", "59.39%"), Figures.SharesApart(0.5942, 0.5939));
        Assert.Equal(("50.0%", "50.0%"), Figures.SharesApart(0.5, 0.5));
        Assert.Equal(("0.67", "0.60"), Figures.RatiosApart(0.67, 0.6));
        Assert.Equal(("0.594", "0.591"), Figures.RatiosApart(0.5943, 0.5909));
    }

    // A return on assets of 59.42% after 59.39%, and sales 0.594 times assets after 0.591, on the scorecard's card and in Home's
    // sentence of what a new filing changed.
    [Fact]
    public void ACheckOfTheScorecardNeverSaysAFigureRoseFromItself()
    {
        ScorecardCheck[] now = [new(3, CheckAnswer.Passed, Now: 0.5942, YearBefore: 0.5939), new(9, CheckAnswer.Passed, Now: 0.5943, YearBefore: 0.5909)];
        ScorecardCheck[] before = [new(3, CheckAnswer.Failed, Now: 0.5939, YearBefore: 0.6), new(9, CheckAnswer.Failed, Now: 0.5909, YearBefore: 0.6)];

        Assert.Equal(
            ["Return on assets was 59.42%, up from a year ago's 59.39%.", "Sales were 0.594 times assets, up from a year ago's 0.591 times."],
            FundamentalsScreen.Of(ScoreRowOf(now), null, null, null, null).Checks.Select(check => check.Words));

        var row = new ImprovingResultRow("M1", 9, 9, null, false, 7, 9, ScorecardText.Of(before), null, null, null, null, false, ImprovingRule.Bought, null, 0);

        Assert.Equal("Return on assets rose from 59.39% to 59.42%. Sales rose to 0.594 times its assets, up from 0.591.", TonightScreen.ImprovingChanged(row, ScorecardText.Of(now)));
    }

    // A zone and a band whose two ends are one price are said at it, and two that differ between them.
    [Fact]
    public void APlaceOfOnePriceIsSaidAsOne()
    {
        var reading = new EntryReading("XYZ", new DateOnly(2026, 12, 1), 360m, null, null, null, null, null, null, null, null, null, null, null, null, 400m, 400.004m, new DateOnly(2007, 5, 1), null)
        {
            WaitLow = 345.43m,
            WaitHigh = 345.43m,
        };

        Assert.Contains("Wait to buy at $345.43.", EntryWords.Wait(reading), StringComparison.Ordinal);
        Assert.Contains("Wait to buy between $345.43 and $346.00.", EntryWords.Wait(reading with { WaitHigh = 346m }), StringComparison.Ordinal);
        Assert.Contains("from the pulled history is at $400.00, from 2007", EntryWords.Older(reading), StringComparison.Ordinal);
        Assert.Contains("from the pulled history is $400.00 to $401.00, from 2007", EntryWords.Older(reading with { OlderHigh = 401m }), StringComparison.Ordinal);
    }

    // A price under a cent keeps the figures it has.
    [Fact]
    public void APriceUnderACentIsNotDrawnAsNothing() =>
        Assert.Equal(("0.0042", "0.01", "0.00", "1,234.50"), (DataCheck.Money(0.0042m), DataCheck.Money(0.01m), DataCheck.Money(0m), DataCheck.Money(1_234.5m)));

    // A finding stored while a price under a cent was written in cents, and while the check spoke of the operator, in today's words; one
    // stored since stands as it is.
    [Theory]
    [InlineData("rose 100.0% in a day, from 0.00 to 0.00, in a thin stretch.", "rose 100.0% in a day, both closes under a cent, in a thin stretch.")]
    [InlineData("rose 900.0% in a day, from $0.00 to $0.04, on a session the operator marked kept.", "rose 900.0% in a day, from under a cent to $0.04, on a day you marked kept.")]
    [InlineData("fell 60.0% in a day, from 10.00 to 4.00, with no stored action and no session the operator marked.", "fell 60.0% in a day, from 10.00 to 4.00, with no stored action and no day you marked.")]
    [InlineData("fell 29.2% in a day, from $0.02 to $0.02, on no more than usual volume.", "fell 29.2% in a day, both closes $0.02 to the nearest cent, on no more than usual volume.")]
    [InlineData("rose 400.0% in a day, from 1.00 to 1.005, on a day you marked kept.", "rose 400.0% in a day, from 1.00 to 1.005, on a day you marked kept.")]
    [InlineData("rose 100.0% in a day, from $0.0001 to $0.0002, on a day you marked kept.", "rose 100.0% in a day, from $0.0001 to $0.0002, on a day you marked kept.")]
    public void AFindingStoredBeforeIsSaidInTodaysWords(string stored, string said) =>
        Assert.Equal(said, DataCheck.Said(stored));

    // A figure that fell to its own opposite moved, and one that fell to itself did not.
    [Theory]
    [InlineData("Sales growth was -6.2%, down from a year ago's 6.2%.", false)]
    [InlineData("Sales growth was 6.2%, up from a year ago's -6.2%.", false)]
    [InlineData("Sales growth was -6.2%, down from a year ago's -6.2%.", true)]
    [InlineData("Sales growth was 6.2%, up from a year ago's 6.2%.", true)]
    public void AFigureSetBesideItsOppositeIsNotSetBesideItself(string words, bool itself) =>
        Assert.Equal(itself, SiteSweep.Leftovers($"<p>{words}</p>").Any(found => found.EndsWith("a figure set beside itself", StringComparison.Ordinal)));

    // The picker picked where a run of its own on that night did: not one of an earlier night, not one replayed over it, not a paper
    // version's, and not one that failed.
    [Fact]
    public void ANightCountsAsPickedOnlyWhereThePickersOwnRunOfThatNightPicked()
    {
        var night = new DateOnly(2026, 12, 1);
        var run = new JudgeRunRow("judge-1", night, "picked", string.Empty, 503, 2, false) { Index = "GSPC" };

        Assert.True(ReadApi.HasPicked(run, night));
        Assert.True(ReadApi.HasPicked(run with { Outcome = "none", Standing = "running" }, night));
        Assert.False(ReadApi.HasPicked(run with { Session = night.AddDays(-1) }, night));
        Assert.False(ReadApi.HasPicked(run with { Replayed = true }, night));
        Assert.False(ReadApi.HasPicked(run with { Standing = "on paper" }, night));
        Assert.False(ReadApi.HasPicked(run with { Outcome = "failed" }, night));
    }

    // Each of the S&P 500's strategies by the check it stored and the filter's own where it stored none; one line for all alone where
    // every answer and every level is one.
    [Fact]
    public void EachStrategysOwnCheckIsReadOnItsOwnAndTheyAreOneOnlyWhereAnswerAndLevelAreAlike()
    {
        var night = new DateOnly(2026, 12, 1);
        var rule = new ListRuleView(ListRules.Filter, true, 0.55, 0.45, []);
        FamilyResultRow Stored(string family, bool passed, double floor) =>
            new(night, "AAA", family, false, 1, null, null, null, null, null, [], FamilyRule.GatesJson([Check(passed, "the breadth", 0.55, floor)]));

        Assert.Null(TonightScreen.LargeChecks(rule, []));
        Assert.Null(TonightScreen.LargeChecks(rule, [Stored(BreakoutRule.Name, true, 0.45), Stored(DriftRule.Name, true, 0.45)]));

        var shut = TonightScreen.LargeChecks(rule, [Stored(BreakoutRule.Name, true, 0.45), Stored(DriftRule.Name, false, 0.6)])!;

        Assert.Equal((false, 0.6), (shut.Single(check => check.Family == DriftRule.Name).Open, shut.Single(check => check.Family == DriftRule.Name).Floor));
        Assert.True(shut.Single(check => check.Family == BreakoutRule.Name).Open);

        // Open alike at two levels is two checks, since the pages say what each needs.
        Assert.Equal(0.5, TonightScreen.LargeChecks(rule, [Stored(BreakoutRule.Name, true, 0.5)])!.Single(check => check.Family == BreakoutRule.Name).Floor);
    }

    // The provider's mean target and Yahoo's of another day are two, the later of them said as the newer; of one day they are said to
    // be neither.
    [Fact]
    public void TwoMeanTargetsSayWhichIsTheNewerAndTwoOfOneDayDoNot()
    {
        AnalystReading Provider(int day) => new(new DateOnly(2026, 12, day), [], [], new Dictionary<string, IReadOnlyList<TrendPoint>>(), [], null, 600m, null);
        var yahoo = new YahooAnalystView(new DateTimeOffset(2026, 12, 10, 17, 0, 0, TimeSpan.Zero), new YahooAnalystAnswer("USD", 500m, 620m, 610m, 700m, 12, null, [], []));

        Assert.Equal(
            "<p class=\"mark-note\" data-newer-target=\"2026-12-10\">Two mean targets stand on this page: $600.00 of 9 Dec 2026, at its top, and $620.00 of 10 Dec 2026, here. This one is the newer.</p>",
            MarkRenderer.NewerTarget(Provider(9), yahoo));
        Assert.Equal(
            "<p class=\"mark-note\" data-newer-target=\"2026-12-11\">Two mean targets stand on this page: $600.00 of 11 Dec 2026, at its top, and $620.00 of 10 Dec 2026, here. The one at its top is the newer.</p>",
            MarkRenderer.NewerTarget(Provider(11), yahoo));
        Assert.Empty(MarkRenderer.NewerTarget(Provider(10), yahoo));
        Assert.Empty(MarkRenderer.NewerTarget(null, yahoo));
    }

    static LoopProposalRow ChangeIn(string unit, double? detectable = 0.1) =>
        new("quality", "the grid", "the change", "today", unit, 400, 19, 0.002, true, true, 4, 3, 1.5, true, detectable, 3, true);

    // On $100,000 risking half of 1% a trade, 2 gained for each $1 risked comes to $1,000, and a monthly strategy's 2 points, each 1% of
    // the account, to $2,000; each is said with what it is counted as.
    [Fact]
    public void AChangesDollarsAreCountedAsItsOwnKindOfStrategyCountsThem()
    {
        var account = new AccountSettings(100_000m, 0.5m, 0.1m);
        LoopTestRow Year(double current, double proposed) => new("quality", "the grid", 2024, true, "the change", 60, 60, current, proposed);

        Assert.Equal((1_000m, 2_000m), (MarkRenderer.YearMoney(ChangeIn("risks"), Year(1, 3), account), MarkRenderer.YearMoney(ChangeIn("points"), Year(0.01, 0.03), account)));

        string Said(LoopProposalRow change, LoopTestRow year) =>
            WebUtility.HtmlDecode(Regex.Replace(new MarkRenderer().CheckUpChangeBlock(new CheckUpChange(change, [year], string.Empty, null, null, true) { Account = account }), "<[^>]+>", " "));

        Assert.Contains("each $1 counted as the $500 one trade puts at risk on your account of $100,000.", Said(ChangeIn("risks"), Year(1, 3)), StringComparison.Ordinal);
        Assert.Contains("each point counted as $1,000, 1% of your account of $100,000.", Said(ChangeIn("points"), Year(0.01, 0.03)), StringComparison.Ordinal);
    }

    // The smallest difference a test can find, in points and for each $1 risked, and one that would round to nothing said as under the
    // smallest figure drawn.
    [Theory]
    [InlineData("points", 0.0042, "a difference of about 0.42 points a month")]
    [InlineData("points", 0.00004, "a difference of under 0.01 points a month")]
    [InlineData("risks", 0.09, "a difference of about 0.09 risks a trade")]
    [InlineData("risks", 0.004, "a difference of under 0.01 risks a trade")]
    public void ADifferenceTooSmallToDrawIsSaidAsUnderTheSmallestDrawn(string unit, double detectable, string said) =>
        Assert.Contains(said, new MarkRenderer().LoopProposal(ChangeIn(unit, detectable), []), StringComparison.Ordinal);

    // A reading whose name is an ordinary word stands for the reading where a count of splits follows it, and for the word elsewhere.
    [Fact]
    public void AReadingCountedByItsSplitsIsNamedPlainly()
    {
        var plain = IdeaWords.Named("strength");

        Assert.NotEqual("strength", plain);
        Assert.Equal($"it split most on {plain} (12) and on its strength of purpose", IdeaWords.Plain("it split most on strength (12) and on its strength of purpose"));
    }

    // One kind of finding in both sweeps drawn on a page: what it means is told beneath the first, and held on the second's heading.
    [Fact]
    public void WhatAKindOfFindingMeansIsToldOnceOnAPageOfTwoSweeps()
    {
        SiteSweepResult Sweep(int day) =>
            new(new DateOnly(2026, 12, day), new DateTimeOffset(2026, 12, day + 1, 5, 0, 0, TimeSpan.Zero), SiteSweepResult.Found, 1_204, 31_877, [new("Plans (#/plans)", "S&P 400", string.Empty, SiteSweepResult.Money, "it draws two sums")]);

        var means = Sweep(4).Grouped().Single().Means;
        var told = new HashSet<string>(StringComparer.Ordinal);
        var (first, second) = (WebUtility.HtmlDecode(MarkRenderer.SweepCard([Sweep(4)], told: told)), WebUtility.HtmlDecode(MarkRenderer.SweepCard([Sweep(3)], told: told)));

        Assert.Contains($"<p>{means}</p>", first, StringComparison.Ordinal);
        Assert.DoesNotContain($"<p>{means}</p>", second, StringComparison.Ordinal);
        Assert.Contains($"<b title=\"{means}\">", second, StringComparison.Ordinal);
    }

    // The share of the time a plan has to be right is a figure of each plan, so its line on every plan's card is no sentence repeated;
    // another sentence said as often is.
    [Fact]
    public void WhatEachPlanNeedsToBeRightIsNoRepeatedSentence()
    {
        string Page(string line) => string.Concat(Enumerable.Range(0, 12).Select(_ => $"<p>{line}</p>"));

        Assert.Empty(RepeatedSentences.Past(Page(PlanWords.WorthTaking + " 4 in 10 of them reach the take-profit, as the past cases did.")));
        Assert.NotEmpty(RepeatedSentences.Past(Page("It is worth nothing to say this on each of the plans drawn on this page.")));
    }
}
