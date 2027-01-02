using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EquityBrief.Core.NewsStudy;

// What the model answered of a stock's two months of news: the number of the one story that changes most what the company is worth,
// nought where none does, and of that story what happened, what kind it is, whether it is good or bad for the company, whether it is
// new, and how it stands against what people expected.
public sealed record WinnerAnswer(int Story, string Happened, string Kind, string Way, string New, string Expected);

// The question asked of each stock drawn. The model is told neither that the stock rose nor that others did not, so what it finds in a
// winner's news it would have found in any stock's.
// see: The big winners' news is read beside one other stock of the same month, and the model is never told which is which
public static class WinnerQuestion
{
    public const string Good = "good for the company";
    public const string Bad = "bad for the company";
    public const string Neither = "neither";

    public static readonly string[] Ways = [Good, Bad, Neither, StudyQuestion.NotSaid];

    public static readonly string[] Kinds =
    [
        "its results",
        "its own outlook raised or cut",
        "a takeover or a merger",
        "a contract or an order",
        "a product or an approval",
        "an analyst's opinion",
        "its industry or the price of what it sells",
        "the government or a court",
        "a place in an index",
        "money raised, paid out or used to buy back shares",
        "its managers",
        "something else",
        StudyQuestion.NotSaid,
    ];

    // How many of a stock's stories over the two months are handed over at most.
    public const int Stories = 60;

    public const int AnswerTokens = 400;

    public static readonly string System = string.Join("\n",
        "You are given the numbered news stories of one listed company over two months. Find the one story that changes most what the company is worth, and answer six questions about it, from the stories given and nothing else you know. You are not told how the shares did, and you do not say how they did.",
        "",
        "Answer with a JSON object holding exactly these fields, in this order and nothing else.",
        "\"story\": the number of that story. Where several stories tell of the same thing, the first of them. 0 where no story changes what the company is worth.",
        "\"happened\": what happened, in one sentence of plain words.",
        $"\"kind\": what it is about. One of: {StudyQuestion.Listed(Kinds)}.",
        $"\"way\": whether it is good or bad for the company. One of: {StudyQuestion.Listed(Ways)}.",
        $"\"new\": whether it is new, or was already known before the stories given. One of: {StudyQuestion.Listed(StudyQuestion.IsNew)}.",
        $"\"expected\": whether it is better, worse or about the same as people expected. One of: {StudyQuestion.Listed(StudyQuestion.AgainstExpected)}.",
        "",
        $"Say \"{StudyQuestion.NotSaid}\" wherever the stories do not say it. Guess nothing. A story that only says the shares rose or fell is not what changed the company's worth.");

    // The stories in the order they came out, each with its number and its time.
    public static string Prompt(string company, string ticker, string? industry, IReadOnlyList<StudyStory> stories)
    {
        var asked = new StringBuilder(FormattableString.Invariant($"Company: {company} ({ticker})\nIndustry: {industry ?? "not known"}\n\nThe stories:\n"));

        for (var at = 0; at < stories.Count; at++)
        {
            asked.Append(FormattableString.Invariant($"[{at + 1}] {stories[at].Published.UtcDateTime:d MMM yyyy, HH:mm} UTC. {StudyQuestion.Plain(stories[at].Title)}\n{StudyQuestion.Opening(stories[at].Text)}\n\n"));
        }

        return asked.ToString();
    }

    public static JsonObject Schema(int stories) => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["story"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["maximum"] = stories },
            ["happened"] = new JsonObject { ["type"] = "string", ["maxLength"] = StudyQuestion.SentenceCharacters },
            ["kind"] = StudyQuestion.OneOf(Kinds),
            ["way"] = StudyQuestion.OneOf(Ways),
            ["new"] = StudyQuestion.OneOf(StudyQuestion.IsNew),
            ["expected"] = StudyQuestion.OneOf(StudyQuestion.AgainstExpected),
        },
        ["required"] = new JsonArray("story", "happened", "kind", "way", "new", "expected"),
        ["additionalProperties"] = false,
    };

    // The answer read by code, its story held to the ones handed over; or why it cannot be read.
    public static (WinnerAnswer? Answer, string? Cause) Read(string text, int stories)
    {
        JsonObject? said;

        try
        {
            said = JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            said = null;
        }

        if (said is null)
        {
            return (null, "the model's answer could not be read");
        }

        string? Word(string name, string[] allowed) => said[name] is JsonValue value && value.TryGetValue<string>(out var word) && allowed.Contains(word, StringComparer.Ordinal) ? word : null;

        if (said["story"] is not JsonValue number || !number.TryGetValue<int>(out var story) || story < 0 || story > stories)
        {
            return (null, "the model named a story that was not handed over");
        }

        var happened = said["happened"] is JsonValue sentence && sentence.TryGetValue<string>(out var told) ? told.Trim() : string.Empty;

        return happened.Length == 0 && story > 0 ? (null, "the model said nothing of what happened")
            : Word("kind", Kinds) is { } kind && Word("way", Ways) is { } way && Word("new", StudyQuestion.IsNew) is { } isNew && Word("expected", StudyQuestion.AgainstExpected) is { } expected
                ? (new WinnerAnswer(story, happened, kind, way, isNew, expected), null)
                : (null, "the model gave an answer outside the lists");
    }
}
