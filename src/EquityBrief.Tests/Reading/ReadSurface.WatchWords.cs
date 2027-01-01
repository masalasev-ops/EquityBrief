using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Worded =EquityBrief.Core.Families.RuleWording.SwingGates;

namespace EquityBrief.Tests.Reading;

// Each sentence the watch list says of a stock, read off the words the night itself stores for the check, so a check worded another
// way one night is found here and not on the page.
// see: The watch list says in whole sentences what each stock still misses and how near it is to a price where it turned before
public partial class ReadSurface
{
    static Gate CheckOf(string name, string reason, params (string Key, string Value)[] values) =>
        new(name, false, reason, values.ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal));

    static Gate StrengthOf(string moving, double strength, double floor) => CheckOf(
        SwingGates.Trend,
        Worded.TrendAndStrength(moving == SwingGates.Uptrend, moving, strength, strength >= floor, floor),
        ("trend state", moving),
        ("strength", strength.ToString("R", System.Globalization.CultureInfo.InvariantCulture)),
        ("floor", floor.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));

    static string SaidOf(Gate check) => WatchWords.PriceChecks(false, null, [check], []);

    public static TheoryData<string, string> EachCheckSaid()
    {
        var said = new TheoryData<string, string>();

        foreach (var (check, words) in new (Gate, string)[]
        {
            (CheckOf(SwingGates.Market, Worded.BreadthAgainstFloor(0.408, false, 0.45), ("breadth", "0.408"), ("floor", "0.45")), "The market check is closed: 41% of S&P 500 stocks are above their average price of the last 200 days, and it needs 45%."),
            // A share that would round up to the level it is under is said to a tenth, so it never reads as the level.
            (CheckOf(SwingGates.Market, Worded.BreadthAgainstFloor(0.4497, false, 0.45), ("breadth", "0.4497"), ("floor", "0.45")), "The market check is closed: 44.9% of S&P 500 stocks are above their average price of the last 200 days, and it needs 45%."),
            (CheckOf(SwingGates.Market, Worded.NoMarketReading), "The market check could not be read tonight, so it is closed."),

            (StrengthOf("range", 0.883, 0.5), "It is moving sideways, not up. It is strong enough: stronger than 88% of the index's stocks, and it needs 50%."),
            (StrengthOf("range", 0.5, 0.5), "It is moving sideways, not up. It is strong enough: stronger than 50% of the index's stocks, and it needs 50%."),
            (StrengthOf("downtrend", 0.312, 0.5),"It is moving down, not up. It is not strong enough either: stronger than 31% of the index's stocks, and it needs 50%."),
            (StrengthOf(SwingGates.Uptrend, 0.498, 0.5), "It is moving up, but it is not strong enough: stronger than 49.8% of the index's stocks, and it needs 50%."),
            (StrengthOf("not_classified", 0.7, 0.5), "Which way it is moving could not be read. It is strong enough: stronger than 70% of the index's stocks, and it needs 50%."),
            (CheckOf(SwingGates.Trend, Worded.NoTrendState, ("trend state", "none")), "No trend is stored for it tonight."),
            (CheckOf(SwingGates.Trend, Worded.NoPlace(80), ("trend state", "range"), ("strength", "none"), ("floor", "0.5")), "It has too little price history to compare with the index's other stocks."),

            (CheckOf(SwingGates.Setup, "no pullback: " + Worded.DepthOutside(0.84, 2, 6)), "It has fallen only 0.8 of a normal day's move from its high, and it needs at least 2."),
            (CheckOf(SwingGates.Setup, "no pullback: " + Worded.DepthOutside(1.97, 2, 6)), "It has fallen only 1.97 normal days' moves from its high, and it needs at least 2."),
            (CheckOf(SwingGates.Setup, "no pullback: " + Worded.DepthOutside(1, 2, 6)), "It has fallen only 1 normal day's move from its high, and it needs at least 2."),
            (CheckOf(SwingGates.Setup, "no pullback: " + Worded.DepthOutside(8.25, 2, 6) + ", " + Worded.InsideNoBand), "It has fallen 8.3 normal days' moves from its high, and more than 6 is too far. It is not at a price where it bounced before."),
            (CheckOf(SwingGates.Setup, "no pullback: " + Worded.DryUpNotBelow(1.12, 0.9) + ", " + Worded.InsideNoBand), "Trading did not slow down enough on the way down: 1.12 times its usual amount, and it needs less than 0.9. It is not at a price where it bounced before."),
            (CheckOf(SwingGates.Setup, "no pullback: " + Worded.DepthOutside(0, 2, 6) + ", " + Worded.HighOnTheNight), "It reached its high tonight, so it has not dipped yet."),
            (CheckOf(SwingGates.Setup, Worded.NoReadings), "Whether it has dipped could not be read tonight."),

            (CheckOf(SwingGates.Trigger, Worded.NoEvent, ("event tonight", "no"), ("arrival window", "1")), "It has not turned back up: it closed no higher than the day before's highest price."),
            (CheckOf(SwingGates.Trigger, Worded.DidNotArrive(3), ("event tonight", "no"), ("arrival window", "3")), "It has not turned back up in the last 3 trading days."),
            (CheckOf(SwingGates.Trigger, Worded.FiredBeforeToo("2026-12-30"), ("event tonight", "yes"), ("arrival window", "1")), "It turned back up before tonight, so it is too late to buy."),
            (CheckOf(SwingGates.Trigger, Worded.FiredOnEverySession("2026-12-28", 3), ("event tonight", "yes"), ("arrival window", "3")), "It turned back up 3 or more trading days ago, so it is too late to buy."),
            (CheckOf(SwingGates.Trigger, Worded.NoPreviousHigh, ("event tonight", "none"), ("arrival window", "3")), "Whether it has just turned back up could not be read tonight."),
            (CheckOf(SwingGates.Trigger, Worded.NoResultFor("2026-12-30"), ("event tonight", "yes"), ("arrival window", "3")), "Whether it has just turned back up could not be read tonight."),

            (CheckOf(SwingGates.Trade, Worded.RewardAndStop(1.499m, false, 1.5, 1.2, true, 1, 2.5)), "It could make only $1.49 for every $1 at risk, and it needs $1.50."),
            (CheckOf(SwingGates.Trade, Worded.RewardAndStop(2.5m, true, 1.5, 3.1, false, 1, 2.5)), "Its stop would sit 3.1 normal days' moves below its price, and more than 2.5 is too far."),
            (CheckOf(SwingGates.Trade, Worded.RewardAndStop(0.8m, false, 1.5, 0.42, false, 1, 2.5)), "It could make only $0.80 for every $1 at risk, and it needs $1.50. Its stop would sit only 0.4 of a normal day's move below its price, and it needs at least 1."),
            (CheckOf(SwingGates.Trade, Worded.NoSetupBand), "It is not at a price where it bounced before, so there is nowhere to put its stop."),
            (CheckOf(SwingGates.Trade, Worded.NoBandClearAbove), "No price where it turned down before is far enough above it to sell at."),
            (CheckOf(SwingGates.Trade, Worded.NoBandAbove), "No price where it turned down before is far enough above it to sell at."),
            (CheckOf(SwingGates.Trade, Worded.NoTypicalMove), "No plan could be worked out for it tonight."),
        })
        {
            said.Add(SaidOf(check), words);
        }

        return said;
    }

    [Theory]
    [MemberData(nameof(EachCheckSaid))]
    public void ACheckAWatchedStockStoppedAtIsSaidInWholeSentencesWithItsOwnFigures(string said, string expected)
    {
        Assert.Equal(expected, said);

        // As a page sends it, in which no word of the build is left.
        var sent = PageWords.Said(said);

        Assert.DoesNotMatch("(?i)\\b(?:range|uptrend|downtrend|floor|gate|band|breadth|median|trigger|pullback|setup|session|typical|reward to risk|strength \\d)", sent);
        Assert.Matches("^[A-Z][^_]*\\.$", sent);
    }

    [Fact]
    public void AWatchedStockThatPassedOrWasLeftOutOrHasNoAnswerSaysSo()
    {
        Assert.Equal("It passed every check, and is number 3 of the night's picks.", WatchWords.PriceChecks(true, 3, [], []));
        Assert.Equal("It passed every check.", WatchWords.PriceChecks(true, null, [], []));
        Assert.Equal("It passed every check and is left out: its next results are due too soon.", WatchWords.PriceChecks(false, null, [], [SwingGates.EarningsExclusion]));
        Assert.Equal("It passed every check and is left out: one of its stored prices looks wrong, and a day's price is missing.", WatchWords.PriceChecks(false, null, [], [SwingGates.SuspectExclusion, SwingGates.GapExclusion]));
        Assert.Equal("No answer is stored for this night.", WatchWords.PriceChecks(false, null, [], []));

        // The first check it failed is the one told, as the night stopped at it.
        Assert.StartsWith("It is moving sideways", WatchWords.PriceChecks(false, null, [StrengthOf("range", 0.883, 0.5), CheckOf(SwingGates.Setup, Worded.NoReadings)], []), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0.3, 1.0, "0.3 of a normal day's move above the nearest price where it bounced before, and 1 normal day's move below the nearest price where it turned down before.")]
    [InlineData(2.46, 11.0, "2.5 normal days' moves above the nearest price where it bounced before, and 11 normal days' moves below the nearest price where it turned down before.")]
    [InlineData(0.0, 0.04, "At the nearest price where it bounced before, and at the nearest price where it turned down before.")]
    [InlineData(null, 1.5, "No price below it where it bounced before, and 1.5 normal days' moves below the nearest price where it turned down before.")]
    [InlineData(0.96, null, "1 normal day's move above the nearest price where it bounced before, and no price above it where it turned down before.")]
    [InlineData(null, null, "No price where it turned before is on record near it.")]
    public void HowNearAWatchedStockIsToAPriceWhereItTurnedIsSaidInANormalDaysMove(double? toSupport, double? toResistance, string expected) =>
        Assert.Equal(expected, WatchWords.Distance(toSupport, toResistance));

    // The sentences are Bounce's own. A check of another strategy is told as that strategy stored it, though it goes by the same name.
    [Fact]
    public void AnotherStrategysCheckIsToldInItsOwnWordsThoughItGoesByTheSameName()
    {
        var check = CheckOf(SwingGates.Market, "36% of its stocks are up, and it needs 45%");

        Assert.Equal("36% of its stocks are up, and it needs 45%", Assert.Single(WatchWords.Misses(BreakoutRule.Name, [check], [])).Found);
        Assert.Equal("The market check could not be read tonight, so it is closed.", Assert.Single(WatchWords.Misses(SwingGates.Pullback, [check], [])).Found);

        // And its trend and strength are not read apart.
        Assert.StartsWith("Range, not an uptrend", Assert.Single(WatchWords.Misses(BreakoutRule.Name, [StrengthOf("range", 0.883, 0.5)], [])).Words, StringComparison.Ordinal);
    }

    // The trend and the strength are one check. The one it misses is the one said, so it is never called too weak beside words that say
    // it is strong enough; both where it misses both, or where the night could not read one of them.
    [Theory]
    [InlineData("range", 0.883, "Not in an uptrend")]
    [InlineData("range", 0.5, "Not in an uptrend")]
    [InlineData("downtrend", 0.7, "Not in an uptrend")]
    [InlineData(SwingGates.Uptrend, 0.498, "Not strong enough")]
    [InlineData("downtrend", 0.312, "Not in a strong enough uptrend")]
    public void AWatchedStockMissesTheTrendOrTheStrengthByTheOneItMisses(string moving, double strength, string missed) =>
        Assert.Equal(missed, Assert.Single(WatchWords.Misses(SwingGates.Pullback, [StrengthOf(moving, strength, 0.5)], [])).Words);

    [Fact]
    public void AWatchedStockWhoseTrendOrStrengthWasNotReadKeepsTheCheckWhole()
    {
        Assert.Equal("Not in a strong enough uptrend", Assert.Single(WatchWords.Misses(SwingGates.Pullback, [CheckOf(SwingGates.Trend, Worded.NoTrendState, ("trend state", "none"))], [])).Words);
        Assert.Equal("Not in a strong enough uptrend", Assert.Single(WatchWords.Misses(SwingGates.Pullback, [CheckOf(SwingGates.Trend, Worded.NoPlace(80), ("trend state", "range"), ("strength", "none"), ("floor", "0.5"))], [])).Words);
    }

    [Fact]
    public void AWatchedStocksOtherColumnsAreSaidInPlainWords()
    {
        Assert.Equal(["Moving up", "Moving down", "Moving sideways", "Not stored", "Could not be read"], new[] { "uptrend", "downtrend", "range", null, "not_classified" }.Select(WatchWords.Trend));
        Assert.Equal(["Could make $4.57 for every $1 at risk", "No plan tonight", "No plan tonight"], new decimal?[] { 4.57m, null, 0m }.Select(WatchWords.Reward));
        Assert.Equal(["22 trading days", "1 trading day", "due that day"], new[] { 22, 1, 0 }.Select(WatchWords.ResultsIn));
        Assert.Equal(["It misses 3 checks.", "It misses 1 check.", "It passed every check tonight."], new[] { 3, 1, 0 }.Select(WatchWords.Missed));
        Assert.Equal(
            "These are the stocks you follow, shown every evening whether or not a strategy picks them. For each one you see the strategy it is closest to, what is still missing, how near it is to a price where it turned before, and when its next results are due.",
            SinglePageApp.WatchGuide);
    }

    // Five stocks on the page that each answer alike: every row keeps its own words, each missed check is named, the picture stands beside
    // its sentence and says the same, and nothing of the night's own wording is drawn.
    [Fact]
    public void EveryWatchedStockKeepsItsOwnWordsOnThePageHoweverManySayTheSame()
    {
        var night = new DateOnly(2026, 12, 31);
        var checks = new[] { StrengthOf("range", 0.883, 0.5), CheckOf(SwingGates.Setup, "no pullback: " + Worded.InsideNoBand), CheckOf(SwingGates.Trade, Worded.NoSetupBand) };
        var nearest = new NearestSetup("pullback", 3, SwingGates.Trend, checks[0].Reason) { Misses = WatchWords.Misses("pullback", checks, []) };
        WatchCell Cell(string ticker) => new(
            new ListingCell(ticker, night, 0, 0, 10m, []) { TrendState = "range", RewardToRisk = 4.57m },
            ticker + " Industries",
            night,
            "stopped at trend and strength: " + checks[0].Reason,
            false,
            nearest,
            new UniverseCell(ticker, "Tech", 10m, "range", 9m, 11m, 0.3, 1.0, 0.3) { SessionsUntilEarnings = 22 })
        {
            Said = WatchWords.PriceChecks(false, null, checks, []),
        };

        string[] tickers = ["AAA", "BBB", "CCC", "DDD", "EEE"];
        var page = new SinglePageApp().WatchRegion(night, [.. tickers.Select(Cell)], 20, new MarkRenderer());

        Assert.Empty(RepeatedSentences.Past(page));

        var sent = PageWords.Sent(page);

        foreach (var ticker in tickers)
        {
            var row = Regex.Match(sent, $"<tr data-ticker=\"{ticker}\" .*?</tr>", RegexOptions.Singleline).Value;
            var text = Regex.Replace(System.Net.WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(row, "<title>.*?</title>", " "), "<[^>]+>", " ")), "\\s+", " ").Replace(" .", ".", StringComparison.Ordinal);

            Assert.Contains("Closest to Bounce in an uptrend. It misses 3 checks. Not in an uptrend No dip to a bounce price Reward not worth the risk", text, StringComparison.Ordinal);
            Assert.Contains("0.3 of a normal day's move above the nearest price where it bounced before, and 1 normal day's move below the nearest price where it turned down before.", text, StringComparison.Ordinal);
            Assert.Contains(" 22 trading days ", text, StringComparison.Ordinal);
            Assert.Contains(" Moving sideways Could make $4.57 for every $1 at risk It is moving sideways, not up. It is strong enough: stronger than 88% of the index's stocks, and it needs 50%. ", text, StringComparison.Ordinal);
            Assert.DoesNotContain("session", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("stopped at", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"<title>{ticker}: 0.3 of a normal day's move above", row, StringComparison.Ordinal);
            Assert.DoesNotContain("typical", row, StringComparison.Ordinal);
        }
    }
}
