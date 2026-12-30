using System.Text.RegularExpressions;

using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Returns;
using EquityBrief.Data;
using EquityBrief.Worker.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// Three orders of the S&P 500's own rules on stocks the page's list left out on the night of 5 January. Bounce orders BROA, which Breakout
// bought that morning, and PULA, whose own order of 21 December ran out on the 4th with nothing bought while the list reads it as open
// still; and Strong earnings orders PULA the same night. Each is beside a twin store whose list drew the first two and named the third
// under Bounce, so every page of the accounts has to read word for word the same.
// see: The S&P 500's Bounce orders a stock whatever another strategy's trade or an older setting's holds, and its three price accounts buy every order their rule places
public partial class FixtureExpectations
{
    static readonly (string Ticker, string Family, string HeldBy, decimal At)[] LeftOutPicks =
    [
        ("BROA", SetupFamilies.Pullback, BreakoutRule.Name, 48m),
        ("PULA", SetupFamilies.Pullback, SetupFamilies.Pullback, 50m),
        ("PULA", DriftRule.Name, SetupFamilies.Pullback, 50m),
    ];

    static async Task<TemporaryStore> ThreeOrderedOnTheFifth(bool listed)
    {
        var store = await PagedOrderStore();
        var ranOut = WaitingPlan(8).Replace("'", "''", StringComparison.Ordinal);
        var (night, before) = (Day(OrderReadDay), Day(OrderPickNight));
        var rules = NewsOrders.Where(order => order.Index == "GSPC").ToDictionary(order => order.Family, LiveRuleOf, StringComparer.Ordinal);

        // Eight trading days from 21 December end on 4 January. The list's own measure of the two stocks' first picks is open in one store
        // and over in the other.
        store.Execute($"UPDATE family_trade SET ended_on = '{Day(OrderReadNight)}', plan = '{ranOut}' WHERE ticker = 'PULA';\nUPDATE decision_card SET plan = '{ranOut}' WHERE ticker = 'PULA';");
        store.Execute(string.Join("\n", new[] { ("PULA", ForwardReturnSeries.Swing), ("BROA", BreakoutRule.Horizon) }.Select(pick => listed
            ? RowOf("forward_return", ("ticker", pick.Item1), ("session_date", before), ("horizon", pick.Item2), ("outcome", ForwardReturnSeries.Loss), ("resolved_on", "2026-12-30"), ("return_pct", -6.0), ("planned_risk", 6.0))
            : RowOf("forward_return", ("ticker", pick.Item1), ("session_date", before), ("horizon", pick.Item2)))));
        NextNight(store, ("BROA", 49m));

        foreach (var ((ticker, family, heldBy, at), place) in LeftOutPicks.Select((pick, step) => (pick, step + 1)))
        {
            var (stop, own) = (AtTwo(at - 3m), family == SetupFamilies.Pullback);
            var plan = (PlanOrder.FromJson(WaitingPlan(20))! with { Level = (double)at, RuleStop = (double)(at - 3m) }).Json();

            store.Execute(string.Join("\n",
            [
                own
                    ? RowOf(
                        "rule_pick",
                        ("index_code", "GSPC"), ("rule", rules[family]), ("ticker", ticker), ("session_date", night), ("family", family), ("place", place), ("entry", AtTwo(at)), ("stop", stop), ("target", AtTwo(at + 6m)),
                        ("reward_to_risk", 2.0), ("cap", 63), ("why", "{}"), ("plan", plan))
                    : RowOf(
                        "family_trade",
                        ("candidate", rules[family]), ("ticker", ticker), ("session_date", night), ("family", family), ("place", 1), ("entry", AtTwo(at)), ("stop", stop), ("risk_moves", 1.5), ("cap", 63), ("plan", plan)),
                own
                    ? RowOf(
                        "gate_result",
                        ("ticker", ticker), ("session_date", night), ("version", "1"), ("code", "constructed"), ("market", 1), ("trend", 1), ("setup", 1), ("trigger_pass", 1), ("trade", 1),
                        ("swing_entry", AtTwo(at)), ("swing_stop", stop), ("exclusions", "[]"), ("passed", 1), ("rank", place), ("gates", """{"gates":[],"notes":[]}"""))
                    : RowOf(
                        "family_result",
                        ("session_date", night), ("ticker", ticker), ("family", family), ("passed", 1), ("missed", 0), ("place", 1), ("entry", AtTwo(at)), ("stop", stop), ("exclusions", "[]"), ("gates", """{"gates":[]}""")),
                !listed
                    ? RowOf("family_pick", ("session_date", night), ("ticker", ticker), ("family", family), ("state", FamilyList.OpenTrade), ("also", "[]"), ("held_family", heldBy), ("held_night", before))
                    : own
                        ? RowOf("family_pick", ("session_date", night), ("ticker", ticker), ("family", family), ("state", FamilyList.Listed), ("place", place), ("also", ticker == "PULA" ? """["drift"]""" : "[]"))
                        : RowOf("family_pick", ("session_date", night), ("ticker", ticker), ("family", family), ("state", FamilyList.UnderAnother), ("also", "[]")),

                // The night's cards name the pick that holds a stock, and tonight's own where another setup lists it.
                RowOf(
                    "decision_card",
                    [
                        ("index_code", "GSPC"), ("session_date", night), ("family", family), ("ticker", ticker), ("place", listed && own ? place : 0), ("entry", AtTwo(at)), ("stop", stop),
                        ("rule", rules[family]), ("settings", "{}"), ("lines", "[]"), ("cap", 63), ("plan", plan),
                        .. listed && own ? Array.Empty<(string, object)>() : [("held_again", $$"""{"family":"{{heldBy}}","night":"{{(listed ? night : before)}}","index":"GSPC"}""")],
                    ]),
            ]));
        }

        await NightWorked(store, OrderReadDay);

        return store;
    }

    // The orders the rules placed on stocks the list left out join its picks from the night of 28 December on, after the picks of their own
    // night, by strategy and then by place, the newest night first; one of the night before is left out still, as are an idea's and a book's.
    // The page of one stock is handed that stock's alone.
    [Fact]
    public void TheOrdersAListLeftOutJoinItsPicksFromTheFirstNightOnTheNewestNightFirst()
    {
        var first = new DateOnly(2026, 12, 28);

        PlannedTradeRow Placed(string family, string ticker, DateOnly night, int place = 1, string owner = "the live rule") =>
            new(owner, "GSPC", family, ticker, night, place, 50m, 47m, null, null, 63, PlanOrder.FromJson(WaitingPlan(20))!, null, null, false, null, null, null);

        PickCell Drawn(string family, string ticker, DateOnly night) => new(ticker, null, night, string.Empty, 50m, 47m, null, PickStates.Waiting, 1, null, null, null, null, null, null, null, Family: family);

        PlannedTradeRow[] planned =
        [
            Placed(DriftRule.Name, "DRIFTED", first), Placed(SetupFamilies.Pullback, "SECOND", first, place: 2), Placed(SetupFamilies.Pullback, "FIRST", first), Placed(SetupFamilies.Pullback, "DRAWN", first),
            Placed(BreakoutRule.Name, "NEWER", first.AddDays(1)), Placed(SetupFamilies.Pullback, "BEFORE", new DateOnly(2026, 12, 24)), Placed(DriftRule.Name, "IDEA", first, owner: "an idea on the S&P 500"),
            Placed(QualityRule.Name, "BOOK", first),
        ];
        PickCell[] drawn = [Drawn(SetupFamilies.Pullback, "DRAWN", first), Drawn(SetupFamilies.Pullback, "OLDER", new DateOnly(2026, 12, 23))];

        string[] Of(IReadOnlyList<PickCell> cells, string? ticker = null) => [.. PlannedTrades.Cells(cells, planned, first.AddDays(1), ticker).Select(cell => FormattableString.Invariant($"{cell.Night:d MMM} {cell.Ticker} {cell.Setup}"))];

        Assert.Equal(["29 Dec NEWER Breakout", "28 Dec DRAWN Pullback", "28 Dec FIRST Pullback", "28 Dec SECOND Pullback", "28 Dec DRIFTED Earnings drift", "23 Dec OLDER Pullback"], Of(drawn));
        Assert.Equal(["28 Dec SECOND Pullback"], Of([], "SECOND"));
        Assert.Empty(Of([], "BEFORE"));
    }

    public partial class OrderNewsPages
    {
        // The pages of the accounts, whichever list a pick came by.
        static readonly string[] AccountPages =
        [
            .. new[] { "reached", "paper/orders", "paper/accounts", "paper/shared", "paper/closed", "paper/mine", "paper/changed", "paper/worth" }
                .Concat(NewsOrders.Select(order => "paper/rule/" + order.Family).Distinct())
                .Select(page => page + "?universe=500"),
        ];

        // The picks a stock's own page tells of from before the night it is drawn on, on the night of the three orders and the one after.
        static readonly Dictionary<(string Ticker, bool Since), string> PickedBefore = new()
        {
            [("BROA", false)] = "BROA 2026-12-21 open",
            [("PULA", false)] = "PULA 2026-12-21 not-filled",
            [("BROA", true)] = "BROA 2027-01-05 open, BROA 2026-12-21 open",
            [("PULA", true)] = "PULA 2027-01-05 open, PULA 2027-01-05 open, PULA 2026-12-21 not-filled",
        };

        // What the accounts of the three price strategies bought by a night, and what their audit finds.
        static async Task<string> BoughtBy(TemporaryStore store, DateOnly night)
        {
            var (indices, _) = await AccountOrderWork.IndicesAsync(new PaperReads(store.DatabaseFile), night, AccountSettings.Example);
            var bought = OrderStatuses.Of(indices.Single(index => index.Index == "GSPC"), night, recorded: true)
                .Where(state => state is { Family: SetupFamilies.Pullback or BreakoutRule.Name or DriftRule.Name, Kind: OrderStatus.Bought })
                .Select(state => $"{state.Family} {state.Ticker} {AtTwo(state.Paid!.Value)}")
                .Order(StringComparer.Ordinal);

            Assert.Empty(AccountAudit.Check(await AccountAudit.AccountsAsync(new PaperReads(store.DatabaseFile), night, AccountSettings.Example), []));

            return string.Join(", ", bought);
        }

        [Fact]
        public async Task AnOrderOfTheRulesOnAStockTheListLeftOutIsOnEveryPageAndBoughtInItsAccountAsAListedOneIs()
        {
            using var store = await ThreeOrderedOnTheFifth(listed: false);
            using var twin = await ThreeOrderedOnTheFifth(listed: true);
            string[] asked = [.. AccountPages, "home?universe=500", "tonight?universe=500", "name/BROA?universe=500", "name/PULA?universe=500"];

            async Task<(IReadOnlyDictionary<string, string> LeftOut, IReadOnlyDictionary<string, string> Listed)> Drawn(DateOnly night)
            {
                var pages = (LeftOut: await SentAt(store, InNewYork(night, 20, 55), asked), Listed: await SentAt(twin, InNewYork(night, 20, 55), asked));

                Assert.All(AccountPages, page => Assert.True(pages.LeftOut[page] == pages.Listed[page], page + FirstApart(pages.LeftOut[page], pages.Listed[page])));

                foreach (var one in new[] { store, twin })
                {
                    await TheProofsAgree(one, InNewYork(night, 20, 57));
                }

                return pages;
            }

            var ordered = await Drawn(OrderReadDay);

            // Each order is an idea of its own strategy's on Home and a new plan on Plans, by whichever way the list has its stock. BROA's
            // alone names another strategy, Breakout, which bought it that morning: one that two strategies order on one night names neither.
            foreach (var (pages, broa) in new[] { (ordered.LeftOut, "breakout"), (ordered.Listed, string.Empty) })
            {
                Assert.Equal(
                    ["drift PULA ", "pullback BROA " + broa, "pullback PULA "],
                    Regex.Matches(pages["home?universe=500"], "<article class=\"home-idea[^\"]*\" data-family=\"([a-z]+)\" data-ticker=\"([A-Z]+)\"(?: data-also-held=\"([a-z]*)\")?")
                        .Select(idea => $"{idea.Groups[1].Value} {idea.Groups[2].Value} {idea.Groups[3].Value}").Order(StringComparer.Ordinal));
                Assert.Equal(
                    ["BROA", "PULA", "PULA"],
                    Regex.Matches(pages["tonight?universe=500"], "<a class=\"pl-row[^>]*data-g=\"new\" data-ticker=\"([A-Z]+)\"").Select(row => row.Groups[1].Value).Order(StringComparer.Ordinal));
            }

            foreach (var one in new[] { store, twin })
            {
                TradedEach(one, OrderSecondDay, ticker => ticker switch { "BROA" => 47.50m, "PULA" => 49m, _ => NewsOrders.Any(order => order.Ticker == ticker && !order.Monthly) ? 55m : 100m });
                await NightWorked(one, OrderSecondDay);
            }

            var since = await Drawn(OrderSecondDay);

            // A stock's own page tells the picks of it alone from before the night it is drawn on, whichever way the list had them.
            foreach (var (ticker, (leftOut, listed)) in new[] { "BROA", "PULA" }.SelectMany(ticker => new[] { ordered, since }.Select(night => (ticker, night))))
            {
                string Before(IReadOnlyDictionary<string, string> pages) => string.Join(", ", Regex
                    .Matches(Regex.Match(pages[$"name/{ticker}?universe=500"], "<p class=\"picked\".*?</table>", RegexOptions.Singleline).Value, "<tr data-ticker=\"([A-Z]+)\" data-night=\"([0-9-]+)\" data-status=\"([a-z-]+)\"")
                    .Select(row => $"{row.Groups[1].Value} {row.Groups[2].Value} {row.Groups[3].Value}"));

                Assert.Equal(PickedBefore[(ticker, leftOut == since.LeftOut)], Before(leftOut));
                Assert.Equal(PickedBefore[(ticker, leftOut == since.LeftOut)], Before(listed));
            }

            // Bounce buys BROA with its own money beside Breakout's trade of it, and PULA beside Strong earnings'.
            const string Bought = "breakout BROA 49.00, drift PULA 49.00, pullback BROA 47.50, pullback PULA 49.00";

            Assert.Equal([Bought, Bought], [await BoughtBy(store, OrderSecondDay), await BoughtBy(twin, OrderSecondDay)]);

            // The strategy's own panel names each stock it ordered among its orders and none among those held back, and the stock's own page
            // says nothing of its being left out.
            var plans = ordered.LeftOut["tonight?universe=500"];

            string Panel(string family) => Regex.Match(plans, $"<section class=\"family-card\" data-family=\"{family}\".*?</section>", RegexOptions.Singleline).Value;

            Assert.Equal(["BROA buys if it falls to $48.00", "PULA buys if it falls to $50.00"], Ordered(Panel(SetupFamilies.Pullback)));
            Assert.Equal(["PULA buys if it falls to $50.00"], Ordered(Panel(DriftRule.Name)));
            Assert.Equal("2 stocks ordered tonight, named beneath.", Said(Panel(SetupFamilies.Pullback)));
            Assert.Equal("1 stock ordered tonight, named beneath.", Said(Panel(DriftRule.Name)));
            // Its row of the strategies counts what it ordered as the sentence above the table does, and does not say it found nothing.
            string Row(string family) => TextOf(Regex.Match(plans, $"<tr class=\"st-row\" data-setup=\"{family}\".*?</tr>", RegexOptions.Singleline).Value);

            Assert.Contains("2 picks tonight", Row(SetupFamilies.Pullback), StringComparison.Ordinal);
            Assert.Contains("1 pick tonight", Row(DriftRule.Name), StringComparison.Ordinal);
            Assert.All(new[] { SetupFamilies.Pullback, DriftRule.Name }, family =>
            {
                Assert.Contains($"data-setup=\"{family}\" data-count=\"0\" data-state=\"ordered tonight\"", plans, StringComparison.Ordinal);
                Assert.All(new[] { Web.Marks.MarkRenderer.MetAgainHeading, "qualified", "kept back" }, words => Assert.DoesNotContain(words, Panel(family), StringComparison.Ordinal));
            });
            Assert.All(new[] { "BROA", "PULA" }, ticker => Assert.DoesNotContain("does not list it", ordered.LeftOut[$"name/{ticker}?universe=500"], StringComparison.Ordinal));

            static string Said(string panel) => TextOf(Regex.Match(panel, "<span class=\"family-empty-line\"[^>]*>.*?</span>", RegexOptions.Singleline).Value).Trim();

            static string[] Ordered(string panel) =>
                [.. Regex.Matches(Regex.Match(panel, "<ul class=\"sp-rows\" data-rows=\"ordered\">.*?</ul>", RegexOptions.Singleline).Value, "<li>.*?</li>", RegexOptions.Singleline).Select(row => Regex.Replace(TextOf(row.Value.Replace("</b>", " ", StringComparison.Ordinal)), "\\s+", " ").Trim())];
        }
    }
}
