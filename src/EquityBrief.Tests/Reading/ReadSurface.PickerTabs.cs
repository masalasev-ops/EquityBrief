using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Judge;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The AI stock picker's trades page draws every list a page of ten rows with one past night open at a time, read back over a
// constructed store of twelve nights; its own menu holds its three pages; and its old addresses open them.
// see: The AI stock picker's trades are drawn on Paper trading's own tab, every list paged at ten rows and one past night open at a time
public partial class ReadSurface
{
    // The rows this check reaches.
    internal static string[] PickerTabRows =>
    [
        CheckReach.Key("15.26 The AI stock picker", "Its own menu"),
        CheckReach.Key("15.26 The AI stock picker", "Its trades"),
    ];

    // Twelve nights from 2 Nov, two picks a night, each a close of 100 and a typical move of 2, so a range of 96 to 101; each opens
    // at 100.5 the session after its night, inside it, and closes at 101 every session after, so none reaches its take-profit of
    // 104 or its stop of 98 and each sells at its week's limit.
    static readonly DateOnly[] TabNights =
    [
        new(2026, 11, 2), new(2026, 11, 3), new(2026, 11, 4), new(2026, 11, 5), new(2026, 11, 6), new(2026, 11, 9),
        new(2026, 11, 10), new(2026, 11, 11), new(2026, 11, 12), new(2026, 11, 13), new(2026, 11, 16), new(2026, 11, 17),
    ];

    static readonly DateOnly[] TabSessions = [.. TabNights, new(2026, 11, 18), new(2026, 11, 19), new(2026, 11, 20)];

    static string TabTicker(int night, int rank) => string.Create(CultureInfo.InvariantCulture, $"{(char)('A' + night)}{(rank == 1 ? "X" : "Y")}");

    static TemporaryStore PickerTabsStore()
    {
        var store = new TemporaryStore().Migrated();
        static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        for (var night = 0; night < TabNights.Length; night++)
        {
            var on = Day(TabNights[night]);

            store.Execute(
                "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code) VALUES "
                + $"('judge-tabs-{on}', '{on}', 'v', 1, 20261124, 'picked', '{on}T23:00:00Z', '{on}T23:10:00Z', 500, 7, 2, 0, '', 'GSPC');");

            for (var rank = 1; rank <= 2; rank++)
            {
                var ticker = TabTicker(night, rank);

                store.Execute(
                    "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance) VALUES "
                    + $"('{on}', {rank}, 'judge-tabs-{on}', 'GSPC', '{ticker}', '1 week', '{JudgeMenu.Whole}', 'A reason.', '100', 2.0, '98', '104', NULL);");
                store.Execute(
                    "INSERT INTO judge_fact (index_code, session_date, ticker, version, fields, row_text, sheet_text, written_at, run_id) VALUES "
                    + $"('GSPC', '{on}', '{ticker}', 'v', '{{}}', 'r', 's', '{on}T23:00:00Z', 'f');");
                store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('{ticker}', '{on}', 'atr14', 2.0, 14);");

                // Each pick's past cases, the first's a line of 48 cases and the second's too few to count.
                store.Execute(
                    "INSERT INTO picker_past_case (session_date, index_code, plan, ticker, cases, reached, mean, matched_on, run_id) VALUES "
                    + $"('{on}', 'GSPC', '{Core.Loop.PickerCases.PlanWords(Core.Loop.PickerCases.Hold, Core.Loop.PickerCases.Shape)}', '{ticker}', {(rank == 1 ? "48, 24, 0.5" : "NULL, NULL, NULL")}, 'rsi,return_quarter', 'judge-tabs-{on}');");

                var bars = TabSessions.Where(session => session >= TabNights[night]).Select(session => session == TabNights[night]
                    ? $"('{ticker}', '{Day(session)}', '100', '100', '100', '100', 1000, 'eod', '{Day(session)}T22:00:00Z')"
                    : $"('{ticker}', '{Day(session)}', '100.5', '101', '100', '101', 1000, 'eod', '{Day(session)}T22:00:00Z')");

                store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES " + string.Join(", ", bars) + ";");
            }
        }

        return store;
    }

    // Every list of the trades tab drawing more rows than a page holds, read off the page as drawn.
    static IReadOnlyList<(string List, int Rows)> UnpagedOn(string page) => SinglePageApp.UnpagedLists(page);

    [Fact]
    public async Task ThePickersTradesTabDrawsEveryListAPageOfTenRowsAndOnePastNightOpen()
    {
        using var store = PickerTabsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades"));
        var byNight = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-nights"));

        // Twenty-four picks over twelve nights: no list draws more than ten rows, and the past nights, a page of their own, say
        // the first ten of twelve, the newest open and the rest folded.
        Assert.Empty(UnpagedOn(page));
        Assert.Empty(UnpagedOn(byNight));
        Assert.DoesNotContain("data-list=\"nights\"", page, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/picker/nights?universe=500&account=record\">Night by night:", page, StringComparison.Ordinal);
        Assert.StartsWith("<section class=\"judge-trades\" data-index=\"GSPC\" data-account=\"record\" data-page=\"nights\">", byNight, StringComparison.Ordinal);
        Assert.Contains("<div class=\"ap-pager\" data-pager=\"nights\"><span data-count-of=\"picker-nights\" data-count=\"12\" data-count-shown=\"10\">1 to 10 of 12</span>", byNight, StringComparison.Ordinal);
        Assert.Equal(10, Regex.Count(byNight, "<details class=\"ap-night\" name=\"ap-night\" data-row "));
        Assert.Single(Regex.Matches(byNight, "<details class=\"ap-night\"[^>]* open>"));
        Assert.Contains("<details class=\"ap-night\" name=\"ap-night\" data-row data-row-of=\"picker-nights\" data-night=\"2026-11-17\" open>", byNight, StringComparison.Ordinal);

        // Each night's row: its picks as chips and its counts, the marks read off its run.
        Assert.Contains("<span class=\"d\">Tue 17 Nov</span><span class=\"chips\"><i>LX</i><i>LY</i></span><span class=\"r\">rated 7 worth buying · picked 2 ·", byNight, StringComparison.Ordinal);

        // Every pick stands in one list alone, worked from the store: 24 picks, each bought at 100.5 the session after its night.
        // How many the account's cash bought is read off its walk at a tenth of the account in one stock: two picks a night each
        // held its 5 days stand at most 10 open at once, which ten tenths fund, so all 24, of which the last three nights' 6 are
        // still open on the newest close of 20 Nov and 18 sold at their week's limit.
        var lists = Regex.Matches(page, "<section class=\"card\" data-list=\"(?<list>[a-z]+)\">(?<body>.*?)</section>", RegexOptions.Singleline).ToDictionary(match => match.Groups["list"].Value, match => match.Groups["body"].Value);

        string Heading(string list) => Regex.Match(lists[list], "<h2[^>]*>(.*?)</h2>").Groups[1].Value;

        Assert.Equal(["open", "waiting", "closed"], lists.Keys);
        Assert.Equal(("6 trades it still holds", "Nothing waiting", "18 trades it has sold"), (Heading("open"), Heading("waiting"), Heading("closed")));
        Assert.Equal((6, 10), (LinesOf(lists["open"], "open").Length, LinesOf(lists["closed"], "sold").Length));
        Assert.Equal(0, Regex.Count(lists["waiting"], "no cash at the open"));
        Assert.Equal(10, Regex.Count(lists["closed"], "<b data-why-sold data-as-worded>Reached its time limit</b>"));

        // Bought on 18, 17 and 16 Nov, two a day, and each day held counted from the day it was bought to 20 Nov, that day among them.
        Assert.Equal(["3", "3", "4", "4", "5", "5"], Regex.Matches(lists["open"], " \u00b7 day (\\d) of 5 \u00b7 ").Select(held => held.Groups[1].Value));

        // The account's statement row reads its walk: its six open trades; and its walk before the cap correction stands folded
        // beneath its lists, at the settings' fifth of the account, so it bought fewer of the 24 than the record's walk did.
        Assert.Contains("<span data-record-count>6 open, 18 closed</span>", page, StringComparison.Ordinal);
        Assert.Contains($"<b>{PickerAccounts.BeforeHeading}</b>", page, StringComparison.Ordinal);
        Assert.Contains("none: " + Core.Cards.PaperAccount.UnderTheCash, Regex.Match(page, "<details class=\"ap-before\".*?</details>", RegexOptions.Singleline).Value, StringComparison.Ordinal);

        // A list of more than ten is paged: the closed list's first ten fill its first page, and the past nights' second page
        // holds the two left, a night named in the address opening on its own page.
        Assert.Contains("<span data-count-of=\"picker-closed\" data-count=\"18\" data-count-shown=\"10\">1 to 10 of 18</span>", lists["closed"], StringComparison.Ordinal);

        var second = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-nights?nights=2"));
        var secondNights = Regex.Match(second, "<section class=\"card\" data-list=\"nights\">(?<body>.*?)</section>", RegexOptions.Singleline).Groups["body"].Value;

        Assert.Contains("<span data-count-of=\"picker-nights\" data-count=\"12\" data-count-shown=\"2\">11 to 12 of 12</span>", secondNights, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(secondNights, "<details class=\"ap-night\""));
        Assert.Single(Regex.Matches(secondNights, " open>"));
        Assert.Contains("data-night=\"2026-11-03\" open>", secondNights, StringComparison.Ordinal);

        var named = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-nights?night=2026-11-02"));

        Assert.Contains("<span data-count-of=\"picker-nights\" data-count=\"12\" data-count-shown=\"2\">11 to 12 of 12</span>", named, StringComparison.Ordinal);
        Assert.Contains("<details class=\"ap-night\" name=\"ap-night\" data-row data-row-of=\"picker-nights\" data-night=\"2026-11-02\" open>", named, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(named, "<details class=\"ap-night\"[^>]* open>"));
        Assert.Equal(2, Regex.Count(Regex.Match(named, "data-night=\"2026-11-02\" open>.*?(?=<details class=\"ap-night\"|</div></section>)", RegexOptions.Singleline).Value, "<article class=\"home-idea judge-card\""));

        // The trades page is the picker's own, under no tab strip.
        Assert.StartsWith("<section class=\"judge-trades\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("folder-tabs", page, StringComparison.Ordinal);

        // The picks page: the picker's own, under no tab strip either.
        Assert.DoesNotContain("folder-tabs", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge")), StringComparison.Ordinal);
    }

    // The trained partner as an account of its own over the twelve nights: each night its first pick the picker's own first
    // and its second the night before's second, so one in common a night, outlined on both sides. Its account is a choice on
    // the trades page, its tile and its line beside the picker's, and the picker against it not told apart before each side
    // has closed 300 trades. Chosen, its trades are its own: each bought within its range at the next open and stopped 2
    // typical daily moves under the price paid, its two-week time limit selling it, and none of them a rules' trade.
    // see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
    [Fact]
    public async Task TheTrainedPartnerIsAnAccountOfItsOwnOnThePickersTradesPage()
    {
        using var store = PickerTabsStore();

        for (var night = 0; night < TabNights.Length; night++)
        {
            var on = TabNights[night].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var second = TabTicker(Math.Max(0, night - 1), 2);

            store.Execute($"INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) VALUES ('{on}', 'GSPC', 1, '{TabTicker(night, 1)}', 2.0, '100', 2.0, 'fit', 'partner-account', '{on}T23:20:00Z'), ('{on}', 'GSPC', 2, '{second}', 1.0, '{(night == 0 ? "100" : "101")}', 2.0, 'fit', 'partner-account', '{on}T23:20:00Z');");
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades"));

        Assert.Contains("<a class=\"st-rule\" href=\"#/picker/trades?universe=500&account=partner\">The trained partner, kept on paper to compare</a>", page, StringComparison.Ordinal);
        // The page says whose picks its trades are: the local model's on the picker's own account alone.
        Assert.Contains(SinglePageApp.PickerTradesLede, page, StringComparison.Ordinal);
        Assert.DoesNotContain(SinglePageApp.OtherTradesLede, page, StringComparison.Ordinal);

        var partners = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades?account=partner"));

        Assert.Contains(SinglePageApp.OtherTradesLede, partners, StringComparison.Ordinal);
        Assert.DoesNotContain("local model's picks", partners, StringComparison.Ordinal);
        // The partner is a row of the accounts' statement, set against the picker's beside it.
        Assert.Matches("<tr data-statement=\"The trained partner, kept on paper to compare\" data-adds=\"yes\" data-account=\"partner\">", page);
        // The partner stays as the yardstick, labelled as what it found.
        // see: What it learns says the two verdicts in plain words and marks a picker rule resting on market-wide readings alone
        Assert.Contains("its own top 5 a night by its score. If the picker cannot beat it, the AI adds nothing over plain statistics, which found nothing beyond luck in choosing stocks</span>", page, StringComparison.Ordinal);
        // The scoreboard counts every pick whose walk has ended by the newest close of 20 Nov: the picker's week-long picks of
        // the nine nights from 2 to 12 Nov, 18, and the partner's two-week picks of the four nights from 2 to 5 Nov, 8.
        Assert.Contains(
            "data-versus data-verdict=\"Not told apart yet\" data-record-count>AI against statistics only, each pick measured on its own: <b>Not told apart yet</b>, 18 and 8 of 300 closed picks each.",
            page,
            StringComparison.Ordinal);
        // The chart draws the partner's line fifth, in its own colour, whichever lines before it hold no session.
        (DateOnly, decimal)[] moving = [(TabNights[0], 100m), (TabNights[1], 103m)];
        var chart = SinglePageApp.JudgeChart([new("AI stock picker", moving), new("The rules' trades", []), new("Random picks", moving), new("The index", []), new("The trained partner", moving)], [], "chart");

        Assert.Equal(
            ["0 AI stock picker", "2 Random picks", "4 The trained partner"],
            Regex.Matches(chart, "<li class=\"judge-key-([0-9])\">([^:<]+):").Select(match => match.Groups[1].Value + " " + match.Groups[2].Value));
        Assert.Contains("<polyline class=\"judge-line judge-line-4\"", chart, StringComparison.Ordinal);
        Assert.Contains("data-region=\"trades-chart\"><div class=\"card-h\"><div><div class=\"lbl\">Its account over time</div><h2>The picker against statistics only, the rules, random picks and the index</h2>", page, StringComparison.Ordinal);
        Assert.Contains("<span class=\"d\">Tue 17 Nov</span><span class=\"chips\"><i class=\"both\">LX</i><i>LY</i></span><span class=\"chips beside\" data-beside=\"2\"><em>The trained partner</em><i class=\"both\">LX</i><i>KY</i></span><span class=\"r\">1 in common · rated 7 worth buying · picked 2 ·", WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-nights")), StringComparison.Ordinal);

        var partner = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades?account=partner"));
        var partnerNights = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-nights?account=partner"));
        var lists = Regex.Matches(partner, "<section class=\"card\" data-list=\"(?<list>[a-z]+)\">(?<body>.*?)</section>", RegexOptions.Singleline).ToDictionary(match => match.Groups["list"].Value, match => match.Groups["body"].Value);
        string[] its = [.. TabNights.Select((_, night) => TabTicker(night, 1)).Concat(TabNights.Select((_, night) => TabTicker(Math.Max(0, night - 1), 2))).Distinct()];

        Assert.Contains("data-account=\"partner\"", partner, StringComparison.Ordinal);
        Assert.Matches("<tr data-statement=\"The trained partner, kept on paper to compare\" data-adds=\"yes\" data-account=\"partner\" class=\"sel\">(?:(?!</tr>).)*?aria-current=\"true\"", partner);
        var listed = Regex.Matches(lists["open"] + lists["waiting"] + lists["closed"], "<a (?:class=\"name-link\" )?href=\"#/chart/([A-Z]+)[?\"]");

        Assert.NotEmpty(listed);
        Assert.All(listed, match => Assert.Contains(match.Groups[1].Value, its));
        Assert.Contains("The trained partner, kept on paper to compare, its picks on their own:", partner, StringComparison.Ordinal);

        // LX, its first pick of 17 Nov, bought at 100.50 at the next open inside its range and stopped 4.00 under it: its risk
        // of 1% of $100,000 would buy 250 shares, so the tenth of the account caps it at 10,000 / 100.50 = 99 shares, $9,949.50,
        // risking 99 x 4.00 = $396. Its bar runs the $12.00 from $96.50 to $108.50, its buy 4.00 along it, a third of the way, and the
        // last close of $101.00 4.50 along it, three eighths of the way.
        // see: One bar draws a trade between its stop and its take-profit on every page that shows one
        var lx = Assert.Single(LinesOf(lists["open"], "open"), line => line.Contains(">LX<", StringComparison.Ordinal));

        Assert.Contains("<b data-fact=\"shares\">99 shares</b> bought at $100.50, last close $101.00 \u00b7 day 3 of 10 \u00b7 stop fixed \u00b7 at risk if sold at its stop $396", lx, StringComparison.Ordinal);
        Assert.Contains("data-pk-cost=\"9949.50\" data-fact=\"cost\">$9,950</span>", lx, StringComparison.Ordinal);
        Assert.Contains("stop <b class=\"loss\" data-fact=\"stop\">$96.50</b>", lx, StringComparison.Ordinal);
        Assert.Contains("take-profit <b class=\"gain\" data-fact=\"take-profit\">$108.50</b>", lx, StringComparison.Ordinal);
        Assert.Contains("<i class=\"ot-buy\" style=\"left:33.3%\"></i><i class=\"ot-now\" style=\"left:37.5%\"></i>", lx, StringComparison.Ordinal);
        Assert.DoesNotContain("rated 7 worth buying", partnerNights, StringComparison.Ordinal);

        // Why it picked one is code's sentence and no model's, so it is the page's own words and takes the partner's one name.
        Assert.Contains("Picked 17 Nov: The trained partner scored it 1st of the index's members that night, by its fit on the index's own history. <a", lx, StringComparison.Ordinal);
        Assert.Contains("Picked 17 Nov: Statistics only, no AI scored it 1st of", EquityBrief.Web.Marks.PageWords.Sent(lx), StringComparison.Ordinal);

        // Its night's cards are its own, saying code worked each and no model wrote a word of it.
        Assert.Contains("<article class=\"partner-pick\" data-ticker=\"LX\" data-rank=\"1\"><p class=\"lbl\">Pick 1 of 2 on the night of 17 Nov · The trained partner</p>", partnerNights, StringComparison.Ordinal);
        Assert.Contains("Code worked it; no model was asked.", partnerNights, StringComparison.Ordinal);
        Assert.DoesNotContain("as your local model wrote it", partner + partnerNights, StringComparison.Ordinal);
    }

    // The read-only copy, which holds no page of the AI stock picker's, draws neither its box nor a line to its pages.
    [Fact]
    public void TheReadOnlyCopyDrawsNoLineToThePickersPages()
    {
        var open = new DateOnly(2026, 11, 18);

        foreach (var line in new[] { SinglePageApp.PickerTonightBox(3, open, Universes.Large), SinglePageApp.PickerTonightBox(null, null, Universes.Large), SinglePageApp.PickerNightBox(2, open, Universes.Large), SinglePageApp.PickerNotRunBox("#/run/?row=proof", Universes.Large), SinglePageApp.PickerPaperLine(Universes.Large) })
        {
            Assert.Equal("<p>the page</p>", EquityBrief.Web.Cloudflare.SiteCopy.Clean(line + "<p>the page</p>"));
        }
    }

    // A list of more than ten is found by its rows and by its lines alike; the open trades, whole on the page however many they are, are
    // not, and neither are the rows of the account as it stood before the cap correction, folded beneath the finished ones.
    [Fact]
    public void TheUnpagedListCheckFindsAListPastTenRows()
    {
        var rows = string.Concat(Enumerable.Repeat("<tr data-row><td>X</td></tr>", 11));
        var lines = string.Concat(Enumerable.Repeat("<div class=\"pk-line\" role=\"row\" data-row data-row-of=\"picker-closed\"></div>", 11));
        var nights = string.Concat(Enumerable.Repeat("<details class=\"ap-night\" name=\"ap-night\" data-row data-night=\"2026-11-02\"></details>", 10));
        var before = $"<details class=\"ap-before\" data-before><table>{rows}</table></details>";

        static string List(string named, string body) => $"<section class=\"card\" data-list=\"{named}\">{body}</section>";

        Assert.Equal([("waiting", 11)], UnpagedOn(List("open", rows) + List("waiting", $"<table>{rows}</table>") + List("nights", nights)));
        Assert.Equal([("closed", 11)], UnpagedOn(List("open", lines) + List("closed", lines + before)));
        Assert.Empty(UnpagedOn(List("open", lines) + List("closed", nights + before)));
    }

    // The AI stock picker's own menu sits between Paper trading and the Improvement loop with its four pages, Records holds no
    // entry of it, and the four old addresses open the picker's pages: #/tonight/ai and #/judge its
    // picks, #/paper/ai its trades and #/picker/DATE that night among its past nights, a page of their own, each sent
    // on before the routes are read; Tonight and Paper trading draw no AI tab, each with its one line to the picker's pages.
    // see: The AI stock picker has a menu of its own, and Tonight and Paper trading show the rules alone
    [Fact]
    public async Task ThePickersMenuHoldsItsFourPagesAndItsOldAddressesOpenThem()
    {
        using var store = PickerTabsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var shell = await client.GetStringAsync("/");
        var script = Regex.Replace(shell, @"\s+", " ");

        Assert.Equal(("#/picker", "#/picker/trades", "#/picker/nights", "#/picker/learns"), (SinglePageApp.PickerTabRoute, SinglePageApp.PickerTradesRoute, SinglePageApp.PickerNightsRoute, SinglePageApp.PickerLearnsRoute));
        Assert.Contains(
            $"<a href=\"{SinglePageApp.PaperMineRoute}\" data-view=\"paper-mine\">Your trades</a><a href=\"{SinglePageApp.PaperSizeRoute}\" data-view=\"paper-size\">Account size and risk</a><a href=\"{SinglePageApp.OlderRoute}\" data-view=\"paper-older\">Older versions</a></div></div><div class=\"m-group\" data-group=\"picker\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">AI stock picker</button><div class=\"m-drop\">"
            + $"<a href=\"#/picker\" data-view=\"picker\">Latest picks</a><a href=\"#/picker/trades\" data-view=\"picker-trades\">Its trades</a><a href=\"#/picker/changed\" data-view=\"picker-changed\">What changed since yesterday</a><a href=\"#/picker/nights\" data-view=\"picker-nights\">Night by night</a><a href=\"#/picker/learns\" data-view=\"picker-learns\">What it learns</a></div></div><div class=\"m-group\" data-group=\"loop\">",
            shell,
            StringComparison.Ordinal);

        var records = Regex.Match(shell, "<div class=\"m-group\" data-group=\"records\">.*?</div></div>", RegexOptions.Singleline).Value;

        Assert.Contains(">History<", records, StringComparison.Ordinal);
        Assert.DoesNotContain("Past picks", records, StringComparison.Ordinal);
        Assert.DoesNotContain("AI stock picker", records, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(shell, ">AI stock picker<"));

        Assert.Contains("if (path === '#/judge' || path === '#/tonight/ai') { path = '#/picker'; history.replaceState(null, '', path + (query ? '?' + query : '')); }", script, StringComparison.Ordinal);
        Assert.Contains("} else if (path === '#/paper/ai') { path = '#/picker/trades'; history.replaceState(null, '', path + (query ? '?' + query : '')); }", script, StringComparison.Ordinal);
        Assert.Contains($"}} else if (path.startsWith('#/picker/') && path !== '#/picker/trades' && path !== '#/picker/learns' && path !== '#/picker/nights' && path !== '#/picker/changed') {{ query = (query ? query + '&' : '') + '{JudgeTradesLink.NightKey}=' + encodeURIComponent(path.slice('#/picker/'.length)); path = '#/picker/nights'; history.replaceState(null, '', path + '?' + query); }}", script, StringComparison.Ordinal);
        Assert.Contains("} else if (path === '#/picker/nights') { view = 'picker-nights'; const nights = await fetch('/screens/judge-nights' + (query ? '?' + query : ''));", script, StringComparison.Ordinal);
        Assert.Contains("if (path === '#/picker') { view = 'picker'; const judge = await fetch('/screens/judge' + (query ? '?' + query : ''));", script, StringComparison.Ordinal);
        Assert.Contains("} else if (path === '#/picker/trades') { view = 'picker-trades'; const trades = await fetch('/screens/judge-trades' + (query ? '?' + query : ''));", script, StringComparison.Ordinal);
        Assert.Contains("} else if (path === '#/picker/learns') { view = 'picker-learns'; const learns = await fetch('/screens/picker-learns' + (query ? '?' + query : ''));", script, StringComparison.Ordinal);
        Assert.True(script.IndexOf("path = '#/picker/trades';", StringComparison.Ordinal) < script.IndexOf("if (path === '#/picker') {", StringComparison.Ordinal), "The old addresses are sent on before the routes are read.");

        // Plans and Paper trading draw no AI tab: Plans' box says the picker picked the newest night's two, and Paper trading's line says
        // where its trades are.
        var tonight = await client.GetStringAsync("/screens/tonight");
        var paper = await client.GetStringAsync("/screens/paper");

        foreach (var drawn in new[] { tonight, paper })
        {
            Assert.DoesNotContain("folder-tabs", drawn, StringComparison.Ordinal);
            Assert.DoesNotContain("data-tab=\"ai\"", drawn, StringComparison.Ordinal);
            Assert.DoesNotContain("The AI stock picker's picks", drawn, StringComparison.Ordinal);
        }

        // The night's run stored no time it finished, so the box names no open.
        Assert.Contains("<a class=\"g-tile g-ai\" href=\"#/picker?universe=500\" data-glance=\"picker\" data-picker-box=\"tonight\" data-picked=\"2\"><span class=\"g-k\">AI stock picker</span><span class=\"g-v small\">2 picks</span><span class=\"g-s\">Picked tonight. See its picks.</span></a>", tonight, StringComparison.Ordinal);
        Assert.Contains("<p class=\"picker-line\" data-picker-line=\"paper\">The AI stock picker's trades are on <a href=\"#/picker/trades?universe=500\">its own page</a>.</p>", paper, StringComparison.Ordinal);
    }
}
