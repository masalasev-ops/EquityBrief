using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A plan's trade names what its walk sold it on, read off the close that fired it, since a stop or a take-profit sells at the
// next open and that open can stand past it: a stop sale opening above its stop is sold on its stop, and a take-profit sale
// opening under it on its take-profit. Reached today draws no close words for a trade sold at the day's open; and a picker's trade selling half at its take-profit names
// that half, its session and its price, before the rest.
// see: Every take-profit and stop sells at the next open after a close past it, and every page says so
public partial class ReadSurface
{
    static readonly DateOnly FiredListed = new(2026, 11, 5);

    static readonly DateOnly FiredFilled = new(2026, 11, 6);

    static PlannedTradeRow ExitFiredRow(string ticker, DateOnly? ended = null, decimal? sale = null) =>
        new(Core.Candidates.FamilyRecords.LivePrefix + "S&P 500 drift rule", "GSPC", DriftRule.Name, ticker, FiredListed, 1, 100m, 95m, 110m, null, 63,
            new PlanOrder("its plan", "2.22 typical days under the close", 98, 10, PlanPoints.TypicalStop(1.5), 95, null, 2, 112, [], null, null, 63),
            FiredFilled, 98m, false, ended, ended is null ? null : -1.0, sale);

    static PickCell ExitFiredCell(string ticker, DateOnly night) =>
        new(ticker, null, FiredListed, "drift", 100m, 95m, 110m, PickStatus.Open, 2, null, 1.01, null, null, night, 101m, null, Family: DriftRule.Name, Setup: "Drift", Planned: 100m, FilledOn: FiredFilled);

    static PlannedTradeRow WithFired(PlannedTradeRow row, IReadOnlyList<(DateOnly, decimal)> closes, DateOnly asOf) =>
        PlannedTrades.Fired(row, closes, asOf) is { } fired ? row with { FiredOn = fired.On, FiredAs = fired.As } : row;

    [Fact]
    public void APlanTradesExitIsNamedByTheCloseThatFiredItOnTheNightItFiredAndTheSaleOpeningPastItChangesNothing()
    {
        // Its stop 1.5 typical days of 2 under its fill of 98, at 95. It closed at 94.50 on 10 Nov, under its stop, and sold at
        // the 11 Nov open at 95.03, three cents over it: sold on its stop, its exit fired on 10 Nov.
        var tenth = new DateOnly(2026, 11, 10);
        var eleventh = new DateOnly(2026, 11, 11);
        (DateOnly, decimal)[] closes = [(FiredFilled, 97m), (new(2026, 11, 9), 96m), (tenth, 94.5m), (eleventh, 96m)];

        Assert.Equal(95m, PlannedTrades.StopOf(ExitFiredRow("STP")));
        Assert.Equal((tenth, PickStates.Stopped), PlannedTrades.Fired(ExitFiredRow("STP", eleventh, 95.03m), closes, eleventh));

        var sold = PlannedTrades.Cells([ExitFiredCell("STP", eleventh)], [WithFired(ExitFiredRow("STP", eleventh, 95.03m), closes, eleventh)], eleventh)[0];

        Assert.Equal((PickStates.Stopped, (DateOnly?)tenth, (string?)null), (sold.Status, sold.FiredOn, sold.FiredAs));

        // On the night of 10 Nov the trade is still open, its exit fired that night.
        var open = PlannedTrades.Cells([ExitFiredCell("STP", tenth)], [WithFired(ExitFiredRow("STP"), closes, tenth)], tenth)[0];

        Assert.Equal((PickStates.Open, (string?)PickStates.Stopped, (DateOnly?)tenth), (open.Status, open.FiredAs, open.FiredOn));

        // A close of 130 on 10 Nov past any take-profit it holds, sold at the 11 Nov open at 111, under its own target of 112:
        // sold on its take-profit.
        (DateOnly, decimal)[] rose = [(FiredFilled, 97m), (new(2026, 11, 9), 101m), (tenth, 130m), (eleventh, 111m)];
        var taken = PlannedTrades.Cells([ExitFiredCell("TGT", eleventh)], [WithFired(ExitFiredRow("TGT", eleventh, 111m), rose, eleventh)], eleventh)[0];

        Assert.Equal((PickStates.Target, (DateOnly?)tenth), (taken.Status, taken.FiredOn));

        // The account's trade of the same sale names its stop, where its price alone would say its time limit.
        var trade = new PaperTrade("STP", FiredFilled, 98m, 95m, eleventh, 95.03m, null, 1, Listed: FiredListed, Outcome: PaperAccount.UnderStop);

        Assert.Equal("its stop", OrderChanges.SoldWhy(trade, false));
        Assert.Equal("its time limit", OrderChanges.SoldWhy(trade with { Outcome = null }, false));
    }

    [Fact]
    public void APickersTradeSellingHalfAtItsTakeProfitNamesTheHalfItsSessionAndItsPriceAndThenTheRest()
    {
        // A 2-week pick taking half at 2 risks: bought at the open of 100.5 on the session after its night, its typical move of
        // 2 and the hold's stop in moves setting its risk; a close past its half's price on the third session sells half at the
        // next open, and the rest sells as its walk ends it.
        var night = new DateOnly(2026, 11, 2);
        DateOnly[] sessions = [.. Enumerable.Range(0, 14).Select(day => night.AddDays(day))];
        double[] opens = [100, 100.5, 101, 103, 112, 111, 110, 109, 108, 107, 106, 105, 104, 103];
        double[] closes = [100, 101, 102, 111, 111.5, 110.5, 109.5, 108.5, 107.5, 106.5, 105.5, 104.5, 103.5, 102.5];
        var bars = new JudgeBars(sessions, opens, closes, closes);
        var placed = JudgeAccounts.Placed("HLF", 1, "2 weeks", JudgeMenu.Shapes.First(shape => shape != JudgeMenu.Whole), 2.0, bars, _ => null)!.Trade!;

        Assert.Equal((sessions[4], 112m), (placed.HalfSoldOn!.Value, placed.HalfSale!.Value));
        Assert.StartsWith($"its take-profit for half, at $112.00 on {OrderChanges.Day(sessions[4])}, and ", OrderChanges.SoldWhy(placed, false), StringComparison.Ordinal);
        Assert.StartsWith($"sold half at its take-profit for $112.00 on ", SinglePageApp.WhySold(new JudgeHeld(placed.Bought, placed.Buy, placed.Stop, placed.Target, placed.Trail, placed.Ended, placed.Sale, null, null) { EndedBy = placed.EndedBy, HalfSoldOn = placed.HalfSoldOn, HalfSale = placed.HalfSale, RestSale = placed.RestSale }), StringComparison.Ordinal);

        // The picker's trades page says when a stop's sale sold and the stop it closed under: its own, what it paid once half has
        // sold, and its trailing stop, under the one name every page gives it.
        // see: A sale on a close says when it sold and names the stop it closed under
        var held = new JudgeHeld(night, 100.5m, 96m, 112m, null, sessions[5], 94m, null, null) { EndedBy = PlanPoints.Stopped };

        Assert.Equal("sold at the next open after closing under its stop of $96.00", SinglePageApp.WhySold(held));
        Assert.EndsWith("and the rest sold at the next open after closing under its stop of $100.50", SinglePageApp.WhySold(held with { HalfSoldOn = sessions[4], HalfSale = 112m }), StringComparison.Ordinal);
        Assert.Equal("sold at the next open after closing under its trailing stop", SinglePageApp.WhySold(held with { EndedBy = PlanPoints.Trailed }));

        Assert.Equal("sold at the next open after closing under its trailing stop of $107.00", SinglePageApp.WhySold(held with { EndedBy = PlanPoints.Trailed, GaveUpAt = 107m }));

        // see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
        Assert.Equal("sold at its last stored close, as it left the index", SinglePageApp.WhySold(held with { EndedBy = LeftItsIndex.Why }));

        // Reached today draws no close words for a trade the night recorded sold that day.
        var row = new ReachedRowView(ReachChecks.TakeProfit, "the live drift rule", "TGT", null, FiredListed, FiredFilled, 110m, 111m, ReachChecks.Confirmation, true) { Close = 111m };

        Assert.NotNull(row.ClosedWords);
        Assert.Null((row with { Recorded = new ReachRecord("Sold at $111.00", 111m, true, null) }).ClosedWords);
    }

    // A 2-week pick bought at 101 on a typical move of 2: its stop 98, 3 under the buy, and a price following 3 behind its highest
    // close. A close under that price sells at the next open and names it, one a fall carried past the stop as well; a pick that
    // never rose names its stop, whatever it opened at.
    // see: A sale on a close says when it sold and names the stop it closed under
    [Theory]
    [InlineData(new double[] { 100, 102, 104, 108, 110, 106, 104, 104 }, new double[] { 100, 101, 103, 105, 109, 111, 105, 104 }, 107.0, "its trailing stop of $107.00 for the rest, at $105.00")]
    [InlineData(new double[] { 100, 102, 104, 100, 99, 99 }, new double[] { 100, 101, 103, 104, 99.5, 99 }, 101.0, "its trailing stop of $101.00")]
    [InlineData(new double[] { 100, 102, 104, 97, 96, 96 }, new double[] { 100, 101, 103, 104, 96.5, 96 }, 101.0, "its trailing stop of $101.00")]
    [InlineData(new double[] { 100, 100, 97, 99, 99, 99 }, new double[] { 100, 101, 100, 98.5, 99, 99 }, null, "its stop")]
    public void APickersSaleUnderItsTrailingPriceNamesThatPriceOnEveryPage(double[] closes, double[] opens, double? level, string why)
    {
        DateOnly[] sessions = [.. Enumerable.Range(0, closes.Length).Select(day => new DateOnly(2026, 11, 23).AddDays(day))];
        var trade = JudgeAccounts.Placed("TRL", 1, "2 weeks", JudgeMenu.HalfThenGiveUp, 2.0, new JudgeBars(sessions, opens, closes, closes), _ => null)!.Trade!;

        Assert.Equal((level is { } at ? (decimal)at : (decimal?)null, 98m), (trade.GaveUpAt, trade.Stop!.Value));
        Assert.EndsWith(why, OrderChanges.SoldWhy(trade, false), StringComparison.Ordinal);

        // A stock's page and an order's line say it after the price it sold at.
        Assert.Contains(
            level is { } named ? FormattableString.Invariant($"at the next open after closing under its trailing stop of ${named:0.00}") : "at the next open after closing under its stop of $98.00",
            OrderChanges.SoldOn(OrderChanges.SoldWhy(trade, false), PaperAccount.StopAtSale(trade)),
            StringComparison.Ordinal);

        var held = new JudgeHeld(trade.Bought, trade.Buy, trade.Stop, trade.Target, trade.Trail, trade.Ended, trade.Sale, null, null) { EndedBy = trade.EndedBy, GaveUpAt = trade.GaveUpAt, HalfSoldOn = trade.HalfSoldOn, HalfSale = trade.HalfSale };

        Assert.EndsWith(level is { } price ? FormattableString.Invariant($"sold at the next open after closing under its trailing stop of ${price:0.00}") : "sold at the next open after closing under its stop of $98.00", SinglePageApp.WhySold(held), StringComparison.Ordinal);
    }
}
