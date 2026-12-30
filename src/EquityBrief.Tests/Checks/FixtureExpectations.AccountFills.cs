using System.Globalization;
using System.Text.Json;

using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Shortlist;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The accounts of the constructed store's 21 waiting orders, one of each strategy on each index, as the mornings hold them and
// clear them: what each account bought beside what its strategy's own record did, through the one reader every page uses. A twin of
// the store that never read a morning says what every account would hold without the read.
// see: Each strategy runs on paper without the news check beside its account
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public partial class FixtureExpectations
{
    static readonly DateOnly OrderThirdDay = new(2027, 1, 7);

    static readonly DateOnly OrderFourthDay = new(2027, 1, 8);

    // The store with the price strategies' stocks traded at their own closes from the night their orders were placed, 21 December, to
    // the 31st, which each order is walked from; and the S&P 500's own list of that night, which its Bounce, Breakout and Strong
    // earnings accounts read beside their rules' trades.
    static async Task<TemporaryStore> TradedOrderStore()
    {
        var store = await OrderNewsStore();
        var night = Day(OrderPickNight);
        var rows = NewsOrders.Where(order => !order.Monthly).SelectMany(order => Enumerable.Range(0, 8).Select(step => BarOf(order.Ticker, OrderNewsDays.Step(OrderPickNight, step), order.Close))).ToList();

        rows.Add(RowOf("list_rule", ("session_date", night), ("rule", ListRules.Filter)));

        foreach (var order in NewsOrders.Where(order => order is { Index: "GSPC", Family: SetupFamilies.Pullback or BreakoutRule.Name or DriftRule.Name }))
        {
            rows.Add(RowOf("family_pick", ("session_date", night), ("ticker", order.Ticker), ("family", order.Family), ("state", FamilyList.Listed), ("place", 1), ("also", "[]")));
            rows.Add(order.Family == SetupFamilies.Pullback
                ? RowOf(
                    "gate_result",
                    ("ticker", order.Ticker), ("session_date", night), ("version", "1"), ("code", "constructed"), ("market", 1), ("trend", 1), ("setup", 1), ("trigger_pass", 1), ("trade", 1),
                    ("swing_entry", "50.00"), ("swing_stop", "47.00"), ("exclusions", "[]"), ("passed", 1), ("rank", 1), ("gates", """{"gates":[],"notes":[]}"""))
                : RowOf(
                    "family_result",
                    ("session_date", night), ("ticker", order.Ticker), ("family", order.Family), ("passed", 1), ("missed", 0), ("place", 1), ("entry", "50.00"), ("stop", "47.00"), ("exclusions", "[]"), ("gates", """{"gates":[]}""")));
        }

        store.Execute(string.Join("\n", rows));

        return store;
    }

    // 5 January as the strategies' own steps leave it: every price strategy's stock opens at $49.00, under the $50.00 its order waits
    // at, and every book's at $100.00, inside its range, so all 21 are bought.
    static void AllBoughtOnTheFifth(TemporaryStore store)
    {
        NextNight(store, [.. NewsOrders.Where(order => !order.Monthly).Select(order => (order.Ticker, 49m))]);
        store.Execute("UPDATE dip_trade SET bought_on = '2027-01-05', fill = '49.00';");
    }

    // A later session: the price strategies' stocks at one price all day, every other stock at another, the funds where they stood.
    static void TradedAt(TemporaryStore store, DateOnly on, decimal waited, decimal other)
    {
        var price = NewsOrders.Where(order => !order.Monthly).Select(order => order.Ticker).ToHashSet(StringComparer.Ordinal);

        TradedEach(store, on, ticker => price.Contains(ticker) ? waited : other);
    }

    // A later session, each stock at its own price all day, the funds where they stood.
    static void TradedEach(TemporaryStore store, DateOnly on, Func<string, decimal> priceOf) =>
        store.Execute(string.Join("\n",
        [
            .. EveryNewsOrder.SelectMany(order => new[] { BarOf(order.Ticker, on, priceOf(order.Ticker)), MoveOf(order.Ticker, on) }),
            .. new[] { ("SPY", 100m), ("IJH", 100m), ("IJR", 95m), ("XLE", 94m), ("XLU", 100m), ("XLF", 100m) }.Select(fund => FundBarOf(fund.Item1, on, fund.Item2)),
        ]));

    static FixedClock EveningOf(DateOnly day) => FixedClock.At(InNewYork(day, 20, 0), SessionZones.UnitedStates);

    static Task FillsOf(TemporaryStore store, DateOnly day) => new TradeFiller(EveningOf(day), store.DatabaseFile).RunAsync("fills-" + Day(day));

    static Task<AccountFillOutcome> AccountsOf(TemporaryStore store, DateOnly day, string run = "accounts") => new AccountFiller(EveningOf(day), store.DatabaseFile).RunAsync(run + "-" + Day(day));

    // Every account on a night as every page reads it: each strategy's order in a few words, every state and each account's worth
    // whole, the trades it took, and the stocks each strategy places no new order for. Asked without the read, the strategies' own
    // records alone.
    sealed record AccountsRead(IReadOnlyList<string> Said, string Whole, IReadOnlyDictionary<string, PaperTrade> Trades, IReadOnlyList<(string Family, string Ticker)> HeldOn);

    static async Task<AccountsRead> AccountsOn(TemporaryStore store, DateOnly night, bool without = false)
    {
        var (indices, _) = await AccountOrderWork.IndicesAsync(new PaperReads(store.DatabaseFile) { WithoutTheNewsCheck = without }, night, AccountSettings.Example);
        var states = indices.SelectMany(index => OrderStatuses.Of(index, night, recorded: true)).ToArray();

        static string InWords(OrderStatus state) => string.Join(", ", new[]
        {
            state.Ticker + " " + state.Kind,
            state.BoughtOn is { } on ? Day(on)[5..] + " at " + AtTwo(state.Paid!.Value) : null,
            state.SoldAt is { } sale ? "sold " + Day(state.On!.Value)[5..] + " at " + AtTwo(sale) : null,
            state.Unbought ? state.Reason : null,
        }.OfType<string>());

        return new(
            [.. states.Where(state => state.Family is not null).Select(InWords).Order(StringComparer.Ordinal)],
            string.Join('\n', states.Select(state => JsonSerializer.Serialize(state)).Concat(indices.SelectMany(index => index.Accounts.Select(account => FormattableString.Invariant($"{index.Index} {account.Who}: {account.Worth}"))))),
            indices.SelectMany(index => index.Accounts).SelectMany(account => account.Taken).ToDictionary(trade => trade.Ticker, StringComparer.Ordinal),
            [.. indices.SelectMany(index => PlannedTrades.HeldOn(index.Planned, night).Keys).Order()]);
    }

    static string[] EachOrder(Func<NewsOrder, string> said) => [.. NewsOrders.Select(order => order.Ticker + " " + said(order)).Order(StringComparer.Ordinal)];

    // The two mornings read whole. On the 5th 11 of the 21 are held, and on the 6th three of those are clear; every order's own record
    // bought it at the 5th's open.
    [Fact]
    public async Task AnOrderAMorningHeldStaysOutOfItsAccountUntilAMorningClearsItWhileItsStrategysOwnRecordStandsAsItWas()
    {
        using var store = await TradedOrderStore();
        using var twin = await TradedOrderStore();
        var held = MorningAnswers.Where(answer => answer.State == "held").Select(answer => answer.Ticker).ToHashSet(StringComparer.Ordinal);

        async Task<IReadOnlyList<(string Ticker, string State)>> Read(DateOnly day)
        {
            var clock = new CallClock(InNewYork(day, 8, 30));
            var run = await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), day);

            return [.. run.Orders.Select(read => (read.Order.Ticker, read.Morning.State))];
        }

        // Read before the open, a morning moves no order: each stands as the night before left it until its own night is worked.
        var before = await AccountsOn(store, OrderReadNight);

        Assert.Equal(MorningAnswers.Select(answer => (answer.Ticker, answer.State)), await Read(OrderReadDay));
        Assert.Equal(11, held.Count);
        Assert.All(before.Said, said => Assert.EndsWith(" waiting", said, StringComparison.Ordinal));
        Assert.Equal(before.Whole, (await AccountsOn(store, OrderReadNight)).Whole);
        Assert.Equal(before.Whole, (await AccountsOn(twin, OrderReadNight)).Whole);

        foreach (var one in new[] { store, twin })
        {
            AllBoughtOnTheFifth(one);
            await FillsOf(one, OrderReadDay);
        }

        // With the accounts' own step still to run, a held order waits already and is never drawn as the buy its strategy made.
        var first = await AccountsOn(store, OrderReadDay);

        Assert.Equal(EachOrder(order => held.Contains(order.Ticker) ? "waiting" : order.Monthly ? "bought, 01-05 at 100.00" : "bought, 01-05 at 49.00"), first.Said);

        var step = await AccountsOf(store, OrderReadDay);

        Assert.Equal("11 order(s) their strategy bought on a morning the news held them, the reads stopping buys from 2027-01-05; 11 row(s) written: 11 waiting", step.Detail);
        Assert.Equal(held.Order(StringComparer.Ordinal), step.Written.Select(row => row.Ticker).Order(StringComparer.Ordinal));
        Assert.All(step.Written, row => Assert.Equal((OrderReadDay, OrderReadDay, OrderReadDay), (row.Night, row.FirstHeld, row.LastHeld)));
        Assert.Equal(first.Whole, (await AccountsOn(store, OrderReadDay)).Whole);

        // Run again that night it writes nothing, and with no morning read it says so.
        Assert.Equal((11, 0), await AccountsOf(store, OrderReadDay, "again") is var again ? (again.Held, again.Written.Count) : default);
        Assert.Equal("no morning's read stops a buy yet, so every account bought what its strategy did", (await AccountsOf(twin, OrderReadDay)).Detail);

        // The next morning reads the held orders again, the books' among them, and none already bought but the partner's still waiting.
        Assert.Equal(
            held.Append("PARA").Order(StringComparer.Ordinal).Select(ticker => (ticker, ticker is "IMPA" or "QUAA" or "PULB" or "PARA" ? "clear" : "held")),
            (await Read(OrderSecondDay)).OrderBy(read => read.Ticker, StringComparer.Ordinal));

        foreach (var one in new[] { store, twin })
        {
            TradedAt(one, OrderSecondDay, 48.50m, 100.50m);
            await FillsOf(one, OrderSecondDay);
        }

        Assert.Equal("11 order(s) their strategy bought on a morning the news held them, the reads stopping buys from 2027-01-05; 11 row(s) written: 3 bought, 4 ended, 4 waiting", (await AccountsOf(store, OrderSecondDay)).Detail);

        // The three clear ones buy at the 6th's open, the four books held on both their mornings buy nothing, and the four price
        // strategies' still held wait on.
        Assert.Equal(
            EachOrder(order => order.Ticker switch
            {
                "IMPA" or "QUAA" => "bought, 01-06 at 100.50",
                "PULB" => "bought, 01-06 at 48.50",
                "QUAB" or "IMPC" or "QUAC" or "HEVC" => "not-bought, held back by the news on both its mornings",
                "DIPB" or "DRIC" or "BROB" or "PULA" => "waiting",
                _ => order.Monthly ? "bought, 01-05 at 100.00" : "bought, 01-05 at 49.00",
            }),
            (await AccountsOn(store, OrderSecondDay)).Said);

        // The 5th reads as it did that night, and the strategies' own records are the twin's on every night, to the cent.
        Assert.Equal(first.Whole, (await AccountsOn(store, OrderReadDay)).Whole);

        foreach (var night in new[] { OrderReadNight, OrderReadDay, OrderSecondDay })
        {
            var (with, without, never) = (await AccountsOn(store, night), await AccountsOn(store, night, without: true), await AccountsOn(twin, night));

            Assert.Equal(never.Whole, without.Whole);
            Assert.Equal(never.HeldOn, without.HeldOn);

            // No stock is a new pick of an account that missed it while its strategy still holds it.
            Assert.Equal(without.HeldOn, with.HeldOn);
        }
    }

    // Whose row an order's stands under: its live rule's, and for the S&P 500's sector heavyweights the page's own book, which names
    // no rule and is the account.
    static string OwnerOf(NewsOrder order) => order.Ticker == "HEVA" ? PaperBooks.PageList + " " + order.Family : LiveRuleOf(order);

    // One morning's answer to every strategy's order, as its row binds.
    static void EveryOrderAnswered(TemporaryStore store, DateOnly day, bool clear) => store.Execute(string.Join("\n", NewsOrders.Select(order => RowOf(
        "order_news",
        ("session_date", Day(day)), ("slot", OrderNewsDays.MorningSlot), ("index_code", order.Index), ("who", SetupNames.WhoOf(order.Family, Universes.ByCode(order.Index)!.Name)), ("ticker", order.Ticker),
        ("listed", Day(order.Monthly ? OrderReadNight : OrderPickNight)), ("run_id", "constructed-" + Day(day)), ("family", order.Family), ("last_day", Day(OrderSecondDay)), ("stops", 1), ("binds", 1),
        ("state", clear ? "clear" : "held"), ("reasons", clear ? string.Empty : "bad-news"), ("detail", "{}"), ("pin", 1), ("read_at", Day(day) + "T13:31:00Z")))));

    // What each book's account places on a stock it paid $100.50 for on the 6th, at a typical day of $2.00: the sector heavyweights from
    // the $100.00 they were chosen at, the other two from the price paid.
    static readonly IReadOnlyDictionary<string, (decimal Stop, decimal TakeProfit, bool Half)> ExitsOfTheLaterBuy = new Dictionary<string, (decimal Stop, decimal TakeProfit, bool Half)>(StringComparer.Ordinal)
    {
        ["IMPA"] = (96.50m, 106.50m, true), ["IMPB"] = (92.50m, 124.50m, false), ["IMPC"] = (96.50m, 106.50m, true),
        ["HEVA"] = (96.00m, 112.00m, true), ["HEVB"] = (92.00m, 124.00m, false), ["HEVC"] = (96.00m, 106.00m, false),
        ["QUAA"] = (92.50m, 124.50m, true), ["QUAB"] = (94.50m, 112.50m, false), ["QUAC"] = (92.50m, 116.50m, false),
    };

    // Every one of the 21 held on the 5th and clear on the 6th, so each account buys a day after its strategy at that day's open and
    // from then on holds a copy of its own: a book's with the stop and the take-profit its own price places.
    [Fact]
    public async Task EveryStrategysAccountOnEachIndexBuysOnTheClearMorningAfterAHeldOneAndSellsItsOwnCopyByItsOwnPrices()
    {
        using var store = await TradedOrderStore();
        using var twin = await TradedOrderStore();

        async Task Night(DateOnly day, Action<TemporaryStore> trades)
        {
            foreach (var one in new[] { store, twin })
            {
                trades(one);
                await FillsOf(one, day);
            }
        }

        EveryOrderAnswered(store, OrderReadDay, clear: false);
        await Night(OrderReadDay, AllBoughtOnTheFifth);
        Assert.Equal((21, 21), await AccountsOf(store, OrderReadDay) is var first ? (first.Held, first.Written.Count) : default);
        Assert.Equal(EachOrder(_ => "waiting"), (await AccountsOn(store, OrderReadDay)).Said);

        EveryOrderAnswered(store, OrderSecondDay, clear: true);
        await Night(OrderSecondDay, one => TradedAt(one, OrderSecondDay, 48.50m, 100.50m));

        var bought = await AccountsOf(store, OrderSecondDay);
        var exits = ExitsOfTheLaterBuy;

        static string Row(HeldFill row) => string.Join(' ', row.Index, row.Ticker, row.Family, "'" + row.Owner + "'", Day(row.Listed), row.State, "held " + Day(row.FirstHeld), "to " + Day(row.LastHeld), Day(row.FilledOn!.Value), AtTwo(row.Fill!.Value), row.Stop is { } stop ? AtTwo(stop) : "-", row.TakeProfit is { } aim ? AtTwo(aim) : "-", row.TakesHalf ? "half" : "whole");

        Assert.Equal(
            NewsOrders.Select(order => Row(new HeldFill(order.Index, OwnerOf(order), order.Family, order.Ticker, order.Monthly ? OrderReadNight : OrderPickNight, OrderSecondDay, HeldFill.Bought, OrderReadDay, OrderReadDay)
            {
                FilledOn = OrderSecondDay,
                Fill = order.Monthly ? 100.50m : 48.50m,
                Stop = order.Monthly ? exits[order.Ticker].Stop : null,
                TakeProfit = order.Monthly ? exits[order.Ticker].TakeProfit : null,
                TakesHalf = order.Monthly && exits[order.Ticker].Half,
            })).Order(StringComparer.Ordinal),
            bought.Written.Select(Row).Order(StringComparer.Ordinal));

        // Every row reads back as it was written, and each account draws its own buy with the exits it placed.
        Assert.Equal(bought.Written, (await new PaperReads(store.DatabaseFile).HeldFillsAsync()).Where(row => row.Night == OrderSecondDay));

        var holding = await AccountsOn(store, OrderSecondDay);

        Assert.Equal(EachOrder(order => order.Monthly ? "bought, 01-06 at 100.50" : "bought, 01-06 at 48.50"), holding.Said);
        Assert.All(exits, exit => Assert.Equal((exit.Value.Stop, exit.Value.TakeProfit), (holding.Trades[exit.Key].ExitStop, holding.Trades[exit.Key].Target)));

        // On the 7th every stock closes under its stop, the price strategies' at $40.00 and the books' at $80.00. A book sells at that
        // close, its result over the close it was chosen at, (80 - 100.50) / 100; a price strategy sells at the next open, $41.00, its
        // result in the $3.00 its rule risked, (41 - 48.50) / 3. Fundamentals sells at the next open too, $78.00, (78 - 100.50) / 100,
        // and holds the stock until then. Each strategy's own copy, bought a day earlier, ends the same nights.
        // see: Fundamentals sells at the next open after the close that decides it
        static bool AtTheOpen(NewsOrder order) => order is { Monthly: true, Family: ImprovingRule.Name };

        await Night(OrderThirdDay, one =>
        {
            TradedAt(one, OrderThirdDay, 40m, 80m);
            one.Execute("""
                UPDATE improving_trade SET ended_on = '2027-01-07', sale = '80.00', end_reason = 'a close under its stop', result = -0.2, benchmark = 0.0, cost = 0.0, edge = -0.2;
                UPDATE quality_holding SET ended_on = '2027-01-07', sale = '80.00', end_reason = 'a close under its stop', result = -0.2, benchmark = 0.0, cost = 0.0, edge = -0.2;
                UPDATE heavyweight_holding SET ended_on = '2027-01-07', exit_close = '80.00', reason = 'a close under its stop', result = -0.2, cut_return = 0.0;
                UPDATE index_heavyweight_rule_holding SET ended_on = '2027-01-07', exit_close = '80.00', reason = 'a close under its stop', result = -0.2, cut_return = 0.0;
                """);
        });

        var books = (await AccountsOf(store, OrderThirdDay)).Written;
        await AccountsOf(twin, OrderThirdDay);

        Assert.Equal(exits.Keys.Order(StringComparer.Ordinal), books.Select(row => row.Ticker).Order(StringComparer.Ordinal));
        Assert.Equal(3, books.Count(row => row.Family == ImprovingRule.Name));
        Assert.All(books, row => Assert.Equal(
            row.Family == ImprovingRule.Name
                ? (HeldFill.Bought, null, null, null, OrderThirdDay, "a close under its stop")
                : ((string, DateOnly?, decimal?, double?, DateOnly?, string?))(HeldFill.Sold, OrderThirdDay, 80m, -0.205, null, "a close under its stop"),
            (row.State, row.EndedOn, row.Sale, row.Result is { } made ? Math.Round(made, 9) : null, row.FiredOn, row.Reason)));
        Assert.Equal(
            EachOrder(order => !order.Monthly ? "bought, 01-06 at 48.50" : AtTheOpen(order) ? "bought, 01-06 at 100.50" : "sold, 01-06 at 100.50, sold 01-07 at 80.00"),
            (await AccountsOn(store, OrderThirdDay)).Said);

        await Night(OrderFourthDay, one =>
        {
            TradedAt(one, OrderFourthDay, 41m, 78m);
            one.Execute("""
                UPDATE family_trade SET ended_on = '2027-01-07', result = -2.6666666666666665;
                UPDATE index_rule_trade SET ended_on = '2027-01-07', result = -2.6666666666666665;
                UPDATE dip_trade SET ended_on = '2027-01-08', sale = '41.00', end_reason = 'stop', sessions = 3, result = -2.6666666666666665;
                """);
        });

        var plans = (await AccountsOf(store, OrderFourthDay)).Written;
        await AccountsOf(twin, OrderFourthDay);

        Assert.Equal(NewsOrders.Where(order => !order.Monthly || AtTheOpen(order)).Select(order => order.Ticker).Order(StringComparer.Ordinal), plans.Select(row => row.Ticker).Order(StringComparer.Ordinal));
        Assert.All(plans, row => Assert.Equal(
            row.Family == ImprovingRule.Name ? (HeldFill.Sold, OrderFourthDay, 78m, -0.225) : (HeldFill.Sold, OrderFourthDay, 41m, -2.5),
            (row.State, row.EndedOn!.Value, row.Sale!.Value, Math.Round(row.Result!.Value, 9))));

        // Each account's trade beside its strategy's own, and why it is compared with no other stock of its index.
        var (with, without) = (await AccountsOn(store, OrderFourthDay), await AccountsOn(store, OrderFourthDay, without: true));

        static string SoldAt(NewsOrder order) => AtTheOpen(order) ? "sold 01-08 at 78.00" : order.Monthly ? "sold 01-07 at 80.00" : "sold 01-08 at 41.00";

        Assert.Equal(EachOrder(order => (order.Monthly ? "sold, 01-06 at 100.50, " : "sold, 01-06 at 48.50, ") + SoldAt(order)), with.Said);
        Assert.Equal(EachOrder(order => (order.Monthly ? "sold, 01-05 at 100.00, " : "sold, 01-05 at 49.00, ") + SoldAt(order)), without.Said);
        Assert.All(NewsOrders, order => Assert.Equal((null, Uncompared.HeldBack), (with.Trades[order.Ticker].Edge, with.Trades[order.Ticker].Uncompared)));
        Assert.DoesNotContain(NewsOrders, order => without.Trades[order.Ticker].Uncompared == Uncompared.HeldBack);

        // Every night since reads as that night left it, and the strategies' own records are the twin's throughout, to the cent.
        Assert.Equal(EachOrder(_ => "waiting"), (await AccountsOn(store, OrderReadDay)).Said);
        Assert.Equal(holding.Said, (await AccountsOn(store, OrderSecondDay)).Said);

        foreach (var night in new[] { OrderReadNight, OrderReadDay, OrderSecondDay, OrderThirdDay, OrderFourthDay })
        {
            Assert.Equal((await AccountsOn(twin, night)).Whole, (await AccountsOn(store, night, without: true)).Whole);
        }
    }

    // The paper versions that sell during the day sell the trade their account holds, bought on the 6th, and not the one its strategy
    // bought on the 5th. A price strategy's stock opens at $45.75 on the 7th, under the $46.00 a buy at $49.00 would stop at and over
    // the $45.50 of the account's own $48.50, and at $45.25 on the 8th. Quality's and Fundamentals' stocks open on the 7th $0.25 under
    // the take-profit their account placed from $100.50, which is over the one their strategy placed from $100.00, and every book's on
    // the 8th $0.25 over it. On the 11th every stock is under every stop, the books' at $80.00, and on the 12th they open at $78.00.
    // Fundamentals sells what a close decides at the next open: what a half left at the 12th's, and in the version whose stop alone
    // sells during the day its take-profit at the 11th's.
    // see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
    [Fact]
    public async Task ThePaperVersionsSellingDuringTheDaySellWhatTheirAccountBoughtOnTheMorningThatClearedIt()
    {
        using var store = await TradedOrderStore();

        var levelsOf = NewsOrders.Where(order => order.Monthly).ToDictionary(order => order.Ticker, StringComparer.Ordinal);

        async Task Night(DateOnly day, Action<TemporaryStore> trades)
        {
            trades(store);
            await FillsOf(store, day);
            await AccountsOf(store, day);
            await new TakeProfitPaper(EveningOf(day), store.DatabaseFile, store.Root).RunAsync(day, TextWriter.Null);
        }

        // One session of the books' stocks at the prices given and the price strategies' at theirs.
        Action<TemporaryStore> Traded(DateOnly day, decimal waited, Func<string, decimal> book) => one =>
        {
            TradedAt(one, day, waited, 100m);
            one.Execute(string.Join("\n", levelsOf.Keys.Select(ticker => AtTwo(book(ticker)) is var price
                ? $"UPDATE bar SET open = '{price}', high = '{price}', low = '{price}', close = '{price}', raw_close = '{price}' WHERE ticker = '{ticker}' AND session_date = '{Day(day)}';"
                : string.Empty)));
        };

        await new TakeProfitPaper(EveningOf(OrderPickNight), store.DatabaseFile, store.Root).RunAsync(OrderPickNight, TextWriter.Null);

        EveryOrderAnswered(store, OrderReadDay, clear: false);
        await Night(OrderReadDay, AllBoughtOnTheFifth);

        store.Execute(string.Join("\n", levelsOf.Values.Select(order => order.Family == HeavyweightRule.Name
            ? OwnExitsOf(order)
            : $"UPDATE {(order.Family == QualityRule.Name ? "quality_holding" : "improving_trade")} SET stop = '{AtTwo(ExitsOfTheLaterBuy[order.Ticker].Stop - 0.50m)}', take_profit = '{AtTwo(ExitsOfTheLaterBuy[order.Ticker].TakeProfit - 0.50m)}' WHERE ticker = '{order.Ticker}';")));

        EveryOrderAnswered(store, OrderSecondDay, clear: true);
        await Night(OrderSecondDay, one => TradedAt(one, OrderSecondDay, 48.50m, 100.50m));
        await Night(OrderThirdDay, Traded(OrderThirdDay, 45.75m, ticker => ExitsOfTheLaterBuy[ticker].TakeProfit + (levelsOf[ticker].Family == HeavyweightRule.Name ? 0.25m : -0.25m)));
        await Night(OrderFourthDay, Traded(OrderFourthDay, 45.25m, ticker => ExitsOfTheLaterBuy[ticker].TakeProfit + 0.25m));
        await Night(new DateOnly(2027, 1, 11), Traded(new DateOnly(2027, 1, 11), 40m, _ => 80m));
        await Night(new DateOnly(2027, 1, 12), Traded(new DateOnly(2027, 1, 12), 40m, _ => 78m));

        // A book's half sells over its take-profit and the rest at $80.00, and the price each came to is the mean of the two.
        string Sold(NewsOrder order, bool atItsStop)
        {
            var book = order.Monthly ? ExitsOfTheLaterBuy[order.Ticker] : default;
            var over = book.TakeProfit + 0.25m;
            var atTheOpen = order is { Monthly: true, Family: ImprovingRule.Name };
            var (ended, on, sale, result) =
                !order.Monthly && atItsStop ? ("08", "08", 45.25m, (45.25m - 48.50m) / 3m)
                : !order.Monthly ? ("08", "11", 40m, (40m - 48.50m) / 3m)
                : atTheOpen && atItsStop ? (book.Half ? "11" : "08", "11", 80m, (80m - 100.50m) / 100m)
                : atTheOpen && book.Half ? ("11", "12", (over + 78m) / 2m, (((over + 78m) / 2m) - 100.50m) / 100m)
                : book.Half ? ("11", "11", (over + 80m) / 2m, (((over + 80m) / 2m) - 100.50m) / 100m)
                : order.Family == HeavyweightRule.Name ? ("07", "07", over, (over - 100.50m) / 100m)
                : ("08", "08", over, (over - 100.50m) / 100m);

            return string.Join('|', order.Index, order.Family, order.Ticker, "2027-01-06", order.Monthly ? "100.50" : "48.50", "2027-01-" + ended, "2027-01-" + on, sale.ToString("0.000", CultureInfo.InvariantCulture), result.ToString("0.00000", CultureInfo.InvariantCulture));
        }

        // The AI stock picker's one, bought on the 5th and never moved, ran out of its five days on the 11th.
        string Both(bool atItsStop) => string.Join('\n', NewsOrders.Select(order => Sold(order, atItsStop)).Append("GSPC|picker|PICA|2027-01-05|100.00|2027-01-11|2027-01-12|100.000|0.00000").Order(StringComparer.Ordinal));

        Assert.Equal(Both(atItsStop: false), string.Join('\n', SoldAtItsTakeProfit(store)));
        Assert.Equal(Both(atItsStop: true), string.Join('\n', SoldAtItsStop(store)));
        Assert.DoesNotContain(Query(store, $"SELECT detail FROM run_log WHERE stage = '{TakeProfitPaper.Stage}';"), detail => detail.Contains("not walked", StringComparison.Ordinal));
    }

    // Every trade the versions selling during the day hold: at the take-profit, and at the stop.
    static string[] SoldAtItsTakeProfit(TemporaryStore store) => SoldDuringTheDay(store, "take_profit_variant", "take_profit_trade", TakeProfitVariants.DuringTheDay);

    static string[] SoldAtItsStop(TemporaryStore store) => SoldDuringTheDay(store, "stop_variant", "stop_trade", StopVariants.Own);

    static string[] SoldDuringTheDay(TemporaryStore store, string version, string trade, string side)
    {
        static string Shown(string value, string form) => double.Parse(value, CultureInfo.InvariantCulture).ToString(form, CultureInfo.InvariantCulture);

        return
        [
            .. Query(store, $"SELECT v.index_code, v.account, t.ticker, t.bought, t.buy, t.ended_on, t.sold_on, t.sale, t.result FROM {trade} AS t JOIN {version} AS v ON v.id = t.variant_id WHERE t.side = '{side}';")
                .Select(row => row.Split('|'))
                .Select(row => string.Join('|', [.. row[..4], Shown(row[4], "0.00"), .. row[5..7], Shown(row[7], "0.000"), Shown(row[8], "0.00000")]))
                .Order(StringComparer.Ordinal),
        ];
    }

    // A book's order waits on its second morning at the top the night that placed it set, whatever its stock closed at since: $101.00,
    // half a typical day of $2.00 over the $100.00 of the 4th; and for one that split two for one on the 5th, $50.50 of the new shares.
    // The price check watches the same price.
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    [Fact]
    public async Task ABooksOrderWaitsOnItsSecondMorningAtThePriceOfTheNightThatPlacedIt()
    {
        using var store = await TradedOrderStore();

        EveryOrderAnswered(store, OrderReadDay, clear: false);
        store.Execute("UPDATE bar SET open = '50.00', high = '50.00', low = '50.00', close = '50.00' WHERE ticker = 'QUAA' AND session_date = '2027-01-04';");
        NextNight(store, [.. NewsOrders.Select(order => (order.Ticker, !order.Monthly ? 49m : order.Ticker == "QUAA" ? 50.30m : 100.60m))]);
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);

        var (indices, _) = await AccountOrderWork.IndicesAsync(new PaperReads(store.DatabaseFile), OrderReadDay, AccountSettings.Example);
        var waiting = indices.SelectMany(index => OrderStatuses.Of(index, OrderReadDay, recorded: true)).Where(state => state is { Books: true, Kind: OrderStatus.Waiting }).ToArray();
        (string Ticker, decimal Price)[] placed = [.. NewsOrders.Where(order => order.Monthly).Select(order => (order.Ticker, order.Ticker == "QUAA" ? 50.50m : 101.00m)).Order()];

        Assert.Equal(placed, waiting.Select(state => (state.Ticker, state.Price!.Value)).Order());
        Assert.All(waiting, state => Assert.Equal((OrderReadNight, true, OrderSecondDay), (state.Listed, state.Ranged, state.LastDay!.Value)));

        var watched = await FillCheck.WatchedAsync(EveningOf(OrderReadDay), store.DatabaseFile, store.Root, OrderSecondDay);

        Assert.Equal(placed, watched.Where(one => one.Kind == ReachChecks.Buy && placed.Any(order => order.Ticker == one.Ticker)).Select(one => (one.Ticker, one.Price)).Order());
    }

    // Every order held on the 5th and the 6th, and the two monthly books' reshuffle of 1 February finding each of their stocks again:
    // the row that ended each of those six orders is not its last. It waits again from that night's close of $102.00 and buys at the
    // $102.50 of the 2nd, its first clear morning. Fundamentals has no reshuffle, so its three stay ended.
    // see: A book buys at its next reshuffle a stock the news kept out on both its mornings
    [Fact]
    public async Task AnOrderItsAccountEndedOnBothMorningsWaitsAgainFromTheNextReshuffleAndBuysOnItsClearMorning()
    {
        using var store = await TradedOrderStore();
        var (reshuffle, after) = (new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 2));

        EveryOrderAnswered(store, OrderReadDay, clear: false);
        AllBoughtOnTheFifth(store);
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);
        EveryOrderAnswered(store, OrderSecondDay, clear: false);
        TradedAt(store, OrderSecondDay, 48.50m, 100.50m);
        await FillsOf(store, OrderSecondDay);
        await AccountsOf(store, OrderSecondDay);

        static string Ended(NewsOrder order) => order.Monthly ? "not-bought, held back by the news on both its mornings" : "not-bought, held back by the news to its last day";
        static bool Reshuffles(NewsOrder order) => order.Family is QualityRule.Name or HeavyweightRule.Name;

        for (var day = OrderThirdDay; day <= reshuffle; day = OrderNewsDays.Step(day, 1))
        {
            TradedAt(store, day, 48.50m, 102m);
        }

        store.Execute(string.Join("\n", NewsOrders.Where(Reshuffles).SelectMany(order => BookNight(order, reshuffle, chosen: true))));

        var placed = await AccountsOf(store, reshuffle);

        Assert.Equal(
            NewsOrders.Where(Reshuffles).Select(order => (order.Ticker, HeldFill.Waiting, (DateOnly?)reshuffle, (decimal?)102m)).Order(),
            placed.Written.Where(row => row.State == HeldFill.Waiting).Select(row => (row.Ticker, row.State, row.PlacedOn, row.PlacedClose)).Order());
        Assert.Equal(EachOrder(order => Reshuffles(order) ? "waiting" : Ended(order)), (await AccountsOn(store, reshuffle)).Said);

        EveryOrderAnswered(store, after, clear: true);
        TradedAt(store, after, 48.50m, 102.50m);
        await AccountsOf(store, after);

        Assert.Equal(EachOrder(order => Reshuffles(order) ? "bought, 02-02 at 102.50" : Ended(order)), (await AccountsOn(store, after)).Said);

        // The night that ended them still reads as that night left it.
        Assert.Equal(EachOrder(order => order.Monthly || order.Window == 10 ? Ended(order) : "waiting"), (await AccountsOn(store, OrderSecondDay)).Said);
    }

    // Held on both mornings, a price strategy's order whose last day was the 6th has ended with nothing bought while its strategy
    // holds the stock, so that strategy places no new order for it until the trade it missed would have ended.
    // see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
    [Fact]
    public async Task AStockItsAccountNeverBoughtIsNoNewPickUntilTheTradeItMissedWouldHaveEnded()
    {
        using var store = await TradedOrderStore();

        EveryOrderAnswered(store, OrderReadDay, clear: false);
        AllBoughtOnTheFifth(store);
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);
        EveryOrderAnswered(store, OrderSecondDay, clear: false);
        TradedAt(store, OrderSecondDay, 48.50m, 100.50m);
        await FillsOf(store, OrderSecondDay);
        await AccountsOf(store, OrderSecondDay);

        var missed = await AccountsOn(store, OrderSecondDay);

        Assert.Equal(
            EachOrder(order => order.Monthly ? "not-bought, held back by the news on both its mornings" : order.Window == 10 ? "not-bought, held back by the news to its last day" : "waiting"),
            missed.Said);
        Assert.Equal(NewsOrders.Where(order => !order.Monthly).Select(order => (order.Family, order.Ticker)).Order(), missed.HeldOn);

        // On the 7th the stocks close at $40.00: an order still waiting is broken at its stop of $47.00, and each strategy's own copy is
        // sold at the open of the 8th, from which night the stocks may be picked again.
        TradedAt(store, OrderThirdDay, 40m, 80m);
        await FillsOf(store, OrderThirdDay);
        await AccountsOf(store, OrderThirdDay);

        var broken = await AccountsOn(store, OrderThirdDay);

        Assert.Equal(9, broken.Said.Count(said => said.EndsWith(" not-bought, held back by the news when it fell to its stop on 7 Jan", StringComparison.Ordinal)));
        Assert.Equal(missed.HeldOn, broken.HeldOn);

        TradedAt(store, OrderFourthDay, 41m, 80m);
        store.Execute("""
            UPDATE family_trade SET ended_on = '2027-01-07', result = -2.6666666666666665;
            UPDATE index_rule_trade SET ended_on = '2027-01-07', result = -2.6666666666666665;
            UPDATE dip_trade SET ended_on = '2027-01-08', sale = '41.00', end_reason = 'stop', sessions = 3, result = -2.6666666666666665;
            """);
        await FillsOf(store, OrderFourthDay);
        await AccountsOf(store, OrderFourthDay);

        Assert.Empty((await AccountsOn(store, OrderFourthDay)).HeldOn);
        Assert.Empty((await AccountsOn(store, OrderFourthDay)).Trades);
    }
}
