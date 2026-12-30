using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quarters;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: what a check of every stored night's pages found past the page's own limits. The Sunday sweep opens the newest
// nights alone, so an older night's words are held here, each as its page drew it beside what it reads as now.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
// see: A fact many cards state alike stays on each card as a label without its full stop
// see: The sweep holds every page to readable wording, each check with a stated limit
public partial class ReadSurface
{
    // An explanation each card of a night gave is said once at the top, and each card keeps the few words naming it.
    [Theory]
    [InlineData("It sells at the close of a day that closes under its stop, or at its take profit: the nearest price above the buy where it turned down before, or a multiple of the risk above the buy, each set from its buy as its index's own test chose. Otherwise it is kept while it qualifies, checked at each monthly reshuffle, next on 1 Dec.", 2, "When it sells")]
    [InlineData("Bought at the next open, inside its price range.", 1, "When it buys")]
    [InlineData("No price is set in advance: it sells when a new filing drops its score below 7 in every 9 of the checks that apply, or after 126 trading days.", 1, "When it sells")]
    [InlineData("It has not been tested yet, so its picks count toward nothing; its trades are on Paper trading.", 1, "Not tested yet")]
    [InlineData("Unlike the S&P 500's rules, a stock is read only at $5 or more and trading at least $10,000,000 a day over 50 trading days, and only where its net income over its last 4 quarters sums above zero.", 1, "How this index's rules differ")]
    public void AnExplanationAnOlderNightsCardsGaveIsSaidOnceAtTheTop(string says, int sentences, string keeps)
    {
        var cards = ListOf(4, WebUtility.HtmlEncode(says));
        var page = Explained.Once(cards);

        Assert.Equal(Enumerable.Repeat(4, sentences), RepeatedSentences.Past(cards).Select(one => one.Times));
        Assert.Equal(1, Regex.Count(WebUtility.HtmlDecode(page), Regex.Escape(says)));
        Assert.Equal(4, CardsOf(page).Count(card => WebUtility.HtmlDecode(card).Contains($">{keeps}<", StringComparison.Ordinal)));
        Assert.Empty(RepeatedSentences.Past(page));
    }

    // What each card says of its own stock, its own trade or its own step stays on it, every word, as a label.
    [Theory]
    [InlineData("Its sales are still slowing too.")]
    [InlineData("Has 8 of 9 apply, but its sales are still slowing.")]
    [InlineData("Has 8 of 9 apply, but its sales growth could not be read.")]
    [InlineData("It falls short of the bar.")]
    [InlineData("Needs at least 8 in every 9 of the checks that apply, here 7 of its 7; one check short, missing a higher return on assets.")]
    [InlineData("It no longer shows less long-term debt against its assets.")]
    [InlineData("Its cash from operations over the last four quarters turned positive.")]
    [InlineData("Its profit over the last four quarters turned positive.")]
    [InlineData("It now brings in more cash than it reports as profit.")]
    [InlineData("Return on assets rose from 4.1% to 6.2%.")]
    [InlineData("Its long-term debt fell against its assets.")]
    [InlineData("Current assets cover more of current liabilities.")]
    [InlineData("It issued no new shares beyond the scorecard's allowance.")]
    [InlineData("Gross margin widened from 31% to 33%.")]
    [InlineData("Sales rose against its assets.")]
    [InlineData("Too few of its checks could be read for a score.")]
    [InlineData("Its new filing lifted it over the bar.")]
    [InlineData("Chosen on 2 Nov; it holds one trade a stock.")]
    [InlineData("It holds one trade a stock.")]
    [InlineData("Chosen because its newest filing passes at least 7 in every 9 of the checks that apply to the company: 7 of 9 apply, up from 5.")]
    [InlineData("Reported in its last few trading days: the report of 22 Oct 2026 reacted on 22 Oct 2026, 1 trading day before tonight.")]
    [InlineData("Its filing of 4 Nov confirmed the release of 4 Nov.")]
    [InlineData("Its strategy's record is above.")]
    [InlineData("The Breakout rule has 0 of the 300 finished trades its record needs.")]
    [InlineData("No price level above tonight's close to sell at: it is near its highs for the past year, so it holds for 60 trading days unless the stop sells it first.")]
    [InlineData("Over 2019 to 2026, picks like this were up about 0.6% on average by then, and 36% of them were up.")]
    [InlineData("The give-up price rises as the stock climbs, so a winner can keep running.")]
    [InlineData("Since then: Cancelled: its revision was replaced on 16 Nov.")]
    [InlineData("It labelled no name at all, which moves 0 names off the live rule's label.")]
    [InlineData("A section stored from this would be empty.")]
    [InlineData("A member's bar that cannot be read is refused rather than skipped, because a member with no bar tonight would read as a shorter history.")]
    [InlineData("A window measuring a rule that moved says nothing about either version: close it and open a new one.")]
    [InlineData("the step 'The day's prices' failed: the bulk file carries 1 current member row the reader refused.")]
    [InlineData("It trades again on 16 Dec 2013 after 251 sessions the calendar reads with no row, from 17 Dec 2012: a bankruptcy emergence or a relisting.")]
    public void AStateAnOlderNightsCardsGaveReadsAsALabelOnEachOfThem(string says)
    {
        var cards = ListOf(5, WebUtility.HtmlEncode(says));
        var page = Explained.Once(cards);

        Assert.NotEmpty(RepeatedSentences.Past(cards));
        Assert.Equal(5, CardsOf(page).Count(card => WebUtility.HtmlDecode(card).EndsWith(says.TrimEnd('.') + "</p></article>", StringComparison.Ordinal)));
        Assert.DoesNotContain("class=\"explained\"", page, StringComparison.Ordinal);
        Assert.Empty(RepeatedSentences.Past(page));
    }

    // A stock's page of a night opens on its company, the strategy that picked it, the index and its business in one sentence, which
    // for a long name parts before the index: nothing it said is lost, and the longest name fits beside every strategy's.
    [Fact]
    public void AStocksOpeningSentenceForALongNameIsPartedBeforeItsIndex()
    {
        const string Opening = "Broadridge Financial Solutions is a pick of Bounce in an uptrend on the S&P 500 tonight: a steady business, in an uptrend.";

        Assert.Equal(
            "<h2>Broadridge Financial Solutions is a pick of Bounce in an uptrend</h2><span class=\"head-more\">On the S&amp;P 500 tonight: a steady business, in an uptrend.</span>",
            Headings.Parted($"<h2>{WebUtility.HtmlEncode(Opening)}</h2>"));

        // A sentence whose end or colon stands inside the limit is parted there, as it was.
        Assert.Equal(
            "<h2>Mastec is a pick of Breakout on the S&amp;P 400 tonight</h2><span class=\"head-more\">A steady business, in a trend not yet classified and not read again.</span>",
            Headings.Parted("<h2>Mastec is a pick of Breakout on the S&amp;P 400 tonight: a steady business, in a trend not yet classified and not read again.</h2>"));

        // Every strategy that picks a stock for the page's opening, less the one whose name holds a comma, which parts there; and a
        // heading as long as the limit is parted at the limit, the words joining its two parts counted in neither.
        Assert.Equal(
            $"<h2>{new string('a', 80)}</h2><span class=\"head-more\">On the S&amp;P 500</span>",
            Headings.Parted($"<h2>{new string('a', 80)} on the S&amp;P 500</h2>"));
        Assert.Equal(
            $"<h2>{new string('a', 81)} on the S&amp;P 500</h2>",
            Headings.Parted($"<h2>{new string('a', 81)} on the S&amp;P 500</h2>"));
        Assert.All(StrategyNames.All.Where(one => !one.Name.Contains(',', StringComparison.Ordinal)), one =>
        {
            foreach (var index in Universes.Offered)
            {
                var opens = $"Expeditors International of Washington is a pick of {one.Name} on the {index.Name} tonight: a business its quarters do not yet read, in a trend not yet classified.";
                var page = Headings.Parted($"<h2>{WebUtility.HtmlEncode(opens)}</h2>");

                Assert.Empty(Headings.Past(page).Pages);
                Assert.Equal(opens, WebUtility.HtmlDecode(Regex.Replace(page.Replace("</h2><span class=\"head-more\">On the", " on the", StringComparison.Ordinal), "<[^>]+>", string.Empty)));
            }
        });
    }

    // A long search's line keeps its chance of luck by its letter at four places, and Run says it in odds beside those it needs.
    [Fact]
    public void ALongSearchsLineSaysItsChanceOfLuckInOdds()
    {
        const string Line = "long-search: the dip on the S&P 500 from 2009, 4 search(es) over 4 test year(s): ";

        Assert.EndsWith("the chance it is luck about 1 in 2, needs about 1 in 240", MarkRenderer.PlainDetail(Line + "adjusted p 0.5401"), StringComparison.Ordinal);
        Assert.Contains("the chance it is luck about 1 in 500, needs about 1 in 240, ", MarkRenderer.PlainDetail(Line + "adjusted p 0.0020, 412 trades"), StringComparison.Ordinal);
        Assert.EndsWith("the chance it is luck more than 1 in 2, needs about 1 in 240", MarkRenderer.PlainDetail(Line + "adjusted p 1.0000"), StringComparison.Ordinal);
        Assert.EndsWith("the chance it is luck not measured, needs about 1 in 240", MarkRenderer.PlainDetail(Line + "adjusted p none"), StringComparison.Ordinal);

        // Four places hide what lies under half of the last of them, so a chance they round to nought is said as no rarer than that.
        Assert.EndsWith("the chance it is luck about 1 in 20,000, needs about 1 in 240", MarkRenderer.PlainDetail(Line + "adjusted p 0.0000"), StringComparison.Ordinal);
        Assert.DoesNotContain(SiteSweep.WordsApart($"<p>{WebUtility.HtmlEncode(MarkRenderer.PlainDetail(Line + "adjusted p 0.5401"))}</p>"), one => one.Kind == SiteSweepResult.Chances);
        Assert.Contains(SiteSweep.WordsApart("<p>adjusted p 0.5401</p>"), one => one.Kind == SiteSweepResult.Chances);
    }

    // What the run log wrote after a reason's own full stop is said with one, and a reason trailing off keeps its three.
    [Fact]
    public void ARunsStoredReasonEndsOnOneFullStop()
    {
        Assert.Equal("the step 'The day's prices' failed: a session that could not have traded. A bar is refused.", MarkRenderer.PlainDetail("step 'fetch' failed: a session that could not have traded.. A bar is refused."));
        Assert.Equal("it waits... and goes on", MarkRenderer.PlainDetail("it waits... and goes on"));
    }

    // History's parts are pages of their own that no other page links, so the sweep opens each from History's opening, and the
    // stocks' charts its findings link are left to the pages that draw them: a fault planted in one is found there. Their tables
    // hold a row a finding and a row a year, which are records and no repeat.
    // see: The sweep of every page opens each of History's parts and none of the charts their findings link
    [Fact]
    public async Task TheSweepOpensHistorysPartsAndTheirTablesOfRecordsAreNoRepeat()
    {
        var found = string.Join(", ", Enumerable.Range(1, 8).Select(at => string.Create(CultureInfo.InvariantCulture, $"('J{at:000}', '20{at:00}-10-10', 'jump', 'unexplained', '2005 to 2009', 'it jumped over the open and never came back', 'data-check-long-1')")));
        var years = string.Join(", ", Enumerable.Range(2005, 8).Select(year => string.Create(CultureInfo.InvariantCulture, $"('GSPC', 'pullback', {year}, 'as ruled', 40, 30, 12, 0.12, 0.10, 1, 0.11, '2026-09-30', 'r')")));
        var quarters = string.Join(", ", Enumerable.Range(2004, 8).Select(year => string.Create(CultureInfo.InvariantCulture, $"('MID', '{year}-12-31', 'a{year}', 'N-Q', 1, '100', 'long-members-1')")));
        var holdings = string.Join(", ", Enumerable.Range(2004, 8).Select(year => string.Create(CultureInfo.InvariantCulture, $"('MID', '{year}-12-31', 0, 'Gamma Co.', 'Things', '10', '100', 'GAMA', 'price', '[\"GAMA\"]', 'long-members-1')")));

        using var store = SweptNight(night => night.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES "
            + "('data-check-long-1', 'data-check-long', '2026-09-30T05:29:04Z', '2026-09-30T05:30:04Z', 'ok', 8, 0, 0, '0', '8 stock(s) read');"
            + $"INSERT INTO data_check (ticker, session_date, class, kind, era, says, run_id) VALUES {found};"
            + $"INSERT INTO long_reading (index_code, family, year, reading, setups, settled, targets, edge_mean, edge_after_cost_mean, crossing, edge_after_cost_without, read_through, run_id) VALUES {years};"
            + $"INSERT INTO long_snapshot (index_code, period, accession, form, holdings, value_usd, run_id) VALUES {quarters};"
            + $"INSERT INTO long_holding (index_code, period, holding, name, industry, shares, value_usd, ticker, matched_by, stood_between, run_id) VALUES {holdings};"));

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route == "/screens/history?part=check" ? body + "<p>It closed at 48.25</p>" : body)));
        var parts = sweep.Pages.Where(page => page.Address.StartsWith(SinglePageApp.HistoryRoute + "?part=", StringComparison.Ordinal)).ToArray();

        Assert.All(SinglePageApp.HistoryPages, part => Assert.Contains(parts, page => page.Address == SinglePageApp.HistoryRoute + "?part=" + part.Part && page.Status == 200));
        Assert.Equal(
            [(SiteSweepResult.Prices, "it draws \"It closed at 48.25\", which every other page says as \"It closed at $48.25\"")],
            sweep.Findings.Where(finding => finding.Page.Contains(SinglePageApp.HistoryRoute + "?part=", StringComparison.Ordinal)).Select(finding => (finding.Kind, finding.Words)).ToArray());
        Assert.Contains("href=\"#/chart/J001\"", parts.Single(page => page.Address.EndsWith("?part=check", StringComparison.Ordinal)).Html, StringComparison.Ordinal);
        Assert.DoesNotContain(sweep.Pages, page => page.Address.StartsWith("#/chart/J00", StringComparison.Ordinal));

        // Each of the three draws five rows or more alike, so what keeps them from being a finding is the mark on its table: eight
        // findings of one kind, the seven of eight years that name no crisis, and the five of eight years to 2008.
        foreach (var (part, table, alike) in new[] { ("check", RepeatedRows.DataFindings, 8), ("families", RepeatedRows.Years, 7), ("members", RepeatedRows.MembersByYear, 5) })
        {
            var page = parts.Single(one => one.Address == SinglePageApp.HistoryRoute + "?part=" + part).Html;

            Assert.Contains(RepeatedRows.Records(table), page, StringComparison.Ordinal);
            Assert.Equal([alike], RepeatedRows.Past(page.Replace(RepeatedRows.Records(table), string.Empty, StringComparison.Ordinal)).Select(one => one.Rows));
        }
    }
}
