using EquityBrief.Core.Families;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: how the trades of a rule's record were held, worked by hand over a week of closes: the first trade counted,
// how many the figures are over, the middle length, the sessions by which three in four had ended, the middle of the lowest close each
// was held through and the share sold at their take-profit; and what a record says of its years to 2018 where it holds none.
// see: A card draws its rule's record through the one piece its rule's page reads
public partial class FixtureExpectations
{
    static DateOnly March(int day) => new(2026, 3, day);

    // A half holding these picks over closes from Monday 2 March, each stock's in the order of its sessions.
    static VerdictHalf HeldHalf(VerdictPick[] picks, params (string Ticker, int From, decimal[] Closes)[] closes)
    {
        DateOnly[] sessions = [.. new[] { 2, 3, 4, 5, 6, 9 }.Select(March)];

        return new VerdictHalf(
            VerdictHalf.Recent,
            picks,
            0.1,
            picks.Count(pick => pick.Edge is not null),
            sessions,
            closes.SelectMany(one => one.Closes.Select((close, at) => (one.Ticker, Session: sessions[Array.IndexOf(sessions, March(one.From)) + at], Close: close)))
                .ToDictionary(one => (one.Ticker, one.Session), one => one.Close));
    }

    [Fact]
    public void HowARulesTradesWereHeldIsWorkedOverTheTradesItsRecordCountsAndNoOther()
    {
        static VerdictPick Pick(string ticker, int bought, int? sold, decimal buy, decimal stop, double? result, double? edge, bool? target) =>
            new(ticker, March(1), March(bought), sold is { } day ? March(day) : null, result, 0.0, edge, buy, stop, sold is null ? null : buy) { AtItsTarget = target };

        var held = VerdictHeld.Of(HeldHalf(
            [
                // Three sessions, its lowest close 5 under a buy that risked 10; and one bought and sold on the 3rd, whose close of 40
                // came after its sale.
                Pick("DDD", 4, 5, 10m, 9m, 1.0, 0.8, true),
                Pick("AAA", 2, 5, 100m, 90m, 1.0, 0.9, true),
                Pick("BBB", 3, 3, 50m, 45m, -1.0, -1.1, false),
                Pick("CCC", 3, 9, 20m, 18m, 0.2, 0.1, false),

                // One still held, bought before any of them, and one whose stocks to compare with were not known: neither is counted.
                Pick("EEE", 2, null, 10m, 9m, null, null, null),
                Pick("FFF", 2, 9, 10m, 9m, 1.0, null, true),
            ],
            ("AAA", 2, [99m, 95m, 97m, 110m]),
            ("BBB", 3, [40m]),
            ("CCC", 3, [21m, 19.5m, 21m, 22m, 1m]),
            ("DDD", 4, [8.5m, 5m]),
            ("EEE", 2, [1m, 1m, 1m, 1m, 1m, 1m]),
            ("FFF", 2, [1m, 1m, 1m, 1m, 1m, 1m])));

        // Held 1, 1, 3 and 4 sessions, three of the four ended by the third; closed under their buys by 1.5, 0.5, 0.25 and nought of what
        // each risked, the middle of the four between 0.5 and 0.25; and two of the four sold at their take-profit.
        Assert.Equal(new VerdictHeld(March(2), 4, 1, 3, -0.375, 0.5), held);

        // The first trade counted is the first of those with a result, wherever it stands in the list.
        Assert.Equal(March(3), VerdictHeld.Of(HeldHalf([Pick("EEE", 2, null, 10m, 9m, null, null, null), Pick("CCC", 3, 9, 20m, 18m, 0.2, 0.1, false), Pick("DDD", 4, 5, 10m, 9m, 1.0, 0.8, true)])).FirstBought);

        // A half that sold nothing yet says none of them.
        Assert.Equal(new VerdictHeld(null, 0, null, null, null, null), VerdictHeld.Of(HeldHalf([Pick("EEE", 2, null, 10m, 9m, null, null, null)])));
    }

    [Fact]
    public void ABooksHoldingsAreReadInPerCentOfTheirBuysAndNameNoTakeProfit()
    {
        static VerdictPick Holding(string ticker, int bought, int sold, decimal buy) =>
            new(ticker, March(1), March(bought), March(sold), 0.05, 0.02, 0.03, buy, null, buy, BookHoldings: 10);

        // One held three sessions through a close of 180 bought at 200, 10 in 100 under; and one a session that never closed under its buy.
        var held = VerdictHeld.Of(HeldHalf([Holding("AAA", 2, 5, 200m), Holding("BBB", 3, 4, 50m)], ("AAA", 2, [190m, 180m, 195m, 100m]), ("BBB", 3, [51m, 49m])));

        Assert.Equal(new VerdictHeld(March(2), 2, 1, 3, -5.0, null), held);
    }

    [Fact]
    public void ARecordWithNoTradeTo2018SaysWhyInTheWordsOfItsOwnHistory()
    {
        static PaperLongVerdict Own(string family, int first, int before = 0, string? why = null) =>
            new(family, "live", false, 0.4, 3, 8, 40 + before, why, first, before, before * 0.1, 40, 4.0, false);

        Assert.Equal("The long test walked no trade of it from 2008 to 2018, so its long record reads its years from 2019 alone.", Own(BreakoutRule.Name, 2008).NoneBefore);
        Assert.Equal("Its test over the long history begins in 2019, so its record holds nothing before 2019.", Own(BreakoutRule.Name, 2019).NoneBefore);
        Assert.Equal("The long history holds heavyweight picks only from October 2018, when the fund-holdings data begins.", Own(HeavyweightRule.Name, 2023).NoneBefore);

        // One that holds a trade before 2019 says nothing of the kind, and one its test did not walk says why it did not instead.
        Assert.Null(Own(BreakoutRule.Name, 2008, before: 12).NoneBefore);
        Assert.Null(Own(BreakoutRule.Name, 2008, why: "its filter reads a figure the history does not hold").NoneBefore);
    }
}
