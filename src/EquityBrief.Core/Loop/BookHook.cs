using System.Globalization;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;

namespace EquityBrief.Core.Loop;

// One reading a book ranks by: a catalogue reading, its weight from the closed list, and whether its highest tenths score
// most or its lowest.
public sealed record BookWeight(string Reading, int Weight, bool Highest)
{
    public string Line => FormattableString.Invariant($"{Reading} {Weight} {(Highest ? "highest" : "lowest")}");
}

// The parts of a book's line a book rule's registration states, each part left out keeping what the book does today: the
// readings it ranks by with their weights and the cut points between each reading's tenths its test read, which rank every
// member of the index and apply none of the book's own pass test; how many it holds; its stop in typical days under the buy
// and its take-profit, stated together; and the sessions between its reshuffles.
// see: A book rule's registration states the parts of a book's line it trades by, each part it leaves out kept as the book trades today
public sealed record BookHook(IReadOnlyList<BookWeight> Weights, IReadOnlyDictionary<string, double[]> Cuts, int? Holds, BookExit? Exit, int? Reshuffle)
{
    public const string Prefix = "book_";

    public const string RankPrefix = "book_rank_";

    public const string CutPrefix = "book_cut_";

    public const string HoldsParameter = "book_holds";

    public const string StopParameter = "book_stop";

    public const string TakeProfitParameter = "book_take_profit";

    public const string HalfParameter = "book_take_profit_half";

    public const string ReshuffleParameter = "book_reshuffle";

    // The books' grammar's closed lists a line's parts are read against, held in a file every rule pins: the most readings it
    // ranks by, each one's weight, how many it holds and the sessions between its reshuffles.
    public const int MostReadings = 3;

    public static IReadOnlyList<int> StatedWeights { get; } = [1, 2, 3];

    public static IReadOnlyList<int> StatedHolds { get; } = [5, 10, 20];

    public static IReadOnlyList<int> StatedReshuffles { get; } = [5, 10, 21, 63];

    // A stop's typical days and a take-profit's multiples of the risk, the plan's own lists.
    static IEnumerable<double> StopDays => PlanPoints.TypicalDays.Concat(PlanPoints.WiderDays);

    static bool IsReading(string column) => LedgerReadings.All.Any(reading => reading.Column == column);

    // Whether the line states what the book ranks by, which ranks every member of the index in place of the book's own.
    public bool Ranks => Weights.Count > 0;

    // Whether a parameter's name is one of a book line's.
    public static bool IsParameter(string name) =>
        name is HoldsParameter or StopParameter or TakeProfitParameter or HalfParameter or ReshuffleParameter
        || (name.StartsWith(RankPrefix, StringComparison.Ordinal) && IsReading(name[RankPrefix.Length..]))
        || CutOf(name) is not null;

    // The parts a registration's parameters state, none where they state none; a weight, a holding count, a stop, a
    // take-profit or a reshuffle outside the books' grammar, a reading ranked by with no nine rising cut points, a cut point
    // of a reading not ranked by, and a stop or a take-profit stated without the other are each refused.
    public static BookHook? Of(IReadOnlyDictionary<string, double> parameters)
    {
        var stated = parameters.Where(pair => IsParameter(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        if (stated.Count == 0)
        {
            return null;
        }

        var weights = new List<BookWeight>();

        foreach (var (name, value) in stated.Where(pair => pair.Key.StartsWith(RankPrefix, StringComparison.Ordinal)).OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!StatedWeights.Contains((int)Math.Abs(value)) || Math.Abs(value) != Math.Floor(Math.Abs(value)))
            {
                throw new ArgumentException(Invariant($"The book ranks by {name[RankPrefix.Length..]} at {value}, and a weight is one of {string.Join(", ", StatedWeights)}, over nought for the highest first and under it for the lowest."), nameof(parameters));
            }

            weights.Add(new BookWeight(name[RankPrefix.Length..], (int)Math.Abs(value), value > 0));
        }

        if (weights.Count > MostReadings)
        {
            throw new ArgumentException(Invariant($"The book ranks by {weights.Count} readings, and it ranks by at most {MostReadings}."), nameof(parameters));
        }

        var cuts = new Dictionary<string, double[]>(StringComparer.Ordinal);

        foreach (var (name, value) in stated)
        {
            if (CutOf(name) is not { } cut)
            {
                continue;
            }

            if (!weights.Any(weight => weight.Reading == cut.Reading))
            {
                throw new ArgumentException(Invariant($"The book states a cut point of {cut.Reading}, which it does not rank by."), nameof(parameters));
            }

            if (!cuts.TryGetValue(cut.Reading, out var points))
            {
                cuts[cut.Reading] = points = Enumerable.Repeat(double.NaN, IdeaGrammar.Tenths - 1).ToArray();
            }

            points[cut.Place - 1] = value;
        }

        foreach (var weight in weights)
        {
            if (!cuts.TryGetValue(weight.Reading, out var points) || points.Any(point => !double.IsFinite(point)) || points.Zip(points.Skip(1)).Any(pair => pair.Second < pair.First))
            {
                throw new ArgumentException(Invariant($"The book ranks by {weight.Reading}, and it states the {IdeaGrammar.Tenths - 1} cut points between its tenths its test read, each at or above the one before."), nameof(parameters));
            }
        }

        int? holds = null;

        if (stated.TryGetValue(HoldsParameter, out var held))
        {
            if (!StatedHolds.Contains((int)held) || held != Math.Floor(held))
            {
                throw new ArgumentException(Invariant($"The book holds {held}, and it holds {string.Join(", ", StatedHolds)}."), nameof(parameters));
            }

            holds = (int)held;
        }

        BookExit? exit = null;
        var stop = stated.TryGetValue(StopParameter, out var days);
        var taking = stated.TryGetValue(TakeProfitParameter, out var multiple);
        var half = stated.TryGetValue(HalfParameter, out var halving) && halving != 0;

        if (stop || taking || stated.ContainsKey(HalfParameter))
        {
            if (!stop || !taking)
            {
                throw new ArgumentException("The book states its stop and its take-profit together, nought for none.", nameof(parameters));
            }

            if (days != 0 && !StopDays.Contains(days))
            {
                throw new ArgumentException(Invariant($"The book's stop states {days}, and it states nought for none or one of {string.Join(", ", StopDays)} typical days."), nameof(parameters));
            }

            if ((multiple != 0 && !TakeProfit.Multiples.Contains(multiple)) || (multiple != 0 && days == 0) || (half && multiple == 0) || (stated.TryGetValue(HalfParameter, out var flag) && flag is not (0 or 1)))
            {
                throw new ArgumentException(Invariant($"The book's take-profit states {multiple} times the risk, and it states nought for none or one of {string.Join(", ", TakeProfit.Multiples)} beside a stop, half only beside a multiple."), nameof(parameters));
            }

            exit = new BookExit(days, multiple, TakeProfitPlacing.Risk, half);
        }

        int? reshuffle = null;

        if (stated.TryGetValue(ReshuffleParameter, out var sessions))
        {
            if (!StatedReshuffles.Contains((int)sessions) || sessions != Math.Floor(sessions))
            {
                throw new ArgumentException(Invariant($"The book reshuffles every {sessions} sessions, and it reshuffles every {string.Join(", ", StatedReshuffles)}."), nameof(parameters));
            }

            reshuffle = (int)sessions;
        }

        return new BookHook(weights, cuts, holds, exit, reshuffle);
    }

    // The parameters that state a book line's parts with its cut points, the inverse of the reading above.
    public static IReadOnlyDictionary<string, double> ParametersOf(BookLine line, IReadOnlyDictionary<string, double[]> cuts)
    {
        var stated = new Dictionary<string, double>(StringComparer.Ordinal);

        foreach (var weight in line.Weights)
        {
            stated[RankPrefix + weight.Reading] = weight.Highest ? weight.Weight : -weight.Weight;

            for (var place = 1; place < IdeaGrammar.Tenths; place++)
            {
                stated[Invariant($"{CutPrefix}{weight.Reading}_{place}")] = cuts[weight.Reading][place - 1];
            }
        }

        stated[HoldsParameter] = line.Holds;
        stated[StopParameter] = line.StopDays ?? 0;
        stated[TakeProfitParameter] = line.Multiple ?? 0;

        if (line.Shape == IdeaGrammar.Half)
        {
            stated[HalfParameter] = 1;
        }

        stated[ReshuffleParameter] = line.Reshuffle;

        return stated;
    }

    // The exit a holding takes: the line's where it states one, the book's own otherwise.
    public BookExit ExitOr(BookExit own) => Exit ?? own;

    // A member's score on the night: each reading's tenth against its cut points, or eleven less it where the lowest ranks
    // first, times its weight, summed; none where it lacks a reading.
    public static int? ScoreOf(IReadOnlyList<BookWeight> weights, Func<string, double?> reading, IReadOnlyDictionary<string, double[]> cuts)
    {
        var score = 0;

        foreach (var weight in weights)
        {
            if (!cuts.TryGetValue(weight.Reading, out var levels) || reading(weight.Reading) is not { } value || !double.IsFinite(value))
            {
                return null;
            }

            var tenth = TenthOf(value, levels);

            score += weight.Weight * (weight.Highest ? tenth : IdeaGrammar.Tenths + 1 - tenth);
        }

        return score;
    }

    // The tenth a value stands in against the early years' cut points: 1 at or under the first, 10 above the ninth.
    public static int TenthOf(double value, IReadOnlyList<double> cuts)
    {
        var tenth = 1;

        while (tenth < IdeaGrammar.Tenths && value > cuts[tenth - 1])
        {
            tenth++;
        }

        return tenth;
    }

    // Every member the line ranks, the highest-scored first, a tie by ticker; a member lacking a reading is not ranked.
    public IReadOnlyList<T> Ranked<T>(IEnumerable<T> members, Func<T, string> ticker, Func<T, string, double?> reading) =>
    [
        .. members.Select(member => (member, Score: ScoreOf(Weights, name => reading(member, name), Cuts)))
            .Where(one => one.Score is not null)
            .OrderByDescending(one => one.Score)
            .ThenBy(one => ticker(one.member), StringComparer.Ordinal)
            .Select(one => one.member),
    ];

    // Whether a night reshuffles a line stating its sessions: the first it reads, or the one its sessions after the last.
    public bool ReshufflesOn(DateOnly night, DateOnly? last, Func<DateOnly, bool> isSession)
    {
        if (last is not { } before)
        {
            return true;
        }

        var sessions = 0;

        for (var day = before.AddDays(1); day <= night; day = day.AddDays(1))
        {
            if (isSession(day))
            {
                sessions++;
            }
        }

        return sessions >= Reshuffle;
    }

    // The parts the line states in plain words: where it ranks by its own readings, that it ranks every member of the index and
    // does not apply the book's own pass test, so it is not read as the book in a new order.
    public string PartsWords
    {
        get
        {
            var parts = new List<string>();

            if (Ranks)
            {
                parts.Add(RuleWording.BookHook.Ranks(Weights.OrderBy(one => one.Reading, StringComparer.Ordinal).Select(one => (one.Reading, one.Highest, one.Weight))));
            }

            if (Holds is { } holds)
            {
                parts.Add(RuleWording.BookHook.Holds(holds));
            }

            if (Exit is { } exit)
            {
                parts.Add(RuleWording.BookHook.Exit(exit.Moves, exit.Multiple, exit.Half));
            }

            if (Reshuffle is { } sessions)
            {
                parts.Add(RuleWording.BookHook.Reshuffled(sessions));
            }

            return RuleWording.BookHook.Line(parts);
        }
    }

    static (string Reading, int Place)? CutOf(string name)
    {
        if (!name.StartsWith(CutPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var rest = name[CutPrefix.Length..];
        var split = rest.LastIndexOf('_');

        return split > 0 && IsReading(rest[..split])
            && int.TryParse(rest[(split + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var place) && place is >= 1 and < IdeaGrammar.Tenths
                ? (rest[..split], place)
                : null;
    }

    static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
