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
// waits on another. The new one picks both the same night, buys them with its own $100,000 and holds nothing the old one bought; the
// old one lists nothing more, its waiting order is let go and its holding is sold at the next open, and its money and its trades stand
// in no account.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
// see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled
public partial class FixtureExpectations
{
    const string OldBreakout = "the live S&P 400 breakout rule, bought under its close";

    // The version a change on Friday 2 October makes of it.
    const string NewBreakout = OldBreakout + ", from 2026-10-02";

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

    // A night of the S&P 400 as the night works it: what replaced settings hold closed, its families' lists and trades, then the fills.
    static async Task IndexNightWorked(TemporaryStore store, DateOnly night, bool closing = true)
    {
        var at = new DateTimeOffset(night.ToDateTime(new TimeOnly(23, 40)), TimeSpan.Zero);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        var register = await new CandidateRegistrar(clock, store.DatabaseFile).RowsAsync();

        // Replaced settings were first closed on Monday 28 September, days before the change these nights read.
        if (closing)
        {
            Assert.Null((await new ReplacedClosing(clock, store.DatabaseFile, new DateOnly(2026, 9, 28)).RunAsync("closing-" + Day(night))).Fault);
        }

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

    // Monday's: IE falls to $90.00, under the new version's stop, which sells it at Tuesday's open.
    static void MondaysPrices(TemporaryStore store) => PricesOn(store, "2026-10-05", ("IE", 102.2m, 90m));

    static IReadOnlyList<string> ListOn(TemporaryStore store, string candidate, string night) =>
        TextRows(store, $"SELECT ticker FROM index_rule_trade WHERE candidate = '{candidate}' AND session_date = '{night}' ORDER BY place;");

    // The rules that listed a stock, less the one the night keeps unregistered in the background at the settings its search ended on.
    static IReadOnlyList<string> ListedUnder(TemporaryStore store, string where) =>
        TextRows(store, $"SELECT DISTINCT candidate FROM index_rule_trade WHERE {where} AND candidate NOT LIKE '{FamilyRecords.BackgroundPrefix}%' ORDER BY candidate;");

    [Fact]
    public async Task ANewVersionBuysTheStocksTheOldOneHeldAndWaitedOnWithItsOwnMoneyAndTheOldOneIsClosedAtTheNextOpen()
    {
        var (friday, monday, tuesday) = (new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 6));
        using var store = await OldVersionHoldingTwo();
        using var unchanged = await OldVersionHoldingTwo();

        Assert.Equal(["IE|2026-09-25|99.6"], Query(store, $"SELECT ticker, filled_on, fill FROM trade_fill WHERE owner = '{OldBreakout}';"));

        await BoughtAtTheOpenFromFriday(store);
        await IndexNightWorked(store, friday);
        await IndexNightWorked(unchanged, friday);

        // Seven stocks pass. With no change the rule leaves IE and MV out, which it holds and waits on, and lists the next five. The new
        // version lists those two first, and nothing more is listed at the settings it replaced, under any name.
        Assert.Equal(["PN", "IA", "IC", "ID", "IB"], ListOn(unchanged, OldBreakout, "2026-10-02"));
        Assert.Equal(["IE", "MV", "PN", "IA", "IC"], ListOn(store, NewBreakout, "2026-10-02"));
        Assert.Equal([NewBreakout], ListedUnder(store, "session_date = '2026-10-02'"));

        // Every order of the new version buys at the next open in the range, and none waits for a lower price.
        Assert.All(TextRows(store, $"SELECT plan FROM index_rule_trade WHERE candidate = '{NewBreakout}';"), plan =>
        {
            var order = PlanOrder.FromJson(plan)!;

            Assert.Null(order.Level);
            Assert.NotNull(order.Range);
            Assert.Equal(PlanPoints.NextOpen, order.Entry);
        });

        // MV's order is let go that night as any replaced revision's is, and IE, whose market opens next on Monday, is held until then.
        Assert.Equal(["IE|99.6|null", $"MV|null|{PlanOrderWords.Replaced(friday)}"], Query(store, $"SELECT ticker, fill, reason FROM trade_fill WHERE owner = '{OldBreakout}' ORDER BY ticker;"));

        MondaysPrices(store);
        await IndexNightWorked(store, monday);

        // On Monday the new version buys its five at the open, IE and MV among them, and the old one's IE is sold at that same open and
        // never at the $90.00 it closes at, under the stop both hold.
        Assert.Equal(["IA|102.2", "IC|102.2", "IE|102.2", "MV|102.2", "PN|8.5"], Query(store, $"SELECT ticker, fill FROM trade_fill WHERE owner = '{NewBreakout}' AND filled_on = '2026-10-05' ORDER BY ticker;"));
        Assert.Equal([$"IE|2026-10-05|102.2|{ReplacedTrades.Closed}"], Query(store, $"SELECT ticker, sold_on, sale, reason FROM trade_fill WHERE owner = '{OldBreakout}' AND sold_on IS NOT NULL;"));

        PricesOn(store, "2026-10-06", ("IE", 90.5m, 91m));
        await IndexNightWorked(store, tuesday);

        // The new version sells its own IE at Tuesday's open.
        Assert.Equal(["90.5"], Query(store, $"SELECT sale FROM trade_fill WHERE ticker = 'IE' AND sold_on = '2026-10-06' AND source = 'index_rule_trade' AND owner NOT LIKE '{FamilyRecords.BackgroundPrefix}%';"));
        Assert.Equal(["IE", "MV"], Query(store, $"SELECT ticker FROM index_rule_trade WHERE candidate = '{OldBreakout}' AND ended_on IS NOT NULL ORDER BY ticker;"));

        // One account of $100,000. It starts on the change's own night and takes all five, a tenth of its money each at the night's close, as
        // an account sized a buy before December: 98 shares at $102.00 and 1,176 at $8.50. The old one's trades are in no account.
        var worked = await PaperWork.WorkAsync(new PaperReads(store.DatabaseFile), "MID", "S&P 400", false, tuesday, AccountSettings.Example);
        var now = Assert.Single(worked.Views, view => view.Family == "breakout");

        static string[] Taken(PaperAccountView view) =>
        [
            .. view.Walk!.Trades.Select(one =>
                FormattableString.Invariant($"{one.Trade.Ticker} {one.Shares} {one.Skipped ?? "bought"} {AtTwo(one.Trade.Buy)}")
                + (one.Trade is { Ended: { } on, Sale: { } sale } ? $", sold {AtTwo(sale)} on {Day(on)}" : string.Empty)),
        ];

        Assert.Equal((PaperAccountView.Live, NewBreakout, friday, 100_000m), (now.Standing, now.Words, now.Since, now.Walk!.Values[0].Value));
        Assert.Equal(["IE 98 bought 102.20, sold 90.50 on 2026-10-06", "MV 98 bought 102.20", "PN 1176 bought 8.50", "IA 98 bought 102.20", "IC 98 bought 102.20"], Taken(now));
        Assert.Equal((4, 1), (now.Open, now.Closed));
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

    // An idea that waited for a slot beside the version replaced waits no more: no order of that version follows it, it takes no slot, and
    // no page draws it. With no change it waits on and registers nothing, though its family has room.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    [Fact]
    public async Task AnIdeaWaitingBesideAVersionReplacedIsFollowedNoMoreAndDrawnOnNoPage()
    {
        using var store = await OldVersionHoldingTwo();
        using var unchanged = await OldVersionHoldingTwo();
        var idea = CandidateRegistrar.VariantOf(OldBreakout, CandidateRegistrar.BackgroundWords(FloorAtTwo));

        foreach (var waiting in new[] { store, unchanged })
        {
            waiting.Execute(Laid(
                "waiting_variant",
                ("id", 1), ("candidate", idea), ("live", OldBreakout), ("evaluator", "breakout-400"), ("moves", JsonSerializer.Serialize(FloorAtTwo)), ("walked_from", "2026-09-21"),
                ("entered_at", "2026-09-21T21:00:00Z"), ("evidence", "the operator's word"), ("run_id", "entered")));
        }

        var wednesday = new DateTimeOffset(2026, 10, 7, 23, 55, 0, TimeSpan.Zero);

        async Task<string[]> Drawn(TemporaryStore waiting) =>
            [.. (await new Api.Reading.ReadApi(waiting.DatabaseFile, FixedClock.At(wednesday, SessionZones.UnitedStates)).WaitingVariantsAsync()).Select(row => row.Candidate)];

        Assert.Equal([idea], await Drawn(store));
        await BoughtAtTheOpenFromFriday(store);
        Assert.Empty(await Drawn(store));

        MondaysPrices(store);
        await IndexNightWorked(store, new DateOnly(2026, 10, 5));

        Task<string> Followed(TemporaryStore waiting) => new WaitingVariants(FixedClock.At(wednesday, SessionZones.UnitedStates), waiting.DatabaseFile).NightAsync("followed");

        var registered = Scalar(store, "SELECT COUNT(*) FROM candidate_register;");

        Assert.Equal("0 test(s) waiting for a place, 0 order(s) that ended as one of them would have ended them written", await Followed(store));
        Assert.Equal((0, registered, 1), (Scalar(store, "SELECT COUNT(*) FROM waiting_variant_trade;"), Scalar(store, "SELECT COUNT(*) FROM candidate_register;"), Scalar(store, "SELECT COUNT(*) FROM waiting_variant;")));

        var before = Scalar(unchanged, "SELECT COUNT(*) FROM candidate_register;");

        Assert.Equal("1 test(s) waiting for a place, 0 order(s) that ended as one of them would have ended them written", await Followed(unchanged));
        Assert.Equal(before, Scalar(unchanged, "SELECT COUNT(*) FROM candidate_register;"));
        Assert.Equal([idea], await Drawn(unchanged));
    }
}
