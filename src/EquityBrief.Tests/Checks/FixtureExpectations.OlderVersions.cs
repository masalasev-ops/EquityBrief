using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The versions a strategy traded by before the one it runs, over the operator's own register: which they are and when each ran, what
// each looked for and how it bought and sold said in the past, and what the one after it changed said in plain words, every number of
// both one its registration states; and an account of one worked by hand, its trades those the strategy's own older walk holds and its
// fund counted over the same sessions.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public partial class FixtureExpectations
{
    internal static readonly string[] OlderVersionClaims =
    [
        CheckReach.Key("15.21 Paper trading", "An older version"),
    ];

    // The day the pages of these tests are read on, before its open.
    static readonly DateTimeOffset OlderReadAt = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    // The live rules' registrations as the store held them on 11 December, with the two the operator has put on another plan since.
    static CandidateRow[] RegistrationsWithTheChange()
    {
        using var captured = JsonDocument.Parse(File.ReadAllText(Path.Combine(SumsFixture, "register-2026-12-11.json")));
        CandidateRow[] register =
        [
            .. captured.RootElement.GetProperty("registrations").EnumerateArray().Select(row => new CandidateRow(
                row.GetProperty("id").GetInt64(),
                row.GetProperty("candidate").GetString()!,
                row.GetProperty("evaluator").GetString()!,
                CandidateFamily.Registered,
                null,
                DateTimeOffset.Parse(row.GetProperty("registered_at").GetString()!, CultureInfo.InvariantCulture),
                row.GetProperty("parameters").GetRawText())),
        ];
        var next = register.Max(row => row.Id);

        return
        [
            .. register,
            .. RemedySteps(PutLive).Select(Arguments).Select(step =>
            {
                var live = register.Last(row => row.Candidate == step[2]);
                var changed = CandidateEvaluator.Read(live.Parameters)
                    .Where(pair => !PlanHook.Parameters.Contains(pair.Key))
                    .Concat(PlanHook.ParametersOf(PlanPrices.Named(step[4])!))
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

                return live with { Id = ++next, Candidate = ReplacedRules.NameFrom(live.Candidate, FamilyRecords.FirstSession(TheChange)), RegisteredAt = TheChange, Parameters = CandidateEvaluator.Write(changed) };
            }),
        ];
    }

    static CandidateRow RetiredRow(CandidateRow row, long id, DateTimeOffset at, string evidence) =>
        row with { Id = id, Event = CandidateFamily.Retired, Retires = row.Candidate, RegisteredAt = at, Evidence = evidence };

    // The same with the short-term dip stopped on the three indexes at one instant, as the operator stopped it.
    static CandidateRow[] RegisterOfTheOlder()
    {
        var register = RegistrationsWithTheChange();
        var next = register.Max(row => row.Id);

        return
        [
            .. register,
            .. register.Where(row => StoppedStrategies.StrategyOf(row.Evaluator) == DipRule.Name).DistinctBy(row => row.Candidate)
                .Select(row => RetiredRow(row, ++next, DipStoppedAt, "stopped: " + WhyDipStopped)),
        ];
    }

    static IEnumerable<(string Index, string Strategy)> EveryStrategyAndIndex(IReadOnlyList<CandidateRow> register) =>
        from index in WalkForwardTester.Indices
        from strategy in OlderVersions.Strategies(register, OlderReadAt)
        where strategy.Strategy != OlderVersions.FixedFive
        select (index, strategy.Strategy);

    static string[] Ran(IEnumerable<OlderVersion> versions) =>
        [.. versions.Select(version => FormattableString.Invariant($"{version.Number}: {version.From:yyyy-MM-dd} to {version.Until:yyyy-MM-dd}"))];

    [Fact]
    public void AStrategysOlderVersionsAreEveryRevisionBeforeTheOneItRunsAndEveryOneOfAStrategyStopped()
    {
        var register = RegisterOfTheOlder();

        Assert.Equal(
            [(SetupFamilies.Pullback, false), (BreakoutRule.Name, false), (DriftRule.Name, false), (HeavyweightRule.Name, false), (QualityRule.Name, false), (ImprovingRule.Name, false), (DipRule.Name, true), (OlderVersions.FixedFive, true)],
            OlderVersions.Strategies(register, OlderReadAt).OrderBy(one => one.Stopped).ThenBy(one => one.Strategy == OlderVersions.FixedFive).ThenBy(one => Array.IndexOf([SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, HeavyweightRule.Name, QualityRule.Name, ImprovingRule.Name], one.Strategy)));

        // Strong earnings on the S&P 400 changed on 21 October, 10 and 16 November and 28 December, the fourth version's last session the
        // one before Christmas.
        var strong = OlderVersions.Of(register, "MID", DriftRule.Name, OlderReadAt);

        Assert.Equal(["4: 2026-11-16 to 2026-12-24", "3: 2026-11-10 to 2026-11-13", "2: 2026-10-21 to 2026-11-09", "1: 2026-10-20 to 2026-10-20"], Ran(strong));
        Assert.Equal([5, 4, 3, 2], strong.Select(version => version.Next!.Number));
        Assert.Equal([true, false, false, false], strong.Select(version => version.Next!.Running));
        Assert.All(strong, version => Assert.Equal((null, null, null), (version.Stopped, version.ClosedAt, version.RanOn)));

        // A minute before the change the fourth was the one it ran.
        Assert.Equal(["3: 2026-11-10 to 2026-11-13", "2: 2026-10-21 to 2026-11-09", "1: 2026-10-20 to 2026-10-20"], Ran(OlderVersions.Of(register, "MID", DriftRule.Name, TheChange.AddMinutes(-1))));

        // Short-term dip, stopped on Sunday 27 December: its last version ran to the session before Christmas, no other took its place,
        // and it sold what it held at Monday's open. Before the stop that version is no older one.
        var dip = OlderVersions.Of(register, "MID", DipRule.Name, OlderReadAt);

        Assert.Equal(["4: 2026-11-16 to 2026-12-24", "3: 2026-11-10 to 2026-11-13", "2: 2026-10-30 to 2026-11-09", "1: 2026-10-26 to 2026-10-29"], Ran(dip));
        Assert.Equal((null, null, new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 28)), (dip[0].Next, dip[0].Changed, dip[0].Stopped, dip[0].ClosedAt));
        Assert.All(dip.Skip(1), version => Assert.Equal((version.Number + 1, null), (version.Next!.Number, version.Stopped)));
        Assert.Equal([3, 2, 1], OlderVersions.Of(register, "MID", DipRule.Name, DipStoppedAt.AddMinutes(-1)).Select(version => version.Number));

        // The version left running beside the one in its place until the afternoon of the 29th listed its last on the night of the 28th.
        var replaced = register.Last(row => row.Evaluator == "drift-400" && row.RegisteredAt < TheChange);
        var beside = replaced with { Id = 9_001, Candidate = PromotionSwaps.ReplacedName(replaced.Candidate, 4), RegisteredAt = TheChange.AddSeconds(1) };
        CandidateRow[] left = [.. register, beside];
        CandidateRow[] stopped = [.. left, RetiredRow(beside, 9_002, new DateTimeOffset(2026, 12, 29, 20, 0, 0, TimeSpan.Zero), "the operator's word")];

        Assert.Null(OlderVersions.Of(left, "MID", DriftRule.Name, OlderReadAt)[0].RanOn);
        Assert.Equal((beside.Candidate, new DateOnly(2026, 12, 28)), OlderVersions.Of(stopped, "MID", DriftRule.Name, OlderReadAt)[0].RanOn);
        Assert.All(OlderVersions.Of(stopped, "MID", DriftRule.Name, OlderReadAt).Skip(1), version => Assert.Null(version.RanOn));
    }

    // Every version that took another's place has a line of what it changed, and none has two.
    [Fact]
    public void EveryVersionThatReplacedAnotherSaysWhatItChangedInPlainWords()
    {
        static string[] Named(IEnumerable<(string Evaluator, DateOnly From)> lines) => [.. lines.Select(line => FormattableString.Invariant($"{line.Evaluator} {line.From:yyyy-MM-dd}"))];

        var firsts = RevisionReasons.All.GroupBy(line => line.Evaluator, StringComparer.Ordinal).Select(lines => (lines.Key, lines.Min(line => line.From))).ToHashSet();
        var owed = Named(RevisionReasons.All.Select(line => (line.Evaluator, line.From)).Where(line => !firsts.Contains(line)));

        Assert.True(owed.Length >= 50, $"{owed.Length} versions took another's place, expected at least 50.");
        Assert.Equal(owed, Named(PlainChanges.All.Select(line => (line.Evaluator, line.From))));

        var register = RegisterOfTheOlder();
        var read = EveryStrategyAndIndex(register).SelectMany(one => OlderVersions.Of(register, one.Index, one.Strategy, OlderReadAt)).ToArray();

        // Three of the short-term dip's stand with nothing in their place, one an index.
        Assert.Equal(3, read.Count(version => version.Next is null));
        Assert.All(read.Where(version => version.Next is not null), version => Assert.NotNull(version.Changed));

        // Each says three things a reader new to the tool can follow, in whole sentences and in none of the tool's own words.
        PlainlySaid(PlainChanges.All.SelectMany(line => new[] { line.Before, line.After, line.Why }).Append(PlainChanges.TypicalMove).Append(PlainChanges.TheRisk));
    }

    // The words of the tool's own making, of its trials and of its records, none of which a reader new to it knows.
    static readonly Regex OwnWords = new(
        @"\b(?:regist\w+|variant|setup|evaluator|parameter|breadth|retest|holdout|sweep|walk(?:ed|s)?|phase|stage|checkpoint|decision|operator|harness|pin(?:ned|s)?|promot\w+|ledger|percentile|hold score|median|grid|fold|band|trail\w*|basis|candidate|gate|ATR|RSI(?!, a measure)|p-value|out of sample|per \$1|R)\b",
        RegexOptions.CultureInvariant);

    static void PlainlySaid(IEnumerable<string> said)
    {
        string[] not =
        [
            .. said.Distinct(StringComparer.Ordinal).Select(line =>
                OwnWords.Match(line) is { Success: true } own ? $"\"{own.Value}\" is no word a reader new to the tool knows: {line}"
                : !Regex.IsMatch(line, "^[A-Z0-9][\\x20-\\x7e]*\\.$") || line.Contains("  ", StringComparison.Ordinal) ? "no whole sentence: " + line
                : null).OfType<string>(),
        ];

        Assert.True(not.Length == 0, string.Join("\n", not));
    }

    static decimal[] FiguresIn(string said) =>
        [.. Regex.Matches(said, @"(?<![\d.])\d+(?:\.\d+)?").Select(figure => decimal.Parse(figure.Value, CultureInfo.InvariantCulture)).Distinct()];

    // Each figure a line says of the version before and of the one after is one that version's own registration states, or one its page
    // states it bought and sold by; and why a version changed names no figure but the two years the past was split at.
    [Fact]
    public void EachFigureOfAChangeIsOneItsVersionRanBy()
    {
        var register = RegistrationsWithTheChange();
        var checkedFigures = 0;

        foreach (var (index, strategy) in EveryStrategyAndIndex(register))
        {
            CandidateRow[] lineage = [.. RuleRegister.Registrations(strategy, index == QualityRule.LargeIndex, OwnStepCandidate.NameOf(index), register).Where(row => FamilyRecords.IsLive(row.Candidate))];
            var revisions = PaperBooks.RevisionsOf(lineage);

            decimal[] RanBy(RuleRevision revision)
            {
                var row = lineage.First(one => one.Id == revision.FirstId);
                var said = OlderVersionScreen.Settings(new OlderVersion(strategy, index, revision.Number, revision.From, revision.Until ?? revision.From, row), 1m);
                decimal[] stated = [.. CandidateEvaluator.Read(row.Parameters).Values.Where(value => Math.Abs(value) < 100_000).Select(value => Math.Abs((decimal)value))];

                return [.. said.SelectMany(line => FiguresIn(line.Words)), .. stated, .. stated.Select(value => value * 100m)];
            }

            foreach (var (before, after) in revisions.Zip(revisions.Skip(1)))
            {
                var line = PlainChanges.Of(lineage[0].Evaluator, after, revisions);

                Assert.True(line is not null, FormattableString.Invariant($"{lineage[0].Evaluator} from {after.From:yyyy-MM-dd} says nothing of what it changed"));

                foreach (var (words, ran) in new[] { (line.Before, RanBy(before)), (line.After, RanBy(after)) })
                {
                    checkedFigures += FiguresIn(words).Length;
                    Assert.All(FiguresIn(words), figure => Assert.True(ran.Contains(figure), FormattableString.Invariant($"{line.Evaluator} from {line.From:yyyy-MM-dd} says {figure}, which its version did not run by: {words}")));
                }

                Assert.All(FiguresIn(line.Why), figure => Assert.True(figure is 2018 or 2019, FormattableString.Invariant($"{line.Evaluator} from {line.From:yyyy-MM-dd} says {figure} of why it changed")));
            }
        }

        Assert.True(checkedFigures >= 100, $"{checkedFigures} figures read, expected at least 100.");
    }

    // A verb of a rule's own sentences standing in the present, but for one saying what a measure is.
    static readonly Regex InThePresent = new(
        @"\b(?<!, a measure of how (?:nervous investors |fast a price ))(?:is|are|has|have|does|do|(?<!the )buys?|sells|waits|needs|holds|asks|looks|takes|keeps|passes|drops|goes|comes|opens|stands|runs|says|finds|names|leaves|qualifies|turns|dips|falls|bounces|beats|rises|ranks|gives|reads|counts|shows|stays|puts|uses|(?<!did not )mentions?|must|can)\b|\bcloses\b(?! of)|\bmoves(?= the stop| up)",
        RegexOptions.CultureInvariant);

    // What each older version looked for and how it bought, sized and sold, in six lines and all of them in the past; and what a version
    // since replaced did instead of the one before it, in the past as well.
    [Fact]
    public void EveryOlderVersionsSettingsAreSaidInThePast()
    {
        var register = RegisterOfTheOlder();
        var versions = EveryStrategyAndIndex(register).SelectMany(one => OlderVersions.Of(register, one.Index, one.Strategy, OlderReadAt)).ToArray();

        Assert.True(versions.Length >= 60, $"{versions.Length} older versions read, expected at least 60.");

        var said = new List<string>();

        foreach (var version in versions)
        {
            var settings = OlderVersionScreen.Settings(version, 1m);

            Assert.Equal(["What it looked for", "How it bought", "How it sized a trade", "When it sold at a loss", "When it took profit", "Time limit"], settings.Select(line => line.Label));

            said.AddRange(settings.Select(line => line.Words));

            // What the version before did, and what one replaced since did instead of it.
            if (version.Changed is { } changed)
            {
                said.AddRange([changed.Before, PastWords.Of(changed.After)]);
            }
        }

        string[] present = [.. said.Distinct(StringComparer.Ordinal).Where(line => InThePresent.IsMatch(line)).Select(line => $"\"{InThePresent.Match(line).Value}\" is said of a version that runs no more: {line}")];

        Assert.True(present.Length == 0, string.Join("\n", present));

        // The AI stock picker's fixed 5 is stated by itself.
        PlainlySaid(said.Concat(OlderVersionScreen.Settings(new OlderVersion(OlderVersions.FixedFive, "GSPC", 1, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), null), 1m).Select(line => line.Words)));
    }

    // Two versions of a constructed rule that started with $100,000 each and put a tenth in a stock. The first bought 100 AAA at $100.00
    // and sold them at $110.00, and 100 BBB at $100.00 and sold them at $97.00 on 20 October, two sessions after its last: up $700, where
    // the fund went from 500 on its first session to 510 that day, $2,000. The second still holds 100 CCC bought at $100.00, at $104.00
    // on the night read: up $400, its fund from 510 to 561, $10,000. A version of December, when an account holds one of a stock, passes
    // over a second DDD it was listed while it held one. Each account's trades are those the strategy's own older walk holds.
    [Fact]
    public void AnOlderVersionsAccountAndItsFundAreCountedOverTheSameSessions()
    {
        const string rule = "the live breakout rule";
        var night = new DateOnly(2026, 11, 20);
        CandidateRow Row(long id, int month, int day, string parameters) =>
            new(id, rule, "family-breakout", CandidateFamily.Registered, null, new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero), parameters);

        CandidateRow[] lineage = [Row(1, 10, 5, "{\"volumeMultiple\": 1.5}"), Row(2, 10, 19, "{\"volumeMultiple\": 2}"), Row(3, 11, 2, "{\"volumeMultiple\": 2.5}")];
        DateOnly[] sessions = [.. Enumerable.Range(0, 80).Select(day => new DateOnly(2026, 10, 1).AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];

        static PaperTrade Trade(string ticker, DateOnly listed, DateOnly? ended = null, decimal? sale = null) =>
            new(ticker, listed.AddDays(1), 100m, 95m, ended, sale, 0m, 1, Listed: listed);

        PaperTrade[] first = [Trade("AAA", new(2026, 10, 6), new(2026, 10, 9), 110m), Trade("BBB", new(2026, 10, 7), new(2026, 10, 20), 97m)];
        PaperTrade[] second = [Trade("CCC", new(2026, 10, 20)), Trade("AAA", new(2026, 10, 21), new(2026, 11, 5), 100m)];
        PaperTrade[] december = [Trade("DDD", new(2026, 12, 1), new(2026, 12, 9), 100m), Trade("DDD", new(2026, 12, 2), new(2026, 12, 10), 120m)];

        static decimal? Close(string ticker, DateOnly session) => ticker == "CCC" && session >= new DateOnly(2026, 11, 20) ? 104m : 100m;

        var fund = new Dictionary<DateOnly, decimal> { [new(2026, 10, 5)] = 500m, [new(2026, 10, 19)] = 510m, [new(2026, 10, 20)] = 510m, [new(2026, 11, 20)] = 561m, [new(2026, 11, 23)] = 900m };
        var settings = new AccountSettings(100_000m, 1m, 0.1m);
        var revisions = PaperBooks.RevisionsOf(lineage);

        OlderAccount Of(int number, IReadOnlyList<PaperTrade> trades, DateOnly? until = null, DateOnly? read = null) =>
            OlderVersions.Walked(new OlderVersion(BreakoutRule.Name, "GSPC", number, revisions[number - 1].From, until ?? revisions[number - 1].Until!.Value, lineage[number - 1]), trades, [], settings, sessions, read ?? night, Close, fund);

        var (one, two, three) = (Of(1, first), Of(2, second), Of(3, december, new(2026, 12, 4), new(2026, 12, 14)));

        Assert.Equal((new DateOnly(2026, 10, 20), 700m, 100_700m, 2_000m, 0, 2), (one.Through, one.Statement.Made, one.Statement.Now, one.FundMade, one.Statement.OpenCount, one.Statement.ClosedCount));
        Assert.Equal((night, 400m, 100_400m, 10_000m, 1, 1), (two.Through, two.Statement.Made, two.Statement.Now, two.FundMade, two.Statement.OpenCount, two.Statement.ClosedCount));
        Assert.True(one.Statement.AddsUp && two.Statement.AddsUp);
        Assert.Empty(one.PassedOver.Concat(two.PassedOver));
        Assert.Equal([("DDD", PaperAccount.HeldAlready)], three.PassedOver);
        Assert.Equal((new DateOnly(2026, 12, 9), 0m, 1, (decimal?)null), (three.Through, three.Statement.Made, three.Statement.ClosedCount, three.FundMade));

        // One that bought nothing is counted to the last session it ran.
        Assert.Equal((new DateOnly(2026, 10, 16), 0m, 100_000m), (Of(1, []).Through, Of(1, []).Statement.Made, Of(1, []).Statement.Now));

        var head = new PaperAccountSource("list-breakout", BreakoutRule.Name, PaperAccountView.Live, "Live", rule, null, false, [], null, rule);
        var source = PaperBooks.Started(head, [.. first.Concat(second).Select(trade => (trade, (double?)null))], lineage[^1], [], lineage);
        var walks = PaperBooks.EarlierWalks(source, settings, sessions, night, Close);

        static string[] Bought(IEnumerable<StatementTrade> trades) => [.. trades.Select(trade => FormattableString.Invariant($"{trade.Trade.Ticker} {trade.Trade.ListedOn:yyyy-MM-dd} {trade.Shares} {trade.Result}")).Order(StringComparer.Ordinal)];

        Assert.Equal(2, walks.Count);
        Assert.Equal(["AAA 2026-10-06 100 1000", "BBB 2026-10-07 100 -300"], Bought(one.Statement.Trades));
        Assert.All(walks.Zip([one, two]), pair => Assert.Equal(Bought(PaperStatement.Of(pair.First.Walk, settings.Size, Close).Trades), Bought(pair.Second.Statement.Trades)));
    }
}
