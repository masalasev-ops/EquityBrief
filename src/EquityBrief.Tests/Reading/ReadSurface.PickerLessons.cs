using EquityBrief.Api.Reading;
using EquityBrief.Core.Judge;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A version of the AI stock picker made from the month's lessons, drawn on its page.
// see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
public partial class ReadSurface
{
    // Section 15.26's row of a version made from its lessons.
    internal static string[] PickerLessonPageRows => [CheckReach.Key("15.26 The AI stock picker", "A version made from its lessons")];

    // A version made from the month's lessons on the S&P 500, trading no rule of its own, drawn as a row of its own among the
    // picker's versions: its words, the day it was made from the lessons and its What changed tab listing them; its case reads
    // as every version's does.
    [Fact]
    public void AVersionMadeFromLessonsIsDrawnAsARowOfItsOwnListingItsLessons()
    {
        var night = new DateOnly(2026, 12, 8);
        string[] lessons = ["Leave out a stock that is already stretched far above its own recent range.", "Prefer a stock whose business score is high."];
        var own = new PickerVersionsRead(
            [new PickerVersionStored("GSPC", 1, null, 0, new DateOnly(2026, 12, 5), []) { Lessons = lessons }],
            [new PickerVersionStanding("GSPC", 1, "paper", new DateOnly(2026, 12, 5), 1)],
            new Dictionary<string, int>(StringComparer.Ordinal),
            night);
        JudgeRunRow[] runs = [new("judge-n-gspc", night, "picked", string.Empty, 503, 12, false) { Index = "GSPC", Standing = "running" }];

        var view = JudgeScreen.Build(
            "GSPC", runs, [], new Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>>(), new Dictionary<(string, DateOnly), double>(),
            new Dictionary<DateOnly, IReadOnlyList<(string, string)>>(), [], [], [], Core.Cards.AccountSettings.Example, (_, _, _) => null, draws: 0, own: own);
        var version = Assert.Single(view.OwnVersions);

        Assert.Equal((1, "paper", PickerVersions.LessonsWords, string.Empty), (version.Made, version.Standing, version.Words, version.Line));
        Assert.Equal(lessons, version.Lessons!);

        var html = System.Net.WebUtility.HtmlDecode(SinglePageApp.OwnRules(view, Universes.Large));

        Assert.Contains("data-version=\"1\" data-standing=\"paper\"", html, StringComparison.Ordinal);
        Assert.Contains("Made 5 Dec 2026 from the month's lessons; its What changed tab lists them.", html, StringComparison.Ordinal);
        Assert.Contains($"<ul class=\"rule-lessons\" data-lessons=\"2\"><li data-as-filed>{lessons[0]}</li><li data-as-filed>{lessons[1]}</li></ul>", html, StringComparison.Ordinal);
        Assert.Contains("data-case=", html, StringComparison.Ordinal);
    }
}
