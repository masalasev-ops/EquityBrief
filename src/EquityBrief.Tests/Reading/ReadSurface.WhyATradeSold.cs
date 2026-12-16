using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Sweep;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: why a closed trade sold is read once, off the reason its table stored or the close its exit fired on, and every
// page that draws the trade says that one reason in the same words: a dip's own signal, its stop and its time limit; a plain
// trade whose sale opened past its take-profit or its stop; and a trailing trade under a stop a night raised. How a monthly
// account sells is read off its registration, and a paper record names the day it counts from. Each worked by hand.
// see: Every take-profit and stop sells at the next open after a close past it, and every page says so
public partial class ReadSurface
{
    // A trade listed on Friday 18 Sep 2026 at 100 over a stop of 90 for a target of 110, its exit fired on a close of `closed` and
    // its sale made at the next open at `sold`. The stock's prices have halved since in a split, so each close is stored at half of
    // what it traded at.
    static void PlainTrade(TemporaryStore store, string ticker, int cap, string fired, string closed, string soldOn, string sold)
    {
        string Half(string price) => (decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture) / 2m).ToString(System.Globalization.CultureInfo.InvariantCulture);

        foreach (var (day, traded) in new[] { ("2026-09-18", "100"), (fired, closed), (soldOn, sold) })
        {
            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('{ticker}', '{day}', '{Half(traded)}', '{Half(traded)}', '{Half(traded)}', '{Half(traded)}', 1000, 'constructed', '{day}T21:00:00Z', '{traded}');");
        }

        store.Execute($"INSERT INTO index_family_trade (index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, ended_on, result, cost, benchmark, members) VALUES ('MID', 'drift', '{ticker}', '2026-09-18', 1, '100', '90', '110', NULL, {cap}, '{fired}', 0.9, 0, NULL, NULL);");
        store.Execute($"INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, filled_at, sold_on, sale) VALUES ('index_family_trade', 'MID', 'drift', '{ticker}', '2026-09-18', '2026-09-21', '100', NULL, 0.9, NULL, NULL, NULL, NULL, '2026-09-25T00:00:00Z', '{soldOn}', '{sold}');");
    }

    // Three dips ended for the three reasons the dip's step stores, and three plain trades: one closed at 112 over its target and
    // sold at 108.50, under it; one closed at 88 under its stop and sold at 91, over it; and one held its three sessions between
    // the two. The sale's price alone would say each wrongly.
    [Fact]
    public async Task ATradeSaysWhyItSoldFromWhatWasStoredAndNotFromThePriceItsNextOpenPaid()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO dip_trade (rule, index_code, ticker, session_date, place, entry, stop, time_limit, exit_average, risk_moves, bought_on, fill, past, ended_on, sale, end_reason, sessions, result, cost) VALUES " +
            "('provisional', 'MID', 'BNC', '2026-09-18', 1, '48', '42', 10, 5, 4.0, '2026-09-21', '48.5', NULL, '2026-09-24', '51', 'exit', 4, 0.4, 0.02), " +
            "('provisional', 'MID', 'FEL', '2026-09-18', 2, '48', '42', 10, 5, 4.0, '2026-09-21', '48.5', NULL, '2026-09-24', '42.5', 'stop', 4, -0.9, 0.02), " +
            "('provisional', 'MID', 'SAT', '2026-09-18', 3, '48', '42', 10, 5, 4.0, '2026-09-21', '48.5', NULL, '2026-09-24', '49', 'limit', 4, 0.1, 0.02);");
        PlainTrade(store, "OVR", 63, "2026-09-23", "112", "2026-09-24", "108.5");
        PlainTrade(store, "UND", 63, "2026-09-23", "88", "2026-09-24", "91");
        PlainTrade(store, "CAP", 3, "2026-09-23", "104", "2026-09-24", "103");

        var rows = await new PaperReads(store.DatabaseFile).PaperRowsAsync("MID");
        string? EndingOf(string ticker) => rows.Single(row => row.Ticker == ticker).Ending;

        Assert.Equal(
            [PaperAccount.OnItsSignal, PaperAccount.UnderStop, PaperAccount.TimeLimit, PaperAccount.ReachedTarget, PaperAccount.UnderStop, PaperAccount.TimeLimit],
            new[] { "BNC", "FEL", "SAT", "OVR", "UND", "CAP" }.Select(EndingOf));

        // Every reader of the trade says that reason: the closed lists, an order's line and the stock's page.
        static PaperTrade Sold(PaperRow row, decimal sale) => new(row.Ticker, row.FilledOn!.Value, row.Fill!.Value, row.Stop, row.Ended, sale, null, 1, Listed: row.Bought, Target: row.Target, Cap: row.Cap, Outcome: row.Ending, FiredOn: row.FiredOn);

        Assert.Equal(
            ["its own exit signal", "its stop", "its time limit", "its take-profit", "its stop", "its time limit"],
            new[] { ("BNC", 51m), ("FEL", 42.5m), ("SAT", 49m), ("OVR", 108.5m), ("UND", 91m), ("CAP", 103m) }
                .Select(one => OrderChanges.SoldWhy(Sold(rows.Single(row => row.Ticker == one.Item1), one.Item2), false)));
        Assert.Equal(PaperAccount.ReachedTarget, PaperAccount.Ended(Sold(rows.Single(row => row.Ticker == "OVR"), 108.5m), 0.85).Ending);
    }

    // With nothing stored of why, a trade sold over its stop before its time limit says it sold on an exit of its own, and names no
    // limit it had not reached; at its limit it names that.
    [Fact]
    public void ATradeNothingStoredSaysWhyOfNamesNoLimitItHadNotReached()
    {
        var early = new PaperTrade("EPR", new DateOnly(2026, 11, 6), 100m, 90m, new DateOnly(2026, 11, 12), 104m, null, 1, Listed: new DateOnly(2026, 11, 5), Target: 110m, Cap: 20);

        Assert.Equal("an exit of its own", OrderChanges.SoldWhy(early, false));
        Assert.Equal(PaperAccount.OverItsStop, PaperAccount.Ended(early, 0.4).Ending);
        Assert.Equal("its time limit", OrderChanges.SoldWhy(early with { Cap = 5 }, false));
        Assert.Equal(PaperAccount.TimeLimit, PaperAccount.Ended(early with { Cap = 5 }, 0.4).Ending);

        // A monthly setup's trade with no reason stored names no reshuffle, which the S&P 400's and 600's heavyweights never sell at.
        Assert.Equal("an exit of its own", OrderChanges.SoldWhy(early with { Cap = null, BookHoldings = 10 }, true));
    }

    // A trailing trade bought at 100 over a stop of 90 whose stop the nights raised to 102 closed at 101 on the last of its three
    // sessions and opened at 89, where it sold. A walk of its closes alone trails 10 under 108 and reads that close as its time
    // limit; the row in the list reads the stored stop and says it trailed out, and the tile counts it as stopped with the row.
    [Fact]
    public void ATilesCountOfStopsReadsTheStoredTrailingStopItsRowReads()
    {
        var listed = new DateOnly(2026, 11, 5);
        DateOnly[] sessions = [listed, new(2026, 11, 6), new(2026, 11, 9), new(2026, 11, 10), new(2026, 11, 11)];
        var closes = new Dictionary<DateOnly, decimal> { [sessions[1]] = 108m, [sessions[2]] = 104m, [sessions[3]] = 101m, [sessions[4]] = 89m };
        var trade = new PaperTrade("TRL", sessions[1], 100m, 90m, sessions[4], 89m, null, 1, Listed: listed, Trail: 10m, Cap: 3, FiredOn: sessions[3]);
        var head = new PaperAccountSource("list-breakout", BreakoutRule.Name, PaperAccountView.Live, "Live", "words", null, false, [(trade, -1.1)], listed);
        TrailStopRow[] raised = [new(BreakoutRule.Name, "TRL", listed, sessions[2], 90m, 102m)];
        decimal? Close(string ticker, DateOnly day) => closes.TryGetValue(day, out var close) ? close : null;

        Assert.Equal(PaperAccount.TimeLimit, PaperAccount.Ended(trade, -1.1, sessions, Close).Ending);
        Assert.Equal(PaperAccount.UnderTrail, PaperAccount.Ended(trade, -1.1, sessions, Close, 102m).Ending);

        var counted = TradeGroups.Of([head], sessions[4], Close, [], "GSPC", sessions: sessions, raised: raised);

        Assert.Equal((1, 1), (counted.System.Closed, counted.System.AtStop));
    }

    // A closed list draws why each trade sold in the words that say when, with the stop it closed under: on the rule's own page, on
    // an earlier revision's and among your own trades.
    [Fact]
    public void EveryClosedListSaysWhenASaleSoldAndTheStopItClosedUnder()
    {
        const string Sentence = "Sold at the next open after closing under its trailing stop of $102.00";
        const string ABooks = "Sold at the close of the day it closed under its stop of $41.00";
        var night = new DateOnly(2026, 12, 2);
        PaperBoughtView Trade(string family, string ticker, PaperEnded ended, string? version = null) =>
            new("list-" + family, family, ticker, null, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 23), 100m, 90m, null, true, 63, new DateOnly(2026, 12, 1), null, ended, [], null, version) { Shares = 10 };
        var trailed = new PaperEnded(101m, 0.1, 0.01, PaperAccount.UnderTrail, 5, null, 102m);
        var booked = new PaperEnded(40m, null, -0.02, TradeEndings.BookOpening + "a close under its stop", 5, null) { Stop = 41m };
        var head = new PaperAccountView("list-breakout", "breakout", PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, new DateOnly(2026, 11, 16))
        {
            Revisions = [new RevisionView(1, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 13), null), new RevisionView(2, new DateOnly(2026, 11, 16), null, "It trails")],
        };
        var page = new PaperPageView([head], [], [], [], new PaperNotBought([]), [], null)
        {
            Traded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal) { ["list-breakout"] = [Trade("breakout", "NOW", trailed)] },
            EarlierTraded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal) { ["list-breakout"] = [Trade("breakout", "OLD", trailed, "Revision 1")] },
        };
        string Rule(PaperLink link) =>
            WebUtility.HtmlDecode(new SinglePageApp().PaperRegion(new MarkRenderer(), Universes.Large, night, page, link, "breakout", "breakout", (100_000m, 1m, 10m), 10m, part: SinglePageApp.RulePartName));

        Assert.Contains(Sentence, Regex.Match(Rule(new PaperLink("500", Rule: "breakout") { Tab = MarkRenderer.ClosedTab }), "<tr data-ticker=\"NOW\".*?</tr>", RegexOptions.Singleline).Value, StringComparison.Ordinal);
        Assert.Contains(Sentence, Regex.Match(Rule(new PaperLink("500", Rule: "breakout") { Pick = "revision-1", Tab = MarkRenderer.ClosedTab }), "<tr data-ticker=\"OLD\".*?</tr>", RegexOptions.Singleline).Value, StringComparison.Ordinal);

        var yours = WebUtility.HtmlDecode(MarkRenderer.YourRows([Trade("breakout", "MIN", trailed), Trade("quality", "BKS", booked)]));

        Assert.Contains(Sentence, yours, StringComparison.Ordinal);
        Assert.Contains(ABooks, yours, StringComparison.Ordinal);

        // A line a night stored of a book's sale in its older words is said in the same ones.
        Assert.Equal(
            "AFG, Quality at a fair price on the S&P 400: sold at $121.00 at the close of the day it closed under its stop, -1.0%",
            OrderChanges.LineAsDrawn("AFG, Quality at a fair price on the S&P 400: sold at $121.00 on a close under its stop, -1.0%", book: true));
    }

    // How a monthly account sells beside its stop and its take-profit, off the parameters its registration states: the heavyweights
    // of the S&P 400 and 600 under the 200-day average, and not as it leaves the leaders where that is switched off; quality on a
    // filing and under the average where it states them; and the fundamentals' under the average.
    [Fact]
    public void AMonthlyAccountsPlanNamesEveryWayItsRegistrationSellsIt()
    {
        static CandidateRow Registered(params (string Key, double Value)[] parameters) =>
            new(1, "the live rule", "constructed", CandidateFamily.Registered, null, new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero), CandidateEvaluator.Write(parameters.ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal)));
        static string Said(string family, params (string Key, double Value)[] parameters) => RevisionScreen.PlanRows(family, "MID", Registered(parameters)).Limit!;

        Assert.Equal("Otherwise it sells when it no longer qualifies at the reshuffle or at a close under its 200-day average.", Said(HeavyweightRule.Name, (IndexHeavyweightCandidate.LeadingExitParameter, 1), (IndexHeavyweightCandidate.AverageExitParameter, 1)));
        Assert.Equal("Otherwise it sells at a close under its 200-day average.", Said(HeavyweightRule.Name, (IndexHeavyweightCandidate.LeadingExitParameter, 0), (IndexHeavyweightCandidate.AverageExitParameter, 1)));
        Assert.Equal("Otherwise it sells when it no longer qualifies at the reshuffle.", Said(HeavyweightRule.Name, (IndexHeavyweightCandidate.LeadingExitParameter, 1), (IndexHeavyweightCandidate.AverageExitParameter, 0)));
        Assert.Equal("Otherwise it sells when it no longer qualifies at the reshuffle, when a filing drops its score or at a close under its 200-day average.", Said(QualityRule.Name, (QualityCandidate.SaleParameter, 1), (QualityCandidate.AverageParameter, 1)));
        Assert.Equal("Otherwise it sells when it no longer qualifies at the reshuffle.", Said(QualityRule.Name, (QualityCandidate.SaleParameter, 0)));
        Assert.Equal("Otherwise it sells when a filing drops it below its hold score, at a close under its 200-day average, or after 126 trading days.", Said(ImprovingRule.Name, (QualityCandidate.AverageParameter, 1), (ImprovingCandidate.LimitParameter, 126)));
    }

    // A heavyweights rule registered to sell at a close under the 200-day average alone, as the S&P 400's and 600's are, says so and
    // names no reshuffle wherever a page says when it sells: its holding's line, its buy on Plans and on Home, and its holdings'
    // standing on its card; one registered to sell at a reshuffle says that, and a rule the register does not hold is the S&P 500's.
    [Fact]
    public void AHeavyweightsRuleSellingUnderItsAverageAloneNamesNoReshuffleOnAnyPage()
    {
        CandidateRow Rule(string name, double leading, double average) =>
            new(1, name, new IndexHeavyweightCandidate("MID").Name, CandidateFamily.Registered, null, new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero), CandidateEvaluator.Write(new Dictionary<string, double>(StringComparer.Ordinal) { [IndexHeavyweightCandidate.LeadingExitParameter] = leading, [IndexHeavyweightCandidate.AverageExitParameter] = average }));
        CandidateRow[] register = [Rule("under its average", 0, 1), Rule("at the reshuffle", 1, 0), Rule("either", 1, 1)];
        var sales = new[] { "under its average", "at the reshuffle", "either", "not held" }.Select(name => RuleRegister.HeavyweightSales(name, register)).ToArray();

        Assert.Equal(
            ["it closes under its 200-day average", "a monthly reshuffle drops it", "a monthly reshuffle drops it or it closes under its 200-day average", "a monthly reshuffle drops it"],
            sales.Select(one => one.When));

        var day = new DateOnly(2026, 12, 1);
        HeavyweightCardView Card(BookSales how) => new("Sector heavyweights", "words", "the rule", 251, day, new DateOnly(2027, 1, 4),
            [
                new HeavyweightHoldingCell("BUY", null, "Energy", day, 0.05, day, 110m, 100, false),
                new HeavyweightHoldingCell("LST", null, "Energy", day, 0.05, day, 110m, 100, false, SinceBought: 0.1, Standing: new HeavyweightStanding(0.1, 0.2, -0.1, 0.1, HeavyweightStandings.LostItsLead)),
            ],
            [], [], null) { Sales = how };

        var buy = Assert.Single(SinglePageApp.PlanlessBuys("sp400", null, Card(sales[0]), null));

        Assert.Equal(("Sells when it closes under its 200-day average", "it closes under its 200-day average"), (buy.Sells, buy.SellsWhen));
        Assert.Equal("Sells when a monthly reshuffle drops it", Assert.Single(SinglePageApp.PlanlessBuys("sp500", null, Card(sales[1]), null)).Sells);
        Assert.Equal(
            "It also sells when it closes under its 200-day average.",
            SinglePageApp.SellLine(new HomeIdea(HeavyweightRule.Name, "BUY", null, "Why.", 110m, 100m, null, false, null) { SellsWhen = buy.SellsWhen }, copying: false));

        var card = WebUtility.HtmlDecode(new MarkRenderer().HeavyweightCard(Card(sales[0])));

        Assert.Contains("Lost its lead; kept until it closes under its 200-day average", card, StringComparison.Ordinal);
        Assert.DoesNotContain("sold at the next reshuffle", card, StringComparison.Ordinal);
        Assert.Contains("Lost its lead; sold at the next reshuffle if it is not leading then", WebUtility.HtmlDecode(new MarkRenderer().HeavyweightCard(Card(sales[1]))), StringComparison.Ordinal);

        // The key of its card's Tonight column, its plan's last exit and why it has no odds on Plans, and on Home.
        Assert.Contains("This sells nothing: a stock is sold when it closes under its 200-day average, or on its stop or its take-profit.", card, StringComparison.Ordinal);
        Assert.DoesNotContain("sold at a reshuffle", card, StringComparison.Ordinal);
        Assert.Contains("This sells nothing: a stock is sold when a monthly reshuffle drops it, or on its stop or its take-profit.", WebUtility.HtmlDecode(new MarkRenderer().HeavyweightCard(Card(sales[1]))), StringComparison.Ordinal);

        string Plan(BookSales how, CardHitsView? hits = null) => WebUtility.HtmlDecode(new MarkRenderer().PlanArticle(
            SinglePageApp.PlanEntries([], [], SinglePageApp.PlanlessBuys("sp400", null, Card(how), null), null, null).Single() with { Card = new DecisionCardView("MID", day, HeavyweightRule.Name, "BUY", "The sector heavyweights", 110m, 100m, 130m, [], null, Hits: hits) },
            day,
            shown: true));
        var aims = new CardHitsView(new DateOnly(2026, 12, 31), 0, null, null, 0, null, false, null, null, null, [], []);

        Assert.Contains("<dd class=\"limit\">A close under its 200-day average</dd></div>", Plan(sales[0], aims), StringComparison.Ordinal);
        Assert.Contains("it has no time limit, because it sells when it closes under its 200-day average and not after a set number of days.", Plan(sales[0]), StringComparison.Ordinal);
        Assert.Contains("<dd class=\"limit\">Its next reshuffle</dd><small>about 31 Dec</small>", Plan(sales[1], aims), StringComparison.Ordinal);
        Assert.Contains("<dd class=\"limit\">Its next reshuffle or a close under its 200-day average</dd>", Plan(sales[2]), StringComparison.Ordinal);
        Assert.All(["next reshuffle", "monthly reshuffle", "about 31 Dec"], words => Assert.DoesNotContain(words, Plan(sales[0], aims), StringComparison.Ordinal));

        // A card with no time limit is read over a month, which its heading says; and a Fundamentals plan of 63 trading days, whose
        // card is read over that month, names no day.
        Assert.Contains("<h5>What could go wrong over the next month, to 31 Dec 2026</h5>", Plan(sales[0], aims), StringComparison.Ordinal);

        var fundamentals = new ImprovingCardView("S&P 400", day, true, null, 1, 0, 0, null, null, 0, [new ImprovingRowCell("FND", null, 8, 9, 6, 9, "", MarkRenderer.BoughtWords, "", 110m)], [], "words", ImprovingGrid.Starting with { Sessions = 63 });
        var held = WebUtility.HtmlDecode(new MarkRenderer().PlanArticle(
            SinglePageApp.PlanEntries([], [], SinglePageApp.PlanlessBuys("sp400", fundamentals, null, null), null, null).Single() with { Card = new DecisionCardView("MID", day, ImprovingRule.Name, "FND", ImprovingRule.Label, 110m, 100m, 130m, [], null, Hits: aims) },
            day,
            shown: true));

        Assert.Contains("<dd class=\"limit\">63 trading days</dd></div>", held, StringComparison.Ordinal);
        Assert.DoesNotContain("about 31 Dec", held, StringComparison.Ordinal);
    }

    // Its pick's management states the sale its registration gives it, a line for each way, and names no way where a page hands it
    // none; and the rule read for a pick is the one live on its index at its night's end, the S&P 500's its own on every night.
    [Fact]
    public void AHeavyweightsPicksManagementStatesTheSaleItsIndexsLiveRuleWasRegisteredWith()
    {
        static string[] Sale(BookSales? sales) => [.. Management.For(100m, null, null, null, heavyweights: true, 130m, sales).TakeWhile(line => !line.StartsWith("Sell at its last close as a member", StringComparison.Ordinal))];
        const string Reshuffle = "Kept while it leads its sector: sell at the close of a month's reshuffle, its first trading day or the first after it whose stored year holds the closes the rule reads, where the rule would no longer buy it.";

        Assert.Equal([Reshuffle], Sale(new()));
        Assert.Equal([Reshuffle], Sale(new(AtTheReshuffle: false)));
        Assert.Equal(["Kept through every reshuffle: sell at the close of a day that closes under its 200-day average."], Sale(new(AtTheReshuffle: false, UnderItsAverage: true)));
        Assert.Equal([Reshuffle, "Sell at the close of a day that closes under its 200-day average."], Sale(new(UnderItsAverage: true)));
        Assert.Equal(["Kept until its setup's own rule sells it, as its setup's card states."], Sale(null));

        var rule = new IndexHeavyweightCandidate("MID");
        CandidateRow[] register =
        [
            new(1, $"{FamilyRecords.LivePrefix}the sector heavyweights on the S&P 400", rule.Name, CandidateFamily.Registered, null, new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero), CandidateEvaluator.Write(new Dictionary<string, double>(StringComparer.Ordinal) { [IndexHeavyweightCandidate.LeadingExitParameter] = 0, [IndexHeavyweightCandidate.AverageExitParameter] = 1 })),
        ];
        var after = new DateOnly(2026, 12, 1);

        Assert.Equal(new BookSales(false, true), RuleRegister.HeavyweightSalesOn("MID", after, register));
        Assert.Equal(new BookSales(), RuleRegister.HeavyweightSalesOn("MID", new DateOnly(2026, 11, 13), register));
        Assert.Equal(new BookSales(), RuleRegister.HeavyweightSalesOn("SML", after, register));
        Assert.Equal(new BookSales(), RuleRegister.HeavyweightSalesOn("GSPC", after, register));
    }

    // An account's paper record selling after a close is read over the trades its variant selling during the day is read over, those
    // listed since it started, and names that day: two listed from 1 Dec closed at 0.5 and -0.1, and the one before it made 3.
    [Fact]
    public void ThePaperRecordBesideAVariantCountsTheSameTradesAndNamesTheDayItCountsFrom()
    {
        var one = ConstructedCase();
        var starts = new DateOnly(2026, 12, 1);
        var night = new DateOnly(2026, 12, 18);
        PromotionTrade[] kept = [new(new DateOnly(2026, 11, 27), new DateOnly(2026, 12, 3), 3), new(starts, new DateOnly(2026, 12, 8), 0.5), new(starts.AddDays(1), new DateOnly(2026, 12, 9), -0.1)];
        PromotionRowView[] rows = [new("SML", "S&P 600", "pullback", false, 7, new DateOnly(2026, 11, 16), one.RunningSame, [one])];

        var body = SinglePageApp.TakeProfitDueBody(rows, new TakeProfitEntryView([new TakeProfitAccount("SML", "pullback", [], [], new TakeProfitPaperRecord(starts, kept, kept, 0, 0))], null, false), night);

        Assert.Contains("<td data-h=\"Paper record, selling after a close\">+$0.20 over 2 closed, since 1 Dec 2026</td>", body, StringComparison.Ordinal);

        // With none ended since it started, nothing is said of a record.
        var none = SinglePageApp.TakeProfitDueBody(rows, new TakeProfitEntryView([new TakeProfitAccount("SML", "pullback", [], [], new TakeProfitPaperRecord(starts, [], [], 0, 0))], null, false), night);

        Assert.Contains("<td data-h=\"Paper record, selling after a close\">none yet</td>", none, StringComparison.Ordinal);
    }

    // Once half of a book's holding has sold, the rest stands at the stop its own book sells it at: the heavyweights' at the 51 it
    // was chosen at, where a close of 50.50 ends it, and every other book's at the 50 it paid, which that close stands over.
    [Fact]
    public void ABooksHoldingIsLaidOutWithTheStopItsOwnBookSellsTheRestAt()
    {
        DateOnly[] days = [.. Enumerable.Range(0, 4).Select(day => new DateOnly(2026, 11, 23).AddDays(day))];
        SweepBar Bar(int at, decimal open, decimal high, decimal low, decimal close) => new(days[at], high, low, close, 1000, open, close);
        SweepBar[] bars = [Bar(0, 50, 51, 49, 50), Bar(1, 51, 56, 50, 52), Bar(2, 52, 53, 50.25m, 50.5m), Bar(3, 53, 54, 52, 53)];
        var trade = new PaperTrade("M", days[0], 50m, 46m, null, null, null, 1, Planned: 51m, Target: 56m);

        Assert.Equal((51m, 50m), (TakeProfitPaper.RestStop(HeavyweightRule.Name, trade), TakeProfitPaper.RestStop(QualityRule.Name, trade)));

        var heavy = TakeProfitPaper.OfBook(HeavyweightRule.Name, trade, half: true, bars)?.AtItsTakeProfit();

        Assert.NotNull(heavy);
        Assert.Equal((days[2], true), (heavy.On, heavy.InTheDay));
        Assert.Null(TakeProfitPaper.OfBook(QualityRule.Name, trade, half: true, bars)?.AtItsTakeProfit());
    }
}
