using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// No page draws a word the build uses of its own parts: each row of the list worked by hand from a sentence a page or a
// writer says it in, the words that only look like one left alone, what someone else wrote left as they wrote it, and the sweep's
// check shown to find each word where it is planted.
// see: The build's own words are put into the reader's words from one list as a page is sent
public partial class ReadSurface
{
    [Theory]
    // A setup is a strategy where it names the rule and a past case where the sentence counts or compares examples of it.
    [InlineData("The setup that picked it", "The strategy that picked it")]
    [InlineData("How past setups like this one ended", "How past cases like this one ended")]
    [InlineData("41 setups ended at the target", "41 cases ended at the target")]
    [InlineData("Each family's newest run", "Each strategy's newest run")]
    // What is followed day by day.
    [InlineData("This change is not walked", "This change is not followed")]
    // The checks a pick and an idea pass.
    [InlineData("The swing filter reads the trend first", "The price checks read the trend first")]
    [InlineData("The tester has not run this month", "The four checks have not run this month")]
    [InlineData("Not in the grammar yet", "Not from the list of changes the system can try yet")]
    // The step of the price checks that asks for a dip, stored under the word a strategy was once called by.
    [InlineData("setup", "dip check")]
    // An account, and a reading's place among others.
    [InlineData("This book holds 10 stocks", "This account holds 10 stocks")]
    [InlineData("one holding a stock, kept in a book of its own", "one holding a stock, kept in an account of its own")]
    [InlineData("the stated book chosen, and the trades and the books of a rule", "the stated account chosen, and the trades and the accounts of a rule")]
    [InlineData("the book steps read a book's line", "the account steps read an account's line")]
    [InlineData("its book value per share", "its book value per share")]
    [InlineData("0.41, the 20th hundredth of those it learned on", "0.41, higher than 20% of those it learned from")]
    [InlineData("over 1,204 member-sessions", "over 1,204 stock-days")]
    [InlineData("It has to beat the within-night null's 95th percentile", "It has to beat what shuffling the same nights' picks reached 1 time in 20")]
    // The models that write.
    [InlineData("Written by the paid lane, and labelled by the local lane", "Written by the paid model, and labelled by the local model")]
    // A word counted.
    [InlineData("1 finding(s), 2 finding(s) and 1,204 session(s)", "1 finding, 2 findings and 1,204 sessions")]
    [InlineData("3 stock(s) and 1 company(ies)", "3 stocks and 1 company")]
    // Codes: an index, a stock's earlier listing, a filing's own file, a run by its id and the one word an order's ending is kept as.
    [InlineData("against GSPC, MID and SML", "against S&P 500, S&P 400 and S&P 600")]
    [InlineData("AAN_old left the index", "AAN, an earlier listing left the index")]
    [InlineData("read from R45.htm", "read from the filing's tables")]
    // A web address is a document's own, read whole.
    [InlineData("from https://www.sec.gov/Archives/edgar/data/78003/R45.htm and R45.htm", "from https://www.sec.gov/Archives/edgar/data/78003/R45.htm and the filing's tables")]
    [InlineData("the pull history-pull-20261025T101500Z", "collected on 25 Oct 2026")]
    // A run's id as the store keeps it, its seconds with their fraction.
    [InlineData(
        "The typical earnings move: 2.4% either way, read through the history pulled before the stored year from the pull history-pull-20261025T141335.4585061Z.",
        "The typical earnings move: 2.4% either way, read through the history pulled before the stored year, collected on 25 Oct 2026.")]
    [InlineData("Not bought by 11 Dec: limit", "Not bought by 11 Dec: the price never came down to the order's")]
    // How much of a stock trades, which a reader is told on no scale of logarithms.
    [InlineData(
        "the base-10 logarithm of the mean of close times volume over the 21 sessions to the session",
        "the dollars traded in it a day, averaged over the 21 trading days to the day and read on a scale where each step is ten times the one before")]
    // A build stage a stored line quotes, as the rule pages draw them from the register: an entry's heading by the words after its
    // number, and a stage inside a sentence by what it changed; a figure at the same place is no stage.
    [InlineData(
        "From: the entry \"23.10 - the second restart: the parts tabled for phase 24\"",
        "From: the entry \"the second restart: the parts tabled for phase 24\"")]
    [InlineData(
        "From: the entry \"21.4 - the one move of the pins: the exit menu's two new exits\"",
        "From: the entry \"the one move of the pins: the exit menu's two new exits\"")]
    [InlineData(
        "and the nine are registered again at 21.4 with the eight unchanged revisions keeping their records",
        "and the nine are registered again at the one move of the pins with the eight unchanged revisions keeping their records")]
    [InlineData(
        "registered again, on the evidence: 23.10: the second restart's table, the operator's rulings",
        "registered again, on the evidence: the second restart's table, the operator's rulings")]
    [InlineData(
        "from one to the next, on the evidence: 17.13 to 17.15: the evaluator reads an approval's stored setting",
        "from one to the next, on the evidence: the evaluator reads an approval's stored setting")]
    [InlineData("on the evidence: 23.10 of its cost", "on the evidence: 23.10 of its cost")]
    [InlineData("the operator's ruling of 20 Oct 2026 on 20.11's answers: retired", "the operator's ruling of 20 Oct 2026 on the answers: retired")]
    [InlineData("the ladder moved with 23.10's second restart, merged 15 Nov 2026", "the ladder moved with the second restart, merged 15 Nov 2026")]
    [InlineData("the rules' two accounts of 17.11 stand beside its freeze", "the rules' two accounts stand beside its freeze")]
    [InlineData("the rules' two books of 17.11 stand beside its freeze", "the rules' two accounts stand beside its freeze")]
    [InlineData("the six market-off variants of 19.1 are retired", "the six market-off variants are retired")]
    [InlineData("the version moved with the 16.3 correction of 2026-11-03, the reports alone", "the version moved with the correction of 2026-11-03, the reports alone")]
    [InlineData("the version moved with 21.21 of 2026-11-03, the words moved out", "the version moved on 2026-11-03, the words moved out")]
    [InlineData("the version moved with 21.21 of 3 Nov 2026, the words moved out", "the version moved on 3 Nov 2026, the words moved out")]
    [InlineData("on the evidence: 14.6 correction: the rebalance waits for a night", "on the evidence: the correction: the rebalance waits for a night")]
    [InlineData("on the evidence: 15.5 and 14.6 corrections of 18 Oct 2026: a night run again", "on the evidence: the corrections of 18 Oct 2026: a night run again")]
    [InlineData("on the evidence: 21.4 on the operator's ruling of 30 Oct 2026: the version", "on the evidence: the operator's ruling of 30 Oct 2026: the version")]
    [InlineData("on the evidence: 24.37's pin move: the rules' own words", "on the evidence: the pin move: the rules' own words")]
    [InlineData("the version moved with 24.37's pin move, the words moved out", "the version moved with the pin move, the words moved out")]
    [InlineData("a payout of 19.1 with 21.21 of it kept","a payout of 19.1 with 21.21 of it kept")]
    [InlineData("its price at 21.4 and its stop at 20.1", "its price at 21.4 and its stop at 20.1")]
    // What only looks like one: a company's name, a price limit and a word that holds one.
    [InlineData("Family Dollar Stores", "Family Dollar Stores")]
    [InlineData("a limit of 10% a stock", "a limit of 10% a stock")]
    [InlineData("The walkway opened", "The walkway opened")]
    [InlineData("3 passed the trend and strength step, 2 the setup, 1 the signal to buy", "3 passed the trend and strength step, 2 the pattern it looks for, 1 the signal to buy")]
    public void AWordOfTheBuildsIsDrawnInTheReadersWords(string stored, string reads)
    {
        AWordOfTheBuildReads(stored, reads);
    }

    // Every evidence line a remedy ever gave the store, in the sentence the run log keeps it in, comes out of the step every page is
    // sent through with no stage's number in it.
    [Fact]
    public void NoRemedysEvidenceIsDrawnWithAStagesNumber()
    {
        var given = Directory.EnumerateFiles(Path.Combine(Repository.Root, "tools", "remedies"), "*.txt")
            .Order(StringComparer.Ordinal)
            .SelectMany(file => File.ReadLines(file).Where(line => !line.StartsWith('#')))
            .Select(line => (Of: line.StartsWith("version ", StringComparison.Ordinal) ? "with nothing replacing it, on: " : "registered as a variant, on the evidence: ", Given: EvidenceGiven().Match(line)))
            .Where(line => line.Given.Success)
            .Select(line => line.Of + line.Given.Groups["words"].Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        Assert.True(given.Count(line => AStagesNumber().IsMatch(line)) >= 40, $"{given.Length} evidence lines read, {given.Count(line => AStagesNumber().IsMatch(line))} naming a stage");
        Assert.DoesNotContain(given.Select(line => PageWords.Sent("<p>" + System.Net.WebUtility.HtmlEncode(line) + "</p>")), sent => AStagesNumber().IsMatch(sent));
    }

    [System.Text.RegularExpressions.GeneratedRegex("--evidence \"(?<words>[^\"]+)\"")]
    private static partial System.Text.RegularExpressions.Regex EvidenceGiven();

    [System.Text.RegularExpressions.GeneratedRegex(@"(?<![\d.,$-])(?:1\d|2\d)\.\d{1,2}[a-z]?(?![\d.%])")]
    private static partial System.Text.RegularExpressions.Regex AStagesNumber();

    // A line quoting an entry or a decision by its name, as the register stores it, comes out of the step every page is sent through
    // with no stage in it.
    [Fact]
    public void AQuotedStageIsSentAsWhatItChanged()
    {
        const string Stored = "<p class=\"why\"><span>From: the entry &quot;23.10 - the second restart: each rule taking profit in the shape its test chose&quot;</span></p>"
            + "<p class=\"why\"><span>From: the decision &quot;the nine are registered again at 21.4 with the eight unchanged revisions keeping their records&quot;</span></p>";

        var sent = PageWords.Sent(Stored);

        Assert.Contains("From: the entry &quot;the second restart: each rule taking profit", sent, StringComparison.Ordinal);
        Assert.Contains("registered again at the one move of the pins with", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("23.10", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("21.4", sent, StringComparison.Ordinal);
    }

    static void AWordOfTheBuildReads(string stored, string reads)
    {
        Assert.Equal(reads, CodeWords.Read(stored));
        Assert.Equal(reads, CodeWords.Read(reads));
        Assert.Null(CodeWords.Left(reads));

        // What a page sends reads the same when its words are put again: the strategies' names find nothing in it to put.
        Assert.Equal(reads, EquityBrief.Core.Paper.StrategyNames.Read(reads));
    }

    // A company's, a model's and a script's own words stand.
    [Fact]
    public void AWordSomeoneElseWroteStandsAndIsNoFinding()
    {
        const string Page =
            "<p data-as-filed>The family of products, walked through by the tester</p>"
            + "<section class=\"written-section\"><p>Its new product family grew</p></section>"
            + "<p class=\"lead-line\" data-written=\"model\">A family business with a book of orders</p>"
            + "<script>var family = 'setup';</script>";

        Assert.Equal(Page, PageWords.Sent(Page));
        Assert.Empty(SiteSweep.WordsApart(Page));
    }

    [Fact]
    public async Task TheSweepFindsAWordOfTheBuildsWhereAPageDrawsIt()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            "/screens/paper/orders?universe=400" => body + "<p>The swing filter reads it</p>",
            "/screens/paper/accounts?universe=600" => body + "<p>2 finding(s)</p>",
            _ => body,
        })));

        Assert.Equal(
            [
                ("Paper trading's accounts (#/paper/accounts?universe=600)", "it draws \"2 finding(s)\", which every other page says as \"2 findings\""),
                ("Paper trading's orders (#/paper/orders?universe=400)", "it draws \"The swing filter reads it\", which every other page says as \"The price checks read it\""),
            ],
            sweep.Findings.Where(finding => finding.Kind == SiteSweepResult.Words).Select(finding => (finding.Page, finding.Words)).Order().ToArray());
    }
}
