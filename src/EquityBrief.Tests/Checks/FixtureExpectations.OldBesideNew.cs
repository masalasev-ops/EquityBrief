using System.Text.Json;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the nights after a plan is put live, over the constructed S&P 400. The version replaced holds one stock and
// waits on another, and the new one picks both the same night, buys them with its own $100,000 and holds nothing the old one bought; the
// old one's list, orders and sales are what they would have been with no change, its waiting order let go under the rule's own words.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
public partial class FixtureExpectations
{
    const string OldBreakout = "the live S&P 400 breakout rule, bought under its close";

    // The two versions a change on Friday 2 October makes of it.
    const string NewBreakout = OldBreakout + ", from 2026-10-02";

    const string BesideBreakout = "the S&P 400 breakout rule, bought under its close, as revision 1 ran";

    static readonly PlanCombination UnderItsClose = new(PlanPoints.DistanceEntry(1.5), 10, PlanPoints.TypicalStop(3), PlanPoints.RuleSale);

    static readonly PlanCombination AtTheNextOpen = new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.TypicalStop(3), PlanPoints.RuleSale) { Range = new RangeWidths(0.5, 2) };

    // The breakout's live rule on the S&P 400 from Monday 21 September, buying 1.5 typical days under the close. It bought IE at $99.60
    // on the 25th and waits for MV at $97.00 from the night of the 28th.
    static async Task<TemporaryStore> OldVersionHoldingTwo()
    {
        var store = FrozenIndexStore(1.01);
        var breakout = IndexEvaluator("breakout-400");

        store.Execute(Laid(
            "candidate_register",
            ("id", 1), ("candidate", OldBreakout), ("rule", "the breakout rule"), ("test", "its record"), ("evaluator", breakout.Name),
            ("parameters", CandidateEvaluator.Write(Moved(IndexRules.Provisional(breakout), [.. PlanHook.ParametersOf(UnderItsClose).Select(pair => (pair.Key, pair.Value))]))),
            ("evaluator_version", breakout.Version), ("event", CandidateFamily.Registered), ("registered_at", "2026-09-21T20:00:00Z")));

        foreach (var (ticker, session, level, stop) in new[] { ("IE", "2026-09-24", 99.6, 96.6), ("MV", "2026-09-28", 97.0, 94.0) })
        {
            store.Execute(Laid(
                "index_rule_trade",
                ("candidate", OldBreakout), ("index_code", "MID"), ("family", "breakout"), ("ticker", ticker), ("session_date", session), ("place", 1), ("entry", "100"), ("stop", "96"), ("trail", "3"), ("cap", 63),
                ("plan", new PlanOrder(UnderItsClose.Words, UnderItsClose.Entry, level, 10, PlanPoints.TypicalStop(3), stop, null, 1, null, [], 3, null, 63).Json())));
        }

        await new TradeFiller(FixedClock.At(new DateTimeOffset(2026, 10, 1, 23, 50, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile).RunAsync("fills-before");

        return store;
    }

    // The change made on Friday at 4 pm in New York, before the night.
    static async Task BoughtAtTheOpenFromFriday(TemporaryStore store)
    {
        var (code, said) = await RegisterVerbAt(store, FreezeAt, RegisterVerb.ReplaceLive, OldBreakout, "--combination", AtTheNextOpen.Words, "--evidence", "the operator's word");

        Assert.True(code == 0, said);
    }

    // A night of the S&P 400 as the night works it: its families' lists and trades, then the fills.
    static async Task IndexNightWorked(TemporaryStore store, DateOnly night)
    {
        var at = new DateTimeOffset(night.ToDateTime(new TimeOnly(23, 40)), TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        var register = await new CandidateRegistrar(clock, store.DatabaseFile).RowsAsync();

        await new IndexFamilies(clock, store.DatabaseFile).RunAsync("night-" + Day(night), default, register, at);
        await new TradeFiller(FixedClock.At(at.AddMinutes(10), SessionZones.UnitedStates), store.DatabaseFile).RunAsync("fills-" + Day(night));
    }

    // A day's prices: every stock opens and closes at $102.20 and PN at $8.50, but those given their own.
    static void PricesOn(TemporaryStore store, string session, params (string Ticker, decimal Open, decimal Close)[] others)
    {
        foreach (var ticker in new[] { "IA", "IB", "IC", "ID", "IE", "MV", "PN", "FL", "PR", "NH" })
        {
            var (_, open, close) = others.Where(other => other.Ticker == ticker).Append((ticker, ticker == "PN" ? 8.5m : 102.2m, ticker == "PN" ? 8.5m : 102.2m)).First();

            store.Execute(RowOf(
                "bar",
                ("ticker", ticker), ("session_date", session), ("open", AtTwo(open)), ("high", AtTwo(Math.Max(open, close) + 0.2m)), ("low", AtTwo(Math.Min(close, open - 0.1m))), ("close", AtTwo(close)),
                ("volume", 1000000), ("source", "constructed"), ("observed_at", session + "T21:00:00Z"), ("raw_close", AtTwo(close))));
        }
    }

    // Monday's: IE falls to $90.00, under both versions' stops, so each sells it at Tuesday's open.
    static void MondaysPrices(TemporaryStore store) => PricesOn(store, "2026-10-05", ("IE", 102.2m, 90m));

    static IReadOnlyList<string> ListOn(TemporaryStore store, string candidate, string night) =>
        TextRows(store, $"SELECT ticker FROM index_rule_trade WHERE candidate = '{candidate}' AND session_date = '{night}' ORDER BY place;");

    // The rules that listed a stock, less the one the night keeps unregistered in the background at the settings its search ended on.
    static IReadOnlyList<string> ListedUnder(TemporaryStore store, string where) =>
        TextRows(store, $"SELECT DISTINCT candidate FROM index_rule_trade WHERE {where} AND candidate NOT LIKE '{FamilyRecords.BackgroundPrefix}%' ORDER BY candidate;");

    [Fact]
    public async Task ANewVersionBuysTheStocksTheOldOneHoldsAndWaitsOnWithItsOwnMoneyAndTheOldOneRunsOnAsItWould()
    {
        var (friday, monday, tuesday) = (new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 6));
        using var store = await OldVersionHoldingTwo();
        using var unchanged = await OldVersionHoldingTwo();

        Assert.Equal(["IE|2026-09-25|99.6"], Query(store, $"SELECT ticker, filled_on, fill FROM trade_fill WHERE owner = '{OldBreakout}';"));

        await BoughtAtTheOpenFromFriday(store);
        await IndexNightWorked(store, friday);
        await IndexNightWorked(unchanged, friday);

        // Seven stocks pass. With no change the rule leaves IE and MV out, which it holds and waits on, and lists the next five. The new
        // version lists those two first; the old one lists what it would have, each order the same to the last figure; and nothing
        // more is listed under the words the rule had.
        Assert.Equal(["PN", "IA", "IC", "ID", "IB"], ListOn(unchanged, OldBreakout, "2026-10-02"));
        Assert.Equal(["IE", "MV", "PN", "IA", "IC"], ListOn(store, NewBreakout, "2026-10-02"));
        Assert.Equal(["PN", "IA", "IC", "ID", "IB"], ListOn(store, BesideBreakout, "2026-10-02"));
        Assert.Empty(ListOn(store, OldBreakout, "2026-10-02"));
        Assert.Equal(Under(unchanged, "index_rule_trade", "candidate", OldBreakout), Under(store, "index_rule_trade", "candidate", BesideBreakout));

        // Every order of the new version buys at the next open in the range, and none waits for a lower price.
        Assert.All(TextRows(store, $"SELECT plan FROM index_rule_trade WHERE candidate = '{NewBreakout}';"), plan =>
        {
            var order = PlanOrder.FromJson(plan)!;

            Assert.Null(order.Level);
            Assert.NotNull(order.Range);
            Assert.Equal(PlanPoints.NextOpen, order.Entry);
        });

        // MV's order, which the rule placed under its own words, is let go that night as any replaced revision's is; the copy of it goes
        // on waiting, and IE's holding stands under both.
        Assert.Equal(["IE|99.6|null", $"MV|null|{PlanOrderWords.Replaced(friday)}"], Query(store, $"SELECT ticker, fill, reason FROM trade_fill WHERE owner = '{OldBreakout}' ORDER BY ticker;"));
        Assert.Equal(["IE|99.6|null"], Query(store, $"SELECT ticker, fill, reason FROM trade_fill WHERE owner = '{BesideBreakout}' ORDER BY ticker;"));

        MondaysPrices(store);
        MondaysPrices(unchanged);
        await IndexNightWorked(store, monday);
        await IndexNightWorked(unchanged, monday);

        // On Monday the new version buys its five at the open, IE and MV among them.
        Assert.Equal(["IA|102.2", "IC|102.2", "IE|102.2", "MV|102.2", "PN|8.5"], Query(store, $"SELECT ticker, fill FROM trade_fill WHERE owner = '{NewBreakout}' AND filled_on = '2026-10-05' ORDER BY ticker;"));

        foreach (var traded in new[] { store, unchanged })
        {
            PricesOn(traded, "2026-10-06", ("IE", 90.5m, 91m));
            await IndexNightWorked(traded, tuesday);
        }

        // IE closed under both stops on Monday and is sold at Tuesday's open: by the new version, by the old one, and under the rule's own
        // words, whose trade and the old version's are one trade kept twice and end alike.
        Assert.Equal([BesideBreakout, OldBreakout, NewBreakout], ListedUnder(store, "ticker = 'IE' AND ended_on = '2026-10-05'"));
        Assert.Equal([BesideBreakout, OldBreakout, NewBreakout], ListedUnder(store, "ticker = 'IE'"));
        Assert.Equal(["90.5", "90.5", "90.5"], Query(store, "SELECT sale FROM trade_fill WHERE ticker = 'IE' AND sold_on = '2026-10-06' AND source = 'index_rule_trade';"));
        Assert.Equal(Under(unchanged, "index_rule_trade", "candidate", OldBreakout), Under(store, "index_rule_trade", "candidate", BesideBreakout));
        Assert.Equal(
            Query(unchanged, $"SELECT ticker, session_date, filled_on, fill, result, reason, sold_on, sale FROM trade_fill WHERE owner = '{OldBreakout}' ORDER BY ticker;"),
            Query(store, $"SELECT ticker, session_date, filled_on, fill, result, reason, sold_on, sale FROM trade_fill WHERE owner = '{BesideBreakout}' ORDER BY ticker;"));
        Assert.Equal(Query(store, $"SELECT session_date, result, cost FROM index_rule_trade WHERE ticker = 'IE' AND candidate = '{OldBreakout}';"), Query(store, $"SELECT session_date, result, cost FROM index_rule_trade WHERE ticker = 'IE' AND candidate = '{BesideBreakout}';"));

        // Two accounts of $100,000. The new one starts on the change's own night and takes all five, a tenth of its money each at the
        // night's close, as an account sized a buy before December: 98 shares at $102.00 and 1,176 at $8.50. The old one goes on from
        // 21 September with the 100 shares of IE it bought, its own MV order still waiting. Neither passes a pick over for the other's,
        // and each sells its own shares of IE.
        var worked = await PaperWork.WorkAsync(new PaperReads(store.DatabaseFile), "MID", "S&P 400", false, tuesday, AccountSettings.Example);
        var (now, then) = (worked.Views.Single(view => view.Family == "breakout" && view.Standing == PaperAccountView.Live), worked.Views.Single(view => view.Family == "breakout" && view.Standing == PaperAccountView.Beside));

        static string[] Taken(PaperAccountView view) =>
        [
            .. view.Walk!.Trades.Select(one =>
                FormattableString.Invariant($"{one.Trade.Ticker} {one.Shares} {one.Skipped ?? "bought"} {AtTwo(one.Trade.Buy)}")
                + (one.Trade is { Ended: { } on, Sale: { } sale } ? $", sold {AtTwo(sale)} on {Day(on)}" : string.Empty)),
        ];

        Assert.Equal((NewBreakout, friday, 100_000m), (now.Words, now.Since, now.Walk!.Values[0].Value));
        Assert.Equal(["IE 98 bought 102.20, sold 90.50 on 2026-10-06", "MV 98 bought 102.20", "PN 1176 bought 8.50", "IA 98 bought 102.20", "IC 98 bought 102.20"], Taken(now));
        Assert.Equal((4, 1), (now.Open, now.Closed));
        Assert.Equal((BesideBreakout, new DateOnly(2026, 9, 21), 100_000m), (then.Words, then.Since, then.Walk!.Values[0].Value));
        Assert.Equal(["IE 100 bought 99.60, sold 90.50 on 2026-10-06"], Taken(then));
        Assert.Equal((0, 1), (then.Open, then.Closed));
        Assert.Equal(new ReplacedRule(BesideBreakout, 1, new DateOnly(2026, 9, 21), friday), then.Replaced);
        Assert.Equal("Revision 1, replaced on 2 Oct 2026", then.Name);

        // The old version's account is the one the rule's would have been with no change, to the cent on every day.
        var alone = (await PaperWork.WorkAsync(new PaperReads(unchanged.DatabaseFile), "MID", "S&P 400", false, tuesday, AccountSettings.Example)).Views.Single(view => view.Family == "breakout" && view.Standing == PaperAccountView.Live);

        Assert.Equal(alone.Walk!.Values, then.Walk.Values);
        Assert.Equal(Taken(alone), Taken(then));
        Assert.Equal((alone.Walk.Cash, alone.Open, alone.Closed), (then.Walk.Cash, then.Open, then.Closed));
        Assert.Equal(2, worked.Views.Count(view => view.Family == "breakout"));
    }

    // Put back before a night has run it, the rule lists on that night exactly what it lists with no change made.
    [Fact]
    public async Task ARuleTakenBackBeforeTheNightListsWhatItWouldHaveHadNothingChanged()
    {
        var friday = new DateOnly(2026, 10, 2);
        using var store = await OldVersionHoldingTwo();
        using var unchanged = await OldVersionHoldingTwo();

        await BoughtAtTheOpenFromFriday(store);
        Assert.Equal(0, (await RegisterVerbAt(store, FreezeAt.AddMinutes(5), RegisterVerb.GoBack, NewBreakout, "--evidence", "the operator's word")).Code);

        await IndexNightWorked(store, friday);
        await IndexNightWorked(unchanged, friday);

        Assert.Equal(Under(unchanged, "index_rule_trade", "candidate", OldBreakout), Under(store, "index_rule_trade", "candidate", OldBreakout));
        Assert.Equal(Query(unchanged, $"SELECT ticker, filled_on, fill, reason FROM trade_fill WHERE owner = '{OldBreakout}' ORDER BY ticker;"), Query(store, $"SELECT ticker, filled_on, fill, reason FROM trade_fill WHERE owner = '{OldBreakout}' ORDER BY ticker;"));
        Assert.Equal([OldBreakout], ListedUnder(store, "session_date = '2026-10-02'"));

        var worked = await PaperWork.WorkAsync(new PaperReads(store.DatabaseFile), "MID", "S&P 400", false, friday, AccountSettings.Example);
        var alone = await PaperWork.WorkAsync(new PaperReads(unchanged.DatabaseFile), "MID", "S&P 400", false, friday, AccountSettings.Example);

        static string[] Said(PaperWorked worked) => [.. worked.Views.Select(view => FormattableString.Invariant($"{view.Family} {view.Standing} {view.Words} {view.Since} {view.Open} {view.Closed} {string.Join(' ', view.Walk?.Values ?? [])}"))];

        Assert.Equal(Said(alone), Said(worked));
    }

    // An idea that waited for a slot beside the version replaced goes on being followed off that version's orders, those it lists under
    // its paper name since the change among them. With no change the idea registers at once, its family having room; after it the idea
    // takes no slot, since the rule it was to stand beside runs no more; and with the version replaced retired nothing follows it.
    [Fact]
    public async Task AnIdeaWaitingBesideTheVersionReplacedIsFollowedOffItsOrdersAndTakesNoSlot()
    {
        using var store = await OldVersionHoldingTwo();
        using var unchanged = await OldVersionHoldingTwo();
        var idea = CandidateRegistrar.VariantOf(OldBreakout, CandidateRegistrar.BackgroundWords(FloorAtTwo));

        void Waits(TemporaryStore waiting, int id, string candidate) => waiting.Execute(Laid(
            "waiting_variant",
            ("id", id), ("candidate", candidate), ("live", OldBreakout), ("evaluator", "breakout-400"), ("moves", JsonSerializer.Serialize(FloorAtTwo)), ("walked_from", "2026-09-21"),
            ("entered_at", "2026-09-21T21:00:00Z"), ("evidence", "the operator's word"), ("run_id", FormattableString.Invariant($"entered-{id}"))));

        static Task<string> FollowedAt(TemporaryStore waiting, DateTimeOffset at) =>
            new WaitingVariants(FixedClock.At(at, SessionZones.UnitedStates), waiting.DatabaseFile).NightAsync(FormattableString.Invariant($"followed-{at:yyyyMMddHHmm}"));

        Waits(store, 1, idea);
        Waits(unchanged, 1, idea);
        await BoughtAtTheOpenFromFriday(store);

        foreach (var night in new[] { new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 5) })
        {
            if (night.Day == 5)
            {
                MondaysPrices(store);
            }

            await IndexNightWorked(store, night);
        }

        // On Tuesday ID opens at $99.00, under the price the old version waits at and over the idea's floor, and closes at $90.00. The old
        // version alone listed it.
        PricesOn(store, "2026-10-06", ("ID", 99m, 90m));
        PricesOn(store, "2026-10-07", ("ID", 91m, 91m));
        Assert.Equal([BesideBreakout], ListedUnder(store, "ticker = 'ID'"));

        var wednesday = new DateTimeOffset(2026, 10, 7, 23, 55, 0, TimeSpan.Zero);
        var registered = Scalar(store, "SELECT COUNT(*) FROM candidate_register;");

        Assert.Equal("1 background variant(s) waiting, 0 registered in a slot that freed, 2 order(s) ended under a waiting variant's floor written", await FollowedAt(store, wednesday));
        Assert.Equal(["ID|2026-10-02|99|0", "IE|2026-09-24|99.6|0"], Query(store, "SELECT ticker, session_date, fill, under_floor FROM waiting_variant_trade WHERE result = live_result ORDER BY ticker;"));
        Assert.Equal(registered, Scalar(store, "SELECT COUNT(*) FROM candidate_register;"));
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM run_log WHERE run_id LIKE '%-waiting-%';"));

        Assert.Equal("1 background variant(s) waiting, 1 registered in a slot that freed, 0 order(s) ended under a waiting variant's floor written", await FollowedAt(unchanged, wednesday));

        // A second idea entered the same way, once the version replaced is retired too.
        Assert.Equal(0, (await RegisterVerbAt(store, wednesday.AddMinutes(1), "--retire", BesideBreakout, "--evidence", "the operator's word")).Code);
        Waits(store, 2, idea + ", again");

        Assert.Equal("2 background variant(s) waiting, 0 registered in a slot that freed, 0 order(s) ended under a waiting variant's floor written", await FollowedAt(store, wednesday.AddMinutes(2)));
    }

    // The version replaced keeps its place among the nine. It has run the nights a variant makes room after and closed a trade in them,
    // where no other variant has, so by its figures it would be the first to go; and an idea that passes waits, and nothing is retired.
    [Fact]
    public async Task TheVersionReplacedMakesNoRoomForAPassedIdea()
    {
        var (store, live) = await StrongEarningsListed();
        var (changed, night) = (new DateOnly(2026, 12, 28), new DateOnly(2027, 4, 15));

        using (store)
        {
            await RunSteps(store, TheChange, PutLive);

            var beside = $"the {live["drift-400"]["the live ".Length..]}, as revision 4 ran";
            var fresh = (await StandingAt(store, "drift-400", TheChange.AddMinutes(1)))[$"{live["drift-400"]}, from 2026-12-28"];
            var last = Scalar(store, "SELECT MAX(id) FROM candidate_register;");

            ListedBy(store, beside, "MID", "LOST", "2026-12-29", bought: "2026-12-30", ended: "2027-01-08");
            store.Execute(string.Join("\n",
            [
                "BEGIN;",
                .. Enumerable.Range(1, 5).Select(at => Laid(
                    "candidate_register",
                    ("id", last + at), ("candidate", FormattableString.Invariant($"the S&P 400 drift rule, constructed {at}")), ("rule", "the rule"), ("test", "its record"), ("evaluator", "drift-400"),
                    ("parameters", CandidateEvaluator.Write(Moved(fresh, ("volumeMultiple", 1.25 + at)))), ("evaluator_version", IndexEvaluator("drift-400").Version), ("event", CandidateFamily.Registered),
                    ("registered_at", "2027-04-15T12:00:00Z"))),
                .. from ticker in new[] { "OLDR", "SOLD", "HELD", "GONE", "WAIT", "LOST" }
                   from day in Enumerable.Range(0, 155).Select(new DateOnly(2026, 11, 12).AddDays)
                   where ExchangeClosures.IsSession(day) && day <= night
                   select BarOf(ticker, day, 50m),
                "COMMIT;",
            ]));
            store.Execute("INSERT INTO notebook (entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ('2027-04-15T00:00:00Z', 'the operator', 'MID', 'drift', 'w', 'l', 'passed', 'y', '2027-04-15', 'r');");

            var worked = await PaperWork.WorkAsync(new PaperReads(store.DatabaseFile), "MID", "S&P 400", false, night, AccountSettings.Example);
            var then = worked.Views.Single(view => view.Family == DriftRule.Name && view.Standing == PaperAccountView.Beside);

            Assert.True(worked.Sessions.Count(session => session >= changed) > Survivors.MinimumNights);
            Assert.Contains(then.Walk!.Trades, one => one.Skipped is null && one.Trade is { Ticker: "LOST", Ended: not null });

            // The new version's account says why it began, as the committed list gives it for the day of the change.
            var now = worked.Views.Single(view => view.Family == DriftRule.Name && view.Standing == PaperAccountView.Live);

            Assert.StartsWith("It buys every pick at the next open", now.Revisions[^1].Reason!.Why, StringComparison.Ordinal);

            var at = new DateTimeOffset(2027, 4, 16, 1, 0, 0, TimeSpan.Zero);
            var stood = (await StandingAt(store, "drift-400", at)).Keys.Order(StringComparer.Ordinal).ToArray();
            var line = Survivor("event drift(400) · if rsi above tenth 3 · buy next open · stop 1 typical days · take profit none · sell after 60 sessions · cap 5 a night by rsi lowest");
            var admitted = await new SurvivorDesk(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile, store.Root)
                .AdmitAsync(1, line, new Dictionary<string, double[]> { ["rsi"] = [20, 30, 35, 40, 45, 50, 55, 60, 70] }, night, "test-admit");

            Assert.Contains(beside, stood);
            Assert.Equal((Survivors.Queued, (string?)null), (admitted.Outcome, admitted.Retires));
            Assert.StartsWith("All 9 slots held; none can make room yet", admitted.Why, StringComparison.Ordinal);
            Assert.Equal(stood, (await StandingAt(store, "drift-400", at.AddMinutes(1))).Keys.Order(StringComparer.Ordinal));
        }
    }
}
