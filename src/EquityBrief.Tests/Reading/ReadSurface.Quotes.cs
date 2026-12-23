using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Quotes;

namespace EquityBrief.Tests.Reading;

// read-surface, 18.1: the masthead draws the delayed quote the quote job stored for the session the page is opened in,
// with its own time, its change on the previous close and that it is delayed, marked live; once the session closes, the
// session's last quote marked closed until the bars hold the session's close, and the last stored close marked closed
// after; a press asking for a quote is refused without the page's own header and outside the session and writes
// nothing inside the interval of the name's newest ask; the newest quote is read back with the tiles and each band's
// distance at its price; the headline carries no figure; the contents' written and filed entries carry their days for
// the page's script to mark new; and the Run page states the session's quotes against the cap.
// see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap
// see: The masthead marks its price LIVE while the session is open and CLOSED outside it, the session's last quote standing until the bars hold its close
public partial class ReadSurface
{
    // The rows 18.1 adds that this check reaches: the range bar among the marks, the name page's eight parts, the
    // headline's two of them standing from 18.1 once 18.4 read it as its parts, the Run page's quote runs and the interval
    // between two asks.
    internal static string[] NamePageRows =>
    [
        CheckReach.Key("15.5 The mark vocabulary", "Range bar"),
        CheckReach.Key("15.9 Name", "Masthead"),
        CheckReach.Key("15.9 Name", "The quote while the page is open"),
        CheckReach.Key("15.9 Name", "Headline, one sentence beneath the masthead carrying no figure but a digit in the company's own name"),
        CheckReach.Key("15.9 Name", "Headline, where none is accepted written by code"),
        CheckReach.Key("15.9 Name", "Tiles"),
        CheckReach.Key("15.9 Name", "How the rules read it"),
        CheckReach.Key("15.9 Name", "The decision card"),
        CheckReach.Key("15.9 Name", "Reading column"),
        CheckReach.Key("15.9 Name", "Rules by role"),
        CheckReach.Key("15.10 Run", "The quote runs"),
        CheckReach.Key(Scope.LimitsTable, "Quote interval"),
    ];

    // Wednesday 2026-10-07: 14:58Z is 10:58 in New York, inside the session, and 20:00Z its close.
    static readonly DateTimeOffset InTheSession = new(2026, 10, 7, 14, 58, 0, TimeSpan.Zero);

    static readonly DateTimeOffset AfterTheClose = new(2026, 10, 7, 20, 0, 0, TimeSpan.Zero);

    static void StoreQuote(TemporaryStore store, string ticker, string askedAt, string night, string distances = "[]") =>
        store.Execute(
            "INSERT INTO live_quote (ticker, asked_at, answered_at, quoted_at, price, previous_close, change, change_pct, night, distances) VALUES " +
            $"('{ticker}', '{askedAt}', '{askedAt}', '2026-10-07T14:43:00Z', '231.40', '229.90', '1.50', 0.652, '{night}', '{distances}');");

    [Fact]
    public async Task AQuoteIsDrawnInTheSessionWithItsTimeAndTheLastCloseOutsideIt()
    {
        using var store = await FixtureExpectations.WithListings();

        var night = NightIn(store);
        var name = FiredNamesOn(store, night)[0];

        // The quote's distance for one of the name's own bands, a figure no close gives it.
        var band = Rows(store, $"SELECT low_edge, high_edge FROM level WHERE ticker = '{name}' AND as_of = (SELECT MAX(as_of) FROM level WHERE ticker = '{name}') ORDER BY low_edge LIMIT 1;").Single();
        var atTheQuote = $"<td class=\"away num\" data-away=\"7.7\">";

        StoreQuote(store, name, "2026-10-07T14:55:00Z", night, $"[{{\"low\":\"{band[0]}\",\"high\":\"{band[1]}\",\"role\":\"support\",\"days\":7.7}}]");

        // Inside the session: the quote, marked as such, its change on the previous close in the rise's hue with its
        // sign, and beneath it its own time in New York, that it is delayed, the previous close and the session the
        // levels and the plan are read through; and the route and the session's edges the page's script asks by.
        using (var host = new PassHost(store.Root) { Clock = FixedClock.At(InTheSession, SessionZones.UnitedStates) })
        {
            using var client = host.CreateClient();
            var page = await client.GetStringAsync($"/screens/name/{name}");

            Assert.Contains(
                "<span class=\"m-price\" data-live=\"yes\"><span class=\"pill live\">LIVE</span><span class=\"m-px\" data-price=\"231.40\">$231.40</span><span class=\"m-chg gain\" data-change=\"1.50\">+$1.50 (+0.65%)</span></span>",
                page,
                StringComparison.Ordinal);
            Assert.Contains(
                $"<span class=\"m-when\">Quote of 10:43 am ET, delayed about 15 minutes. Previous close <span data-previous-close=\"229.90\">229.90</span>. Levels and the plan come from completed sessions to {night}</span>",
                page,
                StringComparison.Ordinal);
            Assert.Contains(
                $"data-quote-route=\"{SinglePageApp.QuoteRoute}{name}\" data-session-open=\"2026-10-07T13:30:00Z\" data-session-close=\"2026-10-07T20:00:00Z\" data-interval-minutes=\"5\" data-asked=\"2026-10-07T14:55:00Z\"",
                page,
                StringComparison.Ordinal);
            Assert.Contains("<div class=\"lead-tiles\" data-live=\"yes\">", page, StringComparison.Ordinal);

            // Each band's distance is the one the quote job stored at the quote's price, from the page's first drawing.
            Assert.Contains(atTheQuote, page, StringComparison.Ordinal);

            // A page about an earlier night draws the close and carries no route, whatever the clock; the exported file carries
            // no route either, and from 18.4 draws the quote the page drew at the export, marked as the price at the export
            // rather than live.
            var earlier = await client.GetStringAsync($"/screens/name/{name}/{night}");
            var exported = await client.GetStringAsync(ReportExporter.Route + name);

            Assert.DoesNotContain("data-quote-route", earlier, StringComparison.Ordinal);
            Assert.Contains("<span class=\"m-price\" data-live=\"no\">", earlier, StringComparison.Ordinal);
            Assert.DoesNotContain("data-quote-route", exported, StringComparison.Ordinal);
            Assert.Contains("<span class=\"pill live\">AT EXPORT</span>", exported, StringComparison.Ordinal);
            Assert.DoesNotContain("<span class=\"pill live\">LIVE</span>", exported, StringComparison.Ordinal);
        }

        // Each host below starts at an instant of its own, since a start of the surface writes a row keyed on its instant.
        // After the close, while the bars hold no close of the session: the session's last quote, marked closed with its
        // own time and day rather than live, the tiles and the bands' distances at its price; the route stays, and the
        // script reads it once more and asks nothing after the session's close.
        using (var host = new PassHost(store.Root) { Clock = FixedClock.At(AfterTheClose, SessionZones.UnitedStates) })
        {
            using var client = host.CreateClient();
            var page = await client.GetStringAsync($"/screens/name/{name}");

            Assert.Contains(
                "<span class=\"m-price\" data-live=\"no\"><span class=\"pill closed\">CLOSED</span><span class=\"m-px\" data-price=\"231.40\">$231.40</span><span class=\"m-chg gain\" data-change=\"1.50\">+$1.50 (+0.65%)</span></span>",
                page,
                StringComparison.Ordinal);
            Assert.DoesNotContain("LIVE", page, StringComparison.Ordinal);
            Assert.Contains(
                $"<span class=\"m-when\">Closed. The session's last quote, of 10:43 am ET on 7 Oct 2026, delayed about 15 minutes; the night stores the day's close. Previous close <span data-previous-close=\"229.90\">229.90</span>. Levels and the plan come from completed sessions to {night}</span>",
                page,
                StringComparison.Ordinal);
            Assert.Contains("<div class=\"lead-tiles\" data-live=\"yes\">", page, StringComparison.Ordinal);
            Assert.Contains(atTheQuote, page, StringComparison.Ordinal);
            Assert.Contains("if (now >= close) {", new SinglePageApp().Shell("EquityBrief"), StringComparison.Ordinal);
        }

        // Once the night stores the session's bar, its close is the price, marked closed, and the quote is drawn no more.
        store.Execute(
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES " +
            $"('{name}', '2026-10-07', '230.00', '232.00', '229.00', '231.10', 1000, 'bulk', '2026-10-07T23:10:00Z', '231.10');");

        using (var host = new PassHost(store.Root) { Clock = FixedClock.At(AfterTheClose.AddHours(4), SessionZones.UnitedStates) })
        {
            using var client = host.CreateClient();
            var page = await client.GetStringAsync($"/screens/name/{name}");

            Assert.Contains("<span class=\"m-price\" data-live=\"no\"><span class=\"pill closed\">CLOSED</span><span class=\"m-px\">$231.10</span>", page, StringComparison.Ordinal);
            Assert.Contains("<span class=\"m-when\">As of the close of 2026-10-07, the last stored price.", page, StringComparison.Ordinal);
            Assert.Contains("<div class=\"lead-tiles\" data-live=\"no\">", page, StringComparison.Ordinal);
            Assert.DoesNotContain(atTheQuote, page, StringComparison.Ordinal);
        }

        // A Saturday holds no session, so the page carries no route and asks for nothing.
        using (var host = new PassHost(store.Root) { Clock = FixedClock.At(new DateTimeOffset(2026, 10, 10, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates) })
        {
            using var client = host.CreateClient();

            Assert.DoesNotContain("data-quote-route", await client.GetStringAsync($"/screens/name/{name}"), StringComparison.Ordinal);
        }

        // A quote asked in another session is not this one's, and the page draws the close, marked as the last close while
        // the session is open.
        store.Execute("UPDATE live_quote SET asked_at = '2026-10-06T14:55:00Z';");

        using (var host = new PassHost(store.Root) { Clock = FixedClock.At(InTheSession.AddSeconds(1), SessionZones.UnitedStates) })
        {
            using var client = host.CreateClient();

            Assert.Contains("<span class=\"m-price\" data-live=\"no\"><span class=\"pill closed\">LAST CLOSE</span>", await client.GetStringAsync($"/screens/name/{name}"), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task AQuotePressIsRefusedWithoutThePagesHeaderAndOutsideTheSessionAndInsideTheIntervalAsksNothing()
    {
        using var store = await FixtureExpectations.WithListings();

        var name = FiredNamesOn(store, NightIn(store))[0];
        var launcher = new RecordingLauncher();

        // One host an instant, kept for every press at it, since a start of the surface writes a row keyed on its instant.
        var hosts = new Dictionary<DateTimeOffset, PassHost>();

        async Task<(HttpStatusCode Status, string Body)> Press(DateTimeOffset at, bool fromThePage)
        {
            if (!hosts.TryGetValue(at, out var host))
            {
                hosts[at] = host = new PassHost(store.Root) { Clock = FixedClock.At(at, SessionZones.UnitedStates), Launcher = launcher };
            }

            using var client = host.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Post, SinglePageApp.QuoteRoute + name);

            if (fromThePage)
            {
                request.Headers.Add(SinglePageApp.PassHeader, SinglePageApp.PassHeaderValue);
            }

            using var reply = await client.SendAsync(request);

            return (reply.StatusCode, await reply.Content.ReadAsStringAsync());
        }

        int Asks() => (int)Count(store, "quote_request");

        // Without the page's own header: refused, nothing written, nothing started.
        Assert.Equal(HttpStatusCode.Forbidden, (await Press(InTheSession, fromThePage: false)).Status);
        Assert.Equal((0, 0), (Asks(), launcher.Quotes.Count));

        // Outside the session: refused the same way.
        Assert.Equal(HttpStatusCode.Conflict, (await Press(AfterTheClose, fromThePage: true)).Status);
        Assert.Equal((0, 0), (Asks(), launcher.Quotes.Count));

        // Inside it: the ask written and the quote job started with the name and the instant.
        var asked = await Press(InTheSession, fromThePage: true);

        Assert.Equal(HttpStatusCode.Accepted, asked.Status);
        Assert.Contains("data-asked=\"true\" data-started=\"true\" data-asked-at=\"2026-10-07T14:58:00Z\"", asked.Body, StringComparison.Ordinal);
        Assert.Equal((1, (name, InTheSession)), (Asks(), launcher.Quotes.Single()));

        // Four minutes and fifty-nine seconds later the newest ask stands and nothing is asked; five minutes later, again.
        var inside = await Press(InTheSession.AddSeconds(299), fromThePage: true);

        Assert.Equal(HttpStatusCode.OK, inside.Status);
        Assert.Contains("data-asked=\"false\" data-started=\"false\"", inside.Body, StringComparison.Ordinal);
        Assert.Equal((1, 1), (Asks(), launcher.Quotes.Count));
        Assert.Equal(HttpStatusCode.Accepted, (await Press(InTheSession.AddMinutes(5), fromThePage: true)).Status);
        Assert.Equal((2, 2), (Asks(), launcher.Quotes.Count));

        foreach (var host in hosts.Values)
        {
            host.Dispose();
        }
    }

    [Fact]
    public async Task TheNewestQuoteIsReadBackWithTheTilesAndEachBandsDistanceAtItsPrice()
    {
        using var store = await FixtureExpectations.WithListings();

        var night = NightIn(store);
        var name = FiredNamesOn(store, night)[0];

        store.Execute(
            "INSERT INTO live_quote (ticker, asked_at, answered_at, quoted_at, price, previous_close, change, change_pct, night, distances) VALUES " +
            $"('{name}', '2026-10-07T14:55:00Z', '2026-10-07T14:55:04Z', '2026-10-07T14:43:00Z', '231.40', '229.90', '1.50', 0.652, '{night}', " +
            "'[{\"low\":\"240.5\",\"high\":\"244\",\"role\":\"resistance\",\"days\":1.8},{\"low\":\"220\",\"high\":\"225.25\",\"role\":\"support\",\"days\":null}]');");

        using (var host = new PassHost(store.Root) { Clock = FixedClock.At(InTheSession, SessionZones.UnitedStates) })
        {
            using var client = host.CreateClient();
            using var reply = JsonDocument.Parse(await client.GetStringAsync(SinglePageApp.QuoteRoute + name));
            var root = reply.RootElement;

            Assert.True(root.GetProperty("live").GetBoolean());
            Assert.Equal("2026-10-07T14:55:00Z", root.GetProperty("askedAt").GetString());
            Assert.StartsWith("<span class=\"pill live\">LIVE</span><span class=\"m-px\" data-price=\"231.40\">$231.40</span>", root.GetProperty("price").GetString(), StringComparison.Ordinal);
            Assert.StartsWith("Quote of 10:43 am ET, delayed about 15 minutes.", root.GetProperty("asOf").GetString(), StringComparison.Ordinal);
            Assert.StartsWith("<div class=\"lead-tiles\" data-live=\"yes\">", root.GetProperty("tiles").GetString(), StringComparison.Ordinal);
            Assert.Equal(
                ["240.5 244 1.8 typical days 1.8", "220 225.25 not measured none"],
                root.GetProperty("distances").EnumerateArray().Select(band => $"{band.GetProperty("low").GetString()} {band.GetProperty("high").GetString()} {band.GetProperty("away").GetString()} {band.GetProperty("value").GetString()}"));
        }

        // After the close, the session's last quote marked closed, where the bars hold no close of the session.
        using (var host = new PassHost(store.Root) { Clock = FixedClock.At(AfterTheClose, SessionZones.UnitedStates) })
        {
            using var client = host.CreateClient();
            using var reply = JsonDocument.Parse(await client.GetStringAsync(SinglePageApp.QuoteRoute + name));
            var root = reply.RootElement;

            Assert.False(root.GetProperty("live").GetBoolean());
            Assert.True(root.GetProperty("closed").GetBoolean());
            Assert.StartsWith("<span class=\"pill closed\">CLOSED</span><span class=\"m-px\" data-price=\"231.40\">$231.40</span>", root.GetProperty("price").GetString(), StringComparison.Ordinal);
            Assert.StartsWith("Closed. The session's last quote, of 10:43 am ET on 7 Oct 2026", root.GetProperty("asOf").GetString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task TheHeadlineCarriesNoFigureAndTheContentsDatedEntriesAreMarkedNewByThePagesScriptAlone()
    {
        using var store = await FixtureExpectations.WithListings();

        var night = NightIn(store);
        var names = FiredNamesOn(store, night);

        // One written section for the first name, written on the night.
        store.Execute($"INSERT INTO research_section (ticker, section, version, as_of, model, status, prose, source_ids, reject_reason) VALUES ('{names[0]}', 'What the company sells', 1, '{night}', 'a writer', 'accepted', 'A sentence.', '[]', NULL);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var name in names)
        {
            var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/name/{name}"));
            var headline = Regex.Match(page, "<h1 class=\"lead-line\" data-written=\"code\">([^<]*)</h1>");
            var company = Regex.Match(page, "<span class=\"m-co\">([^<]*)</span>").Groups[1].Value;

            // One sentence written by code until a written one is accepted, holding no digit outside the company's name.
            Assert.True(headline.Success, $"{name}'s page draws no headline.");
            Assert.DoesNotMatch("[0-9]", headline.Groups[1].Value.Replace(company, string.Empty, StringComparison.Ordinal));
            Assert.EndsWith(".", headline.Groups[1].Value, StringComparison.Ordinal);

            // A computed region's entry carries no day, so the script marks it nothing.
            Assert.Contains("<li><a href=\"#chart\">", page, StringComparison.Ordinal);
        }

        // The entry of the region holding the written section carries the day it was written, which the script reads
        // against the last visit.
        Assert.Contains(
            $"<li data-dated=\"{night}\"><a href=\"#segments\">",
            WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/name/{names[0]}")),
            StringComparison.Ordinal);

        // The shell's script marks an entry new where its day is after the day this browser last opened the page, and keeps
        // that day in the browser alone, read before this visit's is written; the exported file carries no script but the
        // one that switches its palette, so it marks nothing new.
        var shell = new SinglePageApp().Shell("EquityBrief");

        Assert.Contains("if (entry.getAttribute('data-dated') > last && !entry.querySelector('.pill.new'))", shell, StringComparison.Ordinal);
        Assert.Contains("try { localStorage.setItem(key, new Date().toISOString().slice(0, 10)); } catch (error) { }", shell, StringComparison.Ordinal);
        Assert.True(
            shell.IndexOf("try { last = localStorage.getItem(key); }", StringComparison.Ordinal) < shell.IndexOf("localStorage.setItem(key", StringComparison.Ordinal),
            "The script writes this visit before it reads the last one, so it would mark nothing new.");
        Assert.DoesNotContain(
            "<script",
            (await client.GetStringAsync(ReportExporter.Route + names[0])).Replace("<script>" + ReportExporter.ThemeScript + "</script>", string.Empty, StringComparison.Ordinal),
            StringComparison.Ordinal);
    }

    // The range bar, the twenty-first mark, over a full input, a price past the year's high and the input it degrades on.
    [Fact]
    public void TheRangeBarPlacesThePriceBetweenTheYearsLowAndHighAndATileWithNoYearSaysSo()
    {
        var marks = new MarkRenderer();
        var high = new DateOnly(2026, 9, 15);
        var low = new DateOnly(2026, 1, 5);

        // 211.55 sits 61.55 of the 67.78 from the low of 150.00 to the high of 217.78: 0.9081 of the way, a dot at 109 of
        // the line's 120, with the high, the low and their sessions written beneath at the last close.
        var tiles = marks.LeadTiles(new TilesView(null, null, null, EquityBrief.Core.Tiles.NameTiles.High(211.55m, 217.78m, high, 150.00m, low), 211.55m, Live: false));
        var bar = Regex.Match(tiles, "<svg class=\"range-bar\"[^>]*data-position=\"([^\"]+)\">.*?<circle class=\"rb-dot\" cx=\"([^\"]+)\"", RegexOptions.Singleline);

        Assert.True(bar.Success, "The fourth tile draws no range bar.");
        Assert.Equal(0.9081, double.Parse(bar.Groups[1].Value, CultureInfo.InvariantCulture), 4);
        Assert.Equal("109", bar.Groups[2].Value);
        Assert.Contains("high <span data-high=\"217.78\">217.78</span> on 2026-09-15; low <span data-low=\"150.00\">150.00</span> on 2026-01-05; at the last close", tiles, StringComparison.Ordinal);
        Assert.Contains("<title>The price between the year's low of $150.00 and high of $217.78</title>", tiles, StringComparison.Ordinal);
        Assert.Contains("<span class=\"v loss\" data-from-high=\"", tiles, StringComparison.Ordinal);

        // A quote past the year's high is held at the line's end, and its distance from the high is a rise.
        var past = marks.LeadTiles(new TilesView(null, null, null, EquityBrief.Core.Tiles.NameTiles.High(230m, 217.78m, high, 150.00m, low), 230m, Live: true));

        Assert.Contains("<circle class=\"rb-dot\" cx=\"120\"", past, StringComparison.Ordinal);
        Assert.Contains("<span class=\"v gain\" data-from-high=\"", past, StringComparison.Ordinal);
        Assert.Contains("; at the quote</span>", past, StringComparison.Ordinal);

        // A name whose year's high and low are not stored draws no bar and says so, as each tile with nothing stored does.
        var none = marks.LeadTiles(new TilesView(null, null, null, null, 211.55m, Live: false));

        Assert.DoesNotContain("range-bar", none, StringComparison.Ordinal);
        Assert.Contains("<div class=\"lead-tile\" data-tile=\"high\"><span class=\"k\">From the 52-week high</span><span class=\"v none\">not stored</span><span class=\"s\">The year's high and low are not stored for it.</span></div>", none, StringComparison.Ordinal);
        Assert.Contains("<span class=\"v none\">not stored</span><span class=\"s\">No reported quarter is stored for it yet.</span>", none, StringComparison.Ordinal);
        Assert.Contains("<span class=\"v none\">not read</span><span class=\"s\">Eight quarters of sales are not stored for it yet.</span>", none, StringComparison.Ordinal);
        Assert.Contains("<span class=\"v none\">none</span><span class=\"s\">No dividend is stored for it.</span>", none, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRunPageStatesTheSessionsQuotesAgainstTheCapAndTheWordsAgreeWithTheJobs()
    {
        var open = new DateTimeOffset(2026, 10, 7, 13, 30, 0, TimeSpan.Zero);
        var close = new DateTimeOffset(2026, 10, 7, 20, 0, 0, TimeSpan.Zero);

        // Seven asks the name pages wrote and three quotes stored, asked 14, 16 and 15 minutes after their own times: a
        // median of 15 and at most 16; two runs refused with the session closed, one at the cap, and one ask no run
        // answered.
        var view = new QuoteRunsView(
            open,
            close,
            [("CVX", open.AddHours(1), 14.0), ("PEP", open.AddHours(2), 16.0), ("CVX", open.AddHours(3), 15.0)],
            [(QuoteJob.AtTheCap, 1), (QuoteJob.Quoted, 3), (QuoteJob.SessionClosed, 2)],
            500,
            7,
            [("PBI", new DateTimeOffset(2026, 10, 7, 17, 8, 28, TimeSpan.Zero))]);
        var drawn = WebUtility.HtmlDecode(new MarkRenderer().ResearchRegion(new ResearchPicture(new NightSpend(0m, 0m, 10m, 50m), [], Quotes: view)));

        Assert.Contains(
            "<p class=\"rp-quotes\" data-session=\"2026-10-07\" data-asks=\"7\" data-stored=\"3\" data-unanswered=\"1\" data-cap=\"500\" data-median-delay=\"15\">The name pages asked for 7 delayed quotes in the session of 2026-10-07, and 3 quotes were stored against a cap of 500, each asked a median 15 min 0 s after its own time and at most 16 min 0 s; 1 run cap reached, 2 runs session closed; 1 ask no run of the quote job answered, the job ending before it wrote its row or never starting: <span class=\"rp-unanswered\" data-ticker=\"PBI\" data-asked-at=\"2026-10-07T17:08:28Z\">PBI at 1:08 pm ET</span>.</p>",
            drawn,
            StringComparison.Ordinal);

        // A session whose pages asked none says so.
        Assert.Contains(
            "The name pages asked for no delayed quote in the session of 2026-10-07, against a cap of 500.",
            WebUtility.HtmlDecode(new MarkRenderer().ResearchRegion(new ResearchPicture(new NightSpend(0m, 0m, 10m, 50m), [], Quotes: view with { Asked = [], Outcomes = [], Asks = 0, Unanswered = [] }))),
            StringComparison.Ordinal);

        // The surface states the job's words, which it cannot reference.
        Assert.Equal((QuoteJob.Stage, QuoteJob.Quoted), (ReadApi.QuoteStage, QuoteRunsView.Quoted));
    }

    [Fact]
    public async Task TheRunPageNamesEachAskOfTheSessionNoRunOfTheQuoteJobAnswered()
    {
        using var store = new TemporaryStore().Migrated();

        // The session as the Run page and the masthead read it, its open and close instants at New York's offset: 09:30
        // to 16:00 there, 13:30Z to 20:00Z.
        var (open, close) = EquityBrief.Core.Quotes.RegularSession.On(new DateOnly(2026, 10, 7), SessionZones.ResolveSessionZone(SessionZones.UnitedStates))!.Value;

        Assert.Equal((TimeSpan.FromHours(-4), new DateTimeOffset(2026, 10, 7, 20, 0, 0, TimeSpan.Zero)), (open.Offset, close));

        // Four asks the name pages wrote, three in the session of 2026-10-07, two of them after noon in New York, and one
        // in the next day's; the quote job, run as the worker runs it, answers CVX's, and the session's other two have no
        // run.
        store.Execute("INSERT INTO quote_request (ticker, asked_at) VALUES ('CVX', '2026-10-07T14:38:23Z'), ('PBI', '2026-10-07T17:08:28Z'), ('JNJ', '2026-10-07T19:04:56Z'), ('BNY', '2026-10-08T14:00:00Z');");

        var quoted = new EquityBrief.Core.Providers.ProviderQuote(new DateTimeOffset(2026, 10, 7, 14, 23, 0, TimeSpan.Zero), 211.40m, 210.10m, 1.30m, 0.6187);
        var ran = await new QuoteJob(FixedClock.At(new DateTimeOffset(2026, 10, 7, 14, 38, 25, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile, new AnsweringQuoteFeed(quoted))
            .RunAsync("CVX", new DateTimeOffset(2026, 10, 7, 14, 38, 23, TimeSpan.Zero));

        Assert.Equal(QuoteJob.Quoted, ran.Outcome);

        var runs = await new ReadApi(store.DatabaseFile, FixedClock.At(close, SessionZones.UnitedStates)).QuoteRunsAsync(open, close);

        Assert.Equal((3, 1), (runs.Asks, runs.Asked.Count));
        Assert.Equal(
            [("PBI", new DateTimeOffset(2026, 10, 7, 17, 8, 28, TimeSpan.Zero)), ("JNJ", new DateTimeOffset(2026, 10, 7, 19, 4, 56, TimeSpan.Zero))],
            runs.Unanswered!);

        var drawn = WebUtility.HtmlDecode(new MarkRenderer().ResearchRegion(new ResearchPicture(new NightSpend(0m, 0m, 10m, 50m), [], Quotes: runs)));

        Assert.Contains("data-asks=\"3\" data-stored=\"1\" data-unanswered=\"2\"", drawn, StringComparison.Ordinal);
        Assert.Contains("; 2 asks no run of the quote job answered, the job ending before it wrote its row or never starting: <span class=\"rp-unanswered\" data-ticker=\"PBI\" data-asked-at=\"2026-10-07T17:08:28Z\">PBI at 1:08 pm ET</span>, <span class=\"rp-unanswered\" data-ticker=\"JNJ\" data-asked-at=\"2026-10-07T19:04:56Z\">JNJ at 3:04 pm ET</span>.</p>", drawn, StringComparison.Ordinal);

        // A quote asked at 19:30Z, 15:30 in New York, is the newest of the session the masthead draws, and the Run page
        // counts it among the session's quotes stored.
        var afternoon = await new QuoteJob(FixedClock.At(new DateTimeOffset(2026, 10, 7, 19, 30, 5, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile, new AnsweringQuoteFeed(quoted with { QuotedAt = new DateTimeOffset(2026, 10, 7, 19, 15, 0, TimeSpan.Zero), Price = 212.05m }))
            .RunAsync("CVX", new DateTimeOffset(2026, 10, 7, 19, 30, 0, TimeSpan.Zero));
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(close, SessionZones.UnitedStates));
        var newest = await read.NewestQuoteAsync("CVX", open, close);

        Assert.Equal(QuoteJob.Quoted, afternoon.Outcome);
        Assert.NotNull(newest);
        Assert.Equal((new DateTimeOffset(2026, 10, 7, 19, 30, 0, TimeSpan.Zero), 212.05m), (newest.AskedAt, newest.Price));
        Assert.Equal(2, (await read.QuoteRunsAsync(open, close)).Asked.Count);
    }

    [Fact]
    public async Task ASessionsAsksNoRunAnsweredAreNamedEachByItsOwnInstantWhereNoQuoteWasStored()
    {
        using var store = new TemporaryStore().Migrated();
        var (open, close) = EquityBrief.Core.Quotes.RegularSession.On(new DateOnly(2026, 10, 7), SessionZones.ResolveSessionZone(SessionZones.UnitedStates))!.Value;

        // CVX asked twice in the session and no run of the quote job yet, as the session of 2026-10-13 stood: the line
        // counts both asks against no quote stored and names each, and never says the pages asked for none.
        store.Execute("INSERT INTO quote_request (ticker, asked_at) VALUES ('CVX', '2026-10-07T14:38:23Z'), ('CVX', '2026-10-07T15:45:10Z');");

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(close, SessionZones.UnitedStates));
        var unrun = await read.QuoteRunsAsync(open, close);
        var drawn = WebUtility.HtmlDecode(new MarkRenderer().ResearchRegion(new ResearchPicture(new NightSpend(0m, 0m, 10m, 50m), [], Quotes: unrun)));

        Assert.Equal((2, 0, 0), (unrun.Asks, unrun.Asked.Count, unrun.Outcomes.Count));
        Assert.Contains("data-asks=\"2\" data-stored=\"0\" data-unanswered=\"2\"", drawn, StringComparison.Ordinal);
        Assert.Contains("The name pages asked for 2 delayed quotes in the session of 2026-10-07, and 0 quotes were stored against a cap of 500; 2 asks no run of the quote job answered, the job ending before it wrote its row or never starting: <span class=\"rp-unanswered\" data-ticker=\"CVX\" data-asked-at=\"2026-10-07T14:38:23Z\">CVX at 10:38 am ET</span>, <span class=\"rp-unanswered\" data-ticker=\"CVX\" data-asked-at=\"2026-10-07T15:45:10Z\">CVX at 11:45 am ET</span>.</p>", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("asked for no delayed quote", drawn, StringComparison.Ordinal);

        // The job answers the first ask alone: the second, of the same name, is still named, by its own instant.
        var quoted = new EquityBrief.Core.Providers.ProviderQuote(new DateTimeOffset(2026, 10, 7, 14, 23, 0, TimeSpan.Zero), 211.40m, 210.10m, 1.30m, 0.6187);
        var ran = await new QuoteJob(FixedClock.At(new DateTimeOffset(2026, 10, 7, 14, 38, 25, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile, new AnsweringQuoteFeed(quoted))
            .RunAsync("CVX", new DateTimeOffset(2026, 10, 7, 14, 38, 23, TimeSpan.Zero));

        Assert.Equal(QuoteJob.Quoted, ran.Outcome);

        var runs = await read.QuoteRunsAsync(open, close);

        Assert.Equal((2, 1), (runs.Asks, runs.Asked.Count));
        Assert.Equal([("CVX", new DateTimeOffset(2026, 10, 7, 15, 45, 10, TimeSpan.Zero))], runs.Unanswered!);
    }

    // A quote feed answering the quote it is handed.
    sealed class AnsweringQuoteFeed(EquityBrief.Core.Providers.ProviderQuote quote) : EquityBrief.Core.Providers.IQuoteFeed
    {
        public int Requests { get; private set; }

        public Task<EquityBrief.Core.Providers.ProviderQuote?> QuoteAsync(string ticker, CancellationToken cancellation = default)
        {
            Requests++;

            return Task.FromResult<EquityBrief.Core.Providers.ProviderQuote?>(quote);
        }
    }
}
