using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Returns;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, the 12.2 correction on the operator's ruling of 2026-09-27: a name's "On the list before" and the
// trade line, read off the rendered pages over constructed stores. A trade is a
// name the swing filter passed on a night it listed, on the plan that night's trade gate read, so the store
// holds a version 2 night reading the nearest bands and a version 3 night reading section 10's plan, each
// row carrying both plans with an outcome on each, a member one gate short with a plan and an outcome, and
// an evening the reasons listed with a row the filter passed.
// see: Every trade the live list recommended is shown, and their share waits for the minimum the reason records wait for
public partial class ReadSurface
{
    // The claims the screen, the region, the mark and section 18's two rows made, which the phase 12 pair names as landed beyond
    // its prediction; the screen's rows are taken out with it and this check reaches the rest.
    internal static readonly string[] PastPicksClaims =
    [
        CheckReach.Key("15.5 The mark vocabulary", "Trade line"),
        CheckReach.Key("15.9 Name", "On the list before"),
        CheckReach.Key("15.17 Past picks", "How the running revisions' picks have done, the trades listed with the nights they were listed on"),
        CheckReach.Key("15.17 Past picks", "How the running revisions' picks have done, how many are still open and how many finished"),
        CheckReach.Key("15.17 Past picks", "How the running revisions' picks have done, how many reached the target and how many were stopped out or ran out of time"),
        CheckReach.Key("15.17 Past picks", "How the running revisions' picks have done, a line saying how many carry no outcome row"),
        CheckReach.Key("15.17 Past picks", "How the running revisions' picks have done, below the minimum a dashed outline stating the trades decided at the target or the stop and their listing nights against the numbers needed with no share"),
        CheckReach.Key("15.17 Past picks", "How the running revisions' picks have done, at or above it a bar of the finished trades in three steps of one neutral hue with a line at the decided trades' average break-even"),
        CheckReach.Key("15.17 Past picks", "How the running revisions' picks have done, the share that reached the target first beside the share needed to break even and the average result in multiples of the risk taken, the three always together"),
        CheckReach.Key("15.17 Past picks", "How the running revisions' picks have done, a key saying how to read it"),
        CheckReach.Key("15.17 Past picks", "Filters, a chip for all and one for each status a trade can stand in with its count"),
        CheckReach.Key("15.17 Past picks", "Filters, none by setup"),
        CheckReach.Key("15.17 Past picks", "Every trade, newest first"),
        CheckReach.Key("15.17 Past picks", "Every trade, a line above the rows stating how many are shown of how many were listed"),
        CheckReach.Key("15.17 Past picks", "Every trade, the night listed"),
        CheckReach.Key("15.17 Past picks", "Every trade, the stock with a link to its page for that night"),
        CheckReach.Key("15.17 Past picks", "Every trade, the buy and the stop and the target"),
        CheckReach.Key("15.17 Past picks", "Every trade, the trade line"),
        CheckReach.Key("15.17 Past picks", "Every trade, the status in words"),
        CheckReach.Key("15.17 Past picks", "Every trade, the sessions held to its resolution or to the newest night"),
        CheckReach.Key("15.17 Past picks", "Every trade, the result as a signed multiple of the risk or open"),
        CheckReach.Key("15.17 Past picks", "Every trade, a key saying how to read the trade line and that the lists' trades appear here, a registered variant's own being its account's trade log"),
        CheckReach.Key(Scope.FailureTable, "No trade listed yet"),
        CheckReach.Key(Scope.FailureTable, "A trade whose outcome row is missing"),
    ];

    const string PicksReasonsEvening = "2026-09-23";
    const string PicksVersionTwoNight = "2026-09-24";
    const string PicksVersionThreeNight = "2026-09-28";
    const string PicksNewest = "2026-09-30";

    // One member's swing filter row on a night: every gate as given, both swing plans entered at the
    // night's close, and the rank among the names passing.
    static void PickGate(TemporaryStore store, string session, string version, string ticker, bool passed, int? rank, string entry, string swingStop, string swingTarget, string clearStop, string clearTarget)
    {
        store.Execute(
            "INSERT OR IGNORE INTO membership (index_code, ticker, joined, \"left\", observed_at, name) " +
            $"VALUES ('GSPC', '{ticker}', '2025-01-02', NULL, '2025-01-02T00:00:00Z', '{ticker} Company');");
        store.Execute(
            "INSERT INTO gate_result (ticker, session_date, version, code, market, trend, setup, family, trigger_pass, trigger_event, trade, " +
            "swing_entry, swing_stop, swing_target, clear_stop, clear_target, exclusions, passed, rank, gates) " +
            $"VALUES ('{ticker}', '{session}', '{version}', 'code', 1, 1, 1, 'pullback', {(passed ? 1 : 0)}, 1, 1, " +
            $"'{entry}', '{swingStop}', '{swingTarget}', '{clearStop}', '{clearTarget}', '[]', {(passed ? 1 : 0)}, {(rank is { } at ? at.ToString(CultureInfo.InvariantCulture) : "NULL")}, '{{\"gates\":[],\"notes\":[]}}');");
    }

    // A plan's forward return on one horizon: an outcome with the session it resolved on, the return from the
    // buy and the bar the plan set, or none of them while the trade is open.
    static void PickOutcome(TemporaryStore store, string session, string ticker, string horizon, string? outcome, string? resolvedOn = null, double? returned = null, double? breakEven = null) =>
        store.Execute(
            "INSERT INTO forward_return (ticker, session_date, horizon, outcome, resolved_on, return_pct, base_rate, break_even) " +
            $"VALUES ('{ticker}', '{session}', '{horizon}', {Quoted(outcome)}, {Quoted(resolvedOn)}, {Real(returned)}, NULL, {Real(breakEven)});");

    static void PickBar(TemporaryStore store, string ticker, string session, string close) =>
        store.Execute(
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) " +
            $"VALUES ('{ticker}', '{session}', '{close}', '{close}', '{close}', '{close}', 1000, 'test', '{session}T21:00:00Z', '{close}');");

    static void PickListing(TemporaryStore store, string ticker, string session) =>
        store.Execute(
            "INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons, band_strength) " +
            $"VALUES ('{ticker}', '{session}', '{ReasonsJson(0)}', 0, '{{}}', '{{\"candidates\":[],\"skipped\":[]}}', 0);");

    static string Quoted(string? text) => text is null ? "NULL" : $"'{text}'";

    static string Real(double? value) => value is { } held ? held.ToString("R", CultureInfo.InvariantCulture) : "NULL";

    // The constructed store. Version 2 reads the plan at the nearest bands and version 3 section 10's plan.
    //
    // The version 2 night, every plan entered at 100 with the nearest bands at 96 and 110 and section 10's at
    // 98 and 108: PA first on the list, reaching the nearest bands' target on 2026-09-28 at +10%, and PB second,
    // stopped out on 2026-09-25 at -5%, each with section 10's plan decided the other way, which is a
    // candidate's plan on that night; and PF, one gate short, whose plan reached its target.
    //
    // The version 3 night, every plan entered at 50 with the nearest bands at 48 and 56 and section 10's at 47
    // and 58: PC first, open, closing at 52 on the newest night; PD second, run out of time on 2026-09-30 at +2%;
    // and PE third, whose section 10 outcome row is missing. Each carries a decided outcome on the nearest
    // bands' plan, which is a candidate's plan from version 3.
    //
    // And PG, which the filter passed on an evening the reasons listed, whose plan reached its target.
    static TemporaryStore PicksStore()
    {
        var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO filter_version (version, settings, opened_at, closed_at, evidence) VALUES " +
            "('2', '{\"trade\":\"swing\"}', '2026-09-20T00:00:00Z', '2026-09-27T00:00:00Z', 'test'), " +
            "('3', '{\"trade\":\"clear\"}', '2026-09-27T00:00:00Z', NULL, 'test');");
        store.Execute($"INSERT INTO list_rule (session_date, rule) VALUES ('{PicksVersionTwoNight}', 'filter'), ('{PicksVersionThreeNight}', 'filter');");

        PickGate(store, PicksVersionTwoNight, "2", "PA", passed: true, 1, "100", "96", "110", "98", "108");
        PickGate(store, PicksVersionTwoNight, "2", "PB", passed: true, 2, "100", "96", "110", "98", "108");
        PickGate(store, PicksVersionTwoNight, "2", "PF", passed: false, null, "100", "96", "110", "98", "108");
        PickOutcome(store, PicksVersionTwoNight, "PA", ForwardReturnSeries.Swing, ForwardReturnSeries.Win, "2026-09-28", 10, 28.5714);
        PickOutcome(store, PicksVersionTwoNight, "PA", ForwardReturnSeries.Clear, ForwardReturnSeries.Loss, "2026-09-25", -2, 25);
        PickOutcome(store, PicksVersionTwoNight, "PB", ForwardReturnSeries.Swing, ForwardReturnSeries.Loss, "2026-09-25", -5, 28.5714);
        PickOutcome(store, PicksVersionTwoNight, "PB", ForwardReturnSeries.Clear, ForwardReturnSeries.Win, "2026-09-28", 8, 25);
        PickOutcome(store, PicksVersionTwoNight, "PF", ForwardReturnSeries.Swing, ForwardReturnSeries.Win, "2026-09-28", 10, 28.5714);

        PickGate(store, PicksVersionThreeNight, "3", "PC", passed: true, 1, "50", "48", "56", "47", "58");
        PickGate(store, PicksVersionThreeNight, "3", "PD", passed: true, 2, "50", "48", "56", "47", "58");
        PickGate(store, PicksVersionThreeNight, "3", "PE", passed: true, 3, "50", "48", "56", "47", "58");
        PickOutcome(store, PicksVersionThreeNight, "PC", ForwardReturnSeries.Clear, null);
        PickOutcome(store, PicksVersionThreeNight, "PC", ForwardReturnSeries.Swing, ForwardReturnSeries.Loss, "2026-09-29", -4, 25);
        PickOutcome(store, PicksVersionThreeNight, "PD", ForwardReturnSeries.Clear, ForwardReturnSeries.Unresolved, "2026-09-30", 2, 27.2727);
        PickOutcome(store, PicksVersionThreeNight, "PD", ForwardReturnSeries.Swing, ForwardReturnSeries.Win, "2026-09-30", 12, 25);
        PickOutcome(store, PicksVersionThreeNight, "PE", ForwardReturnSeries.Swing, ForwardReturnSeries.Win, "2026-09-29", 12, 25);

        PickGate(store, PicksReasonsEvening, "2", "PG", passed: true, 1, "100", "96", "110", "98", "108");
        PickOutcome(store, PicksReasonsEvening, "PG", ForwardReturnSeries.Swing, ForwardReturnSeries.Win, "2026-09-25", 10, 28.5714);

        foreach (var (ticker, session, close) in new[]
        {
            ("PA", PicksVersionTwoNight, "100"), ("PA", "2026-09-25", "103"), ("PA", PicksVersionThreeNight, "111"), ("PA", PicksNewest, "112"),
            ("PB", PicksVersionTwoNight, "100"), ("PC", PicksVersionThreeNight, "50"), ("PC", PicksNewest, "52"),
            ("PD", PicksVersionThreeNight, "50"), ("PE", PicksVersionThreeNight, "50"),
        })
        {
            PickBar(store, ticker, session, close);
        }

        foreach (var session in new[] { PicksVersionTwoNight, "2026-09-25", PicksVersionThreeNight, PicksNewest })
        {
            PickListing(store, "PA", session);
        }

        FillAtTheirOwnBuy(store);

        return store;
    }

    // One row of a table the screen or the region draws, from its opening tag to its close.
    static string PickRowOf(string page, string ticker, string night)
    {
        var at = page.IndexOf($"<tr data-ticker=\"{ticker}\" data-night=\"{night}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"no row for {ticker} listed on {night}");

        return page[at..page.IndexOf("</tr>", at, StringComparison.Ordinal)];
    }

    // A name's own page: the region after the plan for a name the live list picked before the page's night,
    // each trade as it stood on that night, and none for a name never picked before it.
    [Fact]
    public async Task ANamesPageDrawsTheNightsTheLiveListPickedItBeforeAsTheyStoodOnThePagesNight()
    {
        using var store = PicksStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        // Tonight, 2026-09-30: PA's pick of 2026-09-24 reached its target on 2026-09-28.
        var tonight = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/name/PA"));
        var region = Assert.Single(Blocks(tonight, "<details class=\"rule-part\" id=\"on-the-list-before\".*?</details>"));

        Assert.Contains("<p class=\"picked\" data-ticker=\"PA\" data-picked=\"1\" data-repeats=\"0\">Picked once: reached target once.</p>", region, StringComparison.Ordinal);

        var row = PickRowOf(region, "PA", PicksVersionTwoNight);

        Assert.Contains($"<td class=\"num\"><a href=\"#/name/PA/{PicksVersionTwoNight}\">{PicksVersionTwoNight}</a></td>", row, StringComparison.Ordinal);
        Assert.Contains("<td class=\"status\">Reached target</td>", row, StringComparison.Ordinal);
        Assert.Contains("+2.50 ×</td>", row, StringComparison.Ordinal);
        Assert.Contains("<p class=\"take\"><b>What to take from it.</b>", region, StringComparison.Ordinal);

        // Its key names the hues the trade line's ends are drawn in, the stop's red and the target's orange.
        Assert.Contains("The line runs from the stop in red to the target in orange with the buy between them", region, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"stop[^.<]{0,40}\bin green\b", region);

        // It is folded inside the plan, after the plan's own tables and before the next region, and has no entry of
        // its own in the contents.
        var titles = ContentsTitles(tonight);
        var planAt = tonight.IndexOf("<section class=\"card\" id=\"plan\"", StringComparison.Ordinal);
        var nextAt = planAt + 1 + Regex.Match(tonight[(planAt + 1)..], "<section class=\"(?:card[^\"]*|absent)\" id=").Index;
        var foldAt = tonight.IndexOf("id=\"on-the-list-before\"", StringComparison.Ordinal);

        Assert.DoesNotContain("On the list before", titles);
        Assert.True(planAt >= 0 && foldAt > tonight.IndexOf("class=\"plan-grid\"", planAt, StringComparison.Ordinal) && foldAt < nextAt, string.Join(", ", titles));

        // On 2026-09-25 the same pick was open, one session held, its close of 103 over the listing's 100 at
        // 1.03 on a line from 0.96 to 1.10, at 10 + 0.07/0.14 of 140, 80, hollow.
        var earlier = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/name/PA/2026-09-25"));
        var then = PickRowOf(Assert.Single(Blocks(earlier, "<details class=\"rule-part\" id=\"on-the-list-before\".*?</details>")), "PA", PicksVersionTwoNight);

        Assert.Contains("Picked once: still open once.", earlier, StringComparison.Ordinal);
        Assert.Contains("<td class=\"status\">Open</td>", then, StringComparison.Ordinal);
        Assert.Contains("<td class=\"r num\" data-sessions=\"1\">1</td>", then, StringComparison.Ordinal);
        Assert.Contains("<circle class=\"tl-open\" cx=\"80\" cy=\"15\" r=\"4.5\"/>", then, StringComparison.Ordinal);

        // Section 18's row of a trade whose outcome row is missing: PE, listed on the version 3 night, still drawn on its own
        // page with the plan its night read, counted in no status, its trade line the plan and no dot, and no result.
        var missing = Assert.Single(Blocks(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/name/PE")), "<details class=\"rule-part\" id=\"on-the-list-before\".*?</details>"));
        var missingRow = PickRowOf(missing, "PE", PicksVersionThreeNight);

        Assert.Contains("<p class=\"picked\" data-ticker=\"PE\" data-picked=\"1\" data-repeats=\"0\">Picked once: no outcome stored once.</p>", missing, StringComparison.Ordinal);
        Assert.Contains("<td class=\"status\">No outcome stored</td>", missingRow, StringComparison.Ordinal);
        Assert.Contains(">no outcome stored</text>", missingRow, StringComparison.Ordinal);
        Assert.DoesNotContain("<circle", missingRow, StringComparison.Ordinal);
        Assert.Contains("data-result=\"none\"", missingRow, StringComparison.Ordinal);

        // No region on the night of the pick itself, which is the page's subject, nor for a name one gate short
        // or passed only on an evening the reasons listed.
        Assert.DoesNotContain("on-the-list-before", await client.GetStringAsync($"/screens/name/PA/{PicksVersionTwoNight}"), StringComparison.Ordinal);
        Assert.DoesNotContain("on-the-list-before", await client.GetStringAsync("/screens/name/PF"), StringComparison.Ordinal);
        Assert.DoesNotContain("on-the-list-before", await client.GetStringAsync("/screens/name/PG"), StringComparison.Ordinal);
    }

    // The eighth mark over a full input and over each input it degrades on.
    [Fact]
    public void TheTradeLineDrawsAStopABuyATargetAndADotAndSaysWhatItLacks()
    {
        var marks = new MarkRenderer();
        var night = new DateOnly(2026, 9, 24);

        PickCell Trade(string status, decimal? buy = 100m, decimal? stop = 96m, decimal? target = 110m, double? along = 1.02) =>
            new("T", null, night, "clear", buy, stop, target, status, 1, null, along, null, null, night, 102m, null);

        // A stop at 0.96 and a target at 1.10 of the buy: the buy at 10 + 0.04/0.14 of 140, 50, and a price
        // at 1.02 at 70. Open is hollow and finished filled, whatever it finished as.
        var open = marks.TradeLine(Trade(PickStatus.Open));

        Assert.Contains("data-buy=\"100\" data-stop=\"96\" data-target=\"110\" data-along=\"1.02\" data-dot=\"open\">", open, StringComparison.Ordinal);
        Assert.Contains("<line class=\"tl-stop\" x1=\"10\" y1=\"6\" x2=\"10\" y2=\"24\"/>", open, StringComparison.Ordinal);
        Assert.Contains("<line class=\"tl-target\" x1=\"150\" y1=\"6\" x2=\"150\" y2=\"24\"/>", open, StringComparison.Ordinal);
        Assert.Contains("<line class=\"tl-buy\" x1=\"50\" y1=\"10\" x2=\"50\" y2=\"20\"/>", open, StringComparison.Ordinal);
        Assert.Contains("<circle class=\"tl-open\" cx=\"70\" cy=\"15\" r=\"4.5\"/>", open, StringComparison.Ordinal);
        Assert.Contains("the close of 2026-09-24, $102.00</title>", open, StringComparison.Ordinal);

        foreach (var status in new[] { PickStatus.Target, PickStatus.Stopped, PickStatus.Time })
        {
            Assert.Contains("<circle class=\"tl-done\" cx=\"70\" cy=\"15\" r=\"4.5\"/>", marks.TradeLine(Trade(status)), StringComparison.Ordinal);
        }

        // A price past either end sits at that end.
        Assert.Contains("<circle class=\"tl-open\" cx=\"150\"", marks.TradeLine(Trade(PickStatus.Open, along: 1.3)), StringComparison.Ordinal);
        Assert.Contains("<circle class=\"tl-done\" cx=\"10\"", marks.TradeLine(Trade(PickStatus.Stopped, along: 0.9)), StringComparison.Ordinal);

        // The line and no dot where the outcome row is missing or an open trade has no close to place.
        var missing = marks.TradeLine(Trade(PickStatus.Missing));
        var unplaced = marks.TradeLine(Trade(PickStatus.Open, along: null));

        Assert.DoesNotContain("<circle", missing + unplaced, StringComparison.Ordinal);
        Assert.Contains("<line class=\"tl-track\"", missing, StringComparison.Ordinal);
        Assert.Contains(">no outcome stored</text>", missing, StringComparison.Ordinal);
        Assert.Contains(">no close stored to place</text>", unplaced, StringComparison.Ordinal);

        // A buy at an open under its stop of 96 sits at the stop's end, and one over its target of 110 at the
        // target's, each line drawn with its dot and its title saying which end the open was past; one at the
        // stop itself is past it, and one a cent inside is not.
        foreach (var (buy, end, past) in new[] { (95m, "10", "stop"), (96m, "10", "stop"), (112m, "150", "target"), (110m, "150", "target") })
        {
            var opened = marks.TradeLine(Trade(PickStatus.Stopped, buy: buy));

            Assert.Contains($"data-past=\"{past}\" data-dot=\"filled\">", opened, StringComparison.Ordinal);
            Assert.Contains($"<line class=\"tl-buy\" x1=\"{end}\" y1=\"10\" x2=\"{end}\" y2=\"20\"/>", opened, StringComparison.Ordinal);
            Assert.Contains($", bought at an open past its {past}; stopped out on", opened, StringComparison.Ordinal);
            Assert.DoesNotContain("m-absent", opened, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("data-past", marks.TradeLine(Trade(PickStatus.Open, buy: 96.01m)) + marks.TradeLine(Trade(PickStatus.Open, buy: 109.99m)), StringComparison.Ordinal);

        // No line where the plan lacks a price or its stop is not under its target, the dashed outline saying which.
        foreach (var (cell, says) in new[]
        {
            (Trade(PickStatus.Open, stop: null), "no stop stored"),
            (Trade(PickStatus.Open, target: null), "no target stored"),
            (Trade(PickStatus.Open, buy: null), "no buy stored"),
            (Trade(PickStatus.Open, stop: 110m), "the stop, buy and target are not in order"),
            (Trade(PickStatus.Open, stop: 111m), "the stop, buy and target are not in order"),
        })
        {
            var drawn = marks.TradeLine(cell);

            Assert.Contains("<rect class=\"m-absent\"", drawn, StringComparison.Ordinal);
            Assert.Contains($">{says}</text>", drawn, StringComparison.Ordinal);
            Assert.DoesNotContain("tl-track", drawn, StringComparison.Ordinal);
            Assert.DoesNotContain("<circle", drawn, StringComparison.Ordinal);
        }
    }
}
