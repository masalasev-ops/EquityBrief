using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EquityBrief.Core.NewsStudy;

// One thing the model suggests separates the trades that made money from those that lost: in a sentence, as a question a yes or a no
// answers from what was known before the buy, and which of the two a yes goes with.
public sealed record StudyIdea(int Number, string Words, string Question, bool WithWinners);

// A trade of the earlier half as the model is shown it: what was known before its buy, what the model answered of its news, none where
// it had none, and how it ended.
public sealed record StudyShown(string Index, string Strategy, string? Industry, int Stories, StudyAnswer? Answer, double Made);

// The step between the two halves. The model is shown the earlier half's answers beside how each trade ended, and no trade of the later
// half, and suggests at most ten things; each is written down with the time before a story of the later half is read. Then each is
// asked of the later half's trades as a question, without a word of how any of them ended, and code alone counts.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
public static class StudyIdeas
{
    public const int Most = 10;

    public const int WordsCharacters = 240;

    public const int AnswerTokens = 3000;

    public const string Yes = "yes";
    public const string No = "no";

    public static readonly string[] Answers = [Yes, No, StudyQuestion.NotSaid];

    const string Winners = "the winners";
    const string Losers = "the losers";

    public static readonly string SuggestSystem = string.Join("\n",
        "You are given finished share trades. For each you see what was known before the buy: the index, the rule that bought it, its industry, and what the news of the thirty days before said. Beside it stands how the trade ended, in per cent after costs.",
        $"Suggest up to {Most} things that separate the trades that made money from those that lost. They may come from the answers shown or be something else the news or the facts could tell. Fewer and clearer is better than many.",
        "",
        "Each has to be something that can be known before a buy. Nothing that needs the end of a trade, or anything after its buy, may be suggested.",
        "",
        "Answer with a JSON object holding one field, \"suggestions\", a list. Each item holds exactly three fields, in this order.",
        "\"words\": the suggestion in one sentence of plain words.",
        "\"question\": the same as a question a yes or a no answers for one trade, from its news and facts before the buy.",
        $"\"yes_goes_with\": \"{Winners}\" or \"{Losers}\".");

    public static string SuggestPrompt(IReadOnlyList<StudyShown> earlier)
    {
        var shown = new StringBuilder();

        for (var at = 0; at < earlier.Count; at++)
        {
            var one = earlier[at];

            shown.Append(FormattableString.Invariant($"Trade {at + 1}. {one.Index}. Rule: {one.Strategy}. Industry: {one.Industry ?? "not known"}. Stories: {one.Stories}.\n"));
            shown.Append(one.Answer is { } said
                ? $"What happened: {said.Happened} New: {said.New}. Against what was expected: {said.Expected}. Profits: {said.Profits}, for: {said.For}. Affects: {string.Join(", ", said.Affects)}. Cause: {said.Cause}.\n"
                : "There was no news.\n");
            shown.Append($"Ended: {StudyQuestion.Told(one.Made)}\n\n");
        }

        return shown.ToString();
    }

    public static JsonObject SuggestSchema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["suggestions"] = new JsonObject
            {
                ["type"] = "array",
                ["minItems"] = 1,
                ["maxItems"] = Most,
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["words"] = new JsonObject { ["type"] = "string", ["maxLength"] = WordsCharacters },
                        ["question"] = new JsonObject { ["type"] = "string", ["maxLength"] = WordsCharacters },
                        ["yes_goes_with"] = StudyQuestion.OneOf([Winners, Losers]),
                    },
                    ["required"] = new JsonArray("words", "question", "yes_goes_with"),
                    ["additionalProperties"] = false,
                },
            },
        },
        ["required"] = new JsonArray("suggestions"),
        ["additionalProperties"] = false,
    };

    // The suggestions read by code, each once; or why they cannot be read.
    public static (IReadOnlyList<StudyIdea> Ideas, string? Cause) ReadSuggestions(string text)
    {
        if (Parsed(text)?["suggestions"] is not JsonArray each || each.Count is 0 or > Most)
        {
            return ([], "the model's suggestions could not be read");
        }

        var ideas = new List<StudyIdea>();

        foreach (var one in each)
        {
            var (words, question, with) = (Word(one, "words"), Word(one, "question"), Word(one, "yes_goes_with"));

            if (words.Length == 0 || question.Length == 0 || with is not (Winners or Losers))
            {
                return ([], "a suggestion lacks its words, its question or whom it goes with");
            }

            if (!ideas.Any(idea => idea.Question == question))
            {
                ideas.Add(new StudyIdea(ideas.Count + 1, words, question, with == Winners));
            }
        }

        return (ideas, null);
    }

    public static readonly string AskSystem = string.Join("\n",
        "You are given the news of one listed company from the thirty days before a certain day, the main news of its industry from the same days, and a few facts of a trade that bought its shares on that day. Nothing later is given. Answer each numbered question from these alone.",
        "",
        $"Answer with a JSON object holding one field, \"answers\", a list with one answer for each question in their order. Each is one of: {StudyQuestion.Listed(Answers)}.",
        $"Say \"{StudyQuestion.NotSaid}\" wherever neither the stories nor the facts say. Guess nothing.");

    public static string AskPrompt(string newsPrompt, string index, string strategy, IReadOnlyList<StudyIdea> ideas) =>
        $"{newsPrompt}\nThe trade: index {index}, rule: {strategy}.\n\nQuestions:\n{string.Join("\n", ideas.Select(idea => $"{idea.Number}. {idea.Question}"))}\n";

    public static JsonObject AskSchema(int ideas) => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["answers"] = new JsonObject { ["type"] = "array", ["items"] = StudyQuestion.OneOf(Answers), ["minItems"] = ideas, ["maxItems"] = ideas },
        },
        ["required"] = new JsonArray("answers"),
        ["additionalProperties"] = false,
    };

    public static (IReadOnlyList<string>? Answers, string? Cause) ReadAnswers(string text, int ideas) =>
        Parsed(text)?["answers"] is JsonArray each && each.Count == ideas
        && each.Select(one => one is JsonValue value && value.TryGetValue<string>(out var word) ? word : string.Empty).ToArray() is var said
        && said.All(word => Answers.Contains(word, StringComparer.Ordinal))
            ? (said, null)
            : (null, "the model's answers could not be read");

    static JsonObject? Parsed(string text)
    {
        try
        {
            return JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static string Word(JsonNode? of, string name) => of?[name] is JsonValue value && value.TryGetValue<string>(out var word) ? word.Trim() : string.Empty;
}
