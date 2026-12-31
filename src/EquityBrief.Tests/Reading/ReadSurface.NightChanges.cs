using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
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

        // The same stop over the shares still held: 4 of the 10 sold leaves 6 at $3, half of 11 sold at a book's leaves 6, and none
        // is left where every share was sold.
        var raised = LaterStates().Single(state => state.Ticker == "R");
        decimal? HeldOver(OrderStatus state) => new NightChange(NightChanges.Stops, state, null).HeldOverBuy;

        Assert.Equal(18m, HeldOver(raised with { StoredWords = "bought on 2 Dec at $100.00; 4 sold on 10 Dec at $108.00, 6 left" }));
        Assert.Equal(12m, HeldOver(raised with { StoredWords = "bought on 2 Dec at $100.00; 4 sold on 10 Dec at $108.00 and 2 sold on 14 Dec at $112.00, 4 left" }));
        Assert.Equal(18m, HeldOver(raised with { Shares = 11, StoredWords = "bought on 2 Dec at $100.00; half sold on 10 Dec at $108.00, 6 shares left" }));
        Assert.Equal(0m, HeldOver(raised with { StoredWords = "bought on 2 Dec at $100.00; 10 sold on 10 Dec at $108.00, none left" }));
        Assert.Null(HeldOver(raised with { Shares = null }));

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

    // The picker's live account stands before its versions on paper, which stand account by account under their own names, one order
    // several of them placed alike a line for each; the rules' keep the order the night stored. The operator's own trades come from
    // the index asked for, one filled after the night left out and one ended since still held on it.
    // see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
    [Fact]
    public void ThePickersLiveAccountIsFirstThenEachVersionOnPaperAndYourOwnTradesAreTheIndexs()
    {
        static NightChange Placed(string ticker, string who, string? family = null) =>
            new(NightChanges.Placed, Order(ticker, OrderStatus.Waiting, LaterNight, family, who) with { Family = family, Price = 25m, Shares = 12, Stop = 22m }, null);

        IReadOnlyList<NightChangeLine> Lines(params NightChange[] changes) =>
            NightChangesScreen.Lines(changes, state => NightChangesScreen.Named(OrderChanges.AsDrawn(state.Who), "S&P 500"), new Dictionary<string, string?> { ["N"] = "Northwind" });

        var pickers = Lines(
            Placed("N", OrderChanges.VersionWho(2, "S&P 500")), Placed("O", OrderChanges.PartnerWhoOn("S&P 500")), Placed("N", OrderChanges.Picker + " on the S&P 500"), Placed("N", OrderChanges.VersionWho(1, "S&P 500")),
            Placed("O", OrderChanges.VersionWho(2, "S&P 500")), Placed("P", OrderChanges.Picker + " on the S&P 500"));

        Assert.Equal(
            ["N The AI stock picker", "P The AI stock picker", "O The trained partner, kept on paper to compare", "N Version 1, kept on paper to compare", "N Version 2, kept on paper to compare", "O Version 2, kept on paper to compare"],
            pickers.Select(line => line.Change.State.Ticker + " " + line.Account));
        Assert.Equal("Northwind", pickers[0].Company);
        Assert.Null(pickers[1].Company);

        Assert.Equal(["Pullback", "Breakout"], Lines(Placed("N", "Pullback on the S&P 500", "pullback"), Placed("N", "Breakout on the S&P 500", "breakout")).Select(line => line.Account));

        // Whose page a state stands on: the picker's accounts', each kept on paper among them, and neither a rule's nor the operator's.
        Assert.All(pickers, line => Assert.True(NightChangesScreen.OfThePickers(line.Change.State)));
        Assert.False(NightChangesScreen.OfThePickers(Order("N", OrderStatus.Waiting)));
        Assert.False(NightChangesScreen.OfThePickers(Order("N", OrderStatus.Bought, family: null, who: MarkRenderer.YourOwnTrade)));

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

    static NightChangesView ChangesView(IReadOnlyList<NightChange> changes, (decimal, decimal)? day, bool pickers = false) =>
        new("GSPC", LaterNight, NightOfBefore, [.. changes.Select(change => new NightChangeLine(change, "Bounce in an uptrend", change.State.Ticker + " Inc"))], day, -0.004, pickers);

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
        Assert.Contains("trades sold in the rules' accounts: <b><span class=\"loss\">-$81</span></b></span>", card, StringComparison.Ordinal);
        Assert.Contains("together <b><span class=\"loss\">-$23</span></b>", card, StringComparison.Ordinal);
        Assert.Contains("the index, same day <b><span class=\"loss\">-0.4%</span></b>", card, StringComparison.Ordinal);
        Assert.Contains("Its stop rose from $95.00 to $103.00", card, StringComparison.Ordinal);

        // S lost $120 in its account, 15% in price and $1.50 for each dollar of its plan's $20 risk; B, with no money stored, says
        // its move alone. One made money and one lost it.
        Assert.Contains("<div class=\"nc-figure\"><span class=\"loss\">-$120</span><small>-15.0% in price \u00b7 -$1.50 per $1 risked</small></div>", card, StringComparison.Ordinal);
        Assert.Contains("<div class=\"nc-figure\"><span class=\"gain\">+10.0%</span><small>+10.0% in price \u00b7 +$2.00 per $1 risked</small></div>", card, StringComparison.Ordinal);
        Assert.Contains("<small class=\"nc-tally\">1 gain, 1 loss</small>", card, StringComparison.Ordinal);

        // On a narrow screen the figures keep to three fifths of the row, so the stock's name beside them wraps by its words.
        Assert.Contains("@media (max-width:760px){.nc-line{grid-template-columns:minmax(0,1fr) fit-content(60%)}", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains(
            "<small class=\"nc-tally\">0 gains, 1 loss</small>",
            marks.NightChangesCard(ChangesView([.. NightChanges.Between(EarlierStates(), LaterStates(), NightOfBefore).Where(change => change.State.Ticker == "S")], null)),
            StringComparison.Ordinal);
        Assert.Equal("Version 1, kept on paper to compare", StrategyNames.Read(NightChangesScreen.Named("revision 1 of the AI stock picker (paper only) on the S&P 500", "S&P 500")));
        Assert.Contains("<p class=\"card-note\">" + MarkRenderer.ChangesCounted + "</p>", card, StringComparison.Ordinal);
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

        // A night with nothing to report says so in one line on each page with the open trades' move, the read-only copy's naming no
        // trades of the operator's.
        foreach (var (pickers, copying, nothing, moved) in new[]
        {
            (false, false, "Nothing changed: no rule's account and none of your own trades bought or sold, no order was placed or ended, and no stop was raised.", "The open trades in the rules' accounts moved"),
            (false, true, "Nothing changed: no rule's account bought or sold, no order was placed or ended, and no stop was raised.", "The open trades in the rules' accounts moved"),
            (true, false, "Nothing changed: none of the AI stock picker's accounts bought or sold, no order was placed or ended, and no stop was raised.", "The open trades in its live account moved"),
        })
        {
            var quiet = new MarkRenderer { Copying = copying }.NightChangesCard(ChangesView([], (0m, 1234m), pickers));

            Assert.Contains(nothing + " " + moved, quiet, StringComparison.Ordinal);
            Assert.Single(Regex.Matches(quiet, "<p[ >]"));
            Assert.Contains("+$1,234", quiet, StringComparison.Ordinal);
            Assert.DoesNotContain("nc-line", quiet, StringComparison.Ordinal);
        }

        Assert.Contains("<p class=\"card-note\">" + MarkRenderer.ChangesCountedCopy + "</p>", new MarkRenderer { Copying = true }.NightChangesCard(ChangesView(NightChanges.Between(EarlierStates(), LaterStates(), NightOfBefore), null)), StringComparison.Ordinal);
    }

    // The day's line names whose sales it counts and how many beneath it leaves out: the rules' page the operator's own, and the
    // picker's each version's on paper, which it says are shown and not counted, each such line marked paper only.
    // see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
    // see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
    [Fact]
    public void TheDaysLineSaysWhichSalesBeneathItItsFigureLeavesOut()
    {
        NightChangeLine Sale(string ticker, string who) =>
            new(new NightChange(NightChanges.Sold, Order(ticker, OrderStatus.Sold, who: who) with { BoughtOn = LaterNight, Paid = 40m, Shares = 10, On = LaterNight, SoldAt = 44m, Reason = "its take-profit", Stop = 38m }, null), who, null);

        string Card(bool pickers, decimal closed, params NightChangeLine[] sales) =>
            WebUtility.HtmlDecode(new MarkRenderer().NightChangesCard(new NightChangesView("GSPC", LaterNight, NightOfBefore, sales, (closed, 10m), null, pickers)));

        string Line(bool pickers, decimal closed, params NightChangeLine[] sales)
        {
            var html = Card(pickers, closed, sales);

            Assert.Empty(SiteSweep.Counted(html, "#/", new Dictionary<string, SiteSweep.Drawn>()));

            return Regex.Replace(WordsOf(Regex.Match(html, "<p class=\"nc-day\".*?</p>", RegexOptions.Singleline).Value), @"\s+", " ").Replace("( ", "(", StringComparison.Ordinal);
        }

        var (live, paper, rule, own) = (OrderChanges.Picker + " on the S&P 500", OrderChanges.VersionWho(1, "S&P 500"), SetupNames.WhoOf("breakout", "S&P 500"), MarkRenderer.YourOwnTrade);
        const string Rules = "trades sold in the rules' accounts: ";
        const string Picker = "trades sold in the picker's live account: ";
        const string Shown = " together";

        Assert.Contains(Rules + "+$40 their open trades", Line(false, 40m, Sale("AA", rule)), StringComparison.Ordinal);
        Assert.Contains(Rules + "$0 (the 1 sale below was your own, not counted) their open trades", Line(false, 0m, Sale("AA", own)), StringComparison.Ordinal);
        Assert.Contains(Rules + "+$40 (2 of the 3 sales below were your own, not counted) their open trades", Line(false, 40m, Sale("AA", rule), Sale("BB", own), Sale("CC", own)), StringComparison.Ordinal);
        Assert.DoesNotContain(MarkRenderer.PaperShownNotCounted, Line(false, 40m, Sale("AA", rule)), StringComparison.Ordinal);
        Assert.Contains(Picker + "$0 (the 3 sales below were paper-only accounts, not counted) its open trades +$10" + Shown, Line(true, 0m, Sale("AA", paper), Sale("BB", paper), Sale("CC", paper)), StringComparison.Ordinal);
        Assert.Contains(Picker + "+$40 (1 of the 2 sales below was a paper-only account's, not counted) its open trades", Line(true, 40m, Sale("AA", live), Sale("BB", paper)), StringComparison.Ordinal);
        Assert.EndsWith(MarkRenderer.PaperShownNotCounted, Line(true, 40m, Sale("AA", live)).Trim(), StringComparison.Ordinal);

        // Each line of a version's on paper is marked so, the live account's never.
        var marked = Card(true, 40m, Sale("AA", live), Sale("BB", paper));

        Assert.Equal(
            ["AA ", "BB Paper only"],
            Regex.Matches(marked, "<div class=\"nc-line\".*?</div><div class=\"nc-account\">.*?</div>", RegexOptions.Singleline).Select(line => Regex.Match(line.Value, "#/name/([A-Z]+)").Groups[1].Value + " " + Regex.Match(line.Value, "<small data-paper-only>([^<]+)</small>").Groups[1].Value));
        Assert.Contains("<p class=\"card-note\">" + MarkRenderer.ChangesCountedPicker + "</p>", marked, StringComparison.Ordinal);
    }

    // Two nights' records on the S&P 400: on the first M1 waits to buy and M3 is held at a stop of $46; on the second M1 is bought at
    // $48, M3's stop stands at $47.50 and M2 is a new order.
    static void TwoNightsStored(TemporaryStore store)
    {
        var who = SetupNames.WhoOf("breakout", "S&P 400");

        NightStored(store, "MID", "states-first", IndexNight, AccountSettings.Example, StateWaits(0, who, "M1", IndexNight, "48.00"), StateHolds(1, who, "M3", "2026-09-28", "2026-09-29", "49.00", "46"));
        NightStored(store, "MID", "states-second", StatesDay, AccountSettings.Example, StateHolds(0, who, "M1", IndexNight, StatesDay, "48.00", "46"), StateHolds(1, who, "M3", "2026-09-28", "2026-09-29", "49.00", "47.50"), StateWaits(2, who, "M2", StatesDay, "30.00"));
    }

    // One night's plan states of an index as the night's run stores them, its rows each from the place on.
    static void NightStored(TemporaryStore store, string index, string run, string day, AccountSettings settings, params string[] rows)
    {
        var at = "2099" + day[4..] + "T00:00:00Z";

        store.Execute(
            "INSERT INTO plan_state (run_id, session_date, account_size, risk_percent, position_cap, index_code, place, who, ticker, listed, kind, family, price, ranged, last_day, on_day, bought_on, paid, shares, sold_at, reason, raw_reason, untaken, bought_again, revision, replaced, close_stop, stop, take_profit, money, words, written_at) VALUES "
            + string.Join(", ", rows.Select(row => $"('{run}', '{day}', '{PlanStateSettings.Text(settings.Size)}', '{PlanStateSettings.Text(settings.RiskPercent)}', '{PlanStateSettings.Text(settings.PositionCap)}', '{index}', {row}, '{at}')")) + ";");
        store.Execute($"INSERT OR IGNORE INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('{run}', 'planted', '{at}', '{at}', 'ok', 1, 0, 0, '0', 'planted');");
    }

    static string StateWaits(int place, string who, string ticker, string listed, string price, string? family = "breakout") =>
        $"{place}, '{who}', '{ticker}', '{listed}', 'waiting', {Quoted(family)}, '{price}', 0, '2026-10-16', NULL, NULL, NULL, 100, NULL, NULL, NULL, NULL, 0, NULL, 0, NULL, '46', '55', NULL, 'Waiting: buys at ${price}, last day 16 Oct'";

    static string StateHolds(int place, string who, string ticker, string listed, string on, string paid, string stop, string? family = "breakout") =>
        $"{place}, '{who}', '{ticker}', '{listed}', 'bought', {Quoted(family)}, NULL, 0, NULL, '{on}', '{on}', '{paid}', 100, NULL, NULL, NULL, NULL, 0, NULL, 0, NULL, '{stop}', '55', NULL, 'Bought on {on} at ${paid}, 100 shares'";

    static string StateSold(int place, string who, string ticker, string listed, string bought, string paid, string on, string price, string? family = null) =>
        $"{place}, '{who}', '{ticker}', '{listed}', 'sold', {Quoted(family)}, NULL, 0, NULL, '{on}', '{bought}', '{paid}', 100, '{price}', 'its stop', 'stop', NULL, 0, NULL, 0, NULL, '46', '55', NULL, 'Sold on {on} at ${price}: its stop'";

    // The two nights with the AI stock picker's accounts in them and a trade of the operator's: its live account buys P1, its
    // version 1 on paper sells P4 and its version 2 on paper places P2; and the operator bought YT on the second night's day.
    static void TwoNightsOfBoth(TemporaryStore store)
    {
        TwoNightsStored(store);

        var (live, one, two) = (OrderChanges.Picker + " on the S&P 400", OrderChanges.VersionWho(1, "S&P 400"), OrderChanges.VersionWho(2, "S&P 400"));

        NightStored(store, "MID", "states-first", IndexNight, AccountSettings.Example, StateWaits(10, live, "P1", IndexNight, "20.00", null), StateHolds(11, one, "P4", "2026-09-28", "2026-09-29", "49.00", "46", null));
        NightStored(store, "MID", "states-second", StatesDay, AccountSettings.Example, StateHolds(10, live, "P1", IndexNight, StatesDay, "20.00", "18", null), StateSold(11, one, "P4", "2026-09-28", "2026-09-29", "49.00", StatesDay, "45.50"), StateWaits(12, two, "P2", StatesDay, "30.00", null));
        store.Execute(
            "INSERT INTO taken_trade (ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap) VALUES "
            + $"('YT', '2026-10-05T15:00:00Z', 'MID', 'breakout', '{IndexNight}', NULL, '50', '{StatesDay}', 0, 1, '45', '60', NULL, 20);");
    }

    static string[] ChangesOn(string html) =>
        [.. Regex.Matches(html, "data-change=\"([a-z]+)\" data-key=\"([^\"]+)\"").Select(line => line.Groups[1].Value + " " + WebUtility.HtmlDecode(line.Groups[2].Value))];

    // Each line Home's card drew, by the account, the order and what it did, stands on exactly one of the two pages, the rules'
    // and the operator's own trades on Paper trading's and every account of the picker's on its own; and Home draws no such card
    // on any index.
    // see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
    [Fact]
    public async Task EveryLineHomesCardDrewStandsOnExactlyOneOfTheTwoPagesAndHomeDrawsNone()
    {
        using var store = SweptNight(TwoNightsOfBoth);
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var rules = await client.GetStringAsync(SinglePageApp.ServerRouteOf(SinglePageApp.PaperChangedRoute + "?universe=400")!);
        var pickers = await client.GetStringAsync(SinglePageApp.ServerRouteOf(SinglePageApp.PickerChangedRoute + "?universe=400")!);
        var rule = SetupNames.WhoOf("breakout", "S&P 400");

        foreach (var (line, own) in new[]
        {
            ($"bought {rule}|M1|{IndexNight}", rules),
            ($"bought {MarkRenderer.YourOwnTrade}|YT|{IndexNight}", rules),
            ($"placed {rule}|M2|{StatesDay}", rules),
            ($"stops {rule}|M3|2026-09-28", rules),
            ($"bought {OrderChanges.Picker} on the S&P 400|P1|{IndexNight}", pickers),
            ($"sold {OrderChanges.VersionWho(1, "S&P 400")}|P4|2026-09-28", pickers),
            ($"placed {OrderChanges.VersionWho(2, "S&P 400")}|P2|{StatesDay}", pickers),
        })
        {
            Assert.Single(ChangesOn(own), drawn => drawn == line);
            Assert.DoesNotContain(line, ChangesOn(own == rules ? pickers : rules));
        }

        Assert.Equal((4, 3), (ChangesOn(rules).Length, ChangesOn(pickers).Length));

        // Each page is headed with its menu entry's words, holds the night and the one before it, and names each account of its own.
        foreach (var page in new[] { rules, pickers })
        {
            Assert.Contains($"<span class=\"m-screen\">{SinglePageApp.ChangedEntry}: S&amp;P 400", page, StringComparison.Ordinal);
            Assert.Contains("data-previous=\"2026-10-02\"", page, StringComparison.Ordinal);
            Assert.Contains($"<h2>What changed since Fri 2 Oct</h2>", page, StringComparison.Ordinal);
        }

        Assert.Equal(
            ["The AI stock picker", "Version 2, kept on paper to compare Paper only", "Version 1, kept on paper to compare Paper only"],
            Regex.Matches(pickers, "<div class=\"nc-account\">(.*?)</div>").Select(account => WordsOf(account.Groups[1].Value)).OrderBy(words => words.Contains("2,", StringComparison.Ordinal) ? 1 : words.Contains("1,", StringComparison.Ordinal) ? 2 : 0));

        foreach (var universe in Universes.Offered)
        {
            var home = await client.GetStringAsync("/screens/home?universe=" + universe.Word);

            Assert.DoesNotContain("night-changes", home, StringComparison.Ordinal);
            Assert.DoesNotContain("What changed since", home, StringComparison.Ordinal);
        }

        // A stock's page says what is coming up for a trade of the running version and nothing for one only a version on paper holds.
        async Task<bool> SaysWhatIsComing(string ticker) =>
            (await client.GetStringAsync(SinglePageApp.ServerRouteOf("#/chart/" + ticker)!)).Contains("What is coming up for it", StringComparison.Ordinal);

        Assert.Equal((true, false), (await SaysWhatIsComing("P1"), await SaysWhatIsComing("P2")));

        // An index holding no two nights says so in one line on each page.
        foreach (var route in new[] { SinglePageApp.PaperChangedRoute, SinglePageApp.PickerChangedRoute })
        {
            Assert.Contains("<p class=\"nc-empty\" data-no-nights>No two nights of the S&amp;P 600 have stored their orders and trades yet, so there is nothing to compare.</p>", await client.GetStringAsync(SinglePageApp.ServerRouteOf(route + "?universe=600")!), StringComparison.Ordinal);
        }
    }

    // The picker's page's day line is its live account's alone, and Paper trading's the rules'. On 23 Nov the picker's 9 AAA
    // shares bought at $101, a tenth of its $10,000, rose from $103 to $106, $27, and nothing was sold; no rule holds a trade
    // there, so its page states no money. On the S&P 400 on 5 Oct the rules' 199 M1 shares, bought at $48 that day, closed at $49.20, $238.80 less half the
    // 0.129% a share there costs to buy and sell, $6.16, and M3 stood at $50.
    // see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
    [Fact]
    public async Task EachPagesDayLineAddsUpTheAccountsItNames()
    {
        static (string Closed, string Open)? DayOf(string html) =>
            Regex.Match(html, "<p class=\"nc-day\" data-closed=\"([^\"]+)\" data-open=\"([^\"]+)\">") is { Success: true } day ? (day.Groups[1].Value, day.Groups[2].Value) : null;

        using var store = PickerIndexStore();
        var settings = AccountFile.Read(store.Root)!;
        var live = OrderChanges.Picker + " on the S&P 500";

        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '2026-11-23', '[]', 0, '{}', '[]');");
        NightStored(store, "GSPC", "states-first", "2026-11-20", settings, StateHolds(0, live, "AAA", "2026-11-19", "2026-11-20", "101", "98", null), StateHolds(1, OrderChanges.VersionWho(1, "S&P 500"), "BBB", "2026-11-19", "2026-11-20", "100", "98", null));
        NightStored(store, "GSPC", "states-second", "2026-11-23", settings, StateHolds(0, live, "AAA", "2026-11-19", "2026-11-20", "101", "99", null), StateSold(1, OrderChanges.VersionWho(1, "S&P 500"), "BBB", "2026-11-19", "2026-11-20", "100", "2026-11-23", "97"));

        using (var host = new Host(store.Root))
        {
            using var client = host.CreateClient();
            var pickers = await client.GetStringAsync(SinglePageApp.PickerChangedScreen + "?universe=500");

            Assert.Equal(("0.00", "27.00"), DayOf(pickers));
            Assert.Contains("(the <span data-count-of=\"nc-sold\" data-count=\"1\">1 sale</span> below was a paper-only account's, not counted)", pickers, StringComparison.Ordinal);
            Assert.Null(DayOf(await client.GetStringAsync(SinglePageApp.PaperChangedScreen + "?universe=500")));
        }

        using var ruled = SweptNight(TwoNightsOfBoth);
        using var surface = new Host(ruled.Root);
        using var reader = surface.CreateClient();
        var (closed, open) = DayOf(await reader.GetStringAsync(SinglePageApp.PaperChangedScreen + "?universe=400"))!.Value;

        Assert.Equal("0.00", closed);
        Assert.Equal("232.64", open);
        Assert.Null(DayOf(await reader.GetStringAsync(SinglePageApp.PickerChangedScreen + "?universe=400")));
    }

    // The rules' day is the running revisions' accounts alone: revision 1 holds TGT from its own walk, which is in none of it, and an
    // account kept beside a rule to compare is none of them.
    // see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
    // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
    [Fact]
    public void TheRulesDayCountsTheRunningRevisionsAccountsAlone()
    {
        var days = Enumerable.Range(2, 20).Select(day => new DateOnly(2026, 11, day)).ToArray();
        var earlier = new PaperTrade("TGT", days[3], 100m, 90m, null, null, null, 1, Listed: days[2]);
        var running = new PaperTrade("RUN", days[15], 100m, 90m, null, null, null, 1, Listed: days[14]);
        var source = new PaperAccountSource("list-improving", "improving", PaperAccountView.Live, "Live", "words", null, true, [(running, null)], days[14]) { Earlier = [(earlier, null, "Revision 1")] };
        var walk = PaperAccount.Walk(AccountSettings.Example, [running], days, (_, _) => 100m);

        PaperAccountView View(string key, string standing) => new(key, "improving", standing, "Live", "words", "not tested", null, "risks", [], walk, 1, 0, null, days[14]);

        var paper = new PaperAccounts([source, source with { Key = "kept", Earlier = [(earlier with { Ticker = "KPT" }, null, "Revision 1")] }], [View("list-improving", PaperAccountView.Live), View("kept", PaperAccountView.Variant)], (_, _) => 100m, days);

        Assert.Equal([["RUN"]], NightChangesScreen.RulesWalks(paper).Select(one => one.Trades.Select(taken => taken.Trade.Ticker).ToArray()));
    }

    // The nights the pages offer are those holding their own orders and an earlier night's under the account's own settings, a night
    // asked for opens on it, and one with none before it opens the newest.
    // see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
    [Fact]
    public async Task TheTwoPagesOpenAtEachNightWithANightStoredBeforeItAndAtTheNewestOtherwise()
    {
        using var store = SweptNight(one =>
        {
            TwoNightsOfBoth(one);
            NightStored(one, "MID", "states-third", "2026-10-06", AccountSettings.Example, StateWaits(12, OrderChanges.VersionWho(2, "S&P 400"), "P2", StatesDay, "20.00", null));
            NightStored(one, "MID", "states-other", "2026-10-07", AccountSettings.Example with { Size = 50_000m }, StateWaits(12, OrderChanges.VersionWho(2, "S&P 400"), "P2", StatesDay, "20.00", null));
        });

        Assert.Equal(
            [new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 6)],
            await new ReadApi(store.DatabaseFile, Core.Time.SystemClock.ForUnitedStatesSessions()).ComparedNightsAsync("MID", AccountSettings.Example));

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Opened(string screen, string asked) =>
            Regex.Match(await client.GetStringAsync(screen + "?universe=400" + asked), "data-night=\"([0-9-]+)\" data-previous=\"([0-9-]+)\"") is { Success: true } card ? card.Groups[1].Value + " after " + card.Groups[2].Value : "no card";

        foreach (var screen in new[] { SinglePageApp.PaperChangedScreen, SinglePageApp.PickerChangedScreen })
        {
            Assert.Equal("2026-10-06 after 2026-10-05", await Opened(screen, string.Empty));
            Assert.Equal("2026-10-05 after 2026-10-02", await Opened(screen, "&night=2026-10-05"));
            Assert.Equal("2026-10-06 after 2026-10-05", await Opened(screen, "&night=2026-10-02"));
        }
    }

    // A night gone by is drawn as it was, and its lines' links open each row where it stands since: M1, bought that night, sold after it;
    // M2, waiting that night, bought after it; and M3, whose row the newest night no longer holds, opens nothing, as M2 opens nothing
    // where its order ended with no buy. One of the picker's that ended so keeps its row on the picker's page. Another account's M1 and
    // a newer order of the strategy's own for it are neither. As the newest night, it opens each where it left them.
    // see: A trade's link opens the page of the account that holds it, at that trade
    [Fact]
    public async Task ANightGoneBysLinksOpenEachTradeWhereItStandsSinceAndNoneThatIsOnNoPage()
    {
        var who = SetupNames.WhoOf("breakout", "S&P 400");

        static string[] Links(string html) =>
            [.. Regex.Matches(html, "<div class=\"nc-line\" data-change=\"[a-z]+\" data-key=\"[^|\"]+\\|([A-Z0-9]+)\\|.*?(?=<div class=\"nc-line\"|</section>|$)", RegexOptions.Singleline)
                .Select(line => line.Groups[1].Value + " " + string.Join(", ", Regex.Matches(line.Value, "href=\"(#/(?:paper|picker)/[a-z]+)[^\"]*trade=").Select(link => link.Groups[1].Value)))];

        async Task<(string[] Rules, string[] Picker)> Drawn(string asked, params string[] later)
        {
            using var store = SweptNight(one =>
            {
                TwoNightsOfBoth(one);

                if (later.Length > 0)
                {
                    NightStored(one, "MID", "states-third", "2026-10-06", AccountSettings.Example, later);
                }
            });
            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            async Task<string[]> On(string screen)
            {
                var html = await client.GetStringAsync(screen + "?universe=400" + asked);

                Assert.DoesNotContain("href=\"\"", html, StringComparison.Ordinal);

                return [.. Links(html).Order(StringComparer.Ordinal)];
            }

            return (await On(SinglePageApp.PaperChangedScreen), await On(SinglePageApp.PickerChangedScreen));
        }

        var paper = OrderChanges.VersionWho(2, "S&P 400");
        var ended = StateWaits(5, paper, "P2", StatesDay, "30.00", null).Replace("'waiting'", "'cancelled'", StringComparison.Ordinal);
        string[] since =
        [
            StateHolds(0, OrderChanges.Picker + " on the S&P 400", "M1", IndexNight, StatesDay, "48.00", "46", null),
            StateWaits(1, who, "M1", "2026-10-06", "47.00"),
            StateSold(2, who, "M1", IndexNight, StatesDay, "48.00", "2026-10-06", "45.90", "breakout"),
            ended,
        ];
        var drawn = await Drawn(string.Empty);
        var bought = await Drawn("&night=" + StatesDay, [.. since, StateHolds(3, who, "M2", StatesDay, "2026-10-06", "30.00", "28")]);
        var none = await Drawn("&night=" + StatesDay, [.. since, StateWaits(3, who, "M2", StatesDay, "30.00").Replace("'waiting'", "'expired'", StringComparison.Ordinal)]);

        Assert.Equal(["M1 #/paper/accounts", "M2 #/paper/rule", "M3 #/paper/accounts", "YT "], drawn.Rules);
        Assert.Equal(["P1 #/picker/trades", "P2 #/picker/trades", "P4 #/picker/trades"], drawn.Picker);
        Assert.Equal(["M1 #/paper/closed", "M2 #/paper/accounts", "M3 ", "YT "], bought.Rules);
        Assert.Equal(["P1 ", "P2 #/picker/trades", "P4 "], bought.Picker);
        Assert.Equal(["M1 #/paper/closed", "M2 ", "M3 ", "YT "], none.Rules);
    }

    // The sweep opens both pages on each index and names a line no stored row holds, a buy left out, and a line of the other page's.
    // see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
    [Fact]
    public async Task TheSweepFindsALineNoStoredRowHoldsAndOneTheOtherPageOfWhatChangedHolds()
    {
        using var store = SweptNight(TwoNightsOfBoth);

        static string[] OfTheCard(SiteSweep.Sweep sweep) => [.. sweep.Findings.Where(finding => finding.Words.StartsWith("What changed ", StringComparison.Ordinal)).Select(finding => finding.Page + " " + finding.Words).Distinct()];

        var clean = await SweepAsync(store, mainPages: true);

        Assert.Empty(OfTheCard(clean));
        Assert.Equal(6, clean.Pages.Count(page => page.Status == 200 && page.Html.Contains("class=\"changed-page\"", StringComparison.Ordinal)));

        var rule = WebUtility.HtmlEncode(SetupNames.WhoOf("breakout", "S&P 400"));
        var planted = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            SinglePageApp.PaperChangedScreen + "?universe=400" => body.Replace($"data-change=\"bought\" data-key=\"{rule}|M1|", "data-change=\"bought\" data-key=\"Nobody|M1|", StringComparison.Ordinal),
            SinglePageApp.PickerChangedScreen + "?universe=400" => body + $"<div class=\"nc-line\" data-change=\"placed\" data-key=\"{rule}|M2|{StatesDay}\">",
            _ => body,
        })), mainPages: true);
        var found = OfTheCard(planted);

        Assert.Equal(3, found.Length);
        Assert.Contains(found, words => words.Contains(SinglePageApp.PaperChangedRoute, StringComparison.Ordinal) && words.Contains("What changed draws Nobody M1 2026-10-02 as bought, which the night's record does not hold", StringComparison.Ordinal));
        Assert.Contains(found, words => words.Contains(SinglePageApp.PaperChangedRoute, StringComparison.Ordinal) && words.Contains("What changed leaves out M1 of 2 Oct", StringComparison.Ordinal));
        Assert.Contains(found, words => words.Contains(SinglePageApp.PickerChangedRoute, StringComparison.Ordinal) && words.Contains("What changed draws M2 of 5 Oct", StringComparison.Ordinal) && words.EndsWith("which the other page of what changed holds", StringComparison.Ordinal));
    }
}
