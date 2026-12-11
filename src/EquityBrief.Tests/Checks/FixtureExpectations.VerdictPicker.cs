using System.Text.Json;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Data.Migrations;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the AI stock picker's accounts as the verdict sums line them, worked by hand. A constructed account's
// closed picks are each read against the same plan bought on every other member of the index that night and on its sector's
// other members, its beta and result after beta, and its move against the middle member; a pick its range did not buy is no
// trade of it; and an account whose weeks are short of the live line's wait stores its weeks and no Sharpe ratio. The table
// the picks stand in takes a live account's rows once its rebuild has copied every row across.
// see: The AI stock picker's accounts are summed as their page walks them, each pick against the same plan on every member and its sector
public partial class FixtureExpectations
{
    static JsonElement PickerExpected => SumsExpected("picker");

    static readonly DateOnly SumsPickerNight = new(2026, 11, 2);

    static readonly DateOnly[] PickerMemberDays = [new(2026, 11, 2), new(2026, 11, 3), new(2026, 11, 4), new(2026, 11, 5), new(2026, 11, 6), new(2026, 11, 9), new(2026, 11, 10)];

    static JudgeBars PickerMember(double close, double open) =>
        new(PickerMemberDays, [10, 10, .. Enumerable.Repeat(open, 5)], [10, .. Enumerable.Repeat(close, 6)]);

    static readonly Dictionary<string, JudgeBars> PickerMembers = new(StringComparer.Ordinal)
    {
        ["M1"] = PickerMember(12.5, 12.4),
        ["M2"] = PickerMember(8.5, 8.6),
        ["M3"] = PickerMember(10, 10),
        ["M4"] = PickerMember(12, 12.2),
    };

    static readonly (string Ticker, string? Sector)[] PickerSectors =
        [("PCK", "Energy"), ("SOLO", "Materials"), ("M1", "Energy"), ("M2", "Energy"), ("M3", "Utilities"), ("M4", "Utilities")];

    static VerdictLine PickerLineWorked()
    {
        var pck = new PaperTrade("PCK", new(2026, 11, 3), 50m, 48m, new(2026, 11, 6), 54m, 0m, 1);
        var solo = new PaperTrade("SOLO", new(2026, 11, 3), 20m, 19m, new(2026, 11, 5), 19m, 0m, 1);
        StoredPick[] picks =
        [
            new(SumsPickerNight, 1, "PCK", "1 week", JudgeMenu.Whole, 50m, 2, "k"),
            new(SumsPickerNight, 2, "SOLO", "1 week", JudgeMenu.Whole, 20m, 1, "k"),
            new(SumsPickerNight.AddDays(1), 1, "NOB", "1 week", JudgeMenu.Whole, 30m, 1, "k"),
        ];
        PickerOrder[] orders =
        [
            new("PCK", SumsPickerNight, null, pck, null, null),
            new("SOLO", SumsPickerNight, null, solo, null, null),
            new("NOB", SumsPickerNight.AddDays(1), null, null, JudgeAccounts.OpenedAbove, SumsPickerNight.AddDays(2)),
        ];
        DateOnly[] sessions = [.. Enumerable.Range(0, 19).Select(day => SumsPickerNight.AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];
        decimal? Close(string ticker, DateOnly session) => ticker == "PCK" ? (session < new DateOnly(2026, 11, 6) ? 52m : 54m) : 19.5m;
        var walk = PickerAccounts.Walk(AccountSettings.Example, [pck, solo], sessions, Close);
        var account = new PickerWalked(PickerWalked.Running, picks, orders, walk, false);

        return VerdictPicker.Line(
            "GSPC",
            account,
            AccountSettings.Example,
            night => night == SumsPickerNight ? PickerSectors : [],
            (ticker, _, _) => PickerMembers.GetValueOrDefault(ticker),
            (ticker, _) => ticker.StartsWith('M') ? 1.0 : null,
            (ticker, _, _) => ticker == "PCK" ? new VerdictPicking(0.08, 0.02, 4, true) : new VerdictPicking(-0.05, 0.02, 4, false),
            new Dictionary<(DateOnly Night, string Ticker), double> { [(SumsPickerNight, "PCK")] = 1.5 },
            [(SumsPickerNight, 100m), (new DateOnly(2026, 11, 6), 102m)],
            []);
    }

    static void Near(JsonElement expected, double? actual)
    {
        if (expected.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(actual);
        }
        else
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.GetDouble(), actual!.Value, 9);
        }
    }

    [Fact]
    public void APickerAccountsPicksAreEachReadAgainstEveryMemberAndItsSectorAsWorkedByHand()
    {
        var line = PickerLineWorked();
        var expected = PickerExpected.GetProperty("picks").EnumerateArray().ToArray();

        Assert.Equal(expected.Length, line.Rows.Count);

        for (var at = 0; at < expected.Length; at++)
        {
            var want = expected[at];
            var (pick, taken) = line.Rows[at];
            var sector = line.RowSectors[at];
            var (beta, after) = line.RowBetas[at];

            Assert.Equal(want.GetProperty("ticker").GetString(), pick.Ticker);
            Assert.Equal(want.GetProperty("taken").GetString(), VerdictSums.TakenWords(pick, taken));
            Near(want.GetProperty("result"), pick.Result);
            Near(want.GetProperty("every"), pick.Benchmark);
            Near(want.GetProperty("edge"), pick.Edge);
            Assert.Equal(want.GetProperty("sector").GetString(), sector?.Sector);
            Assert.Equal(want.GetProperty("others").ValueKind == JsonValueKind.Null ? null : want.GetProperty("others").GetInt32(), sector?.Others);
            Near(want.GetProperty("sectorMean"), sector?.SectorMean);
            Near(want.GetProperty("beta"), beta);
            Near(want.GetProperty("afterBeta"), after);
            Assert.Equal(want.GetProperty("beat").ValueKind == JsonValueKind.Null ? null : want.GetProperty("beat").GetBoolean(), line.RowPicking[at]?.Beat);
        }

        Assert.Equal(JudgeAccounts.OpenedAbove, line.Rows[2].Pick.NoTrade);
    }

    [Fact]
    public void APickerAccountsLineAndWeeksAreTheOnesWorkedByHandWithNoSharpeShortOfTheLiveLinesWait()
    {
        var line = PickerLineWorked();
        var want = PickerExpected.GetProperty("account");

        Assert.Equal(VerdictHalf.Live, line.Half);
        Assert.True(VerdictPicker.IsPicker(line.Family));
        Near(want.GetProperty("recordEdge"), line.RecordEdge);
        Assert.Equal(want.GetProperty("counted").GetInt32(), line.Counted);
        Assert.Equal(want.GetProperty("betaPicks").GetInt32(), line.Beta!.Picks);
        Assert.Equal(want.GetProperty("noBeta").GetInt32(), line.Beta.NoReading);
        Near(want.GetProperty("beta"), line.Beta.Beta);
        Near(want.GetProperty("afterBeta"), line.Beta.AfterBeta);
        Assert.Equal(want.GetProperty("sectorPicks").GetInt32(), line.Sector!.Picks);
        Assert.Equal(want.GetProperty("sectorLone").GetInt32(), line.Sector.Lone);
        Assert.Equal(want.GetProperty("noSector").GetInt32(), line.Sector.NoSector);
        Near(want.GetProperty("sectorEdge"), line.Sector.Edge);
        Near(want.GetProperty("everyEdge"), line.Sector.EveryEdge);
        Assert.Equal(want.GetProperty("pickingPicks").GetInt32(), line.Picking!.Picks);
        Assert.Equal(want.GetProperty("pickingBeat").GetInt32(), line.Picking.Beat);
        Near(want.GetProperty("pickingShare"), line.Picking.Share);
        Assert.Equal(want.GetProperty("weeks").GetInt32(), line.Account.Weeks.Count);
        Assert.True(line.Account.Weeks.Count < Core.Verdicts.VerdictArithmetic.LiveLineWait);
        Near(want.GetProperty("sharpe"), line.Account.Sharpe);
        Assert.Null(line.Account.Fall);
        Assert.Equal("SPY", line.Fund);
    }

    [Fact]
    public void TheSamePlanOnTheMembersIsThePickerPagesOwnComparisonAndThePartnersRisksItsOwnStop()
    {
        (JudgeBars, double?)[] members = [.. PickerMembers.Values.Select(bars => (bars, (double?)1.0))];
        var against = JudgeAccounts.AgainstEveryMember(2.0, "1 week", JudgeMenu.Whole, members);

        Assert.NotNull(against);
        Assert.Equal(2.0 - against!.Value, VerdictPicker.MeanOf("1 week", JudgeMenu.Whole, null, members)!.Value, 9);
        Assert.Equal(PickerExpected.GetProperty("partnerMember").GetDouble(), VerdictPicker.MeanOf("1 week", JudgeMenu.Whole, PartnerPicks.StopMoves, [(PickerMembers["M1"], 1.0)])!.Value, 9);
    }

    [Fact]
    public void TheRebuiltTradeTableKeepsEveryRowTakesALiveAccountsPicksAndRefusesAChange()
    {
        using var store = new TemporaryStore();

        new MigrationRunner([.. SchemaMigrations.All.Where(migration => migration.Version < 208)]).Apply(store.DatabaseFile);

        const string Row = @"
            INSERT INTO verdict_trade (run_id, index_code, family, half, ordinal, ticker, listed, share_count, taken, beta, sector, move, beat)
            VALUES ('{0}', 'GSPC', 'pullback', '{1}', 0, 'AAA', '2026-11-02', 0, 'no trade', 1.25, 'Energy', 0.04, 1);";

        store.Execute(string.Format(System.Globalization.CultureInfo.InvariantCulture, Row, "before", "recent"));
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute(string.Format(System.Globalization.CultureInfo.InvariantCulture, Row, "refused", "live")));

        MigrationRunner.Standard().Apply(store.DatabaseFile);

        store.Execute(string.Format(System.Globalization.CultureInfo.InvariantCulture, Row, "after", "live"));

        using var connection = store.Open();
        using var command = connection.CreateCommand();

        command.CommandText = "SELECT group_concat(run_id || '|' || half || '|' || beta || '|' || sector || '|' || move || '|' || beat, ';') FROM (SELECT * FROM verdict_trade ORDER BY run_id);";

        Assert.Equal("after|live|1.25|Energy|0.04|1;before|recent|1.25|Energy|0.04|1", command.ExecuteScalar() as string);
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("UPDATE verdict_trade SET run_id = 'moved';"));
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("DELETE FROM verdict_trade;"));
    }
}
