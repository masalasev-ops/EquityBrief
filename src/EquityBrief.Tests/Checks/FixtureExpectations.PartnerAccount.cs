using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Judge;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;
using DataStore = EquityBrief.Core.Components.Store;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the trained partner's check on the years it never saw, each reading's share of its trees' decisions and
// the pairs it writes grids for, each worked by hand; its top 5 of a constructed night worked by hand, stored once before the
// next open and in no rule's trade; and what the picker learns drawn over a constructed fit with no name, ticker or later date
// in the partner's findings.
// see: The trained partner learns the 2 weeks after each session and is judged against a thousand shuffled scorings of the years it never saw
// see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
public partial class FixtureExpectations
{
    internal static string[] PartnerAccountClaims =>
    [
        CheckReach.Key("15.26 The AI stock picker", "What it learns"),
    ];

    // The rows the trained partner's account and what the picker learns add: the account's catalogue and matrix rows, its
    // store's row and the page's.
    internal static string[] PartnerAccountRows => [.. ComponentAccess.PartnerAccountRows, .. SchemaColumns.PartnerPickStoreRows, .. PartnerAccountClaims];

    [Fact]
    public void ThePartnersCheckItsReadingsSharesAndItsGridPairsAreWorkedByHand()
    {
        // Five check rows scored by the tree over rsi, 1 over 50 and 0 at or under it: in score order the three at 40 made
        // -0.1, -0.1 and 0 and the two at 60 made 0.1 each. The best-scored fifth, one row, made 0.1; the other four a mean of
        // -0.025; so 0.125. A shuffled scoring does as well only where its top place draws a 0.1, two in five, about 400 of
        // 1,000: not told apart from luck.
        PartnerRow[] few =
        [
            PartnerAt(new DateOnly(2015, 3, 2), 60, 0.1),
            PartnerAt(new DateOnly(2016, 3, 1), 60, 0.1),
            PartnerAt(new DateOnly(2016, 6, 1), 40, -0.1),
            PartnerAt(new DateOnly(2017, 3, 1), 40, -0.1),
            PartnerAt(new DateOnly(2018, 3, 1), 40, 0.0),
        ];
        var model = PartnerTree();
        var (top, beaten) = Partner.Checked(model, few, [0, 1, 2, 3, 4]);

        Assert.Equal(0.125, top!.Value, 9);
        Assert.InRange(beaten, 300, 500);
        Assert.Equal(Partner.NotToldFromLuck, Partner.Verdict(top, Partner.Shuffles, beaten));

        // A hundred check rows, the twenty scored highest making 1 each and the eighty under them 0: the top fifth less the rest
        // is 1, and a shuffle does as well only where all twenty land in its top fifth, about one in 5 times 10 to the 20th, so
        // none of 1,000 does: found something. The same shuffles come of the same seed.
        PartnerRow[] many = [.. Enumerable.Range(0, 100).Select(at => PartnerAt(new DateOnly(2016, 1, 4).AddDays(at), at < 20 ? 60 : 40, at < 20 ? 1.0 : 0.0, endedDays: 14))];
        var found = Partner.Checked(model, many, [.. Enumerable.Range(0, 100)]);

        Assert.Equal((1.0, 0), (found.TopLessRest!.Value, found.Beaten));
        Assert.Equal(Partner.FoundSomething, Partner.Verdict(found.TopLessRest, Partner.Shuffles, found.Beaten));
        Assert.Equal(Partner.Checked(model, few, [0, 1, 2, 3, 4]), Partner.Checked(model, few, [0, 1, 2, 3, 4]));

        // The level's edge: 49 of 1,000 shuffles doing as well, with the fit's own 50 of 1,001, is under 0.05; 50 is over it; and
        // a fit with no check is not told apart.
        Assert.Equal(Partner.FoundSomething, Partner.Verdict(0.1, 1000, 49));
        Assert.Equal(Partner.NotToldFromLuck, Partner.Verdict(0.1, 1000, 50));
        Assert.Equal(Partner.NotToldFromLuck, Partner.Verdict(null, 1000, 0));

        // Two trees splitting rsi three times and the volume ratio once: rsi carries 3 of the 4 decisions, the volume ratio 1.
        var two = new TreeModel(
            [PartnerRsi, PartnerVolume],
            0,
            [new ScoreTree([0, 0, 1], [50f, 30f, 2f], [1, ~0, ~2], [2, ~1, ~3], [0, 1, 2, 3], 1), new ScoreTree([0], [60f], [~0], [~1], [0, 1], 1)],
            4,
            -1,
            1,
            "constructed",
            new Dictionary<string, IReadOnlyList<double>>(StringComparer.Ordinal));

        Assert.Equal([(PartnerRsi, 0.75), (PartnerVolume, 0.25)], Partner.Shares(two));

        // The grids a fit writes: its three readings that mattered most, two by two in their order.
        Assert.Equal([(4, 7), (4, 2), (7, 2)], Partner.GridPairs([4, 7, 2, 9]));
        Assert.Equal([(4, 7)], Partner.GridPairs([4, 7]));
        Assert.Empty(Partner.GridPairs([4]));
    }

    // A rule's findings, worked by hand from its line: the readings it bands or ranks by that the partner ranked, with their
    // ranks in the partner's order, and each grid of two readings it both reads.
    [Fact]
    public void ARulesFindingsAreTheReadingsItReadsThatThePartnerRankedAndTheGridsOfTwoItReads()
    {
        var rule = new PickerRule("GSPC", [new IdeaCondition("rsi", 1, 3), new IdeaCondition("beta", 8, 10)], "strength", true, JudgeMenu.Holds[0].Words, JudgeMenu.Whole);

        Assert.Equal(
            "ranked:strength:1;ranked:rsi:4;grid:rsi:strength;grid:beta:rsi",
            PickerRules.Findings(rule, ["strength", "volume_ratio", "return_month", "rsi"], [("volume_ratio", "rsi"), ("rsi", "strength"), ("beta", "rsi")]));
        Assert.Equal(string.Empty, PickerRules.Findings(rule, ["volume_ratio"], [("volume_ratio", "return_month")]));
        Assert.Equal("It reads none of the statistics' findings.", SinglePageApp.FindingsWords(string.Empty));
        Assert.StartsWith("Written before", SinglePageApp.FindingsWords(null), StringComparison.Ordinal);
        Assert.EndsWith(", ranked 4th.", SinglePageApp.FindingsWords("ranked:rsi:4"), StringComparison.Ordinal);

        // What each reading is and what a rank means are said once above the rules: two rules reading the same market-wide
        // reading draw its explanation once, and neither rule's own line says it again.
        var wide = EquityBrief.Core.Ledger.ReadingNames.MarketWide.Order(StringComparer.Ordinal).First();
        string[] findings = [$"ranked:{wide}:2;ranked:rsi:4", $"ranked:{wide}:2;grid:rsi:{wide}"];
        var once = SinglePageApp.ReadingsOnce(findings);

        Assert.Contains("data-readings=\"2\"", once, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(once, Regex.Escape("(the same for every stock that day)")));
        Assert.Single(Regex.Matches(once, Regex.Escape(SinglePageApp.ReadingsOpening)));
        Assert.All(findings, one => Assert.DoesNotContain("the same for every stock", SinglePageApp.FindingsWords(one), StringComparison.Ordinal));
        Assert.Contains(", ranked 2nd", SinglePageApp.FindingsWords(findings[0]), StringComparison.Ordinal);
        Assert.Equal(string.Empty, SinglePageApp.ReadingsOnce([null, string.Empty]));
    }

    // One tree over rsi: 0 at or under 30, 1 to 50, 2 to 70 and 3 over 70.
    static TreeModel PartnerSteps() => new(
        [PartnerRsi, PartnerVolume],
        0,
        [new ScoreTree([0, 0, 0], [50f, 30f, 70f], [1, ~0, ~2], [2, ~1, ~3], [0, 1, 2, 3], 1)],
        4,
        -1,
        1,
        "constructed",
        new Dictionary<string, IReadOnlyList<double>>(StringComparer.Ordinal));

    static readonly DateOnly PartnerNight = new(2026, 12, 1);

    static void PartnerMember(TemporaryStore store, string index, string ticker, double? rsi, decimal close, DateOnly? night = null)
    {
        var on = (night ?? PartnerNight).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var readings = new double?[LedgerReadings.Count];

        readings[PartnerRsi] = rsi;
        readings[PartnerVolume] = 1.0;

        store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('{index}', '{on}', '{ticker}', '{Worker.Ledger.SetupLedger.ReadingsText(readings)}', '{LedgerReadings.Version}', 'night');");
        store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('{ticker}', '{on}', '{close}', '{close}', '{close}', '{close}', 1000, 'eod', '{on}T22:00:00Z');");
        store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('{ticker}', '{on}', '{IndicatorSeries.Atr14}', 2.0, 14);");
    }

    // A constructed night of the S&P 500 and the S&P 400: scored by the partner's stored steps over rsi, A at 80 and B at 75
    // score 3, C at 60 and D at 55 score 2, E at 40 scores 1 and F at 20 scores 0; G holds no rsi and is not scored, and H at 90
    // is marked unreliable that night and skipped. Its top 5, highest first and a tie by the symbol: A, B, C, D and E, each with
    // the night's close and typical move. The S&P 400 has no fit and picks nothing. The night is stored once, a second run
    // adding nothing; a night whose next open has come stores nothing; the table takes inserts alone; and no rule's trade or
    // pick is written.
    [Fact]
    public async Task ThePartnersFivePicksOfAConstructedNightAreWorkedByHandAndItsAccountWritesNoRulesTrade()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute($"INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, model_hash, model, ran_at, horizon) VALUES ('fit-early', 'GSPC', 1, 1, 'h', '{PartnerTree().Canonical()}', '2026-11-20T00:00:00Z', NULL), ('fit-two-weeks', 'GSPC', 1, 1, 'h', '{PartnerSteps().Canonical()}', '2026-11-29T00:00:00Z', 10);");

        foreach (var (ticker, rsi, close) in new (string, double?, decimal)[] { ("A", 80, 101m), ("B", 75, 102m), ("C", 60, 103m), ("D", 55, 104m), ("E", 40, 105m), ("F", 20, 106m), ("G", null, 107m), ("H", 90, 108m) })
        {
            PartnerMember(store, "GSPC", ticker, rsi, close);
        }

        PartnerMember(store, "MID", "M1", 99, 50m);
        store.Execute("INSERT INTO unreliable_mark (run_id, ticker, first_session, last_session, reading, kind, why, marked_at) VALUES ('r', 'H', '2026-12-01', '2026-12-01', 'rsi', 'unreliable', 'w', '2026-12-01T00:00:00.000Z');");

        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 1, 23, 30, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var nextOpen = new DateTimeOffset(2026, 12, 2, 14, 30, 0, TimeSpan.Zero);
        var account = new PartnerAccount(clock, store.DatabaseFile, store.Root, TextWriter.Null, (_, _) => Task.CompletedTask);

        Assert.Equal(5, await account.RunAsync(PartnerNight, nextOpen, "partner-account-1"));
        Assert.Equal(
            ["1|A|3.0|101|2.0|fit-two-weeks", "2|B|3.0|102|2.0|fit-two-weeks", "3|C|2.0|103|2.0|fit-two-weeks", "4|D|2.0|104|2.0|fit-two-weeks", "5|E|1.0|105|2.0|fit-two-weeks"],
            Query(store, "SELECT rank || '|' || ticker || '|' || printf('%.1f', score) || '|' || last_close || '|' || printf('%.1f', typical_move) || '|' || fit_run FROM partner_pick WHERE index_code = 'GSPC' ORDER BY rank;"));
        Assert.Empty(Query(store, "SELECT ticker FROM partner_pick WHERE index_code <> 'GSPC';"));

        // Stored once: a second run on the night adds nothing and says so.
        Assert.Equal(0, await account.RunAsync(PartnerNight, nextOpen, "partner-account-2"));
        Assert.Contains("GSPC: the night's picks are stored already", Query(store, "SELECT detail FROM run_log WHERE run_id = 'partner-account-2';").Single(), StringComparison.Ordinal);

        // A night whose next open came before its picks were stored is never filled in.
        var late = new DateOnly(2026, 12, 2);

        PartnerMember(store, "GSPC", "A", 80, 101m, late);

        var after = new PartnerAccount(FixedClock.At(new DateTimeOffset(2026, 12, 3, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile, store.Root, TextWriter.Null, (_, _) => Task.CompletedTask);

        Assert.Equal(0, await after.RunAsync(late, new DateTimeOffset(2026, 12, 3, 14, 30, 0, TimeSpan.Zero), "partner-account-3"));
        Assert.Empty(Query(store, "SELECT ticker FROM partner_pick WHERE session_date = '2026-12-02';"));

        foreach (var write in new[] { "UPDATE partner_pick SET rank = 9;", "DELETE FROM partner_pick;" })
        {
            Assert.Throws<SqliteException>(() => store.Execute(write));
        }

        // It places no rules' trade: it writes the partner's picks and the run log alone, and no rule's trade, pick or holding
        // holds a row.
        Assert.Equal(
            [DataStore.PartnerPick, DataStore.RunLog],
            PartnerAccount.Access.Stores.Where(touch => (touch.Touch & (Core.Components.Touch.Insert | Core.Components.Touch.Update | Core.Components.Touch.Delete)) != Core.Components.Touch.None).Select(touch => touch.Store));

        foreach (var table in new[] { "family_trade", "index_family_trade", "dip_trade", "index_rule_trade", "taken_trade", "family_pick", "index_family_pick", "dip_pick", "judge_pick" })
        {
            Assert.Equal("0", Query(store, $"SELECT COUNT(*) FROM {table};").Single());
        }
    }

    // What the picker learns over a constructed store: the partner fitted on the S&P 600 over the 2 weeks after, its check's
    // stock-days and verdict, rsi carrying its trees' decisions, its grid; an earlier fit read over the month after drawn as it
    // was written; no rule of the picker's own yet; each part drawn on its own; and nothing in the partner's findings naming a
    // stock or a date from 2019 on.
    [Fact]
    public async Task WhatThePickerLearnsDrawsThePartnersFitWithNoNameTickerOrLaterDate()
    {
        using var store = new TemporaryStore().Migrated();
        var calendar = Weekdays(new DateOnly(2005, 1, 3), new DateOnly(2019, 6, 28));

        PartnerStore(store, calendar, 12);

        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var desk = new PartnerDesk(clock, store.DatabaseFile, store.Root, TextWriter.Null);
        var (train, check) = Partner.Split(await desk.RowsAsync("SML"));

        store.Execute("INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, spread, ran_at) VALUES ('partner-SML-earlier', 'SML', 5000, 2000, 0.02, '2026-11-28T00:00:00Z');");
        Assert.Equal(0, await desk.RunAsync("SML", word: true));

        using var host = new Reading.ReadSurface.Host(store.Root);
        using var client = host.CreateClient();
        var word = Web.App.Universes.ByCode("SML")!.Word;
        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/picker-learns?universe={word}"));

        Assert.Contains("<h1>What it learns, S&P 600</h1>", page, StringComparison.Ordinal);
        Assert.Contains($"<span class=\"k\">Trained on 2005 to 2014</span><b>{train.Count.ToString("#,##0", CultureInfo.InvariantCulture)}</b>", page, StringComparison.Ordinal);
        Assert.Contains($"<span class=\"k\">Checked on 2015 to 2018</span><b>{check.Count.ToString("#,##0", CultureInfo.InvariantCulture)}</b>", page, StringComparison.Ordinal);
        Assert.Contains("data-verdict=\"found\"><span class=\"k\">Verdict</span><b>Found something</b><span class=\"s\">against 1,000 shuffled scorings of the same years: 0 did as well</span>", page, StringComparison.Ordinal);

        // What the picker is told: on the S&P 600, which beat luck, its verdict and count; on the S&P 400, whose fit 187 of
        // 1,000 shuffles did as well, its findings handed over labelled as not shown to beat luck.
        // see: The picker's ask states the trained partner's verdict and shuffle count, and labels findings not shown to beat luck
        // An index whose fit has not been worked says so, naming the strategy once.
        var unfitted = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/picker-learns?universe={Web.App.Universes.ByCode("GSPC")!.Word}"));

        Assert.Contains("data-fit=\"none\">The S&P 500 has no fit of Statistics only, no AI over the 2 weeks after a pick yet.</p>", unfitted, StringComparison.Ordinal);

        store.Execute("INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, ran_at, horizon, top_less_rest, shuffles, beaten) VALUES ('partner-MID-weeks', 'MID', 9000, 3000, '2026-11-29T00:00:00Z', 10, 0.0022, 1000, 187);");

        var mid = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/picker-learns?universe={Web.App.Universes.ByCode("MID")!.Word}"));

        Assert.Contains(SinglePageApp.FoundTold, page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-told=\"luck\"", page, StringComparison.Ordinal);
        Assert.Contains("data-verdict=\"luck\"><span class=\"k\">Verdict</span><b>Not told apart from luck</b><span class=\"s\">against 1,000 shuffled scorings of the same years: 187 did as well</span>", mid, StringComparison.Ordinal);
        Assert.Contains(SinglePageApp.LuckTold, mid, StringComparison.Ordinal);
        Assert.Contains("hands over each finding labelled as not shown to beat luck", SinglePageApp.LuckTold, StringComparison.Ordinal);
        Assert.Contains("data-fit=\"earlier\">The earlier fit, read over the month after, stands as it was written: trained on 5,000 stock-days and checked on 2,000, its top fifth's month +2.0% against its bottom fifth's.", page, StringComparison.Ordinal);
        Assert.Matches("<div class=\"imp\"><div data-reading=\"rsi\">", page);
        Assert.Contains("<div class=\"grid5\" data-grid=\"rsi|volume_ratio\">", page, StringComparison.Ordinal);
        Assert.Equal(25, Regex.Count(page, "<span class=\"c s[1-5]\" data-down"));

        // Each cell's count said as its past cases, never as a key and its value.
        Assert.Equal(25, Regex.Count(page, @"<small>[\d,]+ cases?</small></span>"));
        Assert.DoesNotContain("<small>n=", page, StringComparison.Ordinal);
        Assert.Contains("No rule of its own yet on the S&P 600.", page, StringComparison.Ordinal);

        var findings = string.Concat(Regex.Matches(page, "<section class=\"card\" data-region=\"partner-[a-z]+\">.*?</section>", RegexOptions.Singleline).Select(match => match.Value));

        // A year from 2019 on in any form, a compact date's among them, its cells' raw case counts taken out first.
        Assert.Equal(3, Regex.Count(findings, "data-region=\"partner-"));
        Assert.DoesNotMatch(@"\b[SM]\d{1,2}\b", findings);
        Assert.DoesNotMatch(@"(?<!\d)20(19|2\d)", Regex.Replace(findings, @"data-cases=""\d+""", string.Empty));

        var reviews = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/picker-learns?universe={word}&part=reviews"));
        var rules = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/picker-learns?universe={word}&part=rules"));

        Assert.Contains(SinglePageApp.NoReviewsYet, reviews, StringComparison.Ordinal);
        Assert.DoesNotContain("data-region=\"partner-", reviews, StringComparison.Ordinal);
        Assert.Contains("data-region=\"picker-rules\"", rules, StringComparison.Ordinal);
        Assert.DoesNotContain("data-region=\"partner-", rules, StringComparison.Ordinal);
    }
}
