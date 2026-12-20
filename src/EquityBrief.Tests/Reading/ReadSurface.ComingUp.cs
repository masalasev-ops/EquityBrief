using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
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
        Order("PPP", OrderStatus.Bought, Dec(10), who: "the AI stock picker (paper only) on the S&P 500, a fixed 5") with { BoughtOn = Dec(11), Paid = 10m, Shares = 9, Stop = 9m },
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
        state => state.Who.Contains("fixed 5", StringComparison.Ordinal) ? "Version 4's fixed-5 variant (paper only)" : "The AI stock picker, version 4",
        new Dictionary<string, string?>(StringComparer.Ordinal) { ["AAA"] = "Anvil Industries", ["BBB"] = "Bolt & Co" },
        ticker => ticker switch { "AAA" => 52.1m, "BBB" => 110m, _ => null });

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
        var html = WebUtility.HtmlDecode(MarkRenderer.ComingUpCard(ComingView()));
        var said = Regex.Replace(WordsOf(html), @"\s+", " ");

        string Day(int day) => Regex.Replace(WordsOf(Regex.Match(html, $"<section class=\"cg-day\" data-day=\"2026-12-{day}\">.*?</section>", RegexOptions.Singleline).Value), @"\s+", " ").Trim();

        Assert.Equal("Wed 16 Dec the next trading day DDD Strong earnings Sells at this open: its time limit of 10 trading days ended on 15 Dec Open trade \u00b7 stop $18.00 \u00b7 take-profit $24.00", Day(16));
        Assert.Contains("PPP The AI stock picker, version 4 Version 4's fixed-5 variant (paper only) Its time limit of 5 trading days ends at this close An open trade in each account", Day(17), StringComparison.Ordinal);
        Assert.Contains("EEE Sector heavyweights Goes ex-dividend Open trade \u00b7 stop $180.00 \u00b7 take-profit $260.00", Day(17), StringComparison.Ordinal);
        Assert.Equal("Fri 18 Dec " + MarkRenderer.NothingDue, Day(18));
        Assert.Equal("Sat 19 Dec market closed " + MarkRenderer.MarketClosedDay + " CCC Breakout Reports earnings after the close Open trade \u00b7 stop $36.00", Day(19));
        Assert.Contains("AAA Anvil Industries Bounce in an uptrend Reports earnings before the open Waiting to buy at $50.00 \u00b7 now $52.10", Day(21), StringComparison.Ordinal);
        Assert.Contains("BBB Bolt & Co Bounce in an uptrend Reports earnings about this day, estimated from its report of 24 Dec 2025 a year on Open trade, +10.0% so far \u00b7 stop $90.00 \u00b7 take-profit $130.00", Day(23), StringComparison.Ordinal);
        Assert.Contains("Last day of its order to buy at $50.00 Its price now is $52.10", Day(24), StringComparison.Ordinal);
        Assert.Equal("Fri 25 Dec market closed " + MarkRenderer.MarketClosedDay, Day(25));
        Assert.Contains("1 holding Sector heavyweights Its reshuffle, at this close", Day(28), StringComparison.Ordinal);

        // Five days holding something stand open, to the 22nd, and the six after them fold with their count.
        Assert.Contains("<summary>The other 6 days, 4 due</summary>", html, StringComparison.Ordinal);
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
        Assert.Contains("Everything 10 Earnings 3 Ex-dividend 1 Time limits 4 Orders' last days 1 Reshuffles 1", said, StringComparison.Ordinal);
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
        Assert.Equal("Version 1 of the AI stock picker (paper only)", StockPlans.AccountNamed(Order("PPP", OrderStatus.Waiting, who: "version 1 of the AI stock picker (paper only) on the S&P 500"), _ => null));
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
        Assert.Equal(["What is coming up says 3 due on 2026-12-17 and draws 2"], SiteSweep.ComingHeld(html.Replace("data-coming-day=\"2026-12-17\" data-due=\"2\"", "data-coming-day=\"2026-12-17\" data-due=\"3\"", StringComparison.Ordinal), book));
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
