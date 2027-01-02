using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EquityBrief.Core.News;

namespace EquityBrief.Core.NewsStudy;

// One story handed to the model of a trade: what its publisher called it, when it came out, how it opens, and whether it is the
// company's own, of its industry or of the whole market.
public sealed record StudyStory(string Title, DateTimeOffset Published, string Text, string Source, string Of)
{
    public const string Company = "company";
    public const string Industry = "industry";
    public const string Market = "market";

    public string? Link { get; init; }

    public string Key => KeyOf(Link, Title, Published);

    public static string KeyOf(string? link, string title, DateTimeOffset at) => StoryKey.Of(link, title, at);
}

// What the model answered of one trade's news, in the order the operator asked the questions: the main story by its number, nought where
// no story tells of anything, what happened in it, and the market's own worry or hope last.
public sealed record StudyAnswer(
    int Story,
    string Happened,
    string New,
    string Expected,
    string Profits,
    string For,
    IReadOnlyList<string> Affects,
    string Cause,
    string Market,
    string Mood,
    string Helps);

// The operator's seven questions, asked of one trade's news without a word of how the trade ended. "The news does not say" is an answer
// each of them takes, and a trade with no news of its own says so and is asked of the market's alone.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
// see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it
public static partial class StudyQuestion
{
    public const string NotSaid = "the news does not say";

    public static readonly string[] IsNew = ["new", "already known before this story", NotSaid];

    public static readonly string[] AgainstExpected = ["better than expected", "worse than expected", "about the same as expected", NotSaid];

    public static readonly string[] ProfitsChange = ["more profit", "less profit", "no change", NotSaid];

    public static readonly string[] Lasting = ["weeks", "months", "years", "no change", NotSaid];

    public static readonly string[] Others = ["a customer", "a supplier", "a rival", "the whole industry", "nobody else", NotSaid];

    public static readonly string[] Causes = ["the company", "its industry", "the government", "interest rates", "something else", NotSaid];

    public static readonly string[] Moods = ["worried", "hopeful", "both", NotSaid];

    public static readonly string[] Helping = ["it helps this company", "it hurts this company", "it does neither", NotSaid];

    // How many of a company's stories and of its industry's are handed over at most, and how much of each.
    public const int Stories = 40;
    public const int IndustryStories = 15;
    public const int StoryCharacters = 1200;

    public const int SentenceCharacters = 240;

    public const int AnswerTokens = 800;

    public static readonly string System = string.Join("\n",
        "You are given the news of one listed company from the thirty days before a certain day, the main news of its industry from the same days, each story with its number, and the main news of the whole stock market from the same days. Nothing published later is given, and you are asked about nothing later. Answer seven questions about what the news says, from the stories given and nothing else you know.",
        "",
        "Answer with a JSON object holding exactly these fields, in this order and nothing else.",
        "\"story\": the number of the main story, the one that matters most to the company's business. Where several stories tell of the same thing, the first of them. 0 where no numbered story tells of anything that matters to it.",
        $"\"happened\": what happened in it, in one sentence of plain words, or \"{NotSaid}\".",
        $"\"new\": whether it is new, or was already known before the stories given. One of: {Listed(IsNew)}.",
        $"\"expected\": whether it is better, worse or about the same as people expected. One of: {Listed(AgainstExpected)}.",
        $"\"profits\": whether it will change the company's profits. One of: {Listed(ProfitsChange)}.",
        $"\"for\": for how long it will. One of: {Listed(Lasting)}.",
        $"\"affects\": who else it affects, as a list. Any of: {Listed(Others)}.",
        $"\"cause\": what caused it. One of: {Listed(Causes)}.",
        $"\"market\": what the whole stock market was most worried or hopeful about over these days, in one sentence of plain words, or \"{NotSaid}\".",
        $"\"mood\": whether the market was worried or hopeful. One of: {Listed(Moods)}.",
        $"\"helps\": whether that helps or hurts this company. One of: {Listed(Helping)}.",
        "",
        $"Say \"{NotSaid}\" wherever the stories do not say it. Guess nothing, and do not say how the shares did afterwards.");

    // The stories in the order they are asked and stored in: the company's, its industry's and then the market's, each as they came out.
    // A numbered story's number is its place here, counted from one.
    public static IReadOnlyList<StudyStory> InOrder(IEnumerable<StudyStory> stories) =>
    [
        .. stories.OrderBy(story => story.Of switch { StudyStory.Company => 0, StudyStory.Industry => 1, _ => 2 })
            .ThenBy(story => story.Published)
            .ThenBy(story => story.Title, StringComparer.Ordinal),
    ];

    // How many of them carry a number: the company's and its industry's, and none of the market's.
    public static int Numbered(IEnumerable<StudyStory> stories) => stories.Count(story => story.Of != StudyStory.Market);

    // One trade as it is asked: its company and the stories, each with the day it came out.
    public static string Prompt(string company, string ticker, string? industry, DateOnly before, IReadOnlyList<StudyStory> stories)
    {
        var asked = new StringBuilder(FormattableString.Invariant($"Company: {company} ({ticker})\nIndustry: {industry ?? "not known"}\nDay: {before:yyyy-MM-dd}\n"));
        var number = 0;

        Listing("The company's news", StudyStory.Company);
        Listing("The industry's news", StudyStory.Industry);
        Listing("The market's news", StudyStory.Market);

        return asked.ToString();

        void Listing(string heading, string of)
        {
            asked.Append('\n').Append(heading).Append(":\n");

            var any = false;

            foreach (var story in InOrder(stories).Where(story => story.Of == of))
            {
                any = true;
                asked.Append(FormattableString.Invariant($"{(of == StudyStory.Market ? string.Empty : $"{++number}. ")}[{story.Published.UtcDateTime:d MMM yyyy}] {Plain(story.Title)}\n{Opening(story.Text, of == StudyStory.Market ? StudyMarket.Characters : StoryCharacters)}\n\n"));
            }

            if (!any)
            {
                asked.Append("None was published.\n");
            }
        }
    }

    public static string Opening(string text, int most = StoryCharacters) => Plain(text) is var plain && plain.Length > most ? plain[..most] : plain;

    internal static string Plain(string text) => Spaces().Replace(text, " ").Trim();

    public static JsonObject Schema(int numbered) => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["story"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["maximum"] = numbered },
            ["happened"] = new JsonObject { ["type"] = "string", ["maxLength"] = SentenceCharacters },
            ["new"] = OneOf(IsNew),
            ["expected"] = OneOf(AgainstExpected),
            ["profits"] = OneOf(ProfitsChange),
            ["for"] = OneOf(Lasting),
            ["affects"] = new JsonObject { ["type"] = "array", ["items"] = OneOf(Others), ["minItems"] = 1, ["maxItems"] = Others.Length },
            ["cause"] = OneOf(Causes),
            ["market"] = new JsonObject { ["type"] = "string", ["maxLength"] = SentenceCharacters },
            ["mood"] = OneOf(Moods),
            ["helps"] = OneOf(Helping),
        },
        ["required"] = new JsonArray("story", "happened", "new", "expected", "profits", "for", "affects", "cause", "market", "mood", "helps"),
        ["additionalProperties"] = false,
    };

    // The answer read by code, its story held to the numbers handed over and every other field to its list; or why it cannot be read.
    public static (StudyAnswer? Answer, string? Cause) Read(string text, int numbered)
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

        string Sentence(string name) => said[name] is JsonValue sentence && sentence.TryGetValue<string>(out var told) ? told.Trim() : string.Empty;

        if (said["story"] is not JsonValue number || !number.TryGetValue<int>(out var story) || story < 0 || story > numbered)
        {
            return (null, "the model named a story that was not handed over");
        }

        var (happened, market) = (Sentence("happened"), Sentence("market"));
        var affects = said["affects"] is JsonArray each ? each.Select(one => one is JsonValue value && value.TryGetValue<string>(out var word) ? word : string.Empty).Distinct(StringComparer.Ordinal).ToArray() : [];

        return happened.Length == 0 ? (null, "the model said nothing of what happened")
            : market.Length == 0 ? (null, "the model said nothing of the market")
            : affects.Length == 0 || affects.Except(Others, StringComparer.Ordinal).Any() ? (null, "the model named someone outside the list")
            : Word("new", IsNew) is { } isNew && Word("expected", AgainstExpected) is { } expected && Word("profits", ProfitsChange) is { } profits
                && Word("for", Lasting) is { } lasting && Word("cause", Causes) is { } cause && Word("mood", Moods) is { } mood && Word("helps", Helping) is { } helps
                ? (new StudyAnswer(story, happened, isNew, expected, profits, lasting, affects, cause, market, mood, helps), null)
                : (null, "the model gave an answer outside the lists");
    }

    public static string Listed(IEnumerable<string> answers) => string.Join("; ", answers);

    internal static JsonObject OneOf(IEnumerable<string> answers) => new() { ["type"] = "string", ["enum"] = new JsonArray([.. answers.Select(answer => (JsonNode?)answer)]) };

    // A gain or a loss as the model is shown it, with its sign.
    internal static string Told(double made) => (made * 100).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "%";

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
