using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a book's past holding is bought and sold as its live order is, worked by hand on one stock. It closes at 100 on
// each of 30 days between 99 and 101, so its typical day is 2, and the order its book places on the last of them buys from 96 to 101.
// Its stop stands three typical days, 6, under what it is placed from, and its take-profit twice that over it.
// see: A long test and its account from 2019 trade as the live orders do
public partial class FixtureExpectations
{
    // The night the order is placed on, the days after it counted from the next.
    const int BookOrderNight = 29;

    static readonly BookExit SoldWhole = new(3, 2, TakeProfitPlacing.Risk, false);

    static readonly BookExit SoldByHalves = new(3, 2, TakeProfitPlacing.Risk, true);

    static (HeavyweightTape Tape, HeavyweightTrade Own) BookStock((double Open, double High, double Low, double Close)[] after, int? leaves = null, (int Day, string Reason)? own = null)
    {
        (double Open, double High, double Low, double Close)[] days = [.. Enumerable.Repeat((100.0, 101.0, 99.0, 100.0), BookOrderNight + 1), .. after];
        var calendar = Weekdays(new DateOnly(2024, 1, 2), days.Length);
        bool[] member = [.. calendar.Select((_, at) => !(at > BookOrderNight + leaves))];
        double[] closes = [.. days.Select(day => day.Close)];
        var name = new SweepName(
            "AAA",
            [.. days.Select((day, at) => new SweepBar(calendar[at], Core.Prices.Statistic.ToPrice(day.High), Core.Prices.Statistic.ToPrice(day.Low), Core.Prices.Statistic.ToPrice(day.Close), 1_000, Core.Prices.Statistic.ToPrice(day.Open), Core.Prices.Statistic.ToPrice(day.Close)))],
            [(null, null)],
            []);
        var tape = new HeavyweightTape
        {
            Tickers = ["AAA"],
            Calendar = calendar,
            Close = [closes],
            Average200 = [closes],
            Member = [member],
            LastMemberClose = [HeavyweightTape.LastMemberCloseOf(member, closes)],
            Index = [.. calendar.Select(_ => 1000.0)],
            First = 0,
            Series = [new(() => SweepColumns.Series(name, calendar.Select((day, at) => (day, at)).ToDictionary(one => one.day, one => one.at)))],
        };

        return (tape, new HeavyweightTrade(0, "Financials", BookOrderNight, own is { } end ? BookOrderNight + end.Day : null, own?.Reason, null, null, null, null, 2024));
    }

    // The order of a book over the days after its night, each day its open, high, low and close, its round trip a tenth of a per cent for
    // each day after the night it is sold on.
    static BookFill BookHeld(string family, BookExit? exit, (double Open, double High, double Low, double Close)[] after, int? leaves = null, (int Day, string Reason)? own = null, BookSale? sells = null, bool atTheNextOpen = false)
    {
        var (tape, holding) = BookStock(after, leaves, own);

        return new BookFills(tape, family, exit, sells ?? ((_, _, _) => null), trade => trade.End is { } end ? 0.001 * (end - BookOrderNight) : 0, atTheNextOpen).Of(holding);
    }

    [Fact]
    public void ABooksPastOrderBuysInTheRangeItsNightSetOverTwoDaysOrNothing()
    {
        static (int, double)? Bought(params (double, double, double, double)[] after) => BookHeld(QualityRule.Name, SoldWhole, after).Bought is { } bought ? (bought.Session - BookOrderNight, Math.Round(bought.Price, 9)) : null;
        static string? Not(params (double, double, double, double)[] after) => BookHeld(QualityRule.Name, SoldWhole, after).NotBought;

        // Opened in the range; opened over it and came back to 101 that day; opened over it, stayed over it and opened in it the next.
        Assert.Equal((1, 100.5), Bought((100.5, 101, 99.5, 100)));
        Assert.Equal((1, 101), Bought((102, 103, 100.8, 102)));
        Assert.Equal((2, 100.9), Bought((102, 103, 101.5, 102), (100.9, 101, 100, 100)));

        // Never back in it over the two days; opened under 96; and one day in, still waiting for its second.
        Assert.Equal(BuyRanges.Above, Not((102, 103, 101.5, 102), (102, 103, 101.2, 102)));
        Assert.Equal(BuyRanges.Below, Not((95, 97, 94, 96), (100, 101, 99, 100)));
        Assert.Equal((null, null), (BookHeld(QualityRule.Name, SoldWhole, [(102, 103, 101.5, 102)]).NotBought, BookHeld(QualityRule.Name, SoldWhole, [(102, 103, 101.5, 102)]).Bought));

        // A night its stock holds no price on places no order.
        var (tape, own) = BookStock([(100.5, 101, 99.5, 100)]);

        Assert.Equal(BookFills.NoPrices, new BookFills(tape, QualityRule.Name, SoldWhole, (_, _, _) => null, _ => 0).Of(own with { Entry = tape.Calendar.Length }).NotBought);
    }

    [Fact]
    public void ABooksPastHoldingIsSoldAsItsLiveOneIs()
    {
        (double, double, double, double) bought = (100.5, 101, 99.5, 100);
        static (double, double, double, double) At(double close) => (close, close, close, close);
        static (int?, double?, string?, double?) Sold(BookFill fill) => (fill.Sold?.Session - BookOrderNight, fill.Sold?.Price, fill.Reason, fill.Result is { } result ? Math.Round(result, 9) : null);

        // Quality and Fundamentals place both from the 100.50 paid: at 94.50 it stays, at 94.40 it is sold, 6.0697 per cent down and
        // 0.3 of a round trip; at 112.40 it stays and at 112.60 its profit is taken.
        foreach (var family in new[] { QualityRule.Name, ImprovingRule.Name })
        {
            Assert.Equal((3, 94.4, RuleWording.TakeProfit.UnderItsStop, -0.063696517), Sold(BookHeld(family, SoldWhole, [bought, At(94.5), At(94.4)])));
            Assert.Equal((3, 112.6, RuleWording.TakeProfit.TookProfit, 0.117398010), Sold(BookHeld(family, SoldWhole, [bought, At(112.4), At(112.6)])));
        }

        // The sector heavyweights stand on the 100 it was chosen at: half goes at 112, the stop moves up to 100, where it stays, and the
        // rest goes at 99.50: (112 + 99.50) / 2 over 100.50, less 0.4.
        var halved = BookHeld(HeavyweightRule.Name, SoldByHalves, [bought, At(112), At(100), At(99.5)]);

        Assert.Equal((2, 112), (halved.Half!.Value.Session - BookOrderNight, Math.Round(halved.Half.Value.Price, 9)));
        Assert.Equal((4, 99.5, RuleWording.TakeProfit.UnderItsStop, 0.048238806), Sold(halved));

        // Out of the index after its second day it is sold at that day's close; and still held where nothing sells it.
        Assert.Equal((2, 103, RuleWording.IndexFamilies.LeftTheIndex, 0.022875622), Sold(BookHeld(QualityRule.Name, SoldWhole, [bought, At(103), At(104)], leaves: 2)));
        Assert.Equal((null, null, null, null), Sold(BookHeld(QualityRule.Name, SoldWhole, [bought, At(103), At(104)])));

        // The book sells it for a reason of its own where its record ended there or its rule says so, and never on its record's own
        // price, which stood on another buy.
        Assert.Equal((2, 103, "dropped", 0.022875622), Sold(BookHeld(QualityRule.Name, SoldWhole, [bought, At(103), At(104)], own: (2, "dropped"))));
        Assert.Equal((3, 104, "ruled out", 0.031825871), Sold(BookHeld(QualityRule.Name, SoldWhole, [bought, At(103), At(104)], own: (2, RuleWording.TakeProfit.TookProfit), sells: (_, session, since) => session == BookOrderNight + 3 && since == BookOrderNight + 1 ? "ruled out" : null)));

        // Under its stop on the night its book drops it, the sector heavyweights read the price first and the other two the book.
        Assert.Equal(RuleWording.TakeProfit.UnderItsStop, BookHeld(HeavyweightRule.Name, SoldWhole, [bought, At(90)], own: (2, "dropped")).Reason);
        Assert.Equal("dropped", BookHeld(QualityRule.Name, SoldWhole, [bought, At(90)], own: (2, "dropped")).Reason);

        // Quality's and Fundamentals' own records buy at the next open whatever it is, and place both from it.
        var (tape, _) = BookStock([(102, 103, 101.5, 102)]);
        var placed = BookFills.FromTheNextOpen(tape, SoldWhole)(0, BookOrderNight)!.Value;

        Assert.Equal((102, 96, 114), (Math.Round(placed.From, 9), Math.Round(placed.Exits.Stop, 9), Math.Round(placed.Exits.TakeProfit!.Value, 9)));
        Assert.Null(BookFills.FromTheNextOpen(tape, SoldWhole)(0, BookOrderNight + 1));
    }
}
