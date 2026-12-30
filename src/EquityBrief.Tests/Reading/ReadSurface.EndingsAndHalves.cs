using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Paper;
using EquityBrief.Worker.Verdicts;
using Xunit;

namespace EquityBrief.Tests.Reading;

// How a trade ended is read into one of four kinds, a monthly book's own words among them; Tonight names the trades selling at
// the next open off the accounts its count reads; a holding a book sold half of says so wherever its take-profit stands; and a
// trade an account bought while it held the stock is in no revision's count.
public partial class ReadSurface
{
    // Every word a trade's ending carries, the kind it is and how many of each: 4 took profit, 4 stopped, 4 ran out of time and 7
    // another way, over the 19 endings below, a book's with and without the opening its row draws it under.
    // see: One function says which kind every trade's ending is and the kinds a page counts add up to the trades closed
    [Fact]
    public void EveryEndingIsOneOfFourKindsAndTheKindsAPageCountsAddUpToTheTradesClosed()
    {
        (string Ending, string Kind)[] endings =
        [
            (PaperAccount.ReachedTarget, TradeEndings.TookProfit), (PaperAccount.OpenedOverTarget, TradeEndings.TookProfit), (PaperAccount.TargetReached, TradeEndings.TookProfit),
            ("sold: " + RuleWording.TakeProfit.TookProfit, TradeEndings.TookProfit),
            (PaperAccount.UnderStop, TradeEndings.Stopped), (PaperAccount.UnderTrail, TradeEndings.Stopped), (PaperAccount.OpenedUnderStop, TradeEndings.Stopped),
            ("sold: " + RuleWording.TakeProfit.UnderItsStop, TradeEndings.Stopped),
            (PaperAccount.TimeLimit, TradeEndings.RanOut), (PaperAccount.TimeExit, TradeEndings.RanOut), (PaperAccount.TimeRanOut, TradeEndings.RanOut),
            ("sold: " + ImprovingRule.TimeLimit, TradeEndings.RanOut),
            ("sold: " + ImprovingRule.ScoreFell, TradeEndings.AnotherWay), ("sold: " + RuleWording.IndexFamilies.LeftTheIndex, TradeEndings.AnotherWay), ("sold: " + RuleWording.IndexFamilies.NoLongerTheLeader, TradeEndings.AnotherWay),
            ("sold: " + RuleWording.QualityFamily.NoLongerQualifies, TradeEndings.AnotherWay), ("sold: " + RuleWording.QualityFamily.OnAFiling, TradeEndings.AnotherWay), ("sold: " + RuleWording.QualityFamily.UnderItsAverage, TradeEndings.AnotherWay),
            ("closed above the 5-day average", TradeEndings.AnotherWay),
        ];

        Assert.All(endings, one => Assert.Equal(one.Kind, TradeEndings.Of(one.Ending)));

        string[] words = [.. endings.Select(one => one.Ending)];

        Assert.Equal([4, 4, 4, 7], TradeEndings.Kinds.Select(kind => TradeEndings.Count(words, kind)));
        Assert.Equal(words.Length, TradeEndings.Kinds.Sum(kind => TradeEndings.Count(words, kind)));
        Assert.Equal("4 took profit, 4 stopped, 4 ran out of time, 7 sold another way", TradeEndings.Words(words));
        Assert.Equal("1 took profit, 0 stopped, 0 ran out of time", TradeEndings.Words(["sold: " + RuleWording.TakeProfit.TookProfit]));

        // A book's trade sold at its take-profit and one sold at its stop, as its account's ending says them.
        var book = BoughtTrade("BK", new DateOnly(2026, 11, 4), new DateOnly(2026, 11, 9), 110m) with { BookHoldings = 20 };

        Assert.Equal(
            [TradeEndings.TookProfit, TradeEndings.Stopped],
            new[] { RuleWording.TakeProfit.TookProfit, RuleWording.TakeProfit.UnderItsStop }.Select(why => TradeEndings.Of(PaperAccount.Ended(book with { Outcome = why }, 0.1, [], (_, _) => null).Ending)));
    }

    // NEW1's exit fired on the night, on a close at or over its target, and HELD's, an earlier version's, under its stop: the line
    // names the two its count of selling trades reads. WAIT, an order waiting for its price, and WIN, sold on an earlier day, are
    // named by neither; the night after both have sold, none is.
    // see: Tonight names each trade selling at the next open off the account's own trades that its count of them reads
    [Fact]
    public void TonightNamesTheTradesSellingAtTheNextOpenOffTheAccountsItsCountReads()
    {
        PaperAccountSource[] sources = [.. RestartSources()];
        var drift = sources[0];

        sources[0] = drift with
        {
            Trades = [.. drift.Trades.Select(one => (one.Trade with { FiredOn = RestartNight, FiredWhy = PaperAccount.TargetReached }, one.Result))],
            Earlier = [.. drift.Earlier!.Select(one => one.Trade.Ticker == "HELD" ? (one.Trade with { FiredOn = RestartNight, FiredWhy = PaperAccount.UnderStop }, one.Result, one.Version) : one)],
        };

        var groups = TradeGroups.Of(sources, RestartNight, (_, _) => 110m, [], "GSPC");
        var who = SetupNames.WhoOf(DriftRule.Name, "S&P 500");

        Assert.Equal(
            [new SellingTradeView(DriftRule.Name, who, "HELD", new DateOnly(2026, 10, 28), PaperAccount.UnderStop), new SellingTradeView(DriftRule.Name, who, "NEW1", RestartNight, PaperAccount.TargetReached)],
            groups.SellingAtOpen);
        Assert.Equal(groups.System.Selling, groups.SellingAtOpen!.Count);
        Assert.Empty(RestartGroups().SellingAtOpen!);

        var glance = new MarkRenderer().Glance(new OneMinuteView(TheMarketLine(groups), [], null, RestartNight, groups), 0, [], "#/paper");

        Assert.Contains("data-ended=\"2\"", glance, StringComparison.Ordinal);
        Assert.Contains(
            $"1 reached its target and sells at tomorrow's open: <span data-selling-of=\"{WebUtility.HtmlEncode(who)}|NEW1|2026-11-04\">NEW1</span>. 1 hit its stop and sells at tomorrow's open: <span data-selling-of=\"{WebUtility.HtmlEncode(who)}|HELD|2026-10-28\">HELD</span>.",
            glance,
            StringComparison.Ordinal);
        Assert.DoesNotContain("None ended tonight", glance, StringComparison.Ordinal);

        // A stock two rules sell is named with each rule, so the count and the names agree.
        var both = groups with { SellingAtOpen = [groups.SellingAtOpen[0], groups.SellingAtOpen[0] with { Family = DipRule.Name, Who = SetupNames.WhoOf(DipRule.Name, "S&P 500") }] };
        var twice = WebUtility.HtmlDecode(Regex.Replace(new MarkRenderer().Glance(new OneMinuteView(TheMarketLine(both), [], null, RestartNight, both), 0, [], "#/paper"), "<[^>]+>", string.Empty));

        Assert.Contains($"HELD ({SetupNames.ShortOf(DriftRule.Name)}) and HELD ({SetupNames.ShortOf(DipRule.Name)})", twice, StringComparison.Ordinal);
    }

    static MarketLineView TheMarketLine(TradeGroupsView groups) =>
        new(true, 0.62, 0.5, 0, 0, 7, 0, groups.System.Open, Groups: groups);

    // The sweep holds each name Tonight gives as selling to its account: bought, or not recorded yet, passes; waiting, sold or held
    // by no account fails.
    // see: Tonight names each trade selling at the next open off the account's own trades that its count of them reads
    [Fact]
    public async Task TheSweepFailsANameTonightSaysSellsThatNoAccountHolds()
    {
        var night = new DateOnly(2026, 12, 15);
        var listed = new DateOnly(2026, 12, 1);
        var who = SetupNames.WhoOf(SetupFamilies.Pullback, "S&P 500");
        OrderStatus Of(string ticker, string kind) => new("GSPC", who, ticker, listed, kind);
        string Named(string ticker) => $"<span data-selling-of=\"{WebUtility.HtmlEncode(who)}|{ticker}|2026-12-01\">{ticker}</span>";
        var book = new OrderStatusBook(night, true, [Of("HLD", OrderStatus.Bought), Of("YET", OrderStatus.NotRecorded), Of("WTG", OrderStatus.Waiting), Of("SLD", OrderStatus.Sold)]);

        Assert.Empty(SiteSweep.SellingNotHeld(Named("HLD") + Named("YET"), book));

        string[] found = [.. SiteSweep.SellingNotHeld(Named("HLD") + Named("WTG") + Named("SLD") + Named("NON"), book)];

        Assert.Equal(3, found.Length);
        Assert.Contains("WTG of 2026-12-01", found[0], StringComparison.Ordinal);
        Assert.Contains("SLD of 2026-12-01", found[1], StringComparison.Ordinal);
        Assert.EndsWith("and no account holds it", found[2], StringComparison.Ordinal);

        // The sweep of a page that names no other state still reads them.
        Assert.Equal(found, await StatesFound("/screens/tonight", Named("HLD") + Named("WTG") + Named("SLD") + Named("NON"), book));
    }

    // What the sweep finds wrong with the states a page of the newest night draws.
    static async Task<string[]> StatesFound(string address, string html, OrderStatusBook book) =>
        [.. (await SiteSweep.CheckAsync(new SiteSweep.Drawn(address, "S&P 500", string.Empty, 200, html, TimeSpan.FromMilliseconds(10), true), new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal), _ => Task.FromResult<OrderStatusBook?>(book), away: false)).Found
            .Where(one => one.Kind == SiteSweepResult.States).Select(one => one.Words)];

    // A holding half sold at 157.10 on 3 Dec says so in its take-profit's place, read off its state's stored words or its worked
    // note alike, with the shares left beneath its shares; and the sweep fails the open holding a page draws without it.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    [Fact]
    public async Task AHalfSoldHoldingSaysSoWhereItsTakeProfitStandsAndTheSweepFailsAPageThatDoesNot()
    {
        const string Said = "half sold on 3 Dec at $157.10, no price on the rest";
        var listed = new DateOnly(2026, 11, 25);
        var who = SetupNames.WhoOf(QualityRule.Name, "S&P 500");
        var trade = new PaperTrade("HH", new DateOnly(2026, 11, 26), 140m, null, null, null, 0m, 0, 20, Listed: listed) { ExitStop = 140m, HalfSoldOn = new DateOnly(2026, 12, 3), HalfSale = 157.1m };
        var whole = trade with { HalfSoldOn = null, HalfSale = null, Target = 157.1m };

        Assert.Equal(Said, OrderStatuses.HalfTaken(OrderStatuses.HalfSoldNote(trade, 35)));
        Assert.Equal(Said, OrderStatuses.HalfTaken("bought on 26 Nov at $140.00" + OrderStatuses.HalfSoldOf(trade, 35)));
        Assert.Null(OrderStatuses.HalfTaken("bought on 26 Nov at $140.00"));
        Assert.Null(OrderStatuses.HalfTaken(null));
        Assert.Equal(("half sold, 18 left", (string?)null), (OrderStatuses.HalfLeft(trade, 35), OrderStatuses.HalfLeft(whole, 35)));

        string Key(string ticker) => WebUtility.HtmlEncode($"{who}|{ticker}|2026-11-25");
        string Row(string ticker, string words) => $"<tr data-state=\"bought\" data-key=\"{Key(ticker)}\"><td data-exits-of=\"{Key(ticker)}\">{words}</td></tr>";
        var book = new OrderStatusBook(new DateOnly(2026, 12, 15), true, [
            new OrderStatus("GSPC", who, "HH", listed, OrderStatus.Bought) { BoughtOn = listed.AddDays(1), Paid = 140m, Shares = 35, HalfSold = OrderStatuses.HalfSoldOf(trade, 35) },
            new OrderStatus("GSPC", who, "WW", listed, OrderStatus.Bought) { BoughtOn = listed.AddDays(1), Paid = 140m, Shares = 35, TakeProfit = 157.1m },
        ]);

        Assert.Empty(SiteSweep.HalvesUnsaid(Row("HH", Said) + Row("WW", "$157.10"), book));
        var unsaid = Assert.Single(SiteSweep.HalvesUnsaid(Row("HH", "sells by its rule") + Row("WW", "$157.10"), book));

        Assert.Contains("HH of 2026-11-25", unsaid, StringComparison.Ordinal);
        Assert.Contains(unsaid, await StatesFound("/screens/paper/accounts", Row("HH", "sells by its rule") + Row("WW", "$157.10"), book));

        // A trade its plan sold part of with a price still to sell the rest at is drawn with that price, which is nothing unsaid.
        var priced = new OrderStatusBook(new DateOnly(2026, 12, 15), true, [book.States[0] with { TakeProfit = 165m }]);

        Assert.Empty(SiteSweep.HalvesUnsaid(Row("HH", "$165.00"), priced));
    }

    // The S&P 400's quality rule chose M1 at 41 on 2 Oct, bought it at 40 on 5 Oct with its stop at 36 and its take-profit at 48,
    // and sold half at 48 on 8 Oct. Read as of 7 Oct it holds the whole; as of 9 Oct its half is sold, its stop is its buy and the
    // stop it was bought with is kept. Its rest sold at 44 on 12 Oct: its stored result, the mean of the halves at 0.2 and at
    // 44/41 - 40/41, reads back as 44. The sector heavyweights', both halves over the 41 they chose it at, reads back as 44 too.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    [Fact]
    public async Task AHalfSoldHoldingsRestIsReadBackAtItsCloseAndAnEarlierNightHoldsTheWhole()
    {
        using var store = await FrozenQualityStore();

        store.Execute("UPDATE quality_holding SET buy_close = '41', fill = '40', bought_on = '2026-10-05', stop = '36', take_profit = '48', half_sold_on = '2026-10-08' WHERE ticker = 'M1' AND index_code = 'MID';");

        async Task<PaperTrade> On(DateOnly night) =>
            (await PaperWork.SourcesAsync(new PaperReads(store.DatabaseFile), "MID", "S&P 400", false, night)).Accounts
                .Single(account => account is { Family: QualityRule.Name, Standing: PaperAccountView.Live })
                .Trades.Select(one => one.Trade).Single(trade => trade.Ticker == "M1");

        var before = await On(new DateOnly(2026, 10, 7));

        Assert.Equal(((DateOnly?)null, (decimal?)48m, (decimal?)36m), (before.HalfSoldOn, before.Target, before.ExitStop));

        var after = await On(new DateOnly(2026, 10, 9));

        Assert.Equal((new DateOnly(2026, 10, 8), (decimal?)48m, (decimal?)null), (after.HalfSoldOn!.Value, after.HalfSale, after.Target));
        Assert.Equal(((decimal?)36m, (decimal?)40m, (decimal?)null), (after.FirstStop, after.ExitStop, after.RestSale));

        store.Execute(string.Create(CultureInfo.InvariantCulture, $"UPDATE quality_holding SET ended_on = '2026-10-12', sale = '44', end_reason = '{RuleWording.TakeProfit.UnderItsStop}', result = {(0.2 + (4 / 41.0)) / 2:R} WHERE ticker = 'M1' AND index_code = 'MID';"));

        var sold = await On(new DateOnly(2026, 10, 13));

        Assert.Equal((new DateOnly(2026, 10, 12), 44m), (sold.Ended!.Value, Math.Round(sold.RestSale!.Value, 2)));

        // The heavyweights' holding through the one builder of every account.
        const string Rule = "the live S&P 400 heavyweights rule";
        var night = new DateOnly(2026, 10, 13);
        var row = new PaperRow(Rule, HeavyweightRule.Name, "HW", new DateOnly(2026, 10, 2), 1, 41m, null, new DateOnly(2026, 10, 12), ((8 / 41.0) + (4 / 41.0)) / 2, true, null, null, 40m, new DateOnly(2026, 10, 5), 40m, Target: 48m, Reason: RuleWording.TakeProfit.UnderItsStop, BookSize: 20)
        {
            ExitStop = 36m,
            HalfSoldOn = new DateOnly(2026, 10, 8),
        };
        var evaluator = (IndexHeavyweightCandidate)CandidateEvaluators.Find("heavyweight-400")!;
        var registered = new CandidateRow(1, Rule, evaluator.Name, CandidateFamily.Registered, null, new DateTimeOffset(2026, 9, 30, 12, 0, 0, TimeSpan.Zero), CandidateEvaluator.Write(Worker.Indices.IndexRules.Provisional(evaluator)));
        var heavy = PaperBooks.Accounts(false, "S&P 400", night, [registered], null, [row], [], [])
            .Where(account => account.Family == HeavyweightRule.Name)
            .SelectMany(account => account.Trades.Select(one => one.Trade))
            .First(trade => trade.Ticker == "HW");

        Assert.Equal(((decimal?)41m, 44m), (heavy.ExitStop, Math.Round(heavy.RestSale!.Value, 2)));
    }

    // The sector heavyweights' variant holds the half it has left at the close the book chose the stock at, 41, and not at its buy
    // of 40: a close of 40.50 sells it.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    [Fact]
    public void TheHeavyweightsVariantHoldsItsSecondHalfAtTheCloseTheBookChoseTheStockAt()
    {
        var trade = new PaperTrade("HW", new DateOnly(2026, 10, 5), 40m, null, null, null, 0m, 1, 20, Planned: 41m);

        Assert.Equal((41m, 40m), (TakeProfitPaper.RestStop(HeavyweightRule.Name, trade), TakeProfitPaper.RestStop(QualityRule.Name, trade)));
        Assert.Equal(40m, TakeProfitPaper.RestStop(HeavyweightRule.Name, trade with { Planned = null }));
    }

    // M1 filled at 48 on 5 Oct. The 4:30 pm check watched its order and read no quote for it, and read NN's under its price: the
    // night's order changes hold no disagreement over M1; where the check watched NN alone, M1's fill is one.
    // see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task AnOrderTheLastCheckReadNoQuoteForIsKeptOutOfTheNightsDisagreements(bool watched, int differs)
    {
        using var store = StatesStore();
        var who = SetupNames.WhoOf("breakout", "S&P 400");

        FillM1(store);

        if (watched)
        {
            store.Execute($"INSERT INTO fill_check (run_id, session_date, index_code, who, ticker, listed, price, low) VALUES ('fill-check-1', '{StatesDay}', 'MID', '{who}', 'M1', '{IndexNight}', '48', NULL);");
        }

        // A check that read another order's stock and found it above its price: the check ran, and says nothing of M1.
        store.Execute($"INSERT INTO fill_check (run_id, session_date, index_code, who, ticker, listed, price, low) VALUES ('fill-check-1', '{StatesDay}', 'MID', '{who}', 'NN', '{IndexNight}', '10', '11');");

        var summary = await new OrderChangesRun(EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.Root, new QuietPhone()).RunAsync(DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture), word: false, TextWriter.Null);

        Assert.Equal(differs, summary!.Of(OrderChanges.Differs).Count(change => change.Ticker == "M1"));
    }

    // A revision that sold three trades, the second bought while its account held the stock: what the running revision has done and
    // the verdict sums each count two, at the mean of the two, +$1.00 per $1 risked, where the second's -$8.80 would pull it to
    // -$2.27. The three an earlier revision sold are counted nowhere on the rule's history.
    // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    [Fact]
    public void ATradeBoughtWhileItsStockWasHeldIsInNoRevisionsCountAndNoRevisionsAverage()
    {
        var head = new PaperAccountView("list-improving", "improving", PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, new DateOnly(2026, 11, 16))
        {
            Revisions = [new RevisionView(1, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 13), null), new RevisionView(2, new DateOnly(2026, 11, 16), null, "Its stop sits two typical moves under")],
        };
        PaperBoughtView Sold(string ticker, double risks, bool leftOut, string? version) =>
            new("list-improving", "improving", ticker, null, new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 6), 10m, 9m, 12m, false, 63, new DateOnly(2026, 10, 20), null, new PaperEnded(12m, risks, 0.2, "took profit", 5, null), [], null, version) { Shares = 10, LeftOut = leftOut };
        PaperBoughtView[] Three(string? version) => [Sold("AA", 2, false, version), Sold("MO", -8.8, true, version), Sold("BB", 0, false, version)];
        var page = new PaperPageView([head], [], Three("Revision 2"), [], new PaperNotBought([]), [], null)
        {
            EarlierTraded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal) { ["list-improving"] = Three("Revision 1") },
        };
        var history = WebUtility.HtmlDecode(MarkRenderer.HistoryCard(page, head));

        Assert.StartsWith(
            "<tr><td class=\"r num\">2<span class=\"row-note\">and 1 more of a stock it held</span></td><td class=\"r num\">+$1.00 per $1 risked</td>",
            Regex.Match(history, "data-running-revision=\"2\">.*?<tbody>(?<row>.*?)</tbody>", RegexOptions.Singleline).Groups["row"].Value,
            StringComparison.Ordinal);
        Assert.Single(Regex.Matches(history, "\\$1\\.00 per \\$1 risked"));
        Assert.DoesNotContain("class=\"r num\"", Regex.Match(history, "<tr data-revision=\"1\".*?</tr>", RegexOptions.Singleline).Value, StringComparison.Ordinal);

        // The verdict sums over the same rule's register: its first revision bought MO, then MO again while it held it.
        const string Rule = "the live breakout rule";
        var night = new DateOnly(2026, 11, 20);
        CandidateRow Row(long id, int month, int day, string parameters) => new(id, Rule, "family-breakout", CandidateFamily.Registered, null, new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero), parameters);
        CandidateRow[] lineage = [Row(1, 10, 5, "{\"volumeMultiple\": 1.5}"), Row(2, 11, 2, "{\"volumeMultiple\": 2}")];
        DateOnly[] sessions = [.. Enumerable.Range(0, 60).Select(day => new DateOnly(2026, 10, 1).AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && day <= night)];
        (PaperTrade, double?) Trade(string ticker, int listed, int ended, decimal sale) =>
            (new PaperTrade(ticker, new DateOnly(2026, 10, listed).AddDays(1), 100m, 95m, new DateOnly(2026, 10, ended), sale, 0m, 1, Listed: new DateOnly(2026, 10, listed)), (double)((sale - 100m) / 5m));
        var source = PaperBooks.Started(
            new PaperAccountSource("list-breakout", BreakoutRule.Name, PaperAccountView.Live, "Live", Rule, null, false, [], null, Rule),
            [Trade("MO", 6, 20, 110m), Trade("MO", 8, 16, 56m), Trade("BBB", 7, 13, 100m)],
            lineage[^1],
            [],
            lineage);
        var settings = new AccountSettings(100_000m, 1m, 0.1m);
        decimal? Close(string ticker, DateOnly session) => 100m;
        var view = new PaperAccountView(source.Key, BreakoutRule.Name, PaperAccountView.Live, "Live", Rule, "within luck", null, "risks", [], PaperAccount.Walk(settings, [.. source.Trades.Select(one => one.Trade)], sessions, Close), source.Trades.Count, 0, null, source.VersionFrom);
        var first = VerdictRevisions.Counts(source, view, settings, sessions, night, Close)["Revision 1"];

        Assert.Equal((2, 2, 1.0), (first.Trades, first.Closed.Closed, first.Result!.Value));
    }

    // The Fundamentals family's last exit names the days its registration allows it, 126, and a book's buy says the 2 under the
    // close are typical daily moves.
    [Fact]
    public void TheFundamentalsPlanNamesItsOwnTimeLimitAndABooksBuyNamesItsUnit()
    {
        var parameters = CandidateEvaluator.Write(new Dictionary<string, double>(StringComparer.Ordinal)
        {
            [ImprovingCandidate.BuyParameter] = 7, [ImprovingCandidate.FlagParameter] = 1, [ImprovingCandidate.RiseParameter] = 1,
            [ImprovingCandidate.FasterParameter] = 1, [ImprovingCandidate.HoldParameter] = 6, [ImprovingCandidate.LimitParameter] = 126,
        });
        var row = new CandidateRow(1, "the live S&P 500 improving rule", new ImprovingCandidate("GSPC").Name, CandidateFamily.Registered, null, new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero), parameters);

        Assert.Equal("Otherwise it sells at the next open after a filing drops it below its hold score, or after 126 trading days.", RevisionScreen.PlanRows(ImprovingRule.Name, "GSPC", row).Limit);
        Assert.Equal("Otherwise it sells when a filing drops it below its hold score, or after 126 trading days.", RevisionScreen.PlanRows(ImprovingRule.Name, "GSPC", row, NextOpenSales.From.AddDays(-1)).Limit);
        Assert.EndsWith("If it opens more than 2 typical daily moves under the close, it buys nothing.", RevisionScreen.RangedBuy, StringComparison.Ordinal);
    }

    // A check of 15 Dec ran under the cap of 500 and one of 16 Dec under 1,500, and each says its own.
    // see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so
    [Fact]
    public void AShortCheckNamesTheCapItRanUnder()
    {
        Assert.Equal("It asked about 250 of the 300 stocks it watches, the day's 500 quotes spent", ReachChecks.ShortWords(new DateOnly(2026, 12, 15), 300, 250));
        Assert.Equal("It asked about 250 of the 300 stocks it watches, the day's 1,500 quotes spent", ReachChecks.ShortWords(new DateOnly(2026, 12, 16), 300, 250));
    }

    // A reading's name keeps its capitals where a sentence opens on another word.
    [Fact]
    public void AReadingNamedInTheMiddleOfASentenceKeepsItsCapitals()
    {
        var words = SinglePageApp.FindingsWords("ranked:vix_change:2");

        Assert.DoesNotContain("vix", words, StringComparison.Ordinal);
        Assert.Contains("VIX", words, StringComparison.Ordinal);
    }

    // A nought with a loss's sign and a doubled sign are a finding about a sign, under a heading of their own, and a name of the
    // code stays under its own.
    [Fact]
    public void TheSweepFilesAWrongSignUnderAHeadingOfItsOwn()
    {
        var groups = SiteSweepResult.GroupWords.ToDictionary(group => group.Kind, group => group.Heading, StringComparer.Ordinal);

        Assert.Equal(("A figure with a wrong sign", "A name from the code shown in place of words"), (groups[SiteSweepResult.Signs], groups[SiteSweepResult.Tokens]));
        Assert.Equal([SiteSweepResult.Signs, SiteSweepResult.Signs, SiteSweepResult.Tokens], new[] { "<td>-$0.00</td>", "<td>-+0.000</td>", "<td>NaN</td>" }.Select(html => SiteSweep.KindOf(Assert.Single(SiteSweep.Leftovers(html)))));
    }
}
