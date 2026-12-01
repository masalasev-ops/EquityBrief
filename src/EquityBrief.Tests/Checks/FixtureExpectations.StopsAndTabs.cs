using System.Globalization;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Judge;
using EquityBrief.Worker.Paper;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the correction of 2026-12-01 on the report of 11:17 am. A buy at or under its stop buys nothing from the
// session of 2 Dec and one before it buys as it did; an order whose stop sits under half a typical day below its buy price is
// not placed from the night of 1 Dec, its card saying so, and one at half a typical day is placed; the trained partner works a
// short year's return less the last month over the store's year, places each member among the index by it and stores its top
// 5, which its account then places as sized orders on its own tab.
// see: No order is placed whose stop sits under half a typical day below its buy price, and a buy opening at or under its stop buys nothing
// see: The trained partner works the year's return less the last month over the pulled history where the store's year is short, so its top 5 are stored every night
public partial class FixtureExpectations
{
    static PaperTaken WalkedOnce(PaperTrade trade) =>
        PaperAccount.Walk(AccountSettings.Example, [trade], [trade.Bought], (_, _) => trade.Buy).Trades.Single();

    [Fact]
    public void ABuyAtOrUnderItsStopBuysNothingAndAStopTooCloseToItsBuyIsNeverPlaced()
    {
        // RHI opening at 40.44 under its stop of 41.08 buys nothing from the session of 2 Dec; the same buy on 30 Nov, sized from
        // the 42.40 close its plan was set at, bought as it did.
        var rhi = new PaperTrade("RHI", OrderGates.OpenedUnderFrom, 40.44m, 41.08m, null, null, null, 1, Planned: 42.40m);

        Assert.Equal((0L, OrderGates.OpenedUnder), (WalkedOnce(rhi).Shares, WalkedOnce(rhi).Skipped));
        Assert.Equal(OrderGates.OpenedUnder, WalkedOnce(rhi with { Buy = 41.08m }).Skipped);
        Assert.Null(WalkedOnce(rhi with { Bought = new DateOnly(2026, 11, 30) }).Skipped);

        // MO's order at 74.95 over its stop at 74.80 is 0.15 under, against half its typical day of 1.70, 0.85: listed from the
        // night of 1 Dec it is never placed; listed on 30 Nov it buys as it did.
        var mo = new PaperTrade("MO", OrderGates.OpenedUnderFrom, 74.95m, 74.80m, null, null, null, 1, Listed: OrderGates.TooCloseFrom) { TypicalDay = 1.70, OrderPrice = 74.95m };

        Assert.Equal((0L, OrderGates.TooClose), (WalkedOnce(mo).Shares, WalkedOnce(mo).Skipped));
        Assert.Null(WalkedOnce(mo with { Listed = new DateOnly(2026, 11, 30) }).Skipped);
        Assert.True(WalkedOnce(mo with { Listed = new DateOnly(2026, 11, 30) }).Shares > 0);

        // A stop exactly half a typical day under, 74.10, is placed; DXC's plan, 4 typical days of 0.68 under its 13.70 buy, is
        // placed and buys.
        Assert.Null(WalkedOnce(mo with { Stop = 74.10m }).Skipped);
        Assert.Null(WalkedOnce(new PaperTrade("DXC", OrderGates.OpenedUnderFrom, 13.7033m, 10.98m, null, null, null, 1, Listed: OrderGates.TooCloseFrom) { TypicalDay = 0.6803, OrderPrice = 13.7033m }).Skipped);
        Assert.True(OrderGates.StopTooClose(74.95m, 74.80m, 1.70));
        Assert.False(OrderGates.StopTooClose(74.95m, 74.10m, 1.70));
        Assert.False(OrderGates.StopTooClose(74.95m, 74.80m, null));
    }

    // A plan buying MO at a limit of 74.95 over its rule's stop of 74.80, its typical day 1.70: no new order from the night of
    // 1 Dec and its card says why; with its stop at 74.10 the order is placed and the card says nothing.
    [Fact]
    public void APlanWhoseStopIsTooCloseToItsBuyPlacesNoOrderAndItsCardSaysSo()
    {
        var night = OrderGates.TooCloseFrom;

        PlanOrder Order(double stop) => new("a limit at 74.95, the rule's stop", PlanPoints.Average, 74.95, 3, PlanPoints.RuleStop, stop, null, 1.70, null, [], null, null, 10);

        PlannedTradeRow Row(double stop) => new("the live Bounce in an uptrend on the S&P 500", "GSPC", "pullback", "MO", night, 1, 76.28m, (decimal)stop, null, null, 10, Order(stop), null, null, false, null, null, null);

        OrderSummary Night(double stop) => OrderChanges.Of(night, night.AddDays(-1), [new IndexOrders("GSPC", "S&P 500", [Row(stop)], [new AccountOrders("Bounce in an uptrend on the S&P 500", false, [], [], "pullback") { Settings = AccountSettings.Example, Worth = 100_000m }], [], new Dictionary<string, decimal>(StringComparer.Ordinal))]);

        Assert.Empty(Night(74.80).Of(OrderChanges.NewOrders));
        Assert.Equal(["MO"], Night(74.10).Of(OrderChanges.NewOrders).Select(line => line.Ticker));

        DecisionCardView Card(double stop) => CardScreen.View(new DecisionCardRow("GSPC", night, SetupFamilies.Pullback, "MO", 1, 76.28m, (decimal)stop, null, "the rule", "{}", "[]", null, Cap: 10) { Plan = Order(stop).Json() }, CardContext.None);

        Assert.Equal(OrderGates.TooClose, Card(74.80).NotPlaced);
        Assert.Contains("<p class=\"card-not-placed\" data-not-placed>Not placed: its stop is too close to its buy price</p>", new MarkRenderer().DecisionCard(Card(74.80)), StringComparison.Ordinal);
        Assert.Null(Card(74.10).NotPlaced);
    }

    sealed class SilentPhone : IPhoneMessageFeed
    {
        public bool CanSend => false;

        public Task<bool> SendAsync(string title, string text, CancellationToken cancellation = default) => Task.FromResult(false);
    }

    // A constructed S&P 500 night whose copied readings hold no return over the year less the last month nor its place, as the
    // night of 30 Nov held none: six members each with 253 sessions of bars, closing 100 a year back and 100 times one plus its
    // return from the session after, A +30%, B +25%, C +15%, D +12%, E +5% and F -5%. The partner's steps over that return score
    // A and B 3, C and D 2, E 1 and F 0, and need its place as well, A's 1 down to F's 0 by fifths; its top 5 are A, B, C, D and
    // E, stored, and its account places each as an order sized on the example account on the partner's tab.
    [Fact]
    public async Task ThePartnerWorksAShortYearsReturnLessTheLastMonthAndStoresAndTradesItsTopFive()
    {
        using var store = new TemporaryStore().Migrated();
        var night = new DateOnly(2026, 12, 1);
        var twelve = LedgerReadings.IndexOf("return_twelve_less_one");
        var strength = LedgerReadings.IndexOf("strength_twelve_less_one");
        var steps = new TreeModel(
            [twelve, strength],
            0,
            [new ScoreTree([0, 0, 0], [10f, 0f, 20f], [1, ~0, ~2], [2, ~1, ~3], [0, 1, 2, 3], 1)],
            4,
            -1,
            1,
            "constructed",
            new Dictionary<string, IReadOnlyList<double>>(StringComparer.Ordinal));

        store.Execute($"INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, model_hash, model, ran_at, horizon) VALUES ('fit-two-weeks', 'GSPC', 1, 1, 'h', '{steps.Canonical()}', '2026-11-29T00:00:00Z', 10);");

        var sessions = new List<DateOnly>();

        for (var day = night; sessions.Count < 253; day = day.AddDays(-1))
        {
            if (ExchangeClosures.IsSession(day))
            {
                sessions.Insert(0, day);
            }
        }

        foreach (var (ticker, made) in new (string, decimal)[] { ("A", 0.30m), ("B", 0.25m), ("C", 0.15m), ("D", 0.12m), ("E", 0.05m), ("F", -0.05m) })
        {
            var readings = new double?[LedgerReadings.Count];

            readings[LedgerReadings.IndexOf("rsi")] = 50;

            store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('GSPC', '2026-12-01', '{ticker}', '{Worker.Ledger.SetupLedger.ReadingsText(readings)}', '{LedgerReadings.Version}', 'night');");
            store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('{ticker}', '2026-12-01', '{IndicatorSeries.Atr14}', 2.0, 14);");
            store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES " + string.Join(", ", sessions.Select((session, at) =>
            {
                var close = (at == 0 ? 100m : 100m * (1m + made)).ToString("0.00", CultureInfo.InvariantCulture);
                var day = session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

                return "('" + ticker + "', '" + day + "', '" + close + "', '" + close + "', '" + close + "', '" + close + "', 1000, 'eod', '" + day + "T22:00:00Z')";
            })) + ";");
        }

        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 1, 23, 30, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var account = new PartnerAccount(clock, store.DatabaseFile, store.Root, TextWriter.Null, (_, _) => Task.CompletedTask);

        Assert.Equal(5, await account.RunAsync(night, new DateTimeOffset(2026, 12, 2, 14, 30, 0, TimeSpan.Zero), "partner-account-1"));
        Assert.Equal(["1|A|3.0", "2|B|3.0", "3|C|2.0", "4|D|2.0", "5|E|1.0"], Query(store, "SELECT rank || '|' || ticker || '|' || printf('%.1f', score) FROM partner_pick ORDER BY rank;"));

        // Its account places the five as orders, each sized, under the partner's own tab.
        var orders = await new OrderChangesRun(clock, store.DatabaseFile, store.Root, new SilentPhone()).PickerAsync("GSPC", night, CancellationToken.None, partner: true);
        var summary = OrderChanges.Of(night, night.AddDays(-1), [new IndexOrders("GSPC", "S&P 500", [], [], [], new Dictionary<string, decimal>(StringComparer.Ordinal)) { PickerAccounts = [new PickerAccountOrders(OrderChanges.PartnerWhoOn("S&P 500"), orders, AccountSettings.Example, 100_000m)] }]);
        var placed = summary.Of(OrderChanges.NewOrders);

        Assert.Equal(["A", "B", "C", "D", "E"], placed.Select(line => line.Ticker).Order(StringComparer.Ordinal));
        Assert.All(placed, line => Assert.True(line.Row?.Shares > 0, line.Shown));
        Assert.All(placed, line => Assert.Equal("partner", SinglePageApp.OrderTabOf(line.Who)));
    }

    [Fact]
    public void AZeroSpreadIsWrittenWithNoSign() =>
        Assert.Equal(["0.0000", "+0.0010", "-0.0013"], new[] { -0.00001, 0.001, -0.0013 }.Select(spread => spread.ToString(Worker.Loop.PartnerDesk.SignedSpread, CultureInfo.InvariantCulture)));

    // A live rule's running revision names both gates among what it does, each with the night it began, in the operator's words;
    // an earlier revision, which stopped before either began, names neither.
    [Fact]
    public void ARunningRevisionNamesBothGatesWithTheNightEachBegan()
    {
        var plan = new PlanRowsView("A dip.", "Buys at a limit.", "At its stop.", "At the band above.", "63 trading days.");
        var running = MarkRenderer.PlanBox(plan, null, running: true);

        Assert.Contains("<div class=\"k\">When it places an order</div><div class=\"v\">From 1 Dec, places no order whose stop is under half a typical day from its buy price</div>", running, StringComparison.Ordinal);
        Assert.Contains("<div class=\"k\">At the open</div><div class=\"v\">From 2 Dec, buys nothing that opens at or under its stop</div>", running, StringComparison.Ordinal);
        Assert.DoesNotContain("From 1 Dec", MarkRenderer.PlanBox(plan, null), StringComparison.Ordinal);
        Assert.DoesNotContain("From 2 Dec", MarkRenderer.PlanBox(plan, null), StringComparison.Ordinal);
    }
}
