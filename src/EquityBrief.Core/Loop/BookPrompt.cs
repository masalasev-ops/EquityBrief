using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.Loop;

// One book's failure lists on an index: its past holdings of the early years and those bought since the rules restarted, a
// loser one that made no more than the book's benchmark over the sessions it was held.
public sealed record BookFailures(string Family, IReadOnlyList<FailureRow> Early, int EarlyHoldings, int EarlyLosers, IReadOnlyList<FailureRow> Live, int LiveHoldings, int LiveLosers)
{
    public string Book => Paper.SetupNames.ShortOf(Family);
}

// What the books of one index put to the researcher: each book's failure lists, and the book ideas the notebook holds for it.
public sealed record BookResearchInput(string Index, IReadOnlyList<BookFailures> Books, IReadOnlyList<ResearchNoted> Noted);

// One book idea the researcher answered: its line as code wrote it from the answer's closed choices, and its one sentence.
public sealed record ResearchBookIdea(BookLine Line, string Reason);

// What an answer was read into: its idea, none where it answered that nothing is worth testing, or the cause it was refused for.
public sealed record BookAnswerRead(ResearchBookIdea? Idea, bool None, string? Cause);

// The researcher's ask for a book idea, closed as its ask for a rule's is: the instruction, the prompt one index makes with no
// name, no ticker, no date and no figure of the later years, the schema its answer is held to, and the reader of its answer.
// Each index is asked for one idea a week, answered as one flat object of closed choices from the books' grammar's own lists
// and one sentence holding no digit, from which code writes the line.
// see: The researcher asks for one book idea an index a week from the books' failure lists, tested beside the ten rule ideas
// see: The books join the loop through a small closed grammar of their own, each book idea tested and corrected for luck as any idea
public static class BookPrompt
{
    // The stop and the readings an answer may leave out.
    public const string None = "none";

    public const string Instruction =
        "You are a researcher designing a book of stocks for one index. A book ranks every member by one to three readings, "
        + "holds the best-ranked few at an equal share of the account and no more than a tenth each, and reshuffles on a fixed "
        + "schedule. You are shown where the losing holdings of the books run on this index gather: for a reading of a stock "
        + "on the day it was bought, the share of the book's losers standing in the reading's lowest or highest three tenths "
        + "against the share of all its holdings there, first over the early years of a long history and then over the nights "
        + "since the books restarted, a loser a holding that made no more than its benchmark while it was held. You are also "
        + "shown the book ideas already tested, each with what it made on the early years and one word for the later years, "
        + "which you never see. Propose the strongest new book: the readings it ranks by, each weighted one to three and "
        + "ranked highest or lowest first, how many stocks it holds, its stop in typical days under the buy or none, its "
        + "take-profit at a multiple of the risk or none, which needs a stop, and how often it reshuffles. Never propose a "
        + "book already tested. Give one plain sentence of reasoning holding no number, no digit, no ticker and no company's "
        + "name. Reply with one JSON object and nothing else, as the schema shapes it, with has_idea false where no new book "
        + "is worth testing.";

    // The instruction's version, the first twelve hex characters of the SHA-256 of its bytes.
    public static string Version { get; } = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Instruction)))[..12];

    static readonly Regex Digit = new("[0-9]", RegexOptions.CultureInvariant);

    // The schema the answer is held to.
    public static JsonObject Schema()
    {
        static JsonObject Of(IEnumerable<string> values) => new() { ["type"] = "string", ["enum"] = new JsonArray([.. values.Select(value => (JsonNode)value)]) };

        var properties = new JsonObject { ["has_idea"] = new JsonObject { ["type"] = "boolean" } };

        for (var at = 1; at <= BookGrammar.MostReadings; at++)
        {
            properties[$"reading_{at}"] = Of(at == 1 ? IdeaGrammar.Readings : [None, .. IdeaGrammar.Readings]);
            properties[$"reading_{at}_weight"] = Of(BookGrammar.Weights.Select(weight => weight.ToString(CultureInfo.InvariantCulture)));
            properties[$"reading_{at}_first"] = Of(["highest", "lowest"]);
        }

        properties["hold"] = Of(BookGrammar.Holds.Select(holds => holds.ToString(CultureInfo.InvariantCulture)));
        properties["stop"] = Of([None, .. IdeaGrammar.StopDays.Select(IdeaGrammar.Number)]);
        properties["take_profit"] = Of([IdeaGrammar.TimeOnly, IdeaGrammar.Whole, IdeaGrammar.Half]);
        properties["multiple"] = Of(IdeaGrammar.Multiples.Select(IdeaGrammar.Number));
        properties["reshuffle"] = Of(BookGrammar.Spans.Select(span => span.Words));
        properties["reason"] = new JsonObject { ["type"] = "string", ["pattern"] = "^[^0-9]*$" };

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray([.. properties.Select(property => (JsonNode)property.Key)]),
            ["additionalProperties"] = false,
        };
    }

    // The prompt one index makes: each book's failure lists with the holdings and losers each read, the early years' and the
    // live nights' apart, and the book ideas the notebook holds, each with its early points a month and its later verdict's one
    // word.
    public static string For(BookResearchInput input)
    {
        var text = new StringBuilder();

        text.Append(CultureInfo.InvariantCulture, $"Index: the {IdeaGrammar.IndexWords(input.Index)}.\n\n");

        foreach (var book in input.Books)
        {
            ListOf(text, book.Book, "the early years", book.Early, book.EarlyHoldings, book.EarlyLosers);
            ListOf(text, book.Book, "the nights since the books restarted", book.Live, book.LiveHoldings, book.LiveLosers);
        }

        text.Append("Book ideas already tested on this index, which you must not propose again:\n");

        if (input.Noted.Count == 0)
        {
            text.Append("none yet\n");
        }

        foreach (var noted in input.Noted)
        {
            text.Append(CultureInfo.InvariantCulture, $"- {noted.Line} | the early years, points a month: {(noted.EarlyEdge is { } made ? made.ToString("+0.00;-0.00", CultureInfo.InvariantCulture) : "not read")} | the later years: {noted.Verdict}\n");
        }

        return text.ToString();
    }

    static void ListOf(StringBuilder text, string book, string span, IReadOnlyList<FailureRow> rows, int holdings, int losers)
    {
        text.Append(CultureInfo.InvariantCulture, $"{book}: where its losers gather over {span}, of its {holdings} past holdings, {losers} losers:\n");

        if (rows.Count == 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"no reading holds {FailureList.LeastInBand} of its past holdings in a band where its losers gather\n\n");

            return;
        }

        text.Append("reading | band | holdings in the band | losers in the band | share of its losers | share of its holdings\n");

        foreach (var row in rows)
        {
            text.Append(CultureInfo.InvariantCulture, $"{row.Reading} | {row.Band} | {row.InBand} | {row.LosersInBand} | {row.LosersShare.ToString("0%", CultureInfo.InvariantCulture)} | {row.PicksShare.ToString("0%", CultureInfo.InvariantCulture)}\n");
        }

        text.Append('\n');
    }

    // The key an answer is stored under: the instruction's version and the prompt, hashed.
    public static string Key(string prompt) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Version + "\n" + prompt)))[..32];

    // An answer read into its idea, or the cause it cannot be: one object; has_idea false an answer of no idea; otherwise its
    // closed choices writing a line the books' grammar parses, a second or third reading already named passed over, with a
    // sentence holding no digit.
    public static BookAnswerRead Read(string? content, string? finishReason, string index)
    {
        if (string.Equals(finishReason, ReleaseAnswers.BudgetReached, StringComparison.Ordinal))
        {
            return new(null, false, ReleaseAnswers.CutOff);
        }

        var text = (content ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();

        if (text.Length == 0)
        {
            return new(null, false, ReleaseAnswers.Empty);
        }

        JsonElement root;

        try
        {
            using var document = JsonDocument.Parse(text);

            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return new(null, false, ReleaseAnswers.NotOneObject);
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            return new(null, false, ReleaseAnswers.NotOneObject);
        }

        if (root.TryGetProperty("has_idea", out var has) && has.ValueKind == JsonValueKind.False)
        {
            return new(null, true, null);
        }

        string? Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        var sentence = string.Join(' ', (Text("reason") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));

        if (sentence.Length == 0)
        {
            return new(null, false, ResearchPrompt.NoReason);
        }

        if (Digit.IsMatch(sentence))
        {
            return new(null, false, ResearchPrompt.HoldsDigit);
        }

        return BookGrammar.Parse(LineOf(index, Text)).Line is { } line ? new(new ResearchBookIdea(line, sentence), false, null) : new(null, false, ResearchPrompt.NotInGrammar);
    }

    // The line an answer's closed choices write, each reading named once.
    static string LineOf(string index, Func<string, string?> choice)
    {
        var named = new HashSet<string>(StringComparer.Ordinal);
        var ranked = new List<string>();

        for (var at = 1; at <= BookGrammar.MostReadings; at++)
        {
            if (choice($"reading_{at}") is { } reading && reading != None && named.Add(reading))
            {
                ranked.Add($"{reading} {choice($"reading_{at}_weight")} {choice($"reading_{at}_first")}");
            }
        }

        var (stop, profit) = (choice("stop"), choice("take_profit"));

        return string.Join(IdeaGrammar.Separator,
        [
            "book " + IdeaGrammar.WordOf(index),
            "rank by " + string.Join(", ", ranked),
            "hold " + choice("hold"),
            stop == None ? "stop none" : $"stop {stop} typical days",
            profit == IdeaGrammar.TimeOnly ? "take profit none" : $"take profit {profit} at {choice("multiple")} risks",
            "reshuffle " + choice("reshuffle"),
        ]);
    }
}
