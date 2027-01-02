using System.Text.Json;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// What could become a test and waits for the operator's yes: each idea that passed the one tester and has not started, the AI stock
// picker's lessons of each month no version was made from, and each of its own rules that passed and no version runs on.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
public sealed partial class ReadApi
{
    const string IdeasWaiting = @"
        SELECT s.id, s.index_code, s.family, s.line, s.passed_on, s.cuts
        FROM survivor s
        JOIN survivor_state t ON t.survivor_id = s.id
        WHERE t.state = 'queued'
          AND t.rowid = (SELECT u.rowid FROM survivor_state u WHERE u.survivor_id = s.id ORDER BY u.at DESC, u.rowid DESC LIMIT 1)
        ORDER BY s.passed_on, s.id;";

    const string LessonsWaiting = @"
        SELECT l.id, l.index_code, l.lessons, substr(l.written_at, 1, 10)
        FROM picker_lesson l
        WHERE l.outcome = 'written' AND l.lessons IS NOT NULL AND NOT EXISTS (SELECT 1 FROM picker_version v WHERE v.lesson_id = l.id)
        ORDER BY l.id;";

    const string PickerRulesWaiting = @"
        SELECT r.id, r.index_code, r.words, substr(r.written_at, 1, 10)
        FROM picker_rule r
        JOIN notebook n ON n.id = r.notebook_id
        WHERE n.verdict = 'passed' AND r.cuts IS NOT NULL AND NOT EXISTS (SELECT 1 FROM picker_version v WHERE v.notebook_id = r.notebook_id)
        ORDER BY r.id;";

    public Task<IReadOnlyList<WaitingIdea>> WaitingIdeasAsync() => KeptAsync("waiting-ideas", ReadWaitingIdeasAsync);

    async Task<IReadOnlyList<WaitingIdea>> ReadWaitingIdeasAsync()
    {
        var ideas = new List<WaitingIdea>();

        await using var connection = Open();

        async Task Read(string sql, Func<Microsoft.Data.Sqlite.SqliteDataReader, WaitingIdea?> of)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = sql;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (of(reader) is { } idea)
                {
                    ideas.Add(idea);
                }
            }
        }

        await Read(IdeasWaiting, reader =>
        {
            var line = reader.GetString(3);
            var book = BookGrammar.Parse(line).Line;
            var idea = book is null ? IdeaGrammar.Parse(line).Line : null;

            return (book?.Words ?? idea?.Words) is { } words
                ? new WaitingIdea("idea-" + reader.GetInt64(0), book is null ? reader.GetString(2) : QualityRule.Name, reader.GetString(1), [IdeaWords.Plain(words)], Day(reader.GetString(4))) { Idea = idea, Book = book, Cuts = JsonSerializer.Deserialize<Dictionary<string, double[]>>(reader.GetString(5)) ?? [] }
                : null;
        });

        await Read(LessonsWaiting, reader =>
            new WaitingIdea("lessons-" + reader.GetInt64(0), EverythingRunning.Picker, reader.GetString(1), [WaitingIdea.WithLessons, .. JsonSerializer.Deserialize<string[]>(reader.GetString(2)) ?? []], Day(reader.GetString(3))));

        await Read(PickerRulesWaiting, reader =>
            new WaitingIdea("rule-" + reader.GetInt64(0), EverythingRunning.Picker, reader.GetString(1), [IdeaWords.Plain(reader.GetString(2))], Day(reader.GetString(3))));

        return ideas;
    }
}
