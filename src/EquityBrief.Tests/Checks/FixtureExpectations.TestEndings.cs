using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Worker.Candidates;

using Xunit;

namespace EquityBrief.Tests.Checks;

// When a test stops by itself, each case worked by hand on accounts written here: one that made its rule's own trades for three months,
// one that cannot finish 50 trades within a year of its start, one that reached its year, and a monthly strategy's looked at once after
// its twelve months. Then the run that reads them over a constructed store: it says what it would stop and stops nothing without the
// word, waits while a night runs, stops with the word and sends one phone message, and finds none left the next time.
// see: A test stops by itself once it has made its rule's own trades for three months or cannot reach enough trades within a year
public partial class FixtureExpectations
{
    static readonly DateOnly TestBegan = new(2026, 12, 1);

    static readonly DateOnly ThreeMonthsOn = new(2027, 3, 1);

    static PaperTaken Took(string ticker, DateOnly bought, decimal buy, long shares, DateOnly? ended = null, decimal? sale = null) =>
        new(new PaperTrade(ticker, bought, buy, null, ended, sale, 0m, 1), shares, null);

    // An account worth $100,000 from its first day on.
    static PaperWalk AccountWith(params PaperTaken[] trades) => new([(TestBegan, 100_000m)], trades, trades.Length, 0, 0, null, null, null, null, null, []);

    // Trades of a stock each, bought a day apart from the test's first day and each sold five days on at a gain.
    static PaperTaken[] TradesOf(int count, DateOnly? from = null) =>
        [.. Enumerable.Range(0, count).Select(place => Took("S" + place, (from ?? TestBegan).AddDays(place), 50m, 200, (from ?? TestBegan).AddDays(place + 5), 55m))];

    static string? WhyAt(DateOnly night, PaperWalk? test, PaperWalk? rule = null, DateOnly? ruleFrom = null) =>
        TestEndings.WhyOf(TestBegan, ruleFrom ?? TestBegan, night, test, rule, 100_000m);

    const string SameAsItsRuleOnce = "For the last 3 months it bought and sold the same stocks as its rule, on the same days and at the same prices: 1 of 1 buys. So it shows nothing the rule doesn't.";

    // $10,000 of AAA, a tenth of each account, bought and sold on the same days at the same prices; and each way the two can differ.
    [Fact]
    public void ATestThatMadeItsRulesOwnTradesForThreeMonthsStopsAndOneThatDifferedInAnyDoesNotForThat()
    {
        var (bought, sold) = (new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 20));
        var rule = Took("AAA", bought, 50m, 200, sold, 55m);

        Assert.Equal(SameAsItsRuleOnce, WhyAt(ThreeMonthsOn, AccountWith(rule), AccountWith(rule)));

        // Not a day before its three months, and not where no account or no trade was made.
        Assert.Null(WhyAt(ThreeMonthsOn.AddDays(-1), AccountWith(rule), AccountWith(rule)));
        Assert.Null(WhyAt(ThreeMonthsOn, null, AccountWith(rule)));

        // A share more or less is the same trade, since the two accounts are worth different sums: 199 shares is 9.95% of the account.
        Assert.Equal(SameAsItsRuleOnce, WhyAt(ThreeMonthsOn, AccountWith(rule with { Shares = 199 }), AccountWith(rule)));

        foreach (var test in new PaperTaken[][]
        {
            [rule with { Shares = 180 }],
            [Took("AAA", bought.AddDays(1), 50m, 200, sold, 55m)],
            [Took("AAA", bought, 50.01m, 200, sold, 55m)],
            [Took("AAA", bought, 50m, 200, sold.AddDays(1), 55m)],
            [Took("AAA", bought, 50m, 200, sold, 54m)],
            [Took("AAA", bought, 50m, 200)],
            [Took("BBB", bought, 50m, 200, sold, 55m)],
            [rule, Took("BBB", bought, 50m, 100, sold, 55m)],
            [rule with { Trade = rule.Trade with { HalfSoldOn = bought.AddDays(3), HalfSale = 53m } }],
        })
        {
            Assert.DoesNotContain("the same stocks as its rule", WhyAt(ThreeMonthsOn, AccountWith(test), AccountWith(rule))!, StringComparison.Ordinal);
        }

        // Its rule bought one more than it did.
        Assert.DoesNotContain("the same stocks as its rule", WhyAt(ThreeMonthsOn, AccountWith(rule), AccountWith(rule, Took("BBB", bought, 50m, 100, sold, 55m)))!, StringComparison.Ordinal);

        // By the night read neither had sold, and each sells on another day after it; and the test buys once more after it.
        Assert.Equal(
            SameAsItsRuleOnce,
            WhyAt(
                ThreeMonthsOn,
                AccountWith(Took("AAA", bought, 50m, 200, ThreeMonthsOn.AddDays(2), 55m), Took("FFF", ThreeMonthsOn.AddDays(1), 10m, 100)),
                AccountWith(Took("AAA", bought, 50m, 200, ThreeMonthsOn.AddDays(3), 54m))));

        // Each buy is held to what its account was worth the day before it: 400 shares at $50.00 is a tenth of the $200,000 the test came to
        // by then, as 200 are of its rule's $100,000, and a tenth of neither account's start.
        Assert.Equal(
            SameAsItsRuleOnce,
            WhyAt(ThreeMonthsOn, AccountWith(rule with { Shares = 400 }) with { Values = [(TestBegan, 100_000m), (bought.AddDays(-1), 200_000m), (bought, 50_000m)] }, AccountWith(rule)));

        // Only the last three months are read: a trade that differed and was sold before them is past, and one still held in them is not.
        var night = new DateOnly(2027, 4, 15);
        var (late, early) = (Took("CCC", new DateOnly(2027, 2, 1), 40m, 250), Took("AAA", bought, 50m, 150, sold, 51m));

        Assert.Equal(SameAsItsRuleOnce, WhyAt(night, AccountWith(early, late), AccountWith(rule, late)));
        Assert.DoesNotContain("the same stocks as its rule", WhyAt(night, AccountWith(early with { Trade = early.Trade with { Ended = new DateOnly(2027, 1, 20) } }, late), AccountWith(rule, late))!, StringComparison.Ordinal);

        // Two accounts holding the same stock and buying nothing in those months made no trade to call the same.
        var held = Took("AAA", bought, 50m, 200);

        Assert.DoesNotContain("the same stocks as its rule", WhyAt(night, AccountWith(held), AccountWith(held))!, StringComparison.Ordinal);

        // A rule whose own version is younger than three months is read once it is not.
        Assert.DoesNotContain("the same stocks as its rule", WhyAt(ThreeMonthsOn, AccountWith(rule), AccountWith(rule), TestBegan.AddDays(1))!, StringComparison.Ordinal);
        Assert.Equal(SameAsItsRuleOnce, WhyAt(ThreeMonthsOn.AddDays(1), AccountWith(rule), AccountWith(rule), TestBegan.AddDays(1)));

        // A trade its account passed over or left out of its results is none of its record.
        Assert.Equal(SameAsItsRuleOnce, WhyAt(ThreeMonthsOn, AccountWith(rule, Took("DDD", bought, 10m, 0) with { Skipped = PaperAccount.UnderTheCash }, Took("EEE", bought, 10m, 100) with { LeftOut = true }), AccountWith(rule)));
    }

    // Three months in, on its 91st day with 275 left of its year: 7 trades so far is 7 more every 91 days, and at twice that 42.3 more by
    // the year's end, 49 in all; 8 is 56. At its year's end it is held to the trades it finished.
    [Fact]
    public void ATestThatCannotFinishFiftyTradesWithinAYearStopsAndSaysWhatItWouldReach()
    {
        const string needs = ", and it needs 50 finished ones before it can be put to you.";

        Assert.Equal($"It made 7 trades in its first 3 months. Even at twice that pace it would end its first year with 49{needs}", WhyAt(ThreeMonthsOn, AccountWith(TradesOf(7))));
        Assert.Null(WhyAt(ThreeMonthsOn, AccountWith(TradesOf(8))));
        Assert.Equal($"It made no trades in its first 3 months. Even at twice that pace it would end its first year with 0{needs}", WhyAt(ThreeMonthsOn, AccountWith()));

        // By hand: 1 + 2 x 275 / 91 is 7.04.
        Assert.Equal($"It made 1 trade in its first 3 months. Even at twice that pace it would end its first year with 7{needs}", WhyAt(ThreeMonthsOn, AccountWith(TradesOf(1))));

        // A day later, on its 92nd day with 274 left, 1 + 2 x 274 / 92 is 6.96. On its 122nd with 244 left, 10 + 20 x 244 / 122 is 50 exactly,
        // which is enough, and 9 is 45. One bought after the night read is none of its pace.
        Assert.Equal($"It made 1 trade in its first 3 months. Even at twice that pace it would end its first year with 6{needs}", WhyAt(ThreeMonthsOn.AddDays(1), AccountWith(TradesOf(1))));
        Assert.Null(WhyAt(TestBegan.AddDays(121), AccountWith(TradesOf(10))));
        Assert.Equal($"It made 9 trades in its first 4 months. Even at twice that pace it would end its first year with 45{needs}", WhyAt(TestBegan.AddDays(121), AccountWith(TradesOf(9))));
        Assert.Contains("It made 7 trades", WhyAt(ThreeMonthsOn, AccountWith([.. TradesOf(7), Took("LATE", ThreeMonthsOn.AddDays(1), 50m, 200)])), StringComparison.Ordinal);

        // Bought and not sold counts towards its pace and not towards the 50 it has finished.
        var year = TestBegan.AddMonths(12);
        PaperTaken[] fifty = [.. TradesOf(49), Took("LAST", year.AddDays(-3), 50m, 200)];

        Assert.Null(WhyAt(year.AddDays(-1), AccountWith(fifty)));
        Assert.Equal("It finished 49 trades in its first 12 months, and it needs 50 before it can be put to you.", WhyAt(year, AccountWith(fifty)));
        Assert.Null(WhyAt(year, AccountWith(TradesOf(50))));
        Assert.Null(WhyAt(year.AddMonths(3), AccountWith(TradesOf(50))));

        // Sold after the night read, it had not finished by it.
        Assert.NotNull(WhyAt(year, AccountWith([.. TradesOf(49), Took("LAST", year.AddDays(-3), 50m, 200, year.AddDays(1), 55m)])));
    }

    [Fact]
    public void AMonthlyStrategysTestIsLookedAtOnceAfterItsTwelveMonths()
    {
        DateOnly[] sessions = [new(2027, 11, 30), new(2027, 12, 2), new(2027, 12, 3)];

        Assert.Equal(new DateOnly(2027, 12, 2), TestEndings.LookOf(TestBegan, sessions));
        Assert.Null(TestEndings.LookOf(TestBegan, sessions[..1]));

        Assert.Null(TestEndings.AfterItsYear(new PromotionConditions(true, true, true)));
        Assert.Equal("It ran its 12 months and was looked at once. It made no more than its rule over the same days.", TestEndings.AfterItsYear(new PromotionConditions(false, false, true)));
        Assert.Equal("It ran its 12 months and was looked at once. It made more than its rule over the same days, but not over the past years.", TestEndings.AfterItsYear(new PromotionConditions(true, false, true)));
        Assert.Equal("It ran its 12 months and was looked at once. It has not run the months a case needs since its rule's version started.", TestEndings.AfterItsYear(new PromotionConditions(true, true, false)));
    }

    static async Task<(int Code, string Said, KeptPhone Phone)> EndingsAt(TemporaryStore store, DateTimeOffset at, bool word)
    {
        var (output, phone) = (new StringWriter(), new KeptPhone());

        return (await TestEndingsRun.RunAsync(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile, store.Root, phone, word, output), output.ToString().ReplaceLineEndings("\n"), phone);
    }

    // The S&P 400's Strong earnings with its test, read after the night of 22 March, its 92nd day with 274 left of its year: it bought DRIB
    // alone, so 1 + 2 x 274 / 92 is 6.96, and it holds what its rule sold on 6 January.
    [Fact]
    public async Task TheRunStopsATestOnlyWithTheWordAndTellsYouInOneMessageAndFindsNoneTheNextTime()
    {
        using var store = await TestsBesideTheirRule();
        var (night, at) = (new DateOnly(2027, 3, 22), new DateTimeOffset(2027, 3, 23, 4, 0, 0, TimeSpan.Zero));
        const string why = "It made 1 trade in its first 3 months. Even at twice that pace it would end its first year with 6, and it needs 50 finished ones before it can be put to you.";

        long Retired() => Scalar(store, "SELECT COUNT(*) FROM candidate_register WHERE event = 'retired';");

        // After the night of 6 January it is sixteen days old, and is read and goes on.
        var young = await EndingsAt(store, at, word: false);

        Assert.Equal((0, "tests-end: 1 of 1 test(s) go on after the night of 2027-01-06 and 0 would stop, and nothing was written. Give '--word' to stop them.\n"), (young.Code, young.Said));

        store.Execute(RowOf("listing", ("ticker", "PULA"), ("session_date", Day(night)), ("reasons", "[]"), ("fired_count", 0), ("plan_at_listing", "{}"), ("shadow_reasons", "[]")));

        var read = await EndingsAt(store, at, word: false);

        Assert.Equal(
            (0, $"  Strong earnings on the S&P 400: Needs higher volume. {why}\ntests-end: 0 of 1 test(s) go on after the night of 2027-03-22 and 1 would stop, and nothing was written. Give '--word' to stop them.\n"),
            (read.Code, read.Said));
        Assert.Equal((0L, 0L), (Retired(), Scalar(store, "SELECT COUNT(*) FROM run_log WHERE stage = 'tests-end';")));
        Assert.Empty(read.Phone.Sent);

        using (NightLock.Take(store.Root, "night-20270323T230000Z"))
        {
            var held = await EndingsAt(store, at, word: true);

            Assert.Equal((0, "tests-end: a night is running, so the tests are read by the next off-peak run\n", 0L), (held.Code, held.Said, Retired()));
        }

        var stopped = await EndingsAt(store, at, word: true);

        Assert.Equal((0, 1L), (stopped.Code, Retired()));
        Assert.EndsWith("tests-end: 0 of 1 test(s) go on after the night of 2027-03-22 and 1 stopped by their own rule; the message sent\n", stopped.Said, StringComparison.Ordinal);
        Assert.Equal(
            [(TestEndingsRun.Title, $"Strong earnings on the S&P 400: Needs higher volume.\n{why}\n\nWhat it holds is sold at the next open. Its record is on the Older versions page.")],
            stopped.Phone.Sent);
        Assert.Equal([$"{TestThatRan}|test stopped by its own rule: {why}"], FamilyRows(store, "SELECT candidate || '|' || evidence FROM candidate_register WHERE event = 'retired';"));
        Assert.Equal(
            ["tests-end-20270322-20270323T040000Z|ok|1|0 of 1 test(s) go on after the night of 2027-03-22 and 1 stopped by their own rule; the message sent"],
            FamilyRows(store, "SELECT run_id || '|' || outcome || '|' || rows_written || '|' || detail FROM run_log WHERE stage = 'tests-end';"));

        // Had it sold DRIB on the day and at the price its rule did, it would have stopped for making its rule's own trades.
        using var same = await TestsBesideTheirRule();
        var live = LiveRuleOf(NewsOrders.Single(order => order.Ticker == "DRIB"));

        same.Execute(string.Join("\n",
        [
            $"DELETE FROM index_rule_trade WHERE candidate = '{TestThatRan}' AND ticker = 'DRIB';", $"DELETE FROM trade_fill WHERE owner = '{TestThatRan}';",
            .. DribCopied(same, live, ("candidate", TestThatRan), ("owner", TestThatRan)),
            RowOf("listing", ("ticker", "PULA"), ("session_date", Day(night)), ("reasons", "[]"), ("fired_count", 0), ("plan_at_listing", "{}"), ("shadow_reasons", "[]")),
        ]));
        Assert.StartsWith($"  Strong earnings on the S&P 400: Needs higher volume. {SameAsItsRuleOnce}\n", (await EndingsAt(same, at, word: false)).Said, StringComparison.Ordinal);

        var again = await EndingsAt(store, at.AddHours(6), word: true);

        Assert.Equal((0, "tests-end: 0 of 0 test(s) go on after the night of 2027-03-22 and 0 stopped by their own rule\n", 1L), (again.Code, again.Said, Retired()));
        Assert.Empty(again.Phone.Sent);
    }

    // The S&P 400's Quality with a test from the same day: read a day short of its year it goes on, at its look it stops, and a look taken
    // once by a run that ended well is taken no more.
    [Fact]
    public async Task AMonthlyStrategysTestIsReadByTheRunOnItsOneNightAlone()
    {
        using var store = await TestsBesideTheirRule();
        var quality = NewsOrders.Single(order => order.Ticker == "QUAB");
        var (eve, look) = (new DateOnly(2027, 12, 20), new DateOnly(2027, 12, 21));

        void Listed(DateOnly night) => store.Execute(string.Join("\n",
            RowOf("listing", ("ticker", "PULA"), ("session_date", Day(night)), ("reasons", "[]"), ("fired_count", 0), ("plan_at_listing", "{}"), ("shadow_reasons", "[]")),
            BarOf("PULA", night, 60m)));

        store.Execute(string.Join("\n",
            $"DELETE FROM candidate_register WHERE candidate = '{TestThatRan}';",
            $"UPDATE candidate_register SET parameters = '{{\"floor\":7,\"valuation\":1,\"trend\":0,\"book\":10,\"sale\":0}}' WHERE candidate = '{LiveRuleOf(quality)}';",
            RowOf(
                "candidate_register",
                ("id", 981), ("candidate", "a mid quality of twenty stocks"), ("rule", quality.Family), ("test", "constructed"), ("evaluator", EvaluatorOf(quality)),
                ("parameters", "{\"floor\":7,\"valuation\":1,\"trend\":0,\"book\":20,\"sale\":0}"), ("evaluator_version", "v"), ("event", "registered"), ("registered_at", "2026-12-20T20:00:00Z"))));

        // The night before its look reads nothing of it, the next session's prices already stored or not.
        Listed(eve);
        store.Execute(BarOf("DIPB", look, 60m));
        Assert.Contains("1 of 1 test(s) go on after the night of 2027-12-20 and 0 would stop", (await EndingsAt(store, new DateTimeOffset(2027, 12, 21, 4, 0, 0, TimeSpan.Zero), word: false)).Said, StringComparison.Ordinal);

        Listed(look);

        var at = new DateTimeOffset(2027, 12, 22, 4, 0, 0, TimeSpan.Zero);
        var looked = await EndingsAt(store, at, word: false);

        Assert.Contains("0 of 1 test(s) go on after the night of 2027-12-21 and 1 would stop", looked.Said, StringComparison.Ordinal);
        Assert.Contains("Quality at a fair price on the S&P 400: Holds more stocks. It ran its 12 months and was looked at once. It made no more than its rule over the same days.", looked.Said, StringComparison.Ordinal);

        // Read a session late, it is still judged on what both had sold by its look: the rule's QUAB had lost a tenth, and its own PULA was
        // sold for half as much again only the day after.
        string Sold(string candidate, string ticker, DateOnly chosen, DateOnly bought, DateOnly sold, double result) => RowOf(
            "quality_holding",
            ("rule", candidate), ("index_code", quality.Index), ("ticker", ticker), ("chosen_on", Day(chosen)), ("buy_close", "60"), ("bought_on", Day(bought)), ("fill", "60"), ("growth", 1.0), ("through", Day(sold)),
            ("ended_on", Day(sold)), ("sale", FormattableString.Invariant($"{60 * (1 + result)}")), ("end_reason", "no longer qualifies"), ("result", result), ("cost", 0.0), ("edge", 0.0), ("sold_on", Day(sold)));

        async Task<string> Late(DateOnly sold)
        {
            using var late = store.Copy();

            late.Execute(string.Join("\n",
                RowOf("listing", ("ticker", "PULA"), ("session_date", Day(look.AddDays(1))), ("reasons", "[]"), ("fired_count", 0), ("plan_at_listing", "{}"), ("shadow_reasons", "[]")),
                BarOf("PULA", look.AddDays(1), 60m), BarOf("DIPB", eve, 60m),
                Sold(LiveRuleOf(quality), "DIPB", OrderThirdDay, eve, look, -0.1), Sold("a mid quality of twenty stocks", "PULA", OrderThirdDay, eve, sold, 0.5)));

            return (await EndingsAt(late, at.AddDays(1), word: false)).Said;
        }

        Assert.Contains("It made no more than its rule over the same days.", await Late(look.AddDays(1)), StringComparison.Ordinal);
        Assert.Contains("It made more than its rule over the same days, but not over the past years.", await Late(look), StringComparison.Ordinal);

        // A run that failed took no look, and one that ended well did.
        void RanOn(string outcome) => store.Execute(RowOf(
            "run_log",
            ("run_id", "tests-end-20271221-20271222T0" + (outcome == "ok" ? "3" : "2") + "0000Z"), ("stage", "tests-end"), ("started_at", "2027-12-22T03:00:00Z"), ("ended_at", "2027-12-22T03:01:00Z"), ("outcome", outcome),
            ("rows_written", 0), ("model_calls", 0), ("network_requests", 0), ("spend", "0")));

        RanOn("failed");
        Assert.Contains("and 1 would stop", (await EndingsAt(store, at, word: false)).Said, StringComparison.Ordinal);

        RanOn("ok");
        Assert.Contains("1 of 1 test(s) go on after the night of 2027-12-21 and 0 would stop", (await EndingsAt(store, at, word: false)).Said, StringComparison.Ordinal);
    }
}
