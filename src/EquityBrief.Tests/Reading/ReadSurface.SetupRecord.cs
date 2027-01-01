using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Loop;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The 22.6 correction of 2026-11-09: a pick's card, on the stock page, beneath its row on Tonight, on Home and on the read-only
// copy, draws its setup's record over the long history beneath its entry check line, read off its running rule's newest test over
// that history as the rule's own page reads it, its years to 2018 beside its years since.
// see: A card draws its rule's record through the one piece its rule's page reads
public partial class ReadSurface
{
    internal static string[] SetupRecordRows =>
    [
        CheckReach.Key("15.18 The decision card", "The setup's record over the long history"),
        CheckReach.Key("15.24 Home", "An idea's record over the long history"),
        CheckReach.Key("15.7 Tonight", "A setup's record on its tile"),
    ];

    const string LongRunOnLarge = "loop-rules-long-GSPC-20261228T040000Z";

    const string LongRunOnMid = "loop-rules-long-MID-20261228T040000Z";

    // A running rule's long test as a run on an index stores it: its trades or months of each year with what they came to over the
    // stocks it is compared with, or why the test did not walk it.
    static void SeedLongTest(TemporaryStore store, string run, string index, string family, (int Year, int Units, double Total)[] years, string? why = null, string standing = "live", string? rule = null)
    {
        var unit = Core.Ledger.BookSetups.IsBook(family) ? LoopProcedures.Points : LoopProcedures.Risks;
        var named = rule ?? "live " + family;

        store.Execute(FormattableString.Invariant($@"
            INSERT INTO loop_rule (run_id, month, index_code, family, rule, standing, words, against, unit, units, passed, why, history) VALUES
                ('{run}', '2026-12', '{index}', '{family}', '{named}', '{standing}', 'the {family} rule as it runs', 'its benchmark', '{unit}', {years.Sum(year => year.Units)}, 0, {(why is null ? "NULL" : "'" + why + "'")}, 'long');"));

        foreach (var (year, units, total) in years)
        {
            store.Execute($@"
                INSERT INTO loop_rule_year (run_id, index_code, family, rule, year, complete, units, total, compared_units, compared_total) VALUES
                    ('{run}', '{index}', '{family}', '{named}', {year}, 1, {units}, {total.ToString("R", CultureInfo.InvariantCulture)}, {units}, 0);");
        }
    }

    // On the S&P 500 an older run and the newest: the pullback lost from 2019 and made before it, with a variant of it that made; the
    // breakout made, its first trade in 2023; the dip over too few; Quality's months. On the S&P 400 the breakout made by a hair, the
    // drift not walked, and the sector heavyweights behind.
    static void SeedLongRecords(TemporaryStore store)
    {
        SeedLongTest(store, "loop-rules-long-GSPC-20261227T060000Z", "GSPC", SetupFamilies.Pullback, [(2019, 999, 499.5)]);
        SeedLongTest(store, LongRunOnLarge, "GSPC", SetupFamilies.Pullback, [(2010, 100, 50)], standing: "variant", rule: "a variant");
        SeedLongTest(store, LongRunOnLarge, "GSPC", SetupFamilies.Pullback, [(2009, 0, 0), (2010, 100, 8), (2019, 1000, -100), (2026, 1933, -263.692)]);
        SeedLongTest(store, LongRunOnLarge, "GSPC", BreakoutRule.Name, [(2010, 0, 0), (2019, 0, 0), (2023, 300, 50), (2026, 217, 46.162)]);
        SeedLongTest(store, LongRunOnLarge, "GSPC", DipRule.Name, [(2020, 12, -0.48)]);
        SeedLongTest(store, LongRunOnLarge, "GSPC", QualityRule.Name, [(2016, 12, 0.06), (2019, 12, 0.036), (2026, 11, 0.033)]);
        SeedLongTest(store, LongRunOnMid, "MID", BreakoutRule.Name, [(2019, 4000, 100), (2026, 567, 55.278)]);
        SeedLongTest(store, LongRunOnMid, "MID", DriftRule.Name, [], why: "no finished setup of it is stored");
        SeedLongTest(store, LongRunOnMid, "MID", HeavyweightRule.Name, [(2019, 12, -0.0264), (2026, 10, -0.022)]);
    }

    // A finished sums run holding how the trades of one rule's half from 2019 were held, and nothing else.
    static void SeedHeld(TemporaryStore store, string index, string family, HeldTradesView held)
    {
        static string Or<T>(T? value) where T : struct, IFormattable => value?.ToString(null, CultureInfo.InvariantCulture) ?? "NULL";

        const string Run = "verdict-sums-20261228T140000Z";

        store.Execute($@"
            INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES
                ('{Run}', 'verdict-sums', '2026-12-28T14:00:00Z', '2026-12-28T15:00:00Z', 'ok', 1, 0, 0, '0', NULL);
            INSERT INTO verdict_account (run_id, index_code, family, half, state, picks, counted, taken, no_cash, skipped, no_trade, weeks, start_value, fund, worked_at, first_bought, held_trades, median_sessions, ended_within, worst_close, reached_target) VALUES
                ('{Run}', '{index}', '{family}', 'recent', 'walked', {held.Trades}, {held.Trades}, {held.Trades}, 0, 0, 0, 0, '100000', 'SPY', '2026-12-28T15:00:00Z', '2019-02-14', {held.Trades}, {Or(held.MedianSessions)}, {Or(held.EndedWithin)}, {Or(held.WorstClose)}, {Or(held.ReachedTarget)});");
    }

    static string Read(string html) => WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", string.Empty));

    [Fact]
    public async Task TheReadHandsEachSetupItsRunningRulesNewestLongTestWithTheYearsBefore2019Apart()
    {
        using var store = new TemporaryStore().Migrated();

        SeedLongRecords(store);

        var records = await Api(store).SetupRecordsAsync();
        var pullback = records.Of("GSPC", SetupFamilies.Pullback)!;

        // The running rule's newest run and neither the older one nor its variant's: 2,933 trades from 2019 at -363.692 in all, and
        // 100 before it at 8, worked by hand.
        Assert.Equal((-0.124, 2933, 2019, 2026, "lost"), (Math.Round(pullback.Lead!.Value, 9), pullback.Units, pullback.From, pullback.Through, pullback.State));
        Assert.Equal((0.08, 100, 2010, null), (pullback.LongLead, pullback.LongUnits, pullback.LongFrom, pullback.NoneBefore));
        Assert.Equal("the pullback rule as it runs", pullback.Words);

        // The breakout's part from 2019 opens on the first year that holds a trade, 2023, and its part to 2018 says it holds none.
        var breakout = records.Of("GSPC", BreakoutRule.Name)!;

        Assert.Equal((517, 2023, "made", 0, null), (breakout.Units, breakout.From, breakout.State, breakout.LongUnits, breakout.LongFrom));
        Assert.Equal("The long test walked no trade of it from 2008 to 2018, so its long record reads its years from 2019 alone.", breakout.NoneBefore);
        Assert.Equal("short", records.Of("GSPC", DipRule.Name)!.State);

        // A book's lead is in points a month: 0.069 over 23 months from 2019, and 0.06 over 12 before.
        var quality = records.Of("GSPC", QualityRule.Name)!;

        Assert.True(quality.Book);
        Assert.Equal((0.30, 23, 0.50, 12, 2016), (Math.Round(quality.Lead!.Value, 9), quality.Units, Math.Round(quality.LongLead!.Value, 9), quality.LongUnits, quality.LongFrom));

        var drift = records.Of("MID", DriftRule.Name)!;

        Assert.Equal(("none", "no finished setup of it is stored", null), (drift.State, drift.Why, drift.Units));
        Assert.Equal("made", records.Of("MID", BreakoutRule.Name)!.State);
        Assert.Equal("lost", records.Of("MID", HeavyweightRule.Name)!.State);
        Assert.Null(records.Of("GSPC", DriftRule.Name));
        Assert.Null(records.Of("SML", SetupFamilies.Pullback));

        // How its trades were held is the sums' own row of its half from 2019, and none before a run of them has worked it.
        Assert.Null(breakout.Held);
        SumsRows(store);
        Assert.Null((await Api(store).SetupRecordsAsync()).Of("GSPC", BreakoutRule.Name)!.Held);
        SeedHeld(store, "GSPC", BreakoutRule.Name, new HeldTradesView(517, 12, 30, -0.4, 0.44));
        Assert.Equal(new HeldTradesView(517, 12, 30, -0.4, 0.44), (await Api(store).SetupRecordsAsync()).Of("GSPC", BreakoutRule.Name)!.Held);

        // The plan the live rule states is walked by a run of its own, whose newest year stands beside its figures, on a setup with
        // no long test as well.
        store.Execute(@"
            INSERT INTO plan_point (run_id, index_code, family, through, setups, picks, live_later_move, live_later_up, live_later_fills) VALUES
                ('old', 'GSPC', 'breakout', '2025-12-30', 10, 5, 0.5, 0.9, 7),
                ('new', 'GSPC', 'breakout', '2026-12-28', 10, 5, 0.0123, 0.54, 480),
                ('new', 'GSPC', 'drift', '2026-12-28', 10, 5, -0.01, 0.4, 90);");

        var moved = await Api(store).SetupRecordsAsync();

        Assert.Equal((0.0123, 0.54, 480, 2026, 517), Moves(moved.Of("GSPC", BreakoutRule.Name)!));
        Assert.Equal((-0.01, 0.4, 90, 2026, null), Moves(moved.Of("GSPC", DriftRule.Name)!));
        Assert.Equal("unread", moved.Of("GSPC", DriftRule.Name)!.State);

        static (double?, double?, int?, int?, int?) Moves(SetupLongRecord record) => (record.LiveMove, record.LiveUp, record.LiveFills, record.LiveThrough, record.Units);
    }

    const string LostTrades = "2,933 trades, each making $0.124 less per $1 risked than the index's other stocks bought the same way, after costs.";

    [Fact]
    public void APicksCardDrawsItsSetupsRecordBeneathItsEntryCheckLineInTheWordsOfEachState()
    {
        var lost = new SetupLongRecord("GSPC", SetupFamilies.Pullback, -0.124, 2933, 2019, 2026);
        var row = new DecisionCardRow("GSPC", EntryNight, SetupFamilies.Pullback, "HAND", 1, 110m, 100m, 130m, "the rule", "{}", "[]", null, Cap: 60, EntryCheck: EntryFlagged());
        var view = CardScreen.View(row, CardContext.None with { LongRecords = new SetupRecords([lost]) });

        Assert.Same(lost, view.LongRecord);

        // The app's card and the read-only copy's: the heading, the years to 2018 holding no trade beside 2019 to 2026 with the trades
        // and the lead in the loss's colour, and the rule's note, beneath the entry check line.
        foreach (var drawn in new[] { new MarkRenderer().DecisionCard(view), new MarkRenderer { Copying = true }.DecisionCard(view) })
        {
            var box = Regex.Match(drawn, "<div class=\"setup-record\".*?class=\"rec-sub\">[^<]*</span></div>", RegexOptions.Singleline).Value;

            Assert.Equal(
                "This setup's record on the S&P 500To 2018, the long testNo trade of it before 2019.2019 to 2026" + LostTrades + "The rule's record over every stock it bought, not this stock's chance.",
                Read(box));
            Assert.Contains("<b class=\"lost\">$0.124 less per $1 risked</b>", box, StringComparison.Ordinal);
            Assert.True(drawn.IndexOf("entry-card-line", StringComparison.Ordinal) < drawn.IndexOf("setup-record", StringComparison.Ordinal));
        }

        Assert.DoesNotContain("setup-record", new MarkRenderer().DecisionCard(CardScreen.View(row, CardContext.None)), StringComparison.Ordinal);

        // Made, to a tenth of a cent as its rule's page says it; its part from its first trade, and its part to 2018 where that holds
        // one; a lead that draws as nothing; a book's months with what they come to in a year; a test that did not walk it; too few
        // trades drawn as their count against the minimum alone; and nothing where no test is stored.
        static string Box(SetupLongRecord record) => Read(MarkRenderer.SetupRecordBox(record));

        var made = new SetupLongRecord("GSPC", BreakoutRule.Name, 0.186, 517, 2023, 2026) { LongLead = 0.08, LongUnits = 1200, LongFrom = 2008 };

        Assert.Contains("2023 to 2026517 trades, each making $0.186 more per $1 risked than the index's other stocks bought the same way, after costs.", Box(made), StringComparison.Ordinal);
        Assert.Contains("2008 to 2018, the long test1,200 trades, each making $0.080 more per $1 risked than the index's other stocks bought the same way, after costs.", Box(made), StringComparison.Ordinal);
        Assert.Contains("<b class=\"made\">$0.186 more per $1 risked</b>", MarkRenderer.SetupRecordBox(made), StringComparison.Ordinal);
        Assert.Contains(
            "517 trades, each making <b class=\"none\">no more and no less per $1 risked</b> than the index's other stocks bought the same way, after costs.",
            MarkRenderer.SetupRecordBox(made with { Lead = -0.0004 }),
            StringComparison.Ordinal);
        Assert.Contains("2019 to 202694 months, each making 0.63 points more than the index's stocks over the same days, after costs. That comes to about 7.6 points a year.", Box(new SetupLongRecord("MID", QualityRule.Name, 0.63, 94, 2019, 2026)), StringComparison.Ordinal);
        Assert.Contains("202646 months, each making 0.13 points less than its own sector's largest stocks over the same days, after costs. That comes to about 1.6 points a year.", Box(new SetupLongRecord("GSPC", HeavyweightRule.Name, -0.13, 46, 2023, 2026)), StringComparison.Ordinal);
        Assert.Contains("2019 to 202612 trades, short of the 20 a record needs.", Box(new SetupLongRecord("GSPC", DipRule.Name, -0.04, 12, 2019, 2026)), StringComparison.Ordinal);
        Assert.Contains("This setup's record on the S&P 400No finished setup of it is stored.", Box(new SetupLongRecord("MID", DriftRule.Name, null, null, 2019, 2026) { Why = "no finished setup of it is stored" }), StringComparison.Ordinal);
        Assert.Equal(string.Empty, MarkRenderer.SetupRecordBox(new SetupLongRecord("MID", DriftRule.Name, null, null, 2019, 2025)));
        Assert.Equal(string.Empty, MarkRenderer.SetupRecordBox(null));
        Assert.Equal(
            ["made", "lost", "same", "same", "short", "none", "unread"],
            new SetupLongRecord[]
            {
                made, lost, made with { Lead = 0.0004 }, new("MID", QualityRule.Name, 0.004, 94, 2019, 2026), made with { Units = 19 }, made with { Units = null, Lead = null, Why = "why" }, made with { Units = null, Lead = null },
            }.Select(record => record.State));

        // From the operator's order of 2026-11-24, items 5 and 7: Home's idea draws it once in its setup's header, both periods
        // under the operator's heading, and on its card one line beneath its entry check line with the way up to the header;
        // a buy no plan sells on Tonight draws the box beneath its entry check line too.
        var home = new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with { Ideas = [new HomeIdea(SetupFamilies.Pullback, "HAND", null, "A dip.", 100m, 90m, 125m, false, null, EntryCheck: EntryFlagged(), LongRecord: lost)], IdeasCount = 1 }, string.Empty);
        var card = Regex.Match(home, "<article class=\"home-idea.*?</article>", RegexOptions.Singleline).Value;
        var header = Regex.Match(home, "<div class=\"idea-setup-h.*?class=\"rec-sub\">[^<]*</span></div>", RegexOptions.Singleline).Value;

        Assert.Equal(
            "Its record on the S&P 500, against buying the index's other stocks the same wayTo 2018, the long testNo trade of it before 2019.2019 to 2026" + LostTrades + "The rule's record over every stock it bought, not any one stock's chance.",
            Read(Regex.Match(header, "<div class=\"setup-record\".*", RegexOptions.Singleline).Value));
        Assert.Contains("Its setup's record: $0.124 less per $1 risked from 2019, 2,933 trades. See it", Read(card), StringComparison.Ordinal);
        Assert.Contains("data-jump=\"idea-setup-pullback\"", card, StringComparison.Ordinal);
        Assert.Contains("id=\"idea-setup-pullback\"", home, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"setup-record\"", card, StringComparison.Ordinal);
        Assert.True(card.IndexOf("entry-card-line", StringComparison.Ordinal) < card.IndexOf("setup-record-short", StringComparison.Ordinal));

        // The heading names the stocks each setup's own test compares it with.
        Assert.Equal(
            ["Its record on the S&P 500, against buying the index's stocks over the same days", "Its record on the S&P 500, against buying its own sector's largest stocks over the same days"],
            new[] { QualityRule.Name, HeavyweightRule.Name }.Select(family => SinglePageApp.HeaderRecordHeading(Universes.Large, family)));

        var buys = new MarkRenderer().TomorrowsBuys([], null, night: EntryNight, planless: [new PlanlessBuyView(ImprovingRule.Name, ImprovingRule.Label, "HAND", null, "Bought.", "8 of 9", 100m, "on its filings", "#/tonight", EntryFlagged(), new SetupLongRecord("GSPC", ImprovingRule.Name, 0.2, 95, 2019, 2026))]);
        var why = Regex.Match(buys, "<td class=\"why\">.*?</td>", RegexOptions.Singleline).Value;

        Assert.Contains("95 months, each making 0.20 points more than the index's stocks over the same days", Read(why), StringComparison.Ordinal);
        Assert.True(why.IndexOf("entry-card-line", StringComparison.Ordinal) < why.IndexOf("setup-record", StringComparison.Ordinal));
    }

    // How the trades of the record went, on the card beneath its record: the share that sold at their take-profit, how long one usually
    // lasted and its typical worst close, each worked over the trades the record counts and said over that many; the two tiles only
    // from 250 of them; a book's holdings in per cent of the buy; and nothing of either before the sums have worked them.
    // see: A card draws its rule's record through the one piece its rule's page reads
    [Fact]
    public void ACardSaysHowItsRecordsTradesWentOverTheSameTradesTheRecordCounts()
    {
        static string Section(SetupLongRecord record)
        {
            var row = new DecisionCardRow(record.Index, EntryNight, record.Family, "HAND", 1, 110m, 100m, 130m, "the rule", "{}", "[]", null, Cap: 60);
            var drawn = new MarkRenderer().DecisionCard(CardScreen.View(row, CardContext.None with { LongRecords = new SetupRecords([record]) }));

            return Regex.Match(drawn, "<section class=\"card-record.*?</section>", RegexOptions.Singleline).Value;
        }

        var record = new SetupLongRecord("GSPC", BreakoutRule.Name, 0.186, 517, 2023, 2026) { Words = "the breakout rule as it runs", Held = new HeldTradesView(517, 12, 30, -0.4, 0.44) };
        var whole = Section(record);

        Assert.StartsWith("<section class=\"card-record\" data-trades=\"517\" data-units=\"517\"><h5>How this setup has done</h5>", whole, StringComparison.Ordinal);
        Assert.Contains("<p class=\"record-said\" data-reached=\"0.44\">Of its 517 trades in 2023 to 2026, 44% sold at their take-profit.</p>", whole, StringComparison.Ordinal);
        Assert.Contains("<div class=\"plan-tile\" data-tile=\"held\" data-median=\"12\" data-held=\"30\"><span class=\"tile-label\">Usually over in</span><b>12 trading days</b><span class=\"tile-under\">three in four over within 30</span>", whole, StringComparison.Ordinal);
        Assert.Contains("<div class=\"plan-tile\" data-tile=\"worst\" data-worst=\"-0.4\"><span class=\"tile-label\">Typical worst close</span><b>40% of the way to the stop</b>", whole, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"card-caution\">{WebUtility.HtmlEncode(MarkRenderer.RecordIsTheRules)} {MarkRenderer.RecordReadsHigh}</p>".Replace("&#39;", "'", StringComparison.Ordinal), whole.Replace("&#39;", "'", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("The setup's settings: ", Read(whole), StringComparison.Ordinal);
        Assert.DoesNotContain("HAND", whole, StringComparison.Ordinal);

        // A trade short of 250 draws neither tile and says from how many they are drawn; no take-profit named, the count alone.
        var few = Section(record with { Units = 249, Held = record.Held! with { Trades = 249, ReachedTarget = null } });

        Assert.Contains("It finished 249 trades in 2023 to 2026.", Read(few), StringComparison.Ordinal);
        Assert.Contains("How long they lasted and how low they went are drawn once it has 250 of them.", Read(few), StringComparison.Ordinal);
        Assert.DoesNotContain("plan-tile", few, StringComparison.Ordinal);

        // A book's months hold holdings, each in per cent of its buy.
        var book = Section(new SetupLongRecord("MID", QualityRule.Name, 0.63, 94, 2019, 2026) { Held = new HeldTradesView(1311, 64, 126, -7.25, 0.31) });

        Assert.Contains("Of its 1,311 holdings in 2019 to 2026, 31% sold at their take-profit.", Read(book), StringComparison.Ordinal);
        Assert.Contains("<b>-7.3% from the buy</b><span class=\"tile-under\">the median of each holding", book.Replace("&#39;", "'", StringComparison.Ordinal), StringComparison.Ordinal);

        // Not worked yet; not walked; and no test stored, a rule standing at an approved change naming it.
        Assert.Contains("How its trades went is worked by the job that follows each monthly run.", Read(Section(record with { Held = null })), StringComparison.Ordinal);
        Assert.Contains("No finished setup of it is stored.", Read(Section(record with { Units = null, Lead = null, Why = "no finished setup of it is stored" })), StringComparison.Ordinal);
        Assert.Contains("No record yet: the setup's record is drawn once a monthly run has tested it over the past years.", Read(Section(record with { Units = null, Lead = null })), StringComparison.Ordinal);
    }

    // The 22.6 correction of 2026-11-09's next: each setup's tile on Tonight ends on its record, in each state's words worked by
    // hand and read back off the S&P 400's tiles.
    // see: Each setup's tile on Tonight ends on its record over the long history with its plan as it stands
    [Fact]
    public async Task EachSetupsTileOnTonightEndsOnItsRecordInTheWordsOfEachState()
    {
        Assert.Equal("2019 to 2026 on the S&P 500: " + LostTrades, Read(MarkRenderer.TileRecordLine(new SetupLongRecord("GSPC", SetupFamilies.Pullback, -0.124, 2933, 2019, 2026))));
        Assert.Contains("<b class=\"lost\">$0.124 less per $1 risked</b>", MarkRenderer.TileRecordLine(new SetupLongRecord("GSPC", SetupFamilies.Pullback, -0.124, 2933, 2019, 2026)), StringComparison.Ordinal);
        Assert.Contains("<b class=\"made\">$0.186 more per $1 risked</b>", MarkRenderer.TileRecordLine(new SetupLongRecord("GSPC", BreakoutRule.Name, 0.186, 517, 2023, 2026)), StringComparison.Ordinal);
        Assert.Equal("No record yet: no finished setup of it is stored.", Read(MarkRenderer.TileRecordLine(new SetupLongRecord("GSPC", QualityRule.Name, null, null, 2019, 2026) { Why = "no finished setup of it is stored" })));
        Assert.Equal("2019 to 2026 on the S&P 500: 12 trades, short of the 20 a record needs.", Read(MarkRenderer.TileRecordLine(new SetupLongRecord("GSPC", DipRule.Name, -0.04, 12, 2019, 2026))));
        Assert.Equal(string.Empty, MarkRenderer.TileRecordLine(new SetupLongRecord("MID", DriftRule.Name, null, null, 2019, 2025)));

        using var store = UniversesStore();

        SeedLongRecords(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var tonight = await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400");

        // From 24.46 each setup's record stands in its row of the setups' table, the fifth cell.
        string Row(string family) => Regex.Match(tonight, $"<tr class=\"st-row[^\"]*\" data-setup=\"{family}\".*?</tr>", RegexOptions.Singleline).Value;
        string Tile(string family) => Regex.Matches(Row(family), "<td>(.*?)</td>", RegexOptions.Singleline)[4].Groups[1].Value;

        // The breakout made by a hair; the sector heavyweights' months behind; the drift says why its test did not walk it; and the
        // pullback, which the run did not test there, draws no line.
        Assert.EndsWith("2019 to 2026 on the S&P 400: 4,567 trades, each making $0.034 more per $1 risked than the index's other stocks bought the same way, after costs.", Read(Tile(BreakoutRule.Name)), StringComparison.Ordinal);
        Assert.EndsWith("22 months, each making 0.22 points less than its own sector's largest stocks over the same days, after costs. That comes to about 2.6 points a year.", Read(Tile(HeavyweightRule.Name)), StringComparison.Ordinal);
        Assert.EndsWith("No record yet: no finished setup of it is stored.", Read(Tile(DriftRule.Name)), StringComparison.Ordinal);
        Assert.DoesNotContain("tile-record", Tile(SetupFamilies.Pullback), StringComparison.Ordinal);
        Assert.NotEqual(string.Empty, Row(SetupFamilies.Pullback));
    }

    [Fact]
    public async Task TheStockPageTonightsRowAndAMonthlyBooksBuyDrawTheRecordReadOffTheStore()
    {
        // The S&P 400's night: M1 listed under the breakout with its card stored, and M2 bought by the sector heavyweights.
        using var store = UniversesStore();

        SeedLongRecords(store);
        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap) VALUES " +
            $"('MID', '{IndexNight}', 'breakout', 'M1', 1, '50', '47', NULL, 'the rule', '{{}}', '[]', NULL, 63), " +
            $"('MID', '{IndexNight}', 'heavyweight', 'M2', 1, '50', NULL, NULL, 'the book', '{{}}', '[]', NULL, NULL);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        const string Made = "2019 to 20264,567 trades, each making $0.034 more per $1 risked than the index's other stocks bought the same way, after costs.";

        var page = await client.GetStringAsync($"/screens/name/M1/{IndexNight}");

        Assert.Contains("This setup's record on the S&P 400", Read(page), StringComparison.Ordinal);
        Assert.Contains(Made, Read(page), StringComparison.Ordinal);

        var tonight = await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400");
        var fold = PlanArticle(tonight, "new", "M1");

        Assert.Contains(Made, Read(fold), StringComparison.Ordinal);

        // The sector heavyweights' holding bought at the night's reshuffle, its card on the book's card.
        var held = Regex.Match(tonight, "<div class=\"decision-card\"[^>]*data-family=\"heavyweight\" data-ticker=\"M2\".*?class=\"rec-sub\"", RegexOptions.Singleline).Value;

        Assert.Contains("22 months, each making 0.22 points less than its own sector's largest stocks over the same days", Read(held), StringComparison.Ordinal);
    }

    // Every strategy on every index: its card, the read-only copy's, Home's header and its tile count the trades its own page counts and
    // say its lead in that page's words, whether it made, lost, held nothing before 2019 or was a book's months; and the sweep, which
    // holds each box to its strategy's page as it drew both, finds a count or a lead planted otherwise and nothing before.
    // see: A card draws its rule's record through the one piece its rule's page reads
    [Fact]
    public void EveryStrategysCardOnEveryIndexCountsWhatItsOwnPageCountsAndTheSweepFindsOneThatDoesNot()
    {
        string[] families = [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, QualityRule.Name, ImprovingRule.Name, HeavyweightRule.Name];
        var pages = new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal);
        var cards = new List<string>();
        var held = 0;

        static SiteSweep.Drawn Page(string address, string html) => new(address, string.Empty, string.Empty, 200, html, TimeSpan.Zero, true);

        foreach (var (index, on) in Universes.Offered.Select((index, on) => (index, on)))
        {
            foreach (var (family, at) in families.Select((family, at) => (family, at)))
            {
                var book = Core.Ledger.BookSetups.IsBook(family);
                var before = (at + on) % 3 == 0 ? 0 : (1000 * (at + 1)) + on;
                var since = (1100 * (at + 1)) + (7 * on);
                var rule = new Core.Paper.RuleTestRow("run", "2026-12", family, "live " + family, "live", "words", "its benchmark", book ? LoopProcedures.Points : LoopProcedures.Risks, before + since, 40, 0.4, false, false, 9, 4, 1.0, true, false, null);
                Core.Paper.RuleTestYearRow Year(int year, int units, double each) => new(family, rule.Rule, year, true, units, units * each, units, 0);

                var own = PaperLongVerdict.Of(index.Code, rule, [Year(2017, before, 0.0123), Year(2019, 0, 0), Year(2021, since, (at % 2 == 0 ? -0.0321 : 0.0456) + (on * 0.001))]);
                var record = SetupLongRecord.Of(index.Code, own, null);
                var ruled = MarkRenderer.LongRecord(own, null);
                var row = new DecisionCardRow(index.Code, EntryNight, family, "HAND", 1, 110m, 100m, 130m, "the rule", "{}", "[]", null, Cap: 60);
                var card = new MarkRenderer().DecisionCard(CardScreen.View(row, CardContext.None with { LongRecords = new SetupRecords([record]) }));
                var stated = Regex.Match(Read(ruled), "From 2021 on: (?<said>.*?, after costs)\\.").Groups["said"].Value;

                Assert.StartsWith(since.ToString("N0", CultureInfo.InvariantCulture) + (book ? " months" : " trades"), stated, StringComparison.Ordinal);

                foreach (var drawn in new[]
                {
                    card,
                    new MarkRenderer { Copying = true }.DecisionCard(CardScreen.View(row, CardContext.None with { LongRecords = new SetupRecords([record]) })),
                    MarkRenderer.PeriodsBox(record, SinglePageApp.HeaderRecordHeading(index, family), MarkRenderer.HeaderRecordNote),
                    MarkRenderer.TileRecordLine(record),
                })
                {
                    Assert.Contains(stated, Read(drawn), StringComparison.Ordinal);
                    held++;
                }

                pages[SiteSweep.RulePageOf(family, index)] = Page(SiteSweep.RulePageOf(family, index), ruled);
                cards.Add(card);
            }
        }

        Assert.Equal((18, 18 * 4), (cards.Count, held));

        string[] Found(string html) => [.. SiteSweep.RecordsAcross(Page("#/home", html), pages)];

        var every = string.Concat(cards);

        Assert.Empty(Found(every));
        Assert.True(SiteSweep.DrawsRecord(every));

        // The breakout's 2,200 trades on the S&P 500 drawn as another count, its lead drawn otherwise, and the pullback's page gone from
        // the sweep, which holds a box to no page it did not draw.
        var breakout = cards[1];

        Assert.Equal(["Breakout's record on the S&P 500 counts 1,928 from 2019 where its own page counts 2,200"], Found(breakout.Replace("data-units=\"2200\"", "data-units=\"1928\"", StringComparison.Ordinal)));
        Assert.StartsWith("Breakout's record on the S&P 500 says \"2,200 trades, each making $0.047 more per $1 risked", Assert.Single(Found(breakout.Replace("$0.046 more", "$0.047 more", StringComparison.Ordinal))), StringComparison.Ordinal);
        pages.Remove(SiteSweep.RulePageOf(BreakoutRule.Name, Universes.Large));
        Assert.Empty(Found(breakout.Replace("data-units=\"2200\"", "data-units=\"1928\"", StringComparison.Ordinal)));
    }

    // The most pages the check of every page draws is the number its decision states.
    [Fact]
    public void ThePageCheckDrawsUpToTheNumberOfPagesItsDecisionStates() =>
        Assert.Contains(
            FormattableString.Invariant($"**The check of every page draws up to {SiteSweep.Bound:N0} pages and names as one finding what lies past them**"),
            File.ReadAllText(Path.Combine(Repository.Root, "docs", "DECISIONS.md")),
            StringComparison.Ordinal);

    // No card says it has no record yet beside its record: a line saying so planted in the breakout's row of Plans' table of strategies,
    // whose record stands there, is found on that page; the drift's own, which draws no record, is none, and neither is one planted
    // beside a record short of the trades it needs.
    [Fact]
    public async Task ThePageCheckFindsACardSayingItHasNoRecordYetBesideItsRecord()
    {
        const string None = "<p class=\"degraded\">No record yet: the strategy's record is drawn once a monthly run has tested it.</p>";
        const string Made = "<span class=\"tile-record\" data-record=\"made\">";

        using var store = UniversesStore();

        SeedLongRecords(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400");

        Assert.Single(Regex.Matches(page, Regex.Escape(Made)));
        Assert.True(SiteSweep.SaysNoRecord(page));
        Assert.Empty(SiteSweep.NoRecordBesideOne(page));
        Assert.Equal(["Breakout is said to have no record yet beside its record"], SiteSweep.NoRecordBesideOne(page.Replace(Made, None + Made, StringComparison.Ordinal)));
        Assert.Empty(SiteSweep.NoRecordBesideOne(page.Replace(Made, None + "<span class=\"tile-record\" data-record=\"short\">", StringComparison.Ordinal)));

        var clean = await SweepAsync(store);
        var planted = await SweepAsync(store, (route, status, body) => Task.FromResult((status, body.Replace(Made, None + Made, StringComparison.Ordinal))));

        Assert.DoesNotContain(clean.Findings, finding => finding.Words.Contains("no record yet beside its record", StringComparison.Ordinal));
        Assert.Contains(planted.Findings, finding => finding.Page == "Plans (#/plans?universe=400)" && finding.Words == "Breakout is said to have no record yet beside its record");
    }
}
