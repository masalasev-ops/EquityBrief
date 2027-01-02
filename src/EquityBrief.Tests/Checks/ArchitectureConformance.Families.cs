using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Checks;

// architecture-conformance, phase 13: the rows the setup families add to the document, named by the
// checkpoint that adds them, so the pairs the earlier phases predicted are read against a count that
// says where every later row came from, and phase 13's own pair read off the plan and checked against
// the actual.
public partial class ArchitectureConformance
{
    // 13.1, the family framework: the lister's catalogue and matrix rows, its two stores, section 17's
    // five a family, the card tonight's page draws a family as the parts its row enumerates, and section
    // 18's three rows.
    internal static readonly string[] FamilyFrameworkClaims =
    [
        CheckReach.Key(Scope.CatalogueTable, "Family lister"),
        CheckReach.Key(Scope.MatrixTable, "Family lister"),
        CheckReach.Key(Scope.StoresTable, "Family nights"),
        CheckReach.Key(Scope.StoresTable, "Family picks"),
        CheckReach.Key(Scope.LimitsTable, "Names a family lists"),
        .. Reading.ReadSurface.FamilyCardClaims,
        .. Reading.ReadSurface.TwoFamilyClaims,
    ];

    // 13.2, breakouts: the family evaluator's catalogue and matrix rows, its store, section 17's rows for
    // the breakout's settings and section 18's two rows.
    internal static readonly string[] BreakoutFamilyClaims =
    [
        CheckReach.Key(Scope.CatalogueTable, "Family evaluator"),
        CheckReach.Key(Scope.MatrixTable, "Family evaluator"),
        CheckReach.Key(Scope.StoresTable, "Family results"),
        .. FixtureExpectations.BreakoutClaims,
    ];

    // 13.9, the freezes: the family recorder's catalogue and matrix rows and its store, section 17's rows for
    // the pullback's base and a family rule's list, section 18's three rows, and the run page's records.
    internal static readonly string[] FreezeClaims =
    [
        CheckReach.Key(Scope.CatalogueTable, "Family recorder"),
        CheckReach.Key(Scope.MatrixTable, "Family recorder"),
        CheckReach.Key(Scope.StoresTable, "Family trades"),
        .. FixtureExpectations.FamilyRecordClaims,
        .. Reading.ReadSurface.FamilyRecordPageClaims,
    ];

    // Every row phase 13 has added, in the order its checkpoints add them: the framework's, the breakout's,
    // the settings and failure rows of the earnings drift and of the sector leaders, the parts of the pages
    // around the families, the sweeps' rows and the freezes'.
    internal static readonly string[] PhaseThirteenRows =
    [
        .. FamilyFrameworkClaims,
        .. BreakoutFamilyClaims,
        .. FixtureExpectations.DriftClaims,
        .. FixtureExpectations.LeaderClaims,
        .. Reading.ReadSurface.FamilyPagesClaims,
        .. FixtureExpectations.FamilySweepClaims,
        .. FixtureExpectations.DriftSweepClaims,
        .. FixtureExpectations.LeaderSweepClaims,
        .. FreezeClaims,
    ];

    // The rows of phase 13 the record does not yet reach: each is placed at the checkpoint that draws it
    // and reads as out of scope until that checkpoint's entry lands, which an earlier phase's pair counts
    // beside its own figures and never among them.
    static int PhaseThirteenPending(PhaseReportModel report) =>
        report.Claims.Count(claim => claim.Verdict == Verdict.OutOfScope && PhaseThirteenRows.Contains(CheckReach.Key(claim.Table, claim.Subject)));

    // The rows the document gained after phase 13, each named where it was added: the ideas' run, a 12.5
    // correction built once the phase was finished, the store's copy, the operator's ruling of 2026-10-02, the
    // market switches, the operator's ruling of 2026-10-03, a drain's stop, the 9.2 correction of 2026-10-03,
    // 14.1's replay guarding a family rule's record, and 14.2's pulls and the readings over them.
    // 14.3's rows, whichever check reaches each: section 17's four, section 18's four and the fixture's row for the
    // members' companies, the book's catalogue and matrix rows, its two stores and each member's company, and the
    // pages' parts. Read on each use, since the lists that sum it stand in other files of this class. 14.4's context
    // checks add section 17's three rows and section 18's two, and 14.5's heavyweights' sweep section 17's row and section
    // 18's two.
    internal static string[] HeavyweightRows =>
    [
        .. FixtureExpectations.HeavyweightClaims,
        CheckReach.Key(Scope.CatalogueTable, "Heavyweight book"),
        CheckReach.Key(Scope.MatrixTable, "Heavyweight book"),
        CheckReach.Key(Scope.StoresTable, "Heavyweight nights"),
        CheckReach.Key(Scope.StoresTable, "Heavyweight holdings"),
        CheckReach.Key(Scope.StoresTable, "Member companies"),
        .. Reading.ReadSurface.HeavyweightPageClaims,
    ];

    // 14.6's rows, the freezes and registrations: section 17's two and section 18's two, the estimates fetcher's
    // catalogue and matrix rows, each registered heavyweights rule's two stores and the estimates the night asked for,
    // and the run page's part for the heavyweights' records.
    internal static string[] RegistrationRows =>
    [
        .. FixtureExpectations.HeavyweightFreezeClaims,
        CheckReach.Key(Scope.CatalogueTable, "Estimates fetcher"),
        CheckReach.Key(Scope.MatrixTable, "Estimates fetcher"),
        CheckReach.Key(Scope.StoresTable, "Heavyweight rule nights"),
        CheckReach.Key(Scope.StoresTable, "Heavyweight rule holdings"),
        CheckReach.Key(Scope.StoresTable, "Estimate readings"),
        .. Reading.ReadSurface.HeavyweightRecordPageClaims,
    ];

    internal static readonly string[] AfterPhaseThirteen = [.. FixtureExpectations.IdeasClaims, .. FixtureExpectations.StoreCopyRows, .. FixtureExpectations.MarketSwitchRows, .. Reading.ReadSurface.DrainStopRows, .. FixtureExpectations.FamilyReplayRows, .. FixtureExpectations.CompanyPullRows, .. HeavyweightRows, .. FixtureExpectations.ContextClaims, .. FixtureExpectations.HeavyweightSweepClaims, .. RegistrationRows, .. AfterPhaseFourteen];

    // The rows of phase 14 each checkpoint landed, in the plan's order, read on each use since the lists that hold them
    // stand in other files of this class.
    static (string Checkpoint, string[] Rows)[] PhaseFourteenLanded =>
    [
        ("14.1", FixtureExpectations.FamilyReplayRows),
        ("14.2", FixtureExpectations.CompanyPullRows),
        ("14.3", HeavyweightRows),
        ("14.4", FixtureExpectations.ContextClaims),
        ("14.5", FixtureExpectations.HeavyweightSweepClaims),
        ("14.6", RegistrationRows),
    ];

    // Where a checkpoint landed more or fewer claims than the plan counted for it, the rows its count did not name and
    // how many of them the count held, as the entry that landed them says. At 14.1 the replay's catalogue and matrix
    // rows and the setup families' two parts, four where the command's row and the run page's line held two. At 14.2
    // every row: the four pulled stores joined section 16's pulled history row and took none of their own, and section
    // 17's five rows and section 18's five landed, the fifth at the correction, ten where about eight held the stores
    // and the readings. At 14.3 the members' companies' store, the fixture's row, a name's line and Past picks' eleven
    // parts, fourteen the plan's sentence did not name, of which its about thirty-two held seven. At 14.4 every row,
    // section 17's three and section 18's two, five where about six counted a row an idea. And at 14.6 Part B's rows,
    // section 17's estimates raised, section 18's estimates not served, the estimates fetcher's catalogue and matrix rows
    // and the estimate readings, five the plan's sentence did not name, of which its about eight held three.
    static (string Checkpoint, string[] Rows, int Counted)[] PhaseFourteenMoved =>
    [
        ("14.1", [CheckReach.Key(Scope.CatalogueTable, "Family replay"), CheckReach.Key(Scope.MatrixTable, "Family replay"), .. Reading.ReadSurface.FamilyReplayPageClaims], 2),
        ("14.2", FixtureExpectations.CompanyPullRows, 8),
        ("14.3",
        [
            CheckReach.Key(Scope.StoresTable, "Member companies"),
            CheckReach.Key(Scope.FixtureTable, "member companies"),
            CheckReach.Key("15.9 Name", "Held by the sector heavyweights"),
            .. Reading.ReadSurface.HeavyweightPageClaims.Where(key => key.StartsWith(CheckReach.Key("15.17 Past picks", ""), StringComparison.Ordinal)),
        ], 7),
        ("14.4", FixtureExpectations.ContextClaims, 6),
        ("14.6",
        [
            CheckReach.Key(Scope.LimitsTable, "Estimates raised"),
            CheckReach.Key(Scope.FailureTable, "The provider does not serve a member's estimates on the night"),
            CheckReach.Key(Scope.CatalogueTable, "Estimates fetcher"),
            CheckReach.Key(Scope.MatrixTable, "Estimates fetcher"),
            CheckReach.Key(Scope.StoresTable, "Estimate readings"),
        ], 3),
    ];

    // The rows the document gains after phase 14's report, named beside the pair and never counted in it: 14.8's,
    // section 17's row for the wider universe's test and section 18's two, from 15.1 section 18's row for a fund's file
    // the night cannot read, from 15.2 the readings' rows, from 15.3 section 18's two on the funds' holdings, and from
    // 15.1's second half the index families' catalogue and matrix rows, from 15.4 the sweep answers' catalogue and
    // matrix rows, from 15.2's second half the member reader's and the name page's member readings, from 15.5 the
    // index rule trades' store and section 18's row on a registered rule the night does not read, and every row after
    // phase 15's report.
    internal static string[] AfterPhaseFourteen => [.. FixtureExpectations.WiderUniverseClaims, .. NightlyRun.ThreeIndicesRows, .. FixtureExpectations.ReadingsClaims, .. FixtureExpectations.HoldingsClaims, .. IndexFamiliesRows, .. SweepAnswersRows, .. MemberReadingRows, .. IndexRuleRows, .. AfterPhaseFifteen];

    // 15.5's rows: the index rule trades' store and section 18's row on a registered rule the night does not read, and
    // from its second pull request each heavyweights rule's book's two stores and section 18's row on its rebalance
    // waiting for what its design reads.
    internal static string[] IndexRuleRows =>
    [
        CheckReach.Key(Scope.StoresTable, "Index rule trades"),
        .. FixtureExpectations.IndexFreezeClaims,
        CheckReach.Key(Scope.StoresTable, "Index heavyweight rule nights"),
        CheckReach.Key(Scope.StoresTable, "Index heavyweight rule holdings"),
        .. FixtureExpectations.IndexHeavyweightFreezeClaims,
    ];

    // The sweep answers' catalogue and matrix rows, 15.4.
    internal static string[] SweepAnswersRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Sweep answers"),
        CheckReach.Key(Scope.MatrixTable, "Sweep answers"),
    ];

    // 15.2's second half: the member reader's catalogue and matrix rows, the two stores, section 17's row, section 18's
    // row, the fixture's row, the name page's member readings and the run page's two parts.
    internal static string[] MemberReadingRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Member reader"),
        CheckReach.Key(Scope.MatrixTable, "Member reader"),
        CheckReach.Key(Scope.StoresTable, "Member readings"),
        CheckReach.Key(Scope.StoresTable, "Switch readings"),
        .. FixtureExpectations.MemberReadingExpectationClaims,
        .. Reading.ReadSurface.MemberReadingClaims,
    ];

    // The index families' catalogue and matrix rows, 15.1's second half.
    internal static string[] IndexFamiliesRows =>
    [
        CheckReach.Key(Scope.CatalogueTable, "Index families"),
        CheckReach.Key(Scope.MatrixTable, "Index families"),
    ];

    [Fact]
    public void ThePhaseFourteenPairIsCheckedAgainstTheActualWithEveryClaimThatMovedNamed()
    {
        // The pair and each checkpoint's count read off the plan, so the figures checked are the ones it carries.
        const string pair = @"(\d+) claims and \1 PASS before it\. After 14\.6 the pair is (\d+) and \2, within (\d+) to (\d+): none at 14\.0, [^;]*; about (\d+) at 14\.1, [^;]*; about (\d+) at 14\.2, [^;]*; about (\d+) at 14\.3, [^;]*; about (\d+) at 14\.4, [^;]*; about (\d+) at 14\.5, [^;]*; and about (\d+) at 14\.6,";
        var stated = Regex.Match(Corpus.Read("docs/BUILD_PLAN.md"), pair.Replace(" ", @"\s+", StringComparison.Ordinal));

        Assert.True(stated.Success, "The plan states no pair for phase 14.");

        int Figure(int group) => int.Parse(stated.Groups[group].Value, CultureInfo.InvariantCulture);

        var (before, predicted, low, high) = (Figure(1), Figure(2), Figure(3), Figure(4));
        int[] counted = [Figure(5), Figure(6), Figure(7), Figure(8), Figure(9), Figure(10)];

        Assert.Equal(predicted, before + counted.Sum());

        // What 14.1 to 14.6 landed: each checkpoint's count in the plan and the rows beyond it named above, each of them
        // a row its checkpoint landed.
        var landed = PhaseFourteenLanded;
        var moved = PhaseFourteenMoved.ToDictionary(row => row.Checkpoint, row => row.Rows.Length - row.Counted, StringComparer.Ordinal);

        Assert.All(PhaseFourteenMoved, row => Assert.All(row.Rows, key => Assert.Contains(key, landed.Single(checkpoint => checkpoint.Checkpoint == row.Checkpoint).Rows)));
        Assert.Equal(
            counted.Select((count, at) => count + moved.GetValueOrDefault(landed[at].Checkpoint)),
            landed.Select(checkpoint => checkpoint.Rows.Length));

        var rows = landed.SelectMany(checkpoint => checkpoint.Rows).ToArray();
        var actual = before + rows.Length;

        Assert.InRange(actual, low, high);

        // Every row the phase added reached once and passing, and the report holding the phase's rows over what stood
        // before it and the rows after it, none out of scope and none unexamined.
        var report = Report();
        var total = actual + AfterPhaseFourteen.Length - TakenOutAfterPhaseSeventeen.Length;

        // A row a later checkpoint took out, as 19.3 took out two parts of the heavyweights card 14.3 landed, is counted
        // where it landed and is in no claim now.
        Assert.Equal(rows.Length, rows.Distinct(StringComparer.Ordinal).Count());
        Assert.All(rows.Except(TakenOutAfterPhaseSeventeen), key => Assert.Equal(Verdict.Pass, Assert.Single(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key).Verdict));
        Assert.All(rows.Intersect(TakenOutAfterPhaseSeventeen), key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));
        Assert.Equal(
            (total, 0, 0, total),
            (report.Claims.Count, report.Count(Verdict.OutOfScope), report.Count(Verdict.Unexamined), report.Count(Verdict.Pass)));

        // Stated, so a claim added or lost without being named here moves this rather than the sum.
        Assert.Equal((898, 958, 940, 975, 72, 970), (before, predicted, low, high, rows.Length, actual));
    }

    // Where a checkpoint landed more claims than the plan counted for it, the rows it landed more of and how
    // many of them the plan's count held, as the entry that landed them says: at 13.2 section 17's rows for the
    // breakout's settings, six where the plan's about ten held five beside its store, its component's two rows
    // and its two failure rows; and at 13.5 Past picks' rows, four where the plan named three, its setup filter,
    // its label and its trailing trades, the fourth saying a provisional setup's trades are counted in no share,
    // which the plan did not state.
    static readonly (string Checkpoint, string[] Rows, int Counted)[] PhaseThirteenMoved =
    [
        ("13.2", [.. FixtureExpectations.BreakoutClaims.Where(key => key.StartsWith(CheckReach.Key(Scope.LimitsTable, ""), StringComparison.Ordinal))], 5),
        ("13.5", [.. Reading.ReadSurface.FamilyPagesClaims.Where(key => key.StartsWith(CheckReach.Key("15.17 Past picks", ""), StringComparison.Ordinal))], 3),
    ];

    [Fact]
    public void ThePhaseThirteenPairIsCheckedAgainstTheActualWithEveryClaimThatMovedNamed()
    {
        // The pair and each checkpoint's count read off the plan, so the figures checked are the ones it carries.
        const string pair = @"(\d+) claims and \1 PASS before it\. After 13\.5 the pair is (\d+) and \2, within (\d+) to (\d+): (\d+) at 13\.1, [^;]*; about (\d+) at 13\.2, [^;]*; about (\d+) at 13\.3 and (\d+) at 13\.4, [^;]*; and about (\d+) at 13\.5,";
        var stated = Regex.Match(Corpus.Read("docs/BUILD_PLAN.md"), pair.Replace(" ", @"\s+", StringComparison.Ordinal));

        Assert.True(stated.Success, "The plan states no pair for phase 13.");

        int Figure(int group) => int.Parse(stated.Groups[group].Value, CultureInfo.InvariantCulture);

        var (before, predicted, low, high) = (Figure(1), Figure(2), Figure(3), Figure(4));
        int[] counted = [Figure(5), Figure(6), Figure(7), Figure(8), Figure(9)];

        Assert.Equal(predicted, before + counted.Sum());

        // What 13.1 to 13.5 landed: each checkpoint's count in the plan and the rows beyond it named above.
        (string Checkpoint, string[] Rows)[] landed =
        [
            ("13.1", FamilyFrameworkClaims),
            ("13.2", BreakoutFamilyClaims),
            ("13.3", FixtureExpectations.DriftClaims),
            ("13.4", FixtureExpectations.LeaderClaims),
            ("13.5", Reading.ReadSurface.FamilyPagesClaims),
        ];

        var moved = PhaseThirteenMoved.ToDictionary(row => row.Checkpoint, row => row.Rows.Length - row.Counted, StringComparer.Ordinal);

        Assert.Equal(
            counted.Select((count, at) => count + moved.GetValueOrDefault(landed[at].Checkpoint)),
            landed.Select(checkpoint => checkpoint.Rows.Length));

        var actual = before + landed.Sum(checkpoint => checkpoint.Rows.Length);

        Assert.InRange(actual, low, high);

        // The sweeps' rows and the freezes' came after the pair, which counts nothing past 13.5.
        var now = actual
            + FixtureExpectations.FamilySweepClaims.Length
            + FixtureExpectations.DriftSweepClaims.Length
            + FixtureExpectations.LeaderSweepClaims.Length
            + FreezeClaims.Length;

        // Every row the phase added reached once and passing, and the rows added after it named apart.
        var report = Report();
        var total = now + AfterPhaseThirteen.Length - TakenOutAfterPhaseSeventeen.Length;

        // A row a later checkpoint took out, as 19.3 took out card parts 13.1 and 13.5 landed, is counted where it landed
        // and is in no claim now.
        Assert.Equal(PhaseThirteenRows.Length, PhaseThirteenRows.Distinct(StringComparer.Ordinal).Count());
        Assert.All(PhaseThirteenRows.Except(TakenOutAfterPhaseSeventeen), key => Assert.Equal(Verdict.Pass, Assert.Single(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key).Verdict));
        Assert.All(PhaseThirteenRows.Intersect(TakenOutAfterPhaseSeventeen), key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));
        Assert.All(AfterPhaseThirteen.Except(TakenOutAfterPhaseSeventeen), key => Assert.Contains(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));

        Assert.Equal(
            (total, 0, 0, total),
            (report.Claims.Count, report.Count(Verdict.OutOfScope), report.Count(Verdict.Unexamined), report.Count(Verdict.Pass)));

        // Stated, so a claim added or lost without being named here moves this rather than the sum. 975 from 15.1, its
        // fund's file row and the Run page's members, 979 from 15.2's first half, section 17's three readings and
        // section 18's company filing no dated income, 981 from 15.3, section 18's filing the history pull cannot
        // read and holding matched to no code, 983 from 15.1's second half, the index families' catalogue and matrix
        // rows, 985 from 15.4, the sweep answers' catalogue and matrix rows, 995 from 15.2's second half, the member
        // reader's catalogue and matrix rows, its two stores, section 17's and section 18's rows, the fixture's, the name
        // page's member readings and the run page's two parts, 997 from 15.5, the index rule trades' store and section
        // 18's row on a registered rule the night does not read, 1000 from its second pull request, the heavyweights
        // rules' books' two stores and section 18's row on a rebalance waiting for what its design reads, 1014 from
        // 16.1, the decision cards' and the rule recorder's catalogue and matrix rows, their two stores, section 17's four
        // values and section 18's four failures, 1016 from the 16.1 ruling's local model, section 18's rows on its load
        // and on its settings, 1021 from 16.2, the taken trades' store, section 17's two values and section 18's two
        // rows, 1031 from 16.3, the follower's catalogue and matrix rows, the operator's record's and the dividend
        // readings' stores, section 17's three values and section 18's three rows, 1032 from the 14.6 correction,
        // section 18's row on a heavyweights' rebalance waiting for the closes its readings need, 1036 from the 13.10
        // correction of 2026-10-08, the checklist's two items on the store's copies and section 18's two rows on a copy
        // ended before it finished and on copies gone, and 1042 from 17.1, section 17's five rows on the searches and
        // the pulls' provider stop and section 18's row on a pull past it, and 1066 from 17.2, the rule cards' catalogue
        // and matrix rows, its three stores, section 17's two rows, section 18's two, the card's rule row as its fourteen
        // parts and the checklist's item on a live rule past its mark, 1067 from 17.3's kept bars, 1076 from 17.3's
        // ledger, the setup ledger's catalogue and matrix rows, its two stores, section 17's two rows, section 18's two
        // and the night's step, 1085 from 17.3's filings refresh, the refresher's catalogue and matrix rows, its three
        // stores, section 17's row, section 18's two and the night's step, 1089 from 17.3's Ledger page, its three
        // regions and its summary's store, 1104 from 17.4, the tester's catalogue and matrix rows, its three stores,
        // section 17's five rows, section 18's two and the Loop page's three regions, 1110 from 17.5, the autopsy's store,
        // section 17's two rows, section 18's one, the Loop page's findings and the heavyweights' card's rule, 1115 from
        // 17.6, the readings' store, section 17's two rows, section 18's one and the Loop page's readings, 1123 from
        // 17.7, the models' store, section 17's three rows, section 18's two, the card's score part and the Loop page's
        // learned score, 1127 from 17.8, section 17's two rows on the fundamentals-first family and its search,
        // section 18's one and the family's card on Tonight, and 1145 from 17.9, the apply step's and the alarm's
        // catalogue and matrix rows, their five stores, section 17's two rows, section 18's two, the Loop page's three
        // regions, Tonight's alarm line and the card's row for a rule standing at an approved change, 1149 from 17.10,
        // the monthly run's catalogue and matrix rows, section 17's row and section 18's, 1154 from the 3.1
        // correction, the chart averages' night step, catalogue and matrix rows, store and the chart's part, 1147 from
        // the 6.10 correction, which took out the overnight queue's catalogue and matrix rows, its step, section 17's
        // row, section 18's row and part, and the run page's region, 1148 from the 16.3 correction, section 17's
        // row on the dividend's steps, 1167 from 18.1, the quote job's catalogue and matrix rows, its two stores,
        // section 17's two rows, section 18's three, the range bar, the name page's eight parts and the run page's
        // quote runs, 1199 from 18.2, the dividend keeper's and the Treasury reader's catalogue and matrix rows,
        // three stores, the Treasury's step, section 17's two rows, section 18's six, the name page's seven regions and
        // the nine marks, and 1235 from 18.3, the page history reader's catalogue and matrix rows, its two stores,
        // section 17's row, section 18's seven and the gap row's part, the name page's two regions, the four marks and
        // the parts the level chart, the chart, the plan, the reactions and the moves gain, less the twelve-month
        // picture and the reactions' old place, and 1266 from 18.4, section 17's two rows, section 18's three, the
        // headline as its four parts where it was one, the risks' two columns, the calendar and the sources as their
        // sixteen and the calendar timeline as its eight, less the dates and sources, 1267 from the 17.10 correction,
        // the checklist's item on the newest monthly run, 1268 from 19.1, the card's rule row's part on the variant
        // reading no market check, and 1277 from 19.2, its store of every member's readings, three marks, Tonight's two
        // rows and its date line's part, the card's and the stock's page's chart, the five rows moving from Tonight to
        // the Run page under new keys less the five they leave, 1283 from 19.3, seventeen parts of the setup cards and
        // the heavyweights card less the eleven they retire, and 1295 from 19.4, its two stores, section 18's rule the
        // per-rule test cannot walk, paper trading's seven rows and the trade log's two, and 1303 from 19.5, Universe's
        // tiles and its eight rows beside them, the Run page's corrections and section 17's two rows, less the sector
        // strip's four parts, and 1305 from 19.6, the Queue's reports written by hand and section 17's window, and 1306
        // from the second 19.4 correction of 2026-10-13, paper trading's start and the version an account counts, and 1307
        // from the 19.6 correction of 2026-10-14, the Queue's Write now press, and 1312 from 19.7, its twenty-four rows
        // and parts of the remaining screens less the nineteen it retires, and 1313 from 19.8, Tonight's card of the stocks
        // one gate short, and 1316 from 19.10 on the operator's rulings of 2026-10-15, the fill step's catalogue and matrix
        // rows and its store, and 1327 from 19.11 on the rulings of 2026-10-16, the chart page's ten rows and the Run page's
        // time of every page, and 1330 from 19.12 on the same rulings, which readings go with winners on the Ledger page,
        // its store and section 17's row, and 1337 from 19.13 on the operator's ruling of the same day, the insider trades'
        // catalogue and matrix rows, their two stores, section 17's row, section 18's and 15.9's region, and 1340 from the
        // 17.3 correction of 2026-10-16, the SEC tickers step's catalogue and matrix rows and its store, and 1349 from
        // 20.1, the local run's catalogue and matrix rows, the reading pins' store, section 17's row, section 18's four and
        // the Run page's local model region, and 1355 from 20.2, the release fetch's catalogue and matrix rows, its two
        // stores, section 17's row and section 18's, and 1362 from 20.3, the accuracy report's catalogue and matrix rows,
        // the three stores of the releases' filers, readings and probes, section 17's row and section 18's, and 1364 from
        // 20.4, the tone variant's card row in 15.7 and section 17's window row, and 1366 from 20.5, the local comparison's
        // catalogue and matrix rows, and 1372 from 20.9, the idea generator's catalogue and matrix rows, its store, the Loop
        // page's row and section 18's two, and 1378 from the 19.4 correction of 2026-10-22, paper trading's seven rows for
        // its parts less its table of every account, and 1379 from the 20.3 correction of the same day, the release
        // checks' store, and 1383 from 20.12, the chart page's graphs and their three marks, and 1396 from 22.1, the dip
        // family's catalogue and matrix rows, its four stores, section 17's row, section 18's four, its card on Tonight and
        // its trades on Past picks, and 1400 from 20.8, merged after them, the usefulness store, the Ledger page's and the
        // Loop page's rows and section 17's window row, and 1417 from 20.13, the analyst job's and the ratings job's
        // catalogue and matrix rows, their three stores, section 17's three rows, section 18's four, the target range and
        // the chart page's firm actions and analysts by name, and 1418 from the 20.13 correction of 2026-10-23, section
        // 17's row for the 15 days a stock's TipRanks press waits, and 1421 from 22.2, section 17's grid of the dip's
        // sweep, section 18's row for a market series it reads missing a session and the Ledger page's dip counts, and 1422
        // from 22.4, the chart page's brief read, and 1424 from 22.6, Tonight in one minute and the page's words at its foot,
        // and 1433 from 22.8, the fundamentals scorecard's catalogue and matrix rows, its store, section 17's numbers,
        // section 18's three and its card on the chart page and the name page, and 1443 from 22.9, Quality at a fair price's
        // catalogue and matrix rows, its three stores, section 17's starting settings, section 18's two, its card on
        // Tonight and its step in section 14, and 1444 from 22.10, section 17's grid of its history test, and 1454 from
        // 22.13, the Fundamentals family's catalogue and matrix rows, its three stores, its step in section 14, its card on
        // Tonight, section 17's settings and section 18's two, and 1455 from 22.14, section 17's grid of its history test,
        // and 1457 from 21.3, the score audit's catalogue and matrix rows, and 1459 from 21.4, section 17's exposure and
        // ranking rows, and 1460 from 21.4's catalogue part, section 17's row for the readings the operator chose, and 1461
        // from 21.4's correction, section 18's row for a history build asked for a session the night wrote, and 1476 from
        // 21.6, the trends fetcher's, the ratings refresh's and the short interest reader's catalogue and matrix rows,
        // their two stores, section 17's three rows, section 18's two, the Run page's count of the refresh's runs and the
        // Ledger page's line on the readings' sources, and 1477 from 21.7, the setups' chance on a pick's card, and 1478 from
        // 21.8, section 17's ranking variant, and 1480 from 21.9, section 17's graded exposure variant and paper trading's
        // trade sized at half, and 1482 from 21.10, section 17's windows and floors of choosing a version and the Loop page's
        // row of it, and 1485 from 21.11, paper trading's combined account, section 17's row of its settings and section
        // 18's row for a stock two families picked, and 1486 from 21.12, section 17's row of the monthly run's housekeeping
        // asks, and 1488 from 21.13, Tonight's market strip and the copy's, and 1491 from 21.14, the drift surprises check's
        // catalogue and matrix rows and paper trading's tone variant's line, and 1497 from 22.16, Home's six regions, and 1498
        // from the 18.4 correction of 2026-11-02, section 17's row of the report page's day limits, and 1501 from 22.33, the
        // ticker joins' catalogue, matrix and store rows, and 1506 from 22.37, the chart's line, the chart checker's catalogue
        // and matrix rows and its two stores, and 1510 from 22.38's session marks' catalogue, matrix and store rows, 1517 from the late bars' two catalogue and two matrix rows, their store and the two page rows, 1522 from what the read-back left open, 1530 from 22.41's reader, store and five rows of the pages, and 22.40's
        // dividend waits' store row, and 1546 from 23.1, the data checker's and the history end filings' catalogue and matrix
        // rows, the data checks' store, section 17's four rows, section 18's row and the History page's two, and 1555 from
        // 23.2, the pooled test's catalogue and matrix rows, its two stores, section 17's row, section 18's row and the three
        // page rows, and 1570 from 23.3, the long history's three catalogue and three matrix rows, its three stores, section 17's
        // four rows, section 18's row and the History page's row, and 1582 from 23.4, the long price pull's catalogue and matrix
        // rows, its six stores, section 17's row, section 18's two rows and the History page's row, and 1590 from 23.5, the
        // long fact pull's and the long first-year reader's catalogue and matrix rows, its store, section 17's row, section
        // 18's row and paper trading's survivors line, and 1600 from 23.6, the long history reader's and the long ledger
        // reader's catalogue and matrix rows, its three stores, section 17's row, section 18's row and the History page's row,
        // and 1602 from 23.7, section 17's row of the long test and paper trading's row of the verdict over the long history,
        // and 1607 from 23.9, the sector splits reader's catalogue and matrix rows, section 17's two rows and the History
        // page's labels row, and 1616 from 23.8, the long search's and the plan point test's catalogue and matrix rows, their
        // two stores, section 17's two rows and the Loop page's row of the long history, and 1617 from the 23.6 correction, the
        // long outliers' store, and 1618 from the 23.4 correction, the History page's marks owed, and 1620 from the 22.6
        // correction of 2026-11-09, a pick's card's and Home's idea's record over the long history, and 1621 from its next, a
        // setup's record on its tile, and 1622 from the 22.16 correction of 2026-11-09, Home's picks watched and not drawn, and
        // 1623 from its next, a plan that buys at a zone, and 1624 from the 22.17 correction of 2026-11-09, the records and the
        // picks watched on the read-only copy, and 1625 from 23.10's second part, the match check's catalogue and matrix rows
        // less section 14's step asking for the reported quarters, and 1627 from its replay fix, the replay's catalogue and
        // matrix rows, and 1628 from the operator's ruling of 2026-11-16, Tonight's row of a book's own exit, and 1632 from the
        // 23.10 correction of 2026-11-17, the names refresh's catalogue and matrix rows, its store's row and section 17's row of
        // its names, and 1641 from 24.3, the AI stock picker's fact writer's and naming test's catalogue and matrix rows, their two
        // stores, section 17's two rows and section 18's row, and 1651 from 24.4, the judge picker's catalogue and matrix
        // rows, its four stores, section 14's step, section 17's menu and section 18's two rows, and 1652 from 24.5, section
        // 17's row of the AI stock picker's four accounts, and 1658 from 24.6, the AI stock picker's page's five regions and Home's line of it,
        // and 1659 from 24.7, section 18's row of the judge's replay, and 1661 from 24.11, the Run page's row of the splits the
        // share check does not read and section 18's row of their causes, and 1665 from 24.12, the fallback facts fill's catalogue
        // and matrix rows, its store's row and section 18's row of a filer filing no operating income, and 1666 from 24.13, the AI
        // judge's page on an empty record, and 1670 from 24.14, section 17's row of the facts a judge pick names, section 18's
        // row of a pick refused for them and the judge's page's two rows, and 1672 from 24.15, Home's past nights and each card's
        // line on what has happened since, and 1673 from the 24.14 correction of 2026-11-21, the judge's page's row of an earlier
        // version's picks in an account of their own, and 1678 from 24.17, the case for promotion's three regions, section 18's row
        // of a press on a case and section 17's row of the rule, and 1681 with every member's readings on every session's two
        // stores and the History page's row of them, and 1683 with the paper reads' catalogue and matrix rows, and 1690 with the
        // stored cases' and their words' catalogue, matrix and store rows and section 18's row of a case's answer refused, and
        // 1695 with the promotion swap's catalogue and matrix rows, the presses' and swaps' stores and section 18's row of a
        // Promote whose variant no longer stands, and 1701 with the picker within each index's section 17 and 18 rows and its
        // page's four, and 1705 with the picker's page from its mockup, and 1712 with the notebook, the grammar and the one
        // tester, and 1721 with the survivors, and 1729 with the researcher, and 1730 with the earlier version's picks, and
        // 1736 with the buy range, and 1743 with the idea box, and 1745 with never stuck, and 1747 with the 24.19 correction's
        // marks ruled and the History page's row of the marks to rule, and 1751 with the pullbacks' search's catalogue and
        // matrix rows, section 17's grid and the Loop page's card, and 1752 with the correction's second part's section 17 row, and 1753 with the store of the sessions held none
        // of the renames and spans, and 1754 with the picker's page one night at a time, and 1759 with 24.46's five rows of
        // Tonight redesigned, and 1763 with the January pin move's four section 17 rows, and 1769 with its background
        // variants' six rows, and 1777 with 24.30's reading recipes' eight, and 1782 with 24.31's trained partner's five, and
        // 1786 with 24.36's reviewer's four, and 1792 with the 24.19 closing plan's second source fill's six, and 1805 with
        // 24.47's order changes and fill odds' thirteen, and 1809 with the 24.19 check's settling's four, and 1810 with 24.48's
        // setup panel, and 1812 with 24.49's AI stock picker's two tabs and its trades, 1814 with 24.47's correction's merge
        // guard and 1815 with its trailing stops, 1821 with 24.32's AI stock picker's own rules, 1828 with 24.33's versions, 1829 with
        // the picker's past cases and 1833 with the partner's account and what the picker learns, and 1837 with 24.52's plan odds,
        // and 1850 with the session's checks and Reached today's thirteen, and 1851 with its correction's group outside the range,
        // and 1853 with its day shown and what the night recorded, and 1858 with the picks proof keeper's two rows, its store, Home's
        // banner and the Run page's list, and 1867 with the AI judge's review's nine, and 1868 with a picker's pick's past cases,
        // and 1874 with the picker's lessons' six, and 1875 with the store of the picker's draw, and 1880 with 24.56's site
        // sweep keeper's two rows, its store, Home's banner and the Run page's list, and 1884 with Paper trading's four pages' four,
        // and 1888 with a plan's place in its list and a stock's one page's four, 1893 with the books in the loop's five, and 1901
        // with the new readings' eight, and 1902 with the queue page's off-peak run, and 1903 with Home's line of what a run
        // overnight did not do, and 1861 with Past picks' claims taken out, and 1867 with the Run page's board, the Loop page's
        // three parts, a stock's tabs and the History page's parts, and 1868 with the Ledger page's verdict, and 1876 with
        // the verdict sums' catalogue and matrix rows, their four stores, section 17's row of the live line's wait and
        // section 18's row of a year of bills the Treasury refuses, and 1878 with the stores of each rule's years and markets,
        // and 1879 with the store of each rule's revisions, and 1883 with a rule's page's four cards off the verdict sums, and
        // 1884 with the picker's accounts' card, and 1885 with the loop's table beside the four checks, and 1887 with what a
        // change's test left out and the change whose test left out nothing, and 1891 with the Loop page's tabs, its month in
        // one line, its changes placed and its strategies a pill each, and 1898 with selling at the take-profit during the day,
        // and 1902 with selling at a stop during the day, and 1907 with the bar's eleven, six of the warnings the pages drew
        // taken out, and 1908 with how long a page's headings run, and 1909 with how many rows of a table may read alike, and 1910 with a
        // chart's mark drawn in black, and 1911 with the bar's line saying a newer version is running, and 1912 with
        // how many times a page may say one sentence, and 1913 with what a page may weigh as it opens, and 1917
        // with the story writer's catalogue and matrix rows, its store and section 18's row of its answer refused, and 1918 with
        // what each line of a sums run was worked from, and 1919 with a trade's per cent of its cost, and 1920 with a figure a page
        // draws with no dollar sign, and 1930 with the read before a buy: its catalogue and matrix rows, its five stores, section
        // 17's rows of its limits and of its question's trial, and section 18's row of an order that could not be read, and 1937 with
        // what an account did where the news held its order: the night's step, its catalogue and matrix rows, its store, and the
        // pages' rows of the orders held and of a strategy's two accounts, and 1939 with why each paper trade lost money: the page's
        // row and section 17's, and 1942 with a strategy the operator stops: its closing's catalogue and matrix rows and section 18's
        // row of it, and 1943 with the store of what an order opened outside its range did in it, and 1944 with the store of the
        // filings a company's own sale is told from, and 1946 with the catalogue and matrix rows of the closing of what replaced
        // settings still held, and 1948 with the two stores of an industry's news, and 1950 with the catalogue and matrix rows of the
        // test of one account taking an index's six strategies' orders, and 1952 with that account's card on Accounts and its page,
        // and 1953 with the store of the days each stock's company began being bought out and stopped being so, and 1954 with the page
        // of older versions, and 1955 with the page of everything running, and 1956 with the store of the tests stopped while they waited,
        // and 1965 with the one check of whose news a story is: its test's four stores, catalogue and matrix rows and section 17's
        // row, and the pages' rows of the button beside a news line and of the newest test, and 1971 with the month's winners: their
        // store, their keeper's catalogue and matrix rows and the page's three parts, and 1974 with the store of a new test's result on
        // past prices and the catalogue and matrix rows of what works it, and 1981 with the news study's five stores and its catalogue
        // and matrix rows, and 1986 with the five its trades are read into beside the market.
        Assert.Equal(
            (789, 853, 6, 4, 855, 876, 1986),
            (before, predicted, PhaseThirteenMoved[0].Rows.Length, PhaseThirteenMoved[1].Rows.Length, actual, now, total));
    }
}
