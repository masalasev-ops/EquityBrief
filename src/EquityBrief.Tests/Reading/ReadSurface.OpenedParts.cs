using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.History;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Microsoft.AspNetCore.Hosting;

using Xunit;

namespace EquityBrief.Tests.Reading;

// What a reader opens is sent when they open it: the page as it opens leaves its closed parts out, each asked for by its own
// address, and every part put back makes the page as it was drawn whole.
// see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
public partial class ReadSurface
{
    // A page as the surface the operator uses answers it, from the drawing it keeps, with what asks for one of its parts.
    static async Task<(string Whole, string Opens, string PutBack, int Asked)> OpenedAsync(TemporaryStore store, IClock clock, string route)
    {
        string whole;

        using (var composed = new Host(store.Root, clock, asSent: true))
        using (var client = composed.CreateClient())
        {
            whole = await client.GetStringAsync(route);
        }

        // A second later, since a surface starting writes a row of the run log named by the second.
        using var factory = new Host(store.Root, FixedClock.At(clock.UtcNow.AddSeconds(1), SessionZones.UnitedStates), asSent: true);
        using var served = factory.WithWebHostBuilder(builder => builder.UseSetting("EquityBrief:Pages:WarmOnStart", "true"));
        using var asks = served.CreateClient();

        var opens = Regex.Replace(await asks.GetStringAsync(route), "^<p class=\"page-earlier.*?</p>", string.Empty);
        var asked = 0;
        var putBack = await OpenedParts.WholeAsync(opens, async from =>
        {
            asked++;

            return await asks.GetStringAsync(from);
        });

        return (whole, opens, putBack, asked);
    }

    static int PartsLeftOut(string page) => Regex.Matches(page, " " + OpenedParts.From + "=\"").Count;

    static readonly IClock OpenedAt = FixedClock.At(new DateTimeOffset(2026, 10, 6, 14, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

    [Theory]
    [InlineData("/screens/tonight/2026-10-02?universe=400")]
    [InlineData("/screens/ledger")]
    [InlineData("/screens/ledger?family=pullback")]
    [InlineData("/screens/run?universe=400")]
    [InlineData("/screens/chart/M1?universe=400")]
    [InlineData("/screens/chart/M1?universe=400&tab=value")]
    public async Task EveryPartOfAPageOpensOnWhatThePageDrewWhole(string route)
    {
        using var store = SweptNight(store =>
        {
            LedgerYearRow(store, "pullback", 2026, 40, 10, 8, 4, 30, "0.4", "0.1", "-1,-0.5,0,0.25,0.5,1,1.5,2,3");
            LedgerYearRow(store, "heavyweight", 2026, 30, 6, 30, 6, 12, "0.12", "0.03", "-0.1,-0.05,0,0.02,0.04,0.06,0.1,0.2,0.3");
        });

        var (whole, opens, putBack, asked) = await OpenedAsync(store, OpenedAt, route);

        Assert.True(asked > 0, "no part of it is left out");
        Assert.True(opens.Length < whole.Length);

        // The strategy the Ledger's address names stands open in the page, and the others are the parts of it.
        if (route.StartsWith("/screens/ledger", StringComparison.Ordinal))
        {
            Assert.Equal(route == "/screens/ledger", opens.Contains(OpenedParts.Key + "=family-pullback\"", StringComparison.Ordinal));
        }

        Assert.DoesNotContain(OpenedParts.Mark + "=\"", whole, StringComparison.Ordinal);
        Assert.Equal(whole, OpenedParts.Unmarked(putBack));
    }

    // Each night of the picker's but the one the address opens is a part of its own, and the night asked for stands in the page.
    [Fact]
    public async Task ANightOfThePickersIsSentWhenItIsOpenedAndTheNightAskedForStandsInThePage()
    {
        using var store = AcrossStore(ownNights: true);

        // A second night of the running version's, so the first stands closed beneath it.
        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES "
            + "('pick-24-500', '2026-11-24', 'v', 1, 20261124, 'picked', '2026-11-25T00:00:00Z', '2026-11-25T00:10:00Z', 503, 1, 2, 0, '', 'GSPC', 'running');");
        store.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields, in_quarter) VALUES "
            + $"('2026-11-24', 1, 'pick-24-500', 'GSPC', 'NXT', '1 week', '{EquityBrief.Core.Judge.JudgeMenu.Whole}', 'A reason.', '100', 2.0, '98', '104', NULL, NULL, 1);");
        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('NXT', '2026-11-24', '100', '100', '100', '100', 1000, 'eod', '2026-11-24T22:00:00Z');");
        store.Execute("INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('NXT', '2026-11-24', 'atr14', 2.0, 14);");

        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 25, 14, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        var (whole, opens, putBack, asked) = await OpenedAsync(store, clock, "/screens/judge-nights?universe=500");

        Assert.True(asked > 0, "no night is left out");
        Assert.Equal(whole, OpenedParts.Unmarked(putBack));

        var night = Regex.Match(opens, OpenedParts.From + "=\"[^\"]*" + OpenedParts.Key + "=night-([^\"&]+)\"").Groups[1].Value;
        var (_, named, _, _) = await OpenedAsync(store, FixedClock.At(clock.UtcNow.AddMinutes(1), SessionZones.UnitedStates), "/screens/judge-nights?universe=500&account=record&night=" + night);

        Assert.Equal("2026-11-23", night);
        Assert.Contains(OpenedParts.Key + "=night-2026-11-24\"", named, StringComparison.Ordinal);
        Assert.DoesNotContain(OpenedParts.Key + "=night-2026-11-23\"", named, StringComparison.Ordinal);
    }

    // A part asked for after the store has moved on is the one the page was sent with, so the page and what opens in it are one
    // reading of the store; a page the surface holds no drawing of is drawn for the part.
    [Fact]
    public async Task APartAskedForAfterTheStoreMovedIsTheOneItsPageWasSentWith()
    {
        using var store = SweptNight();
        using var factory = new Host(store.Root, OpenedAt, asSent: true);
        using var served = factory.WithWebHostBuilder(builder => builder.UseSetting("EquityBrief:Pages:WarmOnStart", "true"));
        using var client = served.CreateClient();

        var page = await client.GetStringAsync("/screens/chart/M1?universe=400");
        var from = WebUtility.HtmlDecode(Regex.Match(page, OpenedParts.From + "=\"([^\"]*tab-business[^\"]*)\"").Groups[1].Value);
        var before = await client.GetStringAsync(from);

        store.Execute("UPDATE membership SET name = 'Renamed since' WHERE index_code = 'MID';");
        File.SetLastWriteTimeUtc(store.DatabaseFile, File.GetLastWriteTimeUtc(store.DatabaseFile).AddSeconds(5));

        var after = await client.GetStringAsync(from);
        var fresh = await client.GetStringAsync(from.Replace("/M1", "/M2", StringComparison.Ordinal));

        Assert.Equal(before, after);
        Assert.DoesNotContain("Renamed since", after, StringComparison.Ordinal);
        Assert.Contains("Renamed since", fresh, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/screens/chart/M1?universe=400&opens=nothing")).StatusCode);
    }

    const string TwoFolds = "<a href=\"#deep\">Go</a><div data-sent=\"a\"><p>First</p><div data-sent=\"b\"><i id=\"deep\" data-key=\"=&quot;x\">Deep</i></div></div><section data-sent=\"c d\">Third <section>inner</section></section><p>Last</p>";

    [Fact]
    public async Task APartInsideAPartIsLeftOutOfItInItsTurnAndAPlaceInsideIsFound()
    {
        var opens = OpenedParts.AsItOpens(TwoFolds, "/screens/x", "?universe=400&opens=a");

        Assert.Equal(
            "<a href=\"#deep\">Go</a><div data-sent=\"a\" data-sent-holds=\"deep\" data-sent-from=\"/screens/x?universe=400&amp;opens=a\"></div><section data-sent=\"c d\" data-sent-from=\"/screens/x?universe=400&amp;opens=c%20d\"></section><p>Last</p>",
            opens);
        Assert.Equal("<p>First</p><div data-sent=\"b\" data-sent-from=\"/screens/x?opens=b\"></div>", OpenedParts.Of(TwoFolds, "a", "/screens/x", null));
        Assert.Equal("<i id=\"deep\" data-key=\"=&quot;x\">Deep</i>", OpenedParts.Of(TwoFolds, "b", "/screens/x", null));
        Assert.Equal("Third <section>inner</section>", OpenedParts.Of(TwoFolds, "c d", "/screens/x", null));
        Assert.Null(OpenedParts.Of(TwoFolds, "e", "/screens/x", null));
        Assert.Equal(TwoFolds, await OpenedParts.WholeAsync(opens, from => Task.FromResult(OpenedParts.Of(TwoFolds, Uri.UnescapeDataString(from.Split("opens=")[1]), "/screens/x", "?universe=400")!)));

        // A page holding no part leaves as it is.
        Assert.Equal("<p>Plain</p>", OpenedParts.AsItOpens("<p>Plain</p>", "/screens/x", null));
    }

    [Fact]
    public void ThePartHoldingTheRowAnAddressNamesStandsInThePageAndThePartsInsideItAreStillLeftOut()
    {
        const string page = "<div data-sent=\"one\"><p data-row=\"A|B &amp; C\">Named</p><div data-sent=\"in\">Inside</div></div><div data-sent=\"two\"><p data-row=\"D\">Other</p></div>";

        Assert.Equal(
            "<div data-sent=\"one\"><p data-row=\"A|B &amp; C\">Named</p><div data-sent=\"in\" data-sent-from=\"/screens/x?trade=A%7CB+%26+C&amp;opens=in\"></div></div><div data-sent=\"two\" data-sent-from=\"/screens/x?trade=A%7CB+%26+C&amp;opens=two\"></div>",
            OpenedParts.AsItOpens(page, "/screens/x", "?trade=A%7CB+%26+C"));
    }

    [Fact]
    public void APageIsPastItsLimitByItsBytesOrByItsWordsAndNotAtIt()
    {
        static string Of(int bytes) => "<b>" + new string('x', bytes - 7) + "</b>";
        static string Saying(int words) => "<p>" + string.Join(" ", Enumerable.Repeat("w", words)) + "</p><script>not a word of it</script>";

        Assert.Empty(OpenedParts.Past(Of(600 * 1024)));
        Assert.Equal(["it opens at 601 KB, past 600"], OpenedParts.Past(Of(601 * 1024)));
        Assert.Single(OpenedParts.Past(Of((600 * 1024) + 1)));
        Assert.Empty(OpenedParts.Past(Saying(20_000)));
        Assert.Equal(["it opens with 20,001 words, past 20,000"], OpenedParts.Past(Saying(20_001)));
    }

    // A wrong figure inside a fold, a fold that does not open and a page past its size, each planted in what the surface answers
    // and found where it was planted.
    [Fact]
    public async Task TheSweepOpensEveryPartAndFindsWhatIsWrongInsideItAndAPageTooBig()
    {
        using var store = SweptNight();
        string? wrong = null, shut = null, itself = null;

        var sweep = await SweepAsync(store, (route, status, body) =>
        {
            var opened = route.Contains(OpenedParts.Key + "=", StringComparison.Ordinal);

            if (opened && route.StartsWith("/screens/tonight/2026-10-02?universe=400", StringComparison.Ordinal) && (wrong ?? route) == route)
            {
                wrong = route;
                body += "<span data-count-of=\"inside\" data-count=\"3\">3 inside</span><p data-none-of=\"inside\">None.</p>"
                    // Big enough to take the page past its size once opened, which is the reader's choice and no finding.
                    + "<!--" + new string('x', 620 * 1024) + "-->";
            }

            if (opened && route.StartsWith("/screens/chart/M1", StringComparison.Ordinal) && (shut ?? route) == route)
            {
                shut = route;

                return Task.FromResult((404, string.Empty));
            }

            if (opened && route.StartsWith("/screens/run", StringComparison.Ordinal) && (itself ?? route) == route)
            {
                itself = route;
                body += $"<div data-sent=\"more\" data-sent-from=\"{WebUtility.HtmlEncode(route)}\"></div>";
            }

            return Task.FromResult((status, route == "/screens/watch" ? body + "<!--" + new string('x', 620 * 1024) + "-->" : body));
        }, served: true);

        // A part holding a part of its own name opens on itself, and is said rather than asked for again.
        var asked = 0;
        var endless = await OpenedParts.WholeAsync(OpenedParts.AsItOpens("<p data-sent=\"a\">In</p>", "/x", null), _ =>
        {
            asked++;

            return Task.FromResult("<p data-sent=\"a\" data-sent-from=\"/x?opens=a\"></p>");
        });

        Assert.Equal(["a part of it opens on itself: /x?opens=a"], OpenedParts.Endless(endless));
        Assert.Equal(1, asked);
        Assert.NotNull(itself);
        Assert.NotNull(wrong);
        Assert.NotNull(shut);

        var found = sweep.Findings.Where(finding => !OfItsTime(finding)).ToArray();

        Assert.Contains(found, finding => finding is { Kind: SiteSweepResult.Counts, Words: "\"3 inside\" counts 3 over a line saying there are none" });
        Assert.Contains(found, finding => finding.Kind == SiteSweepResult.Links && finding.Words == "a part of it answers 404 when it is opened: " + shut);
        Assert.Contains(found, finding => finding.Kind == SiteSweepResult.Links && finding.Words == "a part of it opens on itself: " + itself);
        Assert.Equal(["Watch list (#/watch)"], found.Where(finding => finding.Kind == SiteSweepResult.Weight).Select(finding => finding.Page).Distinct());
    }

    // A stock's newest twenty stories stand in the page and the rest behind a fold, each once and in order.
    [Theory]
    [InlineData(20, false)]
    [InlineData(21, true)]
    public void AStocksOlderNewsStandsBehindAFold(int stories, bool folded)
    {
        NewsRow Row(int at) => new("a" + at, "Story number " + at, "wire.example", "2026-10-09", "https://example.invalid/" + at, NewsRow.Unlabelled, null, null, null, null, null, "all unlabelled");

        var region = new MarkRenderer().NewsRegion(new NewsView("CVX", new DateOnly(2026, 10, 9), [.. Enumerable.Range(1, stories).Select(Row)], stories, 0, 0, 0, 0, stories, null, null, null, null));
        var fold = region.IndexOf("<details class=\"news-older\"", StringComparison.Ordinal);

        Assert.Equal(Enumerable.Range(1, stories), Regex.Matches(region, "Story number ([0-9]+)<").Select(found => int.Parse(found.Groups[1].Value, CultureInfo.InvariantCulture)));
        Assert.Equal(folded, fold >= 0);

        if (folded)
        {
            Assert.True(region.IndexOf("Story number 20<", StringComparison.Ordinal) < fold);
            Assert.True(region.IndexOf("Story number 21<", StringComparison.Ordinal) > fold);
            Assert.Equal(1, PartsLeftOut(OpenedParts.AsItOpens(region, "/screens/chart/CVX", null)));
        }
    }

    // A stock's page whose graphs ask Yahoo by themselves holds its chart's tab whichever tab is open, and its candles are sent
    // when that tab is pressed; opened on its chart, they stand in the page; and where Yahoo has answered today the chart's tab is
    // one part, its candles with it.
    [Theory]
    [InlineData("chart", false, false)]
    [InlineData("value", false, true)]
    [InlineData("plans", false, true)]
    [InlineData("value", true, true)]
    public async Task AStocksCandlesAreSentWhenItsChartIsPressedWhereThePageOpensOnAnotherTab(string tab, bool answered, bool later)
    {
        using var store = SweptNight(store => store.Execute(answered
            ? "INSERT INTO analyst_view (ticker, asked_at, answered_at, currency, target_low, target_mean, target_median, target_high, analysts, recommendation, months, actions) VALUES "
                + "('M1', '2026-10-06T13:00:00Z', '2026-10-06T13:00:04Z', 'USD', '40', '50', '50', '60', 5, 'hold', '[]', '[]');"
            : "SELECT 1;"));

        var (whole, opens, putBack, _) = await OpenedAsync(store, OpenedAt, "/screens/chart/M1?universe=400&tab=" + tab);

        Assert.Contains(answered ? "data-ask=\"no\"" : "data-ask=\"yes\"", whole, StringComparison.Ordinal);
        Assert.Contains("id=\"candles\"", whole, StringComparison.Ordinal);
        Assert.Equal(later && !answered, opens.Contains(OpenedParts.Key + "=candles\"", StringComparison.Ordinal));
        Assert.Equal(answered, opens.Contains(OpenedParts.Key + "=tab-chart\"", StringComparison.Ordinal));
        Assert.Equal(later && !answered, putBack.Contains(OpenedParts.Mark + "=\"candles\"", StringComparison.Ordinal));
        Assert.Equal(!later, opens.Contains(" id=\"candles\"", StringComparison.Ordinal));
    }

    // The table's first fifty rows are sent with it and each fifty after them in a body of its own.
    [Theory]
    [InlineData(50, 50)]
    [InlineData(51, 50, 1)]
    [InlineData(120, 50, 50, 20)]
    public void TheUniversesRowsPastTheFirstFiftyAreSentFiftyAtATime(int rows, params int[] runs)
    {
        static UniverseCell Cell(int at) => new("T" + at.ToString("000", CultureInfo.InvariantCulture), "Energy", 10m, "uptrend", null, null, null, null, null);

        var table = new MarkRenderer().UniverseTable([.. Enumerable.Range(1, rows).Select(Cell)]);
        var opens = OpenedParts.AsItOpens(table, "/screens/universe", "?rows=all");

        Assert.Equal(rows, Regex.Matches(table, "<tr data-ticker=").Count);
        Assert.Equal(runs[0], Regex.Matches(opens, "<tr data-ticker=").Count);
        Assert.Equal(runs.Length - 1, PartsLeftOut(opens));
        Assert.Equal(runs[1..], Enumerable.Range(1, runs.Length - 1).Select(run => Regex.Matches(OpenedParts.Of(table, "rows-" + ((50 * run) + 1), "/screens/universe", null)!, "<tr data-ticker=").Count));
        Assert.Equal(Regex.Count(table, "<tbody"), Regex.Count(table, "</tbody>"));
        Assert.EndsWith("</table></div>", table, StringComparison.Ordinal);
    }

    // A strategy's page leaves the insides of its searches out until they are unfolded.
    [Fact]
    public async Task AStrategysSearchesInFullAreSentWhenTheyAreUnfolded()
    {
        using var store = CheckUpStore();

        var (whole, opens, putBack, _) = await OpenedAsync(store, OpenedAt, "/screens/loop?universe=400&strategy=pullback");

        Assert.Contains("class=\"loop-row\"", whole, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"loop-row\"", opens, StringComparison.Ordinal);
        Assert.Contains("data-workings=\"searches\"", opens, StringComparison.Ordinal);
        Assert.Contains(OpenedParts.Key + "=searches\"", opens, StringComparison.Ordinal);
        Assert.Equal(whole, OpenedParts.Unmarked(putBack));
    }

    // Twenty-five sessions a page, each page after the first a part sent when it is turned to, its proposed marks held beside it.
    [Fact]
    public void MarkingDrawsTwentyFiveSessionsAPageAndHoldsTheMarksProposedOnTheOthers()
    {
        static MarkingRow Row(int at) => new(MarkingRow.Jump, "T" + at.ToString("00", CultureInfo.InvariantCulture), new DateOnly(2015, 3, 2), null, null, new MarkEvidence([], null, []), MarkProposals.Kinds[0], "proposed so", at == 60 ? MarkProposals.Kinds[1] : null);

        var page = new SinglePageApp().MarkingRegion(new MarkingView([.. Enumerable.Range(1, 60).Select(Row)], [.. Enumerable.Range(61, 25).Select(Row)], []));
        var opens = OpenedParts.AsItOpens(page, "/screens/marking", null);

        Assert.Equal(2, PartsLeftOut(opens));
        Assert.Contains("data-mk-pager=\"jumps\" data-mk-rows=\"60\"", opens, StringComparison.Ordinal);
        Assert.DoesNotContain("data-mk-pager=\"ends\"", opens, StringComparison.Ordinal);
        Assert.Equal(25, Regex.Matches(opens, "<tr data-mark=\"T(?:[0-5][0-9]|60)\\|").Count);
        Assert.Equal(25, Regex.Matches(OpenedParts.Of(page, "jumps-2", "/screens/marking", null)!, "<tr data-mark=").Count);
        Assert.Equal(10, Regex.Matches(OpenedParts.Of(page, "jumps-3", "/screens/marking", null)!, "<tr data-mark=").Count);

        // Every session of the pages left out is held with the mark proposed for it, and one marked already is not.
        Assert.Equal(
            Enumerable.Range(26, 34).Select(at => (string.Create(CultureInfo.InvariantCulture, $"m|T{at:00}|2015-03-02"), MarkProposals.Kinds[0])),
            Regex.Matches(opens, "<input type=\"hidden\" disabled name=\"([^\"]+)\" value=\"([^\"]+)\">").Select(held => (held.Groups[1].Value, held.Groups[2].Value)));
    }
}
