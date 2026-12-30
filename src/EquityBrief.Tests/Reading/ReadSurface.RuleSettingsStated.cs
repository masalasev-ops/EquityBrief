using System.Text.Json;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// What a page states of a strategy's buying and selling held to the settings that strategy runs with: a page stating each as it is
// finds nothing, and every setting put wrong on it is named with what the strategy runs with. The sentences and the settings are both
// written here by hand.
// see: A page states the settings its strategy runs with, and a check reads each beside its rule
public partial class ReadSurface
{
    const string TheLarge = "S&P 500";

    const string TheMid = "S&P 400";

    static RunningRule Runs(string index, string family, params (string Key, double Value)[] settings) =>
        new(index, family, settings.ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal));

    static readonly RunningRule[] RunningNow =
    [
        Runs(TheLarge, SetupFamilies.Pullback, ("plan_entry", 5), ("plan_distance", 1.13), ("plan_window", 20), ("plan_stop", 4), ("plan_sale", 1), ("plan_take_profit", 2), ("plan_take_profit_shape", 1)),
        Runs(TheLarge, BreakoutRule.Name, ("rangeCeiling", 0.85), ("plan_entry", 4), ("plan_window", 20), ("plan_stop", 2.5), ("plan_sale", 2), ("plan_take_profit", 3), ("plan_take_profit_shape", 3)),
        Runs(TheMid, DriftRule.Name, ("plan_entry", 0), ("plan_range_ceiling", 0.5), ("plan_range_floor", 2), ("plan_stop", 2), ("plan_sale", 2), ("plan_take_profit", 3), ("plan_take_profit_shape", 3)),
        Runs(TheLarge, HeavyweightRule.Name, ("fundReturn", 1)),
        Runs(TheMid, HeavyweightRule.Name, ("fundReturn", 0)),
        Runs(TheLarge, QualityRule.Name, ("floor", 6)),
        Runs(TheLarge, ImprovingRule.Name, ("buy", 8)),
    ];

    static string ItsPage(string family, string looks, string buys, string loss, string profit) =>
        $"<div class=\"revision-card\" data-as-worded data-family=\"{family}\"><div class=\"plan-rows\"><div class=\"k\">What it looks for</div><div class=\"v\">{looks}</div><div class=\"k\">How it buys</div><div class=\"v\">{buys}</div><div class=\"k\">How it sizes a trade</div><div class=\"v\">By its risk.</div><div class=\"k\">When it sells at a loss</div><div class=\"v\">{loss}</div><div class=\"k\">When it takes profit</div><div class=\"v\">{profit}</div></div></div>";

    static string ItsFullRule(string family, string words) =>
        $"<section class=\"family-card\" data-family=\"{family}\" data-variant=\"none\"><details class=\"fold fam-rule\"><summary>The full rule</summary><p class=\"rule-words\">{words}</p></details></section>";

    const string BouncesPage = "A strong stock in an uptrend dips to a price band where it bounced before.";

    static readonly string BounceStated = ItsPage(
        SetupFamilies.Pullback,
        BouncesPage,
        "Waits for the price to fall 1.13 typical daily moves under the close it was picked at, for up to 20 trading days.",
        "At the next open after a close 4 typical daily moves under the price it paid.",
        "At the next open after a close at the first price band above, or 2 times the risk above the price it paid.");

    static readonly string BreakoutStated = ItsPage(
        BreakoutRule.Name,
        "A stock closes above its highest price of the past months, after its daily ranges narrowed.",
        "Waits at its 20-day average as it stood the night it was picked, a price that does not move, for up to 20 trading days.",
        "At the next open after a close 2.5 typical daily moves under the price it paid.",
        "Half at the next open after a close 3 times the risk above the price it paid; the rest at each of the levels above.");

    static readonly string EarningsStated = ItsPage(
        DriftRule.Name,
        "A company beats its earnings estimate.",
        "At the open the day after it is picked, where it opens no more than 0.5 typical daily moves above that night's close.",
        "At the next open after a close 2 typical daily moves under the price it paid.",
        "Half at the next open after a close 3 times the risk above the price it paid; the rest at each of the levels above.");

    // The sector heavyweights' stop, two typical daily moves on the S&P 500 and four on the S&P 400, and half at three times the
    // risk on the first alone, each from the close a stock was chosen at.
    static string HeavyweightStated(string looks, string stop, string profit) => ItsPage(
        HeavyweightRule.Name,
        looks,
        "At the open the day after it is chosen, where it opens no more than 0.5 typical daily moves above that night's close.",
        $"At the close of a day that closes {stop} typical daily moves under the close it was chosen at.",
        profit);

    static readonly string LargeHeavyweights = HeavyweightStated("The largest companies whose returns beat their sector's fund by the most.", "2", "Half at the close of a day that closes 3 times the risk above the close it was chosen at, counted at that price and not at a higher close.");

    static readonly string MidHeavyweights = HeavyweightStated("The largest companies whose returns beat the average of their sector's stocks by the most.", "4", "At the close of a day that closes at the first price it turned down at 3 times the risk or more above the close it was chosen at.");

    static readonly string QualityStated = ItsPage(
        QualityRule.Name,
        "The strongest fundamentals.",
        "At the open the day after it is chosen, where it opens no more than 0.5 typical daily moves above that night's close.",
        "At the close of a day that closes 4 typical daily moves under the price it paid.",
        "Half at the close of a day that closes 3 times the risk above the price it paid, counted at that price and not at a higher close.");

    static string[] Misstated(string html, string index) => [.. SiteSweep.RuleSettingFaults(html, index, RunningNow)];

    [Fact]
    public void AStrategysPageStatingEverySettingItRunsWithFindsNothing()
    {
        Assert.Empty(Misstated(BounceStated + BreakoutStated + LargeHeavyweights + QualityStated, TheLarge));
        Assert.Empty(Misstated(EarningsStated + MidHeavyweights, TheMid));
        Assert.All([BounceStated, ItsFullRule(QualityRule.Name, "x"), "<p>Its settings: Breakout rule at a 126-day high</p>"], page => Assert.True(SiteSweep.StatesARule(page)));
        Assert.False(SiteSweep.StatesARule("<p>2 open trades</p>"));

        // A strategy no longer running on the index has nothing to be held to.
        Assert.Empty(Misstated(EarningsStated, TheLarge));
    }

    // The count beneath a strategy's plan covers every trade and order that names where it takes profit: Bounce on the S&P 400's eight at
    // the band and fifteen selling half first, on the S&P 500 three and nineteen at the multiple, and none with nothing of either.
    [Fact]
    public void TheCountUnderAPlanCoversEachTradeAndOrderSellingHalfFirst()
    {
        const string AtTheBand = "the band above, read on its night";
        const string AtTheMultiple = "2 times the risk: no band above on its night";
        const string HalfFirst = "half at $46.90, the stop on the rest then moved up to the buy; the rest at its time limit or its stop";

        static string? Said(params (int Count, string? Note)[] notes) => MarkRenderer.TakesProfitFrom([.. notes.SelectMany(one => Enumerable.Repeat(one.Note, one.Count))]);

        Assert.Equal("Of its trades and orders below, 8 take profit at the band above read on its night, and 15 sell half first. Each row says which.", Said((8, AtTheBand), (14, HalfFirst), (1, "half sold on 4 Dec at $122.00")));
        Assert.Equal("Of its trades and orders below, 3 take profit at the band above read on its night, and 19 at 2 times the risk, its night having read no band above. Each row says which.", Said((3, AtTheBand), (19, AtTheMultiple), (2, null)));
        Assert.Equal("Of its trades and orders below, 1 takes profit at 2 times the risk, its night having read no band above. Each row says which.", Said((1, AtTheMultiple)));
        Assert.Null(Said((4, HalfFirst), (1, null)));
    }

    // The line beneath a strategy's plan: the price paid moves the stop and a take-profit counted in the risk of every strategy but the
    // sector heavyweights, whose own were set from the close; their page saying otherwise is named, and another strategy's is not.
    [Fact]
    public void TheLineUnderAPlanSaysWhetherThePricePaidMovesItsStop()
    {
        const string Moves = "Until a stock is bought, its stop and any take-profit counted in times the risk are worked from the price it waits for. Once bought, they are worked again from the price it actually paid.";
        const string Stays = "Its stop and take-profit are worked from the close it was chosen at, so they are the same whatever price it pays.";

        Assert.All([SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, ImprovingRule.Name, QualityRule.Name], family => Assert.Equal(Moves, MarkRenderer.MeasuredWords(family)));
        Assert.Equal(Stays, MarkRenderer.MeasuredWords(HeavyweightRule.Name));

        Assert.Empty(Misstated(LargeHeavyweights + $"<p class=\"plan-foot\">{Stays}</p>" + QualityStated + $"<p class=\"plan-foot\">{Moves}</p>", TheLarge));
        Assert.Equal(
            ["Sector heavyweights on the S&P 500: its stop and its risk are measured from the close a stock was chosen at, and a card says: worked again from the price it actually paid"],
            Misstated(LargeHeavyweights + $"<p class=\"plan-foot\">{Moves}</p>" + QualityStated, TheLarge));
    }

    // A sector heavyweight's card stating its stop, its risk or its raised stop from the buy is named by each, and another strategy's
    // card beside it, measured from the price it paid, is not.
    [Fact]
    public void ASectorHeavyweightsCardMeasuringItsStopFromTheBuyIsNamed()
    {
        const string Stated =
            "<tr data-ticker=\"AMZN\" data-family=\"heavyweight\"><td>Sell if it closes below 241.79 2 typical daily moves under the close it was chosen at. Take profit on half at 324.56 3 times the risk from the close it was chosen at: $62.08 up for $20.69 down. Its stop moves up to the close it was chosen at, $262.48, once the first half sells.</td></tr>"
            + "<tr data-ticker=\"RAL\" data-family=\"heavyweight\"><td>No earlier high 1.5 times the risk or more above the close it was chosen at, so it aims for 1.5 times the risk: $10.31 up for $6.87 down.</td></tr>"
            + "<tr data-ticker=\"MU\" data-family=\"quality\"><td>4 typical daily moves under the buy. 3 times the risk: $787.31 up for $262.44 down. Its stop moves up to the buy, $713.55, once the first half sells.</td></tr>";

        Assert.True(SiteSweep.StatesARule(Stated));
        Assert.Empty(Misstated(Stated, TheLarge));
        Assert.Equal(
            [
                "2 typical daily moves under the buy",
                "3 times the risk: $59.61",
                "moves up to the buy, $264.95",
                "above the buy, so it aims",
            ],
            Misstated(
                Stated.Replace("2 typical daily moves under the close it was chosen at", "2 typical daily moves under the buy", StringComparison.Ordinal)
                    .Replace("3 times the risk from the close it was chosen at: $62.08", "3 times the risk: $59.61", StringComparison.Ordinal)
                    .Replace("moves up to the close it was chosen at, $262.48", "moves up to the buy, $264.95", StringComparison.Ordinal)
                    .Replace("above the close it was chosen at, so it aims", "above the buy, so it aims", StringComparison.Ordinal),
                TheLarge).Select(fault => fault.Replace("Sector heavyweights on the S&P 500: its stop and its risk are measured from the close a stock was chosen at, and a card says: ", string.Empty, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("pullback", TheLarge, "fall 1.13 typical", "fall 1.31 typical", "Bounce in an uptrend on the S&P 500: it waits 1.13 typical daily moves under its close, and its page says: Waits for the price to fall 1.31")]
    [InlineData("pullback", TheLarge, "fall 1.13 typical", "fall 11.13 typical", "Bounce in an uptrend on the S&P 500: it waits 1.13 typical daily moves under its close, and its page says: Waits for the price to fall 11.13")]
    [InlineData("pullback", TheLarge, "up to 20 trading days", "up to 5 trading days", "Bounce in an uptrend on the S&P 500: its order waits up to 20 days, and its page says: Waits")]
    [InlineData("pullback", TheLarge, "a close 4 typical", "a close 3 typical", "Bounce in an uptrend on the S&P 500: its stop is 4 typical daily moves under the price it paid, and its page says: At the next open after a close 3")]
    [InlineData("pullback", TheLarge, "2 times the risk", "3 times the risk", "Bounce in an uptrend on the S&P 500: its take-profit is 2 times the risk, and its page says: At the next open")]
    [InlineData("pullback", TheLarge, "At the next open after a close at the first", "Half at the next open after a close at the first", "Bounce in an uptrend on the S&P 500: it sells the whole at its take-profit, and its page says: Half")]
    [InlineData("breakout", TheLarge, ", after its daily ranges narrowed", "", "Breakout on the S&P 500: it needs its daily ranges to have narrowed, and its page says: A stock closes")]
    [InlineData("breakout", TheLarge, " as it stood the night it was picked, a price that does not move", "", "Breakout on the S&P 500: it waits at its 20-day average of the night it was picked, and its page says: Waits at its 20-day average, for")]
    [InlineData("breakout", TheLarge, "Half at the next", "At the next", "Breakout on the S&P 500: it sells half at its take-profit, and its page says: At the next open after a close 3")]
    [InlineData("drift", TheMid, "At the open the day after it is picked", "Waits up to 20 days, then buys", "Strong earnings on the S&P 400: it buys at the next open, and its page says: Waits up to 20 days")]
    [InlineData("drift", TheMid, "no more than 0.5 typical", "no more than 1 typical", "Strong earnings on the S&P 400: it buys no more than 0.5 typical daily moves above its close, and its page says: At the open")]
    [InlineData("heavyweight", TheLarge, "their sector's fund", "the average of their sector's stocks", "Sector heavyweights on the S&P 500: it compares a stock with its sector's fund, and its page says: The largest")]
    [InlineData("heavyweight", TheMid, "the average of their sector's stocks", "their sector's fund", "Sector heavyweights on the S&P 400: it compares a stock with its sector's other stocks, and its page says: The largest")]
    [InlineData("heavyweight", TheLarge, "under the close it was chosen at", "under the price it paid", "Sector heavyweights on the S&P 500: its stop is 2 typical daily moves under the close it was chosen at, and its page says: At the close")]
    [InlineData("heavyweight", TheLarge, "above the close it was chosen at", "above the price it paid", "Sector heavyweights on the S&P 500: its take-profit is 3 times the risk from the close it was chosen at, and its page says: Half")]
    [InlineData("heavyweight", TheMid, "At the close of a day that closes at the first", "Half at the close of a day that closes at the first", "Sector heavyweights on the S&P 400: it sells the whole at its take-profit, and its page says: Half")]
    [InlineData("quality", TheLarge, ", counted at that price and not at a higher close", "", "Quality at a fair price on the S&P 500: its half is counted at the take-profit price, and its page says: Half")]
    [InlineData("quality", TheLarge, "no more than 0.5 typical", "no more than 2 typical", "Quality at a fair price on the S&P 500: it buys no more than 0.5 typical daily moves above the close it was chosen at, and its page says: At the open")]
    public void EachSettingAPageStatesWronglyIsNamedWithWhatItsStrategyRunsWith(string family, string index, string stated, string planted, string found)
    {
        var page = family switch
        {
            SetupFamilies.Pullback => BounceStated,
            BreakoutRule.Name => BreakoutStated,
            DriftRule.Name => EarningsStated,
            QualityRule.Name => QualityStated,
            _ => index == TheLarge ? LargeHeavyweights : MidHeavyweights,
        };

        Assert.Contains(stated, page, StringComparison.Ordinal);
        Assert.StartsWith(found, Assert.Single(Misstated(page.Replace(stated, planted, StringComparison.Ordinal), index)), StringComparison.Ordinal);
    }

    // The sweep reads the strategies running off the register itself: Bounce registered to wait 0.84 typical daily moves under its close
    // for 5 days and to sell 4 under the price it paid. Its page stating 1.13 and 20 days is named by both on a page of the newest
    // night, and a page of an earlier night, which stated the settings of its own day, is held to none.
    [Fact]
    public async Task TheSweepNamesAPageStatingWhatItsRunningRegistrationDoesNotHold()
    {
        var settings = new Dictionary<string, double>(SwingFilterRule.ParametersOf(FilterSettings.Proposed), StringComparer.Ordinal);

        foreach (var (name, value) in PlanHook.ParametersOf(PlanPrices.Named("0.84 typical days under the close within 5 sessions, 4 typical days under the buy, the rule's sale")!))
        {
            settings[name] = value;
        }

        CandidateRow[] register = [new(1, "the live pullback rule of this case", SwingFilterRule.EvaluatorName, CandidateFamily.Registered, null, new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero), JsonSerializer.Serialize(settings))];
        var running = RunningRule.Of(register, new DateOnly(2026, 12, 29));

        Assert.Equal([(TheLarge, SetupFamilies.Pullback)], running.Select(rule => (rule.Index, rule.Family)));

        async Task<string[]> Swept(string html, bool newest, IReadOnlyList<RunningRule>? rules)
        {
            var (found, _) = await SiteSweep.CheckAsync(
                new SiteSweep.Drawn("/screens/paper/rule/pullback", TheLarge, string.Empty, 200, html, TimeSpan.FromSeconds(1), newest),
                new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal),
                _ => Task.FromResult<OrderStatusBook?>(null),
                rules: rules);

            return [.. found.Where(one => one.Kind == SiteSweepResult.States && one.Words.Contains("and its page says", StringComparison.Ordinal)).Select(one => one.Words.Split(", and its page says")[0])];
        }

        string[] both =
        [
            "Bounce in an uptrend on the S&P 500: it waits 0.84 typical daily moves under its close",
            "Bounce in an uptrend on the S&P 500: its order waits up to 5 days",
        ];

        Assert.Equal(both, await Swept(BounceStated, newest: true, running));
        Assert.Empty(await Swept(BounceStated.Replace("1.13", "0.84", StringComparison.Ordinal).Replace("20 trading days", "5 trading days", StringComparison.Ordinal), newest: true, running));
        Assert.Empty(await Swept(BounceStated, newest: false, running));
        Assert.Empty(await Swept(BounceStated, newest: true, null));
    }

    // The full rule on Plans as it stood for a Bounce trading a plan: its setup's own stop and target, and none of the four settings its
    // plan runs with; the same strategy's rule with its plan finds nothing, and a pick's card drops the stop the plan replaced.
    [Fact]
    public void AFullRuleAndAPicksCardStatingAStopItsPlanReplacedAreFound()
    {
        const string old = "A stock dips into a support band. Stop 0.5 to 4 typical days' moves below, target at the next band above and at least 2 times the risk.";
        const string plan = "A stock dips into a support band, room for 2 times the risk read from a stop 0.5 to 4 typical daily moves under the price. It waits up to 20 days for the price to fall 1.13 typical daily moves under its close, sells at a loss 4 typical daily moves under the price it paid and takes profit at the first price band above, or at 2 times the risk.";

        Assert.Equal(
            [
                "it waits 1.13 typical daily moves under its close",
                "its order waits up to 20 days",
                "its stop is 4 typical daily moves under the price it paid",
                "its full rule states \"Stop 0.5 to 4 typical days' moves below\"",
                "its full rule states \"target at the next band above and at least 2 times the risk\"",
            ],
            Misstated(ItsFullRule(SetupFamilies.Pullback, old), TheLarge).Select(one => one["Bounce in an uptrend on the S&P 500: ".Length..].Split(", ")[0]));
        Assert.Empty(Misstated(ItsFullRule(SetupFamilies.Pullback, plan), TheLarge));

        // A version its reader chose states its own rule, which the running one is not held to.
        Assert.Empty(Misstated(ItsFullRule(SetupFamilies.Pullback, old).Replace("data-variant=\"none\"", "data-variant=\"41\"", StringComparison.Ordinal), TheLarge));

        // A strategy buying inside its price range alone is not said to buy at any open.
        Assert.Equal(["Quality at a fair price on the S&P 500: it buys only inside its price range, and its full rule says: Bought at the next open"], Misstated(ItsFullRule(QualityRule.Name, "Bought at the next open: a company"), TheLarge));
        Assert.Empty(Misstated(ItsFullRule(QualityRule.Name, "Bought at the next open, inside its price range: a company"), TheLarge));

        const string card = "<small>Its settings: Breakout rule at a 126-day high, 1.5 times the volume, ranges at 0.85 and the stop 3 typical days' moves beneath, the profit step</small>";

        Assert.Equal(["Breakout on the S&P 500: a pick's card states \"stop 3 typical days' moves beneath\" among its settings, which the plan it trades by replaced"], Misstated(card, TheLarge));
        Assert.Empty(Misstated(card.Replace(" and the stop 3 typical days' moves beneath", string.Empty, StringComparison.Ordinal), TheLarge));
        Assert.Empty(Misstated(card, TheMid));
    }

    // The sentences the code writes of a rule in full, from the settings as a registration words them: a stop and a take-profit its plan
    // replaced go, the room a Bounce asks is read from its stop and not placed at it, and the plan stands in their place.
    [Fact]
    public void ARulesSettingsAreStatedAsItRunsThem()
    {
        var plan = new PlanCombination(PlanPoints.Average, 20, "2.5 typical days under the buy", PlanPoints.StagedSales).Halving(3).Words;
        var under = new PlanOrder(plan, PlanPoints.Average, 99, 20, "2.5 typical days under the buy", 90, null, 2, null, [], null, null, 63);

        Assert.Equal(plan, PlanPrices.Named(plan)?.Words);

        RuleChip[] breakout = [new("highSessions", "126-session high"), new("volumeMultiple", "volume 1.25 times"), new("stopMoves", "stop 3 moves"), new("largeBreadth", "market check on its own breadth at 40%, its own dial off"), new("hooks", "plan: " + plan)];

        Assert.Equal(["126-session high", "volume 1.25 times", "market check on its own breadth at 40%, its own dial off", "plan: " + plan], RuleSentences.AsRun(breakout).Select(chip => chip.Words));

        var full = RuleSentences.AsItRuns(breakout)!;

        Assert.StartsWith("Needs a close at a 126-day high; needs volume 1.25 times its usual; buys only while at least 40% of its own index's stocks close above their 200-day average. It waits up to 20 days at its 20-day average as it stood the night it was picked, a price that does not move, sells at a loss 2.5 typical daily moves under the price it paid and takes profit on half at 3 times the risk", full, StringComparison.Ordinal);
        Assert.EndsWith(" at each price band above, each trade paying the published spread, half at each end.", full, StringComparison.Ordinal);
        Assert.DoesNotContain("3 typical daily moves", full, StringComparison.Ordinal);
        Assert.Null(RuleSentences.AsItRuns(breakout[..^1]));

        RuleChip[] bounce = [new("dryUp", "volume under 1.5 times"), new("rewardToRisk", "2 times the risk"), new("stop", "stop 0.5 to 4 moves"), new("hooks", "plan: " + plan)];

        Assert.Equal(["volume under 1.5 times", "room for 2 times the risk", "room read from a stop 0.5 to 4 moves under"], RuleSentences.AsRun(bounce).SkipLast(1).Select(chip => chip.Words));
        Assert.StartsWith("Needs volume in the dip under 1.5 times its usual; needs room to rise at least 2 times the risk to the next price band above, read from a stop 0.5 to 4 typical daily moves under the price. It waits", RuleSentences.AsItRuns(bounce)!, StringComparison.Ordinal);

        Assert.Equal(
            "Bounce in an uptrend rule fresh within 8, 2 times the risk, read from a stop 0.5 to 4 moves under the price, the profit step",
            RuleSentences.WithoutReplaced("Bounce in an uptrend rule fresh within 8, 2 times the risk, the stop 0.5 to 4 moves, the profit step", under));
        Assert.Equal("Breakout rule, ranges at 1, the profit step", RuleSentences.WithoutReplaced("Breakout rule, ranges at 1 and the stop 3 typical moves beneath, the profit step", under));
        Assert.Equal("Breakout rule, ranges at 1 and the stop 3 typical moves beneath", RuleSentences.WithoutReplaced("Breakout rule, ranges at 1 and the stop 3 typical moves beneath", null));
    }

    // CHDN's Bounce trade of 10 Dec 2026 on the S&P 400, placed under its plan at the close of $94.21 and bought at $88.21 with its stop
    // at $79.88 and its take-profit at $100.71: 12.50 over 8.33 is 1.50 from the price it paid. From a close its plan never buys at it
    // would read 6.50 over 14.33, 0.45, which its card does not draw, and the report's own check passes on the one alone.
    [Fact]
    public void AHeldTradeUnderAPlanStatesItsRewardToRiskFromThePriceItPaidAlone()
    {
        var pick = new PickCell("CHDN", "Churchill Downs", new DateOnly(2026, 12, 10), "pullback", 88.21m, 79.88m, 100.71m, PickStatus.Open, 7, null, null, null, null, null, null, null,
            Family: "pullback", Setup: "Bounce in an uptrend", FilledOn: new DateOnly(2026, 12, 17), Cap: 63) { UnderPlan = true };
        var row = new DecisionCardRow("MID", new DateOnly(2026, 12, 10), "pullback", "CHDN", 1, 94.21m, 79.88m, 100.71m, "the pullback rule", "{}", "[]", null, Cap: 63,
            Hits: "{\"through\":\"2027-03-19\",\"reactions\":{\"count\":0,\"pastTheStop\":0},\"events\":[],\"pastTheTable\":[]}");
        var held = NameScreen.HeldOf(null, [pick], [row], [])!;
        var card = new MarkRenderer().HeldCard(held);

        Assert.Null(held.PlannedRewardToRisk);
        Assert.Contains("<dt>Reward to risk from the price it paid</dt><dd>1.50</dd>", card, StringComparison.Ordinal);
        Assert.DoesNotContain("planned at the close", card, StringComparison.Ordinal);
        Assert.DoesNotContain("0.45", card, StringComparison.Ordinal);
        Assert.Equal(ReportProof.Passed, VerdictOf(ReportProof.Evaluate("CHDN", card), "fill-against-plan"));

        // Both lines on one card is the old card, and none is a card that states neither.
        Assert.Equal(ReportProof.Failed, VerdictOf(ReportProof.Evaluate("CHDN", card.Replace("<dt>Status</dt>", "<dt>" + MarkRenderer.RewardAtTheClose + "</dt><dd>0.45</dd><dt>Status</dt>", StringComparison.Ordinal)), "fill-against-plan"));
        Assert.Equal(ReportProof.Failed, VerdictOf(ReportProof.Evaluate("CHDN", card.Replace("<dt>" + MarkRenderer.RewardFromThePricePaid + "</dt>", "<dt>Reward</dt>", StringComparison.Ordinal)), "fill-against-plan"));
    }
}
