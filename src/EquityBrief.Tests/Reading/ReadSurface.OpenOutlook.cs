using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: where the open trades stand, first on Accounts: each trade between its stop and its take-profit, what they come to
// in the three cases, and how many of them the likely figure covers.
// see: The open trades are drawn between their stops and take-profits, and one with no stored odds counts at its price now
public partial class ReadSurface
{
    static readonly DateOnly OutlookNight = new(2026, 12, 15);

    static PaperTrade OutlookTrade(string ticker, decimal buy, decimal? stop, decimal? target, decimal? trip = null) =>
        new(ticker, new DateOnly(2026, 12, 2), buy, stop, null, null, trip, 1, Listed: new DateOnly(2026, 12, 1), Target: target, Cap: 60);

    // A bounce's 10 shares bought at $100 with 20 cents a share to trade there and back, now $110: they cost $1,001, so at the $90
    // stop they are 900 - 1 - 1,001 = -$102 and at the $130 take-profit 1,300 - 1 - 1,001 = +$298; its cases made $0.25 per $1
    // risked and it risked 10 x $10, so +$25. One whose stop has risen to $56 from $47, 20 shares at $50 and now $60: +$120 at its
    // stop, and its cases' $0.10 on $60 is $6, which its stop already betters, so $120; with no take-profit price it counts what it
    // is worth now, +$200. A book's holding, 5 shares at $200 with its exit's stop at $180 and now $190, holds no odds and counts
    // its -$50 now. Nineteen cases are too few to count. One that sold half keeps what that half paid in.
    [Fact]
    public void AnOpenTradeComesToItsStopItsOddsAndItsTakeProfitInItsAccountsDollars()
    {
        var bounce = new StatementTrade(OutlookTrade("AAA", 100m, 90m, 130m, 0.2m), 10, 1_001m, 1_100m, true, true);

        Assert.Equal(new TradeEnds(-102m, 25m, 298m, true, true, true), OpenTradeEnds.Of(bounce, 90m, 130m, 0.25, 250));
        Assert.Equal(new TradeEnds(-102m, 99m, 298m, true, false, true), OpenTradeEnds.Of(bounce, 90m, 130m, 0.25, PlanOdds.Fewest - 1));
        Assert.Equal(new TradeEnds(-102m, 298m, 298m, true, true, true), OpenTradeEnds.Of(bounce, 90m, 130m, 4, 250));

        var risen = new StatementTrade(OutlookTrade("BBB", 50m, 47m, null), 20, 1_000m, 1_200m, true, true);

        Assert.Equal(60m, OpenTradeEnds.Risked(risen));
        Assert.Equal(new TradeEnds(120m, 120m, 200m, true, true, false), OpenTradeEnds.Of(risen, 56m, null, 0.1, 250));

        var book = new StatementTrade(OutlookTrade("CCC", 200m, null, 260m) with { ExitStop = 180m }, 5, 1_000m, 950m, true, true);

        Assert.Equal(100m, OpenTradeEnds.Risked(book));
        Assert.Equal(new TradeEnds(-100m, -50m, 300m, true, false, true), OpenTradeEnds.Of(book, 180m, 260m, null, 0));

        // With no stop price either it counts its result now in every case.
        Assert.Equal(new TradeEnds(-50m, -50m, -50m, false, false, false), OpenTradeEnds.Of(book, null, null, null, 0));

        // Half of 10 shares sold at $120 paid in $600; the 5 left at the buy of $100 bring the $1,000 they cost back and $100 more.
        var half = new StatementTrade(OutlookTrade("HHH", 100m, 100m, null) with { FirstStop = 90m }, 10, 1_000m, 550m, true, true) { Left = 5, Paid = 600m };

        Assert.Equal(100m, OpenTradeEnds.Risked(half));
        Assert.Equal(new TradeEnds(100m, 100m, 150m, true, true, false), OpenTradeEnds.Of(half, 100m, null, 0.3, 250));

        Assert.Equal((0.25m, 0m, 1m), (OpenTradeEnds.Along(100m, 90m, 130m), OpenTradeEnds.Along(80m, 90m, 130m), OpenTradeEnds.Along(131m, 90m, 130m)));
        Assert.Null(OpenTradeEnds.Along(100m, 100m, 100m));
    }

    // Where a price stands by the typical day: near within one of them, past a stop or a take-profit near it however far past, the
    // nearer where both are near, and unread with no typical day.
    [Theory]
    [InlineData(100, 90, 130, 9.9, PaperAccount.OnTrack)]
    [InlineData(100, 90, 130, 10, PaperAccount.NearStop)]
    [InlineData(121, 90, 130, 9, PaperAccount.NearTarget)]
    [InlineData(60, 90, 130, 2, PaperAccount.NearStop)]
    [InlineData(150, 90, 130, 2, PaperAccount.NearTarget)]
    [InlineData(100, 98, 101, 5, PaperAccount.NearTarget)]
    public void ATradeIsNearItsStopOrItsTakeProfitWithinOneTypicalDay(double price, double stop, double take, double move, string near)
    {
        Assert.Equal(near, PaperAccount.Near((decimal)price, (decimal)stop, (decimal)take, move));
        Assert.Equal(HeavyweightStandings.NotRead, PaperAccount.Near(100m, 90m, 130m, null));
        Assert.Equal(HeavyweightStandings.NotRead, PaperAccount.Near(80m, 90m, 130m, null));
    }

    // The card over four trades worked above and beneath: the bounce at -$102, +$25 and +$298; the risen one at +$120, +$120 and
    // +$200; the drift's 10 shares at $20, stop $18, take-profit $24, now $23.50, at -$20, its +$35 now for want of odds, and +$40;
    // and the book's at -$100, -$50 and +$300. Together -$102, +$130 and +$838, the likely figure covering 2 of the 4.
    static PaperPageView OutlookPage()
    {
        PaperTaken[] taken =
        [
            new(OutlookTrade("AAA", 100m, 90m, 130m, 0.2m), 10, null),
            new(OutlookTrade("BBB", 50m, 47m, null) with { Trail = 4m }, 20, null),
        ];
        PaperTaken[] drifted = [new(OutlookTrade("DDD", 20m, 18m, 24m), 10, null)];
        PaperTaken[] booked = [new(OutlookTrade("CCC", 200m, null, 260m) with { ExitStop = 180m, Cap = null }, 5, null)];
        var now = new Dictionary<string, decimal>(StringComparer.Ordinal) { ["AAA"] = 110m, ["BBB"] = 60m, ["CCC"] = 190m, ["DDD"] = 23.5m };

        PaperStatementRow Row(string family, PaperTaken[] held) =>
            new(family, "list-" + family, "revision 1", false, PaperStatement.Of(new PaperWalk([(OutlookNight, 100_000m)], held, held.Length, 0, 0, null, null, null, null, null, []), 100_000m, (ticker, _) => now[ticker]));

        PaperBoughtView Drawn(string family, PaperTaken held, decimal stop, string near) =>
            new("list-" + family, family, held.Trade.Ticker, held.Trade.Ticker + " Industries", held.Trade.ListedOn, held.Trade.Bought, held.Trade.Buy, stop, held.Trade.Target, held.Trade.Trail is not null, held.Trade.Cap, null, new PaperPosition(now[held.Trade.Ticker], now[held.Trade.Ticker], stop, null, 0.1, 10, "on track") { Near = near }, null, [], null);

        return new PaperPageView([], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement = [Row("pullback", taken), Row("drift", drifted), Row("heavyweight", booked)],
            Traded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal)
            {
                ["list-pullback"] = [Drawn("pullback", taken[0], 90m, PaperAccount.OnTrack), Drawn("pullback", taken[1], 56m, PaperAccount.NearStop)],
                ["list-drift"] = [Drawn("drift", drifted[0], 18m, PaperAccount.NearTarget)],
                ["list-heavyweight"] = [Drawn("heavyweight", booked[0], 180m, PaperAccount.OnTrack)],
            },
            Odds = new Dictionary<(string, DateOnly, string), (double?, int)> { [("pullback", new DateOnly(2026, 12, 1), "AAA")] = (0.25, 250), [("pullback", new DateOnly(2026, 12, 1), "BBB")] = (0.1, 250) },
            Reshuffles = new Dictionary<string, DateOnly>(StringComparer.Ordinal) { ["heavyweight"] = new(2027, 1, 4) },
        };
    }

    [Fact]
    public void TheCardAddsTheOpenTradesInThreeCasesAndSaysHowManyTheLikelyFigureCovers()
    {
        var page = OutlookPage();
        var html = WebUtility.HtmlDecode(MarkRenderer.OpenOutlook(page));
        var said = Regex.Replace(WordsOf(html), @"\s+", " ");

        Assert.Equal("Where the 4 open trades stand tonight", Regex.Replace(MarkRenderer.OpenOutlookTitle(page), "<[^>]+>", string.Empty));
        Assert.Contains("data-outlook=\"4\" data-at-stop=\"-102.00\" data-likely=\"130.00\" data-at-take-profit=\"838.00\"", html, StringComparison.Ordinal);
        Assert.Contains("If every open trade sold at its stop -$102 the most the open trades can lose under their plans, before any gap past a stop", said, StringComparison.Ordinal);
        Assert.Contains("Likely, from each strategy's own record +$130 covers 2 of 4 trades; the other 2 count at their price now, and each strategy below names its own and why", said, StringComparison.Ordinal);
        Assert.Contains("If every open trade reached its take-profit +$838 the most they can make under their plans; BBB has no take-profit price and counts at its price now", said, StringComparison.Ordinal);
        Assert.Contains("1 near their take-profit 2 on track 1 near their stop", said, StringComparison.Ordinal);

        // Every strategy has its choice and its group, in the one list's order, and one holding nothing says so and why.
        Assert.Equal(LoopDecisions.LoopFamilies, Regex.Matches(html, "<section class=\"ot-group\" data-nc-of=\"([a-z-]+)\"").Select(match => match.Groups[1].Value));
        Assert.Equal([string.Empty, .. LoopDecisions.LoopFamilies], Regex.Matches(html, "data-nc-choice=\"([a-z-]*)\"").Select(match => match.Groups[1].Value));
        Assert.Equal(4, Regex.Matches(html, "<small>No open trades</small></div><p class=\"ot-why\">It trades no account on this index.</p>").Count);
        Assert.Empty(SiteSweep.StatusApart(html));

        // A trade counted at its price now is named with why under its own strategy.
        Assert.Contains("Counted at its price now: no odds are stored for the strategy yet.", OutlookGroupOf(html, "drift"), StringComparison.Ordinal);
        Assert.Contains("Counted at its price now: the strategy sells at its reshuffle, and no odds are worked for that.", OutlookGroupOf(html, "heavyweight"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-without-odds", OutlookGroupOf(html, "pullback"), StringComparison.Ordinal);
        Assert.Contains("Bounce in an uptrend 2 open at their stops +$18 likely +$145 at their take-profits +$498", said, StringComparison.Ordinal);
        Assert.Contains("Sector heavyweights 1 open at their stops -$100 at their price now -$50 at their take-profits +$300", said, StringComparison.Ordinal);

        // Each trade's place: the bounce bought a quarter of the way from $90 to $130 and now half; the book's 20 of 80 and 10 of 80.
        string Line(string ticker) => Regex.Match(html, $"<div class=\"ot-line\" data-row-of=\"[^\"]*\" data-ticker=\"{ticker}\".*?</div>", RegexOptions.Singleline).Value;

        Assert.Contains("<i class=\"ot-buy\" style=\"left:25%\"></i><i class=\"ot-now\" style=\"left:50%\"></i>", Line("AAA"), StringComparison.Ordinal);
        Assert.Contains("<i class=\"ot-buy\" style=\"left:25%\"></i><i class=\"ot-now\" style=\"left:12.5%\"></i>", Line("CCC"), StringComparison.Ordinal);
        Assert.Contains("stop <b class=\"loss\" data-fact=\"stop\">$90.00</b>", Line("AAA"), StringComparison.Ordinal);
        Assert.Contains("title=\"AAA: stop $90.00, take-profit $130.00, bought 2 Dec at $100.00, now $110.00, day 10 of 60\"", Line("AAA"), StringComparison.Ordinal);
        Assert.Contains("give-up price <b class=\"loss\" data-fact=\"stop\">$56.00</b>", Line("BBB"), StringComparison.Ordinal);
        Assert.Contains("<span class=\"pb-standing near-stop\">near its give-up price</span>", Line("BBB"), StringComparison.Ordinal);
        Assert.Contains("no take-profit price", Line("BBB"), StringComparison.Ordinal);

        // Bought at $50 with its give-up price since risen to $56: the price paid stands off the bar, so no mark is drawn for it and the
        // words say why. No other trade here says so.
        Assert.DoesNotContain("ot-buy", Line("BBB"), StringComparison.Ordinal);
        Assert.Contains("<span class=\"ot-bought at-left\" style=\"left:0%\">bought 2 Dec at a price under its stop now</span>", Line("BBB"), StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, MarkRenderer.UnderItsStopNow));
        Assert.Contains("<span class=\"pb-standing near-target\">near its take-profit</span>", Line("DDD"), StringComparison.Ordinal);
        Assert.Contains("<span data-as-filed>CCC Industries</span> \u00b7 5 shares \u00b7 held 10 days", Line("CCC"), StringComparison.Ordinal);
        Assert.Contains("-$50<", Line("CCC"), StringComparison.Ordinal);
        Assert.Equal("-5.0% of cost, before trading costs, so far \u00b7 reshuffle 4 Jan", Regex.Replace(Regex.Matches(Line("CCC"), "<small>(.*?)</small>")[^1].Groups[1].Value, "<[^>]+>", string.Empty));
        Assert.Contains("A rising stop is named \"give-up price\" and moves only up.", said, StringComparison.Ordinal);

        // With odds for every trade the line says all; with none open the card says so and draws no figure.
        var day = new DateOnly(2026, 12, 1);
        var all = OutlookPage() with { Odds = new Dictionary<(string, DateOnly, string), (double?, int)> { [("pullback", day, "AAA")] = (0.25, 250), [("pullback", day, "BBB")] = (0.1, 250), [("drift", day, "DDD")] = (0.2, 250), [("heavyweight", day, "CCC")] = (0.2, 250) } };

        Assert.Contains("covers all 4 trades", WordsOf(MarkRenderer.OpenOutlook(all)), StringComparison.Ordinal);

        var nothing = OutlookPage() with { Statement = [] };

        Assert.Equal("No trade is open tonight", MarkRenderer.OpenOutlookTitle(nothing));
        Assert.Equal("<p class=\"degraded\" data-outlook=\"none\">No rule's account holds a trade tonight.</p>", MarkRenderer.OpenOutlook(nothing));
    }

    static string OutlookGroupOf(string html, string family) => Regex.Match(html, $"<section class=\"ot-group\" data-nc-of=\"{family}\".*?</section>", RegexOptions.Singleline).Value;

    // The bounce's odds were first stored on 1 December. Of its four trades one is read by 250 past cases, one has 5, one was picked
    // the day before the first night and one after it with none stored: the likely figure covers the one, and the line beneath names
    // the other three, each by its own reason.
    [Fact]
    public void EachTradeCountedAtItsPriceNowIsNamedWithItsOwnReason()
    {
        var first = new DateOnly(2026, 12, 1);
        PaperTaken[] held =
        [
            new(OutlookTrade("AAA", 100m, 90m, 130m), 10, null),
            new(OutlookTrade("FEW", 100m, 90m, 130m), 10, null),
            new(OutlookTrade("OLD", 100m, 90m, 130m) with { Listed = first.AddDays(-1) }, 10, null),
            new(OutlookTrade("NON", 100m, 90m, 130m) with { Listed = first.AddDays(1), Bought = first.AddDays(2) }, 10, null),
        ];
        var page = OutlookPage() with
        {
            Statement = [new("pullback", "list-pullback", "revision 1", false, PaperStatement.Of(new PaperWalk([(OutlookNight, 100_000m)], held, held.Length, 0, 0, null, null, null, null, null, []), 100_000m, (_, _) => 110m))],
            Odds = new Dictionary<(string, DateOnly, string), (double?, int)> { [("pullback", first, "AAA")] = (0.25, 250), [("pullback", first, "FEW")] = (0.4, 5) },
        };
        var html = WebUtility.HtmlDecode(MarkRenderer.OpenOutlook(page));

        Assert.Contains("covers 1 of 4 trades; the other 3 count at their price now, and each strategy below names its own and why", html, StringComparison.Ordinal);
        Assert.Contains(
            "<p class=\"ot-why\" data-without-odds=\"3\">Counted at their price now: NON, with no odds stored for it; FEW, with fewer than 30 past cases like it; OLD, picked before 1 Dec, the first night the strategy's odds were stored.</p>",
            OutlookGroupOf(html, "pullback"),
            StringComparison.Ordinal);
    }

    // A strategy holding nothing says which way: its market check kept it out, every trade it bought has closed, its picks still
    // wait, or it has bought nothing.
    [Fact]
    public void AStrategyHoldingNoOpenTradeSaysWhyUnderItsOwnName()
    {
        var since = new DateOnly(2026, 11, 16);
        PaperAccountView Head(string family) => new("list-" + family, family, PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, since);
        var sold = new PaperTaken(OutlookTrade("SLD", 40m, 36m, 50m) with { Ended = new DateOnly(2026, 12, 10), Sale = 50m }, 10, null);
        var page = OutlookPage();

        page = page with
        {
            Accounts = [Head("breakout"), Head("dip"), Head("improving"), Head("quality")],
            Statement = [.. page.Statement, new("dip", "list-dip", "revision 1", false, PaperStatement.Of(new PaperWalk([(new DateOnly(2026, 12, 10), 100_000m), (OutlookNight, 100_000m)], [sold], 1, 0, 0, null, null, null, null, null, []), 100_000m, (_, _) => 50m))],
            MarketNights = new Dictionary<string, IReadOnlyList<(DateOnly Night, bool LetBuy)>>(StringComparer.Ordinal) { ["breakout"] = [(since, false), (since.AddDays(1), false), (since.AddDays(2), true)] },
        };

        var html = WebUtility.HtmlDecode(MarkRenderer.OpenOutlook(page));

        Assert.Contains("No pick since 16 Nov: its market check let it buy on 1 of 3 nights, and no stock met the rest of its rule.", OutlookGroupOf(html, "breakout"), StringComparison.Ordinal);
        Assert.Contains("Every trade it bought has closed.", OutlookGroupOf(html, "dip"), StringComparison.Ordinal);
        Assert.Contains("It has bought nothing since its revision began.", OutlookGroupOf(html, "quality"), StringComparison.Ordinal);
        Assert.Contains("data-empty=\"true\" data-empty-why=\"", OutlookGroupOf(html, "quality"), StringComparison.Ordinal);
    }

    // The sweep holds the card to the open trades beneath it and to its own sums, each way it can differ planted.
    [Fact]
    public void TheSweepHoldsTheCardToTheOpenTradesBeneathItAndToItsOwnSums()
    {
        var page = OutlookPage();
        var html = MarkRenderer.OpenOutlook(page) + MarkRenderer.StatementOpen(page);

        Assert.Empty(SiteSweep.OutlookAdds(html));
        Assert.Empty(SiteSweep.OutlookAdds(MarkRenderer.StatementOpen(page)));

        Assert.Equal(
            ["Where the open trades stand says -103.00 at stop and its trades add to -102.00"],
            SiteSweep.OutlookAdds(html.Replace("data-outlook=\"4\" data-at-stop=\"-102.00\"", "data-outlook=\"4\" data-at-stop=\"-103.00\"", StringComparison.Ordinal)));
        Assert.Equal(
            ["Where the open trades stand says for drift 36.00 likely and its trades add to 35.00"],
            SiteSweep.OutlookAdds(Regex.Replace(html, "(data-nc-of=\"drift\" data-strategy=\"drift\" data-at-stop=\"-20.00\" data-likely=\")35.00", "${1}36.00")));
        Assert.Equal(
            [
                "Where the open trades stand leaves out AAA of 2026-12-01 (pullback) at 99.00, which the open trades beneath draw",
                "Where the open trades stand draws AAA of 2026-12-01 (pullback) at 98.00, which the open trades beneath do not",
            ],
            SiteSweep.OutlookAdds(Regex.Replace(html, "(<div class=\"ot-line\" data-row-of=\"[^\"]*\" data-ticker=\"AAA\"[^>]* data-result=\")99.00", "${1}98.00")));
        Assert.Equal(
            ["Where the open trades stand draws no tab for Breakout"],
            SiteSweep.OutlookAdds(html.Replace("data-nc-choice=\"breakout\"", "data-nc-choice=\"\"", StringComparison.Ordinal)));
        Assert.Contains(
            "Where the open trades stand says 4 trades and draws 3",
            SiteSweep.OutlookAdds(Regex.Replace(html, "<div class=\"ot-line\" data-row-of=\"[^\"]*\" data-ticker=\"DDD\".*?</div>", string.Empty, RegexOptions.Singleline)));
    }

    // Accounts over the constructed store opens on the card, its trades the ones the open trades beneath draw at the same prices,
    // and the card stands on no other page of Paper trading.
    [Fact]
    public async Task AccountsOpensOnWhereTheOpenTradesStand()
    {
        using var store = await PaperIndexStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var html = await client.GetStringAsync("/screens/paper/accounts?universe=400");

        Assert.Equal("open-outlook", Regex.Match(html, "data-card=\"([a-z-]+)\"").Groups[1].Value);
        Assert.Contains("data-outlook=\"4\"", html, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.OutlookAdds(html));
        Assert.Equal(
            Regex.Matches(html, "<tr class=\"st-trade\" data-on-group=\"[a-z]+\" data-ticker=\"([A-Z0-9]+)\"").Select(match => match.Groups[1].Value).Order(StringComparer.Ordinal),
            Regex.Matches(html, "<div class=\"ot-line\" data-row-of=\"[^\"]*\" data-ticker=\"([A-Z0-9]+)\"").Select(match => match.Groups[1].Value).Order(StringComparer.Ordinal));
        Assert.DoesNotContain("data-card=\"open-outlook\"", await client.GetStringAsync("/screens/paper/orders?universe=400"), StringComparison.Ordinal);
    }

    // The odds a trade is read by are its own index's, a later pass's in an earlier one's place, and none where it holds none.
    [Fact]
    public async Task TheOddsOfATradeAreItsOwnIndexsAndTheNewestPassOfThem()
    {
        using var store = await PaperIndexStore();

        void Odds(string index, string ticker, double mean, int pass) =>
            store.Execute(FormattableString.Invariant($"INSERT INTO plan_odds (session_date, index_code, family, ticker, typical_move, stop_moves, take_moves, sessions, cases, took, timed, stopped, mean, end_median, end_low, end_high, run_id, written_at, pass) VALUES ('2026-10-01', '{index}', 'pullback', '{ticker}', 2.0, 2.0, 4.0, 20, 250, 100, 90, 60, {mean}, -0.5, -1.75, 0.75, 'odds', '2026-10-02T00:00:00.000Z', {pass});"));

        Odds("MID", "O1", 0.4, 2);
        Odds("MID", "O1", 0.1, 1);
        Odds("GSPC", "O2", 0.2, 1);

        var read = await new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 10, 10, 2, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates)).OddsOnAsync("MID");

        Assert.Equal([(("pullback", new DateOnly(2026, 10, 1), "O1"), (0.4, 250))], read.Select(one => (one.Key, (one.Value.Mean!.Value, one.Value.Cases))));
    }
}
