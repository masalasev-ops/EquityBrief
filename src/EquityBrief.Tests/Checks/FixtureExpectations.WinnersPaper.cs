using EquityBrief.Api.Reading;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Time;
using EquityBrief.Core.Winners;
using EquityBrief.Web.App;
using EquityBrief.Worker.Winners;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: January 2027 on the S&P 400 as its six strategies' paper accounts had it, worked by hand from the prices of a
// constructed month, and what keeps every month: once, whole or not at all, into a table that takes inserts alone.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
// see: A month to December 2026 shows what today's settings would have done and a later one what the paper accounts did
public partial class FixtureExpectations
{
    static readonly DateOnly WinnerJanuary = new(2027, 1, 1);

    static readonly DateOnly WinnerLastNight = new(2027, 1, 29);

    // What each of the S&P 400's stocks trades at all day on each of the days named, standing there until the next. PULB closes at
    // $45.00 on the 6th, under its stop, and sells at the 7th's open of $46.00; DRIB comes to $49.00 on the 6th alone; IMPB never comes
    // to the $101.00 its order would pay at most, so the stop of its order on the 6th kept it from nothing; XNON is ordered by none, and
    // JOIN doubles in a month it was no member of on its first day.
    static readonly (string Ticker, (int Day, decimal Price)[] Prices)[] WinnerJanuaryPrices =
    [
        ("XNON", [(4, 20m), (11, 25m), (29, 30m)]),
        ("JOIN", [(4, 20m), (11, 40m)]),
        ("PULB", [(5, 49m), (6, 45m), (7, 46m), (8, 70m), (29, 79.30m)]),
        ("BROB", [(5, 49m), (7, 51m), (8, 60m), (29, 72.50m)]),
        ("DRIB", [(5, 54m), (6, 49m), (7, 54m), (8, 60m), (29, 66m)]),
        ("IMPB", [(5, 103m), (6, 102m), (7, 104m), (8, 110m), (29, 118m)]),
        ("HEVB", [(5, 100m), (7, 101m), (8, 105m), (29, 110m)]),
        ("DIPB", [(5, 52m), (29, 52.52m)]),
        ("QUAB", [(5, 100m), (8, 97m), (29, 95m)]),
    ];

    static decimal? JanuaryPrice(string ticker, DateOnly day) =>
        WinnerJanuaryPrices.Where(one => one.Ticker == ticker).SelectMany(one => one.Prices).LastOrDefault(one => one.Day <= day.Day) is { Day: > 0 } at ? at.Price : null;

    static string StoppedOn(DateOnly day, string family, string ticker, DateOnly listed, string last) => RowOf(
        "order_news",
        ("session_date", Day(day)), ("slot", OrderNewsDays.MorningSlot), ("index_code", "MID"), ("who", SetupNames.WhoOf(family, Universes.ByCode("MID")!.Name)), ("ticker", ticker),
        ("listed", Day(listed)), ("run_id", "constructed"), ("family", family), ("last_day", last), ("stops", 1), ("binds", 1), ("state", "held"), ("reasons", "bad-news"),
        ("detail", "{}"), ("pin", 1), ("read_at", Day(day) + "T13:31:00Z"));

    // The store as the night of 28 January leaves it: the S&P 400's orders of 21 December and 4 January, the first three evenings worked,
    // and DRIB's and IMPB's orders stopped by the 6th's read of their news, the one day DRIB's price came. A morning that reads any order
    // leaves each other one still waiting unread, which these two are the last of.
    static async Task<TemporaryStore> WinnerJanuaryStore()
    {
        var store = await TradedOrderStore();

        store.Execute(string.Join("\n",
        [
            .. new[] { "IMPB", "HEVB", "QUAB" }.Select(ticker => BarOf(ticker, new(2026, 12, 31), 100m)),
            .. new[] { "XNON", "JOIN" }.SelectMany(ticker => new[] { NewStock(ticker), BarOf(ticker, new(2026, 12, 31), 20m), BarOf(ticker, OrderReadNight, 20m), MoveOf(ticker, OrderReadNight) }),
            "UPDATE membership SET joined = '2027-01-11' WHERE ticker = 'JOIN';",
        ]));

        JanuaryDay(store, OrderReadDay);
        store.Execute("UPDATE quality_holding SET bought_on = '2027-01-05', fill = '100' WHERE ticker = 'QUAB';");
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);

        JanuaryDay(store, OrderSecondDay);
        store.Execute(string.Join("\n",
            "UPDATE index_rule_trade SET ended_on = '2027-01-06', result = -1 WHERE ticker = 'PULB';",
            StoppedOn(OrderSecondDay, DriftRule.Name, "DRIB", OrderPickNight, "2027-01-21"),
            StoppedOn(OrderSecondDay, ImprovingRule.Name, "IMPB", OrderReadNight, "2027-01-06")));
        await FillsOf(store, OrderSecondDay);
        await AccountsOf(store, OrderSecondDay);

        JanuaryDay(store, OrderThirdDay);
        await FillsOf(store, OrderThirdDay);
        await AccountsOf(store, OrderThirdDay);

        foreach (var day in ExchangeClosures.SessionsBetween(OrderThirdDay, WinnerLastNight))
        {
            JanuaryDay(store, day);
        }

        return store;
    }

    static void JanuaryDay(TemporaryStore store, DateOnly day)
    {
        TradedEach(store, day, ticker => JanuaryPrice(ticker, day) ?? 100m);
        store.Execute(string.Join("\n", new[] { "XNON", "JOIN" }.SelectMany(ticker => new[] { BarOf(ticker, day, JanuaryPrice(ticker, day)!.Value), MoveOf(ticker, day) })));
    }

    static async Task JanuarysLastNight(TemporaryStore store)
    {
        JanuaryDay(store, WinnerLastNight);
        await FillsOf(store, WinnerLastNight);
        await AccountsOf(store, WinnerLastNight);
    }

    // PULB's 204 shares bought at $49.00 and sold at $46.00 lost $612.00 and a round trip of 0.129% of it, $12.89484;
    // BROB's 204 are up $23.50 each and HEVB's 45 up $10.00, each charged half its trip, $6.44742 and $2.9025, as it bought. DIPB is an
    // order of Short-term dip, which is none of the six.
    static readonly string[] WinnerJanuarySaid =
    [
        "1 XNON 50% not-picked",
        "2 PULB 30% too-early -624.8948 | Bounce in an uptrend bought it on 5 Jan at $49.00, when it was 20% lower than where it began the month. It sold it on 7 Jan at $46.00. It rose another 72% after that.",
        "3 BROB 25% caught 4787.5526 | Breakout bought it on 5 Jan at $49.00, when it was 16% lower than where it began the month, and still held it at the end of the month.",
        "4 DRIB 20% held-back | Strong earnings was set to buy it at $50.00. The 8:30 check stopped the order on 6 Jan: bad news of its company.",
        "5 IMPB 18% not-reached | Fundamentals picked it on 4 Jan and would pay up to $101.00. The lowest it fell was $102.00, on 6 Jan.",
        "6 HEVB 10% caught 447.0975 | Sector heavyweights bought it on 5 Jan at $100.00 and still held it at the end of the month.",
        "7 DIPB 1% not-picked",
    ];

    [Fact]
    public async Task AMonthFromJanuary2027IsWhatThePaperAccountsDidWithItsTenWorkedByHand()
    {
        using var store = await WinnerJanuaryStore();

        Task<PaperMonth?> January() => new AccountWinners(store.DatabaseFile, store.Root).OfAsync("MID", WinnerJanuary, CancellationToken.None);

        // Not before its last session is stored.
        Assert.Null(await January());
        await JanuarysLastNight(store);

        var month = await January();

        Assert.Equal(WinnerJanuarySaid, WinnersSaid(month!.Ten));
        Assert.Empty(month.Started);
        Assert.All(month.Ten, row => Assert.Equal(("MID", new DateOnly(2026, 12, 31), WinnerLastNight), (row.Index, row.From, row.To)));

        // A strategy given other settings after the month leaves it as its accounts had it, and one given them inside it is named with the
        // day they began.
        store.Execute(ReplacedAt(MidOrderOf(BreakoutRule.Name), 970, "2027-02-03T02:00:00Z", """{"floor": 6}"""));
        Assert.Equal(WinnerJanuarySaid, WinnersSaid((await January())!.Ten));

        store.Execute(ReplacedAt(MidOrderOf(QualityRule.Name), 980, "2027-01-14T02:00:00Z", """{"floor": 6}"""));

        var changed = await January();

        Assert.Equal(WinnerJanuarySaid, WinnersSaid(changed!.Ten));
        Assert.Equal([(QualityRule.Name, new DateOnly(2027, 1, 14))], changed.Started);
    }

    // An account of $10,000 here, risking a tenth of its worth a trade: 100 shares at $50.00 and half their $0.10 round trip leave
    // $4,995.00. The account is then worth $9,995.00, so the second risks $999.50 at $10.00 a share and buys 99 at $20.00, which leaves
    // $3,015.00. $0.20 a share is paid on the 8th, $20.00, and the first sells at the 11th's open of $55.00 less the other half,
    // $5,495.00. The second leaves its index and sells at the 11th's close, which pays nothing bought that day, so $8,530.00 is left for
    // the third; the close then brings 99 at $22.00, $2,178.00.
    [Fact]
    public void WhatAnAccountHadLeftAsAnOrderCameIsItsCashBeforeThatBuyWorkedByHand()
    {
        var (fifth, sixth, eighth, eleventh) = (new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 6), new DateOnly(2027, 1, 8), new DateOnly(2027, 1, 11));
        var settings = new AccountSettings(10_000m, 10m, 1m);
        PaperTrade[] trades =
        [
            new("HELD", fifth, 50m, 40m, eleventh, 55m, 0.10m, 1, Listed: fifth.AddDays(-1)) { Dividends = [new TradeDividend(eighth, 0.20m)] },
            new("LEFT", sixth, 20m, 10m, eleventh, 22m, null, 1, Listed: sixth.AddDays(-1), Outcome: RuleWording.IndexFamilies.LeftTheIndex),
            new("NEXT", eleventh, 100m, 99m, null, null, null, 1, Listed: eleventh.AddDays(-3)),
        ];
        var walk = PaperAccount.Walk(settings, trades, [fifth, sixth, eighth, eleventh], (ticker, _) => ticker == "HELD" ? 50m : ticker == "LEFT" ? 20m : 100m);
        var refused = walk.Trades.Single(one => one.Trade.Ticker == "NEXT");

        Assert.Equal([("HELD", 100L), ("LEFT", 99L), ("NEXT", 0L)], walk.Trades.Select(one => (one.Trade.Ticker, one.Shares)));
        Assert.Equal(PaperAccount.UnderTheCash, refused.Skipped);
        Assert.Equal(8_530m, AccountWinners.CashBefore(settings, walk.Trades, refused));
        Assert.Equal(8_530m + 2_178m, walk.Cash);
    }

    // 100 shares bought at $50.00 with a $0.10 round trip, half of them sold at $60.00 on the 8th and the rest at $58.00 on the 11th, the
    // stock split two for one since: 200 shares at $25.00 and $0.05, sold at $30.00 and $29.00. $0.40 a share of the 7th is paid on all
    // 100, $40.00, and $0.40 of the 11th on the 50 held that morning, $20.00. By the 29th it made 100 x 5 + 100 x 4 = $900.00 and the
    // $60.00, less half of $0.05 on the 200 bought and the 200 sold, $10.00.
    [Fact]
    public void ATradeOfAnAccountStandsOnTheSharesASplitLeftWithItsDividendsOnWhatItHeldWorkedByHand()
    {
        var (fifth, seventh, eighth, eleventh) = (new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 7), new DateOnly(2027, 1, 8), new DateOnly(2027, 1, 11));
        var trade = new PaperTrade("SPLT", fifth, 50m, 45m, eleventh, 59m, 0.10m, 1, MarkedFrom: 25m, Listed: fifth.AddDays(-1))
        {
            HalfSoldOn = eighth, HalfSale = 60m, RestSale = 58m, Dividends = [new TradeDividend(seventh, 0.40m), new TradeDividend(eleventh, 0.40m)],
        };
        var read = AccountWinners.Bought(ImprovingRule.Name, new PaperTaken(trade, 100, null));

        Assert.Equal((200L, 25m, 0.05m), (read.Shares, read.Paid, read.Charge));
        Assert.Equal([new WinnerSale(eighth, 100, 30m), new WinnerSale(eleventh, 100, 29m)], read.Sales);
        Assert.Equal([(seventh, 40m), (eleventh, 20m)], read.Dividends);
        Assert.Equal(950m, read.Made(WinnerLastNight, 40m));

        // One split by no one stands as its account holds it.
        var whole = AccountWinners.Bought(ImprovingRule.Name, new PaperTaken(trade with { MarkedFrom = null }, 100, null));

        Assert.Equal((100L, 50m, 950m), (whole.Shares, whole.Paid, whole.Made(WinnerLastNight, 80m)));
    }

    static async Task<(int Exit, string Said)> Kept(TemporaryStore store, DateTimeOffset at, string index, bool past = false, bool again = false, bool print = false)
    {
        var output = new StringWriter();
        var exit = await new WinnersKeeper(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile, store.Root).RunAsync([index], past, again, print, output);

        return (exit, output.ToString());
    }

    static string WinnerRows(TemporaryStore store) => string.Join("\n", Query(store, "SELECT run_id, index_code, month, read_from, COUNT(*), COALESCE(MAX(started), '-') FROM month_winner GROUP BY run_id, index_code, month ORDER BY run_id, month;"));

    static string WinnerRuns(TemporaryStore store) => string.Join("\n", Query(store, "SELECT run_id, outcome, rows_written, model_calls, network_requests, detail FROM run_log WHERE stage = 'month-winners' ORDER BY run_id;"));

    [Fact]
    public async Task ThePastMonthsAreKeptOnceOnTheWordThatFillsThemAndEachWorkingStaysBesideTheOneBefore()
    {
        using var store = WinnerMarchStore();
        var (first, second) = (new DateTimeOffset(2019, 5, 2, 12, 0, 0, TimeSpan.Zero), new DateTimeOffset(2019, 5, 3, 12, 0, 0, TimeSpan.Zero));

        // Without the word nothing is worked, and read over first nothing is kept.
        Assert.Equal(
            (0, "month-winners: no month to April 2019 is kept on MID, which month-winners --past works once\nmonth-winners: no month is left to keep\n"),
            await Kept(store, first, "MID") is var (exit, said) ? (exit, said.ReplaceLineEndings("\n")) : default);

        var printed = await Kept(store, first, "MID", past: true, print: true);

        Assert.Equal(0, printed.Exit);
        Assert.Contains("   1. CATC    40.0 %  Caught: Bounce in an uptrend bought it on 4 Mar at $102.00", printed.Said, StringComparison.Ordinal);
        Assert.Contains("   2. NONE    35.0 %  Never picked. The AI stock picker bought it on 6 Mar.", printed.Said, StringComparison.Ordinal);
        Assert.Equal((string.Empty, string.Empty), (WinnerRows(store), WinnerRuns(store)));

        // January and February, whose stocks all stood still, name no one.
        Assert.Equal(0, (await Kept(store, first, "MID", past: true)).Exit);
        Assert.Equal("month-winners-20190502T120000Z|MID|2019-03-01|past|10|-", WinnerRows(store));
        Assert.Equal("month-winners-20190502T120000Z|ok|10|0|0|1 month(s) worked", WinnerRuns(store));

        // Every row reads back as it was worked, to the hundredth of a cent.
        var read = await new ReadApi(store.DatabaseFile, FixedClock.At(second, SessionZones.UnitedStates)).WinnersAsync("MID", "2019-03");

        Assert.Equal(WinnerMarchSaid, WinnersSaid(read.Ten));
        Assert.Equal((WinnerMarch, new DateOnly(2019, 5, 2), 10), (read.Month!.Value, read.WorkedOn!.Value, read.Months.Single().All));
        Assert.Equal((3, 1, 0, 2, 2, 1, 1), (read.Since(WinnerReasons.Caught), read.Since(WinnerReasons.NotPicked), read.Since(WinnerReasons.HeldBack), read.Since(WinnerReasons.NotReached), read.Since(WinnerReasons.NoCash), read.Since(WinnerReasons.TooLate), read.Since(WinnerReasons.TooEarly)));

        // Asked again a day later it keeps nothing twice, and worked again on the word its rows stand beside the first's, the newer read.
        Assert.Equal(0, (await Kept(store, second, "MID")).Exit);
        Assert.Equal("month-winners-20190502T120000Z|MID|2019-03-01|past|10|-", WinnerRows(store));
        Assert.Equal(0, (await Kept(store, second, "MID", past: true, again: true)).Exit);
        Assert.Equal("month-winners-20190502T120000Z|MID|2019-03-01|past|10|-\nmonth-winners-20190503T120000Z|MID|2019-03-01|past|10|-", WinnerRows(store));
        Assert.Equal(new DateOnly(2019, 5, 3), (await new ReadApi(store.DatabaseFile, FixedClock.At(second, SessionZones.UnitedStates)).WinnersAsync("MID", null)).WorkedOn);

        foreach (var change in new[] { "UPDATE month_winner SET reason = 'caught';", "DELETE FROM month_winner;" })
        {
            Assert.Contains("month_winner takes inserts alone", Assert.Throws<SqliteException>(() => store.Execute(change)).Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task AMonthWhoseAccountsDoNotComeOutIsKeptByNoOneAndTheRunSaysWhy()
    {
        using var store = WinnerMarchStore(new Dictionary<string, decimal>(WinnerMarchEnds, StringComparer.Ordinal) { [SetupFamilies.Pullback] = 106_100m });
        var (exit, said) = await Kept(store, new DateTimeOffset(2019, 5, 2, 12, 0, 0, TimeSpan.Zero), "MID", past: true);

        Assert.Equal(1, exit);
        Assert.Contains("month-winners: nothing is kept on MID, since Bounce in an uptrend's past account on MID does not come out at what the sums stored", said, StringComparison.Ordinal);
        Assert.Equal(string.Empty, WinnerRows(store));
        Assert.StartsWith("month-winners-20190502T120000Z|failed|0|0|0|0 month(s) worked; MID: Bounce in an uptrend's past account on MID", WinnerRuns(store), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMonthOfThePaperAccountsIsKeptOnceItHasEndedWithNoWordAsked()
    {
        using var store = await WinnerJanuaryStore();
        var at = new DateTimeOffset(2027, 2, 6, 20, 0, 0, TimeSpan.Zero);

        Assert.Contains("month-winners: January 2027 on MID is not worked, its last session not in the store", (await Kept(store, at, "MID")).Said, StringComparison.Ordinal);
        Assert.Equal(string.Empty, WinnerRows(store));

        await JanuarysLastNight(store);
        store.Execute(ReplacedAt(MidOrderOf(QualityRule.Name), 980, "2027-01-14T02:00:00Z", """{"floor": 6}"""));

        Assert.Equal(0, (await Kept(store, at, "MID")).Exit);
        Assert.Equal("""month-winners-20270206T200000Z|MID|2027-01-01|paper|7|[{"family":"quality","from":"2027-01-14"}]""", WinnerRows(store));

        var read = await new ReadApi(store.DatabaseFile, FixedClock.At(at, SessionZones.UnitedStates)).WinnersAsync("MID", null);

        Assert.Equal(WinnerJanuarySaid, WinnersSaid(read.Ten));
        Assert.Equal([(QualityRule.Name, new DateOnly(2027, 1, 14))], read.Started);
        Assert.Equal("Pulbrook Inc", read.Companies["PULB"].Name);

        // Asked again a day later, a month kept is not worked again.
        Assert.Contains("month-winners: no month is left to keep", (await Kept(store, at.AddDays(1), "MID")).Said, StringComparison.Ordinal);
        Assert.Equal("""month-winners-20270206T200000Z|MID|2027-01-01|paper|7|[{"family":"quality","from":"2027-01-14"}]""", WinnerRows(store));
    }
}
