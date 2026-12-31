using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.Judge;

// One closed pick as the month's lessons read it: the facts it named in words with the tenth each stood in among its index's
// stocks that night, its plan in words, what history expected of it per $1 risked and what it came to. No ticker, no name and
// no date stands in it.
public sealed record LessonPick(IReadOnlyList<(string Label, int? Tenth)> Named, string Plan, double? Expected, double Result);

// What the model's answer was read into: its lessons, or the cause it was refused for.
public sealed record LessonsRead(IReadOnlyList<string> Lessons, string? Cause);

// The AI stock picker learning, once a month for each index on its own: the local model reads the index's closed picks of
// its running record, each with what history expected and what it came to, and writes a short list of lessons, each one
// sentence holding no digit and naming no stock. The lessons and the past cases shown on its sheet make a new version of the
// index's picker, which stands on paper and goes live only through its case at a monthly run and the operator's click.
// see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
public static class PickerLessons
{
    // The closed picks an index's running record must hold before its lessons are asked for, the floor below which a stretch
    // of picks says nothing.
    public const int ClosedPicks = JudgeReview.ClosedPicks;

    // The most lessons a month an index, and the most closed picks the prompt lists, the newest first.
    public const int MostLessons = 5;

    public const int MostPicks = 60;

    public const int AnswerTokens = 700;

    public const string Written = "written";

    public const string Refused = "refused";

    public const string TooFew = "too few closed picks";

    public const string NoLesson = "an answer with no lesson";

    public const string HoldsDigit = "a number in a lesson";

    public const string NamesAStock = "a stock named in a lesson";

    public const string None = "none";

    public static IReadOnlyList<string> Causes { get; } =
    [
        ReleaseAnswers.Empty, ReleaseAnswers.CutOff, ReleaseAnswers.NotOneObject, NoLesson, HoldsDigit, NamesAStock,
        ReleaseAnswers.RuntimeRefused, ReleaseAnswers.NotAnsweredInTime,
    ];

    static readonly Regex Digit = new("[0-9]", RegexOptions.CultureInvariant);

    public const string Instruction =
        "You are the AI stock picker, reading your own closed picks in one index this month to learn from them. Code has worked "
        + "every figure. Each closed pick lists the facts you named as deciding it, each with the tenth it stood in among the "
        + "index's stocks that night, numbered one, the lowest, to ten; its plan; what the past cases most like it made per $1 "
        + "risked; and what it came to. Write up to five short lessons for how you should pick in this index from now on, each one "
        + "plain sentence holding no number, no digit, no ticker and no company's name, and none where you see nothing to learn. "
        + "Reply with one JSON object and nothing else, as the schema shapes it.";

    public static string Version { get; } = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Instruction)))[..12];

    public static string Key(string prompt) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Version + "\n" + prompt)))[..32];

    static string PerDollar(double? mean) => mean is { } held ? SignedFigure.Of(held, SignedFigure.Cents) : "no figure";

    // The prompt an index makes: its closed picks, the newest first and at most the cap, each in words and figures code
    // worked. A pick's result is what it sold at beside what it was bought at, before trading costs, and what history expected
    // of it is after them. No ticker, no name and no date stands in it.
    public static string For(string indexName, IReadOnlyList<LessonPick> picks)
    {
        var text = new StringBuilder();
        var won = picks.Count(pick => pick.Result > 0);

        text.Append(CultureInfo.InvariantCulture, $"Index: the {indexName}. Closed picks read: {picks.Count}, of which {won} made money; together {PerDollar(picks.Count == 0 ? null : picks.Average(pick => pick.Result))} per $1 risked, before trading costs.\n\nEach closed pick, what history expected of it after trading costs and what it came to before them:\n");

        foreach (var pick in picks.Take(MostPicks))
        {
            var named = pick.Named.Count == 0
                ? "no fact named"
                : string.Join("; ", pick.Named.Select(fact => fact.Tenth is { } tenth ? string.Create(CultureInfo.InvariantCulture, $"{fact.Label} in tenth {tenth}") : fact.Label));

            text.Append(CultureInfo.InvariantCulture, $"- named {named}; plan {pick.Plan}; history expected {PerDollar(pick.Expected)}; it came to {PerDollar(pick.Result)}\n");
        }

        return text.ToString();
    }

    // The schema the answer is held to: up to five lessons, each a sentence holding no digit or none.
    public static JsonObject Schema()
    {
        var properties = new JsonObject();

        for (var at = 1; at <= MostLessons; at++)
        {
            properties[$"lesson_{at}"] = new JsonObject { ["type"] = "string", ["pattern"] = "^[^0-9]*$" };
        }

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray([.. properties.Select(property => (JsonNode)property.Key)]),
            ["additionalProperties"] = false,
        };
    }

    // An answer read into its lessons, or the cause it cannot be: one object; at least one lesson that is not none; no lesson
    // holding a digit; and none naming a stock, read against the tickers and company names given, whole words alone.
    public static LessonsRead Read(string? content, string? finishReason, IReadOnlyCollection<string> names)
    {
        if (string.Equals(finishReason, ReleaseAnswers.BudgetReached, StringComparison.Ordinal))
        {
            return new([], ReleaseAnswers.CutOff);
        }

        var text = (content ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();

        if (text.Length == 0)
        {
            return new([], ReleaseAnswers.Empty);
        }

        JsonElement root;

        try
        {
            using var document = JsonDocument.Parse(text);

            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return new([], ReleaseAnswers.NotOneObject);
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            return new([], ReleaseAnswers.NotOneObject);
        }

        var lessons = new List<string>();

        for (var at = 1; at <= MostLessons; at++)
        {
            if (!root.TryGetProperty($"lesson_{at}", out var value) || value.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var lesson = string.Join(' ', (value.GetString() ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));

            if (lesson.Length == 0 || string.Equals(lesson, None, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (Digit.IsMatch(lesson))
            {
                return new([], HoldsDigit);
            }

            // A name is read as written, a ticker in capitals and a company as its own name, so a plain word such as "it" is
            // never read as a ticker.
            if (names.Any(name => name.Length > 1 && Regex.IsMatch(lesson, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}])", RegexOptions.CultureInvariant)))
            {
                return new([], NamesAStock);
            }

            if (!lessons.Contains(lesson, StringComparer.Ordinal))
            {
                lessons.Add(lesson);
            }
        }

        return lessons.Count == 0 ? new([], NoLesson) : new(lessons, null);
    }

    // The lessons as the round-two sheet of the version made from them carries them.
    public static string OnTheSheet(IReadOnlyList<string> lessons) =>
        "Lessons from your own closed picks in this index:\n" + string.Concat(lessons.Select(lesson => "- " + lesson + "\n"));
}
