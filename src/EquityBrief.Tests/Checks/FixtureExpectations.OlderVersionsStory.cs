using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The full story each older version's page ends with: every version has one in plain words, every figure in it is the one the record
// holds, and the page draws its five parts, each missed by the check of every page where it is taken out.
// see: An older version's page ends with the full story of why it was stopped in five parts, each taken from the record and from no new run
public partial class FixtureExpectations
{
    // Every version another took the place of has a story, and so has each short-term dip's last and the fixed 5, each once; and every
    // sentence of them is whole and holds no word of the tool's own.
    [Fact]
    public void EveryOlderVersionHasAFullStoryInPlainWords()
    {
        static string Named(string evaluator, DateOnly from) => FormattableString.Invariant($"{evaluator} {from:yyyy-MM-dd}");

        string[] owed =
        [
            .. PlainChanges.All.Select(line => Named(line.Evaluator, line.From)),
            .. new[] { "dip-500", "dip-400", "dip-600" }.Select(dip => Named(dip, new DateOnly(2026, 12, 25))),
            Named(OlderVersions.FixedFive, OlderVersions.FixedFiveStoppedOn),
        ];

        Assert.Equal(owed.Order(StringComparer.Ordinal), PlainStories.All.Select(story => Named(story.Evaluator, story.From)).Order(StringComparer.Ordinal));

        var register = RegisterOfTheOlder();
        var read = EveryStrategyAndIndex(register).SelectMany(one => OlderVersions.Of(register, one.Index, one.Strategy, OlderReadAt)).ToArray();

        Assert.True(read.Length >= 60, $"{read.Length} older versions read, expected at least 60.");
        Assert.All(read, version => Assert.True(version.Story is not null, $"{version.Strategy} on {version.Index}, revision {version.Number}, has no story"));

        // The ones nothing took the place of are told as stopped, and each other as what the version in its place was meant to do.
        Assert.All(read, version => Assert.Equal((version.Next is null, version.Next is null), (version.Story!.WhyStopped is not null, version.Story.Meant.Length == 0)));

        PlainlySaid(PlainStories.All.SelectMany(story => new[] { story.Wrong, story.Test.Made, story.Decided, story.Meant, story.WhyStopped }.OfType<string>().Concat(story.Test.Said)).Where(line => line.Length > 0));
    }

    // A version's page draws its own orders beneath the story, so what its past test showed of orders is never told as theirs.
    [Fact]
    public void AStoryOfOrdersThatBoughtNothingSaysItIsThePastTestsOrders()
    {
        var told = PlainStories.All.Where(story => story.Wrong.Contains("bought nothing", StringComparison.Ordinal)).ToArray();

        Assert.Equal(["drift-400", "drift-600"], told.Select(story => story.Evaluator).Order(StringComparer.Ordinal));
        Assert.All(told, story => Assert.EndsWith(" In the test over past years, most of its orders never reached that price and bought nothing.", story.Wrong, StringComparison.Ordinal));
    }

    // The figures of the older versions' tests as the progress log holds them, one line a version and span.
    static HashSet<string> StoriesRecorded()
    {
        var entry = Regex.Match(
            File.ReadAllText(Path.Combine(Repository.Root, "docs", "PROGRESS.md")),
            "^### 28\\.7b - .*?(?=^### |\\z)", RegexOptions.Multiline | RegexOptions.Singleline).Value;
        var rows = new HashSet<string>(StringComparer.Ordinal);

        static string Read(string figure) => figure == "-" ? "-" : decimal.Parse(figure, CultureInfo.InvariantCulture).ToString("0.###", CultureInfo.InvariantCulture);

        foreach (Match row in Regex.Matches(entry, "^ +\\| (?<of>[a-z0-9-]+) \\| (?<from>\\d{4}-\\d\\d-\\d\\d) \\| (?<cells>[^\\n]+) \\|\\r?$", RegexOptions.Multiline))
        {
            string[] cells = [.. row.Groups["cells"].Value.Split(" | ").Select(cell => cell.Trim())];
            var of = $"{row.Groups["of"].Value} {row.Groups["from"].Value}";

            if (cells.Length == 5)
            {
                rows.Add($"{of} {cells[0]} {cells[1]}: {Read(cells[2])} {Read(cells[3])} {Read(cells[4])}");

                continue;
            }

            Assert.Equal(4, cells.Length);

            string At(int cell, int span) => cells[cell] == "-" ? "-" : Read(cells[cell].Split(" / ")[span]);

            foreach (var (years, span) in new[] { ("before 2019", 0), ("from 2019", 1) })
            {
                rows.Add($"{of} stocks {years}: {At(0, span)} {At(1, span)} -");
                rows.Add($"{of} fund {years}: {At(2, span)} {At(3, span)} -");
            }
        }

        return rows;
    }

    // Each figure of each story is the record's, and the record holds none a story leaves out: one a version has nothing of on either
    // side is written in neither.
    [Theory]
    [InlineData("1.5", "From 2019, Revision 3 did better than this one against the other stocks.")]
    [InlineData("1.4", "From 2019, Revision 3 did the same as this one against the other stocks.")]
    [InlineData("1.3", "From 2019, Revision 3 did worse than this one against the other stocks.")]
    public void TheVersionThatTookItsPlaceIsSaidToHaveDoneTheSameWhereTheirFiguresAreEqual(string next, string said) =>
        Assert.Equal(said, PlainStories.Found(new StoryTest(string.Empty, [new StoryTable("Beside every other stock", StoryMeasure.Points, [new StoryRow("From 2019", 1.4m, decimal.Parse(next, CultureInfo.InvariantCulture))])], []), "Revision 3"));

    [Fact]
    public void EachFigureOfAStoryIsTheOneTheRecordHolds()
    {
        static string Word(decimal? figure) => figure is { } is_ ? is_.ToString("0.###", CultureInfo.InvariantCulture) : "-";

        static string Counts(StoryTable table, string evaluator, DateOnly from) => table.Measure switch
        {
            StoryMeasure.Points => "points",
            StoryMeasure.Money => "dollars",
            StoryMeasure.Moves => "moves",
            _ when from < new DateOnly(2026, 11, 1) => "lead",
            _ => table.Beside.EndsWith("the fund", StringComparison.Ordinal) ? "fund" : "stocks",
        };

        static string Years(string said) => said == "October 2018 to September 2026" ? "2018 to 2026" : char.ToLowerInvariant(said[0]) + said[1..];

        HashSet<string> said =
        [
            .. from story in PlainStories.All
               from table in story.Test.Tables
               from row in table.Rows
               where (row.Old, row.New, row.Fund) != (null, null, null)
               select FormattableString.Invariant($"{story.Evaluator} {story.From:yyyy-MM-dd} {Counts(table, story.Evaluator, story.From)} {Years(row.Years)}: {Word(row.Old)} {Word(row.New)} {Word(row.Fund)}"),
        ];
        var recorded = StoriesRecorded();

        recorded.RemoveWhere(row => row.EndsWith(": - - -", StringComparison.Ordinal));

        Assert.True(recorded.Count >= 100, $"{recorded.Count} figures recorded, expected at least 100.");
        Assert.Equal(recorded.Order(StringComparer.Ordinal), said.Order(StringComparer.Ordinal));
    }

    static PlainStory StoryOfDrift => PlainStories.All.Single(story => story is { Evaluator: "drift-400" } && story.From == Day("2026-11-10"));

    static string StoryPart(string page, string part) => SpacedText(Regex.Match(page, $"data-story-part=\"{part}\">(.*?)</section>", RegexOptions.Singleline).Groups[1].Value).Trim();

    // The second of Strong earnings on the S&P 400, $508 up where the fund made $1,000, one of its two sold trades a gain. Its page keeps
    // every card it had and ends with the story, its five parts in order, and the short reason goes down to it.
    [Fact]
    public void AnOlderVersionsPageEndsWithItsFullStoryInFiveParts()
    {
        var version = SecondOfDrift with { Story = StoryOfDrift };
        var gain = SoldTrade("GAIN", "2026-10-23", 50m, "2026-11-05", 60m, 20m, byItsEnd: false);
        var loss = SoldTrade("LOSS", "2026-10-22", 40m, "2026-11-09", 35m, 0m, byItsEnd: true);
        var account = AccountOf(version, 508m, 1_000m, gain, loss);
        var page = OlderDrawn(account, versions: [version with { Number = 3 }, version]);

        Assert.Equal(["older-pick", "older-money", "older-replaced", "older-settings", "older-trades", "older-story"], Regex.Matches(page, "data-card=\"(older-[a-z]+)\"").Select(region => region.Groups[1].Value));
        Assert.Equal(
            ["What was wrong with it", "How it was doing when it stopped", "What the test showed", "Who decided, and when", "What took its place, and what that was meant to do better"],
            Regex.Matches(page, "data-story-part=\"[a-z]+\"><h3 class=\"pk-h\">([^<]+)</h3>").Select(part => part.Groups[1].Value));
        Assert.Contains("The full story: why it was stopped", page, StringComparison.Ordinal);

        // The press beneath "Why it changed" opens on the card the story stands in.
        var press = Regex.Match(page, "data-scroll=\"([^\"]+)\"");

        Assert.True(press.Success && page.IndexOf("Why it changed", StringComparison.Ordinal) is > 0 and var short_ && short_ < press.Index, "the short reason has no press under it");
        Assert.Contains($"id=\"{press.Groups[1].Value}\"", page, StringComparison.Ordinal);

        Assert.Equal(
            "How it was doing when it stopped It was up $508 on the $100,000 it started with, after trading costs. 1 of its 2 sold trades made money. It was behind its fund: IJH came to $492 more over the same days. 2 sold trades are too few to judge it by. A result needs 50 before it says much.",
            StoryPart(page, "doing"));

        // The test's figures stand for each $100 at risk: this version's, the next one's, and not kept where they were not.
        var test = StoryPart(page, "test");

        Assert.Contains("Beside every other stock This version Revision 3 Before 2019 $3.50 behind $32.30 ahead From 2019 $0.30 ahead $11.90 ahead", test, StringComparison.Ordinal);
        Assert.Contains("Beside the fund This version Revision 3 Before 2019 $4.00 behind Not kept From 2019 $6.40 behind Not kept", test, StringComparison.Ordinal);
        Assert.Contains("From 2019, Revision 3 did better than this one against the other stocks.", test, StringComparison.Ordinal);
        Assert.StartsWith("Who decided, and when You ordered it on 10 November 2026", StoryPart(page, "decided"), StringComparison.Ordinal);

        // The next version's own view of this page is linked while it is an older one too, and its strategy's page where it runs now.
        Assert.Contains("<a href=\"#/paper/older?universe=400&of=drift&version=3\">Revision 3</a> took its place on 10 Nov 2026. It was meant to make more for each dollar at risk", page, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/paper/rule/drift?universe=400\">Revision 3</a> took its place on 10 Nov 2026.", OlderDrawn(account with { Version = version with { Next = ThirdFrom(Day("2026-11-10"), null) } }), StringComparison.Ordinal);

        // A version ahead of its fund says so, one that bought nothing has nothing to tell, and one still holding a trade says to when.
        Assert.Contains("It was ahead of its fund: IJH came to $308 less over the same days.", OlderDrawn(account with { Statement = account.Statement with { Fund = 0.002 } }), StringComparison.Ordinal);
        Assert.Contains("It did the same as its fund, IJH, over the same days.", OlderDrawn(account with { Statement = account.Statement with { Fund = 0.00508 } }), StringComparison.Ordinal);
        Assert.Contains("The fund, IJH, has no stored close for those days, so the two can't be compared. 2 sold trades are too few", OlderDrawn(account with { Statement = account.Statement with { Fund = null } }), StringComparison.Ordinal);
        Assert.Equal(
            "How it was doing when it stopped It bought nothing in the 14 trading days it ran. There is no gain or loss to tell, and nothing to set beside the fund.",
            StoryPart(OlderDrawn(AccountOf(version, 0m, 1_000m)), "doing"));

        var held = gain with { Stated = gain.Stated with { Trade = gain.Stated.Trade with { Ended = null, Sale = null }, Open = true }, Why = null };
        var open = StoryPart(OlderDrawn(AccountOf(version, 1_014m, 1_000m, held)), "doing");

        Assert.Contains("None of its trades had been sold.", open, StringComparison.Ordinal);
        Assert.Contains("So there is nothing to judge it by yet. A result needs 50 sold trades before it says much.", open, StringComparison.Ordinal);
        Assert.EndsWith("It still holds 1 trade, so these figures run to the close of 9 Nov 2026.", open, StringComparison.Ordinal);

        // Fifty sold trades are enough, and one is said as one.
        var fifty = Enumerable.Range(0, 50).Select(at => loss with { Stated = loss.Stated with { Trade = loss.Stated.Trade with { Ticker = $"L{at:00}" } } }).ToArray();

        Assert.DoesNotContain("too few to judge", OlderDrawn(AccountOf(version, -25_300m, 0m, fifty)), StringComparison.Ordinal);
        Assert.Contains("None of its 49 sold trades made money.", OlderDrawn(AccountOf(version, -24_794m, 0m, fifty[1..])), StringComparison.Ordinal);
        Assert.Contains("49 sold trades are too few to judge it by.", OlderDrawn(AccountOf(version, -24_794m, 0m, fifty[1..])), StringComparison.Ordinal);
        Assert.Contains("Its one sold trade lost money. It did the same as its fund", OlderDrawn(AccountOf(version, 0m, 0m, loss)), StringComparison.Ordinal);
        Assert.Contains("It was down $506 on the $100,000", OlderDrawn(AccountOf(version, -506m, 0m, loss)), StringComparison.Ordinal);
        Assert.Contains("It stood where it had started, at $100,000.", OlderDrawn(AccountOf(version, 0m, 0m, loss)), StringComparison.Ordinal);
    }

    // The short-term dip and the fixed 5 were replaced by nothing: each says why it was stopped near the top, and its story that nothing
    // took its place. A stopped test was never a version of its rule, so its page tells no story and is asked for none.
    [Fact]
    public void AVersionNothingReplacedSaysWhyItWasStoppedNearTheTopAndInItsStory()
    {
        var loss = SoldTrade("LOSS", "2026-10-22", 40m, "2026-11-09", 35m, 0m, byItsEnd: true);
        var stopped = new OlderVersion(DipRule.Name, "MID", 4, Day("2026-10-21"), Day("2026-11-06"), null) { Stopped = Day("2026-11-08"), ClosedAt = Day("2026-11-09"), Story = PlainStories.StopOf("dip-400") };
        var dip = OlderDrawn(AccountOf(stopped, -506m, 0m, loss));
        var five = OlderDrawn(AccountOf(stopped with { Strategy = OlderVersions.FixedFive, Number = 1, Story = PlainStories.StopOf(OlderVersions.FixedFive) }, -506m, 0m, loss));

        Assert.Contains("Why it was stopped You stopped it on 25 December 2026. That morning's results of its past trades had it far behind the fund: from 2019, $100,000 became $107,398, and $242,913 in the fund.", SpacedText(dip), StringComparison.Ordinal);
        Assert.Contains("Why it was stopped You stopped it because its trades were the same as the AI stock picker's own, and not because it lost money.", SpacedText(five), StringComparison.Ordinal);

        foreach (var page in new[] { dip, five })
        {
            Assert.True(page.IndexOf("data-why-stopped", StringComparison.Ordinal) is > 0 and var why && why < page.IndexOf("data-card=\"older-settings\"", StringComparison.Ordinal), "why it was stopped is not near the top");
            Assert.Contains($"data-scroll=\"{MarkRenderer.OlderStoryAt}\"", page, StringComparison.Ordinal);
            Assert.Contains("Nothing took its place.", StoryPart(page, "place"), StringComparison.Ordinal);
            Assert.Empty(SiteSweep.OlderAdds(page));
        }

        // The dip's test has no version in its place, so its table holds its own figure and the fund's alone.
        Assert.Contains("What $100,000 became This version The fund From 2019 $107,398 $242,913", StoryPart(dip, "test"), StringComparison.Ordinal);
        Assert.EndsWith("The AI stock picker itself goes on, on its own page.", StoryPart(five, "place"), StringComparison.Ordinal);

        // One that says nothing near its top is found, whatever its story says.
        Assert.Equal(["nothing took its place, and it does not say near its top why it was stopped"], SiteSweep.OlderAdds(dip.Replace(" data-why-stopped", string.Empty, StringComparison.Ordinal)));
    }

    // Each of the five parts taken out of a version's page in turn, or left with its heading alone, is the one thing the check of every
    // page finds; a version whose story is not written down lacks all five; and a stopped test's page is asked for none.
    [Fact]
    public void TheCheckOfEveryPageFindsAnOlderVersionLackingAnyPartOfItsStory()
    {
        var version = SecondOfDrift with { Story = StoryOfDrift };
        var loss = SoldTrade("LOSS", "2026-10-22", 40m, "2026-11-09", 35m, 0m, byItsEnd: true);
        var page = OlderDrawn(AccountOf(version, -506m, 1_000m, loss), versions: [version]);

        Assert.Empty(SiteSweep.OlderAdds(page));

        foreach (var (part, heading) in MarkRenderer.OlderStoryParts)
        {
            var whole = Regex.Match(page, $"<section class=\"ov-part\" data-story-part=\"{part}\">.*?</section>", RegexOptions.Singleline).Value;

            Assert.NotEmpty(whole);

            string[] lacks = [$"its full story has no part \"{heading}\""];

            Assert.Equal(lacks, SiteSweep.OlderAdds(page.Replace(whole, string.Empty, StringComparison.Ordinal)));
            Assert.Equal(lacks, SiteSweep.OlderAdds(page.Replace(whole, $"<section class=\"ov-part\" data-story-part=\"{part}\"><h3 class=\"pk-h\">{heading}</h3><p> </p></section>", StringComparison.Ordinal)));
        }

        Assert.Equal(StoryLacking, SiteSweep.OlderAdds(OlderDrawn(AccountOf(SecondOfDrift, -506m, 1_000m, loss), versions: [SecondOfDrift])));
        Assert.DoesNotContain("data-scroll", OlderDrawn(AccountOf(SecondOfDrift, -506m, 1_000m, loss), versions: [SecondOfDrift]), StringComparison.Ordinal);

        var test = WebUtility.HtmlDecode(Regex.Replace(page, "data-older=\"drift 2\"", "data-older=\"drift small-bounce-test\""));

        Assert.Empty(SiteSweep.OlderAdds(Regex.Replace(test, "<section class=\"ov-part\".*?</section>", string.Empty, RegexOptions.Singleline)));
    }

    // What the check finds of a version with no story written down, which every one made up for a test is unless it is given one.
    internal static IReadOnlyList<string> StoryLacking { get; } = [.. MarkRenderer.OlderStoryParts.Select(part => $"its full story has no part \"{part.Heading}\"")];

    // A version that went back to an earlier one's settings says so for itself, since it can be asked for at any time.
    [Fact]
    public void AVersionThatWentBackToAnEarlierOnesSettingsSaysSoInItsStory()
    {
        static RuleRevision Of(int number, int day, double floor) => new(number, new DateOnly(2027, 2, day), null, number, number, "the live rule", new Dictionary<string, double> { ["floor"] = floor });

        RuleRevision[] revisions = [Of(1, 1, 0.5), Of(2, 8, 0.6), Of(3, 15, 0.5), Of(4, 22, 0.7)];
        var back = PlainStories.Of("breakout", revisions[2], revisions)!;

        Assert.Equal(("You wanted the settings of revision 1 back. Nothing else is written down against it.", "You asked for it.", "It was meant to trade as revision 1 did."), (back.Wrong, back.Decided, back.Meant));
        Assert.Null(PlainStories.Of("breakout", revisions[3], revisions));
        PlainlySaid([back.Wrong, back.Decided, back.Meant, back.Test.Made]);
    }
}
