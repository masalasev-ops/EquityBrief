using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's correction of 2026-11-25: Home's list of the last five trading days' buys, sales and orders that left
// unbought moves to Paper trading's "Last 5 trading days" tab, Home keeping one line counting them with the way there, and the
// reconciliation holding the line to the tab.
// see: Home counts the last five trading days' buys and sales and orders left unbought in one line, and Paper trading lists them in a tab
public partial class ReadSurface
{
    // HUM's dip order placed no price on 18 and 19 Nov, FERG's order of a revision replaced on 16 Nov cancelled, CSCO bought by
    // the Fundamentals family on 19 Nov at $98.99 and sold on 20 Nov at $90.64. Worked by hand: 1 bought, 1 sold, 1 cancelled
    // and 2 not placed; the line "In the last 5 trading days: 1 bought, 1 sold, 1 cancelled, 2 not placed. See them on Paper
    // trading" linking to the tab; each row with its price and its result.
    [Fact]
    public void HomesLineCountsEachKindOfTheLastFiveDaysAndEachRowHoldsItsPriceAndResult()
    {
        PlannedTradeRow[] planned =
        [
            AgreeOrder("dip", "HUM", new(2026, 11, 18), null, notFilled: true) with { Order = AtLevel(null, 10, "the second zone") },
            AgreeOrder("dip", "HUM", new(2026, 11, 19), null, notFilled: true) with { Order = AtLevel(null, 10, "the second zone") },
            AgreeOrder("drift", "FERG", new(2026, 11, 10), 246.4, notFilled: true) with { Why = PlanOrderWords.Replaced(new DateOnly(2026, 11, 16)), WhyOn = new DateOnly(2026, 11, 25) },
            AgreeOrder("pullback", "EBAY", new(2026, 11, 20), 111.33),
        ];
        var csco = new PaperTrade("CSCO", new DateOnly(2026, 11, 19), 98.99m, 91.55m, new DateOnly(2026, 11, 20), 90.64m, null, 1, Listed: new DateOnly(2026, 11, 18));
        var fundamentals = new PaperAccountSource("list-improving", "improving", PaperAccountView.Live, "Live", "the live Fundamentals rule", null, true, [(csco, -0.084)], new DateOnly(2026, 11, 16));

        var left = RevisionScreen.LeftOf(planned, AgreeNight, AgreeSessions, [fundamentals]);
        var href = (new PaperLink(Universes.Large.Word) { Tab = MarkRenderer.RecentTab }).Href;

        Assert.Equal(
            $"<p class=\"recent-line\" data-bought=\"1\" data-sold=\"1\" data-cancelled=\"1\" data-not-placed=\"2\">In the last 5 trading days: 1 bought, 1 sold, 1 cancelled, 2 not placed. <a href=\"{href.Replace("&", "&amp;", StringComparison.Ordinal)}\">See them on Paper trading</a></p>",
            MarkRenderer.RecentLine(left, href));
        Assert.EndsWith("&tab=recent", href, StringComparison.Ordinal);

        var sold = Assert.Single(left, one => one.Kind == LeftOrderView.SoldKind);
        var bought = Assert.Single(left, one => one.Kind == LeftOrderView.BoughtKind);
        var cancelled = Assert.Single(left, one => one.Kind == LeftOrderView.CancelledKind);

        Assert.Equal((90.64m, "-8.4% in price on its buy of $98.99."), (sold.Price!.Value, sold.Result));
        Assert.Equal((98.99m, "At the open. Sold since."), (bought.Price!.Value, bought.Result));
        Assert.Equal(("FERG", 246.40m, "Its revision was replaced on 16 Nov."), (cancelled.Ticker, cancelled.Price!.Value, cancelled.Result));
        Assert.All(left.Where(one => one.Kind == LeftOrderView.NotPlacedKind), one => Assert.Equal(("HUM", (decimal?)null), (one.Ticker, one.Price)));

        // Nothing drawn where nothing moved.
        Assert.Equal(string.Empty, MarkRenderer.RecentLine([], href));
    }

    // A book's buy says "at the open" where its order bought at any open, and "within its range" from the night its orders state one:
    // 1 December 2026 for each book, and the reshuffle of 4 January 2027 for the S&P 500's own Sector heavyweights, whose account
    // stands under no registered rule. A price family's buy at the open has no range on any night.
    // see: Quality at a fair price and Fundamentals buy only in the range their pages state
    [Fact]
    public void ABooksBuyOfTheLastFiveDaysSaysWithinItsRangeFromTheNightItsOrdersStateOne()
    {
        (string Family, string? Rule, DateOnly Listed, bool Ranged)[] buys =
        [
            ("improving", "the live fundamentals rule", new(2026, 11, 30), false),
            ("improving", "the live fundamentals rule", new(2026, 12, 1), true),
            ("quality", "the live quality rule", new(2026, 12, 1), true),
            ("heavyweight", "the live heavyweights rule", new(2026, 12, 1), true),
            ("heavyweight", null, new(2026, 12, 1), false),
            ("heavyweight", null, new(2027, 1, 4), true),
            ("breakout", "the live breakout rule", new(2027, 1, 4), false),
        ];

        foreach (var (family, rule, listed, ranged) in buys)
        {
            foreach (var sold in new[] { false, true })
            {
                var bought = listed.AddDays(1);
                var trade = new PaperTrade("ABC", bought, 50m, 45m, sold ? bought : null, sold ? 52m : null, null, 1, Listed: listed);
                var account = new PaperAccountSource("an account", family, PaperAccountView.Live, "Live", "its live rule", null, true, [(trade, sold ? 0.04 : null)], new DateOnly(2026, 11, 16), Listed: rule);

                var row = Assert.Single(RevisionScreen.LeftOf([], bought, [listed, bought], [account]), one => one.Kind == LeftOrderView.BoughtKind);

                Assert.Equal(
                    (family, rule, listed,
                        FormattableString.Invariant($"ABC bought {bought:d MMM} at $50.00, {(ranged ? "within its range" : "at the open")}.{(sold ? string.Empty : " Now under Open trades.")}"),
                        (ranged ? "Within its range. " : "At the open. ") + (sold ? "Sold since." : "Now under Open trades.")),
                    (row.Family, rule, row.Listed!.Value, row.Words, row.Result));
            }
        }
    }

    // The reconciliation over constructed pages: FERG's order cancelled tonight stands in Paper trading's tab and Home's line
    // counts it: nothing amiss. Planted: Home's line counting two cancelled, named; the tab missing FERG, named on its line and
    // in the counts.
    [Fact]
    public void TheReconciliationHoldsHomesLineToPaperTradingsLastFiveDaysTab()
    {
        PlannedTradeRow[] planned =
        [
            AgreeOrder("pullback", "EBAY", new(2026, 11, 20), 111.33),
            AgreeOrder("drift", "FERG", new(2026, 11, 10), 246.4, notFilled: true) with { Why = PlanOrderWords.Replaced(new DateOnly(2026, 11, 16)), WhyOn = new DateOnly(2026, 11, 25) },
        ];
        static string Card(string family, string ticker, string listed) => $"<article class=\"wo-card fam-edge\" data-family=\"{family}\" data-ticker=\"{ticker}\" data-listed=\"{listed}\" data-price=\"1\">";
        static string Line(int cancelled) => $"<p class=\"recent-line\" data-bought=\"0\" data-sold=\"0\" data-cancelled=\"{cancelled}\" data-not-placed=\"0\">";
        var tonight = PlanRowMark("waiting", "pullback", "EBAY", "2026-11-20");
        var nights = new Dictionary<DateOnly, string> { [new DateOnly(2026, 11, 20)] = PlanRowMark("new", "pullback", "EBAY", "2026-11-20"), [AgreeNight] = tonight };
        var paper = new Dictionary<string, string> { ["pullback"] = "<tr data-ticker=\"EBAY\" data-placed=\"2026-11-20\" data-take-profit=\"1\">" };
        const string ferg = "<tr data-ticker=\"FERG\" data-kind=\"cancelled\" data-family=\"drift\" data-on=\"2026-11-24\">";
        static DateOnly? Never(string index, string owner, DateOnly listed) => null;
        (IReadOnlyList<PicksProof.PickLine> Lines, IReadOnlyList<string> Extras) Checked(string home, string recent)
        {
            var lines = PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, Never, new PicksProof.DrawnPages(home, tonight, nights, paper, recent), out var extras);
            return (lines, extras);
        }

        var agreed = Checked(Card("pullback", "EBAY", "2026-11-20") + Line(1), ferg);

        Assert.All(agreed.Lines, line => Assert.Empty(line.Mismatches));
        Assert.Empty(agreed.Extras);
        Assert.Equal("last 5 days", agreed.Lines.Single(line => line.Ticker == "FERG").Paper);

        Assert.Equal(["Home's line counts 2 cancelled in the last 5 trading days, Paper trading's tab lists 1"], Checked(Card("pullback", "EBAY", "2026-11-20") + Line(2), ferg).Extras);

        var missing = Checked(Card("pullback", "EBAY", "2026-11-20") + Line(1), string.Empty);

        Assert.Equal(["Paper trading's last 5 trading days name no move of it"], missing.Lines.Single(line => line.Ticker == "FERG").Mismatches);
        Assert.Equal(["Home's line counts 1 cancelled in the last 5 trading days, Paper trading's tab lists 0"], missing.Extras);
    }

    // A plan of a replaced revision filled and sold within the last five trading days, and the tab lists nothing of it. Where the
    // one read of the accounts says its account's walk bought none of it, the free cash under its cost, nothing is amiss; where
    // the read says the account bought and sold it, the tab missing its sale is named; and with no read given, as before.
    // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
    [Fact]
    public void ATradeItsAccountNeverBoughtIsNotHeldToTheLastFiveDaysTab()
    {
        var listed = new DateOnly(2026, 11, 6);
        PlannedTradeRow[] planned = [AgreeOrder("drift", "MSI", listed, null, new(2026, 11, 9), 100m, endedOn: new(2026, 11, 20))];
        static DateOnly? Replaced(string index, string owner, DateOnly on) => new DateOnly(2026, 11, 10);
        var pages = new PicksProof.DrawnPages(string.Empty, string.Empty, new Dictionary<DateOnly, string>(), new Dictionary<string, string>(), string.Empty);
        var who = SetupNames.WhoOf("drift", "S&P 500");
        IReadOnlyList<string> Found(OrderStatus? state) =>
            PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, Replaced, pages, out _, out _,
                state is null ? null : new OrderStatusBook(AgreeNight, true, [state])).Single(line => line.Ticker == "MSI").Mismatches;
        var never = new OrderStatus("GSPC", who, "MSI", listed, OrderStatus.NotBought) { Family = "drift", Reason = OrderStatuses.ReasonOf(PaperAccount.UnderTheCash), RawReason = PaperAccount.UnderTheCash, On = new DateOnly(2026, 11, 9), Untaken = PaperAccount.UnderTheCash };
        var sold = new OrderStatus("GSPC", who, "MSI", listed, OrderStatus.Sold) { Family = "drift", BoughtOn = new DateOnly(2026, 11, 9), Paid = 100m, On = new DateOnly(2026, 11, 20), SoldAt = 95m };

        Assert.Empty(Found(never));
        Assert.Equal(["Paper trading's last 5 trading days name no move of it"], Found(sold));
        Assert.Equal(["Paper trading's last 5 trading days name no move of it"], Found(null));
    }

    // APD's pullback plan of 20 Nov filled on the night of 24 Nov at $301.41, and its account, its free cash gone to another
    // buy, bought none of it. The night's check of the pages holds it to no bought-today row and to Plans' row of orders reached
    // and not bought, finding nothing amiss with that row drawn and naming its absence otherwise; with Plans drawing it waiting,
    // the check names that and says what every account's record says.
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    // see: An order reached and not bought stands in a group of its own on Plans and in place of the no-plan line on its stock's page
    [Fact]
    public void APlanFilledOnTheNightThatItsAccountDidNotBuyIsHeldToNotBoughtByTheNightsCheck()
    {
        const string Reached = "Reached its price on 24 Nov, not bought: no free cash in the account";
        var listed = new DateOnly(2026, 11, 20);
        PlannedTradeRow[] planned = [AgreeOrder("pullback", "APD", listed, 301.41, AgreeNight, 301.41m)];
        static DateOnly? Running(string index, string owner, DateOnly on) => null;
        var untaken = new OrderStatus("GSPC", SetupNames.WhoOf("pullback", "S&P 500"), "APD", listed, OrderStatus.NotBought)
        {
            Family = "pullback", Reason = OrderStatuses.NoFreeCash, RawReason = PaperAccount.UnderTheCash, On = AgreeNight, Untaken = PaperAccount.UnderTheCash, ReachedOn = AgreeNight,
        };
        var book = new OrderStatusBook(AgreeNight, true, [untaken]);
        PicksProof.PickLine Line(string plans) =>
            PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, Running, new PicksProof.DrawnPages(string.Empty, plans, new Dictionary<DateOnly, string>(), new Dictionary<string, string>(), string.Empty), out _, out _, book)
                .Single(line => line.Ticker == "APD");

        Assert.Equal(Reached, untaken.Words);

        var quiet = Line(PlanRowMark(PicksProof.ReachedRow, "pullback", "APD", "2026-11-20"));

        Assert.Equal("not bought: " + Reached, quiet.State);
        Assert.Empty(quiet.Mismatches);

        var missing = Line(string.Empty);

        Assert.Equal(["Plans shows nothing, the store says reached"], missing.Mismatches);
        Assert.Equal("APD: Plans does not show it; every account's record says: " + Reached + ".", Assert.Single(PicksProof.PlainLines([missing], [])).Words);

        var waiting = Line(PlanRowMark(PicksProof.WaitingRow, "pullback", "APD", "2026-11-20"));

        Assert.Equal(["drawn as waiting while the store says not bought: " + Reached, "Plans shows waiting, the store says reached"], waiting.Mismatches);
        Assert.Equal("APD: Plans shows it waiting to buy; every account's record says: " + Reached + ".", Assert.Single(PicksProof.PlainLines([waiting], [])).Words);
    }

    // Over the family pages' store on the night of 2 Oct: the live pullback and breakout rules bought nine at the open in the
    // last five trading days, and the breakout sold B0 on 30 Sep at $53.00, bought on 25 Sep at $50.00. Worked by hand: Home
    // draws "In the last 5 trading days: 9 bought, 1 sold." and no list, and Paper trading's tab, across every rule, lists
    // those ten over its two pages, newest first.
    [Fact]
    public async Task HomeDrawsTheLineAndPaperTradingsTabListsWhatItCounts()
    {
        using var store = await FamilyPagesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var home = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home"));
        var line = Regex.Match(home, "<p class=\"recent-line\" data-bought=\"(\\d+)\" data-sold=\"(\\d+)\" data-cancelled=\"(\\d+)\" data-not-placed=\"(\\d+)\">In the last 5 trading days: [^<]+\\. <a href=\"([^\"]+)\">See them on Paper trading</a></p>");

        Assert.DoesNotContain("class=\"left-notes\"", home, StringComparison.Ordinal);
        Assert.True(line.Success, "Home draws no line of the last five trading days");

        var paper = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper?tab=" + MarkRenderer.RecentTab));
        var tab = new System.Text.StringBuilder();

        for (var page = 1; page < 20; page++)
        {
            var drawn = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/paper?tab={MarkRenderer.RecentTab}&page={page}"));

            tab.Append(Assert.Single(Blocks(drawn, "<table class=\"paper-bought paper-recent\" data-tab=\"recent\".*?</table>")));

            if (Regex.Match(drawn[drawn.IndexOf($" data-list=\"{MarkRenderer.RecentTab}\"", StringComparison.Ordinal)..], "Showing \\d+ to (\\d+) of (\\d+)") is not { Success: true } shown || shown.Groups[1].Value == shown.Groups[2].Value)
            {
                break;
            }
        }

        var rows = Regex.Matches(tab.ToString(), "<tr data-ticker=\"[^\"]+\" data-kind=\"([^\"]+)\" data-family=\"[^\"]+\" data-on=\"([^\"]+)\"[^>]*>").ToArray();

        // The list is closed on a rule's page until a click, and open where Home's line links it.
        Assert.Contains($"<details class=\"rule-list\" data-list=\"{MarkRenderer.RecentTab}\" open>", paper, StringComparison.Ordinal);
        Assert.Contains($"<details class=\"rule-list\" data-list=\"{MarkRenderer.RecentTab}\">", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper/rule/pullback")), StringComparison.Ordinal);
        Assert.Contains("across every rule on the S&P 500", paper, StringComparison.Ordinal);
        Assert.Contains("data-bought=\"9\" data-sold=\"1\" data-cancelled=\"0\" data-not-placed=\"0\">In the last 5 trading days: 9 bought, 1 sold. <a", line.Value, StringComparison.Ordinal);
        Assert.Equal(10, rows.Length);
        Assert.Matches("<tr data-ticker=\"B0\" data-kind=\"sold\" data-family=\"breakout\" data-on=\"2026-09-30\"[^>]*>.*?>53\\.00<.*?\\+6\\.0.*?on its buy of \\$50\\.00\\.", tab.ToString());

        foreach (var (kind, at) in LeftOrderView.Kinds.Select((kind, at) => (kind, at)))
        {
            Assert.Equal(int.Parse(line.Groups[at + 1].Value, System.Globalization.CultureInfo.InvariantCulture), rows.Count(row => row.Groups[1].Value == kind));
        }

        // The newest first, the rows of a group among themselves and each group by its newest.
        string[][] groups = [.. Blocks(tab.ToString(), "<tbody.*?</tbody>").Select(body => Regex.Matches(body, " data-on=\"([^\"]+)\"").Select(row => row.Groups[1].Value).ToArray())];

        Assert.Equal(rows.Length, groups.Sum(group => group.Length));
        Assert.All(groups.Append([.. groups.Select(group => group[0])]), days => Assert.Equal(days.OrderDescending(StringComparer.Ordinal), days));
        Assert.EndsWith("&tab=recent", line.Groups[5].Value, StringComparison.Ordinal);
    }

    // Six orders of one rule cancelled at their last day, a stock it bought between them and four cancelled of another: the six stand
    // once as a group with their count, where the repeated rows' check found six alike; the buy and the four stand each on its own.
    [Fact]
    public void OrdersThatLeftAlikeStandAsOneGroupFromFive()
    {
        LeftOrderView Cancelled(string ticker, string family, int day) => new(ticker, new DateOnly(2026, 12, day), false, LeftOrderView.CancelledWords(ticker, new DateOnly(2026, 12, day)), "Revision 2")
        {
            Family = family,
            Listed = new DateOnly(2026, 11, 20),
            Price = 40m + day,
            Result = "Not bought by its last day.",
        };

        var bought = new LeftOrderView("BUYS", new DateOnly(2026, 12, 22), true, "BUYS bought.", "Revision 2") { Family = "pullback", Listed = new DateOnly(2026, 11, 20), Price = 51m, Result = "Bought at the open." };
        LeftOrderView[] left =
        [
            Cancelled("PAA", "pullback", 24), Cancelled("PBB", "pullback", 23), bought, Cancelled("PCC", "pullback", 22), Cancelled("PDD", "pullback", 21),
            Cancelled("PEE", "pullback", 18), Cancelled("PFF", "pullback", 18),
        ];

        var drawn = MarkRenderer.RecentRows(left, "1");
        var group = Assert.Single(Blocks(drawn, "<tbody class=\"row-group\".*?</tbody>"));

        Assert.Equal("Cancelled, Bounce in an uptrend 6 orders", PlainText(Blocks(group, "<tr class=\"group-head\">.*?</tr>").Single()));
        Assert.Equal(["PAA", "PBB", "PCC", "PDD", "PEE", "PFF"], Regex.Matches(group, "<tr data-ticker=\"([^\"]+)\"").Select(row => row.Groups[1].Value));
        Assert.Equal(7, Regex.Matches(drawn, "<tr data-ticker=\"").Count);
        Assert.Empty(RepeatedRows.Past(drawn));

        LeftOrderView[] few = [Cancelled("BAA", "breakout", 24), Cancelled("BBB", "breakout", 23), Cancelled("BCC", "breakout", 22), Cancelled("BDD", "breakout", 21)];

        Assert.DoesNotContain("row-group", MarkRenderer.RecentRows(few, "1"), StringComparison.Ordinal);

        // Five are enough, and five bought are a group of trades.
        string HeadOf(IEnumerable<LeftOrderView> rows) =>
            PlainText(Blocks(MarkRenderer.RecentRows([.. rows], "1"), "<tr class=\"group-head\">.*?</tr>").Single());

        Assert.Equal("Cancelled, Breakout 5 orders", HeadOf([.. few, Cancelled("BEE", "breakout", 18)]));
        Assert.Equal("Bought, Bounce in an uptrend 5 trades", HeadOf(Enumerable.Range(0, 5).Select(at => bought with { Ticker = $"T{(char)('A' + at)}" })));
    }
}
