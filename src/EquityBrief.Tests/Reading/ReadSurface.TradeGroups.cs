using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Returns;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// 22.25: every count of trades names its group and comes from one function. The night after a constructed restart: a rule
// that first went live on 2 October and was registered again on 3 November, holding trades of both versions and one stock
// waiting on the open, beside a monthly book and a variant, whose trades are nobody's count.
// see: Every count of trades names its group and one function works the four groups
public partial class ReadSurface
{
    static readonly DateOnly RestartNight = new(2026, 11, 4);

    static PaperTrade BoughtTrade(string ticker, DateOnly bought, DateOnly? ended = null, decimal? sale = null, decimal? target = null, decimal? stop = null) =>
        new(ticker, bought, 100m, stop, ended, sale, null, 1, Target: target);

    static CandidateRow LiveRow(long id, string family, string evaluator, DateTimeOffset at, string candidate = "the live drift rule") =>
        new(id, candidate, evaluator, "registered", null, at);

    static IReadOnlyList<PaperAccountSource> RestartSources() =>
    [
        new PaperAccountSource(
            "list-drift",
            DriftRule.Name,
            PaperAccountView.Live,
            "Earnings drift",
            "the live drift rule",
            null,
            false,
            [
                (BoughtTrade("NEW1", new DateOnly(2026, 11, 4)), null),
            ],
            new DateOnly(2026, 11, 4),
            Earlier:
            [
                (BoughtTrade("WIN", new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 20), 120m, 120m, 95m), 2.0, "the version registered 2026-10-02"),
                (BoughtTrade("LOSS", new DateOnly(2026, 10, 6), new DateOnly(2026, 10, 21), 95m, 120m, 95m), -1.0, "the version registered 2026-10-02"),
                (BoughtTrade("HELD", new DateOnly(2026, 10, 28)), null, "the version registered 2026-10-23"),
            ],
            Unfilled: [("WAIT", RestartNight, PaperAccount.Waiting), ("GONE", RestartNight, "no open was stored")]),
        new PaperAccountSource(
            "book-quality",
            QualityRule.Name,
            PaperAccountView.Live,
            "Quality",
            "the live quality rule",
            null,
            true,
            [],
            new DateOnly(2026, 11, 1),
            Unfilled: [("BOOK1", RestartNight, PaperAccount.Waiting), ("BOOK2", RestartNight, PaperAccount.Waiting)]),
        new PaperAccountSource(
            "variant-drift",
            DriftRule.Name,
            PaperAccountView.Variant,
            "A version",
            "the drift rule at another setting",
            null,
            false,
            [(BoughtTrade("NOBODY", new DateOnly(2026, 11, 4)), null)],
            new DateOnly(2026, 11, 4)),
    ];

    static TradeGroupsView RestartGroups() =>
        TradeGroups.Of(
            RestartSources(),
            RestartNight,
            (_, _) => 110m,
            [
                LiveRow(1, DriftRule.Name, "drift", new DateTimeOffset(2026, 10, 2, 11, 0, 0, TimeSpan.Zero)),
                LiveRow(2, DriftRule.Name, "drift", new DateTimeOffset(2026, 11, 3, 5, 0, 0, TimeSpan.Zero)),
            ],
            "GSPC");

    [Fact]
    public void AfterARestartTheSystemsTradesThisVersionsAndTheEarlierVersionsAreCountedByHand()
    {
        var groups = RestartGroups();

        // Worked by hand: four bought under the rule across its versions, the variant's in no group. Open: NEW1 and HELD.
        // Closed: WIN at its target and LOSS at its stop. This version's: NEW1 alone, its restart reset the verdict's count.
        Assert.Equal(new DateOnly(2026, 10, 2), groups.FirstLive);
        Assert.Equal((4, 2, 2), (groups.System.Bought, groups.System.Open, groups.System.Closed));
        Assert.Equal((1, 1, 1), (groups.System.MadeMoney, groups.System.AtTarget, groups.System.AtStop));
        Assert.Equal((1, 1, 0), (groups.ThisVersion.Bought, groups.ThisVersion.Open, groups.ThisVersion.Closed));
        Assert.Equal((3, 1, 2), (groups.EarlierVersions.Bought, groups.EarlierVersions.Open, groups.EarlierVersions.Closed));

        // To buy: WAIT and the two the book's reshuffle chose, none of them open; GONE holds no fill for its own reason.
        Assert.Equal(3, groups.ToBuy);
        Assert.Equal(2, groups.ToBuyFromReshuffles);
        Assert.Equal(1, groups.NewPicks);

        // The mean over all four: +20%, -5%, and two open at a close of 110 on a buy of 100, +10% each; +8.75%.
        Assert.Equal(0.0875, groups.System.MeanReturn!.Value, 6);
    }

    // A night read after later fills stored: the trade bought at the session after the night was still to buy on it.
    [Fact]
    public void AnEarlierNightCountsATradeBoughtAfterItAsToBuy()
    {
        var groups = TradeGroups.Of(RestartSources(), new DateOnly(2026, 11, 3), (_, _) => 110m, [], "GSPC");

        Assert.Equal((3, 1), (groups.System.Bought, groups.System.Open));
        Assert.Equal((0, 0), (groups.ThisVersion.Bought, groups.ThisVersion.Open));
        Assert.Equal(4, groups.ToBuy);
    }

    // From the 19.4 correction of 2026-11-07 the line names no start of the accounts', each account's day standing on its tile.
    [Fact]
    public void PaperTradingsLineSaysWhatTheSystemBoughtAndWhatTheAccountsCount()
    {
        Assert.Equal(
            "The system has bought 4 trades since 2 Oct: 2 open, 1 reached their target, 1 hit their stop, +8.8% overall.",
            RestartGroups().SystemLine);
    }

    [Fact]
    public void TheStockAnEarlierVersionHoldsIsNamedWithThatVersionAndNoOtherIs()
    {
        var held = Assert.Single(TradeGroups.EarlierHoldings(RestartSources(), "HELD", RestartNight));

        Assert.Equal("the version registered 2026-10-23", held.Version);
        Assert.Equal(
            "An earlier version of Earnings drift still holds this stock, bought on 28 Oct 2026 under the version registered 2026-10-23. It counts among the system's trades and not toward this version's verdict.",
            held.Words("Earnings drift"));

        // One the earlier version sold, and one the current version holds, draw nothing.
        Assert.Empty(TradeGroups.EarlierHoldings(RestartSources(), "WIN", RestartNight));
        Assert.Empty(TradeGroups.EarlierHoldings(RestartSources(), "NEW1", RestartNight));
    }

    const string HomeAfterTheRestart = "<h2>Latest ideas: 1 stock to buy Thursday morning</h2><p>All versions since 2 Oct: 2 ideas bought and sold on paper, 1 made money.</p>";
    const string TonightAfterTheRestart = "<p>1 new pick to buy at tomorrow's open, all from the earnings drift.</p><p>2 trades are open on the S&P 500, 1 of them bought under the current rules since 3 Nov.</p><p>1 plan: 1 new, 0 waiting to buy, 0 bought today and 0 already held that met the rules again.</p>";
    const string PaperAfterTheRestart = "<p>This version's trades: 1 open and 0 have closed, the newest bought on 4 Nov.</p><p>The system has bought 4 trades since 2 Oct: 2 open, 1 reached their target, 1 hit their stop, +8.8% overall.</p><details><summary>Earlier versions: 3 trades a rule's earlier versions listed</summary></details>";

    [Fact]
    public void TheProofPassesEachPageDrawingItsGroupsCountAfterARestart()
    {
        var verdicts = CountsProof.Check(RestartGroups(), HomeAfterTheRestart, TonightAfterTheRestart, PaperAfterTheRestart);

        // From the 23.10 correction of 2026-11-13 two more, Home's and Tonight's orders still waiting, none after this restart;
        // from the operator's order of 2026-11-14 one fewer, Tonight's open line naming no same trades before this version.
        Assert.Equal(19, verdicts.Count);
        Assert.All(verdicts, verdict => Assert.Equal("pass", verdict.Verdict));
    }

    // A page counting the wrong group after a restart, each of the operator's findings of 2 November.
    [Theory]
    [InlineData("2 ideas bought", "0 ideas bought", "home", "Home's ideas bought and sold are the system's closed")]
    [InlineData(", 1 made money", ", 0 made money", "home", "Home's ideas that made money are the system's")]
    [InlineData("ideas: 1 stock", "ideas: 3 stock", "home", "Home's ideas to buy and picks watched are the new picks")]
    [InlineData("2 trades are open", "1 trades are open", "tonight", "Tonight's open trades are the system's")]
    [InlineData("1 of them bought", "2 of them bought", "tonight", "Tonight's open trades bought under the current rules are this version's")]
    [InlineData("1 new pick to", "3 new picks to", "tonight", "Tonight's new picks are those to buy less the reshuffle")]
    [InlineData("plan: 1 new", "plan: 3 new", "tonight", "Tonight's plans count the same new picks")]
    [InlineData("bought 4 trades", "bought 1 trades", "paper", "Paper trading's bought are the system's")]
    [InlineData(": 2 open,", ": 1 open,", "paper", "Paper trading's open are the system's")]
    [InlineData("1 reached", "0 reached", "paper", "Paper trading's reached target are the system's")]
    [InlineData("1 hit their", "0 hit their", "paper", "Paper trading's hit their stop are the system's")]
    [InlineData("trades: 1 open", "trades: 2 open", "paper", "Paper trading's open of this version are this version's")]
    [InlineData("versions: 3 trades", "versions: 0 trades", "paper", "Paper trading's fold counts the earlier versions'")]
    public void TheProofFailsAPageCountingAnotherGroupAfterARestart(string right, string wrong, string which, string rule)
    {
        var home = which == "home" ? HomeAfterTheRestart.Replace(right, wrong, StringComparison.Ordinal) : HomeAfterTheRestart;
        var tonight = which == "tonight" ? TonightAfterTheRestart.Replace(right, wrong, StringComparison.Ordinal) : TonightAfterTheRestart;
        var paper = which == "paper" ? PaperAfterTheRestart.Replace(right, wrong, StringComparison.Ordinal) : PaperAfterTheRestart;

        var failed = Assert.Single(CountsProof.Check(RestartGroups(), home, tonight, paper), verdict => verdict.Verdict != "pass");

        Assert.Equal(rule, failed.Rule);
    }

    [Fact]
    public void AnEarlierVersionsSplitThatDoesNotAddUpFailsAndAPageDrawingNoCountIsUnexamined()
    {
        var groups = RestartGroups();
        var broken = groups with { ThisVersion = groups.ThisVersion with { Bought = 2 } };

        Assert.Contains(CountsProof.Check(broken, HomeAfterTheRestart, TonightAfterTheRestart, PaperAfterTheRestart), verdict => verdict.Rule.StartsWith("The system's trades are", StringComparison.Ordinal) && verdict.Verdict == "fail");
        Assert.All(CountsProof.Check(groups, string.Empty, TonightAfterTheRestart, PaperAfterTheRestart).Where(verdict => verdict.Rule.StartsWith("Home", StringComparison.Ordinal)), verdict => Assert.Equal("unexamined", verdict.Verdict));
    }

    // A close at the target sells at the next open, which can fall back under it, and a trailing stop rises past the stop it
    // was bought with: each still counts by the exit that sold it, as its row says.
    [Fact]
    public void ATradesEndingIsTheExitThatSoldItAndNotWhereTheNextOpenLanded()
    {
        var outcome = BoughtTrade("BELOW", new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 20), 118m, 120m, 95m) with { Outcome = PaperAccount.ReachedTarget };
        var trailed = BoughtTrade("TRAIL", new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 20), 110m, null, 95m) with { Outcome = PaperAccount.UnderTrail };
        var timed = BoughtTrade("TIME", new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 20), 101m, 120m, 95m) with { Outcome = PaperAccount.TimeLimit };

        var count = TradeGroups.Count([(outcome, 1.0), (trailed, 0.5), (timed, 0.1)], RestartNight, (_, _) => null);

        Assert.Equal((1, 1, 3), (count.AtTarget, count.AtStop, count.Closed));

        var groups = RestartGroups() with { System = count };

        Assert.Contains("0 open, 1 reached their target, 1 hit their stop, 1 sold by their rules' other exits,", groups.SystemLine, StringComparison.Ordinal);
    }

    [Fact]
    public void AnIndexsTradeIsOpenOnceBoughtStaysHeldUntilSoldAndNamesWhichItIs()
    {
        var day = new DateOnly(2026, 11, 2);
        IndexTradeCell Cell(DateOnly? ended, double? result, string? notBought, string? why = null, decimal? sale = null) => new("X", null, DriftRule.Name, "Earnings drift", day, 100m, 90m, 120m, false, ended, result, null, null, notBought, why, sale);

        var waiting = Cell(null, null, EquityBrief.Core.Ledger.TradeFills.Waiting);
        var held = Cell(null, null, null);
        var selling = Cell(day, null, null, PaperAccount.TargetReached);
        var ended = Cell(day, 1.5, null, null, 121m);
        var refused = Cell(null, null, "no open was stored");

        Assert.Equal((false, true, false), (waiting.Open, waiting.ToBuy, waiting.Selling));
        Assert.Equal((true, false, false), (held.Open, held.ToBuy, held.Selling));
        Assert.Equal((true, false, true), (selling.Open, selling.ToBuy, selling.Selling));
        Assert.Equal((false, false, false), (ended.Open, ended.ToBuy, ended.Selling));
        Assert.Equal((false, false, false), (refused.Open, refused.ToBuy, refused.Selling));

        var drawn = new MarkRenderer().IndexTrades([waiting, selling, refused, ended], "S&P 400", day);

        Assert.Contains("to buy at tomorrow's open", drawn, StringComparison.Ordinal);
        Assert.Contains("<b>sells at tomorrow's open</b>: target reached", drawn, StringComparison.Ordinal);
        Assert.Contains("not bought: no open was stored", drawn, StringComparison.Ordinal);
        Assert.Contains(", sold at 121.00", drawn, StringComparison.Ordinal);
    }

    // The operator's ruling of 2026-11-03: the S&P 500's list as the others. A stored outcome and a fill with no sale is open, says
    // why it sells and is in no finished count; the night after the sale it has ended, with the sale's price.
    static PickRow FiredRow(string outcome, DateOnly? soldOn = null, decimal? sale = null, double? result = null) =>
        new(
            "FIRE", new DateOnly(2026, 10, 28), "swing", 100m, 95m, 110m, true, outcome, new DateOnly(2026, 11, 2), 10.0, 0.3, "Fire Co", 100m, new DateOnly(2026, 11, 2), 111m,
            Family: DriftRule.Name, FillResult: result, Fill: 101m, FilledOn: new DateOnly(2026, 10, 29), SoldOn: soldOn, Sale: sale);

    [Theory]
    [InlineData(ForwardReturnSeries.Win, PaperAccount.TargetReached, PickStatus.Target)]
    [InlineData(ForwardReturnSeries.Loss, PaperAccount.UnderStop, PickStatus.Stopped)]
    [InlineData(ForwardReturnSeries.Unresolved, PaperAccount.TimeRanOut, PickStatus.Time)]
    public void TheSAndP500sTradeIsOpenUntilTheNextOpenSellsItAndThenEndedWithTheSale(string outcome, string why, string ended)
    {
        var night = new DateOnly(2026, 11, 2);
        var firing = Assert.Single(PicksScreen.Cells([FiredRow(outcome)], night));

        Assert.Equal((PickStatus.Open, why, night, (DateOnly?)null), (firing.Status, firing.FiredWords, firing.FiredOn, firing.EndedOn));

        var summary = PicksScreen.Summary([firing]);

        Assert.Equal((1, 0, 1), (summary.Open, summary.Finished, summary.Selling));
        Assert.Contains("1 of them sells at tomorrow's open", new MarkRenderer().PicksCounts(summary).Replace("&#39;", "'", StringComparison.Ordinal), StringComparison.Ordinal);

        var sale = new DateOnly(2026, 11, 3);
        var sold = Assert.Single(PicksScreen.Cells([FiredRow(outcome, sale, 109.5m, 1.5)], sale));

        Assert.Equal((ended, (string?)null, night, sale, (decimal?)109.5m), (sold.Status, sold.FiredWords, sold.EndedOn, sold.SoldOn, sold.Sale));

        // An earlier night drawn after the sale still reads it as it stood.
        Assert.Equal(PickStatus.Open, Assert.Single(PicksScreen.Cells([FiredRow(outcome, sale, 109.5m, 1.5)], night)).Status);
    }

    [Fact]
    public void WhyAnExitFiredIsReadOffItsClose()
    {
        Assert.Equal(PaperAccount.TargetReached, PaperAccount.WhyFired(121m, 120m, 90m, null, 3, 60));
        Assert.Equal(PaperAccount.UnderStop, PaperAccount.WhyFired(89m, 120m, 90m, null, 3, 60));
        Assert.Equal(PaperAccount.TimeRanOut, PaperAccount.WhyFired(100m, 120m, 90m, null, 60, 60));
        Assert.Equal(PaperAccount.UnderTrail, PaperAccount.WhyFired(100m, null, 90m, 5m, 3, 60));
    }

    [Fact]
    public void TheOneFunctionCountsAFiredTradeOpenAndSellingUntilItsSale()
    {
        var night = new DateOnly(2026, 11, 2);
        var firing = BoughtTrade("FIRE", new DateOnly(2026, 10, 29), null, null, 120m, 90m) with { FiredOn = night, FiredWhy = PaperAccount.TargetReached };
        var sold = firing with { Ended = night, Sale = 121m };
        var later = firing with { FiredOn = night.AddDays(1) };

        var count = TradeGroups.Count([(firing, null), (sold, 2.0), (later, null)], night, (_, _) => 100m);

        Assert.Equal((2, 1, 1), (count.Open, count.Closed, count.Selling));
    }

    [Fact]
    public void TheProofHoldsEachPagesSellingCountToTheFunction()
    {
        var groups = RestartGroups() with { System = RestartGroups().System with { Selling = 1 } };
        var tonight = TonightAfterTheRestart.Replace("since 3 Nov.", "since 3 Nov. 1 sells at tomorrow's open.", StringComparison.Ordinal);
        var paper = PaperAfterTheRestart.Replace(": 2 open,", ": 2 open, 1 of them sells at tomorrow's open,", StringComparison.Ordinal);

        Assert.All(CountsProof.Check(groups, HomeAfterTheRestart, tonight, paper), verdict => Assert.Equal("pass", verdict.Verdict));
        Assert.Equal(2, CountsProof.Check(groups, HomeAfterTheRestart, TonightAfterTheRestart, PaperAfterTheRestart).Count(verdict => verdict.Verdict == "fail"));
    }

    // The operator's amendment of 22.17: the copy's fold, each row its stock, family, "an earlier version", the day and its end, no version.
    [Fact]
    public void TheReadOnlyCopysFoldDrawsEveryEarlierTradeAndNoVersion()
    {
        const string Version = "the live quality rule at a score of 7 in 9, code f6b52da6e0c6";
        var row = new PaperBoughtView("k", QualityRule.Name, "AUB", "Atlantic Union", new DateOnly(2026, 10, 23), new DateOnly(2026, 10, 26), 40.06m, null, null, false, null, null, null, null, [], null, Version);
        var page = new PaperPageView([], [], [], [row], new PaperNotBought([]), [], null);

        var copy = new MarkRenderer { Copying = true }.PaperBought(page, new PaperLink("500", null, false, null, null, null));
        var read = new MarkRenderer().PaperBought(page, new PaperLink("500", null, false, null, null, null));

        Assert.Contains("<td>an earlier version</td>", copy, StringComparison.Ordinal);
        Assert.Contains("data-ticker=\"AUB\"", copy, StringComparison.Ordinal);
        Assert.DoesNotContain("f6b52da6e0c6", copy, StringComparison.Ordinal);
        Assert.DoesNotContain("data-version", copy, StringComparison.Ordinal);
        Assert.Contains("f6b52da6e0c6", read, StringComparison.Ordinal);

        // The upload's leak check reads the fold with the rest of the page: this copy passes it and the operator's own is refused.
        var needles = EquityBrief.Web.Cloudflare.SiteCopy.MethodNeedles([Version], [Version]);

        Assert.Empty(EquityBrief.Web.Cloudflare.SiteCopy.Leaks("screens/paper.html", copy, needles));
        Assert.NotEmpty(EquityBrief.Web.Cloudflare.SiteCopy.Leaks("screens/paper.html", read, needles));
    }

    // The 22.25 correction of 2026-11-11, on the operator's answer that the same trades before a version are a group of their
    // own: the drift registered again on 3 November, its replay reproducing its trades from 30 October, SAME1 open and SAME2
    // sold at its stop listed in between.
    static IReadOnlyList<PaperAccountSource> SameSources() =>
    [
        RestartSources()[0] with
        {
            Same =
            [
                (BoughtTrade("SAME1", new DateOnly(2026, 10, 31)), null),
                (BoughtTrade("SAME2", new DateOnly(2026, 10, 31), new DateOnly(2026, 11, 3), 95m, 120m, 95m), -1.0),
            ],
            SameSince = new DateOnly(2026, 10, 30),
        },
        .. RestartSources().Skip(1),
    ];

    static TradeGroupsView SameGroups() =>
        TradeGroups.Of(
            SameSources(),
            RestartNight,
            (_, _) => 110m,
            [
                LiveRow(1, DriftRule.Name, "drift", new DateTimeOffset(2026, 10, 2, 11, 0, 0, TimeSpan.Zero)),
                LiveRow(2, DriftRule.Name, "drift", new DateTimeOffset(2026, 11, 3, 5, 0, 0, TimeSpan.Zero)),
            ],
            "GSPC");

    const string HomeWithTheSame = "<h2>Latest ideas: 1 stock to buy Thursday morning</h2><p>All versions since 2 Oct: 3 ideas bought and sold on paper, 1 made money.</p>";

    static string TonightWithTheSame(TradeGroupsView groups) =>
        $"<p>1 new pick to buy at Thursday's open, all from the earnings drift.</p><p>{groups.OpenLine("S&P 500")} None ended tonight.</p><p>1 plan: 1 new, 0 waiting to buy, 0 bought today and 0 already held that met the rules again.</p>";

    static string PaperWithTheSame(TradeGroupsView groups) =>
        $"<p>This version's trades: 1 open and 0 have closed, the newest bought on 4 Nov.</p><p>{groups.SystemLine} {groups.SameLine}</p><details><summary>Earlier versions: 3 trades a rule's earlier versions listed</summary></details>";

    [Fact]
    public void TheSameTradesBeforeAVersionAreAGroupOfTheirOwnAndTheSystemsAreTheOtherThreeAdded()
    {
        var groups = SameGroups();

        // Worked by hand: this version's NEW1; the same trades SAME1, open, and SAME2, at its stop; the earlier versions' WIN at
        // its target, LOSS at its stop and HELD, open. The system's are the six: three open, three closed, WIN alone making
        // money, one at its target and two at their stops, the mean of +20%, -5%, -5% and three open at +10% being +6.67%.
        Assert.Equal((1, 1, 0), (groups.ThisVersion.Bought, groups.ThisVersion.Open, groups.ThisVersion.Closed));
        Assert.Equal((2, 1, 1, 1), (groups.SameTrades.Bought, groups.SameTrades.Open, groups.SameTrades.Closed, groups.SameTrades.AtStop));
        Assert.Equal((3, 1, 2), (groups.EarlierVersions.Bought, groups.EarlierVersions.Open, groups.EarlierVersions.Closed));
        Assert.Equal((6, 3, 3), (groups.System.Bought, groups.System.Open, groups.System.Closed));
        Assert.Equal((1, 1, 2), (groups.System.MadeMoney, groups.System.AtTarget, groups.System.AtStop));
        Assert.Equal(0.066667, groups.System.MeanReturn!.Value, 6);

        // From the operator's order of 2026-11-14 Tonight's line, worked by hand: the system's three open on the index, this
        // version's NEW1 among them, since 1 Nov, the earlier of the two live accounts' starts, the drift's 4 Nov and the
        // quality book's 1 Nov.
        Assert.Equal("3 trades are open on the S&P 500, 1 of them bought under the current rules since 1 Nov.", groups.OpenLine("S&P 500"));
        Assert.Equal("2 of them are the same trades before this version, kept apart under each account below and in none of its figures.", groups.SameLine);

        // A night with no such trade draws no same line, and its open line counts NEW1 and HELD.
        Assert.Equal("2 trades are open on the S&P 500, 1 of them bought under the current rules since 1 Nov.", RestartGroups().OpenLine("S&P 500"));
        Assert.Empty(RestartGroups().SameLine);
    }

    [Fact]
    public void PaperTradingNamesTheSameTradesBeneathWhatTheSystemBought()
    {
        var groups = SameGroups();
        var page = new PaperPageView([], [], [], [], new PaperNotBought([]), [], null, Groups: groups);
        var drawn = new MarkRenderer().PaperBought(page, new PaperLink("500", null, false, null, null, null)).Replace("&#39;", "'", StringComparison.Ordinal);

        Assert.Contains("data-same-trades=\"2\">The system has bought 6 trades since 2 Oct: 3 open, 1 reached their target, 2 hit their stop, +6.7% overall. 2 of them are the same trades before this version, kept apart under each account below and in none of its figures. <a href=", drawn, StringComparison.Ordinal);
    }

    [Fact]
    public void TheProofHoldsTheSameTradesToTheirGroupAndTheSystemsToTheFourAdded()
    {
        var groups = SameGroups();
        var verdicts = CountsProof.Check(groups, HomeWithTheSame, TonightWithTheSame(groups), PaperWithTheSame(groups));

        Assert.All(verdicts, verdict => Assert.Equal("pass", verdict.Verdict));

        // A page naming another count for the group, or none where the group holds some.
        Assert.Equal(
            "Tonight's open trades bought under the current rules are this version's",
            Assert.Single(CountsProof.Check(groups, HomeWithTheSame, TonightWithTheSame(groups).Replace("1 of them bought", "2 of them bought", StringComparison.Ordinal), PaperWithTheSame(groups)), verdict => verdict.Verdict != "pass").Rule);
        Assert.Equal(
            "Paper trading's same trades before this version are that group's",
            Assert.Single(CountsProof.Check(groups, HomeWithTheSame, TonightWithTheSame(groups), PaperWithTheSame(groups).Replace(groups.SameLine, string.Empty, StringComparison.Ordinal)), verdict => verdict.Verdict != "pass").Rule);

        // The system's six are this version's one, the same two and the earlier three: a split leaving the same out fails.
        var left = groups with { SameTrades = new TradeCountView(0, 0, 0, 0, 0, 0, null) };

        Assert.Contains(CountsProof.Check(left, HomeWithTheSame, TonightWithTheSame(left), PaperWithTheSame(left)), verdict => verdict.Rule.StartsWith("The system's trades are", StringComparison.Ordinal) && verdict.Verdict == "fail");
    }

    // A drift account walked over five trades buys HELD alone: CASH1 and CASH2 open and SHUT closed want free cash, and NOSIZE's
    // plan sizes no shares, so every page's count holds HELD and the line names the other four apart.
    [Fact]
    public void PaperTradingsLineOfThisVersionCountsWhatTheAccountsBoughtAndSaysHowManyPicksTheyNeverBoughtAndWhy()
    {
        var night = new DateOnly(2026, 11, 6);
        PaperTrade Trade(string ticker, DateOnly bought, DateOnly? ended = null) => new(ticker, bought, 100m, 95m, ended, ended is null ? null : 104m, 0m, 1, Listed: bought.AddDays(-1), Target: 110m, Cap: 60);

        var held = Trade("HELD", new DateOnly(2026, 11, 4));
        var cash1 = Trade("CASH1", new DateOnly(2026, 11, 5));
        var cash2 = Trade("CASH2", night);
        var unsized = Trade("NOSIZE", night);
        var shut = Trade("SHUT", new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 5));
        var drift = new PaperAccountSource("list-drift", DriftRule.Name, PaperAccountView.Live, "Live", "the live drift rule", null, false, [(shut, 0.8), (held, null), (cash1, null), (cash2, null), (unsized, null)], new DateOnly(2026, 11, 3));
        var walk = new PaperWalk([(night, 100_000m)], [new PaperTaken(shut, 0, PaperAccount.UnderTheCash), new PaperTaken(held, 10, null), new PaperTaken(cash1, 0, PaperAccount.UnderTheCash), new PaperTaken(cash2, 0, PaperAccount.UnderTheCash), new PaperTaken(unsized, 0, PaperAccount.NotSized)], 1, 4, 1, 0.0, 0.0, null, null, night, [(night, 0.0)]);
        var view = new PaperAccountView("list-drift", DriftRule.Name, PaperAccountView.Live, "Live", "the live drift rule", "within luck", null, "risks", [], walk, 5, 1, null, new DateOnly(2026, 11, 3));
        var took = new OrderStatusBook(night, true, [.. walk.Trades.Where(one => one.Skipped is not null).Select(one => new OrderStatus("GSPC", "Earnings drift", one.Trade.Ticker, one.Trade.ListedOn, OrderStatus.NotBought) { Family = DriftRule.Name, Untaken = one.Skipped })]);
        PaperAccountSource[] sources = [.. PaperBooks.WithUntaken([drift], [view], took)];
        var groups = TradeGroups.Of(sources, night, (_, _) => 100m, [], "GSPC");
        var built = PaperScreen.Page(sources, [view], night, [night], (_, _) => 100m, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, null, DriftRule.Name, "SPY", _ => null) with { Groups = groups };

        // Worked by hand: the account bought HELD alone, so one is open and none closed in every group, and the four it never bought
        // are named apart with no return.
        Assert.Equal((1, 0), (groups.ThisVersion.Open, groups.ThisVersion.Closed));
        Assert.Equal((1, 1, 0.0), (groups.System.Bought, groups.System.Open, groups.System.MeanReturn));
        Assert.Single(built.Open);
        Assert.Equal(["CASH1", "CASH2", "NOSIZE", "SHUT"], built.NotTaken["list-drift"].Select(trade => trade.Ticker).Order(StringComparer.Ordinal));
        Assert.Equal(
            "This version's trades: 1 open and 0 have closed, the newest bought on 4 Nov. Beside them, 4 picks its accounts never bought, 3 for want of free cash and 1 as its plan sized no shares.",
            MarkRenderer.PaperBoughtSaid(built));

        // An account short of cash alone, and the proof reading the line's count.
        var short8 = built with { Skipped = [.. Enumerable.Repeat((PaperAccount.UnderTheCash, true), 8)], Groups = groups with { ThisVersion = groups.ThisVersion with { Open = 33, Closed = 3 } } };

        Assert.Equal("This version's trades: 33 open and 3 have closed, the newest bought on 4 Nov. Beside them, 8 picks its accounts never bought, for want of free cash.", MarkRenderer.PaperBoughtSaid(short8));
        Assert.Equal(
            "pass",
            CountsProof.Check(groups, string.Empty, string.Empty, $"<p>{MarkRenderer.PaperBoughtSaid(built)}</p>").Single(verdict => verdict.Rule == "Paper trading's open of this version are this version's").Verdict);
    }

    // The 22.25 correction of 2026-11-11: since the 22.16 correction of 2026-11-09 Home's heading counts the ideas to buy and
    // names the picks watched apart, as ruled, and the proof read the heading alone as every new pick, so a night of seven
    // ideas and one watched pick read failing against the function's eight. The page is drawn by Home's own heading and its
    // own line of the picks watched.
    [Fact]
    public void TheProofHoldsHomesIdeasAndWatchedPicksTogetherToTheNewPicks()
    {
        var watched = new HomeIdea(DriftRule.Name, "WTCH", "Watched Co", "A drift.", 100m, 95m, 110m, false, null);
        var home = $"<h2>Latest ideas: 0 stocks to buy Thursday morning</h2>{SinglePageApp.WatchingLine([watched], Universes.Of("500"))}<p>All versions since 2 Oct: 2 ideas bought and sold on paper, 1 made money.</p>";
        var rule = "Home's ideas to buy and picks watched are the new picks";

        Assert.Equal("pass", CountsProof.Check(RestartGroups(), home, TonightAfterTheRestart, PaperAfterTheRestart).Single(verdict => verdict.Rule == rule).Verdict);
        Assert.Equal("pass", CountsProof.Check(RestartGroups(), HomeAfterTheRestart, TonightAfterTheRestart, PaperAfterTheRestart).Single(verdict => verdict.Rule == rule).Verdict);

        // An idea and the watched pick on a night of one new pick is one too many.
        Assert.Equal("fail", CountsProof.Check(RestartGroups(), home.Replace("ideas: 0 stocks", "ideas: 1 stock", StringComparison.Ordinal), TonightAfterTheRestart, PaperAfterTheRestart).Single(verdict => verdict.Rule == rule).Verdict);
    }

    [Fact]
    public void PastPicksSaysHowManyOfTheSystemsOpenTradesItsTableHolds()
    {
        Assert.Equal("Of the system's trades, 2 are open: 1 in this table and 1 under the other setups.", RestartGroups().OpenHere(1, "this table"));
    }

    // The 22.25 correction of 2026-11-11, on the operator's answer: on the S&P 600 Past picks said 26 in this table where the
    // function counted 28, each live rule's account holding the trades its own list bought where the table draws the index's
    // page list, which skips a stock another trade holds: SMP, bought by the drift's list on 3 Nov while the breakout's SMP from
    // 30 Oct held it on the page's list. The line names those trades and the proof holds the table and them to the function.
    [Fact]
    public void PastPicksNamesTheTradesARulesOwnListBoughtWhileTheTablesListHeldTheStock()
    {
        var night = new DateOnly(2026, 11, 6);
        IndexTradeCell Row(string ticker, string family, DateOnly listed) => new(ticker, null, family, family, listed, 100m, 95m, 110m, false, null, null, null, null);
        PaperTrade Held(string ticker, DateOnly listed, DateOnly? ended = null) => new(ticker, listed.AddDays(1), 100m, 95m, ended, ended is null ? null : 104m, null, 1, Listed: listed);

        PaperAccountSource Account(string family, params PaperTrade[] trades) =>
            new($"list-{family}", family, PaperAccountView.Live, "Live", $"the live {family} rule", null, false, [.. trades.Select(trade => (trade, (double?)null))], new DateOnly(2026, 10, 1));

        var table = new[] { Row("SMP", BreakoutRule.Name, new DateOnly(2026, 10, 29)), Row("ROW", DriftRule.Name, new DateOnly(2026, 11, 2)) };
        var sources = new[]
        {
            Account(BreakoutRule.Name, Held("SMP", new DateOnly(2026, 10, 29))),
            Account(DriftRule.Name, Held("SMP", new DateOnly(2026, 11, 2)), Held("ROW", new DateOnly(2026, 11, 2)), Held("SHUT", new DateOnly(2026, 10, 20), new DateOnly(2026, 11, 4)), Held("LATER", night)),
            Account(QualityRule.Name, Held("BOOK", new DateOnly(2026, 11, 2))),
        };

        // Worked by hand: the drift's SMP alone, open and drawn by no row. ROW and the breakout's SMP have rows, SHUT ended,
        // LATER is bought after the night and the quality book's holding is not of the table's setups.
        Assert.Equal(1, PicksScreen.Unrowed(sources, table, PicksScreen.Tabled(Universes.Small), night));
        Assert.Equal(0, PicksScreen.Unrowed(sources, [.. table, Row("SMP", DriftRule.Name, new DateOnly(2026, 11, 2))], PicksScreen.Tabled(Universes.Small), night));

        var groups = RestartGroups() with { System = RestartGroups().System with { Open = 49 } };

        Assert.Equal(
            "Of the system's trades, 49 are open: 26 in this table, 2 more of its setups' bought by their rules' own lists while this table's list held the stock, and 21 under the other setups.",
            groups.OpenHere(26, "this table", 2));
        Assert.Equal("Of the system's trades, 49 are open: 26 in this table and 23 under the other setups.", groups.OpenHere(26, "this table"));

        // The proof holds the table's 26 and the 2 together to the function's 28, and the table alone fails.
        var count = new TradeCountView(40, 28, 12, 0, 0, 0, null);

        Assert.Equal("pass", CountsProof.CheckPicks(count, 0, $"<p>{groups.OpenHere(26, "this table", 2)}</p>").Single(verdict => verdict.Rule == "Past picks' open are the system's of its setups").Verdict);
        Assert.Contains(CountsProof.CheckPicks(count, 0, $"<p>{groups.OpenHere(26, "this table")}</p>"), verdict => verdict.Rule == "Past picks' open are the system's of its setups" && verdict.Verdict == "fail");
    }

    // The 22.25 correction of 2026-11-11, the mirror of the trades no row draws: on the S&P 400 on 5 Nov the page list skipped
    // FCN, held by the breakout since 2 Nov, and took TOST as its fifth, while the live drift rule's own list bought FCN and
    // stopped before TOST, so the table held a trade in none of the system's trades and the proof read 47 against 46.
    [Fact]
    public void PastPicksNamesTheTradesItsIndexsListBoughtInPlaceOfAStockAnotherSetupHeld()
    {
        var night = new DateOnly(2026, 11, 6);
        var listed = new DateOnly(2026, 11, 5);
        IndexTradeCell Row(string ticker, string family, DateOnly on) => new(ticker, null, family, family, on, 100m, 95m, 110m, false, null, null, null, null);
        PaperTrade Held(string ticker, DateOnly on) => new(ticker, on.AddDays(1), 100m, 95m, null, null, null, 1, Listed: on);

        var table = new[] { Row("HL", DriftRule.Name, listed), Row("TOST", DriftRule.Name, listed), Row("FCN", BreakoutRule.Name, new DateOnly(2026, 11, 2)), Row("OLD", DriftRule.Name, new DateOnly(2026, 9, 1)) };
        var sources = new[]
        {
            new PaperAccountSource("list-drift", DriftRule.Name, PaperAccountView.Live, "Live", "the live drift rule", null, false, [(Held("HL", listed), null), (Held("FCN", listed), null)], new DateOnly(2026, 10, 1)),
            new PaperAccountSource("list-breakout", BreakoutRule.Name, PaperAccountView.Live, "Live", "the live breakout rule", null, false, [(Held("FCN", new DateOnly(2026, 11, 2)), null)], new DateOnly(2026, 10, 1)),
        };
        var firstLive = new Dictionary<string, DateOnly?>(StringComparer.Ordinal) { [DriftRule.Name] = new DateOnly(2026, 10, 1), [BreakoutRule.Name] = new DateOnly(2026, 10, 1) };

        // Worked by hand: TOST alone is the list's own. HL and the breakout's FCN are the accounts', OLD came before the drift
        // went live, and the drift's FCN is the one trade drawn by no row.
        Assert.Equal(1, PicksScreen.ListOwn(sources, table, PicksScreen.Tabled(Universes.Mid), firstLive));
        Assert.Equal(1, PicksScreen.Unrowed(sources, table, PicksScreen.Tabled(Universes.Mid), night));

        // The page's line: of its four open rows OLD before the drift went live and TOST the list's own, so 2 in this table and
        // the drift's FCN more, the function's 3, which the proof holds.
        var groups = RestartGroups() with { System = new TradeCountView(5, 5, 0, 0, 0, 0, null) };
        var page = System.Net.WebUtility.HtmlDecode(new SinglePageApp().IndexPicksRegion(new MarkRenderer(), night, Universes.Mid, string.Empty, table, [], null, null, null, groups, firstLive, 1, 1));

        Assert.Contains("Of the system's trades, 5 are open: 2 in this table, 1 more of its setups' bought by their rules' own lists while this table's list held the stock, and 2 under the other setups. The table's other 1 open came before their setups went live. The table's other 1 open was bought by the index's list in place of a stock another setup's trade held, which the setup's live rule bought instead, and is in none of the system's trades.", page, StringComparison.Ordinal);
        Assert.Equal("pass", CountsProof.CheckPicks(new TradeCountView(3, 3, 0, 0, 0, 0, null), 0, page).Single(verdict => verdict.Rule == "Past picks' open are the system's of its setups").Verdict);
    }

    // The 22.25 correction of 2026-11-11, from phase 22's second sign-off review (G1): the approved change to the S&P 500's
    // Quality rule reworded its live rule at 21:43Z on 2026-11-10, and its earlier live rule's eleven trades fell out of every
    // group, the system's 135 reading 132. Here the book is reworded the same way: the earlier words, first registered on
    // 25 Oct, hold BEFORE, chosen on 23 Oct before the family went live, AFTER, chosen on 2 Nov, and SHUT, sold, and DUP,
    // chosen on 10 Nov by both words; the new words, registered on 10 Nov, hold DUP and NEW.
    [Fact]
    public void ABookRewordedByAnApprovedChangeKeepsItsEarlierWordsTradesAmongTheEarlierVersions()
    {
        const string Before = "the live S&P 500 quality rule at a score of 7 in 9";
        const string After = "the live S&P 500 quality rule at a score of 7 in 9, its list ordered by the learned score";
        var night = new DateOnly(2026, 11, 12);
        CandidateRow[] register =
        [
            new(1, Before, "quality-500", "registered", null, new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero)),
            new(2, Before, "quality-500", "retired", Before, new DateTimeOffset(2026, 11, 10, 21, 43, 50, TimeSpan.Zero)),
            new(3, After, "quality-500", "registered", null, new DateTimeOffset(2026, 11, 10, 21, 43, 50, TimeSpan.Zero)),
        ];
        PaperRow Held(string words, string ticker, DateOnly chosen, DateOnly? ended = null, double? result = null) =>
            new(words, QualityRule.Name, ticker, chosen, 1, 100m, null, ended, result, true, null, null, Fill: 100m, FilledOn: chosen.AddDays(1));
        PaperRow[] rows =
        [
            Held(Before, "BEFORE", new DateOnly(2026, 10, 23)),
            Held(Before, "AFTER", new DateOnly(2026, 11, 2)),
            Held(Before, "SHUT", new DateOnly(2026, 10, 23), new DateOnly(2026, 11, 5), 0.04),
            Held(Before, "DUP", new DateOnly(2026, 11, 10)),
            Held(After, "DUP", new DateOnly(2026, 11, 10)),
            Held(After, "NEW", new DateOnly(2026, 11, 11)),
        ];

        var sources = PaperBooks.Accounts(true, "S&P 500", night, register, null, rows, [], []);
        var head = sources.Single(account => account.Family == QualityRule.Name && account.Standing == PaperAccountView.Live);
        var groups = TradeGroups.Of(sources, night, (_, _) => 110m, register, "GSPC", QualityRule.Name);

        // Worked by hand: this version's DUP and NEW, listed from 10 Nov under the new words, both open; the same none, no
        // replay carrying the record back; the earlier versions' BEFORE and AFTER open and SHUT sold, the earlier words' DUP
        // counted once under the new words. The system's five, four open and one closed.
        Assert.Equal(["DUP", "NEW"], head.Trades.Select(one => one.Trade.Ticker).Order(StringComparer.Ordinal));
        Assert.Equal((2, 2), (groups.ThisVersion.Bought, groups.ThisVersion.Open));
        Assert.Equal(0, groups.SameTrades.Bought);
        Assert.Equal((3, 2, 1), (groups.EarlierVersions.Bought, groups.EarlierVersions.Open, groups.EarlierVersions.Closed));
        Assert.Equal((5, 4, 1), (groups.System.Bought, groups.System.Open, groups.System.Closed));

        // Each named by the version that listed it: BEFORE and SHUT before the family's first registration, AFTER by the
        // earlier words' registration of 25 Oct; and the stock's page naming the earlier version that holds it.
        Assert.Equal(
            [("AFTER", "Revision 1"), ("BEFORE", PaperBooks.BeforeRegistration), ("SHUT", PaperBooks.BeforeRegistration)],
            (head.Earlier ?? []).Select(one => (one.Trade.Ticker, one.Version)).OrderBy(one => one.Ticker, StringComparer.Ordinal));
        Assert.Equal(PaperBooks.BeforeRegistration, Assert.Single(TradeGroups.EarlierHoldings(sources, "BEFORE", night)).Version);
        Assert.True(Assert.Single(TradeGroups.EarlierHoldings(sources, "BEFORE", night)).BeforeFirstRegistration);
        Assert.False(Assert.Single(TradeGroups.EarlierHoldings(sources, "AFTER", night)).BeforeFirstRegistration);
        Assert.Contains("An earlier version of", Assert.Single(TradeGroups.EarlierHoldings(sources, "AFTER", night)).Words("Quality at a fair price"), StringComparison.Ordinal);
        Assert.Empty(TradeGroups.EarlierHoldings(sources, "SHUT", night));
    }

    // The 22.25 correction of 2026-11-11, from phase 22's second sign-off review (G3): the line a stock's chart and name pages
    // draw where an earlier version holds it named the books by their internal keys, "An earlier version of improving still
    // holds this stock" on ESNT's page, and read a trade listed before its rule's first registration in after "under",
    // "bought on 26 Oct 2026 under before its first registration" on FSLR's. On the operator's answer of that day each setup
    // is named by its label and that case is worded as a sentence. The line is the one the pages draw.
    [Fact]
    public void TheLineOfAnEarlierVersionsHoldingNamesItsSetupByItsLabelAndSaysWhenItCameBeforeTheRulesFirstRegistration()
    {
        string Line(string family, string version, bool before = false) =>
            System.Net.WebUtility.HtmlDecode(MarkRenderer.EarlierHoldingLine(new EarlierHoldingView(family, version, new DateOnly(2026, 10, 26), before)));

        foreach (var (family, label) in new[] { (ImprovingRule.Name, ImprovingRule.Label), (QualityRule.Name, QualityRule.Label), (HeavyweightRule.Name, SetupFamilies.SectorHeavyweights.Heading), (DriftRule.Name, SetupFamilies.Named(DriftRule.Name)!.Label) })
        {
            var line = Line(family, "the version registered 2026-10-25");

            Assert.Contains($">An earlier version of {label} still holds this stock, bought on 26 Oct 2026 under the version registered 2026-10-25. It counts among the system's trades and not toward this version's verdict.</p>", line, StringComparison.Ordinal);
            Assert.DoesNotContain($" of {family} still", line, StringComparison.Ordinal);
        }

        Assert.Contains(
            ">An earlier version of Quality at a fair price still holds this stock, bought on 26 Oct 2026, before the rule was first registered. It counts among the system's trades and not toward this version's verdict.</p>",
            Line(QualityRule.Name, PaperBooks.BeforeRegistration, before: true),
            StringComparison.Ordinal);
        Assert.DoesNotContain("under before", Line(QualityRule.Name, PaperBooks.BeforeRegistration, before: true), StringComparison.Ordinal);
    }

    [Fact]
    public void TheProofHoldsPastPicksAndTheRunPageToTheFunctionsCount()
    {
        var count = new TradeCountView(3, 2, 1, 1, 1, 0, null);
        var page = "<p>Of the system's trades, 2 are open: 2 in this table and 0 under the other setups.</p><dl><div><dt>To buy at tomorrow's open</dt><dd>1</dd></div><div><dt>Reached target</dt><dd>1</dd></div><div><dt>Stopped out</dt><dd>0</dd></div></dl>";

        Assert.All(CountsProof.CheckPicks(count, 1, page), verdict => Assert.Equal("pass", verdict.Verdict));
        Assert.Contains(CountsProof.CheckPicks(count with { Open = 9 }, 1, page), verdict => verdict.Verdict == "fail");
        Assert.Contains(CountsProof.CheckPicks(count, 2, page), verdict => verdict.Verdict == "fail");

        var run = "<p>The pullback's trades under every version, part of the system's trades: 4 bought, 2 still open, 2 decided</p>";

        Assert.All(CountsProof.CheckRun(RestartGroups(), run), verdict => Assert.Equal("pass", verdict.Verdict));
        Assert.Contains(CountsProof.CheckRun(RestartGroups(), run.Replace("4 bought", "5 bought", StringComparison.Ordinal)), verdict => verdict.Verdict == "fail");
    }
}
