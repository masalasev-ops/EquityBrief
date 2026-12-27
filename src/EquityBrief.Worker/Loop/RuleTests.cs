using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Loop;

// One rule the monthly per-rule test reads on an index: its family, its name as the register holds it or the provisional
// rule's, whether it is the live rule, the provisional one or a variant, its words, its unit, the sessions a block of its
// waits, and its trades or its book's months over the whole history as its walk gave them, or why the history cannot
// walk it; from 21.1 a tone variant carries its opposite's walk beside its own.
public sealed record RuleUnderTest(
    string Family,
    string Rule,
    string Standing,
    string Words,
    string Unit,
    int Cap,
    IReadOnlyList<(int Entry, double? Edge)>? Trades = null,
    IReadOnlyList<(int Opens, double? Edge)>? Months = null,
    string? Why = null,
    ToneSides? Tone = null,
    IReadOnlyList<(int Entry, double? Edge)>? OpenFloor = null,
    int Skipped = 0,
    IReadOnlyList<(int Entry, double? Edge)>? Expected = null,
    IReadOnlyList<(int Entry, double? Edge)>? Ranking = null,
    string? RankingWords = null,
    IReadOnlyList<(int Entry, double? Edge)>? Exposure = null,
    double? ExposureFloor = null,
    IReadOnlyList<(int Opens, double? Edge)>? Unflagged = null)
{
    public bool Book => Unit == LoopProcedures.Points;

    // From 21.14 whether the rule's own walk reads the graded exposure as its registration states it.
    public bool Graded { get; init; }

    // From 21.18 the rule's walk under the target standing as a sell order, walked beside it unregistered where its family
    // on the index registers none; none elsewhere.
    public IReadOnlyList<(int Entry, double? Edge)>? StandingTarget { get; init; }

    // From 23.10's second part the walks beside a live rule its family has no room or no word to register, each named by what
    // it changes, unregistered and written nowhere; none elsewhere.
    public IReadOnlyList<(string Words, IReadOnlyList<(int Entry, double? Edge)> Units)>? Beside { get; init; }

    // From the operator's order of 2026-11-14 a live book's walks beside it at each stop and take-profit the test states, its
    // months the unit, unregistered and written nowhere; none for any other rule.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    public IReadOnlyList<(string Words, IReadOnlyList<(int Opens, double? Edge)> Months)>? BookBeside { get; init; }
}

// From the operator's order of 2026-11-14 the nine stops and take-profits a book is walked at beside its live rule, each in
// words, the moves of its stop under the buy and the multiple of its risk.
public static class BookStops
{
    public static IReadOnlyList<(double Moves, double Multiple)> Grid { get; } =
        [.. from moves in Core.Loop.TakeProfit.StopMoves from multiple in Core.Loop.TakeProfit.Multiples select (moves, multiple)];

    public static string Words((double Moves, double Multiple) stops) =>
        FormattableString.Invariant($"a stop {stops.Moves:0.##} typical days under the buy and taking profit at {stops.Multiple:0.##} times the risk");

    // On the operator's ruling of 2026-11-14 on the books, item 3, the same with half sold at the take-profit, the stop on the
    // other half then moved up to the buy.
    public static string HalfWords((double Moves, double Multiple) stops) =>
        FormattableString.Invariant($"a stop {stops.Moves:0.##} typical days under the buy and {Core.Families.RuleWording.TakeProfit.TakingHalf(stops.Multiple)}");

    // On the operator's answer of 2026-11-14 on the tables the two full take-profits walked beside today's.
    public static string AtRiskWords((double Moves, double Multiple) stops) =>
        FormattableString.Invariant($"a stop {stops.Moves:0.##} typical days under the buy and {Core.Families.RuleWording.TakeProfit.TakingAtRisk(stops.Multiple)}");

    public static string BeyondWords((double Moves, double Multiple) stops) =>
        FormattableString.Invariant($"a stop {stops.Moves:0.##} typical days under the buy and {Core.Families.RuleWording.TakeProfit.TakingBeyond(stops.Multiple)}");

    // On the operator's answer of 2026-11-14 on the tables the exit a heavyweights book holding no month before its judged years
    // takes: a stop 3 typical days under the buy and the take-profit at 2 times the risk alone.
    public static (double Moves, double Multiple) Middle { get; } = (Core.Loop.TakeProfit.MiddleStopMoves, Core.Loop.TakeProfit.MiddleMultiple);

    // On the operator's ruling of 2026-11-15 on the shapes the exits a book chooses among: the full take-profit at the multiple of
    // the risk alone, the full one at the first price it turned down at that far above the buy or more, and the half; today's
    // full take-profit, the nearest price above the buy it turned down at, is walked as a reference and never chosen.
    public static IReadOnlyList<(bool Half, Core.Loop.TakeProfitPlacing Placing, Func<(double Moves, double Multiple), string> Words)> Choosable { get; } =
    [
        (false, Core.Loop.TakeProfitPlacing.Risk, AtRiskWords),
        (false, Core.Loop.TakeProfitPlacing.Beyond, BeyondWords),
        (true, Core.Loop.TakeProfitPlacing.Turned, HalfWords),
    ];

    // The words of the exit a book trades.
    public static string WordsOf(Core.Loop.BookExit exit) =>
        exit.Half ? HalfWords((exit.Moves, exit.Multiple))
        : exit.Placing == Core.Loop.TakeProfitPlacing.Risk ? AtRiskWords((exit.Moves, exit.Multiple))
        : exit.Placing == Core.Loop.TakeProfitPlacing.Beyond ? BeyondWords((exit.Moves, exit.Multiple))
        : Words((exit.Moves, exit.Multiple));

    // Whether an exit's words name today's full take-profit at a stop of the grid, which no book chooses.
    public static bool IsTodaysFull(string words) => Grid.Any(stops => Words(stops) == words);

    // A live book's walks at each exit it chooses among, from a book walked at a stop, a take-profit and its shape.
    public static IReadOnlyList<(string Words, IReadOnlyList<(int Opens, double? Edge)> Months)> Beside(Func<(double Moves, double Multiple), bool, Core.Loop.TakeProfitPlacing, IReadOnlyList<(int Opens, double? Edge)>> walked) =>
        [.. Choosable.SelectMany(shape => Grid.Select(stops => (shape.Words(stops), walked(stops, shape.Half, shape.Placing))))];
}

// From 23.10's second part what each walk beside the S&P 500 pullback's live rule changes, as the run prints it.
public static class PullbackBesideWords
{
    public const string TodaysPlan = "today's plan, bought at the next open at its own stop and sale";

    public const string StandingTarget = "its target standing as a sell order, on today's plan";

    public const string TightStop = "the tight-stop skip, a listing whose stop stands within one typical move of its buy not listed, on today's plan";

    public static string Exposure(double floor) =>
        FormattableString.Invariant($"its exposure graded at the breadth floor {floor:0.00}, its market check open, on today's plan");

    public static string StrengthWidened(double floor) =>
        FormattableString.Invariant($"the uptrend's strength floor at {floor:0.00}, widened");

    public static string ArrivalWidened(int sessions) =>
        FormattableString.Invariant($"the turn up within {sessions} sessions, widened");
}

// From 23.10's second part what each walk beside a live drift or the S&P 600's pullback changes, as the run prints it.
public static class DriftConditionWords
{
    public const string Volume = "the reaction's volume over 3 times its 50-day mean, a condition";

    public const string Gap = "a gap up over a typical day, a condition";

    public const string Stretch = "the close 2 to 4 typical days over its 20-day average, a condition";

    public const string LargestGain = "the reaction the largest one-day gain of the past year, a condition";

    public const string StretchOver = "the close over 4 typical days above its 20-day average, a condition";

    public const string SalesCheck = "the sales check, the newest quarter first filed selling more than the same quarter a year before";

    public const string TightStop = "the tight-stop skip, a pick whose stop stands within one typical move of its buy not bought, on today's plan";

    public const string TightStopPullback = "the tight-stop skip, its stop at least one typical move under its buy, on the plan its search walks";
}

// From 21.1 a tone variant's walk and its opposite's over the same history, each trade by the session it was listed on,
// with the reading version and the local model's cutoff it states, for the figures the run prints on each side of the
// cutoff's year; the opposite is walked unregistered and written nowhere.
// see: Every registered rule is walked by the per-rule test at what it reads, and one the history cannot walk names what judges it instead
public sealed record ToneSides(long Version, DateOnly? Cutoff, IReadOnlyList<(int Entry, double? Edge)> Variant, IReadOnlyList<(int Entry, double? Edge)> Opposite);

// From 21.1 the sweeps' own readings of an index's history the per-rule test walks a registered rule through where it
// states a level the extended grid's walk does not read: the breakout's and the drift's at each stop floor a drift rule
// states, and the pullback's search's, each read once a run and only where a rule standing on the index needs it, the
// pullback's charged its round trip once.
// see: Every registered rule is walked by the per-rule test at what it reads, and one the history cannot walk names what judges it instead
public sealed record OwnReads(
    IReadOnlyDictionary<(string Family, double StopFloor), IndexSweepRunner.OwnSwingRead> Swings,
    IndexSweepRunner.OwnPullbackRead? Pullback)
{
    public static OwnReads None { get; } = new(new Dictionary<(string Family, double StopFloor), IndexSweepRunner.OwnSwingRead>(), null);
}

// One rule's verdict: what it was read against, its evidence over the test years and the four parts of its verdict, none
// for a rule the history cannot walk, which carries why.
public sealed record RuleTested(RuleUnderTest Rule, string Against, LoopEvidence? Evidence, LoopVerdict? Verdict, string? Why)
{
    public bool Passed => Why is null && Verdict is { Passes: true };

    // From 23.2 the year its verdict was judged from where it reads a release reading, none where every test year counted.
    public int? JudgedFrom { get; init; }

    // How many trades the rule it was read against and it left out over the years its verdict was judged on, none where it
    // was not judged.
    // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
    public LeftOutCounts? LeftOut { get; init; }

    // From the 23.7 correction over the long history the second line beside its verdict against the benchmark: its trades
    // less its index's own fund held over each trade's sessions, a trade on average, and how many; none where its walk hands
    // no trade's last session.
    // see: Every result over the long history is judged against the benchmark as ruled, with its index's own fund held over the same sessions as a second line
    public int? FundUnits { get; init; }

    public double? FundEdge { get; init; }
}

// What the per-rule test walks an index's rules over: the history as it stood, the register's rules standing when the
// run began, the setting an approval stored for each family, the market series, the heavyweights' history laid out, none
// for a walk of no book, the ledger's readings, the stored trees, the S&P 500's open filter version with its history, the progress line, the
// pullback's candidates where they were read already, from 20.8 the release readings the drift's tone variant reads, from
// 22.11 Quality at a fair price's history laid out where a freeze stands on the index, from 22.3 the short-term dip's
// history as its sweep reads it where a freeze stands on the index, and from 21.1 the sweeps' own readings of the index's
// history where a registered rule states a level the extended grid's walk does not read.
public sealed record RuleTestInputs(
    LoopRead Read,
    IReadOnlyList<RegisterRow> Standing,
    IReadOnlyDictionary<string, LoopChange> Approved,
    IReadOnlyList<SweepMarketSeries> Market,
    HeavyweightLay? Lay,
    LoopReadings Readings,
    Func<long, TreeModel?> Trees,
    (string Version, FilterSettings Settings, LargePullback History)? Filter,
    Action<string> Progress,
    IdeaReplay? Candidates = null,
    ToneReleases? Tones = null,
    QualityLay? Quality = null,
    IndexSweepRunner.DipRead? Dip = null,
    ImprovingLay? Improving = null,
    OwnReads? Own = null,
    Func<int, int, string?>? FiledStates = null,
    LikePool? Like = null,
    Func<string, RankingWalk?>? Ranked = null,
    IReadOnlyDictionary<string, IReadOnlyList<QuarterRevenue>>? Revenues = null)
{
    // From 21.4 the business's state off the SEC's facts as first filed for a stock on a session, which the S&P 500 pullback
    // version leaving off a deteriorating business is walked at: the one handed in, or the catalogue's own through the
    // readings; none where the run handed neither, which keeps that version with the reading it lacks.
    public Func<int, int, string?>? FiledStateOf => FiledStates ?? (Readings is { } readings ? readings.BusinessStateFiled : null);
}

// From 20.8 the release readings the per-rule test walks the drift's tone variant over: for each reading version whose
// history read is complete, each stock's results releases with their readings under it, read through the one reader of
// the release readings, and the zone and the sessions the release rules place a print's window by; from 21.1 the local
// model's cutoff each version states, which the tone figures are split at.
// see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
public sealed record ToneReleases(
    IReadOnlyDictionary<long, IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>>> Versions,
    TimeZoneInfo Zone,
    ReleaseCalendar Calendar,
    IReadOnlyDictionary<long, DateOnly?>? Cutoffs = null)
{
    // A version's releases by stock, none where its history read is not complete.
    public IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>>? Of(long version) => Versions.GetValueOrDefault(version);

    // A version's cutoff, none where it states none or the run was handed none.
    public DateOnly? CutoffOf(long version) => Cutoffs is { } cutoffs && cutoffs.TryGetValue(version, out var cutoff) ? cutoff : null;
}

// The monthly per-rule test on one index. Every family rule standing on the index is walked at its own settings and
// hooks over the history the tester reads: the S&P 500's pullback as the swing filter at its settings and, from 21.1, at
// the plan its version's trade gate reads, the breakout and the drift at their places on their sweeps' grids with a market
// switch read on the listing's session, the sector heavyweights as books at their settings, the S&P 400's and 600's
// provisional rules and registered rules, a market-off variant's walk reading its check open on every session, from 21.1
// a registered rule stating a level the extended grid's walk does not read walked by its sweep's own reading at every
// level it states and a book at any setting of its design's grid by the lay, and the fundamentals-first family's
// provisional rule by its search's own walk at the setting and hooks an approval stored for it. Each variant is then read
// against its live or provisional rule by the proposals' block sign-flip test of the difference in edge after costs, its
// family's variants on the index read together by the step-down, and each live or provisional rule against its own
// benchmark under the same test, every one held to the same bar and screens. A rule the history cannot walk is kept with
// the reading it lacks and no figure, and its verdict names what judges it instead. It adopts and retires nothing.
// see: Every registered rule is tested each month on the test years, each variant against its live rule and each live rule against its benchmark
// see: Every registered rule is walked by the per-rule test at what it reads, and one the history cannot walk names what judges it instead
public static class RuleTests
{
    public const string Live = "live";

    public const string Provisional = "provisional";

    public const string Variant = "variant";

    // What a live or provisional rule is read against.
    public const string Benchmark = "its benchmark";

    // What a variant is read against where no rule of its family stands to read it against.
    public const string NoHead = "its live rule";

    // Why a rule cannot be walked over the history; from 21.1 a plan the version's trade gate reads is walked by the ideas'
    // run's plan of that kind and no longer kept, and from 21.4 a version reading the business's state off the SEC's facts
    // as first filed is walked at it, the provider's reported quarters alone being what the history keeps no reading of.
    public const string BusinessState = "a business's reported quarters, which the history keeps no reading of";

    // From 21.4 why a version reading the business's state off the SEC's facts was not walked: the run handed the walk no
    // reading of the facts, which only a run reading the history without the ledger's readings does.
    public const string FiledStateUnread = "the business's state off the SEC's facts as first filed, which the run handed no reading of";

    // From 21.1 why an S&P 400 or 600 rule stating a level the extended grid's walk does not read was not walked by its
    // sweep's own reading: the run laid out no such reading for its family, or its book reads twelve months' strength at
    // a window or an industries count no sweep on the index's own history read.
    public const string NoOwnRead = "a level its sweep's own reading would walk, which the run laid out no reading for";

    // From the January pin move a pullback stating a time limit or a cap a night of its own at a level only its search's own
    // reading walks, which walks its family's.
    public const string OwnSearchHoldsItsOwn = "a time limit or a cap a night of its own at a level its search's own reading walks, which holds its family's";

    // From 23.10's second part why a rule stating conditions on the ledger's readings is not walked over its own sweep's reading.
    public const string NoReadings = "its conditions read the ledger's catalogue, and the run read no readings";

    public const string TwelveOneOffTheBase = "twelve months' strength at a window or an industries count other than design (b)'s base, which no sweep on the index's own history read";

    // From 21.1 the tone condition's opposite, in the words the run prints.
    public const string OppositeWords = "a release read whose results are not better or whose outlook was lowered or withdrawn";

    public const string Estimates = "the analysts' estimates, which the store keeps only from 2026-10-03";

    // From 20.8 why a drift rule reading a release reading cannot be walked: the version it names has not read its history
    // whole, so the history holds no reading of most of its prints.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    public const string ReleaseReading = "its reading version's history read is not complete";

    public const string Leadership = "sector leadership, which the history's walk does not read";

    public const string OffTheGrid = "a setting off its sweep's grid";

    public const string Switches = "a market switch other than the index over its 200-session average or the VIX under its close 10 sessions before";

    public const string HooksAndSwitch = "an approved change's hooks beside a market switch, which the history's walk does not read together";

    public const string LargeBreadth = "the S&P 500's breadth, which the history's walk does not read on this index";

    public const string NoFilterVersion = "no swing filter version stands open";

    public static string Unread(IEnumerable<string> settings) => "settings the history's walk does not read: " + string.Join(", ", settings);

    public static string HeadUnwalked(RuleUnderTest head) => $"its {head.Standing} rule cannot be walked: {head.Why}";

    // From 21.17 the local model's cutoff a rule reading a release reading is judged from: the drift's tone variant's,
    // its reading version's, and any other whose words read one, a Fundamentals rule asking a flag first among them, the
    // newest complete version's; none for a rule reading none, which is judged on every test year as before.
    // see: A rule or a change reading a release reading is judged on the test years from the model's cutoff's year alone, the earlier years printed beside it
    public static DateOnly? CutoffOf(RuleUnderTest rule, DateOnly? newest) =>
        rule.Tone is { } tone ? tone.Cutoff : ReleaseJudging.Reads(rule.Words) ? newest : null;

    // Every rule's verdict, a family at a time in the order given: its live or provisional rule against its benchmark,
    // then its variants against it together; from 21.17 one reading a release reading judged on the test years from the
    // local model's cutoff's year alone, its evidence over every test year kept to be printed beside its verdict.
    public static IReadOnlyList<RuleTested> Judge(LoopRead read, IReadOnlyList<RuleUnderTest> rules, DateOnly? newest = null, long draws = 0)
    {
        var tested = new List<RuleTested>();

        LoopEvidence Judged(RuleUnderTest rule, LoopEvidence evidence) =>
            CutoffOf(rule, newest) is { } cutoff ? LoopJudge.From(evidence, read.Calendar, cutoff.Year) : evidence;

        foreach (var family in rules.GroupBy(rule => rule.Family, StringComparer.Ordinal))
        {
            var head = family.FirstOrDefault(rule => rule.Standing != Variant);

            if (head is not null)
            {
                if (head.Why is not null)
                {
                    tested.Add(new RuleTested(head, Benchmark, null, null, head.Why));
                }
                else
                {
                    var evidence = Against(read, head, null);

                    tested.Add(new RuleTested(head, Benchmark, evidence, LoopJudge.Judge([Judged(head, evidence)], read.Opens, read.Newest, head.Cap, draws)[0], null) { JudgedFrom = CutoffOf(head, newest)?.Year, LeftOut = Judged(head, evidence).LeftOut });
                }
            }

            var variants = family.Where(rule => rule.Standing == Variant).ToArray();
            RuleUnderTest[] walked = head is { Why: null } ? [.. variants.Where(variant => variant.Why is null)] : [];
            LoopEvidence[] evidences = [.. walked.Select(variant => Against(read, variant, head))];
            var verdicts = evidences.Length == 0 ? [] : LoopJudge.Judge([.. walked.Select((variant, at) => Judged(variant, evidences[at]))], read.Opens, read.Newest, walked.Append(head!).Max(rule => rule.Cap), draws);

            foreach (var variant in variants)
            {
                var at = Array.IndexOf(walked, variant);

                tested.Add(at >= 0
                    ? new RuleTested(variant, head!.Rule, evidences[at], verdicts[at], null) { JudgedFrom = CutoffOf(variant, newest)?.Year, LeftOut = Judged(variant, evidences[at]).LeftOut }
                    : new RuleTested(variant, head?.Rule ?? NoHead, null, null, variant.Why ?? (head is null ? "no live or provisional rule of its family stands on the index" : HeadUnwalked(head))));
            }
        }

        return tested;
    }

    // From 23.7 the long test's verdicts: each family judged as the month's test judges it, on its own folds from its first
    // test year on the index, a family the history holds no test year of for kept with the reason and no figure.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    public static IReadOnlyList<RuleTested> JudgeLong(LoopRead read, IReadOnlyList<RuleUnderTest> rules, DateOnly? newest = null, long draws = 0) =>
    [
        .. rules.GroupBy(rule => rule.Family, StringComparer.Ordinal).SelectMany(family =>
        {
            var first = LongTest.FirstTestYear(family.Key, read.Index);
            LoopFold[] folds = [.. read.Folds.Where(fold => fold.Year >= first)];

            // From the 23.6 correction a unit whose edge lies past 20 risks either way is no result; the fund line reads the
            // rule's own walk with those trades left out.
            // see: A long setup whose edge lies past 20 risks either way is counted as no result and listed beside the unexplained jumps
            RuleUnderTest[] rules = [.. family];
            RuleUnderTest[] judged = [.. rules.Select(Counted)];

            return folds.Length == 0
                ? rules.Select(rule => new RuleTested(rule, rule.Standing == Variant ? NoHead : Benchmark, null, null, FormattableString.Invariant($"the long history holds no test year from its family's first, {first}")))
                : Judge(read with { Folds = folds }, judged, newest, draws).Select(tested => FundLineOf(read, rules[Array.IndexOf(judged, tested.Rule)], first) is { } fund
                    ? tested with { FundUnits = fund.Units, FundEdge = fund.Edge }
                    : tested);
        }),
    ];

    // A rule's evidence over the test years: its units against the rule it is read against, or against its benchmark
    // where none is given, unit for unit at an edge of nothing, since every unit's edge already stands net of it; so the
    // stability screen counts a year by the rule's own units and reads it better where its total stands above nothing.
    public static LoopEvidence Against(LoopRead read, RuleUnderTest rule, RuleUnderTest? against) =>
        rule.Book
            ? LoopProcedures.BookEvidence(read.Folds, read.Calendar, [.. read.Folds.Select(_ => rule.Months)], against?.Months ?? Level(rule.Months))
            : LoopProcedures.Evidence(read.Folds, read.Calendar, [.. read.Folds.Select(_ => rule.Trades)], against?.Trades ?? Level(rule.Trades));

    // A rule's benchmark as units: each of its own at an edge of nothing, one with no edge left with none, and none of its
    // own left out, the rule's left-out trades being the rule's alone.
    public static IReadOnlyList<(int At, double? Edge)> Level(IReadOnlyList<(int At, double? Edge)>? units) =>
        new GatedUnits((units ?? []).Select(one => (one.At, one.Edge.HasValue ? 0.0 : one.Edge)), []);

    // Every family rule standing on the index, walked: the families in the page's order, each one's live or provisional
    // rule first and then its variants, the pullback's candidates read once for every walk of them. From 21.5 the
    // fundamentals-first family, which the night computes no longer, is walked no more.
    // see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night
    public static IReadOnlyList<RuleUnderTest> Walk(RuleTestInputs inputs, bool choosing = true)
    {
        var walked = Graded(inputs, [.. Parts(inputs).SelectMany(part => part.Walk())]);
        var ranked = inputs.Ranked is null ? walked : Ranked(inputs, walked);

        return choosing ? [.. ranked, .. Choosing(inputs.Read, ranked)] : ranked;
    }

    // From the 24.19 correction of 2026-11-27 one family's rules walked as Walk walks them, ranked and with its version
    // choices, which the long test judges as each family is walked so its cap is read before each family.
    // see: The long test reads its cap before each family and keeps every verdict judged before it, each line it did not reach named and walked first the month after
    public static IReadOnlyList<RuleUnderTest> WalkPart(RuleTestInputs inputs, Func<IReadOnlyList<RuleUnderTest>> part)
    {
        var walked = Graded(inputs, part());
        var ranked = inputs.Ranked is null ? walked : Ranked(inputs, walked);

        return [.. ranked, .. Choosing(inputs.Read, ranked)];
    }

    // From the 24.19 correction of 2026-11-27 the long test's families walked and judged one at a time in the order given,
    // the cap read before each: a family walked while it stands keeps every verdict and case its judgement gave, and each
    // after it is kept line by line as not reached.
    // see: The long test reads its cap before each family and keeps every verdict judged before it, each line it did not reach named and walked first the month after
    public static (IReadOnlyList<RuleUnderTest> Walked, IReadOnlyList<RuleTested> Tested) WalkInOrder(
        IReadOnlyList<(string Family, Func<IReadOnlyList<RuleUnderTest>> Walk)> parts,
        IReadOnlyList<string> order,
        Func<bool> goesOn,
        Func<Func<IReadOnlyList<RuleUnderTest>>, IReadOnlyList<RuleUnderTest>> walk,
        Func<IReadOnlyList<RuleUnderTest>, IReadOnlyList<RuleTested>> judge,
        Func<string, IReadOnlyList<RuleTested>> notReached)
    {
        var walked = new List<RuleUnderTest>();
        var tested = new List<RuleTested>();

        foreach (var family in order)
        {
            if (!goesOn())
            {
                tested.AddRange(notReached(family));

                continue;
            }

            var part = walk(parts.First(one => one.Family == family).Walk);

            walked.AddRange(part);
            tested.AddRange(judge(part));
        }

        return (walked, tested);
    }

    // The families Parts walks, in its order.
    public static IReadOnlyList<string> FamilyNames { get; } = [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, HeavyweightRule.Name, QualityRule.Name, DipRule.Name, ImprovingRule.Name];

    // Each family the per-rule test walks, in the page's order, its walk left until it is called; the pullback's candidates
    // read once for every walk of them.
    public static IReadOnlyList<(string Family, Func<IReadOnlyList<RuleUnderTest>> Walk)> Parts(RuleTestInputs inputs)
    {
        var large = inputs.Read.Index == WalkForwardTester.LargeIndex;
        var read = inputs.Candidates;

        IdeaReplay Candidates() => read ??= SweepIdeasRunner.Read(inputs.Read.Inputs, inputs.Market, inputs.Progress).Replay;

        RuleWalk? pullback = null;

        RuleWalk Pullback() => pullback ??= RuleWalk.Pullback(inputs.Read, inputs.Market, inputs.Progress, inputs.Approved.GetValueOrDefault(SetupFamilies.Pullback), inputs.Readings, inputs.Trees, candidates: Candidates());

        return
        [
            (SetupFamilies.Pullback, () => [.. large ? LargePullbacks(inputs) : IndexPullbacks(inputs, Pullback(), Candidates)]),
            (BreakoutRule.Name, () => [.. Swings(inputs, BreakoutRule.Name)]),
            (DriftRule.Name, () => [.. Swings(inputs, DriftRule.Name)]),
            (HeavyweightRule.Name, () => [.. Heavyweights(inputs)]),
            (QualityRule.Name, () => [.. inputs.Quality is { } lay ? Quality(inputs.Standing, inputs.Read.Index, setting => lay.Book(setting, stops: (Core.Loop.BookExits.Of(QualityRule.Name, inputs.Read.Index).Moves, Core.Loop.BookExits.Of(QualityRule.Name, inputs.Read.Index).Multiple), half: Core.Loop.BookExits.Of(QualityRule.Name, inputs.Read.Index).Half, placing: Core.Loop.BookExits.Of(QualityRule.Name, inputs.Read.Index).Placing).Months, (setting, stops, half, placing) => lay.Book(setting, stops: stops, half: half, placing: placing).Months) : inputs.Read.Long ? BooksKept(inputs.Standing, QualityRule.Name, row => CandidateEvaluators.Find(row.Evaluator) is QualityCandidate rule && rule.Index == inputs.Read.Index) : []]),
            (DipRule.Name, () => [.. inputs.Dip is { } dip ? Dip(inputs.Standing, inputs.Read.Index, parameters => DipTrades(dip, parameters, inputs)) : []]),
            (ImprovingRule.Name, () => [.. inputs.Improving is { } improving ? Improving(inputs.Standing, inputs.Read.Index, setting => improving.Book(setting, stops: (Core.Loop.BookExits.Of(ImprovingRule.Name, inputs.Read.Index).Moves, Core.Loop.BookExits.Of(ImprovingRule.Name, inputs.Read.Index).Multiple), half: Core.Loop.BookExits.Of(ImprovingRule.Name, inputs.Read.Index).Half, placing: Core.Loop.BookExits.Of(ImprovingRule.Name, inputs.Read.Index).Placing).Months, (setting, stops, half, placing) => improving.Book(setting, stops: stops, half: half, placing: placing).Months) : inputs.Read.Long ? BooksKept(inputs.Standing, ImprovingRule.Name, row => CandidateEvaluators.Find(row.Evaluator) is ImprovingCandidate rule && rule.Index == inputs.Read.Index) : []]),
        ];
    }

    static IReadOnlyList<RuleUnderTest> Graded(RuleTestInputs inputs, IReadOnlyList<RuleUnderTest> walked) =>
        [.. walked.Select(rule => inputs.Standing.FirstOrDefault(row => row.Candidate == rule.Rule) is { } row && RuleHooks.Of(CandidateEvaluator.Read(row.Parameters)).Exposure is not null ? rule with { Graded = true } : rule)];

    // From the 24.19 correction of 2026-11-27 why a line of the long test holds no verdict: the test reached its cap before
    // its family, and the next month's long test walks that family first.
    // see: The long test reads its cap before each family and keeps every verdict judged before it, each line it did not reach named and walked first the month after
    public const string NotReached = "not reached: the long test reached its cap before its family, which the next month's long test walks first";

    // Each registered line of a family on an index the long test did not reach, kept by name with why, a variant read
    // against its family's live rule and a live rule against its benchmark.
    public static IReadOnlyList<RuleTested> NotReachedOf(IReadOnlyList<RegisterRow> standing, string index, string family)
    {
        RegisterRow[] rows = [.. LiveFirst(CandidateFamily.In(standing, LoopDecisions.RegisterFamilyOf(index, family)))];
        var live = rows.FirstOrDefault(row => FamilyRecords.IsLive(row.Candidate));
        var book = family is QualityRule.Name or ImprovingRule.Name or HeavyweightRule.Name;

        return
        [
            .. rows.Select(row => new RuleTested(
                new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, book ? LoopProcedures.Points : LoopProcedures.Risks, book ? BookMonths.LongestMonth : SweepIdeas.Cap, Why: NotReached),
                StandingOf(row) == Variant ? live?.Candidate ?? NoHead : Benchmark,
                null,
                null,
                NotReached)),
        ];
    }

    // From the long test's correction a book family's rules a long run lays out no book for, Quality at a fair price's and the
    // Fundamentals family's, each kept with why, so the long history's record of each says why it holds no trade.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    public const string BooksOnTheStanding = "a book laid over the standing facts, which the long run lays out no book of";

    static IEnumerable<RuleUnderTest> BooksKept(IReadOnlyList<RegisterRow> standing, string family, Func<RegisterRow, bool> ofTheFamily) =>
        LiveFirst(standing.Where(ofTheFamily)).Select(row => new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Points, BookMonths.LongestMonth, Why: BooksOnTheStanding));

    // From 21.10 each family's version chosen by its recent record, three procedures a family walked beside its rules over
    // the same walks: at each month's first session the rule standing here whose mean edge after costs over the window
    // before stands highest over the floor of ended trades or months, the live or provisional rule where none qualifies,
    // its trades walked for the month; each judged as a variant against the live or provisional rule in the family's
    // correction, and none for a family whose live rule the history cannot walk or that stands alone.
    // see: A family's version is chosen each month by its recent record as a procedure judged against staying with the live rule, and an approval of it waits on the operator's word
    public static IEnumerable<RuleUnderTest> Choosing(LoopRead read, IReadOnlyList<RuleUnderTest> walked)
    {
        var starts = VersionChoices.MonthStarts(read.Calendar);
        var from = read.Folds.Count == 0 ? DateOnly.MaxValue : read.Folds[0].TestFrom;
        var through = read.Folds.Count == 0 ? DateOnly.MinValue : read.Folds[^1].TestThrough;

        foreach (var family in walked.GroupBy(rule => rule.Family, StringComparer.Ordinal))
        {
            if (family.FirstOrDefault(rule => rule.Standing != Variant) is not { Why: null } head)
            {
                continue;
            }

            RuleUnderTest[] rules = [head, .. family.Where(rule => rule.Standing == Variant && rule.Why is null && !VersionChoices.Is(rule.Rule))];

            if (rules.Length < 2)
            {
                continue;
            }

            var book = head.Book;
            (IReadOnlyList<(int Entry, double? Edge)> Units, int Cap)[] walks =
            [
                .. rules.Select(rule => ((IReadOnlyList<(int Entry, double? Edge)>)(book ? [.. (rule.Months ?? []).Select(month => (month.Opens, month.Edge))] : rule.Trades ?? []), rule.Cap)),
            ];

            foreach (var window in VersionChoices.Windows)
            {
                var (units, chosen, now) = VersionChoices.Walk(walks, starts, read.Calendar.Length, window, book);
                int[] inTest = [.. Enumerable.Range(0, starts.Count).Where(month => read.Calendar[starts[month]] >= from && read.Calendar[starts[month]] <= through)];
                var switched = inTest.Skip(1).Count(month => chosen[month] != chosen[month - 1]);
                var floor = book ? VersionChoices.MonthFloor : VersionChoices.TradeFloor;
                var words = FormattableString.Invariant(
                    $"each month the {family.Key} rule standing here whose mean edge after costs over the {window} sessions before stands highest over at least {floor} ended {(book ? "months" : "trades")}, the {(head.Standing == Provisional ? "provisional" : "live")} rule where none does; it would run '{rules[now].Rule}' now, and switched {switched} time(s) over the {inTest.Length} month(s) of the test years");

                yield return book
                    ? new RuleUnderTest(family.Key, VersionChoices.NameOf(window), Variant, words, head.Unit, rules.Max(rule => rule.Cap), Months: [.. units.Select(unit => (unit.Entry, unit.Edge))])
                    : new RuleUnderTest(family.Key, VersionChoices.NameOf(window), Variant, words, head.Unit, rules.Max(rule => rule.Cap), units);
            }
        }
    }

    // From 21.8 a rule registered ranked walked by the ranking walk over the ledger's setups of its family, matched
    // inside each fold on the newest run's fold score of its year, in place of its own gates' walk; and beside a live or
    // provisional rule whose family on the index registers no ranking, the family's ranking variant walked unregistered
    // by the order the fifths choose and written nowhere, or the words saying none is built.
    // see: A family's ranking variant orders by the learned score where its audit's top fifth stands above the bottom and otherwise by the expected value, and is built nowhere neither orders
    static IReadOnlyList<RuleUnderTest> Ranked(RuleTestInputs inputs, IReadOnlyList<RuleUnderTest> walked)
    {
        var like = inputs.Like ?? LikePool.None;
        var places = inputs.Read.Calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        var unregistered = new Dictionary<string, (IReadOnlyList<(int Entry, double? Edge)>? Units, string Words)>(StringComparer.Ordinal);

        IReadOnlyList<(int Entry, double? Edge)>? Walk(RankingWalk walk, RankingOrder order) =>
            walk.Folds(order, inputs.Read.Folds, places, year => like.FoldOf(walk.Family, year), walk.ExpectedOf(like)) is var folds && folds.Any(one => one is not null)
                ? GatedUnits.From(
                    folds.OfType<IReadOnlyList<(int Entry, double? Edge)>>().SelectMany(units => units),
                    folds.OfType<IReadOnlyList<(int Entry, double? Edge)>>().Select(GatedUnits.LeftOutOf).Aggregate((IReadOnlyList<int>?)[], (joined, own) => joined is null || own is null ? null : [.. joined, .. own]))
                : null;

        RegisterRow? RowOf(RuleUnderTest rule) => inputs.Standing.FirstOrDefault(row => row.Candidate == rule.Rule);

        bool Ranks(RegisterRow row) => RuleHooks.Of(CandidateEvaluator.Read(row.Parameters)).Ranks;

        bool FamilyRanks(RuleUnderTest rule) =>
            walked.Any(other => other.Family == rule.Family && RowOf(other) is { } row && Ranks(row));

        return
        [
            .. walked.Select(rule =>
            {
                if (inputs.Ranked!(rule.Family) is not { } walk)
                {
                    return rule;
                }

                if (RowOf(rule) is { } row && Ranks(row))
                {
                    var order = RankingChoice.OrderOf(RuleHooks.Of(CandidateEvaluator.Read(row.Parameters)));

                    return Walk(walk, order) is { } units
                        ? rule with { Trades = units, Why = null }
                        : rule with { Trades = null, Why = NoRankingFolds };
                }

                if (rule.Standing == Variant || FamilyRanks(rule))
                {
                    return rule;
                }

                if (!unregistered.TryGetValue(rule.Family, out var beside))
                {
                    var (order, score, expected) = walk.Choose(year => like.FoldOf(walk.Family, year), walk.ExpectedOf(like));

                    beside = (order == RankingOrder.None ? null : Walk(walk, order), ScoreAudit.RankingLine(rule.Family, order, score, expected));
                    unregistered[rule.Family] = beside;
                }

                return rule with { Ranking = beside.Units, RankingWords = beside.Words };
            }),
        ];
    }

    // From 21.8 why a rule registered ranked is not walked: the run holds no fold score of its family on the index.
    public const string NoRankingFolds = "its ranking reads the fold scores of its family on the index, and the run holds none to rank by";

    // From 21.8 a live or provisional rule's family's ranking variant beside it, as the run prints it: the order the fifths
    // chose with the fifths, and the variant's trades and their mean edge after costs over the test years against the
    // rule's own, or that none is built.
    public static string RankingLine(RuleUnderTest rule, Func<int, bool> inTestYears)
    {
        static string Side(IReadOnlyList<(int Entry, double? Edge)> units, Func<int, bool> on)
        {
            var kept = units.Where(unit => on(unit.Entry)).ToArray();
            var edged = kept.Where(unit => unit.Edge is not null).ToArray();

            return edged.Length == 0
                ? FormattableString.Invariant($"{kept.Length} trade(s), none ended")
                : FormattableString.Invariant($"{kept.Length} trade(s) at {Core.SignedFigure.Of(edged.Average(unit => unit.Edge!.Value), "0.000")} risks");
        }

        return FormattableString.Invariant($"{rule.Family}, {rule.Rule}: {rule.RankingWords}")
            + (rule.Ranking is { } units
                ? FormattableString.Invariant($"; walked unregistered and written nowhere, {Side(units, inTestYears)} over the test years, against its own {Side(rule.Trades ?? [], inTestYears)}")
                : string.Empty);
    }

    // From 22.15 the Fundamentals family on any index once a freeze stands on it: each registered rule's book walked by the
    // history test's own lay at its setting, its months the unit, the live rule first; none before a freeze, so the
    // monthly run reads the family from its next run after one.
    // see: Each index's Fundamentals rule is frozen on the operator's answers of 2026-10-28 with its one-step neighbours as versions
    public static IEnumerable<RuleUnderTest> Improving(IReadOnlyList<RegisterRow> standing, string index, Func<ImprovingSweepSetting, IReadOnlyList<(int Opens, double? Edge)>> months, Func<ImprovingSweepSetting, (double Moves, double Multiple), bool, Core.Loop.TakeProfitPlacing, IReadOnlyList<(int Opens, double? Edge)>>? withStops = null)
    {
        foreach (var row in LiveFirst(standing.Where(row => CandidateEvaluators.Find(row.Evaluator) is ImprovingCandidate rule && rule.Index == index)))
        {
            var parameters = CandidateEvaluator.Read(row.Parameters);
            var setting = ImprovingCandidate.SettingsOf(parameters);

            // A rule choosing its stocks by hooks is not testable, as Quality's is.
            if (ChoosesByHooks(parameters))
            {
                yield return new RuleUnderTest(ImprovingRule.Name, row.Candidate, StandingOf(row), setting.Words, LoopProcedures.Points, BookMonths.LongestMonth, Why: BookHooksUnwalked);
                continue;
            }

            // From 21.14 a rule requiring a flag first carries the same settings without it beside, walked unregistered
            // and written nowhere, for the split on each side of the local model's cutoff the operator asked for.
            yield return new RuleUnderTest(ImprovingRule.Name, row.Candidate, StandingOf(row), setting.Words, LoopProcedures.Points, BookMonths.LongestMonth, Months: months(setting), Unflagged: setting.FlagFirst ? months(setting with { FlagFirst = false }) : null)
            {
                BookBeside = withStops is { } walk && FamilyRecords.IsLive(row.Candidate) ? BookStops.Beside((stops, half, placing) => walk(setting, stops, half, placing)) : null,
            };
        }
    }

    // From 21.14 a Fundamentals rule requiring a flag first, its months on each side of the local model's cutoff's year
    // beside the same settings without the flag, each its months and their mean edge after costs in points.
    public static string FlagLine(RuleUnderTest rule, DateOnly[] calendar, DateOnly? cutoff)
    {
        static string Side(IReadOnlyList<(int Opens, double? Edge)> months, Func<int, bool> on)
        {
            var kept = months.Where(month => on(month.Opens) && month.Edge is not null).ToArray();

            // A mean rounding to nought is read as nought, never as a signed one.
            var points = kept.Length == 0 ? 0 : Math.Round(kept.Average(month => month.Edge!.Value) * 100, 2) + 0.0;

            return kept.Length == 0
                ? "no month ended"
                : FormattableString.Invariant($"{kept.Length} month(s) at {points:+0.00;-0.00;0.00} points");
        }

        var own = rule.Months ?? [];
        var without = rule.Unflagged ?? [];

        if (cutoff is not { } year)
        {
            return FormattableString.Invariant($"{rule.Family}, {rule.Rule}: its flag first, {Side(own, _ => true)} over the history; the same settings without the flag, walked unregistered and written nowhere, {Side(without, _ => true)}; no reading version states a cutoff");
        }

        bool Before(int opens) => calendar[opens].Year < year.Year;

        return FormattableString.Invariant($"{rule.Family}, {rule.Rule}: its flag first, {Side(own, Before)} before the local model's cutoff's year, {year.Year}, and {Side(own, opens => !Before(opens))} from it; the same settings without the flag, walked unregistered and written nowhere, {Side(without, Before)} and {Side(without, opens => !Before(opens))}");
    }

    // From 21.14 a graded exposure walked again with the VIX's direction reversed, a VIX over its median counting for the
    // night, beside the graded walk the rule states or the one walked unregistered beside it, over the test years.
    public static string ReverseLine(RuleUnderTest graded, IReadOnlyList<(int Entry, double? Edge)> reversed, Func<int, bool> inTestYears)
    {
        static string Side(IReadOnlyList<(int Entry, double? Edge)> units, Func<int, bool> on)
        {
            var kept = units.Where(unit => on(unit.Entry)).ToArray();
            var edged = kept.Where(unit => unit.Edge is not null).ToArray();
            var risks = edged.Length == 0 ? 0 : Math.Round(edged.Average(unit => unit.Edge!.Value), 3) + 0.0;

            return edged.Length == 0
                ? FormattableString.Invariant($"{kept.Length} trade(s), none ended")
                : FormattableString.Invariant($"{kept.Length} trade(s) at {risks:+0.000;-0.000;0.000} risks");
        }

        var own = graded.Graded ? graded.Trades ?? [] : graded.Exposure ?? [];

        return FormattableString.Invariant($"{graded.Family}, {graded.Rule}: its graded exposure with the VIX's direction reversed, a VIX over its median counting for the night, walked unregistered and written nowhere, {Side(reversed, inTestYears)} over the test years, against the graded walk's {Side(own, inTestYears)}");
    }

    // From 21.14 the graded walks of an index's rules again with the VIX's direction reversed: each rule stating the
    // exposure and each live rule walking one beside it, read again with the readings reversed alone, keyed by its family
    // and its rule; the reversed walk of a graded rule its own trades, of a live rule the exposure beside it.
    public static IReadOnlyDictionary<(string Family, string Rule), IReadOnlyList<(int Entry, double? Edge)>> Reversed(RuleTestInputs inputs, IReadOnlyList<RuleUnderTest> walked)
    {
        if (inputs.Readings is not { } readings || !walked.Any(rule => rule.Graded || rule.Exposure is not null))
        {
            return new Dictionary<(string, string), IReadOnlyList<(int Entry, double? Edge)>>();
        }

        var graded = walked.Where(rule => rule.Graded || rule.Exposure is not null).Select(rule => rule.Rule).ToHashSet(StringComparer.Ordinal);
        var again = Walk(inputs with { Standing = [.. inputs.Standing.Where(row => graded.Contains(row.Candidate))], Readings = readings.ReversedVix(), Ranked = null }, choosing: false);

        return again
            .Where(rule => graded.Contains(rule.Rule) && (rule.Graded ? rule.Trades : rule.Exposure) is not null)
            .ToDictionary(rule => (rule.Family, rule.Rule), rule => (rule.Graded ? rule.Trades : rule.Exposure)!);
    }

    // From 22.3 the short-term dip on any index once a freeze stands on it: each registered rule's trades walked at its
    // setting over the whole history, the live rule first, its time limit and the next open the sessions a block waits;
    // none before a freeze, so the monthly run reads the family from its next run after one.
    // see: Each index's dip is frozen at the setting its sweep would run with the neighbours meeting the floors and the market variant as versions
    public static IEnumerable<RuleUnderTest> Dip(IReadOnlyList<RegisterRow> standing, string index, Func<IReadOnlyDictionary<string, double>, IReadOnlyList<(int Entry, double? Edge)>> trades)
    {
        foreach (var row in LiveFirst(standing.Where(row => CandidateEvaluators.Find(row.Evaluator) is DipCandidate rule && rule.Index == index)))
        {
            var parameters = CandidateEvaluator.Read(row.Parameters);
            var setting = ((DipCandidate)CandidateEvaluators.Find(row.Evaluator)!).SettingOf(parameters);

            // From the January pin move a rule's time limit in its dial's place, walked only under a plan it states.
            // see: Each price family's time limit and cap a night are registered settings, today's where a rule states none
            var held = DipCandidate.HooksOf(parameters).HeldAtMost(setting.TimeLimit) + 1;

            yield return RuleWalk.CannotHold(DipRule.Name, LoopRegistrations.HooksOf(new DipCandidate(index), parameters)) is { } why
                ? new RuleUnderTest(DipRule.Name, row.Candidate, StandingOf(row), setting.WordsOn(index), LoopProcedures.Risks, held, Why: why)
                : new RuleUnderTest(DipRule.Name, row.Candidate, StandingOf(row), setting.WordsOn(index), LoopProcedures.Risks, held, Trades: trades(parameters));
        }
    }

    // A dip rule's trades over its sweep's history at the setting its registration states, walked by the sweep's own
    // code, five a night and one open trade a stock, each after its round trip, by the session it was listed on.
    public static IReadOnlyList<(int Entry, double? Edge)> DipTrades(IndexSweepRunner.DipRead dip, IReadOnlyDictionary<string, double> parameters, RuleTestInputs? inputs = null)
    {
        // From 21.16 a rule stating hooks is walked under them as the engines walk the dip, its exit of the menu, its
        // conditions and its order; one stating the graded exposure with its market setting off, each night's picks as its
        // exposure allows.
        // see: The pullback's and the dip's graded exposure stand in their market check's place as a variant, walked as the breakout's and the drift's are
        if (inputs is not null && DipCandidate.HooksOf(parameters) is { IsOff: false } hooks)
        {
            var walked = hooks.Exposure is null
                ? parameters
                : new Dictionary<string, double>(parameters, StringComparer.Ordinal) { [DipCandidate.MarketParameter] = 0 };
            var hooked = LoopRegistrations.HooksOf(new DipCandidate(inputs.Read.Index), parameters);

            if (hooks.ReadsReadings && inputs.Readings is null)
            {
                return [];
            }

            return Units(RuleWalk.Dip(inputs.Read, dip, walked, string.Empty, hooked, inputs.Readings, inputs.Trees).Own);
        }

        var (setting, levels) = dip.SettingOf(parameters);

        return Units(dip, dip.TradesUnder(setting, levels));
    }

    // Why a book rule choosing its stocks by hooks is not walked by the history's book.
    public const string BookHooksUnwalked = "the books' history walks its setting and none of the hooks it chooses its stocks by, a learned score's order among them";

    // Whether a book rule's hooks choose or order its stocks: a condition on its readings, a score, a ranking or the
    // expected-value order, none of which the history's book walks.
    public static bool ChoosesByHooks(IReadOnlyDictionary<string, double> parameters) =>
        RuleHooks.Of(parameters) is { } hooks && (hooks.ReadsReadings || hooks.ReadsExpected);

    // From 22.11 Quality at a fair price on any index once a freeze stands on it: each registered rule's book walked by the
    // history test's own lay at its setting, its months the unit, the live rule first; none before a freeze, so the
    // monthly run reads the family from its next run after one.
    // see: Each index's quality rule is frozen at its starting setting on the operator's word, with its one-step neighbours as versions
    public static IEnumerable<RuleUnderTest> Quality(IReadOnlyList<RegisterRow> standing, string index, Func<QualitySettings, IReadOnlyList<(int Opens, double? Edge)>> months, Func<QualitySettings, (double Moves, double Multiple), bool, Core.Loop.TakeProfitPlacing, IReadOnlyList<(int Opens, double? Edge)>>? withStops = null)
    {
        foreach (var row in LiveFirst(standing.Where(row => CandidateEvaluators.Find(row.Evaluator) is QualityCandidate rule && rule.Index == index)))
        {
            var parameters = CandidateEvaluator.Read(row.Parameters);
            var setting = QualityCandidate.SettingsOf(parameters);

            // A rule choosing its stocks by hooks, a learned score's order among them, is
            // not walked as its setting alone, which read the learned score's variant as the live rule itself in every year:
            // the history's book walks none of them, so the rule is not testable and its record judges it.
            if (ChoosesByHooks(parameters))
            {
                yield return new RuleUnderTest(QualityRule.Name, row.Candidate, StandingOf(row), setting.Words, LoopProcedures.Points, BookMonths.LongestMonth, Why: BookHooksUnwalked);
                continue;
            }

            yield return new RuleUnderTest(QualityRule.Name, row.Candidate, StandingOf(row), setting.Words, LoopProcedures.Points, BookMonths.LongestMonth, Months: months(setting))
            {
                BookBeside = withStops is { } walk && FamilyRecords.IsLive(row.Candidate) ? BookStops.Beside((stops, half, placing) => walk(setting, stops, half, placing)) : null,
            };
        }
    }

    // From the 23.7 correction a walk's units keep the trades they were read off, each with the session it ended on, which
    // the long test's fund line reads.
    static IReadOnlyList<(int Entry, double? Edge)> Units(IEnumerable<ExitProcedures.Walked> walked) => new WalkedUnits(walked);

    // A walk's units with the trades they were read off, and the sessions of those the walk left out.
    // see: Every result over the long history is judged against the benchmark as ruled, with its index's own fund held over the same sessions as a second line
    // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
    public sealed class WalkedUnits : List<(int Entry, double? Edge)>, IGatedUnits
    {
        public WalkedUnits(IEnumerable<ExitProcedures.Walked> walked)
        {
            ExitProcedures.Walked[] all = [.. walked];

            Walked = [.. all.Where(one => !one.LeftOut)];
            LeftOut = [.. all.Where(one => one.LeftOut).Select(one => one.Entry)];
            AddRange(Walked.Select(one => (one.Entry, one.Edge)));
        }

        public IReadOnlyList<int> LeftOut { get; }

        public IReadOnlyList<ExitProcedures.Walked> Walked { get; }
    }

    // From the 23.7 correction a rule's second line over the long history: its trades entered from its family's first test
    // year less its index's own fund held over each trade's sessions in its risk, a trade on average; none for a book's
    // months or a walk that hands no trade's last session, which say so.
    public static (int Units, double? Edge)? FundLineOf(LoopRead read, RuleUnderTest rule, int firstYear) =>
        read.Fund is not null && rule.Trades is WalkedUnits walked
            ? FundLine.Mean(walked.Walked.Where(one => read.Calendar[one.Entry].Year >= firstYear && !Core.History.LongLedger.Outlying(one.Edge)).Select(one => read.FundEdge(one.Entry, one.Exit, one.Trade)))
            : null;

    // From the 23.6 correction a rule's units over the long history with each past 20 risks either way read as no result.
    // see: A long setup whose edge lies past 20 risks either way is counted as no result and listed beside the unexplained jumps
    public static RuleUnderTest Counted(RuleUnderTest rule) =>
        rule.Trades is null ? rule : rule with { Trades = GatedUnits.From(rule.Trades.Select(unit => (unit.Entry, Core.History.LongLedger.Outlying(unit.Edge) ? null : unit.Edge)), GatedUnits.LeftOutOf(rule.Trades)) };

    // The sweep's own trades as units, each by the session it was listed on with its edge after costs over the same plan
    // on every member, as the dip's walk is read.
    static IReadOnlyList<(int Entry, double? Edge)> Units(OwnProcedures.IOwnSwing own, IEnumerable<FamilyTrade> trades)
    {
        static (int Entry, double? Edge) Unit(FamilyTrade trade) => (trade.Listing.Session, new OwnProcedures.Walked(trade.Listing.Session, null, trade).Edge);

        return own.LeavesOut ? GatedUnits.Of(trades, Unit, trade => own.LeftOut(trade.Listing)) : [.. trades.Select(Unit)];
    }

    static string StandingOf(RegisterRow row) => FamilyRecords.IsLive(row.Candidate) ? Live : Variant;

    // The live rule first, then the variants in the register's order.
    static IEnumerable<RegisterRow> LiveFirst(IEnumerable<RegisterRow> rows) => rows.OrderByDescending(row => FamilyRecords.IsLive(row.Candidate)).ThenBy(row => row.Id);

    // The S&P 500's pullback: each swing filter rule at its own settings, a rule reading no market check at the market
    // floor off, one keeping the night's best few at that many a night, from 21.1 one whose trade gate reads the plan at
    // the nearest bands or the ladder's first tranche at that plan, which the ideas' run reads for every candidate, and
    // from 21.4 one leaving off a business the SEC's facts as first filed read deteriorating walked over the listings
    // whose state on the night read anything else or none, the state read off the catalogue's own function over the facts
    // filed before each session. A version reading a business's reported quarters, the analysts' estimates or sector
    // leadership is kept with the reading it lacks, which the history holds no reading of.
    // see: The seventh swing family candidate leaves off a member whose business the SEC's facts as first filed read deteriorating through the ledger's catalogue, and the nine are registered again at 21.4 with the eight unchanged versions keeping their records
    // Asked for none of the walks beside it, the live rule is walked alone, as the verdict sums list its trades.
    public static IEnumerable<RuleUnderTest> LargePullbacks(RuleTestInputs inputs, bool beside = true)
    {
        var filedStates = inputs.FiledStateOf;

        foreach (var row in LiveFirst(inputs.Standing.Where(row => CandidateEvaluators.Find(row.Evaluator) is SwingFilterRule)))
        {
            var p = CandidateEvaluator.Read(row.Parameters);
            var live = FamilyRecords.IsLive(row.Candidate);
            var leavesOff = p.GetValueOrDefault(SwingFilterRule.SkipDeterioratingParameter) == 1;
            var readsFiled = p.GetValueOrDefault(SwingFilterRule.FiledStateParameter) == 1;
            var why = leavesOff && !readsFiled ? BusinessState
                : leavesOff && filedStates is null ? FiledStateUnread
                : p.GetValueOrDefault(SwingFilterRule.RaisedEstimatesParameter) == 1 ? Estimates
                : p.GetValueOrDefault(SwingFilterRule.LeaderSectorsParameter) > 0 ? Leadership
                : inputs.Filter is null ? NoFilterVersion
                : RuleWalk.CannotHold(SetupFamilies.Pullback, HooksOf(p));

            if (why is not null)
            {
                yield return new RuleUnderTest(SetupFamilies.Pullback, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, SweepIdeas.Cap, Why: why);

                continue;
            }

            var filter = inputs.Filter!.Value;
            var settings = SwingFilterRule.SettingsOf(p);

            if (p.GetValueOrDefault(SwingFilterRule.MarketGateParameter, 1) == 0)
            {
                settings = settings with { BreadthFloor = SweepGrid.MarketOff };
            }

            var perNight = p.GetValueOrDefault(SwingFilterRule.BestOfParameter) is > 0 and var best ? (int)best : SetupFamilies.ListedANight;
            var approved = live ? inputs.Approved.GetValueOrDefault(SetupFamilies.Pullback) : null;
            var standing = OwnHooksOn(approved, p);
            var walk = RuleWalk.LargeSwingFilter(inputs.Read, filter.History, filter.Version, settings, inputs.Progress, standing, inputs.Readings, inputs.Trees, perNight, PlanOf(p));

            // The version leaving off a deteriorating business is walked over the listings its state keeps, each read on
            // the listing's own session, so its trades are the live filter's less the stocks it leaves off that night.
            var own = leavesOff
                ? walk.Keeping(at => !string.Equals(filedStates!(walk.Listings[at].Name, walk.Listings[at].Session), Core.Quarters.FundamentalState.Deteriorating, StringComparison.Ordinal))
                : walk.Own;

            yield return new RuleUnderTest(SetupFamilies.Pullback, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, walk.Cap, Units(own))
            {
                Beside = live && beside ? PullbackBeside(inputs, filter, settings, p, approved, standing) : null,
            };
        }
    }

    // From 23.10's second part the hooks a swing filter rule is walked at: those an approval stored for the live rule, with the
    // plan the rule's own registration states on top of them, as the night keeps its picks under it.
    // see: The S&P 500's swing filter reads the hooks its night keeps a pick under, and its heavyweight book a book's
    internal static LoopChange? OwnHooksOn(LoopChange? approved, IReadOnlyDictionary<string, double> p)
    {
        var own = p.Where(pair => RuleHooks.IsHook(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        return own.Count == 0 ? approved : LoopChange.OfHooks(own).OnTopOf(approved);
    }

    // What a swing rule of the S&P 500 stands at as its live registration states it, the rule the night trades: the pullback's
    // hooks and plan on top of the setting an approval stored, and the breakout's or the drift's places on its grid with its
    // floor under the stop and its hooks. A family whose rule is read on no grid, the dip and the books among them, one with no live
    // rule, and one stating a level off the grid or a switch of the market's, stands at the setting the approval stored.
    // see: A monthly test measures the rule trading at its start and the page names the revision it measured
    public static LoopChange? LargeStanding(string family, RegisterRow? live, LoopChange? approved)
    {
        if (live is null)
        {
            return approved;
        }

        var p = CandidateEvaluator.Read(live.Parameters);

        if (family == SetupFamilies.Pullback)
        {
            return OwnHooksOn(approved, p);
        }

        if (family is not (BreakoutRule.Name or DriftRule.Name))
        {
            return approved;
        }

        var (grid, values, floor) = GridOf(family, p);
        var places = IndexNightRead.Places(grid, values);

        return places.Any(place => place < 0) || !MarketSwitches.Of(p).Equals(MarketSwitches.None)
            ? approved
            : new LoopChange(places, grid.Key(places), floor > 0 ? floor : null, HooksOf(p));
    }

    // The filter settings the S&P 500's live pullback states, its market check off where it reads none; the filter's open
    // version's where no live rule of it stands.
    public static FilterSettings LargeSettings(RegisterRow? live, FilterSettings open)
    {
        if (live is null || CandidateEvaluators.Find(live.Evaluator) is not SwingFilterRule)
        {
            return open;
        }

        var p = CandidateEvaluator.Read(live.Parameters);
        var settings = SwingFilterRule.SettingsOf(p);

        return p.GetValueOrDefault(SwingFilterRule.MarketGateParameter, 1) == 0 ? settings with { BreadthFloor = SweepGrid.MarketOff } : settings;
    }

    // From 23.10's second part, on the operator's order of 2026-11-13, the S&P 500 pullback's live rule's walks beside it, each
    // unregistered and written nowhere, the family keeping nine: today's plan where it trades another; its graded exposure at
    // the floor its market check reads, its listings read with that check open, and its target standing as a sell order, each
    // on today's plan as their walks read it; its two widenings of 2026-11-07, the uptrend's strength floor at 0.40 and the turn
    // up within 5 sessions, each at the plan it trades; and the tight-stop skip on today's plan, where it was measured, a
    // listing whose stop stands within one typical move of its buy not listed.
    // see: The S&P 500's swing filter reads the hooks its night keeps a pick under, and its heavyweight book a book's
    static IReadOnlyList<(string Words, IReadOnlyList<(int Entry, double? Edge)> Units)> PullbackBeside(
        RuleTestInputs inputs,
        (string Version, FilterSettings Settings, LargePullback History) filter,
        FilterSettings settings,
        IReadOnlyDictionary<string, double> p,
        LoopChange? approved,
        LoopChange? standing)
    {
        var beside = new List<(string, IReadOnlyList<(int Entry, double? Edge)>)>();
        var plan = PlanOf(p);
        var planned = RuleHooks.Of(p).Plan is not null;

        RuleWalk Walk(FilterSettings at, LoopChange? hooks) =>
            RuleWalk.LargeSwingFilter(inputs.Read, filter.History, filter.Version, at, inputs.Progress, hooks, inputs.Readings, inputs.Trees, SetupFamilies.ListedANight, plan);

        var today = planned ? Walk(settings, approved) : null;

        if (today is not null)
        {
            beside.Add((PullbackBesideWords.TodaysPlan, Units(today.Own)));
        }

        var onToday = today ?? Walk(settings, approved);

        if (p.GetValueOrDefault(SwingFilterRule.MarketGateParameter, 1) == 1 && inputs.Readings is not null)
        {
            var exposed = LoopChange.OfHooks(ExposureProcedures.Exposed(LoopChange.NoHooks, settings.BreadthFloor)).OnTopOf(approved);

            beside.Add((PullbackBesideWords.Exposure(settings.BreadthFloor), Units(Walk(settings with { BreadthFloor = SweepGrid.MarketOff }, exposed).Own)));
        }

        // The walk's listings are the history's at the settings, in the same order, each stating its stop's distance in typical
        // moves.
        var listings = filter.History.Listings(settings, plan);

        beside.Add((PullbackBesideWords.StandingTarget, Units(onToday.Under(ExitMenu.Swing.Single(choice => choice.Kind == ExitKind.Standing)))));
        beside.Add((PullbackBesideWords.StrengthWidened(PullbackWidenedStrength), Units(Walk(settings with { StrengthFloor = PullbackWidenedStrength }, standing).Own)));
        beside.Add((PullbackBesideWords.ArrivalWidened(PullbackWidenedArrival), Units(Walk(settings with { ArrivalSessions = PullbackWidenedArrival }, standing).Own)));
        beside.Add((PullbackBesideWords.TightStop, Units(onToday.Keeping(at => !TightStop(listings[at].StopMoves)))));

        return beside;
    }

    // From 23.10's second part the two widenings of the S&P 500 pullback proposed on 2026-11-07, the uptrend's strength floor and
    // the sessions the turn up may arrive within.
    public const double PullbackWidenedStrength = 0.40;

    public const int PullbackWidenedArrival = 5;

    // From 23.10's second part the low end of a pullback's stop the tight-stop skip walks it at, one typical move under the buy.
    public const double PullbackTightStopLow = 1;

    // From 23.10's second part the tight-stop skip's test: a stop standing within one typical move of the buy.
    // see: The tight-stop skip is walked unregistered on today's plan where it was measured, taking no family's place
    public static bool TightStop(double stopMoves) => stopMoves < 1;

    // From 21.1 the plan a swing filter version's trade gate reads, from its trade parameter: the ladder's first tranche,
    // the plan at the nearest bands, or section 10's, the live plan.
    public static PlanRule PlanOf(IReadOnlyDictionary<string, double> p) => p.GetValueOrDefault(SwingFilterRule.TradeParameter, 2) switch
    {
        0 => PlanRule.Ladder,
        1 => PlanRule.NearestBands,
        _ => PlanRule.Clear,
    };

    // The S&P 400's or 600's pullback: its live rule where a freeze registered one, its provisional rule otherwise, and
    // each registered rule at its dials on the extended grid.
    static IEnumerable<RuleUnderTest> IndexPullbacks(RuleTestInputs inputs, RuleWalk provisional, Func<IdeaReplay> candidates)
    {
        var rows = IndexRows(inputs, SetupFamilies.Pullback);

        if (!rows.Any(row => FamilyRecords.IsLive(row.Candidate)))
        {
            yield return new RuleUnderTest(SetupFamilies.Pullback, RuleRows.ProvisionalRule, Provisional, provisional.Current, LoopProcedures.Risks, provisional.Cap, Units(provisional.Own));
        }

        foreach (var row in LiveFirst(rows))
        {
            var p = CandidateEvaluator.Read(row.Parameters);

            // From 21.1 a rule stating a level the extended grid's walk does not read, its market check's floor or the
            // profit and cover check among them, is walked by its search's own reading at every level it states.
            if (CandidateEvaluators.Find(row.Evaluator) is IndexRuleCandidate own && ReadsOwnSweep(own, p))
            {
                var tested = ThroughOwnSearch(inputs.Own?.Pullback, own, row, p, inputs.Readings);

                // From 23.10's second part, on the operator's answer of 2026-11-13, the S&P 600 pullback's live rule carries the
                // tight-stop skip beside it, unregistered and written nowhere so its family's free places stay for its plan: its
                // own search at its setting with the stop's low end at one typical move, as the skip was measured on 2026-11-06,
                // on the plan its search walks.
                // see: The tight-stop skip is walked unregistered on today's plan where it was measured, taking no family's place
                if (inputs.Read.Index == Core.Providers.FundHoldings.SmallCapIndex && StandingOf(row) == Live
                    && p.GetValueOrDefault(IndexPullbackCandidate.StopLowParameter) < PullbackTightStopLow
                    && ThroughOwnSearch(inputs.Own?.Pullback, own, row, new Dictionary<string, double>(p, StringComparer.Ordinal) { [IndexPullbackCandidate.StopLowParameter] = PullbackTightStopLow }, inputs.Readings) is { Trades: { } skipped })
                {
                    tested = tested with { Beside = [(DriftConditionWords.TightStopPullback, skipped)] };
                }

                yield return tested;

                continue;
            }

            if (DialsOf(p) is not { } dials)
            {
                yield return new RuleUnderTest(SetupFamilies.Pullback, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, SweepIdeas.Cap, Why: OffTheGrid);

                continue;
            }

            if (RuleWalk.CannotHold(SetupFamilies.Pullback, HooksOf(p)) is { } unheld)
            {
                yield return new RuleUnderTest(SetupFamilies.Pullback, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, SweepIdeas.Cap, Why: unheld);

                continue;
            }

            var walk = RuleWalk.Pullback(inputs.Read, inputs.Market, inputs.Progress, LoopChange.OfHooks(HooksOf(p)), inputs.Readings, inputs.Trees, dials, candidates());

            yield return new RuleUnderTest(SetupFamilies.Pullback, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, walk.Cap, Units(walk.Own));
        }
    }

    // From 21.1 a registered pullback walked by its search's own reading of the index's history at the setting and every
    // level its registration states, as its record is replayed: every candidate's plan bought at the open after its listing
    // and charged its round trip, the stages' own walk with one open trade a stock, each kept pick's result less the same
    // plan on every member that session; kept with why where the search reads no such setting or the run laid out no
    // reading.
    // see: Every registered rule is walked by the per-rule test at what it reads, and one the history cannot walk names what judges it instead
    // A pick of a search's own reading is a trade under an exit where the reading ended it won, lost or out of sessions with
    // its multiple and its benchmark read and a fill clear of the stop floor; a pick of the long history's years before the
    // sweep's first scored year among them, its year counted back from that one below nothing, the sweep's eight years
    // still ending at its last.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    public static bool OwnTrade(SweepPlanOutcomes plan, int year, int exit, float floor) =>
        year < SweepFigures.Years
        && plan.Code[exit] is SweepPlanOutcomes.Win or SweepPlanOutcomes.Loss or SweepPlanOutcomes.Unresolved
        && !float.IsNaN(plan.Multiple[exit])
        && !float.IsNaN(plan.Benchmark[exit])
        && plan.IsATradeAt(exit, floor);

    // Such a trade's edge over the same plan on every member, none where the pick is no trade.
    public static double? OwnEdge(SweepPlanOutcomes plan, int year, int exit, float floor) =>
        OwnTrade(plan, year, exit, floor) ? plan.EdgeAt(exit) : null;

    public static RuleUnderTest ThroughOwnSearch(IndexSweepRunner.OwnPullbackRead? own, IndexRuleCandidate evaluator, RegisterRow row, IReadOnlyDictionary<string, double> p, LoopReadings? readings = null)
    {
        RuleUnderTest Kept(string why) => new(SetupFamilies.Pullback, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, SweepIdeas.Cap, Why: why);

        if (own is null)
        {
            return Kept(NoOwnRead);
        }

        var (at, refused) = RuleReplay.OwnPullback(own, evaluator, p);

        if (at is null)
        {
            return Kept(refused!);
        }

        // A rule stating a plan is walked under it, as its orders trade: its own list of the night, five at most with one order a
        // stock, each bought where its plan's level trades within its window and sold where its plan sells.
        // see: A long test and its account from 2019 trade as the live orders do
        if (RuleHooks.Of(HooksOf(p)) is { Plan: not null, Exposure: null })
        {
            return new RuleUnderTest(SetupFamilies.Pullback, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, SweepIdeas.Cap, Units(RuleWalk.OwnPullback(own, at, row.Candidate, HooksOf(p), readings).Own));
        }

        // From the January pin move a rule stating a time limit or a cap a night of its own, which the search's own reading
        // walks at its family's.
        // see: Each price family's time limit and cap a night are registered settings, today's where a rule states none
        if (RuleHooks.Of(HooksOf(p)) is { TimeLimit: not null } or { PerNight: not null })
        {
            return Kept(OwnSearchHoldsItsOwn);
        }

        // From 21.16 a pullback stating the graded exposure is walked with its market check off, each night's picks as its
        // exposure allows.
        // see: The pullback's and the dip's graded exposure stand in their market check's place as a variant, walked as the breakout's and the drift's are
        if (RuleHooks.Of(HooksOf(p)) is { Exposure: not null } hooks)
        {
            return GradedOwnPullback(readings, own, evaluator, p, hooks) is { } graded
                ? new RuleUnderTest(SetupFamilies.Pullback, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, SweepIdeas.Cap, graded)
                : Kept(NoOwnRead);
        }

        var (design, picks) = own.Under(at.Levels);
        var setting = own.SettingUnder(at.Point, at.Levels);
        var walked = new HashSet<(int Name, int Session)>();

        SweepStages.Measures(picks, design, setting, own.Space.Conditions(at.Point), own.Nights, walked);

        var exit = design.ExitIndex;
        var floor = SweepStages.StopFloor(setting);
        var units = new List<(int Entry, double? Edge, bool LeftOut)>();

        foreach (var pick in picks)
        {
            if (!walked.Remove((pick.Name, pick.Session)))
            {
                continue;
            }

            units.Add((pick.Session, OwnEdge(pick.Plan, pick.Year, exit, floor), own.LeftOut(pick.Plan, exit)));
        }

        return new RuleUnderTest(SetupFamilies.Pullback, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, SweepIdeas.Cap, OwnUnits(own, units));
    }

    // A pullback's picks as units in their sessions' order, those its search's reading left out apart from them.
    static IReadOnlyList<(int Entry, double? Edge)> OwnUnits(IndexSweepRunner.OwnPullbackRead own, IEnumerable<(int Entry, double? Edge, bool LeftOut)> units)
    {
        var inOrder = units.OrderBy(unit => unit.Entry);

        return own.LeavesOut ? GatedUnits.Of(inOrder, unit => (unit.Entry, unit.Edge), unit => unit.LeftOut) : [.. inOrder.Select(unit => (unit.Entry, unit.Edge))];
    }

    // An index rule's dials on the extended grid, a pullback reading no market check at the market floor off; none where
    // a dial's value is off the grid.
    public static DialSetting? DialsOf(IReadOnlyDictionary<string, double> p)
    {
        var grid = SweepGrid.Extended;
        var market = p.GetValueOrDefault(IndexPullbackCandidate.MarketParameter) == 0 || p.GetValueOrDefault(IndexRuleCandidate.LargeBreadthParameter) == IndexRuleCandidate.NoMarketCheck
            ? SweepGrid.MarketOff
            : p[IndexPullbackCandidate.MarketParameter];
        var dryUp = p[IndexPullbackCandidate.DryUpParameter] is var ceiling && (ceiling == 0 || ceiling >= 1e9) ? SweepGrid.Off : ceiling;
        int[] at =
        [
            SweepGrid.IndexOf(grid.StrengthBars, p[IndexPullbackCandidate.StrengthParameter]),
            SweepGrid.IndexOf(grid.DepthLows, p[IndexPullbackCandidate.DepthLowParameter]),
            SweepGrid.IndexOf(grid.DepthHighs, p[IndexPullbackCandidate.DepthHighParameter]),
            SweepGrid.IndexOf(grid.DryUpCeilings, dryUp),
            SweepGrid.IndexOf(grid.Freshness, (int)p[IndexPullbackCandidate.FreshnessParameter]),
            SweepGrid.IndexOf(grid.RewardToRiskFloors, p[IndexPullbackCandidate.RewardToRiskParameter]),
            grid.StopBounds.ToList().IndexOf((p[IndexPullbackCandidate.StopLowParameter], p[IndexPullbackCandidate.StopHighParameter])),
            SweepGrid.IndexOf(grid.MarketFloors, market),
            SweepGrid.IndexOf(grid.BandStrengths, (int)p[IndexPullbackCandidate.BandParameter]),
        ];

        return at.Any(one => one < 0) ? null : new DialSetting(at[0], at[1], at[2], at[3], at[4], at[5], at[6], at[7], at[8]);
    }

    // Why an index rule's levels keep the history from walking it: a level the walk does not read moved from the one it
    // reads, or the S&P 500's breadth; none where the walk reads them all. The walk reads the dollar floor at its
    // multiple of one, the lowest close, the profit gate and the index's own breadth at the filter's floor, or no market
    // check; from 20.11 a floor of the index's own breadth other than the filter's is a level it does not read.
    // see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose
    public static string? LevelsWhy(IReadOnlyDictionary<string, double> p, IReadOnlyList<string> dials)
    {
        if (p.GetValueOrDefault(IndexRuleCandidate.LargeBreadthParameter) == 1)
        {
            return LargeBreadth;
        }

        var unread = new List<string>();

        void Read(string name, double reads)
        {
            if (p.TryGetValue(name, out var stated) && stated != reads)
            {
                unread.Add(name);
            }
        }

        Read(IndexRuleCandidate.FloorsParameter, 1);
        Read(IndexRuleCandidate.LowestCloseParameter, Core.Prices.Statistic.FromPrice(MemberReadings.LowestPrice));
        Read(IndexRuleCandidate.QualityParameter, 1);

        if (p.GetValueOrDefault(IndexRuleCandidate.LargeBreadthParameter) == 0)
        {
            Read(IndexRuleCandidate.BreadthFloorParameter, FamilySweep.MarketFloor);
        }

        foreach (var name in new[] { IndexRuleCandidate.HoldParameter, IndexRuleCandidate.IndustryFallParameter, IndexRuleCandidate.FundOverSpyParameter, IndexRuleCandidate.CreditAverageParameter, IndexRuleCandidate.CreditChangeParameter }.Concat(dials))
        {
            Read(name, 0);
        }

        return unread.Count > 0 ? Unread(unread) : null;
    }

    // The hooks a rule's parameters state.
    static IReadOnlyDictionary<string, double> HooksOf(IReadOnlyDictionary<string, double> p) =>
        p.Where(pair => RuleHooks.IsHook(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    // An index family's standing rules the test reads, the rule of the day before a freeze kept in the background left out,
    // which no monthly test reads.
    // see: A freeze on the S&P 400 or 600 registers a market variant beside each swing rule and keeps the rule it replaces in the background for 63 sessions
    static RegisterRow[] IndexRows(RuleTestInputs inputs, string family) =>
        [.. inputs.Standing.Where(row => CandidateEvaluators.Find(row.Evaluator) is IndexRuleCandidate rule && rule.Index == inputs.Read.Index && rule.SetupFamily == family && !FamilyRecords.IsBackground(row.Candidate))];

    // The breakout or the drift: on the S&P 500 each registered rule, on the S&P 400 or 600 its live rule or its
    // provisional one and each registered rule, each at its places on its sweep's grid.
    static IEnumerable<RuleUnderTest> Swings(RuleTestInputs inputs, string family)
    {
        var read = inputs.Read;
        var large = read.Index == WalkForwardTester.LargeIndex;
        RegisterRow[] rows = large
            ? [.. inputs.Standing.Where(row => CandidateEvaluators.Find(row.Evaluator) is FamilyRuleEvaluator { Family: var own } evaluator && evaluator is not IndexRuleCandidate && own == family)]
            : IndexRows(inputs, family);

        if (!large && !rows.Any(row => FamilyRecords.IsLive(row.Candidate)))
        {
            var provisional = RuleWalk.Swing(read, family, false, inputs.Approved.GetValueOrDefault(family), inputs.Readings, inputs.Trees);

            yield return new RuleUnderTest(family, RuleRows.ProvisionalRule, Provisional, provisional.Current, LoopProcedures.Risks, provisional.Cap, Units(provisional.Own));
        }

        (bool[] Average, bool[] Vix)? switches = large ? SwitchesOf(read, inputs.Market) : null;

        foreach (var row in LiveFirst(rows))
        {
            yield return SwingAt(inputs, family, row, large, switches);
        }
    }

    // The index's two switches a registration may read, on each session of the calendar: the index above its 200-session
    // average and the VIX under its close 10 sessions before, each read on the session's close as the ideas' run reads it.
    static (bool[] Average, bool[] Vix) SwitchesOf(LoopRead read, IReadOnlyList<SweepMarketSeries> market)
    {
        var sessions = read.Calendar.Length;
        var index = SweepIdeas.OnCalendar(market.FirstOrDefault(one => one.Series == "GSPC"), read.Calendar);
        var vix = SweepIdeas.OnCalendar(market.FirstOrDefault(one => one.Series == "VIX"), read.Calendar);
        var passes = SweepIdeas.Switches(new double[sessions], new int[sessions], new int[sessions], index, vix);

        return (passes[(int)MarketSwitch.IndexOverTwoHundred], passes[(int)MarketSwitch.VixFalling]);
    }

    // A breakout's or a drift's registration as its sweep's grid reads it: the grid, each dial's value, and the drift's
    // stop floor in typical moves, none for the breakout.
    static (FamilyGrid Grid, double[] Values, double Floor) GridOf(string family, IReadOnlyDictionary<string, double> p)
    {
        var breakout = family == BreakoutRule.Name;

        static double Ceiling(double value) => value >= 1e9 ? double.PositiveInfinity : value;

        double[] values = breakout
            ? [p[BreakoutCandidate.HighSessionsParameter], p[BreakoutCandidate.VolumeMultipleParameter], Ceiling(p[BreakoutCandidate.RangeCeilingParameter]), p[BreakoutCandidate.StopMovesParameter]]
            : [p[DriftCandidate.WindowSessionsParameter], p[DriftCandidate.ReactionMovesParameter], p[DriftCandidate.VolumeMultipleParameter], p.GetValueOrDefault(DriftCandidate.TargetRiskMultipleParameter, p.GetValueOrDefault(IndexDriftCandidate.TargetMultipleParameter))];

        return (breakout ? BreakoutSweep.Grid : DriftSweep.Grid, values, breakout ? 0 : p.GetValueOrDefault(DriftCandidate.StopFloorMovesParameter, p.GetValueOrDefault(IndexDriftCandidate.StopFloorParameter)));
    }

    // From 21.5 an S&P 400's or 600's frozen breakout or drift as the engines read it, at the setting and every level its
    // registration states: on the extended grid's walk where that walk reads its levels, and otherwise over its sweep's own
    // reading of the index's history, which the caller lays out; or why the history cannot walk it.
    // see: The engines test a frozen rule at the levels it states, and a frozen rule's setting moves only by a freeze
    public static (RuleWalk? Walk, string? Why) LiveSwingWalk(LoopRead read, string family, RegisterRow row, IndexSweepRunner.OwnSwingRead? own, LoopReadings? readings, Func<long, TreeModel?>? trees)
    {
        if (CandidateEvaluators.Find(row.Evaluator) is not IndexRuleCandidate evaluator)
        {
            return (null, $"its rule runs on '{row.Evaluator}', which no S&P 400 or 600 swing family carries");
        }

        var p = Unversioned(CandidateEvaluator.Read(row.Parameters));
        var hooks = HooksOf(p);
        var words = FamilyRecords.IsLive(row.Candidate) ? row.Candidate[FamilyRecords.LivePrefix.Length..] : row.Candidate;

        if (ReadsOwnSweep(evaluator, p))
        {
            if (own is null)
            {
                return (null, NoOwnRead);
            }

            var (at, refused) = RuleReplay.OwnSwing(own, evaluator, p);

            return at is null ? (null, refused) : (RuleWalk.OwnSwing(read, own, at.Setting, at.Levels, words, hooks, readings, trees), null);
        }

        var (grid, values, floor) = GridOf(family, p);
        var places = IndexNightRead.Places(grid, values);

        if (places.Any(place => place < 0))
        {
            return (null, OffTheGrid);
        }

        var change = new LoopChange(places, grid.Key(places), floor > 0 ? floor : null, hooks);

        return (RuleWalk.Swing(read, family, false, change, readings, trees, marketOff: p.GetValueOrDefault(IndexRuleCandidate.LargeBreadthParameter) == IndexRuleCandidate.NoMarketCheck), null);
    }

    // From 21.5 an S&P 400's or 600's frozen pullback as the engines read it: at its dials on the extended grid with its
    // hooks, where that grid's walk reads every level it states; or why it cannot, a level only its search's own reading
    // walks, which no engine's walk reads.
    // see: The engines test a frozen rule at the levels it states, and a frozen rule's setting moves only by a freeze
    public static (RuleWalk? Walk, string? Why) LivePullbackWalk(LoopRead read, IReadOnlyList<SweepMarketSeries> market, RegisterRow row, Action<string> progress, LoopReadings? readings, Func<long, TreeModel?>? trees, IdeaReplay candidates, IndexSweepRunner.OwnPullbackRead? ownRead = null)
    {
        var p = CandidateEvaluator.Read(row.Parameters);

        if (RuleWalk.CannotHold(SetupFamilies.Pullback, HooksOf(p)) is { } unheld)
        {
            return (null, unheld);
        }

        // From 21.16 one stating a level only its search's own reading walks is read by the engines over that reading.
        // see: Every change the engines propose is one its family's night reads, so each is put to the operator
        if (CandidateEvaluators.Find(row.Evaluator) is IndexRuleCandidate own && ReadsOwnSweep(own, p))
        {
            if (ownRead is null)
            {
                return (null, NoOwnRead);
            }

            var (at, refused) = RuleReplay.OwnPullback(ownRead, own, p);
            var words = FamilyRecords.IsLive(row.Candidate) ? row.Candidate[FamilyRecords.LivePrefix.Length..] : row.Candidate;

            return at is null ? (null, refused) : (RuleWalk.OwnPullback(ownRead, at, words, HooksOf(p), readings, trees), null);
        }

        return DialsOf(p) is { } dials
            ? (RuleWalk.Pullback(read, market, progress, LoopChange.OfHooks(HooksOf(p)), readings, trees, dials, candidates), null)
            : (null, OffTheGrid);
    }

    static RuleUnderTest SwingAt(RuleTestInputs inputs, string family, RegisterRow row, bool large, (bool[] Average, bool[] Vix)? switches)
    {
        var p = CandidateEvaluator.Read(row.Parameters);
        var breakout = family == BreakoutRule.Name;
        var (grid, values, floor) = GridOf(family, p);
        var places = IndexNightRead.Places(grid, values);
        var hooks = HooksOf(p);
        var marketSwitches = large ? MarketSwitches.Of(p) : MarketSwitches.None;
        string[] dials = breakout
            ? [IndexBreakoutCandidate.NearnessParameter, IndexBreakoutCandidate.RecencyParameter, IndexBreakoutCandidate.HighVolumeParameter]
            : [IndexDriftCandidate.WideWindowParameter, IndexDriftCandidate.PeersParameter, IndexDriftCandidate.EntryParameter, IndexDriftCandidate.RevenueGrewParameter];
        if (NotWalkedYet(family, row, inputs.Tones) is { } kept)
        {
            return kept;
        }

        // From 21.1 an S&P 400 or 600 rule stating a level the extended grid's walk does not read is walked by its sweep's
        // own reading at every level it states, the tone condition read over the listings those keep.
        if (!large && CandidateEvaluators.Find(row.Evaluator) is IndexRuleCandidate own && ReadsOwnSweep(own, p))
        {
            return ThroughOwnSweep(inputs, family, row, own, p);
        }

        var version = ReleaseTone.VersionOf(p);
        var releases = version > 0 ? inputs.Tones!.Of(version) : null;

        var why = (large ? null : LevelsWhy(p, dials))
            ?? (places.Any(place => place < 0) ? OffTheGrid : null)
            ?? (marketSwitches.IndexAverageSessions is not (0 or SweepIdeas.SlowAverage) || marketSwitches.VixLookbackSessions is not (0 or SweepIdeas.Lookback) ? Switches : null)
            ?? (hooks.Count > 0 && !marketSwitches.Equals(MarketSwitches.None) ? HooksAndSwitch : null);

        if (why is not null)
        {
            return new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, 0, Why: why);
        }

        var change = new LoopChange(places, grid.Key(places), floor > 0 ? floor : null, hooks);
        var walk = RuleWalk.Swing(inputs.Read, family, large, change, inputs.Readings, inputs.Trees, marketOff: !large && p.GetValueOrDefault(IndexRuleCandidate.LargeBreadthParameter) == IndexRuleCandidate.NoMarketCheck);

        // From 21.7 the expected value of the setups like each listing, matched inside each fold among what ended before
        // it: a rule ordered by it is walked by it, and a live or provisional rule whose family on the index registers no
        // order by it has that order walked beside it unregistered and written nowhere.
        // see: An order by the expected value of the setups like each pick is registered where its family has room and its step can hand the figure, and walked unregistered elsewhere
        walk.ExpectedOf = inputs.Like?.For(family, walk, inputs.Read);

        if (RuleHooks.Of(hooks).ReadsExpected && walk.ExpectedOf is null)
        {
            return new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, 0, Why: NoExpected);
        }

        var expected = StandingOf(row) != Variant && walk.ExpectedOf is not null && !RegistersExpected(inputs, row, family)
            ? Units(walk.Hooked(ExpectedOrder, _ => []))
            : null;

        // From 21.9 a live or provisional rule whose family on the index registers no graded exposure has its exposure
        // walked beside it unregistered, at the floor its market check reads, its listings read with that check open.
        // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
        (IReadOnlyList<(int Entry, double? Edge)>? Units, double? Floor) exposure = (null, null);

        if (StandingOf(row) != Variant && !RegistersExposure(inputs, row) && marketSwitches.Equals(MarketSwitches.None)
            && ExposureProcedures.FloorOf(CandidateEvaluators.Find(row.Evaluator), p) is { } exposureFloor)
        {
            exposure = (Units(RuleWalk.Swing(inputs.Read, family, large, change with { Hooks = ExposureProcedures.Exposed(hooks, exposureFloor) }, inputs.Readings, inputs.Trees).Own), exposureFloor);
        }

        // From 23.10's second part a live rule trading a plan has its walks that sell or skip as today's plan did walked on
        // today's plan, a plan's sale and an exit of the menu never standing together.
        // see: The S&P 500's swing filter reads the hooks its night keeps a pick under, and its heavyweight book a book's
        var today = RuleHooks.Of(hooks).Plan is not null && StandingOf(row) != Variant
            ? RuleWalk.Swing(inputs.Read, family, large, change with { Hooks = WithoutPlan(hooks) }, inputs.Readings, inputs.Trees, marketOff: !large && p.GetValueOrDefault(IndexRuleCandidate.LargeBreadthParameter) == IndexRuleCandidate.NoMarketCheck)
            : walk;

        // From 21.18 a live or provisional rule the standing target reaches whose family on the index registers no rule at
        // it, the S&P 500's drift, which holds nine, has its walk under the standing target walked beside it unregistered.
        // see: The target as a sell order standing from the buy is an exit of the menu, and its variant registers where its family has room
        var standingExit = ExitMenu.Swing.Single(choice => choice.Kind == ExitKind.Standing);
        var standingUnits = StandingOf(row) != Variant && ExitProcedures.StandsFor(inputs.Read.Index, family) && RuleHooks.Of(hooks).Exit == 0
            && !inputs.Standing.Any(other => other.Evaluator == row.Evaluator && RuleHooks.Of(CandidateEvaluator.Read(other.Parameters)).Exit == standingExit.Number)
                ? Units(today.Under(standingExit))
                : null;

        // From 23.10's second part, on the operator's order of 2026-11-13, the S&P 500 drift's live rule carries beside it,
        // each unregistered and written nowhere, its family keeping nine: the three conditions the entry check's measurement
        // of 2026-11-05 named on it, read from the ledger's catalogue, each alone at the plan it trades; the sales check as
        // measured on 2026-11-10; and the tight-stop skip on today's plan, where it was measured.
        // see: The entry check's readings join the ledger's catalogue at the second restart, read as of each setup's session
        // see: The tight-stop skip is walked unregistered on today's plan where it was measured, taking no family's place
        var beside = large && family == DriftRule.Name && StandingOf(row) == Live ? DriftBeside(inputs, walk, today, LargeDriftConditions) : null;

        bool Open(int at)
        {
            var session = walk.Listings[at].Session;

            return (marketSwitches.IndexAverageSessions == 0 || switches!.Value.Average[session])
                && (marketSwitches.VixLookbackSessions == 0 || switches!.Value.Vix[session]);
        }

        // A switched rule keeps the listings of sessions its switch stands open on, and from 20.8 the tone variant those
        // whose print's release passes its condition, as the night reads the condition after the switches.
        bool Kept(int at) =>
            (marketSwitches.Equals(MarketSwitches.None) || Open(at))
            && (releases is null || ToneHolds(inputs.Read, walk.Listings[at], releases, inputs.Tones!));

        // From 21.1 the tone variant's opposite, walked beside it unregistered and written nowhere: the listings its switches
        // keep whose print's release is read and fails the condition.
        bool KeptOpposite(int at) =>
            (marketSwitches.Equals(MarketSwitches.None) || Open(at))
            && releases is not null && ToneOpposite(inputs.Read, walk.Listings[at], releases, inputs.Tones!);

        var trades = marketSwitches.Equals(MarketSwitches.None) && releases is null ? walk.Own : walk.Keeping(Kept);
        var units = Units(trades);
        var tone = releases is null ? null : new ToneSides(version, inputs.Tones!.CutoffOf(version), units, Units(walk.Keeping(KeptOpposite)));

        // From 21.3 the drift's live or provisional rule carries the open floor's walk beside its own: the same listings
        // with a fill whose reward to risk at the open is under the floor skipped, its place on the night spent, as the
        // record command replays it, so the open floor is judged as a one-setting procedure against the rule.
        if (family == DriftRule.Name && StandingOf(row) != Variant)
        {
            var skipped = 0;
            var floored = walk.KeepingSkipping(
                marketSwitches.Equals(MarketSwitches.None) && releases is null ? null : Kept,
                listing =>
                {
                    var leaves = RuleReplay.LeavesUnder(OpenAfter(inputs.Read.Series[listing.Name], listing.Bar), listing, RuleRecorder.OpenFloor);

                    skipped += leaves ? 1 : 0;

                    return leaves;
                });

            return new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, walk.Cap, units, Tone: tone, OpenFloor: Units(floored), Skipped: skipped, Expected: expected, Exposure: exposure.Units, ExposureFloor: exposure.Floor) { StandingTarget = standingUnits, Beside = beside };
        }

        return new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, walk.Cap, units, Tone: tone, Expected: expected, Exposure: exposure.Units, ExposureFloor: exposure.Floor) { StandingTarget = standingUnits, Beside = beside };
    }

    // From 23.10's second part the hooks a rule stands at with its plan stated off, today's plan.
    static IReadOnlyDictionary<string, double> WithoutPlan(IReadOnlyDictionary<string, double> hooks) =>
        hooks.Where(pair => !PlanHook.Parameters.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    // From 23.10's second part the conditions the entry check's measurement of 2026-11-05 named, each tested alone: on the S&P
    // 500's drift the volume over 3 times normal, the gap over a typical day and the stretch of 2 to 4 typical days, read from
    // the ledger's catalogue; on the S&P 400's the volume alone; and on the S&P 600's the largest gain and the stretch over 4,
    // which its family has room to register.
    // see: The entry check's readings join the ledger's catalogue at the second restart, read as of each setup's session
    public static IReadOnlyList<(string Words, IReadOnlyDictionary<string, double> Hooks)> LargeDriftConditions { get; } =
    [
        (DriftConditionWords.Volume, new Dictionary<string, double>(StringComparer.Ordinal) { ["also_night_volume_ratio_above"] = 3 }),
        (DriftConditionWords.Gap, new Dictionary<string, double>(StringComparer.Ordinal) { ["also_gap_days_above"] = 1 }),
        (DriftConditionWords.Stretch, new Dictionary<string, double>(StringComparer.Ordinal) { ["also_stretch_days_above"] = 2, ["also_stretch_days_below"] = 4 }),
    ];

    public static IReadOnlyList<(string Words, IReadOnlyDictionary<string, double> Hooks)> MidDriftConditions { get; } =
    [
        (DriftConditionWords.Volume, new Dictionary<string, double>(StringComparer.Ordinal) { ["also_night_volume_ratio_above"] = 3 }),
    ];

    public static IReadOnlyList<(string Words, IReadOnlyDictionary<string, double> Hooks)> SmallDriftConditions { get; } =
    [
        (DriftConditionWords.LargestGain, new Dictionary<string, double>(StringComparer.Ordinal) { ["also_largest_gain_above"] = 1 }),
        (DriftConditionWords.StretchOver, new Dictionary<string, double>(StringComparer.Ordinal) { ["also_stretch_days_above"] = 4 }),
    ];

    // From 23.10's second part a live drift's walks beside it over the extended grid's walk: each condition alone at the plan the
    // rule trades, read from its listings' readings, a listing whose reading is not held kept off as a condition keeps it; the
    // sales check as measured, a listing whose quarters are not read kept off as the measurement counted it failing; and the
    // tight-stop skip over today's plan, a listing whose stop stands within one typical move of its buy not bought, its place
    // spent, as the measurement of 2026-11-06 skipped it.
    static IReadOnlyList<(string Words, IReadOnlyList<(int Entry, double? Edge)> Units)> DriftBeside(RuleTestInputs inputs, RuleWalk walk, RuleWalk today, IReadOnlyList<(string Words, IReadOnlyDictionary<string, double> Hooks)> conditions)
    {
        var beside = new List<(string, IReadOnlyList<(int Entry, double? Edge)>)>();
        var none = new double?[LedgerReadings.Count];

        if (inputs.Readings is not null)
        {
            foreach (var (words, hooks) in conditions)
            {
                beside.Add((words, Units(walk.Hooked(hooks, at => walk.ReadingsAt(at) ?? none))));
            }
        }

        if (inputs.Revenues is { } revenues)
        {
            beside.Add((DriftConditionWords.SalesCheck, Units(walk.Keeping(at => SalesGrewAt(inputs.Read, revenues, walk.Listings[at].Name, walk.Listings[at].Session)))));
        }

        beside.Add((DriftConditionWords.TightStop, Units(today.KeepingSkipping(null, listing => listing.Move > 0 && TightStop((listing.Entry - listing.Stop) / listing.Move)))));

        return beside;
    }

    // From 23.10's second part a live drift's walks beside it over its own sweep's reading: each condition alone over the listings
    // it keeps, a listing whose reading is not held kept off, and the sales check as measured, each bought at the open after its
    // listing and charged its round trip as the rule's own walk is.
    static IReadOnlyList<(string Words, IReadOnlyList<(int Entry, double? Edge)> Units)> OwnDriftBeside(RuleTestInputs inputs, IndexSweepRunner.OwnSwingRead own, IReadOnlyList<FamilyListing> listings, IReadOnlyList<(string Words, IReadOnlyDictionary<string, double> Hooks)> conditions)
    {
        var beside = new List<(string, IReadOnlyList<(int Entry, double? Edge)>)>();

        if (inputs.Readings is { } read)
        {
            foreach (var (words, hooks) in conditions)
            {
                var condition = RuleHooks.Of(hooks);

                beside.Add((words, Units(own, own.Costed(own.AtOpen(listings.Where(listing => condition.Passes(read.Of(listing.Name, listing.Bar, listing.Session)))), 1))));
            }
        }

        if (inputs.Revenues is { } revenues)
        {
            beside.Add((DriftConditionWords.SalesCheck, Units(own, own.Costed(own.AtOpen(listings.Where(listing => PlanPoints.SalesGrew(revenues.GetValueOrDefault(own.Series[listing.Name].Name.Ticker), own.Calendar[listing.Session]) == true)), 1))));
        }

        return beside;
    }

    // From 23.10's second part whether a listing's newest quarter first filed by its session sold more than the same quarter a year
    // before, as the drift's sales check of 2026-11-10 reads it; false where either is not read.
    static bool SalesGrewAt(LoopRead read, IReadOnlyDictionary<string, IReadOnlyList<QuarterRevenue>> revenues, int name, int session) =>
        PlanPoints.SalesGrew(revenues.GetValueOrDefault(read.Series[name].Name.Ticker), read.Calendar[session]) == true;

    // From 21.9 whether a rule of the family registered on the same index states the graded exposure.
    static bool RegistersExposure(RuleTestInputs inputs, RegisterRow row) =>
        inputs.Standing.Any(other => other.Evaluator == row.Evaluator && RuleHooks.Of(CandidateEvaluator.Read(other.Parameters)).Exposure is not null);

    // From 21.9 a rule's parameters with its market check off, which the exposure stands in the place of.
    static IReadOnlyDictionary<string, double> MarketOff(IReadOnlyDictionary<string, double> p) =>
        new Dictionary<string, double>(p, StringComparer.Ordinal) { [IndexRuleCandidate.LargeBreadthParameter] = IndexRuleCandidate.NoMarketCheck };

    // From 21.9 a rule's graded exposure walked over its sweep's own reading: its listings with the market check off, each
    // night's picks those its first listing's readings allow.
    static IReadOnlyList<(int Entry, double? Edge)>? GradedOwn(LoopReadings? readings, IndexSweepRunner.OwnSwingRead own, IndexRuleCandidate evaluator, IReadOnlyDictionary<string, double> p, RuleHooks hooks)
    {
        var (open, _) = RuleReplay.OwnSwing(own, evaluator, MarketOff(Unversioned(p)));

        return open is null
            ? null
            : Units(own, own.Costed(own.AtOpenGraded(own.ListingsUnder(open.Setting, open.Levels), listing => hooks.PicksUnder(readings?.Of(listing.Name, listing.Bar, listing.Session)) ?? 0), 1));
    }

    // From 21.16 a frozen S&P 400 or 600 pullback's graded exposure walked over its search's own reading: its picks with the
    // market check off, each night's taken in the night's own order, the reward to risk highest first and the ticker
    // breaking a tie, a stock an earlier pick still holds passed over, and as many kept as the first pick's readings allow.
    // see: The pullback's and the dip's graded exposure stand in their market check's place as a variant, walked as the breakout's and the drift's are
    static IReadOnlyList<(int Entry, double? Edge)>? GradedOwnPullback(LoopReadings? readings, IndexSweepRunner.OwnPullbackRead own, IndexRuleCandidate evaluator, IReadOnlyDictionary<string, double> p, RuleHooks hooks) =>
        GradedOwnPullback(own, evaluator, p, (name, session) =>
            Array.BinarySearch(own.Laid.Series[name].SessionAt, session) is var bar and >= 0 ? hooks.PicksUnder(readings?.Of(name, bar, session)) ?? 0 : 0);

    // The same walk with each night's picks the count handed for its first pick, by its stock and session.
    public static IReadOnlyList<(int Entry, double? Edge)>? GradedOwnPullback(IndexSweepRunner.OwnPullbackRead own, IndexRuleCandidate evaluator, IReadOnlyDictionary<string, double> p, Func<int, int, int> picksOn)
    {
        var (at, _) = RuleReplay.OwnPullback(own, evaluator, MarketOff(Unversioned(p)));

        if (at is null)
        {
            return null;
        }

        var (design, picks) = own.Under(at.Levels);
        var setting = own.SettingUnder(at.Point, at.Levels);
        var conditions = own.Space.Conditions(at.Point);
        var exit = design.ExitIndex;
        var floor = SweepStages.StopFloor(setting);
        var series = own.Laid.Series;
        var openUntil = new Dictionary<int, int>();
        var units = new List<(int Entry, double? Edge, bool LeftOut)>();

        foreach (var night in picks.Where(pick => pick.Corner.Passes(setting) && conditions.Passes(pick.Readings)).GroupBy(pick => pick.Session).OrderBy(group => group.Key))
        {
            SweepPick[] ordered = [.. night.OrderByDescending(pick => pick.Plan.RewardToRisk).ThenBy(pick => series[pick.Name].Name.Ticker, StringComparer.Ordinal)];
            var allowed = Math.Min(FamilySweep.PerNight, picksOn(ordered[0].Name, ordered[0].Session));
            var taken = 0;

            foreach (var pick in ordered)
            {
                if (taken == allowed)
                {
                    break;
                }

                if (openUntil.TryGetValue(pick.Name, out var held) && pick.Session <= held)
                {
                    continue;
                }

                openUntil[pick.Name] = pick.Session + pick.Plan.Ends[exit];
                units.Add((pick.Session, OwnEdge(pick.Plan, pick.Year, exit, floor), own.LeftOut(pick.Plan, exit)));
                taken++;
            }
        }

        return OwnUnits(own, units);
    }

    // From 21.9 a breakout's or a drift's graded exposure as the tester proposes it: on the S&P 500 the family's rule at the
    // market floor its sweep reads, and on the S&P 400 or 600 the frozen live rule at the floor its check reads, walked by
    // its sweep's own reading where it states a level only that reading walks; none for another family, a rule reading no
    // market check, or one off the grid with no reading of its own.
    // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
    public static (IReadOnlyList<(int Entry, double? Edge)> Units, double Floor)? ExposedUnits(LoopRead read, string family, bool large, RegisterRow? live, LoopChange? standing, IndexSweepRunner.OwnSwingRead? own, LoopReadings? readings, Func<long, TreeModel?>? trees)
    {
        if (family is not (BreakoutRule.Name or DriftRule.Name))
        {
            return null;
        }

        if (large)
        {
            var at = FamilySweep.MarketFloor;
            var change = standing ?? new LoopChange(null, null, null, LoopChange.NoHooks);

            return (Units(RuleWalk.Swing(read, family, true, change with { Hooks = ExposureProcedures.Exposed(change.Hooks, at) }, readings, trees).Own), at);
        }

        if (live is null || CandidateEvaluators.Find(live.Evaluator) is not IndexRuleCandidate evaluator)
        {
            return null;
        }

        var p = Unversioned(CandidateEvaluator.Read(live.Parameters));

        if (ExposureProcedures.FloorOf(evaluator, p) is not { } floor)
        {
            return null;
        }

        if (ReadsOwnSweep(evaluator, p))
        {
            return own is not null && GradedOwn(readings, own, evaluator, ExposureProcedures.Exposed(p, floor), RuleHooks.Of(ExposureProcedures.Exposed(LoopChange.NoHooks, floor))) is { } graded
                ? (graded, floor)
                : null;
        }

        var (grid, values, stopFloor) = GridOf(family, p);
        var places = IndexNightRead.Places(grid, values);

        return places.Any(place => place < 0)
            ? null
            : (Units(RuleWalk.Swing(read, family, false, new LoopChange(places, grid.Key(places), stopFloor > 0 ? stopFloor : null, ExposureProcedures.Exposed(HooksOf(p), floor)), readings, trees).Own), floor);
    }

    // From 21.16 a frozen S&P 400 or 600 pullback's graded exposure as the tester proposes it, at the floor its market check
    // reads: walked by its search's own reading where it states a level only that reading walks, and otherwise on the
    // extended grid with its market dial off; none where it reads no check, already stands at the exposure, or is off the
    // grid with no reading of its own.
    // see: The pullback's and the dip's graded exposure stand in their market check's place as a variant, walked as the breakout's and the drift's are
    public static (IReadOnlyList<(int Entry, double? Edge)> Units, double Floor)? PullbackExposedUnits(LoopRead read, IReadOnlyList<SweepMarketSeries> market, RegisterRow live, IndexSweepRunner.OwnPullbackRead? own, Action<string> progress, LoopReadings? readings, Func<long, TreeModel?>? trees, IdeaReplay candidates)
    {
        if (CandidateEvaluators.Find(live.Evaluator) is not IndexRuleCandidate evaluator)
        {
            return null;
        }

        var p = Unversioned(CandidateEvaluator.Read(live.Parameters));

        if (RuleHooks.Of(HooksOf(p)).Exposure is not null || ExposureProcedures.FloorOf(evaluator, p) is not { } floor)
        {
            return null;
        }

        if (ReadsOwnSweep(evaluator, p))
        {
            return own is not null && GradedOwnPullback(readings, own, evaluator, ExposureProcedures.Exposed(p, floor), RuleHooks.Of(ExposureProcedures.Exposed(LoopChange.NoHooks, floor))) is { } graded
                ? (graded, floor)
                : null;
        }

        return DialsOf(p) is { } dials
            ? (Units(RuleWalk.Pullback(read, market, progress, LoopChange.OfHooks(ExposureProcedures.Exposed(HooksOf(p), floor)), readings, trees, dials, candidates).Own), floor)
            : null;
    }

    // From 21.16 a live dip rule's graded exposure as the tester proposes it, at the breadth floor its market setting
    // reads, walked as the engines walk the dip with its market setting off; none where its setting reads no breadth or
    // it already stands at the exposure.
    // see: The pullback's and the dip's graded exposure stand in their market check's place as a variant, walked as the breakout's and the drift's are
    public static (IReadOnlyList<(int Entry, double? Edge)> Units, double Floor)? DipExposedUnits(LoopRead read, IndexSweepRunner.DipRead dip, RegisterRow live, LoopReadings? readings, Func<long, TreeModel?>? trees)
    {
        if (CandidateEvaluators.Find(live.Evaluator) is not DipCandidate evaluator || readings is null)
        {
            return null;
        }

        var parameters = DipCandidate.Renamed(CandidateEvaluator.Read(live.Parameters));
        var hooks = LoopRegistrations.HooksOf(evaluator, parameters);

        if (RuleHooks.Of(hooks).Exposure is not null || ExposureProcedures.FloorOf(evaluator, parameters) is not { } floor)
        {
            return null;
        }

        var open = new Dictionary<string, double>(parameters, StringComparer.Ordinal) { [DipCandidate.MarketParameter] = 0 };

        return (Units(RuleWalk.Dip(read, dip, open, string.Empty, ExposureProcedures.Exposed(hooks, floor), readings, trees).Own), floor);
    }

    // From 21.9 a live or provisional rule's graded exposure beside it, as the run prints it: its trades and their mean edge
    // after costs over the test years against the rule's own.
    public static string ExposureLine(RuleUnderTest rule, Func<int, bool> inTestYears)
    {
        static string Side(IReadOnlyList<(int Entry, double? Edge)> units, Func<int, bool> on)
        {
            var kept = units.Where(unit => on(unit.Entry)).ToArray();
            var edged = kept.Where(unit => unit.Edge is not null).ToArray();

            return edged.Length == 0
                ? FormattableString.Invariant($"{kept.Length} trade(s), none ended")
                : FormattableString.Invariant($"{kept.Length} trade(s) at {Core.SignedFigure.Of(edged.Average(unit => unit.Edge!.Value), "0.000")} risks");
        }

        return FormattableString.Invariant($"{rule.Family}, {rule.Rule}: its exposure graded at the breadth floor {rule.ExposureFloor:0.00}, walked unregistered and written nowhere, {Side(rule.Exposure!, inTestYears)} over the test years, against its own {Side(rule.Trades ?? [], inTestYears)}");
    }

    // From 23.10's second part each walk beside a live rule as the run prints it: what it changes, its trades and their mean
    // edge after costs over the test years against the rule's own, unregistered and written nowhere.
    public static IEnumerable<string> BesideLines(RuleUnderTest rule, Func<int, bool> inTestYears)
    {
        static string Side(IReadOnlyList<(int Entry, double? Edge)> units, Func<int, bool> on)
        {
            var kept = units.Where(unit => on(unit.Entry)).ToArray();
            var edged = kept.Where(unit => unit.Edge is not null).ToArray();

            return edged.Length == 0
                ? FormattableString.Invariant($"{kept.Length} trade(s), none ended")
                : FormattableString.Invariant($"{kept.Length} trade(s) at {Core.SignedFigure.Of(edged.Average(unit => unit.Edge!.Value), "0.000")} risks");
        }

        // From the operator's order of 2026-11-14 a live book's months at each stop and take-profit beside its own.
        static string Months(IReadOnlyList<(int Opens, double? Edge)> months, Func<int, bool> on)
        {
            var kept = months.Where(month => on(month.Opens) && month.Edge is not null).ToArray();

            return kept.Length == 0
                ? "no month ended"
                : FormattableString.Invariant($"{Core.SignedFigure.Of(kept.Average(month => month.Edge!.Value) * 100, "0.00")} points a month over {kept.Length} month(s)");
        }

        return (rule.Beside ?? []).Select(beside =>
            FormattableString.Invariant($"{rule.Family}, {rule.Rule}: {beside.Words}, walked unregistered and written nowhere, {Side(beside.Units, inTestYears)} over the test years, against its own {Side(rule.Trades ?? [], inTestYears)}"))
            .Concat((rule.BookBeside ?? []).Select(beside =>
                FormattableString.Invariant($"{rule.Family}, {rule.Rule}: {beside.Words}, walked unregistered and written nowhere, {Months(beside.Months, inTestYears)} over the test years, against its own {Months(rule.Months ?? [], inTestYears)}")));
    }

    // On the operator's ruling of 2026-11-14, item 4, a live book's stop and take-profit chosen on its months over the test years
    // from its family's first test year on the index to the year before 2019, the years the long test judges it on, its own and
    // each choice judged from 2019, in points a month; no choice where none holds a month in those years. A month's year is its
    // opening session's calendar year.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    public static string BookChoiceLine(RuleUnderTest rule, string index, IReadOnlyList<DateOnly> calendar, Func<int, bool> inTestYears)
    {
        static string Shown(double? points) => points is { } value ? FormattableString.Invariant($"{value:+0.00;-0.00;0.00}") : "none";

        var (first, from, early, late) = BookYears(rule.Family, index, calendar, inTestYears);
        var years = BookChosenYears(rule.Family, index);
        var own = rule.Months ?? [];
        var choices = rule.BookBeside ?? [];
        var best = BookChosen(rule, index, calendar, inTestYears);
        var chosen = choices.FirstOrDefault(one => one.Words == best);

        // On the operator's ruling of 2026-11-14 on the books, item 3, the book's own exit is the reference and cannot be chosen,
        // and a choice doing worse than it from 2019 says by how much, the take-profit standing either way.
        double? shortBy = best is not null && BookMean(chosen.Months, late) is { } at && BookMean(own, late) is { } ownAt && at < ownAt ? ownAt - at : null;

        return FormattableString.Invariant($"book choice: {rule.Family}, {rule.Rule}: its own {Shown(BookMean(own, early))} {years} over {BookCount(own, early)} month(s), {Shown(BookMean(own, late))} from {from} over {BookCount(own, late)}; ")
            + string.Join("; ", choices.Select(one => FormattableString.Invariant($"{one.Words} {Shown(BookMean(one.Months, early))} before, {Shown(BookMean(one.Months, late))} from")))
            + (best is not null
                ? FormattableString.Invariant($"; chosen {years}: {best}, {Shown(BookMean(chosen.Months, late))} points a month from {from} against its own {Shown(BookMean(own, late))}")
                    + (shortBy is { } by ? FormattableString.Invariant($", {by:0.00} points a month short of its own exit from {from}") : string.Empty)
                : FormattableString.Invariant($"; no choice holds a month {years}") + (first < from ? string.Empty : FormattableString.Invariant($", its family's first test year on the index being {first}")));
    }

    // The stop and take-profit a live book chooses in points a month on its months from its family's first test year on the index
    // to 2018, none where no choice holds a month there; on the operator's ruling of 2026-11-15 on the shapes never today's full
    // take-profit, which is walked beside as a reference.
    public static string? BookChosen(RuleUnderTest rule, string index, IReadOnlyList<DateOnly> calendar, Func<int, bool> inTestYears)
    {
        var early = BookYears(rule.Family, index, calendar, inTestYears).Early;

        return (rule.BookBeside ?? []).Where(one => !BookStops.IsTodaysFull(one.Words) && BookMean(one.Months, early) is not null).OrderByDescending(one => BookMean(one.Months, early)).Select(one => one.Words).FirstOrDefault();
    }

    // A book's years: the first it chooses on and the first it is judged on, and whether a month opening on a session falls in the
    // years it chooses on or those it is judged on, by the calendar year of its opening session.
    static (int First, int From, Func<int, bool> Early, Func<int, bool> Late) BookYears(string family, string index, IReadOnlyList<DateOnly> calendar, Func<int, bool> inTestYears)
    {
        var (first, from) = BookSplit(family, index);
        var chosenFrom = BookChosenFrom(family, index);

        return (first, from, opens => inTestYears(opens) && calendar[opens] >= chosenFrom && calendar[opens].Year < from, opens => inTestYears(opens) && calendar[opens].Year >= from);
    }

    // The first day a live book chooses on: its first year's first, and a heavyweights book's its family's first test year on
    // the index where that comes before the judged years, October 2018 where it does not.
    public static DateOnly BookChosenFrom(string family, string index) =>
        family == HeavyweightRule.Name ? HeavyweightsChosenFrom(index) : new DateOnly(BookSplit(family, index).First, 1, 1);

    static DateOnly HeavyweightsChosenFrom(string index) =>
        LongTest.FirstTestYear(HeavyweightRule.Name, index) is var year && year < HeavyweightsJudgedFrom ? new DateOnly(year, 1, 1) : HeavyweightsChosenFromDay;

    // The words for the years a live book chooses on, a heavyweights book's naming its first month.
    public static string BookChosenYears(string family, string index)
    {
        var (first, from) = BookSplit(family, index);
        var chosenFrom = BookChosenFrom(family, index);

        return first >= from
            ? FormattableString.Invariant($"before {from}")
            : chosenFrom.Month == 1
                ? FormattableString.Invariant($"from {first} to {from - 1}")
                : FormattableString.Invariant($"from {chosenFrom.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture)} to {from - 1}");
    }

    // The years a live book chooses its stop and take-profit on and is judged from: its family's first test year on the index to
    // 2018 and from 2019; and on the operator's answer of 2026-11-14 on the tables a heavyweights book 2019 to 2022 and from 2023,
    // from 24.8 on their word of 2026-11-20 chosen from October 2018, and on their word of that day on the older sectors the
    // S&P 400's and 600's from their family's first test years, the judged years unchanged.
    public static (int First, int From) BookSplit(string family, string index) =>
        family == HeavyweightRule.Name
            ? (HeavyweightsChosenFrom(index).Year, HeavyweightsJudgedFrom)
            : (LongTest.FirstTestYear(family, index), Core.History.LongLedger.StandingFrom.Year);

    public static DateOnly HeavyweightsChosenFromDay { get; } = new(2018, 10, 1);

    public const int HeavyweightsJudgedFrom = 2023;

    // A book's mean edge in points a month over the months a test holds, none where none holds an edge.
    static double? BookMean(IReadOnlyList<(int Opens, double? Edge)> months, Func<int, bool> on) =>
        months.Where(month => on(month.Opens) && month.Edge is not null).Select(month => month.Edge!.Value).DefaultIfEmpty(double.NaN).Average() is var mean && !double.IsNaN(mean) ? mean * 100 : null;

    static int BookCount(IReadOnlyList<(int Opens, double? Edge)> months, Func<int, bool> on) => months.Count(month => on(month.Opens) && month.Edge is not null);

    // From 21.18 a live rule's walk under the target standing as a sell order beside its own over the test years, walked
    // unregistered and written nowhere.
    public static string StandingLine(RuleUnderTest rule, Func<int, bool> inTestYears)
    {
        static string Side(IReadOnlyList<(int Entry, double? Edge)> units, Func<int, bool> on)
        {
            var kept = units.Where(unit => on(unit.Entry)).ToArray();
            var edged = kept.Where(unit => unit.Edge is not null).ToArray();

            return edged.Length == 0
                ? FormattableString.Invariant($"{kept.Length} trade(s), none ended")
                : FormattableString.Invariant($"{kept.Length} trade(s) at {Core.SignedFigure.Of(edged.Average(unit => unit.Edge!.Value), "0.000")} risks");
        }

        return FormattableString.Invariant($"{rule.Family}, {rule.Rule}: its target standing as a sell order, walked unregistered and written nowhere, {Side(rule.StandingTarget!, inTestYears)} over the test years, against its own {Side(rule.Trades ?? [], inTestYears)}");
    }

    // From 21.7 why a rule ordered by the expected value of the setups like each listing is not walked: the run holds no
    // fold score of its family on the index to match on.
    public const string NoExpected = "its order reads the expected value of the setups like each listing, and the run holds no fold score of its family on the index to match them on";

    // The order by the expected value of the setups like each listing, as a change sets it.
    static readonly IReadOnlyDictionary<string, double> ExpectedOrder = new Dictionary<string, double>(StringComparer.Ordinal) { [RuleHooks.ExpectedOrderParameter] = 1 };

    // Whether a rule of the family registered on the same index states the order by the expected value.
    static bool RegistersExpected(RuleTestInputs inputs, RegisterRow row, string family) =>
        inputs.Standing.Any(other => other.Evaluator == row.Evaluator && RuleHooks.Of(CandidateEvaluator.Read(other.Parameters)).ReadsExpected);

    // From 21.7 a live or provisional rule's order by the expected value of the setups like each listing beside its own
    // walk, as the run prints it: each walk's trades and their mean edge after costs over the test years.
    public static string ExpectedLine(RuleUnderTest rule, Func<int, bool> inTestYears)
    {
        static string Side(IReadOnlyList<(int Entry, double? Edge)> units, Func<int, bool> on)
        {
            var kept = units.Where(unit => on(unit.Entry)).ToArray();
            var edged = kept.Where(unit => unit.Edge is not null).ToArray();

            return edged.Length == 0
                ? FormattableString.Invariant($"{kept.Length} trade(s), none ended")
                : FormattableString.Invariant($"{kept.Length} trade(s) at {Core.SignedFigure.Of(edged.Average(unit => unit.Edge!.Value), "0.000")} risks");
        }

        return FormattableString.Invariant($"{rule.Family}, {rule.Rule}: ordered by the expected value of the setups like each listing, walked unregistered and written nowhere, {Side(rule.Expected!, inTestYears)} over the test years, against its own {Side(rule.Trades ?? [], inTestYears)}");
    }

    // The open of the session after a bar, which a trade is bought at from 19.10, none where the series holds none; the
    // record command's own reading of it.
    static double? OpenAfter(SweepSeries series, int bar) =>
        bar >= 0 && bar + 1 < series.Bars.Length && series.Bars[bar + 1].Open > 0m ? Core.Prices.Statistic.FromPrice(series.Bars[bar + 1].Open) : null;

    // From 21.3 the drift's rules standing on the index as the per-rule test walks them, the live or provisional rule
    // carrying the open floor's walk beside its own, for the open floor's test as a one-setting procedure.
    // see: A read-only check changes no rule, and an exit's pricing changes only by a fill step on the operator's word
    public static IReadOnlyList<RuleUnderTest> Drift(RuleTestInputs inputs) => [.. Swings(inputs, DriftRule.Name)];

    // From 21.1 a registered breakout or drift walked by its sweep's own reading of the index's history at the setting and
    // every level its registration states, as the record command replays a frozen rule: its places on the family's grid
    // with the market check's level it reads, the drift's stop floor, and the second stage's levels together, five a night
    // with one open trade a stock, every trade bought at the open after its listing and after its round trip. A rule naming
    // a reading version is held to the tone condition over the listings its levels keep before the walk, its opposite walked
    // beside it unregistered; one its sweep reads no setting for, or whose family the run laid out no reading for, is kept
    // with why.
    // see: Every registered rule is walked by the per-rule test at what it reads, and one the history cannot walk names what judges it instead
    public static RuleUnderTest ThroughOwnSweep(RuleTestInputs inputs, string family, RegisterRow row, IndexRuleCandidate evaluator, IReadOnlyDictionary<string, double> p)
    {
        var stopFloor = evaluator is IndexDriftCandidate ? p.GetValueOrDefault(IndexDriftCandidate.StopFloorParameter) : 0;

        RuleUnderTest Kept(string why) => new(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, 0, Why: why);

        if (inputs.Own?.Swings.GetValueOrDefault((family, stopFloor)) is not { } own)
        {
            return Kept(NoOwnRead);
        }

        var (at, refused) = RuleReplay.OwnSwing(own, evaluator, Unversioned(p));

        if (at is null)
        {
            return Kept(refused!);
        }

        var listings = own.ListingsUnder(at.Setting, at.Levels);
        var cap = listings.Select(listing => listing.Cap).DefaultIfEmpty(0).Max();
        var version = ReleaseTone.VersionOf(p);
        var hooks = RuleHooks.Of(HooksOf(p));

        // From 23.10's second part a rule stating conditions on the ledger's readings is walked over the listings they keep, a
        // listing whose reading is not held kept off as the night keeps it; a run that read no readings walks it with why.
        // see: The entry check's readings join the ledger's catalogue at the second restart, read as of each setup's session
        if (hooks.Also.Count > 0)
        {
            if (inputs.Readings is not { } read)
            {
                return Kept(NoReadings);
            }

            listings = [.. listings.Where(listing => hooks.Passes(read.Of(listing.Name, listing.Bar, listing.Session)))];
        }

        // From 21.9 a rule stating the graded exposure is walked with its market check off, each night's picks as its
        // exposure allows; a live or provisional rule whose family registers none has its exposure walked beside it at the
        // floor its market check reads.
        // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
        if (hooks.Exposure is not null)
        {
            return GradedOwn(inputs.Readings, own, evaluator, p, hooks) is { } graded
                ? new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, cap, graded)
                : Kept(NoOwnRead);
        }

        // From 21.16 a rule ordered by the expected value of the setups like each listing is walked by it, each night's
        // listings put in that order as the night's step orders them, matched inside each fold among what ended before it.
        // see: An order by the expected value of the setups like each pick is registered where its family has room and its step can hand the figure, and walked unregistered elsewhere
        if (hooks.ReadsExpected)
        {
            return ByExpected(inputs, family, own, listings, hooks) is { } ordered
                ? new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, cap, Units(own, own.Costed(own.AtOpen(ordered), 1)))
                : Kept(NoExpected);
        }

        IReadOnlyList<(int Entry, double? Edge)>? besideUnits = null;
        double? besideFloor = null;

        if (StandingOf(row) != Variant && !RegistersExposure(inputs, row) && ExposureProcedures.FloorOf(evaluator, p) is { } floor)
        {
            besideUnits = GradedOwn(inputs.Readings, own, evaluator, ExposureProcedures.Exposed(p, floor), RuleHooks.Of(ExposureProcedures.Exposed(LoopChange.NoHooks, floor)));
            besideFloor = floor;
        }

        if (version == 0)
        {
            // A rule stating a plan is walked under it, as its orders trade, and one stating none at the next open under its own sale.
            // see: A long test and its account from 2019 trade as the live orders do
            var trades = hooks.Plan is not null
                ? Units(RuleWalk.OwnSwing(inputs.Read, own, at.Setting, at.Levels, row.Candidate, HooksOf(p), inputs.Readings).Own)
                : Units(own, own.Costed(own.AtOpen(listings), 1));

            // From 21.3 the drift's live rule carries the open floor's walk beside its own over the same listings, as the
            // record command replays it, so the open floor is judged against the rule as a one-setting procedure.
            if (family == DriftRule.Name && StandingOf(row) != Variant)
            {
                var skipped = 0;
                var floored = own.Costed(
                    own.AtOpenSkipping(listings, listing =>
                    {
                        var leaves = RuleReplay.LeavesUnder(OpenAfter(own.Series[listing.Name], listing.Bar), listing, RuleRecorder.OpenFloor);

                        skipped += leaves ? 1 : 0;

                        return leaves;
                    }),
                    1);

                // From 23.10's second part the S&P 400 drift's live rule carries beside it, unregistered and written nowhere, its
                // family keeping nine, the volume condition the entry check's measurement of 2026-11-05 named on it, read from
                // the ledger's catalogue, and the sales check as measured on 2026-11-10.
                // see: The entry check's readings join the ledger's catalogue at the second restart, read as of each setup's session
                var beside = inputs.Read.Index == Core.Providers.FundHoldings.MidCapIndex && StandingOf(row) == Live
                    ? OwnDriftBeside(inputs, own, listings, MidDriftConditions)
                    : null;

                return new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, cap, trades, OpenFloor: Units(own, floored), Skipped: skipped, Exposure: besideUnits, ExposureFloor: besideUnits is null ? null : besideFloor) { Beside = beside };
            }

            return new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, cap, trades, Exposure: besideUnits, ExposureFloor: besideUnits is null ? null : besideFloor);
        }

        var releases = inputs.Tones!.Of(version)!;
        var variant = Units(own, own.Costed(own.AtOpen(listings.Where(listing => ToneHolds(own.Series, own.Calendar, listing.Name, listing.Bar, listing.Session, releases, inputs.Tones))), 1));
        var opposite = Units(own, own.Costed(own.AtOpen(listings.Where(listing => ToneOpposite(own.Series, own.Calendar, listing.Name, listing.Bar, listing.Session, releases, inputs.Tones))), 1));

        return new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, cap, variant, Tone: new ToneSides(version, inputs.Tones.CutoffOf(version), variant, opposite));
    }

    // A frozen rule's own listings with each night's put in the order its hooks set by the expected value of the setups
    // like each, the family's own order breaking a tie and placing those with no figure, each kept carrying its place as
    // its order; none where the run holds no pool of settled setups or no readings.
    static IReadOnlyList<FamilyListing>? ByExpected(RuleTestInputs inputs, string family, IndexSweepRunner.OwnSwingRead own, IReadOnlyList<FamilyListing> listings, RuleHooks hooks)
    {
        if (inputs.Like is not { } like || inputs.Readings is not { } readings)
        {
            return null;
        }

        double? ExpectedOf(FamilyListing one) =>
            readings.Of(one.Name, one.Bar, one.Session) is { } read ? like.ExpectedAt(family, own.Calendar[one.Session].Year, own.Series[one.Name].Name.Ticker, read) : null;

        var ordered = new List<FamilyListing>();

        foreach (var night in listings.GroupBy(listing => listing.Session).OrderBy(group => group.Key))
        {
            FamilyListing[] inItsOwnOrder =
            [
                .. night
                    .OrderByDescending(one => one.Order)
                    .ThenByDescending(one => one.ThenBy)
                    .ThenBy(one => own.Series[one.Name].Name.Ticker, StringComparer.Ordinal),
            ];
            var kept = hooks.Order(inItsOwnOrder, one => readings.Of(one.Name, one.Bar, one.Session), ExpectedOf);

            for (var place = 0; place < kept.Count; place++)
            {
                ordered.Add(kept[place] with { Order = kept.Count - place, ThenBy = 0 });
            }
        }

        return ordered;
    }

    // From 21.1 the dials of a family's second stage a registered rule may state beside its grid places.
    public static IReadOnlyList<string> OwnDialsOf(IndexRuleCandidate evaluator) => evaluator switch
    {
        IndexBreakoutCandidate => [IndexBreakoutCandidate.NearnessParameter, IndexBreakoutCandidate.RecencyParameter, IndexBreakoutCandidate.HighVolumeParameter],
        IndexDriftCandidate => [IndexDriftCandidate.WideWindowParameter, IndexDriftCandidate.PeersParameter, IndexDriftCandidate.EntryParameter, IndexDriftCandidate.RevenueGrewParameter],
        _ => [],
    };

    // From 21.1 whether a registered S&P 400 or 600 rule states a level the extended grid's walk does not read, its market
    // check's floor at a level other than the swing filter's, its quality check, its hold, the drift's first-pullback entry
    // or revenue dial or the S&P 500's breadth among them, so the per-rule test walks it through its sweep's own reading at
    // every level it states, as the record command replays a frozen rule.
    public static bool ReadsOwnSweep(IndexRuleCandidate evaluator, IReadOnlyDictionary<string, double> p) =>
        LevelsWhy(Unversioned(p), OwnDialsOf(evaluator)) is not null;

    // A registration's parameters with the reading version it names left off, so the tone condition is read after the
    // sweep's own walk and not as a level of it.
    public static IReadOnlyDictionary<string, double> Unversioned(IReadOnlyDictionary<string, double> p) =>
        p.Where(pair => pair.Key != ReleaseTone.VersionParameter).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    // From 21.1 the sweeps' own readings a run needs on an index before it walks: the family and the stop floor of each
    // registered breakout or drift rule standing on it that states a level the extended grid's walk does not read, each
    // read once; none on the S&P 500, whose rules state no such level.
    public static IReadOnlyList<(string Family, double StopFloor)> OwnSwingsNeeded(IReadOnlyList<RegisterRow> standing, string index) =>
        [.. standing
            .Select(row => (Row: row, Evaluator: CandidateEvaluators.Find(row.Evaluator) as IndexRuleCandidate))
            .Where(pair => pair.Evaluator is { } rule && rule.Index == index && (rule.SetupFamily == BreakoutRule.Name || rule.SetupFamily == DriftRule.Name) && !FamilyRecords.IsBackground(pair.Row.Candidate))
            .Select(pair => (pair.Evaluator!, Parameters: CandidateEvaluator.Read(pair.Row.Parameters)))
            .Where(rule => ReadsOwnSweep(rule.Item1, rule.Parameters))
            .Select(rule => (rule.Item1.SetupFamily, rule.Item1 is IndexDriftCandidate ? rule.Parameters.GetValueOrDefault(IndexDriftCandidate.StopFloorParameter) : 0))
            .Distinct()];

    // From 21.1 whether a run needs the pullback's search's own reading on an index: a registered pullback standing on it
    // states a level the extended grid's walk does not read.
    public static bool OwnPullbackNeeded(IReadOnlyList<RegisterRow> standing, string index) =>
        standing.Any(row => CandidateEvaluators.Find(row.Evaluator) is IndexPullbackCandidate rule && rule.Index == index && !FamilyRecords.IsBackground(row.Candidate) && ReadsOwnSweep(rule, CandidateEvaluator.Read(row.Parameters)));

    // From 21.1 a tone variant's figures on each side of the local model's cutoff's year, as the run prints them: its own
    // trades and their mean edge after costs, and its opposite's, walked unregistered and written nowhere.
    public static string ToneLine(RuleUnderTest rule, DateOnly[] calendar)
    {
        var tone = rule.Tone!;

        static string Side(IReadOnlyList<(int Entry, double? Edge)> units, Func<int, bool> on)
        {
            var kept = units.Where(unit => on(unit.Entry)).ToArray();
            var edged = kept.Where(unit => unit.Edge is not null).ToArray();

            return edged.Length == 0
                ? FormattableString.Invariant($"{kept.Length} trade(s), none ended")
                : FormattableString.Invariant($"{kept.Length} trade(s) at {Core.SignedFigure.Of(edged.Average(unit => unit.Edge!.Value), "0.000")} risks");
        }

        if (tone.Cutoff is not { } cutoff)
        {
            return FormattableString.Invariant($"{rule.Family}, {rule.Rule}: its tone condition under reading version {tone.Version}, {Side(tone.Variant, _ => true)} over the history; its opposite, {OppositeWords}, walked unregistered and written nowhere, {Side(tone.Opposite, _ => true)}; the version states no cutoff");
        }

        bool Before(int entry) => calendar[entry].Year < cutoff.Year;

        return FormattableString.Invariant($"{rule.Family}, {rule.Rule}: its tone condition under reading version {tone.Version}, {Side(tone.Variant, Before)} before the local model's cutoff's year, {cutoff.Year}, and {Side(tone.Variant, entry => !Before(entry))} from it; its opposite, {OppositeWords}, walked unregistered and written nowhere, {Side(tone.Opposite, Before)} and {Side(tone.Opposite, entry => !Before(entry))}");
    }

    // A swing rule kept with why before any walk is read: from 20.8 a drift rule reading a release reading under a version
    // whose history read is not complete, since the history holds no reading of most of its prints; none for a rule whose
    // walk is read.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    public static RuleUnderTest? NotWalkedYet(string family, RegisterRow row, ToneReleases? tones) =>
        ReleaseTone.VersionOf(CandidateEvaluator.Read(row.Parameters)) is var version and > 0 && tones?.Of(version) is null
            ? new RuleUnderTest(family, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Risks, 0, Why: ReleaseReading)
            : null;

    // From 20.8 whether a drift listing over the history passes the tone condition: the release the night of the listing's
    // session reads for the newest print the listing reacts to, by the one availability rule over the stock's releases
    // under the version, read better with its outlook not lowered or withdrawn. A listing whose stock holds no release
    // under the version, or whose release holds no reading, passes none, as on the night.
    // see: The drift's tone variant lists only where its print's release reads better than expected and its outlook was not lowered or withdrawn
    public static bool ToneHolds(LoopRead read, RuleListing listing, IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>> releases, ToneReleases tones) =>
        ToneHolds(read.Series, read.Calendar, listing.Name, listing.Bar, listing.Session, releases, tones);

    public static bool ToneHolds(SweepSeries[] series, DateOnly[] calendar, int name, int bar, int session, IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>> releases, ToneReleases tones) =>
        ToneAnswer(series, calendar, name, bar, session, releases, tones) is { } answer && ReleaseTone.Passes(answer);

    // From 21.1 whether a drift listing passes the tone condition's opposite: its print's release read, and read not
    // better or with its outlook lowered or withdrawn, the complement of the variant's condition over the releases read; a
    // listing whose release is not read passes neither, as on the night.
    // see: Every registered rule is walked by the per-rule test at what it reads, and one the history cannot walk names what judges it instead
    public static bool ToneOpposite(LoopRead read, RuleListing listing, IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>> releases, ToneReleases tones) =>
        ToneOpposite(read.Series, read.Calendar, listing.Name, listing.Bar, listing.Session, releases, tones);

    public static bool ToneOpposite(SweepSeries[] series, DateOnly[] calendar, int name, int bar, int session, IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>> releases, ToneReleases tones) =>
        ToneAnswer(series, calendar, name, bar, session, releases, tones) is { } answer && IsOpposite(answer);

    public static bool IsOpposite(ReleaseAnswer answer) => !ReleaseTone.Passes(answer);

    // The reading of the release the night of a listing's session reads for the newest print the listing reacts to, none
    // where the stock holds no release under the version or its release holds no reading.
    static ReleaseAnswer? ToneAnswer(SweepSeries[] series, DateOnly[] calendar, int name, int bar, int session, IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>> releases, ToneReleases tones)
    {
        var one = series[name];

        if (one.NewestSurprise[bar] is not (var newest and >= 0) || !releases.TryGetValue(one.Name.Ticker, out var held))
        {
            return null;
        }

        return ReleaseAvailability.ReleaseFor(held, release => release.Accepted, one.Name.Surprises[newest].EventDate, calendar[session], tones.Zone, tones.Calendar)?.Answer;
    }

    // The sector heavyweights: on the S&P 500 each registered book at its setting, on the S&P 400 or 600 its live book
    // or its provisional one and each registered book at the one of its design's six settings it states.
    static IEnumerable<RuleUnderTest> Heavyweights(RuleTestInputs inputs)
    {
        var read = inputs.Read;
        var large = read.Index == WalkForwardTester.LargeIndex;

        // Read only where a book is walked, so a walk handed none and walking no book runs as it did.
        HeavyweightLay Lay() => inputs.Lay ?? throw new InvalidOperationException("The sector heavyweights are walked over the heavyweights' lay, and the run was handed none.");

        if (large)
        {
            foreach (var row in LiveFirst(inputs.Standing.Where(row => CandidateEvaluators.Find(row.Evaluator) is SectorHeavyweightCandidate)))
            {
                var setting = SettingOf(CandidateEvaluator.Read(row.Parameters));
                var exit = Core.Loop.BookExits.Of(HeavyweightRule.Name, WalkForwardTester.LargeIndex);
                var book = Lay().BookOf(setting, row.Rule, (exit.Moves, exit.Multiple), exit.Half, exit.Placing);

                yield return new RuleUnderTest(HeavyweightRule.Name, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Points, BookMonths.LongestMonth, Months: book.Months)
                {
                    BookBeside = FamilyRecords.IsLive(row.Candidate) ? BookStops.Beside((stops, half, placing) => Lay().BookOf(setting, row.Rule, stops, half, placing).Months) : null,
                };
            }

            yield break;
        }

        var rows = inputs.Standing.Where(row => CandidateEvaluators.Find(row.Evaluator) is IndexHeavyweightCandidate rule && rule.Index == read.Index && !FamilyRecords.IsBackground(row.Candidate)).ToArray();

        if (!rows.Any(row => FamilyRecords.IsLive(row.Candidate)))
        {
            var provisional = Lay().Book(HeavyweightSix.DesignA[0], designA: true);

            yield return new RuleUnderTest(HeavyweightRule.Name, RuleRows.ProvisionalRule, Provisional, RuleReplay.HeavyweightWords(IndexHeavyweights.Provisional), LoopProcedures.Points, BookMonths.LongestMonth, Months: provisional.Months);
        }

        foreach (var row in LiveFirst(rows))
        {
            var p = CandidateEvaluator.Read(row.Parameters);
            var designA = p.GetValueOrDefault(IndexHeavyweightCandidate.DesignParameter) == IndexHeavyweightCandidate.DesignA;
            var six = p.GetValueOrDefault(IndexRuleCandidate.FloorsParameter, 1) == 1 ? SixOf(p, designA) : null;

            // A rule choosing its stocks by hooks is not testable, as Quality's is.
            if (ChoosesByHooks(p))
            {
                yield return new RuleUnderTest(HeavyweightRule.Name, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Points, BookMonths.LongestMonth, Why: BookHooksUnwalked);
                continue;
            }

            yield return six is null
                ? BookOffTheSix(Lay(), row, p, designA)
                : new RuleUnderTest(HeavyweightRule.Name, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Points, BookMonths.LongestMonth, Months: Lay().Book(six, designA, (BookExitOf(inputs.Read.Index).Moves, BookExitOf(inputs.Read.Index).Multiple), BookExitOf(inputs.Read.Index).Half, BookExitOf(inputs.Read.Index).Placing).Months)
                {
                    BookBeside = FamilyRecords.IsLive(row.Candidate) ? BookStops.Beside((stops, half, placing) => Lay().Book(six, designA, stops, half, placing).Months) : null,
                };
        }
    }

    // From 21.1 a registered book at a setting none of its design's six settings holds, walked at its own setting as the
    // record command replays a frozen book: design (a) at the leaders setting, the quality and the floors it states and
    // design (b) at its window, industries and members, each from the lay's full grid; and twelve months' strength
    // skipping the latest month, which the record command replays at no setting, through the six settings' own reader at
    // the registration's quality and floors, design (b)'s at the base window and industries alone.
    // see: Every registered rule is walked by the per-rule test at what it reads, and one the history cannot walk names what judges it instead
    // On the operator's ruling of 2026-11-15 on the shapes the exit a heavyweights book on an index trades.
    static Core.Loop.BookExit BookExitOf(string index) => Core.Loop.BookExits.Of(HeavyweightRule.Name, index);

    public static RuleUnderTest BookOffTheSix(HeavyweightLay lay, RegisterRow row, IReadOnlyDictionary<string, double> p, bool designA)
    {
        RuleUnderTest Of(IReadOnlyList<(int Opens, double? Edge)> months) => new(HeavyweightRule.Name, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Points, BookMonths.LongestMonth, Months: months);

        RuleUnderTest Kept(string why) => new(HeavyweightRule.Name, row.Candidate, StandingOf(row), row.Rule, LoopProcedures.Points, BookMonths.LongestMonth, Why: why);

        if (IndexRules.TwelveOne(p))
        {
            var quality = p.GetValueOrDefault(IndexRuleCandidate.QualityParameter, 1) switch
            {
                0 => IndexQuality.Off,
                2 => IndexQuality.Cover,
                _ => IndexQuality.Profit,
            };
            var floors = p.GetValueOrDefault(IndexRuleCandidate.FloorsParameter, 1) == 2 ? 2m : 1m;

            if (designA)
            {
                return Of(lay.TwelveOneBook(new HeavyweightSixSetting(0, row.Rule, true, quality, false, IndexRules.HeavyweightSettingOf(p)), floors, true, row.Rule).Months);
            }

            if (p.GetValueOrDefault(IndexHeavyweightCandidate.WindowParameter) != HeavyweightSix.BaseWindow || p.GetValueOrDefault(IndexHeavyweightCandidate.IndustriesParameter) != HeavyweightSix.BaseIndustries)
            {
                return Kept(TwelveOneOffTheBase);
            }

            return Of(lay.TwelveOneBook(new HeavyweightSixSetting(0, row.Rule, true, quality, false, PerIndustry: (int)p.GetValueOrDefault(IndexHeavyweightCandidate.MembersParameter, 1)), floors, false, row.Rule).Months);
        }

        var (at, refused) = RuleReplay.OwnBook(p);

        if (at is null)
        {
            return Kept(refused!);
        }

        // On the operator's ruling of 2026-11-15 on the shapes walked at the stop and take-profit its book trades.
        // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
        var exit = Core.Loop.BookExits.Of(HeavyweightRule.Name, lay.Index);
        var stops = (exit.Moves, exit.Multiple);
        var book = at.Setting is { } setting
            ? lay.BookFrom(lay.RebalancesA(setting, at.Quality, at.Floors), setting.Exit, at.Key, stops, exit.Half, exit.Placing)
            : lay.BookFrom(lay.RebalancesB(at.Window, at.Industries, at.Members, at.Quality, at.Floors), HeavyweightExit.Drop, at.Key, stops, exit.Half, exit.Placing);

        return Of(book.Months);
    }

    // An S&P 500 heavyweights registration's setting as its sweep's grid holds it.
    public static HeavyweightSetting SettingOf(IReadOnlyDictionary<string, double> p) => new(
        p[SectorHeavyweightCandidate.LargestParameter] == 0 ? HeavyweightSweep.EveryCompany : (int)p[SectorHeavyweightCandidate.LargestParameter],
        (int)p[SectorHeavyweightCandidate.LookBackParameter],
        (int)p[SectorHeavyweightCandidate.LeadersParameter],
        p.GetValueOrDefault(SectorHeavyweightCandidate.FundParameter) == 1 ? HeavyweightSectorReturn.Fund : HeavyweightSectorReturn.Members,
        p.GetValueOrDefault(SectorHeavyweightCandidate.BetaParameter) == 1,
        p.GetValueOrDefault(SectorHeavyweightCandidate.WeeklyParameter) == 1 ? HeavyweightPeriod.Week : HeavyweightPeriod.Month,
        (p.GetValueOrDefault(SectorHeavyweightCandidate.LeadingExitParameter), p.GetValueOrDefault(SectorHeavyweightCandidate.AverageExitParameter)) switch
        {
            (1, 1) => HeavyweightExit.Both,
            (1, _) => HeavyweightExit.Drop,
            _ => HeavyweightExit.Break,
        });

    // The one of a design's six settings an S&P 400 or 600 registration states, none where it states another.
    public static HeavyweightSixSetting? SixOf(IReadOnlyDictionary<string, double> p, bool designA)
    {
        var twelveOne = p.GetValueOrDefault(IndexHeavyweightCandidate.TwelveOneParameter) == 1;
        var quality = p.GetValueOrDefault(IndexRuleCandidate.QualityParameter, 1) switch
        {
            0 => IndexQuality.Off,
            2 => IndexQuality.Cover,
            _ => IndexQuality.Profit,
        };

        if (designA)
        {
            var leaders = IndexRules.HeavyweightSettingOf(p);

            return HeavyweightSix.DesignA.FirstOrDefault(six => six.TwelveOne == twelveOne && six.Quality == quality && !six.Quarterly && six.Leaders == leaders);
        }

        return p.GetValueOrDefault(IndexHeavyweightCandidate.WindowParameter) == HeavyweightSix.BaseWindow && p.GetValueOrDefault(IndexHeavyweightCandidate.IndustriesParameter) == HeavyweightSix.BaseIndustries
            ? HeavyweightSix.DesignB.FirstOrDefault(six => six.TwelveOne == twelveOne && six.Quality == quality && !six.Quarterly && six.PerIndustry == (int)p.GetValueOrDefault(IndexHeavyweightCandidate.MembersParameter, 1))
            : null;
    }
}
