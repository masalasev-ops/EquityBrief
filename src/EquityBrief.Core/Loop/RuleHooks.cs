using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;

namespace EquityBrief.Core.Loop;

// One condition a rule also requires: a reading of the ledger's catalogue at or above a level, or at or under it; or a
// recipe's figure, named by the recipe's number, which only readings carrying the night's recipes hold.
// see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
public sealed record AlsoRequires(int Reading, bool Above, double Level)
{
    public long? Recipe { get; init; }

    public string Column => Recipe is { } recipe ? Recipes.Prefix + recipe.ToString(System.Globalization.CultureInfo.InvariantCulture) : LedgerReadings.All[Reading].Column;

    public bool Holds(IReadOnlyList<double?> readings) =>
        (Recipe is { } recipe ? (readings as RecipeReadings)?.Recipe(recipe) : readings[Reading]) is { } value && (Above ? value >= Level : value <= Level);
}

// The settings every engine's proposal turns, read off a rule's own registered parameters and all off where none is
// stated: the exit of the menu its trades are walked under, nought for its own; the conditions a member passing the
// rule's own gates must also meet; and a score, a sum of the catalogue's readings each times its weight or from 17.15 a
// stored tree model named by its key, its list ordered by it, highest first, and a member scoring under its floor left
// off. From 21.4 three more forms: the exposure, which in the market check's place reads the index's breadth against
// the floor the hook states and the VIX's close against the median of its closes over the 252 sessions before, and lets
// the rule list five picks where both hold, two where one holds and none where neither; the ranking, under which the
// rule's candidates are its family's setups at the ledger's loose gates on the night, ordered by the index's newest
// learned score or by the expected value of the setups like each, the best five taken; and an order by that expected
// value over the rule's own candidates, highest first, a candidate with no figure after every one with one. A rule
// stating none of them is walked, listed and ordered exactly as before they existed. A tree model is found by the reader
// that holds the stored models, and one not found scores no member, so the rule lists none; the ranking's score and the
// expected value are handed in by the step that lists, since neither is a registered parameter, and a ranking handed
// no score lists none. From the January pin move two more: the sessions a trade is held at most and the picks the rule
// lists at most a night, each its family's own where none is stated, so a rule stating neither is held and listed as
// before they existed.
// see: The engines' hooks are eight forms a registration states and all default off, and every source a rule pins moves only in a checkpoint that registers every rule reading it again
// see: The learned score's challenger is a tree ensemble fitted by FastTree and scored by code from its stored trees, put only where it passes and earns more than the ridge score
// see: Each price family's time limit and cap a night are registered settings, today's where a rule states none
public sealed record RuleHooks(
    int Exit,
    IReadOnlyList<AlsoRequires> Also,
    IReadOnlyDictionary<int, double> Score,
    double? ScoreFloor,
    long? Trees = null,
    TreeModel? Model = null,
    double? Exposure = null,
    int Ranking = 0,
    bool ByExpected = false,
    IScoreModel? Ranker = null,
    PlanCombination? Plan = null,
    int? TimeLimit = null,
    int? PerNight = null,
    double? RewardTraded = null)
{
    // From the January pin move the reward check on the traded plan: a pick is kept only where the order its plan places makes
    // at least this many times its own risk, read off the order's own stop and the one price it takes the whole at, or on the
    // operator's answers of 2026-11-27, item 3, the first take-profit of a plan selling half first; stated only beside a plan,
    // and off where none is stated, the family's own check on the setup's stop and target reading as before.
    // see: The reward check on the traded plan rides the first pin move it is ready for and registers in the background once it lands
    public const string RewardTradedParameter = "reward_traded";

    // Whether a placed order passes the reward check on the traded plan the rule states, every order passing where it states
    // none.
    public bool TradedPasses(PlanOrder? order, double close) =>
        RewardTraded is not { } floor || (order?.TradedReward(close) is { } made && made >= floor);

    public const string ExitParameter = "exit";

    // The sessions a trade is held at most and the picks listed at most a night, whole numbers from 1, the time limit at
    // most a market's year.
    public const string TimeLimitParameter = "time_limit";

    public const string PerNightParameter = "per_night";

    public const int LongestTimeLimit = 252;

    // The sessions a trade of the rule is held at most, its family's own where it states none.
    public int HeldAtMost(int own) => TimeLimit ?? own;

    // The picks the rule lists at most a night, its family's own where it states none.
    public int ListedAtMost(int own) => PerNight ?? own;

    public const string AlsoPrefix = "also_";

    public const string AboveSuffix = "_above";

    public const string BelowSuffix = "_below";

    public const string ScorePrefix = "score_";

    public const string ScoreFloorParameter = "score_floor";

    public const string TreesParameter = "score_trees";

    // From 21.4: the exposure, stated as the breadth floor it reads, over 0 and at most 1; the ranking, 1 by the index's
    // newest learned score and 2 by the expected value of the setups like each candidate; and the expected-value order, 1
    // where it is on.
    public const string ExposureParameter = "exposure";

    public const string RankingParameter = "ranking";

    public const string ExpectedOrderParameter = "order_expected";

    public const int RankingByScore = 1;

    public const int RankingByExpected = 2;

    // The picks a night the exposure allows where both of its switches hold, and where one does.
    public const int ExposureFull = Families.SetupFamilies.ListedANight;

    public const int ExposureHalf = 2;

    // The best candidates a ranking takes.
    public const int RankingPicks = Families.SetupFamilies.ListedANight;

    // The VIX's close over its median, at or under which the exposure's second switch holds.
    public const double VixAtItsMedian = 1;

    // The catalogue's places of the index's breadth and of the VIX's close over its median, which the exposure reads,
    // named by the catalogue itself.
    public static int BreadthColumn => LedgerReadings.BreadthPlace;

    public static int VixOverMedianColumn => LedgerReadings.VixOverMedianPlace;

    public static RuleHooks Off { get; } = new(0, [], new Dictionary<int, double>(), null);

    // The files a hooked rule's list and trades are read through, which every family rule's version pins beside its own.
    // From 23.10 the plan's reading and its walk, which a hooked rule's trades are bought and sold through, and the marks every
    // rule's read of the pull reads under. A book states no plan, so its rules pin the reading and not the walk, nor the
    // bands, the ladder and the volume profile a plan's order is placed at, read as the night reads them. From the operator's
    // order of 2026-11-14 the take-profit the plan's sale carries, read off the stock's swings before the night.
    public static IReadOnlyList<string> PlanWalkSources { get; } =
    [
        "src/EquityBrief.Worker/Loop/PlanTrades.cs",
        "src/EquityBrief.Core/Swings/SwingSeries.cs",
        "src/EquityBrief.Core/Ladders/LadderSeries.cs",
        "src/EquityBrief.Core/Levels/LevelSeries.cs",
        "src/EquityBrief.Core/Volume/VolumeProfileSeries.cs",
        "src/EquityBrief.Worker/Filter/SessionReplay.cs",
        "src/EquityBrief.Worker/Levels/LevelBuilder.cs",
    ];

    // The night's working of a recipe a rule names in what it also requires, with the readers it calls: each stock's industry as
    // it stood, its reports' words by the day each was filed, and the marks that skip a stock's session. A book reads no recipe,
    // so a book's evaluation runs through none of them.
    public static IReadOnlyList<string> RecipeNightSources { get; } =
    [
        "src/EquityBrief.Worker/Loop/RecipeNight.cs",
        "src/EquityBrief.Core/Readings/IndustryAsItStood.cs",
        "src/EquityBrief.Core/History/FilingText.cs",
        "src/EquityBrief.Worker/Ledger/UnreliableMarkRows.cs",
    ];

    // The recipes' grammar and the figures they carry, which a rule naming a recipe in what it also requires lists through, and
    // the night's working of them.
    public static IReadOnlyList<string> RecipeSources { get; } =
    [
        "src/EquityBrief.Core/Loop/Recipes.cs",
        "src/EquityBrief.Core/Loop/RecipeReadings.cs",
        .. RecipeNightSources,
    ];

    public static IReadOnlyList<string> Sources { get; } = [.. RecipeSources, "src/EquityBrief.Core/Loop/BookHook.cs", "src/EquityBrief.Core/Loop/RuleHooks.cs", "src/EquityBrief.Core/Loop/ExitMenu.cs", "src/EquityBrief.Core/Loop/TreeScore.cs", "src/EquityBrief.Core/Loop/PlanHook.cs", "src/EquityBrief.Core/Loop/PlanPoints.cs", "src/EquityBrief.Core/Loop/PlanPrices.cs", "src/EquityBrief.Core/Loop/TakeProfit.cs", "src/EquityBrief.Core/Loop/BuyRanges.cs", .. PlanWalkSources, "src/EquityBrief.Core/Chart/SessionMarking.cs"];

    public bool IsOff => Exit == 0 && Also.Count == 0 && Score.Count == 0 && ScoreFloor is null && Trees is null && Exposure is null && Ranking == 0 && !ByExpected && Plan is null && TimeLimit is null && PerNight is null && RewardTraded is null && Book is null;

    // The parts of a book's line a book rule states, none for a rule stating none.
    // see: A book rule's registration states the parts of a book's line it trades by, each part it leaves out kept as the book trades today
    public BookHook? Book { get; init; }

    // Whether a member's readings are needed: a condition, a score, the exposure's two switches or a ranking by the
    // learned score.
    public bool ReadsReadings => Also.Count > 0 || Score.Count > 0 || Trees is not null || Exposure is not null || Ranking == RankingByScore;

    // Whether the expected value of the setups like each candidate is needed: the order by it, or a ranking by it.
    public bool ReadsExpected => ByExpected || Ranking == RankingByExpected;

    // Whether the rule's candidates are its family's setups at the ledger's loose gates rather than its own list.
    public bool Ranks => Ranking != 0;

    // Whether the hooks stated are the ones a book's rule reads: its conditions and its score, and none of the exit, the
    // exposure, the ranking, the expected-value order, the time limit or the cap a night, which pick a night's trades.
    public bool AreABooks => Exit == 0 && Exposure is null && Ranking == 0 && !ByExpected && Plan is null && TimeLimit is null && PerNight is null && RewardTraded is null;

    public const string NotABooks = RuleWording.RuleHooks.NotABooks;

    public ExitChoice? ExitChoice => ExitMenu.Of(Exit);

    // Whether a parameter's name is one of the hooks', its reading named in the catalogue where it names one.
    public static bool IsHook(string name) =>
        name == ExitParameter
        || name == ScoreFloorParameter
        || name == TreesParameter
        || name == ExposureParameter
        || name == RankingParameter
        || name == ExpectedOrderParameter
        || name == TimeLimitParameter
        || name == PerNightParameter
        || name == RewardTradedParameter
        || PlanHook.Parameters.Contains(name)
        || BookHook.IsParameter(name)
        || RecipeCondition(name) is not null
        || (name.StartsWith(ScorePrefix, StringComparison.Ordinal) && Column(name[ScorePrefix.Length..]) >= 0)
        || (name.StartsWith(AlsoPrefix, StringComparison.Ordinal) && name.EndsWith(AboveSuffix, StringComparison.Ordinal) && Column(name[AlsoPrefix.Length..^AboveSuffix.Length]) >= 0)
        || (name.StartsWith(AlsoPrefix, StringComparison.Ordinal) && name.EndsWith(BelowSuffix, StringComparison.Ordinal) && Column(name[AlsoPrefix.Length..^BelowSuffix.Length]) >= 0);

    // Whether a parameter's name states an order: a score's weight, floor or trees, a ranking or the expected-value
    // order. A change stating one replaces the whole order the rule stands at.
    public static bool IsOrder(string name) =>
        name == ScoreFloorParameter
        || name == RankingParameter
        || name == ExpectedOrderParameter
        || name.StartsWith(ScorePrefix, StringComparison.Ordinal);

    // The hooks a rule's parameters state, the rest of its parameters left alone; an exit the menu does not hold, an
    // exposure floor outside 0 to 1, a ranking the two forms do not name, an expected-value order other than 1 and two
    // orders stated together are each refused rather than read as the rule's own.
    public static RuleHooks Of(IReadOnlyDictionary<string, double> parameters)
    {
        var exit = 0;
        var also = new List<AlsoRequires>();
        var score = new Dictionary<int, double>();
        double? floor = null;
        long? trees = null;
        double? exposure = null;
        var ranking = 0;
        var byExpected = false;
        int? timeLimit = null;
        int? perNight = null;
        double? rewardTraded = null;

        foreach (var (name, value) in parameters.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (name == RewardTradedParameter)
            {
                if (!(value > 0) || double.IsInfinity(value))
                {
                    throw new ArgumentException(FormattableString.Invariant($"The reward check on the traded plan states {value}, and it states the times its own risk the traded plan must make, over nought; a rule checking the setup's own states none."), nameof(parameters));
                }

                rewardTraded = value;
            }
            else if (name == TimeLimitParameter)
            {
                if (value != Math.Floor(value) || value < 1 || value > LongestTimeLimit)
                {
                    throw new ArgumentException(FormattableString.Invariant($"The time limit states {value}, and it states the sessions a trade is held at most, a whole number from 1 to {LongestTimeLimit}; a rule held on its family's own states none."), nameof(parameters));
                }

                timeLimit = (int)value;
            }
            else if (name == PerNightParameter)
            {
                if (value != Math.Floor(value) || value < 1 || value > int.MaxValue)
                {
                    throw new ArgumentException(FormattableString.Invariant($"The cap a night states {value}, and it states the picks listed at most a night, a whole number from 1; a rule listing its family's own states none."), nameof(parameters));
                }

                perNight = (int)value;
            }
            else if (name == ExitParameter)
            {
                exit = (int)Math.Round(value);

                if (exit != 0 && ExitMenu.Of(exit) is null)
                {
                    throw new ArgumentException(FormattableString.Invariant($"The exit hook names {value}, and the menu numbers its exits 1 to {ExitMenu.Swing.Count}, 0 being the rule's own."), nameof(parameters));
                }
            }
            else if (name == ScoreFloorParameter)
            {
                floor = value;
            }
            else if (name == TreesParameter)
            {
                trees = (long)value;
            }
            else if (name == ExposureParameter)
            {
                if (!(value > 0) || value > 1)
                {
                    throw new ArgumentException(FormattableString.Invariant($"The exposure hook states {value}, and it states the breadth floor it reads, over 0 and at most 1; a rule reading no exposure states none."), nameof(parameters));
                }

                exposure = value;
            }
            else if (name == RankingParameter)
            {
                ranking = (int)Math.Round(value);

                if (ranking != 0 && ranking != RankingByScore && ranking != RankingByExpected)
                {
                    throw new ArgumentException(FormattableString.Invariant($"The ranking hook states {value}, and it states {RankingByScore} for the index's newest learned score or {RankingByExpected} for the expected value of the setups like each candidate, 0 being no ranking."), nameof(parameters));
                }
            }
            else if (name == ExpectedOrderParameter)
            {
                if (value != 0 && value != 1)
                {
                    throw new ArgumentException(FormattableString.Invariant($"The expected-value order states {value}, and it states 1 where it is on and 0 where it is not."), nameof(parameters));
                }

                byExpected = value == 1;
            }
            else if (name.StartsWith(ScorePrefix, StringComparison.Ordinal) && Column(name[ScorePrefix.Length..]) is var weighted and >= 0)
            {
                score[weighted] = value;
            }
            else if (RecipeCondition(name) is { } recipe)
            {
                also.Add(new AlsoRequires(-1, recipe.Above, value) { Recipe = recipe.Recipe });
            }
            else if (name.StartsWith(AlsoPrefix, StringComparison.Ordinal) && name.EndsWith(AboveSuffix, StringComparison.Ordinal) && Column(name[AlsoPrefix.Length..^AboveSuffix.Length]) is var above and >= 0)
            {
                also.Add(new AlsoRequires(above, true, value));
            }
            else if (name.StartsWith(AlsoPrefix, StringComparison.Ordinal) && name.EndsWith(BelowSuffix, StringComparison.Ordinal) && Column(name[AlsoPrefix.Length..^BelowSuffix.Length]) is var below and >= 0)
            {
                also.Add(new AlsoRequires(below, false, value));
            }
        }

        var orders = (score.Count > 0 || trees is not null || floor is not null ? 1 : 0) + (ranking != 0 ? 1 : 0) + (byExpected ? 1 : 0);

        if (orders > 1)
        {
            throw new ArgumentException("A rule states one order: a score over the catalogue's readings or the learned trees, a ranking, or the expected-value order.", nameof(parameters));
        }

        var plan = PlanHook.Of(parameters);

        if (plan is not null && exit != 0)
        {
            throw new ArgumentException("A rule states its sale once: an exit of the menu or a plan's sale.", nameof(parameters));
        }

        // The reward check on the traded plan reads the order a plan places, and the one price it takes the whole at or the first
        // take-profit of a plan selling half first.
        if (rewardTraded is not null && plan is null)
        {
            throw new ArgumentException("The reward check on the traded plan reads the plan the rule states, and the rule states none.", nameof(parameters));
        }

        // A book line ranking by its own readings is the rule's one order.
        var book = BookHook.Of(parameters);

        if (book is { Ranks: true } && (orders > 0 || also.Count > 0))
        {
            throw new ArgumentException("A book's line ranking by its own readings is the rule's one order and reads no condition beside it, so it trades as its test walked it.", nameof(parameters));
        }

        return new RuleHooks(exit, also, score, floor, trees, null, exposure, ranking, byExpected, null, plan, timeLimit, perNight, rewardTraded) { Book = book };
    }

    // The hooks with the tree model they name found by the reader given, none where they name none.
    public RuleHooks With(Func<long, TreeModel?>? models) =>
        Trees is { } key && models?.Invoke(key) is { } model ? this with { Model = model } : this;

    // The hooks with the score a ranking by the learned score orders by, the index's newest fitted on all finished data
    // on the night and the fold's own in the tester, handed in by the step that lists; a ranking by anything else, and
    // one handed none, is left as it is.
    public RuleHooks WithRanker(IScoreModel? model) =>
        Ranking == RankingByScore && model is not null ? this with { Ranker = model } : this;

    // The picks a night the exposure allows on a session, read off the session's readings, which every member of the
    // index shares: five where the breadth is at or above the floor and the VIX's close at or under its median, two
    // where one holds and none where neither or where the night holds no readings; none at all where the rule states no
    // exposure, its list capped as its family caps it.
    public int? PicksUnder(IReadOnlyList<double?>? readings) =>
        Exposure is not { } floor
            ? null
            : ((BreadthHolds(readings, floor) ? 1 : 0) + (VixHolds(readings) ? 1 : 0)) switch
            {
                2 => ExposureFull,
                1 => ExposureHalf,
                _ => 0,
            };

    public static bool BreadthHolds(IReadOnlyList<double?>? readings, double floor) =>
        BreadthColumn >= 0 && readings is not null && readings[BreadthColumn] is { } breadth && breadth >= floor;

    public static bool VixHolds(IReadOnlyList<double?>? readings) =>
        VixOverMedianColumn >= 0 && readings is not null && readings[VixOverMedianColumn] is { } over && over <= VixAtItsMedian;

    // The parameters a rule states without its hooks, which its own evaluation reads.
    public static IReadOnlyDictionary<string, double> Without(IReadOnlyDictionary<string, double> parameters) =>
        parameters.Where(pair => !IsHook(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    // Whether a member's readings meet every condition; a reading the member does not hold meets none.
    public bool Passes(IReadOnlyList<double?> readings) => Also.All(condition => condition.Holds(readings));

    // A member's score, none where a reading it weighs is not held or the tree model it names was not found.
    public double? ScoreOf(IReadOnlyList<double?> readings)
    {
        if (Trees is not null)
        {
            return Model?.Score(readings);
        }

        var sum = 0.0;

        foreach (var (reading, weight) in Score)
        {
            if (readings[reading] is not { } value)
            {
                return null;
            }

            sum += weight * value;
        }

        return sum;
    }

    // A rule's candidates for tonight in its own order, kept where they meet the conditions and, where it scores, kept
    // where their score holds and is not under the floor and ordered by it, highest first, its own order breaking a tie;
    // a rule with no condition and no score keeps its own list as it stands. From 21.4: under a ranking the candidates
    // handed in are the family's setups at the ledger's loose gates, each scored by the ranker or by its expected value,
    // one with neither left off, and the best five taken; under the expected-value order a candidate with a figure
    // comes before every one without, by the figure and then by the rule's own order; and under the exposure the list
    // is cut to the picks the night's switches allow, read off the first kept candidate's readings, which every member
    // of the index shares on a session. The expected value is handed in by the step that lists, none where it has none.
    public IReadOnlyList<T> Order<T>(IReadOnlyList<T> own, Func<T, IReadOnlyList<double?>?> readings, Func<T, double?>? expected = null)
    {
        if (!ReadsReadings && !ReadsExpected)
        {
            return own;
        }

        var rows = own
            .Select((candidate, place) => (Candidate: candidate, Place: place, Readings: ReadsReadings ? readings(candidate) : null))
            .Where(one => !ReadsReadings || (one.Readings is not null && Passes(one.Readings)))
            .ToList();

        IEnumerable<T> ordered;

        if (Ranks)
        {
            ordered = rows
                .Select(one => (one.Candidate, one.Place, Rank: Ranking == RankingByScore ? Ranker?.Score(one.Readings!) : expected?.Invoke(one.Candidate)))
                .Where(one => one.Rank is not null)
                .OrderByDescending(one => one.Rank)
                .ThenBy(one => one.Place)
                .Take(ListedAtMost(RankingPicks))
                .Select(one => one.Candidate);
        }
        else if (Score.Count > 0 || Trees is not null)
        {
            ordered = rows
                .Select(one => (one.Candidate, one.Place, Score: ScoreOf(one.Readings!)))
                .Where(one => one.Score is { } value && (ScoreFloor is not { } least || value >= least))
                .OrderByDescending(one => one.Score)
                .ThenBy(one => one.Place)
                .Select(one => one.Candidate);
        }
        else if (ByExpected)
        {
            ordered = rows
                .Select(one => (one.Candidate, one.Place, Expected: expected?.Invoke(one.Candidate)))
                .OrderByDescending(one => one.Expected is not null)
                .ThenByDescending(one => one.Expected ?? 0)
                .ThenBy(one => one.Place)
                .Select(one => one.Candidate);
        }
        else
        {
            ordered = rows.Select(one => one.Candidate);
        }

        return PicksUnder(rows.Count > 0 ? rows[0].Readings : null) is { } picks ? [.. ordered.Take(picks)] : [.. ordered];
    }

    // The words of the hooks a rule states, none where it states none.
    public string? Words()
    {
        if (IsOff)
        {
            return null;
        }

        var parts = new List<string>();

        if (ExitChoice is { } exit)
        {
            parts.Add("exit: " + exit.Words);
        }

        if (Plan is { } plan)
        {
            parts.Add("plan: " + plan.Words);
        }

        // A book's line in plain words, a ranking by its own readings saying it ranks every member and applies none of the
        // book's own pass test.
        if (Book is { } book)
        {
            parts.Add(book.PartsWords);
        }

        parts.AddRange(Also.Select(condition => RuleWording.RuleHooks.AlsoRequires(condition.Column, condition.Above, condition.Level)));

        var floor = ScoreFloor is { } least ? RuleWording.RuleHooks.ScoreFloor(least) : string.Empty;

        if (Trees is { } key)
        {
            parts.Add(RuleWording.RuleHooks.OrderedByTrees(key) + floor);
        }
        else if (Score.Count > 0)
        {
            parts.Add(RuleWording.RuleHooks.OrderedByAScoreOver + string.Join(", ", Score.Keys.Order().Select(reading => LedgerReadings.All[reading].Column)) + floor);
        }
        else if (Ranking == RankingByScore)
        {
            parts.Add(RuleWording.RuleHooks.RankedByScore(RankingPicks));
        }
        else if (Ranking == RankingByExpected)
        {
            parts.Add(RuleWording.RuleHooks.RankedByExpected(RankingPicks));
        }
        else if (ByExpected)
        {
            parts.Add(RuleWording.RuleHooks.OrderedByExpected);
        }

        if (Exposure is { } breadth)
        {
            parts.Add(RuleWording.RuleHooks.Exposure(ExposureFull, breadth, LedgerReadings.VixMedianSessions, ExposureHalf));
        }

        if (TimeLimit is { } limit)
        {
            parts.Add(RuleWording.RuleHooks.TimeLimit(limit));
        }

        if (PerNight is { } most)
        {
            parts.Add(RuleWording.RuleHooks.PerNight(most));
        }

        if (RewardTraded is { } times)
        {
            parts.Add(RuleWording.RuleHooks.RewardTraded(times));
        }

        return string.Join("; ", parts);
    }

    // The recipes a rule's conditions read, by their numbers, none where it names none.
    public IReadOnlyList<long> Recipes => [.. Also.Select(condition => condition.Recipe).OfType<long>().Distinct().Order()];

    // The recipes a registration's parameters name in what it also requires, read without the rest of its hooks, so a reader
    // of every registration finds them even where another hook of one would be refused.
    public static IReadOnlyList<long> RecipesNamed(IReadOnlyDictionary<string, double> parameters) =>
        [.. parameters.Keys.Select(RecipeCondition).OfType<(long Recipe, bool Above)>().Select(named => named.Recipe).Distinct().Order()];

    // A condition's parameter naming a recipe, also_recipe_ and its number then above or below, read into the number and the
    // side; none for any other name.
    static (long Recipe, bool Above)? RecipeCondition(string name)
    {
        if (!name.StartsWith(AlsoPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var (reading, above) = name.EndsWith(AboveSuffix, StringComparison.Ordinal) ? (name[AlsoPrefix.Length..^AboveSuffix.Length], true)
            : name.EndsWith(BelowSuffix, StringComparison.Ordinal) ? (name[AlsoPrefix.Length..^BelowSuffix.Length], false)
            : (string.Empty, false);

        return Loop.Recipes.NumberOf(reading) is { } recipe ? (recipe, above) : null;
    }

    static int Column(string column)
    {
        for (var at = 0; at < LedgerReadings.All.Count; at++)
        {
            if (string.Equals(LedgerReadings.All[at].Column, column, StringComparison.Ordinal))
            {
                return at;
            }
        }

        return -1;
    }
}
