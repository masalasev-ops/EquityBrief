using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.Loop;

// A rule the notebook holds for an index, as the picker is shown it: its line, its edge per $1 risked against random picks
// over the early years, and the later years as one word.
public sealed record PickerNoted(string Line, double? EarlyEdge, string Told);

// How the trained partner's newest fit held up on the years it never saw: its verdict, the shuffled scorings it was judged
// against and how many of them did as well.
public sealed record PartnerCheck(string Verdict, int Shuffles, int Beaten);

// An ask the AI judge's newest review made of the picker for an index: its row, its kind, code's words, why, and
// the line of the rule it would replace or change, none for a new rule.
// see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
public sealed record PickerReviewAsk(long Id, string Kind, string Words, string Reason, string? RuleLine);

// What one index puts to the picker: its summaries, the trained partner's tables for it in words, the rules the notebook
// holds for it, the partner's check, none where its newest fit was written before it was checked, and the asks the AI
// judge's newest review made of it that no rule has answered, each answered by the ask of its place; and the check of the
// partner's newest fit over the stocks' own readings alone, none before one is fitted, of which the picker reads nothing else.
public sealed record PickerRuleInput(string Index, IReadOnlyList<PickerSummary> Summaries, IReadOnlyList<string> Partner, IReadOnlyList<PickerNoted> Noted, PartnerCheck? Check = null, IReadOnlyList<PickerReviewAsk>? Asks = null)
{
    public PartnerCheck? StockCheck { get; init; }
}

// One rule the picker answered: its rule as code wrote it from the answer's closed choices, its one sentence, and the reading
// it asked to be built from stored data, none where it asked for none.
public sealed record PickerAnswer(PickerRule Rule, string Reason, string? Wants);

// What an answer was read into: its rule, none where it answered that it has none, or the cause it was refused for.
public sealed record PickerAnswerRead(PickerAnswer? Answer, bool None, string? Cause);

// The picker's ask for its own rules, closed, on the operator's order of 2026-11-21 and their amendment of 2026-11-22: the
// instruction; the prompt one index makes from its summaries over 2005 to 2018, the partner's tables and the rules already
// tested, each with its early figure and the later years as one word, with no name, no ticker, no date and no figure of the
// later years; the schema its answer is held to; and its reader. An index is asked for up to three rules, each later ask
// shown the rules it has given. The model answers closed choices from the grammar's own lists and the picker's menu, a band
// of tenths as one of the bands the grammar reads, one sentence holding no digit naming the readings it rests on, and the
// line of a reading built from stored data it wants or none.
// see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019
public static class PickerRulePrompt
{
    public const int AnswerTokens = 700;

    public const string NotInGrammar = "a rule the grammar cannot read";
    public const string NoReason = "a rule with no sentence of reasoning";
    public const string HoldsDigit = "a number in its sentence";
    public const string NamesNoReading = "a sentence naming none of the readings its rule rests on";

    public static IReadOnlyList<string> Causes { get; } =
    [
        ReleaseAnswers.Empty, ReleaseAnswers.CutOff, ReleaseAnswers.NotOneObject, NotInGrammar, NoReason, HoldsDigit, NamesNoReading,
        ReleaseAnswers.RuntimeRefused, ReleaseAnswers.NotAnsweredInTime,
    ];

    public const string Instruction =
        "You are the AI stock picker writing a stock-picking rule of your own for one index. Each night the rule reads every "
        + "member of the index, keeps those whose readings stand in a band of their tenths, the tenths numbered one, the lowest, "
        + "to ten: one band on one reading, and a second and a third on other readings or none; ranks the stocks it keeps by "
        + "one reading, highest or lowest first; buys the best quarter of them at the next open, at most five; and holds each "
        + "under one plan of your menu. You are shown summaries of the index's members on every night of the early years of a "
        + "long history: for a reading, or for two, the mean return over the month after for each of its tenths, with how many "
        + "cases each holds; and the readings a trained model found mattered most. You are also shown the rules already tested "
        + "for this index, each with how it did on the early years against random picks and one word for the later years, which "
        + "you never see, and any rule you have already given this week. A finding marked as the same for every stock on a night "
        + "does not choose between stocks: a rule resting on such readings alone picks no stock over another. Propose the strongest new rule. Never propose a rule "
        + "already tested or already given. Give one plain sentence naming the readings it rests on and why, holding no number, "
        + "no digit, no ticker and no company's name. Where a reading built from the stored data would help, give its line in "
        + "the recipes' grammar as wants, otherwise none. Reply with one JSON object and nothing else, as the schema shapes it, "
        + "with has_rule false where no reading separates the stocks.";

    public static string Version { get; } = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Instruction)))[..12];

    public const string NoCondition = "none";

    public const string WantsNothing = "none";

    static readonly Regex BandWords = new("^tenths ([0-9]+) to ([0-9]+)$", RegexOptions.CultureInvariant);

    static readonly Regex Digit = new("[0-9]", RegexOptions.CultureInvariant);

    // The schema the answer is held to: one flat object of closed choices and two lines of words, the sentence last. The
    // local model held to the schema writes the free sentence and then runs on in blank space to its budget where a field
    // still follows it, so the reading it wants comes before the sentence and nothing after.
    public static JsonObject Schema()
    {
        static JsonObject Of(IEnumerable<string> values) => new() { ["type"] = "string", ["enum"] = new JsonArray([.. values.Select(value => (JsonNode)value)]) };

        var properties = new JsonObject { ["has_rule"] = new JsonObject { ["type"] = "boolean" } };

        for (var at = 1; at <= IdeaGrammar.MostConditions; at++)
        {
            properties[$"condition_{at}_reading"] = Of(at == 1 ? IdeaGrammar.Readings : [NoCondition, .. IdeaGrammar.Readings]);
            properties[$"condition_{at}_band"] = Of(ResearchPrompt.Bands);
        }

        properties["ranking"] = Of(IdeaGrammar.Readings);
        properties["ranking_highest"] = new JsonObject { ["type"] = "boolean" };
        properties["hold"] = Of(JudgeMenu.Holds.Select(hold => hold.Words));
        properties["take_profit"] = Of(JudgeMenu.Shapes);
        properties["wants"] = new JsonObject { ["type"] = "string" };
        properties["reason"] = new JsonObject { ["type"] = "string", ["pattern"] = "^[^0-9]*$" };

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray([.. properties.Select(property => (JsonNode)property.Key)]),
            ["additionalProperties"] = false,
        };
    }

    public const string NotShownToBeatLuck = "not shown to beat luck";

    public const string SameForEveryStock = "the same for every stock on a night; does not choose between stocks";

    static readonly Regex ReadingWord = new("[a-z][a-z_]*[a-z]", RegexOptions.CultureInvariant);

    // A finding labelled with the market-wide readings it rests on, as it was where it rests on none.
    // see: The picker's ask states the verdict over the stocks' own readings, and labels each finding resting on a market-wide reading
    public static string MarketLabelled(string line)
    {
        var wide = ReadingWord.Matches(line).Select(match => match.Value).Where(Ledger.ReadingNames.MarketWide.Contains).Distinct(StringComparer.Ordinal).ToArray();

        return wide.Length == 0 ? line : FormattableString.Invariant($"{line} ({string.Join(" and ", wide)}: {SameForEveryStock})");
    }

    // The partner's check in words: its verdict and how many of its shuffled scorings did as well, or that its fit was not
    // checked.
    public static string CheckWords(PartnerCheck? check) => check is { } one
        ? FormattableString.Invariant($"{one.Verdict}, {one.Beaten} of {one.Shuffles} shuffled scorings of the same years did as well")
        : "not checked against luck";

    // The check over the stocks' own readings in words, or that no such fit stands yet.
    public static string StockCheckWords(PartnerCheck? check) => check is null ? "not fitted yet" : CheckWords(check);

    // The prompt one index makes: the index in words; each summary; the partner's check on the years it never saw, the same
    // check over the stocks' own readings alone, and its tables, labelled as not shown to beat luck where it was not told
    // apart from luck; each summary and finding resting on a market-wide reading labelled so; the rules the notebook holds
    // for the index, each with its early edge and the later years' one word; and the rules already given this week. No
    // ticker, no date and no figure of the later years stands in it.
    // see: The picker's ask states the trained partner's verdict and shuffle count, and labels findings not shown to beat luck
    // see: The picker's ask states the verdict over the stocks' own readings, and labels each finding resting on a market-wide reading
    public static string For(PickerRuleInput input, IReadOnlyList<string>? given = null)
    {
        var text = new StringBuilder();

        text.Append(CultureInfo.InvariantCulture, $"Index: the {IdeaGrammar.IndexWords(input.Index)}. A rule buys the best quarter of the stocks it keeps each night, at most {PickerRules.MostPicks}.\n\n");
        text.Append("Summaries of every member on every night of the early years:\n");

        foreach (var summary in input.Summaries)
        {
            text.Append("- ").Append(MarketLabelled(PickerSummaries.Words(summary))).Append('\n');
        }

        text.Append("\nThe trained model's check on the early years it never trained on: ").Append(CheckWords(input.Check)).Append(".\n");
        text.Append("The same check with the stocks' own readings alone, the readings the same for every stock on a night left out: ").Append(StockCheckWords(input.StockCheck)).Append(".\n");
        text.Append(input.Check is { Verdict: Partner.NotToldFromLuck } ? $"\nWhat the trained model found, {NotShownToBeatLuck}:\n" : "\nWhat the trained model found:\n");
        var label = input.Check is { Verdict: Partner.NotToldFromLuck } ? $" ({NotShownToBeatLuck})" : string.Empty;

        text.Append(input.Partner.Count == 0 ? "nothing yet\n" : string.Concat(input.Partner.Select(line => "- " + MarketLabelled(line) + label + "\n")));
        text.Append("\nRules already tested for this index, which you must not propose again:\n");
        text.Append(input.Noted.Count == 0 ? "none yet\n" : string.Concat(input.Noted.Select(noted => FormattableString.Invariant($"- {noted.Line} | the early years, per $1 risked against random picks: {(noted.EarlyEdge is { } edge ? edge.ToString("+0.00;-0.00", CultureInfo.InvariantCulture) : "not read")} | the later years: {noted.Told}\n"))));

        if (given is { Count: > 0 })
        {
            text.Append("\nRules you have already given this week, which you must not give again:\n");
            text.Append(string.Concat(given.Select(line => "- " + line + "\n")));
        }

        // The ask of the AI judge's review this rule answers, by its place among the asks, with the rule it would
        // replace or change; a prompt with no ask to answer reads as it did before.
        if (AnswersAsk(input, given?.Count ?? 0) is { } ask)
        {
            text.Append(CultureInfo.InvariantCulture, $"\nThe AI judge's review asks you for this rule ({ask.Reason}): {ask.Words}\n");

            if (ask.RuleLine is { } line)
            {
                text.Append("The rule it names: ").Append(line).Append('\n');
            }
        }

        return text.ToString();
    }

    // The ask of the AI judge's review a rule answers: the one at its place, the first rule answering the first ask; none past
    // the asks.
    public static PickerReviewAsk? AnswersAsk(PickerRuleInput input, int given) =>
        input.Asks is { } asks && given < asks.Count ? asks[given] : null;

    public static string Key(string prompt) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Version + "\n" + prompt)))[..32];

    // An answer read into its rule, or the cause it cannot be: one object; has_rule false an answer of none; otherwise its
    // closed choices writing a line the picker's grammar parses, a later condition on a reading already named passed over,
    // with a sentence holding no digit and naming a reading the rule rests on.
    public static PickerAnswerRead Read(string? content, string? finishReason, string index)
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

        if (root.TryGetProperty("has_rule", out var has) && has.ValueKind == JsonValueKind.False)
        {
            return new(null, true, null);
        }

        string? Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        if (Text("reason") is not { } reason || string.IsNullOrWhiteSpace(reason))
        {
            return new(null, false, NoReason);
        }

        var sentence = string.Join(' ', reason.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        if (Digit.IsMatch(sentence))
        {
            return new(null, false, HoldsDigit);
        }

        if (RuleFrom(root, index) is not { } rule)
        {
            return new(null, false, NotInGrammar);
        }

        var rests = rule.Conditions.Select(condition => condition.Reading).Append(rule.Ranking);

        if (!rests.Any(reading => sentence.Contains(reading, StringComparison.OrdinalIgnoreCase) || sentence.Contains(reading.Replace('_', ' '), StringComparison.OrdinalIgnoreCase)))
        {
            return new(null, false, NamesNoReading);
        }

        var wants = Text("wants") is { } asked && !string.IsNullOrWhiteSpace(asked) && !string.Equals(asked.Trim(), WantsNothing, StringComparison.OrdinalIgnoreCase) ? asked.Trim() : null;

        return new(new PickerAnswer(rule, sentence, wants), false, null);
    }

    static PickerRule? RuleFrom(JsonElement answer, string index)
    {
        string? Text(string name) => answer.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        var parts = new List<string> { FormattableString.Invariant($"event {PickerRules.Event}({IdeaGrammar.WordOf(index)})") };
        var named = new List<string>();

        for (var at = 1; at <= IdeaGrammar.MostConditions; at++)
        {
            var reading = Text($"condition_{at}_reading");

            if (at > 1 && reading == NoCondition)
            {
                continue;
            }

            if (reading is null || !IdeaGrammar.Readings.Contains(reading) || BandWords.Match(Text($"condition_{at}_band") ?? string.Empty) is not { Success: true } band
                || !ResearchPrompt.Bands.Contains(band.Value))
            {
                return null;
            }

            if (!named.Contains(reading))
            {
                named.Add(reading);
                parts.Add(new IdeaCondition(reading, int.Parse(band.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(band.Groups[2].Value, CultureInfo.InvariantCulture)).Line);
            }
        }

        if (Text("ranking") is not { } ranking || !answer.TryGetProperty("ranking_highest", out var highest) || highest.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            || Text("hold") is not { } hold || Text("take_profit") is not { } shape)
        {
            return null;
        }

        parts.Add(FormattableString.Invariant($"rank by {ranking} {(highest.GetBoolean() ? "highest" : "lowest")}"));
        parts.Add("hold " + hold);
        parts.Add("take profit " + shape);

        return PickerRules.Parse(string.Join(IdeaGrammar.Separator, parts)).Rule;
    }
}
