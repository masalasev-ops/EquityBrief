using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EquityBrief.Core.News;

namespace EquityBrief.Core.NewsStudy;

// One story handed to the model of a trade: what its publisher called it, when it came out, how it opens, and whether it is the
// company's own or of its industry.
public sealed record StudyStory(string Title, DateTimeOffset Published, string Text, string Source, bool OfIndustry)
{
    public string? Link { get; init; }

    public string Key => KeyOf(Link, Title, Published);

    public static string KeyOf(string? link, string title, DateTimeOffset at) => StoryKey.Of(link, title, at);
}

// What the model answered of one trade's news, in the order the operator asked the questions.
public sealed record StudyAnswer(
    string Happened,
    string New,
    string Expected,
    string Profits,
    string For,
    IReadOnlyList<string> Affects,
    string Cause);

// The operator's six questions, asked of one trade's news without a word of how the trade ended. "The news does not say" is an answer
// each of them takes, and a trade with no news is asked nothing and says so.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
public static partial class StudyQuestion
{
    public const string NotSaid = "the news does not say";

    public static readonly string[] IsNew = ["new", "already known before this story", NotSaid];

    public static readonly string[] AgainstExpected = ["better than expected", "worse than expected", "about the same as expected", NotSaid];

    public static readonly string[] ProfitsChange = ["more profit", "less profit", "no change", NotSaid];

    public static readonly string[] Lasting = ["weeks", "months", "years", "no change", NotSaid];

    public static readonly string[] Others = ["a customer", "a supplier", "a rival", "the whole industry", "nobody else", NotSaid];

    public static readonly string[] Causes = ["the company", "its industry", "the government", "interest rates", "something else", NotSaid];

    // How many of a company's stories and of its industry's are handed over at most, and how much of each.
    public const int Stories = 40;
    public const int IndustryStories = 15;
    public const int StoryCharacters = 1200;

    public const int SentenceCharacters = 240;

    public const int AnswerTokens = 600;

    public static readonly string System = string.Join("\n",
        "You are given the news of one listed company from the thirty days before a certain day, and the main news of its industry from the same days. Nothing published later is given, and you are asked about nothing later. Answer six questions about what the news says, from the stories given and nothing else you know.",
        "",
        "Answer with a JSON object holding exactly these fields, in this order and nothing else.",
        "\"happened\": what happened, in one sentence of plain words. Where several things happened, the one that matters most to the company's business.",
        $"\"new\": whether it is new, or was already known before the stories given. One of: {Listed(IsNew)}.",
        $"\"expected\": whether it is better, worse or about the same as people expected. One of: {Listed(AgainstExpected)}.",
        $"\"profits\": whether it will change the company's profits. One of: {Listed(ProfitsChange)}.",
        $"\"for\": for how long it will. One of: {Listed(Lasting)}.",
        $"\"affects\": who else it affects, as a list. Any of: {Listed(Others)}.",
        $"\"cause\": what caused it. One of: {Listed(Causes)}.",
        "",
        $"Say \"{NotSaid}\" wherever the stories do not say it. Guess nothing, and do not say how the shares did afterwards.");

    // One trade as it is asked: its company and the stories, each with the day it came out, the company's first.
    public static string Prompt(string company, string ticker, string? industry, DateOnly before, IReadOnlyList<StudyStory> stories)
    {
        var asked = new StringBuilder(FormattableString.Invariant($"Company: {company} ({ticker})\nIndustry: {industry ?? "not known"}\nDay: {before:yyyy-MM-dd}\n"));

        Listing("The company's news", stories.Where(story => !story.OfIndustry));
        Listing("The industry's news", stories.Where(story => story.OfIndustry));

        return asked.ToString();

        void Listing(string heading, IEnumerable<StudyStory> of)
        {
            asked.Append('\n').Append(heading).Append(":\n");

            var any = false;

            foreach (var story in of.OrderBy(story => story.Published))
            {
                any = true;
                asked.Append(FormattableString.Invariant($"[{story.Published.UtcDateTime:d MMM yyyy}] {Plain(story.Title)}\n{Opening(story.Text)}\n\n"));
            }

            if (!any)
            {
                asked.Append("None was published.\n");
            }
        }
    }

    public static string Opening(string text) => Plain(text) is var plain && plain.Length > StoryCharacters ? plain[..StoryCharacters] : plain;

    internal static string Plain(string text) => Spaces().Replace(text, " ").Trim();

    public static JsonObject Schema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["happened"] = new JsonObject { ["type"] = "string", ["maxLength"] = SentenceCharacters },
            ["new"] = OneOf(IsNew),
            ["expected"] = OneOf(AgainstExpected),
            ["profits"] = OneOf(ProfitsChange),
            ["for"] = OneOf(Lasting),
            ["affects"] = new JsonObject { ["type"] = "array", ["items"] = OneOf(Others), ["minItems"] = 1, ["maxItems"] = Others.Length },
            ["cause"] = OneOf(Causes),
        },
        ["required"] = new JsonArray("happened", "new", "expected", "profits", "for", "affects", "cause"),
        ["additionalProperties"] = false,
    };

    // The answer read by code, every field held to its list; or why it cannot be read.
    public static (StudyAnswer? Answer, string? Cause) Read(string text)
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

        var happened = said["happened"] is JsonValue sentence && sentence.TryGetValue<string>(out var told) ? told.Trim() : string.Empty;
        var affects = said["affects"] is JsonArray each ? each.Select(one => one is JsonValue value && value.TryGetValue<string>(out var word) ? word : string.Empty).Distinct(StringComparer.Ordinal).ToArray() : [];

        return happened.Length == 0 ? (null, "the model said nothing of what happened")
            : affects.Length == 0 || affects.Except(Others, StringComparer.Ordinal).Any() ? (null, "the model named someone outside the list")
            : Word("new", IsNew) is { } isNew && Word("expected", AgainstExpected) is { } expected && Word("profits", ProfitsChange) is { } profits
                && Word("for", Lasting) is { } lasting && Word("cause", Causes) is { } cause
                ? (new StudyAnswer(happened, isNew, expected, profits, lasting, affects, cause), null)
                : (null, "the model gave an answer outside the lists");
    }

    public static string Listed(IEnumerable<string> answers) => string.Join("; ", answers);

    internal static JsonObject OneOf(IEnumerable<string> answers) => new() { ["type"] = "string", ["enum"] = new JsonArray([.. answers.Select(answer => (JsonNode?)answer)]) };

    // A gain or a loss as the model is shown it, with its sign.
    internal static string Told(double made) => (made * 100).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "%";

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
