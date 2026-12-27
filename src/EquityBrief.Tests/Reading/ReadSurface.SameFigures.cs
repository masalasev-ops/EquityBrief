using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Each strategy's figures as Accounts, its own page, Home and the page on whether each is worth running draw them, read off the pages
// themselves and held to each other on each index; a difference of each kind planted in a page and named in plain words; and the shares
// two pages draw of one order.
// see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
public partial class ReadSurface
{
    // An account of $100,000 with so many trades of 10 shares bought at $100.00, no cost to trade: the first made all it made and each of
    // the others stands where it was bought.
    static PaperStatement StoodAt(int closed, int open, decimal made, double? fund = null, decimal? against = null)
    {
        StatementTrade[] trades =
        [
            .. Enumerable.Range(0, closed + open).Select(at => new StatementTrade(
                new PaperTrade($"S{at}", new DateOnly(2026, 11, 17), 100m, 90m, at < closed ? new DateOnly(2026, 11, 20) : null, at < closed ? 100m : null, null, 1),
                10,
                1_000m,
                at == 0 ? 1_000m + made : 1_000m,
                at >= closed,
                true)),
        ];
        var account = 100_000m + made;

        return new PaperStatement(100_000m, account, account - trades.Where(trade => trade.Open).Sum(trade => trade.Worth), trades, fund) { StocksAgainst = against };
    }

    // A strategy's row of Home's table, each cell after the heading it stands under on a phone.
    static string[] HomeRowSaid(string home, string family)
    {
        var row = Regex.Match(home, $"<tr data-family=\"{family}\".*?</tr>", RegexOptions.Singleline).Value;

        return
        [
            .. Regex.Matches(row, "<td[^<>]* data-h=\"(?<heading>[^\"]*)\"[^<>]*>(?<words>.*?)</td>", RegexOptions.Singleline)
                .Select(cell => WebUtility.HtmlDecode(cell.Groups["heading"].Value) + ": " + Words(cell.Groups["words"].Value).Trim()),
        ];
    }

    // The pages the check reads of one index, as they are sent or as their routes draw them.
    static async Task<FiguresProof.DrawnPages> PagesOfFigures(TemporaryStore store, UniverseChoice size, IReadOnlyList<string> strategies, bool asSent)
    {
        using var host = new Host(store.Root, asSent: asSent);
        using var client = host.CreateClient();
        var on = $"?{Universes.Query}={size.Word}";
        var own = new List<string>();

        foreach (var family in strategies)
        {
            own.Add(await client.GetStringAsync("/screens/paper/rule/" + family + on));
        }

        return new FiguresProof.DrawnPages(
            await client.GetStringAsync("/screens/paper/accounts" + on),
            own,
            await client.GetStringAsync("/screens/home" + on),
            await client.GetStringAsync(SinglePageApp.WorthScreen),
            await client.GetStringAsync("/screens/paper/orders" + on),
            await client.GetStringAsync("/screens/tonight" + on),
            await client.GetStringAsync("/screens/paper/closed" + on),
            await client.GetStringAsync("/screens/run" + on));
    }

    // A page with one figure drawn otherwise wherever it draws it, and with its mark taken off.
    internal static string Redrawn(string html, string of, string drawn)
    {
        var changed = Regex.Replace(html, $"(<(?<tag>[a-z]+)\\b[^<>]*\\bdata-same=\"{Regex.Escape(of)}\"[^<>]*>).*?(</\\k<tag>>)", match => match.Groups[1].Value + drawn + match.Groups[2].Value, RegexOptions.Singleline);

        Assert.NotEqual(html, changed);

        return changed;
    }

    static string Unmarked(string html, string of)
    {
        var changed = html.Replace($" data-same=\"{of}\"", string.Empty, StringComparison.Ordinal);

        Assert.NotEqual(html, changed);

        return changed;
    }

    static readonly string[] FiguresStrategies = [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, DipRule.Name, HeavyweightRule.Name, QualityRule.Name, ImprovingRule.Name];

    // The S&P 400's constructed week: its Bounce holds seven trades, two of them bought again while their stocks were held, its Breakout one,
    // and nothing else on any index has traded. Its fund closed on every day from the one before the first buy, so each trade is set beside it
    // from its own buy.
    static async Task<TemporaryStore> WeekBesideItsFund()
    {
        var store = await PaperIndexStore();

        BoughtAgainWhileHeld(store);
        store.Execute("INSERT INTO market_bar (series, session_date, open, high, low, close, run_id) VALUES ('IJH', '2026-09-25', '50', '50', '50', '50', 'test'), ('IJH', '2026-09-29', '50', '50', '50', '50', 'test'), ('IJH', '2026-09-30', '50.5', '50.5', '50.5', '50.5', 'test'), ('IJH', '2026-10-01', '50.5', '50.5', '50.5', '50.5', 'test');");

        return store;
    }

    // Every page draws the same of each strategy on each index, and each planted difference is told once with what each page says.
    [Fact]
    public async Task EveryPageDrawsTheSameFiguresOfEachStrategyAndEachPlantedDifferenceIsNamedInPlainWords()
    {
        using var store = await WeekBesideItsFund();

        foreach (var asSent in new[] { false, true })
        {
            foreach (var size in Universes.Offered)
            {
                string[] apart = [.. FiguresProof.Of(size.Code, FiguresStrategies, await PagesOfFigures(store, size, FiguresStrategies, asSent)).Select(line => line.Words)];

                Assert.True(apart.Length == 0, $"{size.Name}, {(asSent ? "as sent" : "as drawn")}:\n{string.Join("\n", apart)}");
            }
        }

        var drawn = await PagesOfFigures(store, Universes.Of("400"), FiguresStrategies, asSent: true);
        var own = drawn.Own.ToArray();
        var held = FiguresProof.Read(FiguresProof.Own, own[0]).Figures.Distinct().ToDictionary(figure => figure.Name, figure => figure.Drawn);

        // Every figure a strategy with trades is compared by stands on its own page, the rule's own result among them, and none of what its
        // one waiting order would cost, since it buys at whatever price its stock opens at.
        Assert.Equal(
            [SameFigures.AccountAgainst, SameFigures.Cash, SameFigures.Closed, SameFigures.Fund, SameFigures.Made, SameFigures.Now, SameFigures.Open, SameFigures.Return, SameFigures.RuleReturn, SameFigures.Since, SameFigures.StocksAgainst, SameFigures.Waiting],
            held.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(("4", "3", "28 Sep", "+2.0%"), (held[SameFigures.Open], held[SameFigures.Closed], held[SameFigures.Since], held[SameFigures.Fund]));

        string[] Named(FiguresProof.DrawnPages pages) => [.. FiguresProof.Of("MID", FiguresStrategies, pages).Select(line => line.Words)];

        FiguresProof.DrawnPages OnItsOwnPage(string page) => drawn with { Own = [page, .. own[1..]] };

        string Bounce(string figure) => $"MID {SetupFamilies.Pullback} {figure}";

        const string Opening = "Bounce in an uptrend on the S&P 400, ";

        // Trades: Home draws five open where the others draw four, so its own total is eight.
        Assert.Equal(
            [
                Opening + "trades in all: Accounts, its own page and \"Is each strategy worth running?\" say 7; Home says 8.",
                Opening + "open trades: Accounts and its own page say 4; Home says 5.",
            ],
            Named(drawn with { Home = Redrawn(drawn.Home, Bounce(SameFigures.Open), "5") }));

        // Money, a return, the day it counts from and the fund's figure, each on one page.
        Assert.Equal(
            [$"{Opening}money made or lost: Accounts, Home and \"Is each strategy worth running?\" say {held[SameFigures.Made]}; its own page says +$1."],
            Named(OnItsOwnPage(Redrawn(own[0], Bounce(SameFigures.Made), "+$1"))));
        Assert.Equal(
            [$"{Opening}return: Accounts and its own page say {held[SameFigures.Return]}; Home says +9.9%."],
            Named(drawn with { Home = Redrawn(drawn.Home, Bounce(SameFigures.Return), "+9.9%") }));
        Assert.Equal(
            [Opening + "the day it counts from: Accounts says 29 Sep; its own page and Home say 28 Sep."],
            Named(drawn with { Accounts = Redrawn(drawn.Accounts, Bounce(SameFigures.Since), "29 Sep") }));
        Assert.Equal(
            [Opening + "the fund over the same days: Accounts says +3.0%; its own page and Home say +2.0%."],
            Named(drawn with { Accounts = Redrawn(drawn.Accounts, Bounce(SameFigures.Fund), "+3.0%") }));

        // A figure one page stops drawing, and the count of trades on every page at once, which no page can then agree on.
        Assert.Equal(
            [$"{Opening}its whole account against the fund: Accounts, its own page and \"Is each strategy worth running?\" say {held[SameFigures.AccountAgainst]}; Home does not say."],
            Named(drawn with { Home = Unmarked(drawn.Home, Bounce(SameFigures.AccountAgainst)) }));
        Assert.Contains(
            Opening + "trades in all: Accounts, its own page and Home do not say.",
            FiguresProof.Of("MID", FiguresStrategies, new FiguresProof.DrawnPages(string.Empty, [], string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty)).Select(line => line.Words));

        // The page on whether each is worth running with no row on it, where the others say trades stand.
        Assert.Contains(Opening + "trades in all: Accounts, its own page and Home say 7; \"Is each strategy worth running?\" does not say.", Named(drawn with { Worth = string.Empty }));

        // The accounts together, on Accounts and Home.
        Assert.Equal(
            ["The strategies together on the S&P 400, the day it counts from: Accounts says 28 Sep; Home says 1 Dec."],
            Named(drawn with { Home = Redrawn(drawn.Home, $"MID {SameFigures.Together} {SameFigures.Since}", "1 Dec") }));

        // A line about an account names no stock and is of its index.
        Assert.All(FiguresProof.Of("MID", FiguresStrategies, drawn with { Home = Redrawn(drawn.Home, Bounce(SameFigures.Open), "5") }), line => Assert.Equal(("MID", string.Empty), (line.Index, line.Ticker)));
    }

    // A mark's text is read whatever stands inside it: a link, a count's words, a figure in a cell of its own, words that hold no figure.
    [Fact]
    public void AFigureIsReadOutOfWhateverStandsAroundItAndNoneWhereThePlaceDrawsNone()
    {
        static string[] Drawn(string figure, string html) =>
            [.. FiguresProof.Read(FiguresProof.Accounts, html.Replace("@", $"data-same=\"GSPC quality {figure}\"", StringComparison.Ordinal)).Figures.Select(one => one.Drawn)];

        Assert.Equal(["12"], Drawn(SameFigures.Open, "<span @><a href=\"#/a?b=9\">12 open</a></span>"));
        Assert.Equal(["1,240"], Drawn(SameFigures.Closed, "<span class=\"n\" @>1,240 closed</span> 7"));
        Assert.Equal(["0"], Drawn(SameFigures.Trades, "<td colspan=\"6\" @>No trades yet</td>"));
        Assert.Equal(["-1.4%"], Drawn(SameFigures.Return, "<td @><span class=\"loss\">-1.4%</span><span>of $100,000</span></td>"));
        Assert.Empty(Drawn(SameFigures.Fund, "<td @><span class=\"degraded\">its closes start on 2 Dec 2026</span></td>"));
        Assert.Equal(["-$1,433"], Drawn(SameFigures.StocksAgainst, "<td @>-$1,433</td>"));
        Assert.Equal(["$100,285"], Drawn(SameFigures.Now, "<td data-now=\"1\" @>$100,285</td>"));
        Assert.Equal(["16 Nov"], Drawn(SameFigures.Since, "since <span @>16 Nov</span> 2026"));
        Assert.Empty(Drawn(SameFigures.Since, "<span @>-</span>"));

        // An element of the same kind inside it closes itself and not the mark, and each place a page draws a figure is read.
        Assert.Equal(["3", "4"], Drawn(SameFigures.Waiting, "<div @><div>each of</div> 3 orders</div><p @>4</p>"));

        // Two figures of one strategy on one page that differ are a difference of their own.
        var twice = FiguresProof.Read(FiguresProof.Accounts, "<b data-same=\"GSPC together open\">22</b><b data-same=\"GSPC together open\">39</b><b data-same=\"GSPC together closed\">6</b>");

        Assert.Contains("The strategies together on the S&P 500, open trades: Accounts says 22; Accounts says 39.", FiguresProof.Differences("GSPC", [], [twice]).Select(line => line.Words));
    }

    // Orders that wait on Accounts and a strategy's own page and are left off the pages that list them, and off a page that says it has no
    // list; and strategies none of which has bought, whose page on whether each is worth running owes no figure until one has.
    [Fact]
    public void AStrategysWaitingOrdersAreOwedByEachPageThatListsThemAndItsTradesByTheWorthPageOnceItHasBought()
    {
        const string Quality = "Quality at a fair price on the S&P 500, ";

        static FiguresProof.Page Drawn(string page, params (string Figure, string Said)[] figures) =>
            new(page, [.. figures.Select(one => new FiguresProof.Figure("GSPC", QualityRule.Name, one.Figure, one.Said))]);

        string[] Said(string figure, params FiguresProof.Page[] pages) =>
            [.. FiguresProof.Differences("GSPC", [QualityRule.Name], pages).Select(line => line.Words).Where(words => words.StartsWith(Quality + figure + ": ", StringComparison.Ordinal))];

        FiguresProof.Page accounts = Drawn(FiguresProof.Accounts, (SameFigures.Trades, "2"), (SameFigures.Waiting, "3"), (SameFigures.Cash, "$1,000"));
        FiguresProof.Page own = Drawn(FiguresProof.Own, (SameFigures.Trades, "2"), (SameFigures.Waiting, "3"), (SameFigures.Cash, "$1,000"), (SameFigures.WaitingCost, "$500"));
        FiguresProof.Page Empty(string page) => new(page, []);

        Assert.Equal(
            [
                Quality + "orders waiting: Accounts and its own page say 3; Home, Orders and Plans do not say.",
                Quality + "free cash: Accounts and its own page say $1,000; Home, Orders and Plans do not say.",
                Quality + "what its waiting orders would all cost: its own page says $500; Home, Orders and Plans do not say.",
            ],
            new[] { "orders waiting", "free cash", "what its waiting orders would all cost" }
                .SelectMany(figure => Said(figure, accounts, own, Empty(FiguresProof.Home), Empty(FiguresProof.Orders), Empty(FiguresProof.Plans))));
        Assert.Equal(
            [Quality + "orders waiting: Accounts and its own page say 3; Home does not say."],
            Said("orders waiting", accounts, own, Empty(FiguresProof.Home), Empty(FiguresProof.Orders) with { Without = true }, Empty(FiguresProof.Plans) with { Without = true }));

        string[] Bought(string trades) => Said(
            "trades in all",
            [.. new[] { FiguresProof.Accounts, FiguresProof.Own, FiguresProof.Home }.Select(page => Drawn(page, (SameFigures.Trades, trades))), Empty(FiguresProof.Worth)]);

        Assert.Empty(Bought("0"));
        Assert.Equal([Quality + "trades in all: Accounts, its own page and Home say 2; \"Is each strategy worth running?\" does not say."], Bought("2"));
    }

    // One order drawn with its shares on Plans, Orders and its strategy's page, in a cell of its own and in a line of money, and one drawn
    // on one page alone.
    [Fact]
    public void AnOrderDrawnWithOtherSharesOnAnotherPageIsNamedWithWhatEachSays()
    {
        const string Who = "Quality at a fair price on the S&amp;P 500";

        static string Row(string ticker, string fact, string words) =>
            $"<tr data-key=\"{Who}|{ticker}|2026-12-22\"><td>{ticker}</td><td{SinglePageApp.FactMark(fact)}>{words}</td></tr>";

        var plans = Row("AWK", SinglePageApp.MoneyFact, "65 shares, $9,743, risking $770") + Row("ROP", SinglePageApp.SharesFact, "24");
        var orders = Row("AWK", SinglePageApp.SharesFact, "65") + Row("ROP", SinglePageApp.SharesFact, "1,024") + Row("GWW", SinglePageApp.SharesFact, "9");
        var own = Row("AWK", SinglePageApp.CostFact, "$66") + Row("ROP", SinglePageApp.SharesFact, "24");

        var said = Assert.Single(FiguresProof.Shares("GSPC", [(FiguresProof.Plans, plans), (FiguresProof.Orders, orders), (FiguresProof.Own, own)]));

        Assert.Equal(new PicksProofLine("GSPC", "ROP", "ROP, Quality at a fair price on the S&P 500, placed 22 Dec: Plans and its own page say 24 shares; Orders says 1,024 shares"), said);
        Assert.Empty(FiguresProof.Shares("GSPC", [(FiguresProof.Plans, plans), (FiguresProof.Own, own)]));
    }

    // The night's check asks the pages of itself: over the same store its words end on no mismatch of the pages with each other, and what
    // it finds of them joins its count, its list and the phone's message.
    [Fact]
    public async Task TheNightsCheckReadsEveryPagesFiguresAndCountsADifferenceAsAMismatch()
    {
        using var store = await PaperIndexStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var text = await client.GetStringAsync(PicksProof.Route + "?format=text");

        Assert.Contains(PicksProof.Tally, text, StringComparison.Ordinal);
        Assert.DoesNotContain(" says ", text, StringComparison.Ordinal);
        Assert.DoesNotContain(" say ", text, StringComparison.Ordinal);

        PicksProofLine apart = new("MID", string.Empty, "Bounce in an uptrend on the S&P 400, open trades: Accounts and its own page say 4; Home says 5.");
        var result = PicksProof.Result(new DateOnly(2026, 10, 2), new DateTimeOffset(2026, 10, 3, 4, 0, 0, TimeSpan.Zero), [("MID", [], [apart.Words], [apart])]);

        Assert.Equal((PicksProofResult.Failed, 1, 0), (result.Outcome, result.Mismatches, result.Stocks));
        Assert.Equal([apart], result.Lines);
        Assert.Contains("the pages did not count the same:\n- " + apart.Words, result.Message(), StringComparison.Ordinal);
        Assert.DoesNotContain(new[] { "/screens/home", "/screens/tonight", "/screens/reached", "/screens/paper/rule/pullback" }, screen => PicksProof.Blames(apart, screen));
        Assert.Contains($"<li data-index=\"MID\" data-ticker=\"\">{WebUtility.HtmlEncode(apart.Words)}</li>", MarkRenderer.ProofCard([result]), StringComparison.Ordinal);
    }
}
