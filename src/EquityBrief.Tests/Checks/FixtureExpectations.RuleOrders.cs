using System.Text.Json;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: what the S&P 500's Bounce, Breakout and Strong earnings accounts buy. MSCI, listed again on 24 Nov while its
// rule's own trade of it still ran, was bought by the account on 25 Nov at $631 with no order of its rule's behind it, and MO and
// SPGI after it. Each case is worked by hand over the picks of 22 to 30 Dec.
// see: The S&P 500's Bounce and Breakout and Strong earnings accounts buy only a stock their running rule placed an order for
public partial class FixtureExpectations
{
    static readonly DateOnly OrdersRead = new(2026, 12, 30);

    static readonly DateOnly[] OrdersSessions = [new(2026, 12, 21), new(2026, 12, 22), new(2026, 12, 23), new(2026, 12, 24), new(2026, 12, 28), new(2026, 12, 29), new(2026, 12, 30)];

    static string LiveNameOf(string family) => "the live " + family + " rule of these cases";

    // The strategy's live rule as the register holds it, with a plan to buy and sell by or none.
    static CandidateRow RegisteredRuleOf(string family, bool planned)
    {
        var (evaluator, settings) = family switch
        {
            SetupFamilies.Pullback => (SwingFilterRule.EvaluatorName, SwingFilterRule.ParametersOf(FilterSettings.Proposed)),
            BreakoutRule.Name => (BreakoutCandidate.EvaluatorName, BreakoutCandidate.ParametersOf(BreakoutRule.Live)),
            _ => (DriftCandidate.EvaluatorName, DriftCandidate.ParametersOf(DriftRule.Live)),
        };
        var parameters = new Dictionary<string, double>(settings, StringComparer.Ordinal);

        if (planned)
        {
            foreach (var (name, value) in PlanHook.ParametersOf(PlanPrices.Named("0.84 typical days under the close within 5 sessions, 4 typical days under the buy, the rule's sale")!))
            {
                parameters[name] = value;
            }
        }

        return new CandidateRow(1, LiveNameOf(family), evaluator, CandidateFamily.Registered, null, new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero), JsonSerializer.Serialize(parameters));
    }

    static PaperRow RulesOwn(string family, string ticker, DateOnly listed) =>
        new(LiveNameOf(family), family, ticker, listed, 1, 100, 95, null, null, false, null, null);

    // A pick as the list draws it: bought by the list's own fill on a day, or still to buy.
    static PickCell ListsPick(string family, string ticker, DateOnly listed, DateOnly? bought, string? status = null) =>
        new(ticker, null, listed, "plan", bought is null ? 100m : 101m, 95m, 110m, status ?? (bought is null ? PickStates.ToBuy : PickStates.Open), bought is null ? null : 1, null, 1.02, null, 2.0, OrdersRead, 103m, 40, Family: family, Planned: 100m, FilledOn: bought);

    static PaperAccountSource AccountOf(string family, bool planned, IReadOnlyList<PaperRow> own, IReadOnlyList<PickCell> cells) =>
        PaperBooks.Accounts(true, "S&P 500", OrdersRead, [RegisteredRuleOf(family, planned)], null, own, cells, []).Single(account => account.Family == family && account.Standing == PaperAccountView.Live);

    static IndexOrders OrdersOf(PaperAccountSource account) =>
        new("GSPC", "S&P 500", [], [new AccountOrders(SetupNames.WhoOf(account.Family, "S&P 500"), false, [.. account.Trades.Select(one => one.Trade)], account.Unfilled ?? [], account.Family)], [], new Dictionary<string, decimal>(StringComparer.Ordinal));

    // OWNS and WAITS hold a trade or an order of the rule's own. HELD's of 22 Dec still runs when the stock is picked again on 28 Dec,
    // NONE is picked that night with none, TONIGHT on the night read with none, and BEFORE was picked with none on 24 Dec.
    [Theory]
    [InlineData(SetupFamilies.Pullback)]
    [InlineData(BreakoutRule.Name)]
    [InlineData(DriftRule.Name)]
    public void AnAccountOfTheListsBuysAPickOnlyWhereItsRulePlacedAnOrderForIt(string family)
    {
        PaperRow[] own = [RulesOwn(family, "OWNS", Dec(28)), RulesOwn(family, "WAITS", Dec(30)), RulesOwn(family, "HELD", Dec(22))];
        PickCell[] cells =
        [
            ListsPick(family, "HELD", Dec(22), Dec(23)),
            ListsPick(family, "BEFORE", Dec(24), Dec(28)),
            ListsPick(family, "OWNS", Dec(28), Dec(29)),
            ListsPick(family, "NONE", Dec(28), Dec(29)),
            ListsPick(family, "HELD", Dec(28), Dec(29)),
            ListsPick(family, "WAITS", Dec(30), null),
            ListsPick(family, "TONIGHT", Dec(30), null),
        ];
        var account = AccountOf(family, planned: true, own, cells);

        Assert.Equal(new DateOnly(2026, 12, 28), PaperBooks.RuleOrdersFrom);
        Assert.Equal([("HELD", Dec(22)), ("BEFORE", Dec(24)), ("OWNS", Dec(28))], account.Trades.Select(one => (one.Trade.Ticker, one.Trade.ListedOn)));
        Assert.Equal(
            [("NONE", Dec(28), PaperBooks.NoOrderPlaced), ("HELD", Dec(28), PaperBooks.NoOrderPlaced), ("WAITS", Dec(30), PaperAccount.Waiting), ("TONIGHT", Dec(30), PaperBooks.NoOrderPlaced)],
            account.Unfilled!);

        // A rule stating no plan to buy and sell by keeps no trade of its own, so its account buys what it lists, as it did.
        var unplanned = AccountOf(family, planned: false, [], cells);

        Assert.Equal(5, unplanned.Trades.Count);
        Assert.Equal([PaperAccount.Waiting, PaperAccount.Waiting], unplanned.Unfilled!.Select(one => one.Why));

        // The night before the first is read as it was, whatever the rule holds; so is a night before the rule stated its plan.
        Assert.False(PaperBooks.HasNoOrder("NONE", Dec(24), [], Dec(1)));
        Assert.True(PaperBooks.HasNoOrder("NONE", Dec(28), [], Dec(28)));
        Assert.False(PaperBooks.HasNoOrder("NONE", Dec(28), [], Dec(29)));
        Assert.False(PaperBooks.HasNoOrder("NONE", Dec(28), [], null));
        Assert.True(PaperBooks.HasNoOrder("OWNS", Dec(29), own, Dec(1)));
    }

    // The pick with no order behind it is not bought on its own night, on the day the list's own fill is in, and once that fill reached
    // its take-profit; none of what the list's fill came to is drawn, and the rule's share counts none of it, where it counts a trade
    // the account had no cash for.
    [Fact]
    public void APickWithNoOrderBehindItIsDrawnNotBoughtAndCountedInNoShare()
    {
        foreach (var (status, bought) in new[] { (PickStates.ToBuy, (DateOnly?)null), (PickStates.Open, Dec(29)), (PickStates.Target, Dec(29)), (PickStates.NotFilled, null) })
        {
            var listed = ListsPick(SetupFamilies.Pullback, "NONE", Dec(28), bought, status) with { Result = 2, EndedOn = Dec(30), Sale = 110m, SoldOn = Dec(30), Unfilled = "its price never came" };
            var index = OrdersOf(AccountOf(SetupFamilies.Pullback, planned: true, [], [listed]));
            var state = Assert.Single(OrderStatuses.Of(index, OrdersRead, true));

            Assert.Equal((OrderStatus.NotBought, Dec(28), Dec(28), PaperBooks.NoOrderPlaced, PaperBooks.NoOrderPlaced), (state.Kind, state.Listed, state.On!.Value, state.Untaken, state.RawReason));

            var drawn = Assert.Single(PickCells.AsTaken([listed], new OrderStatusBook(OrdersRead, true, [state])));

            Assert.Equal((PickStates.NotBought, PaperBooks.NoOrderPlaced, 100m), (drawn.Status, drawn.NotTaken, drawn.Buy!.Value));
            Assert.Equal(
                (null, null, null, null, null, null, null, null, null, null),
                (drawn.Result, drawn.Along, drawn.ReturnPct, drawn.EndedOn, drawn.NowClose, drawn.FilledOn, drawn.Sale, drawn.SoldOn, drawn.OfPlan, drawn.Unfilled));

            var summary = PicksScreen.Summary([drawn], OrdersRead);

            Assert.Equal((1, 0, 0, 0, 1), (summary.Listed, summary.Open, summary.Bought, summary.Decided, summary.NotBought));
            Assert.Contains("<td class=\"status\">Not bought: " + PaperBooks.NoOrderPlaced + "</td>", System.Net.WebUtility.HtmlDecode(new MarkRenderer().PicksTable([drawn], named: true, OrdersRead)), StringComparison.Ordinal);
        }

        var target = ListsPick(SetupFamilies.Pullback, "CASH", Dec(28), Dec(29), PickStates.Target) with { Result = 2, EndedOn = Dec(30) };
        var untaken = new OrderStatus("GSPC", SetupNames.WhoOf(SetupFamilies.Pullback, "S&P 500"), "CASH", Dec(28), OrderStatus.NotBought) { Family = SetupFamilies.Pullback, Untaken = PaperAccount.UnderTheCash };

        Assert.Equal((0, 1), PicksScreen.Summary(PickCells.AsTaken([target], new OrderStatusBook(OrdersRead, true, [untaken])), OrdersRead) is var counted ? (counted.Bought, counted.DecidedAtTarget) : default);
    }

    // The pick stands on no list of orders: none to place, none waiting, and none that left with nothing bought, where a stock waiting
    // on its buy and one its price never reached each stand on theirs.
    [Fact]
    public void APickWithNoOrderBehindItStandsOnNoListOfOrders()
    {
        var never = "its price never came";
        PickCell[] cells = [ListsPick(SetupFamilies.Pullback, "NONE", Dec(29), null), ListsPick(SetupFamilies.Pullback, "WAITS", Dec(29), null), ListsPick(SetupFamilies.Pullback, "NEVER", Dec(29), null) with { Unfilled = never }];
        var account = AccountOf(SetupFamilies.Pullback, planned: true, [RulesOwn(SetupFamilies.Pullback, "WAITS", Dec(29)), RulesOwn(SetupFamilies.Pullback, "NEVER", Dec(29))], cells);
        var index = OrdersOf(account);
        var book = new OrderStatusBook(OrdersRead, true, OrderStatuses.Of(index, OrdersRead, true));

        Assert.Equal(["NEVER", "NONE", "WAITS"], book.States.Select(state => state.Ticker).Order(StringComparer.Ordinal));

        var changes = OrderChanges.Of(OrdersRead, Dec(29), [index]).Changes;

        Assert.DoesNotContain(changes, change => change.Ticker == "NONE");
        Assert.Contains(changes, change => change is { Ticker: "NEVER", List: OrderChanges.Ended });

        var views = PaperBooks.Views([account], [], [], AccountSettings.Example, OrdersSessions, OrdersRead, (_, _) => 100m, _ => null);
        var page = PaperScreen.Page([account], views, OrdersRead, OrdersSessions, (_, _) => 100m, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, SetupFamilies.Pullback, "SPY", _ => null, settings: AccountSettings.Example);
        var drawn = RevisionScreen.WithOrders(page, [account], [], OrdersRead, OrdersSessions, (_, _) => 100m, _ => null, book);

        Assert.Equal(["WAITS"], drawn.Waiting.Values.SelectMany(rows => rows).Select(row => row.Ticker));
        Assert.Equal(["NEVER"], drawn.Left.Values.SelectMany(rows => rows).Select(row => row.Ticker));
        Assert.Equal(["NEVER"], RevisionScreen.LeftOf([], OrdersRead, OrdersSessions, [account], book).Select(row => row.Ticker));

        // The stock's own page says its rule met it again and placed nothing.
        var plan = Assert.Single(StockPlans.Of("NONE", book, 100m, [], null, null, _ => null, "S&P 500").Every);

        Assert.Equal(("Met the rules again; no second order was placed", "no trade", "Bounce in an uptrend, met again"), (plan.What, plan.Result, plan.Flag));
    }
}
