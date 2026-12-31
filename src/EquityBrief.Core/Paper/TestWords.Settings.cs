using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// The settings that choose a stock, each as a test's name both ways, what the strategy does and what the test does instead.
// see: Everything running lists each test as what its rule does and what the test does instead
public static partial class TestWords
{
    const string OneYearHigh = "Needs a one-year high";

    const string LessQuiet = "Accepts a less quiet lead-up";

    const string FurtherStop = "Accepts a stop further away";

    const string AnySupport = "Accepts weaker support";

    const double PerfectScore = 9;

    // The trading days a year of closes holds at least, less the day itself.
    const double YearOfSessions = 250;

    // One setting the two state otherwise, by its key and its words; none where no words are written for it.
    static Part? Setting(string family, string key, string? stated, string? instead, RuleHooks own, RuleHooks tried)
    {
        var (from, to) = (Numbers(stated), Numbers(instead));
        double? was = from.Count > 0 ? from[0] : null;
        double? now = to.Count > 0 ? to[0] : null;
        var up = now > was;

        Part Line(string name, string rule, string test, string effect, string? whole = null) => new(key, name, rule, test, effect) { Whole = whole };

        // A check the test asks for or leaves out: its name each way, what asking for it says and what asking moves.
        Part Asked(string asks, string leaves, string asking, string effect, string without = Unchecked) =>
            instead is not null ? Line(asks, without, asking, effect) : Line(leaves, asking, without, effect == Fewer ? More : effect);

        switch (key)
        {
            case "strengthFloor" or "strength" when was is { } weak && now is { } strong:
                var hundredths = key == "strength" ? 100 : 1;

                return Line(up ? "Needs a stronger stock" : "Accepts a weaker stock", $"Stronger than {Share(weak * hundredths)} of the index", $"Stronger than {Share(strong * hundredths)} of it over the past year", up ? Fewer : More);

            case "depth" when from.Count > 1 && to.Count > 1:
                return Line(
                    to[1] < from[1] ? "Smaller dips only" : to[1] > from[1] ? "Accepts deeper dips" : up ? "Needs a deeper dip" : "Accepts smaller dips",
                    $"A dip of {Figure(from[0])} to {Moves(from[1])}",
                    $"{Figure(to[0])} to {Figure(to[1])}",
                    to[0] >= from[0] && to[1] <= from[1] ? Fewer : to[0] <= from[0] && to[1] >= from[1] ? More : Buys,
                    $"A dip of {Figure(to[0])} to {Figure(to[1])}");

            case "dryUpCeiling" or "dryUp":
                return now is null ? Line("Ignores the dip's volume", $"Volume in the dip under {Figure(was)} times usual", Unchecked, More)
                    : was is null ? Line("Needs a quiet dip", Unchecked, $"Volume in the dip under {Figure(now)} times usual", Fewer)
                    : Line(up ? "Accepts a busier dip" : "Needs a quieter dip", $"Volume in the dip under {Figure(was)} times usual", $"Under {Figure(now)} times", up ? More : Fewer, $"Volume in the dip under {Figure(now)} times");

            case "arrivalSessions" or "freshness":
                return Line(up ? "Accepts a slower turn" : "Needs a faster turn", $"Turns back up within {Days(was)}", $"Within {Figure(now)}", up ? More : Fewer, $"Turns back up within {Figure(now)}");

            case "earningsWindowSessions":
                return Line(up ? "Stays further from earnings" : "Goes nearer to earnings", $"Skips a stock with earnings within {Days(was)}", $"Within {Figure(now)}", up ? Fewer : More, $"Skips one with earnings within {Figure(now)}");

            case "rewardToRiskFloor" or "rewardToRisk":
                return tried.RewardTraded is { } traded && own.RewardTraded is null
                    ? Line(OnThePlan, $"Room to rise at least {Figure(was)} times the risk, up to the next price level", $"At least {Figure(now)} times there, and at least {Figure(traded)} times on the plan it really trades", Buys) with { Counts = 2 }
                    : Line(up ? "Needs more room to rise" : "Accepts less room to rise", $"Room to rise at least {Figure(was)} times the risk", $"{Figure(now)} times", up ? Fewer : More, $"Room to rise at least {Figure(now)} times");

            case "stop" when from.Count > 1 && to.Count > 1:
                var oneEnd = from[0] == to[0];

                return Line(
                    to[1] > from[1] ? FurtherStop : to[1] < from[1] ? "Needs a closer stop" : up ? "Skips the closest stops" : "Accepts closer stops",
                    oneEnd ? $"A stop up to {Moves(from[1])} away" : $"A stop {Figure(from[0])} to {Moves(from[1])} away",
                    oneEnd ? $"Up to {Figure(to[1])} away" : $"{Figure(to[0])} to {Figure(to[1])} away",
                    to[0] <= from[0] && to[1] >= from[1] ? More : Fewer,
                    oneEnd ? $"A stop up to {Figure(to[1])} away" : $"A stop {Figure(to[0])} to {Figure(to[1])} away");

            case "band":
                const string OfAny = "A support level of any strength";
                const string StrongEnough = "A support level that is strong enough";

                return Line(up ? "Needs stronger support" : AnySupport, was == 0 ? OfAny : StrongEnough, now == 0 ? OfAny : was == 0 ? StrongEnough : up ? "A stronger support level" : "A weaker support level", up ? Fewer : More);

            case "market" or "largeBreadth":
                return MarketChanged(key, stated, instead);

            case "trade":
                return Line("Sets its stop and target another way", Placed(stated), Placed(instead), Sells) with { Counts = 2 };

            case "skipDeteriorating":
                return Asked("Skips weakening companies", "Ignores a weakening business", "Skips a company whose SEC filings show its business getting worse", Fewer);

            case "bestOf":
                return Listed(key, was ?? SetupFamilies.ListedANight, now ?? SetupFamilies.ListedANight);

            case "raisedEstimates":
                return Asked("Needs analysts on its side", "Ignores the analysts", "Analysts must be raising their estimates", Fewer);

            case "highSessions":
                return Line(now >= YearOfSessions ? OneYearHigh : up ? "Needs a longer high" : "Accepts a shorter high", $"Highest close in {Span(was, about: true)}", $"Highest in {Span(now)}", up ? Fewer : More, $"Highest close in {Span(now)}");

            case "volumeMultiple":
                return Line(up ? "Needs higher volume" : "Accepts lower volume", $"Volume at least {Figure(was)} times usual", $"{Figure(now)} times", up ? Fewer : More, $"Volume at least {Figure(now)} times");

            case "rangeCeiling":
                var ranges = now == 1 ? "1.0" : Figure(now);

                return was is null ? Line("Needs a quiet lead-up", "Takes any daily ranges before the new high", $"Daily ranges at most {ranges} of usual", Fewer)
                    : now is null ? Line("Ignores the lead-up", $"Daily ranges at most {Figure(was)} of usual before the new high", "Takes any daily ranges", More)
                    : Line(up ? LessQuiet : "Needs a quieter lead-up", $"Daily ranges at most {Figure(was)} of usual before the new high", $"Up to {ranges} of usual", up ? More : Fewer, $"Daily ranges up to {ranges} of usual");

            // A plan that sets its own stop sells by it, so the older stop these two move is one no sale reads.
            case "stopMoves" or "stopFloor" when OwnStop(own.Plan) && OwnStop(tried.Plan):
                return Line("Moves an older stop", "Its stop is " + StopWords(own.Plan!), "The same stop. It moves an older one that no sale uses", Nothing) with { Counts = 0 };

            case "stopFloor":
                return was is null ? Line("Keeps its stop further away", "No smallest distance for its stop", $"At least {Moves(now)} away", Sells)
                    : now is null ? Line("Lets its stop stand closer", $"A stop at least {Moves(was)} away", "No smallest distance for its stop", Sells)
                    : Line(up ? "Keeps its stop further away" : "Lets its stop stand closer", $"A stop at least {Moves(was)} away", $"At least {Figure(now)}", Sells, $"A stop at least {Figure(now)} away");

            case "stopMoves":
                return Line(up ? "Gives a loser more room" : "Sells a loser sooner", $"Stop {Moves(was)} under the price", $"{Figure(now)} {(now == 1 ? "move" : "moves")}", Sells, $"Stop {Figure(now)} under it");

            case "windowSessions" or "wideWindow":
                return Line(up ? "Buys later after the report" : "Buys sooner after the report", $"Within {Days(was)} of the report", $"Within {Figure(now)}", up ? More : Fewer, $"Within {Figure(now)} of the report");

            case "reactionMoves":
                return Line(up ? "Needs a bigger jump" : "Accepts a smaller jump", $"Up at least {Jump(was)} on the report day", UpperFirst(Jump(now, full: true)), up ? Fewer : More, $"Up at least {Jump(now)}");

            case "target" when own.Plan is { } planned && tried.Plan is { } other && planned.Exit != PlanPoints.RuleSale && other.Exit != PlanPoints.RuleSale:
                return Line("Moves an older take-profit", ProfitWords(family, planned), "The same take-profit. It moves an older one that no sale uses", Nothing) with { Counts = 0 };

            case "target":
                return Line(up ? "Takes profit later" : "Takes profit sooner", $"At {Figure(was)} times the risk at most", $"{Figure(now)} times", Sells, $"Takes profit at {Figure(now)} times the risk at most");

            case "peers":
                return Asked("Needs its industry to do well", "Ignores its industry's results", "Companies of its industry must have beaten their estimates first", Fewer);

            case "entry":
                return Asked("Waits for a down day", "Buys without a down day", "Waits for the first lower close after the report", Buys, "Doesn't wait for a lower close");

            case "revenueGrew":
                return Asked("Needs growing sales", "Ignores sales", "Sales must be above the same quarter a year before", Fewer);

            case "readingVersion":
                return Asked("Needs good results and no cut outlook", "Ignores the results release", "Also needs the results release to read better than expected, with the outlook not cut", Fewer, "Needs earnings above the estimate");

            case "indexAverageSessions":
                return Asked("Checks the index", "Ignores the index", $"Buys only while the index is above its {Figure(now ?? was)}-day average", Fewer);

            case "vixLookbackSessions":
                return Asked("Needs a calming market", "Ignores how nervous the market is", "Buys only while market nervousness is falling", Fewer);

            case "largest":
                return now is null ? Line("Looks at every company", $"The {Figure(was)} largest companies of each sector", "Every company in the sector", More)
                    : was is null ? Line("Looks at the largest only", "Every company in the sector", $"The {Figure(now)} largest of each sector", Fewer)
                    : Line(up ? "Looks at more companies" : "Looks at fewer companies", $"The {Figure(was)} largest companies of each sector", $"The {Figure(now)} largest", up ? More : Fewer);

            case "lookBack":
                return Line(
                    now is null ? "Strength over 12 months" : now >= YearOfSessions ? "Strength over a full year" : $"Strength over {Span(now)}",
                    $"Strength over {(was is null ? LessTheLatest : Span(was))}",
                    now is null ? LessTheLatest : now >= YearOfSessions ? "A full year" : UpperFirst(Span(now)),
                    Buys);

            case "leaders" when family == HeavyweightRule.Name:
                return Line(up ? "Holds more of each sector" : "Holds fewer of each sector", Stocks(was) + " a sector", Stocks(now) + " a sector", up ? More : Fewer);

            case "leaders" when (to.Count > 1 ? to : from) is { Count: > 1 } sectors:
                return Asked("Buys in leading sectors only", "Buys in every sector", $"Only the {Figure(sectors[0])} strongest sectors, the top 1 in {Figure(sectors[^1])} of each", Fewer, "Buys in any sector");

            case "fundReturn":
                return instead == "against the fund"
                    ? Line("Compares with its sector's fund", BeatsTheMembers, BeatsTheFund, Buys)
                    : Line("Compares with its own sector", BeatsTheFund, BeatsTheMembers, Buys);

            case "highBeta":
                return Asked("Needs a lively stock", "Takes calm stocks too", "The stock must usually move at least as much as the market", Fewer);

            case "weekly":
                return Asked("Chooses every week", "Chooses once a month", "Chooses its stocks every week", Buys, "Chooses its stocks once a month");

            case "exit" when family == HeavyweightRule.Name && stated is not null && instead is not null:
                return Line(instead == EitherExit ? "Sells sooner" : stated == EitherExit ? "Sells later" : "Sells by another sign", Led(stated), Led(instead), Sells);

            case "quality":
                var (less, more) = (Profits(stated), Profits(instead));

                return Line(more == 0 ? "Ignores profits" : more == 2 ? "Needs profits and safe interest" : more > less ? "Needs a profit" : "Asks less of profits", ProfitCheck(less), ProfitCheck(more), more > less ? Fewer : More) with { Behind = more == 0 ? null : LowerFirst(ProfitCheck(more)) };

            case "floor":
                return Line(up ? "Needs a higher score" : "Accepts a lower score", $"Needs a quality score of {Figure(was)} out of 9", $"{Figure(now)} out of 9", up ? Fewer : More, $"Needs a score of {Figure(now)}");

            case "valuation":
                return instead == NotPriced ? Line("Ignores the price", Priced(stated), Priced(instead), More)
                    : instead == Cheapest ? Line("Needs a cheaper price", Priced(stated), Priced(instead), Fewer)
                    : Line(stated == NotPriced ? "Needs a fair price" : "Accepts a dearer price", Priced(stated), Priced(instead), stated == NotPriced ? Fewer : More);

            case "trend" when family == QualityRule.Name:
                return Asked("Needs a rising price trend", "Ignores the price trend", "Needs the price above its 200-day average", Fewer, "Doesn't look at the price trend");

            case "book":
                return Line(up ? "Holds more stocks" : "Holds fewer stocks", $"Holds up to {Figure(was)} stocks", $"Up to {Figure(now)}", up ? More : Fewer, $"Holds up to {Figure(now)}");

            case "sale":
                return instead == "also sold on a filing"
                    ? Line("Sells when the score drops", "Checks for sales once a month", "Also sells when a new filing lowers the score", Sells)
                    : Line("Sells once a month only", "Also sells when a new filing lowers the score", "Checks for sales once a month", Sells);

            case "buy":
                return Line(
                    now == PerfectScore ? "Needs a perfect score" : up ? "Needs a higher score" : was == PerfectScore && now == PerfectScore - 1 ? "Accepts a slightly lower score" : "Accepts a lower score",
                    was == PerfectScore ? "Buys at a perfect score, 9 out of 9" : $"Buys at a score of {Figure(was)} out of 9",
                    Figure(now),
                    up ? Fewer : More,
                    $"Buys at a score of {Figure(now)}");

            case "flag":
                return instead is not null
                    ? Line("Needs a good release first", "Doesn't need one", GoodRelease, Fewer) with { Behind = "needs a good results release first" }
                    : Line("Buys without a good release", GoodRelease, "Doesn't need one", More) with { Behind = "needs no results release first" };

            case "rise":
                return instead is not null ? Line("Needs a better score than before", "Doesn't look at the last score", Risen, Fewer) : Line("Ignores the last score", Risen, "Doesn't need it", More);

            case "faster":
                return instead is not null ? Line("Needs growing sales", "Doesn't look at sales growth", Faster, Fewer) : Line("Ignores sales growth", Faster, "Doesn't need it", More);

            case "hold" when family == ImprovingRule.Name:
                return Line(up ? "Sells a weaker stock sooner" : "Keeps a weaker stock", $"Sells when its score falls under {Figure(was)}", $"Under {Figure(now)}", Sells, $"Sells when its score falls under {Figure(now)}");

            case "limit" when family == ImprovingRule.Name:
                return Line("Holds " + (now >= was * 4 || was >= now * 4 ? "much " : string.Empty) + (up ? "longer" : "shorter"), $"Sells after {Days(was)} at most", Figure(now), Sells, $"Sells after {Days(now)} at most");
        }

        // A setting of the menu no test has moved yet is said by its own sentence.
        var (left, added) = (stated is null ? null : RuleSentences.Of(new RuleChip(key, stated)), instead is null ? null : RuleSentences.Of(new RuleChip(key, instead)));

        return (left, added) switch
        {
            (null, null) => null,
            ({ } leaves, null) => Line("Leaves out a check", leaves, "Doesn't", More),
            (null, { } adds) => Line("Adds a check", Unchecked, adds, Fewer),
            ({ } before, { } after) => Line("Changes a setting", before, after, Buys),
        };
    }

    const string LessTheLatest = "12 months, leaving out the last";

    const string BeatsTheFund = "Must beat its sector's fund";

    const string BeatsTheMembers = "Must beat the sector's other companies";

    const string EitherExit = "sold on either exit";

    const string NotPriced = "its price not read";

    const string Cheapest = "in the cheapest third of its own range";

    const string GoodRelease = "A good results release must come before the filing";

    const string Risen = "The score must have risen";

    const string Faster = "Sales growth must be speeding up";

    static Part Listed(string key, double listed, double most) =>
        new(key, most > listed ? "More stocks a night" : "Fewer stocks a night", $"At most {Figure(listed)} stocks a night", $"At most {Figure(most)}", most > listed ? More : Fewer);

    static Part? MarketChanged(string key, string? stated, string? instead)
    {
        var (was, now) = (MarketRead(stated), MarketRead(instead));
        var (rule, test) = (MarketWords(stated), MarketWords(instead));

        return now.Off && was.Off ? null
            : now.Off ? new Part(key, "Ignores the market", rule, test, More)
            : was.Off ? new Part(key, "Checks the market", rule, test, Fewer)
            : was.Large != now.Large ? new Part(key, now.Large ? "Checks the large caps' market" : "Checks its own index's market", rule, test, Buys)
            : now.Share == was.Share ? null
            : now.Share > was.Share ? new Part(key, "Needs a stronger market", rule, Figure(now.Share) + "% of them", Fewer) { Whole = test }
            : new Part(key, "Buys in a weaker market", rule, Figure(now.Share) + "% of them", More) { Whole = test };
    }

    static string Placed(string? words) => words switch
    {
        "the ladder's plan" => "Its stop and target stand on an older ladder of price levels",
        "the swing plan" => "Its stop and target stand at the nearest price levels",
        "the plan clear of the noise" => "Its stop and target stand clear of an ordinary day's move",
        _ => NoWords,
    };

    static string Led(string words) => words switch
    {
        "sold on losing the lead" => "Sells at the monthly check when it no longer leads",
        "sold under the 200-day" => "Sells at a close under its 200-day average",
        EitherExit => "Sells when it loses the lead or closes under its 200-day average",
        _ => NoWords,
    };

    static int Profits(string? words) => words switch { "profit and cover" => 2, "the profit gate" => 1, _ => 0 };

    static string ProfitCheck(int asked) => asked switch { 2 => "Needs a profit and its interest covered", 1 => "Needs a profit", _ => "Doesn't look at profits" };

    static string Priced(string? words) => words switch
    {
        NotPriced => "Any price",
        "at or below its own usual price" => "Price no higher than its own usual",
        Cheapest => "In the cheapest third of its own range",
        _ => NoWords,
    };

    // A stretch of trading days as the months a reader knows.
    static string Span(double? sessions, bool about = false) => sessions switch
    {
        >= YearOfSessions => "a year",
        126 => about ? "about 6 months" : "6 months",
        63 => about ? "about 3 months" : "3 months",
        21 => about ? "about a month" : "a month",
        _ => Days(sessions),
    };

    static string Share(double percent) => Math.Round(percent, 1) switch
    {
        50 => "half",
        66.7 or 67 => "two thirds",
        75 => "three quarters",
        var other => Figure(other) + "%",
    };

    static string Jump(double? count, bool full = false) => count switch
    {
        0.5 => "half a normal day's move",
        1 => full ? "a full normal day's move" : "a normal day's move",
        _ => Moves(count),
    };

    static string Stocks(double? count) => $"{Figure(count)} {(count == 1 ? "stock" : "stocks")}";
}
