using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// Paper trading and Home's account over the faults the operator's order of 2026-11-07 names, each held to the page as it
// should read against the page as it read on 2026-11-06.
public partial class ReadSurface
{
    static readonly DateOnly OrderNight = new(2026, 11, 6);

    // An open trade of XYZ, whose company the filer names Block, Inc., as What the system bought drew it on 2026-11-06.
    static PaperBoughtView BlockTrade() =>
        new("list-drift", "drift", "XYZ", "Block, Inc.", new(2026, 11, 4), new(2026, 11, 5), 88.29m, 83.26m, 98.56m, false, 60, null, new PaperPosition(85.48m, 85.48m, 83.26m, -0.64, -0.032, 2, PaperAccount.NearStop), null, [], null);

    static string PaperPageOf(PaperPageView page, MarkRenderer? marks = null)
    {
        string Part(string? part) =>
            WebUtility.HtmlDecode(new SinglePageApp().PaperRegion(marks ?? new MarkRenderer(), Universes.Large, OrderNight, page, new PaperLink(Universes.Large.Word), "pullback", "pullback", (100_000m, 1m, 0.2m), 0.2m, part: part));

        // The read-only copy draws Accounts and Closed trades, each a page of its own, and the app every part where none is named.
        return marks?.Copying == true ? Part(SinglePageApp.AccountsPartName) + Part(SinglePageApp.ClosedPartName) : Part(null);
    }

    // The page drew "XYZ Run of 63 trading days, Inc" in What the system bought: the reader's words read the filer's "Block"
    // as the tester's word for a run of 63 trading days.
    // see: Paper trading, the Loop page and the Ledger draw every stored word through one table of phrases into the reader's words
    [Fact]
    public void ACompanysNameIsDrawnAsItsFilerWroteItAndNeverInTheReadersWords()
    {
        var page = PaperPageOf(new PaperPageView([], [BlockTrade()], [], [], new PaperNotBought([]), [], null));

        Assert.Contains("<span class=\"pb-co\" data-as-filed>Block, Inc.</span>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Run of 63", page, StringComparison.Ordinal);

        // The page's own words are still read: a block outside a filed element is a run, and the words after a filed element
        // closes, its own elements nested inside it however deep, are read again.
        Assert.Equal("a run of 63 trading days", ReaderText.Words("a block"));
        Assert.Equal(
            "<span data-as-filed>Block <b>Edge <b>Gates</b></b> Co</span> its gain over the easy alternative",
            ReaderText.Page("<span data-as-filed>Block <b>Edge <b>Gates</b></b> Co</span> its edge"));
        Assert.Equal("<i data-as-filed/> a run of 63 trading days", ReaderText.Page("<i data-as-filed/> a block"));
    }

    // On 2026-11-06 the Setup column's note on What the system bought, on each index's page, read "the setup setup whose live
    // or not-yet-tested rule bought it", and the Loop page's "the setup setup, in the one order": the reader's words read a
    // heading's own "setup family" as two setups. No text the two pages draw doubles a word through the swap.
    // see: Paper trading, the Loop page and the Ledger draw every stored word through one table of phrases into the reader's words
    [Fact]
    public void NoHeadingReadsTheReadersWordsIntoADoubledWord()
    {
        // What the system bought stands on the read-only copy alone, Accounts a statement.
        var paper = PaperPageOf(new PaperPageView([], [BlockTrade()], [], [], new PaperNotBought([]), [], null), new MarkRenderer { Copying = true });
        var loop = WebUtility.HtmlDecode(ReaderText.Page(new MarkRenderer().LoopStrategies(
            new EquityBrief.Core.Loop.LoopRunRow("run", "2026-10", "MID", new DateOnly(2026, 10, 1), "2026-10-01T12:00:00Z", 5),
            [],
            new Dictionary<string, IReadOnlyList<EquityBrief.Core.Loop.LoopProposalRow>>(),
            new Dictionary<string, LoopStanding>(),
            new Dictionary<string, IReadOnlyList<LoopNearest>>(),
            (family, _) => family)));

        static IEnumerable<string> Doubled(string html) =>
            Regex.Matches(Regex.Replace(html, "<[^>]*>", "|"), @"\b([A-Za-z]{3,}) \1\b", RegexOptions.IgnoreCase).Select(match => match.Value);

        Assert.Empty(Doubled(paper));
        Assert.Empty(Doubled(loop));
        Assert.Contains("the setup whose running revision bought it, in that setup's own account", paper, StringComparison.Ordinal);
        Assert.Contains("Today's rule", loop, StringComparison.Ordinal);
    }

    // The breakout's live rule registered on 2026-11-03, its version's first session that day, and a replay under its version
    // reproduced every trade from 2 Oct. On 2026-11-06 its tile read "Down 1.8% since 2 Oct" with "counts from 2 Oct: its
    // earlier trades replay the same under this version", the scorecard counted from 2 Oct and the line beneath what the
    // system bought said "The accounts above count only the rules as registered now, since 3 Nov".
    // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
    [Fact]
    public void AnAccountCountsFromItsVersionsFirstSessionAndTheSameTradesBeforeItStandApartUnderIt()
    {
        const string rule = "the live breakout rule at the order's words";
        var standing = new CandidateRow(301, rule, "family-breakout", "registered", null, new DateTimeOffset(2026, 11, 3, 2, 0, 0, TimeSpan.Zero), EvaluatorVersion: "v");
        var earlier = new CandidateRow(300, rule, "family-breakout", "registered", null, new DateTimeOffset(2026, 9, 24, 22, 0, 0, TimeSpan.Zero), "{\"volumeMultiple\": 2}", EvaluatorVersion: "u");
        var replay = new EquityBrief.Core.Candidates.FamilyReplayRow(rule, "v", new DateOnly(2026, 10, 2), true, "reproduced", new DateTimeOffset(2026, 11, 3, 3, 0, 0, TimeSpan.Zero));

        (PaperTrade, double?) Trade(string ticker, DateOnly listed) => (new PaperTrade(ticker, listed.AddDays(1), 100m, 90m, null, null, null, 1, Listed: listed), null);

        var head = new PaperAccountSource("list-breakout", "breakout", PaperAccountView.Live, "Live", rule, null, false, [], null, rule);
        var started = PaperBooks.Started(head, [Trade("OLD", new DateOnly(2026, 9, 30)), Trade("LH", new DateOnly(2026, 10, 29)), Trade("GDDY", new DateOnly(2026, 11, 4))], standing, [replay], [earlier, standing]);

        // It counts from 3 Nov, the session its version registered on; LH, listed on 29 Oct inside the replayed span,
        // stands apart as the same trades since 2 Oct; OLD, listed before the replay's start, is an earlier version's.
        Assert.Equal((new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 3)), (started.Since!.Value, started.VersionFrom!.Value));
        Assert.Equal(["GDDY"], started.Trades.Select(one => one.Trade.Ticker));
        Assert.Equal(["LH"], started.Same.Select(one => one.Trade.Ticker));
        Assert.Equal(new DateOnly(2026, 10, 2), started.SameSince);
        Assert.Equal(["OLD"], (started.Earlier ?? []).Select(one => one.Trade.Ticker));
        Assert.Equal("Revision 2", started.Version);

        // Drawn: the same trades under their own press beneath what the system bought, named by the setup and the replay's
        // day; the tile counting from 3 Nov alone, no line beside it carrying an earlier day; and the line beneath naming no
        // start of its own.
        var walked = PaperAccount.Walk(new AccountSettings(100_000m, 1m, 0.1m), [.. started.Trades.Select(one => one.Item1)], [new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 5), new DateOnly(2026, 11, 6)], (_, _) => 100m);
        var view = new PaperAccountView("list-breakout", "breakout", PaperAccountView.Live, "Live", rule, "within luck", null, "risks", [], walked, 1, 0, null, started.Since) { VersionFrom = started.VersionFrom };
        var lh = new PaperBoughtView("list-breakout", "breakout", "LH", "Labcorp Holdings Inc.", new DateOnly(2026, 10, 29), new DateOnly(2026, 10, 30), 355.94m, 340m, null, true, 63, new DateOnly(2026, 11, 4), null, new PaperEnded(361.28m, 0.34, 0.015, PaperAccount.UnderTrail, 4, null), [], null);
        var groups = new TradeGroupsView(new DateOnly(2025, 9, 25), new DateOnly(2026, 11, 3), new TradeCountView(122, 71, 51, 21, 18, 27, -0.012), new TradeCountView(28, 23, 5, 2, 1, 2, -0.02), new TradeCountView(94, 48, 46, 19, 17, 25, -0.01), 13);
        var page = PaperPageOf(new PaperPageView([view], [], [], [], new PaperNotBought([]), [], null) { Same = [new PaperSameView("breakout", new DateOnly(2026, 10, 2), [lh])], Groups = groups, Statement = [new PaperStatementRow("breakout", "list-breakout", "revision 2", false, EquityBrief.Core.Paper.PaperStatement.Of(walked, 100_000m, (_, _) => 100m))] });

        Assert.Contains("<summary>Breakout: The same trades before this revision (since 2 Oct), kept in the rule's record and not in this account, 1 trade</summary>", page, StringComparison.Ordinal);
        Assert.Contains("data-since=\"2026-11-03\"", Regex.Match(page, StatementHead + " data-family=\"breakout\"[^>]*>").Value, StringComparison.Ordinal);
        Assert.DoesNotContain("since 2 Oct on", page, StringComparison.Ordinal);
        Assert.DoesNotContain("counts from 2 Oct", page, StringComparison.Ordinal);
        Assert.DoesNotContain("The accounts above count only the rules as registered now", page, StringComparison.Ordinal);
        Assert.DoesNotContain("The accounts above", groups.SystemLine, StringComparison.Ordinal);
    }

    // On 2026-11-06 each rule's own account walked the settings' fifth: $100,000 risking 1% a trade on stops half a dollar
    // under a buy of 100 held 200 shares, $20,000, a position, so a sixth pick of a session was skipped for the cash. The page
    // said "risking 1% a trade with at most 20% in one stock".
    // see: Each rule's paper account sizes a position by its risk and caps it at a tenth of the account, whatever a pick's card is capped at
    [Fact]
    public void EachRulesAccountCapsAPositionAtATenthAndHoldsTenBeforeItSkips()
    {
        var day = new DateOnly(2026, 11, 3);
        (PaperTrade, double?)[] picks = [.. Enumerable.Range(1, 11).Select(at => ((PaperTrade, double?))(new PaperTrade("P" + at.ToString("00", System.Globalization.CultureInfo.InvariantCulture), day, 100m, 99.5m, null, null, 0m, at, Listed: day.AddDays(-1)), null))];
        var head = new PaperAccountSource("list-drift", "drift", PaperAccountView.Live, "Live", "the live drift rule", null, false, picks, day);
        var settings = new AccountSettings(100_000m, 1m, 0.2m);

        // The risk would buy 2,000 shares; a tenth of $100,000 at 100 is 100. Ten positions spend the account and the
        // eleventh is skipped under the cash.
        var view = Assert.Single(PaperBooks.Views([head], [], [], settings, [day], day, (_, _) => 100m, _ => null));

        Assert.Equal((10, 1), (view.Walk!.Taken, view.Walk.Skipped));
        Assert.All(view.Walk.Trades.Where(one => one.Skipped is null), one => Assert.Equal(100, one.Shares));
        Assert.Equal(PaperAccount.UnderTheCash, view.Walk.Trades[^1].Skipped);

        // The account's card says so, and its line a tenth of its account beside the operator's own limit.
        var page = PaperPageOf(new PaperPageView([view], [], [], [], new PaperNotBought([]), [], null));

        Assert.Contains("<p class=\"card-summary\" data-summary>Each rule buys its picks on paper in its own copy of an account of your size", page, StringComparison.Ordinal);
        Assert.Contains("<span>Account <b>$100,000</b></span>", page, StringComparison.Ordinal);
        Assert.Contains("<span data-sizes>Strong earnings puts up to 1% of its account at risk on a trade. No strategy puts more than 10% of its account in one stock. Each account is counted as its cash plus what its open trades cost, not what they are worth today.</span>", page, StringComparison.Ordinal);
        Assert.Empty(PlainWords.Faults(page, "account", ["risks"]));
        Assert.DoesNotContain("with at most 20% in one stock", page, StringComparison.Ordinal);
    }

    // On 2026-11-06 the S&P 500's combined account's table drew 26 rows reading "skipped: the free cash was under its cost"
    // among its trades, and an account's trade log on Past picks drew its skipped picks as rows; What the system bought's
    // line read "Not bought: 29 listed stocks. The free cash was under its cost (16): ...".
    // see: A skipped pick never sits in a trade table, and each account's trades end on one line naming what it did not buy by reason
    [Fact]
    public void ASkippedPickNeverSitsInATradeTableAndEachAccountsTradesEndOnOneLineByReason()
    {
        var day = new DateOnly(2026, 11, 6);
        var marks = new MarkRenderer();
        var walk = new PaperWalk([(day, 100_000m)], [], 1, 2, 0, 0.0, 0.0, null, null, day, [(day, 0.0)]);
        var averaged = new PaperCombinedView(walk, day, 1, 0, 2,
        [
            new("drift", "GWW", day, 1_441.79m, 6, null, null, -0.001, true),
            new("drift", "EVRG", day, 86.32m, 0, PaperAccount.UnderTheCash, null, null, true),
            new("improving", "ODFL", day, 167.55m, 0, PaperAccount.NotSized, null, null, true),
        ]);
        var card = WebUtility.HtmlDecode(marks.PaperCombined(new PaperPageView([], [], [], [], new PaperNotBought([]), [], null, averaged), new PaperLink("500")));

        // The averaged account's table holds GWW alone, and the line beneath names EVRG and ODFL by why.
        Assert.Equal(["GWW"], Regex.Matches(card, "<tr data-family=\"[a-z]+\" data-ticker=\"([A-Z]+)\"").Select(match => match.Groups[1].Value));
        Assert.DoesNotContain("skipped:", card, StringComparison.Ordinal);
        Assert.Matches("<p class=\"paper-unbought\" data-unbought=\"2\">Not bought: <span[^>]*>1 pick, the free cash was under its cost: <a[^>]*>EVRG</a></span>; <span[^>]*>1 pick, the plan sizes no shares: <a[^>]*>ODFL</a></span>\\.</p>", card);

        // An account's statement the same, in Past picks' trade log's place: its bought trades as rows and its skips
        // in none.
        PaperTaken[] taken = [new(new PaperTrade("GWW", day, 1_441.79m, 1_400m, null, null, null, 1), 6, null), new(new PaperTrade("EVRG", day, 86.32m, 84m, null, null, null, 2), 0, PaperAccount.UnderTheCash)];
        var account = new PaperAccountView("list-drift", "drift", PaperAccountView.Live, "Live", "the live drift rule", "within luck", null, "risks", [], walk, 2, 0, null, day);
        var statement = new PaperPageView([account], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement = [new PaperStatementRow("drift", "list-drift", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(walk with { Trades = taken }, 100_000m, (_, _) => 1_441.79m))],
        };
        var open = WebUtility.HtmlDecode(MarkRenderer.StatementOpen(statement));

        Assert.Equal(["GWW"], Regex.Matches(open, "<tr class=\"st-trade\"[^>]*data-ticker=\"([A-Z]+)\"").Select(match => match.Groups[1].Value));

        // What the system bought's line, on the read-only copy, reads each reason as the count of picks and the reason.
        var page = PaperPageOf(new PaperPageView([], [BlockTrade()], [], [], new PaperNotBought([new PaperUnbought(PaperAccount.UnderTheCash, [("APP", day), ("EVRG", day)])]), [], null), new MarkRenderer { Copying = true });

        Assert.Matches("Not bought: <span class=\"pu-reason\" data-count=\"2\">2 picks, the free cash was under its cost: ", page);
        Assert.DoesNotContain("listed stocks.", page, StringComparison.Ordinal);
    }

    // On 2026-11-06 the combined account's words said "each set of holdings a fifth of the account" while FTNT held $897, LYB
    // $863 and the heavyweights about $800 each: a fifth of the account shared across the 22 a book can hold, and no dollars
    // drawn. Each holding is now sized in its own setup's account, split into the equal parts the words state, and each position's
    // dollars stand beside it.
    // see: A holding with no stop is sized at an equal share of the account across the most holdings its book can hold
    [Fact]
    public void TheMonthlySetupsSizingIsStatedAsTheCodeWorksItAndEachPositionsDollarsAreDrawn()
    {
        var day = new DateOnly(2026, 11, 3);
        var walk = new PaperWalk([(day, 100_000m)], [], 2, 0, 0, 0.0, 0.0, null, null, day, [(day, 0.0)]);
        var averaged = new PaperCombinedView(walk, day, 2, 0, 2,
        [
            new("heavyweight", "ABNB", day, 170.94m, 26, null, null, 0.11, true, 22),
            new("improving", "FTNT", day, 128.20m, 35, null, null, -0.07, true, 22),
            new("drift", "IDXX", day, 662.26m, 15, null, null, 0.02, true),
        ]) { Size = 100_000m };
        var card = WebUtility.HtmlDecode(new MarkRenderer().PaperCombined(new PaperPageView([], [], [], [], new PaperNotBought([]), [], null, averaged), new PaperLink("500")));

        // $100,000 over 22 is $4,545 a holding, under the tenth; ABNB's 26 shares at 170.94 are $4,444 and FTNT's 35 at 128.20
        // $4,487.
        Assert.Contains("Some setups put an equal amount in each stock, whatever its stop, and never more than a tenth of their own account: Fundamentals splits its account into 22 parts, about $4,545 a holding on $100,000; Sector heavyweights splits its account into 22 parts, about $4,545 a holding on $100,000.", card, StringComparison.Ordinal);
        Assert.Contains("<th class=\"r\">Dollars</th>", card, StringComparison.Ordinal);
        Assert.Contains("data-dollars=\"4444.44\">$4,444</td>", card, StringComparison.Ordinal);
        Assert.Contains("data-dollars=\"4487.00\">$4,487</td>", card, StringComparison.Ordinal);
        Assert.Contains("data-dollars=\"9933.90\">$9,934</td>", card, StringComparison.Ordinal);
        Assert.DoesNotContain("a fifth of the account", card, StringComparison.Ordinal);
        Assert.All(PlainWords.Terms(), term => Assert.DoesNotMatch(PlainWords.Pattern(term), PlainWords.Visible(card)));
    }

    // On 2026-11-06 the S&P 500's Home read "Our paper account counts the rules as they stand now from 2 Oct, the day their
    // first trade counts: its earlier trades replay the same under this version." On the operator's order Home
    // draws no account at all, each running rule's revision standing on its own row, and every closed trade since the rules
    // first went live counted on a line of its own.
    // see: Home's past ideas card draws a row for each running rule's revision with its index's fund over its own days and no average
    [Fact]
    public void HomesAccountCountsSinceTodaysRulesAllTookEffectAndTheSystemStandsApart()
    {
        var past = new HomePast(new DateOnly(2025, 9, 25), 51, 21, 30, -812m, true, "SPY", [new HomeRuleRow("breakout", "Revision 2", new DateOnly(2026, 11, 3), StoodAt(0, 0, 0m))]);
        var home = WebUtility.HtmlDecode(new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with { Past = past }, string.Empty));

        Assert.Contains("<p class=\"home-system\" data-system-closed=\"51\" data-made-money=\"21\" data-lost=\"30\" data-together=\"-812.00\">Every strategy since <span data-same=\"GSPC together since\">25 Sep</span>: <span data-same=\"GSPC together closed\">51 closed</span>, 21 made money, 30 lost, -$812 together. <a href=\"#/paper/closed?universe=500\">Closed trades</a> lists each.</p>", home, StringComparison.Ordinal);
        Assert.DoesNotContain("2 Oct", home, StringComparison.Ordinal);
        Assert.DoesNotContain("replay the same", home, StringComparison.Ordinal);
        Assert.DoesNotContain("averaged", home, StringComparison.Ordinal);

        // Paper trading's Accounts keeps the averaged account, whose day is the earliest of the live accounts' starts.
        // see: The accounts together count from the first day any of them began, for the strategies and the fund alike
        var settings = new AccountSettings(100_000m, 1m, 0.2m);
        PaperAccountView View(string family, DateOnly since) =>
            new(family, family, PaperAccountView.Live, "Live", family, "within luck", null, "risks", [], PaperAccount.Walk(settings, [], [since], (_, _) => null), 0, 0, null, since);

        var averaged = EquityBrief.Api.Reading.PaperScreen.Averaged([View("quality", new DateOnly(2026, 11, 2)), View("breakout", new DateOnly(2026, 11, 3)), View("heavyweight", new DateOnly(2026, 10, 21))], settings, [new DateOnly(2026, 10, 21), new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 3)], new DateOnly(2026, 11, 3), (_, _) => null, _ => null);

        Assert.Equal(new DateOnly(2026, 10, 21), averaged!.Since);
    }

    // On 2026-11-06 the S&P 500's tiles drew one fund tile, "The index's fund, SPY -4.5% holding it over the same days, since
    // 2026-10-02", beside the breakout from 3 Nov and Quality at a fair price from 2 Nov. Each tile draws the fund over its own
    // account's days, worked by the walk over those days, and no tile of the fund since the earliest start stands beside them.
    // see: Each tile draws the index's fund over its own account's days, and no tile draws the fund over days its account did not count
    [Fact]
    public void EachTileDrawsTheIndexsFundOverItsOwnAccountsDays()
    {
        var settings = new AccountSettings(100_000m, 1m, 0.2m);
        var closes = new Dictionary<DateOnly, decimal> { [new DateOnly(2026, 11, 2)] = 500m, [new DateOnly(2026, 11, 3)] = 490m, [new DateOnly(2026, 11, 6)] = 480.2m };
        decimal? Fund(DateOnly session) => closes.TryGetValue(session, out var close) ? close : null;

        PaperAccountView View(string family, DateOnly[] sessions) =>
            new(family, family, PaperAccountView.Live, "Live", family, "within luck", null, "risks", [], PaperAccount.Walk(settings, [], sessions, (_, _) => null, Fund), 0, 0, null, sessions[0]);

        // The breakout from 3 Nov: the fund from 490 to 480.20, down 2.0%; Quality from 2 Nov: from 500, down 3.96%, 4.0%.
        var breakout = View("breakout", [new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 6)]);
        var quality = View("quality", [new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 6)]);
        var tiles = WebUtility.HtmlDecode(new MarkRenderer().PaperTiles([breakout, quality], new PaperFundView("SPY", -0.0396, new DateOnly(2026, 11, 2), null)));

        Assert.Equal(-0.02, breakout.Walk!.FundReturn!.Value, 12);
        Assert.Matches("<div class=\"paper-tile\" data-family=\"breakout\"[^>]*>.*?<div class=\"pt-fund\" data-fund=\"SPY\" data-fund-return=\"-0.02\">SPY over the same days <span[^>]*>-2.0%</span></div></div>", tiles);
        Assert.Matches("<div class=\"paper-tile\" data-family=\"quality\"[^>]*>.*?<div class=\"pt-fund\" data-fund=\"SPY\" data-fund-return=\"-0.0396\">SPY over the same days <span[^>]*>-4.0%</span></div></div>", tiles);
        Assert.DoesNotContain("paper-tile fund", tiles, StringComparison.Ordinal);
        Assert.DoesNotContain("holding it over the same days, since", tiles, StringComparison.Ordinal);
    }

    // On 2026-11-06 the line beneath what the system bought read "Not bought: 29 listed stocks. The free cash was under its
    // cost (16): APP, EVRG, EW, GWW, ..." with no account named, every account's merged. Each account's line names the
    // account, and a stock the account holds open is never drawn as not bought, here DD, which the drift's account holds and
    // listed again.
    // see: Each table and line of what the system bought names the account it walks, and draws no stock that account holds as not bought
    [Fact]
    public void EachLineBeneathWhatTheSystemBoughtNamesItsAccountAndNoneItHolds()
    {
        var night = new DateOnly(2026, 11, 6);
        PaperTrade Trade(string ticker, DateOnly bought) => new(ticker, bought, 100m, 95m, null, null, 0m, 1, Listed: bought.AddDays(-1), Target: 110m, Cap: 60);

        var dd = Trade("DD", new DateOnly(2026, 11, 4));
        var gww = Trade("GWW", night);
        var drift = new PaperAccountSource("list-drift", "drift", PaperAccountView.Live, "Live", "the live drift rule", null, false, [(dd, null), (gww, null)], new DateOnly(2026, 11, 3), Unfilled: [("DD", night, PaperAccount.Waiting), ("XYZ", night, PaperAccount.Waiting)]);
        var walk = new PaperWalk([(night, 100_000m)], [new PaperTaken(dd, 10, null), new PaperTaken(gww, 0, PaperAccount.UnderTheCash)], 1, 1, 0, 0.0, 0.0, null, null, night, [(night, 0.0)]);
        var view = new PaperAccountView("list-drift", "drift", PaperAccountView.Live, "Live", "the live drift rule", "within luck", null, "risks", [], walk, 2, 0, null, new DateOnly(2026, 11, 3));
        var built = EquityBrief.Api.Reading.PaperScreen.Page([drift], [view], night, [night], (_, _) => 100m, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, "drift", "SPY", _ => null);
        var page = PaperPageOf(built);
        var line = Regex.Match(page, "<p class=\"paper-unbought\"[^>]*data-family=\"drift\">.*?</p>").Value;

        Assert.Contains("<p class=\"paper-walks\" data-walks=\"each\">Each row is a trade of its setup's own account, which the Setup column names.</p>", page, StringComparison.Ordinal);
        Assert.StartsWith("<p class=\"paper-unbought\" data-unbought=\"1\" data-family=\"drift\"><b>Strong earnings' own account.</b> Not bought: ", line, StringComparison.Ordinal);
        Assert.Contains(">GWW</a>", line, StringComparison.Ordinal);
        Assert.DoesNotContain(">DD</a>", line, StringComparison.Ordinal);
        Assert.Contains("<tr data-ticker=\"DD\"", page, StringComparison.Ordinal);
    }

    // On 2026-11-06 ABNB drew as held, by the sector heavyweights' account since 3 Nov, and in the line beneath what the
    // system bought as "Waits on the next trading day's open", the drift's account having listed it on 6 Nov: a listing
    // waiting on its next open was drawn among the stocks not bought, every account's merged. It is to buy in the drift's
    // own account, named so, with the heavyweights' account holding it, and a stock an account holds is never drawn as
    // waiting in that account.
    // see: A listing waiting on its next session's open is drawn as to buy in its own account and never as not bought, nor where that account holds it
    [Fact]
    public void AListingWaitingOnTheNextOpenIsToBuyInItsOwnAccountAndNeverWaitingWhereItIsHeld()
    {
        var night = new DateOnly(2026, 11, 6);
        var held = new DateOnly(2026, 11, 3);
        PaperTrade Holding(string ticker) => new(ticker, held, 170.94m, null, null, null, 0m, 1, 22, Listed: new DateOnly(2026, 11, 2));
        PaperWalk Walked(params PaperTaken[] trades) => new([(night, 100_000m)], trades, trades.Length, 0, 0, 0.0, 0.0, null, null, night, [(night, 0.0)]);

        var heavyweights = new PaperAccountSource("list-heavyweight", "heavyweight", PaperAccountView.Live, "Live", "the live heavyweights rule", null, true, [(Holding("ABNB"), null)], new DateOnly(2026, 10, 21), Unfilled: [("ABNB", night, PaperAccount.Waiting)]);
        var drift = new PaperAccountSource("list-drift", "drift", PaperAccountView.Live, "Live", "the live drift rule", null, false, [], new DateOnly(2026, 11, 3), Unfilled: [("ABNB", night, PaperAccount.Waiting), ("CPAY", night, PaperAccount.Waiting)]);
        PaperAccountView View(PaperAccountSource source, PaperWalk walk) =>
            new(source.Key, source.Family, PaperAccountView.Live, "Live", source.Words, "within luck", null, "risks", [], walk, source.Trades.Count, 0, null, source.Since);

        var built = EquityBrief.Api.Reading.PaperScreen.Page(
            [drift, heavyweights],
            [View(drift, Walked()), View(heavyweights, Walked(new PaperTaken(Holding("ABNB"), 26, null)))],
            night,
            [night],
            (_, _) => 190m,
            new Dictionary<string, PaperStockRow>(StringComparer.Ordinal),
            _ => null,
            "drift",
            "SPY",
            _ => null);
        var page = PaperPageOf(built, new MarkRenderer { Copying = true });

        // On the read-only copy's What the system bought, Accounts a statement: the drift's account buys ABNB and CPAY at the next open, ABNB named as the heavyweights' account holds it; the
        // heavyweights' account, which holds ABNB, draws no waiting for it; and no line of stocks not bought draws a wait.
        Assert.Contains("<p class=\"paper-tobuy\" data-tobuy=\"2\" data-family=\"drift\"><b>Strong earnings' own account.</b> To buy at the next trading day's open: <a href=\"#/chart/ABNB\" title=\"listed 2026-11-06\">ABNB</a> (Sector heavyweights' own account already holds it), <a href=\"#/chart/CPAY\" title=\"listed 2026-11-06\">CPAY</a>.</p>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-tobuy=\"1\" data-family=\"heavyweight\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("aits on the next", page, StringComparison.Ordinal);
        Assert.Contains("<tr data-ticker=\"ABNB\" data-family=\"heavyweight\"", page, StringComparison.Ordinal);
    }

    // On 2026-11-06 FTNT, a Fundamentals holding, and MGM, Quality at a fair price's, drew "none" under Stop and Target and
    // "Not read tonight" under Where it stands. Each draws how its own rule sells it across the two cells, and whether it
    // still qualifies tonight by that rule.
    // see: A holding with no price stop draws how its rule sells it and whether it still qualifies tonight by its own rule
    [Fact]
    public void AHoldingWithNoPriceStopDrawsHowItsRuleSellsItAndWhetherItStillQualifiesTonight()
    {
        var night = new DateOnly(2026, 11, 6);
        var bought = new DateOnly(2026, 11, 3);
        PaperTrade Holding(string ticker) => new(ticker, bought, 100m, null, null, null, 0m, 1, 22, Listed: new DateOnly(2026, 11, 2));

        // The live S&P 500 Fundamentals rule holds at 7 in 9 for at most 126 sessions: FTNT at 8 of 9 still qualifies, a
        // holding at 6 of 9 does not; at 5 of 7 it is under 7 in every 9 too, 45 of 63.
        Assert.Equal("Sells when a filing drops it below 7 in every 9 of the checks that apply, or after 126 trading days", PaperBooks.FundamentalsSells(7, 126));
        Assert.Equal("Still qualifies: 8 of 9 apply, at least 7 in every 9", PaperBooks.FundamentalsTonight(8, 9, 7));
        Assert.Equal("No longer qualifies: 6 of 9 apply, under 7 in every 9", PaperBooks.FundamentalsTonight(6, 9, 7));
        Assert.Equal("No longer qualifies: 5 of 7 apply, under 7 in every 9", PaperBooks.FundamentalsTonight(5, 7, 7));
        Assert.Equal("Sold at the reshuffle if it no longer qualifies, next on 1 Dec", PaperBooks.QualitySells(new DateOnly(2026, 12, 1)));
        Assert.Equal("Sold at the reshuffle if it no longer leads its sector, next on 1 Dec", PaperBooks.HeavyweightSells(new BookSales(), new DateOnly(2026, 12, 1)));
        Assert.Equal("Sold on a close under its 200-day average", PaperBooks.HeavyweightSells(new BookSales(false, true), new DateOnly(2026, 12, 1)));
        Assert.Equal("Sold at the reshuffle if it no longer leads its sector or on a close under its 200-day average, next on 1 Dec", PaperBooks.HeavyweightSells(new BookSales(true, true), new DateOnly(2026, 12, 1)));

        PaperAccountSource Book(string family, string ticker) =>
            new("list-" + family, family, PaperAccountView.Live, "Live", "the live rule", null, true, [(Holding(ticker), null)], new DateOnly(2026, 11, 2));
        PaperAccountView View(PaperAccountSource source) =>
            new(source.Key, source.Family, PaperAccountView.Live, "Live", source.Words, "within luck", null, MarkRenderer.LoopPoints, [], new PaperWalk([(night, 100_000m)], [new PaperTaken(source.Trades[0].Trade, 45, null)], 1, 0, 0, 0.0, 0.0, null, null, night, [(night, 0.0)]), 1, 0, null, source.Since);

        var improving = Book("improving", "FTNT");
        var quality = Book("quality", "MGM");
        var books = new Dictionary<string, EquityBrief.Api.Reading.PaperBookLine>(StringComparer.Ordinal)
        {
            ["improving"] = new(PaperBooks.FundamentalsSells(7, 126), new Dictionary<string, string>(StringComparer.Ordinal) { ["FTNT"] = PaperBooks.FundamentalsTonight(8, 9, 7) }),
            ["quality"] = new(PaperBooks.QualitySells(new DateOnly(2026, 12, 1)), new Dictionary<string, string>(StringComparer.Ordinal) { ["MGM"] = "Still qualifies." }),
        };
        var built = EquityBrief.Api.Reading.PaperScreen.Page([improving, quality], [View(improving), View(quality)], night, [night], (_, _) => 110m, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, "improving", "SPY", _ => null, null, books);
        var page = PaperPageOf(built);

        Assert.Contains("<td class=\"pb-sells\" colspan=\"2\" data-sells>Sells when a filing drops it below 7 in every 9 of the checks that apply, or after 126 trading days</td>", page, StringComparison.Ordinal);
        Assert.Contains("<td class=\"pb-sells\" colspan=\"2\" data-sells>Sold at the reshuffle if it no longer qualifies, next on 1 Dec</td>", page, StringComparison.Ordinal);
        Assert.Contains(">Still qualifies: 8 of 9 apply, at least 7 in every 9</span>", page, StringComparison.Ordinal);
        Assert.Contains(">Still qualifies.</span>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Not read tonight", page, StringComparison.Ordinal);
    }

    // A Fundamentals holding was drawn with its stop at none while its account sells it by the stop its own exit placed. Every
    // page draws a trade as its account sells it: a book holding whose exit placed a stop draws that stop and its take-profit,
    // and one whose exit placed none still draws how its rule sells it.
    // see: Every page draws the stop an account sells a trade by, a book holding's the one its own exit placed
    [Fact]
    public void ABookHoldingIsDrawnWithTheStopItsAccountSellsItBy()
    {
        var night = new DateOnly(2026, 12, 4);
        var bought = new DateOnly(2026, 12, 3);
        var held = new PaperTrade("DCI", bought, 85m, null, null, null, 0m, 1, 22, Listed: new DateOnly(2026, 12, 2)) { Target = 96.5m, ExitStop = 81.3883m };
        var quality = new PaperTrade("MGM", bought, 40m, null, null, null, 0m, 1, 22, Listed: new DateOnly(2026, 12, 2));

        Assert.Equal(81.3883m, held.AsSold().Stop);
        Assert.Equal(held with { Stop = 81.3883m }, held.AsSold());
        Assert.Same(quality, quality.AsSold());

        PaperAccountSource Book(string family, PaperTrade trade) =>
            new("list-" + family, family, PaperAccountView.Live, "Live", "the live rule", null, true, [(trade, null)], new DateOnly(2026, 12, 2));
        PaperAccountView View(PaperAccountSource source) =>
            new(source.Key, source.Family, PaperAccountView.Live, "Live", source.Words, "within luck", null, MarkRenderer.LoopPoints, [], new PaperWalk([(night, 100_000m)], [new PaperTaken(source.Trades[0].Trade, 45, null)], 1, 0, 0, 0.0, 0.0, null, null, night, [(night, 0.0)]), 1, 0, null, source.Since);

        var (improving, books) = (Book("improving", held), Book("quality", quality));
        var lines = new Dictionary<string, EquityBrief.Api.Reading.PaperBookLine>(StringComparer.Ordinal)
        {
            ["improving"] = new(PaperBooks.FundamentalsSells(7, 126), new Dictionary<string, string>(StringComparer.Ordinal) { ["DCI"] = PaperBooks.FundamentalsTonight(8, 9, 7) }),
            ["quality"] = new(PaperBooks.QualitySells(new DateOnly(2027, 1, 4)), new Dictionary<string, string>(StringComparer.Ordinal)),
        };
        var built = EquityBrief.Api.Reading.PaperScreen.Page([improving, books], [View(improving), View(books)], night, [night], (_, _) => 86m, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, "improving", "SPY", _ => null, null, lines);
        var dci = Assert.Single(built.Open, trade => trade.Ticker == "DCI");
        var mgm = Assert.Single(built.Open, trade => trade.Ticker == "MGM");

        Assert.Equal((81.3883m, 96.5m, (string?)null), (dci.Stop, dci.Target, dci.Sells));
        Assert.Equal((81.3883m, PaperBooks.FundamentalsTonight(8, 9, 7)), (dci.Open?.Stop, dci.Open?.Standing));

        // Closed under the stop on the night, it says so in its rule's words' place, as its account sells it at the next open.
        var under = EquityBrief.Api.Reading.PaperScreen.Page([improving, books], [View(improving), View(books)], night, [bought, night], (_, day) => day == night ? 80m : 86m, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, "improving", "SPY", _ => null, null, lines);

        Assert.True(PaperAccount.IsClosedUnder(Assert.Single(under.Open, trade => trade.Ticker == "DCI").Open?.Standing));
        Assert.Equal(((decimal?)null, PaperBooks.QualitySells(new DateOnly(2027, 1, 4))), (mgm.Stop, mgm.Sells));

        var page = PaperPageOf(built);

        Assert.Contains("<td class=\"r num\">81.39</td>", page, StringComparison.Ordinal);
        Assert.Contains("<td class=\"r num\">96.50</td>", page, StringComparison.Ordinal);
        Assert.DoesNotContain(PaperBooks.FundamentalsSells(7, 126), page, StringComparison.Ordinal);
        Assert.Contains("<td class=\"pb-sells\" colspan=\"2\" data-sells>" + PaperBooks.QualitySells(new DateOnly(2027, 1, 4)) + "</td>", page, StringComparison.Ordinal);
    }

    // On 2026-11-06 What the versions did differently drew each row with no start, the live rule's day only under the
    // pointer. The live rule's row says its record since its account's day, and each version's that it trades since its own.
    // see: Each row of what the versions did differently gives its start, the live rule's record since and each version's trading since
    [Fact]
    public void EachRowOfWhatTheVersionsDidDifferentlyGivesItsStart()
    {
        PaperAccountView Row(string key, string standing, DateOnly since) =>
            new(key, "pullback", standing, standing == PaperAccountView.Live ? "Live" : "V1", "words", "within luck", null, "risks", [], null, 2, 0, null, since, Short: standing == PaperAccountView.Live ? "Live rule" : "V1", Overlap: new PaperOverlap(2, 1, 1));

        var page = new PaperPageView([Row("list-pullback", PaperAccountView.Live, new DateOnly(2026, 11, 3)), Row("v1", PaperAccountView.Variant, new DateOnly(2026, 11, 2))], [], [], [], new PaperNotBought([]), [], null);
        var drawn = WebUtility.HtmlDecode(new MarkRenderer().PaperVariants(page, new PaperLink("500"), "pullback"));

        Assert.Contains("<span class=\"pv-since\" data-since=\"2026-11-03\">record since 3 Nov</span>", AccountRowOf(drawn, "list-pullback"), StringComparison.Ordinal);
        Assert.Contains("<span class=\"pv-since\" data-since=\"2026-11-02\">trading since 2 Nov</span>", AccountRowOf(drawn, "v1"), StringComparison.Ordinal);
    }

    // On 2026-11-06 the S&P 500's pullback drew a table of nine rows of zeros, its rule and eight versions, none marked by how
    // it reaches against the rule. Each version is marked from the direction of each setting it changes, worked here over
    // the S&P 500 swing filter's eight as the register holds them, and a family with no trade at all says why in one line.
    // see: A version is marked as narrowing or widening its live rule by the direction of each setting it changes
    [Fact]
    public void EachVersionIsMarkedByItsReachAndAFamilyWithNoTradeSaysWhyInOneLine()
    {
        IReadOnlyDictionary<string, double> live = new Dictionary<string, double>(StringComparer.Ordinal) { ["bestOf"] = 0, ["depthHigh"] = 5, ["arrivalSessions"] = 3, ["strengthFloor"] = 0.5, ["marketGate"] = 1, ["trade"] = 2 };

        IReadOnlyDictionary<string, double> With(string setting, double value) => new Dictionary<string, double>(live, StringComparer.Ordinal) { [setting] = value };

        // The best 3 a night, 1 to 3 moves down, turning up within 1, stronger than 66.7% and a business not deteriorating each
        // only remove trades; the market check off and the plan at the nearest bands can take trades the rule cannot.
        Assert.Equal(VersionReachKind.Narrows, VersionReach.Of("pullback", live, With("bestOf", 3)));
        Assert.Equal(VersionReachKind.Narrows, VersionReach.Of("pullback", live, With("depthHigh", 3)));
        Assert.Equal(VersionReachKind.Narrows, VersionReach.Of("pullback", live, With("arrivalSessions", 1)));
        Assert.Equal(VersionReachKind.Narrows, VersionReach.Of("pullback", live, With("strengthFloor", 2.0 / 3)));
        Assert.Equal(VersionReachKind.Narrows, VersionReach.Of("pullback", live, With("skipDeteriorating", 1)));
        Assert.Equal(VersionReachKind.Widens, VersionReach.Of("pullback", live, With("marketGate", 0)));
        Assert.Equal(VersionReachKind.Widens, VersionReach.Of("pullback", live, With("trade", 1)));

        // A target alone sells the same picks differently, an order alone takes them in another order, the dip's trend between
        // its two averages widens, a larger book widens, a setting the table does not know is unread, and a change that
        // narrows one setting and widens another widens.
        Assert.Equal(VersionReachKind.SoldDifferently, VersionReach.Of("drift", new Dictionary<string, double> { ["targetRiskMultiple"] = 2.5 }, new Dictionary<string, double> { ["targetRiskMultiple"] = 3 }));
        Assert.Equal(VersionReachKind.Reordered, VersionReach.Of("breakout", new Dictionary<string, double>(), new Dictionary<string, double> { ["order_expected"] = 1 }));
        Assert.Equal(VersionReachKind.Widens, VersionReach.Of("dip", new Dictionary<string, double> { ["trend"] = 50 }, new Dictionary<string, double> { ["trend"] = 200 }));
        Assert.Equal(VersionReachKind.Widens, VersionReach.Of("quality", new Dictionary<string, double> { ["book"] = 10 }, new Dictionary<string, double> { ["book"] = 20 }));
        Assert.Equal(VersionReachKind.Unread, VersionReach.Of("pullback", live, With("somethingNew", 1)));
        Assert.Equal(VersionReachKind.Widens, VersionReach.Of("pullback", live, new Dictionary<string, double>(live) { ["depthHigh"] = 3, ["marketGate"] = 0 }));

        // A market check turned on raises its floor and names the breadth it reads together, and narrows: the breadth it
        // names moves with the floor and is not read apart from it. The same breadth swapped with the floor standing widens.
        Assert.Equal(VersionReachKind.Narrows, VersionReach.Of("drift", new Dictionary<string, double> { ["breadthFloor"] = 0, ["largeBreadth"] = 2 }, new Dictionary<string, double> { ["breadthFloor"] = 0.4, ["largeBreadth"] = 0 }));
        Assert.Equal(VersionReachKind.Widens, VersionReach.Of("drift", new Dictionary<string, double> { ["breadthFloor"] = 0.4, ["largeBreadth"] = 0 }, new Dictionary<string, double> { ["breadthFloor"] = 0.4, ["largeBreadth"] = 1 }));

        PaperAccountView Row(string key, string standing, VersionReachKind? reach, int trades) =>
            new(key, "pullback", standing, standing == PaperAccountView.Live ? "Live" : key, "words", "within luck", null, "risks", [], null, trades, 0, null, new DateOnly(2026, 11, 3), Short: key, Overlap: new PaperOverlap(trades, 0, trades)) { Reach = reach };

        string Part(params PaperAccountView[] rows) =>
            WebUtility.HtmlDecode(new MarkRenderer().PaperVariants(new PaperPageView(rows, [], [], [], new PaperNotBought([]), [], null), new PaperLink("500"), "pullback"));

        // No trade at all, every version narrowing: one line saying none could trade, and no table.
        var narrowing = Part(Row("list-pullback", PaperAccountView.Live, null, 0), Row("V1", PaperAccountView.Variant, VersionReachKind.Narrows, 0), Row("V2", PaperAccountView.Variant, VersionReachKind.Narrows, 0));

        Assert.Contains(">Bounce in an uptrend has made no trade since its record began on 3 Nov, and each of its versions narrows it, so none could trade either.</p>", narrowing, StringComparison.Ordinal);
        Assert.DoesNotContain("<table class=\"paper-variants\"", narrowing, StringComparison.Ordinal);

        // One widening version: the line counts them.
        Assert.Contains(">Bounce in an uptrend has made no trade since its record began on 3 Nov, and none of its 2 variants has traded either: 1 narrows it and 1 can take trades it cannot.</p>", Part(Row("list-pullback", PaperAccountView.Live, null, 0), Row("V1", PaperAccountView.Variant, VersionReachKind.Narrows, 0), Row("V8", PaperAccountView.Variant, VersionReachKind.Widens, 0)), StringComparison.Ordinal);

        // A family with a trade draws its table, each version marked.
        var traded = Part(Row("list-pullback", PaperAccountView.Live, null, 2), Row("V1", PaperAccountView.Variant, VersionReachKind.Narrows, 1), Row("V8", PaperAccountView.Variant, VersionReachKind.Widens, 3));

        Assert.Contains("<span class=\"pv-reach\" data-reach=\"narrows\">narrows the running revision</span>", AccountRowOf(traded, "V1"), StringComparison.Ordinal);
        Assert.Contains("<span class=\"pv-reach\" data-reach=\"widens\">can take trades the running revision cannot</span>", AccountRowOf(traded, "V8"), StringComparison.Ordinal);

        // Beneath either, how a version is adopted.
        Assert.All(new[] { narrowing, traded }, drawn => Assert.Contains(">A variant is adopted only on your word.</p>", drawn, StringComparison.Ordinal));

        // A version changing a setting whose direction is not read draws no words for it, its name saying what it changes;
        // a family with no trade counts it as one that could add trades or remove them.
        var unread = Part(Row("list-pullback", PaperAccountView.Live, null, 2), Row("V3", PaperAccountView.Variant, VersionReachKind.Unread, 1));

        Assert.DoesNotContain("data-reach=\"unread\"", AccountRowOf(unread, "V3"), StringComparison.Ordinal);
        Assert.Contains("1 narrows it and 1 could add trades or remove them.</p>", Part(Row("list-pullback", PaperAccountView.Live, null, 0), Row("V1", PaperAccountView.Variant, VersionReachKind.Narrows, 0), Row("V3", PaperAccountView.Variant, VersionReachKind.Unread, 0)), StringComparison.Ordinal);
        Assert.DoesNotContain("paper-no-trade", traded, StringComparison.Ordinal);
    }

    // A walk of an account from its first day, at the given returns a session, and one trade so it is drawn.
    static PaperWalk ChartWalk(DateOnly from, params double[] returns) =>
        new(
            [.. returns.Select((made, at) => (from.AddDays(at), 100_000m * (1m + (decimal)made)))],
            [new PaperTaken(new PaperTrade("T", from, 100m, 95m, null, null, 0m, 1), 10, null)],
            1,
            0,
            0,
            returns[^1],
            0.0,
            null,
            null,
            from,
            [.. returns.Select((made, at) => (from.AddDays(at), made))]);

    static PaperAccountView ChartAccount(string family, string standing, DateOnly from, params double[] returns) =>
        new(family, family, standing, standing == PaperAccountView.Live ? "Live" : "V1", family, "within luck", null, "risks", [], ChartWalk(from, returns), 1, 0, null, from);

    // On 2026-11-06 the S&P 500's chart drew every line over one span from 2 Oct, the breakout's from its carried start and
    // no choice of span. Each line starts on its own account's first day, the span from the earliest, and the chart offers
    // every line since it began or the last 30 days.
    // see: The paper chart draws each account from its own first day in its family's colour beside the fund on round gridlines, with an end label on each line
    [Fact]
    public void EachChartLineStartsOnItsOwnDayAndTheSpanIsChosenSinceEachBeganOrTheLast30Days()
    {
        var early = ChartAccount("heavyweight", PaperAccountView.Live, new DateOnly(2026, 10, 1), 0.0, 0.01, 0.02, 0.01);
        var late = ChartAccount("breakout", PaperAccountView.Live, new DateOnly(2026, 11, 2), 0.0, -0.01);
        var link = new PaperLink("500");
        var chart = WebUtility.HtmlDecode(new MarkRenderer().PaperChart([early, late], null, null, link));

        // The span opens on 1 Oct; the breakout's line opens at its own first session, the chart's fifth, and not at the left.
        Assert.Contains("data-from=\"2026-10-01\"", chart, StringComparison.Ordinal);
        var breakout = Regex.Match(chart, "<path class=\"paper-line[^\"]*\" data-account=\"breakout\"[^>]* d=\"M([0-9.]+),").Groups[1].Value;
        var heavy = Regex.Match(chart, "<path class=\"paper-line[^\"]*\" data-account=\"heavyweight\"[^>]* d=\"M([0-9.]+),").Groups[1].Value;

        Assert.True(double.Parse(breakout, System.Globalization.CultureInfo.InvariantCulture) > double.Parse(heavy, System.Globalization.CultureInfo.InvariantCulture), "the breakout's line opens where the heavyweights' does");

        // The two spans, kept in the link; the last 30 days leave the heavyweights' October sessions out.
        Assert.Contains("<a class=\"chip\" data-filter=\"span\" href=\"#/paper/accounts?universe=500\" aria-pressed=\"true\">Since each began</a>", chart, StringComparison.Ordinal);
        Assert.Contains("<a class=\"chip\" data-filter=\"span\" href=\"#/paper/accounts?universe=500&span=30\" aria-pressed=\"false\">Last 30 days</a>", chart, StringComparison.Ordinal);

        var recent = WebUtility.HtmlDecode(new MarkRenderer().PaperChart([early, late], null, null, link with { Recent = true }));

        Assert.Contains("data-from=\"2026-11-02\" data-to=\"2026-11-03\" data-span=\"30\"", recent, StringComparison.Ordinal);
    }

    // On 2026-11-06 Quality at a fair price's and the Fundamentals family's lines drew in the text colour, white in the dark
    // palette, the stylesheet holding no colour for either, beside the averaged account and the operator's own in it too.
    // Every family's line and its key draw its own colour, and the averaged account alone draws the text colour, thicker.
    // see: The paper chart draws each account from its own first day in its family's colour beside the fund on round gridlines, with an end label on each line
    [Fact]
    public void EveryChartLineDrawsItsFamilysColourAndTheAveragedAccountAloneTheTextColour()
    {
        var css = Stylesheet.Css;

        foreach (var family in BuyOrder.Families)
        {
            Assert.Contains($".paper-line[data-family='{family}']{{stroke:var(--fam-{family})}}", css, StringComparison.Ordinal);
            Assert.Contains($".paper-key-mark[data-family='{family}']{{border-top-color:var(--fam-{family})}}", css, StringComparison.Ordinal);
        }

        // Of the rules that colour a line, the averaged account's alone is the text colour, and thicker than a family's.
        Assert.Equal(
            [".paper-line[data-standing='combined']{stroke:var(--ink);stroke-width:3}"],
            Regex.Matches(css, @"\.paper-line[^{]*\{[^}]*stroke:var\(--ink\)[^}]*\}").Select(match => match.Value));
        Assert.Contains(".paper-line[data-standing='you']{stroke:var(--accent)}", css, StringComparison.Ordinal);

        // Drawn, each line carries its family, the quality and Fundamentals lines among them.
        var chart = new MarkRenderer().PaperChart([ChartAccount("quality", PaperAccountView.Live, new DateOnly(2026, 11, 2), 0.0, 0.01), ChartAccount("improving", PaperAccountView.Live, new DateOnly(2026, 11, 2), 0.0, -0.01)], null);

        Assert.Contains("data-account=\"quality\" data-family=\"quality\"", chart, StringComparison.Ordinal);
        Assert.Contains("data-account=\"improving\" data-family=\"improving\"", chart, StringComparison.Ordinal);
    }

    // On 2026-11-06 the chart drew no line of the index's fund. It draws the fund as a dashed grey line over the chart's
    // days, from its close on the span's first day, with a key of its own.
    // see: The paper chart draws each account from its own first day in its family's colour beside the fund on round gridlines, with an end label on each line
    [Fact]
    public void TheChartDrawsTheIndexsFundAsADashedGreyLineOverTheSameDaysWithItsKey()
    {
        var from = new DateOnly(2026, 11, 2);
        var account = ChartAccount("breakout", PaperAccountView.Live, from, 0.0, 0.01, 0.02);
        (DateOnly, decimal)[] closes = [(from.AddDays(-1), 490m), (from, 500m), (from.AddDays(1), 495m), (from.AddDays(2), 510m)];
        var chart = WebUtility.HtmlDecode(new MarkRenderer().PaperChart([account], null, null, null, closes, "SPY"));
        var line = Regex.Match(chart, "<path class=\"paper-line paper-fund\" data-account=\"fund\" data-standing=\"fund\" d=\"([^\"]+)\">").Groups[1].Value;

        // Three points from 2 Nov, the close before the span left out: 0, -1% and +2%, its last level with the account's.
        Assert.Equal(3, line.Split(' ').Length);
        Assert.Equal(Regex.Match(chart, "data-account=\"breakout\"[^>]* d=\"[^\"]* L([0-9.]+,[0-9.]+)\"").Groups[1].Value, line.Split(' ')[^1][1..]);
        Assert.Contains("<span class=\"paper-key-mark\" data-standing=\"fund\"></span>SPY, the index's fund</button>", chart, StringComparison.Ordinal);
        Assert.Contains(".paper-line.paper-fund{stroke:var(--muted);stroke-dasharray:6 4;stroke-width:1.6}", Stylesheet.Css, StringComparison.Ordinal);
    }

    // On 2026-11-06 the chart drew its zero line unlabelled, its top and bottom figures and its first and last dates alone,
    // and no line said whose it was or where it stood. It draws gridlines at round steps with nought labelled, a date each
    // week, and each line ending in its name and latest return, the labels moved apart where two would overlap.
    // see: The paper chart draws each account from its own first day in its family's colour beside the fund on round gridlines, with an end label on each line
    [Fact]
    public void TheChartDrawsRoundGridlinesALabelledZeroWeeklyDatesAndAnEndLabelOnEachLine()
    {
        // From -2.2% to +3.1% steps of 1 give six, from -3 to +4; from -0.4% to 0, steps of 0.1; a flat span one either side.
        Assert.Equal((-3.0, 4.0, 1.0), MarkRenderer.RoundSteps(-2.2, 3.1));
        Assert.Equal((-0.4, 0.0, 0.1), Rounded(MarkRenderer.RoundSteps(-0.4, 0)));
        Assert.Equal((-1.0, 1.0, 1.0), MarkRenderer.RoundSteps(0, 0));

        static (double, double, double) Rounded((double Low, double High, double Step) steps) => (Math.Round(steps.Low, 9), Math.Round(steps.High, 9), Math.Round(steps.Step, 9));

        // Two lines ending within a label's height are moved apart by it, and the one above stays above.
        var spread = MarkRenderer.Spread([("a", "pullback", "live", "A", 100), ("b", "drift", "live", "B", 104)], 16, 232);

        Assert.Equal([("a", 100.0), ("b", 113.0)], spread.Select(end => (end.Key, end.Y)));

        // Over three weeks the chart draws a date each week, gridlines at whole per cents with nought labelled, and the two
        // lines' end labels with their latest returns, 13 apart where their ends fall together.
        var from = new DateOnly(2026, 10, 19);
        var drift = ChartAccount("drift", PaperAccountView.Live, from, [.. Enumerable.Range(0, 15).Select(at => at * 0.001)]);
        var breakout = ChartAccount("breakout", PaperAccountView.Live, from, [.. Enumerable.Range(0, 15).Select(at => at * 0.00105)]);
        var chart = WebUtility.HtmlDecode(new MarkRenderer().PaperChart([drift, breakout], null));

        Assert.Contains("<text class=\"paper-axis paper-zero-label\"", chart, StringComparison.Ordinal);
        Assert.Contains(">0%</text>", chart, StringComparison.Ordinal);
        Assert.Equal(["2026-10-19", "2026-10-26", "2026-11-02"], Regex.Matches(chart, "data-date=\"([0-9-]+)\"").Select(match => match.Groups[1].Value));
        Assert.True(Regex.Matches(chart, "<line class=\"paper-grid\"").Count >= 1);
        Assert.Contains(">Strong earnings +1.4%</text>", chart, StringComparison.Ordinal);
        Assert.Contains(">Breakout +1.5%</text>", chart, StringComparison.Ordinal);
        var ends = Regex.Matches(chart, "<text class=\"paper-end\"[^>]* y=\"([0-9.]+)\">").Select(match => double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).Order().ToArray();

        Assert.True(ends[1] - ends[0] >= MarkRenderer.EndGap - 0.1, "two end labels overlap");
    }

    // On 2026-11-06 the chart drew no hover box, each line's name under the pointer alone. Each session carries a band
    // whose day and lines' returns the page's script draws in a box above the chart.
    // see: The paper chart draws each account from its own first day in its family's colour beside the fund on round gridlines, with an end label on each line
    [Fact]
    public void TheChartsHoverBoxGivesTheDayAndEachLinesReturnOnIt()
    {
        var from = new DateOnly(2026, 11, 2);
        var chart = WebUtility.HtmlDecode(new MarkRenderer().PaperChart(
            [ChartAccount("drift", PaperAccountView.Live, from, 0.0, 0.012), ChartAccount("breakout", PaperAccountView.Live, from.AddDays(1), -0.005)],
            null,
            null,
            null,
            [(from, 500m), (from.AddDays(1), 490m)],
            "SPY"));
        var bands = Regex.Matches(chart, "<rect class=\"paper-hit\" data-day=\"([^\"]+)\" data-tip=\"([^\"]+)\"").Select(match => (match.Groups[1].Value, match.Groups[2].Value)).ToArray();

        // A band a session: on 2 Nov the drift and the fund, on 3 Nov the drift, the breakout from its first day and the fund.
        Assert.Equal(
            [
                ("Mon 2 Nov 2026", "Strong earnings|0.0%|drift|live;SPY|0.0%|fund|fund"),
                ("Tue 3 Nov 2026", "Strong earnings|+1.2%|drift|live;Breakout|-0.5%|breakout|live;SPY|-2.0%|fund|fund"),
            ],
            bands);
        Assert.Contains("<div class=\"paper-tip\" role=\"status\" hidden></div>", chart, StringComparison.Ordinal);

        // The page's script draws the box off the band the pointer is over.
        var shell = new SinglePageApp().Shell("EquityBrief");

        Assert.Contains("event.target.closest('.paper-chart .paper-hit')", shell, StringComparison.Ordinal);
        Assert.Contains("band.getAttribute('data-tip')", shell, StringComparison.Ordinal);
    }

    // On 2026-11-06 the S&P 500's pullback, with no trade since 3 Nov, drew a flat line at 0% across the chart. An account
    // with no trade draws no line, and its key says it has no trades yet.
    // see: The paper chart draws each account from its own first day in its family's colour beside the fund on round gridlines, with an end label on each line
    [Fact]
    public void AnAccountWithNoTradeDrawsNoLineAndItsKeySaysNoTradesYet()
    {
        var from = new DateOnly(2026, 11, 3);
        var idle = new PaperAccountView("pullback", "pullback", PaperAccountView.Live, "Live", "pullback", "within luck", null, "risks", [], new PaperWalk([(from, 100_000m), (from.AddDays(1), 100_000m)], [], 0, 0, 0, 0.0, 0.0, null, null, from, [(from, 0.0), (from.AddDays(1), 0.0)]), 0, 0, null, from);
        var chart = WebUtility.HtmlDecode(new MarkRenderer().PaperChart([idle, ChartAccount("drift", PaperAccountView.Live, from, 0.0, 0.01)], null));

        Assert.DoesNotContain("data-account=\"pullback\"", chart, StringComparison.Ordinal);
        Assert.DoesNotContain("data-end=\"pullback\"", chart, StringComparison.Ordinal);
        Assert.Contains("<span class=\"paper-key paper-key-none\" data-none=\"pullback\" data-family=\"pullback\" data-standing=\"live\"><span class=\"paper-key-mark\" data-family=\"pullback\" data-standing=\"live\"></span>Bounce in an uptrend, its starting settings, no trades yet</span>", chart, StringComparison.Ordinal);
        Assert.Contains("data-account=\"drift\"", chart, StringComparison.Ordinal);

        // With no account holding a trade, no chart, and each key still saying so.
        var none = WebUtility.HtmlDecode(new MarkRenderer().PaperChart([idle], null));

        Assert.Contains("data-paper-chart=\"none\">No account has a trade to draw yet.", none, StringComparison.Ordinal);
        Assert.Contains("Bounce in an uptrend, its starting settings, no trades yet", none, StringComparison.Ordinal);
    }

    // Read back on 5152 at a true 390 on 2026-11-07, the chart drew its whole width into the phone's, its axis, dates and end
    // labels about four pixels high. At a width under the chart's own it keeps a width its labels read at nine pixels or more,
    // and scrolls inside its own frame as a table does, the page never wider than the phone.
    // see: The paper chart draws each account from its own first day in its family's colour beside the fund on round gridlines, with an end label on each line
    [Fact]
    public void ThePaperChartKeepsItsLabelsLegibleAtAPhonesWidth()
    {
        var from = new DateOnly(2026, 11, 3);
        var chart = new MarkRenderer().PaperChart([ChartAccount("drift", PaperAccountView.Live, from, 0.0, 0.01)], null);
        var drawn = double.Parse(Regex.Match(chart, "<svg viewBox=\"0 0 ([0-9.]+) ").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var narrow = Regex.Match(Stylesheet.Css, @"@media \(max-width:(\d+)px\)\{\.paper-chart\{overflow-x:auto\}\.paper-chart svg\{width:(\d+)px;max-width:none\}\}");

        Assert.True(narrow.Success);

        var kept = double.Parse(narrow.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);

        foreach (var label in new[] { "paper-axis", "paper-end" })
        {
            var size = double.Parse(Regex.Match(Stylesheet.Css, $@"\.{label}\{{font-size:(\d+)px").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

            Assert.True(size * kept / drawn >= 9, $"{label} reads at {size * kept / drawn:0.0}px");
        }

        Assert.True(kept < drawn && int.Parse(narrow.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) >= kept);
    }

    // Read back at a true 390 on 2026-11-07, the chart scrolled inside its frame opened on its oldest day, each line's end and
    // its label off the screen to the right. Every time a screen is drawn, on the read surface and on the read-only copy, the
    // page's script scrolls each paper chart's frame to its right-hand end after it places the page, so a phone opens it on
    // the newest day; a frame the chart fits has nothing to scroll.
    // see: The paper chart opens scrolled to its newest day where it is wider than the screen
    [Fact]
    public async Task ThePaperChartOpensOnItsNewestDayAtAPhonesWidth()
    {
        Assert.Equal("for (const wide of screen.querySelectorAll('.paper-chart')) { wide.scrollLeft = wide.scrollWidth; }", MarkRenderer.PaperChartToNewest);

        using var store = new TemporaryStore().Migrated();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var shell = await client.GetStringAsync("/");
        Assert.Matches(new Regex(@"function settle\(view, hash, query\) \{.*?else \{ scrollTo\(0, 0\); \}\s*" + Regex.Escape(MarkRenderer.PaperChartToNewest) + @"\s*keptPlace = null;", RegexOptions.Singleline), shell);
        Assert.Single(Regex.Matches(shell, Regex.Escape(MarkRenderer.PaperChartToNewest)));

        var copied = EquityBrief.Web.Cloudflare.SiteCopy.Shell(new DateOnly(2026, 11, 6), new Dictionary<string, string>());

        Assert.Matches(new Regex(@"async function show\(\) \{.*?scrollTo\(0, 0\);\s*" + Regex.Escape(MarkRenderer.PaperChartToNewest) + @"\s*(?:if \(route\.startsWith[^\n]*\s*)?(?:if \(location\.hash\.includes[^\n]*\s*)?ldSettle\(\);\s*carousels\(\);\s*paintTheme\(\);\s*\}", RegexOptions.Singleline), copied);
        Assert.Single(Regex.Matches(copied, Regex.Escape(MarkRenderer.PaperChartToNewest)));
    }
}
