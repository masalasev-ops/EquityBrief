using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: a rule's page draws each year of its monthly test and of its long and recent records as a bar from a middle line,
// its side, its colour, its sign and its length its stored figure's, and the years each test behind it read on one line; its
// account's verdict says what it means; and the account form is a page's card the menu opens by its own name.
// see: A rule's years are bars with their sign and colour, and the years each test behind it read stand on one line
public partial class ReadSurface
{
    // Five constructed years a rule was judged over, one level at the places it is drawn to, one read nothing and the last so far:
    // each year's figure as stored, worked by hand into the figure drawn, a swing rule's per $1 risked with its dollar sign and a
    // book's in points with none, and the bar's half-width share of the widest, 0.40.
    static readonly (int Year, bool Complete, double? Edge, int Trades, string Dollars, string Points, double Share)[] JudgedYears =
    [
        (2022, true, 0.40, 1204, "+$0.40", "+0.40", 1),
        (2023, true, -0.10, 90, "-$0.10", "-0.10", 0.25),
        (2024, true, 0.004, 75, "$0.00", "0.00", 0),
        (2025, true, null, 0, "-", "-", 0),
        (2026, false, 0.05, 31, "+$0.05", "+0.05", 0.125),
    ];

    static PaperAccountView JudgedHead(string family, bool book) =>
        new("list-" + family, family, PaperAccountView.Live, "Live", "words", RuleVerdict.WithinLuck, null, book ? LoopPointsUnit : "risks",
            [.. JudgedYears.Where(year => year.Edge is not null).Select(year => new PaperYearView(year.Year, year.Complete, year.Trades, 1, year.Trades, 0))],
            null, 0, 0, null, new DateOnly(2026, 11, 16), Better: 2, Counted: 4,
            Boxes: [.. JudgedYears.Select(year => new PaperYear(year.Year, year.Complete, year.Edge is not { } edge ? "none" : edge > 0 ? PaperAccount.Better : PaperAccount.Worse, book ? year.Edge / 100 : year.Edge, year.Trades))]);

    const string LoopPointsUnit = "points";

    static PaperPageView JudgedPage(PaperAccountView head, VerdictSumsView? sums = null, PaperLongVerdict? own = null) =>
        new PaperPageView([head], [], [], [], new PaperNotBought([]), [], null) { Sums = sums, Long = own is null ? [] : [own] };

    // Every row of one table of years: its year's words, what it counts, its bar's class, its left edge and its length, and its figure.
    static IReadOnlyList<(string Year, string Counted, string Bar, double From, double Long, string Figure)> YearRows(string html, string marks)
    {
        var table = Assert.Single(Regex.Matches(html, $"<table class=\"list-table sums-tbl year-bars\"[^>]*{marks}[^>]*>.*?</table>", RegexOptions.Singleline).Select(match => match.Value));

        return
        [
            .. Regex.Matches(table, "<tr data-year.*?</tr>", RegexOptions.Singleline).Select(row =>
            {
                var cells = Regex.Matches(row.Value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline).Select(cell => cell.Groups[1].Value).ToArray();
                var bar = Regex.Match(cells[2], "<rect class=\"([a-z-]+)\" x=\"([0-9.]+)\" y=\"1\" width=\"([0-9.]+)\"");

                double Of(int at) => bar.Success ? double.Parse(bar.Groups[at].Value, CultureInfo.InvariantCulture) : 0;

                return (cells[0], cells[1], bar.Groups[1].Value, Of(2), Of(3), Regex.Replace(cells[3], "<[^>]+>", string.Empty));
            }),
        ];
    }

    static void YearsAreTheirBars(IReadOnlyList<(string Year, string Counted, string Bar, double From, double Long, string Figure)> rows, bool book)
    {
        Assert.Equal(JudgedYears.Length, rows.Count);

        foreach (var (year, row) in JudgedYears.Zip(rows))
        {
            Assert.Equal(year.Year.ToString(CultureInfo.InvariantCulture) + (year.Complete ? string.Empty : ", so far"), row.Year);
            Assert.Equal(year.Edge is null ? "none" : book ? year.Points : year.Dollars, row.Figure);
            Assert.Equal(year.Share == 0 ? string.Empty : year.Edge > 0 ? "yb-up" : "yb-down", row.Bar);
            Assert.Equal(100 * year.Share, row.Long, 2);
            Assert.Equal(year.Share == 0 ? 0 : year.Edge > 0 ? 100 : 100 - (100 * year.Share), row.From, 2);
        }
    }

    [Theory]
    [InlineData("pullback", false)]
    [InlineData("quality", true)]
    public void EachYearOfTheMonthlyTestIsABarWhoseSideLengthAndFigureAreItsStoredYears(string family, bool book)
    {
        var head = JudgedHead(family, book);
        var html = WebUtility.HtmlDecode(new MarkRenderer().HowItHasDone(JudgedPage(head), head, new PaperLink("500")));
        var rows = YearRows(html, "data-test-years");

        YearsAreTheirBars(rows, book);
        Assert.Equal(["1,204", "90", "75", "-", "31"], rows.Select(row => row.Counted));

        // Each row keeps the stored year's own figure and word, and the years better are counted as the test counted them.
        Assert.All(JudgedYears, year => Assert.Contains($"<tr data-year=\"{year.Year}\" data-word=\"", html, StringComparison.Ordinal));
        Assert.Contains($" data-edge=\"{(book ? 0.40 / 100 : 0.40).ToString("R", CultureInfo.InvariantCulture)}\"", html, StringComparison.Ordinal);
        Assert.Contains("Better in 2 of 4 complete years.", html, StringComparison.Ordinal);

        // No cell says better or worse in place of the sign.
        Assert.DoesNotContain(">Better<", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Worse<", html, StringComparison.Ordinal);
    }

    // The widest bar is the year furthest from level whichever side it stands on.
    [Fact]
    public void AYearWorseByMoreThanAnyWasBetterIsTheWidestBar()
    {
        var head = JudgedHead("pullback", false) with { Boxes = [new PaperYear(2024, true, PaperAccount.Better, 0.10, 50), new PaperYear(2025, true, PaperAccount.Worse, -0.40, 60)] };
        var rows = YearRows(WebUtility.HtmlDecode(new MarkRenderer().HowItHasDone(JudgedPage(head), head, new PaperLink("500"))), "data-test-years");

        Assert.Equal([("yb-up", 100, 25), ("yb-down", 0, 100)], rows.Select(row => (row.Bar, row.From, row.Long)));
    }

    [Theory]
    [InlineData("long", "pullback", false)]
    [InlineData("recent", "pullback", false)]
    [InlineData("long", "quality", true)]
    [InlineData("recent", "quality", true)]
    public void EachYearOfALongOrARecentRecordIsABarAtItsStoredFigure(string half, string family, bool book)
    {
        var head = JudgedHead(family, book);
        var sums = new VerdictSumsView("verdict-sums-20261205T140000Z", new DateOnly(2026, 12, 5), new Dictionary<string, VerdictFamilyView>(StringComparer.Ordinal)
        {
            [family] = new(
                [new VerdictAccountView(half, "walked", null, new DateOnly(2019, 1, 2), new DateOnly(2026, 12, 4), 8, -0.3568, 5, 0, 413, 0.31, 0.277, new DateOnly(2020, 1, 17), new DateOnly(2020, 3, 16), new DateOnly(2020, 3, 23), 1, "SPY", 0.72, 0.33, 20, 1.1, 0, 0.1, 5, 0, 0.1, 0.1, null, 5, 0.5)],
                [.. JudgedYears.Select(year => new VerdictYearView(half, year.Year, year.Trades, year.Edge, year.Edge is not { } edge ? null : edge > 0 ? "better" : "worse", year.Complete))],
                [],
                []),
        });

        var html = WebUtility.HtmlDecode(MarkRenderer.YearsCard(JudgedPage(head, sums), head));
        var rows = YearRows(html, $"data-years data-family=\"{family}\" data-half=\"{half}\"");

        YearsAreTheirBars(rows, book);
        Assert.Equal(JudgedYears.Select(year => year.Trades.ToString(CultureInfo.InvariantCulture)), rows.Select(row => row.Counted));
        Assert.DoesNotContain("Better or worse", html, StringComparison.Ordinal);
        Assert.Contains("Better in 2 of 4 complete years.", html, StringComparison.Ordinal);
    }

    // The years each test read, a line a test on one scale, from the same years the rule's sentence stated: a swing rule's
    // settings, its take-profit's, its monthly test's and the long history's where it was walked; a book's stop and take-profit
    // before 2019; and a rule no test has judged, which says so.
    [Fact]
    public void TheYearsEachTestBehindARuleReadStandOnOneLineAtTheirOwnPlaces()
    {
        static (string Name, int From, int Through, double Left, double Wide, string Years)[] Spans(string html) =>
        [
            .. Regex.Matches(html, "<div class=\"yt-row\" data-span=\"([^\"]+)\" data-span-from=\"(\\d+)\" data-span-through=\"(\\d+)\">.*?left:([0-9.]+)%;width:([0-9.]+)%.*?<span class=\"yt-years\">([^<]+)</span>")
                .Select(row => (row.Groups[1].Value, int.Parse(row.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(row.Groups[3].Value, CultureInfo.InvariantCulture), double.Parse(row.Groups[4].Value, CultureInfo.InvariantCulture), double.Parse(row.Groups[5].Value, CultureInfo.InvariantCulture), row.Groups[6].Value)),
        ];

        var own = new PaperLongVerdict("pullback", PaperAccountView.Live, true, 0.01, 10, 12, 900, null, 2007, 500, 12, 400, 10, false);
        var head = JudgedHead("pullback", false);
        var drawn = WebUtility.HtmlDecode(new MarkRenderer().HowItHasDone(JudgedPage(head, own: own), head, new PaperLink("500")));
        var spans = Spans(drawn);

        Assert.Equal(
            [("Settings chosen", 2019, 2026, "2019 to 2026"), ("Take-profit chosen", 2005, 2018, "2005 to 2018"), ("Monthly test", 2022, 2026, "2022 to 2026"), ("Long history", 2007, 2026, "from 2007")],
            spans.Select(span => (span.Name, span.From, span.Through, span.Years)));

        // The 22 years from 2005 to 2026 across the whole width, each line its own share of it.
        foreach (var span in spans)
        {
            Assert.Equal(100.0 * (span.From - 2005) / 22, span.Left, 1);
            Assert.Equal(100.0 * (span.Through - span.From + 1) / 22, span.Wide, 1);
        }

        Assert.Contains($"aria-label=\"{MarkRenderer.ChosenOn("pullback", [2022, 2026], own)}\"", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("data-not-judged", drawn, StringComparison.Ordinal);

        var book = JudgedHead("quality", true);

        Assert.Equal(
            [("Settings chosen", "2019 to 2026"), ("Stop and take-profit chosen", "before 2019"), ("Monthly test", "2022 to 2026")],
            Spans(WebUtility.HtmlDecode(new MarkRenderer().HowItHasDone(JudgedPage(book), book, new PaperLink("500")))).Select(span => (span.Name, span.Years)));

        var untested = head with { Boxes = [], Years = [], Verdict = RuleVerdict.NotTested };
        var none = WebUtility.HtmlDecode(new MarkRenderer().HowItHasDone(JudgedPage(untested), untested, new PaperLink("500")));

        Assert.Equal([("Settings chosen", "from 2019"), ("Take-profit chosen", "2005 to 2018")], Spans(none).Select(span => (span.Name, span.Years)));
        Assert.Contains("<p class=\"sh-line\" data-not-judged>No monthly test has judged it yet.</p>", none, StringComparison.Ordinal);
    }

    // The monthly test's verdict says what it means on Accounts, in its column's heading and beside each rule's own, and a rule whose
    // settings were chosen on the years tested is not told it failed.
    [Fact]
    public void TheMonthlyTestsVerdictSaysWhatItMeansWhereItIsDrawn()
    {
        var page = SoldPage() with { Accounts = [JudgedHead("pullback", false), JudgedHead("breakout", false) with { Verdict = RuleVerdict.Chosen }, JudgedHead("drift", false) with { Verdict = RuleVerdict.Passed }] };
        var drawn = WebUtility.HtmlDecode(MarkRenderer.StatementSummary(page, new PaperLink("500")));

        Assert.Matches("<th class=\"tipped\" tabindex=\"0\" data-heading=\"Its monthly test\">.*?Within luck: it did better, but a rule picking at random could have done as well\\.", drawn);
        Assert.Contains($"data-verdict=\"{RuleVerdict.WithinLuck}\" title=\"Within luck: over its test years it did better than the easy alternative, but not by more than a rule picking at random could have.\"", drawn, StringComparison.Ordinal);
        Assert.Contains("title=\"Passed: over its test years it beat the easy alternative by more than luck alone would.\"", drawn, StringComparison.Ordinal);
        Assert.Contains("title=\"Its settings were chosen on these years, so they cannot judge it; its own trades will.\" tabindex=\"0\">chosen on these years</span>", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("It failed one of the test's checks", drawn, StringComparison.Ordinal);
    }

    // The form is a card of its own on Accounts under the words the menu names it by, its menu entry opening Accounts at that card
    // and every field it saves by where it was; the account's own card links to it.
    // see: The account settings live in a file of their own under the data root and in nothing the store or the logs hold
    [Fact]
    public async Task TheAccountFormOpensFromTheMenuAtItsOwnCardAndSavesAsItDid()
    {
        Assert.Contains($"<a href=\"{SinglePageApp.PaperSizeRoute}\" data-view=\"paper-size\">Account size and risk</a>", new SinglePageApp().Shell("EquityBrief"), StringComparison.Ordinal);

        using var store = await PaperIndexStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Region() => WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper/accounts?universe=400"));

        static string Field(string region, string name) => Regex.Match(region, $"<input name=\"{name}\"[^>]* value=\"([^\"]*)\"").Groups[1].Value;

        var before = await Region();
        var card = before[before.IndexOf($"data-card=\"{SinglePageApp.PaperSizeAt}\"", StringComparison.Ordinal)..];

        Assert.Single(Regex.Matches(before, "<form class=\"account-control\""));
        Assert.Contains($"<form class=\"account-control\" method=\"post\" action=\"{SinglePageApp.AccountPostRoute}\">", card, StringComparison.Ordinal);
        Assert.Contains("<h2>Account size and risk</h2>", card, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"paper-change\"><a href=\"{SinglePageApp.PaperSizeRoute}&universe=400\">Change the account</a></p>", before, StringComparison.Ordinal);
        Assert.True(before.IndexOf("<form class=\"account-control\"", StringComparison.Ordinal) > before.IndexOf("data-statement-summary", StringComparison.Ordinal));
        Assert.Equal(("10000", "1"), (Field(card, "size"), Field(card, "risk")));

        // Saved, the three stand in the form and the account's own line names them.
        Assert.True((await CardPress(client, SinglePageApp.AccountPostRoute, [("size", "54321"), ("risk", "0.75"), ("cap", "0.15")])).Status is HttpStatusCode.OK or HttpStatusCode.Redirect or HttpStatusCode.SeeOther);

        var after = await Region();

        Assert.Equal(("54321", "0.75", "0.15"), (Field(after, "size"), Field(after, "risk"), Field(after, "cap")));
        Assert.Contains("Account <b>$54,321</b>", after, StringComparison.Ordinal);
    }
}
