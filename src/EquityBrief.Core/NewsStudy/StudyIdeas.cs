using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EquityBrief.Core.NewsStudy;

// A suggestion that rests on one of the figures code adds to a trade: which, and the level a yes is at least or under.
public sealed record StudyMeasure(string Figure, bool AtLeast, double Level);

// One thing the model suggests separates the trades that made money from those that lost: in a sentence, as a question a yes or a no
// answers from what was known before the buy, which of the two a yes goes with, and the figure and level it rests on where it rests on
// one, which code then answers and no model.
public sealed record StudyIdea(int Number, string Words, string Question, bool WithWinners)
{
    public StudyMeasure? By { get; init; }
}

// A trade of the earlier half as the model is shown it: what was known before its buy, what the model answered of its news, none where
// it could not be read, what code added to it, and how it ended with what its index's fund made over the same days.
public sealed record StudyShown(string Index, string Strategy, string? Industry, int Stories, StudyAnswer? Answer, StudyFacts Facts, double Made, double? FundMade);

// The step between the two halves. The model is shown the earlier half's answers beside how each trade ended, and no trade of the later
// half, and suggests at most ten things; each is written down with the time before a story of the later half is read. Then each is
// asked of the later half's trades as a question, without a word of how any of them ended, and code alone counts. One that rests on a
// figure is answered by code from the figure.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
// see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it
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

    const string AtLeast = "at least";
    const string Under = "under";

    public static readonly string SuggestSystem = string.Join("\n",
        "You are given finished share trades in the order they were bought. For each you see what was known before the buy: the index, the rule that bought it, its industry, what the news of the thirty days before said of the company and of the whole market, and some figures. Beside it stands how the trade ended, in per cent after costs, what a fund of the whole index made over the same days, and how far ahead of the fund or behind it the trade was.",
        $"Suggest up to {Most} things that separate the trades that made money from those that lost. They may come from the answers shown or be something else the news or the figures could tell. Fewer and clearer is better than many.",
        "In weeks when the whole market rose, most trades made money, and that says nothing of the stock. So look at whether a trade was ahead of its fund or behind it as well as at whether it made money.",
        "",
        "Each has to be something that can be known before a buy. Nothing that needs the end of a trade, or anything after its buy, may be suggested, and what the fund made over the trade's own days is known only after it.",
        "",
        "Answer with a JSON object holding one field, \"suggestions\", a list. Each item holds exactly these fields, in this order.",
        "\"words\": the suggestion in one sentence of plain words.",
        "\"question\": the same as a question a yes or a no answers for one trade, from its news and figures before the buy.",
        $"\"figure\": where the question is about one of the figures alone, that figure, and otherwise \"{StudyFigures.None}\". One of: {StudyQuestion.Listed([.. StudyFigures.Names, StudyFigures.None])}.",
        $"\"way\": \"{AtLeast}\" or \"{Under}\", where a figure is named, for which side of the level a yes is.",
        "\"level\": the level itself, a number in the figure's own unit, and 0 where no figure is named.",
        $"\"yes_goes_with\": \"{Winners}\" or \"{Losers}\".");

    public static string SuggestPrompt(IReadOnlyList<StudyShown> earlier)
    {
        var shown = new StringBuilder();

        for (var at = 0; at < earlier.Count; at++)
        {
            var one = earlier[at];

            shown.Append(FormattableString.Invariant($"Trade {at + 1}. {one.Index}. Rule: {one.Strategy}. Industry: {one.Industry ?? "not known"}. Stories of its own: {one.Stories}.\n"));
            shown.Append(Said(one.Answer)).Append('\n');
            shown.Append($"Figures: {StudyFigures.Told(one.Facts)}.\n");
            shown.Append(one.FundMade is { } fund
                ? $"Ended: {StudyQuestion.Told(one.Made)}. The fund over the same days: {StudyQuestion.Told(fund)}. {Apart(one.Made - fund)}.\n\n"
                : $"Ended: {StudyQuestion.Told(one.Made)}. The fund over the same days: not known.\n\n");
        }

        return shown.ToString();
    }

    // What was answered of a trade's news in one line, as both the earlier half and a later trade's questions show it.
    static string Said(StudyAnswer? answer) => answer is { } said
        ? $"What happened: {said.Happened} New: {said.New}. Against what was expected: {said.Expected}. Profits: {said.Profits}, for: {said.For}. Affects: {string.Join(", ", said.Affects)}. Cause: {said.Cause}. The market: {said.Market} It was: {said.Mood}. For this company: {said.Helps}."
        : "Nothing could be read of its news.";

    static string Apart(double points) =>
        $"{(Math.Abs(points) * 100).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} points {(points < 0 ? "behind" : "ahead of")} the fund";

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
                        ["figure"] = StudyQuestion.OneOf([.. StudyFigures.Names, StudyFigures.None]),
                        ["way"] = StudyQuestion.OneOf([AtLeast, Under]),
                        ["level"] = new JsonObject { ["type"] = "number" },
                        ["yes_goes_with"] = StudyQuestion.OneOf([Winners, Losers]),
                    },
                    ["required"] = new JsonArray("words", "question", "figure", "way", "level", "yes_goes_with"),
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
            var (figure, way) = (Word(one, "figure"), Word(one, "way"));

            if (words.Length == 0 || question.Length == 0 || with is not (Winners or Losers))
            {
                return ([], "a suggestion lacks its words, its question or whom it goes with");
            }

            double? level = one?["level"] is JsonValue value && value.TryGetValue<double>(out var at) ? at : null;

            if (figure != StudyFigures.None && (!StudyFigures.Names.Contains(figure, StringComparer.Ordinal) || way is not (AtLeast or Under) || level is null))
            {
                return ([], "a suggestion resting on a figure lacks the figure or its level");
            }

            if (!ideas.Any(idea => idea.Question == question))
            {
                ideas.Add(new StudyIdea(ideas.Count + 1, words, question, with == Winners)
                {
                    By = figure == StudyFigures.None ? null : new StudyMeasure(figure, way == AtLeast, level!.Value),
                });
            }
        }

        return (ideas, null);
    }

    // What code answers of a suggestion resting on a figure: that the news does not say where the figure of the trade is not known.
    public static string ByFigure(StudyMeasure by, StudyFacts facts) =>
        StudyFigures.Of(by.Figure, facts) is not { } held ? StudyQuestion.NotSaid : (held >= by.Level) == by.AtLeast ? Yes : No;

    // Every suggestion's answer of one trade in their order, those resting on a figure by code and the others as the model gave them.
    public static IReadOnlyList<string> Answered(IReadOnlyList<StudyIdea> ideas, StudyFacts facts, IReadOnlyList<string> said)
    {
        var next = 0;

        return [.. ideas.Select(idea => idea.By is { } by ? ByFigure(by, facts) : said[next++])];
    }

    public static readonly string AskSystem = string.Join("\n",
        "You are given the news of one listed company from the thirty days before a certain day, the main news of its industry and of the whole stock market from the same days, what was answered of that news, and a few facts of a trade that bought its shares on that day. Nothing later is given. Answer each numbered question from these alone.",
        "",
        $"Answer with a JSON object holding one field, \"answers\", a list with one answer for each question in their order. Each is one of: {StudyQuestion.Listed(Answers)}.",
        $"Say \"{StudyQuestion.NotSaid}\" wherever neither the stories nor the facts say. Guess nothing.");

    // The questions of the suggestions that rest on no figure, numbered as they are asked.
    public static string AskPrompt(string newsPrompt, string index, string strategy, StudyAnswer? answer, StudyFacts facts, IReadOnlyList<StudyIdea> ideas) =>
        $"{newsPrompt}\nThe trade: index {index}, rule: {strategy}.\nWhat was answered of the news: {Said(answer)}\nFigures: {StudyFigures.Told(facts)}.\n\nQuestions:\n{string.Join("\n", ideas.Select((idea, at) => FormattableString.Invariant($"{at + 1}. {idea.Question}")))}\n";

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
