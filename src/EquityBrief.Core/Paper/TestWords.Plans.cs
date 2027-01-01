using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// How a strategy and its test buy, sell, hold and order what they chose, each thing that differs said in turn.
// see: Everything running lists each test as what its rule does and what the test does instead
public static partial class TestWords
{
    const string OnTheTouch = "Sells the moment its target is touched";

    const string OnThePlan = "Measures the room to rise differently";

    const string AnyOpen = "Buys at any opening price";

    const string LearnedScore = "Buys by a learned score";

    const string PastCases = "Buys by past cases";

    const string ByHealth = "Up to 5 stocks in a good market. 2 in a middling one, at half the shares. None in a bad one";

    const string ALongerList = "from a longer list: the same checks loosened, and none on the market";

    const string OwnChecks = "Buys what passes its own checks, in its own ranking";

    const string OwnLimit = "its strategy's own time limit";

    static IEnumerable<Part> Hooks(string family, TestSettings rule, TestSettings test, RuleHooks own, RuleHooks tried)
    {
        if (Traded(family, rule, test, own, tried) is { } traded)
        {
            yield return traded;
        }

        // A test that adds this reading and moves the room to rise says both in that setting's line.
        if (own.RewardTraded != tried.RewardTraded && (own.RewardTraded is not null || new[] { "rewardToRisk", "rewardToRiskFloor" }.All(key => rule.Chip(key) == test.Chip(key))))
        {
            yield return new Part("reward", OnThePlan, RoomRead(own), RoomRead(tried), Buys);
        }

        if (tried.Exposure is { } now && own.Exposure is { } was && now != was)
        {
            yield return new Part("exposure", NoWords, NoWords, NoWords, Buys);
        }
        else if (tried.Exposure is not null && own.Exposure is null)
        {
            yield return new Part("exposure", "Buys by the market's health", MarketWords(rule), ByHealth, Smaller);
        }
        else if (tried.Exposure is null && own.Exposure is not null)
        {
            yield return new Part("exposure", "Buys the same in any health", ByHealth, MarketWords(test), More);
        }

        if (Ordered(own, tried) is { } ordered)
        {
            yield return ordered;
        }

        if (own.TimeLimit != tried.TimeLimit)
        {
            yield return new Part(
                "time",
                (own.TimeLimit ?? LimitOf(family)) is { } held && (tried.TimeLimit ?? LimitOf(family)) is { } holds ? holds > held ? "Holds longer" : "Holds shorter" : "Holds to another time limit",
                (own.TimeLimit ?? LimitOf(family)) is { } before ? $"Sells after {Days(before)} at most" : "Sells at " + OwnLimit,
                (tried.TimeLimit ?? LimitOf(family)) is { } after ? $"After {Days(after)} at most" : "At " + OwnLimit,
                Sells);
        }

        if (own.PerNight != tried.PerNight)
        {
            yield return Listed("night", own.ListedAtMost(SetupFamilies.ListedANight), tried.ListedAtMost(SetupFamilies.ListedANight));
        }

        foreach (var also in tried.Also.Where(one => !own.Also.Contains(one)))
        {
            yield return new Part("also", "Needs one more sign", Unchecked, "Also needs " + RuleSentences.AlsoWords(also), Fewer);
        }

        foreach (var also in own.Also.Where(one => !tried.Also.Contains(one)))
        {
            yield return new Part("also", "Leaves out a sign", "Also needs " + RuleSentences.AlsoWords(also), "Doesn't need it", More);
        }

        foreach (var part in Booked(own.Book, tried.Book))
        {
            yield return part;
        }
    }

    static string RoomRead(RuleHooks hooks) =>
        hooks.RewardTraded is { } made ? $"Needs {Figure(made)} times the risk on the plan it really trades" : "Reads the room to rise up to the next price level";

    // A way of selling of the older menu as a test's name and its sentence, by its kind and its figures.
    static (string Name, string Words) Sold(ExitChoice exit) => exit.Kind switch
    {
        ExitKind.Standing => (OnTheTouch, "Sells as soon as the price touches the target during the day"),
        ExitKind.BreakEven => ("Protects a gain sooner", $"Moves its stop up to the price paid once it is up {Figure(exit.K)} times the risk"),
        ExitKind.Trail => ("Follows the price up with its stop", $"Its stop follows {Moves(exit.K)} under the highest close{(exit.J > 0 ? $" once it is up {Figure(exit.J)} times the risk" : string.Empty)}, with no target"),
        ExitKind.Target => ("Takes profit at a set multiple", $"Sells at {Figure(exit.K)} times the risk"),
        ExitKind.Time => ("Sells a slow trade", $"Sells after {Days(exit.N)} unless it is {(exit.X > 0 ? $"up {Figure(exit.X)} times the risk" : "above the price paid")}"),
        ExitKind.TimeStop => ("Holds a set time", $"Sells after {Days(exit.N)}, whatever it made"),
        ExitKind.HalfBreakEven => ("Sells half first", $"Sells half once it is up {Figure(exit.K)} times the risk, and moves the stop on the rest up to the price paid"),
        ExitKind.HalfTarget => ("Sells half first", $"Sells half at its target, and the stop on the rest follows {Moves(exit.K)} under the highest close"),
        _ => (NoWords, NoWords),
    };

    const string OnTheClose = "Waits for the day to close at its target, then sells the next morning";

    const string ItsOwnSale = "Sells by its own stop and take-profit";

    const string ItsOwnWay = "Buys at the next open, with its own stop and take-profit";

    // How the two buy and sell, said as one: a plan the test adds or leaves out, another plan, or another way of selling of the older
    // menu.
    static Part? Traded(string family, TestSettings rule, TestSettings test, RuleHooks own, RuleHooks tried)
    {
        var sold = tried.ExitChoice is { } exit ? Sold(exit) : ((string Name, string Words)?)null;
        var touched = tried.ExitChoice is { Kind: ExitKind.Standing };

        if (own.Plan is not { } running)
        {
            var sells = own.ExitChoice is { } one ? Sold(one).Words : null;

            return tried.Plan is { } added
                    ? new Part("hooks", "Buys and sells another way", ItsOwnWay + (sells is null ? string.Empty : ". " + sells), $"{BuyWords(added)}. Its stop is {StopWords(added)}. {ProfitWords(family, added)}", Buys) { Counts = 3 }
                : own.Exit == tried.Exit ? null
                : sold is { } other ? new Part("hooks", other.Name, sells ?? (touched ? OnTheClose : ItsOwnSale), other.Words, Sells)
                : own.ExitChoice is { Kind: ExitKind.Standing } ? new Part("hooks", "Waits for the close to sell", sells!, OnTheClose, Sells)
                : new Part("hooks", "Sells by its own stop", sells!, ItsOwnSale, Sells);
        }

        if (tried.Plan is { } plan)
        {
            return plan == running ? null : Planned(family, running, plan);
        }

        // A test with no plan of its own buys at the next open and sells by the stop and the target its strategy had before its plan.
        var inRange = running.Entry == PlanPoints.NextOpen && running.Range is not null;
        var buys = BuyWords(running);
        var levels = test.Chip("trade") is { } placed && placed != rule.Chip("trade");

        return (touched ? new Part("hooks", OnTheTouch, (inRange ? "Buys inside a price range" : buys) + ", then sells the morning after a close at its target", $"Buys at {(inRange ? "any opening price" : "the next open")} with an older stop, and sells as soon as the price touches the target", Sells)
            : sold is { } way ? new Part("hooks", way.Name, buys + ". " + ProfitWords(family, running), $"Buys at {(inRange ? "any opening price" : "the next open")} with an older stop. {way.Words}", Sells)
            : levels ? new Part("hooks", "Older way to buy and sell", buys + ", with a wide stop", "Buys the next morning, with its stop and target at the nearest price levels", Buys)
            : inRange ? new Part("hooks", AnyOpen, buys, "At any opening price" + OlderBoth, Buys)
            : new Part("hooks", "Buys the next morning", buys, "Buys at the next open" + OlderBoth, Buys)) with { Counts = 3 };
    }

    const string OlderBoth = ", with an older stop and take-profit";

    static Part? Ordered(RuleHooks own, RuleHooks tried)
    {
        static (int Ranking, bool Expected, bool Scored) Read(RuleHooks hooks) => (hooks.Ranking, hooks.ByExpected, hooks.Score.Count > 0 || hooks.Trees is not null);

        var (was, now) = (Read(own), Read(tried));
        var stated = was == default ? OwnRanking : was.Expected || was.Ranking == RuleHooks.RankingByExpected ? "Buys first what similar past cases did best with" : "Buys first what a learned score likes best";

        // Two learned scores are told apart by their weights alone, which no words are written for.
        var oneScore = own.Trees == tried.Trees && own.ScoreFloor == tried.ScoreFloor && own.Score.Count == tried.Score.Count && own.Score.All(one => tried.Score.TryGetValue(one.Key, out var weight) && weight == one.Value);

        return was == now ? oneScore ? null : new Part("order", NoWords, NoWords, NoWords, Order)
            : now.Ranking == RuleHooks.RankingByScore ? new Part("order", LearnedScore, was == default ? OwnChecks : stated, $"The {RuleHooks.RankingPicks} a learned score likes best, {ALongerList}", Order) { Counts = 2 }
            : now.Ranking == RuleHooks.RankingByExpected ? new Part("order", PastCases, was == default ? OwnChecks : stated, $"The {RuleHooks.RankingPicks} whose past cases did best, {ALongerList}", Order) { Counts = 2 }
            : now.Expected ? new Part("order", PastCases, stated, "Buys first what similar past cases did best with", Order)
            : now.Scored ? new Part("order", LearnedScore, stated, "Buys first what a score learned from past results likes best", Order)
            : new Part("order", "Buys in its own ranking", stated, OwnRanking, Order);
    }

    // Two plans, each thing that differs said in turn: the buy, the stop, the take-profit and the time limit.
    static Part Planned(string family, PlanCombination was, PlanCombination now)
    {
        var said = new List<(string Rule, string Test)>();
        var waits = was.Entry != now.Entry || was.Window != now.Window;
        var range = !Equals(was.Range, now.Range);
        var floor = was.LevelFloor != now.LevelFloor;
        var stop = was.Stop != now.Stop;
        var profit = (was.Exit, was.TakeProfit, was.Half, was.Placing, was.Thirds, was.KeepLast) != (now.Exit, now.TakeProfit, now.Half, now.Placing, now.Thirds, now.KeepLast);
        var time = was.Sessions != now.Sessions;
        var older = waits && now.Stop == PlanPoints.RuleStop && now.Exit == PlanPoints.RuleSale && now.TakeProfit is null;

        if (waits || range)
        {
            said.Add((BuyWords(was), BuyWords(now) + (range && now.Range is null && now.Entry == PlanPoints.NextOpen ? " at any price" : string.Empty) + (older ? OlderBoth : string.Empty)));
        }

        if (floor)
        {
            said.Add((FloorWords(was), FloorWords(now)));
        }

        if (stop && !older)
        {
            said.Add(("Its stop is " + StopWords(was), "Its stop is " + StopWords(now)));
        }

        if (profit && !older)
        {
            said.Add((ProfitWords(family, was), ProfitWords(family, now)));
        }

        if (time)
        {
            said.Add((HeldWords(family, was), HeldWords(family, now)));
        }

        if (said.Count == 0)
        {
            return new Part("hooks", NoWords, NoWords, NoWords, Buys);
        }

        return new Part(
            "hooks",
            PlanName(was, now),
            string.Join(". ", said.Select(one => one.Rule)),
            string.Join(". ", said.Select(one => one.Test)),
            waits ? Buys : stop || profit || time ? Sells : floor ? now.LevelFloor is null ? More : Fewer : Buys)
        {
            Counts = new[] { waits || range, floor, stop, profit, time }.Count(one => one),
        };
    }

    static string PlanName(PlanCombination was, PlanCombination now)
    {
        var (before, after) = (Typical(was.Stop), Typical(now.Stop));

        return now.Entry != was.Entry
            ? now.Entry == PlanPoints.NextOpen ? "Buys the next morning"
                : now.Entry == PlanPoints.Average ? $"Waits at the {PlanPoints.AverageSessions}-day average"
                : was.Entry == PlanPoints.NextOpen ? "Waits for a dip"
                : now.Entry == PlanPoints.ThirdZone ? "Waits for a deeper dip"
                : now.Entry == PlanPoints.SecondZone ? "Waits at the second support level"
                : now.Entry == PlanPoints.FirstZone ? now.Stop == PlanPoints.ZoneStop ? "First support level, closer stop" : "Waits at the first support level"
                : PlanPoints.DistanceOf(now.Entry) < PlanPoints.DistanceOf(was.Entry) ? "Waits for a smaller dip"
                : "Waits for a deeper dip"
            : now.Sessions is not null && was.Sessions is null ? "Sells sooner"
            : now.LevelFloor is not null && was.LevelFloor is null ? "Skips a bad open"
            : now.TakeProfit is null && now.Exit == PlanPoints.TimeLimit && (was.TakeProfit is not null || was.Exit != PlanPoints.TimeLimit) ? after < before ? "Closer stop, no take-profit" : "No take-profit"
            : (now.TakeProfit is null && was.TakeProfit is not null) || (was.Half && !now.Half) ? "One take-profit"
            : now.TakeProfit > was.TakeProfit ? "Lets winners run longer"
            : now.TakeProfit < was.TakeProfit ? "Takes profit sooner"
            : now.Half && !was.Half ? "Sells half first"
            : now.Exit != was.Exit ? now.Exit == PlanPoints.TimeLimit ? "Lets winners run longer" : "Takes profit another way"
            : now.Stop != was.Stop ? after < before ? "Sells a loser sooner" : after > before ? "Gives a loser more room" : "Sells a loser another way"
            : !Equals(now.Range, was.Range) ? now.Range is null ? AnyOpen : "Buys inside another price range"
            : now.Window != was.Window ? now.Window > was.Window ? "Waits longer" : "Waits less long"
            : now.Sessions != was.Sessions ? now.Sessions is null || now.Sessions > was.Sessions ? "Holds longer" : "Holds shorter"
            : now.LevelFloor != was.LevelFloor ? "Buys below another price"
            : "Takes profit another way";
    }

    static string BuyWords(PlanCombination plan) =>
        plan.Entry == PlanPoints.NextOpen ? plan.Range is null ? "Buys at the next open" : "Buys at the next open only inside a price range"
        : plan.Entry == PlanPoints.FirstPullback ? $"Buys on its first lower close within {Figure(plan.Window)} days"
        : $"Waits up to {Figure(plan.Window)} days "
            + (plan.Entry == PlanPoints.Average ? $"at the {PlanPoints.AverageSessions}-day average"
                : plan.Entry == PlanPoints.FirstZone ? "at the first support level"
                : plan.Entry == PlanPoints.SecondZone ? "at the second support level"
                : plan.Entry == PlanPoints.ThirdZone ? "at the third support level"
                : "for a further dip" + (PlanPoints.DistanceOf(plan.Entry) is { } moves ? " of " + Moves(Math.Round(moves, 1)) : string.Empty));

    static string FloorWords(PlanCombination plan) =>
        plan.LevelFloor is { } floor ? $"Doesn't buy if it opens more than {Moves(floor)} below" : "Buys however far below its price it opens";

    static string StopWords(PlanCombination plan) =>
        Typical(plan.Stop) is { } moves ? Moves(moves) + " under the price paid"
        : plan.Stop == PlanPoints.ZoneStop ? "just under the level it bought at"
        : plan.Stop == PlanPoints.RuleStop ? "an older one"
        : plan.Stop == PlanPoints.NearerStop ? $"just under its support level or {Moves(PlanPoints.NearerDays)} under the price paid, whichever is nearer"
        : NoWords;

    static double? Typical(string stop) =>
        Regex.Match(stop, @"^([0-9]+(?:\.[0-9]+)?) typical days? under the buy$") is { Success: true } read ? double.Parse(read.Groups[1].Value, CultureInfo.InvariantCulture) : null;

    static bool OwnStop(PlanCombination? plan) => plan is not null && plan.Stop != PlanPoints.RuleStop;

    // The trading days a price strategy holds at most where its settings state none; none for one whose settings always do.
    static int? LimitOf(string family) => SetupFamilies.InPageOrder.FirstOrDefault(one => one.Name == family)?.CapSessions;

    static string HeldWords(string family, PlanCombination plan) =>
        (plan.Sessions ?? LimitOf(family)) is { } sessions ? $"Sells what is left after {Days(sessions)}" : "Holds to " + OwnLimit;

    // How a plan takes profit, its bands said as the price levels the site's pages name.
    static string ProfitWords(string family, PlanCombination plan)
    {
        if (plan.Thirds || plan.KeepLast || (plan.TakeProfit is not null && !plan.Half && plan.Placing == TakeProfitPlacing.Turned))
        {
            return UpperFirst(RuleSentences.ProfitClause(plan));
        }

        var sale = plan.Exit == PlanPoints.FirstBand ? "at the first price level"
            : plan.Exit == PlanPoints.StagedSales ? "a part at each price level"
            : plan.Exit == PlanPoints.RuleSale ? family == BreakoutRule.Name ? "at its older sale" : "at the next price level"
            : null;
        var times = plan.TakeProfit is { } multiple ? $"{Figure(multiple)} times the risk" + (!plan.Half && plan.Placing == TakeProfitPlacing.Beyond ? " or more" : string.Empty) : null;

        return times is null ? sale is null ? "Takes no profit, and holds to its time limit" : plan.Exit == PlanPoints.StagedSales ? "Sells " + sale : "Sells it all " + sale
            : plan.Half ? $"Sells half at {times}, the rest {sale ?? "at its time limit"}"
            : sale is null ? $"Sells it all at {times}"
            : $"Sells {(plan.Exit == PlanPoints.StagedSales ? string.Empty : "it all ")}{sale}, or at {times} where there is none";
    }

    // A monthly strategy's own stop and take-profit, how many it holds, the days between its choices and what it ranks by, each where
    // the two state it otherwise.
    static IEnumerable<Part> Booked(BookHook? was, BookHook? now)
    {
        static string Exit(BookHook? book) => book?.Exit is { } exit ? $"Stop {Moves(exit.Moves)} under, {(exit.Half ? "half sold" : "sold")} at {Figure(exit.Multiple)} times the risk" : "Its strategy's own stop and take-profit";

        static string Holds(BookHook? book) => book?.Holds is { } holds ? $"Holds up to {holds} stocks" : "Holds its strategy's own number of stocks";

        static string Chooses(BookHook? book) => book?.Reshuffle is { } days ? $"Chooses its stocks every {Days(days)}" : "Chooses its stocks once a month";

        static string Ranks(BookHook? book) => book?.Ranks == true ? "Ranks every stock of the index by readings of its own" : OwnRanking;

        if (was?.Exit != now?.Exit)
        {
            yield return new Part("exit", "Another stop and take-profit", Exit(was), Exit(now), Sells) { Counts = 2 };
        }

        if (was?.Holds != now?.Holds)
        {
            yield return new Part("holds", now?.Holds > was?.Holds ? "Holds more stocks" : now?.Holds < was?.Holds ? "Holds fewer stocks" : "Holds another number of stocks", Holds(was), Holds(now), Buys);
        }

        if (was?.Reshuffle != now?.Reshuffle)
        {
            yield return new Part("reshuffle", "Chooses on other days", Chooses(was), Chooses(now), Buys);
        }

        if ((was?.Ranks == true) != (now?.Ranks == true))
        {
            yield return new Part("order", "Ranks by other readings", Ranks(was), Ranks(now), Order);
        }
    }
}
