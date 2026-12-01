using EquityBrief.Api.Reading;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Checks;

// The AI stock picker learning once a month for each index, each part worked by hand.
// see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
public partial class FixtureExpectations
{
    internal static readonly string[] PickerLessonClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "The picker's lessons"),
        CheckReach.Key(Scope.FailureTable, "The picker's lessons refused"),
    ];

    // Section 15.26's row of a version made from its lessons.
    internal static string[] PickerLessonPageRows => [CheckReach.Key("15.26 The AI stock picker", "A version made from its lessons")];

    internal static string[] PickerLessonRows => [.. ComponentAccess.PickerLessonDeskRows, .. SchemaColumns.PickerLessonStoreRows, .. PickerLessonClaims, .. PickerLessonPageRows];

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
        Assert.Contains($"<ul class=\"rule-lessons\" data-lessons=\"2\"><li>{lessons[0]}</li><li>{lessons[1]}</li></ul>", html, StringComparison.Ordinal);
        Assert.Contains("data-case=", html, StringComparison.Ordinal);
    }

    static string LessonAnswer(params string[] lessons) =>
        "{" + string.Join(", ", Enumerable.Range(1, PickerLessons.MostLessons).Select(at => $"\"lesson_{at}\": \"{(at <= lessons.Length ? lessons[at - 1] : PickerLessons.None)}\"")) + "}";

    // A lesson holding a digit, or naming a ticker or a company of the index as written, is refused with its cause; "it" is not
    // the ticker IT and "target" is not the company Target; an answer of none alone is no lesson; and a lesson given twice is
    // kept once.
    [Fact]
    public void ALessonHoldingADigitOrNamingAStockIsRefusedAndAPlainWordIsNeverReadAsAName()
    {
        string[] names = ["IT", "TGT", "Target"];

        Assert.Equal(PickerLessons.HoldsDigit, PickerLessons.Read(LessonAnswer("Leave out the top 2 tenths of a month's return."), "stop", names).Cause);
        Assert.Equal(PickerLessons.NamesAStock, PickerLessons.Read(LessonAnswer("Avoid stocks like TGT after a jump."), "stop", names).Cause);
        Assert.Equal(PickerLessons.NamesAStock, PickerLessons.Read(LessonAnswer("Do not chase Target after a gap."), "stop", names).Cause);
        Assert.Equal(PickerLessons.NoLesson, PickerLessons.Read(LessonAnswer(), "stop", names).Cause);
        Assert.Equal(Core.Releases.ReleaseAnswers.NotOneObject, PickerLessons.Read("lessons", "stop", names).Cause);
        Assert.Equal(Core.Releases.ReleaseAnswers.CutOff, PickerLessons.Read(LessonAnswer("x"), Core.Releases.ReleaseAnswers.BudgetReached, names).Cause);

        var read = PickerLessons.Read(LessonAnswer("Leave out a stock when it has jumped the night before it.", "Prefer a high target when the momentum is strong.", "Leave out a stock when it has jumped the night before it."), "stop", names);

        Assert.Null(read.Cause);
        Assert.Equal(["Leave out a stock when it has jumped the night before it.", "Prefer a high target when the momentum is strong."], read.Lessons);
        Assert.Equal("Lessons from your own closed picks in this index:\n- Leave out a stock when it has jumped the night before it.\n- Prefer a high target when the momentum is strong.\n", PickerLessons.OnTheSheet(read.Lessons));
    }

    // The prompt by hand: the closed picks counted, those that made money, their mean, and each pick's named facts with their
    // tenths, plan, expectation and result; no ticker and no date stands in it, and the instruction's version keys it.
    [Fact]
    public void AMonthsPromptListsEachClosedPickInWordsAndHoldsNoTickerAndNoDate()
    {
        LessonPick[] picks =
        [
            new([("Momentum (RSI)", 9), ("Return over 1 month", null)], "a 1-week hold", 0.2, -1.0),
            new([("Momentum (RSI)", 3)], "a 1-week hold", null, 1.5),
        ];

        var prompt = PickerLessons.For("S&P 600", picks);

        Assert.StartsWith("Index: the S&P 600. Closed picks read: 2, of which 1 made money; together +$0.25 per $1 risked, after costs.\n", prompt, StringComparison.Ordinal);
        Assert.Contains("- named Momentum (RSI) in tenth 9; Return over 1 month; plan a 1-week hold; history expected +$0.20; it came to -$1.00\n", prompt, StringComparison.Ordinal);
        Assert.Contains("- named Momentum (RSI) in tenth 3; plan a 1-week hold; history expected no figure; it came to +$1.50\n", prompt, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"20[0-9]{2}-|[A-Z]{3,5}\b(?<!RSI)", prompt.Replace("S&P", string.Empty, StringComparison.Ordinal));
        Assert.Equal(32, PickerLessons.Key(prompt).Length);
    }

    // A version's replay sample by hand: the same 60 nights however the nights are given, every one after the cutoff and on or
    // before the night before the picker first ran live, none of another span; and its plan states its hours and refuses with
    // no live night measured.
    [Fact]
    public void AVersionsReplayReadsTheSameSixtySeededNightsAfterTheCutoffAndNoOther()
    {
        var cutoff = new DateOnly(2025, 1, 31);
        DateOnly[] nights = [.. Enumerable.Range(0, 700).Select(at => new DateOnly(2024, 12, 1).AddDays(at))];

        var sample = JudgeReplay.VersionSample(nights, cutoff);

        Assert.Equal(JudgeReplay.VersionNights, sample.Count);
        Assert.All(sample, night => Assert.True(night > cutoff && night <= JudgeReplay.VersionNightsThrough, night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(sample, JudgeReplay.VersionSample(nights.Reverse(), cutoff));
        Assert.Equal(sample.Order(), sample);

        var plan = JudgeReplay.VersionPlan(nights, cutoff, [30, 50]);

        Assert.Equal((sample, 40.0, 40.0), (plan.Nights, plan.MinutesANight!.Value, plan.Hours!.Value));
        Assert.Null(plan.Refused);
        Assert.Equal(JudgeReplay.NotMeasured, JudgeReplay.VersionPlan(nights, cutoff, []).Refused);
    }

    // Over a constructed store: the S&P 500's running record holds 36 closed picks and the S&P 400 and 600 none. The month asks
    // the model for the S&P 500 alone, its prompt naming no ticker; its lessons are written and make the S&P 500's version 1 from
    // them, on paper, its slot carrying the lessons and the past cases; the S&P 400 and 600 are written too few closed picks and
    // get no version, their accounts as they were; a second run in the month asks nothing; and the table takes inserts alone.
    [Fact]
    public async Task AnIndexsLessonsReadItsOwnClosedPicksAloneAndMakeItsVersionLeavingTheOtherTwo()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 10, 3, 12, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        await new Worker.Local.LocalRun(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => Runtime("local-reading-probe-answered.json")), settings), settings, clock, store.DatabaseFile, store.Root, NoWait).PinAsync(TextWriter.Null);

        SeedPickerRecord(store, JudgeFacts.Placed[0]);

        var answer = LessonAnswer("Leave out a stock that is already stretched far above its own recent range.");
        var feed = new IdeaAnsweringFeed(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("the answers are the test's own")), settings), _ => Reply(answer));
        var said = new StringWriter();

        await new Worker.Judge.PickerLessonDesk(feed, settings, clock, store.DatabaseFile, store.Root, NoWait).RunAsync(said);

        Assert.Equal(1, feed.Requests);
        Assert.Equal((PickerLessons.Instruction, PickerLessons.AnswerTokens), (feed.Asked[0].Instruction, feed.Asked[0].AnswerTokens));
        Assert.Contains("Closed picks read: 36,", feed.Asked[0].Text, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"P[0-9]+[ABC]|M[0-9]+|2026", feed.Asked[0].Text);
        Assert.Equal(
            ["GSPC|36|written", "MID|0|too few closed picks", "SML|0|too few closed picks"],
            Query(store, "SELECT index_code || '|' || closed || '|' || outcome FROM picker_lesson ORDER BY index_code;"));
        Assert.Equal(
            ["GSPC|1|lessons|1"],
            Query(store, "SELECT v.index_code || '|' || v.made || '|' || v.made_from || '|' || (v.lesson_id = l.id) FROM picker_version v JOIN picker_lesson l ON l.index_code = v.index_code;"));

        var slot = await Worker.Judge.JudgePicker.SlotOfAsync(store.DatabaseFile, "GSPC", 1);

        Assert.NotNull(slot);
        Assert.True(slot!.PastCases);
        Assert.Equal(["Leave out a stock that is already stretched far above its own recent range."], slot.Lessons!);
        Assert.Null(await Worker.Judge.JudgePicker.SlotOfAsync(store.DatabaseFile, "MID", 1));

        await new Worker.Judge.PickerLessonDesk(feed, settings, clock, store.DatabaseFile, store.Root, NoWait).RunAsync(said);

        Assert.Equal(1, feed.Requests);
        Assert.Contains("holds its lessons for 2026-10 already", said.ToString(), StringComparison.Ordinal);

        foreach (var write in new[] { "UPDATE picker_lesson SET outcome = 'refused';", "DELETE FROM picker_lesson;" })
        {
            Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute(write));
        }

        Assert.Equal([Core.Components.Feed.LocalModel], Worker.Judge.PickerLessonDesk.Access.Feeds);
    }

    // A version made from lessons has no tested years, so its failing check reads the first condition alone: trailing the fund
    // and random picks over 30 closed picks is failing, and no early-years stretch is read.
    [Fact]
    public void ALessonsVersionIsCheckedForFailingOnTheFirstConditionAlone()
    {
        var thirty = Enumerable.Repeat(0.1, 30).ToArray();

        Assert.Equal("Trailing the S&P 600 fund and random picks over its last 30 closed picks.", PickerVersions.Failing("S&P 600", thirty, 0.2, 0.15, null));
        Assert.Null(PickerVersions.Failing("S&P 600", thirty, 0.05, 0.2, null));
        Assert.Equal(PickerVersions.FromLessons, "lessons");
    }
}
