using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Returns;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Every count of trades names its group and comes from one function. The night after a constructed restart: a rule that first went
// live on 2 October and was registered again on 3 November, holding a trade of its running version, three the same rule bought
// before it, one of an older version and one stock waiting on the open, beside a monthly book and a variant. The older version's
// trade and the variant's are nobody's count.
// see: Every count of trades names its group and one function works the four groups
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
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
            Earlier: [(BoughtTrade("OLDER", new DateOnly(2026, 10, 7)), null, "Revision 1")],
            Unfilled: [("WAIT", RestartNight, PaperAccount.Waiting), ("GONE", RestartNight, "no open was stored")])
        {
            Same =
            [
                (BoughtTrade("WIN", new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 20), 120m, 120m, 95m), 2.0),
                (BoughtTrade("LOSS", new DateOnly(2026, 10, 6), new DateOnly(2026, 10, 21), 95m, 120m, 95m), -1.0),
                (BoughtTrade("HELD", new DateOnly(2026, 10, 28)), null),
            ],
            SameSince = new DateOnly(2026, 10, 2),
        },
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
    public void AfterARestartTheSystemsTradesAndThisVersionsAreCountedByHandAndAnOlderVersionsInNeither()
    {
        var groups = RestartGroups();

        // Worked by hand: NEW1 of this version and the three the same rule bought before it, OLDER and the variant's in no group.
        // Open: NEW1 and HELD. Closed: WIN at its target and LOSS at its stop. This version's: NEW1 alone, its restart reset the
        // verdict's count.
        Assert.Equal(new DateOnly(2026, 10, 2), groups.FirstLive);
        Assert.Equal((4, 2, 2), (groups.System.Bought, groups.System.Open, groups.System.Closed));
        Assert.Equal((1, 1, 1), (groups.System.MadeMoney, groups.System.AtTarget, groups.System.AtStop));
        Assert.Equal((1, 1, 0), (groups.ThisVersion.Bought, groups.ThisVersion.Open, groups.ThisVersion.Closed));
        Assert.Equal((3, 1, 2), (groups.SameTrades.Bought, groups.SameTrades.Open, groups.SameTrades.Closed));

        // To buy: WAIT and the two the book's reshuffle chose, none of them open; GONE holds no fill for its own reason.
        Assert.Equal(3, groups.ToBuy);
        Assert.Equal(2, groups.ToBuyFromReshuffles);
        Assert.Equal(1, groups.NewPicks);

        // The mean over all four: +20%, -5%, and two open at a close of 110 on a buy of 100, +10% each; +8.75%.
        Assert.Equal(0.0875, groups.System.MeanReturn!.Value, 6);
    }

    // A night read after later fills stored: the pick it listed and the session after bought was still to buy on it, and no
    // pick or buy of a later night is one of its own.
    [Fact]
    public void AnEarlierNightCountsItsOwnPicksBoughtAfterItAsToBuyAndNoneOfALaterNight()
    {
        var earlier = new DateOnly(2026, 11, 3);
        PaperTrade Later(string ticker, DateOnly listed, DateOnly bought) => BoughtTrade(ticker, bought) with { Listed = listed };
        PaperAccountSource[] sources =
        [
            .. RestartSources().Select(source => source.Key switch
            {
                "list-drift" => source with
                {
                    Trades = [(Later("NEW1", earlier, new DateOnly(2026, 11, 4)), null), (Later("NEXT", new DateOnly(2026, 11, 4), new DateOnly(2026, 11, 5)), null)],
                },
                "book-quality" => source with
                {
                    Trades = [(Later("BOOK0", earlier, new DateOnly(2026, 11, 4)), null), (Later("BOOK3", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2)), null)],
                },
                _ => source,
            }),
        ];

        var groups = TradeGroups.Of(sources, earlier, (_, _) => 110m, [], "GSPC");

        Assert.Equal((3, 1), (groups.System.Bought, groups.System.Open));
        Assert.Equal((0, 0), (groups.ThisVersion.Bought, groups.ThisVersion.Open));

        // NEW1 and BOOK0 alone: WAIT and the two orders of 4 November, NEXT, and December's BOOK3 are of later nights.
        Assert.Equal((2, 1), (groups.ToBuy, groups.ToBuyFromReshuffles));

        // An order waiting for its price counts on the night that placed it alone.
        var dip = PlanOrderWords.WaitingOpening + " $95.00";
        TradeGroupsView OnNight(DateOnly night) =>
            TradeGroups.Of([sources[0] with { Trades = [], Unfilled = [("DIP", earlier, dip), ("DIP2", new DateOnly(2026, 11, 4), dip)] }], night, (_, _) => 110m, [], "GSPC");

        Assert.Equal((1, 0), (OnNight(earlier).ToBuy, OnNight(earlier).StillWaiting));
        Assert.Equal((1, 1), (OnNight(new DateOnly(2026, 11, 4)).ToBuy, OnNight(new DateOnly(2026, 11, 4)).StillWaiting));
    }

    // From the 19.4 correction of 2026-11-07 the line names no start of the accounts', each account's day standing on its tile.
    [Fact]
    public void PaperTradingsLineSaysWhatTheSystemBoughtAndWhatTheAccountsCount()
    {
        Assert.Equal(
            "The system has bought 4 trades since 2 Oct: 2 open, 1 reached their target, 1 hit their stop, +8.8% overall.",
            RestartGroups().SystemLine);
    }

    // Home's line on the closed trades of every running strategy, drawn by Home's own function, and its cards of the orders that wait,
    // the reshuffle's two alone on this night.
    static string HomeAfterTheRestart =>
        $"<h2>Latest ideas: 1 stock to buy Thursday morning</h2>{HomeClosedLine(2, 1, 1, 13m)}<p class=\"list-count wo-title\" data-wo-title>Waiting to buy (2)</p>";

    static string HomeClosedLine(int closed, int won, int lost, decimal together) =>
        $"<p>{SinglePageApp.SystemLine(new HomePast(new DateOnly(2026, 10, 2), closed, won, lost, together, true, "SPY", []), Universes.Large.Code)} <a href=\"#/paper/closed?universe=500\">Closed trades</a> lists each.</p>";

    const string TonightAfterTheRestart = "<p>1 new pick to buy at tomorrow's open, all from Strong earnings.</p><p>2 trades are open on the S&P 500, 1 of them bought under the current rules since 3 Nov.</p><p>1 plan: 1 new, 0 waiting to buy, 0 bought today and 0 already held that met the rules again.</p>";
    const string PaperAfterTheRestart = "<p>This version's trades: 1 open and 0 have closed, the newest bought on 4 Nov.</p><p>The system has bought 4 trades since 2 Oct: 2 open, 1 reached their target, 1 hit their stop, +8.8% overall. 3 of them are the same trades before this version, kept apart under each account below and in none of its figures.</p>";

    [Fact]
    public void TheProofPassesEachPageDrawingItsGroupsCountAfterARestart()
    {
        var verdicts = CountsProof.Check(RestartGroups(), HomeAfterTheRestart, TonightAfterTheRestart, PaperAfterTheRestart);

        // Home's and Tonight's orders still waiting are two of them, none of an earlier night after this restart. Tonight's open line
        // names no same trades before this version, so it has no count of them to prove.
        Assert.Equal(19, verdicts.Count);
        Assert.All(verdicts, verdict => Assert.Equal("pass", verdict.Verdict));
    }

    // A page counting the wrong group after a restart, each of the operator's findings of 2 November.
    [Theory]
    [InlineData(">2 closed<", ">0 closed<", "home", "Home's closed trades are those Closed trades lists")]
    [InlineData(", 1 made money", ", 0 made money", "home", "Home's closed trades that made money are those Closed trades lists")]
    [InlineData("ideas: 1 stock", "ideas: 3 stock", "home", "Home's ideas to buy and picks watched are the new picks")]
    [InlineData("Waiting to buy (2)", "Waiting to buy (0)", "home", "Home's orders waiting are those earlier nights placed and tonight's reshuffle's")]
    [InlineData("2 trades are open", "1 trades are open", "tonight", "Tonight's open trades are the system's")]
    [InlineData("1 of them bought", "2 of them bought", "tonight", "Tonight's open trades bought under the current rules are this version's")]
    [InlineData("1 new pick to", "3 new picks to", "tonight", "Tonight's new picks are those to buy less the reshuffle")]
    [InlineData("plan: 1 new", "plan: 3 new", "tonight", "Tonight's plans count the same new picks")]
    [InlineData("bought 4 trades", "bought 1 trades", "paper", "Paper trading's bought are the system's")]
    [InlineData(": 2 open,", ": 1 open,", "paper", "Paper trading's open are the system's")]
    [InlineData("1 reached", "0 reached", "paper", "Paper trading's reached target are the system's")]
    [InlineData("1 hit their", "0 hit their", "paper", "Paper trading's hit their stop are the system's")]
    [InlineData("trades: 1 open", "trades: 2 open", "paper", "Paper trading's open of this version are this version's")]
    [InlineData("3 of them are", "2 of them are", "paper", "Paper trading's same trades before this version are that group's")]
    [InlineData("of its figures.", "of its figures. Earlier versions: 1 trade a rule's earlier versions listed", "paper", "Paper trading counts no trade of an earlier version")]
    public void TheProofFailsAPageCountingAnotherGroupAfterARestart(string right, string wrong, string which, string rule)
    {
        var home = which == "home" ? HomeAfterTheRestart.Replace(right, wrong, StringComparison.Ordinal) : HomeAfterTheRestart;
        var tonight = which == "tonight" ? TonightAfterTheRestart.Replace(right, wrong, StringComparison.Ordinal) : TonightAfterTheRestart;
        var paper = which == "paper" ? PaperAfterTheRestart.Replace(right, wrong, StringComparison.Ordinal) : PaperAfterTheRestart;

        var failed = Assert.Single(CountsProof.Check(RestartGroups(), home, tonight, paper), verdict => verdict.Verdict != "pass");

        Assert.Equal(rule, failed.Rule);
    }

    [Fact]
    public void ASplitOfTheSystemsTradesThatDoesNotAddUpFailsAndAPageDrawingNoCountIsUnexamined()
    {
        var groups = RestartGroups();
        var broken = groups with { ThisVersion = groups.ThisVersion with { Bought = 2 } };

        Assert.Contains(CountsProof.Check(broken, HomeAfterTheRestart, TonightAfterTheRestart, PaperAfterTheRestart), verdict => verdict.Rule.StartsWith("The system's trades are", StringComparison.Ordinal) && verdict.Verdict == "fail");
        Assert.All(CountsProof.Check(groups, string.Empty, TonightAfterTheRestart, PaperAfterTheRestart).Where(verdict => verdict.Rule.StartsWith("Home", StringComparison.Ordinal)), verdict => Assert.Equal("unexamined", verdict.Verdict));
    }

    // The same night where the drift's running version bought every trade counted, as every page reads the groups: the line on the
    // open trades gives their count once, and the line on what the system bought counts from the current rules' own start, the
    // quality book's of 1 Nov. A wrong count fails, and so does a page counting an older version's trades.
    // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
    [Fact]
    public void WhereTheCurrentRulesBoughtEveryTradeEachLineGivesTheirCountOnceAndTheProofReadsIt()
    {
        TradeGroupsView Groups(params string[] bought) =>
            TradeGroups.Of(
                [RestartSources()[0] with { Trades = [.. bought.Select(ticker => (BoughtTrade(ticker, RestartNight), (double?)null))], Same = [], SameSince = null }, .. RestartSources().Skip(1)],
                RestartNight,
                (_, _) => 110m,
                [
                    LiveRow(1, DriftRule.Name, "drift", new DateTimeOffset(2026, 10, 2, 11, 0, 0, TimeSpan.Zero)),
                    LiveRow(2, DriftRule.Name, "drift", new DateTimeOffset(2026, 11, 3, 5, 0, 0, TimeSpan.Zero)),
                ],
                "GSPC");
        IReadOnlyList<ProofVerdict> Checked(TradeGroupsView groups, string open, string fold = "") =>
            CountsProof.Check(
                groups,
                $"<h2>Latest ideas: 1 stock to buy Thursday morning</h2>{HomeClosedLine(0, 0, 0, 0m)}<p class=\"list-count wo-title\" data-wo-title>Waiting to buy (2)</p>",
                $"<p>1 new pick to buy at Thursday's open, all from Strong earnings.</p><p>{open} None ended tonight.</p><p>1 plan: 1 new, 0 waiting to buy, 0 bought today and 0 already held that met the rules again.</p>",
                $"<p>This version's trades: {groups.ThisVersion.Open} open and 0 have closed, the newest bought on 4 Nov.</p><p>{groups.SystemLine}</p>{fold}");
        (string[] Bought, string Open)[] cases =
        [
            (["NEW1", "NEW2"], "2 trades are open on the S&P 500, all bought under the current rules since 1 Nov."),
            (["NEW1"], "1 trade is open on the S&P 500, bought under the current rules since 1 Nov."),
            ([], "0 trades are open on the S&P 500, 0 of them bought under the current rules since 1 Nov."),
        ];

        foreach (var (bought, open) in cases)
        {
            var groups = Groups(bought);

            Assert.Equal(open, groups.OpenLine("S&P 500"));
            Assert.All(Checked(groups, open), verdict => Assert.Equal("pass", verdict.Verdict));
            Assert.Equal(
                "Paper trading counts no trade of an earlier version",
                Assert.Single(Checked(groups, open, "<details><summary>Earlier versions: 3 trades a rule's earlier versions listed</summary></details>"), verdict => verdict.Verdict != "pass").Rule);
        }

        Assert.Equal("The system has bought 2 trades since 1 Nov: 2 open, 0 reached their target, 0 hit their stop, +10.0% overall.", Groups("NEW1", "NEW2").SystemLine);
        Assert.Equal(
            ["Tonight's open trades are the system's", "Tonight's open trades bought under the current rules are this version's"],
            Checked(Groups("NEW1", "NEW2"), cases[0].Open.Replace("2 trades", "3 trades", StringComparison.Ordinal)).Where(verdict => verdict.Verdict == "fail").Select(verdict => verdict.Rule));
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

    // On the operator's answer that the same trades before a version are a group of their own: two more of them beside the restart's
    // three, SAME1 open and SAME2 sold at its stop.
    static IReadOnlyList<PaperAccountSource> SameSources() =>
    [
        RestartSources()[0] with
        {
            Same =
            [
                .. RestartSources()[0].Same,
                (BoughtTrade("SAME1", new DateOnly(2026, 10, 31)), null),
                (BoughtTrade("SAME2", new DateOnly(2026, 10, 31), new DateOnly(2026, 11, 3), 95m, 120m, 95m), -1.0),
            ],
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

    static string HomeWithTheSame =>
        $"<h2>Latest ideas: 1 stock to buy Thursday morning</h2>{HomeClosedLine(3, 1, 2, -40m)}<p class=\"list-count wo-title\" data-wo-title>Waiting to buy (2)</p>";

    static string TonightWithTheSame(TradeGroupsView groups) =>
        $"<p>1 new pick to buy at Thursday's open, all from Strong earnings.</p><p>{groups.OpenLine("S&P 500")} None ended tonight.</p><p>1 plan: 1 new, 0 waiting to buy, 0 bought today and 0 already held that met the rules again.</p>";

    static string PaperWithTheSame(TradeGroupsView groups) =>
        $"<p>This version's trades: 1 open and 0 have closed, the newest bought on 4 Nov.</p><p>{groups.SystemLine} {groups.SameLine}</p>";

    [Fact]
    public void TheSameTradesBeforeAVersionAreAGroupOfTheirOwnAndTheSystemsAreTheTwoAdded()
    {
        var groups = SameGroups();

        // Worked by hand: this version's NEW1; the same trades WIN at its target, LOSS and SAME2 at their stops, and HELD and SAME1,
        // open. The system's are the six: three open, three closed, WIN alone making money, one at its target and two at their
        // stops, the mean of +20%, -5%, -5% and three open at +10% being +6.67%. OLDER is in none.
        Assert.Equal((1, 1, 0), (groups.ThisVersion.Bought, groups.ThisVersion.Open, groups.ThisVersion.Closed));
        Assert.Equal((5, 2, 3, 2), (groups.SameTrades.Bought, groups.SameTrades.Open, groups.SameTrades.Closed, groups.SameTrades.AtStop));
        Assert.Equal((6, 3, 3), (groups.System.Bought, groups.System.Open, groups.System.Closed));
        Assert.Equal((1, 1, 2), (groups.System.MadeMoney, groups.System.AtTarget, groups.System.AtStop));
        Assert.Equal(0.066667, groups.System.MeanReturn!.Value, 6);

        // From the operator's order of 2026-11-14 Tonight's line, worked by hand: the system's three open on the index, this
        // version's NEW1 among them, since 1 Nov, the earlier of the two live accounts' starts, the drift's 4 Nov and the
        // quality book's 1 Nov.
        Assert.Equal("3 trades are open on the S&P 500, 1 of them bought under the current rules since 1 Nov.", groups.OpenLine("S&P 500"));
        Assert.Equal("5 of them are the same trades before this version, kept apart under each account below and in none of its figures.", groups.SameLine);

        // Without the two its open line counts NEW1 and HELD, and with none of them it draws no such line.
        Assert.Equal("2 trades are open on the S&P 500, 1 of them bought under the current rules since 1 Nov.", RestartGroups().OpenLine("S&P 500"));
        Assert.Empty((groups with { SameTrades = new TradeCountView(0, 0, 0, 0, 0, 0, null) }).SameLine);
    }

    [Fact]
    public void PaperTradingNamesTheSameTradesBeneathWhatTheSystemBought()
    {
        var groups = SameGroups();
        var page = new PaperPageView([], [], [], new PaperNotBought([]), [], null, Groups: groups);
        var drawn = new MarkRenderer().PaperBought(page, new PaperLink("500", null, false, null, null, null)).Replace("&#39;", "'", StringComparison.Ordinal);

        Assert.Contains("data-same-trades=\"5\">The system has bought 6 trades since 2 Oct: 3 open, 1 reached their target, 2 hit their stop, <span class=\"gain\">+6.7%</span> overall. 5 of them are the same trades before this version, kept apart under each account below and in none of its figures. <a href=", drawn, StringComparison.Ordinal);
    }

    [Fact]
    public void TheProofHoldsTheSameTradesToTheirGroupAndTheSystemsToTheTwoAdded()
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

        // The system's six are this version's one and the same five: a split leaving the same out fails.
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
        var built = PaperScreen.Page(sources, [view], night, [night], (_, _) => 100m, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, DriftRule.Name, "SPY", _ => null) with { Groups = groups };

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
        var home = $"<h2>Latest ideas: 0 stocks to buy Thursday morning</h2>{SinglePageApp.WatchingLine([watched], Universes.Of("500"))}{HomeClosedLine(2, 1, 1, 13m)}";
        var rule = "Home's ideas to buy and picks watched are the new picks";

        Assert.Equal("pass", CountsProof.Check(RestartGroups(), home, TonightAfterTheRestart, PaperAfterTheRestart).Single(verdict => verdict.Rule == rule).Verdict);
        Assert.Equal("pass", CountsProof.Check(RestartGroups(), HomeAfterTheRestart, TonightAfterTheRestart, PaperAfterTheRestart).Single(verdict => verdict.Rule == rule).Verdict);

        // An idea and the watched pick on a night of one new pick is one too many.
        Assert.Equal("fail", CountsProof.Check(RestartGroups(), home.Replace("ideas: 0 stocks", "ideas: 1 stock", StringComparison.Ordinal), TonightAfterTheRestart, PaperAfterTheRestart).Single(verdict => verdict.Rule == rule).Verdict);
    }

    // A book reworded by an approved change, as the S&P 500's Quality was on 2026-11-10: the earlier words, first registered on
    // 25 Oct, hold BEFORE, chosen on 23 Oct before the family went live, AFTER, chosen on 2 Nov, and SHUT, sold, and DUP, chosen on
    // 10 Nov by both words; the new words, registered on 10 Nov, hold DUP and NEW. The account keeps the earlier words' trades
    // apart by the version that listed each, and no count holds one.
    [Fact]
    public void ABookRewordedByAnApprovedChangeKeepsItsEarlierWordsTradesApartAndInNoCount()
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

        // Worked by hand: this version's DUP and NEW, listed from 10 Nov under the new words, both open, and the system's no more;
        // the same none, no replay carrying the record back.
        Assert.Equal(["DUP", "NEW"], head.Trades.Select(one => one.Trade.Ticker).Order(StringComparer.Ordinal));
        Assert.Equal((2, 2), (groups.ThisVersion.Bought, groups.ThisVersion.Open));
        Assert.Equal(0, groups.SameTrades.Bought);
        Assert.Equal((2, 2, 0), (groups.System.Bought, groups.System.Open, groups.System.Closed));

        // Each named by the version that listed it: BEFORE and SHUT before the family's first registration, AFTER by the
        // earlier words' registration of 25 Oct.
        Assert.Equal(
            [("AFTER", "Revision 1"), ("BEFORE", PaperBooks.BeforeRegistration), ("SHUT", PaperBooks.BeforeRegistration)],
            (head.Earlier ?? []).Select(one => (one.Trade.Ticker, one.Version)).OrderBy(one => one.Ticker, StringComparer.Ordinal));
    }

    [Fact]
    public void TheProofHoldsTheRunPageToTheFunctionsCount()
    {
        static string[] Held(int bought, int open) =>
            [.. CountsProof.CheckRun(RestartGroups(), new MarkRenderer().TradesLine(new PicksSummary(bought, 3, open, 1, 1, 0, 0, 2, 2, 250, 60, 50.0, 40.0, 0.1), "#/paper/accounts")).Select(verdict => verdict.Verdict)];

        Assert.Equal(["pass", "pass"], Held(bought: 4, open: 2));
        Assert.Equal(["fail", "pass"], Held(bought: 5, open: 2));
        Assert.Equal(["pass", "fail"], Held(bought: 4, open: 3));
    }
}
