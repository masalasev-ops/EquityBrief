using System.Globalization;
using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Data.Migrations;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Bars;
using EquityBrief.Worker.Membership;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// corporate-actions. An action on a current member triggers a full-year
// refetch, the replacement is atomic, and a failure of the check itself marks
// the name suspect rather than passing.
//
// The action is read from a captured provider response and not a constructed
// one, which is the obligation 1.2 filed against this checkpoint. Three
// requests settled the shapes before the parser existed, and two of them would
// have been written wrong from the endpoint's name alone: a split's value is a
// ratio in a string, and the exchange is under `exchange` where the price bulk
// file calls it `exchange_short_name`.
public class CorporateActions
{
    internal static CheckReach Reach => new(
        "corporate-actions",
        ["fixtures/membership-2026-09-05"],
        [
            // The catalogue and matrix rows are not here. Their notes describe a
            // declaration reconciled against the row, the matrix row, SCHEMA's
            // ownership and the component's own source, and this check performs
            // none of that: component-access does, and 3.0's sweep found the
            // claims naming a check whose tests could not fail on them.
            CheckReach.Key(Scope.FailureTable, "A split or dividend not caught"),
            CheckReach.Key(NightlyRunSteps.Heading, ActionsStep),
        ]);

    // Section 14's step, as the document states it from 18.2.
    internal const string ActionsStep =
        "Check splits and dividends, refetch the full year for any name affected, and keep each dividend the answer carries for a member the night stores (see: Each dividend a member paid is kept from the night's bulk answer and from one history run, and read as the provider restated it on the day it was read).";

    const string Fixture = "membership-2026-09-05";
    const string Index = "GSPC";

    // The session the captured action file is for. AAPL went ex-dividend on
    // this date, which is a real action inside the stored year.
    static readonly DateTimeOffset ActionNight = new(2026, 8, 10, 21, 10, 0, TimeSpan.Zero);
    static readonly DateTimeOffset Backfilled = new(2026, 9, 5, 21, 10, 0, TimeSpan.Zero);

    static string FixtureFolder() => Path.Combine(Repository.Root, "fixtures", Fixture);

    static Task<TemporaryStore> Stored() => Loaded(new TemporaryStore().Migrated());

    // The index and its stored year, loaded into a store the test has already migrated.
    static async Task<TemporaryStore> Loaded(TemporaryStore store)
    {
        var clock = FixedClock.At(Backfilled, SessionZones.UnitedStates);

        await new MembershipLoader(
            RecordedIndexMembershipFeed.FromFile(Path.Combine(FixtureFolder(), "index-constituents.json")),
            clock,
            store.DatabaseFile).LoadAsync(Index, "run-0");

        await new Backfill(
            RecordedHistoricalBarFeed.FromFolder(FixtureFolder()),
            clock,
            store.DatabaseFile).RunAsync(Index, "run-1");

        return store;
    }

    static CorporateActionChecker Checker(TemporaryStore store, IHistoricalBarFeed? history = null) =>
        new(RecordedCorporateActionFeed.FromFolder(FixtureFolder()),
            history ?? RecordedHistoricalBarFeed.FromFolder(FixtureFolder()),
            FixedClock.At(ActionNight, SessionZones.UnitedStates),
            store.DatabaseFile);

    // A feed whose first attempt fails, wrapped in the real retry.
    //
    // 2.2's third done condition. A retry over a non-idempotent write is a
    // defect that only appears once both exist, and the refetch is the only
    // non-idempotent write on the nightly path: it deletes a name's year and
    // reinserts it. If a second attempt were made after the delete, the name
    // would hold two years or half of one.
    sealed class FlakyHistoricalFeed(IHistoricalBarFeed inner, RetryPolicy policy) : IHistoricalBarFeed
    {
        readonly ProviderRequest request = new(policy, (_, _) => Task.CompletedTask);
        readonly HashSet<string> refused = [];

        public int Requests => inner.Requests;

        public int Attempts => request.Attempts;

        public Task<IReadOnlyList<ProviderBar>> BarsAsync(
            string ticker,
            DateOnly from,
            DateOnly to,
            CancellationToken cancellationToken = default) =>
            request.SendAsync(
                token => refused.Add(ticker)
                    ? throw new ProviderRefusal($"the feed refused {ticker} once", transient: true)
                    : inner.BarsAsync(ticker, from, to, token),
                cancellationToken);
    }

    [Fact]
    public async Task ARetriedRefetchLeavesTheYearOnceRatherThanTwice()
    {
        // Two stores and one difference between them. The refetch asks for the
        // year ending on the action night rather than on the backfill date, so
        // the row count legitimately moves; what must not move is whether a
        // retry happened. Comparing the flaky run against a clean one asks that
        // question directly, where comparing against the count before the
        // refetch would have asked a different one and failed on the answer.
        using var clean = await Stored();
        using var store = await Stored();

        var cleanOutcome = await Checker(clean).RunAsync(Index, "run-clean");

        var flaky = new FlakyHistoricalFeed(
            RecordedHistoricalBarFeed.FromFolder(FixtureFolder()),
            RetryPolicy.Standard);

        var outcome = await Checker(store, flaky).RunAsync(Index, "run-retry");

        // The retry happened, so this is not a test that passed by not
        // exercising the path. Stated rather than inferred, because a flaky feed
        // that never refused would leave every assertion below true and the
        // property untested.
        Assert.Equal(2, flaky.Attempts);
        Assert.Equal(1, outcome.Refetched);
        Assert.Equal(cleanOutcome.Refetched, outcome.Refetched);

        // And the series is what one refetch produces. Not twice that, and not
        // half of it.
        Assert.Equal(Rows(clean, "AAPL"), Rows(store, "AAPL"));
        Assert.True(Rows(store, "AAPL") > 200, $"AAPL holds {Rows(store, "AAPL")} bars, expected a year.");

        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var duplicates = connection.CreateCommand();
        duplicates.CommandText =
            "SELECT COUNT(*) FROM (SELECT session_date FROM bar WHERE ticker = 'AAPL' " +
            "GROUP BY session_date HAVING COUNT(*) > 1);";

        Assert.Equal(0, Convert.ToInt32(duplicates.ExecuteScalar()));
    }

    static (string State, string? Reason) StateOf(TemporaryStore store, string ticker)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT state, reason FROM series_state WHERE ticker = $t;";
        command.Parameters.AddWithValue("$t", ticker);

        using var reader = command.ExecuteReader();

        return reader.Read()
            ? (reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1))
            : ("absent", null);
    }

    static int Rows(TemporaryStore store, string ticker)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM bar WHERE ticker = $t;";
        command.Parameters.AddWithValue("$t", ticker);

        return Convert.ToInt32(command.ExecuteScalar());
    }

    // The stored series itself rather than its size. A rollback that restored a
    // count and not the values would satisfy a count, and the atomicity test
    // below is about which bars are there.
    static IReadOnlyList<string> Series(TemporaryStore store, string ticker)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT session_date, close FROM bar WHERE ticker = $t ORDER BY session_date;";
        command.Parameters.AddWithValue("$t", ticker);

        var rows = new List<string>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            rows.Add($"{reader.GetString(0)}|{reader.GetString(1)}");
        }

        return rows;
    }

    [Fact]
    public void TheCapturedActionsAreRealAndCarryNamesTheIndexDoesNotHave()
    {
        // Stated first. A fixture whose only action was for a fixture name
        // would leave the membership filter untested, and one whose action was
        // constructed would not satisfy the done condition at all.
        var folder = FixtureFolder();

        var dividends = RecordedCorporateActionFeed.Parse(
            File.ReadAllText(Directory.GetFiles(folder, "actions-dividends-*.json").Single()),
            CorporateActionChecker.Exchange,
            ActionKind.Dividend);

        var splits = RecordedCorporateActionFeed.Parse(
            File.ReadAllText(Directory.GetFiles(folder, "actions-splits-*.json").Single()),
            CorporateActionChecker.Exchange,
            ActionKind.Split);

        Assert.Contains(dividends, action => action.Ticker == "AAPL");
        Assert.True(dividends.Count > 1, "The dividends file holds only the one name, so the filter is untested.");
        Assert.NotEmpty(splits);

        // The split's value is a ratio in a string, which is the shape the
        // capture settled and the one a parser written first would have missed.
        Assert.All(splits, action => Assert.Contains('/', action.Value));
        Assert.All(dividends, action => Assert.False(string.IsNullOrWhiteSpace(action.Value)));
    }

    [Fact]
    public async Task AnActionOnACurrentMemberTriggersARefetch()
    {
        using var store = await Stored();

        var before = Rows(store, "AAPL");
        var outcome = await Checker(store).RunAsync(Index, "run-actions");

        Assert.Equal(1, outcome.Refetched);
        Assert.Empty(outcome.Suspect);
        Assert.Equal(CorporateActionChecker.Ok, StateOf(store, "AAPL").State);

        // Replaced rather than added to, and the count is what the refetch
        // window yields rather than a number written here. The action night is
        // a month before the backfill night, so the refetched year ends earlier
        // and holds fewer sessions: a store that had added rather than replaced
        // would hold more than either.
        var window = (await RecordedHistoricalBarFeed.FromFolder(FixtureFolder())
            .BarsAsync("AAPL", new DateOnly(2025, 8, 10), new DateOnly(2026, 8, 10))).Count;

        Assert.True(before > 250, $"AAPL held {before} bars before the check.");
        Assert.True(window > 200, $"The refetch window yields {window} sessions, expected more than 200.");
        Assert.True(window < before, "The refetch window is not smaller than the stored year, so replacement and addition look the same.");
        Assert.Equal(window, Rows(store, "AAPL"));

        // Every replaced bar names the refetch as its source, which is how a
        // reader tells a restated series from an original one.
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM bar WHERE ticker = 'AAPL' AND source = $s;";
        command.Parameters.AddWithValue("$s", CorporateActionChecker.Source);

        Assert.Equal((long)Rows(store, "AAPL"), (long)command.ExecuteScalar()!);
    }

    [Fact]
    public async Task TheActionsStepKeepsEachDividendTheAnswerCarriesForAMemberTheNightStores()
    {
        // The captured answer carries four dividends on 2026-08-10, and of them only AAPL's is a member the night stores:
        // the step hands that one to the keeper, as the night's actions step does, and the keeper keeps it once, as the
        // answer files it, with the night as its source.
        using var store = await Stored();

        var outcome = await Checker(store).RunAsync(Index, "run-dividends");
        var paid = Assert.Single(outcome.Paid!);

        Assert.Equal(
            new DividendPaid("AAPL", new DateOnly(2026, 8, 10), 0.27m, 0.27m, new DateOnly(2026, 7, 30), new DateOnly(2026, 8, 10), new DateOnly(2026, 8, 13), "Quarterly", "USD"),
            paid);
        Assert.Equal(4, (await RecordedCorporateActionFeed.FromFolder(FixtureFolder()).ActionsAsync("US", new DateOnly(2026, 8, 10))).Count(action => action.Paid is not null));

        var keeper = new EquityBrief.Worker.Dividends.DividendKeeper(FixedClock.At(ActionNight, SessionZones.UnitedStates), store.DatabaseFile);

        Assert.Equal((1, 1), ((await keeper.KeepTheNightAsync(outcome.Paid!, "run-dividends")) is var kept ? (kept.Handed, kept.Kept) : default));
        Assert.Equal(0, (await keeper.KeepTheNightAsync(outcome.Paid!, "run-dividends-again")).Kept);

        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT ticker || '|' || ex_date || '|' || amount || '|' || source FROM dividend_event;";

        Assert.Equal("AAPL|2026-08-10|0.27000|night", (string)command.ExecuteScalar()!);
    }

    [Fact]
    public async Task ANameTheIndexDoesNotHoldIsNotRefetched()
    {
        // The counter-test. The captured file carries three names that are not
        // members, and a checker that refetched what it was sent would try to
        // fetch a series the feed has no response for.
        using var store = await Stored();

        var outcome = await Checker(store).RunAsync(Index, "run-actions");

        Assert.True(outcome.Actions > outcome.Refetched,
            $"The feed returned {outcome.Actions} actions and {outcome.Refetched} were refetched, so nothing was filtered.");

        Assert.Equal(0, Rows(store, "AAMEKX"));
        Assert.Equal("absent", StateOf(store, "AAMEKX").State);
    }

    [Fact]
    public async Task AFailedCheckMarksTheNameAndLeavesItsSeriesAsItWas()
    {
        // Contradiction C. Without somewhere to put the state, a check that
        // could not run looked exactly like a check that found nothing.
        using var store = await Stored();

        var before = Rows(store, "AAPL");

        // A history feed with no response for the affected name, which is what
        // a provider outage looks like from here.
        var outcome = await Checker(store, new RecordedHistoricalBarFeed(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)))
            .RunAsync(Index, "run-actions");

        Assert.Equal(0, outcome.Refetched);
        Assert.Equal(["AAPL"], outcome.Suspect);

        var state = StateOf(store, "AAPL");

        Assert.Equal(CorporateActionChecker.Suspect, state.State);
        Assert.False(string.IsNullOrWhiteSpace(state.Reason), "The name is suspect and nothing says why.");

        // The replacement is atomic: the year is not half gone.
        Assert.Equal(before, Rows(store, "AAPL"));
    }

    [Fact]
    public async Task ARefetchInterruptedAfterTheDeleteLeavesTheOldYearEntire()
    {
        // The obligation the phase 1 sign-off carried here, and it asserts the
        // property rather than the construct.
        //
        // The two tests above claim atomicity and cannot observe it: both induce
        // their failure upstream of the DELETE, so the year was never dropped
        // and there is no half-replaced state for them to catch. Removing the
        // transaction left the whole suite green, which is what a scan for the
        // keyword reports and what a behavioural test has to refuse.
        //
        // So the failure is induced downstream of the DELETE and partway through
        // the inserts. The feed answers with a year whose third bar repeats the
        // second's date, which parses cleanly and violates the bar table's
        // primary key on insert. By then the delete has run and two rows are in,
        // which is precisely the half-replaced series nothing could reach before.
        using var store = await Stored();

        var before = Series(store, "AAPL");

        Assert.True(before.Count > 2, $"AAPL holds {before.Count} bars, and the interruption needs a year to replace.");

        // Its year reaches the night's own session, as a year the guard against a shorter
        // one lets through to the delete has to.
        const string RepeatsASession = """
            [
             {"date":"2026-08-07","open":10,"high":11,"low":9,"close":10.5,"adjusted_close":10.5,"volume":100},
             {"date":"2026-08-10","open":10.5,"high":12,"low":10,"close":11,"adjusted_close":11,"volume":110},
             {"date":"2026-08-10","open":10.5,"high":12,"low":10,"close":11,"adjusted_close":11,"volume":110}
            ]
            """;

        var outcome = await Checker(store, new RecordedHistoricalBarFeed(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["AAPL"] = RepeatsASession }))
            .RunAsync(Index, "run-actions");

        Assert.Equal(0, outcome.Refetched);
        Assert.Equal(["AAPL"], outcome.Suspect);

        // The property. The stored series is the old one entire, session by
        // session and price by price, and not the two bars that were written
        // before the third failed. Without the transaction this holds 2 rows,
        // both of them the interrupted refetch's.
        Assert.Equal(before, Series(store, "AAPL"));

        // And named on the values, not the dates. The interrupted refetch's two
        // sessions are dates the real series also holds, so an assertion on the
        // date would have passed over a half-replaced year; what it cannot hold
        // is those sessions at the refetch's own prices.
        Assert.DoesNotContain("2026-08-07|10.5", Series(store, "AAPL"));
        Assert.DoesNotContain("2026-08-10|11", Series(store, "AAPL"));

        var state = StateOf(store, "AAPL");

        Assert.Equal(CorporateActionChecker.Suspect, state.State);
        Assert.False(string.IsNullOrWhiteSpace(state.Reason), "The name is suspect and nothing says why.");

        // And the reason is the insert failing, not a guard that fired before
        // the delete. This is the assertion that keeps the interruption where it
        // has to be: the first version of this test dated its bars outside the
        // window the refetch asks for, the feed filtered them all away, and the
        // empty-refetch guard refused upstream of the delete. It passed with the
        // transaction removed, which is how it was caught.
        Assert.Contains("UNIQUE", state.Reason!, StringComparison.OrdinalIgnoreCase);

        // The other names are untouched, which is why each name refetches in its
        // own transaction rather than the whole check in one.
        Assert.NotEmpty(Series(store, "MSFT"));
    }

    [Fact]
    public async Task AnEmptyRefetchIsRefusedRatherThanEmptyingTheYear()
    {
        // The failure this guard exists for. A provider answering with an empty
        // array is not an outage a caller notices, and dropping the year before
        // discovering it is empty would delete a year of bars in response to a
        // successful request.
        using var store = await Stored();

        var before = Rows(store, "AAPL");

        var outcome = await Checker(store, new RecordedHistoricalBarFeed(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["AAPL"] = "[]" }))
            .RunAsync(Index, "run-actions");

        Assert.Equal(["AAPL"], outcome.Suspect);
        Assert.Equal(before, Rows(store, "AAPL"));
        Assert.Contains("no bars", StateOf(store, "AAPL").Reason!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASuspectNameBecomesOkAgainWhenItsCheckSucceeds()
    {
        // The state is a statement about now rather than a history, so it has
        // to be able to clear. A mark that only ever went one way would leave
        // every name suspect forever after one bad night.
        using var store = await Stored();

        await Checker(store, new RecordedHistoricalBarFeed(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)))
            .RunAsync(Index, "run-bad");

        Assert.Equal(CorporateActionChecker.Suspect, StateOf(store, "AAPL").State);

        await Checker(store).RunAsync(Index, "run-good");

        Assert.Equal(CorporateActionChecker.Ok, StateOf(store, "AAPL").State);
        Assert.Null(StateOf(store, "AAPL").Reason);
    }

    // A day with no action on any name, which is most days.
    sealed class NoActionFeed : ICorporateActionFeed
    {
        public int Requests { get; private set; }

        public Task<IReadOnlyList<CorporateAction>> ActionsAsync(
            string exchange,
            DateOnly session,
            CancellationToken cancellation = default)
        {
            Requests++;

            return Task.FromResult<IReadOnlyList<CorporateAction>>([]);
        }
    }

    // One action on one name, on the sessions it is handed and on no other, so the night
    // an action lands on a suspect name is one a test chooses rather than the captured
    // day's. A dividend, being the action most members carry.
    internal sealed class ActionOnSessions(string ticker, params DateOnly[] sessions) : ICorporateActionFeed
    {
        public int Requests { get; private set; }

        public Task<IReadOnlyList<CorporateAction>> ActionsAsync(
            string exchange,
            DateOnly session,
            CancellationToken cancellation = default)
        {
            Requests++;

            return Task.FromResult<IReadOnlyList<CorporateAction>>(
                sessions.Contains(session) ? [new CorporateAction(ticker, session, ActionKind.Dividend, "0.26")] : []);
        }
    }

    // The sessions the exchange traded, from one on, read off the closure table rather
    // than counted in calendar days, because the retries are counted in nights and a
    // night on a day the exchange did not trade fetches nothing.
    internal static IReadOnlyList<DateOnly> SessionsFrom(DateOnly first, int count)
    {
        var sessions = new List<DateOnly>();

        for (var day = first; sessions.Count < count; day = day.AddDays(1))
        {
            if (EquityBrief.Core.Bars.ExchangeClosures.IsSession(day))
            {
                sessions.Add(day);
            }
        }

        return sessions;
    }

    // A night of the check at 21:10 UTC on a session, which is the night's own instant.
    internal static DateTimeOffset NightOn(DateOnly session) =>
        new(session.ToDateTime(new TimeOnly(21, 10)), TimeSpan.Zero);

    static (string State, int Retries, string CheckedAt) CountOf(TemporaryStore store, string ticker)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT state, retries, checked_at FROM series_state WHERE ticker = $t;";
        command.Parameters.AddWithValue("$t", ticker);

        using var reader = command.ExecuteReader();

        Assert.True(reader.Read(), $"{ticker} carries no series state row.");

        return (reader.GetString(0), reader.GetInt32(1), reader.GetString(2));
    }

    static (string Outcome, int Requests, string Detail) StageOf(TemporaryStore store, string runId)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT outcome, network_requests, detail FROM run_log WHERE run_id = $r AND stage = 'actions';";
        command.Parameters.AddWithValue("$r", runId);

        using var reader = command.ExecuteReader();

        Assert.True(reader.Read(), $"{runId} wrote no actions row.");

        return (reader.GetString(0), reader.GetInt32(1), reader.GetString(2));
    }

    // A history feed holding no response for anyone, which is a refetch that fails every
    // night it is asked, and counts each ask.
    static RecordedHistoricalBarFeed Refusing() =>
        new(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    // The run page's stale and failed region for a night's session, drawn from the run log
    // by the read surface's own projection, which is where a person reads a suspect name.
    static async Task<string> FailedRegionOn(TemporaryStore store, DateOnly session)
    {
        var api = new EquityBrief.Api.Reading.ReadApi(store.DatabaseFile, FixedClock.At(NightOn(session), SessionZones.UnitedStates));
        var failed = EquityBrief.Api.Reading.RunScreen.Failed(EquityBrief.Api.Reading.RunScreen.Stages(await api.RunLogAsync(session)));

        return System.Net.WebUtility.HtmlDecode(new EquityBrief.Web.Marks.MarkRenderer().StaleAndFailed([], failed, [], []));
    }

    [Fact]
    public async Task ANameWhoseRetriesAreSpentIsNotAskedForAndTheRunPageNamesItOnEveryNightItStaysSuspect()
    {
        // The ruling 6.0 owed and 6.11 found unwritten. A retry with no bound made one
        // per-name request on every night a failure lasted, and a bound alone would have
        // turned that into a name nothing asks for and nothing names. So this asserts both
        // halves: that the retries end, and what the name is left as where a person reads it.
        using var store = await Stored();

        var sessions = SessionsFrom(DateOnly.FromDateTime(ActionNight.UtcDateTime), CorporateActionChecker.RetryNights + 3);

        // The captured action lands on AAPL and its refetch fails.
        var marked = await Checker(store, Refusing()).RunAsync(Index, "night-0");

        Assert.Equal(["AAPL"], marked.Suspect);
        Assert.Equal(0, CountOf(store, "AAPL").Retries);

        // Named on the run page from the night that marked it, the reason held back until
        // the retries are spent, which is where the runbook sends the operator to read it.
        var markedRegion = await FailedRegionOn(store, sessions[0]);

        Assert.Contains("Splits and dividends: partly done · ", markedRegion, StringComparison.Ordinal);
        Assert.Contains("suspect: AAPL", markedRegion, StringComparison.Ordinal);

        // Asked for again on each of the nights the limit allows, each failure counted, and
        // named on the run page on each of them.
        for (var night = 1; night <= CorporateActionChecker.RetryNights; night++)
        {
            var retry = await new CorporateActionChecker(new NoActionFeed(), Refusing(), FixedClock.At(NightOn(sessions[night]), SessionZones.UnitedStates), store.DatabaseFile)
                .RunAsync(Index, $"night-{night}");

            Assert.Equal(["AAPL"], retry.Retried ?? []);
            Assert.Equal(1, retry.RefetchRequests);
            Assert.Equal(["AAPL"], retry.Suspect);
            Assert.Empty(retry.Spent ?? []);
            Assert.Equal(("suspect", night), (CountOf(store, "AAPL").State, CountOf(store, "AAPL").Retries));

            var retryRegion = await FailedRegionOn(store, sessions[night]);

            Assert.Contains("Splits and dividends: partly done · ", retryRegion, StringComparison.Ordinal);
            Assert.Contains("suspect: AAPL", retryRegion, StringComparison.Ordinal);

            // The same session run again is the same night: asked for as that night asked
            // it, and counted once, so the retries end on the fifth session and not before.
            var again = await new CorporateActionChecker(new NoActionFeed(), Refusing(), FixedClock.At(NightOn(sessions[night]), SessionZones.UnitedStates), store.DatabaseFile)
                .RunAsync(Index, $"night-{night}-again");

            Assert.Equal(["AAPL"], again.Retried ?? []);
            Assert.Equal(1, again.RefetchRequests);
            Assert.Equal(["AAPL"], again.Suspect);
            Assert.Empty(again.Spent ?? []);
            Assert.Equal(("suspect", night), (CountOf(store, "AAPL").State, CountOf(store, "AAPL").Retries));
        }

        var lastAsked = CountOf(store, "AAPL").CheckedAt;
        var reason = StateOf(store, "AAPL").Reason!;

        // The nights after: nothing asked, the row as the last retry left it, and the stage
        // partial and naming the name, when it was last asked for and why, on each of them.
        for (var night = CorporateActionChecker.RetryNights + 1; night <= CorporateActionChecker.RetryNights + 2; night++)
        {
            var runId = $"night-{night}";
            var clock = FixedClock.At(NightOn(sessions[night]), SessionZones.UnitedStates);
            var quiet = await new CorporateActionChecker(new NoActionFeed(), Refusing(), clock, store.DatabaseFile).RunAsync(Index, runId);

            Assert.Equal(0, quiet.RefetchRequests);
            Assert.Empty(quiet.Retried ?? []);
            Assert.Empty(quiet.Suspect);

            var spent = Assert.Single(quiet.Spent ?? []);

            Assert.Equal(new SpentName("AAPL", lastAsked, reason), spent);
            Assert.Equal(("suspect", CorporateActionChecker.RetryNights, lastAsked), CountOf(store, "AAPL"));

            var stage = StageOf(store, runId);

            Assert.Equal("partial", stage.Outcome);
            Assert.Contains($"1 left suspect with {CorporateActionChecker.RetryNights} nightly retries spent", stage.Detail, StringComparison.Ordinal);
            Assert.Contains($"AAPL, last asked for at {lastAsked}, because {reason}", stage.Detail, StringComparison.Ordinal);

            // The surface a person reads it on, now with when it was last asked for and why.
            var region = await FailedRegionOn(store, sessions[night]);

            Assert.Contains("Splits and dividends: partly done · ", region, StringComparison.Ordinal);
            Assert.Contains($"AAPL, last asked for at {lastAsked}, because {reason}", region, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task AnActionOnANameWhoseRetriesAreSpentAsksForItAgainAndStartsItsCountAgain()
    {
        // What ends a spent name's silence on the network, being the only thing that does:
        // a new action is a new reason to ask, so the night one lands asks for the name and
        // counts from none again, and the night after asks again.
        using var store = await Stored();

        var sessions = SessionsFrom(DateOnly.FromDateTime(ActionNight.UtcDateTime), CorporateActionChecker.RetryNights + 4);

        await Checker(store, Refusing()).RunAsync(Index, "night-0");

        for (var night = 1; night <= CorporateActionChecker.RetryNights + 1; night++)
        {
            await new CorporateActionChecker(new NoActionFeed(), Refusing(), FixedClock.At(NightOn(sessions[night]), SessionZones.UnitedStates), store.DatabaseFile)
                .RunAsync(Index, $"night-{night}");
        }

        Assert.Equal(CorporateActionChecker.RetryNights, CountOf(store, "AAPL").Retries);

        var landing = sessions[CorporateActionChecker.RetryNights + 2];
        var acted = await new CorporateActionChecker(new ActionOnSessions("AAPL", landing), Refusing(), FixedClock.At(NightOn(landing), SessionZones.UnitedStates), store.DatabaseFile)
            .RunAsync(Index, "night-action");

        Assert.Equal(1, acted.RefetchRequests);
        Assert.Equal(["AAPL"], acted.Suspect);
        Assert.Empty(acted.Spent ?? []);
        Assert.Equal(0, CountOf(store, "AAPL").Retries);

        var after = sessions[CorporateActionChecker.RetryNights + 3];
        var retried = await new CorporateActionChecker(new NoActionFeed(), Refusing(), FixedClock.At(NightOn(after), SessionZones.UnitedStates), store.DatabaseFile)
            .RunAsync(Index, "night-after");

        Assert.Equal(["AAPL"], retried.Retried ?? []);
        Assert.Equal(1, retried.RefetchRequests);
        Assert.Equal(1, CountOf(store, "AAPL").Retries);

        // And a refetch that succeeds on a retry night clears the count with the state.
        var cleared = await new CorporateActionChecker(new NoActionFeed(), RecordedHistoricalBarFeed.FromFolder(FixtureFolder()), FixedClock.At(NightOn(after), SessionZones.UnitedStates), store.DatabaseFile)
            .RunAsync(Index, "night-cleared");

        Assert.Empty(cleared.Suspect);
        Assert.Equal(("ok", 0), (CountOf(store, "AAPL").State, CountOf(store, "AAPL").Retries));
        Assert.Equal("ok", StageOf(store, "night-cleared").Outcome);
    }

    [Fact]
    public async Task ANameAlreadySuspectWhenItsCountIsAddedIsAskedForAgainOnTheNightsTheLimitAllowsFromThen()
    {
        // The migration's default. A row that exists when the count is added was counted by
        // nothing, and the rule counts from the night it lands, so such a name starts at none
        // and is asked for again on each of the limit's nights from then. Every other test
        // here migrates an empty store and has the check write each count itself, so a
        // default counting such a row as one passed all of them. Found by the 6.0 ruling's
        // sweep.
        var counted = SchemaMigrations.All.Single(migration => migration.Name == "add series_state.retries");

        using var store = new TemporaryStore();

        new MigrationRunner(SchemaMigrations.All.Where(migration => migration.Version < counted.Version).ToArray())
            .Apply(store.DatabaseFile);

        // A name a night before the count existed left suspect, in the columns that night's
        // check wrote.
        store.Execute(
            "INSERT INTO series_state (ticker, state, reason, checked_at) " +
            "VALUES ('AAPL', 'suspect', 'a refetch that failed before the count existed', '2026-08-10T21:10:00Z');");

        var migrated = MigrationRunner.Standard().Apply(store.DatabaseFile);

        Assert.Equal(counted.Version - 1, migrated.From);
        Assert.Contains(counted.Name, migrated.Applied);
        Assert.Equal(("suspect", 0), (CountOf(store, "AAPL").State, CountOf(store, "AAPL").Retries));

        await Loaded(store);

        var sessions = SessionsFrom(DateOnly.FromDateTime(ActionNight.UtcDateTime), CorporateActionChecker.RetryNights + 2);

        for (var night = 1; night <= CorporateActionChecker.RetryNights + 1; night++)
        {
            var outcome = await new CorporateActionChecker(new NoActionFeed(), Refusing(), FixedClock.At(NightOn(sessions[night]), SessionZones.UnitedStates), store.DatabaseFile)
                .RunAsync(Index, $"night-{night}");

            var asked = night <= CorporateActionChecker.RetryNights;

            Assert.Equal(asked ? 1 : 0, outcome.RefetchRequests);
            Assert.Equal(!asked, (outcome.Spent ?? []).Any(spent => spent.Ticker == "AAPL"));
        }
    }

    static string RunIdOf(DateOnly session) =>
        "night-" + session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // One night of the check on a session, with no action unless one is handed in.
    static Task<ActionCheckOutcome> NightOf(TemporaryStore store, DateOnly session, IHistoricalBarFeed history, ICorporateActionFeed? actions = null) =>
        new CorporateActionChecker(actions ?? new NoActionFeed(), history, FixedClock.At(NightOn(session), SessionZones.UnitedStates), store.DatabaseFile)
            .RunAsync(Index, RunIdOf(session));

    // AAPL marked on its captured action's session, Monday 2026-08-10, and asked for on the
    // five sessions after it, the last being Monday 2026-08-17, every refetch failing.
    static async Task SpendRetries(TemporaryStore store)
    {
        await Checker(store, Refusing()).RunAsync(Index, "night-0");

        foreach (var session in SessionsFrom(new DateOnly(2026, 8, 11), CorporateActionChecker.RetryNights))
        {
            await NightOf(store, session, Refusing());
        }

        Assert.Equal((CorporateActionChecker.RetryNights, "2026-08-17T21:10:00Z"), (CountOf(store, "AAPL").Retries, CountOf(store, "AAPL").CheckedAt));
    }

    [Fact]
    public async Task ANameWhoseRetriesAreSpentIsAskedForAgainOnTheFirstSessionAWeekOnFromTheOneItWasLastAskedFor()
    {
        // The 7.0 ruling. A spent name waited for another action to land on it, which for a
        // split on a name paying no dividend may never come, so a failure the provider had
        // since cleared stayed in the store. It is asked for again weekly: seven calendar
        // days on from the session it was last asked for, on that session or on the first
        // after it the exchange traded, counting on past the limit, until a refetch succeeds.
        using var store = await Stored();

        await SpendRetries(store);

        // Asked for on each session a week or more on and on none before. The weeks fall on
        // a Monday, on a Monday the exchange closed for Labor Day, which moves the week to the
        // Tuesday, and then on a Monday six days after that Tuesday, which is not a week.
        (DateOnly Session, bool Asked)[] nights =
        [
            (new(2026, 8, 21), false),
            (new(2026, 8, 24), true),
            (new(2026, 8, 28), false),
            (new(2026, 8, 31), true),
            (new(2026, 9, 4), false),
            (new(2026, 9, 8), true),
            (new(2026, 9, 14), false),
        ];

        var retries = CorporateActionChecker.RetryNights;

        foreach (var (session, asked) in nights)
        {
            var outcome = await NightOf(store, session, Refusing());

            Assert.True(
                (asked ? 1 : 0) == outcome.RefetchRequests,
                session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + $" asked for AAPL {outcome.RefetchRequests} time(s).");

            retries += asked ? 1 : 0;

            Assert.Equal(("suspect", retries), (CountOf(store, "AAPL").State, CountOf(store, "AAPL").Retries));
            Assert.Equal(asked, (outcome.Retried ?? []).Contains("AAPL"));
            Assert.Equal(!asked, (outcome.Spent ?? []).Any(spent => spent.Ticker == "AAPL"));
            Assert.Equal("partial", StageOf(store, RunIdOf(session)).Outcome);

            // A night its week came round on, run again for its session, asks as that night
            // did and adds nothing to the count; a night that did not ask still does not.
            var again = await new CorporateActionChecker(new NoActionFeed(), Refusing(), FixedClock.At(NightOn(session), SessionZones.UnitedStates), store.DatabaseFile)
                .RunAsync(Index, RunIdOf(session) + "-again");

            Assert.Equal(asked ? 1 : 0, again.RefetchRequests);
            Assert.Equal(("suspect", retries), (CountOf(store, "AAPL").State, CountOf(store, "AAPL").Retries));
        }

        // The week after Tuesday 2026-09-08 comes round on Tuesday 2026-09-15, and a refetch
        // that succeeds there clears the state and the count, after which nothing asks.
        var cleared = await NightOf(store, new DateOnly(2026, 9, 15), RecordedHistoricalBarFeed.FromFolder(FixtureFolder()));

        Assert.Equal(1, cleared.RefetchRequests);
        Assert.Empty(cleared.Suspect);
        Assert.Equal(("ok", 0), (CountOf(store, "AAPL").State, CountOf(store, "AAPL").Retries));

        var after = await NightOf(store, new DateOnly(2026, 9, 22), Refusing());

        Assert.Equal(0, after.RefetchRequests);
        Assert.Equal("ok", StageOf(store, RunIdOf(new DateOnly(2026, 9, 22))).Outcome);
    }

    [Fact]
    public async Task ASpentNamesWeekIsCountedFromTheSessionItWasLastAskedForWhenThatNightStartedAfterMidnightUtc()
    {
        // A night that starts after midnight UTC and before midnight in New York, being a
        // scheduled start the machine missed and ran late or a night run by hand in the
        // evening, reads the system clock, so the instant a name was last asked for carries
        // the next day's UTC date while belonging to the session before it. The week counts
        // from that session. Every other night here runs at 21:10 UTC, where a night run for
        // a named session puts its clock and where the two dates agree, so a week counted from
        // the instant's UTC date passed all of them while asking for such a name a day late.
        // Found by the 7.0 ruling's sweep.
        using var store = await Stored();

        await Checker(store, Refusing()).RunAsync(Index, "night-0");

        var retryNights = SessionsFrom(new DateOnly(2026, 8, 11), CorporateActionChecker.RetryNights);

        foreach (var session in retryNights.SkipLast(1))
        {
            await NightOf(store, session, Refusing());
        }

        // The last of the nightly retries is Monday 2026-08-17's night, asked at 00:42 UTC on
        // the Tuesday.
        var last = retryNights.Last();
        var pastMidnight = new DateTimeOffset(2026, 8, 18, 0, 42, 0, TimeSpan.Zero);

        await new CorporateActionChecker(new NoActionFeed(), Refusing(), FixedClock.At(pastMidnight, SessionZones.UnitedStates), store.DatabaseFile)
            .RunAsync(Index, RunIdOf(last));

        Assert.Equal(new DateOnly(2026, 8, 17), last);
        Assert.Equal((CorporateActionChecker.RetryNights, "2026-08-18T00:42:00Z"), (CountOf(store, "AAPL").Retries, CountOf(store, "AAPL").CheckedAt));

        // Monday 2026-08-24 is 7 days on from that session and 6 from the instant's UTC date,
        // and its night, at 21:10 UTC, asks for the name.
        var week = await NightOf(store, new DateOnly(2026, 8, 24), Refusing());

        Assert.Equal(1, week.RefetchRequests);
        Assert.Equal(["AAPL"], week.Retried ?? []);
        Assert.Empty(week.Spent ?? []);
        Assert.Equal(CorporateActionChecker.RetryNights + 1, CountOf(store, "AAPL").Retries);

        // The other half, and it is the deciding night rather than the one that asked.
        // Everything above runs the night that decides at 21:10 UTC, where tonight's session
        // and the instant's UTC date agree, so a rule reading tonight off the UTC date passes
        // it. Carried out of the phase 7 sign-off, which found this test thinner than the
        // property it is for.
        //
        // The weeks run on to Monday 2026-08-31 and then to Tuesday 2026-09-08, the Monday
        // before it being Labor Day. Monday 2026-09-14 is 6 days on from that Tuesday and 7
        // from the next UTC date, so a night for it that starts at 00:42 UTC on the Tuesday
        // must not ask: a week is counted in sessions from the session, and 6 days is not one.
        foreach (var session in new[] { new DateOnly(2026, 8, 31), new DateOnly(2026, 9, 8) })
        {
            Assert.Equal(1, (await NightOf(store, session, Refusing())).RefetchRequests);
        }

        var asked = CountOf(store, "AAPL").Retries;

        var early = await new CorporateActionChecker(
            new NoActionFeed(),
            Refusing(),
            FixedClock.At(new DateTimeOffset(2026, 9, 15, 0, 42, 0, TimeSpan.Zero), SessionZones.UnitedStates),
            store.DatabaseFile).RunAsync(Index, RunIdOf(new DateOnly(2026, 9, 14)));

        Assert.Equal(0, early.RefetchRequests);
        Assert.Empty(early.Retried ?? []);
        Assert.Contains(early.Spent ?? [], spent => spent.Ticker == "AAPL");
        Assert.Equal(asked, CountOf(store, "AAPL").Retries);
    }

    // A night of the check that starts after midnight UTC and before midnight in New York,
    // at the given minute past 02:40 UTC on the day after the session.
    static DateTimeOffset AfterMidnightFor(DateOnly session, int minute) =>
        new(session.AddDays(1).ToDateTime(new TimeOnly(2, 40 + minute)), TimeSpan.Zero);

    [Fact]
    public async Task ANightRunAgainForItsSessionAfterMidnightUtcIsThatNightOnTheNightlyRetriesAndTheWeeklyOne()
    {
        // A night whose check starts after midnight UTC carries the next day's UTC date on
        // the row it writes while belonging to the session before it, and the same night run
        // again carries that date too. The night run again is the same night: asked for as it
        // asked, counted once, on each nightly retry and on a night its week comes round.
        // Every other night run again here starts at 21:10 UTC, where the two dates agree.
        using var store = await Stored();

        await Checker(store, Refusing()).RunAsync(Index, "night-0");

        var retryNights = SessionsFrom(new DateOnly(2026, 8, 11), CorporateActionChecker.RetryNights);

        for (var night = 1; night <= CorporateActionChecker.RetryNights; night++)
        {
            var session = retryNights[night - 1];

            foreach (var (minute, runId) in new[] { (4, RunIdOf(session)), (10, RunIdOf(session) + "-again") })
            {
                var outcome = await new CorporateActionChecker(new NoActionFeed(), Refusing(), FixedClock.At(AfterMidnightFor(session, minute), SessionZones.UnitedStates), store.DatabaseFile)
                    .RunAsync(Index, runId);

                Assert.True(
                    outcome.RefetchRequests == 1,
                    $"{runId} asked for AAPL {outcome.RefetchRequests} time(s).");
                Assert.Equal(["AAPL"], outcome.Retried ?? []);
                Assert.Empty(outcome.Spent ?? []);
                Assert.Equal(("suspect", night), (CountOf(store, "AAPL").State, CountOf(store, "AAPL").Retries));
            }
        }

        // The last nightly retry is Monday 2026-08-17's, asked at 02:50 UTC on the Tuesday.
        Assert.Equal("2026-08-18T02:50:00Z", CountOf(store, "AAPL").CheckedAt);

        // Friday 2026-08-21 is 4 days on and asks for nothing, run again or not. Monday
        // 2026-08-24 is 7 days on from the session and 6 from the instant's UTC date, and it
        // asks, and its night run again asks as it did with the count unmoved.
        (DateOnly Session, bool Asked)[] weeks =
        [
            (new(2026, 8, 21), false),
            (new(2026, 8, 24), true),
        ];

        var retries = CorporateActionChecker.RetryNights;

        foreach (var (session, asked) in weeks)
        {
            retries += asked ? 1 : 0;

            foreach (var (minute, runId) in new[] { (4, RunIdOf(session)), (10, RunIdOf(session) + "-again") })
            {
                var outcome = await new CorporateActionChecker(new NoActionFeed(), Refusing(), FixedClock.At(AfterMidnightFor(session, minute), SessionZones.UnitedStates), store.DatabaseFile)
                    .RunAsync(Index, runId);

                Assert.True(
                    (asked ? 1 : 0) == outcome.RefetchRequests,
                    $"{runId} asked for AAPL {outcome.RefetchRequests} time(s).");
                Assert.Equal(asked, (outcome.Retried ?? []).Contains("AAPL"));
                Assert.Equal(!asked, (outcome.Spent ?? []).Any(spent => spent.Ticker == "AAPL"));
                Assert.Equal(("suspect", retries), (CountOf(store, "AAPL").State, CountOf(store, "AAPL").Retries));
            }
        }
    }

    [Fact]
    public async Task ASuspectNameTheIndexNoLongerHoldsIsNeitherAskedForNorNamed()
    {
        // The property the check's membership clause carries, which the phase 6 sign-off's
        // sweep found held by a source scan alone, and which the weekly retry makes a
        // behaviour worth a test: a name asked for once a week is asked for until something
        // ends it, and for a name the provider no longer serves what ends it is the index.
        // Two names, AAPL with its retries spent and one with retries left, both leaving.
        using var store = await Stored();

        await SpendRetries(store);

        var other = ScalarOf(store, "SELECT DISTINCT ticker FROM membership WHERE index_code = 'GSPC' AND \"left\" IS NULL AND ticker <> 'AAPL' ORDER BY ticker LIMIT 1;");

        store.Execute(
            "INSERT INTO series_state (ticker, state, reason, checked_at, retries) " +
            $"VALUES ('{other}', 'suspect', 'a refetch that failed', '2026-08-20T21:10:00Z', 1);");

        // While both are members, the one with retries left is asked for and the spent one,
        // whose week has not come round, is named.
        var members = await NightOf(store, new DateOnly(2026, 8, 21), Refusing());

        Assert.Equal([other], members.Retried ?? []);
        Assert.Equal(["AAPL"], (members.Spent ?? []).Select(spent => spent.Ticker));

        // Both leave on Saturday 2026-08-22, so Monday 2026-08-24, when AAPL's week comes round
        // and the other's next retry is due, asks for neither and names neither.
        store.Execute($"UPDATE membership SET \"left\" = '2026-08-22' WHERE ticker IN ('AAPL', '{other}');");

        var left = await NightOf(store, new DateOnly(2026, 8, 24), Refusing());

        Assert.Equal(0, left.RefetchRequests);
        Assert.Empty(left.Retried ?? []);
        Assert.Empty(left.Spent ?? []);
        Assert.Empty(left.Suspect);

        var stage = StageOf(store, RunIdOf(new DateOnly(2026, 8, 24)));

        Assert.Equal("ok", stage.Outcome);
        Assert.DoesNotContain("AAPL", stage.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(other, stage.Detail, StringComparison.Ordinal);

        // The three surfaces, which the phase 7 sign-off carried as untested for a name the
        // index no longer holds. The run page's region is the stage row above and stops
        // naming it, because that region is about tonight. The name page and the exported
        // report keep their line, because they are about a name whose stored prices are
        // still the ones that may not carry the adjustment, and a reader opening it has no
        // other way to know. Tonight's list holds no row for a name that is not a member.
        using var host = new SurfaceHost(store.Root);
        using var client = host.CreateClient();

        foreach (var surface in new[] { await client.GetStringAsync("/screens/name/AAPL"), await client.GetStringAsync(ReportExporter.Route + "AAPL") })
        {
            Assert.Contains("prices-suspect", surface, StringComparison.Ordinal);
            Assert.Contains("AAPL's prices may not reflect a recent dividend or split", surface, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(
            "data-ticker=\"AAPL\"",
            await client.GetStringAsync("/screens/tonight/2026-08-24"),
            StringComparison.Ordinal);
    }

    static string ScalarOf(TemporaryStore store, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        return (string)command.ExecuteScalar()!;
    }

    // The API over a test store, in process, for the routes the name page and the file are
    // served from.
    sealed class SurfaceHost(string root) : PageFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting(StoreLocation.DataRootKey, root);
            Providers.ResearchModelFeedTests.PinModels(builder);
        }
    }

    [Fact]
    public async Task ASuspectNamesPageItsExportedReportAndItsRowOnTonightsListSaySoUntilARefetchSucceeds()
    {
        // The half of section 18's row the 7.0 ruling added to what a person sees: the name
        // page opens with a line saying its prices may not reflect a recent dividend or split,
        // with when the refetch was last tried and why, the exported report carries it, and
        // the name's row on tonight's list says so beside the name. Read over the row the
        // check itself wrote, through the routes the page and the file are served from and the
        // projection tonight's route draws its rows with.
        using var store = await Stored();

        await Checker(store, Refusing()).RunAsync(Index, "night-0");

        var lastTried = CountOf(store, "AAPL").CheckedAt;
        var reason = StateOf(store, "AAPL").Reason!;
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(ActionNight, SessionZones.UnitedStates));

        Assert.Equal(new SuspectSeriesRow("AAPL", reason, lastTried, 0), Assert.Single(await read.SuspectSeriesAsync()));

        // One host for the whole test: the API records its start under an id taken from the
        // second, so a second host started in the same second is refused at the run log.
        using var host = new SurfaceHost(store.Root);
        using var client = host.CreateClient();

        {
            var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/name/AAPL"));
            var file = WebUtility.HtmlDecode(await client.GetStringAsync(ReportExporter.Route + "AAPL"));

            foreach (var surface in new[] { page, file })
            {
                Assert.Contains("AAPL's prices may not reflect a recent dividend or split", surface, StringComparison.Ordinal);
                Assert.Contains($"Last tried {lastTried}, because {reason}", surface, StringComparison.Ordinal);
            }

            // Above everything the page draws from those prices, the trend state first among them.
            Assert.True(
                page.IndexOf("class=\"prices-suspect\"", StringComparison.Ordinal) < page.IndexOf("class=\"trend-state\"", StringComparison.Ordinal),
                "The line is not above the figures the page draws.");
        }

        Assert.Contains("prices may not reflect a dividend or split", ListRowFor(await read.SuspectSeriesAsync()), StringComparison.Ordinal);

        // Once a refetch succeeds none of the three says so.
        await NightOf(store, new DateOnly(2026, 8, 11), RecordedHistoricalBarFeed.FromFolder(FixtureFolder()));

        Assert.Empty(await read.SuspectSeriesAsync());

        Assert.DoesNotContain("prices-suspect", await client.GetStringAsync("/screens/name/AAPL"), StringComparison.Ordinal);
        Assert.DoesNotContain("prices-suspect", await client.GetStringAsync(ReportExporter.Route + "AAPL"), StringComparison.Ordinal);

        Assert.DoesNotContain("prices-suspect", ListRowFor(await read.SuspectSeriesAsync()), StringComparison.Ordinal);
    }

    // AAPL's row on a list it fired on, drawn by tonight's projection and the list mark from
    // the suspect rows handed in.
    static string ListRowFor(IReadOnlyList<SuspectSeriesRow> suspects)
    {
        var night = DateOnly.FromDateTime(ActionNight.UtcDateTime);
        var listing = new ListingRow("AAPL", night, "[{\"name\":\"at support\",\"fired\":true,\"values\":{}}]", 1, "{}");

        var rows = TonightScreen.Rows(
            night,
            [listing],
            new Dictionary<string, UniverseCell>(StringComparer.Ordinal),
            [],
            suspects);

        return WebUtility.HtmlDecode(new MarkRenderer().TonightList(rows, SinglePageApp.TonightDrawn));
    }

    [Fact]
    public async Task ASuspectNameIsRefetchedOnTheNextNightWithoutAnActionOfItsOwn()
    {
        // The test above clears a suspect name by running the same action night
        // again, which is not what a night does: the action is on the day it
        // lands and not after. Until the phase 5 sign-off the mark was written
        // and never read, so a name whose refetch failed stayed suspect, with its
        // stored history unadjusted for an action the provider had applied,
        // until another action happened to land on it. Found by the phase 5
        // sign-off reviewer.
        using var store = await Stored();

        await Checker(store, new RecordedHistoricalBarFeed(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)))
            .RunAsync(Index, "run-bad");

        Assert.Equal(CorporateActionChecker.Suspect, StateOf(store, "AAPL").State);

        // The next night carries no action for anyone.
        var history = RecordedHistoricalBarFeed.FromFolder(FixtureFolder());
        var outcome = await new CorporateActionChecker(
            new NoActionFeed(),
            history,
            FixedClock.At(ActionNight.AddDays(1), SessionZones.UnitedStates),
            store.DatabaseFile).RunAsync(Index, "run-retry");

        Assert.Equal(["AAPL"], outcome.Retried ?? []);
        Assert.Equal(1, outcome.Refetched);
        Assert.Equal(1, outcome.RefetchRequests);
        Assert.Empty(outcome.Suspect);
        Assert.Equal(CorporateActionChecker.Ok, StateOf(store, "AAPL").State);

        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT detail FROM run_log WHERE run_id = 'run-retry' AND stage = 'actions';";

        Assert.Contains("1 retried from an earlier night: AAPL", (string)command.ExecuteScalar()!, StringComparison.Ordinal);

        // And once it is ok, the night after asks nothing for it. That night's fetch storing no session here, no member stands
        // ahead of the year the refetch ended on.
        store.Execute($"DELETE FROM bar WHERE session_date > '{Day(DateOnly.FromDateTime(ActionNight.UtcDateTime.AddDays(1)))}';");

        var quiet = await new CorporateActionChecker(
            new NoActionFeed(),
            RecordedHistoricalBarFeed.FromFolder(FixtureFolder()),
            FixedClock.At(ActionNight.AddDays(2), SessionZones.UnitedStates),
            store.DatabaseFile).RunAsync(Index, "run-quiet");

        Assert.Empty(quiet.Retried ?? []);
        Assert.Equal(0, quiet.RefetchRequests);
    }

    [Fact]
    public async Task TheCheckCostsTwoRequestsASessionForSixSessionsAndOnePerRefetchedNameAndTheRunLogSaysSo()
    {
        // One per kind, and neither grows with the universe. The refetch is a
        // per-name call bounded by the day's actions rather than by the index,
        // which the limits row carves out in so many words.
        //
        // And it is counted. This test was "costs two requests" until the phase
        // 5 sign-off and asserted the stage reported two while the fixture
        // refetches AAPL, so it held the undercount in place: the run log row
        // left out exactly the per-name request the carve-out is about, and the
        // third by-hand night of 2026-09-09 recorded two where it made eleven.
        using var store = await Stored();

        var feed = RecordedCorporateActionFeed.FromFolder(FixtureFolder());
        var history = RecordedHistoricalBarFeed.FromFolder(FixtureFolder());
        var historyBefore = history.Requests;

        var outcome = await new CorporateActionChecker(
            feed,
            history,
            FixedClock.At(ActionNight, SessionZones.UnitedStates),
            store.DatabaseFile).RunAsync(Index, "run-actions");

        Assert.Equal(2 * (1 + CorporateActionChecker.LateFileSessions), feed.Requests);

        // One refetch per affected member, counted off the feed that made it.
        Assert.Equal(1, outcome.Refetched);
        Assert.Equal(outcome.Refetched, history.Requests - historyBefore);
        Assert.Equal(outcome.Refetched, outcome.RefetchRequests);

        // The stage's figure is both feeds together, and the row the operator
        // reads carries that figure rather than the action feed's alone.
        Assert.Equal(feed.Requests + outcome.RefetchRequests, outcome.Requests);

        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT network_requests, detail FROM run_log WHERE run_id = 'run-actions' AND stage = 'actions';";

        using var reader = command.ExecuteReader();

        Assert.True(reader.Read(), "The check left no run log row.");
        Assert.Equal(13L, reader.GetInt64(0));
        Assert.Contains("1 of the 13 request(s) per name", reader.GetString(1), StringComparison.Ordinal);
    }

    // The S&P 400 and 600, which the night reads beside its own index.
    static readonly IReadOnlyList<string> Wider = ["MID", "SML"];

    // One night of the check over the three indices on a session, with no action.
    static Task<ActionCheckOutcome> ThreeIndicesOn(TemporaryStore store, DateOnly session, IHistoricalBarFeed history) =>
        new CorporateActionChecker(new NoActionFeed(), history, FixedClock.At(NightOn(session), SessionZones.UnitedStates), store.DatabaseFile)
            .RunAsync(Index, RunIdOf(session), default, Wider);

    static string Day(DateOnly session) => session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // A member leaving the index on one session and joining the S&P 600 on another, with the
    // bars a night stores taken out of the store for every session it was in no index and every
    // session after the night of the test, which is the one it joins on unless one is given.
    static void Returns(TemporaryStore store, string ticker, DateOnly left, DateOnly joined, DateOnly? night = null)
    {
        store.Execute($"UPDATE membership SET \"left\" = '{Day(left)}' WHERE index_code = 'GSPC' AND ticker = '{ticker}';");
        store.Execute(
            "INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) " +
            $"VALUES ('SML', '{ticker}', '{Day(joined)}', NULL, '{Day(joined)}T21:10:00Z');");
        store.Execute($"DELETE FROM bar WHERE ticker = '{ticker}' AND session_date >= '{Day(left)}' AND session_date < '{Day(joined)}';");
        store.Execute($"DELETE FROM bar WHERE ticker = '{ticker}' AND session_date > '{Day(night ?? joined)}';");
    }

    static IReadOnlyList<DateOnly> SessionsHeld(TemporaryStore store, string ticker) =>
        [.. Series(store, ticker).Select(row => DateOnly.ParseExact(row[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture))];

    // The weeks of 2026-08-03 and 2026-08-10, being every session from the Monday it left on
    // to the Monday it joins on.
    static readonly DateOnly Left = new(2026, 8, 3);
    static readonly DateOnly Joined = new(2026, 8, 17);

    [Fact]
    public async Task AMemberBackAfterSessionsInNoIndexHasItsYearAskedForAgainWholeOnItsFirstNightBack()
    {
        // BLDR, TAP and TTD left the S&P 500 on 2026-09-21 and the S&P 600's file first listed
        // them on 2026-10-02, the first night the night read it, so their stored years stopped
        // on 2026-09-18 and the backfill, which asks only for a name holding no bar, asked for
        // none of them. Each would have held a gap for a year with every computation withheld.
        using var store = await Stored();

        Returns(store, "MSFT", Left, Joined);

        var away = SessionsFrom(Left, 10);

        Assert.All(away, session => Assert.DoesNotContain(session, SessionsHeld(store, "MSFT")));

        var history = RecordedHistoricalBarFeed.FromFolder(FixtureFolder());
        var outcome = await ThreeIndicesOn(store, Joined, history);

        Assert.Equal(["MSFT"], outcome.Returning ?? []);
        Assert.Empty(outcome.Missing ?? []);
        Assert.Equal(1, outcome.Refetched);
        Assert.Equal(1, outcome.RefetchRequests);
        Assert.Empty(outcome.Suspect);

        // The whole year the provider serves to tonight, replaced and not added to: the ten
        // sessions it was away among them, every bar the refetch's.
        var year = await RecordedHistoricalBarFeed.FromFolder(FixtureFolder()).BarsAsync("MSFT", Joined.AddYears(-1), Joined);

        Assert.Equal([.. year.Select(bar => bar.SessionDate)], SessionsHeld(store, "MSFT"));
        Assert.All(away, session => Assert.Contains(session, SessionsHeld(store, "MSFT")));
        Assert.Equal(Rows(store, "MSFT").ToString(CultureInfo.InvariantCulture), ScalarOf(store, $"SELECT CAST(COUNT(*) AS TEXT) FROM bar WHERE ticker = 'MSFT' AND source = '{CorporateActionChecker.Source}';"));
        Assert.Equal(CorporateActionChecker.Ok, StateOf(store, "MSFT").State);

        var stage = StageOf(store, RunIdOf(Joined));

        Assert.Equal("ok", stage.Outcome);
        Assert.Contains("1 back after sessions in no index the night reads: MSFT", stage.Detail, StringComparison.Ordinal);

        // Once: the night after asks nothing for it, no member standing ahead of the year it was asked for through.
        store.Execute($"DELETE FROM bar WHERE session_date > '{Day(Joined)}';");

        var after = await ThreeIndicesOn(store, SessionsFrom(Joined.AddDays(1), 1)[0], history);

        Assert.Empty(after.Returning ?? []);
        Assert.Equal(0, after.RefetchRequests);
    }

    [Fact]
    public async Task ANameMovingBetweenIndicesOnOneNightOrHoldingNoBarOrStillAwayIsNotAskedFor()
    {
        // The three populations beside the one asked for. A name the loader moves from one
        // index to another closes one span and opens the other on the same session, so the
        // night stored every session and nothing is missing, whether it moved tonight or a
        // week before. A name holding no bar is the backfill's, which asks for its year. And a
        // name that left and joined nothing is no member, which no request is ever made for.
        using var store = await Stored();

        Returns(store, "NFLX", Joined, Joined);
        Returns(store, "MSFT", Joined.AddDays(-7), Joined.AddDays(-7), Joined);
        Returns(store, "KEYS", Left, Joined);
        store.Execute("DELETE FROM bar WHERE ticker = 'KEYS';");
        store.Execute($"UPDATE membership SET \"left\" = '{Day(Left)}' WHERE ticker = 'AAPL';");
        store.Execute($"DELETE FROM bar WHERE ticker = 'AAPL' AND session_date >= '{Day(Left)}';");

        var history = RecordedHistoricalBarFeed.FromFolder(FixtureFolder());
        var outcome = await ThreeIndicesOn(store, Joined, history);

        Assert.Empty(outcome.Returning ?? []);
        Assert.Equal(0, outcome.RefetchRequests);
        Assert.Equal(0, history.Requests);
        Assert.Equal("absent", StateOf(store, "NFLX").State);
        Assert.Equal("absent", StateOf(store, "MSFT").State);
        Assert.Equal("absent", StateOf(store, "KEYS").State);
        Assert.Equal("absent", StateOf(store, "AAPL").State);
    }

    // The recorded year with the sessions a name was away taken out, which is a provider that
    // cannot serve them, and counts each ask.
    sealed class AwayUnserved(IHistoricalBarFeed inner, IReadOnlyCollection<DateOnly> away) : IHistoricalBarFeed
    {
        public int Requests => inner.Requests;

        public async Task<IReadOnlyList<ProviderBar>> BarsAsync(string ticker, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            [.. (await inner.BarsAsync(ticker, from, to, cancellationToken)).Where(bar => !away.Contains(bar.SessionDate))];
    }

    [Fact]
    public async Task AReturnTheProviderCannotFillIsAskedForOnceAndThenStandsAsAGap()
    {
        // The bound. A name whose stretch away the provider does not serve would read as back
        // after sessions in no index on every night, so a check asking whenever the sessions
        // are missing would make a per-name request every night for a year. It is asked for on
        // its first night back alone, and what the year lacks stands as a gap.
        using var store = await Stored();

        Returns(store, "MSFT", Left, Joined);

        var away = SessionsFrom(Left, 10);
        var history = new AwayUnserved(RecordedHistoricalBarFeed.FromFolder(FixtureFolder()), away);

        var back = await ThreeIndicesOn(store, Joined, history);

        Assert.Equal(["MSFT"], back.Returning ?? []);
        Assert.Equal(1, back.RefetchRequests);
        Assert.Equal(CorporateActionChecker.Ok, StateOf(store, "MSFT").State);
        Assert.Equal(away[0], EquityBrief.Core.Bars.TradingCalendar.Check(SessionsHeld(store, "MSFT")).Earliest);

        store.Execute($"DELETE FROM bar WHERE session_date > '{Day(Joined)}';");

        foreach (var session in SessionsFrom(Joined.AddDays(1), 2))
        {
            var night = await ThreeIndicesOn(store, session, history);

            Assert.Empty(night.Returning ?? []);
            Assert.Equal(0, night.RefetchRequests);
        }
    }

    [Fact]
    public async Task AReturningNameWhoseRefetchFailsIsSuspectAndAskedForOnTheRetriesFromItsFirstNightBack()
    {
        // A refetch that fails on the night a name comes back marks it suspect as a failed
        // refetch after an action does, its count starting at none on that night, so the
        // suspect's schedule asks for it from the night after and its return asks nothing more.
        using var store = await Stored();

        Returns(store, "MSFT", Left, Joined);

        var back = await ThreeIndicesOn(store, Joined, Refusing());

        Assert.Equal(["MSFT"], back.Returning ?? []);
        Assert.Equal(["MSFT"], back.Suspect);
        Assert.Equal(1, back.RefetchRequests);
        Assert.Equal(("suspect", 0), (CountOf(store, "MSFT").State, CountOf(store, "MSFT").Retries));

        var next = await ThreeIndicesOn(store, SessionsFrom(Joined.AddDays(1), 1)[0], Refusing());

        Assert.Empty(next.Returning ?? []);
        Assert.Equal(["MSFT"], next.Retried ?? []);
        Assert.Equal(1, next.RefetchRequests);
        Assert.Equal(("suspect", 1), (CountOf(store, "MSFT").State, CountOf(store, "MSFT").Retries));
    }

    // A member of the index the whole time whose stored year lacks the sessions given, which
    // is the price file not carrying it on them, with every bar after the night of the test
    // taken out of the store.
    static void Lacks(TemporaryStore store, string ticker, IReadOnlyList<DateOnly> sessions, DateOnly night)
    {
        foreach (var session in sessions)
        {
            store.Execute($"DELETE FROM bar WHERE ticker = '{ticker}' AND session_date = '{Day(session)}';");
        }

        store.Execute($"DELETE FROM bar WHERE session_date > '{Day(night)}';");
    }

    [Fact]
    public async Task AMemberMissingASessionThePriceFileDidNotCarryHasItsYearAskedForAgainWhole()
    {
        // P, the S&P 500's member since its ticker changed, held no bar for 2026-09-18, 09-21 or
        // 09-22 because the day's price file did not carry it around the change, so every
        // computation over it was withheld from 2026-09-23 on and nothing asked for it again.
        using var store = await Stored();

        var gone = SessionsFrom(Left, 3);

        Lacks(store, "MSFT", gone, Joined);

        var history = RecordedHistoricalBarFeed.FromFolder(FixtureFolder());
        var outcome = await ThreeIndicesOn(store, Joined, history);

        Assert.Equal(["MSFT"], outcome.Missing ?? []);
        Assert.Empty(outcome.Returning ?? []);
        Assert.Equal(1, outcome.Refetched);
        Assert.Equal(1, outcome.RefetchRequests);
        Assert.Empty(outcome.Suspect);

        var year = await RecordedHistoricalBarFeed.FromFolder(FixtureFolder()).BarsAsync("MSFT", Joined.AddYears(-1), Joined);

        Assert.Equal([.. year.Select(bar => bar.SessionDate)], SessionsHeld(store, "MSFT"));
        Assert.All(gone, session => Assert.Contains(session, SessionsHeld(store, "MSFT")));
        Assert.Equal(CorporateActionChecker.Ok, StateOf(store, "MSFT").State);

        var stage = StageOf(store, RunIdOf(Joined));

        Assert.Equal("ok", stage.Outcome);
        Assert.Contains("1 missing a session the exchange traded: MSFT", stage.Detail, StringComparison.Ordinal);

        // Once: the night after asks nothing for it.
        var after = await ThreeIndicesOn(store, SessionsFrom(Joined.AddDays(1), 1)[0], history);

        Assert.Empty(after.Missing ?? []);
        Assert.Equal(0, after.RefetchRequests);
    }

    [Fact]
    public async Task AMissingSessionTheProviderCannotServeIsAskedForOnceAndAgainOnlyWhenALaterOneGoesMissing()
    {
        // The bound. A session the provider does not serve stays missing after the refetch, so a
        // check asking whenever a session is missing would make a per-name request every night
        // for a year. It is asked for once and stands as a gap, and a session going missing after
        // the night it was asked for asks once more.
        using var store = await Stored();

        var gone = SessionsFrom(Left, 3);

        Lacks(store, "MSFT", gone, Joined);

        var history = new AwayUnserved(RecordedHistoricalBarFeed.FromFolder(FixtureFolder()), gone);
        var first = await ThreeIndicesOn(store, Joined, history);

        Assert.Equal(["MSFT"], first.Missing ?? []);
        Assert.Equal(1, first.RefetchRequests);
        Assert.Equal(CorporateActionChecker.Ok, StateOf(store, "MSFT").State);
        Assert.Equal(gone[0], EquityBrief.Core.Bars.TradingCalendar.Check(SessionsHeld(store, "MSFT")).Earliest);

        var nights = SessionsFrom(Joined.AddDays(1), 3);

        // Each night stores its own session before the check reads, as the fetch does, and the
        // second night's file carries nothing for MSFT. The first night asks nothing, since the
        // sessions it was asked for stand; from 22.33 the second asks for it as behind the night,
        // and that fills the second's session and not the three the provider cannot serve.
        void Fetched(DateOnly night, bool carriesMsft) =>
            store.Execute(
                "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) " +
                $"SELECT ticker, '{Day(night)}', open, high, low, close, volume, source, observed_at, raw_close FROM bar " +
                $"WHERE session_date = '{Day(Joined)}'" + (carriesMsft ? ";" : " AND ticker <> 'MSFT';"));

        foreach (var (night, carriesMsft) in new[] { (nights[0], true), (nights[1], false) })
        {
            Fetched(night, carriesMsft);

            var quiet = await ThreeIndicesOn(store, night, history);

            Assert.Empty(quiet.Missing ?? []);
            Assert.Equal(carriesMsft ? [] : (string[])["MSFT"], quiet.Behind ?? []);
            Assert.Equal(carriesMsft ? 0 : 1, quiet.RefetchRequests);
        }

        Assert.Contains(nights[1], SessionsHeld(store, "MSFT"));

        // The third night finds nothing new, the three it cannot serve standing as a gap.
        Fetched(nights[2], true);

        var later = await ThreeIndicesOn(store, nights[2], history);

        Assert.Empty(later.Missing ?? []);
        Assert.Equal(0, later.RefetchRequests);
        Assert.All(gone, session => Assert.DoesNotContain(session, SessionsHeld(store, "MSFT")));
    }

    [Fact]
    public async Task AMemberHoldingEverySessionFromItsFirstBarOrHoldingNoBarIsNotAskedForAndAFailedAskStartsItsCount()
    {
        // The populations beside the one asked for. A member whose first stored bar is later than
        // the year the night keeps holds a shorter history and misses nothing, and a member
        // holding no bar is the backfill's. And a refetch failing for a missing session marks the
        // name suspect with its count starting that night, as one after an action does.
        using var store = await Stored();

        store.Execute($"DELETE FROM bar WHERE ticker = 'NFLX' AND session_date < '{Day(Left)}';");
        store.Execute("DELETE FROM bar WHERE ticker = 'KEYS';");
        store.Execute($"DELETE FROM bar WHERE session_date > '{Day(Joined)}';");

        var history = RecordedHistoricalBarFeed.FromFolder(FixtureFolder());
        var quiet = await ThreeIndicesOn(store, Joined, history);

        Assert.Empty(quiet.Missing ?? []);
        Assert.Equal(0, quiet.RefetchRequests);
        Assert.Equal(0, history.Requests);
        Assert.Equal("absent", StateOf(store, "NFLX").State);
        Assert.Equal("absent", StateOf(store, "KEYS").State);

        Lacks(store, "MSFT", SessionsFrom(Left, 3), Joined);

        var night = SessionsFrom(Joined.AddDays(1), 1)[0];
        var failed = await ThreeIndicesOn(store, night, Refusing());

        Assert.Equal(["MSFT"], failed.Missing ?? []);
        Assert.Equal(["MSFT"], failed.Suspect);
        Assert.Equal(("suspect", 0), (CountOf(store, "MSFT").State, CountOf(store, "MSFT").Retries));
    }

    // The recorded year with every session from a day on taken out, which is a provider whose
    // year has not yet reached the sessions the night stored.
    sealed class EndingBefore(IHistoricalBarFeed inner, DateOnly day) : IHistoricalBarFeed
    {
        public int Requests => inner.Requests;

        public async Task<IReadOnlyList<ProviderBar>> BarsAsync(string ticker, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            [.. (await inner.BarsAsync(ticker, from, to, cancellationToken)).Where(bar => bar.SessionDate < day)];
    }

    [Fact]
    public async Task AYearEndingBeforeTheNewestSessionTheNightStoredReplacesNothing()
    {
        // A year the provider has not yet brought up to the night's own session would drop the
        // session the fetch stored, leaving the name stale and the figures already stored over
        // it ahead of its bars. It is refused as an empty year is, the stored year left whole and
        // the name suspect with why, and a year reaching the session is taken.
        using var store = await Stored();

        var gone = SessionsFrom(Left, 3);

        Lacks(store, "MSFT", gone, Joined);

        var before = Series(store, "MSFT");
        var refused = await ThreeIndicesOn(store, Joined, new EndingBefore(RecordedHistoricalBarFeed.FromFolder(FixtureFolder()), Joined));

        Assert.Equal(["MSFT"], refused.Missing ?? []);
        Assert.Equal(["MSFT"], refused.Suspect);
        Assert.Equal(0, refused.Refetched);
        Assert.Equal(before, Series(store, "MSFT"));
        Assert.Contains($"before {Day(Joined)}, the newest session the night stored", StateOf(store, "MSFT").Reason!, StringComparison.Ordinal);

        // The year to the session itself is taken on the night after, the suspect's first retry.
        var night = SessionsFrom(Joined.AddDays(1), 1)[0];
        var taken = await ThreeIndicesOn(store, night, new EndingBefore(RecordedHistoricalBarFeed.FromFolder(FixtureFolder()), night));

        Assert.Equal(["MSFT"], taken.Retried ?? []);
        Assert.Equal(1, taken.Refetched);
        Assert.Equal(CorporateActionChecker.Ok, StateOf(store, "MSFT").State);
        Assert.All(gone, session => Assert.Contains(session, SessionsHeld(store, "MSFT")));
    }
}
