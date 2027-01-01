using EquityBrief.Core.Loop;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Xunit;

namespace EquityBrief.Tests.Checks;

// How a plan tends to end, worked by hand: the random walk's odds, the trades out of 10, how long a move takes and the
// distances a card states.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
public partial class FixtureExpectations
{
    // The rows the plan odds add: the desk's catalogue and matrix rows, its store's row and Home's row of the block.
    internal static string[] PlanOddsRows => [.. ComponentAccess.PlanOddsDeskRows, .. SchemaColumns.PlanOddsStoreRows, .. Reading.ReadSurface.PlanOddsScreenRows];

    // One day, a stop and a take-profit each one typical move from the buy: the day's close falls a move or more with the normal
    // curve's tail beyond one, 0.1586553, rises a move or more as often, and stays between the rest, 0.6826895. Out of 10: 1.59,
    // 6.83 and 1.59, floors 1, 6 and 1, the two left to the largest remainders, the time's 0.83 and then the take-profit's 0.59
    // before the stop's equal one: 2, 7 and 1.
    [Fact]
    public void TheRandomOddsOfAOneDayPlanAreTheNormalCurvesTails()
    {
        Assert.Equal(0.5, PlanOdds.Normal(0), 7);
        Assert.Equal(0.975002, PlanOdds.Normal(1.96), 5);
        Assert.Equal(0.1586553, PlanOdds.Normal(-1), 6);

        var day = PlanOdds.Random(1, 1, 1)!;

        Assert.Equal(0.1586553, day.Take, 6);
        Assert.Equal(0.1586553, day.Stop, 6);
        Assert.Equal(0.6826895, day.Time, tolerance: 1e-6);
        Assert.Equal((2, 7, 1), PlanOdds.OutOfTen(day));

        Assert.Null(PlanOdds.Random(0, 1, 1));
        Assert.Null(PlanOdds.Random(1, 1, 0));
        Assert.Null(PlanOdds.Random(1, -1, 5));
    }

    // Two days, the stop 2 moves under the buy and the take-profit 4 above: stopped on the first day with the tail beyond 2, and
    // on the second where the first close stood at x between the two and the next step fell past the stop, the first day's
    // density times the tail beyond 2 plus x, worked here by Simpson's rule over 4,000 intervals, independent of the grid; the
    // take-profit the same way above. The grid agrees to within a thousandth.
    [Fact]
    public void TheRandomOddsOfATwoDayPlanMatchTheIntegralWorkedApart()
    {
        double Density(double x) => Math.Exp(-x * x / 2) / Math.Sqrt(2 * Math.PI);

        double Simpson(Func<double, double> f, double from, double to, int intervals = 4000)
        {
            var width = (to - from) / intervals;
            var sum = f(from) + f(to);

            for (var at = 1; at < intervals; at++)
            {
                sum += f(from + (at * width)) * (at % 2 == 1 ? 4 : 2);
            }

            return sum * width / 3;
        }

        var stop = PlanOdds.Normal(-2) + Simpson(x => Density(x) * PlanOdds.Normal(-2 - x), -2, 4);
        var take = 1 - PlanOdds.Normal(4) + Simpson(x => Density(x) * (1 - PlanOdds.Normal(4 - x)), -2, 4);
        var worked = PlanOdds.Random(2, 4, 2)!;

        Assert.Equal(stop, worked.Stop, 3);
        Assert.Equal(take, worked.Take, 3);
        Assert.Equal(1, worked.Take + worked.Time + worked.Stop, 6);

        // Over 20 days the same plan stops nearer twice as often as it takes profit, the stop being half as far: no drift.
        var month = PlanOdds.Random(2, 4, 20)!;

        Assert.True(month.Stop > month.Take, $"stop {month.Stop}, take {month.Take}");
        Assert.True(month.Stop > 0.3 && month.Stop < 0.6, $"stop {month.Stop}");
    }

    // A past case walked under a card's plan scaled to its own typical move, by hand: a stock flat at a close of 100 with a high
    // of 101 and a low of 99, so its typical daily move on the night is 2; bought at the next open of 100, a plan of 1 move under
    // and 2 above stops at 98 and takes profit at 104. UPP closes at 105 on its second session and sells at the take-profit at
    // the next open of 105, as the walks sell; DWN closes at 97 and is stopped at the next open of 97; FLT stays at 100 and runs
    // out of its 3 sessions. Each result is its sale less the buy and the round trip's cost, over the risk of 2.
    [Fact]
    public void APastCaseIsWalkedUnderTheCardsPlanScaledToItsOwnTypicalMove()
    {
        var calendar = Enumerable.Range(0, 60).Select(at => new DateOnly(2010, 1, 4).AddDays(at)).ToArray();
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        const int Night = 40;

        SweepName Member(string ticker, decimal? second) =>
            new(ticker, [.. calendar.Select((session, at) => second is { } close && at >= Night + 2
                ? new SweepBar(session, Math.Max(close, 101m), Math.Min(close, 99m), close, 1_000_000, at == Night + 2 ? 100m : close, close)
                : new SweepBar(session, 101m, 99m, 100m, 1_000_000, 100m, 100m))], [(null, null)], []);

        var series = new[] { SweepColumns.Series(Member("UPP", 105m), sessionAt), SweepColumns.Series(Member("DWN", 97m), sessionAt), SweepColumns.Series(Member("FLT", null), sessionAt) };
        var names = series.Select((one, at) => (one.Name.Ticker, at)).ToDictionary(pair => pair.Ticker, pair => new List<int> { pair.at }, StringComparer.Ordinal);
        var walker = new PlanPointTest.Walker(series, calendar, names, new Dictionary<DateOnly, double>(), new Dictionary<DateOnly, string>());

        Assert.Equal(2, walker.TypicalOn("UPP", calendar[Night]));

        var up = walker.CardCase("UPP", calendar[Night], 1, 2, 3)!.Value;
        var down = walker.CardCase("DWN", calendar[Night], 1, 2, 3)!.Value;
        var flat = walker.CardCase("FLT", calendar[Night], 1, 2, 3)!.Value;

        double Trip(decimal sold) => Core.Prices.Statistic.FromPrice(Core.Readings.TradeCost.RoundTrip(null, 100m, sold));

        Assert.Equal(PlanPoints.Reached, up.End);
        Assert.Equal((105 - 100 - Trip(105m)) / 2, up.Result, 6);
        Assert.Equal(PlanPoints.Stopped, down.End);
        Assert.Equal((97 - 100 - Trip(97m)) / 2, down.Result, 6);
        Assert.Equal(PlanPoints.Timed, flat.End);
        Assert.Null(walker.CardCase("NONE", calendar[Night], 1, 2, 3));
        Assert.Null(walker.CardCase("UPP", calendar[Night], 0, 2, 3));
    }

    // The 250 past cases most like a pick, by hand: 300 closed cases of 300 stocks a reading of 1 to 300 apart, and one of the
    // pick's own stock nearest of all; the pick at 0 takes the 250 nearest, 1 to 250, its own stock left out, a case closed on
    // the night left out. Walked, 100 take profit, 90 run out of time and 60 are stopped: out of 10, 4.0, 3.6 and 2.4, floors 4, 3
    // and 2 and the one left to the time's 0.6, so 4, 4 and 2; their mean result the mean of the 250.
    [Fact]
    public void ThePlansPastCasesAreTheTwoHundredAndFiftyNearestWalkedAndTalliedByHand()
    {
        var night = new DateOnly(2026, 11, 20);
        var cases = Enumerable.Range(1, 300)
            .Select(at => new ReviewCase($"S{at:000}", new DateOnly(2015, 1, 1).AddDays(at * 10), new DateOnly(2015, 3, 1).AddDays(at * 10), [at], 0.1, true))
            .Append(new ReviewCase("OWN", new DateOnly(2016, 1, 1), new DateOnly(2016, 2, 1), [0.5], 0.1, true))
            .Append(new ReviewCase("LATE", new DateOnly(2026, 11, 1), night, [0.1], 0.1, true))
            .ToArray();

        var like = Reviewer.MostLike(cases, night, "OWN", [0], [0]);

        Assert.Equal(250, like.Count);
        Assert.Equal(Enumerable.Range(1, 250).Select(at => $"S{at:000}"), like.Select(one => one.Ticker));

        (string, double)[] walked = [.. Enumerable.Repeat((PlanPoints.Reached, 1.8), 100), .. Enumerable.Repeat((PlanPoints.Timed, 0.1), 90), .. Enumerable.Repeat((PlanPoints.Stopped, -1.05), 60)];
        var odds = PlanOdds.Tally(walked);

        Assert.Equal((250, 100, 90, 60), (odds.Cases, odds.Took, odds.Timed, odds.Stopped));
        Assert.Equal(((100 * 1.8) + (90 * 0.1) - (60 * 1.05)) / 250, odds.Mean!.Value, 9);
        Assert.Equal((4, 4, 2), PlanOdds.OutOfTen(odds.Chance));
    }

    // A card's block as Home draws it: two bars, each piece naming itself, the comparing sentence, how long the move takes and
    // what the setups made; under 30 past setups the past bar says too few and the random bar still shows; a plan with no
    // take-profit names its own exit; and each price's distance from the buy.
    [Fact]
    public void APlanCardDrawsHowItsTradesTendToEndAndEachPricesDistance()
    {
        var odds = new PlanOddsView(2, 2, 4, 20, 250, 100, 90, 60, 0.31);
        var block = PlanOddsMark.Block(odds);

        Assert.Contains("<div class=\"oh\">Out of 10 trades with this plan</div>", block, StringComparison.Ordinal);
        Assert.Contains("<div data-bar=\"past\"><span data-past-label>Past setups like this one (the 250 most like it, shown per 10)</span>", block, StringComparison.Ordinal);

        // No piece holds words of its own, since one of 2 in 10 is narrower than what it would say: each says it once, beneath the bar.
        Assert.Contains("<i class=\"bw\" style=\"width:40%\" data-piece=\"bw\"></i><i class=\"bt\" style=\"width:40%\" data-piece=\"bt\"></i><i class=\"bl\" style=\"width:20%\" data-piece=\"bl\"></i></span><span class=\"mcap\">", block, StringComparison.Ordinal);
        Assert.Contains("<span class=\"bw\">4 in 10 took profit</span> · <span class=\"bt\">4 in 10 ran out of time</span> · <span class=\"bl\">2 in 10 stopped</span>", block, StringComparison.Ordinal);
        Assert.Contains("data-timed-note>Ran out of time means still open after 20 days, above the stop and below the take-profit.</p>", block, StringComparison.Ordinal);
        Assert.True(block.IndexOf("data-timed-note", StringComparison.Ordinal) > block.IndexOf("data-bar=\"random\"", StringComparison.Ordinal));
        Assert.Contains("(the 87 most like it, shown per 10)", PlanOddsMark.Block(odds with { Cases = 87, Took = 35, Timed = 31, Stopped = 21 }), StringComparison.Ordinal);
        Assert.Contains("<div data-bar=\"random\"><span>If prices moved at random</span>", block, StringComparison.Ordinal);
        Assert.Contains("A move of this size usually takes this stock about 3 weeks.", block, StringComparison.Ordinal);
        Assert.Contains("On average, setups like it made $0.31 per $1 risked after costs.", block, StringComparison.Ordinal);

        var few = PlanOddsMark.Block(odds with { Cases = 29 });

        Assert.Contains(PlanOdds.TooFew, few, StringComparison.Ordinal);
        Assert.Contains("data-bar=\"random\"", few, StringComparison.Ordinal);
        Assert.DoesNotContain("data-mean", few, StringComparison.Ordinal);
        Assert.DoesNotContain(PlanOdds.ComparedOpening, few, StringComparison.Ordinal);
        Assert.Contains("<div data-bar=\"past\"><span data-past-label>Past setups like this one</span>", few, StringComparison.Ordinal);
        Assert.Contains("data-timed-note>Ran out of time means still open after 20 days, above the stop and below the take-profit.", few, StringComparison.Ordinal);

        var own = PlanOddsMark.Block(odds with { TakeMoves = null });

        Assert.Contains("in 10 sold by its own exit", own, StringComparison.Ordinal);
        Assert.Contains("data-timed-note>Ran out of time means still open after 20 days, above the stop.</p>", own, StringComparison.Ordinal);

        // Where its cases were walked under another plan than the card's own, the block names that plan over its bars and says the
        // odds are not the card's plan's; a card whose cases were walked under its own says neither.
        // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
        var another = PlanOddsMark.Block(odds with { Under = PickerCases.PlanWords("2 weeks", Core.Judge.JudgeMenu.Whole) });

        Assert.Contains("<div class=\"oh\">Out of 10 trades with a 2-week plan taking profit at 2 times the risk</div>", another, StringComparison.Ordinal);
        Assert.Contains("<p class=\"rnote\" data-another-plan>These odds are for the plan named over them, not for this pick's own plan.</p>", another, StringComparison.Ordinal);
        Assert.DoesNotContain("with this plan", another, StringComparison.Ordinal);
        Assert.DoesNotContain("data-another-plan", block, StringComparison.Ordinal);
    }

    // A card the step has not reached, by hand: a card on the night of 27 Nov buying at its close of $100 with a stop at $96, a
    // target at $108 and 20 trading days, the entry check's typical move that night $2, works its plan as 2 moves under and 4
    // above over 20 days with no past setups: both distances in percent and moves, the random bar, the weeks line, about 3, and
    // the past bar's waiting words, with no comparing sentence, no line per $1 risked and no word of too few. The step's own row
    // wins where it wrote one; a night storing no typical move, and the odds handed to the read-only copy, work none.
    // see: A plan card draws its distances and random bar from the night's own rows before its past setups are worked
    [Fact]
    public void ACardTheStepHasNotReachedDrawsItsDistancesTheRandomBarTheWeeksLineAndThePastBarsWaitingWords()
    {
        var night = new DateOnly(2026, 11, 27);
        var stored = new PlanOddsView(2, 2, 4, 20, 250, 100, 90, 60, 0.31);
        var held = new Api.Reading.PlanOddsHeld(new Dictionary<(string, DateOnly, string, string), PlanOddsView> { [("GSPC", night, "pullback", "KEPT")] = stored })
        {
            Typical = new Dictionary<(DateOnly, string), double> { [(night, "HAND")] = 2, [(night, "KEPT")] = 3 },
            Works = true,
        };

        var odds = held.For("GSPC", night, "pullback", "HAND", null, 100m, 96m, 108m, 20)!;

        Assert.False(odds.Worked);
        Assert.Equal((2.0, 2.0, (double?)4.0, 20), (odds.TypicalMove, odds.StopMoves, odds.TakeMoves, odds.Sessions));
        Assert.Contains("4.0% down, 2 typical days&#39; moves", PlanOddsMark.Distance(100m, 96m, odds), StringComparison.Ordinal);
        Assert.Contains("8.0% up, 4 typical days&#39; moves", PlanOddsMark.Distance(100m, 108m, odds), StringComparison.Ordinal);

        var block = PlanOddsMark.Block(odds);

        Assert.Contains("<div data-bar=\"past\"><span data-past-label>Past setups like this one</span><span class=\"mbar-none\" data-waiting>worked after tonight&#39;s off-peak run</span></div>", block, StringComparison.Ordinal);
        Assert.Contains("<div data-bar=\"random\"><span>If prices moved at random</span>", block, StringComparison.Ordinal);
        Assert.Contains("data-random-note>At random: each day the stock moves up or down by its usual amount, with no lean either way, like a coin toss. It is the yardstick: if past setups do no better, the setup adds nothing on this stock.</p>", block, StringComparison.Ordinal);
        Assert.Contains("A move of this size usually takes this stock about 3 weeks.", block, StringComparison.Ordinal);
        Assert.Equal(
            "<div data-probable=\"too-few\"><span>Probable price in 20 days:</span><b class=\"probable-none\">too few past setups like this one</b><small class=\"dist\" data-probable-line>at random it would usually end between $93.97 and $106.03</small></div>",
            PlanOddsMark.ProbableRow(100m, odds));
        Assert.DoesNotContain("data-mean", block, StringComparison.Ordinal);
        Assert.DoesNotContain(PlanOdds.ComparedOpening, block, StringComparison.Ordinal);
        Assert.DoesNotContain(PlanOdds.TooFew, block, StringComparison.Ordinal);

        Assert.Same(stored, held.For("GSPC", night, "pullback", "KEPT", null, 100m, 96m, 108m, 20));
        Assert.Null(held.For("GSPC", night, "pullback", "NONE", null, 100m, 96m, 108m, 20));
        Assert.Null(held.For("GSPC", night, "pullback", "HAND", null, 100m, null, 108m, 20));
        Assert.Null((held with { Works = false }).For("GSPC", night, "pullback", "HAND", null, 100m, 96m, 108m, 20));
        Assert.Null(Api.Reading.PlanOddsHeld.None.For("GSPC", night, "pullback", "HAND", null, 100m, 96m, 108m, 20));
        Assert.Contains("data-waiting>not worked for this pick<", PlanOddsMark.Block(PlanOddsView.Unworked(2, 2, 4, 20, PlanOdds.NotWorked)), StringComparison.Ordinal);

        // A Fundamentals card setting no time limit reads its plan over the rule's 126 sessions; any other family's reads none.
        var improving = held.For("GSPC", night, Core.Families.ImprovingRule.Name, "HAND", null, 100m, 96m, 108m, null)!;

        Assert.Equal(126, improving.Sessions);
        Assert.Contains("data-timed-note>Ran out of time means still open after 126 days, above the stop and below the take-profit.", PlanOddsMark.Block(improving), StringComparison.Ordinal);
        Assert.StartsWith("Probable price in 126 days", PlanOddsMark.Probable(100m, improving)!.Label, StringComparison.Ordinal);
        Assert.Null(held.For("GSPC", night, "pullback", "HAND", null, 100m, 96m, 108m, null));
        Assert.Equal(20, held.For("GSPC", night, Core.Families.ImprovingRule.Name, "HAND", null, 100m, 96m, 108m, 20)!.Sessions);

        // An index whose live rule is registered to hold 63 sessions reads its cards over 63, and the others keep theirs; a pick
        // of a night before that registration is read at the settings the family started with.
        var mid = held with { Register = [FundamentalsHolding("MID", 63, new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero))], Typical = new Dictionary<(DateOnly, string), double> { [(new DateOnly(2026, 12, 3), "HAND")] = 2, [(new DateOnly(2026, 11, 13), "HAND")] = 2 } };
        int Over(string index, DateOnly on) => mid.For(index, on, Core.Families.ImprovingRule.Name, "HAND", null, 100m, 96m, 108m, null)!.Sessions;

        Assert.Equal((63, 126, 126, 126), (Over("MID", new DateOnly(2026, 12, 3)), Over("SML", new DateOnly(2026, 12, 3)), Over("GSPC", new DateOnly(2026, 12, 3)), Over("MID", new DateOnly(2026, 11, 13))));

        // A Fundamentals buy as a book's buy, with the stop and take-profit its card placed, draws the same plan on Tonight's
        // plan view: its probable price, its block and its limit over 126 trading days. A book selling at its reshuffle draws
        // none.
        var buy = new PlanlessBuyView(Core.Families.ImprovingRule.Name, Core.Families.ImprovingRule.Label, "HAND", null, "Bought.", "9 of 9", 100m, "on its filings", "#/tonight") { Stop = 96m, TakeProfit = new TakeProfitView(108m, TakeProfitSource.Risk), TimeLimit = 126 };
        var bought = held.For("GSPC", night, buy)!;

        Assert.Equal((126, 2.0, (double?)4.0), (bought.Sessions, bought.StopMoves, bought.TakeMoves));
        Assert.Null(held.For("GSPC", night, buy with { Family = Core.Families.QualityRule.Name }));

        var entry = Web.App.SinglePageApp.PlanEntries([], [], [buy with { Odds = bought }], null, null).Single();
        var article = new MarkRenderer().PlanArticle(entry, night, shown: true);

        Assert.Contains("Probable price in 126 days", article, StringComparison.Ordinal);
        Assert.Contains("data-timed-note>Ran out of time means still open after 126 days, above the stop and below the take-profit.", article, StringComparison.Ordinal);
        Assert.Contains("126 trading days", article, StringComparison.Ordinal);
        Assert.DoesNotContain("Its next reshuffle", article, StringComparison.Ordinal);

        // Its plan's last exit is its own index's rule's, off the buy, and off its card where it waits for its price.
        Assert.Contains("<dd class=\"limit\">63 trading days</dd>", new MarkRenderer().PlanArticle(Web.App.SinglePageApp.PlanEntries([], [], [buy with { TimeLimit = 63 }], null, null).Single(), night, shown: true), StringComparison.Ordinal);

        var card = new Api.Reading.DecisionCardRow("MID", new DateOnly(2026, 12, 3), Core.Families.ImprovingRule.Name, "HAND", 1, 100m, 96m, 108m, "Fundamentals", "{}", "[]", null);
        var waiting = Api.Reading.CardScreen.View(card, Api.Reading.CardContext.None with { Register = mid.Register });

        Assert.Equal(63, waiting.TimeLimit);
        Assert.Contains("<dd class=\"limit\">63 trading days</dd>", new MarkRenderer().PlanArticle(new PlanEntryView(PlanEntryView.Waiting, Core.Families.ImprovingRule.Name, "HAND") { Card = waiting, Close = 100m }, night, shown: true), StringComparison.Ordinal);
    }

    // A live Fundamentals rule registered on an index to hold a trade for the sessions given, its other settings the family's own.
    static Core.Paper.CandidateRow FundamentalsHolding(string index, int sessions, DateTimeOffset at) =>
        new(1, $"{Core.Candidates.FamilyRecords.LivePrefix}Fundamentals on {index}", new Core.Candidates.ImprovingCandidate(index).Name, Core.Candidates.CandidateFamily.Registered, null, at,
            Core.Candidates.CandidateEvaluator.Write(Core.Candidates.ImprovingCandidate.ParametersOf(Core.Families.ImprovingGrid.Starting with { Sessions = sessions })));

    // The step over a constructed store, by hand: the night of 13 Feb 2010 holds a pullback card already worked and a
    // Fundamentals card setting no time limit, which the step could not work before. The night is pending again for that card
    // alone; worked, it holds one row over 126 sessions and the pullback's row is not written twice; run again, nothing pends.
    // see: The Fundamentals card reads its plan over the rule's most sessions held, for the card alone
    [Fact]
    public async Task AFundamentalsCardWithNoTimeLimitIsWorkedOverTheRulesSessionsOnANightWorkedBefore()
    {
        var calendar = Enumerable.Range(0, 60).Select(at => new DateOnly(2010, 1, 4).AddDays(at)).ToArray();
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        SweepName Flat(string ticker) => new(ticker, [.. calendar.Select(session => new SweepBar(session, 101m, 99m, 100m, 1_000_000, 100m, 100m))], [(null, null)], []);
        var series = new[] { SweepColumns.Series(Flat("UPP"), sessionAt), SweepColumns.Series(Flat("FLT"), sessionAt) };
        var names = series.Select((one, at) => (one.Name.Ticker, at)).ToDictionary(pair => pair.Ticker, pair => new List<int> { pair.at }, StringComparer.Ordinal);
        var walker = new PlanPointTest.Walker(series, calendar, names, new Dictionary<DateOnly, double>(), new Dictionary<DateOnly, string>());
        var night = calendar[40].ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail, plan, held_again) VALUES " +
            $"('GSPC', '{night}', 'pullback', 'FLT', 0, '100', '98', '104', 'The pullback', '{{}}', '[]', NULL, 20, NULL, NULL, NULL), " +
            $"('GSPC', '{night}', '{Core.Families.ImprovingRule.Name}', 'UPP', 0, '100', '98', '104', 'Fundamentals', '{{}}', '[]', NULL, NULL, NULL, NULL, NULL);");
        store.Execute($"INSERT INTO plan_odds (session_date, index_code, family, ticker, typical_move, stop_moves, take_moves, sessions, cases, took, timed, stopped, mean, run_id, written_at) VALUES ('{night}', 'GSPC', 'pullback', 'FLT', 2, 1, 2, 20, 0, 0, 0, 0, NULL, 'before', '2010-02-14T00:00:00Z');");

        var said = new StringWriter();
        var desk = new PlanOddsDesk(
            FixedClock.At(new DateTimeOffset(2010, 2, 14, 10, 0, 0, TimeSpan.Zero), Core.Time.SessionZones.UnitedStates),
            store.DatabaseFile,
            store.Root,
            said,
            walkerOf: (_, _) => Task.FromResult(walker));

        Assert.Equal(0, await desk.PendingAsync(true));
        Assert.Contains("plan-odds: 1 index-night(s) of cards holding no odds", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(
            ["improving|UPP|126|2.0|1.0|2.0", "pullback|FLT|20|2.0|1.0|2.0"],
            Query(store, "SELECT family || '|' || ticker || '|' || sessions || '|' || printf('%.1f', typical_move) || '|' || printf('%.1f', stop_moves) || '|' || printf('%.1f', take_moves) FROM plan_odds ORDER BY family;"));

        var again = new StringWriter();

        Assert.Equal(0, await new PlanOddsDesk(FixedClock.At(new DateTimeOffset(2010, 2, 14, 11, 0, 0, TimeSpan.Zero), Core.Time.SessionZones.UnitedStates), store.DatabaseFile, store.Root, again, walkerOf: (_, _) => Task.FromResult(walker)).PendingAsync(true));
        Assert.Contains("plan-odds: 0 index-night(s) of cards holding no odds", again.ToString(), StringComparison.Ordinal);

        // The S&P 400's, whose live rule is registered to hold 15 sessions, is worked over 15.
        var rule = FundamentalsHolding("MID", 15, new DateTimeOffset(2010, 1, 20, 0, 0, 0, TimeSpan.Zero));

        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES " +
            $"(1, '{rule.Candidate}', 'rule', 'test', '{rule.Evaluator}', '{rule.Parameters}', 'v', 'registered', NULL, '2010-01-20T00:00:00Z', NULL);");
        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail, plan, held_again) VALUES " +
            $"('MID', '{night}', '{Core.Families.ImprovingRule.Name}', 'UPP', 0, '100', '98', '104', 'Fundamentals', '{{}}', '[]', NULL, NULL, NULL, NULL, NULL);");

        Assert.Equal(0, await new PlanOddsDesk(FixedClock.At(new DateTimeOffset(2010, 2, 14, 12, 0, 0, TimeSpan.Zero), Core.Time.SessionZones.UnitedStates), store.DatabaseFile, store.Root, new StringWriter(), walkerOf: (_, _) => Task.FromResult(walker)).PendingAsync(true));
        Assert.Equal(["UPP|15"], Query(store, "SELECT ticker || '|' || sessions FROM plan_odds WHERE index_code = 'MID';"));
    }

    // A night all of whose cards are books' selling at a reshuffle, and one whose pullback card lost its time limit beside a
    // pullback card under no stop distance. The first loads no price history, writes one row saying both cards have no time
    // limit, and is not taken up again; the second is marked partial with each faulty card named, and is not taken up again.
    // see: A card whose book sells at its reshuffle holds no odds and says so, and a card missing its time limit is reported
    [Fact]
    public async Task ACardThatCanHoldNoOddsIsNamedOnceWithItsReasonAndItsNightIsNotWorkedAgain()
    {
        var calendar = Enumerable.Range(0, 60).Select(at => new DateOnly(2010, 1, 4).AddDays(at)).ToArray();
        var flat = SweepColumns.Series(new SweepName("FLT", [.. calendar.Select(session => new SweepBar(session, 101m, 99m, 100m, 1_000_000, 100m, 100m))], [(null, null)], []), calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at));
        var walker = new PlanPointTest.Walker([flat], calendar, new Dictionary<string, List<int>>(StringComparer.Ordinal) { ["FLT"] = [0] }, new Dictionary<DateOnly, double>(), new Dictionary<DateOnly, string>());
        var loaded = new List<string>();

        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail, plan, held_again) VALUES " +
            $"('MID', '2010-02-12', '{Core.Families.HeavyweightRule.Name}', 'HVY', 0, '100', '98', '104', 'Heavyweights', '{{}}', '[]', NULL, NULL, NULL, NULL, NULL), " +
            $"('MID', '2010-02-12', '{Core.Families.QualityRule.Name}', 'QLT', 0, '100', '98', '104', 'Quality', '{{}}', '[]', NULL, NULL, NULL, NULL, NULL), " +
            "('GSPC', '2010-02-13', 'pullback', 'LOST', 0, '100', '98', '104', 'The pullback', '{}', '[]', NULL, NULL, NULL, NULL, NULL), " +
            "('GSPC', '2010-02-13', 'pullback', 'FLT', 1, '100', '100', '104', 'The pullback', '{}', '[]', NULL, 20, NULL, NULL, NULL);");

        async Task<string> Pending(int hour)
        {
            var said = new StringWriter();
            var clock = FixedClock.At(new DateTimeOffset(2010, 2, 14, hour, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

            Assert.Equal(0, await new PlanOddsDesk(clock, store.DatabaseFile, store.Root, said, walkerOf: (index, _) =>
            {
                loaded.Add(index);

                return Task.FromResult(walker);
            }).PendingAsync(true));

            return said.ToString();
        }

        Assert.Contains("plan-odds: 2 index-night(s) of cards holding no odds", await Pending(10), StringComparison.Ordinal);
        Assert.Equal(["GSPC"], loaded);

        string[] named =
        [
            "ok|0 card(s), 0 with 30 or more past setups walked; 2 hold no odds, having no time limit because their setup's own rule sells them",
            "partial|0 card(s), 0 with 30 or more past setups walked; 1 hold no odds and should, their time limit missing: pullback LOST; 1 hold no odds and should, no typical daily move or no stop under the buy stored: pullback FLT",
        ];

        Assert.Equal(named, Query(store, "SELECT outcome || '|' || detail FROM run_log WHERE stage = 'plan-odds' ORDER BY outcome;"));

        Assert.Contains("plan-odds: 0 index-night(s) of cards holding no odds", await Pending(11), StringComparison.Ordinal);
        Assert.Equal(["GSPC"], loaded);
        Assert.Equal(named, Query(store, "SELECT outcome || '|' || detail FROM run_log WHERE stage = 'plan-odds' ORDER BY outcome;"));

        // Another index's night of the same day whose one card lost its time limit is still taken up, its row partial for that
        // card alone.
        store.Execute("INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail, plan, held_again) VALUES ('SML', '2010-02-12', 'pullback', 'LOST', 0, '100', '98', '104', 'The pullback', '{}', '[]', NULL, NULL, NULL, NULL, NULL);");

        Assert.Contains("plan-odds: 1 index-night(s) of cards holding no odds", await Pending(12), StringComparison.Ordinal);
        Assert.Equal(
            ["partial|0 card(s), 0 with 30 or more past setups walked; 1 hold no odds and should, their time limit missing: pullback LOST"],
            Query(store, "SELECT outcome || '|' || detail FROM run_log WHERE stage = 'plan-odds' AND run_id LIKE 'plan-odds-SML-%';"));
    }

    // What a card with no odds says in their place, on Tonight's plan and on Home: a book's, why it has no time limit; a pullback
    // card with a stop whose time limit is not stored, that it is a fault; and one with its limit stored neither.
    // see: A card whose book sells at its reshuffle holds no odds and says so, and a card missing its time limit is reported
    [Fact]
    public void ACardWithNoTimeLimitSaysWhyItHasNoOdds()
    {
        Assert.Equal(
            ("No odds for this card: it has no time limit, because it sells by its own rule and not after a set number of days.", PlanOdds.TimeLimitMissing),
            (PlanOdds.WhyNone(Core.Families.QualityRule.Name, null), PlanOdds.WhyNone("pullback", null)));
        Assert.Null(PlanOdds.WhyNone("pullback", 20));
        Assert.Equal((null, PlanOdds.TimeLimitMissing), (PlanOdds.WhyNone(Core.Families.ImprovingRule.Name, 63), PlanOdds.WhyNone(Core.Families.ImprovingRule.Name, null)));

        var night = new DateOnly(2026, 12, 1);
        var book = new PlanlessBuyView(Core.Families.QualityRule.Name, Core.Families.QualityRule.Label, "QLT", null, "Chosen.", "7 of 9", 100m, "at its reshuffle", "#/tonight") { Stop = 96m, TakeProfit = new TakeProfitView(108m, TakeProfitSource.Risk) };
        var article = new MarkRenderer().PlanArticle(Web.App.SinglePageApp.PlanEntries([], [], [book], null, null).Single(), night, shown: true);

        Assert.Contains("data-odds-none><p class=\"rnote\">No odds for this card: it has no time limit, because it sells when a monthly reshuffle drops it and not after a set number of days.</p>", article, StringComparison.Ordinal);
        Assert.DoesNotContain("data-odds>", article, StringComparison.Ordinal);

        var fundamentals = new MarkRenderer().PlanArticle(Web.App.SinglePageApp.PlanEntries([], [], [book with { Family = Core.Families.ImprovingRule.Name, TimeLimit = 126 }], null, null).Single(), night, shown: true);

        Assert.DoesNotContain("data-odds-none", fundamentals, StringComparison.Ordinal);

        string Pullback(int? cap) => new MarkRenderer().PlanArticle(
            new PlanEntryView(PlanEntryView.New, "pullback", "LOST") { Card = new DecisionCardView("GSPC", night, "pullback", "LOST", "The pullback", 100m, 96m, 108m, [], null, Cap: cap), Close = 100m }, night, shown: true);

        Assert.Contains("data-odds-none><p class=\"rnote\">No odds for this card: it should have a time limit and none is stored, which is a fault.</p>", Pullback(null), StringComparison.Ordinal);
        Assert.DoesNotContain("data-odds-none", Pullback(20), StringComparison.Ordinal);
    }

    // The probable price row by hand. Six cases ending -2, -1, 0, 1, 2 and 4 typical moves from their buys: the median between
    // the third and fourth, 0.5; the 25th percentile a quarter of the way from -1 to 0 at the place 1.25, -0.75; the 75th three
    // quarters of the way from 1 to 2 at 3.75, 1.75. From a buy of $171.54 with a typical move of $2.40: $172.74, 1.20 up and
    // 0.7% of the buy, in green, between $169.74 and $175.74; their mean, 0.667, would read $173.14. Six ending -4 to 1: the
    // median -1.5, the 25th -2.75 and the 75th -0.25; from $100 with a move of $2, $97.00, 3.0% down, in red, between $94.50
    // and $99.50. At random over 20 days from $100 with a move of $2: the quartiles 0.6744898 times the root of 20, 3.0164,
    // either side, so $93.97 and $106.03. Under 30 cases, or with none stored, the too-few form.
    // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
    [Fact]
    public void TheProbablePriceIsTheMedianLastCloseWithTheMiddleHalfWorkedToTheCentInGreenUpAndRedDown()
    {
        var up = PlanOdds.PastEnds([1, -2, 4, -1, 2, 0])!.Value;

        Assert.Equal((0.5, -0.75, 1.75), (Math.Round(up.Median, 9), Math.Round(up.Low, 9), Math.Round(up.High, 9)));
        Assert.Null(PlanOdds.PastEnds([]));

        var rising = new PlanOddsView(2.4, 2, 4, 20, 250, 100, 90, 60, 0.31) { Ends = up };
        var drawn = PlanOddsMark.Probable(171.54m, rising)!;

        Assert.Equal(new ProbableRowView("Probable price in 20 days", "$172.74", "aim", "0.7% up · most setups like it ended between $169.74 and $175.74", true), drawn);
        Assert.Equal(
            "<div data-probable=\"past\"><span>Probable price in 20 days</span><b class=\"aim\">$172.74</b><small class=\"dist\" data-probable-line>0.7% up &#183; most setups like it ended between $169.74 and $175.74</small></div>",
            PlanOddsMark.ProbableRow(171.54m, rising));

        var falling = rising with { TypicalMove = 2, Ends = PlanOdds.PastEnds([-4, 1, -2, -3, 0, -1]) };

        Assert.Equal(new ProbableRowView("Probable price in 20 days", "$97.00", "stop", "3.0% down · most setups like it ended between $94.50 and $99.50", true), PlanOddsMark.Probable(100m, falling));
        Assert.Equal("aim", PlanOddsMark.Probable(100m, falling with { Ends = (0, -1, 1) })!.Kind);

        var random = PlanOdds.RandomEnds(20)!.Value;

        Assert.Equal(-3.0164, random.Low, 4);
        Assert.Equal(3.0164, random.High, 4);
        Assert.Null(PlanOdds.RandomEnds(0));

        var tooFew = new ProbableRowView("Probable price in 20 days:", "too few past setups like this one", "probable-none", "at random it would usually end between $93.97 and $106.03", false);

        Assert.Equal(tooFew, PlanOddsMark.Probable(100m, falling with { Cases = 29 }));
        Assert.Equal(tooFew, PlanOddsMark.Probable(100m, falling with { Ends = null }));
        Assert.Equal(tooFew, PlanOddsMark.Probable(100m, PlanOddsView.Unworked(2, 2, 4, 20)));
        Assert.Null(PlanOddsMark.Probable(100m, null));
        Assert.Equal(string.Empty, PlanOddsMark.ProbableRow(0m, rising));
    }

    // The random form against walks drawn apart from it: 20,000 walks of 20 normal daily steps from a seed, their last closes'
    // median and quartiles, each within a tenth of a typical move of the worked form, its median the buy.
    [Fact]
    public void WhereTheStockWouldUsuallyEndAtRandomAgreesWithSeededWalks()
    {
        var draw = new Random(7);
        var lasts = new double[20_000];

        for (var walk = 0; walk < lasts.Length; walk++)
        {
            for (var day = 0; day < 20; day++)
            {
                lasts[walk] += Math.Sqrt(-2 * Math.Log(1 - draw.NextDouble())) * Math.Cos(2 * Math.PI * draw.NextDouble());
            }
        }

        var walked = PlanOdds.PastEnds(lasts)!.Value;
        var worked = PlanOdds.RandomEnds(20)!.Value;

        Assert.Equal(0, walked.Median, 0.1);
        Assert.Equal(worked.Low, walked.Low, 0.1);
        Assert.Equal(worked.High, walked.High, 0.1);
    }

    // A past case walked over 3 sessions with no stop and no take-profit, by hand, on the flat stocks above: bought at the next
    // open of 100 with a typical move of 2, UPP closes 100, 105 and 105, its last 2.5 moves up; DWN 100, 97 and 97, its last
    // 1.5 moves down; FLT none either way. A walk past the stored sessions is none.
    [Fact]
    public void APastCaseWalkedOverTheTimeLimitWithNoStopAndNoTakeProfitStatesItsLastClose()
    {
        var calendar = Enumerable.Range(0, 60).Select(at => new DateOnly(2010, 1, 4).AddDays(at)).ToArray();
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        const int Night = 40;

        SweepName Member(string ticker, decimal? second) =>
            new(ticker, [.. calendar.Select((session, at) => second is { } close && at >= Night + 2
                ? new SweepBar(session, Math.Max(close, 101m), Math.Min(close, 99m), close, 1_000_000, at == Night + 2 ? 100m : close, close)
                : new SweepBar(session, 101m, 99m, 100m, 1_000_000, 100m, 100m))], [(null, null)], []);

        var series = new[] { SweepColumns.Series(Member("UPP", 105m), sessionAt), SweepColumns.Series(Member("DWN", 97m), sessionAt), SweepColumns.Series(Member("FLT", null), sessionAt) };
        var names = series.Select((one, at) => (one.Name.Ticker, at)).ToDictionary(pair => pair.Ticker, pair => new List<int> { pair.at }, StringComparer.Ordinal);
        var walker = new PlanPointTest.Walker(series, calendar, names, new Dictionary<DateOnly, double>(), new Dictionary<DateOnly, string>());

        Assert.Equal(2.5, walker.CardEnd("UPP", calendar[Night], 3));
        Assert.Equal(-1.5, walker.CardEnd("DWN", calendar[Night], 3));
        Assert.Equal(0.0, walker.CardEnd("FLT", calendar[Night], 3));
        Assert.Null(walker.CardEnd("UPP", calendar[Night], 100));
        Assert.Null(walker.CardEnd("NONE", calendar[Night], 3));
    }

    // A move of 4 typical days usually takes 16 trading days, about 3 weeks; one of 2, 4 days, about 1 week, at least one; none
    // with no take-profit. The distances: from a buy of $100 with a typical move of $2, a stop at $96 is 4.0% down and 2 typical
    // days' moves, a take-profit at $108 8.0% up and 4; with a move of $4 the stop is 1 typical day's move; with none, the
    // percentage alone.
    [Fact]
    public void HowLongAMoveTakesAndADistanceInPercentAndTypicalMovesAreWorkedByHand()
    {
        Assert.Equal(3, PlanOdds.Weeks(4));
        Assert.Equal(1, PlanOdds.Weeks(2));
        Assert.Equal(1, PlanOdds.Weeks(0.5));
        Assert.Null(PlanOdds.Weeks(null));
        Assert.Equal("A move of this size usually takes this stock about 3 weeks.", PlanOdds.WeeksLine(3));
        Assert.Equal("A move of this size usually takes this stock about 1 week.", PlanOdds.WeeksLine(1));

        Assert.Equal("4.0% down, 2 typical days' moves", PlanOdds.DistanceWords(100m, 96m, 2));
        Assert.Equal("8.0% up, 4 typical days' moves", PlanOdds.DistanceWords(100m, 108m, 2));
        Assert.Equal("4.0% down, 1 typical day's move", PlanOdds.DistanceWords(100m, 96m, 4));
        Assert.Equal("4.0% down", PlanOdds.DistanceWords(100m, 96m, null));

        Assert.Equal("On average, setups like it made $0.31 per $1 risked after costs.", PlanOdds.MeanLine(0.3149));
        Assert.Equal("On average, setups like it made -$0.12 per $1 risked after costs.", PlanOdds.MeanLine(-0.1151));
        // The whole bar compared by hand, each part in tenths: 5 take-profits against 3 at random and 2 stops against 3.
        Assert.Equal("Past setups like it reached the take-profit more often than chance, and were stopped 2 in 10 against 3 in 10 at random.", PlanOdds.Compared(PlanOdds.Of(5, 3, 2), new PlanChance(0.3, 0.4, 0.3), takesProfit: true));
        Assert.Equal("Past setups like it reached the take-profit about as often as chance.", PlanOdds.Compared(PlanOdds.Of(3, 4, 3), new PlanChance(0.3, 0.4, 0.3), takesProfit: true));

        // The operator's own case: 3 take-profits each, and 3 stops against 6 at random.
        Assert.Equal("Past setups like it reached the take-profit about as often as chance, but were stopped 3 in 10 against 6 in 10 at random.", PlanOdds.Compared(PlanOdds.Of(3, 4, 3), new PlanChance(0.3, 0.1, 0.6), takesProfit: true));
        Assert.Equal("Past setups like it reached the take-profit less often than chance, and were stopped more often, 5 in 10 against 3 in 10 at random.", PlanOdds.Compared(PlanOdds.Of(2, 3, 5), new PlanChance(0.3, 0.4, 0.3), takesProfit: true));

        // A plan that takes no profit at a price has none to reach, so its stops alone are compared.
        Assert.Equal("Past setups like it were stopped 3 in 10 against 6 in 10 at random.", PlanOdds.Compared(PlanOdds.Of(0, 7, 3), new PlanChance(0, 0.4, 0.6), takesProfit: false));
        Assert.Equal("Past setups like it were stopped more often, 5 in 10 against 3 in 10 at random.", PlanOdds.Compared(PlanOdds.Of(0, 5, 5), new PlanChance(0, 0.7, 0.3), takesProfit: false));
        Assert.Equal("Past setups like it were stopped about as often as chance.", PlanOdds.Compared(PlanOdds.Of(0, 7, 3), new PlanChance(0, 0.7, 0.3), takesProfit: false));
    }

    // The plan sized to the stock by hand: a buy at 100 with a typical move of 2 stops 2 moves under it at 96, or at the band's
    // stop where that stands nearer, 97 over 96, and at 96 where the band's stop stands lower at 94, none above the buy and none
    // read; the order on a close of 100 over zones whose stops are 101, 95.5 and 88 reads the first under the buy, 95.5, and so
    // stops at 96, takes profit on the whole at 2 times its risk of 4, at 108, and holds 20 sessions where its rule holds 10;
    // and its words read back as the same plan.
    // see: The plan sized to the stock stops at the nearer of the support band and 2 typical days under the buy, and takes profit on the whole at 2 times that risk within 20 sessions
    [Fact]
    public void ThePlanSizedToTheStockStopsAtTheNearerOfTheBandAndTwoMovesAndTakesTheWholeAtTwiceItsRisk()
    {
        Assert.Equal(96, PlanPoints.StopOf(PlanPoints.NearerStop, 100, 90, null, 2)!.Value, 9);
        Assert.Equal(97, PlanPoints.StopOf(PlanPoints.NearerStop, 100, 90, 97, 2)!.Value, 9);
        Assert.Equal(96, PlanPoints.StopOf(PlanPoints.NearerStop, 100, 90, 94, 2)!.Value, 9);
        Assert.Equal(96, PlanPoints.StopOf(PlanPoints.NearerStop, 100, 90, 101, 2)!.Value, 9);

        var live = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.RuleSale);
        var sized = PlanPoints.Sized(live);
        var levels = new PlanLevels([(102, 101), (97, 95.5), (89, 88)], [], []);
        var order = PlanHook.OrderOf(sized, 100, levels, null, 2, 90, new PlanSale(110, null, []), 10)!;
        var stop = PlanPoints.StopOf(order.Stop, 100, order.RuleStop, order.ZoneStop, order.TypicalDay)!.Value;

        Assert.Equal(95.5, order.ZoneStop);
        Assert.Equal(96, stop, 9);
        Assert.Equal(20, order.Cap);
        Assert.Equal(108, order.TakeProfitFrom(100, stop)!.Price, 9);
        Assert.Equal(sized, PlanPrices.Named(sized.Words));
        Assert.EndsWith("; sold after 20 sessions", sized.Words, StringComparison.Ordinal);
        Assert.Equal(sized, PlanHook.Of(PlanHook.ParametersOf(sized)));
        Assert.Equal(PlanHook.NearerStop, PlanHook.ParametersOf(sized)[PlanHook.StopParameter]);
        Assert.Equal(20, PlanHook.ParametersOf(sized)[PlanHook.SessionsParameter]);
        Assert.False(PlanHook.ParametersOf(live).ContainsKey(PlanHook.SessionsParameter));
    }
}
