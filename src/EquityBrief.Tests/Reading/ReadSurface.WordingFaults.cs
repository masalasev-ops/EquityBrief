using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: the wording faults a check of every page found on 19 Dec 2026, each held as the page now says it, with the fault
// planted where a check of the sweep had passed it.
public partial class ReadSurface
{
    // The survivors' words stand in an element of their own after the variant's words, whose sentence ends at its edge.
    static string VariantRows(int rows, string words) =>
        "<section class=\"page\"><details class=\"score-variants\"><summary>Its variants</summary><div class=\"tbl-wrap\"><table class=\"score-table\"><tbody>"
        + string.Concat(Enumerable.Range(1, rows).Select(at => $"<tr><td><b>V{at}</b><span class=\"pb-co\">Sells after {at} days, where today's rule waits longer.</span><span class=\"pv-note\" data-note=\"survivors\">{words}</span></td></tr>"))
        + "</tbody></table></div></details></section>";

    [Fact]
    public void WhatEveryVariantsYearsReadIsSaidOnceOverTheTableWithTheSameWordsOnEachRowsHover()
    {
        var words = EquityBrief.Core.History.LongFirstYears.SurvivorsNote;
        var rows = VariantRows(8, words);

        // A sentence one element ends is not run into the next one's first word, so each row's is read as its own.
        Assert.Equal(8, PageSentences.Of(rows).Count(sentence => sentence.Text == words));
        Assert.Equal([(words, 8)], RepeatedSentences.Past(rows).Select(one => (one.Sentence, one.Times)));

        var page = Explained.Once(rows);

        Assert.Equal(1, Regex.Count(page, Regex.Escape(words)));
        Assert.True(page.IndexOf(words, StringComparison.Ordinal) < page.IndexOf("<table", StringComparison.Ordinal));
        Assert.Equal(8, Regex.Count(page, "<span class=\"pv-note\" data-note=\"survivors\"><span class=\"tipped\" tabindex=\"0\" data-explains aria-describedby=\"said-[0-9a-f]{10}\">Every year mostly survivors</span></span>"));
        Assert.Empty(RepeatedSentences.Past(page));

        // A point inside a figure and a company's own end no sentence at an element's edge.
        Assert.Equal(["Its stake in Acme Inc. Holdings rose."], PageSentences.Of("<p>Its stake in <b>Acme Inc.</b>Holdings rose.</p>").Select(sentence => sentence.Text));
        Assert.Equal(["It rose 1.5% today."], PageSentences.Of("<p>It rose 1.<b>5%</b> today.</p>").Select(sentence => sentence.Text));
    }

    // The label of a figure typed in names its unit by its sign, as every figure drawn does, and the check reads a label with no
    // figure before the unit.
    [Fact]
    public void TheAccountsFormNamesItsUnitByItsSignAndALabelWritingOneOutIsFound()
    {
        Assert.Contains("<label>Risk a trade, % <input", SinglePageApp.AccountForm(100_000m, 1m, 0.1m, 0.1m), StringComparison.Ordinal);

        string[] Found(string label) => [.. SiteSweep.WordsApart($"<form><label>{label} <input name=\"risk\"></label></form>").Where(one => one.Kind == SiteSweepResult.Prices).Select(one => one.Words)];

        Assert.Equal(["it draws \"Risk a trade, per cent\" beside a box, a unit written out"], Found("Risk a trade, per cent"));
        Assert.Equal(["it draws \"Account size in dollars:\" beside a box, a unit written out"], Found("Account size in dollars:"));
        Assert.Empty(Found("Risk a trade, %"));

        // A reading's definition and a filer's own words end on a unit and label no box.
        Assert.DoesNotContain(SiteSweep.WordsApart("<table><tr><td>that surprise in per cent</td><td>Export duty to be paid, percent</td></tr></table>"), one => one.Kind == SiteSweepResult.Prices);
    }

    // Lines of a plan's card the check had read run together with the words beside them, each past the limit on a page of ten
    // plans: an explanation is said once at the top, and a strategy's record stands on each card as a label.
    [Theory]
    [InlineData("Reports can move a stock past its stop in a day.", "What a report can do")]
    [InlineData("The buy price and stop were set partly from these same years, so this figure reads high.", "Why this figure reads high")]
    [InlineData("Bought at the next open, it is sold at the next open after a close above its 5-session average of closes or under its stop, or at the close of its 7th session where neither came.", "When it buys and sells")]
    [InlineData("Chosen at the reshuffle: a strong business at a price below its own usual one.", "Why it was chosen")]
    public void ALineEachPlansCardHeldIsSaidOnceAtTheTop(string words, string keeps)
    {
        var cards = "<section class=\"page\">" + string.Concat(Enumerable.Range(1, 4).Select(at => $"<details class=\"plan\"><summary>S{at}</summary><div class=\"plan-body\"><p><span>Beside it</span>. <span>{words}</span></p></div></details>")) + "</section>";
        var page = Explained.Once(cards);

        Assert.Equal([(words, 4)], RepeatedSentences.Past(cards).Select(one => (one.Sentence, one.Times)));
        Assert.Equal(1, Regex.Count(page, Regex.Escape(words)));
        Assert.Equal(5, Regex.Count(page, $">{Regex.Escape(keeps)}<"));
        Assert.Empty(RepeatedSentences.Past(page));
    }

    [Fact]
    public void AStrategysRecordStandsOnEachCardAsALabelAndOverEachStrategysPicks()
    {
        static string Cards(string words) => string.Concat(Enumerable.Range(1, 4).Select(_ => $"<div class=\"setup-record\"><span class=\"rec-h\">This strategy's record on the S&amp;P 400</span><span>{words}</span></div>"));

        var record = Cards("From 2023 to 2026, this account made 0.42 percentage points a month more than holding the index's stocks in equal amounts, about 5.0% a year.");

        Assert.Single(RepeatedSentences.Past(record));
        Assert.Equal(4, Regex.Count(Explained.Once(record), "about 5\\.0% a year</span>"));
        Assert.Empty(RepeatedSentences.Past(Explained.Once(record)));

        // The hard rule's sentence stands whole on each card, and in its other wording over each strategy's picks.
        foreach (var kept in new[] { Cards(MarkRenderer.HeaderRecordNote), Cards("The rule's record, not this stock's chance.") })
        {
            Assert.Empty(RepeatedSentences.Past(kept));
            Assert.Equal(kept, Explained.Once(kept));
        }
    }

    // What a pick's past cases were matched on is said in a reader's words: each reading with words here is one of the catalogue's,
    // none of them says a formula's, and one with none keeps the catalogue's definition.
    [Fact]
    public void TheReadingsPastCasesWereMatchedOnAreSaidInPlainWords()
    {
        Assert.Equal(26, ReadingWords.Plain.Count);
        Assert.All(ReadingWords.Plain, one =>
        {
            Assert.Contains(LedgerReadings.All, reading => reading.Column == one.Key);
            Assert.DoesNotMatch(@"\b(?:mean|logarithm|members?|session|252|less those at a 252|over the members)\b", one.Value);
        });
        Assert.Equal("how many stocks in the index were at a year's high, less those at a year's low; how much it gained or lost over 3 months", ReadingWords.Of(["highs_less_lows", "return_quarter"]));

        var kept = LedgerReadings.All.First(reading => !ReadingWords.Plain.ContainsKey(reading.Column));

        Assert.Equal(ReaderWords.Plain(kept.Definition), ReadingWords.Of([kept.Column]));
    }

    // Run opens on its board with the night folded inside it, so the page's own title stands above the board once, where the browser's
    // tab is read from; a page whose first drawing names none is found.
    [Fact]
    public async Task RunNamesItsTitleAboveItsBoardAndAPageNamingNoneIsFound()
    {
        using var store = await PaperIndexStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var run = await client.GetStringAsync("/screens/run?universe=400");
        const string Mast = "<div class=\"screen-mast\" data-title=\"Run: S&amp;P 400 mid cap\">";

        Assert.Equal(1, Regex.Count(run, "<div class=\"screen-mast\""));
        Assert.Contains(Mast, run, StringComparison.Ordinal);
        Assert.True(run.IndexOf(Mast, StringComparison.Ordinal) < run.IndexOf(MarkRenderer.StatusBoardId, StringComparison.Ordinal));

        Assert.Null(SiteSweep.Untitled(run));
        Assert.Equal("its browser tab reads EquityBrief alone, since the page as it opens names no title", SiteSweep.Untitled(run.Replace(Mast, "<div>", StringComparison.Ordinal)));
        Assert.NotNull(SiteSweep.Untitled(run.Replace("data-title=\"Run: S&amp;P 400 mid cap\"", "data-title=\"\"", StringComparison.Ordinal)));

        // The head is lifted whole, one holding others inside it, and a page with none is left as it stands.
        Assert.Equal(("<div class=\"screen-mast\"><div>a</div>b</div>", "<p>x</p><p>y</p>"), Cards.MastheadOf("<p>x</p><div class=\"screen-mast\"><div>a</div>b</div><p>y</p>"));
        Assert.Equal((string.Empty, "<p>x</p>"), Cards.MastheadOf("<p>x</p>"));
        Assert.Equal((string.Empty, "<div class=\"screen-mast\"><p>x</p>"), Cards.MastheadOf("<div class=\"screen-mast\"><p>x</p>"));
    }

    // Each of the picker's accounts by its one name, whichever words the page took it from: a version and not a revision, its number
    // and what it is kept for, and the first picker under its own.
    [Theory]
    [InlineData("Version 1 of the AI stock picker (paper only)", "Version 1, kept on paper to compare")]
    [InlineData("revision 1 of the AI stock picker (paper only) on the S&P 500", "version 1, kept on paper to compare, on the S&P 500")]
    [InlineData("Bought by version 12 of the AI stock picker", "Bought by version 12, kept on paper to compare")]
    [InlineData("the AI stock picker on the S&P 400, a fixed 5 under prompt p2 (paper only): buy", "the running version's fixed-5 variant, a test on paper, on the S&P 400: buy")]
    [InlineData("The AI stock picker on the S&P 600, its version under prompt p1 (paper only)", "An earlier version, replaced, on the S&P 600")]
    [InlineData("the trained partner on the S&P 400 (paper only)", "Statistics only, no AI, kept on paper to compare, on the S&P 400")]
    [InlineData("the AI stock picker on the S&P 400: buy", "the AI stock picker on the S&P 400: buy")]
    [InlineData("Version 1, all 1,500 stocks", "The first picker, all 1,500 stocks")]
    [InlineData("The AI stock picker, version 2, running since 23 Nov", "The AI stock picker, version 2, running since 23 Nov")]
    [InlineData("Version 2's fixed-5 variant, a test on paper", "Version 2's fixed-5 variant, a test on paper")]
    [InlineData("Skips stocks it holds, a test on paper", "Skips stocks it holds, a test on paper")]
    public void EachOfThePickersAccountsIsDrawnByItsOneName(string written, string drawn) =>
        Assert.Equal(drawn, PageWords.Said(written));

    // The reader's word for a rule's version is a revision, and the picker's stay versions.
    [Theory]
    [InlineData("The AI stock picker, version 2, running since 23 Nov", "The AI stock picker, version 2, running since 23 Nov")]
    [InlineData("Version 2's fixed-5 variant, a test on paper", "Version 2's fixed-5 variant, a test on paper")]
    [InlineData("the AI stock picker's versions", "the AI stock picker's versions")]
    [InlineData("Version 1, kept on paper to compare", "Version 1, kept on paper to compare")]
    [InlineData("Version 1, replaced by version 2", "Version 1, replaced by version 2")]
    [InlineData("the version that skips stocks it holds, a test on paper", "the version that skips stocks it holds, a test on paper")]
    [InlineData("The version that reads how past cases ended, a test on paper", "The version that reads how past cases ended, a test on paper")]
    [InlineData("Version 3 of this rule", "Revision 3 of this rule")]
    [InlineData("the rule's versions", "the rule's revisions")]
    public void ThePickersVersionsAreNeverPutIntoTheWordForARulesRevisions(string written, string read) =>
        Assert.Equal((read, read), (WebUtility.HtmlDecode(ReaderText.Page(written)), WebUtility.HtmlDecode(ReaderText.Revisions(written))));

    // A version's account is named off one function whatever page names it.
    [Fact]
    public void AVersionsAccountIsNamedByOneFunction() =>
        Assert.Equal(("Version 3, kept on paper to compare", "Version 3, kept on paper to compare"), (PickerNames.OnPaper("S&P 500", 3), SinglePageApp.PaperVersionName(3, "S&P 500")));
}
