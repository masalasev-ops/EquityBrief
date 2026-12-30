using System.Globalization;
using System.Text.Json;

using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using EquityBrief.Worker.Fills;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What a stopped buy cost its account beside the buy itself: each later night its strategy, or another that gives way to it, met the
// stock again while the strategy's own record still held it, the order that night's live rule would have placed, and what it came to
// from the stored prices. Each price and result is worked by hand from the bars given.
// see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
public partial class FixtureExpectations
{
    static HeldFill Stopped(string family = SetupFamilies.Pullback) =>
        new("GSPC", "a live rule", family, "ABC", OrderPickNight, Jan(6), HeldFill.Ended, Jan(5), Jan(6)) { EndedOn = Jan(6), Reason = HeldWords.ToItsEnd };

    // The order of the held orders' week: $98.00 from a close of $100.00, good for five sessions, its stop $2.00 under the buy, its
    // target $103.00 and its result read in the rule's own risk of $5.00. With no morning held it buys on 6 January.
    [Fact]
    public void APickAStoppedBuyCostIsWalkedUnderItsOwnPlanWithNoMorningHeld()
    {
        const string Bought = "held 01-05 to 01-06; bought 01-06 at 98.00; stop 96.00";

        static HeldStand? Lost(IEnumerable<(double Open, double Low, double Close)> bars, PlanOrder? order = null) =>
            HeldOrders.Lost(order ?? OrderAt(98), 100m, 95m, OrderReadNight, HeldBars(bars), Stopped());

        // The rule's own stop a dollar under the level the order waits at, and one twenty cents under it.
        var near = OrderAt(98) with { Stop = PlanPoints.RuleStop, RuleStop = 97 };

        // Half sold at one and a half times the risk of $2.00, $101.00, which the 8th closes at, so at the open of $102.00 on the 11th; the
        // rest at the target as before, the whole at the mean of $102.00 and $103.20.
        var halved = OrderAt(98) with { TakeProfit = 1.5, Half = true };

        (string Case, string? Said, HeldStand? Stand)[] cases =
        [
            ("sold at its target", "sold, " + Bought + "; ended 01-12 at 103.20 for 1.0400", Lost(WaitingWeek)),
            ("sold in halves", "sold, " + Bought + "; sold in parts 0.5 by 01-11 at 102.00; ended 01-12 at 102.60 for 0.9200", Lost(WaitingWeek, halved)),
            ("its first half sold", "bought, " + Bought + "; sold in parts 0.5 by 01-11 at 102.00", Lost(WaitingWeek.Take(6), halved)),
            ("open still", "bought, " + Bought, Lost(WaitingWeek.Take(5))),
            ("its price not come yet", "waiting, held 01-05 to 01-06", Lost(WaitingWeek.Take(2))),
            ("its price never come", "ended, held 01-05 to 01-06; ended 01-11; unfilled", Lost(WaitingWeek.Select((bar, at) => at is 2 or 3 or 4 ? (99.0, 98.5, 99.0) : bar))),
            ("its stop a dollar under", "bought, held 01-05 to 01-06; bought 01-06 at 98.00; stop 97.00", Lost(WaitingWeek.Take(5), near)),
            ("opened at its stop", "ended, held 01-05 to 01-06; ended 01-06; it opened at or under its stop, so it bought nothing", Lost(With(WaitingWeek, 2, 97, 96.5, 98.4), near)),
            ("its stop too close at its buy", "ended, held 01-05 to 01-06; ended 01-06; " + OrderGates.BoughtTooClose, Lost(With(WaitingWeek, 2, 97.3, 97.1, 98.4), near)),
            ("its stop too close to be placed", null, Lost(WaitingWeek, near with { RuleStop = 97.8 })),
            ("no price placed", null, Lost(WaitingWeek, OrderAt(null))),
        ];

        Assert.Equal(cases.Select(one => (one.Case, one.Said)), cases.Select(one => (one.Case, SaidOf(one.Stand))));

        // A split since the night moves no price of the order's.
        Assert.Equal(cases[0].Said, SaidOf(HeldOrders.Lost(OrderAt(98), 100m, 95m, OrderReadNight, SplitFrom(HeldBars(WaitingWeek), Jan(8)), Stopped())));

        // A book's buys on its first morning inside its range, at $100.40, and sells at the close of $110.50 over its take-profit, or for
        // Fundamentals at the open of $110.00 after it, its result over the close of $100.00 it was chosen at.
        HeldStand? OfABook(IEnumerable<(double Open, double Low, double Close)> bars, string family = ImprovingRule.Name) => HeldOrders.Lost(
            new BookOrder(family, [OrderReadNight], _ => new BuyRange(101, 96), (_, paid) => new BookPlaces(paid - 6, paid + 9, false), (_, _) => null), HeldBars(bars), Stopped(family));

        Assert.Equal("bought, held 01-05 to 01-06; bought 01-05 at 100.40; stop 94.40, take-profit 109.40", SaidOf(OfABook(BookWeek.Take(5))));
        Assert.Equal("sold, held 01-05 to 01-06; bought 01-05 at 100.40; stop 94.40, take-profit 109.40; ended 01-11 at 110.50 for 0.1010; " + TakeProfit.TookProfit, SaidOf(OfABook(BookWeek, QualityRule.Name)));
        Assert.Equal("sold, held 01-05 to 01-06; bought 01-05 at 100.40; stop 94.40, take-profit 109.40; ended 01-12 at 110.00 for 0.0960; " + TakeProfit.TookProfit, SaidOf(OfABook(BookWeek)));
        Assert.Equal("ended, held 01-05 to 01-06; ended 01-06; " + BuyRanges.NotBoughtWords(BuyRanges.Above), SaidOf(OfABook(With(With(BookWeek, 1, 101.5, 101.2, 102), 2, 102, 101.4, 102))));
    }

    // A live rule's plan: bought at the next open, its stop and its sale the rule's own, and a take-profit at three times the risk that
    // no price here reaches.
    static readonly PlanCombination AtTheRulesOwn = new(PlanPoints.NextOpen, 0, PlanPoints.RuleStop, PlanPoints.RuleSale) { TakeProfit = 3 };

    // Four stopped buys and the nights their stocks were met again. PULA, the S&P 500's Bounce, fell to its stop on its first held
    // morning: Breakout meets it on the 6th, whose pick buys at $50.00 on the 7th and sells at $48.20 on the 11th, a loss of 1.2 times
    // the $1.50 its rule risked; Bounce meets it on the 7th and the 11th, before that pick has ended or on the night it did, and Strong
    // earnings on the 12th behind five picks of its own, so none of the three counts; and Bounce meets it on the 13th, bought at $48.50.
    // PULC, the S&P 600's, was met again on the 7th by its own rule and by Breakout's, which keeps a list of its own and could pick it.
    // DIPA gave way to its own trade and IMPA's book held it already, and a monthly book's order is placed again at its next reshuffle.
    [Fact]
    public async Task EachPickAStoppedBuyCostAnAccountIsLaidFromTheNightItsStockWasMetAgainOneAtATime()
    {
        using var store = await TradedOrderStore();
        var orders = NewsOrders.ToDictionary(order => order.Ticker, StringComparer.Ordinal);
        var plan = CandidateEvaluator.Write(PlanHook.ParametersOf(AtTheRulesOwn));
        var rows = new List<string>();

        // The four price strategies' live rules state a plan from the day after their restart.
        foreach (var (order, at) in new[] { orders["PULA"], orders["BROA"], orders["DRIA"], orders["DIPA"], orders["PULC"], orders["BROC"] }.Select((order, at) => (order, at)))
        {
            rows.Add(RowOf(
                "candidate_register",
                ("id", 901 + at), ("candidate", LiveRuleOf(order)), ("rule", order.Family), ("test", "constructed"), ("evaluator", EvaluatorOf(order)), ("parameters", plan),
                ("evaluator_version", "v"), ("event", "registered"), ("registered_at", "2026-11-16T20:00:00Z")));
        }

        // Eighteen days of a dollar either way before their orders were placed, which a plan reads a typical day from.
        rows.AddRange(
            from ticker in new[] { "PULA", "DIPA", "PULC" }
            from back in Enumerable.Range(1, 18)
            select BarOf(ticker, OrderNewsDays.Step(OrderPickNight, -back), 50m).Replace("'50.00', '50.00', '50.00', '50.00'", "'50.00', '51.00', '49.00', '50.00'", StringComparison.Ordinal));

        string OnThePage(DateOnly night, string family, string entry, string stop, string? target = null, string? trail = null) => string.Join("\n",
            RowOf("family_pick", ("session_date", Day(night)), ("ticker", "PULA"), ("family", family), ("state", FamilyList.OpenTrade), ("also", "[]"), ("held_family", SetupFamilies.Pullback), ("held_night", Day(OrderPickNight))),
            RowOf(
                "decision_card",
                [
                    ("index_code", "GSPC"), ("session_date", Day(night)), ("family", family), ("ticker", "PULA"), ("place", 0), ("entry", entry), ("stop", stop), ("cap", 63), ("rule", "constructed"), ("settings", "{}"), ("lines", "[]"),
                    ("held_again", JsonSerializer.Serialize(new { family = SetupFamilies.Pullback, night = Day(OrderPickNight), index = "GSPC" })),
                    .. target is null ? [] : new (string, object)[] { ("target", target) },
                    .. trail is null ? [] : new (string, object)[] { ("trail", trail) },
                ]));

        string OnTheRules(string family) => string.Join("\n",
            RowOf("index_family_pick", ("index_code", "SML"), ("session_date", "2027-01-07"), ("ticker", "PULC"), ("family", family), ("state", FamilyList.Listed), ("place", 1), ("also", "[]")),
            RowOf(
                "index_family_result",
                ("index_code", "SML"), ("session_date", "2027-01-07"), ("ticker", "PULC"), ("family", family), ("passed", 1), ("place", 1), ("entry", "48.50"), ("stop", "46.50"), ("target", "52.50"), ("cap", 63), ("gates", "{}")));

        rows.AddRange(
        [
            OnThePage(Jan(6), BreakoutRule.Name, "49.00", "47.50", trail: "1.50"),
            OnThePage(Jan(7), SetupFamilies.Pullback, "50.00", "47.00", target: "56.00"),
            OnThePage(Jan(11), SetupFamilies.Pullback, "48.20", "46.00", target: "53.00"),
            .. Enumerable.Range(1, 5).Select(place => RowOf("family_pick", ("session_date", "2027-01-12"), ("ticker", $"LIST{place}"), ("family", DriftRule.Name), ("state", FamilyList.Listed), ("place", place), ("also", "[]"))),
            OnThePage(Jan(12), DriftRule.Name, "48.00", "46.00", target: "52.00"),
            OnThePage(Jan(13), SetupFamilies.Pullback, "48.00", "46.50", target: "51.00"),
            OnTheRules(SetupFamilies.Pullback),
            OnTheRules(BreakoutRule.Name),
            RowOf("dip_result", ("index_code", "GSPC"), ("session_date", "2027-01-07"), ("ticker", "DIPA"), ("passed", 1), ("place", 1), ("entry", "48.50"), ("stop", "46.00"), ("time_limit", 10), ("gates", "[]")),
            RowOf(
                "dip_pick",
                ("index_code", "GSPC"), ("session_date", "2027-01-07"), ("ticker", "DIPA"), ("state", FamilyList.OpenTrade), ("held_index", "GSPC"), ("held_family", DipRule.Name), ("held_night", Day(OrderPickNight))),
            RowOf(
                "improving_result",
                ("rule", LiveRuleOf(orders["IMPA"])), ("index_code", "GSPC"), ("session_date", "2027-01-07"), ("ticker", "IMPA"), ("passed_checks", 8), ("applied", 9), ("first_read", 1), ("flagged", 0), ("status", ImprovingRule.Held), ("carried", 0.0)),
        ]);
        store.Execute(string.Join("\n", rows));

        // PULA's own days: its open, its low and its close.
        var days = new (DateOnly On, string Open, string Low, string Close)[]
        {
            (Jan(5), "49.00", "46.50", "49.00"), (Jan(6), "49.00", "49.00", "49.00"), (Jan(7), "50.00", "50.00", "50.00"), (Jan(8), "50.00", "47.90", "48.00"),
            (Jan(11), "48.20", "48.20", "48.20"), (Jan(12), "48.00", "48.00", "48.00"), (Jan(13), "48.00", "48.00", "48.00"), (Jan(14), "48.50", "48.50", "48.50"),
        };

        EveryOrderAnswered(store, Jan(5), clear: false);
        EveryOrderAnswered(store, Jan(6), clear: false);

        static string Row(HeldFill row) => string.Join(' ', new[]
        {
            row.Index, row.Ticker, row.Family, "'" + row.Owner + "'", Day(row.Listed)[5..], row.State, "lost to " + Day(row.LostTo!.Value)[5..],
            row.FilledOn is { } bought ? "bought " + Day(bought)[5..] + " at " + AtTwo(row.Fill!.Value) + " stop " + AtTwo(row.Stop!.Value) : null,
            row.EndedOn is { } ended ? "ended " + Day(ended)[5..] + (row.Sale is { } sale ? " at " + AtTwo(sale) + " for " + row.Result!.Value.ToString("0.0000", CultureInfo.InvariantCulture) : " " + row.Reason) : null,
        }.OfType<string>());

        var nights = new Dictionary<DateOnly, IReadOnlyList<string>>();
        var said = string.Empty;

        foreach (var (on, open, low, close) in days)
        {
            if (on == Jan(5))
            {
                AllBoughtOnTheFifth(store);
            }
            else
            {
                TradedAt(store, on, 48.50m, 100m);
            }

            store.Execute($"UPDATE bar SET open = '{open}', low = '{low}', high = '{open}', close = '{close}', raw_close = '{close}' WHERE ticker = 'PULA' AND session_date = '{Day(on)}';");
            await FillsOf(store, on);

            var worked = await AccountsOf(store, on);

            said = worked.Detail;
            nights[on] = [.. worked.Written.Where(row => row.LostTo is not null).Select(Row).Order(StringComparer.Ordinal)];
            Assert.Equal((21, 0), (worked.Held, (await AccountsOf(store, on, "again")).Written.Count));
        }

        const string Breakout = "GSPC PULA breakout 'the live GSPC breakout rule' 01-06";
        const string FromBreakout = "lost to 12-21 bought 01-07 at 50.00 stop 47.50";
        var bounce = $"GSPC PULA pullback '{LiveRuleOf(orders["PULA"])}' 01-13";

        Assert.Equal([], nights[Jan(5)]);
        Assert.Equal([Breakout + " waiting lost to 12-21"], nights[Jan(6)]);
        Assert.Equal(
            [
                "GSPC DIPA dip 'the live GSPC dip rule' 01-07 waiting lost to 12-21",
                "GSPC IMPA improving 'the live GSPC improving rule' 01-07 waiting lost to 01-04",
                $"{Breakout} bought {FromBreakout}",
                "SML PULC pullback 'the live SML pullback rule' 01-07 waiting lost to 12-21",
            ],
            nights[Jan(7)]);
        Assert.Equal(
            [
                "GSPC DIPA dip 'the live GSPC dip rule' 01-07 bought lost to 12-21 bought 01-08 at 48.50 stop 46.00",
                "GSPC IMPA improving 'the live GSPC improving rule' 01-07 bought lost to 01-04 bought 01-08 at 100.00 stop 96.00",
                "SML PULC pullback 'the live SML pullback rule' 01-07 bought lost to 12-21 bought 01-08 at 48.50 stop 46.50",
            ],
            nights[Jan(8)]);
        Assert.Equal([$"{Breakout} sold {FromBreakout} ended 01-11 at 48.20 for -1.2000"], nights[Jan(11)]);
        Assert.Equal([], nights[Jan(12)]);
        Assert.Equal([bounce + " waiting lost to 12-21"], nights[Jan(13)]);
        Assert.Equal([bounce + " bought lost to 12-21 bought 01-14 at 48.50 stop 46.50"], nights[Jan(14)]);

        // Each is read apart from the accounts' own orders, which hold none of them, and neither account buys one.
        var reads = new PaperReads(store.DatabaseFile);

        Assert.Equal(nights.Values.Sum(night => night.Count), (await reads.LostPicksAsync()).Count);
        Assert.DoesNotContain(await reads.HeldFillsAsync(), row => row.LostTo is not null);
        Assert.DoesNotContain((await AccountsOn(store, Jan(14))).Said, state => state.StartsWith("PULA bought", StringComparison.Ordinal));
        Assert.EndsWith("; 1 of them of picks a stopped buy cost its account", said, StringComparison.Ordinal);

        // The two accounts on the 14th. Without the check each strategy holds the one stock it bought on the 5th, a tenth of $100,000 in it
        // for a price strategy, 204 shares at $49.00, down $0.50 a share, and one of a book's 22 parts, 45 shares at $100.00, each less half
        // a round trip of 0.129 per cent. With it each holds nothing, so the check saved what those are down. Each pick lost is sized from
        // that account the same way and stands apart from both: 200 shares lose $360.00 and a whole round trip of $12.90 where it sold.
        const string Stood = "stood 100000.00, with 100000.00, without 99891.55, saved 108.45; stopped ";
        const string OfABook = "stood 100000.00, with 100000.00, without 99997.10, saved 2.90; stopped ";

        Assert.Equal(
            [
                "pullback: " + Stood + "PULA 204 at 49.00 open -108.45; lost PULA 01-13 bought PULA 206 at 48.50 open -6.44 to pullback",
                "breakout: " + Stood + "BROA 204 at 49.00 open -108.45; lost PULA 01-06 sold PULA 200 at 50.00 sold -372.90 to pullback",
                "drift: " + Stood + "DRIA 204 at 49.00 open -108.45",
                "dip: " + Stood + "DIPA 204 at 49.00 open -108.45; lost DIPA 01-07 bought DIPA 206 at 48.50 open -6.44 to dip",
                "heavyweight: " + OfABook + "HEVA 45 at 100.00 open -2.90",
                "quality: " + OfABook + "QUAA 45 at 100.00 open -2.90",
                "improving: " + OfABook + "IMPA 45 at 100.00 open -2.90; lost IMPA 01-07 bought IMPA 45 at 100.00 open -2.90 to improving",
            ],
            (await ComparedOn(store, "GSPC", Jan(14))).Select(pair => pair.Key + ": " + ComparisonSaid(pair.Value)));
        Assert.Equal(
            Stood + "PULC 204 at 49.00 open -108.45; lost PULC 01-07 bought PULC 206 at 48.50 open -6.44 to pullback",
            ComparisonSaid((await ComparedOn(store, "SML", Jan(14)))[SetupFamilies.Pullback]));

        // A lost pick of Fundamentals sells as its account's own trade does, at the next open.
        // see: Fundamentals sells at the next open after the close that decides it
        Assert.True(Assert.Single((await ComparedOn(store, "GSPC", Jan(14)))[ImprovingRule.Name].Lost).Trade!.Trade.AtTheNextOpen);

        // An earlier night reads each as it stood that night.
        Assert.EndsWith("; lost PULA 01-06 waiting to pullback", ComparisonSaid((await ComparedOn(store, "GSPC", Jan(6)))[BreakoutRule.Name]), StringComparison.Ordinal);
    }

    // Each strategy's two accounts on an index and a night, set side by side as its page sets them.
    static async Task<IReadOnlyDictionary<string, NewsCompared>> ComparedOn(TemporaryStore store, string index, DateOnly night)
    {
        var reads = new PaperReads(store.DatabaseFile);
        var (name, large) = (OwnStepCandidate.NameOf(index), index == "GSPC");
        var with = await PaperWork.WorkAsync(reads, index, name, large, night, AccountSettings.Example);
        var without = await PaperWork.WorkAsync(new PaperReads(store.DatabaseFile) { WithoutTheNewsCheck = true }, index, name, large, night, AccountSettings.Example);
        HeldFill[] lost = [.. HeldFill.On(await reads.LostPicksAsync(), night).Values];

        return NewsCompared.OfIndex(
            index,
            (await reads.HeldMorningsAsync())!,
            night,
            AccountSettings.Example,
            with,
            without,
            [.. HeldFill.On(await reads.HeldFillsAsync(), night).Values],
            lost,
            await reads.MemberCostsAsync(index, [.. lost.Where(pick => pick.FilledOn is not null).Select(pick => (pick.Ticker, pick.FilledOn!.Value))]));
    }

    static string ComparisonSaid(NewsCompared one)
    {
        static string Traded(StatementTrade trade) => string.Create(CultureInfo.InvariantCulture, $"{trade.Trade.Ticker} {trade.Shares} at {trade.Trade.Buy:0.00} {(trade.Open ? "open" : "sold")} {trade.Result:0.00}");

        return string.Join("; ", new[]
        {
            string.Create(CultureInfo.InvariantCulture, $"stood {one.Stood:0.00}, with {one.With:0.00}, without {one.Without:0.00}, saved {one.Saved:0.00}{(one.AddsUp ? string.Empty : ", DOES NOT ADD UP")}"),
            one.Stopped.Count == 0 ? null : "stopped " + string.Join(", ", one.Stopped.Select(stopped => Traded(stopped.Without) + (stopped.With is { } own ? " against " + Traded(own) : string.Empty) + (stopped.PassedWhy is { } why ? " " + why : string.Empty))),
            one.Instead.Count == 0 ? null : "instead " + string.Join(", ", one.Instead.Select(Traded)),
            one.Passed.Count == 0 ? null : "passed " + string.Join(", ", one.Passed.Select(passed => Traded(passed.Without) + " " + passed.Why)),
            one.Resized.Count == 0 ? null : "resized " + string.Join(", ", one.Resized.Select(pair => Traded(pair.With) + " against " + Traded(pair.Without))),
            one.Lost.Count == 0 ? null : "lost " + string.Join(", ", one.Lost.Select(pick => pick.Pick.Ticker + " " + Day(pick.Pick.Listed)[5..] + " " + pick.Pick.State + (pick.Trade is { } trade ? " " + Traded(trade) : string.Empty) + (pick.To is { } to ? " to " + to.Family : string.Empty))),
        }.OfType<string>());
    }
}
