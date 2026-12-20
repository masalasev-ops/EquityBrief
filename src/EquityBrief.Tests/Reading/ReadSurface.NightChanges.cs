using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Reading;

// What changed between two nights, each group's lines and the day's money worked by hand over two constructed nights.
public partial class ReadSurface
{
    static readonly DateOnly NightOfBefore = new(2026, 12, 14);

    static readonly DateOnly LaterNight = new(2026, 12, 15);

    static OrderStatus Order(string ticker, string kind, DateOnly? listed = null, string? family = "pullback", string? who = null) =>
        new("GSPC", who ?? SetupNames.WhoOf(family ?? "pullback", "S&P 500"), ticker, listed ?? new(2026, 12, 10), kind) { Family = who is null ? family : null };

    // The earlier night: A, B, W, X, Y and Z wait; H, R, T and S are held; G ended unfilled; P was sold.
    static OrderStatus[] EarlierStates() =>
    [
        Order("A", OrderStatus.Waiting) with { Price = 50m, Shares = 20 },
        Order("B", OrderStatus.Waiting) with { Price = 40m, Shares = 10 },
        Order("W", OrderStatus.Waiting) with { Price = 30m, Shares = 5 },
        Order("X", OrderStatus.Waiting) with { Price = 60m, Shares = 8 },
        Order("Y", OrderStatus.Waiting) with { Price = 70m, Shares = 7 },
        Order("Z", OrderStatus.Waiting) with { Price = 80m, Shares = 6 },
        Order("H", OrderStatus.Bought, new(2026, 12, 1)) with { BoughtOn = new(2026, 12, 2), On = new(2026, 12, 2), Paid = 100m, Shares = 10, Stop = 90m, TakeProfit = 130m },
        Order("R", OrderStatus.Bought, new(2026, 12, 1), "breakout") with { BoughtOn = new(2026, 12, 2), On = new(2026, 12, 2), Paid = 100m, Shares = 10, Stop = 95m, TakeProfit = 130m },
        Order("T", OrderStatus.Bought, new(2026, 12, 1), "breakout") with { BoughtOn = new(2026, 12, 2), On = new(2026, 12, 2), Paid = 100m, Shares = 10, Stop = 90m },
        Order("S", OrderStatus.Bought, new(2026, 12, 1)) with { BoughtOn = new(2026, 12, 2), On = new(2026, 12, 2), Paid = 200m, Shares = 4, Stop = 180m, TakeProfit = 240m },
        Order("G", OrderStatus.Expired, new(2026, 11, 25)) with { Price = 20m, On = new(2026, 12, 14) },
        Order("P", OrderStatus.Sold, new(2026, 11, 25)) with { BoughtOn = new(2026, 11, 27), Paid = 10m, Shares = 50, On = new(2026, 12, 11), SoldAt = 12m, Reason = "its take-profit", Stop = 9m },
    ];

    // The later night: A filled; B filled and sold the same day; X could not be paid for, Y expired and Z was cancelled by a
    // revision; H stands; R's stop rose over its buy and T's to under it; S sold on its stop; N is a new order, M was ordered and
    // refused on the same night; G and P stand as they stood.
    static OrderStatus[] LaterStates() =>
    [
        Order("A", OrderStatus.Bought) with { BoughtOn = LaterNight, On = LaterNight, Paid = 49.5m, Shares = 20, Stop = 45m, TakeProfit = 60m },
        Order("B", OrderStatus.Sold) with { BoughtOn = LaterNight, Paid = 40m, Shares = 10, On = LaterNight, SoldAt = 44m, Reason = "its take-profit", Stop = 38m },
        Order("W", OrderStatus.Waiting) with { Price = 30m, Shares = 5 },
        Order("X", OrderStatus.NotBought) with { On = LaterNight, Reason = OrderStatuses.NoFreeCash },
        Order("Y", OrderStatus.Expired) with { On = LaterNight },
        Order("Z", OrderStatus.Cancelled) with { On = LaterNight },
        Order("H", OrderStatus.Bought, new(2026, 12, 1)) with { BoughtOn = new(2026, 12, 2), On = new(2026, 12, 2), Paid = 100m, Shares = 10, Stop = 90m, TakeProfit = 130m },
        Order("R", OrderStatus.Bought, new(2026, 12, 1), "breakout") with { BoughtOn = new(2026, 12, 2), On = new(2026, 12, 2), Paid = 100m, Shares = 10, Stop = 103m, TakeProfit = 130m },
        Order("T", OrderStatus.Bought, new(2026, 12, 1), "breakout") with { BoughtOn = new(2026, 12, 2), On = new(2026, 12, 2), Paid = 100m, Shares = 10, Stop = 94m },
        Order("S", OrderStatus.Sold, new(2026, 12, 1)) with { BoughtOn = new(2026, 12, 2), Paid = 200m, Shares = 4, On = LaterNight, SoldAt = 170m, Reason = "its stop", Stop = 180m, TakeProfit = 240m, Money = "4 shares, -$120.00" },
        Order("N", OrderStatus.Waiting, LaterNight) with { Price = 25m, Shares = 12, Stop = 22m, TakeProfit = 31m, LastDay = new(2026, 12, 30) },
        Order("M", OrderStatus.NotBought, LaterNight) with { On = LaterNight, Reason = "its stop sits under half a typical day below its buy" },
        Order("G", OrderStatus.Expired, new(2026, 11, 25)) with { Price = 20m, On = new(2026, 12, 14) },
        Order("P", OrderStatus.Sold, new(2026, 11, 25)) with { BoughtOn = new(2026, 11, 27), Paid = 10m, Shares = 50, On = new(2026, 12, 11), SoldAt = 12m, Reason = "its take-profit", Stop = 9m },
    ];

    // see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
    [Fact]
    public void WhatChangedBetweenTwoNightsIsEachThingAnAccountDidAndNothingThatStood()
    {
        var changes = NightChanges.Between(EarlierStates(), LaterStates(), NightOfBefore);

        Assert.Equal(
            ["bought A", "bought B", "sold B", "sold S", "placed N", "ended X", "ended Y", "ended Z", "ended M", "stops R", "stops T"],
            changes.Select(change => change.Kind + " " + change.State.Ticker));

        // R's stop of $103 stands $3 over its buy across 10 shares, and T's of $94 stands $6 under.
        Assert.Equal([30m, -60m], changes.Where(change => change.Kind == NightChanges.Stops).Select(change => change.HeldOverBuy!.Value));

        // The same night against itself changes nothing, and a trade the earlier night had not written that was bought before it
        // is no buy of this night's.
        Assert.Empty(NightChanges.Between(LaterStates(), LaterStates(), NightOfBefore));
        Assert.Empty(NightChanges.Between([], [Order("H", OrderStatus.Bought, new(2026, 12, 1)) with { BoughtOn = new(2026, 12, 2), Paid = 100m, Shares = 10, Stop = 90m }], NightOfBefore));
    }

    // The day's money: three trades marked between two closes, one sold on the day, one bought on it, one sold in part before it.
    // A, 20 shares bought at $49.50 on the day and closing at $51, makes 20 x 1.50 = $30, less half its $0.20 round trip, $2: +$28.
    // S, 4 shares held from $200 that closed at $190 the day before and sold at $170, lost 4 x 20 = $80 on the day, and half its
    // $0.50 round trip, $1: -$81. H, 10 shares whose half had sold, holds 5, which rose from $104 to $110: +$30. P had sold
    // before the day and moves nothing. Closed -$81, open +$58.
    [Fact]
    public void TheDaysMoneyIsWhatEachTradeMovedByBetweenTheTwoCloses()
    {
        PaperTrade[] trades =
        [
            new("A", LaterNight, 49.5m, 45m, null, null, 0.20m, 1),
            new("S", new(2026, 12, 2), 200m, 180m, LaterNight, 170m, 0.50m, 1),
            new("H", new(2026, 12, 2), 100m, 90m, null, null, 0m, 1) { HalfSoldOn = new(2026, 12, 10), HalfSale = 108m },
            new("P", new(2026, 11, 27), 10m, 9m, new(2026, 12, 11), 12m, 0m, 1),
        ];
        long[] shares = [20, 4, 10, 50];
        var walk = new PaperWalk([], [.. trades.Zip(shares, (trade, held) => new PaperTaken(trade, held, null)), new PaperTaken(trades[0] with { Ticker = "Q" }, 0, "no free cash in the account")], 4, 1, 0, null, null, null, null, null, []);
        var closes = new Dictionary<(string, DateOnly), decimal>
        {
            [("A", NightOfBefore)] = 48m, [("A", LaterNight)] = 51m,
            [("S", NightOfBefore)] = 190m, [("S", LaterNight)] = 172m,
            [("H", NightOfBefore)] = 104m, [("H", LaterNight)] = 110m,
            [("P", NightOfBefore)] = 13m, [("P", LaterNight)] = 14m,
        };

        Assert.Equal((-81m, 58m), NightChanges.Day([walk], (ticker, day) => closes.TryGetValue((ticker, day), out var close) ? close : null, NightOfBefore, LaterNight));
    }

    // The same trades walked as an account and read off its own worth on the two nights: the day's money is what the worth moved by,
    // a second buy of a stock the account held left out of both.
    [Fact]
    public void TheDaysMoneyIsWhatTheAccountsOwnWorthMovedBy()
    {
        DateOnly[] sessions = [new(2026, 12, 9), new(2026, 12, 10), new(2026, 12, 11), NightOfBefore, LaterNight];
        PaperTrade[] trades =
        [
            new("S", sessions[0], 200m, 180m, LaterNight, 170m, 0.50m, 1) { Listed = new(2026, 12, 8) },
            new("H", sessions[0], 100m, 90m, null, null, 0.30m, 2) { Listed = new(2026, 12, 8), HalfSoldOn = sessions[2], HalfSale = 108m },
            new("T", sessions[1], 50m, 45m, null, null, 0.10m, 1) { Listed = new(2026, 12, 8) },
            new("T", sessions[2], 52m, 46m, null, null, 0.10m, 1) { Listed = new(2026, 12, 9) },
            new("A", LaterNight, 49.5m, 45m, null, null, 0.20m, 1) { Listed = NightOfBefore },
        ];
        decimal? Close(string ticker, DateOnly day) => Array.IndexOf(sessions, day) is >= 0 and var at
            ? ticker switch { "S" => 200m - (6m * at), "H" => 100m + (2.5m * at), "T" => 50m + (1.5m * at), _ => 48m + at }
            : null;

        var walk = PaperAccount.Walk(AccountSettings.Example, trades, sessions, Close, leaveOutHeldTwice: true);
        var (closed, open) = NightChanges.Day([walk], Close, NightOfBefore, LaterNight);

        Assert.Equal(["S", "H", "T", "A"], walk.Trades.Where(one => one is { Skipped: null, LeftOut: false }).Select(one => one.Trade.Ticker));
        Assert.Contains(walk.Trades, one => one is { LeftOut: true, Trade.Ticker: "T" });
        Assert.Equal(walk.Values.Single(one => one.Session == LaterNight).Value - walk.Values.Single(one => one.Session == NightOfBefore).Value, closed + open, 6);
        Assert.True(closed < 0m && open > 0m);
    }

    // The picker's accounts that placed one order at one price are a line once with the others named, one at another stop a line of
    // its own, and two rules' orders on one stock two lines. The operator's own trades come from the index asked for, one filled
    // after the night left out and one ended since still held on it.
    [Fact]
    public void AnOrderSeveralOfThePickersAccountsPlacedAlikeIsOneLineAndYourOwnTradesAreTheIndexs()
    {
        static NightChange Placed(string who, string? family, decimal stop) =>
            new(NightChanges.Placed, Order("N", OrderStatus.Waiting, LaterNight, family, who) with { Family = family, Price = 25m, Shares = 12, Stop = stop }, null);

        NightChange[] changes =
        [
            Placed("the AI stock picker on the S&P 500", null, 22m),
            Placed("the AI stock picker on the S&P 500, the record", null, 22m),
            Placed("the AI stock picker on the S&P 500, a fixed five", null, 21m),
            Placed("Pullback on the S&P 500", "pullback", 22m),
            Placed("Breakout on the S&P 500", "breakout", 22m),
        ];

        var lines = NightChangesScreen.Lines(changes, state => NightChangesScreen.Named(state.Who, "S&P 500"), new Dictionary<string, string?> { ["N"] = "Northwind" });

        Assert.Equal(["The AI stock picker", "The AI stock picker, a fixed five", "Pullback", "Breakout"], lines.Select(line => line.Account));
        Assert.Equal([["The AI stock picker, the record"], [], [], []], lines.Select(line => line.Also.ToArray()));
        Assert.Equal([OrderStatuses.Key("the AI stock picker on the S&P 500, the record", "N", LaterNight)], lines[0].AlsoKeys);
        Assert.All(lines, line => Assert.Equal("Northwind", line.Company));

        static TakenTradeRow Taken(string ticker, string index, DateOnly filled, DateOnly? ended = null) =>
            new(ticker, "2026-12-10T14:00:00Z", index, "pullback", new(2026, 12, 9), null, 50m, filled, false, true, 45m, 60m, null, null, ended is null ? null : 55m, ended, null);

        var yours = NightChangesScreen.Yours(
            [Taken("AA", "GSPC", LaterNight), Taken("BB", "MID", LaterNight), Taken("CC", "GSPC", LaterNight.AddDays(1)), Taken("DD", "GSPC", NightOfBefore, LaterNight), Taken("EE", "GSPC", NightOfBefore, LaterNight.AddDays(1))],
            "GSPC",
            LaterNight);

        Assert.Equal([("AA", OrderStatus.Bought), ("DD", OrderStatus.Sold), ("EE", OrderStatus.Bought)], yours.Select(state => (state.Ticker, state.Kind)));
        Assert.Equal((55m, LaterNight), (yours[1].SoldAt, yours[1].On));
        Assert.Equal((null, LaterNight.AddDays(-1)), (yours[2].SoldAt, yours[2].On));
    }

    static NightChangesView ChangesView(IReadOnlyList<NightChange> changes, (decimal, decimal)? day) =>
        new("GSPC", LaterNight, NightOfBefore, [.. changes.Select(change => new NightChangeLine(change, "Bounce in an uptrend", change.State.Ticker + " Inc", []))], day, -0.004);

    [Fact]
    public void TheCardCountsEachKindFoldsPastTenAndSaysWhenNothingChanged()
    {
        var marks = new MarkRenderer();
        var card = WebUtility.HtmlDecode(marks.NightChangesCard(ChangesView(NightChanges.Between(EarlierStates(), LaterStates(), NightOfBefore), (-81m, 58m))));

        Assert.Contains("<h2>What changed since Mon 14 Dec</h2>", card, StringComparison.Ordinal);
        Assert.Equal(
            ["Everything 11", "Bought 2", "Sold 2", "New orders 1", "Orders ended 4", "Stops raised 2"],
            Regex.Matches(card, "data-nc-choice=\"[a-z]*\"[^>]*>([^<]+)</button>").Select(found => found.Groups[1].Value));
        Assert.Equal(11, Regex.Matches(card, "<div class=\"nc-line\"").Count);
        Assert.Contains("data-closed=\"-81.00\" data-open=\"58.00\"", card, StringComparison.Ordinal);
        Assert.Contains("trades sold in the rules' and the picker's accounts: <b><span class=\"loss\">-$81</span></b></span>", card, StringComparison.Ordinal);
        Assert.Contains("together <b><span class=\"loss\">-$23</span></b>", card, StringComparison.Ordinal);
        Assert.Contains("the index, same day <b><span class=\"loss\">-0.4%</span></b>", card, StringComparison.Ordinal);
        Assert.Contains("Its stop rose from $95.00 to $103.00", card, StringComparison.Ordinal);

        // S lost $120 in its account, 15% in price and $1.50 for each dollar of its plan's $20 risk; B, with no money stored, says
        // its move alone. One made money and one lost it.
        Assert.Contains("<div class=\"nc-figure\"><span class=\"loss\">-$120.00</span><small>-15.0% in price \u00b7 -$1.50 per $1 risked</small></div>", card, StringComparison.Ordinal);
        Assert.Contains("<div class=\"nc-figure\"><span class=\"gain\">+10.0%</span><small>+10.0% in price \u00b7 +$2.00 per $1 risked</small></div>", card, StringComparison.Ordinal);
        Assert.Contains("<small class=\"nc-tally\">1 gain, 1 loss</small>", card, StringComparison.Ordinal);
        Assert.Contains(
            "<small class=\"nc-tally\">0 gains, 1 loss</small>",
            marks.NightChangesCard(ChangesView([.. NightChanges.Between(EarlierStates(), LaterStates(), NightOfBefore).Where(change => change.State.Ticker == "S")], null)),
            StringComparison.Ordinal);
        Assert.Equal("AI picker version 1 (paper only)", StrategyNames.Read(NightChangesScreen.Named("revision 1 of the AI stock picker (paper only) on the S&P 500", "S&P 500")));
        Assert.Contains("locked in above its buy", card, StringComparison.Ordinal);
        Assert.Contains("still below its buy", card, StringComparison.Ordinal);
        Assert.Contains("Buys at $25.00, last day 30 Dec", card, StringComparison.Ordinal);
        Assert.DoesNotContain("<details", card, StringComparison.Ordinal);

        // Twelve new orders: ten drawn and two in the fold, and the kinds with none say so.
        var many = Enumerable.Range(1, 12).Select(at => Order("N" + at, OrderStatus.Waiting, LaterNight) with { Price = 10m, Shares = 1 }).ToArray();
        var folded = marks.NightChangesCard(ChangesView(NightChanges.Between([], many, NightOfBefore), null));
        var fold = Regex.Match(folded, "<details class=\"nc-more\"><summary>and 2 more</summary>(.*?)</details>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Equal(2, Regex.Matches(fold, "<div class=\"nc-line\"").Count);
        Assert.Equal(12, Regex.Matches(folded, "<div class=\"nc-line\"").Count);
        Assert.Equal(4, Regex.Matches(folded, "<p class=\"degraded\">None.</p>").Count);
        Assert.DoesNotContain("nc-day", folded, StringComparison.Ordinal);

        // A night with nothing to report says so in one line with the open trades' move.
        var quiet = marks.NightChangesCard(ChangesView([], (0m, 1234m)));

        Assert.Contains("Nothing changed: no account bought or sold, no order was placed or ended, and no stop was raised.", quiet, StringComparison.Ordinal);
        Assert.Contains("+$1,234", quiet, StringComparison.Ordinal);
        Assert.DoesNotContain("nc-line", quiet, StringComparison.Ordinal);
    }

    // The day's line names whose sales it counts and how many beneath it leaves out: three on paper alone, one of three, the
    // operator's own, both, and none where a paper-only account sold beside a rule's.
    // see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
    [Fact]
    public void TheDaysLineSaysWhichSalesBeneathItItsFigureLeavesOut()
    {
        NightChangeLine Sale(string ticker, string who, params string[] also) =>
            new(new NightChange(NightChanges.Sold, Order(ticker, OrderStatus.Sold, who: who) with { BoughtOn = LaterNight, Paid = 40m, Shares = 10, On = LaterNight, SoldAt = 44m, Reason = "its take-profit", Stop = 38m }, null), who, null, also) { AlsoKeys = [.. also.Select(one => OrderStatuses.Key(one, ticker, LaterNight))] };

        string Line(decimal closed, params NightChangeLine[] sales)
        {
            var html = WebUtility.HtmlDecode(new MarkRenderer().NightChangesCard(new NightChangesView("GSPC", LaterNight, NightOfBefore, sales, (closed, 10m), null)));

            Assert.Empty(SiteSweep.Counted(html, "#/", new Dictionary<string, SiteSweep.Drawn>()));

            return Regex.Replace(WordsOf(Regex.Match(html, "<p class=\"nc-day\".*?</p>", RegexOptions.Singleline).Value), @"\s+", " ").Replace("( ", "(", StringComparison.Ordinal);
        }

        var (paper, rule, own) = (OrderChanges.VersionWho(1, "S&P 500"), SetupNames.WhoOf("breakout", "S&P 500"), MarkRenderer.YourOwnTrade);
        const string Opens = "trades sold in the rules' and the picker's accounts: ";

        Assert.Contains(Opens + "$0 (the 3 sales below were paper-only accounts, not counted) their open trades", Line(0m, Sale("AA", paper), Sale("BB", paper), Sale("CC", paper)), StringComparison.Ordinal);
        Assert.Contains(Opens + "+$40 (1 of the 3 sales below was a paper-only account's, not counted)", Line(40m, Sale("AA", rule), Sale("BB", paper), Sale("CC", rule)), StringComparison.Ordinal);
        Assert.Contains(Opens + "$0 (the 1 sale below was your own, not counted)", Line(0m, Sale("AA", own)), StringComparison.Ordinal);
        Assert.Contains(Opens + "$0 (the 2 sales below were paper-only accounts or your own, not counted)", Line(0m, Sale("AA", own), Sale("BB", paper)), StringComparison.Ordinal);
        Assert.Contains(Opens + "+$40 their open trades", Line(40m, Sale("AA", rule, paper)), StringComparison.Ordinal);
        Assert.Contains(Opens + "+$40 their open trades", Line(40m, Sale("AA", paper, rule)), StringComparison.Ordinal);
    }

    // Two nights' records on the S&P 400: on the first M1 waits to buy and M3 is held at a stop of $46; on the second M1 is bought at
    // $48, M3's stop stands at $47.50 and M2 is a new order.
    static void TwoNightsStored(TemporaryStore store)
    {
        void Night(string run, string day, string at, params string[] rows)
        {
            store.Execute(
                "INSERT INTO plan_state (run_id, session_date, account_size, risk_percent, position_cap, index_code, place, who, ticker, listed, kind, family, price, ranged, last_day, on_day, bought_on, paid, shares, sold_at, reason, raw_reason, untaken, bought_again, revision, replaced, close_stop, stop, take_profit, money, words, written_at) VALUES "
                + string.Join(", ", rows.Select(row => $"('{run}', '{day}', '{PlanStateSettings.Text(AccountSettings.Example.Size)}', '{PlanStateSettings.Text(AccountSettings.Example.RiskPercent)}', '{PlanStateSettings.Text(AccountSettings.Example.PositionCap)}', 'MID', {row}, '{at}')")) + ";");
            store.Execute($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('{run}', 'planted', '{at}', '{at}', 'ok', 1, 0, 0, '0', 'planted');");
        }

        var who = SetupNames.WhoOf("breakout", "S&P 400");
        string Waits(int place, string ticker, string listed, string price) =>
            $"{place}, '{who}', '{ticker}', '{listed}', 'waiting', 'breakout', '{price}', 0, '2026-10-16', NULL, NULL, NULL, 100, NULL, NULL, NULL, NULL, 0, NULL, 0, NULL, '46', '55', NULL, 'Waiting: buys at ${price}, last day 16 Oct'";
        string Holds(int place, string ticker, string listed, string on, string paid, string stop) =>
            $"{place}, '{who}', '{ticker}', '{listed}', 'bought', 'breakout', NULL, 0, NULL, '{on}', '{on}', '{paid}', 100, NULL, NULL, NULL, NULL, 0, NULL, 0, NULL, '{stop}', '55', NULL, 'Bought on {on} at ${paid}, 100 shares'";

        Night("states-first", IndexNight, "2099-01-01T00:00:00Z", Waits(0, "M1", IndexNight, "48.00"), Holds(1, "M3", "2026-09-28", "2026-09-29", "49.00", "46"));
        Night("states-second", StatesDay, "2099-01-02T00:00:00Z", Holds(0, "M1", IndexNight, StatesDay, "48.00", "46"), Holds(1, "M3", "2026-09-28", "2026-09-29", "49.00", "47.50"), Waits(2, "M2", StatesDay, "30.00"));
    }

    // Home draws the card off the two nights the store holds, and the sweep names a line no stored row holds and a buy left out.
    // see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
    [Fact]
    public async Task HomeDrawsWhatChangedAndTheSweepFindsALineNoStoredRowHolds()
    {
        using var store = SweptNight(TwoNightsStored);
        string? home = null;

        static string[] OfTheCard(SiteSweep.Sweep sweep) => [.. sweep.Findings.Where(finding => finding.Words.StartsWith("What changed ", StringComparison.Ordinal)).Select(finding => finding.Page + " " + finding.Words).Distinct()];

        var clean = await SweepAsync(store, (route, status, body) =>
        {
            home ??= route == "/screens/home?universe=400" ? body : null;

            return Task.FromResult((status, body));
        }, mainPages: true);

        Assert.NotNull(home);
        Assert.Equal(["bought M1", "placed M2", "stops M3"], Regex.Matches(home, "data-change=\"([a-z]+)\" data-key=\"[^|]+\\|([A-Z0-9]+)\\|").Select(line => line.Groups[1].Value + " " + line.Groups[2].Value));
        Assert.Contains("data-previous=\"2026-10-02\"", home, StringComparison.Ordinal);
        Assert.Empty(OfTheCard(clean));

        var planted = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route == "/screens/home?universe=400" ? body.Replace("data-change=\"bought\" data-key=\"" + WebUtility.HtmlEncode(SetupNames.WhoOf("breakout", "S&P 400")) + "|M1|", "data-change=\"bought\" data-key=\"Nobody|M1|", StringComparison.Ordinal) : body)), mainPages: true);
        var found = OfTheCard(planted);

        Assert.Equal(2, found.Length);
        Assert.Contains(found, words => words.Contains("What changed draws Nobody M1 2026-10-02 as bought, which the night's record does not hold", StringComparison.Ordinal));
        Assert.Contains(found, words => words.Contains("What changed leaves out M1 of 2 Oct", StringComparison.Ordinal));
    }
}
