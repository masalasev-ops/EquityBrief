using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: every AI stock picker account walked at a tenth of the account in one stock and holding no stock twice,
// the earlier walk kept to its last night, and every pick measured on its own, each over a constructed week worked by hand.
// see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
public partial class FixtureExpectations
{
    static readonly DateOnly WeekMonday = new(2026, 11, 23);

    static readonly DateOnly WeekTuesday = new(2026, 11, 24);

    static readonly DateOnly WeekWednesday = new(2026, 11, 25);

    // Twelve picks bought on Monday at 100 with a stop at 95, the first ten sold on Wednesday at 110 and the last two at 90; and
    // on Tuesday the first stock picked again, sold with them at 110.
    static IReadOnlyList<PaperTrade> ConstructedWeek() =>
    [
        .. Enumerable.Range(1, 12).Select(at => new PaperTrade($"T{at:00}", WeekMonday, 100m, 95m, WeekWednesday, at <= 10 ? 110m : 90m, null, at)),
        new PaperTrade("T01", WeekTuesday, 100m, 95m, WeekWednesday, 110m, null, 1),
    ];

    static decimal? WeekClose(string ticker, DateOnly session) => 100m;

    [Fact]
    public void ThePickersAccountBuysATenthOfItsValueAStockUpToItsCashAndNeverHoldsAStockTwice()
    {
        var walk = PickerAccounts.Walk(AccountSettings.Example, ConstructedWeek(), [WeekMonday, WeekTuesday, WeekWednesday], WeekClose);

        // By hand: a risk of 1% of $100,000 over the stop's 5 would buy 200 shares, so the tenth of the account caps each at
        // $10,000 / 100 = 100 shares; ten use the $100,000 and the last two find no cash. Tuesday's second T01 is refused, the
        // account holding T01 already. Wednesday's ten sales bring 10 x 100 x 110 = $110,000 back, none left open.
        Assert.All(walk.Trades.Where(one => one.Skipped is null), one => Assert.Equal(100, one.Shares));
        Assert.Equal(["T11", "T12"], walk.Trades.Where(one => one.Skipped == PaperAccount.UnderTheCash).Select(one => one.Trade.Ticker));
        Assert.Equal(("T01", WeekTuesday), walk.Trades.Where(one => one.Skipped == PaperAccount.HeldAlready).Select(one => (one.Trade.Ticker, one.Trade.Bought)).Single());
        Assert.Equal((10, 3, 110_000m, 0m, 0), (walk.Taken, walk.Skipped, walk.Cash, walk.Invested, walk.Open));

        // The earlier walk, kept to its last night: the settings' fifth of the account, 200 shares at $20,000, so five buy
        // and seven find no cash, and the second T01 finds none either; a stock held twice was never refused.
        var before = PickerAccounts.Before(AccountSettings.Example, ConstructedWeek(), [WeekMonday, WeekTuesday, WeekWednesday], WeekClose);

        Assert.All(before.Trades.Where(one => one.Skipped is null), one => Assert.Equal(200, one.Shares));
        Assert.Equal((5, 8), (before.Taken, before.Skipped));
        Assert.DoesNotContain(before.Trades, one => one.Skipped == PaperAccount.HeldAlready);
    }

    [Fact]
    public void ThePickersRebuiltAccountChangesNoStoredPick()
    {
        var week = ConstructedWeek();
        var walk = PickerAccounts.Walk(AccountSettings.Example, week, [WeekMonday, WeekTuesday, WeekWednesday], WeekClose);

        // Every pick stands in the rebuilt walk exactly as it was given: its stock, night, price, stop and sale.
        Assert.Equal(
            week.OrderBy(trade => trade.Bought).ThenBy(trade => trade.Place).ThenBy(trade => trade.Ticker, StringComparer.Ordinal),
            walk.Trades.Select(one => one.Trade).OrderBy(trade => trade.Bought).ThenBy(trade => trade.Place).ThenBy(trade => trade.Ticker, StringComparer.Ordinal));
    }

    [Fact]
    public void EveryPickIsMeasuredOnItsOwnAndTheComparisonReadsThePicksTheCashMissed()
    {
        var walk = PickerAccounts.Walk(AccountSettings.Example, ConstructedWeek(), [WeekMonday, WeekTuesday, WeekWednesday], WeekClose);

        // By hand, every closed pick on its own per $1 risked: eleven at (110 - 100) / 5 = +2 and the two the cash missed at
        // (90 - 100) / 5 = -2, (11 x 2 - 2 x 2) / 13 = 18 / 13; the account's ten alone would read +2.
        Assert.Equal(18.0 / 13, PickerAccounts.PerPickMean(walk)!.Value, 10);

        // A pick the cash missed, on its own at a tenth of the example account: 100 shares, $10,000, risking 100 x 5 = $500,
        // and 100 x (90 - 100) = -$1,000.
        var missed = walk.Trades.Single(one => one.Trade.Ticker == "T12").Trade;

        Assert.Equal(new PickOnItsOwn(100, 10_000m, 500m, -1_000m, -2.0), PickerAccounts.OnItsOwn(missed));
        Assert.Equal("100 shares, $10,000, risking $500; -$1,000.00 before trading costs, -2.00 per $1 risked", PickerAccounts.OnItsOwnWords(PickerAccounts.OnItsOwn(missed)!));

        // With a round trip of $0.50 a share priced, half of it at each side, it lost 100 x 0.50 = $50 more, and its result per $1
        // risked is worked from its prices alone still, so each says which it is.
        var charged = PickerAccounts.OnItsOwn(missed with { RoundTrip = 0.50m })!;

        Assert.Equal((-1_050m, -2.0, true), (charged.Dollars!.Value, charged.PerDollar!.Value, charged.Charged));
        Assert.Equal("100 shares, $10,000, risking $500; -$1,050.00 after trading costs, and -2.00 per $1 risked before them", PickerAccounts.OnItsOwnWords(charged));

        // While it is open its risk is at the stop it was bought with, whatever its stop has risen to since, and says so.
        Assert.Equal("100 shares, $10,000, risking $500 when bought", PickerAccounts.OnItsOwnWords(PickerAccounts.OnItsOwn(missed with { Ended = null, Sale = null })!));

        // Its risk is worked from its prices as the card draws them, to the cent: 226 shares bought at $44.12 with the stop at $40.24
        // risk 226 x 3.88 = $876.88, where the two as stored, 44.124 and 40.2362, would say $879.
        Assert.Equal("226 shares, $9,972, risking $877 when bought", PickerAccounts.OnItsOwnWords(PickerAccounts.OnItsOwn(missed with { Buy = 44.124m, Stop = 40.2362m, Ended = null, Sale = null })!));

        // Against random picks measured the same way: above nine tenths of the draws' means it is better, under a tenth worse.
        double[] draws = [.. Enumerable.Range(0, 10).Select(at => at / 10.0)];

        Assert.Equal(JudgeScore.Better, JudgeScore.AgainstRandomPicks(18.0 / 13, draws));
        Assert.Equal(JudgeScore.Worse, JudgeScore.AgainstRandomPicks(-1.0, draws));
        Assert.Equal(JudgeScore.NotToldApart, JudgeScore.AgainstRandomPicks(0.5, draws));
    }
}
