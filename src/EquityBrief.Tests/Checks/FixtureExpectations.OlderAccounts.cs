using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Returns;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Dips;

using Xunit;

namespace EquityBrief.Tests.Checks;

// An older version's account read off a constructed store, each worked by hand: the last version of a strategy the operator stopped,
// what its stop sold told apart from what its own plan sold before; a version between two others under one name, holding what its own
// settings placed and nothing of theirs; and the AI stock picker's fixed 5, its order still waiting as it stopped told apart from the
// one its range had ended. With them, what the settings of six versions say that no other version's do, a version still running though
// the change that ends it is dated, and one that went back to settings it ran before.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public partial class FixtureExpectations
{
    // What each of these accounts starts with: a tenth of it in a stock at most, and 1% of it lost at a trade's stop.
    static readonly AccountSettings OlderStart = new(100_000m, 1m, 0.1m);

    static async Task<T> WithNothingLeftOut<T>(Func<Task<T>> read)
    {
        using var stopped = StoppedStrategies.Use([]);
        using var replaced = RunningSettings.Use([]);

        return await read();
    }

    static (string Ticker, long Shares, bool Open, bool ByItsEnd)[] HeldBy(OlderAccount account) =>
        [.. account.Trades.Select(trade => (trade.Stated.Trade.Ticker, trade.Stated.Shares, trade.Stated.Open, trade.ByItsEnd)).OrderBy(trade => trade.Ticker, StringComparer.Ordinal)];

    // Every price of a stock on one session.
    static string FlatBar(string ticker, string session, decimal open, decimal? close = null, decimal? low = null) => RowOf(
        "bar",
        ("ticker", ticker), ("session_date", session), ("open", AtTwo(open)), ("high", AtTwo(Math.Max(open, close ?? open))), ("low", AtTwo(low ?? Math.Min(open, close ?? open))), ("close", AtTwo(close ?? open)),
        ("volume", 1000000), ("source", "constructed"), ("observed_at", session + "T22:00:00Z"), ("raw_close", AtTwo(close ?? open)));

    // The S&P 400's dip, registered on Sunday 27 September and stopped the Sunday after. Each of its three buys at $119.00 is 83 shares,
    // a tenth of the $100,000 at the $119.52 it was picked at. DN sold at the $121.00 it opened at on Monday 5 October and DE at the $117.00
    // of the 6th, the first price stored for it since, both by the stop; DH had fallen under its own stop before, and sold at the $109.84 of
    // 2 October. That is $2.00 made, $2.00 lost and $9.16 lost a share, $760.28 lost before what the three cost to trade. DA, picked on the
    // Friday, was waiting to buy as it stopped.
    [Fact]
    public async Task TheLastVersionOfAStoppedStrategySaysWhatItsStopSoldAndWhatItsOwnPlanDid()
    {
        var (store, _) = await DipsHeldAtTheirStop();

        using (store)
        {
            foreach (var trigger in TextRows(store, "SELECT name FROM sqlite_master WHERE type = 'trigger' AND tbl_name = 'candidate_register';"))
            {
                store.Execute($"DROP TRIGGER {trigger};");
            }

            store.Execute("UPDATE candidate_register SET registered_at = '2026-09-27T18:00:00Z' WHERE event = 'registered';");
            StoreSession(store, "DN", "2026-10-05", 121.00m, 121.50m);
            StoreSession(store, "DF", "2026-10-05", 118.00m, 117.00m);
            StoreSession(store, "DA", "2026-10-05", 112.00m, 113.00m);
            StoreSession(store, "DH", "2026-10-05", 100.00m, 101.00m);
            Assert.Null((await new DipClosing(AtTheNightOf(5), store.DatabaseFile).RunAsync("monday")).Fault);
            StoreSession(store, "DE", "2026-10-06", 117.00m, 116.00m);
            Assert.Null((await new DipClosing(AtTheNightOf(6), store.DatabaseFile).RunAsync("tuesday")).Fault);

            var reads = new PaperReads(store.DatabaseFile);
            var (version, account) = await WithNothingLeftOut(async () =>
            {
                var last = OlderVersions.Of(await reads.RegisteredCandidatesAsync(), "MID", DipRule.Name, new DateTimeOffset(2026, 10, 7, 12, 0, 0, TimeSpan.Zero))[0];

                return (last, await OlderVersions.AccountAsync(reads, last, OlderStart, new DateOnly(2026, 10, 6)));
            });

            Assert.Equal((new DateOnly(2026, 9, 28), new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 4), new DateOnly(2026, 10, 5)), (version.From, version.Until, version.Stopped, version.ClosedAt));
            Assert.Equal([("DE", 83, false, true), ("DH", 83, false, false), ("DN", 83, false, true)], HeldBy(account));
            Assert.Equal(new DateOnly(2026, 10, 6), account.Through);

            // Each sale is read back from a result kept to four places of its risk, so the three come to within a few cents of that.
            var before = account.Trades.Sum(trade => trade.Stated.Shares * (trade.Stated.Trade.Sale!.Value - trade.Stated.Trade.Buy));

            Assert.InRange(before, -760.33m, -760.23m);
            Assert.All(account.Trades, trade => Assert.True(trade.Stated.Trade.RoundTrip > 0m, $"{trade.Stated.Trade.Ticker} cost nothing to trade"));
            Assert.Equal(before - account.Trades.Sum(trade => trade.Stated.Shares * trade.Stated.Trade.RoundTrip!.Value), account.Statement.Made, 6);
            Assert.All(account.Trades, trade => Assert.Equal(trade.ByItsEnd, trade.Why is null));
            Assert.Contains("stop", Assert.Single(account.Trades, trade => !trade.ByItsEnd).Why, StringComparison.Ordinal);
            Assert.Equal(["DA"], account.Cancelled);
            Assert.Equal(0, account.NeverFilled);

            // DH's end moved to its time limit: at the close of its last day under settings stating no order, at the next open under some.
            async Task<bool> AtItsLastClose() => (await WithNothingLeftOut(async () =>
            {
                var last = OlderVersions.Of(await reads.RegisteredCandidatesAsync(), "MID", DipRule.Name, new DateTimeOffset(2026, 10, 7, 12, 0, 0, TimeSpan.Zero))[0];

                return await OlderVersions.AccountAsync(reads, last, OlderStart, new DateOnly(2026, 10, 6));
            })).Trades.Single(trade => trade.Stated.Trade.Ticker == "DH").AtItsLastClose;

            Assert.False(await AtItsLastClose());

            store.Execute("UPDATE dip_trade SET plan = NULL, end_reason = 'limit' WHERE ticker = 'DH';");
            Assert.True(await AtItsLastClose());

            store.Execute($"UPDATE candidate_register SET parameters = '{CandidateEvaluator.Write(PlanHook.ParametersOf(AtALowerPrice))}' WHERE event = 'registered';");
            Assert.False(await AtItsLastClose());
        }
    }

    // The S&P 400's Strong earnings three times over under one name. Its first settings bought 204 DRIB at $49.00 on 5 January and held it
    // as they were replaced on the evening of the 6th, so it sold at the $55.00 the 7th opened at: $1,224 made, less the 6.32 cents a share
    // it cost to trade, $12.90, and their order for DIPB of that same evening was cancelled. Its second, from the 7th, ordered BROB that
    // night at $50.00 and bought it at the $49.00 it opened at on the 8th. Its third took their place that evening. Its Bounce was waiting
    // for PULB as it was replaced, and its Quality held QUAB, sold at the next open.
    [Fact]
    public async Task AVersionBetweenTwoOthersHoldsWhatItsOwnSettingsPlacedAndNothingOfTheirs()
    {
        using var store = await ReplacedOnTheSixth();

        var strong = NewsOrders.Single(order => order.Ticker == "DRIB");

        string OrderedOn(DateOnly night, string ticker, int place) => RowOf(
            "index_rule_trade",
            ("candidate", LiveRuleOf(strong)), ("index_code", strong.Index), ("family", strong.Family), ("ticker", ticker), ("session_date", Day(night)), ("place", place),
            ("entry", "50.00"), ("stop", "47.00"), ("cap", 63), ("risk_moves", 1.5), ("plan", WaitingPlan(20)));

        store.Execute("UPDATE index_rule_trade SET ended_on = NULL, result = NULL WHERE ticker = 'DRIB';\n" + OrderedOn(OrderSecondDay, "DIPB", 2));
        await ReplacedAndWorked(store, closing: true);
        store.Execute(OrderedOn(OrderThirdDay, "BROB", 1));
        TradedEach(store, OrderFourthDay, ticker => ticker == "BROB" ? 49m : NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 55m : 100m);
        await NightWorked(store, OrderFourthDay);
        store.Execute(ReplacedAt(strong, 970, "2027-01-09T02:00:00Z", CandidateEvaluator.Write(PlanHook.ParametersOf(AtALowerPrice))));

        var reads = new PaperReads(store.DatabaseFile);
        var at = new DateTimeOffset(2027, 1, 9, 12, 0, 0, TimeSpan.Zero);

        Task<OlderAccount> Of(string strategy, int number) => WithNothingLeftOut(async () =>
            await OlderVersions.AccountAsync(reads, OlderVersions.Of(await reads.RegisteredCandidatesAsync(), "MID", strategy, at).Single(version => version.Number == number), OlderStart, OrderFourthDay));

        Assert.Equal(["2: 2027-01-07 to 2027-01-08", "1: 2026-11-16 to 2027-01-06"], await WithNothingLeftOut(async () => Ran(OlderVersions.Of(await reads.RegisteredCandidatesAsync(), "MID", DriftRule.Name, at))));

        var (first, second) = (await Of(DriftRule.Name, 1), await Of(DriftRule.Name, 2));

        Assert.Equal([("DRIB", 204, false, true)], HeldBy(first));
        Assert.Equal((OrderThirdDay, 1_211m), (first.Through, decimal.Round(first.Statement.Made)));
        Assert.Equal([("BROB", 204, true, false)], HeldBy(second));
        Assert.Equal(OrderFourthDay, second.Through);
        Assert.Equal(["DIPB"], first.Cancelled);
        Assert.Empty(second.Cancelled);

        var bounce = await Of(SetupFamilies.Pullback, 1);

        Assert.Empty(bounce.Trades);
        Assert.Equal(["PULB"], bounce.Cancelled);
        Assert.Equal(0, bounce.NeverFilled);

        // Sold because its version was replaced and by no exit of its own.
        // Its second version by then, the change of 1 December to buying in a range counted as one.
        Assert.Empty((await Of(QualityRule.Name, 1)).Trades);

        var quality = Assert.Single((await Of(QualityRule.Name, 2)).Trades);

        Assert.Equal(("QUAB", OrderThirdDay, true, (string?)null), (quality.Stated.Trade.Ticker, quality.Stated.Trade.Ended, quality.ByItsEnd, quality.Why));
    }

    // The S&P 500's Breakout replaced on the evening of the 5th, holding BROA from $49.00 with a stop at $47.00 and no plan stored. The
    // rule's own row of it was closed at the $53.00 of the 7th and the page's list measures the pick still: sold on the 7th, $4.00 made on
    // each of 204 shares less the $13 a round trip in them costs. Where the list ended it under its stop on the 6th, at $46.00, it
    // had sold already and keeps that; where the list ended it on the 8th, it was sold by then. An idea that bought the same stock the
    // same night, closed at $52.00 on the 6th, says nothing of the rule's.
    [Fact]
    public async Task ATradeTheListMeasuresPastItsVersionsEndWasSoldAsThatVersionWasReplaced()
    {
        using var store = await OlderTradesHeld();

        store.Execute(string.Join("\n",
            "UPDATE family_trade SET plan = NULL WHERE ticker = 'BROA';",
            RowOf("forward_return", ("ticker", "BROA"), ("session_date", Day(OrderPickNight)), ("horizon", BreakoutRule.Horizon)),
            RowOf(
                "trade_fill",
                ("source", "forward_return"), ("index_code", "GSPC"), ("owner", BreakoutRule.Horizon), ("ticker", "BROA"), ("session_date", Day(OrderPickNight)), ("filled_on", Day(OrderReadDay)), ("fill", "49"),
                ("filled_at", "2027-01-06T00:00:00Z")),
            RowOf(
                "family_trade",
                ("candidate", "an idea on the S&P 500"), ("ticker", "BROA"), ("session_date", Day(OrderPickNight)), ("family", BreakoutRule.Name), ("place", 0), ("entry", "50.00"), ("stop", "47.00"), ("cap", 63),
                ("risk_moves", 1.5), ("ended_on", Day(OrderReadDay))),
            RowOf(
                "trade_fill",
                ("source", "family_trade"), ("index_code", "GSPC"), ("owner", "an idea on the S&P 500"), ("ticker", "BROA"), ("session_date", Day(OrderPickNight)), ("filled_on", Day(OrderReadDay)), ("fill", "49"),
                ("sold_on", Day(OrderSecondDay)), ("sale", "52"), ("result", 1.0), ("reason", ClosedForIt), ("filled_at", "2027-01-07T00:00:00Z"))));
        OpenedOnTheSeventh(store);
        await ClosedOn(store, OrderThirdDay);
        OpenedAt(store, OrderFourthDay);

        var reads = new PaperReads(store.DatabaseFile);

        void ListEndedIt(DateOnly on, string sale, double made) => store.Execute(string.Join("\n",
            FormattableString.Invariant($"UPDATE forward_return SET outcome = '{ForwardReturnSeries.Loss}', resolved_on = '{Day(on)}', return_pct = {made}, planned_risk = 6.0 WHERE ticker = 'BROA' AND horizon = '{BreakoutRule.Horizon}';"),
            $"UPDATE trade_fill SET sold_on = '{Day(on)}', sale = '{sale}' WHERE source = 'forward_return' AND ticker = 'BROA';"));

        async Task<(DateOnly? Ended, decimal? Sale, bool Open, bool ByItsEnd, long Shares, decimal Made, DateOnly Through)> Broa()
        {
            var account = await WithNothingLeftOut(async () => await OlderVersions.AccountAsync(
                reads,
                OlderVersions.Of(await reads.RegisteredCandidatesAsync(), "GSPC", BreakoutRule.Name, new DateTimeOffset(2027, 1, 9, 12, 0, 0, TimeSpan.Zero)).Single(version => version.Number == 1),
                OlderStart,
                OrderFourthDay));
            var (stated, byItsEnd) = Assert.Single(account.Trades) is var one ? (one.Stated, one.ByItsEnd) : default;

            return (stated.Trade.Ended, stated.Trade.Sale is { } sold ? decimal.Round(sold, 2) : null, stated.Open, byItsEnd, stated.Shares, decimal.Round(account.Statement.Made), account.Through);
        }

        Assert.Equal((OrderThirdDay, 53m, false, true, 204, 803m, OrderThirdDay), await Broa());

        ListEndedIt(OrderSecondDay, "46", -6.1);
        Assert.Equal((OrderSecondDay, 46m, false, false, 204, -625m, OrderSecondDay), await Broa());

        ListEndedIt(OrderFourthDay, "45", -8.2);
        Assert.Equal((OrderThirdDay, 53m, false, true, 204, 803m, OrderThirdDay), await Broa());

        // Closed with its version on another night's pick of the stock, or ended by its own plan, the rule's row moves the list's trade nowhere.
        var (rule, asTheListEndedIt) = (LiveRuleOf(NewsOrders.Single(order => order.Ticker == "BROA")), (OrderFourthDay, 45m, false, false, 204L, -829m, OrderFourthDay));

        void PickedOn(DateOnly from, DateOnly to) => store.Execute(
            $"UPDATE family_trade SET session_date = '{Day(to)}' WHERE candidate = '{rule}' AND ticker = 'BROA' AND session_date = '{Day(from)}';\n"
            + $"UPDATE trade_fill SET session_date = '{Day(to)}' WHERE source = 'family_trade' AND owner = '{rule}' AND ticker = 'BROA' AND session_date = '{Day(from)}';");

        PickedOn(OrderPickNight, OrderReadNight);
        Assert.Equal(asTheListEndedIt, await Broa());

        PickedOn(OrderReadNight, OrderPickNight);
        store.Execute($"UPDATE trade_fill SET reason = NULL WHERE source = 'family_trade' AND owner = '{rule}' AND ticker = 'BROA';");
        Assert.Equal(asTheListEndedIt, await Broa());
    }

    // The AI stock picker's fixed 5 on the S&P 500 with three picks of the night of 30 December, each from $100.00. KEPT opened at $100.00
    // on the 31st, so 100 were bought, and sold at the $103.00 the 4th opened at: $300. WAIT opened at $110.00, over its range, and was
    // still waiting on the 4th, when it opened at $99.00 inside it. FELL opened at $90.00, under its range, and was over that morning. The
    // fund went from $500 on the 30th to $505 on the 4th, $1,000, and to $600 the day after, which is no day of the account's.
    [Fact]
    public async Task TheFixedFiveStopsAtTheOpenItClosedOnAndItsFundIsCountedNoFurther()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(string.Join("\n",
        [
            "INSERT INTO judge_pin (id, reading_pin_id, model, file, sha256, size, modified, context, prompt_version, written_at) VALUES "
                + $"(1, 1, 'm', 'f', 's', 1, '2026-11-01T00:00:00Z', 8192, '{JudgePrompt.Version}', '2026-12-01T01:00:00Z');",
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES "
                + "('pick-30', '2026-12-30', 'v', 1, 1, 'picked', '2026-12-31T01:00:00Z', '2026-12-31T01:10:00Z', 3, 3, 2, 0, '', 'GSPC', 'running');",
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields, in_quarter) VALUES "
                + string.Join(", ", new[] { "KEPT", "WAIT", "FELL" }.Select((ticker, at) => FormattableString.Invariant($"('2026-12-30', {at + 1}, 'pick-30', 'GSPC', '{ticker}', '1 week', '{JudgeMenu.Whole}', 'Rising estimates.', '100', 2.0, '98', '104', NULL, NULL, 1)"))) + ";",
            .. new[] { "KEPT", "WAIT", "FELL" }.Select(ticker => FlatBar(ticker, "2026-12-30", 100m)),
            FlatBar("KEPT", "2026-12-31", 100m, 101m), FlatBar("WAIT", "2026-12-31", 110m), FlatBar("FELL", "2026-12-31", 90m),
            FlatBar("KEPT", "2027-01-04", 103m), FlatBar("WAIT", "2027-01-04", 99m), FlatBar("FELL", "2027-01-04", 90m),
            FlatBar("KEPT", "2027-01-05", 110m), FlatBar("WAIT", "2027-01-05", 99m), FlatBar("FELL", "2027-01-05", 90m),
            FundBarOf("SPY", new(2026, 12, 30), 500m), FundBarOf("SPY", new(2026, 12, 31), 500m), FundBarOf("SPY", new(2027, 1, 4), 505m), FundBarOf("SPY", new(2027, 1, 5), 600m),
        ]));

        var account = await OlderVersions.FixedFiveAsync(new PaperReads(store.DatabaseFile), "GSPC", OlderStart, new DateOnly(2027, 1, 5));

        Assert.NotNull(account);
        Assert.Equal((new DateOnly(2026, 12, 30), new DateOnly(2026, 12, 31), new DateOnly(2026, 12, 29), new DateOnly(2027, 1, 4)), (account.Version.From, account.Version.Until, account.Version.Stopped, account.Version.ClosedAt));
        Assert.Equal("You stopped it because its trades were the same as the AI stock picker's own, and not because it lost money.", account.Version.Story?.WhyStopped);
        Assert.Equal([("KEPT", 100, false, true)], HeldBy(account));
        Assert.Equal((new DateOnly(2027, 1, 4), 300m, 1_000m), (account.Through, account.Statement.Made, account.FundMade));
        Assert.Equal(["WAIT"], account.Cancelled);
        Assert.Equal(1, account.NeverFilled);
        Assert.Null(await OlderVersions.FixedFiveAsync(new PaperReads(store.DatabaseFile), "MID", OlderStart, new DateOnly(2027, 1, 5)));
    }

    // Fundamentals on the S&P 400 sells at the next open for what it picks from the night of 31 December, a change dated before it came. On
    // the 30th the version from 1 December is the one it runs and no older one, and a day on it is the newest of them.
    [Fact]
    public void AVersionStillRunningIsNoOlderOneThoughTheChangeThatEndsItIsDated()
    {
        var register = RegisterOfTheOlder();
        var (before, since) = (OlderVersions.Of(register, "MID", ImprovingRule.Name, OlderReadAt.AddDays(-1)), OlderVersions.Of(register, "MID", ImprovingRule.Name, OlderReadAt));

        Assert.Equal(before.Count + 1, since.Count);
        Assert.Equal(Ran(before), Ran(since.Skip(1)));
        Assert.EndsWith(": 2026-12-01 to 2026-12-30", Ran(since)[0], StringComparison.Ordinal);
        Assert.Equal("It sells at the next open.", since[0].Changed!.After);
    }

    // Six things a version's settings say because its registration stated them, and the version beside it, whose own did not, does not.
    [Fact]
    public void WhatOneVersionAloneDidStandsInItsSettingsAndInNoOthers()
    {
        var register = RegisterOfTheOlder();

        string Line(string index, string strategy, Func<OlderVersion, bool> which, string label) =>
            OlderVersionScreen.Settings(OlderVersions.Of(register, index, strategy, OlderReadAt).Single(which), 1m).Single(line => line.Label == label).Words;

        static Func<OlderVersion, bool> Number(int number) => version => version.Number == number;

        const string Bought = "How it bought";
        const string LookedFor = "What it looked for";
        const string AtALoss = "When it sold at a loss";
        const string TookProfit = "When it took profit";
        const string Breakouts = " It also bought a stock that broke out over its recent prices.";
        const string LowerClose = "At the open after the stock's first lower close.";

        // The S&P 500's Bounce stated a breakout's volume until its fourth registration, on 30 September.
        Assert.EndsWith(Breakouts, Line("GSPC", SetupFamilies.Pullback, Number(1), LookedFor), StringComparison.Ordinal);
        Assert.DoesNotContain(Breakouts, Line("GSPC", SetupFamilies.Pullback, version => version.From <= new DateOnly(2026, 10, 2) && version.Until >= new DateOnly(2026, 10, 2), LookedFor), StringComparison.Ordinal);

        // The S&P 500's Quality ordered its stocks by a learned score from 10 to 13 November alone.
        Assert.EndsWith(" " + PlainChanges.LearnedOrder, Line("GSPC", QualityRule.Name, version => version.From == new DateOnly(2026, 11, 10), LookedFor), StringComparison.Ordinal);
        Assert.DoesNotContain(PlainChanges.LearnedOrder, Line("GSPC", QualityRule.Name, Number(1), LookedFor), StringComparison.Ordinal);

        // The S&P 400's Fundamentals asked for a good sign until 2 November.
        Assert.EndsWith(" " + PlainChanges.NeededASign, Line("MID", ImprovingRule.Name, Number(1), LookedFor), StringComparison.Ordinal);
        Assert.DoesNotContain(PlainChanges.NeededASign, Line("MID", ImprovingRule.Name, Number(2), LookedFor), StringComparison.Ordinal);

        // The S&P 400's Strong earnings waited for a lower close from its second version until it stated a plan in its third.
        Assert.Equal(LowerClose, Line("MID", DriftRule.Name, Number(2), Bought));
        Assert.NotEqual(LowerClose, Line("MID", DriftRule.Name, Number(1), Bought));
        Assert.NotEqual(LowerClose, Line("MID", DriftRule.Name, Number(3), Bought));

        // The S&P 400's Breakout stated a stop of 3 typical moves and no plan until 10 November.
        Assert.Equal("At the next open after a close 3 typical daily moves under the highest close since it bought.", Line("MID", BreakoutRule.Name, Number(1), AtALoss));
        Assert.Equal("It had no price to take profit at.", Line("MID", BreakoutRule.Name, Number(1), TookProfit));
        Assert.DoesNotContain("the highest close since it bought", Line("MID", BreakoutRule.Name, Number(2), AtALoss), StringComparison.Ordinal);

        // The S&P 500's Short-term dip sold at the close of its tenth day until its settings stated an order of its own, which sells at the
        // open after it as every strategy's does.
        Assert.Equal(
            ("Otherwise it sold at the close of day 10 after the buy.", "Otherwise it sold after 10 trading days."),
            (Line("GSPC", DipRule.Name, Number(2), "Time limit"), Line("GSPC", DipRule.Name, Number(4), "Time limit")));
        Assert.Equal(
            [true, false, false],
            new[] { (DipRule.Name, 2), (DipRule.Name, 4), (DriftRule.Name, 1) }.Select(one => OlderVersions.Of(register, "GSPC", one.Item1, OlderReadAt).Single(Number(one.Item2)).LimitSoldAtTheClose));

        // The S&P 400's Sector heavyweights had no stop until each monthly strategy was given one of its own.
        var heavyweights = OlderVersions.Of(register, "MID", HeavyweightRule.Name, OlderReadAt);

        Assert.Equal(("It had no stop.", "It had no price to take profit at."), (Line("MID", HeavyweightRule.Name, Number(1), AtALoss), Line("MID", HeavyweightRule.Name, Number(1), TookProfit)));
        Assert.All(heavyweights.Where(version => version.From >= new DateOnly(2026, 12, 1)), version => Assert.NotEqual("It had no stop.", OlderVersionScreen.Settings(version, 1m).Single(line => line.Label == AtALoss).Words));
    }

    // A version stating the settings of one before it, on a day no line is written of, went back to them, and says which; one stating new
    // settings on such a day says nothing until its line is written.
    [Fact]
    public void AVersionThatWentBackToEarlierSettingsSaysWhichAndOneWithNoLineSaysNothing()
    {
        static CandidateRow Row(long id, int day, string parameters) =>
            new(id, "the live breakout rule", BreakoutRule.Name, CandidateFamily.Registered, null, new DateTimeOffset(2027, 3, day, 12, 0, 0, TimeSpan.Zero), parameters);

        var revisions = PaperBooks.RevisionsOf([Row(1, 1, "{\"volumeMultiple\": 1.5}"), Row(2, 8, "{\"volumeMultiple\": 2}"), Row(3, 15, "{\"volumeMultiple\": 1.5}"), Row(4, 22, "{\"volumeMultiple\": 2.5}")]);
        var back = PlainChanges.Of(BreakoutRule.Name, revisions[2], revisions);

        Assert.Equal(4, revisions.Count);
        Assert.Equal(
            ("It ran the settings of revision 2.", "It runs the settings of revision 1 again.", "You asked to go back to them."),
            back is null ? default : (back.Before, back.After, back.Why));
        Assert.Null(PlainChanges.Of(BreakoutRule.Name, revisions[1], revisions));
        Assert.Null(PlainChanges.Of(BreakoutRule.Name, revisions[3], revisions));
    }
}
