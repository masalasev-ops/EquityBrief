using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The survivors on the Improvement loop page, read back over a constructed store: the counts on the index the page reads; the
// queue in the order its survivors passed, each with its line, the nights it has been walked, its record so far worked from
// the stored bars and why it waits, under the line that none starts by itself; a retired survivor with why; another index's
// absent; and a store holding none saying so.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
// see: A survivor that has to queue is walked each night as a record drawn among no buys and carries it when a slot opens
public partial class ReadSurface
{
    internal static string[] SurvivorRows =>
    [
        CheckReach.Key("15.20 The Loop page", "Survivors and the queue"),
    ];

    const string WaitingLine = "event breakout(600) · if volume_ratio above tenth 8 · buy next open · stop 2 typical days · take profit whole at 2 risks · sell after 20 sessions · cap 5 a night by strength highest";

    [Fact]
    public async Task TheLoopPageDrawsTheQueueInTheOrderItPassedWithEachRecordSoFarAndWhyItWaits()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO survivor (notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES "
            + $"(1, 'SML', 'breakout', '{WaitingLine}', '{{}}', '2026-11-16', '2026-11-16T23:00:00Z', 'r'), "
            + $"(2, 'SML', 'breakout', '{WaitingLine.Replace("tenth 8", "tenth 7", StringComparison.Ordinal)}', '{{}}', '2026-11-17', '2026-11-17T23:00:00Z', 'r'), "
            + $"(3, 'SML', 'breakout', '{WaitingLine.Replace("tenth 8", "tenth 9", StringComparison.Ordinal)}', '{{}}', '2026-11-10', '2026-11-10T23:00:00Z', 'r'), "
            + $"(4, 'GSPC', 'breakout', '{WaitingLine.Replace("(600)", "(500)", StringComparison.Ordinal)}', '{{}}', '2026-11-16', '2026-11-16T23:00:00Z', 'r');");
        store.Execute(
            "INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES "
            + "(1, '2026-11-16T23:00:00Z', 'queued', NULL, 'Its setup sells on its own time limit of 63 sessions.', 'r'), "
            + "(2, '2026-11-17T23:00:00Z', 'queued', NULL, 'It passed its test on past prices. It starts as a test only when you say yes.', 'r'), "
            + "(3, '2026-11-10T23:00:00Z', 'queued', NULL, 'Its setup sells on its own time limit of 63 sessions.', 'r'), "
            + "(3, '2026-11-18T23:00:00Z', 'retired', 'the breakout survivor 3', 'Retired to make room for survivor 5.', 'r'), "
            + "(4, '2026-11-16T23:00:00Z', 'queued', NULL, 'An S&P 500 survivor the S&P 600 page does not draw.', 'r');");

        // The first survivor's one pick, walked by hand: the night's close 100 and its typical move 1, bought at the next open
        // of 101 with its stop 2 under at 99, the close of 106 reaching 2 times the risk, 105, sold at the next open of 106:
        // (106 - 101) / 2 = 2.5 risks. The second's pick has one session after it and is still open.
        store.Execute("INSERT INTO survivor_pick (survivor_id, session_date, ticker, last_close, typical_move, run_id) VALUES (1, '2026-11-16', 'AAA', '100', 1.0, 'r'), (2, '2026-11-19', 'BBB', '50', 1.0, 'r');");

        // What the reviewer stored for the first survivor's pick under its own name, twice: the page reads the newest pass, +$0.75.
        store.Execute("INSERT INTO review (night, index_code, family, kind, ticker, pass, cases, reached, mean, matched_on, run_id) VALUES "
            + "('2026-11-16', 'SML', 'the breakout survivor 1', 'pick', 'AAA', 1, 40, 20, 0.5, 'rsi', 'r'), ('2026-11-16', 'SML', 'the breakout survivor 1', 'pick', 'AAA', 2, 40, 24, 0.75, 'rsi', 'r'), "
            + "('2026-11-16', 'SML', 'the breakout survivor 1', 'random', 'ZZZ', 1, 40, 10, -0.5, 'rsi', 'r');");

        foreach (var (ticker, session, open, close) in new[]
        {
            ("AAA", "2026-11-16", "100", "100"), ("AAA", "2026-11-17", "101", "102"), ("AAA", "2026-11-18", "103", "104"), ("AAA", "2026-11-19", "104", "106"), ("AAA", "2026-11-20", "106", "106"),
            ("BBB", "2026-11-19", "50", "50"), ("BBB", "2026-11-20", "51", "51"),
        })
        {
            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('{ticker}', '{session}', '{open}', '{close}', '{open}', '{close}', 1000, 'eod', '{session}T22:00:00Z');");
        }

        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('ZZZ', '2026-11-20', '[]', 0, '{}', '[]');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var small = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=600"));
        var survivors = Blocks(small, "<section class=\"card\" data-card=\"loop-survivors\">.*?</section>").Single();

        Assert.Contains("<h2>Ideas that passed, waiting for your yes</h2>", survivors, StringComparison.Ordinal);
        Assert.Contains("<p data-summary data-survivors=\"count\">On the S&P 600: 0 running as tests, 2 waiting for your yes, 1 retired.</p>", survivors, StringComparison.Ordinal);
        Assert.Contains(SinglePageApp.QueueLine, survivors, StringComparison.Ordinal);

        // The queue in the order it passed, 16 Nov before 17 Nov; walked from the night it passed to the newest night, 20 Nov:
        // five nights for the first and four for the second.
        Assert.Equal(["queued", "queued", "retired"], [.. Regex.Matches(survivors, "<tr data-survivor=\"([a-z]+)\">").Select(match => match.Groups[1].Value)]);
        Assert.Contains($"<td data-h=\"#\">1</td><td data-h=\"Survivor\">", survivors, StringComparison.Ordinal);
        Assert.Contains($"<code class=\"idea-line\">{EquityBrief.Web.Marks.ReaderText.Words(IdeaWords.NamesPlain(WaitingLine))}</code></details></td><td data-h=\"Passed\"><span data-past-run=\"r\" data-past-of=\"SML|breakout\">16 Nov 2026</span></td><td data-h=\"Nights walked\">5</td><td data-h=\"Its record so far\">1 closed, +$2.50 per $1</td><td data-h=\"What history expected\">+$0.75 per $1, over 1 of its 1 pick</td><td data-h=\"Why it waits\">Its setup sells on its own time limit of 63 sessions.</td>", survivors, StringComparison.Ordinal);
        Assert.Contains("<td data-h=\"Passed\"><span data-past-run=\"r\" data-past-of=\"SML|breakout\">17 Nov 2026</span></td><td data-h=\"Nights walked\">4</td><td data-h=\"Its record so far\">none closed</td><td data-h=\"What history expected\">no pick reviewed yet</td><td data-h=\"Why it waits\">It passed its test on past prices. It starts as a test only when you say yes.</td>", survivors, StringComparison.Ordinal);
        Assert.Contains(SinglePageApp.ExpectedNote, survivors, StringComparison.Ordinal);
        Assert.True(survivors.IndexOf("16 Nov 2026", StringComparison.Ordinal) < survivors.IndexOf("17 Nov 2026", StringComparison.Ordinal));

        // The retired one under the name it ran by, with its record and why.
        Assert.Contains("<p class=\"lm-h\">Retired</p>", survivors, StringComparison.Ordinal);
        Assert.Matches("<td data-h=\"Survivor\">the breakout survivor 3<span class=\"lm-small\" data-plain>[^<]+</span><details class=\"idea-tested\" data-as-tested><summary>As tested</summary><code class=\"idea-line\">", survivors);
        Assert.Contains("<td data-h=\"Its record\">none closed</td><td data-h=\"Why\">Retired to make room for survivor 5.</td>", survivors, StringComparison.Ordinal);
        Assert.DoesNotContain("An S&P 500 survivor", survivors, StringComparison.Ordinal);
        Assert.Contains("None yet.", survivors, StringComparison.Ordinal);

        // The plan the three ideas share is said once above them, and no row says it again.
        var plan = Regex.Match(survivors, "<p class=\"lm-p\" data-survivors-share>([^<]+)</p>").Groups[1].Value;

        var words = IdeaWords.Plain(Core.Loop.IdeaGrammar.Parse(WaitingLine).Line!.Words);

        Assert.Equal(SinglePageApp.SharedPlanOpening + " " + words[(words.IndexOf(". ", StringComparison.Ordinal) + 2)..], plan);
        Assert.Contains("sold after 20 sessions", plan, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(survivors, "sold after 20 sessions"));
        Assert.All(Regex.Matches(survivors, "data-plain>([^<]+)</span>").Select(match => match.Groups[1].Value), own => Assert.EndsWith(".", own, StringComparison.Ordinal));

        // Each strategy's page lists its own ideas alone: Breakout's the three, the dip's none, saying so in one line.
        async Task<string> Region(string strategy) => Blocks(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/loop?universe=600&strategy={strategy}")), "<section class=\"card\" data-card=\"loop-survivors\">.*?</section>").Single();

        Assert.Equal(3, Regex.Matches(await Region(Core.Families.BreakoutRule.Name), "<tr data-survivor=").Count);
        Assert.Contains($"<p class=\"empty\" data-survivors=\"none\" data-strategy=\"dip\" data-summary>No idea for {EquityBrief.Web.Marks.MarkRenderer.FamilyName(Core.Families.DipRule.Name)} has passed the tester on the S&P 600 yet, so none is followed here.</p>", await Region(Core.Families.DipRule.Name), StringComparison.Ordinal);

        using var empty = new TemporaryStore().Migrated();
        using var emptyHost = new Host(empty.Root);
        using var emptyClient = emptyHost.CreateClient();

        Assert.Contains("No idea from the researcher, the searches over the long history or your own has passed the tester on the S&P 400 yet, so none is followed here.", WebUtility.HtmlDecode(await emptyClient.GetStringAsync("/screens/loop?universe=400")), StringComparison.Ordinal);
    }

    const string QueuedBook = "book 600 · rank by rsi 1 highest · hold 5 · stop none · take profit none · reshuffle weekly";

    // A book idea that passed in the queue with its record on paper and who leads it, and a week's book idea and the books'
    // failure lists among the setups', in the reader's words.
    // see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
    // see: The researcher asks for one book idea an index a week from the books' failure lists, tested beside the ten rule ideas
    [Fact]
    public async Task TheLoopPageDrawsABookIdeaInTheQueueWithItsMonthsAndItsLeadersAndTheWeeksBookAmongTheIdeas()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO survivor (notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES "
            + $"(1, 'SML', 'book', '{QueuedBook}', '{{}}', '2026-11-27', '2026-11-27T23:00:00Z', 'r'), "
            + $"(2, 'SML', 'book', '{QueuedBook.Replace("hold 5", "hold 10", StringComparison.Ordinal)}', '{{}}', '2027-01-04', '2027-01-04T23:00:00Z', 'r');");
        store.Execute("INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES "
            + $"(1, '2026-11-27T23:00:00Z', 'queued', NULL, '{Core.Loop.Survivors.BookWaits.Replace("'", "''", StringComparison.Ordinal)}', 'r'), (2, '2027-01-04T23:00:00Z', 'queued', NULL, '{Core.Loop.Survivors.BookWaits.Replace("'", "''", StringComparison.Ordinal)}', 'r');");

        // By hand: the month it began in is left out; over December its account went from 1.01 to 1.03 and the index's stocks
        // from 1.00 to 1.01, 1.98% less 1.00%, +0.98 points; January has not ended. The second has run one night since its first.
        foreach (var (survivor, session, worth, benchmark) in new[]
        {
            (1, "2026-11-27", "1.0", "1.0"), (1, "2026-11-30", "1.01", "1.0"), (1, "2026-12-15", "0.9", "0.95"), (1, "2026-12-31", "1.03", "1.01"), (1, "2027-01-04", "1.2", "1.3"), (1, "2027-01-05", "1.1", "1.2"),
            (2, "2027-01-04", "1.0", "1.0"), (2, "2027-01-05", "1.012", "0.995"),
        })
        {
            store.Execute($"INSERT INTO survivor_book_night (survivor_id, session_date, worth, benchmark, invested, reshuffled, leaders, run_id) VALUES ({survivor}, '{session}', {worth}, {benchmark}, 0.5, 0, '[\"{(session == "2027-01-05" ? "FFF" : "OLD")}\",\"AAA\"]', 'r');");
        }

        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('ZZZ', '2027-01-05', '[]', 0, '{}', '[]');");
        store.Execute("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('week', 'research', '2027-01-03T13:00:00Z', '2027-01-03T15:00:00Z', 'ok', 1, 1, 0, '0', 'd');");
        store.Execute("INSERT INTO notebook (entered_at, source, index_code, family, words, line, early_picks, early_edge, late_picks, late_edge, blocks, bar, verdict, why, tested_on, run_id) VALUES "
            + $"('2027-01-03T14:00:00Z', 'the researcher', 'SML', 'book', '{Core.Loop.BookGrammar.Parse(QueuedBook).Line!.Words.Replace("'", "''", StringComparison.Ordinal)}', '{QueuedBook}', 160, 0.4, 95, 0.3, 31, 0.00096, 'passed', 'Cleared the bar: reached 1 in 4,096, the bar 1 in 1,040. It had 50% of the account in stocks on average.', '2026-12-31', 'b');");
        store.Execute($"INSERT INTO research_idea (run_id, index_code, family, rank, line, reason, outcome, notebook_id, written_at) VALUES ('week', 'SML', 'book', 1, '{QueuedBook}', 'The holdings lose where momentum has faded.', 'tested', 1, '2027-01-03T15:00:00Z');");
        store.Execute("INSERT INTO research_failure (run_id, index_code, family, population, reading, highest, picks, losers, in_band, losers_in_band) VALUES ('week', 'SML', 'quality', 'early', 'rsi', 0, 200, 60, 60, 60);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = await client.GetStringAsync("/screens/loop?universe=600");
        var survivors = Blocks(WebUtility.HtmlDecode(page), "<section class=\"card\" data-card=\"loop-survivors\">.*?</section>").Single();
        var week = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=600&part=research"));
        var research = Blocks(week, "<section class=\"card\" data-card=\"loop-research\">.*?</section>").Single();
        var losers = Card(week, "loop-losers");

        Assert.Contains("0 running as tests, 2 waiting for your yes, 0 retired.", survivors, StringComparison.Ordinal);
        Assert.Contains($"<code class=\"idea-line\" data-as-worded>{IdeaWords.NamesPlain(QueuedBook)}</code></details></td><td data-h=\"Passed\"><span data-past-run=\"r\" data-past-of=\"SML|quality\">27 Nov 2026</span></td><td data-h=\"Nights walked\">6</td><td data-h=\"Its record so far\">+0.98 points a month over 1 whole month<span class=\"lm-small\" data-book-leaders=\"2\">Leading it now: FFF, AAA</span></td><td data-h=\"What history expected\">judged by its months alone</td>", survivors, StringComparison.Ordinal);
        Assert.Contains("<td data-h=\"Nights walked\">2</td><td data-h=\"Its record so far\">no whole month yet: +1.2% against the index's -0.5%<span", survivors, StringComparison.Ordinal);
        Assert.Contains(Core.Loop.Survivors.BookWaits, survivors, StringComparison.Ordinal);

        Assert.Contains("<td data-h=\"Strategy\">A ranked group of stocks</td><td data-h=\"The idea\">", research, StringComparison.Ordinal);
        Assert.Contains("<p class=\"lm-small\" data-why-tried>Why the researcher tried it: <span data-as-filed>The holdings lose where momentum has faded.</span></p>", research, StringComparison.Ordinal);
        Assert.Contains("<b>Passed</b>", research, StringComparison.Ordinal);
        Assert.Contains("Over 2005 to 2018, of 200 closed picks, 60 losers:", Regex.Match(losers, "<section class=\"lp-losers\" data-losers=\"quality\"[^>]*>.*?</section>", RegexOptions.Singleline).Value, StringComparison.Ordinal);

        // A strategy the week stored no list for is named with why, the sector heavyweights among them.
        var heavyweights = Regex.Match(losers, "<section class=\"lp-losers\" data-losers=\"heavyweight\"[^>]*>.*?</section>", RegexOptions.Singleline).Value;

        Assert.Contains("data-empty=\"true\"", heavyweights, StringComparison.Ordinal);
        Assert.Contains("Sector heavyweights</span></h4><p class=\"lm-small\">This week's run stored no reading of where its losers gather.</p>", heavyweights, StringComparison.Ordinal);
        Assert.DoesNotContain("closed picks", heavyweights, StringComparison.Ordinal);
        Assert.Empty(EquityBrief.Api.Reading.SiteSweep.StatusApart(week));

        // Every card a book is drawn on speaks in the reader's words.
        Assert.Empty(Checks.PlainWords.FaultsOn(Checks.PlainWords.LoopPage, page, Checks.PlainWords.Terms()));
    }
}
