using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Loop;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: the month's changes read back over a constructed store on each of the three indices, whole and under each
// strategy's pill: every stored row of the run drawn once, a tested change as a row of its own strategy and a search that found
// nothing named in that strategy's one line; each count on the card the stored rows' own and the funnel's; the choice kept in
// the address; and the sweep finding a count or a name that differs from the rows stored.
// see: The month's changes stand grouped by strategy under its pills and a search that found nothing is a name in its strategy's one line
public partial class ReadSurface
{
    // Beside the month every strategy holds: the breakout's searches that found nothing of four kinds, ranks running on and ranks
    // that do not; a second change of the pullback's beside two searches of the same kind; and a family no page of the loop draws.
    static async Task<TemporaryStore> MonthGroupsStore()
    {
        var store = await LoopRedesignStore();

        foreach (var (index, _) in ThreeIndices)
        {
            foreach (var (family, proposal, words, adjusted) in new (string, string, string?, string)[]
            {
                ("breakout", "winners against losers, ranked 3", null, "1"),
                ("breakout", "winners against losers, ranked 2", null, "1"),
                ("breakout", "the autopsy's exit, ranked 3", null, "1"),
                ("breakout", "the autopsy's exit, ranked 1", null, "1"),
                ("breakout", "the idea generator, ranked 2", null, "1"),
                ("breakout", "the learned score, ordering the list", null, "1"),
                ("pullback", "winners against losers, ranked 1", null, "1"),
                ("pullback", "winners against losers, ranked 2", "also requires beta at or under 1.5", "0.05"),
                ("pullback", "winners against losers, ranked 3", null, "1"),
                ("fundamentals", "the grid", "a family the loop's pages draw nothing of", "0.001"),
            })
            {
                store.Execute(
                    "INSERT INTO loop_proposal (run_id, index_code, family, proposal, words, current_words, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, detectable, stable_folds, passed, finding, change) "
                    + $"VALUES ('{RedesignRun(index, "2026-10")}', '{index}', '{family}', '{Literal(proposal)}', {(words is null ? "NULL" : $"'{Literal(words)}'")}, 'today', 'risks', 400, 19, {adjusted}, 0, 1, 5, 3, 1, 1, 0.1, 3, 0, NULL, NULL);");
            }
        }

        return store;
    }

    sealed record MonthGroupRead(string Family, string Head, int Tested, string[] Rows, string[] Quiet, string Words);

    static string PlainText(string html) => Regex.Replace(Regex.Replace(WebUtility.HtmlDecode(html), "<[^>]+>", " "), "\\s+", " ").Trim();

    static string MonthCard(string page) => Regex.Match(page, "<section[^>]*data-card=\"loop-month\".*?(?=<section[^>]*data-card=|$)", RegexOptions.Singleline).Value;

    static MonthGroupRead[] MonthGroupsOf(string page) =>
    [
        .. Regex.Matches(MonthCard(page), "<section class=\"month-group\" data-month-group=\"(?<family>[a-z]+)\" data-tested=\"(?<tested>\\d+)\".*?</section>", RegexOptions.Singleline).Select(group => new MonthGroupRead(
            group.Groups["family"].Value,
            PlainText(Regex.Match(group.Value, "<p class=\"month-group-head\".*?</p>", RegexOptions.Singleline).Value),
            int.Parse(group.Groups["tested"].Value, System.Globalization.CultureInfo.InvariantCulture),
            [.. Regex.Matches(group.Value, "<tr data-row-of=[^>]* data-proposal=\"([^\"]+)\"").Select(row => WebUtility.HtmlDecode(row.Groups[1].Value))],
            [.. Regex.Matches(group.Value, " data-search=\"([^\"]+)\"").SelectMany(one => WebUtility.HtmlDecode(one.Groups[1].Value).Split('|'))],
            PlainText(Regex.Match(group.Value, "<p class=\"month-quiet\".*?</p>", RegexOptions.Singleline).Value))),
    ];

    static (string Pill, int Count, string To, bool Chosen)[] MonthPillsOf(string page) =>
    [
        .. Regex.Matches(Regex.Match(page, "<nav class=\"strategy-pills month-pills\".*?</nav>", RegexOptions.Singleline).Value, "<a href=\"(?<to>[^\"]+)\" data-pill=\"(?<pill>[a-z]+)\"[^>]* data-count=\"(?<count>\\d+)\"(?<rest>[^>]*)>(?<words>.*?)</a>", RegexOptions.Singleline)
            .Select(pill =>
            {
                Assert.EndsWith(" " + pill.Groups["count"].Value, PlainText(pill.Groups["words"].Value), StringComparison.Ordinal);

                return (pill.Groups["pill"].Value, int.Parse(pill.Groups["count"].Value, System.Globalization.CultureInfo.InvariantCulture), WebUtility.HtmlDecode(pill.Groups["to"].Value), pill.Groups["rest"].Value.Contains("aria-current=\"true\"", StringComparison.Ordinal));
            }),
    ];

    [Fact]
    public async Task EveryStoredRowOfTheMonthIsDrawnOnceUnderItsStrategyAndEveryCountIsTheRowsOwnAndTheFunnels()
    {
        using var store = await MonthGroupsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var (index, word) in ThreeIndices)
        {
            var page = await client.GetStringAsync($"/screens/loop?universe={word}");
            var card = MonthCard(page);
            var groups = MonthGroupsOf(page);
            var stored = Query(store, $"SELECT family || '|' || (words IS NOT NULL) || '|' || proposal FROM loop_proposal WHERE run_id = '{RedesignRun(index, "2026-10")}' AND index_code = '{index}' AND family <> 'fundamentals';");

            // Sixteen rows stored: five changes tested and eleven searches that found nothing, each drawn once and under its own.
            Assert.Equal(16, stored.Count);
            Assert.Equal(
                stored.Order(StringComparer.Ordinal),
                groups.SelectMany(group => group.Rows.Select(row => $"{group.Family}|1|{row}").Concat(group.Quiet.Select(row => $"{group.Family}|0|{row}"))).Order(StringComparer.Ordinal));
            Assert.Equal(Regex.Count(card, "<tr data-row-of="), groups.Sum(group => group.Rows.Length));
            Assert.DoesNotContain("data-family=\"fundamentals\"", card, StringComparison.Ordinal);

            // The nearest strategy first, then those whose searches all found nothing, then the one nothing was tried for.
            Assert.Equal(["pullback", "breakout", "heavyweight", "quality", "drift", "dip", "improving"], groups.Select(group => group.Family));
            Assert.Equal(["the autopsy's exit, ranked 1", "winners against losers, ranked 2"], groups[0].Rows);

            // The pills in By strategy's order, the whole run's first, each with its own group's rows.
            var pills = MonthPillsOf(page);

            Assert.Equal(["all", .. LoopDecisions.LoopFamilies], pills.Select(pill => pill.Pill));
            Assert.Equal([5, 2, 1, 0, 0, 0, 1, 1], pills.Select(pill => pill.Count));
            Assert.Equal(["all"], pills.Where(pill => pill.Chosen).Select(pill => pill.Pill));
            Assert.All(pills.Skip(1), pill => Assert.Equal(groups.Single(group => group.Family == pill.Pill).Rows.Length, pill.Count));
            Assert.All(groups, group => Assert.Equal(group.Rows.Length, group.Tested));

            // The card's two counts are the funnel's, and its title's the first of them.
            static string Step(string page, string step) => Regex.Match(page, $"data-step=\"{step}\" data-count=\"(\\d+)\"").Groups[1].Value;

            Assert.Equal(("5", "11"), (Step(page, "real"), Step(page, "nothing")));
            Assert.Contains("data-summary data-tested=\"5\" data-searches=\"11\"", card, StringComparison.Ordinal);

            // The opening card counts the changes that were tested, and names the searches that tested none apart.
            Assert.Contains(">5 changes tested, 1 put to you, 6 strategies looked at. Another 11 searches found nothing better than today's rule, so they tested no change. ", WebUtility.HtmlDecode(page), StringComparison.Ordinal);
            Assert.Contains("October 2026's run: 5 changes tested, nearest the bar first", WebUtility.HtmlDecode(card), StringComparison.Ordinal);
            Assert.StartsWith(
                "5 changes were tested in the October 2026 run, every one listed. Another 11 searches looked for something better than today's rule and found nothing, so they tested no change; each strategy names its own below. A change needed a chance of luck of about 1 in 240 or rarer and all four checks.",
                PlainText(Regex.Match(card, "<p class=\"card-summary\".*?</p>", RegexOptions.Singleline).Value),
                StringComparison.Ordinal);

            // Each group's heading and its one line, a kind named once with its ranks, and none where a strategy has none.
            Assert.Equal("Bounce in an uptrend 2 changes tested · nearest about 1 in 5,000, needs about 1 in 240 · 1 passed Open Bounce in an uptrend's page", groups[0].Head);
            Assert.Equal("Breakout 1 change tested · nearest about 1 in 100, needs about 1 in 240 · none passed Open Breakout's page", groups[1].Head);
            Assert.Equal("Sector heavyweights 1 change tested · nearest about 1 in 10, needs about 1 in 240 · none passed Open Sector heavyweights' page", groups[2].Head);
            Assert.Equal(
                "7 searches found nothing better than today's rule, so tested no change: a score learned from past results setting the order · ideas from the AI model (ranked 2) · what the winning picks had in common (ranked 1 to 3) · different selling rules (ranked 1 and 3)",
                Regex.Replace(groups[1].Words, " +(?=\\()", " "));
            Assert.Equal("2 searches found nothing better than today's rule, so tested no change: what the winning picks had in common (ranked 1 and 3)", groups[0].Words);
            Assert.Equal(string.Empty, groups[2].Words);
            Assert.Equal("1 search found nothing better than today's rule, so tested no change: different settings of its rule", groups[4].Words);
            Assert.StartsWith("Strong earnings 0 changes tested Open", groups[4].Head, StringComparison.Ordinal);
            Assert.Equal($"Nothing was tried for {MarkRenderer.FamilyName("improving")} this month.", groups[6].Words);

            // A kind's name opens every search it names, and a change its own row, on the strategy's page.
            Assert.Contains(
                $"<a href=\"#/loop?universe={word}&month=2026-10&strategy=breakout&change=winners%20against%20losers%2C%20ranked%201&change=winners%20against%20losers%2C%20ranked%202&change=winners%20against%20losers%2C%20ranked%203\">what the winning picks had in common</a>",
                WebUtility.HtmlDecode(card),
                StringComparison.Ordinal);

            var workings = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/loop?universe={word}&month=2026-10&strategy=breakout"));

            Assert.All(groups[1].Quiet.Concat(groups[1].Rows), one => Assert.Contains($"<details class=\"loop-row\" data-family=\"breakout\" data-proposal=\"{one}\"", workings, StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task EachPillOfTheMonthDrawsItsStrategyAloneFromItsOwnAddressAndAnAddressNamingNoneDrawsThemAll()
    {
        using var store = await MonthGroupsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var (_, word) in ThreeIndices)
        {
            var whole = await client.GetStringAsync($"/screens/loop?universe={word}");
            var all = MonthGroupsOf(whole);
            var counts = MonthPillsOf(whole).Select(pill => (pill.Pill, pill.Count, pill.To)).ToArray();

            foreach (var (family, _, to) in counts.Skip(1))
            {
                Assert.Equal($"#/loop?universe={word}&month=2026-10&changes={family}", to);

                var page = await client.GetStringAsync("/screens" + to[1..]);
                var group = Assert.Single(MonthGroupsOf(page));
                var same = all.Single(one => one.Family == family);

                Assert.Equal((same.Family, same.Head, same.Tested, same.Words), (group.Family, group.Head, group.Tested, group.Words));
                Assert.Equal(same.Rows, group.Rows);
                Assert.Equal(same.Quiet, group.Quiet);

                // The pills stand as they did with the chosen one marked, and the rest of the page is the same page.
                Assert.Equal(counts, MonthPillsOf(page).Select(pill => (pill.Pill, pill.Count, pill.To)));
                Assert.Equal([family], MonthPillsOf(page).Where(pill => pill.Chosen).Select(pill => pill.Pill));
                Assert.Equal(whole.Replace(MonthCard(whole), string.Empty, StringComparison.Ordinal), page.Replace(MonthCard(page), string.Empty, StringComparison.Ordinal));
            }

            Assert.Equal(whole, await client.GetStringAsync($"/screens/loop?universe={word}&changes=nothing"));
        }
    }

    [Fact]
    public async Task TheSweepReadsEachPillsCountAndEachSearchesLineOffTheStoredRowsAgain()
    {
        using var store = await MonthGroupsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var read = Api(store);

        async Task<string[]> Swept(string html, string whole)
        {
            var (found, _) = await SiteSweep.CheckAsync(
                new SiteSweep.Drawn("/screens/loop", "S&P 500", string.Empty, 200, html, TimeSpan.Zero, false),
                new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal) { [SiteCopy.Canonical("#/loop?universe=500&month=2026-10")] = new("/screens/loop", "S&P 500", string.Empty, 200, whole, TimeSpan.Zero, false) },
                _ => Task.FromResult<OrderStatusBook?>(null),
                figures: read.StoredFiguresAsync);

            return [.. found.Where(one => one.Kind is SiteSweepResult.Money or SiteSweepResult.Counts).Select(one => one.Words)];
        }

        var whole = await client.GetStringAsync("/screens/loop?universe=500");

        Assert.Empty(await Swept(whole, whole));

        foreach (var family in LoopDecisions.LoopFamilies)
        {
            Assert.Empty(await Swept(await client.GetStringAsync($"/screens/loop?universe=500&month=2026-10&changes={family}"), whole));
        }

        // One row fewer drawn than its pill counts, a pill's count moved, and a search named that the store does not hold.
        Assert.Contains(await Swept(new Regex("<tr data-row-of=\"loop-month loop-month-breakout\".*?</tr>", RegexOptions.Singleline).Replace(whole, string.Empty), whole), words => words.Contains("\"Breakout 1\" counts 1", StringComparison.Ordinal));
        Assert.Contains(await Swept(Regex.Replace(whole, "(data-pill=\"breakout\".*?)data-figures=\"tested=1\"", "$1data-figures=\"tested=2\""), whole), words => words.Contains("draws tested as 2 where the stored row loop_run_changes|", StringComparison.Ordinal));
        Assert.Contains(await Swept(whole.Replace("found_nothing=the grid\"", "found_nothing=the ranking\"", StringComparison.Ordinal), whole), words => words.Contains("draws found_nothing as the ranking where", StringComparison.Ordinal));

        // A row stored after the page was drawn moves the count and the line the page still draws.
        store.Execute($"UPDATE loop_proposal SET words = NULL WHERE run_id = '{RedesignRun("GSPC", "2026-10")}' AND family = 'quality';");

        var moved = await Swept(whole, whole);

        Assert.Contains(moved, words => words.Contains("|GSPC|quality holds 0", StringComparison.Ordinal));
        Assert.Contains(moved, words => words.Contains("draws searches as 11 where", StringComparison.Ordinal));
    }

    [Fact]
    public void EverySearchTheTesterRunsIsNamedInPlainWordsWithItsRank()
    {
        Assert.Equal(("what the winning picks had in common", 4), LoopPlain.SearchOf("winners against losers, ranked 4"));
        Assert.Equal(("different selling rules", 1), LoopPlain.SearchOf("the autopsy's exit, ranked 1"));
        Assert.Equal(("ideas from the AI model", 3), LoopPlain.SearchOf("the idea generator, ranked 3"));
        Assert.Equal(("a score learned from past results setting the order", null), LoopPlain.SearchOf("the learned score, ordering the list"));
        Assert.Equal(("a score learned from past results with the lowest fifth skipped", null), LoopPlain.SearchOf("the learned score, its lowest fifth left off"));
        Assert.Equal(("a score from many learned decision trees with the lowest two fifths skipped", null), LoopPlain.SearchOf("the learned trees, its lowest two fifths left off"));
        Assert.Equal(("different settings of its rule", null), LoopPlain.SearchOf("the grid with the market check and its second stage, at the next open"));
        Assert.Equal(("different settings of its first design", null), LoopPlain.SearchOf("the six settings, design (a)"));
        Assert.Equal(("different settings of its second design", null), LoopPlain.SearchOf("design (b)'s full grid, at the next open"));
        Assert.Equal(("more or fewer picks by two market checks", null), LoopPlain.SearchOf("the graded exposure"));

        Assert.Equal(["3", "1 and 2", "1 to 5", "1, 3 and 4"], new int[][] { [3], [2, 1], [1, 2, 3, 4, 5], [4, 1, 3] }.Select(LoopPlain.Ranks));
    }
}
