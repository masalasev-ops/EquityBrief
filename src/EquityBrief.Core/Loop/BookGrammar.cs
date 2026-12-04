using System.Globalization;

namespace EquityBrief.Core.Loop;

// One reading a book ranks by: a catalogue reading, its weight from the closed list, and whether its highest tenths score
// most or its lowest.
public sealed record BookWeight(string Reading, int Weight, bool Highest)
{
    public string Line => FormattableString.Invariant($"{Reading} {Weight} {(Highest ? "highest" : "lowest")}");
}

// A book idea in the books' grammar: its index; up to three readings it ranks by, each weighted; how many it holds; its stop
// in typical days under the buy, none where it holds to the reshuffle; its take-profit shape at a multiple of the risk; and
// how many sessions it holds between reshuffles.
public sealed record BookLine(string Index, IReadOnlyList<BookWeight> Weights, int Holds, double? StopDays, string Shape, double? Multiple, int Reshuffle)
{
    // The one spelling of the book, its parts in the grammar's order and its readings by name, so two spellings of one book
    // read as the same line.
    public string Canonical => string.Join(IdeaGrammar.Separator,
    [
        "book " + IdeaGrammar.WordOf(Index),
        "rank by " + string.Join(", ", Weights.OrderBy(one => one.Reading, StringComparer.Ordinal).Select(one => one.Line)),
        FormattableString.Invariant($"hold {Holds}"),
        StopDays is { } days ? "stop " + IdeaGrammar.Number(days) + " typical days" : "stop none",
        Shape == IdeaGrammar.TimeOnly ? "take profit none" : FormattableString.Invariant($"take profit {Shape} at {IdeaGrammar.Number(Multiple!.Value)} risks"),
        "reshuffle " + BookGrammar.SpanWords(Reshuffle),
    ]);

    // The book in plain words.
    public string Words
    {
        get
        {
            var ranked = string.Join(" and ", Weights.OrderBy(one => one.Reading, StringComparer.Ordinal)
                .Select(one => FormattableString.Invariant($"{one.Reading} {(one.Highest ? "highest" : "lowest")} first with weight {one.Weight}")));
            var stop = StopDays is { } days ? FormattableString.Invariant($"a stop {IdeaGrammar.Number(days)} typical {(days == 1 ? "day" : "days")} under the buy") : "no stop";
            var profit = Shape switch
            {
                IdeaGrammar.Whole => FormattableString.Invariant($"the whole sold at {IdeaGrammar.Number(Multiple!.Value)} times the risk"),
                IdeaGrammar.Half => FormattableString.Invariant($"half sold at {IdeaGrammar.Number(Multiple!.Value)} times the risk"),
                _ => "no take-profit",
            };

            return FormattableString.Invariant($"The {IdeaGrammar.IndexWords(Index)}'s {Holds} best-ranked stocks by {ranked}, reshuffled {BookGrammar.SpanWords(Reshuffle)}, each at most a tenth of the account, with {stop} and {profit}.");
        }
    }
}

// The books' grammar, closed so code builds and tests any book it parses with no build session: the readings a book ranks by
// from the catalogue with weights 1, 2 or 3, holding 5, 10 or 20, a stop and a take-profit from the rules' grammar's own lists
// or none, and a reshuffle weekly, every two weeks, monthly or quarterly. A line outside it is refused with the part it could
// not read.
// see: The books join the loop through a small closed grammar of their own, each book idea tested and corrected for luck as any idea
public static class BookGrammar
{
    public const int MostReadings = 3;

    // The family a book idea's notebook row, ask and survivor are written under.
    public const string Family = "book";

    const string TakeProfit = "take profit ";

    public static IReadOnlyList<int> Weights { get; } = [1, 2, 3];

    public static IReadOnlyList<int> Holds { get; } = [5, 10, 20];

    // The reshuffles in words and the sessions each holds between them.
    public static IReadOnlyList<(string Words, int Sessions)> Spans { get; } = [("weekly", 5), ("every two weeks", 10), ("monthly", 21), ("quarterly", 63)];

    public static string SpanWords(int sessions) => Spans.First(span => span.Sessions == sessions).Words;

    // A line read into the grammar's parts, or the reason it is refused. Its parts may come in any order, separated by the
    // middle dot or a semicolon, in any case and spacing.
    public static (BookLine? Line, string? Refused) Parse(string text)
    {
        var parts = text.Replace(';', '·').Split('·', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => string.Join(' ', part.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)))
            .Where(part => part.Length > 0)
            .ToArray();

        string? index = null, shape = null;
        IReadOnlyList<BookWeight>? weights = null;
        int? holds = null, reshuffle = null;
        double? stop = null, multiple = null;
        var stopRead = false;

        foreach (var part in parts)
        {
            var words = part.Split(' ');

            switch (words[0])
            {
                case "book" when index is null:
                    if (words.Length != 2 || !IdeaGrammar.Indices.Contains(words[1]))
                    {
                        return (null, $"the book is on 500, 400 or 600: \"{part}\"");
                    }

                    index = IdeaGrammar.CodeOf(words[1]);
                    break;

                case "rank" when weights is null && words.Length > 2 && words[1] == "by":
                    if (WeightsOf(part["rank by ".Length..]) is not { } read)
                    {
                        return (null, $"a book ranks by one to {MostReadings} catalogue readings, each weighted 1, 2 or 3 and highest or lowest first, none twice: \"{part}\"");
                    }

                    weights = read;
                    break;

                case "hold" when holds is null:
                    if (words.Length != 2 || !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var held) || !Holds.Contains(held))
                    {
                        return (null, $"a book holds 5, 10 or 20: \"{part}\"");
                    }

                    holds = held;
                    break;

                case "stop" when !stopRead:
                    if (part == "stop none")
                    {
                        stopRead = true;
                    }
                    else if (words.Length == 4 && words[2] == "typical" && words[3] is "day" or "days"
                        && double.TryParse(words[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var days) && IdeaGrammar.StopDays.Contains(days))
                    {
                        (stop, stopRead) = (days, true);
                    }
                    else
                    {
                        return (null, $"the stop is none or one of the rules' grammar's typical days: \"{part}\"");
                    }

                    break;

                case "take" when shape is null && words.Length > 2 && part.StartsWith(TakeProfit, StringComparison.Ordinal):
                    if (part == "take profit none")
                    {
                        shape = IdeaGrammar.TimeOnly;
                    }
                    else if (words.Length == 6 && words[2] is IdeaGrammar.Whole or IdeaGrammar.Half && words[3] == "at" && words[5] is "risk" or "risks"
                        && double.TryParse(words[4], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var times) && IdeaGrammar.Multiples.Contains(times))
                    {
                        (shape, multiple) = (words[2], times);
                    }
                    else
                    {
                        return (null, $"the take-profit is none, or the whole or half at 1.5, 2 or 3 risks: \"{part}\"");
                    }

                    break;

                case "reshuffle" when reshuffle is null:
                    var span = string.Join(' ', words[1..]);

                    if (Spans.FirstOrDefault(one => one.Words == span) is not { Words: not null } found)
                    {
                        return (null, $"a book reshuffles weekly, every two weeks, monthly or quarterly: \"{part}\"");
                    }

                    reshuffle = found.Sessions;
                    break;

                default:
                    return (null, $"not a part of a book's line, or a part named twice: \"{part}\"");
            }
        }

        if (index is null || weights is null || holds is null || !stopRead || shape is null || reshuffle is null)
        {
            return (null, "a book's line names its index, what it ranks by, how many it holds, its stop, its take-profit and its reshuffle");
        }

        if (shape != IdeaGrammar.TimeOnly && stop is null)
        {
            return (null, "a take-profit at a multiple of the risk needs a stop to set the risk");
        }

        return (new BookLine(index, weights, holds.Value, stop, shape, multiple, reshuffle.Value), null);
    }

    static IReadOnlyList<BookWeight>? WeightsOf(string text)
    {
        var read = new List<BookWeight>();

        foreach (var one in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var words = one.Split(' ');

            if (words.Length != 3 || !IdeaGrammar.Readings.Contains(words[0]) || read.Any(held => held.Reading == words[0])
                || !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var weight) || !Weights.Contains(weight)
                || words[2] is not ("highest" or "lowest"))
            {
                return null;
            }

            read.Add(new BookWeight(words[0], weight, words[2] == "highest"));
        }

        return read.Count is >= 1 and <= MostReadings ? read : null;
    }
}
