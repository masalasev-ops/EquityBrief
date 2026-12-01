using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Checks;

// The AI stock picker feeding the rules: its winning picks no rule found read by the researcher for that index's rules.
// see: The researcher reads the picker's winning picks no rule found as a source of ideas for that index's rules
public partial class FixtureExpectations
{
    // The placed fact the grammar reads first, the one the constructed record's tenths stand in.
    static string GrammarField() => JudgeFacts.All
        .First(field => JudgeFacts.Placed.Contains(field.Key) && field.Source.StartsWith("ledger_reading: ", StringComparison.Ordinal) && IdeaGrammar.Readings.Contains(field.Source["ledger_reading: ".Length..]))
        .Key;

    // The section by hand: on an index holding winning picks no rule found, the prompt states how many and each reading's middle
    // tenth with its count, and no ticker, name or date; a prompt with none reads as before. An idea whose first condition's band
    // holds the winners' tenth rests on them and is entered as built on them on its own index; one beside it does not.
    [Fact]
    public void ThePromptStatesThePickersWinningPicksNoRuleFoundAndAnIdeaOnThemNamesThemAndItsIndex()
    {
        var input = Worker.Loop.Researcher.Constructed("SML", "pullback");
        var withWins = input with { PickerWins = 7, PickerWinTenths = [("rsi", 3, 7), ("beta", 9, 5)] };
        var prompt = ResearchPrompt.For(withWins);

        Assert.Contains("The AI stock picker's winning picks on this index that no rule found: 7 closed picks that made money.", prompt, StringComparison.Ordinal);
        Assert.Contains("rsi | 3 | 7\nbeta | 9 | 5\n", prompt, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"20[0-9]{2}-", prompt);
        Assert.Equal(ResearchPrompt.For(input), ResearchPrompt.For(input with { PickerWins = 0, PickerWinTenths = [] }));
        Assert.DoesNotContain("winning picks", ResearchPrompt.For(input), StringComparison.Ordinal);

        IdeaLine Line(int from, int to) => IdeaGrammar.Parse(ResearchPrompt.LineOf("pullback", "SML", [("rsi", from, to)], "next open", 0, 2, IdeaGrammar.Whole, 2, "rsi", false)).Line!;

        Assert.True(ResearchPrompt.RestsOnPickerWins(Line(1, 4), withWins));
        Assert.False(ResearchPrompt.RestsOnPickerWins(Line(5, 8), withWins));
        Assert.False(ResearchPrompt.RestsOnPickerWins(Line(1, 4), input));
        Assert.Equal("SML", Line(1, 4).Index);
        Assert.Equal("the AI stock picker's winning picks no rule found on the S&P 600", ResearchPrompt.PickerWinsBuiltOn("SML"));
    }

    // Over a constructed store: the S&P 500's running record's closed winners each stood in the field's second tenth; a rule
    // listed one of them on its night, so it is left out; the summary reads the rest with their middle tenth; and the S&P 400
    // holds none.
    [Fact]
    public async Task TheReaderTakesTheWinnersNoRuleListedThatNightAndPlacesTheirMiddleTenth()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 10, 11, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var field = GrammarField();
        var (picks, _) = SeedPickerRecord(store, field);
        var listed = picks.First(pick => pick.Wins);

        var night = listed.Night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        store.Execute($"INSERT INTO family_pick (session_date, family, ticker, place, state, also) VALUES ('{night}', 'breakout', '{listed.Ticker}', 1, 'listed', '');");

        var review = new Worker.Judge.JudgeReviewDesk(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => "{}"), settings), settings, clock, store.DatabaseFile, store.Root, NoWait);
        var (wins, tenths) = await Worker.Judge.PickerWins.ReadAsync(review, store.DatabaseFile, "GSPC", clock.UtcNow);
        var winners = picks.Count(pick => pick.Wins);
        var reading = JudgeFacts.All.Single(one => one.Key == field).Source["ledger_reading: ".Length..];

        Assert.Equal(winners - 1, wins);
        Assert.Equal([(reading, 2, winners - 1)], tenths);
        Assert.Equal(0, (await Worker.Judge.PickerWins.ReadAsync(review, store.DatabaseFile, "MID", clock.UtcNow)).Wins);
    }
}
