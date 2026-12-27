using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Verdicts;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the past trades a rule's account keeps though its average cannot count them, worked by hand over stocks
// that stand at $100 with a typical day of $2: one still held where the history ends, one whose stock's prices stopped while it
// was held and one while its order waited, one past 20 times its risk, and an order still waiting.
// see: A past trade still held or cut short or past 20 times its risk stands in its account, and none of the three is in an average
public partial class FixtureExpectations
{
    // Buys a typical day under the close within 10 sessions, at the rule's own stop, and takes profit at twice the risk from the buy.
    const string KeptPlan = "{\"plan_entry\": 5, \"plan_distance\": 1, \"plan_window\": 10, \"plan_stop\": 0, \"plan_sale\": 0, \"plan_take_profit\": 2, \"plan_take_profit_shape\": 1}";

    static DateOnly KeptDay(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // A stock at $100 between 99 and 101, with a day it falls to 97.50, the closes it stands at from a day on, and the last day it
    // is priced.
    static SweepSeries KeptStock(IReadOnlyList<DateOnly> calendar, string ticker, string? dips = null, string? moves = null, decimal to = 100m, string? ends = null)
    {
        SweepBar[] bars =
        [
            .. calendar.Where(day => ends is null || day <= KeptDay(ends)).Select(day =>
            {
                var close = moves is not null && day >= KeptDay(moves) ? to : 100m;

                return new SweepBar(day, close + 1m, dips is not null && day == KeptDay(dips) ? 97.5m : close - 1m, close, 1_000_000, close, close);
            }),
        ];

        return SweepColumns.Series(new SweepName(ticker, bars, [(null, null)], []), calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at));
    }

    // A long read over the stocks given, every one a member of the index on every session.
    static LoopRead KeptRead(SweepSeries[] series)
    {
        var calendar = ChangeCalendar();
        var members = new SweepBenchmark.Members([.. calendar.Select(_ => Enumerable.Range(0, series.Length).ToArray())], [.. calendar.Select((_, at) => Enumerable.Repeat(at, series.Length).ToArray())]);
        var companies = new HeavyweightHistory(new Dictionary<string, (string?, string?)>(), new Dictionary<string, IReadOnlyList<FiledCount>>(), new Dictionary<string, IReadOnlyList<FiledSplit>>(), [], []);

        return new LoopRead("GSPC", null!, series, [], members, companies, new Dictionary<string, IReadOnlyList<FiledIncome>>(), calendar, 0, LoopFolds.Of(calendar, calendar[^1]));
    }

    // The half of a rule stating the plan given, over the stocks and the picks given, each pick listed at a close of $100 with its
    // rule's stop at $95 and held 20 sessions at most: the session it sold on and its result less its benchmark, none for one the
    // walk gives no result.
    static VerdictHalf KeptHalf(string parameters, SweepSeries[] series, params (string Ticker, string Listed, string? Sold, double? Result, double Benchmark)[] picks)
    {
        var calendar = ChangeCalendar();
        var walked = new RuleTests.WalkedUnits(picks.Select(pick =>
        {
            var at = Array.IndexOf(calendar, KeptDay(pick.Listed));

            return new ExitProcedures.Walked(
                at,
                pick.Sold is { } sold ? Array.IndexOf(calendar, KeptDay(sold)) : null,
                new FamilyTrade(new FamilyListing(Array.FindIndex(series, one => one.Name.Ticker == pick.Ticker), at, at, 0, 0, 100, 95, double.NaN, double.NaN, 20), 2022, pick.Result, pick.Benchmark),
                string.Empty);
        }));
        const string Rule = "the live pullback rule";

        return VerdictWalks.HalfOf(
            VerdictHalf.Recent,
            KeptRead(series),
            [new RuleUnderTest(SetupFamilies.Pullback, Rule, RuleTests.Live, Rule, LoopProcedures.Risks, 10, walked)],
            [ChangeRow(1, Rule, parameters)],
            new Dictionary<string, LoopChange>(),
            SetupFamilies.Pullback,
            _ => { });
    }

    static VerdictLine KeptLine(VerdictHalf half)
    {
        var calendar = ChangeCalendar();

        return VerdictSums.Line("GSPC", SetupFamilies.Pullback, half, [.. calendar.Select(session => (session, 400m))], [.. calendar.Select(session => (session, 0.0))]);
    }

    // Five picks at $98, their stop $95, their take-profit $104. FFF sells at 105 for 1.40 risks of $5 against 0.15 and is the one trade
    // the average counts. EEE leaps to 230 and sells there for 26.40 against 0.40, a lead past 20. BBB closes at 103 on 28 January, its
    // last price: sold there less a round trip of 0.129 per cent, half on the 100 it was picked at and half on 105, which is
    // $0.132225, a price kept to four places. AAA is bought on 18 February and still held at 100. CCC never falls to $98 and its prices
    // stop on the seventh of its ten days; DDD still waits.
    //
    // The account: 102 EEE at 98 sold at 230 make $13,464; 115 FFF at 105, $805; 116 BBB at 102.8678, $564.66; 117 AAA stand $234 up.
    [Fact]
    public void APastTradeHeldStillOrCutShortOrPastTwentyRisksIsInItsAccountAndOutOfItsAverage()
    {
        var calendar = ChangeCalendar();
        var half = KeptHalf(
            KeptPlan,
            [
                KeptStock(calendar, "AAA", dips: "2022-02-18"),
                KeptStock(calendar, "BBB", dips: "2022-01-21", moves: "2022-01-24", to: 103m, ends: "2022-01-28"),
                KeptStock(calendar, "CCC", ends: "2022-01-28"),
                KeptStock(calendar, "DDD"),
                KeptStock(calendar, "EEE", dips: "2022-01-07", moves: "2022-01-10", to: 230m),
                KeptStock(calendar, "FFF", dips: "2022-01-14", moves: "2022-01-18", to: 105m),
            ],
            ("EEE", "2022-01-05", "2022-01-11", 26.4, 0.4),
            ("FFF", "2022-01-12", "2022-01-19", 1.4, 0.15),
            ("BBB", "2022-01-19", null, null, 0.0),
            ("CCC", "2022-01-19", null, null, 0.0),
            ("AAA", "2022-02-16", null, null, 0.0),
            ("DDD", "2022-02-24", null, null, 0.0));
        var picks = half.Picks.ToDictionary(pick => pick.Ticker, StringComparer.Ordinal);

        Assert.Equal(1, half.Counted);
        Assert.Equal(1.25, half.Edge!.Value, 12);

        var held = picks["AAA"];

        Assert.Equal((KeptDay("2022-02-18"), 98m, 95m), (held.Bought!.Value, held.Buy!.Value, held.Stop!.Value));
        Assert.True(held is { Sold: null, Sale: null, Edge: null, NoTrade: null, AtTheOpen: false });

        var cut = picks["BBB"];

        Assert.Equal((KeptDay("2022-01-21"), 98m, 95m), (cut.Bought!.Value, cut.Buy!.Value, cut.Stop!.Value));
        Assert.Equal((KeptDay("2022-01-31"), 102.8678m), (cut.Sold!.Value, cut.Sale!.Value));
        Assert.True(cut is { Edge: null, NoTrade: null });

        var past = picks["EEE"];

        Assert.True(past is { Outlying: true, Edge: null, NoTrade: null, Result: 26.4 });
        Assert.Equal((KeptDay("2022-01-11"), 230m), (past.Sold!.Value, past.Sale!.Value));

        Assert.Equal((PlanEnd.Unfilled, (DateOnly?)null), (picks["CCC"].NoTrade, picks["CCC"].Bought));
        Assert.Equal((VerdictWalks.StillWaits, (DateOnly?)null), (picks["DDD"].NoTrade, picks["DDD"].Bought));

        Assert.Equal(["EEE", "FFF", "BBB", "AAA"], half.Trades().Select(trade => trade.Ticker));

        // The one trade the average counts is the one a beta and a sector are read for.
        Assert.Equal(["FFF"], half.Picks.Where(VerdictBetas.Closed).Select(pick => pick.Ticker));

        var line = KeptLine(half);

        Assert.Equal((4, 2), (line.Taken, line.NoTrade));
        Assert.Equal(115_067.6648m, line.Walk!.Values[^1].Value);
    }

    // The same of a rule that buys at the next open. GGG is bought at 100 on the day after its pick and still held; HHH's prices stop
    // on the night it was picked, so nothing was bought; III was picked on the last night there is.
    [Fact]
    public void APickBoughtAtTheNextOpenIsHeldStillOrWaitsOrBoughtNothingWhereItsPricesStopped()
    {
        var calendar = ChangeCalendar();
        var half = KeptHalf(
            "{}",
            [KeptStock(calendar, "GGG"), KeptStock(calendar, "HHH", ends: "2022-01-28"), KeptStock(calendar, "III")],
            ("HHH", "2022-01-28", null, null, 0.0),
            ("GGG", "2022-02-16", null, null, 0.0),
            ("III", "2022-02-28", null, null, 0.0));
        var picks = half.Picks.ToDictionary(pick => pick.Ticker, StringComparer.Ordinal);

        Assert.Equal((0, (double?)null), (half.Counted, half.Edge));
        Assert.Equal((KeptDay("2022-02-17"), 100m, 95m), (picks["GGG"].Bought!.Value, picks["GGG"].Buy!.Value, picks["GGG"].Stop!.Value));
        Assert.True(picks["GGG"] is { Sold: null, AtTheOpen: true, NoTrade: null });
        Assert.Equal(PlanEnd.Unfilled, picks["HHH"].NoTrade);
        Assert.Equal(VerdictWalks.StillWaits, picks["III"].NoTrade);
        Assert.Equal(["GGG"], half.Trades().Select(trade => trade.Ticker));
    }

    // A trade whose parts sold every share pays its round trip off its last part: bought at 100, half sold at 110 and the rest at 120,
    // which is 115 a share, against a sale of 114.80 after costs, so the last half sold for 119.60. One sold in one part pays it there,
    // and one that still held shares at its end pays it in its sale, its parts as they sold.
    [Fact]
    public void ATradeSoldWholeInPartsPaysItsRoundTripOffItsLastPart()
    {
        var first = new PartSale(KeptDay("2022-01-12"), 110m, 0.5m, true);
        VerdictPick Pick(decimal sale, params PartSale[] parts) =>
            new("AAA", KeptDay("2022-01-04"), KeptDay("2022-01-05"), KeptDay("2022-01-19"), 1, 0, 1, 100m, 95m, sale) { Parts = parts };

        var whole = Pick(114.8m, first, new PartSale(KeptDay("2022-01-19"), 120m, 1m, true));

        Assert.Equal([110m, 119.6m], whole.Charged.Select(part => part.Price));
        Assert.Equal([119.8m], Pick(119.8m, new PartSale(KeptDay("2022-01-19"), 120m, 1m, true)).Charged.Select(part => part.Price));
        Assert.Equal([110m], Pick(104.8m, first).Charged.Select(part => part.Price));

        // 100 shares at 100 in an account of $100,000: 50 sold at 110 and 50 at 119.60 make $1,480, its round trip of 20 cents a share in it.
        var walk = PaperAccount.Walk(new AccountSettings(100_000m, 1m, 0.1m), [whole.Trade(1)!], ChangeCalendar(), (_, _) => 100m);

        Assert.Equal(101_480m, walk.Values[^1].Value);
    }
}
