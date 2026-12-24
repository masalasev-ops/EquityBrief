using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the operator's answers of 2026-11-28, item 4: each night's raised stop of a trailing trade is stored, and a sale above
// its first stop reads as sold on its trailing stop, never its time limit, in the order changes and the closed-trade lists.
// see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
public class TrailingStops
{
    static readonly DateOnly Listed = new(2026, 11, 2);

    static readonly DateOnly[] Sessions = [new(2026, 11, 2), new(2026, 11, 3), new(2026, 11, 4), new(2026, 11, 5), new(2026, 11, 6)];

    // Bought at 100 on its listing night with its first stop at 95 and a trail of 5; its closes 100, 104, 108, 103 and 101.
    static readonly decimal[] Closes = [100m, 104m, 108m, 103m, 101m];

    static PaperTrade Trade(DateOnly? ended = null, decimal? sale = null) =>
        new("TRL", Listed, 100m, 95m, ended, sale, null, 1, Listed: Listed, Trail: 5m, Cap: 5);

    static decimal? Close(string ticker, DateOnly session) =>
        Array.IndexOf(Sessions, session) is var at and >= 0 ? Closes[at] : null;

    // The same trade read after a later dividend lowered its first four stored closes to 0.99 of the prices they traded at: its
    // stop is raised under the closes as they traded, 103 as above, where the stored closes would raise it only to 101.92. And
    // after a 2 for 1 split between its third and fourth sessions, its closes stored on the new shares and its buy marked from
    // 50, the stop is read on the trade's own shares at 103 again.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    [Fact]
    public void ATrailingTradesStopIsRaisedUnderTheClosesAsTheyTradedSoALaterDividendLowersNone()
    {
        decimal[] stored = [99m, 102.96m, 106.92m, 101.97m, 101m];

        decimal? Stored(string ticker, DateOnly session) => Array.IndexOf(Sessions, session) is var at and >= 0 ? stored[at] : null;

        Assert.Equal(101.92m, PaperAccount.RaisedStop(Trade(), Sessions[4], Sessions, Stored));
        Assert.Equal(103m, PaperAccount.RaisedStop(Trade(), Sessions[4], Sessions, Stored, Close));
        Assert.Equal([new TrailStopRow("breakout", "TRL", Listed, Sessions[4], 95m, 103m)], TrailStops.Of("breakout", [Trade()], Sessions[4], Sessions, Stored, Close));

        decimal[] split = [50m, 52m, 54m, 51.5m, 50.5m];
        decimal[] splitTraded = [100m, 104m, 108m, 51.5m, 50.5m];

        decimal? Split(string ticker, DateOnly session) => Array.IndexOf(Sessions, session) is var at and >= 0 ? split[at] : null;

        decimal? SplitTraded(string ticker, DateOnly session) => Array.IndexOf(Sessions, session) is var at and >= 0 ? splitTraded[at] : null;

        Assert.Equal(103m, PaperAccount.RaisedStop(Trade() with { MarkedFrom = 50m }, Sessions[4], Sessions, Split, SplitTraded));
    }

    [Fact]
    public void ATrailingTradesStopRisesUnderEachCloseAndTheNightBeforeASaleIsTheOneReadAgainstIt()
    {
        // By hand: 95, then 104 - 5 = 99, 108 - 5 = 103, and 103 - 5 = 98 and 101 - 5 = 96 lower nothing.
        Assert.Equal(99m, PaperAccount.RaisedStop(Trade(), Sessions[1], Sessions, Close));
        Assert.Equal(103m, PaperAccount.RaisedStop(Trade(), Sessions[4], Sessions, Close));

        // A trade open on the night gets its row; one ended by then, and one with no trail, get none.
        Assert.Equal([new TrailStopRow("breakout", "TRL", Listed, Sessions[4], 95m, 103m)], TrailStops.Of("breakout", [Trade(), Trade(Sessions[3], 102m), Trade() with { Trail = null, Ticker = "FIX" }], Sessions[4], Sessions, Close));

        TrailStopRow[] stored = [new("breakout", "TRL", Listed, Sessions[1], 95m, 99m), new("breakout", "TRL", Listed, Sessions[2], 95m, 103m), new("pullback", "TRL", Listed, Sessions[3], 95m, 120m)];

        Assert.Equal(103m, TrailStops.Before(stored, "breakout", "TRL", Listed, Sessions[4]));
        Assert.Equal(99m, TrailStops.Before(stored, "breakout", "TRL", Listed, Sessions[2]));
        Assert.Null(TrailStops.Before(stored, "breakout", "TRL", Listed, Sessions[1]));
        Assert.Null(TrailStops.Before(null, "breakout", "TRL", Listed, Sessions[4]));
    }

    // Listed on 2 Nov, its order filled on 4 Nov at 106 with its first stop at 101 and a trail of 5, after a close of 112 on
    // 3 Nov while it waited. By hand, as the walk trails it from the fill: 106 - 5 = 101, then 4 Nov's close of 108 raises it
    // to 103, and 5 Nov's 103 lowers nothing; the 112 before the fill raises none, where it would have put the stop at 107.
    // The walk over the same closes sells at 6 Nov's close of 101, the first under that 103.
    [Fact]
    public void ATrailingTradesStopIsRaisedFromItsFillAsTheWalkTrailsItAndNoCloseBeforeTheFillRaisesIt()
    {
        DateOnly[] sessions = [.. Sessions, new(2026, 11, 9)];
        decimal[] closes = [100m, 112m, 108m, 103m, 101m, 100m];
        var waited = new PaperTrade("WTD", Sessions[2], 106m, 101m, null, null, null, 1, Listed: Listed, Trail: 5m, Cap: 10);

        decimal? Waited(string ticker, DateOnly session) => Array.IndexOf(sessions, session) is var at and >= 0 ? closes[at] : null;

        Assert.Equal(101m, PaperAccount.RaisedStop(waited, Sessions[1], sessions, Waited));
        Assert.Equal(103m, PaperAccount.RaisedStop(waited, Sessions[2], sessions, Waited));
        Assert.Equal(103m, PaperAccount.RaisedStop(waited, Sessions[3], sessions, Waited));

        double[] opens = [100, 111, 106, 104, 102, 99.5];
        var walked = PlanPoints.Walk([.. closes.Select(close => (double)close)], opens, 2, 106, 101, new PlanSale(null, 5, []), 10);

        Assert.Equal((99.5, PlanPoints.Trailed), (walked!.Sold, walked.End));
        Assert.True(closes[3] >= PaperAccount.RaisedStop(waited, Sessions[2], sessions, Waited) && closes[4] < PaperAccount.RaisedStop(waited, Sessions[3], sessions, Waited));
    }

    [Fact]
    public void ASaleAboveTheFirstStopIsSoldOnItsTrailingStopNeverItsTimeLimit()
    {
        // Held 14 sessions against a limit of 5: before this a sale at 102 above its first stop read its time limit.
        var sold = Trade(new DateOnly(2026, 11, 20), 102m);
        var ended = PaperAccount.Ended(sold, 0.4, raised: 103m);

        Assert.Equal(PaperAccount.UnderTrail, ended.Ending);
        Assert.Equal("sold at the next open after closing under its trailing stop of $103.00", ended.Said);
        Assert.Equal(PaperAccount.UnderTrail, PaperAccount.Ended(sold, 0.4).Ending);
        Assert.Equal("sold at the next open after closing under its trailing stop", PaperAccount.Ended(sold, 0.4).Said);

        // Sold under its first stop it was stopped, unless a night stored its stop above the first, its open having gapped down.
        Assert.Equal(PaperAccount.UnderStop, PaperAccount.Ended(sold with { Sale = 94m }, -1.2).Ending);
        Assert.Equal(PaperAccount.UnderTrail, PaperAccount.Ended(sold with { Sale = 94m }, -1.2, raised: 103m).Ending);

        // A close fired above its first stop past its limit fired on its trailing stop, as the trade waits for its sale.
        Assert.Equal(PaperAccount.UnderTrail, PaperAccount.WhyFired(101m, null, 95m, 5m, 14, 5));
        Assert.Equal(PaperAccount.TimeRanOut, PaperAccount.WhyFired(101m, null, 95m, null, 14, 5));
    }

    [Fact]
    public void TheOrderChangesSayASaleOnItsTrailingStopWithTheStopStoredTheNightBeforeItFired()
    {
        var night = new DateOnly(2026, 11, 25);
        var fired = new DateOnly(2026, 11, 24);
        var sold = Trade(night, 102m) with { FiredOn = fired };
        TrailStopRow[] stored = [new("breakout", "TRL", Listed, new DateOnly(2026, 11, 23), 95m, 103m)];

        IndexOrders Index(IReadOnlyList<TrailStopRow>? raised) =>
            new("GSPC", "S&P 500", [], [new AccountOrders("New high on the S&P 500", false, [sold], [], "breakout")], [], new Dictionary<string, decimal>(StringComparer.Ordinal), raised);

        Assert.Equal(["TRL, New high on the S&P 500: sold at $102.00 at the next open after closing under its trailing stop of $103.00, +2.0% in price"], OrderChanges.Of(night, fired, [Index(stored)]).Of(OrderChanges.Sold).Select(change => change.Words));
        Assert.Equal(["TRL, New high on the S&P 500: sold at $102.00 at the next open after closing under its trailing stop, +2.0% in price"], OrderChanges.Of(night, fired, [Index(null)]).Of(OrderChanges.Sold).Select(change => change.Words));
    }

    // CVLT on the S&P 400, listed at $174.48 on 3 Dec by a rule whose listing stores a trail of $25.11, under a plan that waits for
    // $161.09, places its stop two typical days of $8.37 under the fill, $144.35, and trails nothing. Whatever it closes at, the
    // trade stands at $144.35: no night stores a raised stop for it, one a night did store is read by no check in the session and
    // by no sale, and its row says its stop sold it and not a trailing one. Under a plan that trails $25.11 the trade trails.
    // see: A trade under a plan trails its stop only where the plan's own sale does, and a stored raised stop is read for no other
    [Fact]
    public async Task APlansTradeTrailsOnlyWhereItsPlanDoesWhateverItsListingStored()
    {
        const string Owner = EquityBrief.Core.Candidates.FamilyRecords.LivePrefix + "S&P 400 breakout rule";
        const string Who = "New high on the S&P 400";
        var (listed, filled, night, ended) = (new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 18));
        DateOnly[] sessions = [.. Enumerable.Range(0, 16).Select(at => listed.AddDays(at)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];
        decimal? Closed(string ticker, DateOnly session) => session == listed ? 174.48m : session < filled ? 183m : session == filled ? 167.17m : 173.18m;

        PlannedTradeRow Row(double? trail) => new(Owner, "MID", "breakout", "CVLT", listed, 1, 174.48m, 149.37m, null, 25.11m, 63,
            new PlanOrder("its plan", "1.6 typical days under the close", 161.09, 20, PlanPoints.TypicalStop(2), 149.37, null, 8.37, 211.31, [], trail, null, 63), filled, 161.09m, false, null, null, null);
        PaperTrade Held(PlannedTradeRow row)
        {
            var trade = new PaperTrade("CVLT", filled, 161.09m, 149.37m, null, null, null, 1, Listed: listed, Planned: 174.48m, Trail: 25.11m);
            var account = new PaperAccountSource(Owner, "breakout", PaperAccountView.Live, "Breakout", "the live rule", null, false, [(trade, null)], listed, Listed: Owner);

            return Assert.Single(Assert.Single(PlannedTrades.Accounts([account], [row])).Trades).Trade;
        }

        TrailStopRow[] stored = [new("breakout", "CVLT", listed, filled, 144.35m, 155.15m)];
        var held = Held(Row(null));
        var trailing = Held(Row(25.11));

        Assert.Equal((144.35m, 211.31m, (decimal?)null, (decimal?)144.35m), (held.Stop!.Value, held.Target!.Value, held.Trail, PaperAccount.RaisedStop(held, night, sessions, Closed)));
        Assert.Empty(TrailStops.Of("breakout", [held], night, sessions, Closed));
        Assert.Equal(((decimal?)null, (decimal?)155.15m), (TrailStops.Before(stored, "breakout", held, night), TrailStops.Before(stored, "breakout", trailing, night)));
        Assert.Equal(25.11m, trailing.Trail);
        Assert.Single(TrailStops.Of("breakout", [trailing], night, sessions, Closed));

        async Task<decimal> Watched(PaperTrade trade) =>
            Assert.Single(await EquityBrief.Worker.Paper.FillCheck.RuleTradesWatchedAsync("MID", new AccountOrders(Who, false, [trade], [], "breakout") { Walked = [new PaperTaken(trade, 59, null)] }, stored, night, _ => Task.FromResult<IReadOnlyList<(double, double)>>([])), one => one.Kind == EquityBrief.Core.Quotes.ReachChecks.Stop).Price;

        Assert.Equal((144.35m, 155.15m), (await Watched(held), await Watched(trailing)));

        // A close of 16 and 17 Dec under its stop sells it at the open of 18 Dec, its sale said the same on the order changes, its
        // state and its ended row.
        var sold = held with { Ended = ended, Sale = 143m, FiredOn = new DateOnly(2026, 12, 17) };
        var index = new IndexOrders("MID", "S&P 400", [], [new AccountOrders(Who, false, [sold], [], "breakout") { Walked = [new PaperTaken(sold, 59, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal), stored);

        Assert.EndsWith("sold at $143.00 at the next open after closing under its stop of $144.35, -11.2% in price", Assert.Single(OrderChanges.Of(ended, new DateOnly(2026, 12, 17), [index]).Of(OrderChanges.Sold)).Words, StringComparison.Ordinal);
        Assert.EndsWith("at the next open after closing under its stop of $144.35", Assert.Single(OrderStatuses.Of(index, ended, true)).Words, StringComparison.Ordinal);

        // The stock's own cells: waiting or bought, the plan that trails nothing says it trails nothing.
        PickCell Cell(double? trail, bool bought) =>
            Assert.Single(PlannedTrades.Cells(
                [new PickCell("CVLT", null, listed, "breakout", 174.48m, 149.37m, null, EquityBrief.Web.Marks.PickStatus.Open, 2, null, 1.0, null, null, night, 173.18m, null, Family: "breakout", Setup: "Breakout", Trailing: true)],
                [bought ? Row(trail) : Row(trail) with { Fill = null, FilledOn = null }],
                night));

        Assert.Equal([false, false, true, true], new[] { Cell(null, true), Cell(null, false), Cell(25.11, true), Cell(25.11, false) }.Select(cell => cell.Trailing));

        // Its row among the index's trades and its chart page's brief are handed its plan's trail and not its listing's.
        decimal?[] Handed(double? trail) =>
        [
            Assert.Single(EquityBrief.Api.Reading.PlanScreen.IndexRows([], [Row(trail)])).Trail,
            EquityBrief.Api.Reading.PlanScreen.Held(new("breakout", new("MID", listed, "breakout", "CVLT", 1, 174.48m, 149.37m, null, "the live rule", "{}", "[]", null, Trail: 25.11m, Cap: 63), null, listed, 161.09m), "CVLT", [Row(trail)]).PlanTrail,
        ];

        Assert.Equal([null, null, 25.11m, 25.11m], Handed(null).Concat(Handed(25.11)));

        // A sale no close of its plan's stop, price or last day fired was its trailing stop's where the plan trails, and its
        // take-profit's where it does not.
        (DateOnly, decimal)[] closes = [(filled, 167.17m), (night, 173.18m), (new(2026, 12, 17), 170m), (ended, 170m)];
        string As(double? trail) => PlannedTrades.Fired(Row(trail) with { EndedOn = ended, Sale = 170m }, closes, ended)!.Value.As;

        Assert.Equal((PickStates.Target, PickStates.Stopped), (As(null), As(25.11)));
    }

    [Fact]
    public void TheStoredStopsTakeInsertsAlone()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO trail_stop (run_id, session_date, index_code, family, ticker, listed_on, first_stop, stop, written_at) VALUES ('order-changes-1', '2026-11-25', 'GSPC', 'breakout', 'TRL', '2026-11-02', '95', '103', '2026-11-26T00:00:00Z');");

        Assert.ThrowsAny<Exception>(() => store.Execute("UPDATE trail_stop SET stop = '104';"));
        Assert.ThrowsAny<Exception>(() => store.Execute("DELETE FROM trail_stop;"));
    }
}
