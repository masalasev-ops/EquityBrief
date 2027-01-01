using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// Each thing the page of everything running says a strategy does, held to the settings the strategy runs with now, read here off its
// registration by their own names and never through the code that words them. A thing said that no setting is read for is a finding, so
// a new kind of test is held to its rule before it is taken at its word.
// see: Everything running lists each test as what its rule does and what the test does instead
public static partial class SiteSweep
{
    const int RunningStatementAssertions = 2;

    // The settings of a strategy as a statement is held to them.
    sealed record Stated(HeldRule Rule, double[] Said, string Words)
    {
        public double? At(params string[] keys) => keys.FirstOrDefault(Rule.Settings.ContainsKey) is { } key ? Rule.Settings[key] : null;

        // The way of selling of the older menu its settings state, none for its own.
        public ExitChoice? Way => ExitMenu.Of((int)(At(RuleHooks.ExitParameter) ?? 0));

        public bool On(string key) => At(key) == 1;

        public bool None(params string[] keys) => At(keys) is null or 0;

        public bool Is(int place, double? holds) => holds is { } value && place < Said.Length && Math.Abs(Said[place] - value) < 0.006;

        // A ceiling a registration states as off, at nought or past every reading.
        public bool Open(params string[] keys) => At(keys) is null or 0 or >= NoCeiling;

        public bool Any(string prefix) => Rule.Settings.Keys.Any(key => key.StartsWith(prefix, StringComparison.Ordinal));

        public double Shape => At(PlanHook.TakeProfitShapeParameter) ?? 0;

        public double Sale => At(PlanHook.SaleParameter) ?? 0;

        // The take-profit's multiple as the words name it, or none where the plan states none and the words name none.
        public bool Times(int place) => Is(place, At(PlanHook.TakeProfitParameter));

        public int? Cap => SetupFamilies.InPageOrder.FirstOrDefault(one => one.Name == Rule.Strategy)?.CapSessions;
    }

    // The place of each way of selling in the plan's own numbering.
    const double OwnSale = 0;
    const double FirstLevel = 1;
    const double EachLevel = 2;
    const double OnTime = 3;

    const string Waits = "Waits up to # DAYS ";

    static readonly (Regex Says, Func<Stated, bool> Holds)[] Statements =
    [
        .. new (string Says, Func<Stated, bool> Holds)[]
        {
            // How it chooses a stock.
            ("Stronger than half of the index", one => Share(one) is 50),
            ("Stronger than two thirds of the index", one => Share(one) is > 66.6 and < 67.05),
            ("Stronger than three quarters of the index", one => Share(one) is 75),
            ("Stronger than #% of the index", one => one.Is(0, Share(one))),
            ("A dip of # to # MOVES", one => one.Is(0, one.At("depthLow")) && one.Is(1, one.At("depthHigh"))),
            ("Volume in the dip under # times usual", one => one.Is(0, one.At("dryUpCeiling", "dryUp"))),
            ("Turns back up within # DAYS", one => one.Is(0, one.At("arrivalSessions", "freshness"))),
            ("Skips a stock with earnings within # DAYS", one => one.Is(0, one.At("earningsWindowSessions"))),
            ("Room to rise at least # times the risk(?:, up to the next price level)?", one => one.Is(0, one.At("rewardToRiskFloor", "rewardToRisk"))),
            ("Reads the room to rise up to the next price level", one => one.None(RuleHooks.RewardTradedParameter)),
            ("A stop up to # MOVES away", one => one.Is(0, one.At("stopHigh"))),
            ("A stop # to # MOVES away", one => one.Is(0, one.At("stopLow")) && one.Is(1, one.At("stopHigh"))),
            ("A support level that is strong enough", one => one.At("band") > 0),
            ("A support level of any strength", one => one.None("band")),
            ("Skips a company whose SEC filings show its business getting worse", one => one.On("skipDeteriorating")),
            ("Analysts must be raising their estimates", one => one.On("raisedEstimates")),
            ("Highest close in (?:a year|about 6 months|about 3 months|about a month|# DAYS)", one => Spanned(one, one.At("highSessions"))),
            ("Volume at least # times usual", one => one.Is(0, one.At("volumeMultiple"))),
            ("Daily ranges at most # of usual before the new high", one => one.Is(0, one.At("rangeCeiling"))),
            ("Takes any daily ranges(?: before the new high)?", one => one.Open("rangeCeiling")),
            ("Within # DAYS of the report", one => one.Is(0, one.At("windowSessions")) || one.Is(0, one.At("wideWindow"))),
            ("Up at least half a normal day's move on the report day", one => one.At("reactionMoves") is 0.5),
            ("Up at least a normal day's move on the report day", one => one.At("reactionMoves") is 1),
            ("Up at least # MOVES on the report day", one => one.Is(0, one.At("reactionMoves"))),
            ("Companies of its industry must have beaten their estimates first", one => one.On("peers")),
            ("Waits for the first lower close after the report", one => one.On("entry")),
            ("Doesn't wait for a lower close", one => !one.On("entry")),
            ("Sales must be above the same quarter a year before", one => one.On("revenueGrew")),
            ("Needs earnings above the estimate", one => one.None("readingVersion")),
            ("Also needs the results release to read better than expected, with the outlook not cut", one => !one.None("readingVersion")),
            ("The # largest companies of each sector", one => one.Is(0, one.At("largest"))),
            ("Every company in the sector", one => one.Open("largest")),
            ("Strength over 12 months, leaving out the last", one => one.On("twelveOne")),
            ("Strength over (?:a year|6 months|3 months|a month|# DAYS)", one => !one.On("twelveOne") && Spanned(one, one.At("lookBack"))),
            ("# stocks? a sector", one => one.Is(0, one.At("leaders"))),
            ("Only the # strongest sectors, the top 1 in # of each", one => one.Is(0, one.At("leaderSectors")) && one.Is(1, one.At("leaderShareOf"))),
            ("Buys in any sector", one => one.None("leaderSectors")),
            ("Must beat its sector's fund", one => one.On("fundReturn")),
            ("Must beat the sector's other companies", one => !one.On("fundReturn")),
            ("The stock must usually move at least as much as the market", one => one.On("highBeta")),
            ("Needs a profit and its interest covered", one => one.At("quality") is 2),
            ("Needs a profit", one => (one.At("quality") ?? 1) is 1),
            ("Doesn't look at profits", one => one.At("quality") is 0),
            ("Needs a quality score of # out of 9", one => one.Is(0, one.At("floor"))),
            ("Any price", one => one.At("valuation") is 0),
            ("Price no higher than its own usual", one => one.At("valuation") is 1),
            ("In the cheapest third of its own range", one => one.At("valuation") is 2),
            ("Doesn't look at the price trend", one => !one.On("trend")),
            ("Needs the price above its 200-day average", one => one.On("trend")),
            ("Buys at a perfect score, 9 out of 9", one => one.At("buy") is 9),
            ("Buys at a score of # out of 9", one => one.Is(0, one.At("buy"))),
            ("Doesn't need one", one => !one.On("flag")),
            ("A good results release must come before the filing", one => one.On("flag")),
            ("Doesn't look at the last score", one => !one.On("rise")),
            ("The score must have risen", one => one.On("rise")),
            ("Doesn't look at sales growth", one => !one.On("faster")),
            ("Sales growth must be speeding up", one => one.On("faster")),
            ("Also needs .+ at or above .+", one => Sign(one, RuleHooks.AboveSuffix)),
            ("Also needs .+ at or under .+", one => Sign(one, RuleHooks.BelowSuffix)),

            // The market it buys in.
            ("Buys in any market", one => MarketOff(one) && one.None("indexAverageSessions", "vixLookbackSessions")),
            ("Buys only while #% of the index's stocks are above their 200-day average", one => !MarketOff(one) && !one.On("largeBreadth") && one.Is(0, Breadth(one))),
            ("Buys only while #% of the S&P 500's stocks are above their 200-day average", one => !MarketOff(one) && (one.On("largeBreadth") || one.Rule.Index == Universes.Large.Code) && one.Is(0, Breadth(one))),
            ("Buys only while the index is above its #-day average", one => one.Is(0, one.At("indexAverageSessions"))),
            ("Buys only while market nervousness is falling", one => !one.None("vixLookbackSessions")),
            ("Up to 5 stocks in a good market", one => !one.None(RuleHooks.ExposureParameter)),
            ("2 in a middling one, at half the shares", one => !one.None(RuleHooks.ExposureParameter)),
            ("None in a bad one", one => !one.None(RuleHooks.ExposureParameter)),

            // How many it buys or holds, and which first.
            ("At most # stocks a night", one => one.Is(0, one.At(RuleHooks.PerNightParameter) ?? (one.None("bestOf") ? SetupFamilies.ListedANight : one.At("bestOf")))),
            ("Holds up to # stocks", one => one.Is(0, one.At(BookHook.HoldsParameter, "book"))),
            ("Holds its strategy's own number of stocks", one => one.None(BookHook.HoldsParameter)),
            ("Chooses its stocks every week", one => one.On("weekly")),
            ("Chooses its stocks once a month", one => !one.On("weekly") && one.None(BookHook.ReshuffleParameter)),
            ("Chooses its stocks every # DAYS", one => one.Is(0, one.At(BookHook.ReshuffleParameter))),
            ("Buys (?:what passes its own checks, )?in its own ranking", one => Ranked(one) == "own"),
            ("Buys first what similar past cases did best with", one => Ranked(one) == "cases"),
            ("Buys first what a learned score likes best", one => Ranked(one) == "score"),
            ("Ranks every stock of the index by readings of its own", one => one.Any(BookHook.RankPrefix)),

            // How it buys.
            ("Buys at the next open", one => Entry(one) == PlanHook.NextOpen && one.None(PlanHook.RangeCeilingParameter)),
            ("Buys at the next open only inside a price range", one => InRange(one)),
            ("Buys on its first lower close within # days", one => Entry(one) == PlanHook.FirstPullback && one.Is(0, one.At(PlanHook.WindowParameter))),
            (Waits + "at the 20-day average", one => Entry(one) == PlanHook.Average && Window(one)),
            (Waits + "at the first support level", one => Entry(one) == 1 && Window(one)),
            (Waits + "at the second support level", one => Entry(one) == 2 && Window(one)),
            (Waits + "at the third support level", one => Entry(one) == 3 && Window(one)),
            (Waits + "for a further dip of # MOVES", one => Dip(one)),
            (Waits + "for a further dip of # MOVES, with a wide stop", one => Dip(one) && one.At(PlanHook.StopParameter) >= 2),
            ("Doesn't buy if it opens more than # MOVES below", one => one.None(PlanHook.RangeCeilingParameter) && one.Is(0, one.At(PlanHook.RangeFloorParameter))),
            ("Buys however far below its price it opens", one => one.None(PlanHook.RangeFloorParameter)),

            // How it sells.
            (Waits + "for a further dip of # MOVES, then sells the morning after a close at its target", one => Dip(one) && one.None(RuleHooks.ExitParameter)),
            ("Buys inside a price range, then sells the morning after a close at its target", one => InRange(one) && one.None(RuleHooks.ExitParameter)),
            ("Buys at the next open, then sells the morning after a close at its target", one => Entry(one) == PlanHook.NextOpen && one.None(RuleHooks.ExitParameter)),
            ("(?:Waits for the day to close at its target, then sells the next morning|Sells by its own stop and take-profit)", one => one.None(RuleHooks.ExitParameter)),
            ("Buys at the next open, with its own stop and take-profit", one => !one.Any("plan_")),
            ("Needs # times the risk on the plan it really trades", one => one.Is(0, one.At(RuleHooks.RewardTradedParameter))),
            ("Sells as soon as the price touches the target during the day", one => one.Way is { Kind: ExitKind.Standing }),
            ("Moves its stop up to the price paid once it is up # times the risk", one => one.Way is { Kind: ExitKind.BreakEven } way && one.Is(0, way.K)),
            ("Its stop follows # MOVES under the highest close, with no target", one => one.Way is { Kind: ExitKind.Trail, J: 0 } way && one.Is(0, way.K)),
            ("Its stop follows # MOVES under the highest close once it is up # times the risk, with no target", one => one.Way is { Kind: ExitKind.Trail, J: > 0 } way && one.Is(0, way.K) && one.Is(1, way.J)),
            ("Sells at # times the risk", one => one.Way is { Kind: ExitKind.Target } way && one.Is(0, way.K)),
            ("Sells after # DAYS unless it is above the price paid", one => one.Way is { Kind: ExitKind.Time, X: 0 } way && one.Is(0, way.N)),
            ("Sells after # DAYS unless it is up # times the risk", one => one.Way is { Kind: ExitKind.Time, X: > 0 } way && one.Is(0, way.N) && one.Is(1, way.X)),
            ("Sells after # DAYS, whatever it made", one => one.Way is { Kind: ExitKind.TimeStop } way && one.Is(0, way.N)),
            ("Sells half once it is up # times the risk, and moves the stop on the rest up to the price paid", one => one.Way is { Kind: ExitKind.HalfBreakEven } way && one.Is(0, way.K)),
            ("Sells half at its target, and the stop on the rest follows # MOVES under the highest close", one => one.Way is { Kind: ExitKind.HalfTarget } way && one.Is(0, way.K)),
            ("Its stop is # MOVES under the price paid", one => one.At(PlanHook.StopParameter) > 0 && one.Is(0, one.At(PlanHook.StopParameter))),
            ("Its stop is just under the level it bought at", one => one.At(PlanHook.StopParameter) == PlanHook.ZoneStop),
            ("Its stop is just under its support level or # MOVES under the price paid, whichever is nearer", one => one.At(PlanHook.StopParameter) == PlanHook.NearerStop && one.Is(0, PlanPoints.NearerDays)),
            ("Its stop is an older one", one => one.None(PlanHook.StopParameter)),
            ("Its stop and target stand on an older ladder of price levels", one => one.At("trade") is 0),
            ("Its stop and target stand at the nearest price levels", one => one.At("trade") is 1),
            ("Its stop and target stand clear of an ordinary day's move", one => one.At("trade") is 2),
            ("Stop # MOVES under the price", one => one.Is(0, one.At("stopMoves"))),
            ("A stop at least # MOVES away", one => one.Is(0, one.At("stopFloorMoves", "stopFloor"))),
            ("No smallest distance for its stop", one => one.None("stopFloorMoves", "stopFloor")),
            ("At # times the risk at most", one => one.Is(0, one.At("targetRiskMultiple", "targetMultiple"))),
            ("Takes no profit, and holds to its time limit", one => one.Sale == OnTime && one.None(PlanHook.TakeProfitParameter)),
            ("Sells it all at the first price level", one => SoldWhole(one,FirstLevel, 0) && one.None(PlanHook.TakeProfitParameter)),
            ("Sells it all at the next price level|Sells it all at its older sale", one => SoldWhole(one,OwnSale, 0) && one.None(PlanHook.TakeProfitParameter)),
            ("Sells a part at each price level", one => SoldWhole(one,EachLevel, 0) && one.None(PlanHook.TakeProfitParameter)),
            ("Sells it all at # times the risk", one => SoldWhole(one,OnTime, PlanHook.AtTheRisk) && one.Times(0)),
            ("Sells it all at # times the risk or more", one => SoldWhole(one,OnTime, PlanHook.Beyond) && one.Times(0)),
            ("Sells it all at the first price level, or at # times the risk where there is none", one => SoldWhole(one,FirstLevel, PlanHook.AtTheRisk) && one.Times(0)),
            ("Sells it all at the first price level, or at # times the risk or more where there is none", one => SoldWhole(one,FirstLevel, PlanHook.Beyond) && one.Times(0)),
            ("Sells it all at (?:the next price level|its older sale), or at # times the risk where there is none", one => SoldWhole(one,OwnSale, PlanHook.AtTheRisk) && one.Times(0)),
            ("Sells it all at (?:the next price level|its older sale), or at # times the risk or more where there is none", one => SoldWhole(one,OwnSale, PlanHook.Beyond) && one.Times(0)),
            ("Sells a part at each price level, or at # times the risk where there is none", one => SoldWhole(one,EachLevel, PlanHook.AtTheRisk) && one.Times(0)),
            ("Sells a part at each price level, or at # times the risk or more where there is none", one => SoldWhole(one,EachLevel, PlanHook.Beyond) && one.Times(0)),
            ("Sells half at # times the risk, the rest at the first price level", one => Halved(one, FirstLevel)),
            ("Sells half at # times the risk, the rest at (?:the next price level|its older sale)", one => Halved(one, OwnSale)),
            ("Sells half at # times the risk, the rest a part at each price level", one => Halved(one, EachLevel)),
            ("Sells half at # times the risk, the rest at its time limit", one => Halved(one, OnTime)),
            ("Sells what is left after # DAYS", one => one.Is(0, one.None(PlanHook.SessionsParameter) ? one.Cap : one.At(PlanHook.SessionsParameter))),
            ("Sells after # DAYS at most", one => one.Is(0, one.At(RuleHooks.TimeLimitParameter) ?? (one.Rule.Strategy == ImprovingRule.Name ? one.At("limit") : one.Cap))),
            ("Sells when its score falls under #", one => one.Is(0, one.At("hold"))),
            ("Sells at the monthly check when it no longer leads", one => one.On("soldOnLeading") && !one.On("soldUnderAverage")),
            ("Sells at a close under its 200-day average", one => one.On("soldUnderAverage") && !one.On("soldOnLeading")),
            ("Sells when it loses the lead or closes under its 200-day average", one => one.On("soldUnderAverage") && one.On("soldOnLeading")),
            ("Checks for sales once a month", one => !one.On("sale")),
            ("Also sells when a new filing lowers the score", one => one.On("sale")),
            ("Its strategy's own stop and take-profit", one => one.None(BookHook.StopParameter)),
            ("Stop # MOVES under, sold at # times the risk", one => one.Is(0, one.At(BookHook.StopParameter)) && one.Is(1, one.At(BookHook.TakeProfitParameter)) && !one.On(BookHook.HalfParameter)),
            ("Stop # MOVES under, half sold at # times the risk", one => one.Is(0, one.At(BookHook.StopParameter)) && one.Is(1, one.At(BookHook.TakeProfitParameter)) && one.On(BookHook.HalfParameter)),

            // A test whose rule came to run at the test's own settings.
            ("Its own settings", _ => true),
        }.Select(one => (new Regex("^(?:" + one.Says.Replace("#", "(?<said>[0-9]+(?:\\.[0-9]+)?)", StringComparison.Ordinal).Replace("MOVES", "normal day(?:'s move|s' moves)", StringComparison.Ordinal).Replace("DAYS", "(?:trading )?days?", StringComparison.Ordinal) + ")$", RegexOptions.CultureInvariant), one.Holds)),
    ];

    static double Entry(Stated one) => one.At(PlanHook.EntryParameter) ?? PlanHook.NextOpen;

    static bool Window(Stated one) => one.Is(0, one.At(PlanHook.WindowParameter));

    static bool InRange(Stated one) => Entry(one) == PlanHook.NextOpen && !one.None(PlanHook.RangeCeilingParameter);

    // The distance is drawn to one figure past the point.
    static bool Dip(Stated one) => Entry(one) == PlanHook.Distance && Window(one) && one.At(PlanHook.DistanceParameter) is { } moves && one.Is(1, Math.Round(moves, 1));

    static bool SoldWhole(Stated one, double sale, double shape) => one.Sale == sale && (one.Shape == shape || (shape == PlanHook.AtTheRisk && one.Shape == 0 && !one.None(PlanHook.TakeProfitParameter)));

    // One more reading a setup must stand at, by its name and at its level, a level below nought among them.
    static bool Sign(Stated one, string side) =>
        one.Rule.Settings.Any(setting => setting.Key.StartsWith(RuleHooks.AlsoPrefix, StringComparison.Ordinal)
            && setting.Key.EndsWith(side, StringComparison.Ordinal)
            && one.Words.Contains(Core.Ledger.ReadingNames.Of(setting.Key[RuleHooks.AlsoPrefix.Length..^side.Length]), StringComparison.Ordinal)
            && one.Words.EndsWith(" " + setting.Value.ToString("0.####", CultureInfo.InvariantCulture), StringComparison.Ordinal));

    static bool Halved(Stated one, double sale) => one.Sale == sale && one.Shape is PlanHook.OnHalf && one.Times(0);

    static double? Share(Stated one) => one.At("strengthFloor", "strength") * 100;

    // The market check left off, by the setting its index states it in; a strategy with neither setting reads none.
    static bool MarketOff(Stated one) =>
        one.At("marketGate") is 0 || one.At("largeBreadth") is Core.Candidates.IndexRuleCandidate.NoMarketCheck || (one.At("breadthFloor") is null && one.None("market"));

    static double? Breadth(Stated one) => (one.At("breadthFloor") is > 0 and var floor ? floor : one.At("market")) * 100;

    static string Ranked(Stated one) =>
        one.At(RuleHooks.RankingParameter) == RuleHooks.RankingByExpected || one.On(RuleHooks.ExpectedOrderParameter) ? "cases"
        : one.At(RuleHooks.RankingParameter) == RuleHooks.RankingByScore || one.Any(RuleHooks.ScorePrefix) ? "score"
        : one.Any(BookHook.RankPrefix) ? "readings"
        : "own";

    // A stretch of trading days in the months the words name it by.
    static bool Spanned(Stated one, double? sessions) =>
        one.Words.EndsWith("a year", StringComparison.Ordinal) ? sessions >= 250
        : one.Words.EndsWith("6 months", StringComparison.Ordinal) ? sessions is 126
        : one.Words.EndsWith("3 months", StringComparison.Ordinal) ? sessions is 63
        : one.Words.EndsWith("a month", StringComparison.Ordinal) ? sessions is 21
        : one.Is(0, sessions);

    // What the AI stock picker does, held to what the version it runs was made from.
    static readonly (string Says, Func<string?, bool> Holds)[] PickerStatements =
    [
        ("The AI reads each stock's facts and chooses", _ => true),
        ("Can pick a stock it already holds", from => from != PickerVersions.FromHeldDropped),
        ("Leaves out the stocks it holds", from => from == PickerVersions.FromHeldDropped),
        ("Reads the facts about each stock", from => from is not (PickerVersions.FromPastCases or PickerVersions.FromLessons)),
        ("Reads the facts about each stock and how similar past cases ended", from => from == PickerVersions.FromPastCases),
        ("Reads the facts about each stock, how similar past cases ended and its own lessons", from => from == PickerVersions.FromLessons),
        ("The AI marks the stocks worth buying", from => from != PickerVersions.FromRule),
        ("A rule it wrote marks the stocks worth buying", from => from == PickerVersions.FromRule),
    ];

    // Whether the settings a strategy runs with say what the words do; none where no setting is read for them.
    public static bool? RunningHolds(HeldRule rule, string said)
    {
        foreach (var (says, holds) in Statements)
        {
            if (says.Match(said) is { Success: true } match)
            {
                return holds(new Stated(rule, [.. match.Groups["said"].Captures.Select(one => double.Parse(one.Value, CultureInfo.InvariantCulture))], said));
            }
        }

        return null;
    }

    const string NotChecked = "Doesn't check this";

    public static IEnumerable<string> RunningStatements(string html, RunningHeld held)
    {
        if (RunningMark().Match(html) is not { Success: true } page)
        {
            yield break;
        }

        foreach (Match row in RunningSides().Matches(html))
        {
            var (strategy, index) = row.Groups["waits"].Success && WebUtility.HtmlDecode(row.Groups["waits"].Value).Split(' ') is [var waits, var on] ? (waits, on) : (page.Groups["of"].Value, page.Groups["index"].Value);
            var where = $"{RunningNamed(strategy)} on the {NameOfIndex(index)}";
            var (does, instead) = (Said(row.Groups["rule"].Value), Said(row.Groups["test"].Value));

            if (strategy == EverythingRunning.Picker)
            {
                var runs = held.Pickers.FirstOrDefault(one => one.Index == index)?.RunsFrom;

                foreach (var said in does.Where(said => PickerStatements.FirstOrDefault(one => one.Says == said) is not { Holds: { } holds } || !holds(runs)))
                {
                    yield return $"it says {where} does this: \"{said}\", and the version running is {(runs is null ? "the first" : "the one made from: " + runs)}";
                }

                continue;
            }

            if (held.Rules.FirstOrDefault(one => one.Strategy == strategy && one.Index == index) is not { } rule)
            {
                yield return $"it says what {where} does, and it does not run";

                continue;
            }

            foreach (var said in does)
            {
                // What the strategy leaves out is what the test asks for, so none of what the test asks may hold of the strategy.
                if (said == NotChecked)
                {
                    foreach (var asked in instead.Where(one => RunningHolds(rule, one) == true))
                    {
                        yield return $"it says {where} checks nothing where its test asks \"{asked}\", and the settings it runs with ask it";
                    }

                    continue;
                }

                if (RunningHolds(rule, said) is not { } holds)
                {
                    yield return $"it says {where} does this: \"{said}\", and the check reads no setting for it";
                }
                else if (!holds)
                {
                    yield return $"it says {where} does this: \"{said}\", and the settings it runs with say otherwise";
                }
            }
        }

        static IReadOnlyList<string> Said(string cell) =>
            RunningEach().Matches(cell) is { Count: > 0 } each ? [.. each.Select(one => Plain(one.Groups["said"].Value))] : [Plain(cell)];
    }

    // A waiting test's row is marked by its strategy and its index, and a waiting idea's by its own number with those two beside it.
    [GeneratedRegex("<tr data-running-(?:test=\"[^\"]*\"|waits=\"(?<waits>[^\"]*)\"(?: data-idea-of=\"(?<waits>[^\"]*)\")?)[^>]*>.*?<td[^>]*\\bdata-rule-does>(?<rule>.*?)</td><td[^>]*\\bdata-test-does>(?<test>.*?)</td>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex RunningSides();

    [GeneratedRegex("<(?<tag>span|div)>(?<said>.*?)</\\k<tag>>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex RunningEach();
}
