using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.History;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: past years read as the nights read them now, each worked by hand: a member's quarters from its filings and
// the provider's only where no filing states one, its interest cover over the twelve quarters a night holds, its reports and its sales
// read on since the pull, a fund's closes joined off two tables that stand at two scales, and a past account walked under every rule an
// account trades by today.
// see: A long test and its account from 2019 trade as the live orders do
public partial class FixtureExpectations
{
    // The filings state the quarters to 29 September and 29 December 2018. The provider dates the same two a day or two later, and
    // names one 31 days before the first, which is the first by another label; the quarter 32 days before it is one no filing states.
    // see: The rules read each quarter from its filing and then its release from the moment the SEC made it public, and the cover from the four newest quarters stating interest
    [Fact]
    public void AMembersQuarterIsItsFilingsAndTheProvidersOnlyWhereNoFilingStatesIt()
    {
        static FiledIncome Quarter(string end, string filed, decimal net) => new(KeptDay(end), KeptDay(filed), net, null, null);

        FiledIncome[] filed = [Quarter("2018-09-29", "2018-10-31", 10m), Quarter("2018-12-29", "2019-02-01", 12m)];
        FiledIncome[] pulled =
        [
            Quarter("2018-08-28", "2018-10-01", 5m),
            Quarter("2018-08-29", "2018-10-01", 95m),
            Quarter("2018-09-30", "2018-10-15", 96m),
            Quarter("2018-12-31", "2019-01-20", 97m),
        ];

        Assert.Equal([10m, 12m, 5m], LongProfit.AsRead(filed, pulled).Select(quarter => quarter.NetIncome));
        Assert.Equal(pulled, LongProfit.AsRead([], pulled));
        Assert.Equal(filed, LongProfit.AsRead(filed, []));
    }

    // Sixteen quarters, each earning 10 and making 1 from its business, the four oldest paying 10 of interest and none stating any
    // since. A night holds twelve, none of which states interest, so the company passes. Four quarters earlier the twelve held the four
    // that paid it, 4 made against 40 paid, and it did not.
    [Fact]
    public void AMembersInterestCoverIsReadOverTheTwelveQuartersItsNightHeld()
    {
        var calendar = ChangeCalendar();
        var series = KeptStock(calendar, "AAA");
        var night = Array.IndexOf(calendar, KeptDay("2022-02-16"));
        FiledIncome[] quarters =
        [
            .. Enumerable.Range(0, 16).Select(back =>
            {
                var end = new DateOnly(2021, 12, 31).AddMonths(-3 * back);

                return new FiledIncome(end, end.AddDays(45), 10m, 1m, back >= 12 ? 10m : null);
            }),
        ];

        Assert.Equal(12, LongProfit.HeldOn(quarters, calendar[night]).Count);
        Assert.True(IndexSweepRunner.Clears("SML", series, night, quarters, IndexQuality.Cover));
        Assert.False(IndexSweepRunner.Clears("SML", series, night, [.. quarters.Skip(4)], IndexQuality.Cover));

        // A quarter filed on the night or after it is none of the twelve.
        Assert.Equal(KeptDay("2021-09-30"), LongProfit.HeldOn(quarters, KeptDay("2022-02-14")).Max(quarter => quarter.PeriodEnd));
    }

    // The long pull's closes to its last day, and the nights' own of the same fund at half of them, since its dividends moved what the
    // provider states of the past: 104 and 52 on the last day both hold, so the night's 53 is 106, up 1.9 per cent and not down by half.
    [Fact]
    public void AFundsTwoTablesOfClosesAreOneSeriesAtTheScaleOfTheNewestDayBothHold()
    {
        static (DateOnly, decimal) On(string day, decimal close) => (KeptDay(day), close);

        (DateOnly, decimal)[] pulled = [On("2026-11-04", 100m), On("2026-11-05", 102m), On("2026-11-06", 104m)];
        (DateOnly, decimal)[] nights = [On("2026-11-05", 60m), On("2026-11-06", 52m), On("2026-11-09", 53m), On("2026-11-10", 54m)];

        Assert.Equal([.. pulled, On("2026-11-09", 106m), On("2026-11-10", 108m)], JoinedCloses.Of(pulled, nights));

        // Where no day is in both each stands as it is stored, and where one holds nothing the other is the series.
        Assert.Equal([.. pulled, .. nights[2..]], JoinedCloses.Of(pulled, nights[2..]));
        Assert.Equal(nights, JoinedCloses.Of([], nights));
        Assert.Equal(pulled, JoinedCloses.Of(pulled, []));
    }

    // The sums over a store whose fund is held by one table to its last day, and over the same store with the fund's last 100 days in
    // the nights' own table at half: every account and every fund value beside it is the same.
    [Fact]
    public async Task TheSumsHoldAFundAtOneScaleWhereTheNightsStoreItAtAnother()
    {
        var sessions = SumsSessions(SumsExpected("account").GetProperty("constructed"));

        async Task<IReadOnlyList<string>> LinesAsync(bool split)
        {
            using var store = SumsStore(sessions);

            if (split)
            {
                store.Execute($"INSERT INTO market_bar (series, session_date, open, high, low, close, run_id) SELECT series, session_date, open, high, low, CAST(close / 2.0 AS TEXT), 'night' FROM long_market_bar WHERE series = 'SPY' AND session_date >= '{SumsText(sessions[^101])}';");
                store.Execute($"DELETE FROM long_market_bar WHERE series = 'SPY' AND session_date > '{SumsText(sessions[^101])}';");
            }

            await SumsRunAsync(store, 0);

            var closes = (await new LongHistoryReader(store.DatabaseFile).SeriesOfAsync(["SPY"], sessions[^1])).Single().Closes;

            Assert.Equal(300 + ((sessions.Count - 1) / 10.0), closes[^1].Close, 6);

            return Query(store, "SELECT family || '|' || end_value || '|' || ROUND(fund_end_value, 2) || '|' || ROUND(fund_sharpe, 6) || '|' || ROUND(COALESCE(fund_fall, 0), 6) FROM verdict_account WHERE half = 'recent' AND state = 'walked' ORDER BY family;");
        }

        var whole = await LinesAsync(split: false);

        Assert.NotEmpty(whole);
        Assert.Equal(whole, await LinesAsync(split: true));
    }

    // Both stocks reported on 20 July 2026 by the pull, 5 per cent over what was expected. The store's calendar dates a report of NEAR's
    // 7 days after it, the same report by another date, and one of FAR's 8 days after it, another. Since the pull it holds NEAR's of 22
    // October, 7.5 per cent over, and one of 1 December that states no figure.
    [Fact]
    public async Task AReportSinceThePullIsReadFromTheStoresOwnCalendarAndNoReportIsReadTwice()
    {
        using var store = new TemporaryStore().Migrated();
        string[] days = [.. Weekdays(new DateOnly(2026, 6, 1), new DateOnly(2026, 12, 24)).Select(Text)];
        static string Report(string ticker, string day, string detail) => $"('{ticker}', '{day}', 'earnings', 'after', '{detail}', '2026-12-24T00:00:00Z')";

        store.Execute("INSERT INTO long_market_bar (series, session_date, open, high, low, close, run_id) VALUES " + string.Join(", ", days.Select(day => $"('GSPC', '{day}', '1000', '1000', '1000', '1000', 'r')")) + ";");
        store.Execute($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('SML', 'NEAR', '{days[0]}', NULL, 'fund', 'r'), ('SML', 'FAR', '{days[0]}', NULL, 'fund', 'r');");
        store.Execute("INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES "
            + string.Join(", ", days.SelectMany(day => new[] { "NEAR", "FAR" }.Select(ticker => $"('{ticker}', '{day}', '20', '20', '20', '20', '20', 1000, 'r')"))) + ";");
        store.Execute("INSERT INTO pulled_surprise (ticker, event_date, timing, surprise_percent, pull) VALUES ('NEAR', '2026-07-20', 'before', 5, 'p'), ('FAR', '2026-07-20', 'before', 5, 'p');");
        store.Execute("INSERT INTO long_print (ticker, event_date, timing, surprise_percent, read_from, run_id) VALUES ('NEAR', '2026-07-20', 'before', 9, 'provider', 'r'), ('NEAR', '2026-06-02', 'before', 3, 'provider', 'r');");
        store.Execute("INSERT INTO calendar (ticker, event_date, kind, timing, detail, observed_at) VALUES "
            + string.Join(", ", Report("NEAR", "2026-07-27", "{\"surprise\":\"6\"}"), Report("FAR", "2026-07-28", "{\"surprise\":\"6\"}"), Report("NEAR", "2026-10-22", "{\"surprise\":\"7.5\"}"), Report("NEAR", "2026-12-01", "{\"estimate\":\"1.2\"}")) + ";");

        var names = (await new LongHistoryReader(store.DatabaseFile).ReadAsync("SML", KeptDay(days[^1]))).Names;

        SweepSurprise[] Of(string ticker) => [.. names.Single(name => name.Ticker == ticker).SurprisesFiled!.OrderBy(one => one.EventDate)];

        Assert.Equal([new(KeptDay("2026-06-02"), false, 3), new(KeptDay("2026-07-20"), false, 5), new(KeptDay("2026-10-22"), true, 7.5)], Of("NEAR"));
        Assert.Equal([new(KeptDay("2026-07-20"), false, 5), new(KeptDay("2026-07-28"), true, 6)], Of("FAR"));
    }

    // The pull holds HELD's sales to its filing of 5 August 2026, 130, and the store its own figure of that filing, 140, and of the one
    // of 4 November, 150: the pull's stands and the November one is read after it. A filing past the day asked for is not read, nor a
    // figure that is no sales. The pull holds none of LATER's, which is read whole through the filer its newest row names, 70 and not
    // the 80 of the filer it had before, and STILL has filed nothing since.
    [Fact]
    public async Task ACompanysSalesAreReadOnAfterTheNewestFilingThePullHolds()
    {
        using var store = new TemporaryStore().Migrated();
        static FiledRevenue Sales(string start, string end, string filed, decimal dollars) => new("Revenues", KeptDay(start), KeptDay(end), dollars, KeptDay(filed), "10-Q", filed);
        static string Fact(string cik, string concept, string start, string end, string filed, int dollars) => $"('{cik}', '{concept}', '{start}', '{end}', '{dollars}', '{filed}', '10-Q', '{filed}', 'r')";

        var pulled = new Dictionary<string, IReadOnlyList<FiledRevenue>>(StringComparer.Ordinal)
        {
            ["HELD"] = [Sales("2026-04-01", "2026-06-30", "2026-08-05", 130m)],
            ["STILL"] = [Sales("2026-04-01", "2026-06-30", "2026-08-06", 20m)],
        };

        store.Execute("INSERT INTO pulled_company (ticker, cik, pull) VALUES ('HELD', '0000000111', 'p'), ('LATER', '0000000333', 'p'), ('STILL', '0000000444', 'p');");
        store.Execute("INSERT INTO company (ticker, fetched_at, cik) VALUES ('LATER', '2026-10-01T00:00:00Z', '0000000333'), ('LATER', '2026-11-01T00:00:00Z', '0000000222');");
        store.Execute("INSERT INTO filed_fact (cik, concept, period_start, period_end, dollars, filed, form, accession, run_id) VALUES " + string.Join(
            ", ",
            Fact("0000000111", "Revenues", "2026-04-01", "2026-06-30", "2026-08-05", 140),
            Fact("0000000111", "Revenues", "2026-07-01", "2026-09-30", "2026-11-04", 150),
            Fact("0000000111", "NetIncomeLoss", "2026-07-01", "2026-09-30", "2026-11-04", 15),
            Fact("0000000111", "Revenues", "2026-10-01", "2026-12-31", "2027-02-04", 160),
            Fact("0000000222", "Revenues", "2026-07-01", "2026-09-30", "2026-11-10", 70),
            Fact("0000000333", "Revenues", "2026-07-01", "2026-09-30", "2026-11-10", 80)) + ";");

        var read = await new LongHistoryReader(store.DatabaseFile).RevenueAsync(pulled, KeptDay("2026-12-24"));

        Assert.Equal([.. pulled["HELD"], Sales("2026-07-01", "2026-09-30", "2026-11-04", 150m)], read["HELD"]);
        Assert.Equal([Sales("2026-07-01", "2026-09-30", "2026-11-10", 70m)], read["LATER"]);
        Assert.Equal(pulled["STILL"], read["STILL"]);
    }

    // A half the sums cannot walk stores why and no figure: Bounce's where no filter version stands open for it to be read under,
    // Breakout's walked all the same, and both where the store holds no member of the index over the long history.
    [Fact]
    public async Task AHalfTheSumsCannotWalkIsStoredWithItsReasonAndNoFigure()
    {
        static async Task<IReadOnlyList<string>> LinesAsync(string statement)
        {
            using var store = TwoRulesStore();

            store.Execute(statement);
            await SumsRunAsync(store, 0);

            return Query(store, "SELECT family || '|' || state || '|' || COALESCE(why, '') || '|' || (record_edge IS NOT NULL) || (end_value IS NOT NULL) || (picks > 0) FROM verdict_account WHERE index_code = 'GSPC' AND half = 'recent' ORDER BY family;");
        }

        Assert.Equal(["breakout|walked||111", $"pullback|not walked|{Worker.Loop.RuleTests.NoFilterVersion}|000"], await LinesAsync("UPDATE filter_version SET closed_at = '2026-12-01T00:00:00Z';"));
        Assert.Equal([$"breakout|not walked|{VerdictSums.NoLongRead}|000", $"pullback|not walked|{VerdictSums.NoLongRead}|000"], await LinesAsync("DELETE FROM long_span;"));
    }

    // Ten stocks at $100 with stops at $95 fill an account of $100,000, 100 shares of each. T00 and T01 sell half at 120 on 10 January,
    // which pays $12,000 in, so T10 is bought on the 12th: an account of $102,000 takes a tenth of itself, 102 shares, and sells them at
    // 110. T02 is picked again while it is held and bought no second time, and T11 opened at 94 under its stop of 95 and is not bought.
    // Every one of the three is a rule an account began to trade by in December 2026, and past years are walked under them all.
    //
    // The account: $2,000 on each of T00 and T01 and $1,020 on T10, on the days they were made.
    [Fact]
    public void APastAccountTradesByEveryRuleAnAccountTradesByNow()
    {
        var calendar = ChangeCalendar();
        VerdictPick Pick(string ticker, string listed, string bought, decimal buy, decimal? sale, params PartSale[] parts) =>
            new(ticker, KeptDay(listed), KeptDay(bought), sale is null ? null : KeptDay("2022-02-10"), sale is null ? null : 1, 0, sale is null ? null : 1, buy, 95m, sale) { Parts = parts };
        var half = new PartSale(KeptDay("2022-01-10"), 120m, 0.5m, true);
        VerdictPick[] picks =
        [
            .. Enumerable.Range(0, 10).Select(at => at < 2 ? Pick($"T0{at}", "2022-01-04", "2022-01-05", 100m, 120m, half) : Pick($"T0{at}", "2022-01-04", "2022-01-05", 100m, null)),
            Pick("T10", "2022-01-11", "2022-01-12", 100m, 110m),
            Pick("T02", "2022-01-11", "2022-01-12", 100m, 110m),
            Pick("T11", "2022-01-11", "2022-01-12", 94m, 110m),
        ];
        var closes = picks.Select(pick => pick.Ticker).Distinct(StringComparer.Ordinal).SelectMany(ticker => calendar.Select(session => (ticker, session))).ToDictionary(pair => pair, _ => 100m);
        var line = KeptLine(new VerdictHalf(VerdictHalf.Recent, picks, 1, 3, calendar, closes));

        Assert.All(line.Rows.Take(10), row => Assert.Equal((100L, (string?)null), (row.Taken!.Shares, row.Taken.Skipped)));
        Assert.Equal((102L, (string?)null), (line.Rows[10].Taken!.Shares, line.Rows[10].Taken!.Skipped));
        Assert.Equal((0L, PaperAccount.HeldAlready), (line.Rows[11].Taken!.Shares, line.Rows[11].Taken!.Skipped));
        Assert.Equal((0L, Core.Paper.OrderGates.OpenedUnder), (line.Rows[12].Taken!.Shares, line.Rows[12].Taken!.Skipped));

        var values = line.Walk!.Values.ToDictionary(one => one.Session, one => one.Value);

        Assert.Equal(calendar, line.Walk.Values.Select(one => one.Session));
        Assert.Equal((100_000m, 102_000m, 105_020m), (values[KeptDay("2022-01-07")], values[KeptDay("2022-01-10")], values[calendar[^1]]));
    }

    // Eleven picks of one night at $100 with stops at $95, in the order their rule lists them, T10 first and T00 last. An account of
    // $100,000 buys 100 shares of each until its cash is spent, so the last its rule listed is the one it cannot buy.
    [Fact]
    public void ANightsPicksAreBoughtInTheirRulesOrderUntilTheCashIsSpent()
    {
        var calendar = ChangeCalendar();
        VerdictPick[] picks =
        [
            .. Enumerable.Range(0, 11).Select(at => new VerdictPick(FormattableString.Invariant($"T{10 - at:00}"), KeptDay("2022-01-04"), KeptDay("2022-01-05"), null, null, 0, null, 100m, 95m, null)),
        ];
        var closes = picks.SelectMany(pick => calendar.Select(session => (pick.Ticker, session))).ToDictionary(pair => pair, _ => 100m);
        var line = KeptLine(new VerdictHalf(VerdictHalf.Recent, picks, null, 0, calendar, closes));

        Assert.Equal(["T10", "T09", "T08", "T07", "T06", "T05", "T04", "T03", "T02", "T01"], line.Rows.Where(row => row.Taken!.Shares == 100).Select(row => row.Pick.Ticker));
        Assert.Equal(("T00", PaperAccount.UnderTheCash), (line.Rows[10].Pick.Ticker, line.Rows[10].Taken!.Skipped));
    }
}
