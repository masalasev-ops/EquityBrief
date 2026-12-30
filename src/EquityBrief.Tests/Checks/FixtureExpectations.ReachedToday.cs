using System.Globalization;
using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Paper;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: every buy has a price, the order changes every night, the latest ideas and Reached today. Each live
// book's buy in its range worked by hand for an open inside it, above it filling on the first and the second session or not
// at all, and under its floor, and through the fill step over a constructed store, a buy kept before the first ranged night
// bought at its open as before; the session's checks reading at 10 am, 3 pm and 4:30 pm in New York and at no other time,
// asking nothing on a holiday and staying under the day's cap over a constructed day of 50 orders and 50 open trades;
// Reached today drawn from constructed quotes in each state before and after the night writes the day, a stop under its price
// never read as a sale; the old Tonight addresses opening Plans; a buy no night's order changes told before its open marked;
// and the off-peak run's guard finding the newest night no run wrote.
// see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
// see: The fill check reads every waiting order and open trade three times a trading day on its own run, a page of symbols a request under the day's cap
// see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
// see: The menu of the latest ideas holds Plans and Reached today, and Tonight's old addresses open Plans
// see: A buy no night's order changes listed before the open it was bought at is marked so on Paper trading
public partial class FixtureExpectations
{
    internal static string[] ReachedClaims =>
    [
        CheckReach.Key(Scope.LimitsTable, "The session's checks"),
        CheckReach.Key(Scope.LimitsTable, "The books' buy range"),
    ];

    internal static string[] ReachedRows =>
    [
        .. SchemaColumns.ReachCheckStoreRows,
        .. ReachedClaims,
        .. Reading.ReadSurface.ReachedScreenRows,
        .. PicksProofRows,
    ];

    static DateTimeOffset InNewYork(DateOnly day, int hour, int minute)
    {
        var local = day.ToDateTime(new TimeOnly(hour, minute));

        return new DateTimeOffset(local, NewYork.GetUtcOffset(local)).ToUniversalTime();
    }

    // A book's buy kept at a close of 100 with a typical daily move of 2: its range 101 to 96, worked by hand.
    [Fact]
    public void ABooksBuyIsWorkedByHandInsideAboveAndUnderItsRangeAndOnTheSecondDay()
    {
        var range = BookRanges.Of(100, 2)!.Value;

        Assert.Equal((101.0, 96.0), (range.Ceiling, range.Floor!.Value));

        // Inside: bought at the first open.
        var inside = BuyRanges.FillOf([100, 100.5], [99, 99.8], 0, range);
        Assert.Equal((1, 100.5), (inside.Fill!.Value.Bar, inside.Fill.Value.Price));

        // Above, its low coming back to the ceiling that session: bought at the ceiling on the first session.
        var first = BuyRanges.FillOf([100, 102], [99, 100.9], 0, range);
        Assert.Equal((1, 101.0), (first.Fill!.Value.Bar, first.Fill.Value.Price));

        // Above both its first open and low, back to the ceiling on the second session: bought there at the ceiling.
        var second = BuyRanges.FillOf([100, 102, 101.6], [99, 101.5, 100.7], 0, range);
        Assert.Equal((2, 101.0), (second.Fill!.Value.Bar, second.Fill.Value.Price));

        // The second session opening under the ceiling: bought at that open.
        var secondOpen = BuyRanges.FillOf([100, 102, 100.9], [99, 101.5, 100.5], 0, range);
        Assert.Equal((2, 100.9), (secondOpen.Fill!.Value.Bar, secondOpen.Fill.Value.Price));

        // Above on both sessions: not bought, above. Under the floor: not bought, below. Its order still standing: waiting.
        Assert.Equal(BuyRanges.Above, BuyRanges.FillOf([100, 102, 103], [99, 101.5, 102], 0, range).NotBought);
        Assert.Equal(BuyRanges.Below, BuyRanges.FillOf([100, 95.5], [99, 95], 0, range).NotBought);
        Assert.True(BuyRanges.FillOf([100, 102], [99, 101.5], 0, range).Waiting);

        // From the first ranged night, the nine live books alone.
        Assert.True(BookRanges.Ranged("quality-500", BookRanges.From));
        Assert.False(BookRanges.Ranged("quality-500", BookRanges.From.AddDays(-1)));
        Assert.False(BookRanges.Ranged("swing-filter", BookRanges.From));

        // The card's words, the plans list's and the order's, in the operator's words.
        Assert.Equal("Buys at the next open if it opens at or under $101.00. If it opens higher, an order waits at $101.00 for 2 days. If it opens under $96.00, there is no trade.", BookRanges.CardWords(101m, 96m));
        Assert.Equal("Buys at up to $101.00", BookRanges.ListWords(101m));

        // A book's card worked from the most it pays: its stop and take-profit moved up by the same distance.
        var card = new PlanlessBuyView(Core.Families.QualityRule.Name, Core.Families.QualityRule.Label, "QQ", null, "Chosen.", "7 of 9", 100m, "at a reshuffle", "#/plans") { Stop = 96m, TakeProfit = new TakeProfitView(108m, TakeProfitSource.Risk) };
        var ranged = card.Ranged(BookRanges.From, 2);

        Assert.Equal((101m, 96m, 97m, 109m, 101m), (ranged.Ceiling!.Value, ranged.Floor!.Value, ranged.Stop!.Value, ranged.TakeProfit!.Price, ranged.Buy!.Value));
        Assert.Null(card.Ranged(BookRanges.From.AddDays(-1), 2).Ceiling);
    }

    // Through the fill step over a constructed store: a Quality rule's five buys kept on the first ranged night and one the
    // night before, each written as the range fills it or says why it did not.
    [Fact]
    public async Task TheFillStepBuysEachLiveBooksBuyInItsRangeAndLeavesAnEarlierBuyAtItsOpen()
    {
        using var store = new TemporaryStore().Migrated();
        var night = BookRanges.From;
        var before = night.AddDays(-1);
        string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        store.Execute("INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES (1, 'the live S&P 500 quality rule', 'quality', 'test', 'quality-500', '{}', 'v', 'registered', NULL, '2026-11-15T00:00:00Z', 'constructed');");

        // Each stock's bars from the night before the first ranged night: its night's close 100 and the sessions after.
        var bars = new Dictionary<string, (double Open, double Low)[]>
        {
            ["INS"] = [(100, 99), (100.5, 99.8), (101, 100), (101, 100)],
            ["TWO"] = [(100, 99), (102, 101.5), (101.6, 100.7), (101, 100)],
            ["BLW"] = [(100, 99), (95, 94), (95, 94), (95, 94)],
            ["NON"] = [(100, 99), (102, 101.5), (103, 102), (104, 103)],
        };
        DateOnly[] sessions = [night, night.AddDays(1), night.AddDays(2), night.AddDays(3)];

        foreach (var (ticker, path) in bars)
        {
            for (var at = 0; at < path.Length; at++)
            {
                store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('{ticker}', '{Day(sessions[at])}', '{Invariant(path[at].Open)}', '{Invariant(path[at].Open + 1)}', '{Invariant(path[at].Low)}', '100', 1000000, 'constructed', '{Day(sessions[at])}T21:00:00Z', '100');");
            }

            store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('{ticker}', '{Day(night)}', 'atr14', 2, 21);");
            store.Execute(
                "INSERT INTO family_trade (candidate, ticker, session_date, family, place, entry, stop, target, risk_moves, reward_to_risk, cap) "
                + $"VALUES ('the live S&P 500 quality rule', '{ticker}', '{Day(night)}', 'quality', 1, '100', '96', '108', 2, 2, 252);");
        }

        // A buy kept the night before the first ranged night, opening above where its range would stand: bought at that open.
        store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('OLD', '{Day(before)}', '100', '101', '99', '100', 1000000, 'constructed', '{Day(before)}T21:00:00Z', '100');");
        store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('OLD', '{Day(night)}', '103', '104', '102.5', '103', 1000000, 'constructed', '{Day(night)}T21:00:00Z', '103');");
        store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('OLD', '{Day(before)}', 'atr14', 2, 21);");
        store.Execute(
            "INSERT INTO family_trade (candidate, ticker, session_date, family, place, entry, stop, target, risk_moves, reward_to_risk, cap) "
            + $"VALUES ('the live S&P 500 quality rule', 'OLD', '{Day(before)}', 'quality', 1, '100', '96', '108', 2, 2, 252);");

        await new TradeFiller(FixedClock.At(InNewYork(night.AddDays(4), 20, 0), SessionZones.UnitedStates), store.DatabaseFile).RunAsync("fill-ranged");

        Assert.Equal(
            [
                $"BLW|||{BuyRanges.NotBoughtWords(BuyRanges.Below)}",
                $"INS|{Day(night.AddDays(1))}|100.5|",
                $"NON|||{BuyRanges.NotBoughtWords(BuyRanges.Above)}",
                $"OLD|{Day(night)}|103|",
                $"TWO|{Day(night.AddDays(2))}|101|",
            ],
            Query(store, "SELECT ticker || '|' || IFNULL(filled_on, '') || '|' || IFNULL(fill, '') || '|' || IFNULL(reason, '') FROM trade_fill ORDER BY ticker;"));
    }

    // The S&P 500's own book of sector heavyweights, which its account reads and no registered rule names: four stocks chosen at
    // January's reshuffle, Monday 4 January 2027, each at a close of 100 with a typical daily move of 2, so ordered at up to 101
    // and not under 96. One opens inside, one is had on its second morning, one opens under the floor, one never comes back to its
    // top price, and a fifth above it has had one morning alone, so it waits. One chosen at December's reshuffle keeps the open it
    // was bought at, over the price its order stated.
    // see: The S&P 500's Sector heavyweights account buys in the range its orders state from the reshuffle of January 2027
    [Fact]
    public async Task TheLargeIndexsHeavyweightsAreBoughtInTheirOrdersRangeFromJanuarysReshuffleAndNotBefore()
    {
        using var store = new TemporaryStore().Migrated();

        void Holding(string ticker, string chosen, params (string On, double Open, double Low)[] sessions)
        {
            foreach (var (on, open, low) in sessions.Prepend((chosen, 100, 99)))
            {
                store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('{ticker}', '{on}', '{Invariant(open)}', '{Invariant(open + 1)}', '{Invariant(low)}', '100', 1000000, 'constructed', '{on}T21:00:00Z', '100');");
            }

            store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('{ticker}', '{chosen}', 'atr14', 2, 21);");
            store.Execute($"INSERT INTO heavyweight_holding (ticker, entered_on, sector, company, entry_close, growth, cut, through) VALUES ('{ticker}', '{chosen}', 'Financials', 'CIK{ticker}', '100', 1.0, '[]', '{chosen}');");
        }

        Holding("OLD", "2026-12-01", ("2026-12-02", 103, 102.5), ("2026-12-03", 103, 102.5));
        Holding("INS", "2027-01-04", ("2027-01-05", 100.5, 99.8), ("2027-01-06", 101, 100));
        Holding("TWO", "2027-01-04", ("2027-01-05", 102, 101.5), ("2027-01-06", 101.6, 100.7));
        Holding("BLW", "2027-01-04", ("2027-01-05", 95, 94), ("2027-01-06", 95, 94));
        Holding("NON", "2027-01-04", ("2027-01-05", 102, 101.5), ("2027-01-06", 103, 102));
        Holding("WAI", "2027-01-04", ("2027-01-05", 102, 101.5));

        await new TradeFiller(FixedClock.At(InNewYork(new DateOnly(2027, 1, 6), 20, 0), SessionZones.UnitedStates), store.DatabaseFile).RunAsync("fill-page-book");

        Assert.Equal(
            [
                "BLW||not bought: opened below its range",
                "INS|2027-01-05|100.5|",
                "NON||not bought: opened above its range",
                "OLD|2026-12-02|103|",
                "TWO|2027-01-06|101|",
            ],
            Query(store, "SELECT ticker || '|' || IFNULL(filled_on || '|' || fill, '') || '|' || IFNULL(reason, '') FROM trade_fill ORDER BY ticker;"));
    }

    // The session's checks at 10 am, 3 pm and 4:30 pm in New York, in winter and summer: a run reads at once whatever second it
    // starts, as the newest check its start has passed or the first where none has, and never waits for a later one; the three
    // starts the scheduler makes one and two seconds past their New York minutes read as the three checks; and a closed day
    // reads nothing.
    // see: A fill check reads at once when it starts as the newest check its start has passed, and no run waits for a later one
    [Fact]
    public void EachCheckReadsAtOnceAsTheNewestCheckItsStartPassedWhateverSecondItStarts()
    {
        foreach (var day in new[] { new DateOnly(2026, 12, 2), new DateOnly(2027, 6, 16) })
        {
            var read = new HashSet<string>(StringComparer.Ordinal);

            for (var minute = 0; minute < 24 * 60; minute++)
            {
                var started = InNewYork(day, minute / 60, minute % 60).AddSeconds(minute % 3);
                var check = ReachChecks.CheckFor(started, NewYork)!.Value;
                var local = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(started, NewYork).DateTime);
                var passed = ReachChecks.Slots.LastOrDefault(slot => slot <= local, ReachChecks.Slots[0]);

                Assert.Equal((started, passed), (check.ReadsAt, check.Slot));
                read.Add(ReachChecks.Key(check.Slot));
            }

            Assert.Equal(["10:00", "15:00", "16:30"], read.Order(StringComparer.Ordinal));

            // The scheduler's three starts, set in New York time, one and two seconds past their minutes.
            Assert.Equal(
                ["10:00", "15:00", "16:30"],
                new[] { (10, 0, 2), (15, 0, 1), (16, 30, 2) }.Select(at => ReachChecks.Key(ReachChecks.CheckFor(InNewYork(day, at.Item1, at.Item2).AddSeconds(at.Item3), NewYork)!.Value.Slot)));
        }

        Assert.Null(ReachChecks.CheckFor(InNewYork(new DateOnly(2026, 12, 25), 10, 0), NewYork));
        Assert.Equal((new DateOnly(2026, 12, 28), new TimeOnly(10, 0)), ReachChecks.NextAfter(InNewYork(new DateOnly(2026, 12, 25), 12, 0), NewYork));

        // The runbook registers the three starts in New York time.
        var runbook = File.ReadAllText(Path.Combine(Repository.Root, "docs", "RUNBOOK.md"));

        Assert.Contains("10:00, 15:00 and 16:30 New York time", runbook, StringComparison.Ordinal);
    }

    // A constructed day of 50 orders and 50 open trades, each trade with a stop and a take-profit: three checks ask 100 stocks
    // each, 300 of the day's 500, in 7 requests a check; and a check left 100 asks by the day's earlier ones asks those alone.
    [Fact]
    public async Task ThreeChecksOverFiftyOrdersAndFiftyTradesStayUnderTheDaysCap()
    {
        using var store = new TemporaryStore().Migrated();
        var day = new DateOnly(2026, 12, 2);
        var watched = new List<Watched>();

        for (var at = 0; at < 50; at++)
        {
            watched.Add(new Watched("GSPC", ReachChecks.Buy, "Bounce in an uptrend on the S&P 500", $"O{at:00}", day.AddDays(-1), null, 50m) { Planned = true });
            watched.Add(new Watched("GSPC", ReachChecks.TakeProfit, "Bounce in an uptrend on the S&P 500", $"T{at:00}", day.AddDays(-5), day.AddDays(-4), 120m));
            watched.Add(new Watched("GSPC", ReachChecks.Stop, "Bounce in an uptrend on the S&P 500", $"T{at:00}", day.AddDays(-5), day.AddDays(-4), 90m));
        }

        var feed = new RecordedLows([.. watched.Select(one => one.Ticker).Distinct().Select(ticker => new DayLow(ticker, InNewYork(day, 9, 45), 100m) { Open = 100m, High = 101m, Last = 100.5m })]);
        var phone = new NtfyMessages(new HttpClient(new RecordedNtfy(HttpStatusCode.OK)) { BaseAddress = new Uri(NtfyMessages.Address) }, null);

        foreach (var slot in ReachChecks.Slots)
        {
            var clock = FixedClock.At(InNewYork(day, slot.Hour, slot.Minute), SessionZones.UnitedStates);

            Assert.Equal(0, await new FillCheck(clock, store.DatabaseFile, feed, phone).RunAsync(day, slot, watched, true, TextWriter.Null));
        }

        Assert.Equal(300, Convert.ToInt32(One(store, "SELECT COUNT(*) FROM (SELECT DISTINCT run_id, ticker FROM reach_check WHERE asked = 1);"), CultureInfo.InvariantCulture));
        Assert.True(300 <= ReachChecks.DayCap);
        Assert.Equal(3, feed.Requests);
        Assert.Equal(7, ReachChecks.Requests(100, EodhdDayLowFeed.Page));
        Assert.Equal(100, ReachChecks.Asked(watched, ReachChecks.DayCap - 100).Count);
        Assert.Empty(ReachChecks.Asked(watched, ReachChecks.DayCap));
    }

    // Reached today from constructed quotes: AAA's buy at 50 reached by a low of 49.50 at the 10 am check, BBB's take-profit at
    // 80 by a high of 81, CCC under its stop of 40 at 39 and DDD's buy at 30 not reached at a low of 31. A stop under its price
    // is read below and sells nothing; one message a stock the first check that sees it reach its price, none again at 3 pm;
    // the rows stay once the night writes the day; and a holiday asks nothing, the page keeping the newest day a check read and
    // saying when the next check runs.
    [Fact]
    public async Task ReachedTodayIsDrawnFromConstructedQuotesInEachStateBeforeAndAfterTheNightWritesTheDay()
    {
        using var store = new TemporaryStore().Migrated();
        var day = new DateOnly(2026, 12, 2);
        Watched[] watched =
        [
            new("GSPC", ReachChecks.Buy, "Bounce in an uptrend on the S&P 500", "AAA", day.AddDays(-1), null, 50m) { Planned = true },
            new("GSPC", ReachChecks.TakeProfit, "New high on the S&P 500", "BBB", day.AddDays(-6), day.AddDays(-5), 80m),
            new("GSPC", ReachChecks.Stop, "New high on the S&P 500", "BBB", day.AddDays(-6), day.AddDays(-5), 70m),
            new("GSPC", ReachChecks.Stop, "Short-term dip on the S&P 500", "CCC", day.AddDays(-4), day.AddDays(-3), 40m),
            new("GSPC", ReachChecks.TakeProfit, "Short-term dip on the S&P 500", "CCC", day.AddDays(-4), day.AddDays(-3), 48m),
            new("GSPC", ReachChecks.Buy, OrderChanges.Picker + " on the S&P 500", "DDD", day.AddDays(-1), null, 30m),
        ];
        var quotes = new RecordedLows(
        [
            new DayLow("AAA", InNewYork(day, 9, 45), 49.5m) { Open = 51m, High = 52m, Last = 50.5m },
            new DayLow("BBB", InNewYork(day, 9, 45), 78m) { Open = 78.5m, High = 81m, Last = 80.2m },
            new DayLow("CCC", InNewYork(day, 9, 45), 38.5m) { Open = 41m, High = 41.5m, Last = 39m },
            new DayLow("DDD", InNewYork(day, 9, 45), 31m) { Open = 32m, High = 33m, Last = 31.5m },
        ]);
        var ntfy = new RecordedNtfy(HttpStatusCode.OK);
        var phone = new NtfyMessages(new HttpClient(ntfy) { BaseAddress = new Uri(NtfyMessages.Address) }, new NtfyTopic("eb-constructed-reached"));

        Assert.Equal(0, await new FillCheck(FixedClock.At(InNewYork(day, 10, 0), SessionZones.UnitedStates), store.DatabaseFile, quotes, phone).RunAsync(day, new TimeOnly(10, 0), watched, true, TextWriter.Null));

        // One message each for AAA's buy and BBB's take-profit; none for CCC under its stop or DDD.
        Assert.Equal(2, ntfy.Sent);

        // CCC's stop read below, never reached, so nothing sells it.
        Assert.Equal("below", (string)One(store, "SELECT state FROM reach_check WHERE ticker = 'CCC' AND kind = 'stop';")!);

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(day, 11, 0), SessionZones.UnitedStates));
        var view = await read.ReachedAsync("GSPC", InNewYork(day, 11, 0), NewYork);

        Assert.Equal("AAA|BBB|CCC|DDD", string.Join("|", string.Concat(view.Buys.Select(row => row.Ticker)), string.Concat(view.TakeProfits.Select(row => row.Ticker)), string.Concat(view.Below.Select(row => row.Ticker)), string.Concat(view.NotYet.Select(row => row.Ticker))));
        Assert.Equal((49.5m, 81m, 39m), (view.Buys[0].Seen!.Value, view.TakeProfits[0].Seen!.Value, view.Below[0].Seen!.Value));
        Assert.Equal((2, 2, new TimeOnly(15, 0)), (view.Orders, view.Trades, view.Next.Slot));

        var page = new SinglePageApp().ReachedRegion(view, Universes.Large);

        Assert.Contains("data-group=\"buy\"", page, StringComparison.Ordinal);
        Assert.Contains("data-group=\"take-profit\"", page, StringComparison.Ordinal);
        Assert.Contains("<b>Below its stop now</b><span>Fell under its stop during the day. The account sells only after a close below it, at the next open; the sector heavyweights, quality and fundamentals sell at that close.</span>", page, StringComparison.Ordinal);
        Assert.Contains("<b>Reached its take-profit</b><span>Rose past its take-profit during the day. The account sells only after a close at or above it, at the next open; the sector heavyweights, quality and fundamentals sell at that close.</span>", page, StringComparison.Ordinal);

        // Before the 4:30 pm check reads the close, each exit says the close decides it.
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(page, "<td data-at-close=\"none\">Not closed yet: the close decides</td>").Count);
        Assert.Contains("<details class=\"grp quiet\" data-group=\"not-yet\">", page, StringComparison.Ordinal);
        Assert.Contains("Last checked at <b>10 am</b> · next check at 3 pm · 2 waiting orders and 2 open trades checked", page, StringComparison.Ordinal);
        Assert.Contains("1 Dec · Bounce in an uptrend", page, StringComparison.Ordinal);
        Assert.Contains("<i class=\"lamp amber\"", page, StringComparison.Ordinal);
        Assert.Contains("href=\"#/plans/AAA?universe=500\">See the plan</a>", page, StringComparison.Ordinal);
        // The trade opens the stock's one page with that trade shown.
        Assert.Contains("href=\"#/chart/BBB?plan=" + OrderStatuses.PlanWord("New high on the S&P 500", day.AddDays(-6)) + "\">See the trade</a>", page, StringComparison.Ordinal);
        Assert.Equal("<p class=\"home-reached\" data-reached=\"2\"><i class=\"lamp\" style=\"--d:12px\" aria-hidden=\"true\"></i>2 stocks reached their price today. <a href=\"#/reached?universe=500\">See Reached today</a></p>", SinglePageApp.HomeReachedLine(view, Universes.Large));

        // At 3 pm AAA still reached: no second message for it.
        Assert.Equal(0, await new FillCheck(FixedClock.At(InNewYork(day, 15, 0), SessionZones.UnitedStates), store.DatabaseFile, quotes, phone).RunAsync(day, new TimeOnly(15, 0), watched, true, TextWriter.Null));
        Assert.Equal(2, ntfy.Sent);

        // The night writes the day: its rows stay, under the day's name.
        store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '2026-12-02', '51', '52', '49.5', '50.5', 1000000, 'constructed', '2026-12-02T21:00:00Z', '50.5');");

        var written = await read.ReachedAsync("GSPC", InNewYork(day, 21, 0), NewYork);
        var after = new SinglePageApp().ReachedRegion(written, Universes.Large);

        Assert.True(written.Written);
        Assert.Contains("data-reached-state=\"written\"", after, StringComparison.Ordinal);
        Assert.Contains("data-group=\"buy\"", after, StringComparison.Ordinal);
        Assert.Equal(string.Empty, SinglePageApp.HomeReachedLine(written, Universes.Large));

        // Christmas: nothing asked, and the page keeps the newest day a check read, naming the next check.
        var asked = quotes.Requests;
        var christmas = new DateOnly(2026, 12, 25);

        Assert.Equal(0, await new FillCheck(FixedClock.At(InNewYork(christmas, 10, 0), SessionZones.UnitedStates), store.DatabaseFile, quotes, phone).RunAsync(christmas, new TimeOnly(10, 0), watched, true, TextWriter.Null));
        Assert.Equal(asked, quotes.Requests);
        Assert.Contains(
            "Recorded by the night's run. The next check is 28 Dec at 10 am ET.",
            new SinglePageApp().ReachedRegion(await read.ReachedAsync("GSPC", InNewYork(christmas, 11, 0), NewYork), Universes.Large),
            StringComparison.Ordinal);

        // A store no check has read: on a closed day the page says when the next check runs.
        using var empty = new TemporaryStore().Migrated();

        Assert.Contains(
            "The market is closed today; the next check is 28 Dec at 10 am ET.",
            new SinglePageApp().ReachedRegion(await new ReadApi(empty.DatabaseFile, FixedClock.At(InNewYork(christmas, 11, 0), SessionZones.UnitedStates)).ReachedAsync("GSPC", InNewYork(christmas, 11, 0), NewYork), Universes.Large),
            StringComparison.Ordinal);

        // With nothing reached the page says so with the last check.
        var none = new ReachedView(day, true, day.AddDays(-1), new TimeOnly(10, 0), (day, new TimeOnly(15, 0)), 1, 0, [], [], [], []);

        Assert.Contains("Nothing reached its price yet today. Last checked at 10 am.", new SinglePageApp().ReachedRegion(none, Universes.Large), StringComparison.Ordinal);
    }

    // The menu holds the latest ideas, Plans and Reached today, and Tonight's old addresses open Plans.
    [Fact]
    public void TheLatestIdeasMenuHoldsPlansAndReachedTodayAndTonightsOldAddressesOpenPlans()
    {
        var shell = System.Text.RegularExpressions.Regex.Replace(new SinglePageApp().Shell("T"), @"\s+", " ");

        Assert.Contains("<button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">Latest ideas</button><div class=\"m-drop\"><a href=\"#/plans\" data-view=\"tonight\">Plans</a><a href=\"#/reached\" data-view=\"reached\">Reached today</a></div>", shell, StringComparison.Ordinal);
        Assert.Contains("} else if (path === '#/tonight') { // Tonight's old addresses open Plans, its own page and a plan of its own. path = '#/plans';", shell, StringComparison.Ordinal);
        Assert.Contains("} else if (path.startsWith('#/tonight/plan/')) { path = '#/plans/' + path.slice('#/tonight/plan/'.length);", shell, StringComparison.Ordinal);
        Assert.DoesNotContain(">Tonight</a>", shell, StringComparison.Ordinal);
        Assert.Equal("/screens/reached", Web.Cloudflare.SiteCopy.ServerRoute("#/reached"));
        Assert.Equal("/screens/tonight?plan=RCL", Web.Cloudflare.SiteCopy.ServerRoute("#/plans/RCL"));
    }

    // A buy listed on or after the first night the order changes were owed is told only by a new order for its stock on its
    // index in its night's lists written before the open it was bought at; Paper trading marks one that was not.
    [Fact]
    public void ABuyNoNightsOrderChangesToldBeforeItsOpenIsMarked()
    {
        var listed = OrderChanges.FirstOwed;
        var open = InNewYork(listed.AddDays(3), 9, 30);
        var told = new Dictionary<(string Index, string Ticker, DateOnly Night), DateTimeOffset>
        {
            [("GSPC", "AAA", listed)] = open.AddHours(-12),
            [("GSPC", "BBB", listed)] = open.AddHours(7),
        };

        Assert.True(OrderChanges.WasTold("GSPC", "AAA", listed, open, told));
        Assert.False(OrderChanges.WasTold("GSPC", "BBB", listed, open, told));
        Assert.False(OrderChanges.WasTold("GSPC", "CCC", listed, open, told));
        Assert.False(OrderChanges.WasTold("MID", "AAA", listed, open, told));
        Assert.True(OrderChanges.WasTold("GSPC", "CCC", listed.AddDays(-1), open, told));

        var trade = new PaperBoughtView("list-pullback", "pullback", "BBB", null, listed, listed.AddDays(3), 50m, 45m, 60m, false, 20, null, null, null, [], null) { Untold = true };
        var page = new MarkRenderer().PaperBought(new PaperPageView([], [trade], [], [], new Core.Cards.PaperNotBought([]), [], null), new PaperLink("500", null, false, null, null, null));

        Assert.Contains("<span class=\"pill pb-untold\" data-untold>Not in the order changes before the open</span>", page, StringComparison.Ordinal);
    }

    // The off-peak run's guard: the newest night no run wrote, and none once a run wrote it; and the picker's process writes the
    // night's order changes in a finally, so a failure before them never skips them.
    [Fact]
    public async Task TheOffPeakGuardFindsTheNewestNightNoRunWroteAndThePickersProcessAlwaysWritesThem()
    {
        using var store = new TemporaryStore().Migrated();

        foreach (var night in new[] { "2026-11-25", "2026-11-27" })
        {
            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '{night}', '10', '11', '9', '10', 1000, 'constructed', '{night}T21:00:00Z', '10');");
        }

        store.Execute("INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES ('order-changes-1', '2026-11-25', 'new', -1, '', '', '', 'None tonight', 0, '2026-11-26T01:00:00Z');");

        Assert.Equal(new DateOnly(2026, 11, 27), await OrderChangesRun.NewestUnwrittenAsync(store.DatabaseFile));

        store.Execute("INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES ('order-changes-2', '2026-11-27', 'new', -1, '', '', '', 'None tonight', 0, '2026-11-28T01:00:00Z');");

        Assert.Null(await OrderChangesRun.NewestUnwrittenAsync(store.DatabaseFile));

        // The newest night's last run failed over what an earlier one wrote, so it is named again until a later run of it ends
        // well; a failure of an earlier night names nothing.
        DateTimeOffset At(int hour) => new(2026, 11, 28, hour, 0, 0, TimeSpan.Zero);

        await OrderChangesRun.RecordFailureAsync(store.DatabaseFile, new DateOnly(2026, 11, 25), At(1), At(1), "an earlier night's");
        Assert.Null(await OrderChangesRun.NewestUnwrittenAsync(store.DatabaseFile));

        await OrderChangesRun.RecordFailureAsync(store.DatabaseFile, new DateOnly(2026, 11, 27), At(2), At(2), "a timeout");
        Assert.Equal(new DateOnly(2026, 11, 27), await OrderChangesRun.NewestUnwrittenAsync(store.DatabaseFile));

        store.Execute("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('order-changes-20261127-20261128T050000Z', 'order-changes', '2026-11-28T05:00:00Z', '2026-11-28T05:01:00Z', 'ok', 1, 0, 0, '0', 'written');");
        Assert.Null(await OrderChangesRun.NewestUnwrittenAsync(store.DatabaseFile));

        // A night's order changes written once are written again after the picks quietly, and a night none were written for in full.
        Assert.True(await OrderChangesRun.WrittenAsync(store.DatabaseFile, new DateOnly(2026, 11, 27)));
        Assert.False(await OrderChangesRun.WrittenAsync(store.DatabaseFile, new DateOnly(2026, 11, 26)));

        var program = SourceStatements.WithoutComments(File.ReadAllText(Path.Combine(Repository.Root, "src/EquityBrief.Worker/Program.cs")));
        var after = program[program.IndexOf("static async Task<int> AfterNightRun", StringComparison.Ordinal)..];
        var picker = program[program.IndexOf("static async Task<int> JudgePickRun", StringComparison.Ordinal)..];

        after = after[..after.IndexOf("static async Task<DateOnly?> NightNamedOrNewestAsync", StringComparison.Ordinal)];
        picker = picker[..picker.IndexOf("static async Task<int> JudgeFactsRun", StringComparison.Ordinal)];

        // After the night, the order changes, then the wait for the surface's drawing, then the proof and the sweep of the main
        // pages; the picker writes them again whatever its picks met, and runs neither the proof nor the sweep.
        Assert.Matches(@"written = await OrderChangesAfter\(session, word: true\);[\s\S]*WaitForTheSurfaceAsync[\s\S]*await PicksProofVerb\(\[\]\);\s*await SiteSweepVerb\(\[EquityBrief\.Core\.Paper\.SiteSweepResult\.MainPagesFlag\], afterNight: true\);", after);
        Assert.Matches(@"finally\s*\{\s*changes = await OrderChangesAfter\(session, word: true, quiet: await EquityBrief\.Worker\.Paper\.OrderChangesRun\.WrittenAsync\(store\.DatabaseFile, session\)\);\s*\}", picker);
        Assert.DoesNotContain("PicksProofVerb", picker, StringComparison.Ordinal);
        Assert.DoesNotContain("SiteSweepVerb", picker, StringComparison.Ordinal);
        Assert.Equal("order-changes --missing", string.Join(' ', EquityBrief.Core.Research.OffPeakSteps.All[0].Arguments));
    }
}
