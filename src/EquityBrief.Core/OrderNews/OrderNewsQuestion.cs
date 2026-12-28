using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.OrderNews;

// What the model answered of one story: yes, no or cannot tell, the kind of news and the number of the sentence it rests on.
public sealed record OrderNewsAnswer(string Answer, string Kind, int Sentence);

// The one fixed question about a story or a filing before a buy, and the second look a yes is put to. The model is handed one
// text at a time with the company's name out, answers a closed question first by the sentence it rests on, then its kind, then
// yes, no or cannot tell, and is then shown its own sentence and the title alone and asked whether they say one of the list
// happened to the company. A yes to both is put to the third look, which asks what the text states and from whose answers code
// decides. It is never asked about a stock, a price or an order.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public static class OrderNewsQuestion
{
    // A changed question is a new version, which the pin holds beside the hash of everything that decides what the model is sent.
    public const int Version = 2;

    // The first version whose yes to both looks is put to a third and decided by code from it.
    public const int ThirdLookFrom = 2;

    public const string Yes = "yes";
    public const string No = "no";
    public const string CannotTell = "cannot tell";

    public static IReadOnlyList<string> Answers { get; } = [Yes, No, CannotTell];

    // The tokens an answer may run to, which the longest answer of either look fits several times over.
    public const int AnswerTokens = 128;

    // Why an answer could not be read, each asked once more before it stands.
    public const string Empty = "empty";
    public const string CutOff = "cut off at its length";
    public const string NotJson = "not the object asked for";
    public const string OutsideTheList = "a word outside the list";

    // Why a yes reads as one the model could not tell.
    public const string YesWithNoKind = "a yes naming no kind";
    public const string NoSuchSentence = "a yes naming a sentence the text does not hold";

    public const string Question = "does this report something that happened to [company] that explains a fall in its price, or makes buying its shares now worse?";

    const string NotIt =
        "good or ordinary news; a writer's view, comparison, recommendation or forecast; a fall in the share price with no event at [company] named as its cause; " +
        "news of the market, an industry or another company; a sale of shares by one of its directors or holders; or a law firm's notice inviting shareholders to a case";

    // What a look at a whole numbered text opens on.
    public const string Opening =
        "You read one news story, or one filing with the SEC, about a listed company whose shares somebody is about to buy. " +
        "The company is written [company] and its ticker [ticker]. Every sentence opens on its number in square brackets, and [0] is the title.\n\n";

    public static string Instruction { get; } =
        Opening +
        "Answer one question: " + Question + "\n\n" +
        "Answer with a JSON object holding exactly three fields, in this order and nothing else.\n" +
        "\"sentence\" is the number of the one sentence that reports what happened, or 0 where the title alone reports it or nothing is reported.\n" +
        "\"kind\" is exactly one of these keys: " +
        string.Join("; ", OrderNewsKinds.All.Select(kind => kind.Key + ": " + kind.Covers)) + "; " + OrderNewsKinds.None + ": nothing of these is reported.\n" +
        "\"answer\" is one of: yes, no, cannot tell.\n\n" +
        "Answer yes where one of those things happened to [company], however much good news stands beside it. " +
        "Answer no where the text is " + NotIt + ". " +
        "Answer cannot tell where the text does not say enough.";

    public static string SecondInstruction { get; } =
        "You check one claim about a listed company, written [company], its ticker written [ticker]. " +
        "You are given the title of a news story or a filing and one sentence of it, and nothing else.\n\n" +
        "Answer one question: do these words say that one of the following happened to [company]?\n" +
        string.Join("\n", OrderNewsKinds.All.Select(kind => "- " + kind.Covers)) + "\n\n" +
        "Answer with a JSON object holding one field, \"answer\", which is one of: yes, no, cannot tell. " +
        "Answer yes only where the words themselves say so of [company]. " +
        "Answer no where they are " + NotIt + ". " +
        "Answer cannot tell where they do not say enough.";

    // The second look's text: the title and the sentence alone, or the title alone where the yes rests on it.
    public static string SecondText(NumberedText text, int sentence) =>
        "Title: " + text.Sent[0] + (sentence == 0 ? string.Empty : "\nSentence: " + text.Sent[sentence]);

    public static JsonObject Schema() => Object(
        ("sentence", new JsonObject { ["type"] = "integer", ["minimum"] = 0 }),
        ("kind", Listed(OrderNewsKinds.Keys)),
        ("answer", Listed(Answers)));

    public static JsonObject SecondSchema() => Object(("answer", Listed(Answers)));

    internal static JsonObject Object(params (string Name, JsonObject Of)[] fields)
    {
        var properties = new JsonObject();

        foreach (var (name, of) in fields)
        {
            properties[name] = of;
        }

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray([.. fields.Select(field => (JsonNode?)field.Name)]),
            ["additionalProperties"] = false,
        };
    }

    internal static JsonObject Listed(IEnumerable<string> words) => new() { ["type"] = "string", ["enum"] = new JsonArray([.. words.Select(word => (JsonNode?)word)]) };

    // The hash of everything that decides what the first two looks are sent and how their answers are read: both looks' words and
    // shapes, how a text is numbered and cut, and the versions of what takes the names out and what fits a filing to the window.
    // An answer to them given under another version of the question holding the same is the same answer.
    public static string BaseHash { get; } = HashOf(
        Instruction,
        Schema().ToJsonString(),
        SecondInstruction,
        SecondSchema().ToJsonString(),
        FormattableString.Invariant($"{OrderNewsText.Version} {OrderNewsText.StoryCharacters} {OrderNewsText.SentenceCharacters} {AnswerTokens}"),
        ReleaseAnonymiser.Version,
        ReleaseFit.Version);

    // The whole question's: the first two looks' and the third's words and shape for each kind that is put to it.
    public static string Hash { get; } = HashOf(
    [
        BaseHash,
        .. OrderNewsKinds.All.Where(kind => kind.Stops).SelectMany(kind => new[] { OrderNewsThird.Instruction(kind.Key, 0), OrderNewsThird.Schema(kind.Key).ToJsonString() }),
    ]);

    static string HashOf(params string[] parts) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts))));

    // The first look's answer read by code over a text of so many sentences, or why it could not be. A yes that names no kind or a
    // sentence the text does not hold rests on nothing, so it reads as one the model could not tell, and says which.
    public static (OrderNewsAnswer? Answer, string? Cause) Read(string? content, string? finish, int sentences)
    {
        if (Parsed(content, finish) is not ({ } read, null))
        {
            return (null, Parsed(content, finish).Cause);
        }

        var (answer, kind, sentence) = (Word(read, "answer"), Word(read, "kind"), Whole(read, "sentence"));

        if (answer is null || !Answers.Contains(answer, StringComparer.Ordinal) || kind is null || !OrderNewsKinds.Keys.Contains(kind, StringComparer.Ordinal) || sentence is not { } at)
        {
            return (null, OutsideTheList);
        }

        return answer != Yes ? (new OrderNewsAnswer(answer, kind, at), null)
            : kind == OrderNewsKinds.None ? (new OrderNewsAnswer(CannotTell, kind, at), YesWithNoKind)
            : at < 0 || at >= sentences ? (new OrderNewsAnswer(CannotTell, kind, at), NoSuchSentence)
            : (new OrderNewsAnswer(Yes, kind, at), null);
    }

    // The second look's answer read by code, or why it could not be.
    public static (string? Answer, string? Cause) ReadSecond(string? content, string? finish)
    {
        if (Parsed(content, finish) is not ({ } read, null))
        {
            return (null, Parsed(content, finish).Cause);
        }

        return Word(read, "answer") is { } answer && Answers.Contains(answer, StringComparer.Ordinal) ? (answer, null) : (null, OutsideTheList);
    }

    internal static (JsonObject? Read, string? Cause) Parsed(string? content, string? finish)
    {
        if (string.Equals(finish, ReleaseAnswers.BudgetReached, StringComparison.Ordinal))
        {
            return (null, CutOff);
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            return (null, Empty);
        }

        var start = content.IndexOf('{', StringComparison.Ordinal);
        var end = content.LastIndexOf('}');

        try
        {
            return start >= 0 && end > start && JsonNode.Parse(content[start..(end + 1)]) is JsonObject read ? (read, null) : (null, NotJson);
        }
        catch (JsonException)
        {
            return (null, NotJson);
        }
    }

    internal static string? Word(JsonObject read, string name) => Written(read, name)?.ToLowerInvariant();

    // A field's words as the model wrote them, none where it holds no words.
    internal static string? Written(JsonObject read, string name) =>
        read[name] is JsonValue value && value.TryGetValue<string>(out var word) ? word.Trim() : null;

    internal static int? Whole(JsonObject read, string name) =>
        read[name] is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;
}
