using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the correction of 2026-12-04 to 24.57. An account's walk buys only what the account ordered, each case
// worked by hand over the sessions of 1 to 7 Dec: BILL, picked again on the S&P 400 on 1 Dec while the AI stock picker's account
// held it and sold on 2 Dec, was bought by the walk on 3 Dec with no order placed, so its header said ten over a list of nine.
// see: An account buys only what it ordered, so a pick of a stock it held or waited on that night is never bought by its walk
public partial class FixtureExpectations
{
    static DateOnly Dec(int day) => new(2026, 12, day);

    static readonly DateOnly[] OrderedSessions = [new(2026, 11, 25), new(2026, 11, 27), new(2026, 11, 30), Dec(1), Dec(2), Dec(3), Dec(4), Dec(7)];

    static PaperTrade BillTrade(DateOnly listed, DateOnly bought, DateOnly? sold = null) =>
        new("BILL", bought, 50m, 45m, sold, sold is null ? null : 52m, null, 1, Listed: listed);

    // What the walk said of each trade in the order it was bought, none where it bought it.
    static IReadOnlyList<string?> WalkedAs(IReadOnlyList<PaperTrade> trades, params PaperOrder[] unbought) =>
        [.. PickerAccounts.Walk(AccountSettings.Example, trades, OrderedSessions, (_, _) => 50m, unbought).Trades.OrderBy(one => one.Trade.Bought).Select(one => one.Skipped)];

    [Fact]
    public void AnAccountBuysOnlyWhatItOrderedWhateverItHoldsOnTheDayOfTheBuy()
    {
        Assert.Equal(Dec(1), OrderChanges.OneHoldingFrom);

        // Held on the night it was picked again and sold before the buy: no order was placed, so the walk buys none.
        var held = BillTrade(new(2026, 11, 25), new(2026, 11, 27), Dec(2));
        var again = BillTrade(Dec(1), Dec(3));

        Assert.Equal([null, PaperAccount.HeldAlready], WalkedAs([held, again]));

        // Sold on the night itself, the account holds none that night and orders it.
        Assert.Equal([null, null], WalkedAs([held with { Ended = Dec(1) }, again]));

        // Picked again on a night before the order changes refused a stock the account held, it is bought as it was.
        Assert.Equal([null, null], WalkedAs([held with { Ended = Dec(1) }, BillTrade(new(2026, 11, 30), Dec(2))]));

        // Waited on: an order of 1 Dec bought on 3 Dec and sold that day stops the pick of 2 Dec, which would buy on 4 Dec, and not
        // the pick of 3 Dec, placed the night after the order was bought and sold.
        var waited = BillTrade(Dec(1), Dec(3), Dec(3));

        Assert.Equal([null, PaperAccount.HeldAlready], WalkedAs([waited, BillTrade(Dec(2), Dec(4))]));
        Assert.Equal([null, null], WalkedAs([waited, BillTrade(Dec(3), Dec(4))]));

        // Waited on and never bought: the order of 1 Dec waits to 3 Dec, so the pick of 2 Dec places none; a pick of 3 Dec is
        // ordered, the pick of 2 Dec having placed nothing that would wait past it.
        Assert.Equal([PaperAccount.HeldAlready], WalkedAs([BillTrade(Dec(2), Dec(3))], new PaperOrder("BILL", Dec(1), Dec(3))));
        Assert.Equal([null], WalkedAs([BillTrade(Dec(2), Dec(3))]));
        Assert.Equal([null], WalkedAs([BillTrade(Dec(3), Dec(4))], new PaperOrder("BILL", Dec(1), Dec(3)), new PaperOrder("BILL", Dec(2), Dec(4))));

        // Another stock's order stops nothing.
        Assert.Equal([null], WalkedAs([BillTrade(Dec(2), Dec(3))], new PaperOrder("VCEL", Dec(1), Dec(3))));
    }

    // The one read of each order's state and the walk answer the same: of the two picks the walk holds one open, and the read says
    // one bought and sold, and the other not bought as held already, whatever night it is read on.
    [Fact]
    public void ThePickersWalkAndTheOneReadOfItsOrdersHoldTheSameTrades()
    {
        var held = BillTrade(new(2026, 11, 25), new(2026, 11, 27), Dec(2));
        var again = BillTrade(Dec(1), Dec(3));
        PickerOrder[] orders =
        [
            new PickerOrder("BILL", held.ListedOn, null, held, null, null) { Shares = 200 },
            new PickerOrder("BILL", again.ListedOn, null, again, null, null) { Skipped = PaperAccount.HeldAlready },
        ];
        var index = new IndexOrders("MID", "S&P 400", [], [], [], new Dictionary<string, decimal>(StringComparer.Ordinal)) { PickerAccounts = [new PickerAccountOrders(OrderChanges.Picker + " on the S&P 400", orders)] };

        foreach (var day in new[] { Dec(3), Dec(4), Dec(7) })
        {
            var states = OrderStatuses.Of(index, day, true);

            Assert.Equal(
                PickerAccounts.Walk(AccountSettings.Example, [held, again], OrderedSessions, (_, _) => 50m).Trades.Count(one => one.Skipped is null && one.Trade.Ended is null),
                states.Count(state => state.Kind == OrderStatus.Bought));
            Assert.Equal(PaperAccount.HeldAlready, states.Single(state => state.Listed == Dec(1)).RawReason);
        }

        Assert.Equal([false, true], orders.Select(order => OrderChanges.PlacesNoOrder(orders, order, order.Night)));

        // A pick waiting on the night, its order ended unbought since, stopped the next night's pick and still reads so.
        PickerOrder[] expired =
        [
            new PickerOrder("BILL", Dec(1), new Core.Loop.BuyRange(52, 48), null, Core.Loop.BuyRanges.Above, Dec(3)),
            new PickerOrder("BILL", Dec(2), null, BillTrade(Dec(2), Dec(3)), null, null),
            new PickerOrder("BILL", Dec(3), null, BillTrade(Dec(3), Dec(4)), null, null),
        ];

        Assert.Equal([false, true, false], expired.Select(order => OrderChanges.PlacesNoOrder(expired, order, order.Night)));
    }
}
