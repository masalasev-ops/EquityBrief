using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Paper;
using Xunit;

namespace EquityBrief.Tests.Checks;

// An earlier revision's open trade is watched by the session's checks, its trailing stop raised and stored by the night, and its
// buy and sale named by the night's order changes and held by the picks proof, each as the running revision's own trades are and
// at the levels its own revision's plan placed.
// see: The fill check reads every waiting order and open trade three times a trading day on its own run, a page of symbols a request under the day's cap
// see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
// see: Paper trading's last five trading days list every buy and sale, a replaced revision's labelled with its revision
public partial class FixtureExpectations
{
    static readonly string PullbackOnTheMidCaps = SetupNames.WhoOf("pullback", "S&P 400");

    static readonly RevisionView[] MidCapRevisions =
    [
        new(1, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 2), null),
        new(2, new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 30), "its stop"),
        new(3, new DateOnly(2026, 12, 1), null, "its take-profit"),
    ];

    static Task<IReadOnlyList<(double Close, double RawClose)>> NoSplit(PaperTrade trade) =>
        Task.FromResult<IReadOnlyList<(double Close, double RawClose)>>([]);

    // The S&P 400 pullback running revision 3, which holds CART from 4 Dec at a take-profit of $42 and a stop of $35. Its revision 2
    // holds MTN, bought at $145.00 on 23 Nov with the stop of $127.25 and the take-profit of $163.99 its plan placed from the fill,
    // and its revision 1 holds CART from 20 Oct at $40 and $33; revision 2's own account also took the CART of 4 Dec, which the
    // running revision holds, skipped SKP for want of cash and sold END. The checks watch the six levels of the three trades, each
    // at its own revision's plan, and none of the rest; a split since MTN's night halves its levels as a running trade's. At 10 am
    // MTN's last of $126.10 reads below its stop on Reached today, and CART's high of $43 reaches both its take-profits with one
    // message for the stock.
    [Fact]
    public async Task AnEarlierRevisionsOpenTradeIsWatchedAtItsOwnPlansLevelsAndShowsOnReachedToday()
    {
        var day = new DateOnly(2026, 12, 9);
        var mtn = new PaperTrade("MTN", new DateOnly(2026, 11, 23), 145.00m, 127.25m, null, null, null, 1, Listed: new DateOnly(2026, 11, 13), Target: 163.99m);
        var cartFirst = new PaperTrade("CART", new DateOnly(2026, 10, 21), 36m, 33m, null, null, null, 1, Listed: new DateOnly(2026, 10, 20), Target: 40m);
        var cart = new PaperTrade("CART", new DateOnly(2026, 12, 5), 38m, 35m, null, null, null, 1, Listed: new DateOnly(2026, 12, 4), Target: 42m);
        var skipped = new PaperTrade("SKP", new DateOnly(2026, 11, 20), 20m, 18m, null, null, null, 1, Listed: new DateOnly(2026, 11, 19), Target: 24m);
        var sold = new PaperTrade("END", new DateOnly(2026, 11, 10), 50m, 45m, new DateOnly(2026, 11, 30), 56m, null, 1, Listed: new DateOnly(2026, 11, 9), Target: 56m);
        var account = new AccountOrders(PullbackOnTheMidCaps, false, [cart], [], "pullback")
        {
            Walked = [new PaperTaken(cart, 50, null)],
            EarlierWalked = [new PaperTaken(mtn, 39, null), new PaperTaken(cartFirst, 60, null), new PaperTaken(cart, 52, null), new PaperTaken(skipped, 0, PaperAccount.UnderTheCash), new PaperTaken(sold, 40, null)],
            Revisions = MidCapRevisions,
        };

        var watched = await FillCheck.RuleTradesWatchedAsync("MID", account, [], day, NoSplit);

        Assert.Equal(
            [
                (ReachChecks.TakeProfit, "CART", new DateOnly(2026, 12, 4), 42m), (ReachChecks.Stop, "CART", new DateOnly(2026, 12, 4), 35m),
                (ReachChecks.TakeProfit, "MTN", new DateOnly(2026, 11, 13), 163.99m), (ReachChecks.Stop, "MTN", new DateOnly(2026, 11, 13), 127.25m),
                (ReachChecks.TakeProfit, "CART", new DateOnly(2026, 10, 20), 40m), (ReachChecks.Stop, "CART", new DateOnly(2026, 10, 20), 33m),
            ],
            watched.Select(one => (one.Kind, one.Ticker, one.Listed, one.Price)));
        Assert.Equal(
            [81.995m, 63.625m],
            (await FillCheck.RuleTradesWatchedAsync("MID", account, [], day, trade => Task.FromResult<IReadOnlyList<(double Close, double RawClose)>>(trade.Ticker == "MTN" ? [(70, 140), (71, 71)] : [(36, 36)])))
                .Where(one => one.Ticker == "MTN").Select(one => one.Price));

        using var store = new TemporaryStore().Migrated();
        var quotes = new RecordedLows(
        [
            new DayLow("MTN", InNewYork(day, 9, 45), 125.80m) { Open = 128m, High = 128.50m, Last = 126.10m },
            new DayLow("CART", InNewYork(day, 9, 45), 37.50m) { Open = 38m, High = 43m, Last = 42.20m },
        ]);
        var ntfy = new RecordedNtfy(HttpStatusCode.OK);
        var phone = new NtfyMessages(new HttpClient(ntfy) { BaseAddress = new Uri(NtfyMessages.Address) }, new NtfyTopic("eb-constructed-earlier"));

        Assert.Equal(0, await new FillCheck(FixedClock.At(InNewYork(day, 10, 0), SessionZones.UnitedStates), store.DatabaseFile, quotes, phone).RunAsync(day, new TimeOnly(10, 0), watched, true, TextWriter.Null));
        Assert.Equal(1, ntfy.Sent);

        var view = await new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(day, 11, 0), SessionZones.UnitedStates)).ReachedAsync("MID", InNewYork(day, 11, 0), NewYork);

        Assert.Equal(("MTN", 127.25m, 126.10m), view.Below.Select(row => (row.Ticker, row.Price, row.Seen!.Value)).Single());
        Assert.Equal(["CART", "CART"], view.TakeProfits.Select(row => row.Ticker));
        Assert.Equal(3, view.Trades);
    }

    // The same revision 1 CART read with a trail of $2 over closes of 36, 39, 41 and 40: the night raises its stop to $39 under the
    // close of 41 and stores it under the pullback's family as it stores the running revision's; the CART the running revision's
    // walk holds is raised once, by the running revision, and a trade revision 2 skipped is raised by none.
    [Fact]
    public void AnEarlierRevisionsTrailingTradeHasItsStopRaisedAndStoredAsTheRunningRevisionsIs()
    {
        DateOnly[] sessions = [new(2026, 12, 4), new(2026, 12, 7), new(2026, 12, 8), new(2026, 12, 9)];
        decimal[] closes = [36m, 39m, 41m, 40m];
        decimal? Close(string ticker, DateOnly session) => Array.IndexOf(sessions, session) is var at and >= 0 ? closes[at] : null;
        var earlier = new PaperTrade("CART", sessions[0], 36m, 33m, null, null, null, 1, Listed: sessions[0].AddDays(-1), Trail: 2m, Cap: 63);
        var running = new PaperTrade("TRN", sessions[0], 36m, 33m, null, null, null, 1, Listed: sessions[0].AddDays(-1), Trail: 2m, Cap: 63);
        var skipped = earlier with { Ticker = "SKP" };
        var account = new AccountOrders(PullbackOnTheMidCaps, false, [running], [], "pullback")
        {
            Walked = [new PaperTaken(running, 10, null)],
            EarlierWalked = [new PaperTaken(earlier, 10, null), new PaperTaken(running, 10, null), new PaperTaken(skipped, 0, PaperAccount.UnderTheCash)],
            Revisions = MidCapRevisions,
        };

        Assert.Equal(
            [new TrailStopRow("pullback", "TRN", sessions[0].AddDays(-1), sessions[3], 33m, 39m), new TrailStopRow("pullback", "CART", sessions[0].AddDays(-1), sessions[3], 33m, 39m)],
            AccountOrderWork.RaisedTonight([account], sessions[3], sessions, Close, null));
    }

    // On the night of 9 Dec revision 2's MTN sells at $126.00 under its stop of $127.25, an order revision 1 placed fills CART at $38
    // for 60 shares, and revision 2's KTOS, its take-profit of $50 read reached at 10 am, closed at $51 and fired: the order changes
    // name the sale and the fill under their revisions, KTOS as selling at tomorrow's open and nowhere as a difference, and the picks
    // proof holds the fill line to revision 1's own account. Three more orders revision 1 placed reached their price with no cash
    // left, with the stock held already and on an open under the stop: each line names the revision before the reason, and the row
    // To remove draws keeps the reason's own sentence. The night's message tells none of the seven, but for the sale of an MTN the
    // operator marked as bought, and tells the running revision's own sale.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    [Fact]
    public void AnEarlierRevisionsBuyAndSaleAreNamedByTheOrderChangesUnderTheirRevisionAndHeldByTheProof()
    {
        var night = new DateOnly(2026, 12, 9);
        var mtn = new PaperTrade("MTN", new DateOnly(2026, 11, 23), 145.00m, 127.25m, night, 126.00m, null, 1, Listed: new DateOnly(2026, 11, 13), Target: 163.99m);
        var cart = new PaperTrade("CART", night, 38m, 35m, null, null, null, 1, Listed: new DateOnly(2026, 10, 30), Target: 42m);
        var ktos = new PaperTrade("KTOS", new DateOnly(2026, 11, 24), 45m, 42m, null, null, null, 1, Listed: new DateOnly(2026, 11, 21), Target: 50m, FiredOn: night);
        var account = new AccountOrders(PullbackOnTheMidCaps, false, [], [], "pullback")
        {
            EarlierWalked =
            [
                new PaperTaken(mtn, 39, null), new PaperTaken(cart, 60, null), new PaperTaken(ktos, 20, null),
                new PaperTaken(cart with { Ticker = "CASH" }, 0, PaperAccount.UnderTheCash), new PaperTaken(cart with { Ticker = "HELD" }, 0, PaperAccount.HeldAlready), new PaperTaken(cart with { Ticker = "UNDR" }, 0, OrderGates.OpenedUnder),
                new PaperTaken(cart with { Ticker = "NEAR" }, 0, OrderGates.BoughtTooClose),
            ],
            Revisions = MidCapRevisions,
        };
        var index = new IndexOrders("MID", "S&P 400", [], [account], [], new Dictionary<string, decimal>(StringComparer.Ordinal) { ["KTOS"] = 51m });
        ReachedRow[] reached = [new("MID", ReachChecks.TakeProfit, PullbackOnTheMidCaps, "KTOS", ktos.ListedOn, 50m, 50.40m, new TimeOnly(10, 0))];

        var summary = OrderChanges.Of(night, night.AddDays(-1), [index], [], reached);

        Assert.Equal($"MTN, {PullbackOnTheMidCaps}: sold under revision 2 at $126.00 at the next open after closing under its stop of $127.25, -13.1% in price", Assert.Single(summary.Of(OrderChanges.Sold)).Words);
        var filled = Assert.Single(summary.Of(OrderChanges.Filled));

        Assert.Equal((OrderChanges.RuleOf(PullbackOnTheMidCaps) + " under revision 1", (long?)60L), (filled.Row!.Rule, filled.Row.Shares));
        Assert.StartsWith($"CART, {PullbackOnTheMidCaps}: bought under revision 1 at $38.00; ", filled.Words, StringComparison.Ordinal);
        Assert.Equal(
            $"KTOS, {PullbackOnTheMidCaps}: bought under revision 2, rose past its take-profit of $50.00 during the day, the 10 am check reading its high at $50.40; closed at $51.00, at or over it: sells at tomorrow's open",
            Assert.Single(summary.Of(OrderChanges.RoseOver)).Words);
        Assert.Empty(summary.Of(OrderChanges.Differs));

        OrderChange[] unbought = [.. summary.Of(OrderChanges.Ended)];

        Assert.Equal(
            [
                $"CASH, {PullbackOnTheMidCaps}: not bought under revision 1: no cash at the open",
                $"HELD, {PullbackOnTheMidCaps}: not bought under revision 1: it holds this stock already",
                $"UNDR, {PullbackOnTheMidCaps}: not bought under revision 1: it opened at or under its stop, so it bought nothing",
                $"NEAR, {PullbackOnTheMidCaps}: not bought under revision 1: its stop is under half a typical day from the price it would have paid, so it bought nothing",
            ],
            unbought.Select(change => change.Words));
        Assert.All(unbought, change => Assert.Equal(OrderChanges.RuleOf(PullbackOnTheMidCaps) + " under revision 1", change.Row!.Rule));
        Assert.All(unbought, change => Assert.Contains(RemoveReasons.Every, one => one.Reason == change.Row!.Note));
        Assert.Empty(AccountProof.Check(night, [index], summary.Changes, []));

        var running = $"RUN, {PullbackOnTheMidCaps}: sold at $20.00 at the next open after closing under its stop of $21.00, -9.0% in price";
        var worked = summary with { Changes = [.. summary.Changes, new OrderChange(OrderChanges.Sold, "MID", PullbackOnTheMidCaps, "RUN", running)] };
        var own = new TakenTradeRow("MTN", "2026-11-23T15:00:00Z", "MID", "pullback", mtn.ListedOn, null, 145m, mtn.Bought, false, true, 127.25m, 163.99m, null, 63, null, null, null);
        string[] Told(params TakenTradeRow[] taken) => [.. OrderChanges.Message(worked.Told(taken)).Split('\n').Where(line => line.StartsWith("- ", StringComparison.Ordinal))];

        Assert.Equal(8, worked.Changes.Count);
        Assert.Equal(["- " + running], Told());
        Assert.Equal(["- " + running], Told(own with { Family = BreakoutRule.Name }, own with { Index = "SML" }, own with { Ticker = "CARTS" }));
        Assert.Equal(["- " + summary.Of(OrderChanges.Sold)[0].Words, "- " + running], Told(own));
    }

    // A rule of three revisions, from 5 Oct, 19 Oct and 2 Nov, whose trades are listed on the last night before each start, on the
    // start itself and between, KTOS by all three and twice by the first: each trade is the running revision's or an earlier one's
    // and never both, the running walk and the earlier revisions' own walks hold nine trades between them, and leaving out what
    // the running walk holds takes none of the earlier revisions' away.
    // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
    [Fact]
    public void NoTradeOfARuleOfThreeRevisionsStandsInBothTheRunningWalkAndItsEarlierRevisions()
    {
        const string Rule = "the live breakout rule";
        var night = new DateOnly(2026, 11, 20);
        CandidateRow Registered(long id, int month, int day, string parameters) =>
            new(id, Rule, "family-breakout", CandidateFamily.Registered, null, new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero), parameters);
        CandidateRow[] lineage = [Registered(1, 10, 5, "{\"volumeMultiple\": 1.5}"), Registered(2, 10, 19, "{\"volumeMultiple\": 2}"), Registered(3, 11, 2, "{\"volumeMultiple\": 2.5}")];
        DateOnly[] sessions = [.. Enumerable.Range(0, 51).Select(day => new DateOnly(2026, 10, 1).AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];
        (PaperTrade, double?) Trade(string ticker, int month, int day) => (new PaperTrade(ticker, sessions.First(session => session > new DateOnly(2026, month, day)), 100m, 95m, null, null, null, 1, Listed: new DateOnly(2026, month, day)), null);
        (PaperTrade Trade, double?)[] trades =
        [
            Trade("KTOS", 10, 5), Trade("CART", 10, 6), Trade("KTOS", 10, 16),
            Trade("KTOS", 10, 19), Trade("MTN", 10, 21), Trade("CART", 10, 30),
            Trade("KTOS", 11, 2), Trade("CART", 11, 3), Trade("SWK", 11, 13),
        ];

        var source = PaperBooks.Started(new PaperAccountSource("list-breakout", BreakoutRule.Name, PaperAccountView.Live, "Live", Rule, null, false, [], null, Rule), trades, lineage[^1], [], lineage);
        var running = PaperAccount.Walk(AccountSettings.Example, [.. source.Trades.Select(one => one.Trade)], sessions, (_, _) => 100m).Trades;
        var earlier = PaperBooks.EarlierTaken(source, AccountSettings.Example, sessions, night, (_, _) => 100m).Values;
        var account = new AccountOrders(Rule, false, [.. running.Select(one => one.Trade)], [], BreakoutRule.Name) { Walked = running, EarlierWalked = [.. earlier], Revisions = source.Revisions };
        static (string, DateOnly)[] Keys(IEnumerable<PaperTaken> taken) => [.. taken.Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).Order()];

        Assert.Equal((3, 6), (running.Count, earlier.Count()));
        Assert.Empty(Keys(running).Intersect(Keys(earlier)));
        Assert.Equal(trades.Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).Order(), Keys(running.Concat(earlier)).Order());
        Assert.Equal(Keys(earlier), Keys(account.Earlier().Select(one => one.Taken)));
        Assert.Equal(["Revision 1", "Revision 1", "Revision 1", "Revision 2", "Revision 2", "Revision 2"], account.Earlier().OrderBy(one => one.Taken.Trade.ListedOn).Select(one => one.Revision));
    }

    // Five accounts of the S&P 400 hold KTOS into 9 Dec, each read over its take-profit of $50 during the day, and it closed at
    // $49: the running pullback's trade of 1 Dec and the drift's of 2 Dec are still held and say so, though the new high's account
    // sold the KTOS it listed on the drift's own night, the pullback's revision 2 its KTOS of 21 Nov and the picker its KTOS of
    // 23 Nov, whose rows alone are silent.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    [Fact]
    public void OneAccountsSaleTonightNeverSilencesAnothersTakeProfitLineAnEarlierRevisionsIncluded()
    {
        var night = new DateOnly(2026, 12, 9);
        var driftWho = SetupNames.WhoOf(DriftRule.Name, "S&P 400");
        var pickerWho = OrderChanges.Picker + " on the S&P 400";
        PaperTrade Held(DateOnly listed) => new("KTOS", listed.AddDays(1), 45m, 42m, null, null, null, 1, Listed: listed, Target: 50m);
        PaperTrade Sold(DateOnly listed) => Held(listed) with { Ended = night, Sale = 50.20m };
        var highWho = SetupNames.WhoOf("high", "S&P 400");
        var (running, drift, high, earlier, picked) = (Held(new(2026, 12, 1)), Held(new(2026, 12, 2)), Sold(new(2026, 12, 2)), Sold(new(2026, 11, 21)), Sold(new(2026, 11, 23)));
        AccountOrders[] accounts =
        [
            new(PullbackOnTheMidCaps, false, [running], [], "pullback") { Walked = [new PaperTaken(running, 20, null)], EarlierWalked = [new PaperTaken(earlier, 20, null)], Revisions = MidCapRevisions },
            new(driftWho, false, [drift], [], DriftRule.Name) { Walked = [new PaperTaken(drift, 20, null)] },
            new(highWho, false, [high], [], "high") { Walked = [new PaperTaken(high, 20, null)] },
        ];
        var index = new IndexOrders("MID", "S&P 400", [], accounts, [], new Dictionary<string, decimal>(StringComparer.Ordinal) { ["KTOS"] = 49m })
        {
            PickerAccounts = [new PickerAccountOrders(pickerWho, [new PickerOrder("KTOS", picked.ListedOn, null, picked, null, null) { Shares = 20 }])],
        };
        ReachedRow Row(string who, PaperTrade trade) => new("MID", ReachChecks.TakeProfit, who, "KTOS", trade.ListedOn, 50m, 50.40m, new TimeOnly(10, 0));

        string[] Lines(params ReachedRow[] reached) => [.. OrderChanges.Of(night, night.AddDays(-1), [index], [], reached).Of(OrderChanges.RoseOver).Select(change => change.Words)];
        string Still(string who) => $"KTOS, {who}: rose past its take-profit of $50.00 during the day, the 10 am check reading its high at $50.40; closed at $49.00, under its take-profit: still held";

        Assert.Equal([Still(PullbackOnTheMidCaps), Still(driftWho)], Lines(Row(PullbackOnTheMidCaps, running), Row(driftWho, drift), Row(highWho, high), Row(PullbackOnTheMidCaps, earlier), Row(pickerWho, picked)));
    }

    // The picker of the S&P 400 holds KTOS from three nights, each read over its take-profit of $50 during 9 Dec, and it closed at
    // $51. The picker's walk marks no night an exit fired on. The pick that sells whole there sells at tomorrow's open, the one
    // that sells half there and trails the rest sells half, and the one whose half sold on 7 Dec still holds the rest: none is a
    // difference. A rule's trade its account did not set to sell on the same close still is.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    [Fact]
    public void APickersTradeClosedAtItsTakeProfitSellsAtTomorrowsOpenAndIsNoDifference()
    {
        var night = new DateOnly(2026, 12, 9);
        var who = OrderChanges.Picker + " on the S&P 400";
        PaperTrade Held(DateOnly listed) => new("KTOS", listed.AddDays(1), 45m, 42m, null, null, null, 1, Listed: listed, Target: 50m);
        var whole = Held(new(2026, 12, 1));
        var half = Held(new(2026, 12, 2)) with { Trail = 3m };
        var halved = Held(new(2026, 12, 3)) with { Trail = 3m, HalfSoldOn = new DateOnly(2026, 12, 7), HalfSale = 50.20m };
        var rule = Held(new(2026, 12, 1));
        var index = new IndexOrders("MID", "S&P 400", [], [new(PullbackOnTheMidCaps, false, [rule], [], "pullback") { Walked = [new PaperTaken(rule, 20, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal) { ["KTOS"] = 51m })
        {
            PickerAccounts = [new PickerAccountOrders(who, [.. new[] { whole, half, halved }.Select(trade => new PickerOrder("KTOS", trade.ListedOn, null, trade, null, null) { Shares = 20 })])],
        };
        ReachedRow Row(string account, PaperTrade trade) => new("MID", ReachChecks.TakeProfit, account, "KTOS", trade.ListedOn, 50m, 51.20m, new TimeOnly(10, 0));

        var summary = OrderChanges.Of(night, night.AddDays(-1), [index], [], [Row(who, whole), Row(who, half), Row(who, halved), Row(PullbackOnTheMidCaps, rule)]);

        Assert.Equal(
            ["sells at tomorrow's open", "half of it sells at tomorrow's open", "half sold on Mon 7 Dec, the rest still held"],
            summary.Of(OrderChanges.RoseOver).Select(change => change.Words[(change.Words.IndexOf("at or over it: ", StringComparison.Ordinal) + "at or over it: ".Length)..]));
        Assert.EndsWith(OrderChanges.NotSetToSell, Assert.Single(summary.Of(OrderChanges.Differs)).Words, StringComparison.Ordinal);
    }

    // A book's own reason for a sale reads as a sentence in each place that says it after a price: SN, sold from Quality on 3 Dec
    // as it left the S&P 400, in the night's order changes, in its state, in a state an earlier night stored with the reason
    // after "on", and on its page. A walk's own reasons stand after "on" as they did, and no reason a book stores is left there.
    [Fact]
    public void ABooksOwnReasonForASaleReadsAsASentenceWhereverTheSaleIsSaid()
    {
        var night = new DateOnly(2026, 12, 3);
        var who = SetupNames.WhoOf("quality", "S&P 400");
        var trade = new PaperTrade("SN", new DateOnly(2026, 11, 17), 100m, null, night, 104m, null, 1, Listed: new DateOnly(2026, 11, 16), Outcome: EquityBrief.Core.Books.OwnExit.LeftTheIndex);
        var index = new IndexOrders("MID", "S&P 400", [], [new(who, true, [trade], [], "quality") { Walked = [new PaperTaken(trade, 10, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var state = Assert.Single(OrderStatuses.Of(index, night, true));
        var stored = state with { StoredWords = "Sold on 3 Dec at $104.00, 10 shares, on left the index" };

        Assert.Equal($"SN, {who}: sold at $104.00 as it left the index, +4.0% in price", Assert.Single(OrderChanges.Of(night, night.AddDays(-1), [index], []).Of(OrderChanges.Sold)).Words);
        Assert.Equal("Sold on 3 Dec at $104.00, 10 shares, as it left the index", state.Words);
        Assert.Equal(state.Words, stored.Words);
        Assert.Equal(
            "Bought 17 Nov at $100.00, sold 3 Dec at $104.00 as it left the index",
            Assert.Single(StockPlans.Of("SN", new OrderStatusBook(night, true, [state]), 104m, [], null, null, _ => null, "400").Every).What);

        Assert.Equal(
            ["at the next open after closing under its stop", "at the next open after closing under its trailing stop of $41.00", "at the next open after closing under its stop", "on its take-profit", "on its time limit", "as it no longer qualified", "as it was no longer the leader", "as its score fell", "on a close under its 200-day average"],
            new[] { "its stop", "its trailing stop of $41.00", RuleWording.TakeProfit.UnderItsStop, RuleWording.TakeProfit.TookProfit, ImprovingRule.TimeLimit, EquityBrief.Core.Books.OwnExit.NoLongerQualifies, EquityBrief.Core.Books.OwnExit.NoLongerTheLeader, ImprovingRule.ScoreFell, RuleWording.ImprovingRule.UnderItsAverage }.Select(why => OrderChanges.SoldOn(why)));
    }

    // A sale a close decided says when it sold and names the stop it closed under, whatever the page it is said on: AAA sold whole
    // at 93 under its stop of 95; HLF, bought at 100, its half sold at 110 and the rest at 98 under its stop, raised to its buy; and
    // SN, held by Quality, sold at the close of the day it closed under its stop of 90. Each is said in the night's order changes,
    // in its state, in a state an earlier night stored saying "on its stop", and on its closed row; and a line a night stored
    // before is drawn in the same words with no stop it did not name.
    // see: A sale on a close says when it sold and names the stop it closed under
    [Fact]
    public void ASaleACloseDecidedNamesTheStopItClosedUnderAndWhenItSold()
    {
        var night = new DateOnly(2026, 12, 9);
        var listed = new DateOnly(2026, 11, 13);
        var qualityWho = SetupNames.WhoOf("quality", "S&P 400");
        var whole = new PaperTrade("AAA", listed.AddDays(3), 100m, 95m, night, 93m, null, 1, Listed: listed, Target: 120m);
        var half = new PaperTrade("HLF", listed.AddDays(3), 100m, 95m, night, 104m, null, 1, Listed: listed, Trail: 5m) { HalfSoldOn = new DateOnly(2026, 12, 1), HalfSale = 110m, RestSale = 98m };
        var book = new PaperTrade("SN", listed.AddDays(3), 100m, null, night, 89m, null, 1, Listed: listed, Outcome: RuleWording.TakeProfit.UnderItsStop) { ExitStop = 90m };
        var index = new IndexOrders(
            "MID",
            "S&P 400",
            [],
            [
                new(PullbackOnTheMidCaps, false, [whole], [], "pullback") { Walked = [new PaperTaken(whole, 10, null)] },
                new(qualityWho, true, [book], [], "quality") { Walked = [new PaperTaken(book, 10, null)] },
            ],
            [],
            new Dictionary<string, decimal>(StringComparer.Ordinal));
        var states = OrderStatuses.Of(index, night, true).ToDictionary(state => state.Ticker, StringComparer.Ordinal);

        const string Whole = "at the next open after closing under its stop of $95.00";
        const string Book = "at the close of the day it closed under its stop of $90.00";

        Assert.Equal(
            [$"AAA, {PullbackOnTheMidCaps}: sold at $93.00 {Whole}, -7.0% in price", $"SN, {qualityWho}: sold at $89.00 {Book}, -11.0% in price"],
            OrderChanges.Of(night, night.AddDays(-1), [index], []).Of(OrderChanges.Sold).Select(change => change.Words).Order(StringComparer.Ordinal));
        Assert.Equal("Sold on 9 Dec at $93.00, 10 shares, " + Whole, states["AAA"].Words);
        Assert.Equal(states["AAA"].Words, (states["AAA"] with { StoredWords = "Sold on 9 Dec at $93.00, 10 shares, on its stop" }).Words);
        Assert.Equal("sold " + Whole, PaperAccount.Ended(whole, -1.4).Said);
        Assert.Equal("sold " + Book, PaperAccount.Ended(book, -0.11).Said);
        Assert.Equal((100m, 95m, 90m), (PaperAccount.StopAtSale(half), PaperAccount.StopAtSale(whole), PaperAccount.StopAtSale(book)));

        Assert.Equal(
            [
                "on its take-profit for half, at $110.00 on 1 Dec, and the rest at the next open after closing under its stop of $100.00",
                "on its take-profit for half, at $110.00 on 1 Dec, and the rest at the next open after closing under its trailing stop of $104.00",
            ],
            new[] { "its take-profit for half, at $110.00 on 1 Dec, and the rest on its stop", "its take-profit for half, at $110.00 on 1 Dec, and the rest on its trailing stop of $104.00" }.Select(why => OrderChanges.SoldOn(why, 100m)));

        // A line a night stored: its words said again, its other reasons and its other lines as they were.
        Assert.Equal(
            [
                "AAA, Pullback on the S&P 400: sold at $93.00 at the next open after closing under its stop, -7.0%",
                "TRL, New high on the S&P 500: sold at $102.00 at the next open after closing under its trailing stop of $103.00, +2.0%; 8 shares, $16",
                "BBB, Pullback on the S&P 400: sold at $121.00 on its take-profit, +21.0%",
            ],
            new[]
            {
                "AAA, Pullback on the S&P 400: sold at $93.00 on its stop, -7.0%",
                "TRL, New high on the S&P 500: sold at $102.00 on its trailing stop of $103.00, +2.0%; 8 shares, $16",
                "BBB, Pullback on the S&P 400: sold at $121.00 on its take-profit, +21.0%",
            }.Select(words => OrderChanges.LineAsDrawn(words, atThatClose: false)));
    }
}
