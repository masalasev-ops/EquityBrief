using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// Strong earnings on the S&P 400 and 600 put on the next open by the register's own command, on every page: its orders in their range
// beside the ones the version it replaced holds and waits on, and that version in the one card that sets the two side by side.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
public partial class FixtureExpectations
{
    // How the two buy and sell until the evening of 5 January, as their orders of 21 December state, and from that evening on: the buy
    // alone is changed.
    static PlanCombination AtALowerPrice => new(PlanPoints.DistanceEntry(2.22), 20, PlanPoints.TypicalStop(1.5), PlanPoints.RuleSale);

    static PlanCombination InFullInItsRange => new(PlanPoints.NextOpen, 0, PlanPoints.TypicalStop(1.5), PlanPoints.RuleSale) { Range = new RangeWidths(0.5, 2) };

    static IEnumerable<NewsOrder> BoughtInFull => NewsOrders.Where(order => order is { Family: DriftRule.Name, Index: "MID" or "SML" });

    static string FromTheFifth(NewsOrder order) => LiveRuleOf(order) + ", from 2027-01-05";

    // An order of the new version off a night's close, the typical day $2.00: at most a dollar over that close and no lower than four
    // under it, its stop $3.00 under the buy.
    static string InFullPlan(double close) =>
        new PlanOrder(InFullInItsRange.Words, PlanPoints.NextOpen, null, BuyRanges.OrderSessions, PlanPoints.TypicalStop(1.5), close - 3, null, 2, null, [], 3, null, 63) { Range = new BuyRange(close + 1, close - 4) }.Json();

    // DRIB, which the S&P 400's waits to buy at $50.00 under a close of $55.00, and DRIC, which the S&P 600's bought at $49.00 on the 5th.
    // That evening each index's rule is put on the next open, and the night that follows lists both stocks again under it: DRIB on the
    // page's own list, and DRIC kept from that list by its older listing, with the card a night writes of a stock met again while held.
    // The register's rows are given the settings the two run at.
    static async Task<TemporaryStore> InFullFromTheFifth()
    {
        var store = await PagedOrderStore();

        foreach (var trigger in TextRows(store, "SELECT name FROM sqlite_master WHERE type = 'trigger' AND tbl_name = 'candidate_register';"))
        {
            store.Execute($"DROP TRIGGER {trigger};");
        }

        foreach (var order in BoughtInFull)
        {
            var evaluator = IndexEvaluator(EvaluatorOf(order));
            var settings = Moved(IndexRules.Provisional(evaluator), [.. PlanHook.ParametersOf(AtALowerPrice).Select(one => (one.Key, one.Value))]);

            store.Execute($"UPDATE candidate_register SET parameters = '{CandidateEvaluator.Write(settings)}', evaluator_version = '{evaluator.Version}' WHERE candidate = '{LiveRuleOf(order)}';");
        }

        NextNight(store, ("DRIC", 49m));

        foreach (var (order, second) in BoughtInFull.Select((order, second) => (order, second)))
        {
            var (code, said) = await RegisterVerbAt(
                store, new DateTimeOffset(2027, 1, 5, 22, 0, second, TimeSpan.Zero),
                RegisterVerb.ReplaceLive, LiveRuleOf(order), "--combination", InFullInItsRange.Words, "--evidence", "the operator's word");

            Assert.True(code == 0, said);
        }

        return store;
    }

    // The night of the 5th, its two new orders among what the strategies' own steps list.
    static async Task InFullListed(TemporaryStore store)
    {
        foreach (var (order, close) in BoughtInFull.Zip([55.0, 49.0]))
        {
            var (entry, stop) = (close.ToString("0.00", CultureInfo.InvariantCulture), (close - 3).ToString("0.00", CultureInfo.InvariantCulture));
            var held = order.Ticker == "DRIC";
            (string, object)[] stock = [("index_code", order.Index), ("session_date", Day(OrderReadDay)), ("ticker", order.Ticker), ("family", order.Family)];
            (string, object)[] card = [.. stock, ("entry", entry), ("stop", stop), ("rule", FromTheFifth(order)), ("settings", "{}"), ("lines", "[]"), ("cap", 63), ("plan", InFullPlan(close))];

            store.Execute(string.Join("\n",
                RowOf("index_rule_trade", [("candidate", FromTheFifth(order)), .. stock, ("place", 1), ("entry", entry), ("stop", stop), ("cap", 63), ("risk_moves", 1.5), ("plan", InFullPlan(close))]),
                RowOf("index_family_result", [.. stock, ("passed", 1), ("place", 1), ("entry", entry), ("stop", stop), ("gates", """{"gates":[]}""")]),
                held
                    ? RowOf("index_family_pick", [.. stock, ("state", FamilyList.OpenTrade), ("also", "[]"), ("held_family", order.Family), ("held_night", Day(OrderPickNight))])
                    : RowOf("index_family_pick", [.. stock, ("state", FamilyList.Listed), ("place", 1), ("also", "[]")]),
                held
                    ? RowOf("decision_card", [.. card, ("place", 0), ("held_again", JsonSerializer.Serialize(new { family = order.Family, night = Day(OrderPickNight), index = order.Index }))])
                    : RowOf("decision_card", [.. card, ("place", 1)])));
        }

        await NightWorked(store, OrderReadDay);
    }

    public partial class OrderNewsPages
    {
        // The card that sets the two versions side by side, which with the replaced one's own page is all that draws it.
        const string BesideCard = "<section class=\"card\" data-card=\"paper-beside\">.*?</section>";

        const string ReplacedKey = "as-revision-1-ran";

        const string OldOnThe400 = "paper/rule/drift/the-mid-drift-rule-as-revision-1-ran?universe=400";

        const string OldOnThe600 = "paper/rule/drift/the-sml-drift-rule-as-revision-1-ran?universe=600";

        static readonly string[] OfTheTwoIndexes =
        [
            .. from page in new[] { "home", "tonight", "reached", "paper/orders", "paper/accounts", "paper/closed", "paper/changed", "paper/mine", "paper/worth", "paper/rule/drift", "paper/rule/pullback", "run", "loop", "loop/case" }
               from index in new[] { "400", "600" }
               select $"{page}?universe={index}",
        ];

        static string BesideOn(string page) => PartOf(page, BesideCard);

        // The card's table as a reader reads a row: its words, the new version's figure and the old one's.
        static string[] ComparedOn(string page) =>
        [
            .. Regex.Matches(Regex.Match(page, BesideCard, RegexOptions.Singleline).Value, "<tr data-row=\"[a-z]+\">(.*?)</tr>", RegexOptions.Singleline)
                .Select(row => string.Join(" | ", row.Groups[1].Value.Split("</td>", StringSplitOptions.RemoveEmptyEntries).Select(TextOf))),
        ];

        // No other page draws the version replaced, by its key, its paper name or what its one holding lost, and none draws a price an
        // order buys at up to without its dollar sign. Run alone gives the names the two versions were registered under, in its row of
        // the command.
        static void TheOldOneStandsInItsCardAlone(IReadOnlyDictionary<string, string> pages) =>
            Assert.All(pages, page =>
            {
                Assert.DoesNotMatch(@"\bup to \d[\d,]*\.\d\d", TextOf(page.Value));

                if (page.Key.Contains(ReplacedKey, StringComparison.Ordinal))
                {
                    return;
                }

                var rest = Regex.Replace(page.Value, BesideCard, string.Empty, RegexOptions.Singleline);

                Assert.DoesNotContain("1,020", rest, StringComparison.Ordinal);
                Assert.True(page.Key.StartsWith("run", StringComparison.Ordinal) || !rest.Contains(ReplacedKey, StringComparison.Ordinal), page.Key + " links to the version replaced");
                Assert.True(page.Key.StartsWith("run", StringComparison.Ordinal) || !rest.Contains("as revision 1 ran", StringComparison.Ordinal), page.Key + " names the version replaced");
            });

        // Each count in the card is held to the rows it counts, as the sweep holds every count: the running version's to the lists its own
        // page draws, and the replaced one's to those of the page the card links.
        static void TheCardsCountsAreTheirRows(IReadOnlyDictionary<string, string> pages, string strategy, string replaced)
        {
            var own = new SiteSweep.Drawn(SiteCopy.Canonical("#/" + replaced), string.Empty, string.Empty, 200, pages[replaced], TimeSpan.Zero, true);
            var drawn = new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal) { [own.Address] = own };

            Assert.Empty(SiteSweep.Counted(pages[strategy], "#/" + strategy, drawn, away: false).Select(found => found.Words));
            Assert.DoesNotContain(
                SiteSweep.Counted(pages[strategy], "#/" + strategy, drawn),
                found => found.Words.Contains(ReplacedKey, StringComparison.Ordinal) || found.Words.Contains("the page it opens", StringComparison.Ordinal));
        }

        // Before each of the two mornings they may buy on, the new orders' news is read as any order's is, and nothing is read for the
        // version each replaced, which no broker holds: DRIB's clear, and DRIC's held, its one story read by no answer. What a broker is
        // told to cancel is the order as its own plan states it, though the typical day its night stored would put its range some cents off.
        [Fact]
        public async Task ANewVersionsOrdersAreReadBeforeBothTheirMorningsInTheirOwnRangeAndNoneOfTheVersionReplaced()
        {
            using var store = await InFullFromTheFifth();

            await InFullListed(store);
            store.Execute($"DELETE FROM indicator WHERE name = 'atr14' AND ticker = 'DRIC' AND session_date = '{Day(OrderReadDay)}';"
                + RowOf("indicator", ("ticker", "DRIC"), ("session_date", Day(OrderReadDay)), ("name", "atr14"), ("value", 2.5), ("bar_count", 14)));

            string[] ReadOn(DateOnly day) =>
                [.. Query(store, $"SELECT index_code || ' ' || ticker || ', picked ' || listed || ', to ' || last_day || ' at ' || price || ': ' || state FROM order_news WHERE session_date = '{Day(day)}' AND ticker IN ('DRIB', 'DRIC') ORDER BY ticker;")];

            async Task<string?> ToCancel(DateOnly night) =>
                Assert.Single((await new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(night.AddDays(1), 9, 0), SessionZones.UnitedStates)).MorningOrdersAsync(night, AccountSettings.Example)).Held, one => one.Order.Ticker == "DRIC").Row.OrderNote;

            Assert.Equal(0, (await StartedAt(store, InNewYork(OrderSecondDay, 8, 30))).Code);
            Assert.Equal(["MID DRIB, picked 2027-01-05, to 2027-01-07 at 56: clear", "SML DRIC, picked 2027-01-05, to 2027-01-07 at 50: held"], ReadOn(OrderSecondDay));
            Assert.Equal("above it, a limit at $50.00 for 2 days; under $45.00, no trade", await ToCancel(OrderReadDay));

            // That day DRIB buys at its open of $55.50. DRIC opens at $49.50, inside its range, and is kept from buying, so it is read again on
            // its last morning.
            TradedEach(store, OrderSecondDay, ticker => ticker switch { "DRIB" => 55.5m, "DRIC" => 49.5m, _ => NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 55m : 100m });
            await NightWorked(store, OrderSecondDay);

            // The day's checks watch DRIC with its floor on that second morning, the first its account may buy it on.
            Assert.Contains("buy DRIC at 50.00 down to 45.00", await WatchedOn(store, OrderThirdDay));
            Assert.Equal(0, (await StartedAt(store, InNewYork(OrderThirdDay, 8, 30))).Code);
            Assert.Equal(["SML DRIC, picked 2027-01-05, to 2027-01-07 at 50: held"], ReadOn(OrderThirdDay));
            Assert.Equal("above it, a limit at $50.00 that day; under $45.00, no trade", await ToCancel(OrderSecondDay));

            // Held on both, it buys nothing, and its night says the news kept it out.
            TradedEach(store, OrderThirdDay, ticker => ticker switch { "DRIB" => 55.5m, "DRIC" => 49.5m, _ => NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 55m : 100m });
            await NightWorked(store, OrderThirdDay);

            var ended = (await new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(OrderThirdDay, 21, 30), SessionZones.UnitedStates)).OrderStatusesAsync("SML", OrderThirdDay, AccountSettings.Example)).States.Where(state => state.Ticker == "DRIC" && state.Listed == OrderReadDay);

            Assert.Equal(OrderStatus.NotBought, Assert.Single(ended).Kind);
        }

        // What the checks of a day watch of the two stocks: what for, at which price, and for an order in a range the open under which
        // it buys nothing.
        static async Task<string[]> WatchedOn(TemporaryStore store, DateOnly day) =>
        [
            .. (await FillCheck.WatchedAsync(FixedClock.At(InNewYork(day, 10, 0), SessionZones.UnitedStates), store.DatabaseFile, store.Root, day))
                .Where(one => one.Ticker is "DRIB" or "DRIC")
                .Select(one => $"{one.Kind} {one.Ticker} at {AtTwo(one.Price)}{(one.Floor is { } floor ? " down to " + AtTwo(floor) : string.Empty)}")
                .Order(StringComparer.Ordinal),
        ];

        // Through the day the checks watch each new order at the top of its range, with its floor on the first morning alone, and nothing
        // of the version replaced: the $50.00 it waits for DRIB at and the stop of the DRIC it holds are in no check and no message.
        [Fact]
        public async Task ANewVersionsOrdersAreWatchedThroughTheDayInTheirRangeAndNothingOfTheVersionReplaced()
        {
            using var store = await InFullFromTheFifth();

            await InFullListed(store);
            Assert.Equal(["buy DRIB at 56.00 down to 51.00", "buy DRIC at 50.00 down to 45.00"], await WatchedOn(store, OrderSecondDay));

            // DRIB opens over its range and comes down into it, and DRIC opens under its own.
            var (sent, _) = await CheckedWithAPhone(
                store, new TimeOnly(10, 0), newsAgain: null, OrderSecondDay,
                order => order.Ticker switch { "DRIB" => (57m, 55.8m, 56.5m), "DRIC" => (44m, 43m, 46m), _ => (200m, 200m, 200m) });

            Assert.Equal(
                "Reached its buy price: DRIB (Strong earnings on the S&P 400, S&P 400, picked 5 Jan), seen by the 10 am check. Order filled at $56.00; price at the check $56.50. Delayed quote; confirmed by tonight's run.",
                Assert.Single(sent, one => one.Text.Contains("DRIB", StringComparison.Ordinal) || one.Text.Contains("DRIC", StringComparison.Ordinal)).Text);

            var reached = await ReachedPages(store, InNewYork(OrderSecondDay, 10, 30));

            Assert.Contains("Order filled at $56.00Buys $51.00 to $56.00 · day low $55.80", TextOf(Assert.Single(RowsIn(reached[400], "buy"), row => row.Ticker == "DRIB").Row), StringComparison.Ordinal);
            Assert.Contains("$44.00Buys $45.00 to $50.00 · day low $43.00", TextOf(Assert.Single(RowsIn(reached[600], ReachChecks.Outside), row => row.Ticker == "DRIC").Row), StringComparison.Ordinal);

            // DRIB never comes down to $56.00 that day by its bar, so its order stands for a second morning, with no floor on it. DRIC's is
            // over the evening it opened under its range.
            TradedEach(store, OrderSecondDay, ticker => ticker switch { "DRIB" => 57m, "DRIC" => 44m, _ => NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 55m : 100m });
            await NightWorked(store, OrderSecondDay);
            Assert.Equal(["buy DRIB at 56.00"], await WatchedOn(store, OrderThirdDay));
        }

        // From the evening of the change to the second night of the new version, over every page of the two indexes: DRIB bought by it on
        // the S&P 400, and on the S&P 600 DRIC, which the version replaced holds, ordered by it as if nothing held the stock.
        [Fact]
        public async Task ANewVersionsOrdersAreOnEveryPageAndTheVersionItReplacedStandsInOneCardBesideIt()
        {
            using var store = await InFullFromTheFifth();
            var before = await SentAt(
                store, InNewYork(OrderReadDay, 17, 30),
                [.. OfTheTwoIndexes.Where(page => new[] { "home", "paper/orders", "paper/rule/drift", "loop/case" }.Any(opening => page.StartsWith(opening, StringComparison.Ordinal))), "paper/rule/drift?universe=500"]);

            // Before its first night the strategy's page says the two will stand side by side, no page names a stock the old one picked, and
            // each page of the index says from which day the new settings run. The S&P 500's, which changed nothing, has no such card.
            Assert.All(before, page => Assert.DoesNotMatch("\\bDRI[BC]\\b", page.Value));
            Assert.All(
                before.Where(page => !page.Key.EndsWith("universe=500", StringComparison.Ordinal)),
                page => Assert.Contains("New settings run from 5 Jan for Strong earnings. What its older settings picked and bought is not shown.", TextOf(page.Value), StringComparison.Ordinal));
            Assert.DoesNotContain("paper-beside", before["paper/rule/drift?universe=500"], StringComparison.Ordinal);
            Assert.All(new[] { "400", "600" }, index =>
            {
                var card = BesideOn(before[$"paper/rule/drift?universe={index}"]);

                Assert.Contains("Revision 1 beside revision 2", card, StringComparison.Ordinal);
                Assert.EndsWith("Revision 1 was replaced on 5 Jan 2027. It goes on trading on paper with its own money, so the two can be compared, and it counts in no total. The two stand side by side here once the night of 5 Jan 2027 has run.", card, StringComparison.Ordinal);
            });

            await InFullListed(store);

            var first = await SentAt(store, InNewYork(OrderReadDay, 21, 30), [.. OfTheTwoIndexes, "name/DRIB?universe=400", "name/DRIC?universe=600", OldOnThe400, OldOnThe600]);

            TheOldOneStandsInItsCardAlone(first);

            // DRIB closed at $55.00 and DRIC at $49.00. Each new order stands on Orders in a broker's words beside the one to cancel, which
            // the old version had placed under the rule's name, and on Home, Plans and the stock's own page as an idea bought in its range,
            // none of them counted among what buys only on a dip.
            foreach (var (index, ticker, order, top, floor, close) in new[] { ("400", "DRIB", "Buy 178 DRIB", "$56.00", "$51.00", "$55.00"), ("600", "DRIC", "Buy 200 DRIC", "$50.00", "$45.00", "$49.00") })
            {
                var (home, plans, orders) = (first[$"home?universe={index}"], first[$"tonight?universe={index}"], TabOf(first[$"paper/orders?universe={index}"], "rules"));
                var idea = PartOf(home, $"<article class=\"home-idea [^>]*data-ticker=\"{ticker}\".*?</article>");
                var whole = $"Buys at the next open if it opens at or under {top}. If it opens higher, an order waits at {top} for 2 days. If it opens under {floor}, there is no trade.";

                Assert.Contains($"data-broker=\"{order} at the open if at or under {top}; above it, a limit at {top} for 2 days; under {floor}, no trade good until 7 Jan\"", Assert.Single(OrdersIn(orders, "new"), row => row.Ticker == ticker).Row, StringComparison.Ordinal);
                Assert.EndsWith("was replaced on 5 Jan, and its unfilled orders ended with it. Cancel the order at your broker.", TextOf(Assert.Single(OrdersIn(orders, "ended"), row => row.Ticker == ticker).Row), StringComparison.Ordinal);
                Assert.Contains(ticker == "DRIB" ? whole : $"its order was placed: it buys at up to {top}, at the next open or within 2 days.", idea, StringComparison.Ordinal);
                Assert.Equal(("new", $"at the next open, or within 2 days; none under {floor}"), (OrdersOnPlans(plans)[ticker].Group, OrdersOnPlans(plans)[ticker].When));
                Assert.All(new[] { home, plans }, page => Assert.DoesNotContain("only on a dip", page, StringComparison.Ordinal));

                var stock = TextOf(first[$"name/{ticker}?universe={index}"]);

                Assert.Contains(whole, stock, StringComparison.Ordinal);
                Assert.Contains($"bought at up to {top} at the next open or within 2 days, its last close {close}", stock, StringComparison.Ordinal);
                Assert.Contains("has no variant of revision 2 trading on paper.", first[$"paper/rule/drift?universe={index}"], StringComparison.Ordinal);
            }

            // The two accounts at that night's close. The old one waits for DRIB as the new one does, and holds the 204 shares of DRIC it
            // bought that day, its costs of $6 counted.
            Assert.Equal(
                ["Made or lost | $0 | $0", "Trades bought | 0 | 0", "Trades sold | 0 | 0", "Open now | 0 | 0", "Waiting to buy now | 1 | 1", "The account now | $100,000 | $100,000"],
                ComparedOn(first["paper/rule/drift?universe=400"]));
            Assert.Equal(
                ["Made or lost | $0 | $0", "Trades bought | 0 | 0", "Trades sold | 0 | 0", "Open now | 0 | 1", "Waiting to buy now | 1 | 0", "The account now | $100,000 | $99,994"],
                ComparedOn(first["paper/rule/drift?universe=600"]));
            Assert.EndsWith("Both are counted from that close, so there is nothing to compare yet. See revision 1's own trades.", BesideOn(first["paper/rule/drift?universe=400"]), StringComparison.Ordinal);

            // A list's table is wider than a phone and scrolls sideways, which would leave every figure of one this small off the screen.
            Assert.Contains("<table class=\"list-table beside-table\" data-beside-table>", first["paper/rule/drift?universe=400"], StringComparison.Ordinal);
            Assert.Contains(".list-table.beside-table{min-width:0;", Stylesheet.Css, StringComparison.Ordinal);
            TheCardsCountsAreTheirRows(first, "paper/rule/drift?universe=400", OldOnThe400);
            TheCardsCountsAreTheirRows(first, "paper/rule/drift?universe=600", OldOnThe600);
            await TheProofsAgree(store, InNewYork(OrderReadDay, 21, 40));

            TradedEach(store, OrderSecondDay, ticker => ticker switch { "DRIB" => 55.5m, "DRIC" => 44m, _ => NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 55m : 100m });
            await NightWorked(store, OrderSecondDay);

            var second = await SentAt(store, InNewYork(OrderSecondDay, 21, 30), [.. OfTheTwoIndexes, OldOnThe400, OldOnThe600]);

            TheOldOneStandsInItsCardAlone(second);

            // DRIB opens at $55.50, inside its range, and is bought. DRIC opens at $44.00, under the $45.00 its range ends at, and is not; the
            // 204 shares the old version holds are $5.00 lower each.
            Assert.Equal(
                ["Made or lost | -$6 | $0", "Trades bought | 1 | 0", "Trades sold | 0 | 0", "Open now | 1 | 0", "Waiting to buy now | 0 | 1", "The account now | $99,994 | $100,000"],
                ComparedOn(second["paper/rule/drift?universe=400"]));
            Assert.Contains("Revision 2 is $6 behind revision 1 since then.", BesideOn(second["paper/rule/drift?universe=400"]), StringComparison.Ordinal);
            Assert.Equal(
                ["Made or lost | $0 | -$1,020", "Trades bought | 0 | 0", "Trades sold | 0 | 0", "Open now | 0 | 1", "Waiting to buy now | 0 | 0", "The account now | $100,000 | $98,974"],
                ComparedOn(second["paper/rule/drift?universe=600"]));
            Assert.Contains("Revision 2 is $1,020 ahead of revision 1 since then.", BesideOn(second["paper/rule/drift?universe=600"]), StringComparison.Ordinal);
            Assert.Contains("It opened below its buy range on 6 Jan, so the rule no longer wants it.", TextOf(Assert.Single(OrdersIn(TabOf(second["paper/orders?universe=600"], "rules"), "ended"), row => row.Ticker == "DRIC").Row), StringComparison.Ordinal);
            Assert.Contains("DRIB", second["paper/accounts?universe=400"], StringComparison.Ordinal);
            Assert.DoesNotContain("DRIC", second["paper/accounts?universe=600"], StringComparison.Ordinal);

            // The old version's own page: its account since its own first day, what it holds and what it waits for.
            Assert.All(new[] { OldOnThe400, OldOnThe600 }, page => Assert.Contains("Strong earnings, revision 1, replaced on 5 Jan 2027", second[page], StringComparison.Ordinal));
            Assert.Matches("0 open · <[^>]*>1</[^>]*> waiting|0 open · 1 waiting", TextOf(second[OldOnThe400]));
            Assert.Contains("DRIC", second[OldOnThe600], StringComparison.Ordinal);
            Assert.Contains("$98,974", second[OldOnThe600], StringComparison.Ordinal);
            TheCardsCountsAreTheirRows(second, "paper/rule/drift?universe=400", OldOnThe400);
            TheCardsCountsAreTheirRows(second, "paper/rule/drift?universe=600", OldOnThe600);
            await TheProofsAgree(store, InNewYork(OrderSecondDay, 21, 40));
        }
    }
}
