using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Every exit sells at the next open after a close past it and every page
// says so; the same buy held by several accounts is a card under each one's own tab, every picker account named by its version; and
// the sweep holds every stop and take-profit a page states of a trade to the exits its account's walk sells it by.
public partial class ReadSurface
{
    static readonly DateOnly ExitsNight = new(2026, 11, 26);

    // A rule and the running picker on the S&P 500 buying MO alike on 27 Nov, and the picker's stopped fixed 5 holding the same buy:
    // two tabs, the strategy's first, each with that account's own card and its shares and money, and the fixed 5 in neither.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    [Fact]
    public void TheSameBuyTwoAccountsHoldIsACardUnderTheTabOfEach()
    {
        const string Running = "the AI stock picker on the S&P 500";
        var rule = SetupNames.WhoOf("breakout", "S&P 500");
        var bought = new DateOnly(2026, 11, 27);
        OrderStatus Held(string who, string? family = null) => new("GSPC", who, "MO", ExitsNight, OrderStatus.Bought) { Family = family, BoughtOn = bought, Paid = 74.95m, Shares = 133, Stop = 71.2m, TakeProfit = 82.45m, Money = "133 shares, $9,968, risking $499" };
        var names = new PickerAccountNames(new Dictionary<string, int>(StringComparer.Ordinal) { ["p1"] = 1, ["p2"] = 2 }, "p2", "The AI stock picker, version 2, running since 23 Nov");

        var plans = StockPlans.Of("MO", new OrderStatusBook(ExitsNight, true, [Held(Running), Held(rule, "breakout"), Held(OrderChanges.FixedFiveWho("p2", "S&P 500"))]), 76m, [], null, null, _ => null, "500", who => StockPlans.AccountName(who, "S&P 500", names));

        Assert.Equal([("New high", false), (EquityBrief.Core.Judge.PickerNames.Running, false)], plans.Accounts.Select(account => (account.Name, account.Compared)));
        Assert.Equal(["New high", "The AI stock picker, version 2, running since 23 Nov"], plans.Live.Select(plan => plan.Rule));
        Assert.Equal(plans.Accounts[0].Key, plans.Open);

        var drawn = new EquityBrief.Web.Marks.MarkRenderer().StockPlans(plans);
        var second = drawn[drawn.IndexOf($"<div class=\"sk-acct\" data-acct=\"{plans.Accounts[1].Key}\" hidden>", StringComparison.Ordinal)..];
        var first = drawn[..^second.Length];

        Assert.Contains($"data-key=\"{System.Net.WebUtility.HtmlEncode(OrderStatuses.Key(rule, "MO", ExitsNight))}\"", first, StringComparison.Ordinal);
        Assert.DoesNotContain(System.Net.WebUtility.HtmlEncode(OrderStatuses.Key(Running, "MO", ExitsNight)), first, StringComparison.Ordinal);
        Assert.Contains($"data-key=\"{System.Net.WebUtility.HtmlEncode(OrderStatuses.Key(Running, "MO", ExitsNight))}\"", second, StringComparison.Ordinal);

        Assert.Contains("<span data-fact=\"money\">133 shares, $9,968, risking $499, before trading costs</span>", second, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"{System.Net.WebUtility.HtmlEncode(SinglePageApp.TradeRow(Held(Running)).Href)}\" data-its-row>{SinglePageApp.RowOfThePickers}</a></p>", second, StringComparison.Ordinal);
        Assert.DoesNotContain("fixed-5", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("same trade", drawn, StringComparison.Ordinal);
    }

    // Each picker account by its one name: the running version by its number and since when, never marked paper only; the fixed 5
    // by the version it is of, a version it replaced by both numbers, and the trained partner by what it is kept for; and a rule's
    // keeps its own. With no number known, each says what it is without one.
    // see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
    [Fact]
    public void EveryPickerAccountIsNamedByItsVersion()
    {
        var names = new PickerAccountNames(new Dictionary<string, int>(StringComparer.Ordinal) { ["p1"] = 2, ["p2"] = 3 }, "p2", EquityBrief.Core.Judge.PickerNames.RunningAs("Version 3", new DateOnly(2026, 11, 23)));
        string[] accounts = ["the AI stock picker on the S&P 400", OrderChanges.FixedFiveWho("p2", "S&P 400"), OrderChanges.EarlierWho("p1", "S&P 400"), OrderChanges.PartnerWhoOn("S&P 400"), SetupNames.WhoOf("breakout", "S&P 400")];

        Assert.Equal(
            ["The AI stock picker, version 3, running since 23 Nov", "Version 3's fixed-5 variant, a test on paper", "Version 2, replaced by version 3", "The trained partner, kept on paper to compare", null],
            accounts.Select(who => StockPlans.AccountName(who, "S&P 400", names)));
        Assert.Equal(
            ["The AI stock picker", "The running version's fixed-5 variant, a test on paper", "An earlier version, replaced", "The trained partner, kept on paper to compare", null],
            accounts.Select(who => StockPlans.AccountName(who, "S&P 400", PickerAccountNames.None)));
        Assert.Equal(("The AI stock picker, version 2", "The AI stock picker, running since 23 Nov"), (EquityBrief.Core.Judge.PickerNames.RunningAs("Version 2", null), EquityBrief.Core.Judge.PickerNames.RunningAs(null, new DateOnly(2026, 11, 23))));
    }

    // MO's second trade as its page drew it before the correction, the listing card's stop of 67.56 and no take-profit, against
    // the account's 74.80 and 79.81: both found, naming the trade; the account's own exits are none; and words telling the reader
    // to rest sell orders through the day are found on any page.
    // see: The sweep holds every stop and take-profit a page states of a trade to the exits its account's walk sells it by
    [Fact]
    public void TheSweepHoldsEveryStatedExitToTheAccountsWalk()
    {
        var who = SetupNames.WhoOf("pullback", "S&P 500");
        var key = OrderStatuses.Key(who, "MO", ExitsNight);
        var book = new OrderStatusBook(ExitsNight, true, [new OrderStatus("GSPC", who, "MO", ExitsNight, OrderStatus.Bought) { BoughtOn = new DateOnly(2026, 11, 27), Paid = 74.95m, Shares = 133, Stop = 74.8m, TakeProfit = 79.81m }]);

        string Box(decimal? stop, decimal? take) => $"<section class=\"held-card\"{SinglePageApp.ExitMarks(key, stop, take)}><h4>The trade it is held on</h4></section>";

        Assert.Empty(SiteSweep.Exits(Box(74.8m, 79.81m), book));
        Assert.Equal(
            [
                $"the open trade MO of 2026-11-26, {who} is drawn with its stop at $67.56, and its account sells it by $74.80",
                $"the open trade MO of 2026-11-26, {who} is drawn with its take-profit at none, and its account sells it by $79.81",
            ],
            SiteSweep.Exits(Box(67.56m, null), book).ToArray());

        // A price of four digits is stated with its thousands comma and every decimal the account holds, so the finding the Run
        // page lists draws no figure the word check fails.
        var dear = new OrderStatusBook(ExitsNight, true, [book.States[0] with { Stop = 1656.6947m, TakeProfit = null }]);
        var found = Assert.Single(SiteSweep.Exits(Box(1656.69m, null), dear));

        Assert.Equal($"the open trade MO of 2026-11-26, {who} is drawn with its stop at $1,656.69, and its account sells it by $1,656.6947", found);
        Assert.Empty(SiteSweep.Leftovers($"<p>{found}</p>"));

        Assert.Equal(2, SiteSweep.DayExits("<p>Bought during the session. Put in the stop and the take-profit as sell orders.</p>").Count());
        Assert.Single(SiteSweep.DayExits("<span>An open trade's day high reached its take-profit. A sell order at that price would have filled.</span>"));
        Assert.All(
            new[] { ExitsNight, NextOpenSales.From },
            night => Assert.Empty(SiteSweep.DayExits($"<p>{HowItSells.ToTradeAsItDoes(true, true, night)}</p><p>{HowItSells.ToTradeAsItDoes(true, false, night)}</p><p>{HowItSells.ToTradeAsItDoes(false, true, night)}</p><p>{SinglePageApp.TakeProfitMeaning(night)}</p>")));
    }

    // ROP held on the drift's trade of 26 Oct, its card's stop 406.46 and target 529.64, while the drift's account sells it by
    // 410 and 540 and holds a second buy of 20 Oct: the box draws the account's two exits, marked for the sweep, and the second
    // trade beside it.
    // see: The held trade's box draws the exits its account sells by and every trade that account holds in the stock
    [Fact]
    public void TheHeldBoxDrawsTheExitsItsAccountSellsBy()
    {
        var family = EquityBrief.Core.Families.DriftRule.Name;
        var who = SetupNames.WhoOf(family, "S&P 500");
        var listed = new DateOnly(2026, 10, 26);
        OrderStatus Own(DateOnly on, decimal stop, decimal take) => new("GSPC", who, "ROP", on, OrderStatus.Bought) { Family = family, BoughtOn = on.AddDays(1), Paid = 434.12m, Shares = 20, Stop = stop, TakeProfit = take };

        var held = NameScreen.HeldOf(null, [RopHeldPick()], [RopHeldCardRow()], [], states: [Own(listed, 410m, 540m), Own(new DateOnly(2026, 10, 20), 400m, 520m)])!;

        Assert.Equal((410m, 540m), (held.Card.Stop, held.Card.Target));
        Assert.True(held.AccountExits);
        Assert.Equal(new DateOnly(2026, 10, 20), Assert.Single(held.AlsoHeld).Listed);

        var drawn = new EquityBrief.Web.Marks.MarkRenderer().HeldCard(held);

        Assert.Contains(SinglePageApp.ExitMarks(OrderStatuses.Key(who, "ROP", listed), 410m, 540m), drawn, StringComparison.Ordinal);
        Assert.Contains("sells at the next open after a close below 410.00", drawn, StringComparison.Ordinal);
        Assert.Contains("sells at the next open after a close at or above 540.00", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("406.46", drawn, StringComparison.Ordinal);

        // With no trade of its account in the book, the box keeps the card's own exits and no sweep mark.
        var alone = NameScreen.HeldOf(null, [RopHeldPick()], [RopHeldCardRow()], [])!;

        Assert.Equal((406.46m, 529.64m), (alone.Card.Stop, alone.Card.Target));
        Assert.DoesNotContain("data-exits-of", new EquityBrief.Web.Marks.MarkRenderer().HeldCard(alone), StringComparison.Ordinal);
    }

    // A take-profit a check saw: before the close the line says the close decides; the 4:30 pm check's last under it says still
    // held, at or over it sells at tomorrow's open; a stop the same of a close below.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    [Fact]
    public void ATakeProfitACheckSawIsSaidByTheClose()
    {
        var row = new ReachedRowView(ReachChecks.TakeProfit, "the AI stock picker on the S&P 500", "MO", null, ExitsNight, new DateOnly(2026, 11, 27), 79.81m, 80.1m, new TimeOnly(10, 0), false);

        Assert.Equal("Rose past its take-profit at the 10 am check · $79.81 · sells only after a close at or above it, at the next open", row.TradeWords);
        Assert.Equal("Rose past its take-profit at the 10 am check · $79.81 · Closed at $79.50, under its take-profit: still held", (row with { Close = 79.5m }).TradeWords);
        Assert.Equal("Closed at $79.81, at or over it: sells at tomorrow's open", (row with { Close = 79.81m }).ClosedWords);

        var stop = row with { Kind = ReachChecks.Stop, Price = 74.8m, Seen = 74.5m };

        Assert.Equal("Closed at $74.79, under it: sells at tomorrow's open", (stop with { Close = 74.79m }).ClosedWords);
        Assert.Equal("Closed at $74.80, at or over its stop: still held", (stop with { Close = 74.8m }).ClosedWords);
        Assert.Null((row with { HeldSince = null, Close = 80m }).ClosedWords);
    }

    // A picker rule's grammar line said in plain words: a reading by its plain name and a rank among the index's stocks in words.
    // see: Every idea on the Improvement loop's pages is said in plain words first, its readings named plainly and its grammar line kept as tested
    [Fact]
    public void AGrammarLineNamesItsReadingsPlainly()
    {
        Assert.Equal("[momentum (RSI), ranked among the index's stocks] > 0.5 and [price against its 200-day average] > 1",IdeaWords.NamesPlain("rank(rsi, index) > 0.5 and close_over_long > 1"));
    }
}
