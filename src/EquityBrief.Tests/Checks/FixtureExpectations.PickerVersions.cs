using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From 24.33, the AI stock picker using its own rules for each index, on the operator's order of 2026-11-21 and their amendment
// of 2026-11-22: each worked by hand.
// see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
// see: A running picker version trailing its index's fund and random picks is marked failing, and its index's paper versions are bounded by the survivors' rules
public partial class FixtureExpectations
{
    internal static readonly string[] PickerVersionClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "The picker's versions"),
        CheckReach.Key(Scope.FailureTable, "A press on a picker version that does not count"),
    ];

    internal static string[] PickerVersionRows => [.. ComponentAccess.VersionDeskRows, .. SchemaColumns.PickerVersionStoreRows, .. PickerVersionClaims];

    // The passed rule ranked best on the early years makes the version; the stocks it qualifies on a night are every member in
    // its bands, by ticker; and the card's line says what it qualified and picked, or the page that none has passed.
    [Fact]
    public void TheBestPassedRuleMakesTheVersionAndItsQualifiedStocksAndLinesAreWorkedByHand()
    {
        Assert.Equal("b", PickerVersions.BestPassed([("a", 0.10), ("b", 0.25), ("c", null), ("d", 0.25)]));
        Assert.Null(PickerVersions.BestPassed([("c", null)]));

        var night = new DateOnly(2026, 12, 7);
        double[] cuts = [1, 2, 3, 4, 5, 6, 7, 8, 9];
        var rule = new PickerRule("SML", [new IdeaCondition("rsi", 1, 3), new IdeaCondition("beta", 8, 10)], "strength", true, JudgeMenu.Holds[1].Words, JudgeMenu.Whole);
        IdeaSetup Member(string ticker, double rsi, double? beta) =>
            new(ticker, night, beta is { } held ? new Dictionary<string, double> { ["rsi"] = rsi, ["beta"] = held } : new Dictionary<string, double> { ["rsi"] = rsi });

        // ZED and ACE hold both bands; BEE's beta stands in its 7th tenth; CAT holds no beta; DOG's rsi stands in its 4th tenth.
        IdeaSetup[] members = [Member("ZED", 1, 9), Member("BEE", 2, 7), Member("ACE", 3, 8.5), Member("CAT", 1, null), Member("DOG", 3.5, 9)];

        Assert.Equal(["ACE", "ZED"], PickerVersions.Qualified(rule, members, new Dictionary<string, double[]> { ["rsi"] = cuts, ["beta"] = cuts }));
        Assert.Empty(PickerVersions.Qualified(rule, members, new Dictionary<string, double[]> { ["rsi"] = cuts }));

        Assert.Equal("Its rule qualified 12 of the S&P 600's stocks tonight and it picked the best quarter: 3.", PickerVersions.RuleWords("S&P 600", 12, 3));
        Assert.Equal("Its rule qualified 40 of the S&P 600's stocks that night. A quarter would be 10; it picked its limit of 5.", PickerVersions.RuleWords("S&P 600", 40, 5, past: true));
        Assert.Equal("Its rule qualified none of the S&P 600's stocks tonight.", PickerVersions.RuleWords("S&P 600", 0, 0));
        Assert.Equal("No rule of its own yet in the S&P 400: 7 rules tried, none passed from 2019 on.", PickerVersions.NoRuleWords("S&P 400", 7));
        Assert.Equal("No rule of its own yet in the S&P 400: 1 rule tried, none passed from 2019 on.", PickerVersions.NoRuleWords("S&P 400", 1));
    }

    // The failing check by hand on both sides of each condition: under 30 closed picks it reads nothing; trailing the fund and
    // random picks both is failing, trailing one alone is not; a rule version worse than its worst stretch of as many trades in a
    // row is failing too, one level with it is not; and once the check no longer holds its line is gone.
    [Fact]
    public void TheFailingCheckIsWorkedByHandOnBothSidesOfEachConditionAndClearsByItself()
    {
        var thirty = Enumerable.Repeat(0.1, 30).ToArray();

        Assert.Null(PickerVersions.Failing("S&P 600", [.. thirty.Take(29)], 0.5, 0.5));
        Assert.Equal("Trailing the S&P 600 fund and random picks over its last 30 closed picks.", PickerVersions.Failing("S&P 600", thirty, 0.2, 0.15));
        Assert.Null(PickerVersions.Failing("S&P 600", thirty, 0.2, 0.05));
        Assert.Null(PickerVersions.Failing("S&P 600", thirty, 0.05, 0.2));
        Assert.Null(PickerVersions.Failing("S&P 600", thirty, 0.1, 0.1));

        // Tested trades whose worst 30 in a row average 0.2: a live mean of 0.1 is worse; one of 0.2 is level and not.
        var tested = Enumerable.Repeat(0.5, 40).Concat(Enumerable.Repeat(0.2, 30)).Concat(Enumerable.Repeat(0.6, 10)).ToArray();

        Assert.Equal(0.2, PickerVersions.WorstStretch(tested, 30)!.Value, 9);
        Assert.Null(PickerVersions.WorstStretch(tested.Take(29).ToArray(), 30));
        Assert.Equal("Worse over its last 30 closed picks than any 30-pick stretch from 2005 to 2018.", PickerVersions.Failing("S&P 600", thirty, 0, 0, tested));
        Assert.Null(PickerVersions.Failing("S&P 600", Enumerable.Repeat(0.2, 30).ToArray(), 0, 0, tested));
        Assert.Equal("Trailing the S&P 600 fund and random picks over its last 30 closed picks, and worse than any 30-pick stretch from 2005 to 2018.", PickerVersions.Failing("S&P 600", thirty, 0.2, 0.15, tested));
    }

    // Waiting versions take a slot in the order made within the survivors' cap of 9 and the versions the night has time for,
    // the rest queued by the cap or by the night's time.
    [Fact]
    public void AWaitingVersionPastTheCapOrTheNightsTimeQueuesAndTheRestRunInTheOrderMade()
    {
        var waiting = Enumerable.Range(1, 11).Reverse().Select(made => new PickerVersionRow(made, "MID", made, "r", null, PickerVersions.FromRule)).ToArray();
        var slots = PickerVersions.Slots(waiting, int.MaxValue);

        Assert.Equal(Enumerable.Range(1, 11), slots.Select(one => one.Version.Made));
        Assert.Equal(9, slots.Count(one => one.Slot == PickerSlot.Runs));
        Assert.Equal([10, 11], slots.Where(one => one.Slot == PickerSlot.QueuedForCap).Select(one => one.Version.Made));

        var short_ = PickerVersions.Slots(waiting, 4);

        Assert.Equal([1, 2, 3, 4], short_.Where(one => one.Slot == PickerSlot.Runs).Select(one => one.Version.Made));
        Assert.Equal([5, 6, 7, 8, 9], short_.Where(one => one.Slot == PickerSlot.QueuedForTime).Select(one => one.Version.Made));
        Assert.Equal(9, Core.Loop.Survivors.Room);
    }

    // A case by hand on both sides of each condition: 50 closed trades and a mean above the running version's, the fund's and
    // random picks', and the click window from the monthly run to the night after it.
    [Fact]
    public void ACaseStandsOnlyOverFiftyTradesBeatingTheRunningVersionTheFundAndRandomPicksAndTheClickCountsInItsWindow()
    {
        Assert.True(PickerVersions.CaseStands(50, 0.3, 0.2, 0.1, 0.25));
        Assert.False(PickerVersions.CaseStands(49, 0.3, 0.2, 0.1, 0.25));
        Assert.False(PickerVersions.CaseStands(50, 0.2, 0.2, 0.1, 0.1));
        Assert.False(PickerVersions.CaseStands(50, 0.3, 0.2, 0.3, 0.1));
        Assert.False(PickerVersions.CaseStands(50, 0.3, 0.2, 0.1, 0.35));
        Assert.False(PickerVersions.CaseStands(50, 0.3, null, 0.1, 0.25));

        var run = new DateOnly(2026, 12, 5);
        var night = new DateOnly(2026, 12, 7);

        Assert.True(PickerVersions.ClickCounts(run, night, run, beforeTheNight: true));
        Assert.True(PickerVersions.ClickCounts(run, night, new DateOnly(2026, 12, 6), beforeTheNight: true));
        Assert.True(PickerVersions.ClickCounts(run, night, night, beforeTheNight: true));
        Assert.False(PickerVersions.ClickCounts(run, night, night, beforeTheNight: false));
        Assert.False(PickerVersions.ClickCounts(run, night, new DateOnly(2026, 12, 8), beforeTheNight: true));
        Assert.False(PickerVersions.ClickCounts(run, night, new DateOnly(2026, 12, 4), beforeTheNight: true));
        Assert.Equal("Press Promote before the night of 7 Dec to switch from that night.", PickerVersions.WindowWords(night));
        Assert.Equal("Goes live only at a monthly run: the next is 2 Jan.", PickerVersions.ClosedWords(new DateOnly(2027, 1, 2)));
    }

    // Over a constructed store: with no version made each index runs its first version alone; on the S&P 600 a version made from
    // a rule runs on paper from the night after it was made with its rule and cut points; ten more waiting, the tenth and later
    // past the cap queue; a press that counted on a standing case switches the index from its first night and not before, the
    // version it replaced running as replaced; a press that did not count switches nothing; a second switch leaves the older
    // replaced version running on paper until a stop press counts; and every switch is written once.
    [Fact]
    public async Task TheNightRunsTheRunningAndReplacedVersionsQueuesPastTheCapAndSwitchesOnlyOnACountedPressFromItsNight()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 8, 2, 0, 0, TimeSpan.Zero), Core.Time.SessionZones.UnitedStates);
        var picker = new Worker.Judge.JudgePicker(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => "{}"), settings), settings, clock, store.DatabaseFile, store.Root, NoWait);

        var (first, none) = await picker.NightSlotsAsync(new DateOnly(2026, 11, 30));

        Assert.Equal(["GSPC|Running|0", "MID|Running|0", "SML|Running|0"], first.Select(Said));
        Assert.Empty(none);

        // One rule version made on Sunday 29 Nov, and ten more waiting on the S&P 600.
        store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('SML', 1, 'event every(600) · if rsi below tenth 4 · rank by strength highest · hold 2 weeks · take profit the whole at 2 times the risk', '{\"rsi\":[1,2,3,4,5,6,7,8,9]}', NULL, 'rule', 7, '2026-11-29', 'r', '2026-11-29T13:00:00Z');");
        store.Execute("INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('SML', 1, 'paper', '2026-11-29', 'made', '2026-11-29T13:00:00Z');");

        foreach (var made in Enumerable.Range(2, 10))
        {
            store.Execute($"INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('SML', {made}, 'l{made}', '{{}}', 1, 'rule', 7, '2026-11-29', 'r', '2026-11-29T13:00:00Z');");
            store.Execute($"INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('SML', {made}, 'paper', '2026-11-29', 'made', '2026-11-29T13:00:00Z');");
        }

        var (slots, queued) = await picker.NightSlotsAsync(new DateOnly(2026, 11, 30));
        var paper = slots.Where(slot => slot.Index == "SML" && slot.Standing == Core.Judge.JudgeStanding.Paper).ToArray();

        Assert.Equal(Enumerable.Range(1, 9), paper.Select(slot => slot.Made));
        Assert.Equal([10, 11], queued.Select(slot => slot.Made));
        Assert.StartsWith("event every(600) · if rsi below tenth 4", paper[0].Rule, StringComparison.Ordinal);
        Assert.Equal(9, paper[0].Cuts!["rsi"][8]);

        // A press that did not count, and one that counted on version 1's standing case with its first night 7 Dec.
        store.Execute("INSERT INTO picker_version_press (index_code, made, kind, monthly_run, first_night, stands, counted, said, pressed_at) VALUES ('SML', 2, 'promote', '2026-12-05', '2026-12-07', 1, 0, 'Goes live only at a monthly run', '2026-12-08T01:00:00Z');");
        store.Execute("INSERT INTO picker_version_press (index_code, made, kind, monthly_run, first_night, stands, counted, said, pressed_at) VALUES ('SML', 1, 'promote', '2026-12-05', '2026-12-07', 1, 1, 'switches from the night of 7 Dec', '2026-12-06T10:00:00Z');");

        var (before, _) = await picker.NightSlotsAsync(new DateOnly(2026, 12, 4));

        Assert.Equal(0, before.Single(slot => slot.Index == "SML" && slot.Standing == Core.Judge.JudgeStanding.Running).Made);

        var (switched, _) = await picker.NightSlotsAsync(new DateOnly(2026, 12, 7));

        Assert.Equal(1, switched.Single(slot => slot.Index == "SML" && slot.Standing == Core.Judge.JudgeStanding.Running).Made);
        Assert.Equal(0, switched.Single(slot => slot.Index == "SML" && slot.Standing == Core.Judge.JudgeStanding.Replaced).Made);
        Assert.DoesNotContain(switched, slot => slot.Index == "SML" && slot.Standing == Core.Judge.JudgeStanding.Paper && slot.Made is 1 or 0);
        Assert.Equal(["0|replaced", "1|running"], Query(store, "SELECT made || '|' || standing FROM picker_version_event WHERE why LIKE 'switched on press %' ORDER BY id;"));

        // Read again the same night, nothing is written twice.
        await picker.NightSlotsAsync(new DateOnly(2026, 12, 7));

        Assert.Equal(2L, Scalar(store, "SELECT COUNT(*) FROM picker_version_event WHERE why LIKE 'switched on press %';"));

        // A second switch at the next monthly run leaves version 0 the older replaced, running on paper until its stop press counts.
        store.Execute("INSERT INTO picker_version_press (index_code, made, kind, monthly_run, first_night, stands, counted, said, pressed_at) VALUES ('SML', 2, 'promote', '2027-01-02', '2027-01-04', 1, 1, 's', '2027-01-03T10:00:00Z');");

        var (second, _) = await picker.NightSlotsAsync(new DateOnly(2027, 1, 4));

        Assert.Equal((2, 1), (second.Single(slot => slot.Index == "SML" && slot.Standing == Core.Judge.JudgeStanding.Running).Made, second.Single(slot => slot.Index == "SML" && slot.Standing == Core.Judge.JudgeStanding.Replaced).Made));
        Assert.Contains(second, slot => slot.Index == "SML" && slot.Standing == Core.Judge.JudgeStanding.Paper && slot.Made == 0);

        store.Execute("INSERT INTO picker_version_press (index_code, made, kind, monthly_run, first_night, stands, counted, said, pressed_at) VALUES ('SML', 0, 'stop', '2027-02-06', '2027-02-08', 1, 1, 's', '2027-02-07T10:00:00Z');");

        var (stopped, _) = await picker.NightSlotsAsync(new DateOnly(2027, 2, 8));

        Assert.DoesNotContain(stopped, slot => slot.Index == "SML" && slot.Made == 0);

        foreach (var write in new[] { "UPDATE picker_version SET made = 9;", "DELETE FROM picker_version;", "UPDATE picker_version_event SET standing = 'paper';", "DELETE FROM picker_version_event;", "UPDATE picker_version_press SET counted = 1;", "DELETE FROM picker_version_press;" })
        {
            Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute(write));
        }

        static string Said(Core.Judge.JudgeSlot slot) => $"{slot.Index}|{slot.Standing}|{slot.Made}";
    }

    // A version running on a rule through recorded answers: on the constructed night of 120 members the S&P 500 runs its rule
    // version, rsi in its lowest three tenths; T093 and T007 hold it on the night's readings and the other 118 do not, so round
    // one asks nothing, its two qualified stand as its marks, round two ranks them in one question, and the best quarter of
    // two, rounded up, is the first; its run counts them as kept.
    [Fact]
    public async Task AVersionRunningOnARuleTakesTheStocksItsRuleQualifiesAsItsMarksAndPicksTheirBestQuarter()
    {
        using var store = PickStore();
        var place = Core.Ledger.LedgerReadings.All.Select((reading, at) => (reading.Column, at)).Single(one => one.Column == "rsi").at;
        string Readings(double rsi) => "[" + string.Join(",", Enumerable.Range(0, Core.Ledger.LedgerReadings.All.Count).Select(at => at == place ? rsi.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null")) + "]";

        store.Execute("INSERT INTO ledger_reading (index_code, session_date, ticker, readings, pin) VALUES " + string.Join(", ", Enumerable.Range(0, 120).Select(at => FormattableString.Invariant(
            $"('GSPC', '{PickNight}', 'T{at:000}', '{Readings(at is 7 or 93 ? 1 : 9)}', 'p')"))) + ";");
        store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('GSPC', 1, 'event every(500) · if rsi below tenth 4 · rank by strength highest · hold 2 weeks · take profit the whole at 2 times the risk', '{\"rsi\":[1,2,3,4,5,6,7,8,9]}', NULL, 'rule', 7, '2026-11-15', 'r', '2026-11-15T13:00:00Z');");
        store.Execute("INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('GSPC', 1, 'running', '2026-11-16', 'switched', '2026-11-16T01:00:00Z'), ('GSPC', 0, 'replaced', '2026-11-16', 'switched', '2026-11-16T01:00:00Z');");

        var feed = new PickFeed(PickTargets);
        var night = await PickNightRun(store, feed, PickEvening, "judge-rule");
        var running = night.Indices.Single(index => index.Index == "GSPC" && index.Run == "judge-rule-500");

        Assert.Equal((Worker.Judge.JudgePicker.Picked, 120, 2, 1, 0), (running.Outcome, running.Screened, running.Kept, running.Asks, running.AsksFailed));
        Assert.Equal(["T093", "T007"], running.Picks.Select(pick => pick.Ticker));
        Assert.Equal([true, false], running.Picks.Select(pick => pick.InQuarter));
    }
}
