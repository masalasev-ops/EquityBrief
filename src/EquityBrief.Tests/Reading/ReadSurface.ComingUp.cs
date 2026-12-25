using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: what is coming up, second on Accounts and on a stock's page: each kind of date worked by hand over constructed
// trades and orders, the night Tue 15 Dec 2026 and Christmas Day, a Friday, between it and the tenth trading day, 30 December.
// see: What is coming up for the open trades and waiting orders is worked by one function that Accounts and a stock's page both draw
public partial class ReadSurface
{
    static DateOnly Dec(int day) => new(2026, 12, day);

    // AAA waits at $50 to 24 December. BBB was bought on 9 December with 10 days, its tenth the 22nd; CCC on the 15th with 10, its
    // tenth the 29th, Christmas Day counting as none; DDD on the 2nd with 10, its tenth the night itself, so it sells at the next
    // open. EEE is the sector heavyweights', with no limit. Two of the picker's accounts bought PPP alike. SSS sold and NNN was never
    // bought, so neither is due anything.
    static OrderStatus[] ComingStates() =>
    [
        Order("AAA", OrderStatus.Waiting) with { Price = 50m, Shares = 20, LastDay = Dec(24) },
        Order("BBB", OrderStatus.Bought, Dec(8)) with { BoughtOn = Dec(9), Paid = 100m, Shares = 10, Stop = 90m, TakeProfit = 130m },
        Order("CCC", OrderStatus.Bought, Dec(14), "breakout") with { BoughtOn = Dec(15), Paid = 40m, Shares = 5, Stop = 36m },
        Order("DDD", OrderStatus.Bought, Dec(1), "drift") with { BoughtOn = Dec(2), Paid = 20m, Shares = 50, Stop = 18m, TakeProfit = 24m },
        Order("EEE", OrderStatus.Bought, Dec(1), "heavyweight") with { BoughtOn = Dec(2), Paid = 200m, Shares = 3, Stop = 180m, TakeProfit = 260m },
        Order("PPP", OrderStatus.Bought, Dec(10), who: "the AI stock picker on the S&P 500") with { BoughtOn = Dec(11), Paid = 10m, Shares = 9, Stop = 9m },
        Order("PPP", OrderStatus.Bought, Dec(10), who: OrderChanges.FixedFiveWho("p4", "S&P 500")) with { BoughtOn = Dec(11), Paid = 10m, Shares = 9, Stop = 9m },
        Order("SSS", OrderStatus.Sold, Dec(1)) with { BoughtOn = Dec(2), Paid = 10m, Shares = 9, On = Dec(14), SoldAt = 12m },
        Order("NNN", OrderStatus.NotBought, Dec(1)) with { On = Dec(2) },
    ];

    static int? ComingLimit(OrderStatus state) => state.Ticker switch { "BBB" or "CCC" or "DDD" => 10, "PPP" => 5, _ => null };

    static IReadOnlyList<ComingDay> ComingDays(OrderStatus[]? states = null) => ComingUp.Of(
        LaterNight,
        states ?? ComingStates(),
        ComingLimit,
        ticker => ticker switch
        {
            "AAA" => new ComingReport(Dec(21), "before"),
            "BBB" => new ComingReport(Dec(23), null, new DateOnly(2025, 12, 24)),
            "CCC" => new ComingReport(Dec(19), "after"),
            "EEE" => new ComingReport(Dec(31), "after"),
            "SSS" or "NNN" => new ComingReport(Dec(17), "before"),
            _ => null,
        },
        ticker => ticker == "EEE" ? [Dec(17), Dec(31)] : [],
        new Dictionary<string, DateOnly>(StringComparer.Ordinal) { ["heavyweight"] = Dec(28), ["quality"] = new(2027, 1, 4) });

    static ComingUpView ComingView(IReadOnlyList<ComingDay>? days = null) => new(
        LaterNight,
        days ?? ComingDays(),
        state => state.Who.Contains("fixed 5", StringComparison.Ordinal) ? "Version 4's fixed-5 variant, a test on paper" : "The AI stock picker, version 4, running since 4 Dec",
        new Dictionary<string, string?>(StringComparer.Ordinal) { ["AAA"] = "Anvil Industries", ["BBB"] = "Bolt & Co" },
        ticker => ticker switch { "AAA" => 52.1m, "BBB" => 110m, _ => null });

    // What the card shows before a choice is pressed: what it hides is left out.
    static string ShownFirst(string html) => Regex.Replace(html, "<(span|p)\\b[^>]* hidden>.*?</\\1>", string.Empty, RegexOptions.Singleline);

    [Fact]
    public void EachKindOfDateFallsOnItsOwnDayWithTheHolidayBetweenThem()
    {
        var days = ComingDays();

        // Ten trading days, the 16th to the 30th, with Christmas Day closed between them and the Saturday CCC reports on.
        Assert.Equal([16, 17, 18, 19, 21, 22, 23, 24, 25, 28, 29, 30], days.Select(day => day.On.Day));
        Assert.Equal([19, 25], days.Where(day => !day.Trades).Select(day => day.On.Day));
        Assert.Equal(ComingUp.Sessions, days.Count(day => day.Trades));

        Assert.Equal(
            [
                "16 limit DDD 1", "17 dividend EEE 1 limit PPP 2", "18", "19 earnings CCC 1", "21 earnings AAA 1", "22 limit BBB 1", "23 earnings BBB 1",
                "24 last-day AAA 1", "25", "28 reshuffle heavyweight 1", "29 limit CCC 1", "30",
            ],
            days.Select(day => string.Join(" ", new[] { day.On.Day.ToString(System.Globalization.CultureInfo.InvariantCulture) }.Concat(day.Events.Select(one => $"{one.Kind} {one.Ticker ?? one.Family} {one.Held.Count}")))));

        // The picker's two accounts bought alike on the 11th with five days, the 17th the fifth, are one line for both.
        Assert.Equal(5, days.Single(day => day.On == Dec(17)).Events.Single(one => one.Kind == ComingUp.Limit).Days);
        Assert.Equal([Dec(9), Dec(22), Dec(29), Dec(15)], [ComingUp.LimitEnds(Dec(9), 1), ComingUp.LimitEnds(Dec(9), 10), ComingUp.LimitEnds(Dec(15), 10), ComingUp.LimitEnds(Dec(2), 10)]);
    }

    [Fact]
    public void TheCardSaysWhatIsDueOnEachDayAndThatNothingIs()
    {
        var html = ShownFirst(WebUtility.HtmlDecode(MarkRenderer.ComingUpCard(ComingView())));
        var said = Regex.Replace(WordsOf(html), @"\s+", " ");

        string Day(int day) => Regex.Replace(WordsOf(Regex.Match(html, $"<section class=\"cg-day\" data-day=\"2026-12-{day}\">.*?</section>", RegexOptions.Singleline).Value), @"\s+", " ").Trim();

        Assert.Equal("Wed 16 Dec the next trading day DDD Strong earnings Sells at this open: its time limit of 10 trading days ended on 15 Dec Open trade \u00b7 stop $18.00 \u00b7 take-profit $24.00", Day(16));
        Assert.Contains("PPP The AI stock picker, version 4, running since 4 Dec Version 4's fixed-5 variant, a test on paper Its time limit of 5 trading days ends at this close An open trade in each account", Day(17), StringComparison.Ordinal);
        Assert.Contains("EEE Sector heavyweights Goes ex-dividend Open trade \u00b7 stop $180.00 \u00b7 take-profit $260.00", Day(17), StringComparison.Ordinal);
        Assert.Equal("Fri 18 Dec " + MarkRenderer.NothingDue, Day(18));
        Assert.Equal("Sat 19 Dec market closed " + MarkRenderer.MarketClosedDay + " CCC Breakout Reports earnings after the close Open trade \u00b7 stop $36.00", Day(19));
        Assert.Contains("AAA Anvil Industries Bounce in an uptrend Reports earnings before the open Waiting to buy at $50.00 \u00b7 now $52.10", Day(21), StringComparison.Ordinal);
        Assert.Contains("BBB Bolt & Co Bounce in an uptrend Reports earnings about this day, estimated from its report of 24 Dec 2025 a year on Open trade, +10.0% in price, so far \u00b7 stop $90.00 \u00b7 take-profit $130.00", Day(23), StringComparison.Ordinal);
        Assert.Contains("Last day of its order to buy at $50.00 Its price now is $52.10", Day(24), StringComparison.Ordinal);
        Assert.Equal("Fri 25 Dec market closed " + MarkRenderer.MarketClosedDay, Day(25));
        Assert.Contains("1 holding Sector heavyweights Its reshuffle, at this close", Day(28), StringComparison.Ordinal);

        // Five days holding something stand open, to the 22nd, and the six after them fold with their count.
        Assert.Contains("<summary>The other 6 days, <span data-whose=\"yours\">4</span> due</summary>", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("data-day=\"2026-12-22\"", StringComparison.Ordinal) < html.IndexOf("<details", StringComparison.Ordinal) && html.IndexOf("data-day=\"2026-12-23\"", StringComparison.Ordinal) > html.IndexOf("<details", StringComparison.Ordinal));

        // Several accounts' trades and orders are said in words, and the card draws no count the sweep cannot hold to its rows.
        Assert.Empty(SiteSweep.Counted(html, EquityBrief.Web.App.SinglePageApp.PaperAccountsRoute, new Dictionary<string, SiteSweep.Drawn>()));
        OrderStatus[] several = [.. ComingStates().Where(state => state.Ticker == "AAA").SelectMany(state => new[] { state, state with { Listed = Dec(11) } })];
        string Stands(params OrderStatus[] held) => WordsOf(WebUtility.HtmlDecode(MarkRenderer.ComingUpCard(ComingView(ComingDays(held)))));

        Assert.Contains("A waiting order in each account", Stands(several), StringComparison.Ordinal);
        Assert.Contains("An open trade or a waiting order in each account", Stands(several[0], several[1] with { Kind = OrderStatus.Bought, BoughtOn = Dec(14) }), StringComparison.Ordinal);

        // The strip and the choices count what is drawn beneath them.
        Assert.Contains("Thu 17 Dec 2 due", said, StringComparison.Ordinal);
        Assert.Contains("Fri 18 Dec nothing due", said, StringComparison.Ordinal);
        Assert.Contains("Fri 25 Dec market closed", said, StringComparison.Ordinal);
        Assert.Contains("Every kind 10 Earnings 3 Ex-dividend 1 Time limits 4 Orders' last days 1 Reshuffles 1", said, StringComparison.Ordinal);
    }

    // A version's order on paper alone, at the open up to $400.50 with its last day on the 17th and the price now $391.05, beside the
    // ten things the rules' and the picker's accounts have due, one of which a paper-only account holds too.
    static OrderStatus[] ComingStatesWithAPaperOrder() =>
        [.. ComingStates(), Order("QQQ", OrderStatus.Waiting, Dec(14), who: OrderChanges.VersionWho(1, "S&P 500")) with { Price = 400.5m, Ranged = true, Shares = 4, LastDay = Dec(17) }];

    static ComingUpView ComingPaperView(decimal now = 391.05m) => ComingView(ComingDays(ComingStatesWithAPaperOrder())) with { Close = ticker => ticker == "QQQ" ? now : 52.1m };

    [Fact]
    public void TheCardShowsTheRulesAndThePickersItemsFirstAndEachChoiceCountsItsOwn()
    {
        var html = WebUtility.HtmlDecode(MarkRenderer.ComingUpCard(ComingPaperView()));

        Assert.Equal(
            ["yours 10 true Your rules and the picker 10", "paper 2 false Paper-only versions 2", "all 11 false Everything 11"],
            Regex.Matches(html, "data-whose-choice=\"([a-z]+)\" data-due=\"(\\d+)\" aria-pressed=\"([a-z]+)\">([^<]+)</button>").Select(one => string.Join(' ', one.Groups.Values.Skip(1).Select(group => group.Value))));

        // PPP's time limit is held by a running account and a paper-only one, so it is in both choices and once in Everything, and the
        // line beside the choices says so: 10 and 2 less the 1 in both make the 11, as drawn.
        Assert.Contains("<p class=\"cg-both\" data-both=\"1\">1 item is in both, so Everything counts it once.</p>", html, StringComparison.Ordinal);
        Assert.Equal(11, 10 + 2 - int.Parse(Regex.Match(html, "data-both=\"(\\d+)\"").Groups[1].Value, CultureInfo.InvariantCulture));
        Assert.DoesNotContain("cg-both", WebUtility.HtmlDecode(MarkRenderer.ComingUpCard(ComingView(ComingDays([.. ComingStates().Where(state => !ComingUp.OnPaperOnly(state.Who))])))), StringComparison.Ordinal);

        // Accounts puts a rule's version into its word, revision, and leaves the choice as the operator worded it.
        Assert.Contains(">Paper-only versions 2</button>", WebUtility.HtmlDecode(ReaderText.Page(MarkRenderer.ComingUpCard(ComingPaperView()))), StringComparison.Ordinal);

        // The 17th holds the dividend and the two accounts' time limit; the version's order is its third and stands under its own choice.
        Assert.Contains("data-coming-day=\"2026-12-17\" data-due-yours=\"2\" data-due-paper=\"2\" data-due-all=\"3\"", html, StringComparison.Ordinal);
        Assert.Contains("<span data-whose=\"yours\">2 due</span><span data-whose=\"paper\" hidden>2 due</span><span data-whose=\"all\" hidden>3 due</span>", html, StringComparison.Ordinal);
        Assert.Contains("Orders' last days <span data-whose=\"yours\">1</span><span data-whose=\"paper\" hidden>1</span><span data-whose=\"all\" hidden>2</span>", html, StringComparison.Ordinal);

        string Line(string ticker, string kind) => Regex.Match(html, $"<div class=\"cg-line\" data-nc-of=\"{kind}\" data-on=\"[0-9-]+\" data-keys=\"[^\"]*\\|{ticker}\\|.*?>").Value;

        Assert.EndsWith("data-whose=\"paper all\" hidden>", Line("QQQ", ComingUp.LastDay), StringComparison.Ordinal);
        Assert.EndsWith("data-whose=\"yours paper all\">", Line("PPP", ComingUp.Limit), StringComparison.Ordinal);
        Assert.EndsWith("data-whose=\"yours all\">", Line("AAA", ComingUp.LastDay), StringComparison.Ordinal);

        // A day with nothing for a choice says so under that choice alone.
        Assert.Contains($"<p class=\"cg-nothing\" data-nc-of=\"none\" data-whose=\"paper\" hidden>{MarkRenderer.NothingDue}</p>", Regex.Match(html, "<section class=\"cg-day\" data-day=\"2026-12-16\">.*?</section>", RegexOptions.Singleline).Value, StringComparison.Ordinal);

        // The days that stand open are the first five holding something of the choice shown first: a version's order on paper ending
        // on the 18th, which holds nothing else, leaves the 22nd the fifth.
        var paper = MarkRenderer.ComingUpCard(ComingView(ComingDays([.. ComingStates(), Order("QQQ", OrderStatus.Waiting, Dec(14), who: OrderChanges.VersionWho(1, "S&P 500")) with { LastDay = Dec(18) }])));

        Assert.True(paper.IndexOf("data-day=\"2026-12-22\"", StringComparison.Ordinal) < paper.IndexOf("<details", StringComparison.Ordinal));

        // A reshuffle is its strategy's own, so it stands under the first choice whoever holds its stocks.
        Assert.True(ComingUp.Is(new ComingEvent(ComingUp.Reshuffle, Dec(17), null, []) { Family = "quality" }, ComingUp.Yours));
        Assert.False(ComingUp.Is(new ComingEvent(ComingUp.LastDay, Dec(17), "QQQ", []), ComingUp.Yours));

        // The page's own script shows each choice's items and counts.
        Assert.Contains("event.target.closest('[data-whose-choice]')", EquityBrief.Web.App.SinglePageApp.GroupChoicesScript, StringComparison.Ordinal);
    }

    // An order buying at the open up to a price its stock is already at or under says it buys next, not that it is about to lapse.
    [Fact]
    public void AnOrderAlreadyUnderItsLimitSaysItBuysAtTheNextOpen()
    {
        string Said(decimal now) => Regex.Replace(WordsOf(Regex.Match(WebUtility.HtmlDecode(MarkRenderer.ComingUpCard(ComingPaperView(now))), "<div class=\"cg-line\" data-nc-of=\"last-day\" data-on=\"2026-12-17\".*?</div></div>", RegexOptions.Singleline).Value), @"\s+", " ");

        Assert.Contains("Buys at the next open if it opens at or under $400.50; its price now is $391.05", Said(391.05m), StringComparison.Ordinal);
        Assert.DoesNotContain("Last day of its order", Said(391.05m), StringComparison.Ordinal);
        Assert.Contains("Buys at the next open if it opens at or under $400.50; its price now is $400.50", Said(400.5m), StringComparison.Ordinal);
        Assert.Contains("Last day of its order to buy up to $400.50 Its price now is $400.51", Said(400.51m), StringComparison.Ordinal);
    }

    // An order the next morning's news holds back is not said to buy at that open: on a day before its last it says when it still may,
    // and on its last that nothing is bought. One whose price is over the most it pays, or that waits for a price, says its last day.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    [Fact]
    public void AnOrderTheNewsHoldsBackIsNotSaidToBuyAtTheNextOpen()
    {
        static string Line(ComingUpView view, string ticker) => Regex.Replace(
            WordsOf(Regex.Match(WebUtility.HtmlDecode(MarkRenderer.ComingUpCard(view)), $"<div class=\"cg-line\" data-nc-of=\"last-day\" data-on=\"[0-9-]+\" data-keys=\"[^\"]*\\|{ticker}\\|.*?</div></div>", RegexOptions.Singleline).Value), @"\s+", " ").Trim();

        static Func<OrderStatus, OrderNewsSaid?> News(string state, int day) => order => order.Kind == OrderStatus.Waiting ? new OrderNewsSaid(Dec(day), state, []) : null;

        string Said(string ticker, string state, int day, decimal now = 391.05m) => Line(ComingPaperView(now) with { News = News(state, day) }, ticker);

        const string Buys = "Buys at the next open if it opens at or under $400.50; its price now is $391.05";

        Assert.EndsWith("Nothing is bought on 16 Dec; if its news is clear on 17 Dec, its last day, it buys at the open if it opens at or under $400.50, else at $400.50 that day Its price now is $391.05", Said("QQQ", OrderMorning.HeldState, 16), StringComparison.Ordinal);
        Assert.EndsWith("Nothing is bought: the news holds it back on 17 Dec, its last day Its price now is $391.05", Said("QQQ", OrderMorning.HeldState, 17), StringComparison.Ordinal);
        Assert.EndsWith("Last day of its order to buy up to $400.50 Its price now is $400.51", Said("QQQ", OrderMorning.HeldState, 16, 400.51m), StringComparison.Ordinal);
        Assert.All(new[] { OrderMorning.ClearState, OrderMorning.ShownState, OrderNewsSaid.ToCome }, state => Assert.EndsWith(Buys, Said("QQQ", state, 16), StringComparison.Ordinal));

        Assert.EndsWith("Last day of its order to buy at $50.00 Its price now is $52.10", Said("AAA", OrderMorning.HeldState, 16), StringComparison.Ordinal);
        Assert.EndsWith("Nothing is bought: the news holds it back on 24 Dec, its last day Its price now is $52.10", Said("AAA", OrderMorning.HeldState, 24), StringComparison.Ordinal);

        // The same on a stock's own page, with what becomes of the order beneath.
        string Own(string ticker, int day) => Regex.Match(
            Regex.Replace(WordsOf(WebUtility.HtmlDecode(MarkRenderer.ComingUpOwn(ComingView([.. ComingDays([.. ComingStatesWithAPaperOrder().Where(state => state.Ticker == ticker)]).Select(each => each with { Events = [.. each.Events.Where(one => one.Kind == ComingUp.LastDay)] })]) with { Close = _ => 391.05m, News = News(OrderMorning.HeldState, day) }))), @"\s+", " ").Trim(),
            "[A-Z][a-z]{2} [0-9]+ Dec (.*)$").Groups[1].Value;

        Assert.StartsWith("Nothing is bought on 16 Dec; if its news is clear on 17 Dec, its last day, it buys at the open if it opens at or under $400.50, else at $400.50 that day ", Own("QQQ", 16), StringComparison.Ordinal);
        Assert.EndsWith(" \u00b7 If it has not bought by the close of its last day, the order ends unfilled", Own("QQQ", 16), StringComparison.Ordinal);
        Assert.Equal("Nothing is bought: the news holds it back on 24 Dec, its last day Bounce in an uptrend \u00b7 The order ends unfilled at the close", Own("AAA", 24));
    }

    // A stock's own page draws its own days from the same, and says none is due where none is.
    [Fact]
    public void AStocksPageDrawsItsOwnDaysFromTheSame()
    {
        var own = Regex.Replace(WordsOf(WebUtility.HtmlDecode(MarkRenderer.ComingUpOwn(ComingView(ComingDays([.. ComingStates().Where(state => state.Ticker == "AAA")]) is var days ? [.. days.Select(day => day with { Events = [.. day.Events.Where(one => one.Ticker is not null)] })] : [])))), @"\s+", " ").Trim();

        Assert.Equal("Mon 21 Dec Reports earnings before the open Waiting to buy at $50.00 \u00b7 now $52.10 Thu 24 Dec Last day of its order to buy at $50.00 Bounce in an uptrend \u00b7 If it has not bought by the close, the order ends unfilled", own);
        Assert.Equal(
            "Nothing is due for its trades and orders by 30 Dec, 10 trading days on.",
            WordsOf(MarkRenderer.ComingUpOwn(ComingView([.. ComingDays([]).Select(day => day with { Events = [] })]))).Trim());

        // An account its versions do not number is named as the page's own trade cards name it.
        Assert.Equal("Version 1, kept on paper to compare", StrategyNames.Read(StockPlans.AccountNamed(Order("PPP", OrderStatus.Waiting, who: "version 1 of the AI stock picker (paper only) on the S&P 500"), _ => null)));
    }

    // The sweep holds the card to its own counts and to the night's record, each way it can differ planted.
    [Fact]
    public void TheSweepHoldsWhatIsComingUpToItsCountsAndToTheNightsRecord()
    {
        var html = MarkRenderer.ComingUpCard(ComingView());
        var book = new OrderStatusBook(LaterNight, true, ComingStates());

        Assert.Empty(SiteSweep.ComingHeld(html, book));
        Assert.Empty(SiteSweep.ComingHeld("<p>nothing</p>", book));

        Assert.Equal(["What is coming up says 11 due and draws 10"], SiteSweep.ComingHeld(html.Replace("data-coming=\"10\"", "data-coming=\"11\"", StringComparison.Ordinal), book));
        Assert.Equal(["What is coming up says 3 due for yours on 2026-12-17 and shows 2"], SiteSweep.ComingHeld(html.Replace("data-coming-day=\"2026-12-17\" data-due-yours=\"2\"", "data-coming-day=\"2026-12-17\" data-due-yours=\"3\"", StringComparison.Ordinal), book));
        Assert.Equal(["What is coming up says 4 due for paper and shows 1"], SiteSweep.ComingHeld(html.Replace("data-whose-choice=\"paper\" data-due=\"1\"", "data-whose-choice=\"paper\" data-due=\"4\"", StringComparison.Ordinal), book));

        // A paper-only version's order shown among the rules' and the picker's.
        var paper = MarkRenderer.ComingUpCard(ComingPaperView());
        var held = new OrderStatusBook(LaterNight, true, ComingStatesWithAPaperOrder());

        Assert.Empty(SiteSweep.ComingHeld(paper, held));
        Assert.Contains(SiteSweep.ComingHeld(paper.Replace("data-whose=\"paper all\" hidden", "data-whose=\"yours all\"", StringComparison.Ordinal), held), line => line.Contains("QQQ", StringComparison.Ordinal) && line.EndsWith("under \"yours all\", and it is a paper-only account's", StringComparison.Ordinal));
        Assert.Equal(["What is coming up draws 9 trading days, not 10"], SiteSweep.ComingHeld(html.Replace("class=\"cg-cell\" data-coming-day=\"2026-12-18\"", "class=\"cg-cell closed\" data-coming-day=\"2026-12-18\"", StringComparison.Ordinal), book));

        // An order the record no longer holds waiting, one waiting to another day, and one the card leaves out.
        OrderStatusBook With(Func<OrderStatus, OrderStatus> changed, params OrderStatus[] more) => new(LaterNight, true, [.. ComingStates().Select(changed), .. more]);

        Assert.Equal(
            ["What is coming up draws " + OrderStatuses.Key(Order("EEE", OrderStatus.Bought, null, "heavyweight").Who, "EEE", Dec(1)).Replace('|', ' ') + ", which the night's record holds neither open nor waiting"],
            SiteSweep.ComingHeld(html, With(state => state.Ticker == "EEE" ? state with { Kind = OrderStatus.Sold } : state)).Distinct());
        Assert.Contains(SiteSweep.ComingHeld(html, With(state => state.Ticker == "AAA" ? state with { LastDay = Dec(23) } : state)), line => line.StartsWith("What is coming up draws the last day of AAA of 10 Dec on 2026-12-24, and the night's record says ", StringComparison.Ordinal));
        Assert.Equal(
            ["What is coming up leaves out the last day of ZZZ of 10 Dec, " + Order("ZZZ", OrderStatus.Waiting).Who],
            SiteSweep.ComingHeld(html, With(state => state, Order("ZZZ", OrderStatus.Waiting) with { LastDay = Dec(22) })));

        // A night still being written is held to its own counts alone.
        Assert.Empty(SiteSweep.ComingHeld(html, new OrderStatusBook(LaterNight, false, [])));
    }

    // Over the constructed store the card stands second on Accounts, drawing the report and the dividend the calendar holds after
    // the night and no earlier one, and a stock's page draws its own from the same; no other page of Paper trading draws it.
    [Fact]
    public async Task AccountsDrawsWhatIsComingUpSecondAndAStocksPageItsOwn()
    {
        using var store = await PaperIndexStore();

        store.Execute(
            "INSERT INTO calendar (ticker, event_date, kind, timing, detail, observed_at) VALUES " +
            "('O1', '2026-10-07', 'earnings', 'before', '{}', '2026-10-02T21:00:00Z'), " +
            "('O1', '2026-10-02', 'ex-dividend', 'unstated', '{}', '2026-10-02T21:00:00Z'), " +
            "('O2', '2026-10-06', 'ex-dividend', 'unstated', '{}', '2026-10-02T21:00:00Z');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var html = await client.GetStringAsync("/screens/paper/accounts?universe=400");

        Assert.Equal(["open-outlook", "coming-up"], Regex.Matches(html, "data-card=\"([a-z-]+)\"").Select(match => match.Groups[1].Value).Take(2));
        Assert.Contains("data-night=\"2026-10-02\"", html, StringComparison.Ordinal);

        string[] Lines(string kind) => [.. Regex.Matches(html, $"<div class=\"cg-line\" data-nc-of=\"{kind}\" data-on=\"([0-9-]+)\" data-keys=\"[^\"]*\\|([A-Z0-9]+)\\|").Select(match => match.Groups[2].Value + " " + match.Groups[1].Value)];

        Assert.Equal(["O1 2026-10-07"], Lines(ComingUp.Earnings));
        Assert.Equal(["O2 2026-10-06"], Lines(ComingUp.ExDividend));

        Assert.Equal(["O2"], (await new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 10, 2, 22, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates)).ExDividendsAfterAsync(new DateOnly(2026, 10, 2))).Select(one => one.Key));

        var own = await client.GetStringAsync("/screens/chart/O1");

        Assert.Matches("data-coming-own=\"[1-9]", own);
        Assert.Contains("data-due-kind=\"earnings\" data-on=\"2026-10-07\"", own, StringComparison.Ordinal);
        Assert.DoesNotContain("data-due-kind=\"dividend\"", own, StringComparison.Ordinal);
        Assert.DoesNotContain("data-card=\"coming-up\"", await client.GetStringAsync("/screens/paper/orders?universe=400"), StringComparison.Ordinal);
    }
}
