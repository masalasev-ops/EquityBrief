using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The shared account of the S&P 400 over a constructed store, from the night it opens to the third day after: 16 orders reach their
// price on its first morning and its cash buys 11 of them. Every figure is worked by hand from the prices, the 0.0645% each buy and
// each sale costs, and the sizes each strategy's own rule gives: a tenth of what the account is worth for the three that wait at a
// price, and a 22nd of it for the three that buy at the open. Each of the 16 stocks stood at one price for six months before December,
// which is what it has risen from.
// see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
// see: A shared account's short cash goes to the stock that rose most over six months first
public partial class FixtureExpectations
{
    internal static readonly string[] SharedPaperClaims =
    [
        CheckReach.Key("15.21 Paper trading", "The shared account's card"),
        CheckReach.Key("15.21 Paper trading", "The shared account"),
    ];

    // Nine more stocks that Bounce in an uptrend orders on the night the account opens, after its own best, which is PULB.
    static readonly string[] SharedMore = ["XAAA", "XBBB", "XCCC", "XDDD", "XEEE", "XFFF", "XGGG", "XHHH", "XIII"];

    // What each stock stood at for the six months before December. By their closes on the night the account opens DRIB has doubled, XIII is
    // up 87.5% and so on down to XHHH, which has fallen.
    static readonly (string Ticker, decimal From)[] SharedRises =
    [
        ("DRIB", 27.50m), ("XIII", 32m), ("PULB", 40m), ("BROB", 40m), ("HEVB", 80m), ("IMPB", 85m), ("QUAB", 90m), ("XAAA", 55m),
        ("XBBB", 56m), ("XCCC", 57m), ("XDDD", 58m), ("XEEE", 59m), ("XFFF", 60m), ("XGGG", 61m), ("XHHH", 62m),
    ];

    static IEnumerable<string> StoodAt(string ticker, decimal price) => Weekdays(new DateOnly(2026, 5, 18), SharedAccount.RiseSessions).Select(day => BarOf(ticker, day, price));

    static NewsOrder MidOrderOf(string family) => NewsOrders.Single(order => order.Index == "MID" && order.Family == family);

    // The store as the night of 4 January leaves it: every order of the S&P 400's and 600's placed that night, the nine above at
    // Bounce's places 2 to 10, and one of Breakout's for the first of them at its place 2.
    static async Task<TemporaryStore> SharedStore()
    {
        var store = await TradedOrderStore();

        store.Execute($"UPDATE index_rule_trade SET session_date = '{Day(OrderReadNight)}';");
        store.Execute(string.Join("\n", SharedMore.SelectMany((ticker, at) => new[]
        {
            NewStock(ticker), BarOf(ticker, OrderReadNight, 60m), MoveOf(ticker, OrderReadNight), BarOf(ticker, OrderReadDay, 49m), MoveOf(ticker, OrderReadDay),
            OrderedOn(OrderReadNight, MidOrderOf(SetupFamilies.Pullback), ticker, at + 2),
        }).Append(OrderedOn(OrderReadNight, MidOrderOf(BreakoutRule.Name), SharedMore[0], 2)).Concat(SharedRises.SelectMany(one => StoodAt(one.Ticker, one.From)))));

        return store;
    }

    static string NewStock(string ticker) => string.Join("\n",
        RowOf("membership", ("index_code", "MID"), ("ticker", ticker), ("joined", "2020-01-02"), ("observed_at", "2026-12-01T22:00:00Z"), ("sector", "Financials"), ("industry", "Constructed"), ("name", ticker + " Corp")),
        RowOf("listed_name", ("ticker", ticker), ("name", ticker + " Corp"), ("read_on", "2026-12-01"), ("run_id", "constructed")));

    static string OrderedOn(DateOnly night, NewsOrder of, string ticker, int place) => RowOf(
        "index_rule_trade",
        ("candidate", LiveRuleOf(of)), ("index_code", of.Index), ("family", of.Family), ("ticker", ticker), ("session_date", Day(night)), ("place", place),
        ("entry", "50.00"), ("stop", "47.00"), ("cap", 63), ("risk_moves", 1.5), ("plan", WaitingPlan(of.Window)));

    // A later day: the price strategies' stocks at one price all day but those named, the others at $100.00.
    static void SharedDayAt(TemporaryStore store, DateOnly on, decimal waited, params (string Ticker, decimal Close)[] named)
    {
        var own = named.ToDictionary(one => one.Ticker, one => one.Close, StringComparer.Ordinal);
        var price = NewsOrders.Where(order => !order.Monthly).Select(order => order.Ticker).ToHashSet(StringComparer.Ordinal);

        TradedEach(store, on, ticker => own.TryGetValue(ticker, out var close) ? close : price.Contains(ticker) ? waited : 100m);
        store.Execute(string.Join("\n", SharedMore.SelectMany(ticker => new[] { BarOf(ticker, on, waited), MoveOf(ticker, on) })));
    }

    // A night worked: the strategies' buys and sales filled, the accounts' own step run, and its list written, which makes it the newest.
    static async Task SharedNightWorked(TemporaryStore store, DateOnly night)
    {
        await FillsOf(store, night);
        await AccountsOf(store, night);
        store.Execute(string.Join("\n", EveryNewsOrder.Where(order => order.Index == "GSPC").Select(order => RowOf(
            "listing",
            ("ticker", order.Ticker), ("session_date", Day(night)), ("reasons", "[]"), ("fired_count", 0), ("plan_at_listing", "{}"), ("shadow_reasons", "[]")))));
    }

    // The two days after the first buys. PULB closes at $45.00 on the 6th, under its stop of $46.00, and sells at the 7th's open of $46.00;
    // HEVB pays $1.00 a share on the 7th; the fund gains 1% on the 7th. Of the two orders placed on the night of the 6th, XJJJ of Bounce
    // opens at $49.00 on the 7th, and XKKK of Breakout opens at $55.00 and falls to its $50.00 later in the day. Three more are placed on
    // the night of the 7th: one of Strong earnings' for BROB, which the account holds; Breakout's for XLLL, up a fifth over six months; and
    // Bounce's for XMMM, which has no price before that day.
    static async Task TwoDaysOn(TemporaryStore store)
    {
        SharedDayAt(store, OrderSecondDay, 49m, ("PULB", 45m));
        store.Execute(string.Join("\n",
            "UPDATE index_rule_trade SET ended_on = '2027-01-06', result = -1 WHERE ticker = 'PULB';",
            NewStock("XJJJ"), BarOf("XJJJ", OrderSecondDay, 60m), MoveOf("XJJJ", OrderSecondDay), OrderedOn(OrderSecondDay, MidOrderOf(SetupFamilies.Pullback), "XJJJ", 1),
            NewStock("XKKK"), BarOf("XKKK", OrderSecondDay, 60m), MoveOf("XKKK", OrderSecondDay), OrderedOn(OrderSecondDay, MidOrderOf(BreakoutRule.Name), "XKKK", 1)));
        await SharedNightWorked(store, OrderSecondDay);

        SharedDayAt(store, OrderThirdDay, 49m, ("PULB", 46m));
        store.Execute(string.Join("\n",
            BarOf("XJJJ", OrderThirdDay, 49m), MoveOf("XJJJ", OrderThirdDay), BarOf("XKKK", OrderThirdDay, 52m), MoveOf("XKKK", OrderThirdDay),
            "UPDATE bar SET open = '55.00', high = '55.00', low = '49.50' WHERE ticker = 'XKKK' AND session_date = '2027-01-07';",
            "UPDATE market_bar SET open = '101.00', high = '101.00', low = '101.00', close = '101.00' WHERE series = 'IJH' AND session_date = '2027-01-07';",
            "INSERT INTO dividend_event (ticker, ex_date, amount, source, run_id) VALUES ('HEVB', '2027-01-07', '1.00', 'night', 'constructed');",
            string.Join("\n", StoodAt("XLLL", 50m)), NewStock("XLLL"), BarOf("XLLL", OrderThirdDay, 60m), MoveOf("XLLL", OrderThirdDay), OrderedOn(OrderThirdDay, MidOrderOf(BreakoutRule.Name), "XLLL", 1),
            NewStock("XMMM"), BarOf("XMMM", OrderThirdDay, 60m), MoveOf("XMMM", OrderThirdDay), OrderedOn(OrderThirdDay, MidOrderOf(SetupFamilies.Pullback), "XMMM", 1),
            OrderedOn(OrderThirdDay, MidOrderOf(DriftRule.Name), "BROB", 2)));
        await SharedNightWorked(store, OrderThirdDay);
    }

    // The pages asked for at 9 pm on a night, each read as the shell shows it.
    static Task<IReadOnlyList<string>> SharedPagesOn(TemporaryStore store, DateOnly night, params string[] asked) => SharedPagesAt(store, night, 21, asked);

    static async Task<IReadOnlyList<string>> SharedPagesAt(TemporaryStore store, DateOnly night, int hour, params string[] asked)
    {
        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(night, hour, 0), SessionZones.UnitedStates), asSent: true);
        using var client = host.CreateClient();
        var pages = new List<string>();

        foreach (var one in asked)
        {
            pages.Add(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/" + one)));
        }

        return pages;
    }

    // The page on the night the account opens, on the day of its first buys and two days on.
    internal static async Task<IReadOnlyList<string>> SharedPagesSent()
    {
        using var store = await SharedStore();
        const string Page = "paper/shared?universe=400";
        var opening = await SharedPagesOn(store, OrderReadNight, Page);

        AllBoughtOnTheFifth(store);
        await SharedNightWorked(store, OrderReadDay);

        var bought = await SharedPagesOn(store, OrderReadDay, Page);

        await TwoDaysOn(store);

        return [.. opening, .. bought, .. await SharedPagesOn(store, OrderThirdDay, Page)];
    }

    static string InWords(string markup) => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(markup, "<[^>]+>", " ")), "\\s+", " ").Trim();

    // What the page says of its money, each figure as it is marked, to the cent.
    static string SharedMoneyOf(string page) => string.Join(", ", new[] { "started", "closed", "still", "now", "stocks", "cash", "fund", "against" }
        .Select(figure => (figure, Found: Regex.Match(page, "data-shared-" + figure + "=\"(-?[0-9.]+)\""))).Where(one => one.Found.Success).Select(one => one.figure + " " + one.Found.Groups[1].Value));

    // Each strategy's row: reached, bought, no cash, held already, sold, still held and under one share, and what it made.
    static string[] SharedStrategiesOf(string page) =>
        [.. Regex.Matches(page, "<tr data-shared-of=\"([a-z]+)\" data-shared-counts=\"([0-9 ]+)\" data-shared-made=\"(-?[0-9.]+)\"").Select(row => $"{row.Groups[1].Value} {row.Groups[2].Value} {row.Groups[3].Value}")];

    static string[] SharedRowsOf(string page, string row) =>
        [.. Regex.Matches(page, "<tr data-shared-row=\"" + row + "\"[^>]*>(.*?)</tr>", RegexOptions.Singleline).Select(one => string.Join(" | ", Regex.Matches(one.Groups[1].Value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline).Select(cell => InWords(cell.Groups[1].Value))))];

    // Each trade's line: its stock, its cost, what it is worth or got back, what it made, and its words.
    static string[] SharedLinesOf(string page, string row) =>
        [.. Regex.Matches(page, "<div class=\"pk-line\" role=\"row\" data-shared-row=\"" + row + "\" data-shared-family=\"[a-z]+\" data-ticker=\"([A-Z]+)\">.*?data-shared-cost=\"([0-9.]+)\".*?data-shared-worth=\"([0-9.]+)\".*?data-shared-result=\"(-?[0-9.]+)\".*?<p class=\"pk-more\">(.*?)</p>", RegexOptions.Singleline)
            .Select(line => $"{line.Groups[1].Value} {line.Groups[2].Value} {line.Groups[3].Value} {line.Groups[4].Value} | {InWords(line.Groups[5].Value)}")];

    // Why each finished trade sold, with its two days and its two prices.
    static string[] SharedWhysOf(string page) =>
        [.. Regex.Matches(page, "<span class=\"pk-why\" role=\"cell\">(.*?)</small></span>", RegexOptions.Singleline).Select(why => InWords(why.Groups[1].Value))];

    [Fact]
    public async Task TheSharedAccountBuysTheBiggestRisersFirstWithOneLotOfCashAndSaysWhatItPassedOver()
    {
        using var store = await SharedStore();

        // The night it opens: it holds nothing though each strategy's own account may, and every order placed that night waits for it. 13
        // wait at $50.00 for 200 shares each, and the three books' at up to $101.00 for 45 each: $130,000 and $13,635.
        var opening = await SharedPagesOn(store, OrderReadNight, "paper/shared?universe=400", "paper/shared?universe=400&waiting=2");

        Assert.Equal("started 100000.00, closed 0.00, still 0.00, now 100000.00, stocks 0.00, cash 100000.00", SharedMoneyOf(opening[0]));
        Assert.Contains("It opened tonight with $100,000", InWords(opening[0]), StringComparison.Ordinal);
        Assert.Contains("It has bought nothing yet. It takes the orders placed from tonight on, so its first buys can come at the open of Tue 5 Jan. It does not take over what the six accounts already hold.", InWords(opening[0]), StringComparison.Ordinal);
        Assert.Contains("The fund, IJH, is counted from the same close of 4 Jan, with $100,000 and its dividends. The two stand side by side here from tomorrow night.", InWords(opening[0]), StringComparison.Ordinal);
        Assert.Contains("16 orders waiting for their price", InWords(opening[0]), StringComparison.Ordinal);
        Assert.Contains("All 16 together would cost $143,635 and it has $100,000. Where two reach their price on one day, the stock that rose most over 6 months buys first. First in line is DRIB, +100.0%", InWords(opening[0]), StringComparison.Ordinal);
        Assert.Equal(10, SharedRowsOf(opening[0], "waiting").Length);
        Assert.Equal("DRIB Dristone Inc | Strong earnings | +100.0% | $50.00 or less | 200 shares, $10,000 | Tue 2 Feb", SharedRowsOf(opening[0], "waiting")[0]);
        Assert.Equal(
            ["DRIB +100.0%", "XIII +87.5%", "PULB +52.5%", "BROB +45.0%", "HEVB +25.0%", "IMPB +17.6%", "QUAB +11.1%", "XAAA +9.1%", "XAAA +9.1%", "XBBB +7.1%"],
            SharedRowsOf(opening[0], "waiting").Select(row => row[..4] + " " + row.Split(" | ")[2]));
        Assert.Contains("1 to 10 of 16", InWords(opening[0]), StringComparison.Ordinal);
        Assert.Contains("11 to 16 of 16", InWords(opening[1]), StringComparison.Ordinal);
        Assert.Equal(["XCCC +5.3%", "XDDD +3.4%", "XEEE +1.7%", "XFFF 0.0%", "XGGG -1.6%", "XHHH -3.2%"], SharedRowsOf(opening[1], "waiting").Select(row => row[..4] + " " + row.Split(" | ")[2]));
        Assert.Empty(SharedStrategiesOf(opening[0]));

        // 5 January: 13 open at $49.00 and three at $100.00. The biggest riser buys first, whichever strategy's it is, and the next while the
        // cash lasts: XIII, its night's last pick, is second, and Breakout's order for XAAA finds it held. 204 shares cost $10,002.45, 203
        // cost $9,953.42 once the account is worth under $99,960, and 45 of the books' cost $4,502.90. With $6,618.81 left the four that rose
        // least cannot be bought.
        AllBoughtOnTheFifth(store);
        await SharedNightWorked(store, OrderReadDay);
        store.Execute(RowOf(
            "improving_night",
            ("rule", LiveRuleOf(MidOrderOf(ImprovingRule.Name))), ("index_code", "MID"), ("session_date", Day(OrderReadDay)), ("members", 400), ("scored", 400), ("first_read", 0), ("improved", 0),
            ("bought", 0), ("flagged", 0), ("held", 1), ("settings", """{"buy":7,"hold":7,"sessions":63}""")));

        var first = Assert.Single(await SharedPagesOn(store, OrderReadDay, "paper/shared?universe=400"));

        Assert.Equal("started 100000.00, closed 0.00, still -60.19, now 99939.81, stocks 93321.00, cash 6618.81, fund 0.00, against -60.19", SharedMoneyOf(first));
        Assert.Contains("It is down $60 since 4 Jan", InWords(first), StringComparison.Ordinal);
        Assert.Contains("Too early to judge: it has run less than a week of the 26 a verdict needs.", InWords(first), StringComparison.Ordinal);
        Assert.Equal(
            [
                "pullback 10 6 4 0 0 6 0 -38.59", "breakout 2 1 0 1 0 1 0 -6.45", "drift 1 1 0 0 0 1 0 -6.45",
                "heavyweight 1 1 0 0 0 1 0 -2.90", "quality 1 1 0 0 0 1 0 -2.90", "improving 1 1 0 0 0 1 0 -2.90",
                "all 16 11 4 1 0 11 0 -60.19",
            ],
            SharedStrategiesOf(first));
        Assert.Equal(
            [
                "PULB 10002.45 9996.00 -6.45", "XAAA 10002.45 9996.00 -6.45", "XBBB 9953.42 9947.00 -6.42", "XCCC 9953.42 9947.00 -6.42", "XDDD 9953.42 9947.00 -6.42", "XIII 10002.45 9996.00 -6.45",
                "BROB 10002.45 9996.00 -6.45", "DRIB 10002.45 9996.00 -6.45", "HEVB 4502.90 4500.00 -2.90", "QUAB 4502.90 4500.00 -2.90", "IMPB 4502.90 4500.00 -2.90",
            ],
            SharedLinesOf(first, "open").Select(line => line.Split(" | ")[0]));
        Assert.EndsWith(" | Bounce in an uptrend 204 shares bought at $49.00, last close $49.00, day 1 of 63, at risk if sold at its stop $612", SharedLinesOf(first, "open")[0], StringComparison.Ordinal);
        Assert.Equal(
            ["held to the next monthly reshuffle", "held to the next monthly reshuffle", "day 1 of 63"],
            new[] { "HEVB", "QUAB", "IMPB" }.Select(ticker => SharedLinesOf(first, "open").Single(line => line.StartsWith(ticker, StringComparison.Ordinal)).Split(", ")[2]));
        Assert.Equal(new[] { "XEEE", "XFFF", "XGGG", "XHHH" }.Select(ticker => $"Tue 5 Jan | {ticker} {ticker} Corp | Bounce in an uptrend | $9,953 | $6,619"), SharedRowsOf(first, "cash"));
        Assert.Equal(["Tue 5 Jan | XAAA XAAA Corp | Breakout | Bounce in an uptrend bought 5 Jan"], SharedRowsOf(first, "held"));
        Assert.Contains("5 orders it did not buy", InWords(first), StringComparison.Ordinal);

        // Two days on. The 7th's open sells PULB for $9,384 less $6.45 and pays HEVB's $45.00, and that same open buys 202 of XJJJ for
        // $9,904.38, since XKKK opened over its price. When XKKK falls to $50.00 it would cost $9,906.39 and
        // $6,136.98 is left. PULB lost $624.89.
        await TwoDaysOn(store);

        var third = Assert.Single(await SharedPagesOn(store, OrderThirdDay, "paper/shared?universe=400"));

        Assert.Equal("started 100000.00, closed -624.89, still -15.13, now 99359.98, stocks 93223.00, cash 6136.98, fund 1000.00, against -1640.02", SharedMoneyOf(third));
        Assert.Equal(
            [
                "pullback 11 7 4 0 1 6 0 -663.42", "breakout 3 1 1 1 0 1 0 -6.45", "drift 1 1 0 0 0 1 0 -6.45",
                "heavyweight 1 1 0 0 0 1 0 42.10", "quality 1 1 0 0 0 1 0 -2.90", "improving 1 1 0 0 0 1 0 -2.90",
                "all 18 12 5 1 1 11 0 -640.02",
            ],
            SharedStrategiesOf(third));
        Assert.Equal(["PULB 10002.45 9377.55 -624.89 | Bounce in an uptrend 204 shares"], SharedLinesOf(third, "sold"));
        Assert.Equal("Closed under its stop of $46.00, sold at the next open Bought 5 Jan at $49.00, sold 7 Jan at $46.00, held 3 trading days", Assert.Single(SharedWhysOf(third)));
        Assert.Contains("0 made money and 1 lost money. Newest first.", InWords(third), StringComparison.Ordinal);
        Assert.Contains("HEVB 4502.90 4500.00 42.10 | Sector heavyweights 45 shares bought at $100.00, last close $100.00, held to the next monthly reshuffle, dividends $45", SharedLinesOf(third, "open"));
        Assert.Contains("Gain or loss also counts $45 these trades have already paid into its cash, from parts sold and from dividends.", InWords(third), StringComparison.Ordinal);
        Assert.Equal("Thu 7 Jan | XKKK XKKK Corp | Breakout | $9,906 | $6,137", SharedRowsOf(third, "cash")[0]);
        Assert.Equal(5, SharedRowsOf(third, "cash").Length);
        Assert.Equal(
            [
                "BROB Broxton Inc | Strong earnings | +22.5% | $50.00 or less | Nothing: it holds this stock already | Fri 5 Feb",
                "XLLL XLLL Corp | Breakout | +20.0% | $50.00 or less | 198 shares, $9,900 | Fri 5 Feb",
                "XMMM XMMM Corp | Bounce in an uptrend | not known | $50.00 or less | 198 shares, $9,900 | Fri 5 Feb",
            ],
            SharedRowsOf(third, "waiting"));
        Assert.Contains("The 2 it would buy come to $19,800 and it has $6,137. Where two reach their price on one day, the stock that rose most over 6 months buys first. First in line is XLLL, +20.0%", InWords(third), StringComparison.Ordinal);

        await TheAccountsCheckReplaysTheSharedAccount(store);
        await TheSharedAccountsPageReadsTheStopsRaisedAndHowItsMonthlyRuleSells(store);
    }

    // PULB's stop trails by $3.00, and the night of the 5th raised it to $46.50, which is what it closed under on the 6th. Sector
    // heavyweights is registered to sell under its 200-day average and at no reshuffle.
    static async Task TheSharedAccountsPageReadsTheStopsRaisedAndHowItsMonthlyRuleSells(TemporaryStore store)
    {
        var heavyweights = MidOrderOf(HeavyweightRule.Name);
        var under = CandidateEvaluator.Write(FrozenMoved(IndexRuleOf(heavyweights)!.Parameters, (IndexHeavyweightCandidate.LeadingExitParameter, 0), (IndexHeavyweightCandidate.AverageExitParameter, 1)));

        store.Execute(string.Join("\n",
        [
            RowOf(
                "trail_stop",
                ("run_id", "constructed"), ("session_date", Day(OrderReadDay)), ("index_code", "MID"), ("family", SetupFamilies.Pullback), ("ticker", "PULB"), ("listed_on", Day(OrderReadNight)),
                ("first_stop", "46.00"), ("stop", "46.50"), ("written_at", "2027-01-06T01:00:00Z")),
            .. FamilyRows(store, "SELECT name FROM sqlite_master WHERE type = 'trigger' AND tbl_name = 'candidate_register';").Select(trigger => $"DROP TRIGGER {trigger};"),
            $"UPDATE candidate_register SET parameters = '{under}' WHERE candidate = '{LiveRuleOf(heavyweights)}';",
        ]));

        var page = Assert.Single(await SharedPagesAt(store, OrderThirdDay, 22, "paper/shared?universe=400"));

        Assert.StartsWith("Closed under its stop, which had risen to $46.50, sold at the next open ", Assert.Single(SharedWhysOf(page)), StringComparison.Ordinal);
        Assert.Contains("HEVB 4502.90 4500.00 42.10 | Sector heavyweights 45 shares bought at $100.00, last close $100.00, held until it closes under its 200-day average, dividends $45", SharedLinesOf(page, "open"));
    }

    // The night's check of every account works the shared account again by the rules each account is held to: it finds nothing in the one
    // the page draws, and finds a buy its cash could not pay for and a second holding of a stock.
    static async Task TheAccountsCheckReplaysTheSharedAccount(TemporaryStore store)
    {
        var accounts = await AccountAudit.AccountsAsync(new PaperReads(store.DatabaseFile), OrderThirdDay, AccountSettings.Example);
        var shared = accounts.Where(account => account.Kind == AccountAudit.SharedAccount).ToArray();

        Assert.Equal(["MID Shared account on the S&P 400", "SML Shared account on the S&P 600"], shared.Select(account => account.Index + " " + account.Who));
        Assert.Equal((12, 6), (shared[0].Walked.Count(one => one.Skipped is null), shared[0].Walked.Count(one => one.Skipped is not null)));
        Assert.Empty(AccountAudit.Check(accounts, []));

        string[] Found(Func<PaperTaken, PaperTaken> planted) =>
            [.. AccountAudit.Check([shared[0] with { Walked = [.. shared[0].Walked.Select(planted)] }], []).Select(breach => $"{breach.Ticker} {breach.Rule}").Distinct()];

        Assert.Equal("XKKK " + AccountAudit.Named(AccountAudit.Cash, null), Assert.Single(Found(one => one.Trade.Ticker == "XKKK" ? new PaperTaken(one.Trade, 198, null) : one)));
        Assert.Contains(Found(one => one is { Trade.Ticker: "XAAA", Skipped: not null } ? new PaperTaken(one.Trade, 10, null) : one), breach => breach.StartsWith("XAAA " + AccountAudit.OnePosition, StringComparison.Ordinal));
    }

    // Its card on Accounts says what its page says, and it is in no total there: the row of all the accounts together still comes to its
    // own seven, which the shared account is not one of. No other page of the index names it.
    [Fact]
    public async Task TheSharedAccountStandsOnAccountsUnderTheStrategiesOwnAndInNoneOfTheirTotals()
    {
        using var store = await SharedStore();

        AllBoughtOnTheFifth(store);
        await SharedNightWorked(store, OrderReadDay);

        var pages = await SharedPagesOn(store, OrderReadDay, "paper/accounts?universe=400", "paper/shared?universe=400", "paper/accounts?universe=500", "home?universe=400", "tonight?universe=400", "paper/orders?universe=400", "paper/closed?universe=400", "paper/changed?universe=400", "paper/rule/pullback?universe=400");
        var says = Assert.Single(Regex.Matches(pages[1], "data-shared-says=\"([^\"]*)\"").Select(said => said.Groups[1].Value));

        Assert.Equal("now 99939.81, sold 0 for 0.00, held 11 at -60.19, cash 6618.81, passed over 5, waiting 0", says);
        Assert.Equal(says, Assert.Single(Regex.Matches(pages[0], "data-shared-says=\"([^\"]*)\"").Select(said => said.Groups[1].Value)));

        var card = Regex.Match(pages[0], "<tr data-statement=\"Shared account\".*?</tr>", RegexOptions.Singleline).Value;

        Assert.Equal("Shared account, S&P 400 $100,000 $0 none sold -$60 11 held $99,940 -$60 -0.1% $0 0.0% $6,619 5 4 of them for lack of cash", InWords(card));
        Assert.Contains("It has made -$60 since 4 Jan. The fund, IJH, made $0 over the same days.", InWords(pages[0]), StringComparison.Ordinal);
        Assert.Contains("href=\"#/paper/shared?universe=400\"", card, StringComparison.Ordinal);

        // The seven accounts' open trades: 10, 2, 1, 1, 1, 1 and 1, and $700,000 to start with.
        Assert.Contains("The running revisions together 17 open, 0 closed, since 16 Nov $700,000 $0 -$99 $699,901", InWords(pages[0]).Replace(" , ", ", ", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("None on the S&P 500", InWords(pages[2]), StringComparison.Ordinal);
        Assert.Contains("The shared account runs on the S&P 400 and the S&P 600 only.", InWords(pages[2]), StringComparison.Ordinal);
        Assert.All(pages.Skip(3), page => Assert.DoesNotContain("shared account", InWords(page), StringComparison.OrdinalIgnoreCase));
    }

    // Three orders the news of 5 January holds: PULB's is clear on the 6th, BROB's is held again and waits on, and QUAB's, held on both the
    // mornings it buys on, ends. The shared account buys none of the three on the 5th, where 9 of Bounce's others then find cash; on the
    // 6th PULB has $1,119.26 to buy with. Each strategy's own account stands the same way on the held ones.
    [Fact]
    public async Task AnOrderTheMorningsNewsHoldsBuysInNeitherTheSharedAccountNorItsStrategysOwn()
    {
        using var store = await SharedStore();

        void Answered(DateOnly day, params string[] held) => store.Execute(string.Join("\n",
            NewsOrders.Where(order => order.Index == "MID").Select(order => (order.Ticker, order))
                .Concat(SharedMore.Select(ticker => (Ticker: ticker, order: MidOrderOf(SetupFamilies.Pullback))))
                .Append((Ticker: SharedMore[0], order: MidOrderOf(BreakoutRule.Name)))
                .Select(one => RowOf(
                    "order_news",
                    ("session_date", Day(day)), ("slot", EquityBrief.Core.OrderNews.OrderNewsDays.MorningSlot), ("index_code", "MID"), ("who", SetupNames.WhoOf(one.order.Family, "S&P 400")), ("ticker", one.Ticker),
                    ("listed", Day(OrderReadNight)), ("run_id", "constructed-" + Day(day)), ("family", one.order.Family), ("last_day", Day(OrderSecondDay)), ("stops", 1), ("binds", 1),
                    ("state", held.Contains(one.Ticker) ? "held" : "clear"), ("reasons", held.Contains(one.Ticker) ? "bad-news" : string.Empty), ("detail", "{}"), ("pin", 1), ("read_at", Day(day) + "T13:31:00Z")))));

        static bool Holds(string page, string ticker) => SharedLinesOf(page, "open").Any(line => line.StartsWith(ticker + " ", StringComparison.Ordinal));

        Answered(OrderReadDay, "PULB", "BROB", "QUAB");
        AllBoughtOnTheFifth(store);
        await SharedNightWorked(store, OrderReadDay);

        var first = Assert.Single(await SharedPagesOn(store, OrderReadDay, "paper/shared?universe=400"));

        Assert.Equal(["PULB", "BROB", "QUAB"], SharedRowsOf(first, "waiting").Select(row => row[..4]));
        Assert.Equal("pullback 9 8 1 0 0 8 0 -51.48", SharedStrategiesOf(first)[0]);
        Assert.Contains("cash 1119.26", SharedMoneyOf(first), StringComparison.Ordinal);
        Assert.DoesNotContain("data-shared-stopped", first, StringComparison.Ordinal);

        Answered(OrderSecondDay, "BROB", "QUAB");
        SharedDayAt(store, OrderSecondDay, 49m);
        await SharedNightWorked(store, OrderSecondDay);

        var second = Assert.Single(await SharedPagesOn(store, OrderSecondDay, "paper/shared?universe=400"));
        var (indices, _) = await AccountOrderWork.IndicesAsync(new PaperReads(store.DatabaseFile), OrderSecondDay, AccountSettings.Example);
        var own = indices.Single(index => index.Index == "MID").Accounts.SelectMany(account => account.Taken).Select(trade => trade.Ticker + " " + Day(trade.Bought)).ToArray();

        Assert.Equal(["BROB"], SharedRowsOf(second, "waiting").Select(row => row[..4]));
        Assert.Equal("Wed 6 Jan | PULB Pulbrook Inc | Bounce in an uptrend | $9,953 | $1,119", SharedRowsOf(second, "cash")[0]);
        Assert.All(new[] { "PULB", "BROB", "QUAB" }, ticker => Assert.False(Holds(second, ticker)));
        Assert.Contains("The morning's news stopped 1 more order. Neither this account nor the strategy's own bought it.", InWords(second), StringComparison.Ordinal);
        Assert.Contains("PULB 2027-01-06", own);
        Assert.DoesNotContain(own, trade => trade.StartsWith("BROB", StringComparison.Ordinal) || trade.StartsWith("QUAB", StringComparison.Ordinal));
    }

    // Bounce's, Strong earnings' and Quality's settings replaced on the evening of the 6th: their own accounts begin again and their pages
    // draw none of it, and the shared account, whose one lot of cash bought them, sells them at the next open with the rest and keeps what
    // they made.
    [Fact]
    public async Task ATradeOfAReplacedSettingStaysInTheSharedAccountUntilItIsSoldAndItsMoneyAfter()
    {
        using var store = await SharedStore();

        AllBoughtOnTheFifth(store);
        await SharedNightWorked(store, OrderReadDay);
        SharedDayAt(store, OrderSecondDay, 49m);
        await SharedNightWorked(store, OrderSecondDay);

        var before = Assert.Single(await SharedPagesOn(store, OrderSecondDay, "paper/shared?universe=400"));

        ReplacedAtNine(store);
        SharedDayAt(store, OrderThirdDay, 51m);
        await ClosedOn(store, OrderThirdDay);
        await SharedNightWorked(store, OrderThirdDay);

        var pages = await SharedPagesOn(store, OrderThirdDay, "paper/shared?universe=400", "paper/closed?universe=400");
        var (counts, sold) = (SharedStrategiesOf(pages[0]), SharedLinesOf(pages[0], "sold"));

        Assert.Equal("all 16 11 4 1 0 11 0 -60.19", SharedStrategiesOf(before)[^1]);
        Assert.StartsWith("all 16 11 4 1 ", counts[^1], StringComparison.Ordinal);
        Assert.Contains(sold, line => line.StartsWith("DRIB ", StringComparison.Ordinal));
        Assert.Contains(sold, line => line.StartsWith("QUAB ", StringComparison.Ordinal));
        Assert.Contains("Sold because its version was replaced", InWords(pages[0]), StringComparison.Ordinal);
        Assert.DoesNotMatch("\\b(PULB|DRIB|QUAB)\\b", pages[1]);
        Assert.Empty(SiteSweep.SharedAdds(pages[0]));
    }

    // What the sweep holds the page to: the page drawn from the store passes, and each figure changed by hand is said.
    [Fact]
    public async Task TheSweepSaysWhichFigureOfASharedAccountsPageDoesNotAddUp()
    {
        using var store = await SharedStore();

        AllBoughtOnTheFifth(store);
        await SharedNightWorked(store, OrderReadDay);
        await TwoDaysOn(store);

        var page = Assert.Single(await SharedPagesOn(store, OrderThirdDay, "paper/shared?universe=400"));

        Assert.True(SiteSweep.IsSharedPage(page));
        Assert.Empty(SiteSweep.SharedAdds(page));

        void Says(string from, string to, string said)
        {
            Assert.Contains(from, page, StringComparison.Ordinal);
            Assert.Contains(SiteSweep.SharedAdds(page.Replace(from, to, StringComparison.Ordinal)), fault => fault.Contains(said, StringComparison.Ordinal));
        }

        Says("data-shared-now=\"99359.98\"", "data-shared-now=\"99459.98\"", "what it started with and its trades come to");
        Says("data-shared-cash=\"6136.98\"", "data-shared-cash=\"6036.98\"", "its stocks and its cash come to");
        Says("data-shared-against=\"-1640.02\"", "data-shared-against=\"-640.02\"", "against the fund");
        Says("data-shared-counts=\"3 1 1 1 0 1 0\"", "data-shared-counts=\"4 1 1 1 0 1 0\"", "Breakout: 4 orders reached their price, and 3 are said to be bought or passed over");
        Says("data-shared-counts=\"11 7 4 0 1 6 0\"", "data-shared-counts=\"11 7 4 0 2 6 0\"", "Bounce in an uptrend: it bought 7, and 8 are said to be sold or held");
        Says("data-shared-counts=\"18 12 5 1 1 11 0\"", "data-shared-counts=\"19 12 5 1 1 11 1\"", "the strategies' rows add to 18 where their total says 19");
        Says("data-shared-made=\"-663.42\"", "data-shared-made=\"-563.42\"", "by their rows");
        Says("data-shared-list=\"cash\" data-count=\"5\"", "data-shared-list=\"cash\" data-count=\"4\"", "passed over for want of cash counts 4, and its strategies' rows 5");
        Says("data-shared-list=\"held\" data-count=\"1\"", "data-shared-list=\"held\" data-count=\"2\"", "passed over as held already counts 2, and its strategies' rows 1");
        Says("data-shared-finished=\"1\"", "data-shared-finished=\"2\"", "it lists 2 finished trades, and its strategies' rows count 1 sold");
        Says("data-shared-row=\"held\"", "data-shared-row=\"gone\"", "it draws 0 held rows of 1");
        Says("data-shared-row=\"open\" data-shared-family=\"breakout\"", "data-shared-row=\"open\" data-shared-family=\"drift\"", "Breakout: it says 1 still held, and 0 lines are drawn");
        Says("data-shared-worth=\"9898.00\"", "data-shared-worth=\"9998.00\"", "by their lines, and it says");
        Says("data-shared-result=\"42.10\"", "data-shared-result=\"142.10\"", "the trades it holds made");
    }

    // The whole check of the page, beside its index's card on Accounts of the same night: the two say one thing, and a card that says
    // another is named.
    [Fact]
    public async Task TheSweepHoldsTheSharedAccountsPageToItsCardOnAccounts()
    {
        static SiteSweep.Drawn Sent(string address, string html, string index = "S&P 400") => new(address, index, string.Empty, 200, html, TimeSpan.FromMilliseconds(10), true);

        var shared = SharedOf(SharedPaper.Opens.AddDays(8), (SetupFamilies.Pullback, SharedTradeOf("AAA", 50m, 47m), 200));
        var page = new SinglePageApp().SharedRegion(new MarkRenderer(), shared, shared.Night, Universes.Mid, 100_000m, new());
        var card = MarkRenderer.SharedOnAccounts(shared, "S&P 400", SinglePageApp.SharedRoute);

        async Task<(string[] Found, int Made)> Swept(string html, params SiteSweep.Drawn[] others)
        {
            var (found, made) = await SiteSweep.CheckAsync(Sent(SinglePageApp.SharedRoute, html), others.ToDictionary(one => one.Address, StringComparer.Ordinal), _ => Task.FromResult<OrderStatusBook?>(null), away: false);

            return ([.. found.Where(one => one.Kind == SiteSweepResult.Money).Select(one => one.Words)], made);
        }

        var apart = card.Replace("held 1 at", "held 2 at", StringComparison.Ordinal);
        var alike = await Swept(page, Sent(SinglePageApp.PaperAccountsRoute, card));

        Assert.NotEqual(card, apart);
        Assert.Empty(alike.Found);
        Assert.Equal(2, alike.Made - (await Swept(page.Replace("<section class=\"shared-account\"", "<section class=\"another\"", StringComparison.Ordinal))).Made);
        Assert.StartsWith("it says now ", Assert.Single((await Swept(page, Sent(SinglePageApp.PaperAccountsRoute, apart))).Found), StringComparison.Ordinal);
        Assert.Empty((await Swept(page, Sent(SinglePageApp.PaperAccountsRoute, apart, "S&P 600"))).Found);
    }

    static PaperTrade SharedTradeOf(string ticker, decimal buy, decimal? stop, DateOnly? ended = null, decimal? sale = null) =>
        new(ticker, new(2027, 1, 5), buy, stop, ended, sale, 0m, 1, Listed: SharedPaper.Opens);

    // An account holding the trades given, each marked at what it paid, with the rest of its $100,000 in cash.
    static SharedPaper SharedOf(DateOnly night, params (string Family, PaperTrade Trade, long Shares)[] trades)
    {
        SharedTrade[] taken = [.. trades.Select(one => new SharedTrade(one.Family, PaperStatement.Stated(new PaperTaken(one.Trade, one.Shares, null), night, on => on <= night, (_, _) => one.Trade.Buy))
        {
            Why = one.Trade.Ended is null ? null : OrderChanges.SoldWhy(one.Trade, one.Trade.BookHoldings is not null),
        })];
        var (paid, worth) = (taken.Sum(one => one.Stated.Cost), taken.Sum(one => one.Stated.Worth));
        var held = taken.Where(one => one.Stated.Open).Sum(one => one.Stated.Worth);
        var back = taken.Sum(one => one.Stated.Paid + one.Stated.Dividends);

        return new SharedPaper("MID", night, new PaperStatement(100_000m, 100_000m - paid + worth + back, 100_000m - paid + worth - held + back, [.. taken.Select(one => one.Stated)], 0.0), taken, []);
    }

    // Why each trade sold: the price its close was read against and when it sold, a book that sells at that close said so and Fundamentals
    // at the next open.
    [Fact]
    public void AFinishedTradeOfTheSharedAccountSaysWhyItSoldAndWhen()
    {
        var (fired, sold) = (new DateOnly(2027, 1, 12), new DateOnly(2027, 1, 13));

        static string Why(string family, PaperTrade trade)
        {
            var said = Assert.Single(SharedWhysOf(MarkRenderer.SharedFinished(SharedOf(new(2027, 1, 20), (family, trade, 100)), 1, _ => string.Empty)));

            return said[..said.IndexOf(" Bought 5 Jan", StringComparison.Ordinal)];
        }

        PaperTrade Plan(string ended, decimal sale) => SharedTradeOf("AAA", 50m, 47m, sold, sale) with { FiredOn = fired, EndedBy = ended, Target = 56m };
        PaperTrade Book(string outcome, decimal sale, bool atTheNextOpen = false) =>
            SharedTradeOf("AAA", 100m, null, atTheNextOpen ? sold : fired, sale) with { BookHoldings = 22, ExitStop = 92.50m, Target = 112m, Outcome = outcome, AtTheNextOpen = atTheNextOpen, FiredOn = atTheNextOpen ? fired : null };

        Assert.Equal("Closed under its stop of $47.00, sold at the next open", Why(SetupFamilies.Pullback, Plan(EquityBrief.Core.Loop.PlanPoints.Stopped, 46.10m)));
        Assert.Equal("Closed under its stop, which had risen to $52.10, sold at the next open", Why(BreakoutRule.Name, Plan(EquityBrief.Core.Loop.PlanPoints.Trailed, 51.90m) with { GaveUpAt = 52.10m }));
        Assert.Equal("Closed at or above its take-profit of $56.00, sold at the next open", Why(DriftRule.Name, Plan(EquityBrief.Core.Loop.PlanPoints.Reached, 55.80m)));
        Assert.Equal("Reached its time limit, sold at the next open", Why(SetupFamilies.Pullback, Plan(EquityBrief.Core.Loop.PlanPoints.Timed, 51m)));
        Assert.Equal("Sold because its version was replaced", Why(DriftRule.Name, Plan(string.Empty, 51m) with { EndedBy = null, Outcome = ReplacedTrades.Closed }));

        Assert.Equal("Closed under its stop of $92.50, sold at that close", Why(QualityRule.Name, Book(RuleWording.TakeProfit.UnderItsStop, 91m)));
        Assert.Equal("Closed at or above its take-profit of $112.00, sold at that close", Why(HeavyweightRule.Name, Book(RuleWording.TakeProfit.TookProfit, 113m)));
        Assert.Equal("It no longer qualified, sold at that close", Why(QualityRule.Name, Book(RuleWording.QualityFamily.NoLongerQualifies, 101m)));
        Assert.Equal("It was no longer the leader, sold at that close", Why(HeavyweightRule.Name, Book(RuleWording.IndexFamilies.NoLongerTheLeader, 101m)));
        Assert.Equal("Closed under its 200-day average, sold at that close", Why(HeavyweightRule.Name, Book(RuleWording.QualityFamily.UnderItsAverage, 101m)));
        Assert.Equal("It left the index, sold at that close", Why(QualityRule.Name, Book(RuleWording.IndexFamilies.LeftTheIndex, 101m)));

        Assert.Equal("Closed under its stop of $92.50, sold at the next open", Why(ImprovingRule.Name, Book(RuleWording.TakeProfit.UnderItsStop, 93m, atTheNextOpen: true)));
        Assert.Equal("Closed at or above its take-profit of $112.00, sold at the next open", Why(ImprovingRule.Name, Book(RuleWording.TakeProfit.TookProfit, 111m, atTheNextOpen: true)));
        Assert.Equal("Its score fell, sold at the next open", Why(ImprovingRule.Name, Book(ImprovingRule.ScoreFell, 101m, atTheNextOpen: true)));
        Assert.Equal("Reached its time limit, sold at the next open", Why(ImprovingRule.Name, Book(ImprovingRule.TimeLimit, 101m, atTheNextOpen: true)));
    }

    // The sentences around the money, over accounts made up for each: how long it has run beside the 26 weeks a verdict needs, a fund not
    // read, an account back where it began, an order too small to buy a share of, and what a line says of a trade past its buy.
    [Fact]
    public void TheSharedAccountsPageSaysHowLongItHasRunAndWhatItCannotSay()
    {
        var opens = SharedPaper.Opens;
        var held = (SetupFamilies.Pullback, SharedTradeOf("AAA", 50m, 47m), 200L);

        string Judged(int days) => InWords(MarkRenderer.SharedVerdict(SharedOf(opens.AddDays(days), held)));

        Assert.EndsWith("Too early to judge: it has run less than a week of the 26 a verdict needs.", Judged(6), StringComparison.Ordinal);
        Assert.EndsWith("Too early to judge: it has run 1 week of the 26 a verdict needs.", Judged(7), StringComparison.Ordinal);
        Assert.EndsWith("Too early to judge: it has run 25 weeks of the 26 a verdict needs.", Judged(181), StringComparison.Ordinal);
        Assert.EndsWith("It has run 26 weeks, and a verdict needs 26. It is one account over one stretch of time, so part of the gap can still be luck.", Judged(182), StringComparison.Ordinal);
        Assert.StartsWith("It is where it started on 4 Jan That is 0.0% on the $100,000 it started with", Judged(7), StringComparison.Ordinal);

        var unread = SharedOf(opens.AddDays(8), held);

        Assert.EndsWith("The fund's close, IJH, is not read yet, so the two can't be compared tonight.", InWords(MarkRenderer.SharedVerdict(unread with { Statement = unread.Statement with { Fund = null } })), StringComparison.Ordinal);

        // Nothing bought a week on.
        var empty = SharedOf(opens.AddDays(7));

        Assert.StartsWith("It has bought nothing yet It opened on 4 Jan with $100,000. It takes the orders placed from that night on, and none has bought yet. It does not take over what the six accounts already hold.", InWords(MarkRenderer.SharedVerdict(empty)), StringComparison.Ordinal);
        Assert.Equal("No order has reached its price yet.", InWords(MarkRenderer.SharedStrategies(empty)));
        Assert.Contains("It has bought nothing yet, and no order waits for its price.", InWords(MarkRenderer.SharedOnAccounts(empty, "S&P 400", "#")), StringComparison.Ordinal);

        // An order whose size is under one share.
        var small = SharedOf(opens.AddDays(8), held) with { Passed = [new SharedPass(BreakoutRule.Name, SharedTradeOf("BIG", 20_000m, 18_000m), PaperAccount.NotSized, 0m, 90_000m)] };

        Assert.Contains("1 order was passed over because its size came to less than one share.", InWords(MarkRenderer.SharedStrategies(small)), StringComparison.Ordinal);
        Assert.Contains("Its size came to less than one share: BIG on 5 Jan.", InWords(MarkRenderer.SharedPassed(small, 1, 1, _ => string.Empty, _ => string.Empty)), StringComparison.Ordinal);

        // A trade whose stop has risen past its buy, and one that sold half at its take-profit.
        var past = SharedOf(opens.AddDays(8), (BreakoutRule.Name, SharedTradeOf("UPP", 50m, 47m) with { StandsAt = 53m, Trail = 3m }, 200), (DriftRule.Name, SharedTradeOf("HAF", 50m, 50m) with { HalfSoldOn = new(2027, 1, 11), HalfSale = 56m, Target = 56m, FirstStop = 47m }, 200));
        var lines = SharedLinesOf(MarkRenderer.SharedOpen(past), "open");

        Assert.Contains("a sale at its stop would still make $600", Assert.Single(lines, line => line.StartsWith("UPP ", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Contains("100 sold on 11 Jan at $56.00, 100 left", Assert.Single(lines, line => line.StartsWith("HAF ", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Contains("Gain or loss also counts $5,600 these trades have already paid into its cash, from parts sold and from dividends.", InWords(MarkRenderer.SharedOpen(past)), StringComparison.Ordinal);
    }

    // How long each holding with no time limit of its own is held: Sector heavyweights by what its rule on the index sells on, Quality to
    // the reshuffle, and Fundamentals by the days its setting states, or by its days alone where that is not read.
    [Fact]
    public void AHoldingOfTheSharedAccountSaysWhatItIsHeldTo()
    {
        static string Held(string family, Func<SharedPaper, SharedPaper>? with = null)
        {
            var shared = SharedOf(SharedPaper.Opens.AddDays(8), (family, SharedTradeOf("AAA", 100m, 90m) with { BookHoldings = 22 }, 45));

            return Assert.Single(SharedLinesOf(MarkRenderer.SharedOpen((with ?? (one => one))(shared)), "open")).Split(", ")[2];
        }

        Assert.Equal("held until it closes under its 200-day average", Held(HeavyweightRule.Name, one => one with { HeavyweightSales = new(AtTheReshuffle: false, UnderItsAverage: true) }));
        Assert.Equal("held until a monthly reshuffle drops it or it closes under its 200-day average", Held(HeavyweightRule.Name, one => one with { HeavyweightSales = new(UnderItsAverage: true) }));
        Assert.Equal("held to the next monthly reshuffle", Held(HeavyweightRule.Name));
        Assert.Equal("held to the next monthly reshuffle", Held(QualityRule.Name, one => one with { HeavyweightSales = new(AtTheReshuffle: false, UnderItsAverage: true), FundamentalsDays = 63 }));
        Assert.Equal("day 6 of 63", Held(ImprovingRule.Name, one => one with { FundamentalsDays = 63 }));
        Assert.Equal("day 6", Held(ImprovingRule.Name));
    }

    // What the 200 runs of the test over past prices came to on each index, to the cent, read off the results it kept: the middle, the
    // lowest and the highest beside the fund, which each page says as they are and never one run alone.
    [Fact]
    public void EachIndexStatesTheMiddleAndTheEndsOfItsOwnRunsAndThatTheyAreNoProof()
    {
        Assert.Equal(
            [
                ("GSPC", 200, 196_014.23m, 133_873.67m, 279_418.31m, 331_214.82m),
                ("MID", 200, 281_707.20m, 170_251.62m, 437_388.28m, 242_879.62m),
                ("SML", 200, 325_411.76m, 207_671.03m, 534_030.72m, 218_463.51m),
            ],
            SharedPaper.Past.Select(past => (past.Index, past.Runs.Count, past.Runs.Middle, past.Runs.Low, past.Runs.High, past.Fund)));

        static string Notice(string index) => InWords(MarkRenderer.SharedPastNotice(index));

        Assert.Contains("In a test over past prices, from January 2019 to 29 December 2026, an account like this one was run 200 times, each time with the cash handed out in a different random order. The middle run turned $100,000 into $281,707 . The lowest came to $170,252 and the highest to $437,388. The fund, IJH, turned it into $242,880 .", Notice("MID"), StringComparison.Ordinal);
        Assert.Contains("The middle run turned $100,000 into $325,412 . The lowest came to $207,671 and the highest to $534,031. The fund, IJR, turned it into $218,464 .", Notice("SML"), StringComparison.Ordinal);
        Assert.All(new[] { "MID", "SML" }, index => Assert.Contains("The strategies' picks were chosen using these same years, so this past result is not proof.", Notice(index), StringComparison.Ordinal));
        Assert.All(new[] { "MID", "SML" }, index => Assert.Contains("Those runs did not test giving the cash to the stock that rose most over 6 months first, as this account does.", Notice(index), StringComparison.Ordinal));
        Assert.Contains("one on the S&P 500 was run 200 times. The middle run turned $100,000 into $196,014, the lowest into $133,874 and the highest into $279,418. The fund, SPY, turned it into $331,215.", InWords(MarkRenderer.SharedNone("GSPC", "S&P 500")), StringComparison.Ordinal);
    }

    // Before the night it opens, its page and its card say when it does, and its page how it works; the S&P 500 runs none at any time.
    [Fact]
    public void BeforeItOpensTheSharedAccountSaysWhenItDoes()
    {
        var before = new DateOnly(2027, 1, 1);

        Assert.False(SharedPaper.OpenOn("MID", before));
        Assert.True(SharedPaper.OpenOn("MID", SharedPaper.Opens));
        Assert.True(SharedPaper.OpenOn("SML", SharedPaper.Opens));
        Assert.False(SharedPaper.OpenOn("GSPC", SharedPaper.Opens.AddYears(1)));

        var page = InWords(new SinglePageApp().SharedRegion(new MarkRenderer(), null, before, Universes.Mid, 100_000m, new()));

        Assert.Contains("Not open yet It opens on the night of Mon 4 Jan with $100,000, and takes the orders the six strategies place from that night on.", page, StringComparison.Ordinal);
        Assert.Contains("The same orders, one lot of cash", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Is it making money?", page, StringComparison.Ordinal);

        // Its card on Accounts says the same before it opens, on an index it will run on and on the one it will not.
        Assert.Contains("Not open yet", InWords(SinglePageApp.SharedCard(null, before, Universes.Mid, 100_000m)), StringComparison.Ordinal);
        Assert.Contains("None on the S&P 500", InWords(SinglePageApp.SharedCard(null, before, Universes.Large, 100_000m)), StringComparison.Ordinal);

        var none = InWords(new SinglePageApp().SharedRegion(new MarkRenderer(), null, SharedPaper.Opens, Universes.Large, 100_000m, new()));

        Assert.Contains("None on the S&P 500 The shared account runs on the S&P 400 and the S&P 600 only.", none, StringComparison.Ordinal);
        Assert.DoesNotContain("How it works", none, StringComparison.Ordinal);
    }
}
