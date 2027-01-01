using System.Globalization;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The report's first part: what each trade's cause is told from as the store holds it, the page over 13 trades worked by hand, and the page
// over a store's own accounts beside Closed trades and Accounts.
// see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public partial class FixtureExpectations
{
    internal static readonly string[] WorthClaims =
    [
        CheckReach.Key("15.21 Paper trading", "Why the paper trades lost money"),
        CheckReach.Key(Scope.LimitsTable, "Why a paper trade lost money"),
    ];

    // A stock's session on today's count of its shares, with its close as it traded.
    static string BarAsTraded(string ticker, DateOnly on, decimal open, decimal close, decimal traded) => RowOf(
        "bar",
        ("ticker", ticker), ("session_date", Day(on)), ("open", AtTwo(open)), ("high", AtTwo(Math.Max(open, close))), ("low", AtTwo(Math.Min(open, close))), ("close", AtTwo(close)),
        ("volume", 1000000), ("source", "constructed"), ("observed_at", Day(on) + "T22:00:00Z"), ("raw_close", AtTwo(traded)));

    static string CompanyRow(string ticker, string fetched, string? sector, string? industry) =>
        RowOf("company", [("ticker", ticker), ("fetched_at", fetched), .. sector is null ? Array.Empty<(string, object)>() : [("sector", sector)], .. industry is null ? Array.Empty<(string, object)>() : [("industry", industry)]]);

    static string AnswerRow(RunningTrade trade, string slot, string run, OrderMorning answer) => RowOf(
        "order_news",
        ("session_date", Day(trade.Trade.Bought)), ("slot", slot), ("index_code", trade.Index), ("who", trade.Who), ("ticker", trade.Trade.Ticker), ("listed", Day(trade.Trade.ListedOn)), ("run_id", run),
        ("family", trade.Family), ("last_day", Day(trade.Trade.Bought)), ("stops", 1), ("binds", slot == OrderNewsDays.MorningSlot ? 1 : 0),
        ("state", answer.State), ("reasons", string.Join(",", answer.Reasons)), ("detail", answer.ToJson()), ("pin", 1), ("read_at", Day(trade.Trade.Bought) + "T13:31:00Z"));

    // Two stocks whose shares split two for one. SPL's did on the morning it was bought, so the $202.00 its order waited at is $101.00 on
    // the shares it bought at $100.00. PRT's did a week after its buy, so the $40.00 it opened at that day is $80.00 on the shares bought,
    // its close of $44.00 is $88.00 after $100.00 the night before its results, and $45.00 is the $90.00 it stands at. Each table holds a
    // row beside the one to be read: a typical day of another night, an older company row and an empty one, a tried answer beside the
    // morning's own, and a session after the night.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    [Fact]
    public async Task EachTradesCauseIsReadFromTheStoreOnTheSharesItWasBoughtInAndAsOfTheNight()
    {
        using var store = new TemporaryStore().Migrated();
        var night = Jan(15);
        var split = new RunningTrade("GSPC", SetupFamilies.Pullback, Stated("SPL", Jan(4), Jan(6), 100m, 100, 9_600m, open: true)) { OrderAt = 202m };
        var parted = new RunningTrade("MID", QualityRule.Name, Stated("PRT", Jan(4), Jan(5), 100m, 100, 9_000m, open: true));
        var bare = new RunningTrade("SML", BreakoutRule.Name, Stated("BRE", Jan(4), Jan(5), 100m, 100, 9_900m, open: true));

        store.Execute(string.Join("\n",
        [
            BarAsTraded("SPL", Jan(4), 102m, 101.50m, 203m), BarAsTraded("SPL", Jan(5), 101m, 101m, 202m), BarAsTraded("SPL", Jan(6), 100m, 99m, 99m),
            .. CauseSessions.Skip(3).Select(on => BarAsTraded("SPL", on, 96m, 96m, 96m)),
            .. CauseSessions.Take(6).Select(on => BarAsTraded("PRT", on, 50m, 50m, 100m)),
            BarAsTraded("PRT", Jan(12), 40m, 44m, 44m),
            .. CauseSessions.Skip(7).Select(on => BarAsTraded("PRT", on, 45m, 45m, 45m)),
            .. CauseSessions.Select(on => BarAsTraded("BRE", on, 100m, 100m, 100m)),
            .. new[] { "SPL", "PRT", "BRE" }.Select(ticker => BarAsTraded(ticker, Jan(19), 1m, 1m, 1m)),

            .. new[] { ("SPL", Jan(4), 9.0), ("SPL", Jan(5), 2.0), ("SPL", Jan(6), 9.0), ("PRT", Jan(4), 2.0), ("PRT", Jan(5), 9.0) }
                .Select(one => RowOf("indicator", ("ticker", one.Item1), ("session_date", Day(one.Item2)), ("name", "atr14"), ("value", one.Item3), ("bar_count", 21))),

            CompanyRow("SPL", "2026-11-01T00:00:00Z", GicsSectors.Energy, "Oil"), CompanyRow("SPL", "2026-12-01T00:00:00Z", GicsSectors.Financials, "Banks"), CompanyRow("SPL", "2026-12-20T00:00:00Z", null, null),
            CompanyRow("PRT", "2026-12-01T00:00:00Z", "A sector no fund holds", "Biotechnology"),

            .. new[] { ("SPY", Jan(5), 500m), ("SPY", Jan(15), 495m), ("SPY", Jan(19), 1m), ("XLF", Jan(5), 50m), ("XLF", Jan(15), 51m), ("XLE", Jan(5), 90m), ("XLE", Jan(15), 9m), ("IJH", Jan(4), 200m), ("IJH", Jan(15), 202m) }
                .Select(one => FundBarOf(one.Item1, one.Item2, one.Item3)),

            RowOf("calendar", ("ticker", "PRT"), ("event_date", "2027-01-11"), ("kind", "earnings"), ("timing", "after"), ("detail", "constructed"), ("observed_at", "2027-01-11T22:00:00Z")),

            AnswerRow(split, OrderNewsDays.MorningSlot, "its-morning", ReadThatMorning with { Unclear = 1 }), AnswerRow(split, "trade", "tried", ReadThatMorning with { Bad = [ForecastCut()] }),
            AnswerRow(parted, "trade", "tried", ReadThatMorning with { Bad = [ForecastCut()] }), AnswerRow(parted, "trade", "tried-again", ReadThatMorning with { Unclear = 2 }),
        ]));

        var caused = await new PaperReads(store.DatabaseFile).CausesAsync([split, parted, bare], night);
        var (one, other, last) = (caused.Trades[0], caused.Trades[1], caused.Trades[2]);

        Assert.Equal((101m, 101m, 100m, 0.5, TradeCauses.Through), (one.OrderAt, one.ClosedAt, one.OpenedAt, one.Under, one.Cause));
        Assert.Equal(("Banks", GicsSectors.Financials, 1), (one.Industry, one.Sector, one.News!.Unclear));
        Assert.Equal((-0.01, 0.02, -100m), (Math.Round(one.FundMoved!.Value, 9), Math.Round(one.SectorMoved!.Value, 9), one.InTheFund));

        Assert.Equal([new ResultsHeld(Jan(11), Jan(12), -6)], other.Reported);
        Assert.Equal(("Biotechnology", null, null, 2, TradeCauses.Reported), (other.Industry, other.Sector, other.SectorMoved, other.News!.Unclear, other.Cause));
        Assert.Equal(0.01, other.FundMoved!.Value, 9);

        // Nothing stored of it but its bars: nothing is known against it, no fund stands beside it and its news is not read.
        Assert.Equal((null, null, null, null, TradeCauses.Own), (last.Under, last.FundMoved, last.Industry, last.News, last.Cause));
        Assert.Empty(last.Known);

        // PRT's second half, bought at $80.00 on its own shares and standing at $90.00, makes $625 where its first lost $500.
        var parts = Assert.Single(caused.InParts);

        Assert.Equal((QualityRule.Name, "MID"), (parts.Family, parts.Index));
        Assert.Equal([(2, 1_125m, 0m), (4, 1_062.50m, 0m)], parts.InParts.Select(change => (change.Parts, change.Losing, change.Winning)));

        Assert.Empty((await new PaperReads(store.DatabaseFile).CausesAsync([], night)).Trades);
    }

    // ---- the page over 13 trades ---------------------------------------------------

    // Each index's fund over the ten sessions, in per cent of the 4th: the S&P 500's up 1.5% by the 11th and down 2% by the 12th, the
    // S&P 400's down 0.5% and 1% and up 1% by the 15th, and the S&P 600's up 0.2% and 0.4%.
    static Func<DateOnly, SessionPrices?> FundOf(string index) => index switch
    {
        "GSPC" => SteadyAt(500m, (Jan(11), 500m, 507.50m), (Jan(12), 500m, 490m)),
        "MID" => SteadyAt(100m, (Jan(11), 100m, 99.50m), (Jan(12), 100m, 99m), (Jan(15), 100m, 101m)),
        _ => SteadyAt(100m, (Jan(11), 100m, 100.20m), (Jan(12), 100m, 100.40m)),
    };

    static CausedTrade PageTrade(string ticker, string index, string family, decimal price, Func<CauseSources, CauseSources>? beside = null, bool open = false, decimal stop = 94m, decimal target = 112m)
    {
        var trade = open ? StillOpen(price, family, index, ticker) : SoldOnTheTwelfth(price, stop, target, family, index, ticker);
        var sources = NothingBeside(price) with { Fund = FundOf(index), SectorFund = SteadyAt(50m), Sector = GicsSectors.Energy, News = ReadThatMorning };

        // No trading cost was counted apart for any of them.
        trade = trade with { Stated = trade.Stated with { Trade = trade.Trade with { RoundTrip = 0m } } };

        return TradeCauses.Of(trade, beside is null ? sources : beside(sources));
    }

    // One trade sold at a loss under each cause, one sold at a gain, and two of one strategy's still open in one industry, one of whose news
    // nobody read.
    static CausedTrade[] ThirteenTrades() =>
    [
        PageTrade("AAA", "GSPC", SetupFamilies.Pullback, 96m, one => one with { News = ResultsDueIn(Jan(12), 5) }),
        PageTrade("BBB", "GSPC", BreakoutRule.Name, 95m, one => one with { News = ReadThatMorning with { Bad = [ForecastCut("Beta")] } }),
        PageTrade("CCC", "MID", SetupFamilies.Pullback, 97m, one => one with { OrderAt = 101m }),
        PageTrade("DDD", "MID", DriftRule.Name, 94.50m, one => one with { OrderAt = 100.50m, Stock = SteadyAt(100m, (Jan(4), 102m, 102m), (Jan(12), 94.50m, 94.50m)) }),
        PageTrade("EEE", "SML", SetupFamilies.Pullback, 93.45m, target: 104.50m),
        PageTrade("FFF", "SML", DipRule.Name, 98.60m, stop: 99.20m),
        PageTrade("GGG", "MID", BreakoutRule.Name, 92m, one => one with { Reports = [(Jan(7), "after")], Stock = SteadyAt(100m, (Jan(8), 100m, 97m), (Jan(12), 92m, 92m)) }),
        PageTrade("HHH", "GSPC", QualityRule.Name, 96.50m),
        PageTrade("III", "SML", HeavyweightRule.Name, 97.50m, one => one with { SectorFund = SteadyAt(50m, (Jan(12), 50m, 48.50m)) }),
        PageTrade("JJJ", "MID", HeavyweightRule.Name, 95.50m),
        PageTrade("KKK", "SML", ImprovingRule.Name, 107m),
        PageTrade("LLL", "MID", QualityRule.Name, 91m, one => one with { Industry = "Biotechnology" }, open: true),
        PageTrade("MMM", "MID", QualityRule.Name, 102.50m, one => one with { Industry = "Biotechnology", News = null }, open: true),
    ];

    static WorthView ThirteenOnThePage(IReadOnlyList<CausedTrade>? trades = null)
    {
        // What a second part would have opened at on the 12th: LLL at $84.00, MMM at $105.00, and the others had sold by then.
        static SessionPrices? Opens(CausedTrade one, DateOnly on) => (one.Trade.Ticker, on == Jan(12)) switch
        {
            ("LLL", true) => new SessionPrices(84m, 84m, 84m),
            ("MMM", true) => new SessionPrices(105m, 105m, 105m),
            _ => null,
        };

        var caused = TradesCaused.Of(trades ?? ThirteenTrades(), CauseSessions, Opens);

        return new WorthView(Jan(15), caused, new Dictionary<string, string>(StringComparer.Ordinal) { ["AAA"] = "Alpha Works, Inc." })
        {
            Standings = [.. Universes.Offered.Select(size => StoodOn(size.Code, caused))],
        };
    }

    // Each strategy's account on an index, $100,000 from the 4th with what its trades made, beside the index's fund from then to the 15th:
    // down 2% on the S&P 500, up 1% on the S&P 400 and 0.4% on the S&P 600. The fund made 50% over the days the accounts together count
    // from, which no total on the page is worked from.
    static IndexStandings StoodOn(string index, TradesCaused caused)
    {
        var moved = index switch { "GSPC" => -0.02, "MID" => 0.01, _ => 0.004 };
        StrategyStanding[] strategies =
        [
            .. LoopDecisions.LoopFamilies.Select(family => new StrategyStanding(family, Jan(4), new PaperStatement(100_000m, 100_000m + caused.Tally(index + " " + family).Together, 100_000m, [], moved))),
        ];

        return new IndexStandings(index, Jan(15), Jan(1), strategies, PaperStatement.Together(strategies.Select(one => one.Account)) with { Fund = 0.5 });
    }

    static string CardOf(string page, string region) => Regex.Match(page, $"<section class=\"card\" data-card=\"{region}\">.*?</section>", RegexOptions.Singleline).Value;

    // A card's lines as they stand on the page, what a heading says when it is pointed at left out.
    static string[] LinesOn(string page, string region)
    {
        var card = Regex.Replace(CardOf(page, region), "<span class=\"head-tip\" role=\"tooltip\">.*?</span>", string.Empty);

        return CardLinesOf(card[card.IndexOf("<p class=\"card-summary\"", StringComparison.Ordinal)..].Replace("</li>", "</p>", StringComparison.Ordinal));
    }

    // Every total on the page is what its rows come to: an index's of its strategies' and the last row's of the three indexes'. The S&P 500's
    // 3 trades drawn as 4 break both sums it stands in. What the three whole accounts made is $12,750, -$9,750 and -$3,145. The last row is
    // told once, with the first index the night's check reads.
    // see: The total of what the accounts made over their fund is the sum of the rows above it, on every page
    [Fact]
    public void ATotalOfTheWorthPageThatItsRowsDoNotComeToIsNamedTheLastRowsWithTheFirstIndex()
    {
        var page = SinglePageApp.WorthRegion(ThirteenOnThePage());

        static string[] Named(string html, string index) => [.. FiguresProof.Totals(index, LoopDecisions.LoopFamilies.ToArray(), [FiguresProof.Read(FiguresProof.Worth, html)]).Select(line => line.Words)];

        Assert.All(Universes.Offered, size => Assert.Empty(Named(page, size.Code)));

        const string OnThePage = "the total on \"Is each strategy worth running?\" says ";
        var last = Reading.ReadSurface.Redrawn(page, $"{SameFigures.EveryIndex} {SameFigures.Together} {SameFigures.AccountAgainst}", "+$1");
        var first = Reading.ReadSurface.Redrawn(page, $"GSPC {SameFigures.Together} {SameFigures.Trades}", "4 trades");

        Assert.Equal(["The strategies together on all three indexes, its whole account against the fund: " + OnThePage + "+$1, and its rows come to -$145."], Named(last, "GSPC"));
        Assert.Equal(
            [
                "The strategies together on the S&P 500, trades in all: " + OnThePage + "4, and its rows come to 3.",
                "The strategies together on all three indexes, trades in all: " + OnThePage + "13, and its rows come to 14.",
            ],
            Named(first, "GSPC"));
        Assert.All(new[] { last, first }, html => Assert.All(new[] { "MID", "SML" }, index => Assert.Empty(Named(html, index))));
    }

    // Every trade was bought for $10,000.00. The funds' $150.00 is the S&P 500's 150 + 150 - 200, the S&P 400's 3 at -50, one at -100 and
    // two at +100, and the S&P 600's 3 at +20 and one at +40. A whole account of $100,000 would have lost $2,000 in the S&P 500's fund,
    // and made $1,000 in the S&P 400's and $400 in the S&P 600's, so one that bought nothing stands that far ahead or behind. A second half
    // bought on the 12th sold there and then where its trade sold that day, so it loses nothing, and LLL's at $84.00 makes $416.67 where
    // its first lost $450.00.
    [Fact]
    public void ThePageDrawsEachTradeUnderItsCauseAndEveryFigureOfItByHand()
    {
        var page = SinglePageApp.WorthRegion(ThirteenOnThePage());

        Assert.Equal(
            [
                "The 13 trades the settings running now have bought stand $4,345 down together, $4,495 behind the same money in their index funds.",
                "11 finished: 10 sold at a loss, -$4,395, and 1 at a gain, +$700.",
                "2 still open, -$650 as they stand.",
                "Nothing was known against 4 of the 10 that lost money, before the buy.",
                "The paper record has too few finished trades to judge a strategy. What each made over the past years is on its own page.",
                "News that came out after a buy has not been read. No rule changes from this page.",
            ],
            LinesOn(page, "worth-early"));

        // It promises no other part, since none is being built.
        Assert.DoesNotMatch("(?i)still to come|\\bearly\\b|\\bpart 1\\b", TextOf(page));

        Assert.Equal(
            [
                "Beside the same money in their index funds, large caps stand $1,350 behind, mid caps $2,700 behind and small caps $445 behind.",
                "Strategy | Together | The same money in its fund | Its stocks against the fund | Whole account against the fund",
                "Large caps, S&P 500 3 trades: 3 sold at a loss -$1,250 | -$1,250 | +$100 | -$1,350 | +$12,750",
                "Bounce in an uptrend 1 trade: 1 sold at a loss -$400 | -$400 | +$150 | -$550 | +$1,600",
                "Breakout 1 trade: 1 sold at a loss -$500 | -$500 | +$150 | -$650 | +$1,500",
                "Strong earnings No trade yet | - | - | - | +$2,000",
                "Fundamentals No trade yet | - | - | - | +$2,000",
                "Short-term dip No trade yet | - | - | - | +$2,000",
                "Sector heavyweights No trade yet | - | - | - | +$2,000",
                "Quality at a fair price 1 trade: 1 sold at a loss -$350 | -$350 | -$200 | -$150 | +$1,650",
                "Mid caps, S&P 400 6 trades: 4 sold at a loss -$2,100, 2 open -$650 | -$2,750 | -$50 | -$2,700 | -$9,750",
                "Bounce in an uptrend 1 trade: 1 sold at a loss -$300 | -$300 | -$50 | -$250 | -$1,300",
                "Breakout 1 trade: 1 sold at a loss -$800 | -$800 | -$50 | -$750 | -$1,800",
                "Strong earnings 1 trade: 1 sold at a loss -$550 | -$550 | -$50 | -$500 | -$1,550",
                "Fundamentals No trade yet | - | - | - | -$1,000",
                "Short-term dip No trade yet | - | - | - | -$1,000",
                "Sector heavyweights 1 trade: 1 sold at a loss -$450 | -$450 | -$100 | -$350 | -$1,450",
                "Quality at a fair price 2 trades: 2 open -$650 | -$650 | +$200 | -$850 | -$1,650",
                "Small caps, S&P 600 4 trades: 3 sold at a loss -$1,045, 1 sold at a gain +$700 | -$345 | +$100 | -$445 | -$3,145",
                "Bounce in an uptrend 1 trade: 1 sold at a loss -$655 | -$655 | +$20 | -$675 | -$1,055",
                "Breakout No trade yet | - | - | - | -$400",
                "Strong earnings No trade yet | - | - | - | -$400",
                "Fundamentals 1 trade: 1 sold at a gain +$700 | +$700 | +$20 | +$680 | +$300",
                "Short-term dip 1 trade: 1 sold at a loss -$140 | -$140 | +$20 | -$160 | -$540",
                "Sector heavyweights 1 trade: 1 sold at a loss -$250 | -$250 | +$40 | -$290 | -$650",
                "Quality at a fair price No trade yet | - | - | - | -$400",
                "All of them 13 trades: 10 sold at a loss -$4,395, 1 sold at a gain +$700, 2 open -$650 | -$4,345 | +$150 | -$4,495 | -$145",
                "Its stocks against the fund: what its trades made beside the same money in the fund, over each trade's own days. Its whole account, idle cash included, against the fund: what the account made beside its full start put in the fund on its first day. Cash waiting for a trade earns nothing, so the two differ.",
            ],
            LinesOn(page, "worth-sizes"));

        Assert.Equal(
            [
                "Each trade stands under one cause, the first that fits. What was known before the buy comes first, because it could have stopped the buy.",
                "Cause | Sold at a loss | Sold at a gain | Open, down | Open, up",
                "Something was known before the buy | 6 -$2,545 | 0 | 0 | 0",
                "Results due within 5 trading days | 1 -$400 | 0 | 0 | 0",
                "Bad company news | 1 -$500 | 0 | 0 | 0",
                "Opened through its buy price | 1 -$300 | 0 | 0 | 0",
                "Fell far more than its index at the open | 1 -$550 | 0 | 0 | 0",
                "Less to gain than to lose | 1 -$655 | 0 | 0 | 0",
                "Stop too close to the price paid | 1 -$140 | 0 | 0 | 0",
                "Nothing was known before the buy | 4 -$1,850 | 1 +$700 | 1 -$900 | 1 +$250",
                "Fell on results that came out after the buy | 1 -$800 | - | 0 | -",
                "Its index fell with it | 1 -$350 | - | 0 | -",
                "Its sector fell with it | 1 -$250 | - | 0 | -",
                "It fell on its own | 1 -$450 | - | 1 -$900 | -",
                "All of them | 10 -$4,395 | 1 +$700 | 1 -$900 | 1 +$250",
                "How each cause is told",
                "Results due within 5 trading days: the next results date on file that morning.",
                "Bad company news: a story or filing the news check stops a buy on for 10 trading days, or a fall of 3 typical days' moves or more on the company's own news.",
                "Opened through its buy price: it opened at least half a typical day's move under the price its order waited at, or under the night's close where it was bought at the next open.",
                "Fell far more than its index at the open: it opened lower, and at least a typical day's move further down than its index's fund.",
                "Less to gain than to lose: its take-profit stood nearer the price paid than its stop did.",
                "Stop too close to the price paid: it stood under half a typical day's move below the price paid.",
                "Fell on results that came out after the buy: it closed a typical day's move or more lower on the first trading day after them.",
                "Its index fell with it: its index's fund fell at least half as much in per cent, from the close before the buy to the last one before it sold.",
                "Its sector fell with it: its sector's fund did over the same days, and its index's did not.",
                "It fell on its own: none of the others fits.",
            ],
            LinesOn(page, "worth-causes"));

        Assert.Equal(
            [
                "Three ideas to test, each with how its trades and the others stand. None is a rule.",
                "Sold and open trades are counted together here, and a trade may stand under more than one idea. Each table draws only the strategies with such a trade.",
                "Everything bought on one reshuffle day",
                "Sector heavyweights and Quality at a fair price each buy everything on one day a month. 5 trades stand $1,700 down: 4 down -$1,950, 1 up +$250. Bought in 2 parts a week apart they would stand $1,148 better and in 4 parts $1,424 better.",
                "Strategy | As bought | In 2 parts | In 4 parts",
                "Sector heavyweights, S&P 400 | -$450 1 down -$450 | $225 better +$225 on those down | $338 better +$338 on those down",
                "Sector heavyweights, S&P 600 | -$250 1 down -$250 | $125 better +$125 on those down | $188 better +$188 on those down",
                "Quality at a fair price, S&P 500 | -$350 1 down -$350 | $175 better +$175 on those down | $263 better +$263 on those down",
                "Quality at a fair price, S&P 400 | -$650 1 down -$900, 1 up +$250 | $623 better +$867 on those down, -$244 on those up | $636 better +$883 on those down, -$247 on those up",
                "To test over the past years: each reshuffle bought in 2 or 4 parts a week apart.",
                "Several stocks of one industry in one account",
                "2 trades shared their account with another stock of their industry. They stand $650 down: 1 down -$900, 1 up +$250. The other 11 stand $3,695 down.",
                "Strategy | These trades | Its other trades",
                "Quality at a fair price, S&P 400 | -$650 1 down -$900, 1 up +$250 | none",
                "To test over the past years: at most 10%, 20% or 30% of the account in one industry.",
                "Less to gain than to lose",
                "1 trade had less to gain than to lose at the price paid. It stands $655 down: 1 down -$655. The other 12 stand $3,690 down.",
                "Strategy | These trades | Its other trades",
                "Bounce in an uptrend, S&P 600 | -$655 1 down -$655 | none",
                "To test over the past years: at least $1, $1.50 or $2 to gain for each $1 at risk.",
            ],
            LinesOn(page, "worth-checks"));

        Assert.Equal(
            [
                "The 10 trades that lost money, grouped by why each did, the largest loss first. The 1 that made money and the 2 still open follow.",
                "Results due within 5 trading days: 1 trade, -$400",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "AAA Alpha Works, Inc. Bounce in an uptrend, S&P 500 | $100.00 5 Jan | $96.00 12 Jan | -$400 -4.0% of cost, with trading costs | Results due on 12 Jan, in 5 trading days",
                "Bad company news: 1 trade, -$500",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "BBB Breakout, S&P 500 | $100.00 5 Jan | $95.00 12 Jan | -$500 -5.0% of cost, with trading costs | Bad company news: \"Beta cuts its forecast\", example.invalid, 4 Jan",
                "Opened through its buy price: 1 trade, -$300",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "CCC Bounce in an uptrend, S&P 400 | $100.00 5 Jan | $97.00 12 Jan | -$300 -3.0% of cost, with trading costs | Opened at $100.00, 0.5 typical days' moves under the $101.00 its order waited at",
                "Fell far more than its index at the open: 1 trade, -$550",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "DDD Strong earnings, S&P 400 | $100.00 5 Jan | $94.50 12 Jan | -$550 -5.5% of cost, with trading costs | Opened at $100.00 after a close of $102.00, 1.0 typical day's move further down than its index's fund",
                "Less to gain than to lose: 1 trade, -$655",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "EEE Bounce in an uptrend, S&P 600 | $100.00 5 Jan | $93.45 12 Jan | -$655 -6.6% of cost, with trading costs | At the price paid, $4.50 a share to gain against $6.00 to lose",
                "Stop too close to the price paid: 1 trade, -$140",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "FFF Short-term dip, S&P 600 | $100.00 5 Jan | $98.60 12 Jan | -$140 -1.4% of cost, with trading costs | Its stop, $99.20, stood only $0.80 under the price paid",
                "Fell on results that came out after the buy: 1 trade, -$800",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "GGG Breakout, S&P 400 | $100.00 5 Jan | $92.00 12 Jan | -$800 -8.0% of cost, with trading costs | Nothing Fell 1.5 typical days' moves on its results of 7 Jan",
                "Its index fell with it: 1 trade, -$350",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "HHH Quality at a fair price, S&P 500 | $100.00 5 Jan | $96.50 12 Jan | -$350 -3.5% of cost, with trading costs | Nothing Its index's fund moved -2.0% over the same days, the stock -3.5%",
                "Its sector fell with it: 1 trade, -$250",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "III Sector heavyweights, S&P 600 | $100.00 5 Jan | $97.50 12 Jan | -$250 -2.5% of cost, with trading costs | Nothing The Energy fund moved -3.0% over the same days, the stock -2.5%",
                "It fell on its own: 1 trade, -$450",
                "Stock | Bought | Sold | Lost | Known before the buy",
                "JJJ Sector heavyweights, S&P 400 | $100.00 5 Jan | $95.50 12 Jan | -$450 -4.5% of cost, with trading costs | Nothing Its index's fund moved -1.0% over the same days, the stock -4.5%",
                "The trades that made money: 1, +$700",
                "Stock | Bought | Sold | Made | Known before the buy",
                "KKK Fundamentals, S&P 600 | $100.00 5 Jan | $107.00 12 Jan | +$700 +7.0% of cost, with trading costs | Nothing",
                "The open trades as they stand: 2, -$650",
                "Stock | Bought | Price now | Up or down | Known before the buy",
                "LLL Quality at a fair price, S&P 400 | $100.00 5 Jan | $91.00 | -$900 -9.0% of cost, with trading costs, so far | Nothing Its index's fund moved +1.0% over the same days, the stock -9.0%",
                "MMM Quality at a fair price, S&P 400 | $100.00 5 Jan | $102.50 | +$250 +2.5% of cost, with trading costs, so far | Nothing News not read",
            ],
            LinesOn(page, "worth-trades"));
    }

    // The words a row states its trade by, in their order: its index, its strategy, sold or open, down or up, its cause, and whether
    // anything was known.
    static Match[] RowsOf(string page) =>
        Regex.Matches(page, "<tr data-worth=\"(?<words>[^\"]+)\" data-worth-key=\"(?<key>[^\"]+)\" data-worth-money=\"(?<money>[^\"]+)\" data-worth-fund=\"(?<fund>[^\"]*)\">.*?</tr>", RegexOptions.Singleline).ToArray();

    static string RowChanged(string page, Match row, string changed) => page[..row.Index] + changed + page[(row.Index + row.Length)..];

    [Fact]
    public void TheSweepHoldsEveryFigureOfThePageToTheRowsItIsTakenFrom()
    {
        var page = SinglePageApp.WorthRegion(ThirteenOnThePage());
        var rows = RowsOf(page);

        Assert.True(SiteSweep.IsWorthPage(page));
        Assert.Equal(13, rows.Length);
        Assert.Empty(SiteSweep.WorthAdds(page));

        foreach (var row in rows)
        {
            var words = row.Groups["words"].Value.Split(' ');
            var (ticker, cause) = (row.Groups["key"].Value.Split('|')[1], words[4]);
            var other = cause == TradeCauses.Own ? TradeCauses.Market : cause == TradeCauses.Nothing ? TradeCauses.Results : TradeCauses.Own;

            // Moved to another cause, the count it left reads one too many and the one it joined one too few.
            var moved = SiteSweep.WorthAdds(RowChanged(page, row, row.Value.Replace($" {cause} ", $" {other} ", StringComparison.Ordinal))).ToArray();

            // A winner with nothing known before its buy is counted with the winners nothing was known of, and under no cause of its own.
            Assert.True(cause == TradeCauses.Nothing || moved.Any(fault => fault.Contains($"that are {cause} ", StringComparison.Ordinal)), $"{ticker} left {cause} unnamed: {string.Join("; ", moved)}");
            Assert.True(moved.Any(fault => fault.Contains($"that are {other} ", StringComparison.Ordinal)), $"{ticker} joined {other} unnamed: {string.Join("; ", moved)}");

            Assert.Contains("it counts 13 for every trade, and 12 rows are drawn", SiteSweep.WorthAdds(RowChanged(page, row, string.Empty)));
            Assert.Contains(SiteSweep.WorthAdds(RowChanged(page, row, row.Value + row.Value)), fault => fault.StartsWith(ticker + "'s trade listed 4 Jan 2027", StringComparison.Ordinal) && fault.EndsWith("stands on it 2 times", StringComparison.Ordinal));
        }

        var first = rows.Single(row => row.Groups["key"].Value.Contains("|AAA|", StringComparison.Ordinal));

        // Every figure is drawn to the dollar and held to the cent of its rows.
        Assert.Contains(
            "it says -$4,345.00 for every trade, and their rows add to -$4,344.00",
            SiteSweep.WorthAdds(RowChanged(page, first, first.Value.Replace("data-worth-money=\"-400.00\"", "data-worth-money=\"-399.00\"", StringComparison.Ordinal))));
        Assert.Contains(
            "it says $150.00 in their funds for every trade, and their rows add to $151.00",
            SiteSweep.WorthAdds(RowChanged(page, first, first.Value.Replace("data-worth-fund=\"150.00\"", "data-worth-fund=\"151.00\"", StringComparison.Ordinal))));

        // A count drawn otherwise than its mark states it.
        var said = Regex.Replace(page, "(<span data-worth-of=\"sold down\" data-worth-n=\"10\"[^>]*>)10 sold at a loss", "${1}11 sold at a loss");

        Assert.NotEqual(page, said);
        Assert.Contains("it reads 11 for the trades that are sold down, where its mark counts 10", SiteSweep.WorthAdds(said));
    }

    [Fact]
    public void ATradeWhoseFundIsNotReadLeavesItsLinesUnreadAndTheTradesStandWithoutIt()
    {
        var unread = PageTrade("NNN", "GSPC", DipRule.Name, 97m, one => one with { Fund = _ => null });
        var page = SinglePageApp.WorthRegion(ThirteenOnThePage([.. ThirteenTrades(), unread]));
        var sizes = LinesOn(page, "worth-sizes");

        Assert.Equal("The 14 trades the settings running now have bought stand $4,645 down together.", LinesOn(page, "worth-early")[0]);
        Assert.Contains("Short-term dip 1 trade: 1 sold at a loss -$300 | -$300 | not read | not read | +$1,700", sizes);
        Assert.Contains("Large caps, S&P 500 4 trades: 4 sold at a loss -$1,550 | -$1,550 | not read | not read | +$12,450", sizes);
        Assert.Equal("Beside the same money in their index funds, mid caps stand $2,700 behind and small caps $445 behind.", sizes[0]);
        Assert.EndsWith("| -$4,645 | not read | not read | -$445", Assert.Single(sizes, line => line.StartsWith("All of them 14 trades:", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Empty(SiteSweep.WorthAdds(page));

        // A fund's money stated over a trade whose fund nobody read is named.
        var stated = page.Replace("data-worth-of=\"\" data-worth-n=\"14\" data-worth-money=\"-4645.00\" data-worth-fund=\"\"", "data-worth-of=\"\" data-worth-n=\"14\" data-worth-money=\"-4645.00\" data-worth-fund=\"170.00\"", StringComparison.Ordinal);

        Assert.NotEqual(page, stated);
        Assert.Contains("it says $170.00 in their funds for every trade, and their rows add to none, a fund's close missing", SiteSweep.WorthAdds(stated));
    }

    // The sweep's own check of the page asks both: a figure its rows do not make, and a sold trade of a setting running now that Closed
    // trades draws and the page does not.
    [Fact]
    public async Task TheSweepsWholeCheckOfThePageNamesAFigureItsRowsDoNotMakeAndATradeItLeavesOut()
    {
        static SiteSweep.Drawn Sent(string address, string html) => new(address, "S&P 500", string.Empty, 200, html, TimeSpan.FromMilliseconds(10), true);

        static string Closed(string ticker, string family) => $"<tr class=\"st-trade\" data-ticker=\"{ticker}\" data-family=\"{family}\" data-listed=\"2027-01-04\" data-by-running><td>{ticker}</td></tr>";

        static async Task<(string[] Found, int Made)> Swept(string html, string closed)
        {
            var address = SiteSweep.OnIndex(SinglePageApp.PaperClosedRoute, Universes.Large);
            var (found, made) = await SiteSweep.CheckAsync(
                Sent(SinglePageApp.WorthRoute, html),
                new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal) { [address] = Sent(address, closed) },
                _ => Task.FromResult<OrderStatusBook?>(null),
                away: false);

            return ([.. found.Where(one => one.Kind == SiteSweepResult.Money).Select(one => one.Words)], made);
        }

        var page = SinglePageApp.WorthRegion(ThirteenOnThePage());
        var closed = Closed("AAA", SetupFamilies.Pullback) + Closed("BBB", BreakoutRule.Name) + Closed("HHH", QualityRule.Name);
        var whole = await Swept(page, closed);

        Assert.Empty(whole.Found);
        Assert.Equal(2, whole.Made - (await Swept(page.Replace("worth-page", "another-page", StringComparison.Ordinal), closed)).Made);

        Assert.Contains("it counts 13 for every trade, and 12 rows are drawn", (await Swept(RowChanged(page, RowsOf(page)[^1], string.Empty), closed)).Found);
        Assert.StartsWith("it leaves out ZZZ's trade listed 4 Jan 2027 in Bounce in an uptrend on the S&P 500, which Paper trading's closed trades", Assert.Single((await Swept(page, closed + Closed("ZZZ", SetupFamilies.Pullback))).Found), StringComparison.Ordinal);
    }

    // Two bad stories, the first a large fall; one still waiting to be settled; and one morning whose filings could not be read, which
    // stands against nothing and is not said to have been read.
    [Fact]
    public void ARowSaysWhichNewsStoodAgainstItsBuyAndWhereItWasNotReadWhole()
    {
        static string Said(OrderMorning news) =>
            LinesOn(SinglePageApp.WorthRegion(ThirteenOnThePage([PageTrade("AAA", "GSPC", SetupFamilies.Pullback, 96m, one => one with { News = news })])), "worth-trades")[^1].Split(" | ")[^1];

        Assert.Equal(
            "Its shares fell 3.2 typical days' moves on its own news: \"Alpha cuts its forecast\", example.invalid, 4 Jan",
            Said(ReadThatMorning with { Bad = [ForecastCut() with { Fell = 3.2 }, ForecastCut("Beta")] }));
        Assert.Equal("News not settled yet: \"Beta cuts its forecast\", example.invalid, 4 Jan", Said(ReadThatMorning with { Waiting = [ForecastCut("Beta")] }));
        Assert.Equal("Nothing News not read Its index's fund moved +1.5% over the same days, the stock -4.0%", Said(ReadThatMorning with { NotRead = ["filings"] }));
    }

    // The page as it is sent, over the trades that show every cause and both states of a trade.
    internal static string WorthPageSent() => PageWords.Sent(SinglePageApp.WorthRegion(ThirteenOnThePage()));

    // No word the reader is not given, none the revision pages refuse, no sentence said three times, and every figure still held to its
    // rows.
    [Fact]
    public void ThePageIsSentInTheReadersOwnWordsAndSaysNoSentenceThreeTimes()
    {
        var sent = WorthPageSent();

        Assert.Empty(PlainWords.FaultsOn(PlainWords.PaperPage, sent, PlainWords.Terms()));
        Assert.Empty(RevisionPages.Faults(sent));
        Assert.Empty(RepeatedSentences.Past(sent));
        Assert.Empty(SiteSweep.WorthAdds(sent));
        Assert.Equal(13, RowsOf(sent).Length);
    }

    [Fact]
    public void APageWithNoTradeOrNoNightSaysSoAndDrawsNoEmptyTable()
    {
        var none = SinglePageApp.WorthRegion(ThirteenOnThePage([]));

        Assert.Equal("The settings running now have bought no paper trade yet.", Assert.Single(LinesOn(none, "worth-early")));
        Assert.Equal(["worth-early"], Regex.Matches(none, "data-card=\"([^\"]+)\"").Select(card => card.Groups[1].Value));
        Assert.Empty(SiteSweep.WorthAdds(none));

        var unwritten = SinglePageApp.WorthRegion(null);

        Assert.Contains("No night is stored yet, so no trade stands here.", unwritten, StringComparison.Ordinal);
        Assert.DoesNotContain("data-card", unwritten, StringComparison.Ordinal);
        Assert.True(SiteSweep.IsWorthPage(unwritten));
    }

    // The S&P 400's Quality rule replaced on the evening of the 5th by one that asks a lower score, so the stock it bought that morning is
    // an older setting's trade.
    static string QualityReplacedOnTheFifth()
    {
        var quality = NewsOrders.Single(order => order.Ticker == "QUAB");
        var standing = RegisteredRow(quality, 960).Replace("2026-11-15T20:00:00Z", "2027-01-06T02:00:00Z", StringComparison.Ordinal).Replace("'{}'", "'{\"floor\": 6}'", StringComparison.Ordinal);

        return RowOf(
            "candidate_register",
            ("id", 960), ("candidate", LiveRuleOf(quality)), ("rule", quality.Family), ("test", "constructed"), ("evaluator", EvaluatorOf(quality)), ("parameters", "{}"), ("evaluator_version", "v"),
            ("event", "retired"), ("retires", LiveRuleOf(quality)), ("registered_at", "2027-01-06T02:00:00Z")) + "\n" + standing;
    }

    // The report's page and the three indexes' Closed trades and Accounts, as each is sent on the evening of a night.
    static async Task<IReadOnlyDictionary<string, SiteSweep.Drawn>> WorthBesideTheAccounts(TemporaryStore store, DateOnly night)
    {
        store.Execute(string.Join("\n", ListingsOf(night)));

        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(night, 21, 30), SessionZones.UnitedStates), asSent: true);
        using var client = host.CreateClient();
        var pages = new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal);

        async Task Draw(string address, string route) =>
            pages[address] = new SiteSweep.Drawn(address, "S&P 500", string.Empty, 200, await client.GetStringAsync(route), TimeSpan.Zero, true);

        await Draw("#/paper/worth", "/screens/paper/worth");

        foreach (var (address, asked) in new[] { (string.Empty, "500"), ("?universe=400", "400"), ("?universe=600", "600") })
        {
            await Draw("#/paper/closed" + address, "/screens/paper/closed?universe=" + asked);
            await Draw("#/paper/accounts" + address, "/screens/paper/accounts?universe=" + asked);
        }

        return pages;
    }

    // The 21 orders bought on the morning of the 5th, seen on the 6th while every one is open and on the 8th with every one sold. The
    // price strategies' 204 shares lost $1,645 each and the books' 45 $906 each, costs in. A price strategy waited at $50.00 and
    // opened at $49.00, half of its $2.00 typical day under; a book opened at the close it was chosen at, and nothing it held to moved.
    public partial class OrderNewsPages
    {
        [Fact]
        public async Task TheReportHoldsEveryTradeTheRunningSettingsBoughtAndNoneAReplacedSettingDid()
        {
            using var store = await TradedOrderStore();

            foreach (var (on, trades) in UntilTheEighth.Take(2))
            {
                trades(store);
                await FillsOf(store, on);
                await AccountsOf(store, on);
            }

            var open = await WorthBesideTheAccounts(store, Jan(6));
            var early = open["#/paper/worth"];

            Assert.Equal(21, RowsOf(early.Html).Count(row => row.Groups["words"].Value.Contains(" open ", StringComparison.Ordinal)));
            Assert.Equal(21, RowsOf(early.Html).Length);
            Assert.Empty(SiteSweep.WorthAdds(early.Html));
            Assert.Empty(SiteSweep.WorthAcross(early, open));

            store.Execute(QualityReplacedOnTheFifth());

            foreach (var (on, trades) in UntilTheEighth.Skip(2))
            {
                trades(store);
                await FillsOf(store, on);
                await AccountsOf(store, on);
            }

            static bool Is(Match row, string cause, decimal toTheDollar) =>
                row.Groups["words"].Value.Contains($" {cause} ", StringComparison.Ordinal) && decimal.Round(decimal.Parse(row.Groups["money"].Value, CultureInfo.InvariantCulture)) == toTheDollar;

            var sold = await WorthBesideTheAccounts(store, Jan(8));
            var page = sold["#/paper/worth"];
            var rows = RowsOf(page.Html);

            Assert.Equal(20, rows.Length);
            Assert.All(rows, row => Assert.Contains(" sold down ", row.Groups["words"].Value, StringComparison.Ordinal));
            Assert.DoesNotContain(rows, row => row.Groups["key"].Value.Contains("|QUAB|", StringComparison.Ordinal));
            Assert.Equal("The 20 trades the settings running now have bought stand $26,985 down together, $26,985 behind the same money in their index funds.", LinesOn(page.Html, "worth-early")[0]);
            Assert.Equal(12, rows.Count(row => Is(row, TradeCauses.Through, -1645m)));
            Assert.Equal(8, rows.Count(row => Is(row, TradeCauses.Own, -906m)));
            Assert.Empty(SiteSweep.WorthAdds(page.Html));
            Assert.Empty(SiteSweep.WorthAcross(page, sold));

            // Closed trades and Accounts draw the replaced setting's trade no more than the page does.
            Assert.All(sold.Values, drawn => Assert.DoesNotContain("QUAB", drawn.Html, StringComparison.Ordinal));

            // A running trade left out, and the replaced setting's put in.
            var pula = rows.Single(row => row.Groups["key"].Value.Contains("|PULA|", StringComparison.Ordinal));
            var quaa = rows.Single(row => row.Groups["key"].Value.Contains("|QUAA|", StringComparison.Ordinal));
            var quab = quaa.Value.Replace("QUAA", "QUAB", StringComparison.Ordinal).Replace("data-worth=\"GSPC ", "data-worth=\"MID ", StringComparison.Ordinal).Replace("S&amp;P 500|", "S&amp;P 400|", StringComparison.Ordinal);

            var left = Assert.Single(SiteSweep.WorthAcross(page with { Html = RowChanged(page.Html, pula, string.Empty) }, sold));
            var put = Assert.Single(SiteSweep.WorthAcross(page with { Html = RowChanged(page.Html, quaa, quaa.Value + quab) }, sold));

            Assert.StartsWith("it leaves out PULA's trade listed 21 Dec 2026 in ", left, StringComparison.Ordinal);
            Assert.EndsWith(" draws sold", left, StringComparison.Ordinal);
            Assert.StartsWith("it draws QUAB's trade listed 4 Jan 2027 in ", put, StringComparison.Ordinal);
            Assert.EndsWith(" does not", put, StringComparison.Ordinal);
        }
    }
}
