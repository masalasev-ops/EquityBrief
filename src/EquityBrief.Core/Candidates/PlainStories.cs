using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;

namespace EquityBrief.Core.Candidates;

// What a row of a past test's figures counts: how far a trade ended ahead for each $1 it put at risk, percentage points a month, what
// $100,000 became, or how far something stood from the price in typical daily moves.
public enum StoryMeasure
{
    Lead,
    Points,
    Money,
    Moves,
}

// One span of years as a test read it: what the version that stopped came to, what the one in its place did, and the fund where the same
// row holds it. None where the figure was not kept.
public sealed record StoryRow(string Years, decimal? Old, decimal? New, decimal? Fund = null);

public sealed record StoryTable(string Beside, StoryMeasure Measure, IReadOnlyList<StoryRow> Rows);

// What a test showed: how it was made, its figures, and what it counted with how many ways it tried and whether luck could do as well.
public sealed record StoryTest(string Made, IReadOnlyList<StoryTable> Tables, IReadOnlyList<string> Said);

// Why a version was stopped, for a reader who knows nothing of how the tool was built: what was wrong with it, what the test showed, who
// decided it and when, and what the version in its place was meant to do better. A version no other took the place of says why it was
// stopped in a sentence as well. How it was doing is worked from its own account where it is drawn.
// see: An older version's page ends with the full story of why it was stopped in five parts, each taken from the record and from no new run
public sealed record PlainStory(string Evaluator, DateOnly From, string Wrong, StoryTest Test, string Decided, string Meant)
{
    public string? WhyStopped { get; init; }
}

public static class PlainStories
{
    public const string FiguresNotKept = "The test's figures were not kept.";

    public const string NotKept = "Not kept";

    // How many finished trades a result has to rest on before it says much, as a test put to the operator does.
    public const int EnoughTrades = Loop.PromotionRule.Trades;

    const string Before = "Before 2019";

    const string Since = "From 2019";

    const string OtherStocks = "Beside every other stock";

    const string TheFund = "Beside the fund";

    const string Became = "What $100,000 became";

    const string EqualAmounts = "Beside holding every stock";

    const string Counted =
        "It counted how far a trade ended ahead or behind for each $100 it put at risk, which is what it loses if it sells at its stop. Each was set beside every other stock in the index bought the same day in the same way, and beside the fund over the same days. An order that never reached its price counts as nothing.";

    const string CountedPoints =
        "It did not count dollars. It counted how many percentage points a month it ended ahead of or behind holding every stock in the index in equal amounts.";

    const string LuckNotKept = "How likely the difference is to be luck was not kept.";

    const string RunAgain = "after a fix to how much trading it read for each stock";

    const string OnlyItsList = "Nothing was wrong with how it traded. Only its list of settings was written again.";

    const string NoneNeeded = "No test was run, because what it bought and sold did not change.";

    const string NotBetter = "It was not meant to do better. It bought and sold in the same way.";

    const string BehindBoth = "Its way of buying and selling did not work on past prices. Its trades ended behind the other stocks in the index and behind the fund.";

    const string TooCloseToTheBuy = "Its price to take profit at was often only a per cent or two over the price it paid, so a good trade could win very little.";

    const string NotAllHadOne = "Some of its trades had no price to take profit at, and you wanted every trade to have one.";

    const string NoneHadOne = "Its trades had no price to take profit at, and you wanted every trade to have one.";

    const string NotChosenByATest = "Nothing was broken. You wanted each strategy's way of taking profit to be chosen by a test, and its own had not been.";

    const string HadNeither = "It had no stop and no price to take profit at, and you wanted every trade to have both.";

    const string AnyPriceAtAll = "It bought at the next open at any price, however far the stock had jumped or fallen overnight.";

    const string WaitedTooLong = "It waited up to 20 trading days for a lower price. In the test over past years, most of its orders never reached that price and bought nothing.";

    const string MemoryNotSkill =
        "Its good record could have been memory and not skill. It bought on a sign read by an AI model that was trained after many of those releases came out.";

    const string PriceNoOneGets = "It sold at the closing price that decided the sale. No one can do that, because the market has shut by then.";

    const string ByYourRule =
        "You ordered it on 10 November 2026, with one rule for every strategy: take the way the test chose where it beat the old one from 2019 and also beat the other stocks in the index.";

    const string AfterTheFifteenth =
        "You ordered it on 13 November 2026 and settled how profit is taken on 14 and 15 November. You were told that most of the new ways did a little worse from 2019 than the old ones, and chose a price to take profit at on every trade all the same.";

    const string ForEveryTrade = "You ordered it on 13 November 2026 and settled the stop and the price to take profit at on 14 and 15 November.";

    const string MoreForTheRisk = "It was meant to make more for each dollar at risk, by waiting for a lower price to buy at.";

    const string WorthHaving = "It was meant to let a good trade win more before it took any profit.";

    const string AlwaysOne = "It was meant to give every trade a price to take profit at that is worth waiting for.";

    const string LimitsTheLoss = "It was meant to limit what one trade can lose, and to take a gain when it comes.";

    static DateOnly On(int year, int month, int day) => new(year, month, day);

    static StoryTest Without(string said) => new(said, [], []);

    static StoryTable Two(string beside, (decimal? Before, decimal? Since) old, (decimal? Before, decimal? Since) put) =>
        new(beside, StoryMeasure.Lead, [new(Before, old.Before, put.Before), new(Since, old.Since, put.Since)]);

    // The test of every way of buying and selling that the change of 10 November was chosen by, and the fund's lines of the run after it.
    static StoryTest EveryWay((decimal?, decimal?) old, (decimal?, decimal?) put, (decimal?, decimal?) oldFund, (decimal?, decimal?) putFund, params string[] also) =>
        new("296 ways of buying and selling were tried on past prices since 2005. The one that did best on the years before 2019 was chosen, and then checked on the years from 2019.",
            [Two(OtherStocks, old, put), Two(TheFund, oldFund, putFund)],
            [Counted, "None of the changes of that day passed the check for luck, so a gain could be chance.", $"The figures beside the fund come from the same test run again on 18 November 2026, {RunAgain}. The first run kept none.", .. also]);

    const string FromTheRunAfter = "These figures come from the same test run again on 18 November 2026, " + RunAgain + ". Those of the day it was chosen were not kept.";

    // The test of ways of taking profit that the change of 16 November was chosen by, where the way a trade was bought stayed as it was.
    static StoryTest TakingProfit((decimal?, decimal?) old, (decimal?, decimal?) put, (decimal?, decimal?) oldFund, (decimal?, decimal?) putFund, params string[] also) =>
        new("9 ways of taking profit were tried on past prices since 2005, and the best of them on the years before 2019 was chosen. The way this version did it was worked beside them and could not be chosen.",
            [Two(OtherStocks, old, put), Two(TheFund, oldFund, putFund)],
            [Counted, LuckNotKept, FromTheRunAfter, .. also]);

    // The same where the way of buying was chosen again with it.
    static StoryTest BuyingToo((decimal?, decimal?) old, (decimal?, decimal?) put, (decimal?, decimal?) oldFund, (decimal?, decimal?) putFund, params string[] also) =>
        new("296 ways of buying and selling were tried on past prices since 2005, and then 9 ways of taking profit. The ones that did best on the years before 2019 were chosen.",
            [Two(OtherStocks, old, put), Two(TheFund, oldFund, putFund)],
            [Counted, LuckNotKept, FromTheRunAfter, .. also]);

    // The test of a monthly strategy's stop and price to take profit at, in points a month.
    static StoryTest OwnExits(decimal? old, decimal put, bool sinceFourYearsLater = false, params string[] also) =>
        new(sinceFourYearsLater
                ? "27 pairs of a stop and a way of taking profit were tried on past years. The pair that did best from 2019 to 2022 was chosen, because it has no earlier years, and then checked from 2023."
                : "27 pairs of a stop and a way of taking profit were tried on past years. The pair that did best before 2019 was chosen, and then checked on the years from 2019.",
            [new(EqualAmounts, StoryMeasure.Points, sinceFourYearsLater ? [new("2019 to 2022", null, null), new("From 2023", old, put)] : [new(Before, null, null), new(Since, old, put)])],
            [CountedPoints, LuckNotKept, "No figure for the fund was kept.", .. also]);

    static StoryTest Accounts(string made, StoryRow before, StoryRow since, params string[] said) =>
        new(made, [new(Became, StoryMeasure.Money, [before, since])], said);

    static StoryTest WithTheSign(StoryRow before, StoryRow since) =>
        new("It was tried on past years with the sign and without it, so 2 ways were compared.",
            [new(EqualAmounts, StoryMeasure.Points, [before, since])],
            [CountedPoints, "The years were split at 2025 and not at 2019, because the AI model had learned from much of what was written before 2025.", LuckNotKept, "No figure for the fund was kept."]);

    static PlainStory SettingsAlone(string evaluator, DateOnly from, string decided) => new(evaluator, from, OnlyItsList, Without(NoneNeeded), decided, NotBetter);

    const string WithTheForecasts = "You ordered the test of analysts' forecasts on 3 October 2026. Writing these settings again was part of adding it.";

    const string WithTheMarketChecks = "You ordered the tests of the two market checks on 3 October 2026. Writing these settings again was part of adding them.";

    const string WithTheFilings = "You ordered the change to that paper test on 30 October 2026. Writing these settings again was part of making it.";

    const string ARepair = "It was a repair to how the settings are stored, made on 30 October 2026.";

    static PlainStory InsideARange(string evaluator) =>
        new(evaluator, On(2026, 12, 1), AnyPriceAtAll, Without("No test was run for this change. How wide the range is was a first guess, to be tested later."), "You ordered it on 30 November 2026.", "It was meant never to pay more than a price set the evening before.");

    static PlainStory AtTheNextOpen(string evaluator, StoryRow before, StoryRow since) =>
        new(evaluator, NextOpenSales.From, PriceNoOneGets,
            Accounts("Its own past accounts were worked again with the sale at the next open, so 2 ways were compared.", before, since, "Part of the difference is chance, and how much was not worked out.", "The fund's figure for the years before 2019 was not kept."),
            "You ordered it on 30 December 2026.", "It was meant to sell at a price you could really get.");

    static PlainStory AllAtOnce(string evaluator, StoryRow before, StoryRow since, params string[] also) =>
        new(evaluator, On(2026, 12, 28), WaitedTooLong,
            Accounts("18 ways of buying sooner were worked on past accounts.", before, since, ["The gain was small enough to be luck.", .. also]),
            "You ordered it on 26 December 2026.", "It was meant to buy every stock it picked, so that less money sat idle.");

    // A short-term dip's last version, which nothing took the place of.
    static PlainStory Stopped(string evaluator, decimal made, decimal fund, int held) =>
        new(evaluator, DipStopped, Said($"On past years it ended far behind the fund. It seldom held much: on an average night {held}% of its money was in stocks."),
            new("No test was run for stopping it. These are the results of its past trades that stood in front of you that morning.",
                [new(Became, StoryMeasure.Money, [new("From 2019", made, null, fund)])],
                ["They count what its own account would have become by 23 December 2026. Its years before 2019 were not in that table.", "They were to be worked again, and never were, because you stopped it that day."]),
            "You ordered it on 25 December 2026, on all three indexes. You wrote that it was for you to decide and gave no other reason.",
            string.Empty)
        {
            WhyStopped = Said($"You stopped it on 25 December 2026. That morning's results of its past trades had it far behind the fund: from 2019, $100,000 became ${made:#,0}, and ${fund:#,0} in the fund."),
        };

    // The day a version nothing took the place of was ordered to stop.
    public static DateOnly DipStopped { get; } = On(2026, 12, 25);

    static string Said(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    // Each version's story by its strategy's evaluator and the first session of the version in its place, or the day it was stopped, in the
    // order the changes stand in.
    public static IReadOnlyList<PlainStory> All { get; } =
    [
        new("swing-filter", On(2026, 9, 28),
            "Its stops and its prices to take profit at stood too close. An ordinary day could end a trade before the stock had gone anywhere.",
            new("6 ways of setting the two were measured on every trading day from 16 October 2018 to 25 September 2026.",
                [new("Half the stops stood within", StoryMeasure.Moves, [new("October 2018 to September 2026", 0.69m, 1.18m)])],
                ["It counted how far the stops stood from the price, and not dollars. No one tested whether either way made money, so there is no figure for the fund and none for the years before 2019 alone."]),
            "You ordered it on 26 September 2026.", "It was meant to give a trade room to move before it was sold."),
        new("swing-filter", On(2026, 9, 30),
            "One of the two kinds of stock it looked for almost never came up, so no one could ever tell whether buying it worked.",
            new("Stocks that broke out were counted on every trading day from 16 October 2018 to 25 September 2026. There were 81, about five a year, and none of them passed all of its checks.", [],
                ["It counted how often they came up, and not dollars. So there is no gain or loss to compare and no figure for the fund."]),
            "You ordered it on 26 September 2026.", "It was meant to buy only the kind of stock that came up often enough to be judged."),
        new("swing-filter", On(2026, 10, 2),
            "It bought some stocks with little room to rise for the money they put at risk.",
            new("Both were tried on past prices from 2019 to September 2026.",
                [Two(OtherStocks, (null, 0.065m), (null, 0.099m))],
                ["It counted how far a trade ended ahead or behind for each $100 it put at risk, which is what it loses if it sells at its stop, beside every other stock in the index bought the same day in the same way.", "It was the best of the changes tried, and how many those were was not kept. The gain was small enough to be luck.", "No figure for the fund was kept."]),
            "You ordered it on 2 October 2026.", "It was meant to make more for each dollar at risk."),
        SettingsAlone("swing-filter", On(2026, 10, 5), WithTheForecasts),
        SettingsAlone("swing-filter", On(2026, 10, 30), WithTheFilings),
        new("swing-filter", On(2026, 11, 16), BehindBoth,
            BuyingToo((-0.104m, -0.124m), (0.266m, 0.060m), (-0.052m, -0.196m), (0.198m, -0.282m)),
            AfterTheFifteenth, "It was meant to buy at a lower price, and to have a price to take profit at that is not too close."),

        SettingsAlone("breakout", On(2026, 10, 5), WithTheMarketChecks),
        new("breakout", On(2026, 11, 10), BehindBoth, EveryWay((-0.132m, -0.097m), (0.269m, 0.246m), (-0.088m, -0.231m), (0.122m, 0.054m)), ByYourRule, MoreForTheRisk),
        new("breakout", On(2026, 11, 16), TooCloseToTheBuy, TakingProfit((0.269m, 0.246m), (0.265m, 0.236m), (0.122m, 0.054m), (0.118m, 0.047m)), AfterTheFifteenth, WorthHaving),
        SettingsAlone("drift", On(2026, 10, 5), WithTheMarketChecks),
        new("drift", On(2026, 11, 10), BehindBoth, EveryWay((-0.028m, -0.192m), (0.380m, 0.151m), (-0.074m, -0.286m), (0.186m, -0.004m)), ByYourRule, MoreForTheRisk),
        new("drift", On(2026, 11, 16), NotAllHadOne, TakingProfit((0.380m, 0.150m), (0.381m, 0.151m), (0.186m, -0.004m), (0.186m, -0.004m)), AfterTheFifteenth, AlwaysOne),
        SettingsAlone("dip-500", On(2026, 10, 30), ARepair),
        new("dip-500", On(2026, 11, 10), BehindBoth, EveryWay((-0.029m, -0.038m), (0.037m, 0.024m), (-0.038m, -0.061m), (0.019m, 0.005m)), ByYourRule, MoreForTheRisk),
        new("dip-500", On(2026, 11, 16), NoneHadOne, TakingProfit((0.037m, 0.024m), (0.037m, 0.025m), (0.019m, 0.005m), (0.019m, 0.005m)), AfterTheFifteenth, AlwaysOne),
        Stopped("dip-500", 85_125m, 330_392m, 5),
        new("heavyweight", On(2026, 11, 16), HadNeither, OwnExits(-0.04m, -0.13m, sinceFourYearsLater: true), ForEveryTrade, LimitsTheLoss),
        InsideARange("heavyweight"),
        new("quality-500", On(2026, 11, 10),
            "Nothing was wrong with how it traded. The monthly test put another order to buy in forward.",
            new("The monthly test of 7 November 2026 tried a score learned from past results as the order to buy in. It did better in each of the 4 years it was counted on.", [],
                [FiguresNotKept, $"After counting every change tried, the chance that luck alone did as well was {ChanceWords.Odds(0.0025, 0.0042)}, where the test asks for {ChanceWords.Level(0.0042)} or rarer."]),
            "The page took an approval from you on 9 November 2026. On 13 November you said you had not given it, and the change was taken back on 16 November.",
            "It was meant to choose better among the same companies."),
        new("quality-500", On(2026, 11, 16),
            "You had not approved the order it bought in. It also had no stop and no price to take profit at, and you wanted every trade to have both.",
            OwnExits(null, -0.36m, also: "This version bought in the order of the learned score, and the test did not work that order."),
            "You took back the approval on 13 November 2026, ordered a stop and a price to take profit at the same day, and settled both on 14 and 15 November.", LimitsTheLoss),
        InsideARange("quality-500"),
        new("improving-500", On(2026, 11, 16), HadNeither, OwnExits(0.13m, -0.06m), ForEveryTrade, LimitsTheLoss),
        InsideARange("improving-500"),
        AtTheNextOpen("improving-500", new(Before, 118_753m, 122_639m), new(Since, 113_409m, 123_143m, 331_215m)),

        new("pullback-400", On(2026, 11, 10), BehindBoth, EveryWay((-0.060m, -0.099m), (0.320m, 0.545m), (-0.024m, -0.133m), (0.081m, 0.285m)), ByYourRule, MoreForTheRisk),
        new("pullback-400", On(2026, 11, 16), NotChosenByATest, BuyingToo((0.320m, 0.532m), (0.326m, 0.492m), (0.081m, 0.285m), (0.091m, 0.173m)), AfterTheFifteenth, WorthHaving),
        new("breakout-400", On(2026, 11, 10), BehindBoth, EveryWay((-0.137m, -0.081m), (0.236m, 0.117m), (-0.048m, -0.030m), (0.065m, 0.008m)), ByYourRule, MoreForTheRisk),
        new("breakout-400", On(2026, 11, 16), NotAllHadOne, TakingProfit((0.117m, 0.052m), (0.097m, 0.062m), (0.065m, 0.008m), (0.049m, 0.027m)), AfterTheFifteenth, AlwaysOne),
        new("drift-400", On(2026, 10, 21),
            "Nothing was broken. It ran the strongest settings of the tool's own search, and you chose others from the same search.",
            new("567 settings were tried on past prices from 2019 to 2026.",
                [Two(OtherStocks, (null, null), (null, 0.098m))],
                ["It counted how far a trade ended ahead or behind for each $100 it put at risk, which is what it loses if it sells at its stop, beside every other stock in the index bought the same day in the same way.", "The settings you chose ended ahead in 6 of those 8 years.", LuckNotKept, "No figure for the fund was kept."]),
            "You ordered it on the evening of 20 October 2026, the first day it ran.", "It was meant to buy after more reports, and to take profit further from the price it paid."),
        new("drift-400", On(2026, 11, 10), "Its way of buying and selling did little on past prices. Its trades ended level with the other stocks in the index from 2019, and behind the fund.",
            EveryWay((-0.035m, 0.003m), (0.323m, 0.119m), (-0.040m, -0.064m), (null, null)), ByYourRule, MoreForTheRisk),
        new("drift-400", On(2026, 11, 16), NotChosenByATest,
            BuyingToo((null, null), (0.238m, 0.143m), (null, null), (0.129m, 0.039m), "That run did not work this version's way of selling a part at a time."), AfterTheFifteenth, WorthHaving),
        AllAtOnce("drift-400", new("2016 to 2018", 117_439m, 121_333m, 124_636m), new(Since, 91_545m, 105_894m, 244_169m)),
        SettingsAlone("dip-400", On(2026, 10, 30), ARepair),
        new("dip-400", On(2026, 11, 10), BehindBoth, EveryWay((-0.029m, -0.037m), (0.036m, 0.023m), (-0.038m, -0.044m), (0.025m, 0.018m)), ByYourRule, MoreForTheRisk),
        new("dip-400", On(2026, 11, 16), NoneHadOne, TakingProfit((0.035m, 0.022m), (0.035m, 0.023m), (0.025m, 0.018m), (0.025m, 0.018m)), AfterTheFifteenth, AlwaysOne),
        Stopped("dip-400", 107_398m, 242_913m, 3),
        new("heavyweight-400", On(2026, 11, 16), HadNeither, OwnExits(0.78m, 0.42m, sinceFourYearsLater: true), ForEveryTrade, LimitsTheLoss),
        InsideARange("heavyweight-400"),
        new("quality-400", On(2026, 11, 16), HadNeither, OwnExits(0.16m, -0.01m), ForEveryTrade, LimitsTheLoss),
        InsideARange("quality-400"),
        new("improving-400", On(2026, 11, 2), MemoryNotSkill, WithTheSign(new("Before 2025", 0.49m, 0.18m), new("From 2025", -0.12m, 0.17m)), "You ordered it on 31 October 2026.", "It was meant to rest on the companies' own figures alone."),
        new("improving-400", On(2026, 11, 16), HadNeither, OwnExits(0.10m, 0.07m), ForEveryTrade, LimitsTheLoss),
        InsideARange("improving-400"),
        AtTheNextOpen("improving-400", new(Before, 120_966m, 129_089m), new(Since, 187_692m, 198_398m, 242_880m)),

        new("pullback-600", On(2026, 11, 10), "Nothing was broken. On past prices its trades ended a little ahead of the other stocks from 2019 and behind them before it, and another way of buying did far better.",
            EveryWay((-0.147m, 0.059m), (0.587m, 0.466m), (-0.101m, 0.093m), (0.543m, 0.366m), BarelyApart), ByYourRule, MoreForTheRisk),
        new("pullback-600", On(2026, 11, 16), NotChosenByATest,
            BuyingToo((0.599m, 0.472m), (0.630m, 0.529m), (0.543m, 0.366m), (0.601m, 0.414m), BarelyApart), AfterTheFifteenth, WorthHaving),
        new("breakout-600", On(2026, 11, 10), BehindBoth, EveryWay((-0.234m, -0.085m), (0.235m, 0.205m), (-0.090m, -0.024m), (0.068m, 0.031m)), ByYourRule, MoreForTheRisk),
        new("breakout-600", On(2026, 11, 16), NotChosenByATest, TakingProfit((0.115m, 0.100m), (0.111m, 0.093m), (0.068m, 0.031m), (0.063m, 0.029m)), AfterTheFifteenth, WorthHaving),
        new("drift-600", On(2026, 11, 16),
            "Nothing was broken. On past prices it ended ahead of the other stocks and ahead of the fund. You wanted each strategy's way of buying and of taking profit to be chosen by a test, and its own had not been.",
            BuyingToo((0.159m, 0.257m), (0.037m, 0.125m), (0.108m, 0.163m), (0.002m, 0.046m)), AfterTheFifteenth, "It was meant to buy at a lower price, and to take half of a gain before the rest."),
        AllAtOnce("drift-600", new("2016 to 2018", 130_416m, 132_384m, 131_048m), new(Since, 95_417m, 140_734m, 219_378m)),
        SettingsAlone("dip-600", On(2026, 10, 30), ARepair),
        new("dip-600", On(2026, 11, 10), BehindBoth, EveryWay((-0.017m, -0.029m), (0.050m, 0.051m), (-0.029m, -0.034m), (0.029m, 0.028m)), ByYourRule, MoreForTheRisk),
        new("dip-600", On(2026, 11, 16), NoneHadOne, TakingProfit((0.052m, 0.051m), (0.052m, 0.050m), (0.029m, 0.028m), (0.029m, 0.028m)), AfterTheFifteenth, AlwaysOne),
        Stopped("dip-600", 89_290m, 218_202m, 3),
        new("heavyweight-600", On(2026, 11, 16), HadNeither, OwnExits(0.55m, 0.63m, sinceFourYearsLater: true), ForEveryTrade, LimitsTheLoss),
        InsideARange("heavyweight-600"),
        new("quality-600", On(2026, 11, 16), HadNeither, OwnExits(0.30m, -0.32m), ForEveryTrade, LimitsTheLoss),
        InsideARange("quality-600"),
        new("improving-600", On(2026, 11, 2), MemoryNotSkill, WithTheSign(new("Before 2025", 1.41m, 0.08m), new("From 2025", -0.04m, 0.59m)), "You ordered it on 31 October 2026.", "It was meant to rest on the companies' own figures alone."),
        new("improving-600", On(2026, 11, 16), HadNeither, OwnExits(0.06m, 0.92m), ForEveryTrade, LimitsTheLoss),
        InsideARange("improving-600"),
        AtTheNextOpen("improving-600", new(Before, 113_857m, 115_178m), new(Since, 150_663m, 157_900m, 218_464m)),

        new(OlderVersions.FixedFive, OlderVersions.FixedFiveStoppedOn,
            "Nothing was wrong with how it traded. Its trades were the same as the AI stock picker's own, so it showed nothing new.",
            Without("No test of past years was run. On 10 December 2026 its trades were compared with the picker's own: on no night since 23 November had it bought anything else, on any index."),
            "You ordered it on 29 December 2026.", string.Empty)
        {
            WhyStopped = "You stopped it because its trades were the same as the AI stock picker's own, and not because it lost money.",
        },
    ];

    const string BarelyApart = "The run of 18 November worked a fall of 0.85 typical daily moves for the version of 10 November, which bought after a fall of 0.84.";

    // The story of the version another took the place of, by the day that one began, or for one that went back to an earlier version's
    // settings that the operator asked for them, which is done on their word at any time and so has no story written ahead of it. None
    // where it is not written down.
    public static PlainStory? Of(string evaluator, RuleRevision next, IReadOnlyList<RuleRevision> revisions) =>
        All.FirstOrDefault(story => story.Evaluator == evaluator && story.From == next.From && story.WhyStopped is null)
        ?? (PlainChanges.BackTo(next, revisions) is { } earlier
            ? new PlainStory(evaluator, next.From, Said($"You wanted the settings of revision {earlier.Number} back. Nothing else is written down against it."),
                Without("No test was run for going back to them."), "You asked for it.", Said($"It was meant to trade as revision {earlier.Number} did."))
            : null);

    // The story of a version nothing took the place of, which its strategy or its account stopped with.
    public static PlainStory? StopOf(string evaluator) => All.FirstOrDefault(story => story.Evaluator == evaluator && story.WhyStopped is not null);

    // What a test's figures say of the version in this one's place over the last years they hold, none where either's was not kept.
    public static string? Found(StoryTest test, string next)
    {
        var read = test.Tables.Select(table => (table, Row: table.Rows[^1])).Where(one => one.Row is { Old: not null, New: not null } && one.table.Measure != StoryMeasure.Moves).ToArray();

        if (read.Length == 0)
        {
            return null;
        }

        var years = read[0].Row.Years;

        if (read[0].table.Measure == StoryMeasure.Money)
        {
            var (old, put, fund) = (read[0].Row.Old!.Value, read[0].Row.New!.Value, read[0].Row.Fund);

            return Said($"{years}, {next} ended with {Apart(put - old)} than this one")
                + (fund is { } held ? Said($", and {Apart(put - held)} than the fund.") : ".");
        }

        string Against(StoryTable table) => table.Beside switch
        {
            OtherStocks => "the other stocks",
            TheFund => "the fund",
            _ => "holding every stock",
        };

        var did = read.Select(one => (Did: one.Row.New > one.Row.Old ? "better than this one" : one.Row.New < one.Row.Old ? "worse than this one" : "the same as this one", Beside: Against(one.table)))
            .GroupBy(one => one.Did).Select(group => group.Key + " against " + string.Join(" and ", group.Select(one => one.Beside))).ToArray();

        return Said($"{years}, {next} did {string.Join(", and ", did)}.");
    }

    static string Apart(decimal dollars) => Said($"${Math.Abs(dollars):#,0} {(dollars < 0m ? "less" : "more")}");

    // A figure as its cell says it.
    public static string Cell(StoryMeasure measure, decimal? figure) => figure is not { } is_ ? NotKept : measure switch
    {
        StoryMeasure.Lead => is_ == 0m ? "Level" : Said($"${Math.Abs(is_) * 100m:#,0.00} {(is_ > 0m ? "ahead" : "behind")}"),
        StoryMeasure.Points => is_ == 0m ? "Level" : Said($"{Math.Abs(is_):0.00} points {(is_ > 0m ? "ahead" : "behind")}"),
        StoryMeasure.Money => Said($"${is_:#,0}"),
        _ => Said($"{is_:0.00} typical daily moves"),
    };
}
