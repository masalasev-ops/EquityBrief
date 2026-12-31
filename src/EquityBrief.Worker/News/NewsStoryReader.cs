using System.Text.Json.Nodes;
using EquityBrief.Core.News;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;

namespace EquityBrief.Worker.News;

// What one story came to on one company: labelled, not its news, or an answer code cannot read, with why and with the label.
public sealed record NewsRead(string Outcome, string? Cause, NewsLabel? Label);

// The reading of one story for one company, start to end: what its words settle, then whose news it is and what it says, then for
// an analyst's story whether a rating or a price target was changed. The labeller and the test of the marked stories read through
// this one piece, so what is tested is what is run.
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
// see: A change of the news question or its model goes live only after the marked stories are read again
public sealed class NewsStoryReader(IReadingModelFeed feed, string model, int seed, int answerTokens)
{
    // How many times the model was asked, and the model that answered.
    public int Calls { get; private set; }

    public string? Answered { get; private set; }

    // What a story came to, or none where the runtime did not answer it, which leaves it to be asked again.
    public async Task<NewsRead?> ReadAsync(string ticker, string company, string title, string text, MemberNames members, CancellationToken cancellation)
    {
        var settled = WhoseNews.Settled(title, text, ticker, company, members);

        if (settled is { Own: false })
        {
            return new NewsRead(NewsLabelling.NotIts, settled.Said, null);
        }

        var (answer, cause, answered) = await PutAsync(NewsInstruction.System, NewsInstruction.Prompt(company, ticker, title, text), NewsInstruction.Schema(), NewsInstruction.Read, cancellation);

        if (!answered)
        {
            return null;
        }

        if (answer is null)
        {
            return new NewsRead(NewsLabelling.Unreadable, cause, null);
        }

        if (WhoseNews.Of(settled, answer.About) is { Own: false } another)
        {
            return new NewsRead(NewsLabelling.NotIts, another.Said, null);
        }

        string? change = null;

        if (answer.Label.Kind == NewsInstruction.Analyst)
        {
            (change, _, answered) = await PutAsync<string>(AnalystInstruction.System, AnalystInstruction.Prompt(company, ticker, title, text), AnalystInstruction.Schema(), said => (AnalystInstruction.Read(said), null), cancellation);

            if (!answered)
            {
                return null;
            }
        }

        return new NewsRead(NewsLabelling.Labelled, null, NewsInstruction.Stored(answer.Label, change));
    }

    // One question put to the model of one story: asked once more where its answer was cut off at its budget or empty, and read once
    // where it arrived whole.
    async Task<(T? Read, string? Cause, bool Answered)> PutAsync<T>(string instruction, string prompt, JsonObject schema, Func<string, (T?, string?)> read, CancellationToken cancellation)
        where T : class
    {
        var request = new ReadingRequest(model, instruction, prompt, seed, answerTokens, schema);
        (T? Read, string? Cause) answer = (null, null);
        var answered = false;

        for (var ask = 0; ask <= ReadingSettings.AskedAgain && answer.Read is null; ask++)
        {
            ReadingReply reply;

            try
            {
                reply = await feed.AskAsync(request, cancellation);
            }
            catch (ReadingRefused)
            {
                Calls++;
                continue;
            }

            Calls++;
            answered = true;
            Answered ??= reply.Model;

            var cut = string.Equals(reply.FinishReason, ReleaseAnswers.BudgetReached, StringComparison.Ordinal);

            answer = cut ? (null, NewsInstruction.CutOff) : read(reply.Content ?? string.Empty);

            if (answer.Read is null && !cut && !string.IsNullOrWhiteSpace(reply.Content))
            {
                break;
            }
        }

        return (answer.Read, answer.Cause, answered);
    }
}
