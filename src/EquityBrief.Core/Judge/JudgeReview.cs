using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.Judge;

// One of the picker's picks as the review reads it: its stock, night and plan, the facts it named as deciding it, each placed
// fact's tenth among its index's stocks that night, and the version of the index that made it.
public sealed record ReviewPick(string Ticker, DateOnly Night, string Hold, string Shape, int Rank, double? Typical, IReadOnlyList<string> Named, IReadOnlyDictionary<string, int> Tenths, int Made)
{
    // The first open after its run stored it, which it buys from.
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    public DateOnly? BuysFrom { get; init; }
}

// A reading that went with the picker's losers more than its winners: the middle tenth among its losers and among its
// winners, and the closed picks holding it.
public sealed record ReviewLean(string Field, string Label, int Losers, int Winners, int Picks)
{
    // Higher where its losers sat higher than its winners, lower where they sat lower.
    public int Direction => Math.Sign(Losers - Winners);
}

// A fact the picker named as deciding a pick: how many of its picks named it, how many of those closed and their mean result
// per $1 risked.
public sealed record ReviewReason(string Field, string Label, int Naming, int Closed, double? Mean);

// One of the picker's own rule versions live against what its test over 2005 to 2018 promised, each per $1 risked.
public sealed record ReviewRule(int Made, string Words, double? Promised, int PromisedTrades, double? Live, int Closed);

// What the review asks of the next Sunday run's picker: its kind, the version it names, the reading it rests on, the words
// and why.
public sealed record ReviewAsk(string Kind, int? Made, string? Reading, string Words, string Reason);

// The figures code works for one index's review: the closed picks, those that made money and their mean; the leanings; the
// facts it named; its own rules; and the running version's failing line with the version it names.
public sealed record ReviewFigures(int Closed, int Won, double? Mean, IReadOnlyList<ReviewLean> Loses, IReadOnlyList<ReviewReason> Reasons, IReadOnlyList<ReviewRule> Rules, string? Failing, int? FailingMade);

// A leaning with the weeks in a row it has held, this one among them, and whether it counts.
public sealed record ReviewCount(ReviewLean Lean, int Weeks, bool Counts);

// What the judge's answer was read into: its sentence and the asks it chose, or the cause it was refused for.
public sealed record ReviewRead(string? Sentence, IReadOnlyList<(string Kind, int? Made, string Reading)> Asks, string? Cause);

// A leaning as a review stores it beside its figures: its reading, the weeks in a row it has held and whether it counts.
public sealed record ReviewCounted(string Field, int Weeks, bool Counts);

// An ask as the store holds it: its place, kind, the version it names, code's words and why, and the picker's rule that
// answered it with that rule's outcome and the day it was written, none until a Sunday run answers it.
public sealed record ReviewAskStored(int Place, string Kind, int? Made, string Words, string Reason, string? AnsweredBy, string? AnsweredOutcome, DateOnly? AnsweredOn);

// One index's weekly review as the store holds it: the week it was written, the figures code worked, each leaning counted,
// the judge's outcome with its cause or its sentence, and its asks in their places.
public sealed record ReviewStored(string Index, DateOnly Week, ReviewFigures Figures, IReadOnlyList<ReviewCounted> Counted, string Outcome, string? Cause, string? Sentence, IReadOnlyList<ReviewAskStored> Asks);

// The AI judge, the monitor alone, reviewing the AI stock picker after each Sunday run, for each index on its own: code works
// every figure over the index's closed picks, a pick shown "not bought: no cash" among them since its result is recorded; where it loses, the readings that went
// with its losers more than its winners; whether its stated reasons held; and how each of its own rules does live against what
// 2005 to 2018 promised. A leaning counts as a failure pattern only where the same reading has leaned the same way in each of
// the index's last 4 weekly reviews and the review reads at least 30 closed picks. The model writes one sentence holding no
// digit and closed choices of what to ask the picker for, each resting on a pattern that counts; a running version marked
// failing leads the review and code asks for its replacement with "failing live" as the reason.
// see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
public static class JudgeReview
{
    // The weekly reviews in a row a leaning must hold through, this one among them, and the closed picks the review must read.
    public const int Weeks = 4;

    public const int ClosedPicks = 30;

    // How far apart, in tenths, the middle of its losers and of its winners must sit for a reading to lean.
    public const int LeanTenths = 2;

    // The most leanings a review draws, and the most asks the judge may choose.
    public const int MostLeanings = 3;

    public const int MostAsks = 2;

    public const string NewRule = "a new rule";

    public const string Change = "a change to a rule";

    public const string Replacement = "a replacement rule";

    public const string ReviewReason = "The AI judge's review";

    public const string FailingLive = "failing live";

    public const string Written = "written";

    public const string Refused = "refused";

    public const string NotAsked = "not asked";

    public const string None = "none";

    public const string NoSentence = "an answer with no sentence";

    public const string HoldsDigit = "a number in its sentence";

    public const string OutsideChoices = "an ask outside its choices";

    public const int AnswerTokens = 500;

    public static IReadOnlyList<string> Causes { get; } =
    [
        ReleaseAnswers.Empty, ReleaseAnswers.CutOff, ReleaseAnswers.NotOneObject, NoSentence, HoldsDigit, OutsideChoices,
        ReleaseAnswers.RuntimeRefused, ReleaseAnswers.NotAnsweredInTime,
    ];

    static readonly Regex Digit = new("[0-9]", RegexOptions.CultureInvariant);

    static readonly IReadOnlyDictionary<string, string> Labels = JudgeFacts.All.ToDictionary(field => field.Key, field => field.Words, StringComparer.Ordinal);

    public static string LabelOf(string field) => Labels.TryGetValue(field, out var label) ? label : field;

    // The middle of a list of tenths, the lower of the two middle ones on an even count.
    public static int Middle(IReadOnlyList<int> tenths)
    {
        var sorted = tenths.Order().ToArray();

        return sorted[(sorted.Length - 1) / 2];
    }

    // Where it loses: each placed reading whose middle tenth among the losers sits at least two tenths from the middle among
    // the winners, the widest apart first, at most three; a reading with no loser or no winner holding it does not lean.
    public static IReadOnlyList<ReviewLean> Leanings(IReadOnlyList<PickerClosedPick<ReviewPick>> closed) =>
    [
        .. JudgeFacts.Placed
            .Select(field => (
                Field: field,
                Losers: closed.Where(one => one.Result < 0).Select(one => one.Pick.Tenths.TryGetValue(field, out var tenth) ? tenth : (int?)null).OfType<int>().ToArray(),
                Winners: closed.Where(one => one.Result > 0).Select(one => one.Pick.Tenths.TryGetValue(field, out var tenth) ? tenth : (int?)null).OfType<int>().ToArray()))
            .Where(one => one.Losers.Length > 0 && one.Winners.Length > 0)
            .Select(one => new ReviewLean(one.Field, LabelOf(one.Field), Middle(one.Losers), Middle(one.Winners), one.Losers.Length + one.Winners.Length))
            .Where(lean => Math.Abs(lean.Losers - lean.Winners) >= LeanTenths)
            .OrderByDescending(lean => Math.Abs(lean.Losers - lean.Winners))
            .ThenBy(lean => lean.Field, StringComparer.Ordinal)
            .Take(MostLeanings),
    ];

    // Whether its reasons held: each fact the picks named, how many named it, how many of those closed and their mean result,
    // the most named first.
    public static IReadOnlyList<ReviewReason> Reasons(IReadOnlyList<ReviewPick> picks, IReadOnlyList<PickerClosedPick<ReviewPick>> closed) =>
    [
        .. picks.SelectMany(pick => pick.Named).Distinct(StringComparer.Ordinal)
            .Select(field =>
            {
                var naming = closed.Where(one => one.Pick.Named.Contains(field)).Select(one => one.Result).ToArray();

                return new ReviewReason(field, LabelOf(field), picks.Count(pick => pick.Named.Contains(field)), naming.Length, naming.Length == 0 ? null : naming.Average());
            })
            .OrderByDescending(reason => reason.Naming)
            .ThenBy(reason => reason.Field, StringComparer.Ordinal),
    ];

    // An index's figures: over the running record's picks and those of them that closed, the tiles, where it loses and whether
    // its reasons held; each of its own rule versions' tested trades over 2005 to 2018 against its closed picks live; and the
    // running version's failing line.
    public static ReviewFigures Figures(
        IReadOnlyList<ReviewPick> picks,
        IReadOnlyList<PickerClosedPick<ReviewPick>> closed,
        IReadOnlyList<(int Made, string Words, IReadOnlyList<double> Tested, IReadOnlyList<double> Live)> rules,
        string? failing,
        int? failingMade) =>
        new(
            closed.Count,
            closed.Count(one => one.Result > 0),
            closed.Count == 0 ? null : closed.Average(one => one.Result),
            Leanings(closed),
            Reasons(picks, closed),
            [.. rules.OrderBy(rule => rule.Made).Select(rule => new ReviewRule(rule.Made, rule.Words, rule.Tested.Count == 0 ? null : rule.Tested.Average(), rule.Tested.Count, rule.Live.Count == 0 ? null : rule.Live.Average(), rule.Live.Count))],
            failing,
            failing is null ? null : failingMade);

    // Each leaning with the weeks in a row it has held: this review and each earlier one of the index, newest first, holding
    // the same reading leaning the same way; counting where it holds 4 weeks and the review reads at least 30 closed picks.
    public static IReadOnlyList<ReviewCount> Counted(IReadOnlyList<ReviewLean> leanings, IReadOnlyList<IReadOnlyList<string>> earlier, int closed) =>
    [
        .. leanings.Select(lean =>
        {
            var key = KeyOf(lean);
            var weeks = 1 + earlier.TakeWhile(week => week.Contains(key, StringComparer.Ordinal)).Count();

            return new ReviewCount(lean, weeks, weeks >= Weeks && closed >= ClosedPicks);
        }),
    ];

    // A leaning as a review stores it: its reading and which way its losers sat.
    public static string KeyOf(ReviewLean lean) => lean.Field + (lean.Direction > 0 ? ":higher" : ":lower");

    // What a review says where no leaning counts: what it is short of.
    public static string ShortWords(string indexName, int closed, int weeks) =>
        string.Create(CultureInfo.InvariantCulture, $"No failure pattern counts yet in the {indexName}: one counts where the same reading leans the same way in {Weeks} weekly reviews in a row over at least {ClosedPicks} closed picks. This week reads {closed} closed {(closed == 1 ? "pick" : "picks")}, and its longest leaning has held {weeks} {(weeks == 1 ? "week" : "weeks")}.");

    // The words an ask is entered under: code's, from the judge's closed choices.
    public static ReviewAsk AskOf(string kind, int? made, ReviewLean? lean, string? failing = null)
    {
        var leave = lean is null ? string.Empty : $"leave out the stocks {(lean.Direction > 0 ? "highest" : "lowest")} in {lean.Label.ToLowerInvariant()}, where its losers sat";

        return kind switch
        {
            Replacement => new ReviewAsk(Replacement, made, null, string.Create(CultureInfo.InvariantCulture, $"A rule to replace version {made}, which is failing live: {failing}"), FailingLive),
            Change => new ReviewAsk(Change, made, lean?.Field, string.Create(CultureInfo.InvariantCulture, $"A change to version {made}'s rule: {leave}."), ReviewReason),
            _ => new ReviewAsk(NewRule, null, lean?.Field, $"A new rule that would {leave}.", ReviewReason),
        };
    }

    public const string Instruction =
        "You are the AI judge, the monitor of the AI stock picker, reviewing its closed picks in one index this week. Code has "
        + "worked every figure. You are shown: how its closed picks did; the readings that went with its losers more than its "
        + "winners, each placed as the middle tenth among its losers and among its winners, the tenths numbered one, the lowest, "
        + "to ten, and whether it counts as a failure pattern; each fact it named as deciding a pick and how those picks did; "
        + "each of its own rules live against what its test over the early years promised; and any version of it marked failing "
        + "live. Write one plain sentence saying where it loses and, where a version is failing, why from its losing picks, "
        + "holding no number, no digit, no ticker and no company's name. Then choose up to two asks of the picker for next "
        + "week's rules, each a new rule or a change to one of its own rules, resting on one reading that counts as a failure "
        + "pattern; choose none where no reading counts. Reply with one JSON object and nothing else, as the schema shapes it.";

    public static string Version { get; } = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Instruction)))[..12];

    public static string Key(string prompt) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Version + "\n" + prompt)))[..32];

    static string VersionChoice(int made) => string.Create(CultureInfo.InvariantCulture, $"version {made}");

    // The schema the answer is held to: the asks' closed choices first, each a kind, the version it changes and the reading
    // it rests on from those that count, and the one sentence last.
    public static JsonObject Schema(IReadOnlyList<string> counted, IReadOnlyList<int> versions)
    {
        static JsonObject Of(IEnumerable<string> values) => new() { ["type"] = "string", ["enum"] = new JsonArray([.. values.Select(value => (JsonNode)value)]) };

        var properties = new JsonObject();

        for (var at = 1; at <= MostAsks; at++)
        {
            properties[$"ask_{at}_kind"] = Of(counted.Count == 0 ? [None] : [None, NewRule, .. versions.Count == 0 ? Array.Empty<string>() : [Change]]);
            properties[$"ask_{at}_version"] = Of([None, .. versions.Select(VersionChoice)]);
            properties[$"ask_{at}_reading"] = Of([None, .. counted]);
        }

        properties["sentence"] = new JsonObject { ["type"] = "string", ["pattern"] = "^[^0-9]*$" };

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray([.. properties.Select(property => (JsonNode)property.Key)]),
            ["additionalProperties"] = false,
        };
    }

    static string PerDollar(double? mean) => mean is { } held ? SignedFigure.Of(held, SignedFigure.Cents) + " per $1 risked" : "no result yet";

    // The prompt one index makes: its closed picks, its leanings each counted or not, the facts it named, its own rules, and
    // any version failing live. No ticker, no name and no date stands in it.
    public static string For(string indexName, ReviewFigures figures, IReadOnlyList<ReviewCount> counts)
    {
        var text = new StringBuilder();

        text.Append(CultureInfo.InvariantCulture, $"Index: the {indexName}. Closed picks: {figures.Closed}, of which {figures.Won} made money; together {PerDollar(figures.Mean)}, before trading costs, as every live figure here is.\n");

        if (figures.Failing is { } failing)
        {
            text.Append(CultureInfo.InvariantCulture, $"\nVersion {figures.FailingMade} is marked failing live: {failing}\n");
        }

        text.Append("\nWhere it loses, the readings that went with its losers more than its winners:\n");
        text.Append(counts.Count == 0 ? "none apart by two tenths or more\n" : string.Concat(counts.Select(count => FormattableString.Invariant(
            $"- {count.Lean.Field} ({count.Lean.Label}): its losers' middle tenth {count.Lean.Losers}, its winners' {count.Lean.Winners}, over {count.Lean.Picks} picks; held {count.Weeks} of {Weeks} weeks; {(count.Counts ? "counts as a failure pattern" : "does not count yet")}\n"))));
        text.Append("\nWhether its reasons held, each fact it named:\n");
        text.Append(figures.Reasons.Count == 0 ? "none named\n" : string.Concat(figures.Reasons.Select(reason => FormattableString.Invariant(
            $"- {reason.Label}: named by {reason.Naming} picks, {reason.Closed} closed, {PerDollar(reason.Mean)}\n"))));
        text.Append("\nIts own rules live against what the early years promised, the early years after trading costs:\n");
        text.Append(figures.Rules.Count == 0 ? "none yet\n" : string.Concat(figures.Rules.Select(rule => FormattableString.Invariant(
            $"- version {rule.Made}, {rule.Words}: the early years {PerDollar(rule.Promised)} over {rule.PromisedTrades} trades; live {PerDollar(rule.Live)} over {rule.Closed} closed\n"))));

        return text.ToString();
    }

    // An answer read into its sentence and asks, or the cause it cannot be: one object; a sentence holding no digit; each ask
    // of a kind on offer, a change naming one of the index's versions and a new rule naming none, resting on a reading that
    // counts; an ask of none passed over.
    public static ReviewRead Read(string? content, string? finishReason, IReadOnlyList<string> counted, IReadOnlyList<int> versions)
    {
        if (string.Equals(finishReason, ReleaseAnswers.BudgetReached, StringComparison.Ordinal))
        {
            return new(null, [], ReleaseAnswers.CutOff);
        }

        var text = (content ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();

        if (text.Length == 0)
        {
            return new(null, [], ReleaseAnswers.Empty);
        }

        JsonElement root;

        try
        {
            using var document = JsonDocument.Parse(text);

            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return new(null, [], ReleaseAnswers.NotOneObject);
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            return new(null, [], ReleaseAnswers.NotOneObject);
        }

        string? Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        if (Text("sentence") is not { } said || string.IsNullOrWhiteSpace(said))
        {
            return new(null, [], NoSentence);
        }

        var sentence = string.Join(' ', said.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        if (Digit.IsMatch(sentence))
        {
            return new(null, [], HoldsDigit);
        }

        var asks = new List<(string, int?, string)>();

        for (var at = 1; at <= MostAsks; at++)
        {
            var kind = Text($"ask_{at}_kind");

            if (kind == None)
            {
                continue;
            }

            var version = Text($"ask_{at}_version");
            var reading = Text($"ask_{at}_reading");
            int? made = version is not null && version.StartsWith("version ", StringComparison.Ordinal) && int.TryParse(version["version ".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

            var fits = reading is not null && counted.Contains(reading, StringComparer.Ordinal) && kind switch
            {
                NewRule => version == None,
                Change => made is { } named && versions.Contains(named),
                _ => false,
            };

            if (!fits)
            {
                return new(null, [], OutsideChoices);
            }

            if (!asks.Any(ask => ask.Item1 == kind && ask.Item2 == made && ask.Item3 == reading))
            {
                asks.Add((kind!, kind == Change ? made : null, reading!));
            }
        }

        return new(sentence, asks, null);
    }
}
