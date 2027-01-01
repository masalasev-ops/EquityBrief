using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, what a review found wrong whose cause was in the drawing: each page, night and stock the review
// names, constructed, and what the page says once the figure behind the words is the right one.
public partial class ReadSurface
{
    // Worked by hand: the pullback's rules met ETN and HELD again while each stock's trade is open. The night stored a card for
    // HELD and none for ETN. The panel draws HELD's row in its note's place and ETN's note with no card named; the family's own
    // card, which draws HELD's card beneath its notes, names it there; and the read-only copy, which draws no such group, names
    // no card at all.
    [Fact]
    public void ANoteOnAStockMetAgainPointsAtItsCardOnlyWhereThePageDrawsThatCard()
    {
        const string Pointer = "; its card is under Met the rules again.";
        static string Note(string ticker) => $"{ticker} qualified again tonight but its trade from 2026-10-01 is still open, so it is not bought again";

        var (_, _, held) = AlsoHeldCards();
        var card = new FamilyCardView("pullback", "Bounce", "h", "e", "r", 1, 1, null, 0, [], [Note("ETN") + Pointer, Note("HELD") + Pointer, "2 more qualified tonight."], null) { HeldAgain = [held] };

        static string[] NotesIn(string html) => [.. Blocks(WebUtility.HtmlDecode(html), "<p class=\"family-note\">.*?</p>").Select(note => note["<p class=\"family-note\">".Length..^"</p>".Length])];

        Assert.Equal([Note("ETN") + ".", "2 more qualified tonight."], NotesIn(new MarkRenderer().SetupPanel(card, "400")));
        Assert.Equal([Note("ETN") + ".", Note("HELD") + Pointer, "2 more qualified tonight."], NotesIn(new MarkRenderer().FamilyCard(card)));
        Assert.Equal([Note("ETN") + ".", Note("HELD") + ".", "2 more qualified tonight."], NotesIn(new MarkRenderer { Copying = true }.FamilyCard(card)));
    }

    // Worked by hand: three stocks an earlier night's pick holds back. HELD was bought on 21 Oct, WAIT's order still waits and
    // GONE's was cancelled with nothing bought: one of each, the sentence and each note saying so, and "already bought" said of
    // HELD alone. A night that stored no card of the three reads WAIT's order off its own list of the orders still waiting, of
    // the same strategy alone.
    [Fact]
    public void AStockItsOrderStillWaitsOnIsCountedAndNotedApartFromOneThatWasBought()
    {
        const string Pointer = "; its card is under Met the rules again.";
        static HeldBackView Back(string ticker) => new(ticker, "pullback", $"{ticker} is open{Pointer}", $"{ticker} waits{Pointer}", $"{ticker} bought nothing{Pointer}");
        static DecisionCardView Again(string ticker, HeldAgainView held) => new("GSPC", HomeNight, "pullback", ticker, "the pullback rule", 50m, 45m, null, [], null) { HeldAgain = held };
        static string[] NotesIn(string html) => [.. Blocks(WebUtility.HtmlDecode(html), "<p class=\"family-note\">.*?</p>").Select(note => note["<p class=\"family-note\">".Length..^"</p>".Length])];

        var order = new HeldAgainView("pullback", new DateOnly(2026, 10, 20), "GSPC");
        HeldBackView[] back = [Back("GONE"), Back("HELD"), Back("WAIT")];
        var carded = new FamilyCardView("pullback", "Bounce", "h", "e", "r", 1, 1, null, 0, [], [.. back.Select(held => held.Open)], null, HeldBack: 3)
        {
            HeldBackBy = back,
            HeldAgain = [Again("GONE", order with { Ended = "cancelled: its revision was replaced on 16 Nov" }), Again("HELD", order with { Fill = 98.5m, BoughtOn = new DateOnly(2026, 10, 21) }), Again("WAIT", order)],
        };

        Assert.Equal((1, 1, 1), carded.HeldApart);

        // DOCU, which the strategy ordered for itself while another strategy's order of it waited, and one it ordered beside another's
        // order that ended, are held back by nothing and count among none of them.
        Assert.Equal(
            (1, 1, 1),
            (carded with
            {
                HeldAgain = [.. carded.HeldAgain, Again("DOCU", order with { Ordered = true, OrderedAt = 74.05m }), Again("ALSO", order with { Ordered = true, OrderedAt = 20m, Ended = "no cash" })],
            }).HeldApart);
        Assert.Equal((2, 0, 1), (carded with { HeldAgain = [.. carded.HeldAgain.Take(2), Again("DOCU", order with { Ordered = true, OrderedAt = 74.05m })] }).HeldApart);

        // The other strategy's waiting order says nothing of it either, where a stock the strategy met again and did not order says so.
        static bool SaysMetAgain(WaitingOrderView waits, DecisionCardView again) =>
            EquityBrief.Web.App.SinglePageApp.PlanEntries(
                [new FamilyCardView("pullback", "Bounce", "h", "e", "r", 1, 1, null, 0, [], [], null) { HeldAgain = [again] }], [], [],
                new TradeGroupsView(null, null, new TradeCountView(0, 0, 0, 0, 0, 0, null), new TradeCountView(0, 0, 0, 0, 0, 0, null), 0) { StillWaitingOrders = [waits] }, null)
                .Single(entry => entry.Group == PlanEntryView.Waiting).MetAgain;

        var docu = new WaitingOrderView("breakout", "DOCU", new DateOnly(2026, 10, 20), 70m, new DateOnly(2026, 11, 17));

        Assert.False(SaysMetAgain(docu, Again("DOCU", order with { Ordered = true, OrderedAt = 74.05m })));
        Assert.True(SaysMetAgain(docu, Again("DOCU", order)));
        Assert.Equal(["GONE bought nothing" + Pointer, "HELD is open" + Pointer, "WAIT waits" + Pointer], NotesIn(new MarkRenderer().FamilyCard(carded)));
        Assert.Contains(
            "No picks tonight. 1 stock qualified but was already bought on an earlier night and its trade is still open, and 1 stock qualified but its order from an earlier night has not been filled, and 1 stock qualified but its order from an earlier night ended with nothing bought, named beneath.",
            WebUtility.HtmlDecode(new MarkRenderer().SetupPanel(carded, "500")),
            StringComparison.Ordinal);

        var picked = carded with { Picks = [new FamilyPickCell(new ListingCell("NEW", HomeNight, 1, 0, 50m, []), 1, 50m, 45m, 60m, false, 2m, "why", [])] };

        Assert.Contains(
            "It picked 1 stock tonight; 1 more qualified but was already bought on an earlier night, and 1 more qualified but its order from an earlier night still waits, and 1 more qualified but its order from an earlier night ended with nothing bought, named beneath.",
            WebUtility.HtmlDecode(new MarkRenderer().SetupPanel(picked, "500")),
            StringComparison.Ordinal);

        WaitingOrderView Waits(string family) => new(family, "WAIT", new DateOnly(2026, 10, 20), 48m, new DateOnly(2026, 11, 17));
        var bare = carded with { HeldAgain = [] };

        Assert.Equal((3, 0, 0), bare.WithWaiting([Waits("drift")]).HeldApart);
        Assert.Equal((2, 1, 0), bare.WithWaiting([Waits("pullback")]).HeldApart);

        // WAIT's own card already says its order waits, so the night's list of orders counts it no second time.
        Assert.Equal((1, 1, 1), carded.WithWaiting([Waits("pullback")]).HeldApart);
        Assert.Equal(["GONE is open.", "HELD is open.", "WAIT waits."], NotesIn(new MarkRenderer().SetupPanel(bare.WithWaiting([Waits("pullback")]), "500")));
    }

    // Worked by hand: the S&P 400's breakout met M2 again on 2 Oct while its order of 30 Sep still waits at $47.50 on the same
    // page, and the night stored no card of it, as the nights before met-again cards were stored did not. Its row and its note
    // say the order waits; nothing on the panel calls M2 bought or its trade open.
    [Fact]
    public async Task PlansSaysAnOrderStillWaitsWhereItsStockQualifiedAgainAndTheNightStoredNoCardOfIt()
    {
        using var store = PlanTradesStore();

        store.Execute($"INSERT INTO index_family_pick (index_code, session_date, ticker, family, state, place, also, held_index, held_family, held_night) VALUES ('MID', '{IndexNight}', 'M2', 'breakout', 'open trade', NULL, '[]', NULL, 'breakout', '2026-09-30');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));
        var breakout = FamilyCardOf(page, "breakout");

        Assert.Contains("breakout: 1 held back by an order still waiting", SetupStates(page));
        Assert.Contains("M2 qualified again tonight but its order from 2026-09-30 still waits for its price, so no second one is placed.", breakout, StringComparison.Ordinal);
        Assert.Contains("its order from an earlier night still waits, named beneath.", breakout, StringComparison.Ordinal);
        Assert.DoesNotContain("M2 qualified again tonight but its trade", page, StringComparison.Ordinal);
        Assert.DoesNotContain("already bought on an earlier night", breakout, StringComparison.Ordinal);
    }

    // Worked by hand: the words at Plans' foot on the last session before every rule was given an account, a stop and a
    // take-profit, on the first session after it, and on the night from which no account holds a stock twice. The 500 alone has a
    // list three strategies share, and a page over the host draws the words of its own night.
    [Fact]
    public async Task PlansWordsSayWhatEachRuleDidOnTheNightDrawn()
    {
        const string Shared = "Bounce in an uptrend, Breakout and Strong earnings share one list";
        const string Twice = "an account never buys a stock it holds or is waiting to buy";

        static string Of(string term, DateOnly night, string universe) => Assert.Single(MarkRenderer.TonightWords(night, universe), word => word.Term == term).Meaning;

        var (before, after, once) = (new DateOnly(2026, 11, 13), new DateOnly(2026, 11, 16), new DateOnly(2026, 12, 1));

        Assert.EndsWith("The sector heavyweights, quality and fundamentals placed none on this night.", Of("Stop", before, "400"), StringComparison.Ordinal);
        Assert.Contains("A breakout had none on this night", Of("Target", before, "400"), StringComparison.Ordinal);
        Assert.Equal("A stock already bought on an earlier night is not bought again until that trade ends, across every setup on every index.", Of("One stock, one trade", before, "500"));

        foreach (var night in new[] { after, once })
        {
            foreach (var term in new[] { "Stop", "Target" })
            {
                Assert.EndsWith("The sector heavyweights, quality and fundamentals sell at that close, and every other account at the next open.", Of(term, night, "400"), StringComparison.Ordinal);
                Assert.DoesNotContain("none", Of(term, night, "400"), StringComparison.Ordinal);
            }

            var (large, mid) = (Of("One stock, one trade", night, "500"), Of("One stock, one trade", night, "400"));

            Assert.StartsWith("Each strategy buys into an account of its own", mid, StringComparison.Ordinal);
            Assert.Contains("Another strategy's account may hold the same stock", mid, StringComparison.Ordinal);
            Assert.EndsWith("Short-term dip lists no stock that Bounce in an uptrend, Breakout or Strong earnings holds or waits to buy, on any index.", mid, StringComparison.Ordinal);
            Assert.Contains(Shared, large, StringComparison.Ordinal);
            Assert.DoesNotContain(Shared, mid, StringComparison.Ordinal);
            Assert.Equal(night == once, mid.Contains(Twice, StringComparison.Ordinal));
        }

        using var store = PlanTradesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));

        Assert.Contains("The sector heavyweights, quality and fundamentals placed none on this night.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Each strategy buys into an account of its own", page, StringComparison.Ordinal);
    }

    // Worked by hand: the constructed S&P 400 night stored one market check for every rule, 52 in 100 of its stocks above their
    // 200-day average against the 45 three of them need. Home names both, as Plans does, and never says no share is stored.
    [Fact]
    public async Task HomeDrawsTheMarketLevelPlansDrawsOnANightEveryRuleReadOneCheck()
    {
        using var store = PlanTradesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var home = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home?universe=400"));

        Assert.Contains("52% of stocks are above their average price of the last 200 days. Bounce in an uptrend, Breakout and Strong earnings buy only when at least 45% are. The other three do not check this.", home, StringComparison.Ordinal);
        Assert.DoesNotContain("is not stored for today", home, StringComparison.Ordinal);
        Assert.Contains("45%", MarketBoxOf(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/tonight?universe=400"))), StringComparison.Ordinal);
    }

    // Worked by hand: Sector heavyweights' account held 100 RPL bought at $50.00 with its own exit's stop at $46.00 and sold them
    // at $48.40, so it lost $1.60 a share of the $4.00 at risk, $0.40 for each $1 of $400, which is what its rule's page reads off
    // the same trade. A holding its rule gave no stop risked no such sum, on either page.
    // see: A replay draws what its account says a holding risked
    [Fact]
    public void AHoldingsReplayDrawsWhatItsAccountSaysItRiskedAsItsRulesPageDoes()
    {
        var state = ReplayedSale with { Who = SetupNames.WhoOf("heavyweight", "S&P 400"), Family = "heavyweight", Reason = "its stop" };
        var holding = new PaperTrade("RPL", Sep(16), 50m, null, Sep(23), 48.4m, null, 0, 33, Listed: Sep(15)) { ExitStop = 46m };

        string Tile(PaperTrade trade)
        {
            var stated = new StatementTrade(trade, 100, 5_000m, 4_840m, false, true);
            var page = WebUtility.HtmlDecode(new MarkRenderer().ReplayCards(new ReplayView(TradeReplays.Of(state, ReplayedSessions, [])!, null, string.Empty, "S&P 400", null, null, null) { Stated = stated }));

            Assert.Equal(PaperAccount.Ended(trade.AsSold(), null).Risks, stated.PerDollar);

            return Regex.Match(page, "<div><span>Per \\$1 it put at risk</span>(?<tile>.*?)</div>").Groups["tile"].Value;
        }

        Assert.Equal("<b class=\"loss\">-$0.40</b><span>at risk if sold at its stop: $400</span>", Tile(holding));
        Assert.Equal("<b class=\"soft\">none</b><span>its strategy sets no amount at risk</span>", Tile(holding with { ExitStop = null }));
    }

    // Worked by hand: the picker picked AAA, BBB and CCC on 24 Nov and bought BBB alone at its open of the 25th. On the 25th it
    // picked BBB again, whose open of the 27th at $101 stands inside its range of $97 to $102, and its account holds BBB still.
    // So of its 4 picks 1 is bought, 1 waits, and 2 are not bought, 1 above its range and 1 already held.
    // see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
    [Fact]
    public async Task ThePickersListsCountThePickItsAccountAlreadyHeldAmongThoseNotBoughtAndAddUpToItsPicks()
    {
        using var store = PickerRangeStore();

        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code) VALUES "
            + "('judge-pick-25', '2026-11-25', 'v', 1, 20261125, 'picked', '2026-11-26T01:00:00Z', '2026-11-26T01:10:00Z', 24, 24, 2, 0, '', 'GSPC');");
        store.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance) VALUES "
            + $"('2026-11-25', 1, 'judge-pick-25', 'GSPC', 'BBB', '1 week', '{JudgeMenu.Whole}', 'The same stock again.', '101', 2.0, '99', '105', NULL);");
        store.Execute("INSERT INTO judge_fact (index_code, session_date, ticker, version, fields, row_text, sheet_text, written_at, run_id) VALUES ('GSPC', '2026-11-25', 'BBB', 'v', '{}', 'r', 's', '2026-11-26T01:00:00Z', 'f');");
        store.Execute("INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('BBB', '2026-11-25', 'atr14', 2.0, 14);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades?universe=500"));
        var unbought = Blocks(page, "<tr data-row data-row-of=\"picker-not-bought\".*?</tr>");

        Assert.Contains("BBB", Assert.Single(LinesOf(page, "open")), StringComparison.Ordinal);
        Assert.Contains("CCC", Assert.Single(Blocks(page, "<tr data-row data-row-of=\"picker-waiting\".*?</tr>")), StringComparison.Ordinal);
        Assert.Equal(2, unbought.Count);
        Assert.Contains("opened above $101.00 and did not dip back to it in time", Assert.Single(unbought, row => row.Contains(">AAA<", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Contains("in your account: it holds this stock already.", Assert.Single(unbought, row => row.Contains(">BBB<", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Contains("data-not-bought=\"2\"", page, StringComparison.Ordinal);
    }

    // Every reason an account takes none of a pick, once each and one of them twice, with a reason the tally holds no words for:
    // 10 not bought, each counted, and the parts add up to the count.
    [Fact]
    public void ThePickersTallyCountsEveryReasonAnAccountTakesNoneOfAPickAndItsPartsAddUpToItsPicks()
    {
        static JudgeCardView Pick(string? skipped) => new(1, 5, "AAA", null, null, null, "A reason.", 100m, 98m, 104m, null, "1 week", JudgeMenu.Whole) { Held = new JudgeHeld(Sep(16), 100m, 98m, 104m, null, null, null, null, skipped) };

        JudgeCardView[] picks =
        [
            Pick(null), Pick(null),
            Pick(JudgeAccounts.OpenedAbove), Pick(JudgeAccounts.OpenedBelow), Pick(OrderGates.OpenedUnder), Pick(OrderGates.TooClose), Pick(OrderGates.BoughtTooClose),
            Pick(PaperAccount.HeldAlready), Pick(PaperAccount.HeldAlready), Pick(PaperAccount.NotSized), Pick(PaperAccount.UnderTheCash), Pick("its account's walk did not take it"),
        ];

        Assert.Equal(
            "Bought so far: 2 of 12. Not bought: 10 (1 opened above its range, 1 opened below its range, 1 opened at or under its stop, 1 with its stop too close to its buy price, "
            + "1 with its stop too close to the price it would have paid, 2 because the account already held the stock, 1 its plan sized no shares for, 1 for want of cash, 1 for another reason).",
            SinglePageApp.BoughtSoFarWords(picks));
    }

    // Worked by hand over the constructed month: each index holds 16 searches over 6 of the 7 strategies, 5 of which each tested a
    // change and 11 of which found nothing to test. Every sentence that counts them counts those three alike, and none calls a
    // search that tested nothing a change; and wherever a change's lead is drawn the words say what is left out of it, since the
    // tester leaves out each side's 5 biggest results, so none of them says "in all".
    // see: The month's changes stand grouped by strategy under its pills and a search that found nothing is a name in its strategy's one line
    [Fact]
    public async Task EverySentenceOfTheLoopCountsTheSameChangesTestedAndEveryLeadSaysWhatItLeavesOut()
    {
        const string Apart = "Another 11 searches found nothing better than today's rule, so they tested no change.";
        const string LeavesOut = "with the 5 biggest results on each side left out";

        using var store = await MonthGroupsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var (_, word) in ThreeIndices)
        {
            var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/loop?universe={word}"));
            var said = PlainText(page);

            Assert.Contains($"5 changes tested, 1 put to you, 6 strategies looked at. {Apart} The next check-up is on ", said, StringComparison.Ordinal);
            Assert.Contains($" looked at 6 strategies and tested 5 changes; one passed every check and waits for your word. {Apart}", said, StringComparison.Ordinal);
            Assert.Contains("16 searches across 6 strategies 11 found nothing better than today's rule, so tested no change 5 changes tested ", said, StringComparison.Ordinal);
            Assert.DoesNotMatch("1[67] changes|changes tried|changes were tried|(searches|changes) across 7 strategies|looked at 7 strategies|7 strategies looked at", said);

            // A strategy's row a lead, two plots with a caption each, and a dot's title a change.
            var leads = Blocks(page, "<td class=\"r num\" data-h=\"Ahead of today's rule[^\"]*\">.*?</td>");
            var dots = Blocks(page, "<circle class=\"lp-mark\".*?</circle>");

            Assert.Equal((7, 2, 5), (leads.Count, Blocks(page, $"<figcaption>[^<]*{LeavesOut}</figcaption>").Count, dots.Count));
            Assert.All(leads, lead => Assert.StartsWith($"<td class=\"r num\" data-h=\"Ahead of today's rule, {LeavesOut}\">", lead, StringComparison.Ordinal));
            Assert.All(leads.Concat(dots), drawn => Assert.DoesNotContain(" in all", drawn, StringComparison.Ordinal));
            Assert.All(dots, dot => Assert.Matches($"[+-][$0-9.,]+ (risking \\$1 on each trade|points) against today's rule {LeavesOut}\\.", dot));

            // A strategy's own page: the breakout's one change beside the 7 searches that tested none, and the strategy nothing was
            // tried for.
            var breakout = PlainText(await client.GetStringAsync($"/screens/loop?universe={word}&strategy=breakout"));

            Assert.Contains("1 change was tested for this strategy this month; it did not pass every check. Another 7 searches found nothing better than today's rule, so they tested no change.", breakout, StringComparison.Ordinal);
            Assert.Contains($"Ahead of today's rule, {LeavesOut}", breakout, StringComparison.Ordinal);
            Assert.Contains("Nothing was tried for this strategy this month.", PlainText(await client.GetStringAsync($"/screens/loop?universe={word}&strategy=improving")), StringComparison.Ordinal);
        }
    }

    // Worked by hand: the S&P 400's night of 2 Oct came before any of its rules was registered. M1 was bought that day by the
    // breakout's settings and M2 by the heavyweights'. They are the two trades the page counts open, so the last five trading days
    // count two bought, each marked as bought before its rule's first registration, as Accounts marks one, and no line says the
    // current rules bought them. A trade such a rule sold is marked as well: 25 bought on 1 Oct and sold on 2 Oct at 24 is 4.0%
    // down in price.
    // see: Paper trading's last five trading days list every buy and sale, a replaced revision's labelled with its revision
    [Fact]
    public async Task ATradeBoughtBeforeItsRulesFirstRegistrationStandsInTheLastFiveTradingDays()
    {
        using var store = UniversesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var plans = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));
        var tile = Assert.Single(Blocks(plans, "<a class=\"g-tile\"[^>]*data-glance=\"recent\".*?</a>"));

        Assert.Contains("<span class=\"g-k\">Open trades</span><span class=\"g-v\">2</span><span class=\"g-s\">None ended tonight. 2 of them bought before their rules' first registration.</span>", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("under the current rules", plans, StringComparison.Ordinal);

        var tab = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper?universe=400&tab=" + MarkRenderer.RecentTab));
        var rows = Blocks(tab, "<tr data-ticker=\"[^\"]*\" data-kind=\"(?:bought|sold)\".*?</tr>");

        Assert.Contains("data-bought=\"2\" data-sold=\"0\"", tile, StringComparison.Ordinal);
        Assert.Equal(
            ["M1 Bought before its first registration", "M2 Bought before its first registration"],
            rows.Select(row => $"{Regex.Match(row, "data-ticker=\"(?<ticker>[^\"]*)\"").Groups["ticker"].Value} {PlainText(Blocks(row, "<span class=\"recent-kind\".*?</span>").Single())}"));
        Assert.All(rows, row => Assert.EndsWith("<td>Before its first registration</td></tr>", row, StringComparison.Ordinal));

        var sold = new PaperTrade("OLD", new DateOnly(2026, 10, 1), 25m, 23m, new DateOnly(2026, 10, 2), 24m, null, 1, Listed: new DateOnly(2026, 9, 30));
        var unregistered = new PaperAccountSource("list-breakout", "breakout", PaperAccountView.Provisional, "Provisional", "the page's list", null, false, [(sold, -0.04)], new DateOnly(2026, 10, 1));
        var left = RevisionScreen.LeftOf([], new DateOnly(2026, 10, 2), [new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 2)], [unregistered]);

        Assert.Equal(
            ["Sold, bought before its first registration: OLD sold 2 Oct at $24.00, -4.0% in price on its buy of $25.00, before its first registration.", "Bought before its first registration: OLD bought 1 Oct at $25.00, at the open, before its first registration."],
            left.Select(row => $"{row.KindWords}: {row.Words}"));
    }

    // Worked by hand: the breakout's stored tests lose 0.135 and 0.02 a pick against the index's other stocks, so its two tiles
    // say so much less than those stocks and draw no sign; the heavyweights hold no such test, so their first tile says what is
    // not stored. The case for promotion sets the two ways of selling side by side over the same 1,200 and 300 picks, both as
    // leads, where the long test's own mean over other picks stood before; and the stops table says its figure as an account
    // sells today is its own walk of it.
    [Fact]
    public async Task ALeadOverOtherStocksIsNeverDrawnAsWhatTheStrategyMade()
    {
        using var loop = await LoopRedesignStore();
        using var host = new Host(loop.Root);
        using var client = host.CreateClient();

        static string[] TilesOf(string page) => [.. Blocks(WebUtility.HtmlDecode(page), "<div class=\"cu-tile\" data-result=\"(?:early|late)\">.*?</div>").Select(PlainText)];

        Assert.Equal(
            ["$0.135 less per $1 risked a pick than the index's other stocks, 2005 to 2018", "$0.020 less per $1 risked a pick than the index's other stocks, from 2019"],
            TilesOf(await client.GetStringAsync("/screens/loop?universe=400&strategy=breakout")));
        Assert.Equal("not stored how it did against its own sector's largest stocks, 2005 to 2018", TilesOf(await client.GetStringAsync("/screens/loop?universe=400&strategy=heavyweight"))[0]);

        using var store = await TakeProfitStore();
        using var deciding = new Host(store.Root, TheDecidingDay(5));
        using var reader = deciding.CreateClient();
        var page = WebUtility.HtmlDecode(await reader.GetStringAsync("/screens/loop/case?universe=400"));
        var row = Blocks(Blocks(page, "<table class=\"lm-table tp-due\" data-index=\"S&P 400\">.*?</table>").Single(), "<tr data-family=\"breakout\".*?</tr>").Single();

        string[] PicksIn(string column) => [.. Regex.Matches(Blocks(row, $"<td data-h=\"{column}\".*?</td>").Single(), "over (?<picks>[0-9,]+) picks").Select(match => match.Groups["picks"].Value)];

        Assert.Equal(["1,200", "300"], PicksIn("Long test, selling after a close"));
        Assert.Equal(["1,200", "300"], PicksIn("Long test, selling during the day"));
        Assert.All(Blocks(row, "<td data-h=\"Long test, [^\"]*\".*?</td>"), cell => Assert.DoesNotMatch("[+-]\\$", cell));
        Assert.Contains("the figure as an account sells today is that account walked again by it, so it can differ slightly from the long test's own record above.", page, StringComparison.Ordinal);
    }

    // Worked by hand: a gain carries its plus beside a loss's minus, on the chart's key and on each figure per $1 risked. A line
    // from 100 to 103 is up 3.0%, one to 97.5 down 2.5%, and one back at 100 neither. AAA, bought at $101 with $3 a share at risk
    // under its stop of $98, sold at three times that.
    // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
    [Fact]
    public async Task ThePickersGainsCarryAPlusOnItsChartsKeyAndOnEachFigurePerDollarRisked()
    {
        static (DateOnly, decimal)[] To(decimal level) => [(Sep(15), 100m), (Sep(16), 99m), (Sep(17), level)];

        var chart = SinglePageApp.JudgeChart([new("AI stock picker", To(103m)), new("Random picks", To(97.5m)), new("Just holding the index", To(100m))], [], "chart");

        Assert.Equal(
            ["AI stock picker: +3.0%", "Random picks: -2.5%", "Just holding the index: 0.0%"],
            Regex.Matches(chart, "<li class=\"judge-key-[0-9]\">(?<line>[^<]+)</li>").Select(match => match.Groups["line"].Value));

        using var store = JudgePageStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var trades = Blocks(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades")), "<section class=\"card\" data-list=\"closed\">.*?</section>").Single();
        var judge = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge"));

        Assert.Contains("<span class=\"gain\">+$3.00</span> for each $1 risked", trades, StringComparison.Ordinal);
        Assert.Contains("<div class=\"tile\" data-tile=\"made\"><b>+$3.00</b> made per $1 risked</div>", judge, StringComparison.Ordinal);
        Assert.DoesNotMatch("(?<![+-])\\$3\\.00(?:</b>)? made per \\$1 risked", judge);
    }
}
