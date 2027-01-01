using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-02, Stage C: the site sweep over constructed nights, every rule it holds shown to find a
// planted fault of its kind, and run clean over the suite's constructed night.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public partial class ReadSurface
{
    // How long a page took is the machine's while the suite runs beside it, so a slow page, and a first drawing past the limit
    // kept as information, are no finding of what was drawn.
    static bool OfItsTime(SiteSweepFinding finding) => finding.Kind is SiteSweepResult.Slow or SiteSweepResult.Drawn;

    internal static string[] SiteSweepScreenRows =>
    [
        CheckReach.Key("15.24 Home", "The site sweep's banner"),
        CheckReach.Key("15.10 Run", "Every page swept"),
    ];

    // The sweep over a store as the surface draws it in the suite, every page asked of the suite's own host, each answer passed
    // through the change a test plants in it; every page, or the main pages alone as the work after the night asks for them; and the
    // old results of past years drawn, or left out as the site leaves them.
    internal static async Task<SiteSweep.Sweep> SweepAsync(TemporaryStore store, Func<string, int, string, Task<(int Status, string Body)>>? planted = null, Func<string?>? stopFor = null, bool mainPages = false, TimeSpan? drawnAgainPast = null, IReadOnlyList<(string Address, TimeSpan Took)>? nights = null, IClock? clock = null, bool served = false, bool oldResults = true)
    {
        using var host = new Host(store.Root, clock, asSent: true, oldResults: oldResults);
        // The surface as the operator uses it, which sends a part of a page when it is opened.
        using var surface = served ? host.WithWebHostBuilder(builder => builder.UseSetting("EquityBrief:Pages:WarmOnStart", "true")) : null;
        using var client = surface?.CreateClient() ?? host.CreateClient();
        var read = new ReadApi(store.DatabaseFile, clock ?? SystemClock.ForUnitedStatesSessions()) { LeavesOldResultsOut = !oldResults };
        // What the pages leave out is left out of what the sweep reads beside them, as the sweep's own command leaves it.
        using var leftOut = read.LeavingOut();
        var newest = await read.NewestNightAsync();
        var books = new Dictionary<string, OrderStatusBook?>(StringComparer.Ordinal);

        async Task<OrderStatusBook?> Statuses(string index)
        {
            if (!books.TryGetValue(index, out var book))
            {
                books[index] = book = newest is { } night ? await read.OrderStatusesAsync(index, night, EquityBrief.Core.Cards.AccountSettings.Example) : null;
            }

            return book;
        }

        return await SiteSweep.RunAsync(
            async route =>
            {
                using var answer = await client.GetAsync(route);
                var body = await answer.Content.ReadAsStringAsync();

                return planted is null ? ((int)answer.StatusCode, body) : await planted(route, (int)answer.StatusCode, body);
            },
            Statuses,
            MainScreens.EarliestNight(await read.NightsAsync()),
            _ => { },
            stopFor: stopFor,
            mainPages: mainPages ? await read.MainPagesAsync(newest!.Value, EquityBrief.Core.Cards.AccountSettings.Example) : null,
            drawnAgainPast: drawnAgainPast,
            figures: read.StoredFiguresAsync,
            marketChecks: read.StrategyChecksAsync,
            nightsPages: nights is null ? null : SiteSweep.NightsPages(nights),
            indexOf: async (ticker, on) => await read.IndexOfAsync(ticker, on is { } asked ? await read.NewestNightAsync(asked) ?? asked : newest!.Value));
    }

    // The S&P 400's night of 5 Oct with M1 bought and its order changes written: a new order of M2 sized and placed by the
    // breakout, the fill of M1, and nothing else, each with the shares, the cost and the stop the accounts themselves hold.
    internal static TemporaryStore SweptNight(Action<TemporaryStore>? plant = null)
    {
        var store = StatesStore();
        var who = SetupNames.WhoOf("breakout", "S&P 400");

        FillM1(store);

        // M3's sessions from its listing on, so its account walks the trade its plan filled on 29 Sep.
        store.Execute("INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES "
            + string.Join(", ", new[] { "2026-09-28", "2026-09-29", "2026-09-30", "2026-10-01", "2026-10-02", StatesDay }.Select(day => $"('M3', '{day}', '49', '50.5', '48.1', '50', '50', 1000, 'eod', '{day}T22:00:00Z')")) + ";");
        store.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES " +
            $"('order-changes-20261005', '{StatesDay}', '{OrderChanges.NewOrders}', 0, 'MID', '{who}', 'M2', 'Buy M2', 0, '2026-10-06T02:00:00Z', '{new OrderRow { Rule = "Breakout", Order = OrderRow.BuyLimit, Price = 47.5m, Shares = 210, Cost = 9975m, AtRisk = 630m, GoodUntil = new DateOnly(2026, 10, 30) }.Json()}'), " +
            $"('order-changes-20261005', '{StatesDay}', '{OrderChanges.Filled}', 1, 'MID', '{who}', 'M1', 'Bought M1', 0, '2026-10-06T02:00:00Z', '{new OrderRow { Rule = "Breakout", Bought = 48m, Shares = 199, Stop = 45m }.Json()}');");
        plant?.Invoke(store);

        return store;
    }

    [Fact]
    public async Task TheSweepRunsCleanOverTheConstructedNight()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store);
        var paper = sweep.Pages.Single(page => page.Address == "#/paper/orders?universe=400").Html;

        // Each of Paper trading's pages is drawn on each index, and no page the sweep draws holds an index chip: the one at
        // the top of the site is the only index control.
        // see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
        foreach (var query in new[] { string.Empty, "?universe=400", "?universe=600" })
        {
            foreach (var part in new[] { "orders", "accounts", "closed", "rule/pullback", "rule/improving", "mine" })
            {
                Assert.Contains(sweep.Pages, page => page.Address == "#/paper/" + part + query && page.Status == 200);
            }
        }

        Assert.DoesNotContain(sweep.Pages, page => page.Html.Contains("data-oc-index", StringComparison.Ordinal) || System.Text.RegularExpressions.Regex.IsMatch(page.Html, "<(?:a|button)[^>]*class=\"[^\"]*chip[^\"]*\"[^>]*>\\s*(?:S&amp;P (?:500|400|600)|All indices)"));
        Assert.DoesNotContain(sweep.Pages, page => page.Address is "#/paper" || page.Address.StartsWith("#/paper?", StringComparison.Ordinal));

        // A stock's one page is drawn, its plans and trades held to the one read as every page's are.
        // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
        Assert.Contains(sweep.Pages, page => page.Address.StartsWith("#/chart/", StringComparison.Ordinal) && page.Status == 200 && page.Html.Contains("<article class=\"sk-plan", StringComparison.Ordinal) && page.Html.Contains("data-state=\"", StringComparison.Ordinal));

        // The night's order changes are drawn, so their counts are held to rows and not to an empty panel.
        Assert.Contains("data-row-of=\"oc-rules oc-rules-new\"", paper, StringComparison.Ordinal);
        Assert.Contains("data-row-of=\"oc-rules oc-rules-filled\"", paper, StringComparison.Ordinal);
        // Past picks' pages, each filter of each index's, gone.
        Assert.True(sweep.Pages.Count > 200, $"{sweep.Pages.Count} pages");
        Assert.True(sweep.Assertions > 1200, $"{sweep.Assertions} assertions");

        var drawn = sweep.Findings.Where(finding => !OfItsTime(finding)).ToArray();

        Assert.True(drawn.Length == 0, drawn.Length + " findings:\n" + string.Join("\n", drawn.Take(40).Select(finding => finding.Kind + ": " + SiteSweepResult.Line(finding))));
    }

    // A count over rows it does not equal: the night's order changes holding one order twice, which the strip counts once and
    // the table draws twice; and an order left unsized, a leftover token.
    [Fact]
    public async Task TheSweepFindsARepeatedOrderAndAnUnsizedOne()
    {
        var who = SetupNames.WhoOf("breakout", "S&P 400");
        using var store = SweptNight(store => store.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES " +
            $"('order-changes-20261005', '{StatesDay}', '{OrderChanges.NewOrders}', 2, 'MID', '{who}', 'M2', 'Buy M2', 0, '2026-10-06T02:00:00Z', '{new OrderRow { Rule = "Breakout", Order = OrderRow.BuyLimit, Price = 30m }.Json()}');"));

        var sweep = await SweepAsync(store);
        var paper = sweep.Findings.Where(finding => finding.Page == "Paper trading's orders (#/paper/orders?universe=400)").ToArray();

        Assert.Contains(paper, finding => finding is { Kind: SiteSweepResult.Counts, Index: "S&P 400" } && finding.Words.Contains("counts 1, and 2 rows are drawn under it", StringComparison.Ordinal));
        Assert.Contains(paper, finding => finding is { Kind: SiteSweepResult.Counts } && finding.Words.Contains("draws MID|" + who + "|M2 twice", StringComparison.Ordinal));
        Assert.Contains(paper, finding => finding is { Kind: SiteSweepResult.Tokens } && finding.Words.Contains("an order left not sized", StringComparison.Ordinal));
    }

    // A state drawn otherwise than the one read answers, a link answering 404, a page past 3 seconds, a figure drawn as a count
    // with no mark, and a count above nought over a line saying none: each planted in what the surface answers.
    [Fact]
    public async Task TheSweepFindsAStateALinkATimeAnUnmarkedCountAndACountOverNone()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store, async (route, status, body) =>
        {
            // Every page marking M1 draws it not bought, which no account holds it as.
            body = System.Text.RegularExpressions.Regex.Replace(body, "data-state=\"[^\"]+\" data-key=\"([^\"]*)\\|M1\\|", "data-state=\"not-bought\" data-key=\"$1|M1|");

            if (route == "/screens/paper/orders?universe=400")
            {
                body += "<a class=\"chip\" href=\"#/paper/orders?universe=400\">Stray · 4</a>"
                    + "<span data-count-of=\"planted\" data-count=\"3\">3 planted</span><p data-none-of=\"planted\">None.</p>";
            }

            if (route == "/screens/paper/accounts?universe=400")
            {
                await Task.Delay(SiteSweep.Limit + TimeSpan.FromMilliseconds(300));
            }

            return route.StartsWith("/screens/chart/M2", StringComparison.Ordinal) ? (404, string.Empty) : (status, body);
        });

        Assert.Contains(sweep.Findings, finding => finding is { Kind: SiteSweepResult.States, Index: "S&P 400" } && finding.Words.StartsWith("M1, ", StringComparison.Ordinal) && finding.Words.Contains("draws it not bought", StringComparison.Ordinal));
        Assert.Contains(sweep.Findings, finding => finding is { Kind: SiteSweepResult.Links } && finding.Page.StartsWith("A stock's chart (#/chart/M2", StringComparison.Ordinal) && finding.Words == "it answered 404, not 200");
        Assert.Contains(sweep.Findings, finding => finding is { Kind: SiteSweepResult.Slow } && finding.Page == "Paper trading's accounts (#/paper/accounts?universe=400)");
        Assert.Contains(sweep.Findings, finding => finding is { Kind: SiteSweepResult.Counts } && finding.Words == "\"Stray · 4\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts");
        Assert.Contains(sweep.Findings, finding => finding is { Kind: SiteSweepResult.Counts } && finding.Words == "\"3 planted\" counts 3 over a line saying there are none");
    }

    // The operator's surface says it draws its pages again under a file of its own, apart from the file that says it serves; the
    // sweep waits until none is held before it times a page and keeps when that redraw ended as information, saying where none
    // was going and where one still went on at its bound.
    // see: The sweep times no page until every redraw of the operator's surface has ended, and states when that redraw ended
    [Fact]
    public async Task TheSweepWaitsForTheSurfacesRedrawToEndAndSaysWhenItEnded()
    {
        using var folder = new TemporaryDirectory();

        Assert.False(EquityBrief.Core.Configuration.RunningWork.Redraws(folder.Path));

        using (EquityBrief.Core.Configuration.RunningWork.Redrawing(folder.Path))
        {
            Assert.True(EquityBrief.Core.Configuration.RunningWork.Redraws(folder.Path));
            Assert.Empty(EquityBrief.Core.Configuration.RunningWork.Surfaces(folder.Path));
            Assert.Empty(EquityBrief.Core.Configuration.RunningWork.Held(folder.Path));
        }

        Assert.False(EquityBrief.Core.Configuration.RunningWork.Redraws(folder.Path));

        // 3:12 am in New York on Tuesday 15 Dec 2026.
        var began = new DateTimeOffset(2026, 12, 15, 8, 12, 0, TimeSpan.Zero);

        async Task<(SiteSweepFinding Said, int Looks)> WaitAsync(Func<int, bool> redrawsAtLook)
        {
            var now = began;
            var looks = 0;
            var said = await SiteSweep.RedrawWaitAsync(() => redrawsAtLook(looks++), () => now, wait => { now += wait; return Task.CompletedTask; }, SessionZones.ResolveSessionZone(SessionZones.UnitedStates));

            return (said, looks);
        }

        var none = await WaitAsync(_ => false);

        Assert.Equal((SiteSweep.RedrawPage, SiteSweepResult.Drawn, 1), (none.Said.Page, none.Said.Kind, none.Looks));
        Assert.Equal("no redraw of the pages you open was going when the sweep began at 3:12 am ET on Tue 15 Dec, so none was going while it timed a page", none.Said.Words);

        // Going for 91 looks, 90 waits of 2 seconds: three minutes.
        var ended = await WaitAsync(look => look < 91);

        Assert.Equal(92, ended.Looks);
        Assert.Equal("the pages you open were being drawn again when the sweep began at 3:12 am ET on Tue 15 Dec; that redraw ended at 3:15 am ET on Tue 15 Dec, and only then did the sweep time a page", ended.Said.Words);

        var going = await WaitAsync(_ => true);

        Assert.Equal("the pages you open were still being drawn again an hour after the sweep began at 3:12 am ET on Tue 15 Dec, so it timed every page while that went on", going.Said.Words);
        Assert.Equal((int)(SiteSweep.QuietWait / SiteSweep.RedrawPoll) + 2, going.Looks);
        Assert.Equal(SiteSweepResult.Clean, SiteSweepResult.OutcomeOf([none.Said, ended.Said, going.Said]));
    }

    // The S&P 400's accounts page past 3 seconds as first drawn and quick when timed again with nothing else running is no
    // finding, its first time kept as information, while its orders page past it both times is slow by its second time; the wait for
    // quiet runs only the sweep and the work after the night started it, and a wait given up says another run went on.
    // see: A page is held to 3 seconds as timed with nothing else running, its time first drawn after the night kept beside it
    [Fact]
    public async Task APageSlowOnlyAsFirstDrawnIsTimedAgainWithNothingElseRunningAndKeptAsInformation()
    {
        using var store = SweptNight();
        var asked = new Dictionary<string, int>(StringComparer.Ordinal);

        var sweep = await SweepAsync(store, async (route, status, body) =>
        {
            asked[route] = asked.GetValueOrDefault(route) + 1;

            if ((route == "/screens/paper/accounts?universe=400" && asked[route] == 1) || route == "/screens/paper/orders?universe=400")
            {
                await Task.Delay(SiteSweep.Limit + TimeSpan.FromMilliseconds(300));
            }

            return (status, body);
        });

        const string Accounts = "Paper trading's accounts (#/paper/accounts?universe=400)";

        Assert.DoesNotContain(sweep.Findings, finding => finding is { Kind: SiteSweepResult.Slow } && finding.Page == Accounts);

        var kept = Assert.Single(sweep.Findings, finding => finding.Page == Accounts);

        Assert.Equal(SiteSweepResult.Drawn, kept.Kind);
        Assert.Matches(@"^it took [3-9]\.\d seconds as first drawn after the night, and [0-2]\.\d seconds with nothing else running$", kept.Words);
        Assert.Equal(2, asked["/screens/paper/accounts?universe=400"]);

        var orders = Assert.Single(sweep.Findings, finding => finding.Page.EndsWith("(#/paper/orders?universe=400)", StringComparison.Ordinal) && finding.Kind == SiteSweepResult.Slow);

        Assert.Matches(@"^it took [3-9]\.\d seconds to answer with nothing else running, past the 3 allowed, and [3-9]\.\d seconds as first drawn after the night$", orders.Words);
        Assert.Equal(SiteSweepResult.Clean, SiteSweepResult.OutcomeOf([kept]));

        var page = new SiteSweep.Drawn("#/marking", string.Empty, string.Empty, 200, string.Empty, TimeSpan.FromSeconds(21.9), Newest: true);

        Assert.Equal("it took 21.9 seconds as first drawn after the night, and 0.5 seconds while another run still went on", SiteSweep.Timed(page, TimeSpan.FromSeconds(0.46), alone: false).Words);
        Assert.Equal(SiteSweepResult.Slow, SiteSweep.Timed(page, null, alone: true).Kind);
        Assert.Equal((true, true, false), (OfItsTime(SiteSweep.Timed(page, TimeSpan.FromSeconds(0.46), alone: true)), OfItsTime(orders), OfItsTime(orders with { Kind = SiteSweepResult.Counts })));
        Assert.True(SiteSweep.NothingElseRuns([(SiteSweep.Verb, 1), (EquityBrief.Core.Configuration.RunningWork.AfterNight, 2)]));
        Assert.False(SiteSweep.NothingElseRuns([(SiteSweep.Verb, 1), ("off-peak", 3)]));
    }

    // A tab's figure the page it opens does not draw, and a count above nought over a table with no row.
    [Fact]
    public void TheSweepFindsATabAgainstItsPageAndACountOverAnEmptyTable()
    {
        var opened = new SiteSweep.Drawn("#/paper?tab=open&universe=400", "S&P 400", "tab=open", 200, "<span data-count-of=\"paper-open\" data-count=\"2\" data-count-shown=\"2\">Showing 1 to 2 of 2</span><tr data-row-of=\"paper-open\"><tr data-row-of=\"paper-open\">", TimeSpan.Zero, true);
        var drawn = new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal) { [opened.Address] = opened };
        var tabs = "<a class=\"chip tab\" role=\"tab\" data-count-of=\"paper-open\" data-count=\"3\" data-count-away href=\"#/paper?universe=400&amp;tab=open\">Open · 3</a>"
            + "<span data-count-of=\"filled\" data-count=\"2\">2 filled</span><table></table>";

        var found = SiteSweep.Counted(tabs, "#/paper?universe=400", drawn).Select(finding => finding.Words).ToArray();

        Assert.Contains("\"Open · 3\" counts 3, and the page it opens counts 2", found);
        Assert.Contains("\"2 filled\" counts 2 over an empty table", found);
        Assert.Equal(2, found.Length);

        // A list a filter empties says it shows none of them, over a line saying so; one saying it shows some is found.
        static string[] Filtered(int shown) =>
            [.. SiteSweep.Counted($"<p data-count-of=\"picks\" data-count=\"137\" data-count-shown=\"{shown}\">Showing {shown} of 137 rows</p><p data-none-of=\"picks\">No pick reads that way.</p>", "#/picks?status=time", new Dictionary<string, SiteSweep.Drawn>()).Select(finding => finding.Words)];

        Assert.Empty(Filtered(0));
        Assert.Equal(["\"Showing 5 of 137 rows\" counts 137 over a line saying there are none"], Filtered(5));
    }

    // The leftover tokens, each found where a page draws it and none in ordinary words.
    [Fact]
    public void TheSweepFindsEachLeftoverTokenAndPassesOrdinaryWords()
    {
        string[] planted = ["10 shares, not sized", "-+2.0%", "NaN per $1", "undefined", "null", "Cost $ ", "$1400.94", "Adds its setting plan_entry at 2", "rank of return_half_year"];

        foreach (var text in planted)
        {
            Assert.Single(SiteSweep.Leftovers("<td>" + text + "</td>"));
        }

        Assert.Empty(SiteSweep.Leftovers("<td>$1,400.94 and $999.50, -2.0% and +1.1%, sized at 10 shares</td>"));
        Assert.Empty(SiteSweep.Leftovers("<p>Pricing and cost relief still undefined.</p><p>above the within-night null's 95th percentile</p>"));
        Assert.Single(SiteSweep.Leftovers("<td>\"why\":null,\"cost\":\"0\"</td>"));

        // A name joined by underscores inside an address is part of the address and no name the page draws.
        Assert.Empty(SiteSweep.Leftovers("<td>https://example.com/news/ai_stocks_today and https://example.com/a?utm_source=feed_news_all, a well-known name</td>"));

        // A publisher's title, the words of a link out of the app, is read for no token; the same words in the app's own are.
        Assert.Empty(SiteSweep.Leftovers("<a class=\"news-title\" href=\"https://example.com/a\">If You Invested $1000 in MasterCard a Decade Ago</a>"));
        Assert.Single(SiteSweep.Leftovers("<a href=\"#/name/MA\">If You Invested $1000 in MasterCard a Decade Ago</a>"));
        Assert.Single(SiteSweep.Leftovers("<a href=\"https://example.com/a\">A title</a> <td>$1400.94</td> <a href=\"https://example.com/b\">Another</a>"));
        Assert.Empty(SiteSweep.Leftovers("<script>let x = null; undefined;</script><style>.a{}</style><td>$12.50</td>"));
    }

    // Each page and view the sweep found is named in the page's words with its address as the line's link, every page's time
    // names the page it drew, and the sweep fails a page drawing an address, a key with its value or a route's blank as text.
    // see: The Run page names each page and view the sweep found in plain words, and the sweep fails a page drawing an address or a key with its value
    [Fact]
    public void TheRunPageNamesEachSweptViewAndRouteInWordsAndTheSweepFailsAnAddressDrawnAsText()
    {
        var finding = new SiteSweepFinding(SiteSweep.NameOf("#/paper/rule/drift/revision-1?page=2&tab=not-placed&universe=600"), "S&P 600", "account=skipping-held, nights=2, page=2, tab=not-placed, day=2026-12-09", SiteSweepResult.Slow, "it took 4.0 seconds");

        Assert.Equal("Paper trading, a rule, S&P 600, the skipping held account, nights 2, page 2, the not placed tab, the night of 9 Dec 2026: it took 4.0 seconds", SiteSweepResult.Line(finding));

        var card = MarkRenderer.SweepCard([new SiteSweepResult(new DateOnly(2026, 12, 10), DateTimeOffset.UnixEpoch, SiteSweepResult.Found, 10, 10, [finding])]);
        var line = Regex.Match(card, "<li data-kind=\"time\"[^>]*>(?<line>.*?)</li>", RegexOptions.Singleline).Groups["line"].Value;

        Assert.Contains("<a href=\"#/paper/rule/drift/revision-1?page=2&amp;tab=not-placed&amp;universe=600\">Open the page</a>", line, StringComparison.Ordinal);
        Assert.DoesNotContain("#/", SiteSweep.Visible(line), StringComparison.Ordinal);
        Assert.DoesNotContain("=", SiteSweep.Visible(line), StringComparison.Ordinal);

        Assert.Equal("Run", SinglePageApp.RouteName("/screens/run/{night?}"));
        Assert.Equal("Paper trading", SinglePageApp.RouteName(SinglePageApp.PaperServerPattern));
        Assert.Equal("A stock's chart, weekly", SinglePageApp.RouteName("/screens/chart/{ticker} weekly"));
        Assert.Equal("Quotes for its ticker", SinglePageApp.RouteName(SinglePageApp.QuoteRoute + "{ticker}"));
        Assert.Equal("Taken exit for its ticker for its taken at", SinglePageApp.RouteName(SinglePageApp.ExitPostRoute + "{ticker}/{takenAt}"));

        foreach (var text in new[] { "Paper trading (#/paper/rule/drift/revision-1)", "the view page=2, tab=not-placed", "/screens/run/{night?}" })
        {
            Assert.NotEmpty(SiteSweep.Leftovers("<td>" + text + "</td>"));
        }

        Assert.Empty(SiteSweep.Leftovers("<td>A stock's chart, weekly; 2 + 2 = 4; see https://example.com/a?x=1&amp;y=2 and Open the page</td>"));
    }

    // A release's guidance passage and the sweep's own findings quote what their source wrote, and are read for no token; the
    // same words in a page's own prose are.
    // see: The sweep's checks of a page's words leave the text it quotes from a release and its own findings as written
    [Fact]
    public void TheSweepLeavesQuotedReleaseTextAndItsOwnFindingsAsWritten()
    {
        Assert.Empty(SiteSweep.Leftovers("<p class=\"guidance-passage\">2026 Outlook: ($ in millions, except per share data)</p>"));
        Assert.Empty(SiteSweep.Leftovers("<ul class=\"guidance-passage\"><li>Cash Cost of Production - $ per tonne</li></ul>"));
        Assert.Empty(SiteSweep.Leftovers("<li data-kind=\"token\" data-index=\"\">Run (#/run/): it draws \"revenues of $2089 million and small_over_large\": a dollar figure without its thousands comma</li>"));
        Assert.Empty(SiteSweep.Leftovers("<p>As its release put it, <q>raising full year non-GAAP TM$ guidance</q>.</p>"));
        Assert.Empty(SiteSweep.Leftovers("<li data-kind=\"state\" data-index=\"S&amp;P 500\">Run (#/run/): the open trade DCI is drawn with its stop at none, and its account sells it by $1656.6947</li>"));
        Assert.Empty(SiteSweep.Leftovers("<blockquote class=\"guidance release-opening\" data-accepted=\"2026-11-02\"><p class=\"guidance-heading\">Results</p><p>Earnings Per Share ($ millions, except per share amounts)</p></blockquote>"));

        Assert.Single(SiteSweep.Leftovers("<p class=\"prose\">2026 Outlook: ($ in millions, except per share data)</p>"));
        Assert.Single(SiteSweep.Leftovers("<p class=\"guidance-passage\">($ in millions)</p><p class=\"prose\">revenues of $2089 million</p>"));
        Assert.Single(SiteSweep.Leftovers("<li data-kind=\"time\">small_over_large</li>"));
    }

    // UNP's short version wrote "$2089 million": the page draws a written dollar figure of four digits or more with its thousands
    // comma, the figure unchanged, so the word check finds nothing on it; three digits, a comma already there and the decimals
    // are left as written.
    [Fact]
    public void AWrittenDollarFigureIsDrawnWithItsThousandsComma()
    {
        var drawn = new EquityBrief.Web.Marks.MarkRenderer().WrittenSection("UNP", new("The short version", "Total operating revenues of $2089 million and $2089.5 a share [N].", new DateOnly(2026, 10, 24), "a writer", []), []);

        Assert.Contains("Total operating revenues of $2,089 million and $2,089.5 a share", drawn, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.Leftovers(drawn));
        Assert.Equal("$950, $12,500, $1,234,567 and $1,000.25", EquityBrief.Web.Marks.MarkRenderer.DollarsGrouped("$950, $12,500, $1234567 and $1000.25"));
    }

    // Each main screen but Run and the three Homes whose drawing after the night took past the limit is drawn again, and held to
    // the limit by that second drawing with its first beside it: slow only where the second is past it too or it did not draw
    // again, and slow by its first where the sweep stopped before drawing it again; one first drawn within it is not drawn again.
    // Run's and each Home's drawing, the four of last night's sweep, are each kept as information whatever they took. Every page
    // first drawn past 10 seconds, a main screen by its drawing and any other by its first answer, is kept for later once at its
    // slowest, which fails nothing.
    // see: The sweep holds Run and the three Homes to 3 seconds by the page opened, and fails a page drawn before the last job ended
    // see: A main screen is held to 3 seconds as drawn again with nothing else running, and a page first drawn past 10 seconds is kept for later
    [Fact]
    public void AMainScreenDrawnPastTheLimitIsHeldByItsDrawingAgainAndAPageFirstDrawnPastTenSecondsIsKeptForLater()
    {
        (string, TimeSpan)[] main =
        [
            ("#/run/", TimeSpan.FromSeconds(44.7)), ("#/", TimeSpan.FromSeconds(16.1)), ("#/?universe=400", TimeSpan.FromSeconds(11.8)), ("#/?universe=600", TimeSpan.FromSeconds(1.2)),
            ("#/marking", TimeSpan.FromSeconds(21.5)), ("#/plans?universe=600", TimeSpan.FromSeconds(3.7)), ("#/history", TimeSpan.FromSeconds(3.0)),
        ];

        Assert.Equal(["#/", "#/?universe=400", "#/?universe=600", "#/run/"], SiteSweep.HeldByTheirAnswer);
        Assert.Equal(["#/marking", "#/plans?universe=600"], SiteSweep.DrawnAgainAsked(main, NoneOpened));

        (string, TimeSpan)[] again = [("#/marking", TimeSpan.FromSeconds(1.4)), ("#/plans?universe=600", TimeSpan.FromSeconds(3.6))];
        var found = SiteSweep.DrawnSlow(main, again, alone: true, stopped: false, NoneOpened);

        Assert.Equal([SiteSweepResult.Drawn, SiteSweepResult.Slow], found.Select(finding => finding.Kind));
        Assert.Equal("Marking: it took 21.5 seconds as first drawn after the night, and 1.4 seconds with nothing else running", SiteSweepResult.Line(found[0]));
        Assert.Equal("it took 3.6 seconds to answer with nothing else running, past the 3 allowed, and 3.7 seconds as first drawn after the night", found[1].Words);
        Assert.Equal("S&P 600", found[1].Index);

        var notAgain = SiteSweep.DrawnSlow(main, [again[0]], alone: false, stopped: false, NoneOpened);

        Assert.Equal("it took 21.5 seconds as first drawn after the night, and 1.4 seconds while another run still went on", notAgain[0].Words);
        Assert.Equal("it took 3.7 seconds as first drawn after the night, past the 3 allowed, and did not answer when drawn again", notAgain[1].Words);

        var stopped = SiteSweep.DrawnSlow(main, [], alone: true, stopped: true, NoneOpened);

        Assert.All(stopped, finding => Assert.Equal(SiteSweepResult.Slow, finding.Kind));
        Assert.Equal("it took 21.5 seconds as first drawn after the night, past the 3 allowed, and the sweep stopped before drawing it again", stopped[0].Words);

        var drawn = SiteSweep.DrawnTimes(main);

        Assert.Equal(4, drawn.Count);
        Assert.All(drawn, finding => Assert.Equal(SiteSweepResult.Drawn, finding.Kind));
        Assert.Equal("drawn in the background after the night in 44.7 seconds", drawn.Single(finding => finding.Page.StartsWith("Run", StringComparison.Ordinal)).Words);

        SiteSweep.Drawn Asked(string address, double seconds) => new(address, "S&P 500", string.Empty, 200, string.Empty, TimeSpan.FromSeconds(seconds), true);

        var later = SiteSweep.Later(main, [Asked("#/marking", 0.1), Asked("#/chart/A", 12.3), Asked("#/chart/B", 9.9)]);

        Assert.Equal(["Run", "Home", "Home", "Marking", "A"], later.Select(finding => SiteSweepResult.NameOf(finding.Page).Split(' ')[0]));
        Assert.All(later, finding => Assert.Equal(SiteSweepResult.Later, finding.Kind));
        Assert.Equal("it took 21.5 seconds as first drawn after the night, past the 10 kept for later", later[3].Words);
        Assert.Equal(SiteSweepResult.Clean, SiteSweepResult.OutcomeOf([found[0], .. drawn, .. later]));
        Assert.Equal(SiteSweepResult.Found, SiteSweepResult.OutcomeOf([.. found, .. drawn, .. later]));
    }

    static readonly HashSet<string> NoneOpened = new(StringComparer.Ordinal);

    // A night's Home, Plans and Run opened by its date, past the limit as drawn after the night, are held by the page opened and
    // never drawn again, as Run and the Homes are; one the sweep did not open is drawn again, and so is every other main screen
    // whatever it opened. Their drawings are one line a kind of page and an index, its slowest night named with how many.
    // see: An earlier night's Home, Plans and Run are held to 3 seconds by the page opened as Run and the Homes are
    [Fact]
    public void ANightsPagesOpenedByTheirDateAreHeldByTheirAnswerAndTheirDrawingsAreOneLineAKind()
    {
        (string, TimeSpan)[] main =
        [
            ("#/run/2026-11-20", TimeSpan.FromSeconds(9.2)), ("#/run/2026-11-23", TimeSpan.FromSeconds(4.6)), ("#/home/2026-11-20", TimeSpan.FromSeconds(7.3)),
            ("#/night/2026-11-20?universe=400", TimeSpan.FromSeconds(6.4)), ("#/night/2026-11-23?universe=400", TimeSpan.FromSeconds(2.1)), ("#/marking", TimeSpan.FromSeconds(4)),
        ];
        var opened = main.Select(one => one.Item1).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(["#/marking"], SiteSweep.DrawnAgainAsked(main, opened));
        Assert.Equal(["Marking (#/marking)"], SiteSweep.DrawnSlow(main, [], alone: true, stopped: false, opened).Select(finding => finding.Page));

        opened.Remove("#/run/2026-11-20");

        Assert.Equal(["#/run/2026-11-20", "#/marking"], SiteSweep.DrawnAgainAsked(main, opened));

        Assert.Equal(
            [("#/run/2026-11-20", "S&P 500"), ("#/run/2026-11-23", "S&P 500"), ("#/home/2026-11-20", "S&P 500"), ("#/night/2026-11-20?universe=400", "S&P 400"), ("#/night/2026-11-23?universe=400", "S&P 400")],
            SiteSweep.NightsPages(main));

        var drawn = SiteSweep.DrawnTimes(main);

        Assert.All(drawn, finding => Assert.Equal(SiteSweepResult.Drawn, finding.Kind));
        Assert.Equal(
            [
                "Run, S&P 500: 2 nights drawn in the background after the night, the slowest, of 20 Nov, in 9.2 seconds",
                "An earlier night's Home, S&P 500: 1 night drawn in the background after the night, the slowest, of 20 Nov, in 7.3 seconds",
                "An earlier night's Plans, S&P 400: 2 nights drawn in the background after the night, the slowest, of 20 Nov, in 6.4 seconds",
            ],
            drawn.Select(SiteSweepResult.Line));
    }

    // Each night's Home, Plans and Run among the main screens is opened by the sweep of every page whether or not a page it
    // follows links it, and held as any page is: a word the code keeps on an earlier night's Run, which no page followed links, is
    // found and its time is its answer's. A sweep of the main pages opens none of them.
    // see: An earlier night's Home, Plans and Run are held to 3 seconds by the page opened as Run and the Homes are
    [Fact]
    public async Task TheSweepOfEveryPageOpensEachNightsHomePlansAndRun()
    {
        using var store = SweptNight();
        const string Earlier = "#/run/" + IndexNight;
        (string, TimeSpan)[] main = [("#/", TimeSpan.FromSeconds(1)), (Earlier, TimeSpan.FromSeconds(9)), ("#/home/" + IndexNight, TimeSpan.FromSeconds(9)), ("#/night/" + IndexNight + "?universe=400", TimeSpan.FromSeconds(9))];

        Task<(int, string)> Planted(string route, int status, string body) =>
            Task.FromResult((status, route.StartsWith("/screens/run/" + IndexNight, StringComparison.Ordinal) ? body + "<p>small_over_large</p>" : body));

        Assert.DoesNotContain((await SweepAsync(store)).Pages, page => page.Address == Earlier);

        var sweep = await SweepAsync(store, Planted, nights: main);

        Assert.All(main, one => Assert.Contains(sweep.Pages, page => page.Address == one.Item1 && page.Status == 200));
        Assert.Contains(sweep.Findings, finding => finding.Kind == SiteSweepResult.Tokens && finding.Page == $"Run ({Earlier})" && finding.Index == "S&P 500");
        Assert.Empty(SiteSweep.DrawnAgainAsked(main, sweep.Pages.Select(page => page.Address).ToHashSet(StringComparer.Ordinal)));

        var mainAlone = await SweepAsync(store, Planted, mainPages: true, nights: main);

        Assert.DoesNotContain(mainAlone.Pages, page => page.Address == Earlier || page.Address.StartsWith("#/home/", StringComparison.Ordinal));
    }

    // A page answering with a drawing made before the last job finished is a fault; one drawn in the job's last second or after it
    // is none, and so is a page carrying no drawing's line.
    // see: The sweep holds Run and the three Homes to 3 seconds by the page opened, and fails a page drawn before the last job ended
    [Fact]
    public void APageDrawnBeforeTheLastJobFinishedIsStale()
    {
        var ended = new DateTimeOffset(2026, 12, 9, 4, 30, 12, 700, TimeSpan.Zero);

        SiteSweep.Drawn Page(string? at) => new(
            "#/run/",
            string.Empty,
            string.Empty,
            200,
            (at is null ? string.Empty : $"<p class=\"page-earlier stands\" data-drawn-at=\"{at}\" data-stands=\"true\">Drawn at 11:30 pm. Nothing has changed since.</p>") + "<section>Run</section>",
            TimeSpan.FromSeconds(0.1),
            true);

        var stale = SiteSweep.Stale(Page("2026-12-09T04:30:11Z"), ended);

        Assert.NotNull(stale);
        Assert.Equal(SiteSweepResult.Stale, stale.Kind);
        Assert.Equal("Run: it answered with a drawing made before the last job finished, so it may show figures that have changed since", SiteSweepResult.Line(stale));
        Assert.Null(SiteSweep.Stale(Page("2026-12-09T04:30:12Z"), ended));
        Assert.Null(SiteSweep.Stale(Page("2026-12-09T04:35:00Z"), ended));
        Assert.Null(SiteSweep.Stale(Page(null), ended));
    }
}
