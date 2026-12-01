using System.Net;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the correction of 2026-12-01 on the report of 11:17 am, item 5. The picker's ask states the verdict of
// the partner's fit over the stocks' own readings and its shuffle count, and hands over each finding resting on a market-wide
// reading labelled as the same for every stock on a night; its instruction says what such a finding is, so its version moves;
// What it learns says the two verdicts in plain words and marks a rule resting on market-wide readings alone; and the partner's
// account is labelled as the yardstick it is.
// see: The picker's ask states the verdict over the stocks' own readings, and labels each finding resting on a market-wide reading
// see: What it learns says the two verdicts in plain words and marks a picker rule resting on market-wide readings alone
public partial class FixtureExpectations
{
    const string SameForEveryStockWords = "the same for every stock on a night; does not choose between stocks";

    [Fact]
    public async Task ThePickersAskStatesTheStockReadingsVerdictAndLabelsEachMarketWideFinding()
    {
        PickerSummary Vix() => new("vix", null, [.. Enumerable.Range(1, IdeaGrammar.Tenths).Select(tenth => new SummaryCell(tenth, null, 1_000, 0.001 * tenth))]);
        PickerSummary Rsi() => new("rsi", null, [.. Enumerable.Range(1, IdeaGrammar.Tenths).Select(tenth => new SummaryCell(tenth, null, 1_000, 0.001 * tenth))]);

        var input = new PickerRuleInput(
            "SML",
            [Vix(), Rsi()],
            [
                "breadth ranked 1 of the readings that mattered most",
                "rsi ranked 2 of the readings that mattered most",
                "highs_less_lows fifth 1 with rsi fifth 5: +0.40% over the 2 weeks after, 900 cases",
                "vix_change fifth 2: -0.10% over the 2 weeks after, 800 cases",
            ],
            [],
            new PartnerCheck(Partner.FoundSomething, 1000, 0));
        var told = PickerRulePrompt.For(input with { StockCheck = new PartnerCheck(Partner.NotToldFromLuck, 1000, 412) });
        var unfitted = PickerRulePrompt.For(input);
        const string Same = "The same check with the stocks' own readings alone, the readings the same for every stock on a night left out: ";

        Assert.Contains("The trained model's check on the early years it never trained on: Found something, 0 of 1000 shuffled scorings of the same years did as well.\n"
            + Same + "Not told apart from luck, 412 of 1000 shuffled scorings of the same years did as well.\n", told, StringComparison.Ordinal);
        Assert.Contains(Same + "not fitted yet.\n", unfitted, StringComparison.Ordinal);
        Assert.Contains(
            "What the trained model found:\n"
            + $"- breadth ranked 1 of the readings that mattered most (breadth: {SameForEveryStockWords})\n"
            + "- rsi ranked 2 of the readings that mattered most\n"
            + $"- highs_less_lows fifth 1 with rsi fifth 5: +0.40% over the 2 weeks after, 900 cases (highs_less_lows: {SameForEveryStockWords})\n"
            + $"- vix_change fifth 2: -0.10% over the 2 weeks after, 800 cases (vix_change: {SameForEveryStockWords})\n",
            told,
            StringComparison.Ordinal);
        Assert.Contains($"over 1000. (vix: {SameForEveryStockWords})\n- rsi by tenth", told, StringComparison.Ordinal);
        Assert.DoesNotContain($"(rsi: {SameForEveryStockWords})", told, StringComparison.Ordinal);

        // The instruction says what such a finding is, so the ask's version moves from the one every ask before it stored.
        Assert.Contains("A finding marked as the same for every stock on a night does not choose between stocks: a rule resting on such readings alone picks no stock over another.", PickerRulePrompt.Instruction, StringComparison.Ordinal);
        Assert.NotEqual("c64ce29c18d8", PickerRulePrompt.Version);
        Assert.Equal("ad3d74bd5618", PickerRulePrompt.Version);

        // Over a store: the stock-readings check read off the newest fit named for it alone, the every-reading check off the
        // newest other, neither reading the other's row; none where no stock-readings fit stands.
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 1, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        store.Execute("INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, ran_at, horizon, top_less_rest, shuffles, beaten) VALUES "
            + "('partner-SML-1', 'SML', 1, 1, '2026-11-29T00:00:00Z', 10, 0.004, 1000, 0), "
            + "('partner-stock-SML-old', 'SML', 1, 1, '2026-11-30T00:00:00Z', 10, 0.003, 1000, 10), "
            + "('partner-stock-SML-new', 'SML', 1, 1, '2026-11-30T12:00:00Z', 10, 0.001, 1000, 412);");

        var desk = new PickerRuleDesk(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => "{}"), settings), settings, clock, store.DatabaseFile, store.Root, NoWait);

        Assert.Equal(new PartnerCheck(Partner.NotToldFromLuck, 1000, 412), await desk.StockCheckAsync("SML"));
        Assert.Equal(new PartnerCheck(Partner.FoundSomething, 1000, 0), await desk.CheckAsync("SML"));
        Assert.Null(await desk.StockCheckAsync("MID"));
    }

    static PartnerFitView Fit(string run, double top, int beaten) => new(run, Partner.TwoWeeks, 9000, 3000, top, 1000, beaten, null, [], []);

    [Fact]
    public async Task WhatItLearnsSaysBothVerdictsInPlainWordsAndMarksAMarketTimingRule()
    {
        // The four ways the two verdicts stand, said by hand.
        var found = Fit("partner-SML-1", 0.004, 0);
        var luck = Fit("partner-stock-SML-1", 0.001, 412);

        Assert.Equal(("With every reading: found something, but almost all of it was when the whole market rose", "With the stock's own readings alone: not told apart from luck"), SinglePageApp.VerdictsSaid(found, luck));
        Assert.Equal(("With every reading: found something", "With the stock's own readings alone: found something"), SinglePageApp.VerdictsSaid(found, found));
        Assert.Equal(("With every reading: not told apart from luck", "With the stock's own readings alone: not told apart from luck"), SinglePageApp.VerdictsSaid(luck, luck));
        Assert.Equal(("With every reading: found something", "With the stock's own readings alone: not fitted yet"), SinglePageApp.VerdictsSaid(found, null));

        // A rule whose bands and ranking all read market-wide readings is a market-timing rule; one with a stock's own reading
        // among them is not.
        var hold = JudgeMenu.Holds[0].Words;
        var timing = new PickerRule("SML", [new IdeaCondition("breadth", 1, 3), new IdeaCondition("index_over_long", 1, 3)], "highs_less_lows", true, hold, JudgeMenu.Shapes[0]).Canonical;
        var mixed = new PickerRule("SML", [new IdeaCondition("breadth", 1, 3)], "rsi", false, hold, JudgeMenu.Shapes[0]).Canonical;

        Assert.True(SinglePageApp.IsMarketTiming(timing));
        Assert.False(SinglePageApp.IsMarketTiming(mixed));
        Assert.False(SinglePageApp.IsMarketTiming(null));

        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO partner_run (run_id, index_code, trained_rows, checked_rows, ran_at, horizon, top_less_rest, shuffles, beaten) VALUES "
            + "('partner-SML-1', 'SML', 9000, 3000, '2026-11-29T00:00:00Z', 10, 0.004, 1000, 0), "
            + "('partner-stock-SML-1', 'SML', 9000, 3000, '2026-11-30T00:00:00Z', 10, 0.001, 1000, 412);");
        store.Execute("INSERT INTO picker_rule (run_id, index_code, ask, line, words, reason, outcome, written_at) VALUES "
            + $"('r', 'SML', 1, '{timing}', 'Timing words', 'breadth', 'tested', '2026-11-29T13:00:00Z'), "
            + $"('r', 'SML', 2, '{mixed}', 'Mixed words', 'rsi', 'tested', '2026-11-29T13:00:00Z');");

        using var host = new Reading.ReadSurface.Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/picker-learns?universe={Universes.ByCode("SML")!.Word}"));

        Assert.Contains("<div class=\"t\" data-fit-side=\"every\"><span class=\"k\">Every reading (what the picker reads)</span><p class=\"fit-said\" data-fit-said>With every reading: found something, but almost all of it was when the whole market rose</p>", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"t\" data-fit-side=\"stocks\"><span class=\"k\">The stocks' own readings alone</span><p class=\"fit-said\" data-fit-said>With the stock's own readings alone: not told apart from luck</p><span class=\"s\">top fifth against the rest +0.1%; 412 of 1,000 shuffled scorings did as well</span>", page, StringComparison.Ordinal);
        Assert.Contains("<p class=\"pr-words\">Timing words</p><p class=\"pr-timing\" data-market-timing>a market-timing rule: picks no stock over another</p>", page, StringComparison.Ordinal);
        Assert.Contains("<p class=\"pr-words\">Mixed words</p><p class=\"pr-found\">", page, StringComparison.Ordinal);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(page, "data-market-timing"));
    }
}
