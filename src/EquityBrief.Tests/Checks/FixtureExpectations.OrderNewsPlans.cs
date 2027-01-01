using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Shortlist;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Tests.Tools;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Dips;
using EquityBrief.Worker.Improving;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Quality;

using Xunit;

namespace EquityBrief.Tests.Checks;

// Home and Plans with each order's news on it: over the constructed store's 21 orders of the seven strategies on all three indexes,
// from the evening the books' are placed to the last morning they stand, and what the two proofs make of the same pages.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public partial class FixtureExpectations
{
    // The store with what Home and Plans read of a night beside its orders: that each night was worked on each index, the card each
    // night stored of each order it placed, and why the books chose theirs. Each book's card holds the exits its book places from the
    // $100.00 close, its stop so many $2.00 typical moves under it and its take-profit a multiple of that risk.
    static async Task<TemporaryStore> PagedOrderStore()
    {
        var store = await TradedOrderStore();

        store.Execute(string.Join("\n",
        [
            .. NightOfStrategies(OrderPickNight),
            .. NightOfStrategies(OrderReadNight),
            .. ListingsOf(OrderPickNight),
            RowOf("list_rule", ("session_date", Day(OrderReadNight)), ("rule", ListRules.Filter)),
            .. NewsOrders.Where(order => !order.Monthly).SelectMany(PassedOn),
            .. NewsOrders.Select(CardOf),
            .. NewsOrders.SelectMany(order => BookNight(order, OrderReadNight)),
            .. NewsOrders.Where(order => order.Family == HeavyweightRule.Name).Select(OwnExitsOf),
        ]));

        return store;
    }

    // The exits the sector heavyweights' own record places on a stock from the close of the night it chose it.
    static string OwnExitsOf(NewsOrder order) => FormattableString.Invariant(
        $"UPDATE {(order.Index == "GSPC" ? "heavyweight_holding" : "index_heavyweight_rule_holding")} SET stop = '{AtTwo(ExitsOf(order).Stop)}', take_profit = '{AtTwo(ExitsOf(order).Target)}', take_profit_from = '{TakenFrom(order)}' WHERE ticker = '{order.Ticker}';");

    // Where a book's take-profit comes from, as the store keeps it.
    static string TakenFrom(NewsOrder order) =>
        BookExits.Of(order.Family, order.Index) is { Half: true } half ? TakeProfit.StoredHalf(half.Multiple) : FormattableString.Invariant($"risk {BookExits.Of(order.Family, order.Index).Multiple:0.##}");

    // The night of the 5th whole: its prices, its fills, each account's own, every book's own holding carried to it, and what Home and
    // Plans read of a night.
    static async Task TheNightAfter(TemporaryStore store)
    {
        NextNight(store);
        await NightWorked(store, OrderReadDay);
    }

    // The night of the 6th the same way, every price strategy's stock over the $50.00 its order waits at and every other at $100.00.
    static async Task TheNightAfterTheLastMorning(TemporaryStore store)
    {
        TradedAt(store, OrderSecondDay, 55m, 100m);
        await NightWorked(store, OrderSecondDay);
    }

    static async Task NightWorked(TemporaryStore store, DateOnly night)
    {
        await FillsOf(store, night);
        await AccountsOf(store, night);
        store.Execute(string.Join("\n",
        [
            .. new[] { "quality_holding", "improving_trade" }.Select(table => FormattableString.Invariant($"UPDATE {table} SET gap = 0.0, through = '{Day(night)}';")),
            .. new[] { "heavyweight_holding", "index_heavyweight_rule_holding" }.Select(table => FormattableString.Invariant($"UPDATE {table} SET through = '{Day(night)}';")),
            .. NightOfStrategies(night),
            .. ListingsOf(night),
            RowOf("list_rule", ("session_date", Day(night)), ("rule", ListRules.Filter)),
            .. NewsOrders.SelectMany(order => BookNight(order, night)),
        ]));
        await ChangesOf(store, night);
    }

    // That a night's strategies were worked on each index, the reshuffle of 4 January among them, and which stocks it read.
    static IEnumerable<string> NightOfStrategies(DateOnly night) =>
    [
        RowOf("family_night", ("session_date", Day(night)), ("families", """["pullback","breakout","drift"]""")),
        RowOf("market_reading", ("session_date", Day(night)), ("members", 10), ("counted", 10), ("above", 6), ("breadth", 0.6), ("counted_context", 10), ("above_context", 5), ("breadth_context", 0.5), ("volume_counted", 10), ("median_volume_ratio", 0.9)),
        .. new[] { "MID", "SML" }.Select(index => RowOf(
            "index_family_night",
            ("index_code", index), ("session_date", Day(night)), ("members", 7), ("breadth", 0.6), ("market_open", 1),
            ("settings", IndexFamilies.Settings(index, [.. NewsOrders.Where(order => order.Index == index).Select(IndexRuleOf).OfType<IndexRule>()])), ("rebalanced", night == OrderReadNight ? 1 : 0))),
    ];

    static IEnumerable<string> ListingsOf(DateOnly night) =>
        EveryNewsOrder.Where(order => order.Index == "GSPC").Select(order => RowOf("listing", ("ticker", order.Ticker), ("session_date", Day(night)), ("reasons", "[]"), ("fired_count", 0), ("plan_at_listing", "{}"), ("shadow_reasons", "[]")));

    // That a price strategy passed and listed its stock on the night it placed the order, which that night's Plans draws the new plan
    // from; the S&P 500's own three stand in the store it is built over.
    static IEnumerable<string> PassedOn(NewsOrder order)
    {
        (string, object)[] stock = [("index_code", order.Index), ("session_date", Day(OrderPickNight)), ("ticker", order.Ticker)];
        (string, object)[] passed = [("passed", 1), ("place", 1), ("entry", "50.00"), ("stop", "47.00"), ("gates", """{"gates":[]}""")];

        return (order.Family, order.Index) switch
        {
            (DipRule.Name, _) =>
            [
                RowOf("dip_night", [.. stock[..2], ("members", 7), ("market", DipRule.MarketOff), ("market_open", 1), ("settings", DipFamily.Settings(DipRule.Provisional)), ("passed", 1), ("listed", 1)]),
                RowOf("dip_result", [.. stock, .. passed, ("time_limit", 10)]),
                RowOf("dip_pick", [.. stock, ("state", FamilyList.Listed), ("place", 1)]),
            ],
            (_, "MID" or "SML") =>
            [
                RowOf("index_family_result", [.. stock, ("family", order.Family), .. passed]),
                RowOf("index_family_pick", [.. stock, ("family", order.Family), ("state", FamilyList.Listed), ("place", 1), ("also", "[]")]),
            ],
            _ => [],
        };
    }

    // The card the night that placed an order stored of it.
    static string CardOf(NewsOrder order) => order.Monthly
        ? RowOf(
            "decision_card",
            ("index_code", order.Index), ("session_date", Day(OrderReadNight)), ("family", order.Family), ("ticker", order.Ticker), ("place", 1), ("entry", "100.00"), ("stop", AtTwo(ExitsOf(order).Stop)), ("target", AtTwo(ExitsOf(order).Target)),
            ("rule", LiveRuleOf(order)), ("settings", "{}"), ("lines", "[]"), ("sector", order.Sector),
            ("take_profit_from", TakenFrom(order)))
        : RowOf(
            "decision_card",
            ("index_code", order.Index), ("session_date", Day(OrderPickNight)), ("family", order.Family), ("ticker", order.Ticker), ("place", 1), ("entry", "50.00"), ("stop", "47.00"),
            ("rule", LiveRuleOf(order)), ("settings", "{}"), ("lines", "[]"), ("cap", 63), ("plan", WaitingPlan(order.Window)));

    // What a book's own step stores of a night: on the one it chose the stock, the checks it passed and that it is bought, and on the
    // next that its own record holds it.
    static IEnumerable<string> BookNight(NewsOrder order, DateOnly night) => BookNight(order, night, chosen: night == OrderReadNight);

    static IEnumerable<string> BookNight(NewsOrder order, DateOnly night, bool chosen)
    {
        return order.Family switch
        {
            QualityRule.Name =>
            [
                RowOf(
                    "quality_night",
                    ("rule", LiveRuleOf(order)), ("index_code", order.Index), ("session_date", Day(night)), ("members", 7), ("scored", 7), ("qualified", 1), ("held", 1), ("reshuffle", chosen ? 1 : 0),
                    ("settings", QualityFamily.Settings(QualityRule.Starting with { Holdings = 22 }, LiveRuleOf(order)))),
                RowOf(
                    "quality_result",
                    ("rule", LiveRuleOf(order)), ("index_code", order.Index), ("session_date", Day(night)), ("ticker", order.Ticker), ("passed", 1), ("place", 1), ("passed_checks", 8), ("applied", 9), ("value_place", 0.75), ("carried", 1.0)),
            ],
            ImprovingRule.Name =>
            [
                RowOf(
                    "improving_night",
                    ("rule", LiveRuleOf(order)), ("index_code", order.Index), ("session_date", Day(night)), ("members", 7), ("scored", 7), ("first_read", chosen ? 1 : 0), ("improved", chosen ? 1 : 0), ("bought", chosen ? 1 : 0), ("flagged", 0), ("held", 1),
                    ("settings", ImprovingFamily.Settings(ImprovingGrid.Starting, LiveRuleOf(order)))),
                RowOf(
                    "improving_result",
                    ("rule", LiveRuleOf(order)), ("index_code", order.Index), ("session_date", Day(night)), ("ticker", order.Ticker), ("passed_checks", 8), ("applied", 9), ("filed", Day(OrderReadNight)), ("first_read", chosen ? 1 : 0), ("before_passed", 5), ("before_applied", 9),
                    ("flagged", 0), ("status", chosen ? "bought" : "held"), ("carried", 1.0)),
            ],
            HeavyweightRule.Name when chosen =>
            [
                order.Index == "GSPC"
                    ? RowOf("heavyweight_night", ("session_date", Day(night)), ("sector", order.Sector), ("place", 1), ("ticker", order.Ticker), ("company", order.Company), ("company_value", "1000"), ("look_back", 0.2), ("sector_return", 0.1), ("lead", 0.1), ("trend", 1), ("leader", 1))
                    : RowOf("index_heavyweight_rule_night", ("candidate", LiveRuleOf(order)), ("index_code", order.Index), ("session_date", Day(night)), ("bought", 1), ("sold", 0)),
            ],
            _ => [],
        };
    }

    // The exits a book places on a stock chosen at $100.00 whose typical daily move is $2.00.
    static (decimal Stop, decimal Target) ExitsOf(NewsOrder order)
    {
        var exit = BookExits.Of(order.Family, order.Index);
        var risk = (decimal)exit.Moves * 2m;

        return (100m - risk, 100m + ((decimal)exit.Multiple * risk));
    }

    // An order one of the two pages draws: the group it stands in, whether it is marked as held back by the news, what it says of its
    // buy, when it buys, and its news.
    sealed record DrawnOrder(string Group, bool Held, string Buys, string When, string News);

    static string PartOf(string markup, string pattern) => TextOf(Regex.Match(markup, pattern, RegexOptions.Singleline).Value);

    static string NewsIn(string markup) => NewsWordsOf(Regex.Match(markup, "<p class=\"order-news\".*?</p>", RegexOptions.Singleline).Value);

    // Every order Home draws to buy, a new idea or one waiting, by its stock.
    static Dictionary<string, DrawnOrder> OrdersOnHome(string page) =>
        Regex.Matches(page, "<article class=\"(home-idea|wo-card) [^>]* data-ticker=\"([A-Z]+)\".*?</article>", RegexOptions.Singleline).ToDictionary(
            card => card.Groups[2].Value,
            card => new DrawnOrder(
                card.Groups[1].Value == "home-idea" ? "new" : "waiting",
                Regex.IsMatch(card.Value, "<(b|span) class=\"wo-[^>]*>Held back by the news</"),
                PartOf(card.Value, "<p class=\"wo-cond\".*?</p>|<span class=\"aim-from\">.*?</span>"),
                string.Empty,
                NewsIn(card.Value)),
            StringComparer.Ordinal);

    // Every plan of an order to buy Plans draws, by its stock, its row of the list marked as its plan is.
    static Dictionary<string, DrawnOrder> OrdersOnPlans(string page)
    {
        var plans = Regex.Matches(page, "<article class=\"pl-plan[^>]* data-plan=\"([A-Z]+)\" data-g=\"(new|waiting)\"[^>]*>.*?</dl>", RegexOptions.Singleline).ToDictionary(
            plan => plan.Groups[1].Value,
            plan => new DrawnOrder(
                plan.Groups[2].Value,
                PartOf(plan.Value, "<span class=\"pp-st\".*?</span>").EndsWith(" · held back by the news", StringComparison.Ordinal),
                PartOf(plan.Value, "<p class=\"pp-cond\">.*?</p>"),
                PartOf(plan.Value, "(?<=<div data-figure=\"buy\"><dt>[^<]*</dt><dd class=\"buy\">[^<]*</dd>)<small>.*?</small>"),
                NewsIn(plan.Value)),
            StringComparer.Ordinal);

        Assert.Equal(
            plans.Select(plan => (plan.Key, plan.Value.Group, plan.Value.Held)),
            Regex.Matches(page, "<a class=\"pl-row[^>]* data-g=\"(new|waiting)\" data-ticker=\"([A-Z]+)\"[^>]*>.*?</a>", RegexOptions.Singleline).Select(row => (row.Groups[2].Value, row.Groups[1].Value, row.Value.Contains("held back by the news", StringComparison.Ordinal))));

        return plans;
    }

    // What an order says of its buy on the mornings it stands. A book's, listed on the 4th at a $100.00 close and a $2.00 typical move,
    // buys at up to $101.00 and at no open under $96.00, on the 5th and the 6th; a price strategy's waits at $50.00.
    const string OnBothMornings = "Buys at the next open if it opens at or under $101.00. If it opens higher, an order waits at $101.00 for 2 days. If it opens under $96.00, there is no trade.";
    const string HeldOnTheFirst = "Nothing is bought on 5 Jan; if its news is clear on 6 Jan, its last day, it buys at the open if it opens at or under $101.00, else at $101.00 that day. If it opens under $96.00, there is no trade.";
    const string OnTheLast = "Buys at the next open if it opens at or under $101.00. If it opens higher, an order waits at $101.00 that day, its last. If it opens under $96.00, there is no trade.";
    const string HeldOnTheLast = "Nothing is bought: the news holds it back on 6 Jan, its last day.";

    // Both pages of an index at one moment: every order to buy on each, those its news holds back marked and no other, each with its news
    // and what it says of its buy.
    static void EachOrderDrawn(string home, string plans, string[] placed, string[] waiting, string[] held, Func<string, string> news, Func<NewsOrder, bool, (string Home, string Plans, string When)> says)
    {
        var (onHome, onPlans) = (OrdersOnHome(home), OrdersOnPlans(plans));

        Assert.Equal(placed.Concat(waiting).Order(StringComparer.Ordinal), onHome.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(placed.Concat(waiting).Order(StringComparer.Ordinal), onPlans.Keys.Order(StringComparer.Ordinal));

        foreach (var ticker in placed.Concat(waiting))
        {
            var order = NewsOrders.Single(one => one.Ticker == ticker);
            var (isHeld, words) = (held.Contains(ticker), says(order, held.Contains(ticker)));

            // The one book that buys on filings has its order among Home's ideas on its own night; the two that reshuffle have theirs
            // among the orders waiting on both nights.
            Assert.Equal(new DrawnOrder(placed.Contains(ticker) && order.Family == ImprovingRule.Name ? "new" : "waiting", isHeld, onHome[ticker].Buys, string.Empty, news(ticker)), onHome[ticker]);
            Assert.Equal(new DrawnOrder(placed.Contains(ticker) ? "new" : "waiting", isHeld, onPlans[ticker].Buys, onPlans[ticker].When, news(ticker)), onPlans[ticker]);
            Assert.StartsWith(words.Home, onHome[ticker].Buys, StringComparison.Ordinal);
            Assert.StartsWith(words.Plans, onPlans[ticker].Buys, StringComparison.Ordinal);
            Assert.StartsWith(words.When, onPlans[ticker].When, StringComparison.Ordinal);
        }

        // The waiting orders' row of buttons marks the same ones.
        Assert.Equal(
            onHome.Where(one => one.Value.Group == "waiting").Select(one => (one.Key, one.Value.Held)),
            Regex.Matches(home, "<button [^>]*class=\"wo-chip[^>]* data-ticker=\"([A-Z]+)\"[^>]* data-held-back=\"(true|false)\"").Select(chip => (chip.Groups[1].Value, chip.Groups[2].Value == "true")));
    }

    // The line one of Plans' tiles says under its count, and the words a page says of what still buys tonight.
    static string TileOf(string page, string tile) => PartOf(page, $"(?<=data-glance=\"{tile}\">.*?)<span class=\"g-s\">.*?</span>");

    static string StillBuys(string page) => PartOf(page, "<p class=\"[^\"]*\"[^>]*data-still-buys.*?</p>");

    [Fact]
    public async Task HomeAndPlansGiveEachOrderItsMorningsNewsAndSayHowManyItHoldsBack()
    {
        using var store = await PagedOrderStore();
        var lines = WholeLines(Traded(MorningAnswers), OrderReadDay);
        (int Index, string[] Placed, string[] Waiting, string[] Held)[] indexes =
        [
            (500, ["IMPA", "HEVA", "QUAA"], ["DIPA", "DRIA", "BROA", "PULA"], ["IMPA", "QUAA", "PULA"]),
            (400, ["IMPB", "HEVB", "QUAB"], ["DIPB", "DRIB", "BROB", "PULB"], ["QUAB", "DIPB", "BROB", "PULB"]),
            (600, ["IMPC", "HEVC", "QUAC"], ["DIPC", "DRIC", "BROC", "PULC"], ["IMPC", "HEVC", "QUAC", "DRIC"]),
        ];

        // A book's order waits for no price to be reached, and a price strategy's says its own whether or not its news holds it.
        static (string Home, string Plans, string When) Says(NewsOrder order, bool held) => order.Monthly
            ? held ? (HeldOnTheFirst, HeldOnTheFirst, "on 6 Jan, its last day, if its news is clear; none under $96.00") : (OnBothMornings, OnBothMornings, "at the next open, or within 2 days; none under $96.00")
            : ("Buys only if it falls to $50.00.", "Bought only if the price falls to $50.00 by " + UntilOf(order.Ticker) + ".", string.Empty);

        await ChangesOf(store, OrderReadNight);

        // The evening the books' orders are placed, with no morning's read started by the scheduler: neither page says a word of the news.
        var (home, plans) = (await PagesAt(store, "home", InNewYork(OrderReadNight, 21, 30)), await PagesAt(store, "tonight", InNewYork(OrderReadNight, 21, 32)));

        foreach (var (index, placed, waiting, _) in indexes)
        {
            EachOrderDrawn(home[index], plans[index], placed, waiting, [], _ => string.Empty, Says);
            Assert.All(new[] { home[index], plans[index] }, page => Assert.DoesNotContain("The news holds", page, StringComparison.Ordinal));
        }

        // The sector heavyweights set their exits from the close a stock was chosen at, so its plan draws the ones its card placed. The
        // other two books set them from the price paid, which a plan takes to be the most its order pays, $1.00 above that close.
        Assert.Equal(
            [("$96.00", "$112.00"), ("$92.00", "$124.00"), ("$96.00", "$106.00"), ("$93.00", "$125.00")],
            new[] { ExitsDrawn(plans[500], "HEVA"), ExitsDrawn(plans[400], "HEVB"), ExitsDrawn(plans[600], "HEVC"), ExitsDrawn(plans[500], "QUAA") });

        // Once the scheduler starts a read, every order says when it is read.
        ScheduledTasksTests.Written(store.Root, ["read\t2027-01-05T00:00:00Z\twindows", "task\tEquityBrief fill check\ton\t-\t0\tweekly|2026-12-28T13:30:00Z|62"], [], []);
        (home, plans) = (await PagesAt(store, "home", InNewYork(OrderReadNight, 21, 34)), await PagesAt(store, "tonight", InNewYork(OrderReadNight, 21, 36)));

        foreach (var (index, placed, waiting, _) in indexes)
        {
            EachOrderDrawn(home[index], plans[index], placed, waiting, [], _ => "News to be read at 8:30 am on 5 Jan", Says);
        }

        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);
        (home, plans) = (await PagesAt(store, "home", InNewYork(OrderReadDay, 8, 50)), await PagesAt(store, "tonight", InNewYork(OrderReadDay, 8, 52)));

        foreach (var (index, placed, waiting, held) in indexes)
        {
            EachOrderDrawn(home[index], plans[index], placed, waiting, held, ticker => lines[ticker], Says);
        }

        // Every count of orders to buy says how many of them the news holds back that day.
        Assert.Equal(
            ["Latest ideas: 1 stock to buy at Tuesday's open, held back by the news", "Latest ideas: 1 stock to buy at Tuesday's open", "Latest ideas: 1 stock to buy at Tuesday's open, held back by the news"],
            indexes.Select(one => PartOf(home[one.Index], "<h2>Latest ideas.*?</h2>")));
        Assert.Equal(
            ["The news holds 1 of them back on 5 Jan.", "The news holds 1 of them back on 5 Jan.", "The news holds both of them back on 5 Jan."],
            indexes.Select(one => PartOf(home[one.Index], "<p [^>]*>The monthly books reshuffled tonight.*?</p>").Split("not from tonight's new picks. ")[1]));
        Assert.Equal(
            ["adds 2 more. The news holds 2 of them back on 5 Jan.", "adds 2 more. The news holds 1 of them back on 5 Jan.", "adds 2 more. The news holds all 3 of them back on 5 Jan."],
            indexes.Select(one => TileOf(plans[one.Index], "new").Split("reshuffle ")[1]));
        Assert.Equal(
            ["The nearest needs to fall 5.7% to reach its price. They still fill if the price comes to them. The news holds 1 of them back on 5 Jan.", "The nearest needs to fall 3.8% to reach its price. The news holds 3 of them back on 5 Jan.", "The nearest needs to fall 2.0% to reach its price. The news holds 1 of them back on 5 Jan."],
            indexes.Select(one => TileOf(plans[one.Index], "waiting").Split("earlier nights. ")[1]));
        Assert.Contains("and 4 orders placed on earlier nights, which still fill if the price comes to theirs. The news holds 2 of them back on 5 Jan. Not buying:", StillBuys(home[500]), StringComparison.Ordinal);
        await SentAsDrawn(store, OrderReadDay, home, plans);
        await TheProofsAgree(store, InNewYork(OrderReadDay, 8, 58));

        // On the night the books' orders are placed the proof looks for each among Home's waiting cards, or its ideas for the book that
        // buys on filings, and among Plans' new plans.
        var accounts = await AccountStates(store, "GSPC", OrderReadNight);

        Assert.Empty(new[] { ImprovingRule.Name, HeavyweightRule.Name, QualityRule.Name }.SelectMany(family => NamedByTheProof(accounts, family, home[500], plans[500])));
        Assert.Equal(["improving IMPA placed 2027-01-04: its account waits to buy it and Home draws no card of it"], NamedByTheProof(accounts, ImprovingRule.Name, Without("IMPA", home[500]), plans[500]));
        Assert.Equal(
            ["heavyweight HEVA placed 2027-01-04: its account waits to buy it and Home draws no card of it", "heavyweight GONE placed 2027-01-04: a waiting card no live order stands for"],
            NamedByTheProof(accounts, HeavyweightRule.Name, Without("HEVA", home[500]), plans[500]));
        Assert.Equal(["heavyweight HEVA placed 2027-01-04: its account waits to buy it and Plans draws no new plan of it"], NamedByTheProof(accounts, HeavyweightRule.Name, home[500], Without("HEVA", plans[500])));
    }

    // The two pages as they are sent say each order's news in the same words, a full stop a list shares set apart by a dot, and say none
    // of it over and over. The made-up orders share one price, so the sentences stating that price are no part of this.
    static async Task SentAsDrawn(TemporaryStore store, DateOnly morning, IReadOnlyDictionary<int, string> home, IReadOnlyDictionary<int, string> plans)
    {
        var sentHome = await PagesAt(store, "home", InNewYork(morning, 8, 54), asSent: true);
        var sentPlans = await PagesAt(store, "tonight", InNewYork(morning, 8, 56), asSent: true);

        static (string, string)[] News(Dictionary<string, DrawnOrder> orders) => [.. orders.Select(one => (one.Key, one.Value.News.Replace(" · ", ". ", StringComparison.Ordinal)))];

        static void SaidOnce(string sent, (string Ticker, string News)[] news) => Assert.DoesNotContain(
            RepeatedSentences.Past(sent),
            said => said.Sentence.Contains("the news", StringComparison.OrdinalIgnoreCase) || news.Any(line => line.News.Contains(said.Sentence.TrimEnd('.'), StringComparison.Ordinal)));

        foreach (var index in new[] { 500, 400, 600 })
        {
            Assert.Equal(News(OrdersOnHome(home[index])), News(OrdersOnHome(sentHome[index])));
            Assert.Equal(News(OrdersOnPlans(plans[index])), News(OrdersOnPlans(sentPlans[index])));
            SaidOnce(sentHome[index], News(OrdersOnHome(sentHome[index])));
            SaidOnce(sentPlans[index], News(OrdersOnPlans(sentPlans[index])));
        }
    }

    // The night of the 5th and the morning of the 6th: a book's order the first morning held stands on its second and last on both pages,
    // under the orders waiting, and one bought on the 5th has left them. The two proofs read the same orders off the same pages.
    [Fact]
    public async Task ABooksOrderHeldOnItsFirstMorningStandsWaitingOnItsLastAndTheProofsReadIt()
    {
        using var store = await PagedOrderStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ChangesOf(store, OrderReadNight);
        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);
        await TheNightAfter(store);

        (int Index, string[] Waiting, string[] Held)[] indexes =
        [
            (500, ["IMPA", "QUAA", "DIPA", "DRIA", "BROA", "PULA"], ["DIPA", "PULA"]),
            (400, ["QUAB", "DIPB", "DRIB", "BROB", "PULB"], ["QUAB", "DIPB", "BROB"]),
            (600, ["HEVC", "IMPC", "QUAC", "DIPC", "DRIC", "BROC", "PULC"], ["HEVC", "IMPC", "QUAC", "DIPC", "DRIC"]),
        ];

        // Any order held on its last day says nothing is bought; one of a price strategy's with days left says its price.
        static (string Home, string Plans, string When) Says(NewsOrder order, bool held) =>
            held && UntilOf(order.Ticker) == "6 Jan" ? (HeldOnTheLast, HeldOnTheLast, order.Monthly ? "not on 6 Jan, its last day" : string.Empty)
            : order.Monthly ? (OnTheLast, OnTheLast, "at the next open, or that day, its last; none under $96.00")
            : ("Buys only if it falls to $50.00.", "Bought only if the price falls to $50.00 by " + UntilOf(order.Ticker) + ".", string.Empty);

        var (home, plans) = (await PagesAt(store, "home", InNewYork(OrderReadDay, 21, 30)), await PagesAt(store, "tonight", InNewYork(OrderReadDay, 21, 32)));

        foreach (var (index, waiting, _) in indexes)
        {
            EachOrderDrawn(home[index], plans[index], [], waiting, [], _ => "News to be read at 8:30 am on 6 Jan", Says);
        }

        var stories = NewsStories();

        stories["DIPA"].Add(NewsOf(NewsOrders.Single(order => order.Ticker == "DIPA"), OrderReadDay, "Dipford cuts its forecast", CutsItsForecast, hour: 20));

        var next = new CallClock(InNewYork(OrderSecondDay, 8, 30));

        await ReadTheMorning(NewsReader(store, next, new StockNews(stories, next), new RulingModel()), OrderSecondDay);

        var lines = WholeLines(Traded(SecondMorningAnswers), OrderSecondDay);

        (home, plans) = (await PagesAt(store, "home", InNewYork(OrderSecondDay, 8, 50)), await PagesAt(store, "tonight", InNewYork(OrderSecondDay, 8, 52)));

        foreach (var (index, waiting, held) in indexes)
        {
            EachOrderDrawn(home[index], plans[index], [], waiting, held, ticker => lines[ticker], Says);
        }

        Assert.Equal(
            ["2 of them stand at or below their buy price now. They still fill if the price comes to them. The news holds 2 of them back on 6 Jan.", "1 of them stands at or below its buy price now. The news holds 3 of them back on 6 Jan.", "3 of them stand at or below their buy price now. The news holds 5 of them back on 6 Jan."],
            indexes.Select(one => TileOf(plans[one.Index], "waiting").Split("earlier nights. ")[1]));
        Assert.Contains("no new idea, and 6 orders placed on earlier nights, which still fill if the price comes to theirs. The news holds 2 of them back on 6 Jan. Not buying:", StillBuys(home[500]), StringComparison.Ordinal);

        await SentAsDrawn(store, OrderSecondDay, home, plans);

        await TheProofsAgree(store, InNewYork(OrderSecondDay, 8, 58));

        // A page that leaves out a book's order still waiting, or draws one no account waits on, is named.
        var accounts = await AccountStates(store, "GSPC", OrderReadDay);

        Assert.Empty(NamedByTheProof(accounts, QualityRule.Name, home[500], plans[500]));
        Assert.Equal(
            ["quality QUAA placed 2027-01-04: its account waits to buy it and Home draws no card of it", "quality GONE placed 2027-01-04: a waiting card no live order stands for"],
            NamedByTheProof(accounts, QualityRule.Name, Without("QUAA", home[500]), plans[500]));
        Assert.Equal(
            ["quality QUAA placed 2027-01-04: its account waits to buy it and Plans draws no waiting row of it", "quality GONE placed 2027-01-04: a waiting row on Plans no live order stands for"],
            NamedByTheProof(accounts, QualityRule.Name, home[500], Without("QUAA", plans[500])));

        // The two sector heavyweights the clear morning let their accounts buy are sold by the prices their plans drew before it.
        var bought = (await AccountsOn(store, OrderReadDay)).Trades;

        Assert.Equal([(96m, 112m), (92m, 124m)], new[] { bought["HEVA"], bought["HEVB"] }.Select(trade => (trade.ExitStop, trade.Target)));
    }

    // An order its account bought on the night draws the card the night that placed it stored, its checks said as that night's, as one
    // still waiting does.
    // see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
    [Fact]
    public async Task AnOrderBoughtOnTheNightDrawsTheCardItsOwnNightStored()
    {
        using var store = await PagedOrderStore();

        await ChangesOf(store, OrderReadNight);
        await TheNightAfter(store);
        TradedEach(store, OrderSecondDay, ticker => ticker == "BROA" ? 47.50m : NewsOrders.Any(order => order.Ticker == ticker && !order.Monthly) ? 55m : 100m);
        await NightWorked(store, OrderSecondDay);

        var plans = (await PagesAt(store, "tonight", InNewYork(OrderSecondDay, 21, 30)))[500];
        var bought = Regex.Match(plans, "<article class=\"pl-plan [^>]* data-plan=\"BROA\" data-g=\"bought\".*?</article>", RegexOptions.Singleline).Value;

        Assert.Contains($"data-card-night=\"{Day(OrderPickNight)}\"", bought, StringComparison.Ordinal);
        Assert.Contains("The rule's checks on the night of 21 Dec 2026, when its order was placed", TextOf(bought), StringComparison.Ordinal);
        Assert.DoesNotContain("Its night stored no card for it", plans, StringComparison.Ordinal);
    }

    // A sector heavyweights stock read as of the night it was chosen holds no buy, however long after its account bought it at the
    // next morning's $100.00; read as of that day it holds the buy.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    [Fact]
    public async Task ASectorHeavyweightsStockReadAsOfTheNightItWasChosenHoldsNoBuyMadeSince()
    {
        using var store = await PagedOrderStore();

        await ChangesOf(store, OrderReadNight);
        await TheNightAfter(store);

        async Task<string> Read(DateOnly on)
        {
            var read = new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(OrderSecondDay, 9, 0), SessionZones.UnitedStates));
            var fills = new List<(string, decimal?)> { ("HEVA", (await read.HeavyweightHoldingsAsync(on)).Single(row => row.Ticker == "HEVA").Fill) };

            foreach (var order in NewsOrders.Where(order => order.Ticker is "HEVB" or "HEVC"))
            {
                fills.Add((order.Ticker, (await read.IndexRuleHoldingsAsync(LiveRuleOf(order), on)).Single(row => row.Ticker == order.Ticker).Fill));
            }

            return string.Join(", ", fills.Select(fill => fill.Item1 + " " + (fill.Item2 is { } paid ? AtTwo(paid) : "not bought")));
        }

        Assert.Equal("HEVA not bought, HEVB not bought, HEVC not bought", await Read(OrderReadNight));
        Assert.Equal("HEVA 100.00, HEVB 100.00, HEVC 100.00", await Read(OrderReadDay));
    }

    static Task<OrderStatusBook> AccountStates(TemporaryStore store, string index, DateOnly night) =>
        new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(OrderSecondDay, 9, 0), SessionZones.UnitedStates)).OrderStatusesAsync(index, night, AccountSettings.Example);

    // Both proofs over the pages of the newest night as they stand at a moment: every order each page marks is its account's, and no
    // count the pages draw differs, Home's of the orders waiting among those read on each index.
    static async Task TheProofsAgree(TemporaryStore store, DateTimeOffset at)
    {
        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates));
        using var client = host.CreateClient();
        var counts = WebUtility.HtmlDecode(await client.GetStringAsync(CountsProof.Route));
        var picks = (await client.GetStringAsync(PicksProof.Route + "?format=text")).TrimEnd();

        Assert.True(picks.EndsWith("picks-proof mismatches: 0", StringComparison.Ordinal), picks);
        Assert.DoesNotContain("data-verdict=\"fail\"", counts, StringComparison.Ordinal);
        Assert.Equal(3, Regex.Matches(counts, "<li data-verdict=\"pass\">pass: Home's orders waiting are those earlier nights placed and tonight's reshuffle's").Count);
    }

    // What the picks proof says of one strategy's orders over two pages of the S&P 500, and a page with one stock's marks renamed.
    static string[] NamedByTheProof(OrderStatusBook accounts, string family, string home, string plans)
    {
        PicksProof.Check(
            "GSPC", accounts.Day, OrderPickNight, [], [accounts.Day], (_, _, _) => null,
            new PicksProof.DrawnPages(home, plans, new Dictionary<DateOnly, string>(), new Dictionary<string, string>(), string.Empty), out var extras, out _, accounts);

        return [.. extras.Where(one => one.StartsWith(family + " ", StringComparison.Ordinal))];
    }

    static string Without(string ticker, string page) => page.Replace($"data-ticker=\"{ticker}\"", "data-ticker=\"GONE\"", StringComparison.Ordinal);

    // The stop and the take-profit a plan on Plans draws.
    static (string Stop, string TakeProfit) ExitsDrawn(string plans, string ticker)
    {
        var plan = Regex.Match(plans, $"<article class=\"pl-plan[^>]* data-plan=\"{ticker}\".*?</dl>", RegexOptions.Singleline).Value;

        return (PartOf(plan, "<dd class=\"stop\".*?</dd>"), PartOf(plan, "<dd class=\"target\".*?</dd>"));
    }

    // A book's order listed at the night of the 4th's $100.00 close, buying at up to $101.00 and at no open under $96.00, on each
    // morning it stands: what it says of its buy, and when it buys.
    [Fact]
    public void ABooksOrderSaysWhenItBuysOnEachMorningItStands()
    {
        var (first, last) = (OrderReadDay, OrderSecondDay);

        static OrderNewsSaid Answered(DateOnly day, bool held) => new(day, held ? OrderMorning.HeldState : OrderMorning.ClearState, []);

        (string, string) Said(bool own, bool heldFirst, OrderNewsSaid? news) =>
            (BookOrderWords.Buys(101m, 96m, last, own, heldFirst, news), BookOrderWords.When(96m, last, own, heldFirst, news));

        Assert.Equal((OnBothMornings, "at the next open, or within 2 days; none under $96.00"), Said(own: true, heldFirst: false, news: null));
        Assert.Equal((OnBothMornings, "at the next open, or within 2 days; none under $96.00"), Said(own: true, heldFirst: false, Answered(first, held: false)));
        Assert.Equal((HeldOnTheFirst, "on 6 Jan, its last day, if its news is clear; none under $96.00"), Said(own: true, heldFirst: false, Answered(first, held: true)));

        // One whose first morning was clear and opened above its range has its price left alone; one held then has its open as well.
        Assert.Equal(("Buys at $101.00 or under on 6 Jan, its last day, and nothing is bought if it does not trade there.", "on 6 Jan, its last day"), Said(own: false, heldFirst: false, Answered(last, held: false)));
        Assert.Equal((OnTheLast, "at the next open, or that day, its last; none under $96.00"), Said(own: false, heldFirst: true, Answered(last, held: false)));
        Assert.Equal((HeldOnTheLast, "not on 6 Jan, its last day"), Said(own: false, heldFirst: true, Answered(last, held: true)));
        Assert.Equal((HeldOnTheLast, "not on 6 Jan, its last day"), Said(own: false, heldFirst: false, Answered(last, held: true)));

        // One placed before its book's range began buys at the one open it stands for, whatever it is.
        Assert.Equal("Buys at the next open, at whatever price it opens.", BookOrderWords.Buys(null, null, first, onItsNight: true, heldFirst: false, Answered(first, held: false)));
        Assert.Equal("Nothing is bought: the news holds it back on 5 Jan, its last day.", BookOrderWords.Buys(null, null, first, onItsNight: true, heldFirst: false, Answered(first, held: true)));

        // How many of the orders a page counts the news holds back.
        Assert.Equal(
            [null, "The news holds it back on 5 Jan.", "The news holds 1 of them back on 5 Jan.", "The news holds both of them back on 5 Jan.", "The news holds 2 of them back on 5 Jan.", "The news holds all 3 of them back on 5 Jan."],
            new[] { (0, 2), (1, 1), (1, 2), (2, 2), (2, 3), (3, 3) }.Select(((int Held, int Of) one) => HeldWords.OfThem(Enumerable.Range(0, one.Of).Select(at => Answered(first, held: at < one.Held)), one.Of)));
    }

    // Which books' orders stand as waiting after the night of the 5th: one that can still buy the next day, whatever its record says of
    // its last day, and none whose last day has gone by, that was bought or ended by that night, that a later night placed, or that
    // waits for a price strategy's price.
    [Fact]
    public void ABooksOrderStandsAsWaitingOnlyWhileALaterMorningCouldBuyIt()
    {
        static OrderStatus Placed(string ticker, DateOnly listed, DateOnly? lastDay = null, string kind = OrderStatus.Waiting, string family = QualityRule.Name) =>
            new("GSPC", StrategyNames.Of(family), ticker, listed, kind) { Family = family, LastDay = lastDay };

        var before = new DateOnly(2026, 12, 31);
        var states = new OrderStatusBook(OrderReadDay, true,
        [
            Placed("WAITS", OrderReadNight, OrderSecondDay),
            Placed("NOTED", OrderReadNight),
            Placed("LATER", OrderReadNight, OrderSecondDay, OrderStatus.Bought) with { BoughtOn = OrderSecondDay },
            Placed("GONE", before, OrderReadDay),
            Placed("OLDER", before),
            Placed("BOUGHT", OrderReadNight, OrderSecondDay, OrderStatus.Bought) with { BoughtOn = OrderReadDay },
            Placed("ENDED", OrderReadNight, OrderSecondDay, OrderStatus.NotBought) with { On = OrderReadDay },
            Placed("AFTER", OrderSecondDay),
            Placed("PRICED", OrderReadNight, OrderThirdDay, family: DipRule.Name),
        ]);

        Assert.Equal(["WAITS", "NOTED", "LATER"], states.WaitingOfBooks.Select(state => state.Ticker));
        Assert.Equal(["BOUGHT"], states.BoughtOfBooks.Select(state => state.Ticker));

        // The next morning's news is asked for an order that morning could buy, and for no other.
        var unread = new Dictionary<(string, string, string, DateOnly), OrderDayNews>();
        var news = new NightNews(new OrderNewsBook(OrderSecondDay, binds: true, toCome: false, unread), OrderNewsBook.None(OrderReadDay));

        Assert.True(news.Of(states.States[0])!.Held);
        Assert.Null(news.Of(states.States[3]));
    }

    // The buys of the day among the books' orders, read on a later evening: one sold since stands as the day left it, held, one sold on
    // the day it was bought stands sold, and one of the night's own, one bought on another day and one of a price strategy's stand
    // nowhere in the group.
    [Fact]
    public void ABooksBuyOfTheDayStandsAsThatDayLeftItHoweverLongAfterItIsRead()
    {
        static OrderStatus Bought(string ticker, DateOnly listed, DateOnly on, string family = QualityRule.Name) =>
            new("GSPC", StrategyNames.Of(family), ticker, listed, OrderStatus.Bought) { Family = family, BoughtOn = on, Paid = 100m, On = on };
        static OrderStatus Sold(OrderStatus held, DateOnly on, bool heldThatDay) =>
            held with { Kind = OrderStatus.Sold, On = on, SoldAt = 90m, Revision = "revision 4", HeldThatDay = heldThatDay ? held : null };

        var states = new OrderStatusBook(OrderReadDay, true,
        [
            Bought("KEPT", OrderReadNight, OrderReadDay),
            Sold(Bought("SINCE", OrderReadNight, OrderReadDay), OrderThirdDay, heldThatDay: true),
            Sold(Bought("SAMEDAY", OrderReadNight, OrderReadDay), OrderReadDay, heldThatDay: false),
            Bought("LATER", OrderReadNight, OrderSecondDay),
            Bought("TONIGHT", OrderReadDay, OrderReadDay),
            Bought("PRICED", OrderReadNight, OrderReadDay, DipRule.Name),
        ]);

        Assert.Equal(
            [("KEPT", OrderStatus.Bought, (decimal?)null), ("SAMEDAY", OrderStatus.Sold, 90m), ("SINCE", OrderStatus.Bought, null)],
            states.BoughtOfBooks.Select(state => (state.Ticker, state.Kind, state.SoldAt)));
        Assert.Equal("revision 4", states.BoughtOfBooks.Single(state => state.Ticker == "SINCE").Revision);
    }

    // Plans' "Bought today" of a monthly strategy is its orders bought on the day, each with what it paid, and none still waiting; and a
    // price strategy's buy its account has sold since stands in the group as that day held it, its sale no part of it.
    [Fact]
    public async Task BoughtTodayDrawsAMonthlyBuyAsBoughtAndAPriceStrategysAsThatDayHeldIt()
    {
        using var store = new TemporaryStore().Migrated();
        var (placed, day) = (new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 4));

        OrderStatus Of(string ticker, string kind, string family) =>
            new("GSPC", StrategyNames.Of(family), ticker, placed, kind) { Family = family, On = day, BoughtOn = kind == OrderStatus.Bought ? day : null, Paid = kind == OrderStatus.Bought ? 101.5m : null, LastDay = day.AddDays(1) };

        var open = Of("SINCE", OrderStatus.Bought, SetupFamilies.Pullback);
        var states = new OrderStatusBook(day, true,
        [
            Of("BUYS", OrderStatus.Bought, QualityRule.Name),
            Of("WAITS", OrderStatus.Waiting, QualityRule.Name),
            open with { Kind = OrderStatus.Sold, On = day.AddDays(5), SoldAt = 90m, HeldThatDay = open },
        ]);

        var books = await BookOrders.BoughtAsync(new EquityBrief.Data.PaperReads(store.DatabaseFile), states, day);

        Assert.Equal([("BUYS", (decimal?)101.5m)], books.Select(order => (order.Ticker, order.Paid)));
        Assert.Equal(OrderStatus.Bought, books.Single().Status!.Kind);

        var listed = new PlannedTradeRow("the live Bounce in an uptrend on the S&P 500", "GSPC", SetupFamilies.Pullback, "SINCE", placed, 1, 104m, 97m, null, null, 10,
            new PlanOrder("the average within 3 sessions", PlanPoints.Average, 101.5, 3, PlanPoints.TypicalStop(2), 97, null, 2, null, [], null, null, 10), day, 101.5m, false, day.AddDays(5), null, null);
        var bought = Assert.Single(PlanScreen.BoughtOn([listed], day, states));

        Assert.Equal((OrderStatus.Bought, (decimal?)null, (decimal?)101.5m), (bought.Status!.Kind, bought.Status.SoldAt, bought.Paid));
    }
}
