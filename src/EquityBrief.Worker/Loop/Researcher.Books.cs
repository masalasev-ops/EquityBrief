using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// The researcher's books: after the setups each index is asked once a week for one book idea, from the failure lists of the
// three kinds of book run on it, over their past holdings of the early years and those bought since the books restarted, and
// the book ideas the notebook holds for the index. Every book answered, and any an earlier week left waiting, is tested the
// same week beside the rule ideas and read with them in one step-down.
// see: The researcher asks for one book idea an index a week from the books' failure lists, tested beside the ten rule ideas
public sealed partial class Researcher
{
    // The books whose failure lists an index's ask holds.
    public static IReadOnlyList<string> Books { get; } = [HeavyweightRule.Name, QualityRule.Name, ImprovingRule.Name];

    // One index's books asked: its input, its prompt and the round's outcome.
    sealed record BookAsked(BookResearchInput Input, string Prompt, int Round, string Outcome, string? Cause, string? Answer, double? Seconds, ResearchBookIdea? Idea);

    // A book's past holdings in the long ledger to 2018 and in the standing ledger from the books' restart, each its edge over
    // its benchmark while it was held.
    const string LongHoldingsSql = "SELECT edge{0} FROM long_setup WHERE index_code = $index AND family = $family AND live_pass = 1 AND settled = 1 AND edge IS NOT NULL AND session_date <= $through;";

    const string LiveHoldingsSql = "SELECT edge{0} FROM setup WHERE index_code = $index AND family = $family AND live_pass = 1 AND settled = 1 AND edge IS NOT NULL AND session_date >= $from;";

    const string WaitingBooksSql = "SELECT line, reason, index_code FROM research_idea WHERE outcome = 'waiting' AND family = $family ORDER BY written_at, index_code;";

    // One index's books as the researcher reads them.
    public async Task<BookResearchInput> BookInputAsync(string index, CancellationToken cancellation = default)
    {
        var readings = IdeaGrammar.Readings;
        var columns = string.Concat(readings.Select(reading => ", " + reading));
        var books = new List<BookFailures>();
        var noted = new List<ResearchNoted>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        async Task<List<FailurePick>> HoldingsAsync(string sql, string family, string name, string value)
        {
            var held = new List<FailurePick>();

            await using var command = connection.CreateCommand();

            command.CommandText = string.Format(CultureInfo.InvariantCulture, sql, columns);
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", family);
            command.Parameters.AddWithValue(name, value);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var stood = new Dictionary<string, double>(StringComparer.Ordinal);

                for (var at = 0; at < readings.Count; at++)
                {
                    if (!reader.IsDBNull(1 + at))
                    {
                        stood[readings[at]] = reader.GetDouble(1 + at);
                    }
                }

                held.Add(new FailurePick(reader.GetDouble(0), stood));
            }

            return held;
        }

        foreach (var family in Books)
        {
            var early = await HoldingsAsync(LongHoldingsSql, family, "$through", FormattableString.Invariant($"{IdeaTester.EarlyThrough}-12-31"));
            var live = await HoldingsAsync(LiveHoldingsSql, family, "$from", RuleFreezeDates.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            var cuts = new Dictionary<string, double[]>(StringComparer.Ordinal);

            foreach (var reading in readings)
            {
                if (IdeaGrammar.CutsOf(early.Where(one => one.Readings.ContainsKey(reading)).Select(one => one.Readings[reading])) is { } levels)
                {
                    cuts[reading] = levels;
                }
            }

            books.Add(new BookFailures(
                family,
                FailureList.Of(early, cuts),
                early.Count,
                early.Count(one => one.Edge <= 0),
                FailureList.Of(live, cuts),
                live.Count,
                live.Count(one => one.Edge <= 0)));
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = NotedSql;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", BookGrammar.Family);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                noted.Add(new ResearchNoted(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetDouble(1), reader.GetString(2)));
            }
        }

        return new BookResearchInput(index, books, noted);
    }

    // The week's book lines: those earlier weeks left waiting first, then each index's answer, every one tested, a line the
    // notebook holds or the week has already placed passed over as held.
    public static IReadOnlyList<ResearchChoice> ChooseBooks(
        IReadOnlyList<(string Line, string Reason, string Index)> waiting,
        IReadOnlyList<(string Index, ResearchBookIdea Idea)> answered,
        IReadOnlySet<string> held)
    {
        var books = new List<ResearchChoice>();

        foreach (var (line, reason, index) in waiting)
        {
            if (!held.Contains(line) && books.All(earlier => earlier.Line != line))
            {
                books.Add(new ResearchChoice(index, BookGrammar.Family, 0, line, reason, Tested));
            }
        }

        foreach (var (index, idea) in answered)
        {
            var placed = held.Contains(idea.Line.Canonical) || books.Any(earlier => earlier.Line == idea.Line.Canonical);

            books.Add(new ResearchChoice(index, BookGrammar.Family, 1, idea.Line.Canonical, idea.Reason, placed ? Held : Tested));
        }

        return books;
    }

    // A constructed index's books as a week of the store's full lists would give them: the most rows of failures for each book
    // over the early years, none yet over the live nights, and ten book ideas held.
    public static BookResearchInput ConstructedBooks(string index) =>
        new(
            index,
            [
                .. Books.Select(family => new BookFailures(
                    family,
                    [.. IdeaGrammar.Readings.Take(FailureList.MostRows).Select((reading, at) => new FailureRow(reading, at % 2 == 1, 4000, 1800, 1200, 700 - (at * 20)))],
                    4000,
                    1800,
                    [],
                    12,
                    6)),
            ],
            [
                .. Enumerable.Range(1, 10).Select(at => new ResearchNoted(
                    BookGrammar.Parse(FormattableString.Invariant($"book {IdeaGrammar.WordOf(index)} · rank by {IdeaGrammar.Readings[at]} 1 highest, {IdeaGrammar.Readings[at + 10]} 2 lowest · hold 10 · stop none · take profit none · reshuffle monthly")).Line!.Canonical,
                    0.01 * at,
                    at % 3 == 0 ? IdeaTester.NearMiss : IdeaTester.Failed)),
            ]);

    async Task<List<(string Line, string Reason, string Index)>> WaitingBooksAsync(CancellationToken cancellation)
    {
        var waiting = new List<(string, string, string)>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = WaitingBooksSql;
        command.Parameters.AddWithValue("$family", BookGrammar.Family);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            waiting.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }

        return waiting;
    }

    // One index's books put to the model, an answer that cannot be read asked once more.
    async Task<BookAsked> AskBooksAsync(ReadingPin pin, BookResearchInput input, int round, CancellationToken cancellation)
    {
        var prompt = BookPrompt.For(input);
        BookAsked? last = null;

        for (var again = 0; again <= ReadingSettings.AskedAgain; again++)
        {
            ReadingReply reply;

            try
            {
                reply = await feed.AskAsync(new ReadingRequest(pin.Model, BookPrompt.Instruction, prompt, pin.Seed, ResearchPrompt.AnswerTokens, BookPrompt.Schema()), cancellation);
            }
            catch (ReadingRefused refused)
            {
                return new BookAsked(input, prompt, round, Refused, refused.Cause, null, null, null);
            }

            if (ReadingPins.AnswerDiffers(pin, reply.Model) is { } part)
            {
                throw new PinBroken($"an answer came from {part} the pin does not name: {reply.Model ?? "no model"} on {reply.RuntimeName ?? "no runtime"} {reply.RuntimeVersion}");
            }

            var read = BookPrompt.Read(reply.Content, reply.FinishReason, input.Index);

            last = read.Cause is null
                ? new BookAsked(input, prompt, round, Answered, null, reply.Content, reply.Seconds, read.Idea)
                : new BookAsked(input, prompt, round, Refused, read.Cause, reply.Content, reply.Seconds, null);

            if (read.Cause is null)
            {
                return last;
            }
        }

        return last!;
    }
}
