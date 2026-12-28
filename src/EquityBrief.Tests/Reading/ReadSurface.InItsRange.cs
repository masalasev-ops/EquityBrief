using System.Net;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Reading;

// What each function that draws an order says of one buying at the next open in its range: the most it pays and when, never a price it
// waits to fall to; the night it is placed, on its last day, where its stock met the rules again while it waits, and where the news holds
// it back.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
public partial class ReadSurface
{
    static readonly DateOnly RangeNight = new(2027, 1, 5);

    // DRIB, which the S&P 400's Strong earnings picked at a close of $55.00: it buys at up to $56.00 over the next two days, and not at
    // all where the stock opens under $51.00.
    static DecisionCardView InItsRangeCard() => new(
        "MID", RangeNight, DriftRule.Name, "DRIB", "the drift rule", 56m, 52m, null,
        [new CardLineView(1, CardLines.TrendName, "tick", "Passed every step: the jump on its report, 9.1% at or above 5%.")],
        null)
    {
        Zone = new ZoneBuy(56m, 2, 55m) { Ranged = true, Floor = 51m },
    };

    // The same stock picked again the night after, at a close of $57.00, while that order has a day left; the rules would now have paid up
    // to $58.00.
    static DecisionCardView MetAgainInItsRange()
    {
        var card = InItsRangeCard();

        return card with
        {
            Night = RangeNight.AddDays(1),
            HeldAgain = new HeldAgainView(DriftRule.Name, RangeNight, "MID") { TonightAt = 58m },
            Waits = new OrderStatus("MID", "Strong earnings on the S&P 400", "DRIB", RangeNight, OrderStatus.Waiting) { Family = DriftRule.Name, LastDay = RangeNight.AddDays(2) },
            Zone = card.Zone! with { PlacedOn = RangeNight, Now = 57m },
        };
    }

    // The plan that order was placed under, its stop two typical days' moves of $2.00 under its buy, half sold at three times the risk.
    static PlanOrder InItsRangeOrder() => new(
        "the next open, 2 typical days under the buy, the rule's sale, taking profit on half at 3 times the risk; bought in its range",
        PlanPoints.NextOpen, null, BuyRanges.OrderSessions, PlanPoints.TypicalStop(2), 52, null, 2, null, [], null, null, 63)
    {
        TakeProfit = 3,
        Half = true,
        Placing = TakeProfitPlacing.Risk,
        Range = new BuyRange(56, 51),
    };

    static PlannedTradeRow InItsRangeRow() => new(
        "the live S&P 400 drift rule", "MID", DriftRule.Name, "DRIB", RangeNight, 1, 55m, 52m, null, null, 63, InItsRangeOrder(), null, null, false, null, null, null);

    static OrderNewsSaid HeldOn(DateOnly day) => new(day, OrderMorning.HeldState, [new LinePart("Bad company news")]);

    static string Decoded(string html) => WebUtility.HtmlDecode(html);

    // One sentence of several said as drawn, the whole page's words in the message where it is not among them.
    static void SaysAll(string drawn, params string[] sentences) =>
        Assert.All(sentences, sentence => Assert.True(drawn.Contains(sentence, StringComparison.Ordinal), sentence + "\n\nis not in\n\n" + drawn));

    [Fact]
    public void ACardInItsRangeSaysTheMostItPaysAndNeverThatItWaitsForAFall()
    {
        var card = Decoded(new MarkRenderer().DecisionCard(InItsRangeCard()));

        SaysAll(card, "These checks read the rule's own stop and its reward against the risk from tonight's close of 55.00. The plan it trades, below, buys at up to $56.00, and places its own stop and take-profit from the price it pays.");
        Assert.Equal(
            "Tonight's close was $55.00. Buys at the next open if it opens at or under $56.00. If it opens higher, an order waits at $56.00 for 2 days. If it opens under $51.00, there is no trade.",
            MarkRenderer.ZoneWaitLine(InItsRangeCard().Zone!));

        // Met again while its order waits, it names that order, on its last day, and the most it pays.
        var again = MetAgainInItsRange();
        var met = Decoded(new MarkRenderer().DecisionCard(again));

        SaysAll(
            met,
            "'s order of 5 Jan 2027, to buy at up to $56.00, still waits, so no second one was placed.",
            "The order that waits, below, buys at up to $56.00, and places its own stop and take-profit from the price it pays.");
        SaysAll(Decoded(MarkRenderer.ShortVersionLead(again, null)), "'s order still waits to buy at up to $56.00 on 7 Jan, its last day, its last close $57.00");
        SaysAll(NameScreen.Headline("Drib Inc.", again, null, null, null, null).Sentence, " has an order waiting: Strong earnings buys it at up to $56.00 by 7 Jan. It met the ");

        foreach (var words in new[] { card, met })
        {
            Assert.DoesNotContain("falls to", words, StringComparison.Ordinal);
            Assert.DoesNotContain("dips to", words, StringComparison.Ordinal);
            Assert.DoesNotContain("buys lower", words, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void APlanInItsRangeSaysWhenItBuysOnTheNightItIsPlacedAndOnItsLastDayAndWhereTheNewsHoldsIt()
    {
        string Plan(DecisionCardView card, DateOnly night, OrderNewsSaid? news = null) => Decoded(new MarkRenderer().PlanArticle(
            new PlanEntryView(PlanEntryView.New, DriftRule.Name, "DRIB") { Card = card, Close = card.Zone!.LastClose, News = news }, night, shown: true));

        SaysAll(Plan(InItsRangeCard(), RangeNight), MarkRenderer.UpTo, "at the next open, or within 2 days; none under $51.00");
        var met = Plan(MetAgainInItsRange(), RangeNight.AddDays(1));

        SaysAll(met, MarkRenderer.UpTo, "on 7 Jan, its last day");
        Assert.DoesNotContain("dips to", met, StringComparison.Ordinal);

        // Held on the first of its two mornings, it says what is left of it, on Plans and on Home alike.
        const string Held = "Nothing is bought on 6 Jan; if its news is clear on 7 Jan, its last day, it buys at the open if it opens at or under $56.00, else at $56.00 that day. If it opens under $51.00, there is no trade.";
        var held = HeldOn(RangeNight.AddDays(1));

        SaysAll(Plan(InItsRangeCard(), RangeNight, held), Held, "on 7 Jan, its last day, if its news is clear; none under $51.00");

        string Home(OrderNewsSaid? news) => Decoded(SinglePageApp.SetupGroups(
            [new HomeIdea(DriftRule.Name, "DRIB", null, "Its report beat what was expected.", 56m, 52m, null, true, null) { Zone = InItsRangeCard().Zone }],
            copying: false, Universes.Mid, watched: false, RangeNight, since: null, newsOf: (_, _) => news));

        SaysAll(Home(held), Held);
        SaysAll(Home(null), "Buys at the next open if it opens at or under $56.00.");
    }

    // The same words on the lines of an order that waits: its row, and its line where its stock met the rules again. One that waits for a
    // fall keeps its own.
    [Fact]
    public void AWaitingOrdersLinesSayTheMostOneInItsRangePaysAndTheFallAnotherWaitsFor()
    {
        var order = new WaitingOrderView(DriftRule.Name, "DRIB", RangeNight, 56m, RangeNight.AddDays(2), null, 57m) { Range = new BuyRange(56, 51) };
        var again = MetAgainInItsRange();

        Assert.Equal("Its order of 5 Jan at up to $56.00 stands; no second order was placed. Tonight's rules would have placed it at up to $58.00.", MarkRenderer.AgainLine(order, again));
        SaysAll(order.Row("Strong earnings"), "DRIB: buys at $56.00 or under on 7 Jan, its last day, and nothing is bought if it does not trade there.");

        var falls = order with { Range = null };

        Assert.Equal("Its order of 5 Jan at $56.00 stands; no second order was placed. Tonight's rules would have placed it at $58.00.", MarkRenderer.AgainLine(falls, again));
        SaysAll(falls.Row("Strong earnings"), "DRIB: buys if it falls to $56.00.");
    }

    // The most it pays is $56.00, so its stop stands at $52.00 while it waits and three times that risk of $4.00 is $68.00. Bought at
    // $54.00 its stop is at $50.00 and half sells at $66.00: worked from what was paid, and never from the most it would have.
    [Fact]
    public void AnOrderInItsRangeTakesProfitFromTheMostItPaysWhileItWaitsAndFromWhatItPaidOnceItIsBought()
    {
        var waits = InItsRangeRow();

        Assert.Equal((56m, 52m, 68m), (PlannedTrades.Price(waits), PlannedTrades.StopOf(waits), PlannedTrades.TakeProfitOf(waits)));
        Assert.Equal("half at $68.00, the stop on the rest then moved up to the buy; the rest at its time limit or its stop", PlannedTrades.TakeProfitFromWords(waits));

        // A take-profit it was given after the night read is worked from the same price.
        var given = waits with { Order = InItsRangeOrder() with { TakeProfit = null, Half = false, Placing = default }, Since = InItsRangeOrder() with { TakeProfitAddedOn = RangeNight.AddDays(3) } };

        Assert.Equal(new AddedExit(null, 68m, OnHalf: true, RangeNight.AddDays(3)), PlannedTrades.AddedSince(given));

        var row = new DecisionCardRow("MID", RangeNight, DriftRule.Name, "DRIB", 1, 55m, 52m, null, "the drift rule", "{}", "[]", null, Cap: 63) { Plan = InItsRangeOrder().Json(), Planned = [waits] };
        var card = CardScreen.View(row, CardContext.None);
        var held = CardScreen.AsHeld(card, row, new OrderStatus("MID", "Strong earnings on the S&P 400", "DRIB", RangeNight, OrderStatus.Bought)
        {
            Family = DriftRule.Name, Paid = 54m, BoughtOn = RangeNight.AddDays(1), Stop = 50m, TakeProfit = 66m,
        });

        Assert.Equal((56m, 52m, 68m), (card.Sale!.Buy, card.Sale.Stop, card.Sale.TakeProfit?.Price));
        Assert.Equal((54m, 50m, 66m), (held.Sale!.Buy, held.Sale.Stop, held.Sale.TakeProfit?.Price));

        // Its stop is read for being too close from the most it pays: $0.80 under that is, at a typical day's move of $2.00.
        Assert.Null(card.NotPlaced);
        Assert.Equal(OrderGates.TooClose, CardScreen.View(row with { Plan = (InItsRangeOrder() with { Stop = PlanPoints.RuleStop, RuleStop = 55.2 }).Json() }, CardContext.None).NotPlaced);
    }

    // The old version sold one stock before the change and one since, and holds a third; the new one has bought nothing. The card counts
    // from the change alone, and says of the old one's orders that no news is read for them once a morning's read stops buys.
    [Fact]
    public void TheTwoVersionsAreComparedFromTheChangeAlone()
    {
        var day = new DateOnly(2026, 12, 28);

        PaperAccountView Account(string key, string standing) => new(key, DriftRule.Name, standing, key, "the drift rule", RuleVerdict.NotTested, null, "risks", [], null, 0, 0, null, day);

        PaperBoughtView Trade(string ticker, DateOnly bought, DateOnly? sold) => new(
            "old", DriftRule.Name, ticker, null, bought.AddDays(-1), bought, 50m, 45m, 60m, false, 63, sold,
            sold is null ? new PaperPosition(50m, 50m, 45m, 0, 0, 5, "on track") : null, sold is null ? null : new PaperEnded(45m, -1, -0.1, PaperAccount.UnderStop, 4, null), [], null);

        var (head, old) = (Account("new", PaperAccountView.Live), Account("old", PaperAccountView.Beside) with { Replaced = new ReplacedRule("the old version", 4, new DateOnly(2026, 11, 16), day) });

        string Card(NewsComparisons? news) => Decoded(new MarkRenderer().BesideCard(
            new PaperPageView([head, old], [], [], [], new PaperNotBought([]), [], null)
            {
                Traded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal)
                {
                    ["old"] = [Trade("SOLB", new(2026, 12, 7), new(2026, 12, 17)), Trade("SOLA", new(2026, 12, 9), new(2026, 12, 30)), Trade("HELD", new(2026, 12, 10), null)],
                },
                News = news,
            },
            head, old, new PaperLink("400", Rule: DriftRule.Name)));

        SaysAll(
            Card(null),
            "<tr data-row=\"bought\"><td>Trades bought</td><td class=\"r num\">0</td><td class=\"r num\">0</td></tr>",
            "<tr data-row=\"sold\"><td>Trades sold</td><td class=\"r num\">0</td><td class=\"r num\">1</td></tr>",
            "<tr data-row=\"open\"><td>Open now</td><td class=\"r num\">0</td><td class=\"r num\">1</td></tr>");

        const string Unread = "No news is read for revision 4's orders, so it buys what the morning check would stop.";

        SaysAll(Card(new NewsComparisons(day, new Dictionary<string, NewsCompared>(StringComparer.Ordinal), NewsTotals.Of([]))), Unread);
        Assert.DoesNotContain(Unread, Card(null) + Card(new NewsComparisons(null, new Dictionary<string, NewsCompared>(StringComparer.Ordinal), NewsTotals.Of([]))), StringComparison.Ordinal);
    }

    // The version a new one replaced is drawn beside it alone, at the address of a page of its own, and every answer kept while it runs on
    // is told apart from one kept while none does.
    // see: Trades open at an approval finish under the revision that bought them
    [Fact]
    public void AVersionThatRunsOnBesideTheOneThatReplacedItHasAnAddressOfItsOwnAndMarksEveryKeptAnswer()
    {
        var account = new PaperAccountView("the-drift-rule-as-revision-4-ran", DriftRule.Name, PaperAccountView.Beside, "Revision 4", "the drift rule", RuleVerdict.NotTested, null, "risks", [], null, 5, 0, null, new DateOnly(2026, 11, 16));

        SaysAll(Decoded(MarkRenderer.LogHref("400", account)), "/drift/the-drift-rule-as-revision-4-ran");

        var runs = new RunningSetting("MID", DriftRule.Name, new DateOnly(2026, 12, 28));
        string Keyed(RunningSetting setting)
        {
            using (RunningSettings.Use([setting]))
            {
                return RunningSettings.Key;
            }
        }

        Assert.Equal("MID drift 2026-12-28", Keyed(runs));
        Assert.Equal(
            "MID drift 2026-12-28 beside the S&P 400 drift rule, as revision 4 ran since 2026-11-16",
            Keyed(runs with { Beside = new ReplacedRule("the S&P 400 drift rule, as revision 4 ran", 4, new DateOnly(2026, 11, 16), new DateOnly(2026, 12, 28)) }));
    }
}
