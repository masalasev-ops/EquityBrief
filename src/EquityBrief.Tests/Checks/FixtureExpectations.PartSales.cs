using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a trade that sells part of itself and holds the rest, worked by hand: where each part of a plan sold
// against the price its own walk came to; the account's cash, value and result on each side of the sale; the first buy that
// reads a sold part's money; the audit of an account that bought with it; the night's order lines; and the words a page reads
// the shares left and the result off.
// see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
public partial class FixtureExpectations
{
    static readonly DateOnly PartsListed = new(2026, 11, 30);

    // The weekdays from Tue 1 Dec 2026 to a day.
    static DateOnly[] PartSessions(DateOnly to) =>
        [.. Enumerable.Range(0, 60).Select(at => new DateOnly(2026, 12, 1).AddDays(at)).Where(day => day <= to && day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];

    // A pullback's trade of the S&P 400 filled at 100 with its stop at 90 and held at most 15 sessions, under a plan's sale.
    static PlannedTradeRow PartsRow(DateOnly filled, double[] staged, double? target, double? trail, bool half, bool thirds, bool keepLast) =>
        new("the live Bounce in an uptrend on the S&P 400", "MID", "pullback", "PRT", filled.AddDays(-1), 1, 100m, 90m, null, null, 15,
            new PlanOrder("the next open", PlanPoints.NextOpen, null, 0, PlanPoints.RuleStop, 90, null, 2, target, staged, trail, null, 15) { TakeProfit = 2, Placing = TakeProfitPlacing.Risk, Half = half, Thirds = thirds, KeepLast = keepLast },
            filled, 100m, false, null, null, null);

    // Four hundred made-up stretches of prices under each shape a plan sells in. Every trade's parts, each at the open it sold at,
    // and what was left at the open that ended it come to the price its walk came to; and on every night before its end the parts
    // read are the ones sold by then, with how much sells at the next open and the stop the next close is held to.
    [Fact]
    public void APlansPartsSellWhereItsWalkSellsThemWhateverItsShape()
    {
        var shapes = new (string Name, double[] Staged, double? Target, double? Trail, bool Half, bool Thirds, bool KeepLast)[]
        {
            ("half, then its time limit", [], null, null, true, false, false),
            ("half, then a target", [], 130, null, true, false, false),
            ("half, then two sale prices", [112, 126], null, null, true, false, false),
            ("half, keeping the last part", [110, 120], null, null, true, false, true),
            ("two sale prices, then the take-profit", [108, 116], null, null, false, false, false),
            ("in thirds", [], null, null, false, true, false),
            ("half, then a trailing price", [], null, 10, true, false, false),
        };

        DateOnly[] sessions = [.. Enumerable.Range(0, 20).Select(at => new DateOnly(2026, 9, 1).AddDays(at))];
        var parted = shapes.ToDictionary(shape => shape.Name, _ => 0);
        var random = new Random(24);

        for (var path = 0; path < 400; path++)
        {
            var (opens, closes) = (new double[sessions.Length], new double[sessions.Length]);

            opens[0] = 100;

            for (var at = 0; at < sessions.Length; at++)
            {
                closes[at] = Math.Round(opens[at] * (0.96 + (0.095 * random.NextDouble())), 4);

                if (at + 1 < sessions.Length)
                {
                    opens[at + 1] = Math.Round(closes[at] * (0.99 + (0.02 * random.NextDouble())), 4);
                }
            }

            TradedSession[] traded = [.. sessions.Select((session, at) => new TradedSession(session, opens[at], closes[at]))];

            foreach (var shape in shapes)
            {
                var row = PartsRow(sessions[0], shape.Staged, shape.Target, shape.Trail, shape.Half, shape.Thirds, shape.KeepLast);

                if (PlanPoints.Walk(closes, opens, 0, 100, 90, row.Order.SaleFrom(100, 90), 15) is not { } walked)
                {
                    continue;
                }

                var end = walked.Sessions;
                var whole = PlanParts.Of(row with { EndedOn = sessions[end], Sale = Statistic.ToPrice(walked.Sold) }, traded, sessions[^1]);

                parted[shape.Name] += whole.Sold.Count > 0 ? 1 : 0;

                Assert.InRange(Math.Abs(Statistic.FromPrice(PartSales.Blended(whole.Sold, Statistic.ToPrice(opens[end]))) - walked.Sold), 0, 1e-6);

                for (var night = 0; night < end; night++)
                {
                    var read = PlanParts.Of(row, traded, sessions[night]);
                    PartSale[] sold = [.. whole.Sold.Where(part => part.On <= sessions[night])];
                    var before = sold.Length > 0 ? sold[^1].Sold : 0m;
                    var next = whole.Sold.Where(part => part.On == sessions[night + 1]).Select(part => part.Sold - before).SingleOrDefault();

                    Assert.Equal(sold, read.Sold);
                    Assert.Equal(Math.Round(next, 12), Math.Round(read.Firing, 12));
                    Assert.Equal(whole.Sold.Any(part => part.Raises && part.On <= sessions[night + 1]) ? 100m : null, read.Stands);
                }
            }
        }

        // Every shape sold a part on enough of the stretches for the two to be held to each other.
        Assert.All(parted, shape => Assert.True(shape.Value >= 50, $"{shape.Key}: {shape.Value} of 400"));
    }

    // Half at 120, then the rest at its time limit, the sessions written out: filled at 100 on Tue 1 Dec with its stop at 90, a
    // close of 121 on 3 Dec, so half sells at the open of 4 Dec, 122, and the stop on the rest moves to 100. On the night of 3 Dec
    // half is set to sell and the stop stands at 100 already; from 4 Dec it holds half, names no further price, and is read by the
    // pages with no take-profit and its stop at its buy. A close of 99.50 on 8 Dec is under that stop and not under its first.
    [Fact]
    public void ATradesStopStandsAtItsBuyOnceItsHalfHasSoldAndItsNextCloseIsHeldThere()
    {
        var sessions = PartSessions(new(2026, 12, 8));
        double[] opens = [100, 104, 110, 122, 118, 103];
        double[] closes = [103, 109, 121, 119, 104, 99.5];
        TradedSession[] traded = [.. sessions.Select((session, at) => new TradedSession(session, opens[at], closes[at]))];
        var row = PartsRow(sessions[0], [], null, null, true, false, false);
        PlannedTradeRow On(int at) => row with { Parts = PlanParts.Of(row, traded, sessions[at]) };
        (DateOnly Session, decimal Close)[] closed = [.. traded.Select(one => (one.Session, Statistic.ToPrice(one.Close)))];

        Assert.Equal((0m, (decimal?)120m, (decimal?)null, 0), (On(1).Parts.Firing, PlannedTrades.TakeProfitNow(On(1)), On(1).Parts.Stands, On(1).Parts.Sold.Count));
        Assert.Equal((0.5m, (decimal?)100m, 0), (On(2).Parts.Firing, PlannedTrades.StopNow(On(2)), On(2).Parts.Sold.Count));
        Assert.Equal([new PartSale(sessions[3], 122m, 0.5m, true)], On(3).Parts.Sold);
        Assert.Equal((0m, (decimal?)null, (decimal?)100m, 0.5m), (On(3).Parts.Firing, PlannedTrades.TakeProfitNow(On(3)), PlannedTrades.StopNow(On(3)), On(3).Parts.Held));
        Assert.Equal("half sold on 4 Dec at $122.00", PlannedTrades.TakeProfitFromWords(On(3)));

        Assert.Null(PlannedTrades.Fired(On(4), closed, sessions[4]));
        Assert.Equal((sessions[5], PickStates.Stopped), PlannedTrades.Fired(On(5), closed, sessions[5]));
        Assert.Null(PlannedTrades.Fired(row, closed, sessions[5]));
    }

    // A book's 51 shares bought at $98 on Tue 1 Dec, half sold at $120 on 8 Dec, the stock at $130 since. The half is 25 shares,
    // the odd one kept, and paid in $3,000 less half its round trip of 20 cents a share: the account holds $97,994.40 in cash and 26
    // shares worth $3,380, $101,374.40 in all and $1,374.40 up. Before the sale it held the 51, at $100. Once the rest sells at $125
    // the trade made $1,241.80, the two parts at their own shares and never 51 at their middle.
    [Fact]
    public void AHalfSoldTradeIsItsCashAndTheSharesLeftInItsAccountAndItsResultCountsBoth()
    {
        var (halved, night) = (new DateOnly(2026, 12, 8), new DateOnly(2026, 12, 10));
        var sessions = PartSessions(night);
        var account = new AccountSettings(100_000m, 1m, PaperAccount.AccountCap);
        decimal? Close(string ticker, DateOnly session) => session >= halved ? 130m : 100m;
        var trade = new PaperTrade("FTNT", sessions[0], 98m, null, null, null, 0.20m, 1, BookHoldings: 20, Listed: PartsListed) { ExitStop = 98m, HalfSoldOn = halved, HalfSale = 120m };

        var walk = PaperAccount.Walk(account, [trade], sessions, Close);
        var row = Assert.Single(PaperStatement.Of(walk, account.Size, Close).Trades);

        Assert.Equal((100_096.90m, 101_374.40m), (Cents(walk.Values[4].Value), Cents(walk.Values[^1].Value)));
        Assert.Equal((97_994.40m, 2_548m, 1), (walk.Cash, walk.Invested, walk.Open));
        Assert.Equal((51L, 26L, 2_997.50m, 5_003.10m), (row.Shares, row.Left, row.Paid, row.Cost));
        Assert.Equal((3_380m, 1_374.40m, 130m), (Cents(row.Worth), Cents(row.Result), Cents(row.Price)));

        // Its return so far counts the half at 120 and the rest at 130, a middle of 125 over its buy of 98.
        Assert.Equal(27.0 / 98, PaperAccount.Position(trade, night, sessions, Close, 2).Fraction!.Value, 9);

        // Over the account's 51 shares as its statement counts them, the 25 sold at 120 and the 26 left at 130: 6,380 over 51
        // shares bought at 98, so 1,382 over 4,998.
        Assert.Equal(1382.0 / 4998, PaperAccount.Position(trade, night, sessions, Close, 2, shares: 51).Fraction!.Value, 9);
        Assert.Equal(6380m / 51, PartSales.Blended(trade, night, 130m, 51));

        var sold = trade with { Ended = night, Sale = 122.50m, RestSale = 125m };
        var after = PaperAccount.Walk(account, [sold], sessions, Close);

        Assert.Equal(1_241.80m, PartSales.Made(sold, 51));
        Assert.Equal(125m, PartSales.RestOf(sold with { RestSale = null }));
        Assert.Equal((101_241.80m, 101_241.80m, 0), (after.Values[^1].Value, after.Cash, after.Open));
        Assert.Equal(1_241.80m, Assert.Single(PaperStatement.Of(after, account.Size, Close).Trades).Result);

        // A trade selling whole reads as it did, and a round trip not read is counted as none.
        Assert.Equal((0, 40L, 0m, 400m), (PartSales.Of(sold with { HalfSoldOn = null, HalfSale = null }).Count, PartSales.Left(trade with { HalfSoldOn = null }, 40, night), PartSales.Paid(trade with { HalfSoldOn = null }, 40, night), PartSales.Made(sold with { HalfSoldOn = null, HalfSale = null, RoundTrip = null, Sale = 108m }, 40)));

        static decimal Cents(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }

    // An account of $10,000 risking a tenth a trade puts all of it in 100 shares at $100, whose half sells at $120 on 14 Dec. A
    // stock at $50 with its stop at $40 is listed for the open of 17 Dec and again for the one of 18 Dec. Until 17 Dec a part's
    // money came in with the trade's end, so that buy finds no cash and stands skipped as it was; from 18 Dec the $6,000 is
    // there, the account worth $11,000 at cost, and a tenth of it at risk buys 110 shares.
    [Fact]
    public void ASoldPartsMoneyBuysFromTheEighteenthOfDecemberOnAndEveryEarlierBuyStandsAsItWasDecided()
    {
        Assert.Equal(new DateOnly(2026, 12, 18), PaperAccount.PartsPaidInFrom);

        var sessions = PartSessions(new(2026, 12, 22));
        var account = new AccountSettings(10_000m, 10m, 1m);
        var held = new PaperTrade("HELD", sessions[0], 100m, 90m, null, null, null, 1, Listed: PartsListed) { HalfSoldOn = new DateOnly(2026, 12, 14), HalfSale = 120m };
        PaperTrade Next(int day) => new("NEXT", new DateOnly(2026, 12, day), 50m, 40m, null, null, null, 1, Listed: new DateOnly(2026, 12, day - 1));
        decimal? Close(string ticker, DateOnly session) => ticker == "NEXT" ? 50m : session >= new DateOnly(2026, 12, 14) ? 130m : 100m;

        var before = PaperAccount.Walk(account, [held, Next(17)], sessions, Close);
        var after = PaperAccount.Walk(account, [held, Next(18)], sessions, Close);

        Assert.Equal([(100L, (string?)null), (0L, PaperAccount.UnderTheCash)], before.Trades.Select(one => (one.Shares, one.Skipped)));
        Assert.Equal([(100L, (string?)null), (110L, (string?)null)], after.Trades.Select(one => (one.Shares, one.Skipped)));

        // The money is drawn in both from the day the half sold: $6,000 and 50 shares at $130, and in the second $500 once the
        // 110 are bought.
        Assert.Equal((6_000m, 5_000m, 12_500m), (before.Cash, before.Invested, before.Values[^1].Value));
        Assert.Equal((500m, 10_500m, 12_500m), (after.Cash, after.Invested, after.Values[^1].Value));

        // The plan's own parts, a third at $115 and two thirds by the second, are paid in each on its own day.
        var thirds = held with { HalfSoldOn = null, HalfSale = null, Parts = [new PartSale(new(2026, 12, 8), 115m, 1m / 3m, true), new PartSale(new(2026, 12, 10), 120m, 2m / 3m, true)] };
        var parted = PaperAccount.Walk(account, [thirds], sessions, (_, _) => 100m);

        Assert.Equal((3_795m, 7_755m, 34L), (parted.Values.Single(one => one.Session == new DateOnly(2026, 12, 8)).Value - 6_700m, parted.Cash, PartSales.Left(thirds, 100, sessions[^1])));
    }

    // The audit works an account's cash again by the same date: $7,500 in one stock whose half sold at $60 on 8 Dec and $2,500 in
    // another leave nothing free to a buy on 17 Dec, and $4,500 to one on 18 Dec, when the account is worth $10,750 at cost and 22
    // shares at $50 pass its tenth where 21 do not.
    [Fact]
    public void TheAuditReadsASoldPartsMoneyAndTheSharesLeftFromTheSameDayTheAccountsDo()
    {
        var first = AuditTrade("FIRST", new(2026, 11, 1), new(2026, 11, 2), 50m, null) with { HalfSoldOn = new DateOnly(2026, 12, 8), HalfSale = 60m };
        string[] Next(int day, long shares) => AuditLines(AuditAccount(
            AccountAudit.RuleAccount,
            [Took(first, 150), Took(AuditTrade("OTHER", new(2026, 11, 2), new(2026, 11, 3), 50m, null), 50), Took(AuditTrade("NEXT", Dec(day - 1), Dec(day), 50m, null), shares)],
            settings: AuditSettings(10_000m)));

        Assert.Equal([$"{Audited} | NEXT | 2026-12-17 | No buy without the cash (from its first day) | cost $1,000 with $0 in cash"], Next(17, 20));
        Assert.Empty(Next(18, 21));
        Assert.Equal([$"{Audited} | NEXT | 2026-12-18 | At most 10% of the account in one stock, counting what it holds (from 7 Nov 2026) | $1,100 in the stock, 10.2% of $10,750"], Next(18, 22));
    }

    // The night's order changes over a pullback's 41 shares bought at $100, half sold at $120 at the open of 8 Dec: the sale is
    // listed that night with its 20 shares, what they made and the stop on the 21 left, and on no other night; a picker's half is
    // listed the same way, at the trailing price its rest stands at; and a trade that sold whole that night is listed once.
    [Fact]
    public void APartSoldOnTheNightIsListedAsSoldWithWhatIsLeftAndOnNoOtherNight()
    {
        var night = new DateOnly(2026, 12, 8);
        var picker = OrderChanges.Picker + " on the S&P 400";
        var trade = new PaperTrade("PRT", new(2026, 12, 1), 100m, 90m, null, null, null, 1, Listed: PartsListed) { Parts = [new PartSale(night, 120m, 0.5m, true)], StandsAt = 100m };
        var pick = new PaperTrade("PCK", new(2026, 12, 1), 50m, 45m, null, null, null, 1, Listed: PartsListed, Target: 60m, Trail: 5m) { HalfSoldOn = night, HalfSale = 61m, StandsAt = 56m };
        var whole = new PaperTrade("ALL", new(2026, 12, 1), 100m, 90m, night, 120m, null, 2, Listed: PartsListed);
        var index = new IndexOrders("MID", "S&P 400", [], [new(PullbackOnTheMidCaps, false, [trade, whole], [], "pullback") { Walked = [new PaperTaken(trade, 41, null), new PaperTaken(whole, 10, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal))
        {
            PickerAccounts = [new PickerAccountOrders(picker, [new PickerOrder("PCK", PartsListed, null, pick, null, null) { Shares = 10 }])],
        };
        IReadOnlyList<string?> Sold(DateOnly on) => [.. OrderChanges.Of(on, on.AddDays(-1), [index], []).Of(OrderChanges.Sold).Where(change => change.Ticker != "ALL").Select(change => change.Sized)];

        Assert.Equal(
            [
                $"PRT, {PullbackOnTheMidCaps}: sold half at $120.00 on its take-profit, and holds the rest with its stop at $100.00; 20 of 41 shares, +$400.00",
                $"PCK, {picker}: sold half at $61.00 on its take-profit, and holds the rest with its stop at $56.00; 5 of 10 shares, +$55.00",
            ],
            Sold(night));
        Assert.Empty(Sold(new(2026, 12, 9)));
        Assert.Single(OrderChanges.Of(night, night.AddDays(-1), [index], []).Of(OrderChanges.Sold), change => change.Ticker == "ALL");
    }

    // A fill whose take-profit sells half says so and is copied to a broker for half: a Quality book's 41 shares of the S&P 500,
    // whose exit sells half, and a picker's 41 that trail the rest. The S&P 600's Quality, whose exit sells the whole, is copied
    // for the whole.
    [Fact]
    public void AFillWhoseTakeProfitSellsHalfIsCopiedToABrokerForHalfItsShares()
    {
        var night = new DateOnly(2026, 12, 8);
        var picker = OrderChanges.Picker + " on the S&P 500";
        var book = new PaperTrade("BOK", night, 100m, null, null, null, null, 1, BookHoldings: 20, Listed: night.AddDays(-1), Target: 148m) { ExitStop = 84m };
        var pick = new PaperTrade("PCK", night, 100m, 90m, null, null, null, 1, Listed: night.AddDays(-1), Target: 120m, Trail: 10m);
        IndexOrders On(string code, string name) => new(code, name, [], [new(SetupNames.WhoOf("quality", name), true, [book], [], "quality") { Walked = [new PaperTaken(book, 41, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal))
        {
            PickerAccounts = [new PickerAccountOrders(picker, [new PickerOrder("PCK", pick.ListedOn, null, pick, null, null) { Shares = 41 }])],
        };
        OrderChange Filled(string code, string name, string ticker) => Assert.Single(OrderChanges.Of(night, night.AddDays(-1), [On(code, name)], []).Of(OrderChanges.Filled), change => change.Ticker == ticker);

        Assert.True(BookExits.Of("quality", "GSPC").Half);
        Assert.False(BookExits.Of("quality", "SML").Half);

        Assert.Equal(["Sell 41 BOK if it closes below $84.00", "Sell 20 BOK limit $148.00"], Filled("GSPC", "S&P 500", "BOK").Row!.BrokerLines("BOK"));
        Assert.Equal(["Sell 41 BOK if it closes below $84.00", "Sell 41 BOK limit $148.00"], Filled("SML", "S&P 600", "BOK").Row!.BrokerLines("BOK"));
        Assert.EndsWith("sells at the close of a day that closes below $84.00, and half of it at the close of a day that closes at or above $148.00", Filled("GSPC", "S&P 500", "BOK").Words, StringComparison.Ordinal);

        Assert.Equal(["Sell 41 PCK if it closes below $90.00", "Sell 20 PCK limit $120.00"], Filled("GSPC", "S&P 500", "PCK").Row!.BrokerLines("PCK"));
        Assert.EndsWith("sells at the next open after a close below $90.00, a stop raised as the price climbs and never lowered, and half of it at the next open after a close at or above $120.00", Filled("GSPC", "S&P 500", "PCK").Words, StringComparison.Ordinal);
    }

    // A plan's fill of 41 shares with its stop at $90: copied to a broker for the half its walk sells at twice its risk, $120; for
    // a third at the first of two sale prices under it, $110; and for the whole where its plan sells in no parts.
    [Fact]
    public void APlansFillIsCopiedToABrokerForThePartItsWalkSellsFirst()
    {
        var night = new DateOnly(2026, 12, 8);

        OrderChange Filled(double[] staged, bool half)
        {
            var row = PartsRow(night, staged, null, null, half, false, false);
            var trade = new PaperTrade("PRT", night, 100m, 90m, null, null, null, 1, Listed: row.Listed, Target: PlannedTrades.TakeProfitOf(row));
            var index = new IndexOrders("MID", "S&P 400", [row], [new(PullbackOnTheMidCaps, false, [trade], [], "pullback") { Walked = [new PaperTaken(trade, 41, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal));

            return Assert.Single(OrderChanges.Of(night, night.AddDays(-1), [index], []).Of(OrderChanges.Filled), change => change.Ticker == "PRT");
        }

        var (halved, staged, whole) = (Filled([], true), Filled([110, 115], false), Filled([], false));

        Assert.Equal(["Sell 41 PRT if it closes below $90.00", "Sell 20 PRT limit $120.00"], halved.Row!.BrokerLines("PRT"));
        Assert.Equal(["Sell 41 PRT if it closes below $90.00", "Sell 13 PRT limit $110.00"], staged.Row!.BrokerLines("PRT"));
        Assert.Equal(["Sell 41 PRT if it closes below $90.00", "Sell 41 PRT limit $120.00"], whole.Row!.BrokerLines("PRT"));
        Assert.EndsWith("below $90.00, and half of it at the next open after a close at or above $120.00", halved.Words, StringComparison.Ordinal);
        Assert.EndsWith("below $90.00, and a third of it at the next open after a close at or above $110.00", staged.Words, StringComparison.Ordinal);
        Assert.EndsWith("below $90.00 or at or above $120.00", whole.Words, StringComparison.Ordinal);
    }

    // A pullback's trade bought at $100 with its stop at $90 and sold on 10 Dec, half of it at $120 two sessions before. Where
    // that was its take-profit the stop on the rest stood at the buy, so its sale names the $100 its close was under; where it was
    // a sale price of its plan's, which moves no stop, it names the $90.
    [Fact]
    public void ASaleNamesThePartsSoldBeforeItAndTheStopTheRestStoodAt()
    {
        var night = new DateOnly(2026, 12, 10);

        string Said(bool raises, decimal rest)
        {
            var trade = new PaperTrade("PRT", new(2026, 12, 1), 100m, 90m, night, (120m + rest) / 2m, null, 1, Listed: PartsListed) { Parts = [new PartSale(new(2026, 12, 8), 120m, 0.5m, raises)], EndedBy = PlanPoints.Stopped };
            var index = new IndexOrders("MID", "S&P 400", [], [new(PullbackOnTheMidCaps, false, [trade], [], "pullback") { Walked = [new PaperTaken(trade, 41, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal));

            return Assert.Single(OrderChanges.Of(night, night.AddDays(-1), [index], []).Of(OrderChanges.Sold)).Words;
        }

        Assert.Equal($"PRT, {PullbackOnTheMidCaps}: sold at $109.00 on its take-profit for half, at $120.00 on Tue 8 Dec, and at the next open after closing under its stop of $100.00 for the rest, at $98.00, +9.0% in price", Said(true, 98m));
        Assert.Equal($"PRT, {PullbackOnTheMidCaps}: sold at $104.00 on its first sale price for half, at $120.00 on Tue 8 Dec, and at the next open after closing under its stop of $90.00 for the rest, at $88.00, +4.0% in price", Said(false, 88m));
    }

    // The stop a trade is drawn with over its nights: a plan's stands at the $90 it was placed with until the night its half sold
    // and at its buy of $100 from then, once it has ended as well; and a pick measured on its own counts each share at the price it
    // sold at, 33 bought at $300 with 16 sold at $330 and 17 at $306, $582 where 33 at the middle of the two would say $594.
    [Fact]
    public void ATradesStopStandsAtItsBuyFromItsHalfsSaleOnAndAPickOnItsOwnCountsEachShare()
    {
        var halved = new DateOnly(2026, 12, 8);
        var sessions = PartSessions(new(2026, 12, 10));
        var ended = new PaperTrade("PRT", sessions[0], 100m, 90m, sessions[^1], 109m, null, 1, Listed: PartsListed) { Parts = [new PartSale(halved, 120m, 0.5m, true)] };
        decimal? Stands(PaperTrade trade, DateOnly on) => PaperAccount.RaisedStop(trade, on, sessions, (_, _) => 100m);

        Assert.Equal((90m, 100m, 100m), (Stands(ended, halved.AddDays(-1)), Stands(ended, halved), Stands(ended, sessions[^1])));
        Assert.Equal(90m, Stands(ended with { Parts = [new PartSale(halved, 120m, 0.5m, false)] }, sessions[^1]));

        // Of 41 bought at $100 with the stop at $90, 20 sold at a sale price that moves no stop leave 21 at risk of $10 each.
        var staged = ended with { Ended = null, Sale = null, Parts = [new PartSale(halved, 120m, 0.5m, false)] };

        Assert.Equal((410m, 210m), (PaperAccount.AtRisk(staged with { Parts = [] }, 41)!.Value, PaperAccount.AtRisk(staged, 41)!.Value));

        // The S&P 500's cell of a plan's trade, and the page list's trade read off it, carry the part sold and the stop its rest
        // stands at, and no stop once it ended.
        var cell = new PickCell("PRT", null, PartsListed, "pullback", 100m, 90m, null, PickStatus.Open, 2, null, 1.0, null, null, sessions[^1], 109m, null, Family: "pullback", Setup: "Bounce in an uptrend");
        var waits = PartsRow(sessions[0], [], null, null, true, false, false);
        var parted = waits with { Owner = Core.Candidates.FamilyRecords.LivePrefix + "pullback rule", Listed = PartsListed, Order = waits.Order with { Entry = "1 typical days under the close", Window = 20 }, Parts = new PlanParts([new PartSale(halved, 120m, 0.5m, true)], 0m, null, 100m) };
        var (open, over) = (Assert.Single(PlannedTrades.Cells([cell], [parted], sessions[^1])), Assert.Single(PlannedTrades.Cells([cell], [parted with { EndedOn = sessions[^1], Sale = 98m }], sessions[^1])));

        Assert.Equal([new PartSale(halved, 120m, 0.5m, true)], open.Parts);
        Assert.Equal((90m, 100m, (decimal?)null), (open.Stop!.Value, open.StandsAt!.Value, open.Target));
        Assert.Null(over.StandsAt);

        var listed = Assert.Single(PaperBooks.Accounts(true, "S&P 500", sessions[^1], [], null, [], [open], []).Single(account => account is { Family: "pullback", Standing: PaperAccountView.Live }).Trades).Trade;

        Assert.Equal((new PartSale(halved, 120m, 0.5m, true), 100m), (Assert.Single(listed.Parts), listed.StandsAt!.Value));

        // The trade's state takes the stop at the buy and no further price off its plan, whatever levels its account holds it by.
        var held = new PaperTrade("PRT", sessions[0], 100m, 90m, null, null, null, 1, Listed: PartsListed, Target: 120m);
        var index = new IndexOrders("MID", "S&P 400", [parted], [new(PullbackOnTheMidCaps, false, [held], [], "pullback") { Walked = [new PaperTaken(held, 41, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var state = Assert.Single(OrderStatuses.Of(index, sessions[^1], true));

        Assert.Equal((100m, (decimal?)null), (state.Stop!.Value, state.TakeProfit));

        var pick = PickerAccounts.OnItsOwn(new PaperTrade("ODD", sessions[0], 300m, 290m, sessions[^1], 318m, null, 1, Listed: PartsListed, Target: 330m, Trail: 10m) { HalfSoldOn = halved, HalfSale = 330m, RestSale = 306m })!;

        Assert.Equal((33L, 9_900m, (decimal?)330m, (decimal?)582m), (pick.Shares, pick.Cost, pick.Risk, pick.Dollars));
    }

    // A check of 9 Dec read PRT over the $120 its plan sells half at and it closed at $121, its account marking no sale since it
    // holds the rest: half sells at the next open, or sold on 8 Dec with the rest still held, and neither is a difference; a trade
    // whose plan sells no part there is one still. A picker's trade that sells half and trails sells the whole on its last day.
    // Between its sale and its end that pick's state stands at its trailing price with no further take-profit.
    [Fact]
    public void APartSoldPastAPriceIsNoDifferenceAndAPickOnItsLastDaySellsWhole()
    {
        var night = new DateOnly(2026, 12, 9);
        var picker = OrderChanges.Picker + " on the S&P 400";
        var row = PartsRow(new(2026, 12, 1), [], null, null, true, false, false);
        var trade = new PaperTrade("PRT", new(2026, 12, 1), 100m, 90m, null, null, null, 1, Listed: row.Listed, Target: 120m);

        string[] Said(PlanParts parts, string list)
        {
            var index = new IndexOrders("MID", "S&P 400", [row with { Parts = parts }], [new(PullbackOnTheMidCaps, false, [trade], [], "pullback") { Walked = [new PaperTaken(trade, 20, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal) { ["PRT"] = 121m });

            return [.. OrderChanges.Of(night, night.AddDays(-1), [index], [], [new ReachedRow("MID", ReachChecks.TakeProfit, PullbackOnTheMidCaps, "PRT", row.Listed, 120m, 121.50m, new TimeOnly(10, 0))]).Of(list).Select(change => change.Words[(change.Words.IndexOf("at or over it", StringComparison.Ordinal) + "at or over it".Length)..])];
        }

        Assert.Equal([": half of it sells at tomorrow's open"], Said(new PlanParts([], 0.5m, 120m, null), OrderChanges.RoseOver));
        Assert.Equal([": half sold on 8 Dec at $120.50, the rest still held"], Said(new PlanParts([new PartSale(new(2026, 12, 8), 120.50m, 0.5m, true)], 0m, null, 100m), OrderChanges.RoseOver));
        Assert.Equal([OrderChanges.NotSetToSell], Said(PlanParts.None, OrderChanges.Differs));

        PaperTrade Picked(int cap) => new("PCK", new(2026, 12, 2), 50m, 45m, null, null, null, 1, Listed: new(2026, 12, 1), Target: 60m, Trail: 5m, Cap: cap);
        IndexOrders Holding(PaperTrade pick) => new("MID", "S&P 400", [], [], [], new Dictionary<string, decimal>(StringComparer.Ordinal) { ["PCK"] = 61m })
        {
            PickerAccounts = [new PickerAccountOrders(picker, [new PickerOrder("PCK", pick.ListedOn, null, pick, null, null) { Shares = 10 }])],
        };
        string Sells(int cap) => Assert.Single(OrderChanges.Of(night, night.AddDays(-1), [Holding(Picked(cap))], [], [new ReachedRow("MID", ReachChecks.TakeProfit, picker, "PCK", new(2026, 12, 1), 60m, 61.20m, new TimeOnly(10, 0))]).Of(OrderChanges.RoseOver)).Words;

        Assert.EndsWith("at or over it: half of it sells at tomorrow's open", Sells(20), StringComparison.Ordinal);
        Assert.EndsWith("at or over it: sells at tomorrow's open", Sells(5), StringComparison.Ordinal);

        OrderStatus Stated(PaperTrade pick) => Assert.Single(OrderStatuses.Of(Holding(pick), night, true));
        var (held, halved) = (Stated(Picked(20) with { StandsAt = 52m }), Stated(Picked(20) with { HalfSoldOn = new DateOnly(2026, 12, 8), HalfSale = 61m, StandsAt = 56m }));

        Assert.Equal((52m, (decimal?)60m, (string?)null), (held.Stop!.Value, held.TakeProfit, OrderStatuses.SoldSoFar(held.Words)));
        Assert.Equal((56m, (decimal?)null), (halved.Stop!.Value, halved.TakeProfit));
    }

    // What an open trade's state says of its sold part, and what the pages read back off those words, a night's record keeping
    // the words alone: a rule's 41 shares with 20 sold at $120, two parts of 30, a trade whose parts sold all it had, and a book's
    // half as it has said it. At a close of $130 the 41 come to 20 at 120 and 21 at 130, $125.12 a share.
    [Fact]
    public void WhatAStateSaysOfItsSoldPartIsReadBackAsItsSharesItsPriceAndItsResult()
    {
        var night = new DateOnly(2026, 12, 8);
        OrderStatus Stated(PaperTrade trade, long shares, bool book) =>
            Assert.Single(OrderStatuses.Of(new IndexOrders("MID", "S&P 400", [], [new(PullbackOnTheMidCaps, book, [trade], [], "pullback") { Walked = [new PaperTaken(trade, shares, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal)), night, true));

        var trade = new PaperTrade("PRT", new(2026, 12, 1), 100m, 90m, null, null, null, 1, Listed: PartsListed) { Parts = [new PartSale(night, 120m, 0.5m, true)], StandsAt = 100m };
        var half = Stated(trade, 41, false);

        Assert.Equal(("20 sold on 8 Dec at $120.00, 21 left", "20 sold on 8 Dec at $120.00, no price on the rest"), (OrderStatuses.SoldSoFar(half.Words), OrderStatuses.HalfTaken(half.Words)));
        Assert.Equal((41L, 100m, (decimal?)null), (half.Shares!.Value, half.Stop!.Value, half.TakeProfit));
        Assert.Equal(125.1220m, Math.Round(OrderStatuses.AtClose(half, 130m), 4));
        Assert.Equal((21L, 0m), (PartSales.Left(trade, 41, night), PaperAccount.AtRisk(trade, 41) ?? 0m));

        var two = Stated(trade with { Parts = [new PartSale(new(2026, 12, 4), 115m, 1m / 3m, true), new PartSale(night, 120m, 2m / 3m, true)], Target = 130m }, 30, false);

        Assert.Equal("10 sold on 4 Dec at $115.00 and 10 sold on 8 Dec at $120.00, 10 left", OrderStatuses.SoldSoFar(two.Words));
        Assert.Equal((1_150m + 1_200m + 1_250m) / 30m, OrderStatuses.AtClose(two, 125m));

        var none = Stated(trade with { Parts = [new PartSale(new(2026, 12, 4), 112m, 0.5m, true), new PartSale(night, 126m, 1m, false)] }, 30, false);

        Assert.Equal(("15 sold on 4 Dec at $112.00 and 15 sold on 8 Dec at $126.00, none left", "15 sold on 4 Dec at $112.00 and 15 sold on 8 Dec at $126.00, none left"), (OrderStatuses.SoldSoFar(none.Words), OrderStatuses.HalfTaken(none.Words)));
        Assert.Equal(119m, OrderStatuses.AtClose(none, 90m));

        var book = Stated(new PaperTrade("BOK", new(2026, 12, 1), 100m, null, null, null, null, 1, BookHoldings: 20, Listed: PartsListed) { ExitStop = 100m, HalfSoldOn = night, HalfSale = 120m }, 41, true);

        Assert.Equal(("Half sold on 8 Dec at $120.00, 21 shares left", "half sold on 8 Dec at $120.00, no price on the rest"), (OrderStatuses.SoldSoFar(book.Words), OrderStatuses.HalfTaken(book.Words)));
        Assert.Equal(125.1220m, Math.Round(OrderStatuses.AtClose(book, 130m), 4));

        // A trade holding the whole says none of it and comes to its close.
        var held = Stated(trade with { Parts = [], StandsAt = null, Target = 120m }, 41, false);

        Assert.Equal(((string?)null, (string?)null, 130m, 410m), (OrderStatuses.SoldSoFar(held.Words), OrderStatuses.HalfTaken(held.Words), OrderStatuses.AtClose(held, 130m), PaperAccount.AtRisk(trade with { Parts = [], StandsAt = null }, 41)));
    }

    // A pick selling half and trailing the rest, bought at 101 with its stop 3 under at 98 and its half at 107, gives up on a price
    // 3 behind its highest close from its buy on: after closes of 102, 104 and 105 it stands at 102, which every page draws as its
    // stop, and a close of 101 sells the whole at the next open with no half sold. Under closes no higher than 103.50 it stands at
    // 100.50, and 10 shares lose $5 if they sell there.
    // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
    [Fact]
    public void APickThatTrailsStandsAtItsTrailingPriceFromItsBuyAndCanSellWholeBeforeItsHalf()
    {
        PaperTrade Picked(double[] opens, double[] closes) => JudgeAccounts.Trade("TRL", 1, "2 weeks", JudgeMenu.HalfThenGiveUp, 2.0, AccountBars(opens, closes), _ => null)!;

        var open = Picked([100, 101, 103, 104], [100, 102, 104, 105]);

        Assert.Equal((98m, 102m, 102m, 107m), (open.Stop!.Value, open.StandsAt!.Value, PaperAccount.StopNow(open)!.Value, open.Target!.Value));
        Assert.Null(PaperAccount.AtRisk(open, 10));
        Assert.Equal("sells at the next open after a close below $102.00, a stop raised as the price climbs and never lowered, and half of it at the next open after a close at or above $107.00", OrderChanges.Exits(open, 0.5m));

        var lower = Picked([100, 101, 103, 103], [100, 102, 103.5, 103]);

        Assert.Equal((100.5m, 5m), (PaperAccount.StopNow(lower)!.Value, PaperAccount.AtRisk(lower, 10)!.Value));
        Assert.Null(Picked([100, 101], [100, 100.5]).StandsAt);

        var sold = Picked([100, 101, 103, 104, 101, 100.5], [100, 102, 104, 105, 101, 100]);

        Assert.Equal((100.5m, AccountNight.AddDays(5), 102m), (sold.Sale!.Value, sold.Ended!.Value, sold.GaveUpAt!.Value));
        Assert.Equal((null, null, null), (sold.HalfSoldOn, sold.HalfSale, sold.StandsAt));
    }

    // DCI's two cards as they are stored: their odds worked over 126 trading days under a Fundamentals rule of the S&P 400 registered
    // to hold 63. The row stands as it was stored and the card says both; an S&P 500 card worked over its rule's own 126 says
    // nothing more.
    // see: A card whose odds were worked over other days than its rule holds says both, and its stored row stays
    [Fact]
    public void ACardWorkedOverOtherDaysThanItsRuleHoldsSaysBothAndKeepsItsStoredOdds()
    {
        const string Said = "These odds were worked over 126 trading days, while its rule holds a trade for 63.";
        var stored = new PlanOddsView(2, 2, 4, 126, 250, 100, 90, 60, 0.31);
        var family = Core.Families.ImprovingRule.Name;
        DateOnly[] nights = [new(2026, 12, 3), new(2026, 12, 4)];
        var held = new Api.Reading.PlanOddsHeld(nights.SelectMany(night => new[] { "MID", "GSPC" }.Select(index => (index, night, family, "DCI"))).ToDictionary(key => key, _ => stored))
        {
            Works = true,
            Register = [FundamentalsHolding("MID", 63, new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero))],
        };

        Assert.Equal(Said, PlanOdds.OtherDays(126, 63));

        foreach (var night in nights)
        {
            var odds = held.For("MID", night, family, "DCI", null, 100m, 96m, 108m, null)!;

            Assert.Equal(stored, odds with { RuleHolds = null });
            Assert.Single(Regex.Matches(PlanOddsMark.Block(odds), Regex.Escape($"<p class=\"rnote\" data-other-days=\"63\">{Said}</p>")));
            Assert.Same(stored, held.For("GSPC", night, family, "DCI", null, 100m, 96m, 108m, null));
        }

        Assert.DoesNotContain("data-other-days", PlanOddsMark.Block(stored), StringComparison.Ordinal);
    }
}
