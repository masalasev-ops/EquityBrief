using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data.Migrations;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Judge;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the picker's version striking out its account's stocks. Its second round walked over the running
// version's as asked: a question no struck stock won a place in reused, the one a struck stock won and each later one its
// changed winner passes into asked again, each group as the running version formed it; the stocks struck read from the
// version's own account's newest order states, waiting and bought alone; each index's version made once; and the versions'
// table rebuilt with every row kept.
// see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through
public partial class FixtureExpectations
{
    static (string, JudgeChoice) WonPlace(string ticker) => (ticker, new JudgeChoice(ticker.ToLowerInvariant(), "2 weeks", "whole at 2 times the risk", "a reason"));

    static RankedGroup<string> AskedGroup(int ask, int count, string[] members, params string[] winners) => new(members, count, ask, [.. winners.Select(WonPlace)]);

    // The running version's second round over ten marks, ranking 2: two questions of five, A and B winning the first and F and G
    // the second, then the last question over A, B, F and G ranking B and F.
    static readonly IReadOnlyList<IReadOnlyList<RankedGroup<string>>> TwoRounds =
    [
        [AskedGroup(0, 2, ["A", "B", "C", "D", "E"], "A", "B"), AskedGroup(1, 2, ["F", "G", "H", "I", "J"], "F", "G")],
        [AskedGroup(2, 2, ["A", "B", "F", "G"], "B", "F")],
    ];

    sealed class StruckAsker(Func<IReadOnlyList<string>, IReadOnlyList<string>?> answer)
    {
        public List<(string Members, int Count, int Ask, bool Final)> Asked { get; } = [];

        public Task<IReadOnlyList<(string Member, JudgeChoice Choice)>?> Ask(IReadOnlyList<string> members, int count, int ask, bool final)
        {
            Asked.Add((string.Join(",", members), count, ask, final));

            return Task.FromResult<IReadOnlyList<(string, JudgeChoice)>?>(answer(members) is { } won ? [.. won.Take(count).Select(WonPlace)] : null);
        }
    }

    static Task<HeldDroppedRound<string>> StruckRanked(IReadOnlyList<IReadOnlyList<RankedGroup<string>>> rounds, StruckAsker asker, params string[] struck) =>
        PickerHeldDropped.RankAsync(rounds, member => member, new HashSet<string>(struck, StringComparer.Ordinal), 2, asker.Ask);

    // With nothing struck, or a struck stock no question ranked, every stored answer is reused and the model is asked nothing.
    [Fact]
    public async Task TheVersionStrikingOutItsAccountsStocksAsksNothingWhereNoStruckStockWonAPlace()
    {
        foreach (var struck in new[] { Array.Empty<string>(), ["H"], ["Z"] })
        {
            var asker = new StruckAsker(members => members);
            var round = await StruckRanked(TwoRounds, asker, struck);

            Assert.Empty(asker.Asked);
            Assert.Equal((0, 3, (string?)null), (round.Asked, round.Reused, round.Stopped));
            Assert.Equal(["B", "F"], round.Ranked.Select(one => one.Member));
        }
    }

    // G won a place in the second question and none in the last. That question is asked again without G under its own ask, and
    // its new winners F and H take the places F and G held, so the last question is asked over A, B, F and H; the first question
    // is reused. B won its place in the first question and the last: the first is asked again over A, C, D and E, and the last
    // over its winners A and C with F and G, the second reused.
    [Fact]
    public async Task TheVersionStrikingOutItsAccountsStocksAsksAgainOnlyTheQuestionsAStruckStockWonAndThoseItsPlacePassesInto()
    {
        var g = new StruckAsker(members => members);
        var withoutG = await StruckRanked(TwoRounds, g, "G");

        Assert.Equal([("F,H,I,J", 2, 1, false), ("A,B,F,H", 2, 2, true)], g.Asked);
        Assert.Equal((2, 1), (withoutG.Asked, withoutG.Reused));
        Assert.Equal(["A", "B"], withoutG.Ranked.Select(one => one.Member));

        var b = new StruckAsker(members => members);
        var withoutB = await StruckRanked(TwoRounds, b, "B");

        Assert.Equal([("A,C,D,E", 2, 0, false), ("A,C,F,G", 2, 2, true)], b.Asked);
        Assert.Equal((2, 1), (withoutB.Asked, withoutB.Reused));
        Assert.DoesNotContain(withoutB.Ranked, one => one.Member == "B");
    }

    // Three rounds: four questions, then two, then the last. X wins a place in the fourth question, which held X and Y alone; it is
    // asked again over Y, ranking 1. The second question of the middle round is kept as the running version formed it, P and Q from
    // the third question and Y where X and Y stood, X's place left empty, so it is asked over P, Q and Y; its first question and the
    // first three of the first round are reused; and the last is asked over the first middle question's winners and its new ones.
    // The second question holds N and O alone. A question that cannot be read stops the round and says so.
    [Fact]
    public async Task TheVersionStrikingOutItsAccountsStocksKeepsEachGroupAsTheRunningVersionFormedIt()
    {
        IReadOnlyList<IReadOnlyList<RankedGroup<string>>> rounds =
        [
            [
                AskedGroup(0, 2, ["K", "L", "M"], "K", "L"),
                AskedGroup(1, 2, ["N", "O"], "N", "O"),
                AskedGroup(2, 2, ["P", "Q", "S"], "P", "Q"),
                AskedGroup(3, 2, ["X", "Y"], "X", "Y"),
            ],
            [AskedGroup(4, 2, ["K", "L", "N", "O"], "L", "N"), AskedGroup(5, 2, ["P", "Q", "X", "Y"], "X", "P")],
            [AskedGroup(6, 2, ["L", "N", "X", "P"], "X", "L")],
        ];
        var asker = new StruckAsker(members => [.. members.Reverse()]);
        var round = await StruckRanked(rounds, asker, "X");

        Assert.Equal([("Y", 1, 3, false), ("P,Q,Y", 2, 5, false), ("L,N,Y,Q", 2, 6, true)], asker.Asked);
        Assert.Equal((3, 4, (string?)null), (round.Asked, round.Reused, round.Stopped));
        Assert.Equal(["Q", "Y"], round.Ranked.Select(one => one.Member));

        // O struck as well: the second question is asked over N alone, and the middle round's first question over K, L and N with
        // O's place empty, not over K, L, N and P as the winners pooled afresh would fill it.
        var both = new StruckAsker(members => [.. members.Reverse()]);
        var withoutBoth = await StruckRanked(rounds, both, "X", "O");

        Assert.Equal([("N", 1, 1, false), ("Y", 1, 3, false), ("K,L,N", 2, 4, false), ("P,Q,Y", 2, 5, false), ("N,L,Y,Q", 2, 6, true)], both.Asked);
        Assert.Equal((5, 2), (withoutBoth.Asked, withoutBoth.Reused));
        Assert.Equal(["Q", "Y"], withoutBoth.Ranked.Select(one => one.Member));

        var stops = await StruckRanked(rounds, new StruckAsker(_ => null), "X");

        Assert.Equal((1, "a question of round two could not be read twice"), (stops.Asked, stops.Stopped));
        Assert.Empty(stops.Ranked);
    }

    static void StoredPlanState(TemporaryStore store, string run, string night, AccountSettings account, string index, int place, string who, string ticker, string kind, string written) =>
        store.Execute(
            "INSERT INTO plan_state (run_id, session_date, account_size, risk_percent, position_cap, index_code, place, who, ticker, listed, kind, family, price, ranged, last_day, on_day, bought_on, paid, shares, sold_at, reason, raw_reason, untaken, bought_again, revision, replaced, close_stop, stop, take_profit, money, words, written_at) VALUES " +
            $"('{run}', '{night}', '{PlanStateSettings.Text(account.Size)}', '{PlanStateSettings.Text(account.RiskPercent)}', '{PlanStateSettings.Text(account.PositionCap)}', '{index}', {place}, '{who}', '{ticker}', '{night}', '{kind}', NULL, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 0, NULL, 0, NULL, NULL, NULL, NULL, 'words', '{written}');");

    // The night of 11 Dec stored its states twice. The later run holds AAA waiting and BBB bought in the version's own account, and
    // CCC sold, DDD not bought and EEE expired; another account holds FFF. The earlier run's ZZZ, a later night's XXX and a night
    // under other settings' YYY are none of the struck. No run on 10 Dec or before, and none on another index, reads as nothing
    // stored.
    [Fact]
    public async Task TheVersionStrikingOutItsAccountsStocksReadsWhatItsOwnAccountHoldsOrWaitsOnFromTheNewestOrderStates()
    {
        using var store = new TemporaryStore().Migrated();
        var account = AccountSettings.Example;
        var who = OrderChanges.VersionWho(2, "S&P 500");
        var other = OrderChanges.VersionWho(1, "S&P 500");

        StoredPlanState(store, "n1", "2026-12-11", account, "GSPC", 0, who, "ZZZ", "bought", "2026-12-12T00:00:00Z");
        StoredPlanState(store, "n2", "2026-12-11", account, "GSPC", 0, who, "AAA", "waiting", "2026-12-12T01:00:00Z");
        StoredPlanState(store, "n2", "2026-12-11", account, "GSPC", 1, who, "BBB", "bought", "2026-12-12T01:00:00Z");
        StoredPlanState(store, "n2", "2026-12-11", account, "GSPC", 2, who, "CCC", "sold", "2026-12-12T01:00:00Z");
        StoredPlanState(store, "n2", "2026-12-11", account, "GSPC", 3, who, "DDD", "not-bought", "2026-12-12T01:00:00Z");
        StoredPlanState(store, "n2", "2026-12-11", account, "GSPC", 4, who, "EEE", "expired", "2026-12-12T01:00:00Z");
        StoredPlanState(store, "n2", "2026-12-11", account, "GSPC", 5, other, "FFF", "bought", "2026-12-12T01:00:00Z");
        StoredPlanState(store, "n3", "2026-12-15", account, "GSPC", 0, who, "XXX", "bought", "2026-12-16T01:00:00Z");
        StoredPlanState(store, "n4", "2026-12-14", account with { Size = 50_000m }, "GSPC", 0, who, "YYY", "bought", "2026-12-15T01:00:00Z");

        await using var connection = store.Open();

        Assert.Equal(["AAA", "BBB"], (await JudgePicker.HeldOrWaitingAsync(connection, "GSPC", who, account, "2026-12-14"))!.Order(StringComparer.Ordinal));
        Assert.Null(await JudgePicker.HeldOrWaitingAsync(connection, "GSPC", who, account, "2026-12-10"));
        Assert.Null(await JudgePicker.HeldOrWaitingAsync(connection, "MID", who, account, "2026-12-14"));
    }

    // Each index's version striking out its account's stocks is made once from its running version, with the past-cases one beside
    // it untouched; and the versions' table rebuilt over a store holding every kind keeps each row, admits the new kind, refuses
    // an unknown one and takes inserts alone.
    [Fact]
    public async Task EachIndexsVersionStrikingOutItsAccountsStocksIsMadeOnceAndTheRebuildKeepsEveryVersion()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('GSPC', 1, 'the rule', '{}', NULL, 'rule', 7, '2026-11-22', 'r', '2026-11-22T13:00:00Z');");
        store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('MID', 1, NULL, NULL, NULL, 'past cases', NULL, '2026-11-30', 'r', '2026-11-30T13:00:00Z');");
        store.Execute("INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('GSPC', 1, 'running', '2026-11-24', 'switched on press 1', '2026-11-23T13:00:00Z');");

        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 15, 16, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var desk = new JudgeVersionDesk(clock, store.DatabaseFile);
        var said = new StringWriter();

        Assert.Empty(await desk.MakeHeldDroppedAsync(false, said));
        Assert.Contains("the GSPC index's running version 1 with its account's stocks struck out, to make on paper from 2026-12-15", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(["2"], Query(store, "SELECT COUNT(*) FROM picker_version;"));

        Assert.Equal([("GSPC", 2), ("MID", 2), ("SML", 1)], await desk.MakeHeldDroppedAsync(true, TextWriter.Null));
        Assert.Equal(
            ["GSPC|2|the rule|1|held dropped|2026-12-15", "MID|2||none|held dropped|2026-12-15", "SML|1||none|held dropped|2026-12-15"],
            Query(store, "SELECT index_code || '|' || made || '|' || COALESCE(rule_line, '') || '|' || COALESCE(parent_id, 'none') || '|' || made_from || '|' || made_on FROM picker_version WHERE made_from = 'held dropped' ORDER BY index_code;"));

        var again = new StringWriter();

        Assert.Empty(await desk.MakeHeldDroppedAsync(true, again));
        Assert.Contains("the SML index holds its version made from the running version with its account's stocks struck out already", again.ToString(), StringComparison.Ordinal);
        Assert.Equal([("GSPC", 3), ("SML", 2)], await desk.MakePastCasesAsync(true, TextWriter.Null));

        var before = Query(store, "SELECT id || '|' || index_code || '|' || made || '|' || made_from || '|' || COALESCE(parent_id, 'none') || '|' || written_at FROM picker_version ORDER BY id;");

        store.Execute(SchemaMigrations.All.Single(migration => migration.Version == 213).Sql);

        Assert.Equal(before, Query(store, "SELECT id || '|' || index_code || '|' || made || '|' || made_from || '|' || COALESCE(parent_id, 'none') || '|' || written_at FROM picker_version ORDER BY id;"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('SML', 9, NULL, NULL, NULL, 'no such kind', NULL, '2026-12-15', 'r', 'x');"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("UPDATE picker_version SET made = 7;"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("DELETE FROM picker_version;"));
    }
}
