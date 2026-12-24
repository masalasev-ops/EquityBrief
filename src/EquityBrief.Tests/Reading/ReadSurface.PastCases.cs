using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The build's one word for a rule and for a stock the rule found on one day is put into the reader's words as a strategy for the
// first alone: the second is a past case or a pick on every page.
// see: The build's own words are put into the reader's words from one list as a page is sent
public partial class ReadSurface
{
    [Fact]
    public void NoLineTheSourceHoldsCallsAStockOnOneDayAStrategyOnceItIsPutIntoTheReadersWords()
    {
        // The worker's own help is printed to a console alone.
        var sources = Repository.SourceFiles()
            .Where(file => !file.Contains(Path.DirectorySeparatorChar + "EquityBrief.Tests" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && !file.EndsWith(Path.Combine("EquityBrief.Worker", "Program.cs"), StringComparison.Ordinal))
            .Select(file => (Name: Path.GetFileName(file), Text: SourceStatements.WithoutComments(File.ReadAllText(file))))
            .ToArray();

        var lines = sources
            .SelectMany(source => Regex.Matches(source.Text, "\"(?:[^\"\\\\\\n]|\\\\.)*\"").Select(found => (source.Name, Words: CodeWords.Read(Filled(found.Value)))))
            .ToArray();

        Assert.True(lines.Length > 40_000, $"only {lines.Length} lines were read");

        var wrong = lines.Where(line => line.Name != "CodeWords.cs" && SiteSweep.CaseAsStrategy(line.Words) is not null).Select(line => line.Name + ": " + line.Words).ToArray();

        Assert.True(wrong.Length == 0, wrong.Length + " lines: " + string.Join("\n", wrong));

        // A hole standing before the build's word is read as a figure no count of strategies comes to, so a line counting cases is
        // found by its count, and "the" before it says how many strategies there are. Every other hole is read as a small figure.
        static string Filled(string literal) =>
            Regex.Replace(Regex.Replace(literal[1..^1], @"(?<!\b[Tt]he )\{[^{}""]*\}(?= (?:[a-z]+ )?setup(?:s\b|\(s\)))", "1234"), @"\{[^{}""]*\}", "7").Replace("\\\"", "\"", StringComparison.Ordinal);
    }

    // A line a job writes counts as "setup(s)" the stocks a strategy found, each on one day, as the long ledger's own build did
    // on the Run page of 27 Nov.
    [Theory]
    [InlineData("596244 setup(s) of the long ledger on the S&P 500; 427 standing setup(s) whose prices stopped while open", "596244 past cases of the long ledger on the S&P 500; 427 standing past cases whose prices stopped while open")]
    [InlineData("1 setup(s): no row", "1 past case: no row")]
    [InlineData("114 long setup(s) on 3 stock(s)", "114 long-history cases on 3 stocks")]
    [InlineData("1 settled drift setup(s) of 12 settled setup(s)", "1 settled Strong earnings case of 12 settled cases")]
    [InlineData("60 sampled history setup(s) and 61 finished setup(s)", "60 sampled history cases and 61 finished cases")]
    [InlineData("31 of tonight's setup(s) read again", "31 of tonight's cases read again")]
    public void ALineThatCountsStocksAStrategyFoundCountsPastCases(string stored, string drawn) => Assert.Equal(drawn, PageWords.Said(stored));

    // The words the review read on the live pages, each found, and the words that name strategies themselves, each left alone.
    [Theory]
    [InlineData("The middle strategy made -$0.55 against the alternative")]
    [InlineData("Settled strategies")]
    [InlineData("56 strategies")]
    [InlineData("the strategies whose path and easy alternative have both ended")]
    [InlineData("the calendar year of the strategies' trading days")]
    [InlineData("of the strategies the night wrote, the share its list picked")]
    [InlineData("the trading day the strategy was read on")]
    [InlineData("the member, which opens the strategy's path below")]
    [InlineData("the results shuffled among the strategies of each night")]
    [InlineData("The split of each strategy's strategies by how bad its industry's news read")]
    [InlineData("Bounce in an uptrend, S&P 600, every strategy its loose steps pass")]
    [InlineData("The share of strategies that must reach their target")]
    [InlineData("1,234 strategies")]
    public void TheSweepReadsEachShapeOfAPickCalledAStrategy(string words) => Assert.NotNull(SiteSweep.CaseAsStrategy(words));

    [Theory]
    [InlineData("None of the 7 strategies found a pick tonight")]
    [InlineData("20 of 21 strategies answered")]
    [InlineData("21 strategies, 20 answered")]
    [InlineData("each strategy's result against its fund")]
    [InlineData("The middle past case made -$0.55 against the alternative")]
    [InlineData("56 past cases")]
    [InlineData("56% above their 200-day average; the strategies need 45%")]
    public void TheSweepLeavesAStrategyItselfAlone(string words) => Assert.Null(SiteSweep.CaseAsStrategy(words));

    // Each planted on a page of its own, in its text or in what the pointer reads on it, found there and nowhere else on any
    // page of the night, so the pages as drawn hold none.
    [Fact]
    public async Task TheSweepFindsAPickCalledAStrategyInAPagesTextAndInItsHoverAndOnNoPageAsDrawn()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            "/screens/ledger?universe=400" => body + "<p>The middle strategy made -$0.55 against the alternative</p>",
            "/screens/paper/orders?universe=400" => body + "<p>drift <span class=\"group-count\">56 strategies</span></p>",
            "/screens/paper/accounts?universe=600" => body + "<p title=\"the strategies whose path and easy alternative have both ended\">Settled</p>",
            _ => body,
        })));

        var named = sweep.Findings.Where(finding => finding.Words.Contains("is a past case or a pick", StringComparison.Ordinal)).ToArray();

        Assert.True(sweep.Pages.Count > 60, $"only {sweep.Pages.Count} pages were read");
        Assert.All(named, finding => Assert.Equal(SiteSweepResult.Names, finding.Kind));
        Assert.Equal(
            ["The middle strategy made", "56 strategies", "the strategies whose path"],
            [.. new[] { "ledger?universe=400", "paper/orders?universe=400", "paper/accounts?universe=600" }.Select(page => Regex.Match(named.Single(finding => finding.Page.Contains(page, StringComparison.Ordinal)).Words, "The middle strategy made|56 strategies|the strategies whose path").Value)]);
        Assert.Equal(3, named.Length);
    }

    // The three pages the review names, as they are sent: the Ledger's opened row, History's mood part and an idea read over
    // every past case its strategy's loosest steps pass.
    [Fact]
    public async Task TheLedgerTheNewsMoodAndAnIdeaSayPastCasesOnThePageAsItIsSent()
    {
        using var store = new TemporaryStore().Migrated();

        LedgerYearRow(store, "pullback", 2026, 40, 10, 8, 4, 30, "0.4", "0.1", "-1,-0.5,0,0.25,-0.55,1,1.5,2,3");
        LedgerSettledRow(store, "AAA", "2026-03-09", "target", "2026-03-16", 2.0, 1.5, "night");

        using var host = new Host(store.Root, asSent: true);
        using var client = host.CreateClient();

        var ledger = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/ledger?family=pullback&setup=AAA.2026-03-09"));

        Assert.Contains("The middle past case made <span class=\"loss\">-$0.55</span> against the alternative;", ledger, StringComparison.Ordinal);
        Assert.Contains("role=\"tooltip\">the past cases whose path and easy alternative have both ended</span>", ledger, StringComparison.Ordinal);
        Assert.Contains("role=\"tooltip\">the calendar year of the past cases' trading days</span>", ledger, StringComparison.Ordinal);
        Assert.Contains("The split of each strategy's past cases by how bad its industry's news read", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=mood")), StringComparison.Ordinal);

        Assert.Equal("Short-term dip, S&P 600, every past case its loose steps pass", PageWords.Said("Short dips in an uptrend, S&P 600, every setup its loose steps pass"));
        Assert.Equal("and the line buys every stock it keeps", PageWords.Said("and the line buys every setup it keeps"));
        Assert.Equal("20 of 21 strategies answered", PageWords.Said("20 of 21 setups answered"));
    }
}
