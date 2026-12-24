using EquityBrief.Api.Reading;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From 24.33 the picker's page over its own rule versions, and a press on a version's case, each worked by hand over
// constructed runs, picks and stores.
// see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
// see: A running picker version trailing its index's fund and random picks is marked failing, and its index's paper versions are bounded by the survivors' rules
public partial class FixtureExpectations
{
    const string RuleOne = "event every(500) · if rsi below tenth 4 · rank by strength highest · hold 2 weeks · take profit the whole at 2 times the risk";
    const string RuleTwo = "event every(500) · if rsi below tenth 4 · rank by strength highest · hold 4 weeks · take profit the whole at 2 times the risk";

    // On the S&P 500 on 8 Dec version 1 runs on its rule since the night of 7 Dec, the first version replaced beside it and
    // version 2, made from version 1 with a longer hold, on paper. The record and tonight's cards read the running version's
    // three picks alone, never the paper or replaced version's; the count line says what its rule qualified and each card names
    // it; version 2's row says what changed and its case, with no closed trade, does not stand, so Promote does not count; and
    // with no version made the page reads how many rules were tried.
    [Fact]
    public void ThePickersPageKeepsPaperAndReplacedVersionsApartAndDrawsEachRuleVersionWithItsCase()
    {
        var night = new DateOnly(2026, 12, 8);
        JudgePickRow Pick(string ticker, int rank, string run) =>
            new(night, rank, "GSPC", ticker, JudgeMenu.Holds[1].Words, JudgeMenu.Whole, "its reason", 100m, 2.0, 98m, 104m, null, null, null, null, false) { RunIndex = "GSPC", RunId = run };

        JudgeRunRow[] runs =
        [
            new("judge-n-gspc", night, "picked", string.Empty, 503, 12, false) { Index = "GSPC", Standing = "running" },
            new("judge-n-gspc-replaced-0", night, "picked", string.Empty, 503, 20, false) { Index = "GSPC", Standing = "replaced" },
            new("judge-n-gspc-paper-2", night, "picked", string.Empty, 503, 8, false) { Index = "GSPC", Standing = "paper" },
        ];
        JudgePickRow[] picks =
        [
            Pick("RUN1", 1, "judge-n-gspc"), Pick("RUN2", 2, "judge-n-gspc"), Pick("RUN3", 3, "judge-n-gspc"),
            Pick("OLD1", 1, "judge-n-gspc-replaced-0"),
            Pick("NEW1", 1, "judge-n-gspc-paper-2"), Pick("NEW2", 2, "judge-n-gspc-paper-2"),
        ];
        var own = new PickerVersionsRead(
            [
                new PickerVersionStored("GSPC", 1, RuleOne, null, new DateOnly(2026, 11, 29), []) { EarlyTrades = 400, EarlyEdge = 0.12, LateTrades = 90, LateEdge = 0.05 },
                new PickerVersionStored("GSPC", 2, RuleTwo, 1, new DateOnly(2026, 12, 6), []),
            ],
            [
                new PickerVersionStanding("GSPC", 1, "paper", new DateOnly(2026, 11, 29), 1),
                new PickerVersionStanding("GSPC", 0, "replaced", new DateOnly(2026, 12, 7), 2),
                new PickerVersionStanding("GSPC", 1, "running", new DateOnly(2026, 12, 7), 3),
                new PickerVersionStanding("GSPC", 2, "paper", new DateOnly(2026, 12, 6), 4),
            ],
            new Dictionary<string, int>(StringComparer.Ordinal) { ["GSPC"] = 4 },
            night);

        JudgeView Built(PickerVersionsRead read) => JudgeScreen.Build(
            "GSPC", runs, picks, new Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>>(), new Dictionary<(string, DateOnly), double>(),
            new Dictionary<DateOnly, IReadOnlyList<(string, string)>>(), [], [], [], Core.Cards.AccountSettings.Example, (_, _, _) => null, draws: 0, own: read);

        var view = Built(own);
        var one = PickerRules.Parse(RuleOne).Rule!;

        Assert.Equal(["RUN1", "RUN2", "RUN3"], view.Picks.Select(card => card.Ticker));
        Assert.Equal(["RUN1", "RUN2", "RUN3"], view.Record!.Picks.Select(card => card.Ticker));
        Assert.Equal("Its rule qualified 12 of the S&P 500's stocks tonight and it picked the best quarter: 3.", view.RuleCountLine);
        Assert.All(view.Picks, card => Assert.Equal((1, one.Words), card.QualifiedBy));

        var running = view.OwnVersions.Single(version => version.Made == 1);
        var paper = view.OwnVersions.Single(version => version.Made == 2);

        Assert.Equal(("running", "The S&P 500's running version.", 1), (running.Standing, running.CaseLine, running.Nights));
        Assert.Equal(("paper", 1, 1, RuleOne), (paper.Standing, paper.Nights, paper.ParentMade, paper.ParentLine));
        Assert.Equal(["hold 4 weeks"], paper.Added);
        Assert.Equal(["hold 2 weeks"], paper.Removed);
        Assert.Equal("Its case does not stand at the monthly run of 5 Dec: 0 closed trades over the nights it ran, under the 50 a case needs.", paper.CaseLine);
        Assert.False(paper.Stands || paper.CanPromote || paper.CanStop);

        var html = System.Net.WebUtility.HtmlDecode(SinglePageApp.OwnRules(view, Universes.Large));

        Assert.Equal(SinglePageApp.RuleTabs.Count * 2, System.Text.RegularExpressions.Regex.Matches(html, "<label for=\"own-500-[12]-").Count);
        Assert.Contains("data-version=\"2\" data-standing=\"paper\"", html, StringComparison.Ordinal);
        Assert.Contains("data-case=\"short\"", html, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\" disabled>Promote</button>", html, StringComparison.Ordinal);
        Assert.Contains("data-parent=\"1\"", html, StringComparison.Ordinal);

        // What it made per $1 risked beside the running version, the fund and random picks: a gain with its plus, a loss with its
        // minus and nought with neither.
        var made = System.Net.WebUtility.HtmlDecode(SinglePageApp.OwnRules(view with { OwnVersions = [paper with { Closed = 4, Mean = 0.4, Running = -0.25, Fund = 0.1, Random = 0 }] }, Universes.Large));

        Assert.Equal(
            ["+$0.40", "-$0.25", "+$0.10", "$0.00"],
            System.Text.RegularExpressions.Regex.Matches(made, "<td class=\"num\">(?<figure>[+-]?\\$[0-9.]+)</td></tr>").Select(match => match.Groups["figure"].Value));

        // With no version made, the page says how many of its rules the index has tried.
        var none = Built(own with { Versions = [], Standings = [] });

        Assert.Empty(none.OwnVersions);
        Assert.Equal("No rule of its own yet in the S&P 500: 4 rules tried, none passed from 2019 on.", none.NoOwnRuleLine);
        Assert.Contains("No rule of its own yet in the S&P 500: 4 rules tried, none passed from 2019 on.", System.Net.WebUtility.HtmlDecode(SinglePageApp.OwnRules(none, Universes.Large)), StringComparison.Ordinal);
    }

    // A press over a constructed store, each written whatever it says: Promote on a standing case between the run of 5 Dec and
    // the night of 7 Dec counts and switches from that night; the same press on 8 Dec, or on a case that does not stand, counts
    // for nothing and reads why; Stop counts only on a replaced version older than the most recent.
    [Fact]
    public async Task APressOnAVersionsCaseCountsOnlyInsideItsWindowOnAStandingCaseAndIsAlwaysWritten()
    {
        using var store = new TemporaryStore().Migrated();
        ReadApi At(int day) => new(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, day, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        var next = new DateOnly(2026, 12, 9);

        var inside = await At(6).PickerPressAsync("SML", 2, "promote", stands: true, stoppable: false, next);
        var onTheNight = await At(7).PickerPressAsync("SML", 2, "promote", stands: true, stoppable: false, next);
        var late = await At(8).PickerPressAsync("SML", 2, "promote", stands: true, stoppable: false, next);
        var shortCase = await At(6).PickerPressAsync("SML", 3, "promote", stands: false, stoppable: false, next);
        var stop = await At(8).PickerPressAsync("SML", 0, "stop", stands: false, stoppable: true, next);
        var notStoppable = await At(8).PickerPressAsync("SML", 1, "stop", stands: false, stoppable: false, next);

        Assert.Equal((true, "Version 2 runs from the night of 7 Dec, the version it replaces kept running on paper beside it."), (inside.Written, inside.Line));
        Assert.True(onTheNight.Written);
        Assert.Equal((false, "Nothing was switched: a press counts only from a monthly run until the night of 7 Dec. Goes live only at a monthly run: the next is 2 Jan."), (late.Written, late.Line));
        Assert.Equal((false, PickerVersions.NoCaseWords), (shortCase.Written, shortCase.Line));
        Assert.Equal((true, "Version 0 stops from the night of 9 Dec, its record kept."), (stop.Written, stop.Line));
        Assert.Equal((false, PickerVersions.NotStoppable), (notStoppable.Written, notStoppable.Line));

        Assert.Equal(
            ["2|promote|2026-12-07|1|1", "2|promote|2026-12-07|1|1", "2|promote|2026-12-07|1|0", "3|promote|2026-12-07|0|0", "0|stop|2026-12-09|1|1", "1|stop|2026-12-09|0|0"],
            Query(store, "SELECT made || '|' || kind || '|' || first_night || '|' || stands || '|' || counted FROM picker_version_press ORDER BY id;"));
    }
}
