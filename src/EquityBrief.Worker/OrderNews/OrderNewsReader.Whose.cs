using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// Whose news each story read before a buy is, by the one check every line of every page passes. Most of a morning's stories stop
// nothing and draw nothing, so the model is asked it where the answer decides something: first, before any look, of a story whose title
// and opening name its company nowhere, and after its looks of one they found bad news, of an analyst's or a writer's view, and of one
// its shares fell far on. An analyst's is asked besides whether he cut or raised a rating or a price target, which alone is told of.
// The question is the labels' own, and it is asked only once the marked stories have been read by it and by this model: before that a
// story naming its company nowhere is left out and every other one stands as its looks leave it.
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
// see: A change of the news question or its model goes live only after the marked stories are read again
public sealed partial class OrderNewsReader
{
    // Why a story that names its company nowhere is left out where whose news it is cannot be asked.
    public const string WhoseNotAsked = "its title and its opening name the company nowhere, and whose news it is was not asked";

    // Whose news the model answered a story is, none where it gave no answer code can read, and what an analyst changed by it, none
    // where that was not asked or not answered.
    sealed record WhoseAnswer(string? About, string? Change);

    // Whether a story still owes the model a question: whose news it is where it names its company nowhere, a look where it is the
    // company's own, and after its looks whose it is and what an analyst changed, where what it comes to rests on that.
    bool Owes(Working working, Known known, string ticker, Stored first, Stored story, Answered? answer, WhoseAnswer? whose)
    {
        var asks = working.Model.AsksWhose;

        if (asks && !known.Names(ticker, story) && whose?.About != WhoseNews.Its)
        {
            return whose?.About is null;
        }

        return OwesALook(working, answer) || (asks && (OwesWhose(known, ticker, first, story, answer, whose) || OwesTheChange(known, ticker, story, answer, whose)));
    }

    static bool OwesALook(Working working, Answered? answer) => answer is null || (working.Model.Pin is { ThirdLook: true } && answer is { Held: true, Third: null });

    // Whether whose news a story is decides what it comes to, and nothing says it yet: both looks held it bad news, they found it a
    // view, or its shares fell far on it and its title names the company.
    bool OwesWhose(Known known, string ticker, Stored first, Stored story, Answered? answer, WhoseAnswer? whose) =>
        whose?.About is null
        && known.Settled(ticker, story) is null
        && (answer is { Held: true } or { IsAView: true }
            || OrderStoryRule.FellOn(new StoryRead(first.Id, first.At, first.Title, first.Link, first.Site, StoryRead.Clear), false, ticker, known.CompanyOf(ticker), known.Members, FirstClose.Of(known.Bars.GetValueOrDefault(ticker) ?? [], first.At, clock.UtcNow)) is not null);

    static bool OwesTheChange(Known known, string ticker, Stored story, Answered? answer, WhoseAnswer? whose) =>
        !story.Filing && answer is { IsAView: true } && whose?.Change is null && (known.Settled(ticker, story)?.Own ?? whose?.About == WhoseNews.Its);

    // Each story put to the model in turn, its answers kept as they arrive, until none is left or the model can be asked no more.
    async Task AskEachAsync(Working working, Known known, string ticker, IEnumerable<(Stored First, Stored Asked)> stories, ReleaseFiler filer, Dictionary<string, Answered> answers, Dictionary<string, WhoseAnswer> whose, CancellationToken cancellation)
    {
        foreach (var (first, story) in stories)
        {
            await StandAsideAsync(working, cancellation);

            if (!await ReadyAsync(working, cancellation))
            {
                return;
            }

            try
            {
                await AskOneAsync(working, known, ticker, first, story, filer, answers, whose, cancellation);
            }
            catch (Exception ended) when (ended is ReadingRuntimeUnavailable or NotThePins)
            {
                working.Model.Why = ended.Message;

                return;
            }
        }
    }

    // One story's questions, in the order its answers decide which of them is left to ask. What was answered of whose it is stands in
    // one row, with what an analyst changed where that was asked too.
    async Task AskOneAsync(Working working, Known known, string ticker, Stored first, Stored story, ReleaseFiler filer, Dictionary<string, Answered> answers, Dictionary<string, WhoseAnswer> whose, CancellationToken cancellation)
    {
        var asks = working.Model.AsksWhose;
        var stands = whose.GetValueOrDefault(story.Id);
        Look<NewsAnswer>? told = null;

        if (asks && stands?.About is null && !known.Names(ticker, story))
        {
            told = await WhoseAsync(working, known, ticker, story, cancellation);
            stands = new WhoseAnswer(told.Answer?.About, null);
        }

        if (!asks || known.Names(ticker, story) || stands?.About == WhoseNews.Its)
        {
            if (OwesALook(working, answers.GetValueOrDefault(story.Id)))
            {
                answers[story.Id] = await AskAsync(working, ticker, story, answers.GetValueOrDefault(story.Id), filer, cancellation);
            }

            if (asks && told is null && OwesWhose(known, ticker, first, story, answers.GetValueOrDefault(story.Id), stands))
            {
                told = await WhoseAsync(working, known, ticker, story, cancellation);
                stands = new WhoseAnswer(told.Answer?.About, null);
            }
        }

        Look<string>? analyst = null;

        if (asks && OwesTheChange(known, ticker, story, answers.GetValueOrDefault(story.Id), stands))
        {
            analyst = await AnalystAsync(working, known, ticker, story, cancellation);
            stands = new WhoseAnswer(stands?.About ?? WhoseNews.Its, analyst.Answer);
        }

        if (told is null && analyst is null)
        {
            return;
        }

        whose[story.Id] = stands!;

        await KeepWhoseAsync(working, ticker, story.Id, stands!, told, analyst, cancellation);
    }

    Task<Look<NewsAnswer>> WhoseAsync(Working working, Known known, string ticker, Stored story, CancellationToken cancellation)
    {
        working.WhoseAsked++;

        return LookAsync(
            working,
            NewsInstruction.System,
            NewsInstruction.Prompt(known.CompanyOf(ticker) ?? ticker, ticker, story.Title, story.Text),
            NewsInstruction.Schema(),
            (reply, _) => CutOff(reply) ? (null, NewsInstruction.CutOff) : NewsInstruction.Read(reply.Content ?? string.Empty),
            cancellation);
    }

    Task<Look<string>> AnalystAsync(Working working, Known known, string ticker, Stored story, CancellationToken cancellation)
    {
        working.WhoseAsked++;

        return LookAsync<string>(
            working,
            AnalystInstruction.System,
            AnalystInstruction.Prompt(known.CompanyOf(ticker) ?? ticker, ticker, story.Title, story.Text),
            AnalystInstruction.Schema(),
            (reply, _) => CutOff(reply) ? (null, NewsInstruction.CutOff) : AnalystInstruction.Read(reply.Content ?? string.Empty) is { } change ? (change, null) : (null, NewsInstruction.NotJson),
            cancellation);
    }

    static bool CutOff(ReadingReply reply) => string.Equals(reply.FinishReason, ReleaseAnswers.BudgetReached, StringComparison.Ordinal);

    // What a story comes to once whose news it is counts. Another's stops nothing and is told of nowhere, however far the shares fell
    // that day; one that would stop a buy and whose question has no answer is not read, so it holds the order as any unread story
    // does; and a view carries what the analyst changed, which its line says or is not drawn.
    static StoryRead ByWhose(Known known, string ticker, StockStories stock, OwnStory own, StoryRead read)
    {
        var settled = known.Settled(ticker, own.Asked);
        var whose = own.Whose?.About is { } about
            ? WhoseNews.BeforeABuy(settled, about, own.Asked.Title, own.Answer.Held ? own.Answer.Words : null, ticker, known.CompanyOf(ticker), known.Members)
            : settled;

        if (whose is { Own: false } another)
        {
            return read with { State = own.Answer.Held ? StoryRead.LetGo : StoryRead.Clear, Why = own.Answer.Held ? OrderStoryRule.AnotherCompany : another.Said, From = null, Settled = null, Fell = null };
        }

        if (whose is null && stock.AsksWhose && (read.State is StoryRead.Bad or StoryRead.Waits || read.Fell is not null))
        {
            return read with { State = StoryRead.Unread, From = null, Settled = null, Fell = null };
        }

        return read.State == StoryRead.Opinion ? read with { Change = own.Whose?.Change } : read;
    }

    async Task KeepWhoseAsync(Working working, string ticker, string story, WhoseAnswer stands, Look<NewsAnswer>? told, Look<string>? analyst, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertWhose;
        insert.Parameters.AddWithValue("$ticker", ticker);
        insert.Parameters.AddWithValue("$story", story);
        insert.Parameters.AddWithValue("$question", NewsInstruction.Hash);
        insert.Parameters.AddWithValue("$pin", working.Model.Pin!.Id);
        insert.Parameters.AddWithValue("$run_id", working.RunId);
        insert.Parameters.AddWithValue("$about", (object?)stands.About ?? DBNull.Value);
        insert.Parameters.AddWithValue("$says", (object?)told?.Answer?.Label.Reason ?? DBNull.Value);
        insert.Parameters.AddWithValue("$kind", (object?)told?.Answer?.Label.Kind ?? DBNull.Value);
        insert.Parameters.AddWithValue("$direction", (object?)told?.Answer?.Label.Direction ?? DBNull.Value);
        insert.Parameters.AddWithValue("$change", (object?)stands.Change ?? DBNull.Value);
        insert.Parameters.AddWithValue("$cause", (object?)(told?.Cause ?? analyst?.Cause) ?? DBNull.Value);
        insert.Parameters.AddWithValue("$seconds", (told?.Seconds ?? 0) + (analyst?.Seconds ?? 0));
        insert.Parameters.AddWithValue("$at", Instant(clock.UtcNow));

        working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
    }

    // An answer stands under every version of the looks' question that names the same model at the same settings, as long as the
    // question of whose news it is stands.
    const string WhoseKept = @"
        SELECT one.story_id, one.about, one.change
        FROM order_story_whose AS one
        JOIN order_news_pin AS given ON given.id = one.pin
        JOIN order_news_pin AS asked ON asked.id = $pin
        WHERE one.ticker = $ticker AND one.question_sha256 = $question AND one.about IS NOT NULL
          AND given.model = asked.model AND given.sha256 = asked.sha256 AND given.seed = asked.seed
          AND given.temperature = asked.temperature AND given.answer_tokens = asked.answer_tokens AND given.context = asked.context
        ORDER BY one.asked_at, one.rowid;";

    // Each of a stock's stories the model has answered whose news it is, by the newest answer, with what an analyst changed by the
    // newest that says it.
    static async Task<Dictionary<string, WhoseAnswer>> WhoseKeptAsync(SqliteConnection connection, string ticker, long pin, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = WhoseKept;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$question", NewsInstruction.Hash);
        command.Parameters.AddWithValue("$pin", pin);

        var answers = new Dictionary<string, WhoseAnswer>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var story = reader.GetString(0);

            answers[story] = new WhoseAnswer(reader.GetString(1), reader.IsDBNull(2) ? answers.GetValueOrDefault(story)?.Change : reader.GetString(2));
        }

        return answers;
    }
}
