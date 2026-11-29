using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Core.Returns;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;

namespace EquityBrief.Tests.Reading;

// read-surface, 13.5: the pages around the setup families, each read back off the rendered page over a
// constructed night the lister drew. Tonight's market line and its one list of stocks close to a buy point
// across every setup; Past picks' setup filter and label, a trailing trade drawn with no target and its
// result in multiples of its risk, and a provisional setup's trades kept out of the share; a name's page
// saying which setup lists it; and the run page's row a setup.
// see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
public partial class ReadSurface
{
    internal static readonly string[] FamilyPagesClaims =
    [
        CheckReach.Key("15.7 Tonight", "The market line, whether the market check left the lists open with the breadth and its floor"),
        CheckReach.Key("15.7 Tonight", "The market line, the buy points the page lists and how many setups list one"),
        CheckReach.Key("15.7 Tonight", "The market line, the stocks close to a buy point"),
        CheckReach.Key("15.7 Tonight", "The market line, the trades still open linking to Past picks"),
        CheckReach.Key("15.7 Tonight", "Close to a buy point across the setups, one row a stock and setup with the setup's label"),
        CheckReach.Key("15.7 Tonight", "Close to a buy point across the setups, the one gate it missed in the gate's words"),
        CheckReach.Key("15.7 Tonight", "Close to a buy point across the setups, the count shown of the count there are"),
        CheckReach.Key("15.9 Name", "The setup the page lists the name under, the setup that lists it with its place and the other setups it qualified under"),
        CheckReach.Key("15.9 Name", "The setup the page lists the name under, a sentence for a setup that passed it and holds it back"),
        CheckReach.Key("15.10 Run", "The setup families, one row a setup in the page's order"),
        CheckReach.Key("15.10 Run", "The setup families, live with the day its rule was registered or provisional"),
        CheckReach.Key("15.10 Run", "The setup families, the variants scored beside it"),
        CheckReach.Key("15.10 Run", "The setup families, what it lists on the night and the trades listed under it so far"),
        CheckReach.Key("15.10 Run", "The setup families, its record against what it waits for or the words saying it starts at the freeze"),
        CheckReach.Key("15.17 Past picks", "The setup filter, one chip a setup with its trades and the counts following the setup chosen"),
        CheckReach.Key("15.17 Past picks", "The setup a trade was listed under, a label on its row"),
        CheckReach.Key("15.17 Past picks", "A trailing trade, drawn with no target and its result in multiples of its risk"),
        CheckReach.Key("15.17 Past picks", "A provisional setup's trades, marked and counted in no share"),
    ];

    // The night the pages are read for. The pullback lists F1 to F5 and holds HELD back, as the framework's
    // night does. The breakout passes K1 and K2, and K3 is one gate short of it, its volume. The night
    // before, the page listed a breakout, B0, bought at 50 with the stop at 47: it closed at 51 and then at
    // 49.9, under its trail of 48 raised to... its stop of 47 raised by the close of 51 to 48, so 49.9 did
    // not sell it and it is still open on the night.
    internal static async Task<TemporaryStore> FamilyPagesStore()
    {
        var store = await FamilyNightStore();

        // K1 to K3 miss two of the pullback's gates, so none is a single gate short of a pullback.
        Evening(store, TheSwitch, filter: false, [new Member("K1", Trend: false, Setup: false), new Member("K2", Trend: false, Setup: false), new Member("K3", Trend: false, Setup: false), new Member("K4", Trend: false, Setup: false)]);
        BreakoutAnswer(store, "K1", 1, "50", "49.5", 2.1, 0.8, "47");
        BreakoutAnswer(store, "K2", 2, "80.25", "80", 1.6, 1, "76.25");
        BreakoutAnswer(store, "K3", null, "30", "29", 1.2, 0.7, "28", volume: false);

        // K4 is two gates short of a breakout, its high and its volume, so it is close to no buy point.
        BreakoutAnswer(store, "K4", null, "40", "45", 1.1, 0.7, "38", newHigh: false, volume: false);

        // Each trade the page lists holds an outcome row not yet decided, as the filler writes one the night
        // a trade is listed: the pullback's five tonight and HELD's the night before under the plan clear
        // of the noise, and the breakout's two tonight under its own horizon.
        foreach (var (ticker, session, horizon) in new[]
        {
            ("F1", TheSwitch, "clear"), ("F2", TheSwitch, "clear"), ("F3", TheSwitch, "clear"), ("F4", TheSwitch, "clear"), ("F5", TheSwitch, "clear"),
            ("HELD", BeforeTheSwitch, "clear"), ("K1", TheSwitch, "breakout"), ("K2", TheSwitch, "breakout"),
        })
        {
            store.Execute(
                "INSERT INTO forward_return (ticker, session_date, horizon, outcome, resolved_on, return_pct, base_rate, break_even) " +
                $"VALUES ('{ticker}', '{session}', '{horizon}', NULL, NULL, NULL, NULL, NULL);");
        }

        // The breakout the page listed five nights before, on a night the families drew, sold under its
        // trail three sessions later at 53 from a buy at 50 with the stop at 47: 6 per cent on 6 at risk.
        const string Earlier = "2026-09-25";

        store.Execute($"INSERT INTO family_night (session_date, families) VALUES ('{Earlier}', '[\"pullback\",\"breakout\"]');");
        store.Execute(
            "INSERT INTO family_result (session_date, ticker, family, passed, missed, place, entry, stop, target, order_by, exclusions, gates) " +
            $"VALUES ('{Earlier}', 'B0', 'breakout', 1, 0, 1, '50', '47', NULL, 2.0, '[]', '{{\"gates\":[]}}');");
        store.Execute(
            "INSERT INTO family_pick (session_date, ticker, family, state, place, also, held_family, held_night) " +
            $"VALUES ('{Earlier}', 'B0', 'breakout', 'listed', 1, '[]', NULL, NULL);");
        store.Execute(
            "INSERT INTO forward_return (ticker, session_date, horizon, outcome, resolved_on, return_pct, base_rate, break_even, planned_risk) " +
            $"VALUES ('B0', '{Earlier}', 'breakout', '{TrailingExit.Trailed}', '2026-09-30', 6.0, NULL, NULL, 6.0);");
        PickBar(store, "B0", Earlier, "50");

        // The night's breadth as the market reader stored it, 60 per cent, over the floor of 50 the gates read.
        store.Execute(
            "INSERT INTO market_reading (session_date, members, counted, above, breadth, counted_context, above_context, breadth_context, volume_counted, median_volume_ratio) " +
            $"VALUES ('{TheSwitch}', 10, 10, 6, 0.6, 10, 5, 0.5, 10, 0.9);");

        // The reviewer's line for the pullback whose plan the page opens: 40 past cases, 22 reaching the take-profit and 31 cents
        // made on average per $1 risked, matched on two readings; the pick still open.
        store.Execute(
            "INSERT INTO review (night, index_code, family, kind, ticker, cases, reached, mean, matched_on, run_id) " +
            $"VALUES ('{TheSwitch}', 'GSPC', 'pullback', 'pick', 'F3', 40, 22, 0.31, 'rsi,return_quarter', 'review-pages');");

        await RedrawTheFamilies(store);
        FillAtTheirOwnBuy(store);

        return store;
    }

    [Fact]
    public async Task TonightOpensOnTheMarketLineAndEachSetupsCardDrawsItsStocksCloseToABuyPointBehindAnExpander()
    {
        using var store = await FamilyPagesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}"));
        var families = SetupFamilies.InPageOrder.Count;

        // The line. The market gate every row stored is open at a breadth of 60 per cent over a floor of 50.
        // The page lists seven buy points, F1 to F5 and K1 and K2, across two setups. Two stocks are a single
        // gate short: N1 under the pullback, its trade, and K3 under the breakout, its volume. One trade is
        // still open, HELD's from the night before; B0's finished on 2026-09-30.
        var line = Assert.Single(Blocks(page, "<p class=\"market-line\".*?</p>"));

        // The members a setup passed and the members of the index on the night, read off the store: the swing
        // filter's passes and every other family's, and the S&P 500's spans holding the night.
        var passed = Strings(store, $"SELECT COUNT(*) FROM (SELECT ticker FROM gate_result WHERE session_date = '{TheSwitch}' AND passed = 1 UNION SELECT ticker FROM family_result WHERE session_date = '{TheSwitch}' AND passed = 1);").Single();
        var members = Strings(store, $"SELECT COUNT(DISTINCT ticker) FROM membership WHERE index_code = 'GSPC' AND (joined IS NULL OR joined <= '{TheSwitch}') AND (\"left\" IS NULL OR \"left\" > '{TheSwitch}');").Single();

        Assert.Equal(
            FormattableString.Invariant($"<p class=\"market-line\" data-index=\"S&P 500\" data-open=\"true\" data-breadth=\"0.6\" data-floor=\"0.5\" data-passed=\"{passed}\" data-members=\"{members}\" data-buy-points=\"7\" data-setups-listing=\"2\" data-setups=\"{families}\" data-close=\"2\" data-open-trades=\"1\">"),
            line[..(line.IndexOf('>') + 1)]);
        Assert.Contains("<b class=\"market-open\">The market is healthy enough to buy.</b> 60.0% of S&P 500 stocks are above their 200-day average. The setups only buy when at least 50% are, because buying when most stocks are falling has lost money in the past.", line, StringComparison.Ordinal);

        // From 22.6 the market line opens Tonight in one minute, its first line, the picks, the trades still open and the
        // stocks one step from qualifying the three after it, each a bold sentence with one line beneath, worked by hand:
        // seven picks from the pullback and the breakout, filled on the night itself here, with HELD's trade eight open, the
        // drift and the fundamentals the two other setups finding none; none ended tonight, B0's having ended on 2026-09-30;
        // N1 and K3 one step short.
        // From 24.46 the tiles at a glance carry the counts, the new ideas' tile the picks, the setups' table the setup that
        // found nothing and the stocks one step short, and the line beneath the tiles the open trades.
        var minute = Assert.Single(Blocks(page, "<section class=\"tn-glance\".*?</section>"));
        Assert.StartsWith("<section class=\"tn-glance\" aria-label=\"Tonight at a glance\" data-card=\"one-minute\" data-picks=\"7\" data-open-trades=\"1\" data-ended=\"0\" data-one-step=\"2\">", minute, StringComparison.Ordinal);
        // From the operator's order of 2026-11-14 the line beneath names the setup that found nothing, the drift, the
        // fundamentals drawing no tile, and the open line names the index and those the current rules bought since the
        // earliest of the live rules' versions, the pullback's of 25 Sep.
        Assert.Contains("<span class=\"g-s\">7 new picks to buy at Monday's open, from the pullback and the breakout.</span>", minute, StringComparison.Ordinal);
        Assert.Contains("Earnings drift found nothing tonight.", Assert.Single(Blocks(page, "<section class=\"card tn-setups\".*?</thead>")), StringComparison.Ordinal);
        Assert.Contains("<span class=\"g-s\">None ended tonight.</span>", minute, StringComparison.Ordinal);
        Assert.Contains("<p class=\"tn-open\" data-line=\"open\">8 trades are open on the S&P 500, 8 of them bought under the current rules since 25 Sep. <a href=\"#/picks?status=open\">See them on Past picks</a>, and those bought under the current rules on <a href=\"#/paper\">Paper trading</a></p>", page, StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($"<div class=\"minute-line\" data-line=\"one-step\"><p class=\"minute-head\"><b>2 stocks are one step from qualifying.</b></p><p class=\"minute-said\">They could become picks in the next few nights. <a class=\"close-open\" href=\"#/night/{TheSwitch}?universe=500&close=open\">See which, and the step each is missing</a></p></div>"), page, StringComparison.Ordinal);

        // Read back against the store: the buy points are the listed rows, and the open trade is the one
        // listed trade before the night with no outcome decided by it.
        Assert.Equal(["7"], Strings(store, $"SELECT COUNT(*) FROM family_pick WHERE session_date = '{TheSwitch}' AND state = 'listed';"));

        // From 19.3 each setup's own stocks one gate short stand behind its card's expander, the list across the setups
        // gone: the pullback's N1, which missed its trade, and the breakout's K3, which missed its volume, from 22.6 the
        // step in the reader's words and the stored words under the pointer.
        static string CloseOf(string page, string family) =>
            Assert.Single(Blocks(SetupCardOf(page, family), "<details class=\"expander close-rows\".*?</details>"));

        var pullbackClose = CloseOf(page, "pullback");
        var breakoutClose = CloseOf(page, "breakout");

        Assert.Equal(["N1|trade"], Regex.Matches(pullbackClose, "<tr data-ticker=\"([^\"]+)\" data-gate=\"([^\"]+)\">").Select(match => $"{match.Groups[1].Value}|{match.Groups[2].Value}"));
        Assert.Equal(["K3|volume"], Regex.Matches(breakoutClose, "<tr data-ticker=\"([^\"]+)\" data-gate=\"([^\"]+)\">").Select(match => $"{match.Groups[1].Value}|{match.Groups[2].Value}"));
        Assert.Contains("<td class=\"missed-gate\" title=\"the volume against its average\"><b>Volume too light</b></td>", breakoutClose, StringComparison.Ordinal);
        Assert.Contains("<summary>Stocks one step short (1)</summary>", breakoutClose, StringComparison.Ordinal);
        Assert.DoesNotContain("close-across", page, StringComparison.Ordinal);

        // And the other way: every member the breakout stored as one gate short with nothing excluding it is a row of its
        // card's expander.
        Assert.Equal(
            Strings(store, $"SELECT ticker FROM family_result WHERE session_date = '{TheSwitch}' AND passed = 0 AND missed = 1 AND exclusions = '[]' ORDER BY ticker;"),
            Regex.Matches(breakoutClose, "<tr data-ticker=\"([^\"]+)\"").Select(match => match.Groups[1].Value));

        // A night the market check closed says so on the line, with both figures, and lists nothing.
        using var closed = new TemporaryStore().Migrated();

        OpenCloseVersion(closed);
        Evening(closed, TheSwitch, filter: true, [.. Enumerable.Range(0, 6).Select(at => new Member($"M{at}", Market: false))]);
        closed.Execute(
            "INSERT INTO market_reading (session_date, members, counted, above, breadth, counted_context, above_context, breadth_context, volume_counted, median_volume_ratio) " +
            $"VALUES ('{TheSwitch}', 6, 6, 2, 0.4, 6, 3, 0.5, 6, 0.9);");
        await DrawTheFamilies(closed, TheSwitch);

        using var closedHost = new Host(closed.Root);
        using var closedClient = closedHost.CreateClient();

        var shut = Assert.Single(Blocks(WebUtility.HtmlDecode(await closedClient.GetStringAsync($"/screens/tonight/{TheSwitch}")), "<p class=\"market-line\".*?</p>"));

        Assert.Contains("data-open=\"false\" data-breadth=\"0.4\" data-floor=\"0.5\" ", shut, StringComparison.Ordinal);
        Assert.Contains("data-buy-points=\"0\" data-setups-listing=\"0\"", shut, StringComparison.Ordinal);
        Assert.Contains("<b class=\"market-closed\">The market check is closed: no new buys tonight.</b> 40.0% of S&P 500 stocks are above their 200-day average. The setups only buy when at least 50% are, because buying when most stocks are falling has lost money in the past.", shut, StringComparison.Ordinal);
    }

    // The rows 19.2 adds that this check reaches: the three marks, Tonight's top and the date line's night, and the chart
    // of what is behind a stock on its card and its page.
    internal static readonly string[] ColourAndTopRows =
    [
        CheckReach.Key("15.5 The mark vocabulary", "Family tag"),
        CheckReach.Key("15.5 The mark vocabulary", "Setup tile"),
        CheckReach.Key("15.5 The mark vocabulary", "What is behind it"),
        CheckReach.Key("15.7 Tonight", "Tonight's setups"),
        CheckReach.Key("15.7 Tonight", "Tonight's buy points"),
        CheckReach.Key("15.7 Tonight", "The night's state, a night not yet run drawing no notice but the date line saying when tonight's night runs in New York's time with UTC beneath the pointer"),
        CheckReach.Key("15.18 The decision card", "What is behind it"),
        CheckReach.Key("15.9 Name", "Swing readings, the chart of what is behind the stock beneath them"),
    ];

    // The rows 19.2 moves from Tonight to the Run page under their new keys, reached where the old ones were.
    internal static readonly string[] MovedToTheRunPageRows =
    [
        CheckReach.Key("15.10 Run", "How last night went, how long the night took"),
        CheckReach.Key("15.10 Run", "How last night went, the harness verdict"),
        CheckReach.Key("15.10 Run", "Research and spend, from 19.7 what research spent on the night's day and in its month against their caps"),
        CheckReach.Key("15.10 Run", "Research and spend, the reports carrying fresh prose against reused"),
        CheckReach.Key("15.10 Run", "Reason totals"),
    ];

    // Each fold of a buy points table in its order: its id, the row it is for, whether it is hidden, and what it holds,
    // read to the next row or to the line beneath the table, since a fold's card holds sections of its own.
    internal static IReadOnlyList<(string Id, string Ticker, bool Hidden, string Body)> Folds(string points) =>
    [
        .. Regex.Matches(points, "<tr class=\"fold-row\" id=\"([^\"]+)\" data-fold-for=\"([^\"]+)\"( hidden)?><td colspan=\"9\"><div class=\"row-open\">(.*?)</div></td></tr>(?=<tr data-ticker=|</tbody></table></div><p class=\"buys-read\">)", RegexOptions.Singleline)
            .Select(match => (match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Success, match.Groups[4].Value)),
    ];

    // The buy points table whole, to the line beneath it.
    internal static string BuyPointsOf(string page) =>
        Assert.Single(Blocks(page, "<table class=\"list-table buy-points\".*?</table></div><p class=\"buys-read\">"));

    // From 24.46 each plan Tonight draws in the list's order: its id, its stock, its group, whether it is hidden, its header and
    // its card to its end.
    internal static IReadOnlyList<(string Id, string Ticker, string Group, bool Hidden, string Header, string Body)> Plans(string page) =>
    [
        .. Regex.Matches(page, "<article class=\"pl-plan[^\"]*\" id=\"([^\"]+)\" data-plan=\"([^\"]+)\" data-g=\"([^\"]+)\" data-family=\"[^\"]+\" data-card-night=\"[^\"]+\"( hidden)?>(.*?</header>)(.*?)</article>", RegexOptions.Singleline)
            .Select(match => (match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value, match.Groups[4].Success, match.Groups[5].Value, match.Groups[6].Value)),
    ];

    // 19.2, and from the 19.2 correction of 2026-10-21: Tonight opens on a tile a setup in the one family order and one
    // table of tonight's buy points across every setup, each tile's count and state worked by hand off the night the lister
    // drew, and every row folding beneath it its pick's card, from 22.6 with its setup's own plan and from the 22.6
    // correction of 2026-10-25 the stock's entry and exit plan beneath it, each fold closed where the link names no row and
    // the one a link names open, opened and closed by the control in its row's stock cell.
    // see: A pick's page heads its rule's plan as traded and draws every other way in open beneath it, headed as not traded
    // see: Each setup family has a hue of its own drawn as a mark and a tint beside its word, the Fundamentals family's among them
    [Fact]
    public async Task TonightOpensOnATileASetupAndOneTableOfBuyPointsEachFoldingItsPlanAndCardBeneathIt()
    {
        using var store = await FamilyPagesStore();

        await new EquityBrief.Worker.Cards.DecisionCards(new WaitedClock(new DateTimeOffset(2026, 10, 2, 23, 50, 0, TimeSpan.Zero)), store.DatabaseFile).RunAsync("cards");

        // F3's plan as the night stored it: one tranche from 95.5 to 97.25 stopped at 94, the whole position wrong under 94,
        // and one exit from 110 to 112, three rows of a plan over a band beneath the price and one above it, with no event, no
        // sizing and no earnings rule, which the stock's page reads.
        store.Execute(
            "INSERT INTO ladder (ticker, as_of, trend_state, plan) VALUES " +
            $"('F3', '{TheSwitch}', 'uptrend', '{{\"tranches\":[{{\"lowEdge\":\"95.5\",\"highEdge\":\"97.25\",\"condition\":\"ReachesTheZone\",\"stop\":\"94\"}}],\"exits\":[{{\"lowEdge\":\"110\",\"highEdge\":\"112\",\"traded\":true,\"trailing\":false,\"fraction\":\"1/1\",\"reason\":null}}],\"invalidation\":\"94\",\"events\":[],\"arithmetic\":{{\"absent\":\"No sizing is stored for it.\"}},\"earningsRule\":[]}}');");
        store.Execute(
            "INSERT INTO level (ticker, as_of, low_edge, high_edge, role, immediate, strength, has_non_average_anchor, members) VALUES " +
            $"('F3', '{TheSwitch}', '95.5', '97.25', 'support', 1, 3, 1, '[]'), ('F3', '{TheSwitch}', '110', '112', 'resistance', 1, 2, 1, '[]');");

        // F3's close that night, at the 100 its plan is entered at, which its entry and exit plan is drawn against.
        PickBar(store, "F3", TheSwitch, "100");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}"));

        // The tiles, by hand: the pullback lists F1 to F5, five, and holds HELD back for its trade still open; the breakout
        // lists K1 and K2, two, holding none back; the drift lists nothing on a night the market check is open with
        // nothing forming and no stock one step short of it; and the sector heavyweights hold nothing, their card naming
        // its next rebalance on Tuesday 2026-10-06, which from Friday 2026-10-02 is Monday the 5th and Tuesday the 6th,
        // two sessions. Each in the one order, the heavyweights last of the families, from 22.6 each with tonight's line in
        // words, and from 22.9 Quality at a fair price's after them, its step having read no night of this store.
        // From 24.46 the tiles are the setups' table's rows, each with tonight's line in its third cell.
        var tiles = Assert.Single(Blocks(page, "<table class=\"list-table st-tbl\">.*?</thead>"));
        var setupRows = Regex.Matches(page, "<tr class=\"st-row[^\"]*\" data-setup=\"([^\"]+)\" data-count=\"(\\d+)\" data-state=\"([^\"]+)\">(.*?)</tr>", RegexOptions.Singleline);

        Assert.Contains("<th>Tonight</th>", tiles, StringComparison.Ordinal);
        Assert.Contains("data-next-rebalance=\"2026-10-06\"", HeavyweightCardOf(page), StringComparison.Ordinal);
        Assert.Equal(
            [
                ("pullback", "5", "5 picks tonight.", "1 held back by a trade still open"),
                ("breakout", "2", "2 picks tonight.", "listing tonight"),
                ("drift", "0", "No picks tonight.", "nothing tonight"),
                ("improving", "0", "Its first night has not run yet.", "read nightly"),
                ("heavyweight", "0", "0 holdings. Next reshuffle in 2 trading days.", "rebalance in 2 sessions"),
                ("quality", "0", "Its first holdings are chosen on its first night.", "kept monthly"),
            ],
            setupRows.Select(match => (match.Groups[1].Value, match.Groups[2].Value, Regex.Matches(match.Groups[4].Value, "<td>(.*?)</td>", RegexOptions.Singleline)[2].Groups[1].Value, match.Groups[3].Value)));

        // From 22.13 the Fundamentals family's tile in the fundamentals-first family's slot, after the drift's.
        Assert.Equal(
            [.. SetupFamilies.InPageOrder.Select(family => family.Name), ImprovingRule.Name, HeavyweightRule.Name, QualityRule.Name],
            setupRows.Select(match => match.Groups[1].Value));

        // The counts read back against the store: the listed rows a family, and the held-back one the pullback's.
        Assert.Equal(["breakout 2", "pullback 5"], Strings(store, $"SELECT family || ' ' || COUNT(*) FROM family_pick WHERE session_date = '{TheSwitch}' AND state = 'listed' GROUP BY family ORDER BY family;"));

        // From 24.46 the new ideas in the list of every plan: the pullback's five in its own order, then the breakout's two,
        // each tagged with its setup.
        Assert.Equal(
            ["pullback F1", "pullback F2", "pullback F3", "pullback F4", "pullback F5", "breakout K1", "breakout K2"],
            Regex.Matches(page, "<a class=\"pl-row[^\"]*\" href=\"[^\"]+\" data-plan-id=\"[^\"]+\" data-g=\"new\" data-ticker=\"([^\"]+)\" data-family=\"([^\"]+)\"")
                .Select(match => $"{match.Groups[2].Value} {match.Groups[1].Value}"));

        // With no plan in the link the list's first plan is shown and every other drawn hidden, each holding its pick's card
        // and its one plan, the night's seven cards one a plan; no row is selected for the page, and no row leaves it.
        var folds = Plans(page).Where(plan => plan.Group == "new").ToArray();

        Assert.Equal(["F1", "F2", "F3", "F4", "F5", "K1", "K2"], folds.Select(fold => fold.Ticker));
        Assert.Equal(["F1"], folds.Where(fold => !fold.Hidden).Select(fold => fold.Ticker));
        Assert.All(folds, fold => Assert.Matches($"<div class=\"decision-card\" data-index=\"GSPC\" data-family=\"[a-z]+\" data-ticker=\"{fold.Ticker}\"", fold.Body));
        Assert.Equal(7, Strings(store, $"SELECT COUNT(*) FROM decision_card WHERE session_date = '{TheSwitch}' AND held_again IS NULL;").Select(int.Parse).Single());
        Assert.Contains("data-selected=\"none\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-select-href", page, StringComparison.Ordinal);

        // Each row of the list names its plan, the plan's address its link.
        Assert.Equal(
            folds.Select(fold => fold.Id),
            Regex.Matches(page, "<a class=\"pl-row[^\"]*\" href=\"#/tonight/plan/[^\"]+\" data-plan-id=\"([^\"]+)\" data-g=\"new\"").Select(match => match.Groups[1].Value));
        Assert.Equal("plan-new-pullback-f2", folds[1].Id);

        // From the 22.6 correction of 2026-10-25 a pick's fold draws the stock's entry and exit plan beneath its setup's own
        // plan. F3's night stored a levels plan of three rows over two bands: a tranche from 95.50 to 97.25 bought on the
        // price reaching it and stopped at 94, the stop the whole position is wrong under, and one exit from 110 to 112
        // selling the whole position. Its fold draws the setup's own plan first, one stop and one target, the 96 and 110
        // its pick stored, with the line saying the trade is sold by those exits alone; then the plan column of the three
        // rows against F3's close that night and the plan's two tables in the reader's words; then the link to the stock's
        // full page, where no level summary is repeated.
        var planned = folds.Single(fold => fold.Ticker == "F3").Body;
        var close = Strings(store, $"SELECT close FROM bar WHERE ticker = 'F3' AND session_date = '{TheSwitch}';").Single();
        var levels = Assert.Single(Blocks(planned, "<section class=\"card-levels\".*?</section>"));

        Assert.True(
            planned.IndexOf("<section class=\"card-plan\"", StringComparison.Ordinal) is var plan and >= 0 && plan < planned.IndexOf("<section class=\"card-levels\"", StringComparison.Ordinal),
            "F3's entry and exit plan is not drawn beneath its setup's own plan.");
        Assert.Single(Regex.Matches(planned, "<div class=\"plan-tile\" data-tile=\"stop\"><span class=\"tile-label\">Sell if it closes below</span><b class=\"loss\">96.00</b>"));
        Assert.Single(Regex.Matches(planned, "<div class=\"plan-tile\" data-tile=\"target\"><span class=\"tile-label\">Take profit at</span><b class=\"gain\">110.00</b>"));
        Assert.Contains($"<p class=\"card-note\">{EquityBrief.Web.Marks.MarkRenderer.OnePlanSays("pullback", below: true)}</p>", planned, StringComparison.Ordinal);
        Assert.StartsWith("<section class=\"card-levels\" data-ticker=\"F3\" data-plan-rows=\"3\" data-traded=\"false\"><h5>Entry and exit plan: another way in, worked from the support and resistance levels, not traded</h5><div class=\"plan-grid\"><div class=\"fig\"><svg class=\"plan-column\"", levels, StringComparison.Ordinal);
        Assert.Contains("<p class=\"another-stops\">Its stop, 94.00, is its own: the pullback's trade is sold on a close below 96.00.</p></section>", levels, StringComparison.Ordinal);
        Assert.DoesNotContain("<details", levels, StringComparison.Ordinal);
        Assert.Contains($"data-ticker=\"F3\" data-rows=\"3\" data-close=\"{close}\"", levels, StringComparison.Ordinal);
        Assert.Equal(
            ["tranche|95.5|97.25", "invalidation|94|94", "exit|110|112"],
            Regex.Matches(levels, "<g class=\"plan-row\" data-kind=\"([^\"]+)\" data-low-edge=\"([^\"]+)\" data-high-edge=\"([^\"]+)\"").Select(match => $"{match.Groups[1].Value}|{match.Groups[2].Value}|{match.Groups[3].Value}"));
        Assert.Contains("<tr data-low-edge=\"95.5\" data-high-edge=\"97.25\"><td class=\"num\">95.50 to 97.25</td><td>the price reaching the zone</td><td>a daily close below 94.00, where the whole position is wrong</td></tr>", levels, StringComparison.Ordinal);
        Assert.Contains("<td class=\"num\">110.00 to 112.00</td><td>sell 1/1 of the position</td></tr>", levels, StringComparison.Ordinal);
        Assert.DoesNotContain("level-summary", planned, StringComparison.Ordinal);
        // From 24.46 the plan's header links the chart and the stock's full page.
        var header = Plans(page).Single(plan => plan.Ticker == "F3" && plan.Group == "new").Header;

        Assert.Contains("<a href=\"#/chart/F3\">Chart</a><a href=\"#/name/F3\">The stock's full page</a>", header, StringComparison.Ordinal);

        // A pick whose night stored no plan, F1 among the six, its few bars starting after the store's and giving no level, says
        // why in the plan's place. A stock with its full history and no plan stored says that, which PlainWords holds.
        var unplanned = folds.Single(fold => fold.Ticker == "F1").Body;

        Assert.Contains("<section class=\"card-levels\" data-ticker=\"F1\" data-plan-rows=\"0\"><h5>Entry and exit plan</h5><p class=\"degraded\" data-plan=\"none\">No entry and exit plan is drawn for F1: This stock started trading on ", unplanned, StringComparison.Ordinal);
        Assert.Contains("and too few for any support or resistance level, so no plan can be drawn.</p></section>", unplanned, StringComparison.Ordinal);

        // Every pick's fold draws its plan section open, as it drew before PR 660 folded it, none of them inside a fold of its
        // own: the rule's plan headed as traded, and the entry and exit plan beneath it headed as not traded wherever it
        // draws a plan. F3's stock page draws the plan open beneath the pick's own exit in the order it drew before: the
        // diagram, the share of each tranche, around the next report, the sizing arithmetic and how to read it. The one fold a
        // pick's fold holds is the readings its past cases were matched on, beneath the setups most like it.
        // see: A pick's page heads its rule's plan as traded and draws every other way in open beneath it, headed as not traded
        Assert.All(folds, fold =>
        {
            Assert.DoesNotContain("<details", Regex.Replace(fold.Body, "<details class=\"fold card-push\"><summary>The readings the past cases were matched on</summary>.*?</details>", string.Empty, RegexOptions.Singleline), StringComparison.Ordinal);
            Assert.Contains("<h5>The plan, as traded</h5>", fold.Body, StringComparison.Ordinal);
            Assert.Single(Blocks(fold.Body, "<section class=\"card-levels\".*?</section>"));
        });
        Assert.All(
            folds.Where(fold => fold.Body.Contains("plan-grid", StringComparison.Ordinal)),
            fold => Assert.Contains($"<section class=\"card-levels\" data-ticker=\"{fold.Ticker}\" data-plan-rows=\"3\" data-traded=\"false\"><h5>Entry and exit plan: another way in, worked from the support and resistance levels, not traded</h5><div class=\"plan-grid\">", fold.Body, StringComparison.Ordinal));
        Assert.Contains(folds, fold => fold.Ticker == "F3" && fold.Body.Contains("plan-grid", StringComparison.Ordinal));

        var stockPage = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/name/F3"));
        var planRegion = stockPage[stockPage.IndexOf("<p class=\"picks-exit\" data-family=\"pullback\">", StringComparison.Ordinal)..];

        Assert.DoesNotContain("<details class=\"another-way\"", stockPage, StringComparison.Ordinal);
        Assert.Contains("<h5>The plan, as traded</h5>", stockPage, StringComparison.Ordinal);
        Assert.Equal(
            [0, 1, 2, 3, 4, 5],
            new[]
            {
                "<p class=\"picks-exit\"",
                "<h5 class=\"another-way\" data-traded=\"false\">Entry and exit plan: another way in, worked from the support and resistance levels, not traded</h5><div class=\"plan-grid\">",
                "<div class=\"sub\">Each tranche's share, risk and reward to risk</div>",
                "<div class=\"sub\">Around the next report</div>",
                "<div class=\"sub\">Sizing arithmetic</div>",
                "How to read the plan.",
            }.Select(part => planRegion.IndexOf(part, StringComparison.Ordinal)).Select((at, place) => (at, place)).OrderBy(one => one.at).Select(one => one.at < 0 ? -1 : one.place));

        // F2 named in the link: its plan alone shown and its row of the list marked, every other plan hidden.
        var named = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}?name=F2"));

        Assert.Equal(["F2"], Plans(named).Where(fold => !fold.Hidden).Select(fold => fold.Ticker));
        Assert.Matches("<a class=\"pl-row on\" href=\"#/tonight/plan/F2\" data-plan-id=\"plan-new-pullback-f2\"", named);
        Assert.Single(Regex.Matches(named, "<a class=\"pl-row on\""));
        Assert.Contains("data-selected=\"F2\"", named, StringComparison.Ordinal);
        Assert.DoesNotContain("data-card=\"selected\"", named, StringComparison.Ordinal);

        // A name the list does not hold shows the list's first plan.
        Assert.Equal(["F1"], Plans(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}?name=ZZZ"))).Where(fold => !fold.Hidden).Select(fold => fold.Ticker));

        // The page's script opens and closes a fold from its control or a press on its row, a fold the link names leaving
        // the link once closed, and keeps every card row and fold open before a press open when the page is drawn again;
        // the stylesheet draws a fold as the open row was drawn and stands the row a link names clear of the masthead.
        var shell = await client.GetStringAsync("/");

        Assert.Contains("const fold = row.getAttribute('data-fold');", shell, StringComparison.Ordinal);
        Assert.Contains("opened.hidden = !opened.hidden;", shell, StringComparison.Ordinal);
        Assert.Contains("named.classList.remove('sel');", shell, StringComparison.Ordinal);
        Assert.Contains("history.replaceState(null, '', merged('name', null));", shell, StringComparison.Ordinal);
        Assert.Contains("form.closest('tr.card-row, tr.fold-row, section.name-card')", shell, StringComparison.Ordinal);
        Assert.Contains("[...screen.querySelectorAll('tr.card-row:not([hidden]), tr.fold-row:not([hidden])')]", shell, StringComparison.Ordinal);
        Assert.Contains("reopened.matches('tr.card-row, tr.fold-row')", shell, StringComparison.Ordinal);
        Assert.Contains(".buy-points tr.fold-row>td{white-space:normal;background:var(--plot);padding:12px}", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains(".buy-points tr[data-fold]{scroll-margin-top:84px}", Stylesheet.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("family-table", page, StringComparison.Ordinal);
        Assert.Equal(
            ["pullback F1,F2,F3,F4,F5", "breakout K1,K2"],
            Regex.Matches(page, "<section class=\"family-card\" data-family=\"([^\"]+)\".*?<ul class=\"sp-rows\" data-rows=\"picks\" data-count=\"\\d+\">(.*?)</ul>", RegexOptions.Singleline)
                .Select(match => $"{match.Groups[1].Value} {string.Join(",", Regex.Matches(match.Groups[2].Value, "<a class=\"sp-line\" data-plan-line data-ticker=\"([^\"]+)\"").Select(one => one.Groups[1].Value))}"));
    }

    [Fact]
    public async Task PastPicksFiltersBySetupLabelsEachTradeAndKeepsAProvisionalSetupsTradesOutOfTheShare()
    {
        using var store = await FamilyPagesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        // Every trade the page listed: the pullback's F1 to F5 tonight and HELD the night before, six; and
        // the breakout's K1 and K2 tonight and B0 on 2026-09-25, three. Nine in all.
        var all = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/picks"));

        Assert.Contains("data-trades=\"9\" data-shown=\"9\"", all, StringComparison.Ordinal);
        Assert.Equal(
            [("all", "9"), ("pullback", "6"), ("breakout", "3")],
            Regex.Matches(all, "<a class=\"chip\" data-filter=\"setup\" data-value=\"([^\"]+)\"[^>]*>[^<]+<span class=\"n\">(\\d+)</span>").Select(match => (match.Groups[1].Value, match.Groups[2].Value)));

        // The breakout's trades are a provisional setup's: three, marked, and in no share.
        Assert.Contains("<p class=\"provisional-count\" data-provisional=\"3\">3 of them were listed by a setup not yet frozen: followed like any other, and in no share and no average until its freeze.</p>", all, StringComparison.Ordinal);

        // The filter keeps exactly the breakout's trades, newest first, and the counts follow: three listed,
        // two open and one finished.
        var breakouts = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/picks?setup=breakout"));

        Assert.Contains("data-trades=\"3\" data-shown=\"3\"", breakouts, StringComparison.Ordinal);
        Assert.Equal(
            ["K1", "K2", "B0"],
            Regex.Matches(breakouts, "<tr data-ticker=\"([^\"]+)\" data-night=").Select(match => match.Groups[1].Value));
        Assert.Equal(
            Strings(store, "SELECT ticker FROM family_pick WHERE family = 'breakout' AND state = 'listed' ORDER BY session_date DESC, place;"),
            Regex.Matches(breakouts, "<tr data-ticker=\"([^\"]+)\" data-night=").Select(match => match.Groups[1].Value));
        Assert.Contains("<a class=\"chip\" data-filter=\"setup\" data-value=\"breakout\" aria-pressed=\"true\" href=\"#/picks?setup=breakout\">Breakout<span class=\"n\">3</span></a>", breakouts, StringComparison.Ordinal);
        Assert.Contains("href=\"#/picks?setup=breakout&status=open\"", breakouts, StringComparison.Ordinal);

        // Each row carries its setup's label, marked provisional; a pullback's row carries the pullback's.
        var sold = breakouts[breakouts.IndexOf("<tr data-ticker=\"B0\"", StringComparison.Ordinal)..];

        sold = sold[..sold.IndexOf("</tr>", StringComparison.Ordinal)];

        Assert.Contains("<td class=\"setup\" data-setup=\"breakout\" data-provisional=\"true\"><span class=\"tag-stack\">Breakout <span class=\"vtag\">starting settings, not yet registered</span></span></td>", sold, StringComparison.Ordinal);
        Assert.Matches("<td class=\"setup\" data-setup=\"pullback\" data-provisional=\"false\"><span class=\"tag-stack\">Pullback<a class=\"vtag\" data-revision=\"[0-9]+\" data-family=\"pullback\" href=\"[^\"]+\">Revision [0-9]+, running since [^<]+</a></span></td>", all);

        // B0, the trailing trade: bought at 50 with the stop at 47 and no target, sold at its trailing stop
        // 6 per cent up on the 6 per cent it risked, a result of +1.00 times its risk.
        Assert.Contains("data-buy=\"50\">50.00</td><td class=\"r num\" data-stop=\"47\">47.00</td><td class=\"r num\" data-target=\"none\">trailing</td>", sold, StringComparison.Ordinal);
        Assert.Contains("trailing stop, no target", sold, StringComparison.Ordinal);
        Assert.Contains("data-result=\"1\">+1.00 ×</td>", sold, StringComparison.Ordinal);
        Assert.Equal(TrailingExit.Trailed, Strings(store, "SELECT outcome FROM forward_return WHERE ticker = 'B0';").Single());

        // The pullback's filter keeps its six.
        var pullbacks = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/picks?setup=pullback"));

        Assert.Contains("data-trades=\"6\" data-shown=\"6\"", pullbacks, StringComparison.Ordinal);
        Assert.DoesNotContain("provisional-count", pullbacks, StringComparison.Ordinal);

        // The share's own count, by hand over two constructed trades that each reached a target with a
        // break-even of 40 per cent: the pullback's is decided, and the drift's, listed by a setup handed in
        // as provisional, is counted as listed and finished and is no decided trade.
        PickRow Won(string ticker, string family) => new(
            ticker, new DateOnly(2026, 9, 1), "clear", 100m, 96m, 110m, true, ForwardReturnSeries.Win, new DateOnly(2026, 9, 10), 10.0, 40.0,
            null, 100m, new DateOnly(2026, 9, 30), 111m, Family: family);

        var counted = EquityBrief.Api.Reading.PicksScreen.Summary(EquityBrief.Api.Reading.PicksScreen.Cells(
            [Won("PW", SetupFamilies.Pullback), Won("DW", DriftRule.Name)],
            new DateOnly(2026, 9, 30),
            new HashSet<string>(StringComparer.Ordinal) { DriftRule.Name }));

        Assert.Equal((2, 2, 1, 1), (counted.Listed, counted.Finished, counted.Decided, counted.Provisional));
    }

    [Fact]
    public async Task ANamesPageSaysWhichSetupListsItAndTheRunPageDrawsARowASetup()
    {
        using var store = await FamilyPagesStore();

        // F1 qualifies as a breakout as well, so the pullback lists it with the breakout's label.
        BreakoutAnswer(store, "F1", 3, "100", "99.75", 1.55, 0.9, "96");
        await RedrawTheFamilies(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        // A name's page: F1 is listed first, under the pullback, and also qualified as a breakout; HELD was
        // passed by the pullback and is held back by its trade from the night before; K1 is the breakout's.
        var listed = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/name/F1/{TheSwitch}"));

        Assert.Contains($"<p class=\"listed-under\" data-night=\"{TheSwitch}\" data-family=\"pullback\" data-place=\"1\" data-also=\"Breakout\">On the page's list for {TheSwitch} under <b>Pullbacks to support</b>, at place 1; it also qualified as a breakout.</p>", listed, StringComparison.Ordinal);

        var held = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/name/HELD/{TheSwitch}"));

        Assert.Contains($"<p class=\"listed-under\" data-night=\"{TheSwitch}\" data-family=\"none\" data-place=\"none\" data-also=\"\">Pullbacks to support passed it on {TheSwitch} and does not list it: its trade from {BeforeTheSwitch} is still open.</p>", held, StringComparison.Ordinal);

        var breakout = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/name/K1/{TheSwitch}"));

        Assert.Contains("data-family=\"breakout\" data-place=\"6\" data-also=\"\">On the page's list for " + TheSwitch + " under <b>Breakouts to a new high</b>, at place 6.</p>", breakout, StringComparison.Ordinal);

        // A name no setup passed says nothing of the list.
        Assert.DoesNotContain("class=\"listed-under\"", WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/name/N1/{TheSwitch}")), StringComparison.Ordinal);

        // The run page: a row a setup in the page's order. The pullback is live since the day its candidate
        // was registered, with two variants, five listed tonight and six trades, all open; the breakout is
        // provisional, lists two tonight and has three trades, two open and one finished, and its record is
        // the ruling's words.
        var run = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/run/{TheSwitch}"));
        var table = Assert.Single(Blocks(run, "<table class=\"list-table family-run\".*?</table>"));

        // From the 17.8 correction of 2026-10-18 the fundamentals-first family's row after the S&P 500's own families, as
        // every index's Run page draws it.
        Assert.Equal(
            SetupFamilies.OnEveryIndex.Select(family => family.Name),
            Regex.Matches(table, "<tr data-family=\"([^\"]+)\"").Select(match => match.Groups[1].Value));
        Assert.Equal(
            [
                "<tr data-family=\"pullback\" data-state=\"live\" data-live-since=\"2026-09-25\" data-variants=\"2\" data-listed=\"5\" data-trades=\"6\" data-open=\"6\" data-finished=\"0\">",
                "<tr data-family=\"breakout\" data-state=\"provisional\" data-live-since=\"none\" data-variants=\"0\" data-listed=\"2\" data-trades=\"3\" data-open=\"2\" data-finished=\"1\">",
            ],
            Regex.Matches(table, "<tr data-family=\"(?:pullback|breakout)\"[^>]*>").Select(match => match.Value));
        Assert.Contains("<td class=\"family-record\">provisional: not yet frozen; its record starts at the freeze</td>", table, StringComparison.Ordinal);
        Assert.Contains(
            FormattableString.Invariant($"<td class=\"family-record\">0 decided of the {ReasonVerdict.MinimumResolved} its record waits for, on 0 of {ReasonVerdict.MinimumSessions} nights</td>"),
            table,
            StringComparison.Ordinal);
        Assert.Contains("<td>live since 2026-09-25</td>", table, StringComparison.Ordinal);
    }
}
