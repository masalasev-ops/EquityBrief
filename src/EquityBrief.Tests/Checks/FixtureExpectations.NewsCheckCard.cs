using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The card a strategy's page draws of its account beside the same account with no news read before a buy: its words over trades worked
// by hand, then all 21 strategies' pages over a store whose every order the news stopped.
// see: Each strategy runs on paper without the news check beside its account
// see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
public partial class FixtureExpectations
{
    // A card's words, a line a paragraph, a heading and a row, a row's cells set apart.
    static string[] CardLinesOf(string card) =>
    [
        .. Regex.Split(Regex.Replace(Regex.Replace(card, "</t[dh]>(?=<t[dh])", " | "), "(?=<span)", " "), "</(?:p|h4|tr|summary)>")
            .Select(part => Regex.Replace(TextOf(part), " +", " ").Trim())
            .Where(line => line.Length > 0),
    ];

    static PaperAccountView HeadOf(string family) =>
        new(family, family, PaperAccountView.Live, "Live", "the live rule", "not tested yet", null, "risks", [], null, 0, 0, null, Jan(4));

    static NewsComparisons OfOne(NewsCompared one, string family = SetupFamilies.Pullback) =>
        new(Jan(5), new Dictionary<string, NewsCompared>(StringComparer.Ordinal) { [family] = one }, NewsTotals.Of([one]))
        {
            Companies = new Dictionary<string, string?>(StringComparer.Ordinal) { ["AAA"] = "Alpha Works, Inc." },
        };

    static string NewsCard(NewsComparisons news, string family = SetupFamilies.Pullback) => MarkRenderer.NewsCheckCard(news, HeadOf(family), Jan(14));

    static LostPick PickLost(string ticker, DateOnly listed, string state, StatementTrade? trade, string? why = null, bool known = true) => new(
        new HeldFill("GSPC", "the live rule", SetupFamilies.Pullback, ticker, listed, Jan(14), state, Jan(5), Jan(6)) { LostTo = OrderReadNight, Reason = why },
        trade,
        known ? HeldOnTheFifth(ticker, HeldFill.Ended) : null);

    static IEnumerable<string> CountsMissed(string card) =>
        SiteSweep.Counted(card, "#/paper/rule/pullback", new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal), away: false).Select(found => found.Words);

    const string NewsCheckSaid = "Before each open the news, the SEC filings and the next results date of every stock a strategy could buy are read. "
        + "A buy with bad company news behind it, with a fall of 3 typical days' moves or more on its own news, or with results due within 5 trading days, waits for a clear morning.";

    // The four buys of the comparison, and five picks lost while a stock was locked out: one that made $600, one down $50, one still
    // waiting, one whose price never came and one too small to buy a share of.
    [Fact]
    public void AStrategysCardDrawsWhatTheNewsStoppedAndWhereTheDifferenceCameFromAndThePicksItLost()
    {
        var card = NewsCard(OfOne(FourBuysCompared(
            PickLost("AAA", Jan(6), HeldFill.Sold, Stated("AAA", Jan(6), Jan(7), 48m, 100, 5_400m, sold: Jan(13))),
            PickLost("FFF", Jan(8), HeldFill.Ended, null, HeldWords.Unfilled),
            PickLost("GGG", Jan(8), HeldFill.Bought, null, known: false),
            PickLost("AAA", Jan(13), HeldFill.Bought, Stated("AAA", Jan(13), Jan(14), 52m, 100, 5_150m, open: true)),
            PickLost("FFF", Jan(14), HeldFill.Waiting, null))));

        Assert.Equal(
            [
                "The news stopped 2 of this strategy's buys since 5 Jan. Its account holds $363 more than the same account with no news read.",
                NewsCheckSaid,
                "| With the news check | Without it | Difference",
                "At the close of 4 Jan, before the first morning | $100,000 | $100,000 | $0",
                "Now | $100,763 | $100,400 | +$363",
                "Where the difference comes from",
                "2 buys the news stopped | +$103",
                "1 buy made with the money it kept free | +$480",
                "1 buy it then had no money or room for | -$250",
                "1 buy of the same stock in another size | +$30",
                "Together | +$363",
                "The buys the news stopped",
                "Stock | Without the news check | With it | What the check made",
                "AAA Alpha Works, Inc. picked 4 Jan | 100 shares at $50.00 on 5 Jan, sold 8 Jan at $47.00 -$300 | Never bought: held back by the news to its last day | +$300",
                "BBB picked 4 Jan | 100 shares at $40.00 on 5 Jan +$150 so far | 95 shares at $42.00 on 6 Jan -$48 so far | -$198 so far",
                "Bought with the money it kept free",
                "Stock | What it bought | Made",
                "CCC picked 5 Jan | 100 shares at $60.00 on 6 Jan, sold 13 Jan at $64.80 | +$480",
                "Bought only without the check",
                "Stock | What it bought | Made",
                "DDD picked 6 Jan | 50 shares at $100.00 on 7 Jan, sold 12 Jan at $105.00 With the check: no free cash in the account | +$250",
                "Picks lost while a stock was locked out",
                "Stock | Chosen again | What it would have done | Made",
                "FFF locked out by Bounce in an uptrend's buy picked 4 Jan | 14 Jan | Still waiting to buy | -",
                "AAA Alpha Works, Inc. locked out by Bounce in an uptrend's buy picked 4 Jan | 13 Jan | 100 shares at $52.00 on 14 Jan | -$50 so far",
                "FFF locked out by Bounce in an uptrend's buy picked 4 Jan | 8 Jan | Never bought: its price never came | -",
                "GGG locked out by the buy picked 4 Jan | 8 Jan | Never bought: its size came to no whole share | -",
                "AAA Alpha Works, Inc. locked out by Bounce in an uptrend's buy picked 4 Jan | 6 Jan | 100 shares at $48.00 on 7 Jan, sold 13 Jan at $54.00 | +$600",
                "1 finished, which made $600. 1 still open, down $50 so far. 1 still waits to buy. 2 never bought. Beside them, the check saved $103 on the buys it stopped.",
                "The picks lost made more than the check saved.",
                "A stock whose buy the news stopped is not picked again until the trade it missed would have ended. Each time this strategy's rule chose such a stock in that time is worked here as if its order had been placed, one at a time for a stock and with no news read for it. Neither account made these trades, so the difference above leaves them out.",
                "Over every strategy on the three indexes since 5 Jan, the news stopped 2 buys, which saved $103 so far. 5 picks were lost while a stock was locked out, which would have made $550 so far.",
                "Over every strategy, the picks lost made more than the check saved.",
            ],
            CardLinesOf(card));

        Assert.Empty(CountsMissed(card));
        Assert.Empty(SiteSweep.NotAddingUp(card));

        // A row gone from a list leaves its count standing over one too few, and the sweep names it.
        var planted = Regex.Replace(card, "<tr data-row-of=\"news-lost\" data-row-key=\"GGG\\|[^\"]+\">.*?</tr>", string.Empty, RegexOptions.Singleline);

        Assert.NotEqual(card, planted);
        Assert.Single(CountsMissed(planted));

        // Lines that do not come to what one account holds over the other say so, and the sweep names them.
        var missed = NewsCard(OfOne(FourBuysCompared() with { With = 100_763.50m }));

        Assert.Contains("Together Does not add up: the lines come to +$362.50, not +$363.50. | +$364", CardLinesOf(missed));
        Assert.Single(SiteSweep.NotAddingUp(missed));
    }

    // What each buy the news stopped reads as while its order still waits, and where the morning that cleared it found no money for it.
    [Fact]
    public void AStoppedBuyStillWaitingAndOneClearedWithNoMoneyForItEachSaySoOnTheCard()
    {
        var bought = Stated("BBB", OrderReadNight, Jan(5), 40m, 100, 4_150m, open: true);

        string With(HeldFill order, string? why = null) => CardLinesOf(NewsCard(OfOne(NewsCompared.Of(Jan(5), 100_000m, StatementOf(), StatementOf(bought), [order], (_, _) => why, [])))).Single(line => line.StartsWith("BBB", StringComparison.Ordinal));

        const string Row = "BBB picked 4 Jan | 100 shares at $40.00 on 5 Jan +$150 so far | ";
        const string Made = " | -$150 so far";

        Assert.Equal(Row + "Clear on 6 Jan, not bought: no free cash in the account" + Made, With(HeldOnTheFifth("BBB", HeldFill.Bought) with { FilledOn = Jan(6), Fill = 42m }, PaperAccount.UnderTheCash));
        Assert.Equal(Row + "Still waiting, last held back by the news on 7 Jan" + Made, With(HeldOnTheFifth("BBB", HeldFill.Waiting) with { HeldBy = Jan(7) }));
        Assert.Equal(Row + "Never bought: opened above its range" + Made, With(HeldOnTheFifth("BBB", HeldFill.Ended) with { EndedOn = Jan(6), Reason = BuyRanges.NotBoughtWords(BuyRanges.Above) }));
    }

    // Twelve stopped: the newest ten drawn, the two before them behind a press, and every one counted.
    [Fact]
    public void AListOfMoreThanTenDrawsItsNewestTenAndTheRestBehindAPress()
    {
        var bought = Enumerable.Range(1, 12).Select(at => Stated($"S{at:00}", OrderReadNight, at <= 2 ? Jan(5) : Jan(6), 50m, 10, 490m, open: true)).ToArray();
        var card = NewsCard(OfOne(NewsCompared.Of(Jan(5), 100_000m, StatementOf(), StatementOf(bought), bought.Select(trade => HeldOnTheFifth(trade.Trade.Ticker, HeldFill.Waiting)), (_, _) => null, [])));
        var folded = Regex.Match(card, "<details class=\"news-more\"><summary>The 2 before them</summary>(.*?)</details>", RegexOptions.Singleline).Groups[1].Value;

        static IEnumerable<string> Drawn(string markup) => Regex.Matches(markup, "data-row-key=\"([^|\"]+)").Select(row => row.Groups[1].Value);

        Assert.Equal(["S01", "S02"], Drawn(folded));
        Assert.Equal(Enumerable.Range(3, 10).Select(at => $"S{at:00}"), Drawn(card.Replace(folded, string.Empty, StringComparison.Ordinal)));
        Assert.Empty(CountsMissed(card));
        Assert.Contains("Over every strategy on the three indexes since 5 Jan, the news stopped 12 buys, which saved $120 so far. No pick was lost while a stock was locked out.", CardLinesOf(card));
    }

    // Before the first morning, on a night before it, over a strategy with no day to compare, with none stopped, for a revision started
    // since, and for the two strategies that buy at a monthly reshuffle, which lose no pick.
    [Fact]
    public void TheCardSaysWhereNothingIsToCompareYetAndThatAMonthlyStrategyLosesNoPick()
    {
        var none = NewsTotals.Of([]);
        var nobody = new Dictionary<string, NewsCompared>(StringComparer.Ordinal);
        var alike = StatementOf(Stated("EEE", Jan(6), Jan(7), 30m, 100, 3_300m, open: true));
        const string NoneAnywhere = "Over every strategy on the three indexes the news has stopped no buy since 5 Jan.";

        Assert.Equal(
            ["The news check has stopped no buy yet, because no morning's news has been read for it. From the first one, the account stands here beside the same account with no news read.", NewsCheckSaid],
            CardLinesOf(NewsCard(new NewsComparisons(null, nobody, none))));
        Assert.Equal(
            ["The first morning whose news could stop a buy was 15 Jan. Once that night has run, the account stands here beside the same account with no news read.", NewsCheckSaid],
            CardLinesOf(NewsCard(new NewsComparisons(Jan(15), nobody, none))));
        Assert.Equal(
            ["This strategy's account has no day to compare since the news check started on 5 Jan.", NewsCheckSaid, NoneAnywhere],
            CardLinesOf(NewsCard(new NewsComparisons(Jan(5), nobody, none))));
        Assert.Equal(
            [
                "The news stopped none of this strategy's buys since 7 Jan, so its account holds what the same account with no news read does.",
                NewsCheckSaid,
                "| With the news check | Without it | Difference",
                "When this revision started, 7 Jan | $100,000 | $100,000 | $0",
                "Now | $100,300 | $100,300 | $0",
                NoneAnywhere,
            ],
            CardLinesOf(NewsCard(OfOne(NewsCompared.Of(Jan(7), 100_000m, alike, alike, [], (_, _) => null, [])))));

        const string LosesNone = "This strategy loses none: where it still wants a stock whose buy the news stopped, its next monthly reshuffle places the order again.";

        foreach (var family in SetupFamilies.PageOrder.Append(QualityRule.Name).Append(ImprovingRule.Name))
        {
            var said = CardLinesOf(NewsCard(OfOne(FourBuysCompared(), family), family));

            Assert.Equal(family is HeavyweightRule.Name or QualityRule.Name, said.Contains(LosesNone));
            Assert.Equal(family is not (HeavyweightRule.Name or QualityRule.Name), said.Contains("No pick has been lost so far."));
        }
    }

    // The reason an order that waited to its last day ended by is the plans' own word, which the pages read into their own.
    [Fact]
    public void AnOrderWhosePriceNeverCameIsEndedByTheWordThePagesRead() =>
        Assert.Equal(EquityBrief.Worker.Loop.PlanEnd.Unfilled, HeldWords.Unfilled);

    // What the case for promotion and a change's days on paper say of the account each is read against, from the first morning on.
    [Fact]
    public void AChangeReadOnPaperSaysBothSidesAreReadWithNoNewsOnceTheCheckRuns()
    {
        var record = new PromotionRecord(Jan(5), Jan(14), 3, 0, 0.2, 0);
        var view = new PromotionCaseView("GSPC", "S&P 500", "breakout", false, 4, Jan(5), "v", "the change", [], record, record with { Figure = 0.1 }, null, null, new PromotionConditions(false, false, false), 8, 1, [], []);
        var since = new PaperSince(view, HeadOf(BreakoutRule.Name), HeadOf(BreakoutRule.Name), [], "SPY");
        var page = new PromotionPageView(Jan(14), false, [new("GSPC", "S&P 500", "breakout", false, 4, Jan(5), record, [view])], 1, 0);

        string OfTheChange(bool read) => WebUtility.HtmlDecode(new SinglePageApp().SinceOnPaper(new MarkRenderer(), Universes.Large, since with { NewsUnread = read }));
        string OfTheCase(bool read) => WebUtility.HtmlDecode(new SinglePageApp().CaseRegion(page with { NewsUnread = read }));

        const string Both = "Both are read without the news check, since no news is read for a variant's orders.";

        Assert.Contains("Both are read over the same 8 trading days. " + Both, OfTheChange(read: true), StringComparison.Ordinal);
        Assert.DoesNotContain(Both, OfTheChange(read: false), StringComparison.Ordinal);
        Assert.Contains("beside the running revision over the same nights. " + Both + " The index is the one chosen", OfTheCase(read: true), StringComparison.Ordinal);
        Assert.DoesNotContain(Both, OfTheCase(read: false), StringComparison.Ordinal);
    }

    // The four sessions from the 5th as the strategies' own steps leave them, every one of the 21 bought at that open: the price
    // strategies' 204 shares at $49.00, sold at $41.00 on the 8th, and the books' 45 at $100.00, sold at $80.00 on the 7th and Fundamentals' at the open of the 8th.
    static readonly (DateOnly On, Action<TemporaryStore> Trades)[] UntilTheEighth =
    [
        (Jan(5), AllBoughtOnTheFifth),
        (Jan(6), store => TradedAt(store, Jan(6), 48.50m, 100.50m)),
        (Jan(7), store =>
        {
            TradedAt(store, Jan(7), 40m, 80m);
            store.Execute("""
                UPDATE improving_trade SET ended_on = '2027-01-07', sale = '80.00', end_reason = 'a close under its stop', result = -0.2, benchmark = 0.0, cost = 0.129, edge = -20.129;
                UPDATE quality_holding SET ended_on = '2027-01-07', sale = '80.00', end_reason = 'a close under its stop', result = -0.2, benchmark = 0.0, cost = 0.129, edge = -20.129;
                UPDATE heavyweight_holding SET ended_on = '2027-01-07', exit_close = '80.00', reason = 'a close under its stop', result = -0.2, cut_return = 0.0;
                UPDATE index_heavyweight_rule_holding SET ended_on = '2027-01-07', exit_close = '80.00', reason = 'a close under its stop', result = -0.2, cut_return = 0.0;
                """);
        }),
        (Jan(8), store =>
        {
            TradedAt(store, Jan(8), 41m, 80m);
            store.Execute("""
                UPDATE family_trade SET ended_on = '2027-01-07', result = -2.6666666666666665;
                UPDATE index_rule_trade SET ended_on = '2027-01-07', result = -2.6666666666666665;
                UPDATE dip_trade SET ended_on = '2027-01-08', sale = '41.00', end_reason = 'stop', sessions = 3, result = -2.6666666666666665;
                """);
        }),
    ];

    // Every order of the 21 held on both its mornings while each strategy's own copy bought and sold it. A variant of the S&P 600's
    // Bounce picked PULC as it did and BROC, which it did not.
    const string BounceVariant = "the SML pullback rule with a take-profit";

    static async Task<TemporaryStore> StoppedAndSoldSince()
    {
        var store = await TradedOrderStore();
        var bounce = NewsOrders.Single(order => order.Ticker == "PULC");
        var picked = PlacedRow(bounce).Replace(LiveRuleOf(bounce), BounceVariant, StringComparison.Ordinal);

        store.Execute(string.Join("\n",
            RowOf(
                "candidate_register",
                ("id", 951), ("candidate", BounceVariant), ("rule", bounce.Family), ("test", "constructed"), ("evaluator", EvaluatorOf(bounce)), ("parameters", CandidateEvaluator.Write(PlanHook.ParametersOf(AtTheRulesOwn))),
                ("evaluator_version", "v"), ("event", "registered"), ("registered_at", "2026-11-16T20:00:00Z")),
            picked,
            picked.Replace("'PULC'", "'BROC'", StringComparison.Ordinal)));

        foreach (var (on, trades) in UntilTheEighth)
        {
            if (on <= Jan(6))
            {
                EveryOrderAnswered(store, on, clear: false);
            }

            trades(store);
            await FillsOf(store, on);
            await AccountsOf(store, on);
        }

        store.Execute(string.Join("\n", ListingsOf(Jan(8))));

        return store;
    }

    public partial class OrderNewsPages
    {
        [Fact]
        public async Task EachStrategysPageSetsItsAccountBesideTheSameAccountWithNoNewsReadAndItsVariantsBesideThatOne()
        {
            using var store = await StoppedAndSoldSince();
            using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(Jan(8), 21, 30), SessionZones.UnitedStates), asSent: true);
            using var client = host.CreateClient();

            var expected = new List<string>();
            var drawn = new List<string>();
            var every = new List<string>();
            var faults = new List<string>();

            foreach (var order in NewsOrders)
            {
                var word = order.Index switch { "GSPC" => "500", "MID" => "400", _ => "600" };
                var page = await client.GetStringAsync($"/screens/paper/rule/{order.Family}?universe={word}");
                var card = Regex.Match(page, "<section class=\"card\" data-card=\"paper-news\">.*?</section>", RegexOptions.Singleline).Value;
                var monthly = order.Family is HeavyweightRule.Name or QualityRule.Name;
                var made = order.Monthly ? "$906" : "$1,645";
                var ended = order.Monthly ? "on both its mornings" : order.Window == 10 ? "to its last day" : "when it fell to its stop on 7 Jan";
                var trade = order.Monthly ? $"45 shares at $100.00 on 5 Jan, sold {(order.Family == ImprovingRule.Name ? 8 : 7)} Jan at $80.00" : "204 shares at $49.00 on 5 Jan, sold 8 Jan at $41.00";
                var lines = CardLinesOf(card[(card.IndexOf("<p class=\"card-summary\"", StringComparison.Ordinal) is var at && at >= 0 ? at : 0)..]);

                expected.AddRange(
                [
                    $"The news stopped 1 of this strategy's buys since 5 Jan. Its account holds {made} more than the same account with no news read.",
                    "| With the news check | Without it | Difference",
                    "At the close of 4 Jan, before the first morning | $100,000 | $100,000 | $0",
                    $"Now | $100,000 | {(order.Monthly ? "$99,094" : "$98,355")} | +{made}",
                    "1 buy the news stopped | +" + made,
                    "Together | +" + made,
                    $"{order.Ticker} {order.Company} picked {(order.Monthly ? "4 Jan" : "21 Dec")} | {trade} -{made} | Never bought: held back by the news {ended} | +{made}",
                    monthly ? "This strategy loses none: where it still wants a stock whose buy the news stopped, its next monthly reshuffle places the order again." : "No pick has been lost so far.",
                ]);
                drawn.AddRange(lines.Where(line => !line.StartsWith("Before each open", StringComparison.Ordinal) && !line.StartsWith("A stock whose buy", StringComparison.Ordinal) && !line.StartsWith("Stock |", StringComparison.Ordinal) && !line.StartsWith("Over every", StringComparison.Ordinal)
                    && line is not ("Where the difference comes from" or "The buys the news stopped" or "Picks lost while a stock was locked out")));
                every.AddRange(lines.Where(line => line.StartsWith("Over every", StringComparison.Ordinal)));
                faults.AddRange(
                [
                    .. CountsMissed(page),
                    .. SiteSweep.NotAddingUp(page),
                    .. RevisionPages.Faults(page).Where(fault => !fault.StartsWith("a variant changes", StringComparison.Ordinal)),
                    .. RepeatedSentences.Past(page).Where(said => said.Sentence.Contains("news", StringComparison.OrdinalIgnoreCase)).Select(said => said.Sentence),
                ]);
            }

            Assert.Equal(21, every.Count);
            Assert.Equal(string.Join('\n', expected), string.Join('\n', drawn));
            Assert.Empty(faults);

            // 12 buys at a loss of $1,644.89 and 9 at one of $905.81.
            Assert.Equal(["Over every strategy on the three indexes since 5 Jan, the news stopped 21 buys, which saved $27,891 so far. No pick was lost while a stock was locked out."], every.Distinct(StringComparer.Ordinal));

            // The variant's two trades, one of them the running revision's own pick, whose buy the news stopped.
            var bounce = await client.GetStringAsync("/screens/paper/rule/pullback?universe=600");
            var variant = await client.GetStringAsync($"/screens/paper/rule/pullback/{RunScreen.Slug(BounceVariant)}?universe=600");

            Assert.Contains("No news is read for a variant's orders, so each is set beside revision 1 as it stands without the news check.", TextOf(bounce), StringComparison.Ordinal);
            Assert.Contains("<td class=\"r num\">2</td><td class=\"r num\">1</td>", bounce, StringComparison.Ordinal);
            Assert.Equal(
                [("BROC", "Did not take it"), ("PULC", "Picked it too, and the news stopped its buy")],
                Regex.Matches(variant, "<tr data-ticker=\"([A-Z]+)\"[^>]*>(?:(?!</tr>).)*<td class=\"against\">(.*?)</td>", RegexOptions.Singleline).Select(row => (row.Groups[1].Value, TextOf(row.Groups[2].Value))).Order());

            // The case for promotion reads the running revision's trade, which its own account never made.
            var cases = await client.GetStringAsync("/screens/loop/case?universe=600");
            var row = TextOf(Regex.Match(cases, "<tr data-family=\"pullback\"><td[^>]*>.*?</tr>", RegexOptions.Singleline).Value);

            Assert.Matches("over 1 closed.* over 2 closed", row);
            Assert.Contains("Both are read without the news check, since no news is read for a variant's orders.", TextOf(cases), StringComparison.Ordinal);
        }
    }
}
