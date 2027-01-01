using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// What a card says became of its own pick beside its past cases: a strategy's card from its account's order, whatever the
// strategy's own count of the pick came to, and the AI stock picker's from its own account; and each picker's card's money, saying
// whether its trading costs are taken off.
// see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
public partial class ReadSurface
{
    const string NotClosedYet = "open|This pick has not closed yet; what it comes to stands here beside the past cases once it closes.";

    // Where a card says its own pick stands and the words it says it in.
    static string OwnPickLine(string card) =>
        Regex.Match(card, "<p class=\"card-review-real\" data-stands=\"([a-z]+)\">(.*?)</p>") is { Success: true } line
            ? line.Groups[1].Value + "|" + line.Groups[2].Value
            : "none";

    // The S&P 400's breakout on the night of 2 Oct, its orders of that night for M1 and of 30 Sep for M2 both waiting for their
    // price. The strategy's own count buys every pick at the next open and here holds both ended, M1's at a gain and M2's at a
    // loss. Plans says what the order says, that neither has closed, and so does the card on M1's own page at each address that
    // draws tonight's: its report, its report under a date that names no night, and its chart page.
    [Fact]
    public async Task AStrategysCardSaysWhatItsAccountsOrderSaysOfItsPickAndNeverWhatTheStrategysOwnCountCameTo()
    {
        using var store = PlanTradesStore();

        store.Execute(
            "INSERT OR REPLACE INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail) VALUES " +
            "('MID', '2026-09-30', 'breakout', 'M2', 1, '50', '47', NULL, 'The breakout on the S&P 400', '{}', '[]', NULL, 63, '3'), " +
            $"('MID', '{IndexNight}', 'breakout', 'M1', 1, '50', '47', NULL, 'The breakout on the S&P 400', '{{}}', '[]', NULL, 63, '3');");
        store.Execute($"UPDATE index_family_trade SET ended_on = '{IndexNight}', result = 6.0, cost = 0.1 WHERE ticker = 'M1' AND session_date = '{IndexNight}';");
        store.Execute(
            "INSERT INTO index_family_trade (index_code, family, ticker, session_date, place, entry, stop, target, trail, cap, ended_on, result, cost) VALUES " +
            $"('MID', 'breakout', 'M2', '2026-09-30', 1, '50', '47', NULL, '3', 63, '{IndexNight}', -6.0, 0.1);");
        store.Execute(
            "INSERT INTO review (night, index_code, family, kind, ticker, pass, cases, reached, mean, matched_on, run_id) VALUES " +
            $"('{IndexNight}', 'MID', 'breakout', 'pick', 'M1', 1, 40, 22, 0.31, 'rsi', 'cards'), ('2026-09-30', 'MID', 'breakout', 'pick', 'M2', 1, 40, 22, 0.31, 'rsi', 'cards');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var (group, ticker) in new[] { ("new", "M1"), ("waiting", "M2") })
        {
            var plans = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400&name={ticker}"));

            Assert.Equal((ticker, NotClosedYet), (ticker, OwnPickLine(PlanArticle(plans, group, ticker))));
            Assert.DoesNotContain("This pick closed", plans, StringComparison.Ordinal);
        }

        // The breakout names no take-profit, so its past cases are counted by whether they ended above their buy, under the
        // strategy's own settings and never the card's plan.
        foreach (var address in new[] { "/screens/name/M1", "/screens/name/M1/latest", "/screens/chart/M1" })
        {
            var page = WebUtility.HtmlDecode(await client.GetStringAsync(address));

            Assert.Equal((address, NotClosedYet), (address, OwnPickLine(page)));
            Assert.Contains("Past cases most like this one: of the 40 most like it under this setup since 2005, 22 (55%) ended above their buy; on average they made $0.31 per $1 risked after trading costs.", page, StringComparison.Ordinal);
        }
    }

    // A card is handed the orders of its page's own index. Sold at $92.00 from $98.00 with its stop at $94.00, the pick lost $1.50
    // for each $1 risked; an account holding no order for it placed none; and one handed another index's orders, or none, says the
    // pick is not recorded. A card the reviewer stored nothing for draws no such line.
    [Fact]
    public void ACardReadsItsPickOffItsOwnIndexsOrdersAndSaysNotRecordedWhereItIsHandedNone()
    {
        var night = new DateOnly(2026, 11, 20);
        var row = new DecisionCardRow("MID", night, "breakout", "TTC", 1, 100m, 96m, 108m, "The breakout on the S&P 400", "{}", "[]", null);
        var reviewed = CardContext.None with
        {
            Reviews = new PickReviews(new Dictionary<(string, DateOnly, string, string), PickReviewView> { [("MID", night, "breakout", "TTC")] = new(40, 22, 0.31, ["rsi"], null, null, null) }),
        };
        var orders = new OrderStatusBook(night, true,
        [
            new OrderStatus("MID", "the breakout on the S&P 400", "TTC", night, OrderStatus.Sold) { Family = "breakout", BoughtOn = new DateOnly(2026, 11, 24), Paid = 98m, Stop = 94m, SoldAt = 92m, On = new DateOnly(2026, 12, 9) },
        ]);

        string Said(CardContext given) => OwnPickLine(WebUtility.HtmlDecode(MarkRenderer.ReviewedPart(CardScreen.View(row, given).Reviewed!, "S&P 400")));

        Assert.Equal("closed|This pick closed on 9 Dec 2026: it came to -$1.50 per $1 risked before trading costs, against the $0.31 the past cases like it made on average after them.", Said(reviewed with { Became = ("MID", orders) }));
        Assert.Equal("notordered|Its setup's account placed no order on this pick, so it has no result of its own.", Said(reviewed with { Became = ("MID", OrderStatusBook.Empty(night)) }));
        Assert.Equal("notrecorded|What became of this pick is not recorded yet.", Said(reviewed with { Became = ("GSPC", orders) }));
        Assert.Equal("notrecorded|What became of this pick is not recorded yet.", Said(reviewed));
        Assert.Null(CardScreen.View(row, CardContext.None with { Became = ("MID", orders) }).Reviewed);
    }

    // What the past cases of each strategy are counted by, read off the store: the pullback's settings name a take-profit; the
    // breakout's trail their stop and the short-term dip's sell on a bounce of its average, so each of theirs is counted by whether
    // it ended above its buy.
    [Fact]
    public async Task EachStrategysPastCasesAreCountedAsItsOwnSettingsEndATrade()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO review (night, index_code, family, kind, ticker, pass, cases, reached, mean, matched_on, run_id) VALUES " +
            string.Join(", ", new[] { "pullback", "breakout", "drift", "dip" }.Select(family => $"('2026-12-01', 'MID', '{family}', 'pick', 'T', 1, 40, 22, 0.31, 'rsi', 'r')")) + ";");

        var reviews = await new ReadApi(store.DatabaseFile, Core.Time.FixedClock.At(new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.Zero), Core.Time.SessionZones.UnitedStates)).PickReviewsAsync();

        string Ended(string family) => reviews.For("MID", new DateOnly(2026, 12, 1), family, "T")!.Ended;

        Assert.Equal(
            [Reviewer.ReachedTheTakeProfit, Reviewer.EndedAboveTheirBuy, Reviewer.ReachedTheTakeProfit, Reviewer.EndedAboveTheirBuy],
            new[] { "pullback", "breakout", "drift", "dip" }.Select(Ended));
    }

    // Each line a card says of its own pick that another card may say alike, and the one over bars walked under another plan, stands
    // on three cards of a page as a few words for the line said once over them, or as a label, so none is a sentence the page repeats.
    [Fact]
    public void NoLineACardSaysOfItsOwnPickIsASentenceAPageOfSuchCardsRepeats()
    {
        var few = new PickReviewView(null, null, null, [], null, null, null);

        string Line(PickReviewView view) => Regex.Match(MarkRenderer.ReviewedPart(view, "S&P 500"), "<p class=\"card-review-real\"[^>]*>(.*?)</p>").Groups[1].Value;

        string[] lines =
        [
            PlanOdds.AnotherPlan,
            Line(few with { Stands = PickStands.NotRecorded }),
            Line(few with { Stands = PickStands.Open }),
            Line(few with { Stands = PickStands.Unbought, ClosedOn = new DateOnly(2026, 12, 8) }),
            Line(few with { Stands = PickStands.NotOrdered }),
        ];

        Assert.All(lines, line =>
        {
            Assert.Equal([(line, 3)], RepeatedSentences.Past(ListOf(3, line)));
            Assert.Empty(RepeatedSentences.Past(PageWords.Sent(ListOf(3, line))));
        });
    }

    // What the boxes for a stock bought by hand record stands on every card of a page that can take one, and every sentence of it is
    // said once over them.
    [Fact]
    public void WhatTheBoxesForAStockBoughtByHandRecordIsSaidOnceAPage()
    {
        Assert.Equal(3, RepeatedSentences.Past(ListOf(3, MarkRenderer.TakenSays)).Count());
        Assert.Empty(RepeatedSentences.Past(PageWords.Sent(ListOf(3, MarkRenderer.TakenSays))));
    }

    // Eight picks of 30 Nov on the picker's nights page, each with its 48 past cases: one its range never bought, whose record
    // holds what buying at the open would have made, and one opened under its range with no day recorded, neither with a result;
    // one bought and sold, and one its cash missed, measured on its own; one held; one waiting for its open; one of a night not
    // written yet; and one whose stock left the index before it could be bought.
    [Fact]
    public void EachPickersCardSaysWhatBecameOfItsOwnPickAndOneItsRangeNeverBoughtDrawsNoResult()
    {
        var listed = new DateOnly(2026, 11, 30);
        var ended = new DateOnly(2026, 12, 9);
        var cases = new PickReviewView(48, 24, 0.5, ["rsi"], PickerCases.PlanWords("2 weeks", JudgeMenu.Whole), null, null);

        JudgeHeld Held(double? result, string? skipped) =>
            new(new DateOnly(2026, 12, 1), 101m, 98m, 107m, null, result is null ? null : ended, result is null ? null : 98m, result, skipped);

        OrderStatus State(string ticker, string kind, DateOnly? on = null) => new("GSPC", "the AI stock picker on the S&P 500", ticker, listed, kind) { On = on };

        JudgeCardView Pick(int rank, string ticker, JudgeHeld? held, OrderStatus? status = null) =>
            new(rank, 7, ticker, null, null, null, "r", 100m, 97m, 106m, null, "2 weeks", JudgeMenu.Whole) { Night = listed, Held = held, Status = status, PastCases = cases };

        var said = PickerNightCards(
            listed,
            Pick(1, "ABV", Held(-0.11, JudgeAccounts.OpenedAbove), State("ABV", OrderStatus.NotBought, new DateOnly(2026, 12, 2))),
            Pick(2, "BLW", Held(-0.11, JudgeAccounts.OpenedBelow), State("BLW", OrderStatus.NotRecorded, listed)),
            Pick(3, "SLD", Held(-1, null)),
            Pick(4, "CSH", Held(-1, PaperAccount.UnderTheCash)),
            Pick(5, "OPN", Held(null, null)),
            Pick(6, "WTG", null, State("WTG", OrderStatus.Waiting)),
            Pick(7, "UNW", null, State("UNW", OrderStatus.NotRecorded, listed)),
            Pick(8, "LFT", Held(null, PickerNotBought.LeftWhy), State("LFT", OrderStatus.NotBought, new DateOnly(2026, 12, 2))));
        const string Closed = "closed|This pick closed on 9 Dec 2026: it came to -$1.00 per $1 risked before trading costs, against the $0.50 the past cases like it made on average after them.";

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["ABV"] = "unbought|This pick's order ended without a buy on 2 Dec 2026, so it has no result of its own.",
                ["BLW"] = "unbought|This pick's order ended without a buy, so it has no result of its own.",
                ["SLD"] = Closed,
                ["CSH"] = Closed,
                ["OPN"] = NotClosedYet,
                ["WTG"] = NotClosedYet,
                ["UNW"] = "notrecorded|What became of this pick is not recorded yet.",
                ["LFT"] = "unbought|This pick's order ended without a buy on 2 Dec 2026, so it has no result of its own.",
            },
            said.ToDictionary(card => card.Key, card => OwnPickLine(card.Value)));
    }

    // Three picks of 99 shares bought at $101.00 with their stop at $98.00, $297 at risk when bought. One sold at the stop with no
    // trading cost charged lost $297.00 before them; one charged $0.40 a share lost $336.60 after them, its result for each $1
    // risked on its prices alone; and each says so on its account's own line, with its account's statement holding the trade and
    // without. One still held, its stop risen to $100.00, risks $99 there and $297 when bought.
    [Fact]
    public void APickersCardSaysWhetherItsMoneyHasItsTradingCostsTakenOffAndWhichStopItsRiskIsAt()
    {
        var listed = new DateOnly(2026, 11, 30);
        var bought = new DateOnly(2026, 12, 1);
        var ended = new DateOnly(2026, 12, 9);

        JudgeCardView Pick(int rank, string ticker, decimal? roundTrip, bool open = false)
        {
            var trade = new PaperTrade(ticker, bought, 101m, 98m, open ? null : ended, open ? null : 98m, roundTrip, 0);

            return new(rank, 3, ticker, null, null, null, "r", 100m, 97m, 106m, 3m, "2 weeks", JudgeMenu.HalfThenGiveUp)
            {
                Night = listed,
                Held = new JudgeHeld(bought, 101m, 98m, 107m, 3m, open ? null : ended, open ? null : 98m, open ? null : -1, null)
                {
                    Shares = 99, Left = open ? 99 : null, StandsAt = open ? 100m : null, RoundTrip = roundTrip, OnItsOwn = PickerAccounts.OnItsOwn(trade),
                },
            };
        }

        static string[] MoneyLines(string card) =>
            [.. Regex.Matches(card, "<p class=\"judge-money\"[^>]*>(.*?)</p>").Select(line => Regex.Replace(line.Groups[1].Value, "<[^>]+>", string.Empty))];

        JudgeCardView[] picks = [Pick(1, "FRE", null), Pick(2, "CHG", 0.4m), Pick(3, "HLD", 0.4m, open: true)];
        const string Bought = "In its account: 99 shares, $9,999, risking $297, before trading costs; ";
        const string OnItsOwn = "Measured on its own, a tenth of the example account: 99 shares, $9,999, risking $297";
        var worded = PickerNightCards(listed, picks);

        Assert.Equal([Bought + "-$297.00 before trading costs, -1.00 per $1 risked.", OnItsOwn + "; -$297.00 before trading costs, -1.00 per $1 risked"], MoneyLines(worded["FRE"]));
        Assert.Equal([Bought + "-$336.60 after trading costs, and -1.00 per $1 risked before them.", OnItsOwn + "; -$336.60 after trading costs, and -1.00 per $1 risked before them"], MoneyLines(worded["CHG"]));
        Assert.Equal(["In its account: 99 shares, $9,999, risking $99, before trading costs.", OnItsOwn + " when bought"], MoneyLines(worded["HLD"]));

        // The same with its account's statement holding each trade: 99 x $101.00 = $9,999.00 and $9,702.00 back, 3.0% of cost
        // lost; and with half of $0.40 a share at each side $10,018.80 and $9,682.20, 3.4% of cost lost.
        StatementTrade[] stated =
        [
            new(new PaperTrade("FRE", bought, 101m, 98m, ended, 98m, null, 0), 99, 9_999m, 9_702m, false, true),
            new(new PaperTrade("CHG", bought, 101m, 98m, ended, 98m, 0.4m, 0), 99, 10_018.8m, 9_682.2m, false, true),
        ];
        var drawn = PickerNightCards(listed, new PaperStatement(100_000m, 100_000m, 100_000m, stated), picks);

        Assert.Equal(Bought + "-$297 -3.0% of cost, before trading costs, -1.00 per $1 risked.", MoneyLines(drawn["FRE"])[0]);
        Assert.Equal(Bought + "-$337 -3.4% of cost, with trading costs, and -1.00 per $1 risked before them.", MoneyLines(drawn["CHG"])[0]);
    }

    // The picker walks every stock's past cases under one plan a night, here a 2-week plan selling half and trailing the rest, and
    // gave its first pick a 1-week plan selling the whole at its take-profit. The card's bars, its days and its probable price are
    // the 2-week plan's and it says so, and its line of past cases names that plan and counts a sale at a risen stop beside one at
    // the take-profit. The second pick's cases are stored under words no plan of the menu has, so its bars are its own plan's, their
    // past setups not worked.
    [Fact]
    public async Task APickersCardWhoseCasesRanUnderAnotherPlanNamesThatPlanOverItsBarsAndInItsLine()
    {
        using var store = PickerTabsStore();
        var walked = PickerCases.PlanWords("2 weeks", JudgeMenu.HalfThenGiveUp);

        store.Execute(
            "INSERT INTO picker_past_case (session_date, index_code, plan, ticker, cases, reached, mean, matched_on, took, timed, stopped, end_median, end_low, end_high, run_id) " +
            $"SELECT session_date, index_code, CASE rank WHEN 1 THEN '{walked}' ELSE '(no plan of the menu)' END, ticker, 250, 140, 0.31, 'rsi', 100, 90, 60, 0.5, -0.25, 1.25, 'cards' FROM judge_pick;");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge"));

        string CardOf(int rank) => Assert.Single(Blocks(page, $"<article class=\"home-idea judge-card\" data-ticker=\"{TabTicker(TabNights.Length - 1, rank)}\".*?</article>"));

        var (first, second) = (CardOf(1), CardOf(2));

        // On a typical day's move of $2.00 the 2-week plan's stop is 1.5 of them under the buy and its take-profit twice that over
        // it, 3, held 10 days; the pick's own 1-week plan's are 1, 2 and 5.
        Assert.Contains(
            WebUtility.HtmlDecode(PlanOddsMark.Block(new PlanOddsView(2.0, 1.5, 3.0, 10, 250, 100, 90, 60, 0.31) { Ends = (0.5, -0.25, 1.25), Under = walked })),
            first,
            StringComparison.Ordinal);
        Assert.Contains($"<div class=\"oh\">Out of 10 trades with {walked}</div>", first, StringComparison.Ordinal);
        Assert.Contains("data-another-plan>These odds are for the plan named over them, not for this pick's own plan.</p>", first, StringComparison.Ordinal);
        Assert.Contains("(the 250 most like it, shown per 10)", first, StringComparison.Ordinal);
        Assert.Contains("Ran out of time means still open after 10 days, above the stop and below the take-profit.", first, StringComparison.Ordinal);
        Assert.Contains("Probable price in 10 days", first, StringComparison.Ordinal);
        Assert.Contains($"of the 250 most like it under {walked}, 140 (56%) reached the take-profit or were sold at a stop that had risen; on average they made $0.31 per $1 risked after trading costs.", first, StringComparison.Ordinal);

        Assert.Contains(WebUtility.HtmlDecode(PlanOddsMark.Block(PlanOddsView.Unworked(2.0, 1.0, 2.0, 5, PlanOdds.NotWorked))), second, StringComparison.Ordinal);
        Assert.Contains("<div class=\"oh\">Out of 10 trades with this plan</div>", second, StringComparison.Ordinal);
        Assert.Contains("data-waiting>not worked for this pick<", second, StringComparison.Ordinal);
        Assert.Contains("Ran out of time means still open after 5 days, above the stop and below the take-profit.", second, StringComparison.Ordinal);
        Assert.DoesNotContain("data-another-plan", second, StringComparison.Ordinal);
    }

    static IReadOnlyDictionary<string, string> PickerNightCards(DateOnly listed, params JudgeCardView[] picks) => PickerNightCards(listed, null, picks);

    // Each pick's card on the picker's nights page, by its stock, over a record of one night.
    static IReadOnlyDictionary<string, string> PickerNightCards(DateOnly listed, PaperStatement? statement, params JudgeCardView[] picks)
    {
        var score = new JudgeScoreboard(0, 0, null, null, 300);
        var view = new JudgeView(listed, "picked", "GSPC", picks, score, JudgeScore.NotToldApart, null, [], [], [], null, 0)
        {
            Record = new JudgeVersionView(2, listed, listed, picks, score, []) { Statement = statement },
        };
        var nights = WebUtility.HtmlDecode(new SinglePageApp().JudgeTradesRegion(view, new JudgeTradesLink("500", ByNight: true)));

        return Regex.Matches(nights, "<article class=\"home-idea judge-card\" data-ticker=\"([A-Z]+)\".*?</article>", RegexOptions.Singleline).ToDictionary(card => card.Groups[1].Value, card => card.Value, StringComparer.Ordinal);
    }
}
