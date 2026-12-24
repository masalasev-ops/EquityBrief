using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Candidates;

namespace EquityBrief.Tests.Reading;

// read-surface, 17.2: each card's selector lists the live rule and every variant, a variant chosen in the link redraws
// the card from that rule's rows under the band with the clauses the live rule lacks marked and its own picks, which are
// not tonight's list; the link reopens the same choice and the default returns to the live rule; the stretch line and the
// funnel are drawn from the rule's row; the S&P 400's selector lists the provisional rule alone with the line saying no
// variant is registered before its freeze; and the live rules past their mark stand on the Run pages.
// see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
// see: A card's stretch line counts its mark over past empty nights and draws none under thirty completed stretches
public partial class ReadSurface
{
    // The card's row as the fourteen parts 17.2 landed, two of which 19.3 retired with the selector, and the checklist's
    // item on a live rule past its mark.
    internal static readonly string[] RuleCardsPageClaims =
    [
        .. new[]
        {
            "a selector beside the card's state line listing the live rule or the provisional rule first and then each registered variant by the number of its first registration with the register's words",
            "the choice kept in the link under the family's own key by a handler merging the key into the query the link holds",
            "the live rule drawn where the link names none or names a rule that does not stand",
            "a variant chosen redraws the card from that rule's rows under the band saying it is scored in the background and not the live rule and its picks are not tonight's list",
            "its words written by code from its parameters with the clauses the live rule's words lack marked",
            "its own picks with their plans in place of the live rule's rows",
            "the chosen rule's funnel with each gate and how many members passed it and every gate before, or that the night did not evaluate the rule",
            "the stretch line saying how many nights the rule has listed nothing for against the mark its own past empty nights set and flagged past it, or how far the floors are from being met while no mark is drawn",
            "under a breakout card the breakouts forming with the count forming and the rows drawn and the nearest misses first",
            "each forming member with the price it would have to close above and the volume the rule would need against tonight's",
            "its ranges' ratio and the gates it still fails and its next report where one falls within the window",
            "a line where the market check closed the rule's list",
            "the closing line that the rule reads its other gates that night as on any other and lists five at most",
            "on the S&P 400 or 600 where no variant stands before a freeze the provisional rule alone with the line that no variant is registered before its freeze",
        }.Select(part => CheckReach.Key("15.7 Tonight", "A family's card's rule, " + part)),
        CheckReach.Key("15.10 Run", "Anything to worry about, no live rule gone longer without a pick than its own past empty nights say it does, and where one has its family named with its stretch against its mark"),
    ];

    static void RuleNightRow(TemporaryStore store, string index, string night, string family, string rule, int listed, string? gates, int? stretch, int? mark, bool flagged, int completed, int sessions) =>
        store.Execute(
            "INSERT INTO rule_night (index_code, session_date, family, rule, evaluated, listed, gates, stretch, mark, flagged, completed, sessions, source) VALUES " +
            $"('{index}', '{night}', '{family}', '{Doubled(rule)}', 1, {listed}, {(gates is null ? "NULL" : $"'{gates}'")}, {(stretch is { } held ? held : "NULL")}, {(mark is { } level ? level : "NULL")}, {(flagged ? 1 : 0)}, {completed}, {sessions}, 'night');");

    // The 19.3 correction of 2026-11-05: the S&P 500's night kept the neighbour's answer on each member, firing on K1 and
    // K2, the live rule's two qualifying stocks, while its own list kept K1 alone. Held like with like, its qualifying
    // stocks against the live rule's, it shares K1 and K2 and drops none, where its one pick against the live rule's two
    // read that it dropped K2, a stock it qualified.
    // see: A version's line holds its qualifying stocks against the live rule's where the night stores both, and its picks against the live rule's picks where it does not
    [Fact]
    public async Task AVersionsLineHoldsItsQualifyingStocksAgainstTheLiveRulesAndNeverDropsOneItQualifiedButDidNotPick()
    {
        using var store = await FamilyPagesStore();

        RegisteredRule(store, 101, TheSetupFamilies.Breakouts[0], "2026-01-02T12:00:00Z");
        RegisteredRule(store, 103, TheSetupFamilies.Breakouts[1], "2026-01-02T12:00:00Z");
        Kept(store, NeighbourBreakout, "breakout", "K1", TheSwitch, null, null, null);
        store.Execute($"UPDATE family_result SET shadow = '{{\"candidates\":[{{\"candidate\":\"{NeighbourBreakout}\",\"fired\":true,\"values\":{{}}}}]}}' WHERE session_date = '{TheSwitch}' AND family = 'breakout' AND ticker IN ('K1', 'K2');");
        RuleNightRow(store, "GSPC", TheSwitch, "breakout", LiveBreakout, 2, null, 0, null, false, 0, 1);
        RuleNightRow(store, "GSPC", TheSwitch, "breakout", NeighbourBreakout, 1, null, 0, null, false, 0, 1);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var card = Section(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}?breakout={RunScreen.Slug(NeighbourBreakout)}")), "breakout");

        Assert.Contains("<tr data-ticker=\"K1\" data-variant-pick=\"true\">", card, StringComparison.Ordinal);
        Assert.DoesNotContain("<tr data-ticker=\"K2\" data-variant-pick=\"true\">", card, StringComparison.Ordinal);
        Assert.Contains("<p class=\"rule-share\" data-shared=\"K1,K2\" data-added=\"\" data-dropped=\"\">Beside the running revision's qualifying stocks tonight, it shares K1, K2, adds none and drops none.</p>", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AVariantChosenInTheLinkRedrawsTheCardUnderTheBandWithItsOwnPicksAndTheDifferingClausesMarkedAndTheDefaultIsTheLiveRule()
    {
        // The live breakout and the neighbour at a 251-session high standing on the night; the neighbour's own list kept
        // K3, which the live rule did not list, and the rows the night wrote for each.
        using var store = await FamilyPagesStore();

        RegisteredRule(store, 101, TheSetupFamilies.Breakouts[0], "2026-01-02T12:00:00Z");
        RegisteredRule(store, 103, TheSetupFamilies.Breakouts[1], "2026-01-02T12:00:00Z");
        Kept(store, NeighbourBreakout, "breakout", "K3", TheSwitch, null, null, null);

        var funnel = RuleRows.GatesJson([("market", 10), ("new high", 4), ("volume", 3), ("tightened", 2), ("trade", 2)]);

        RuleNightRow(store, "GSPC", TheSwitch, "breakout", LiveBreakout, 2, funnel, 0, 7, false, 31, 600);
        RuleNightRow(store, "GSPC", TheSwitch, "breakout", NeighbourBreakout, 1, RuleRows.GatesJson([("market", 10), ("new high", 3), ("volume", 2), ("tightened", 1), ("trade", 1)]), 0, null, false, 2, 4);
        RuleNightRow(store, "GSPC", TheSwitch, "pullback", "the live swing filter, version 5", 5, null, 0, null, false, 0, 1);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var slug = RunScreen.Slug(NeighbourBreakout);
        var chosen = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}?breakout={slug}"));
        var card = Section(chosen, "breakout");

        // The card says which rule drew it, the selector offers both with the variant chosen, and the band stands.
        Assert.Contains($"data-family=\"breakout\" data-place=\"2\" data-of=\"3\" data-picks=\"2\" data-state=\"live\" data-live-since=\"2026-01-02\" data-variants=\"1\" data-rule=\"{slug}\" data-variant=\"1\"", card, StringComparison.Ordinal);
        Assert.Contains("<select id=\"rule-breakout\" class=\"rule-select\" data-rule-choice=\"breakout\"", card, StringComparison.Ordinal);
        Assert.Contains($"<option value=\"{RuleScreenWords.LiveSlug}\" data-variant=\"none\" title=\"{LiveBreakout}\">The revision running now</option>", card, StringComparison.Ordinal);

        // From 19.3 the variant's choice names the one setting it differs from the live rule on, its 251-session high where
        // the live rule reads 126, its full name under the pointer, and its chip of it marked, from 22.6 in the reader's
        // words in the Showing list.
        Assert.Contains($"<option value=\"{slug}\" data-variant=\"1\" title=\"{NeighbourBreakout}\" selected>Variant: needs a close at a 251-day high</option>", card, StringComparison.Ordinal);
        Assert.Equal(["251-day high"], Regex.Matches(card, "<li class=\"rule-chip differs\">([^<]*)</li>").Select(match => match.Groups[1].Value));
        Assert.Equal(
            ["251-day high", "volume 1.5 times", "ranges at 0.85", "stop 1.5 moves"],
            Regex.Matches(card, "<li class=\"rule-chip(?: differs)?\">([^<]*)</li>").Select(match => match.Groups[1].Value));
        Assert.Contains("<div class=\"variant-band\" role=\"status\" data-variant=\"1\"><p class=\"band-head\">A variant being tested, not tonight's picks</p><p>Variant: needs a close at a 251-day high</p><p class=\"band-note\">It runs every night beside the revision running now, on paper only. It becomes the next revision only if it proves better over enough trades and you approve it on the Improvement loop.</p></div>", card, StringComparison.Ordinal);

        // Its words with the clause the live rule's lack marked: the 251-session high, where the live rule reads 126.
        Assert.Contains("<mark class=\"differs\">", card, StringComparison.Ordinal);
        Assert.Contains("251", Marked(card).Single(), StringComparison.Ordinal);
        Assert.DoesNotContain("126", Marked(card).Single(), StringComparison.Ordinal);

        // Its own pick, K3, which the live rule does not list, and none of the live rule's rows. The night kept no answer of
        // the version's on any member, so its picks are held against the live rule's picks, K1 and K2: it shares none, adds
        // K3 and drops both.
        Assert.Contains("<tr data-ticker=\"K3\" data-variant-pick=\"true\">", card, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ticker=\"K1\"", card, StringComparison.Ordinal);
        Assert.Contains("<p class=\"rule-share\" data-shared=\"\" data-added=\"K3\" data-dropped=\"K1,K2\">Beside the running revision's picks tonight, it shares none, adds K3 and drops K1, K2.</p>", card, StringComparison.Ordinal);

        // Its funnel as one bar a gate, the gate stopping the most of those reaching it marked and named: of the 10 the
        // market passed, 3 made a new high, 7 stopped there, where the volume, the tightening and the trade stopped 1, 1 and
        // 0; the market's row left out while the check is open.
        Assert.Contains("<div class=\"funnel-bar\" data-gates=\"5\" data-largest-drop=\"new high\" data-market-row=\"false\"><ol class=\"rule-funnel\"><li data-gate=\"new high\" data-passed=\"3\" data-reached=\"10\" class=\"largest-drop\">", card, StringComparison.Ordinal);
        Assert.Equal(
            [("new high", "3", "10", true, "30", "3 of 10"), ("volume", "2", "3", false, "66.7", "2 of 3"), ("tightened", "1", "2", false, "50", "1 of 2"), ("trade", "1", "1", false, "100", "1 of 1")],
            FunnelRows(card));
        Assert.Contains("<p class=\"funnel-drop\" data-drop=\"new high\">The step most stocks missed: not at a new high, 7 of the 10 that got that far.</p>", card, StringComparison.Ordinal);
        Assert.Contains("<p class=\"stretch-line\" data-stretch=\"0\" data-mark=\"none\" data-flagged=\"false\" data-completed=\"2\" data-sessions=\"4\">Quiet nights: it found picks tonight; it is too new to know a normal quiet run, 2 of the 30 runs it needs having ended.</p>", card, StringComparison.Ordinal);

        // The default is the live rule: no band, the live rule's rows, its own funnel and its stretch against its mark.
        var live = Section(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}")), "breakout");

        Assert.Contains($"data-rule=\"{RuleScreenWords.LiveSlug}\" data-variant=\"none\"", live, StringComparison.Ordinal);
        Assert.DoesNotContain("variant-band", live, StringComparison.Ordinal);
        Assert.Contains("data-ticker=\"K1\"", live, StringComparison.Ordinal);
        Assert.DoesNotContain("data-variant-pick", live, StringComparison.Ordinal);
        Assert.DoesNotContain("<mark class=\"differs\">", live, StringComparison.Ordinal);
        Assert.Contains("<p class=\"stretch-line\" data-stretch=\"0\" data-mark=\"7\" data-flagged=\"false\" data-completed=\"31\" data-sessions=\"600\">Quiet nights: it found picks tonight; when it finds none, a run of up to 7 quiet nights is normal for this setup.</p>", live, StringComparison.Ordinal);

        // A choice naming no standing rule returns to the live rule, and the pullback's card keeps its own choice apart.
        var unknown = Section(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}?breakout=no-such-rule")), "breakout");

        Assert.Contains($"data-rule=\"{RuleScreenWords.LiveSlug}\"", unknown, StringComparison.Ordinal);
        Assert.Contains("data-rule-choice=\"pullback\"", chosen, StringComparison.Ordinal);

        // The shell keeps the choice in the link by merging the card's key into the query it holds, and a row's link
        // merges the keys the link holds, the index among them.
        var shell = await client.GetStringAsync("/");

        Assert.Contains("event.target.closest('select[data-rule-choice]')", shell, StringComparison.Ordinal);
        Assert.Contains("location.hash = merged(rule.getAttribute('data-rule-choice'), rule.value === 'live' ? null : rule.value)", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("data-rule-tab", shell, StringComparison.Ordinal);
        Assert.Contains("if (value === null) { params.delete(key); } else { params.set(key, value); }", shell, StringComparison.Ordinal);
        Assert.Contains("location.hash = mergedInto(pick)", shell, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChosenVariantDrawsNoneOfTheNotesTonightsListHoldsWhichTheLiveRuleDraws()
    {
        // The live breakout and its neighbour standing on the night, and K9, which the live rule passed, held back from
        // tonight's list by its trade of the night before; the neighbour, holding no trade of K9, keeps it on its own list.
        using var store = await FamilyPagesStore();

        RegisteredRule(store, 101, TheSetupFamilies.Breakouts[0], "2026-01-02T12:00:00Z");
        RegisteredRule(store, 103, TheSetupFamilies.Breakouts[1], "2026-01-02T12:00:00Z");
        Kept(store, NeighbourBreakout, "breakout", "K9", TheSwitch, null, null, null);
        store.Execute($"INSERT INTO family_pick (session_date, ticker, family, state, place, also, held_family, held_night) VALUES ('{TheSwitch}', 'K9', 'breakout', 'open trade', NULL, '[]', 'breakout', '{BeforeTheSwitch}');");
        RuleNightRow(store, "GSPC", TheSwitch, "breakout", LiveBreakout, 2, null, 0, null, false, 2, 4);
        RuleNightRow(store, "GSPC", TheSwitch, "breakout", NeighbourBreakout, 1, null, 0, null, false, 2, 4);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var live = Section(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}")), "breakout");
        var chosen = Section(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}?breakout={RunScreen.Slug(NeighbourBreakout)}")), "breakout");

        // The live rule's card says why K9 is not on tonight's list; the variant's, drawn as that rule saw the night, lists
        // K9 and draws none of tonight's list's notes. The night stored no card of K9, so the note points at none.
        Assert.Contains($"<p class=\"family-note\">K9 qualified again tonight but its trade from {BeforeTheSwitch} is still open, so it is not bought again.</p>", live, StringComparison.Ordinal);
        Assert.Contains("<tr data-ticker=\"K9\" data-variant-pick=\"true\">", chosen, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"family-note\"", chosen, StringComparison.Ordinal);

        // The night kept no answer of the version's, so its picks stand against the live rule's picks, K1 and K2, and not
        // against its qualifying stocks, which hold K9 too: K9, qualifying and held back, is a pick the version adds.
        Assert.Contains("<p class=\"rule-share\" data-shared=\"\" data-added=\"K9\" data-dropped=\"K1,K2\">Beside the running revision's picks tonight, it shares none, adds K9 and drops K1, K2.</p>", chosen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheStretchLineIsFlaggedPastItsMarkAndTheRunPageNamesTheLiveRule()
    {
        using var store = await FamilyPagesStore();

        RegisteredRule(store, 101, TheSetupFamilies.Breakouts[0], "2026-01-02T12:00:00Z");
        RuleNightRow(store, "GSPC", TheSwitch, "breakout", LiveBreakout, 0, null, 9, 7, true, 31, 600);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var card = Section(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}")), "breakout");

        Assert.Contains("<p class=\"stretch-line flagged\" data-stretch=\"9\" data-mark=\"7\" data-flagged=\"true\" data-completed=\"31\" data-sessions=\"600\">Quiet nights: this is its 9th quiet night in a row; runs of up to 7 have happened before, so this one is longer than usual.</p>", card, StringComparison.Ordinal);

        var run = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/run/{TheSwitch}"));

        Assert.Contains(RunScreen.StretchWorry, run, StringComparison.Ordinal);
        Assert.Contains("the breakout's live rule has listed nothing for 9 nights, past its mark of 7", run, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSAndP400SelectorListsTheProvisionalRuleAloneWithTheLineThatNoVariantIsRegisteredBeforeItsFreeze()
    {
        using var store = UniversesStore();

        RuleNightRow(store, "MID", IndexNight, "breakout", RuleRows.ProvisionalRule, 1, RuleRows.GatesJson([("the market check closed", 3), ("no setup", 1), ("under the price or dollar volume floor", 1), ("the profit check", 1), ("the interest cover check", 1)]), 0, null, false, 0, 1);
        store.Execute(
            "INSERT INTO forming_row (index_code, session_date, rule, place, ticker, close, high, moves_under, volume_needed, volume, range_ratio, missing, next_earnings, forming) VALUES " +
            $"('MID', '{IndexNight}', '{RuleRows.ProvisionalRule}', 1, 'M3', '50', '50.5', 0.5, 1500000, 800000, 0.9, '[\"new high\",\"volume\"]', '{IndexNight.Replace("10-02", "10-20", StringComparison.Ordinal)}', 1);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));
        var card = Section(page, "breakout");

        Assert.Contains("<select id=\"rule-breakout\" class=\"rule-select\" data-rule-choice=\"breakout\"", card, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(card, "<option "));
        Assert.Contains($"<option value=\"{RuleScreenWords.LiveSlug}\" data-variant=\"none\" title=\"{RuleScreen.ProvisionalChoice}\" selected>The setup as it runs, not yet tested</option>", card, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"no-variant\" data-no-variant=\"true\">{ReaderWords.Plain(RuleScreen.NoVariantLine("S&P 400"))}</p>", card, StringComparison.Ordinal);

        // Its funnel, stored under the reasons a member fails each part, is drawn as the parts: the market passed by 3, its
        // row left out while the check is open, and the interest cover by 1, the setup stopping 2 of the 3 reaching it,
        // said once beneath the bars in the reader's words, and no line naming the market check closed.
        Assert.Contains("data-market-row=\"false\"", card, StringComparison.Ordinal);
        Assert.DoesNotContain("<li data-gate=\"market\"", card, StringComparison.Ordinal);
        Assert.Contains("<li data-gate=\"interest cover\" data-passed=\"1\" data-reached=\"1\"><span class=\"fb-name\">Of those, interest cover</span>", card, StringComparison.Ordinal);
        Assert.Contains("<p class=\"funnel-drop\" data-drop=\"setup\">The step most stocks missed: not at a new high on heavy volume, 2 of the 3 that got that far.</p>", card, StringComparison.Ordinal);
        Assert.DoesNotContain("the market check closed:", card, StringComparison.Ordinal);

        // The breakouts forming under it, behind an expander: M3 half a move under its high, the volume needed against
        // tonight's, the steps it still misses in the reader's words and its report inside the window, under the closing
        // line.
        Assert.Contains("<details class=\"expander forming\" data-forming=\"1\" data-drawn=\"1\" data-market-open=\"true\"><summary>Close to breaking out (1)</summary>", card, StringComparison.Ordinal);
        Assert.Contains("<tr data-ticker=\"M3\" data-forming-row=\"true\" data-high=\"50.5\" data-volume-needed=\"1500000\">", card, StringComparison.Ordinal);
        Assert.Contains("<td>not at a new high, volume too light</td><td>2026-10-20</td>", card, StringComparison.Ordinal);
        Assert.Contains(RuleScreenWords.FormingClosingLine, card, StringComparison.Ordinal);

        // The S&P 400's Run page says no setup's rule is past its mark.
        var run = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/run/{IndexNight}?universe=400"));

        Assert.Contains("<p class=\"stretch-worry\" data-past-mark=\"0\">", run, StringComparison.Ordinal);
    }

    // One family's card of the page whole, from 22.6 its header with its pill and its Showing list and its body.
    static string Section(string page, string family) => SetupCardOf(page, family);

    static IEnumerable<string> Marked(string card) =>
        System.Text.RegularExpressions.Regex.Matches(card, "<mark class=\"differs\">(.*?)</mark>").Select(match => match.Groups[1].Value);
}
