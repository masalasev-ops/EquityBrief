using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Api.Reading;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The Run page under each of the three indexes: the machine's health drawn by one piece from one read, the same whichever index
// is chosen, and beneath it the chosen index's own night. Each step of the run log stands in words, and a row of the page's list
// on a phone reads whole and shaded whole.
// see: The Run page draws the machine's health once, with the chosen index's night beneath it
public partial class ReadSurface
{
    // The cards the machine's health is made of, each lifted under its own row of the page's list or left under the night's.
    static readonly string[] HealthCards = ["night", "worry-picture", "monthly-run", "research-picture", "local-model", "operational", "reports", "stale", "harness"];

    // The three indexes' constructed night with a night's steps, a paid call, the local model's run and a monthly run of its days.
    static TemporaryStore HealthStore()
    {
        var store = UniversesStore();

        foreach (var (run, stage, from, to, outcome, rows, calls, requests, spend, detail) in new[]
        {
            ("night-health", "fetch", "23:00:00", "23:00:30", "ok", 1234, 0, 3, "0", "members 1504; dropped 2"),
            ("night-health", "levels", "23:01:00", "23:03:00", "ok", 10186, 0, 0, "0", "1531 names banded"),
            ("night-health", "listings", "23:03:00", "23:03:30", "ok", 2, 0, 0, "0", "2 names listed"),
            ("night-health", "close", "23:04:00", "23:05:00", "ok", 0, 0, 0, "0", "503 names computed"),
            ("research-health", "research call: What the company sells", "23:10:00", "23:10:09", "ok", 0, 1, 1, "0.2512", "{\"section\":\"What the company sells\",\"cacheHitTokens\":384,\"completionTokens\":702}"),
            ("local-health", "local-run", "12:05:00", "12:25:00", "finished", 0, 61, 0, "0", "a detail no reader reads"),
            ("loop-month-2026-10-20261002T100000Z", "loop-month-facts", "10:00:00", "10:30:00", "ok", 0, 0, 0, "0", "2104 filers asked"),
        })
        {
            store.Execute(FormattableString.Invariant($"INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('{run}', '{stage}', '{IndexNight}T{from}Z', '{IndexNight}T{to}Z', '{outcome}', {rows}, {calls}, {requests}, '{spend}', '{detail}');"));
        }

        // A member with no price of the night, a document refused on it and a section left out on it.
        store.Execute("INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at, sector, name) VALUES ('GSPC', 'LATE', NULL, NULL, '2026-10-02T21:00:00Z', 'Energy', 'Late Co');");
        store.Execute($"INSERT INTO source_document (id, url, title, published_on, fetched_at, body, admissibility) VALUES ('doc-health', 'https://example.com/a', 'A page nobody signed', '2026-10-01', '{IndexNight}T23:10:00Z', 'b', 'no-date');");
        store.Execute($"INSERT INTO research_section (ticker, section, version, as_of, model, status, prose, source_ids, reject_reason) VALUES ('AAA', 'risks', 1, '{IndexNight}', 'a writer', 'fallback', '', '[]', 'a figure the facts do not hold');");

        return store;
    }

    [Fact]
    public async Task TheMachinesHealthIsTheSameOnEachIndexWithTheIndexsOwnNightBeneathIt()
    {
        using var store = HealthStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var pages = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var index in Universes.Offered)
        {
            pages[index.Word] = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/run/{IndexNight}?universe={index.Word}"));
        }

        static string[] CardsOf(string page, string card) =>
            [.. Regex.Matches(page, $"<section class=\"card\" data-card=\"{card}\">.*?(?=<section class=\"card\" data-card=|<h2 class=\"run-heading\"|</details><details class=\"sb-row)", RegexOptions.Singleline).Select(match => match.Value[..(match.Value.LastIndexOf("</section>", StringComparison.Ordinal) + "</section>".Length)])];

        foreach (var card in HealthCards)
        {
            var drawn = pages.Values.Select(page => Assert.Single(CardsOf(page, card))).ToArray();

            Assert.True(drawn[0].Length > 80, $"{card} draws nothing");
            Assert.All(drawn, one => Assert.Equal(drawn[0], one));
        }

        foreach (var (word, page) in pages)
        {
            // The figures of the day's rows, as the first page draws them and so every page.
            Assert.Contains("<tr data-stage=\"fetch\" data-started=\"2026-10-02T23:00:00Z\" data-seconds=\"30\" data-rows=\"1234\" data-model-calls=\"0\" data-requests=\"3\" data-spend=\"0\" data-outcome=\"ok\"><td>The day's prices</td><td class=\"nw\">7:00 pm ET</td><td>0 min 30 s</td><td>1,234</td><td>0</td><td>3</td><td>$0</td><td>Done</td><td class=\"detail\">members 1504; dropped 2</td>", page, StringComparison.Ordinal);
            Assert.Contains("<td>A paid call for a report: What the company sells</td><td class=\"nw\">7:10 pm ET</td><td>0 min 9 s</td><td>0</td><td>1</td><td>1</td><td>$0.25</td><td>Done</td><td class=\"detail\">section: What the company sells; cache hit tokens: 384; completion tokens: 702</td>", page, StringComparison.Ordinal);
            Assert.Contains("the night took 5 min 0 s", page, StringComparison.Ordinal);
            Assert.Contains("1 stock carrying yesterday's bars: LATE", page, StringComparison.Ordinal);
            Assert.Contains("A page nobody signed", page, StringComparison.Ordinal);
            Assert.Contains("a figure the facts do not hold", page, StringComparison.Ordinal);
            Assert.Contains("paid calls with a recorded cost: 1 over 1 report, costing $0.25 in all", page, StringComparison.Ordinal);
            Assert.Contains("data-fresh=\"2\"", page, StringComparison.Ordinal);
            Assert.Contains("data-spent-day=\"0.2512\"", page, StringComparison.Ordinal);
            Assert.Contains("<table class=\"local-runs\" data-runs=\"1\">", page, StringComparison.Ordinal);
            Assert.Single(Regex.Matches(page, "data-card=\"route-times\""));
            Assert.Single(Regex.Matches(page, "<section class=\"run-health\" data-run-health>"));
            Assert.DoesNotContain("see them under the S&P 500", page, StringComparison.Ordinal);

            // The night beneath it is the index's own and stands after it.
            var index = Universes.Of(word);
            var beneath = page.IndexOf($"<h2 class=\"run-heading\" data-heading=\"index-night\">The {index.Possessive} night</h2>", StringComparison.Ordinal);

            Assert.True(beneath > page.IndexOf("data-run-health", StringComparison.Ordinal), $"the {index.Name}'s own night stands under no heading beneath the machine's health");
            Assert.Equal(word == Universes.Large.Word, page.Contains("data-card=\"funnel-picture\"", StringComparison.Ordinal));
            Assert.Equal(word != Universes.Large.Word, page.IndexOf("data-card=\"index-night\"", StringComparison.Ordinal) > beneath);
        }

        // The S&P 400's night is stored and the S&P 600's is not, and each page says its own.
        Assert.Contains($"<li>3 S&P 400 members read on {IndexNight}</li>", pages["400"], StringComparison.Ordinal);
        Assert.Contains($"data-index-night=\"none\">The S&P 600's families read nothing for {IndexNight}", pages["600"], StringComparison.Ordinal);
    }

    // Every step the code writes to the run log, read off the code's own constants and the night's own groups, has words of its
    // own, and no two steps share them.
    [Fact]
    public void EveryStepTheRunLogNamesHasWordsOfItsOwn()
    {
        string[] written =
        [
            .. new[] { typeof(EquityBrief.Worker.Nightly).Assembly, typeof(EquityBrief.Core.Time.SystemClock).Assembly, typeof(RunScreen).Assembly }.Distinct()
                .SelectMany(assembly => assembly.GetTypes())
                .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(field => field is { IsLiteral: true, FieldType: var type } && type == typeof(string) && field.Name.EndsWith("Stage", StringComparison.Ordinal))
                .Select(field => (string)field.GetRawConstantValue()!),
            .. RunScreen.StepGroups.SelectMany(group => group.Stages),
        ];

        Assert.True(written.Distinct(StringComparer.Ordinal).Count() > 130, $"{written.Distinct(StringComparer.Ordinal).Count()} steps were read");
        Assert.Equal(string.Empty, string.Join(", ", written.Distinct(StringComparer.Ordinal).Where(stage => !StageWords.Words.ContainsKey(stage)).Order(StringComparer.Ordinal)));
        Assert.Empty(StageWords.Words.GroupBy(one => one.Value, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key));

        // What follows a step's name stands as the log wrote it, and a step with no words its own name with no hyphen.
        Assert.Equal("A report's claims checked, round 2", StageWords.Of("claims, round 2"));
        Assert.Equal("The monthly run: history", StageWords.Of("loop-month-history"));
        Assert.Equal("A step nobody named", StageWords.Of("a-step-nobody-named"));
        Assert.Equal(("support and resistance", "Quality at a fair price"), (StageWords.Within("levels"), StageWords.Within("quality")));
        Assert.Equal("the step 'Support and resistance' failed", StageWords.InReason("step 'levels' failed"));

        // What the log writes after a step its deadline stopped is said of a night that stopped there, and of no step after the close.
        Assert.Equal("the step 'Support and resistance' was stopped.", StageWords.InReason("step 'levels' was stopped." + StageWords.OldBars));
        Assert.Equal(("Done", "Partly done", "Left out"), (StageWords.Outcome("ok"), StageWords.Outcome("partial"), StageWords.Outcome("left-out")));

        // A paid call refused at each of a night's four tries is named at each with what it said, and no sentence stands four times.
        var tries = Enumerable.Range(1, 4).Select(number => new StageRow("research call: The dated calendar items", default, 1, 0, 1, 1, "0", "refused", $"try {number} answered nothing")).ToArray();
        var failed = new MarkRenderer().FailedStages(tries);

        Assert.All(tries, one => Assert.Contains($"A paid call for a report: The dated calendar items: refused &#183; {one.Detail}</p>", failed, StringComparison.Ordinal));
        Assert.Empty(RepeatedSentences.Past(failed));
    }

    // On a phone each row of the page's list reads what it is, what it found, then when it last ran beside when it runs next,
    // and a row needing a look is shaded whole: its one shade is the row's, and no cell holds one of its own.
    [Fact]
    public async Task ARowOfTheRunPagesListIsShadedWholeOnAPhoneAndAStepReadsAsABlock()
    {
        using var store = Logged(StoppedAtTheLevels);
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            if (!url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal))
            {
                return null;
            }

            using var response = await client.GetAsync(new Uri(url).PathAndQuery);

            return ((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await response.Content.ReadAsByteArrayAsync());
        }

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found, so the list went undrawn");

        const string Read = """
            (async () => {
              for (let tries = 0; tries < 300 && !document.querySelector('.sb-warns'); tries++) { await new Promise((done) => setTimeout(done, 50)); }
              const clear = (one) => getComputedStyle(one).backgroundColor === 'rgba(0, 0, 0, 0)';
              const rows = [...document.querySelectorAll('.sb-row > summary')].map((row) => {
                const cells = [...row.children], at = cells.map((cell) => cell.getBoundingClientRect());
                return { warns: row.parentElement.classList.contains('sb-warns'), shaded: !clear(row), clear: cells.every(clear), order: at[0].bottom <= at[2].top + 1 && at[2].bottom <= at[1].top + 1, beside: Math.abs(at[1].top - at[3].top) < 1 && at[1].right <= at[3].left + 1, named: getComputedStyle(cells[1], '::before').content + getComputedStyle(cells[3], '::before').content };
              });
              document.querySelectorAll('details').forEach((one) => { one.open = true; });
              const steps = [...document.querySelectorAll('.stage-table tr[data-stage]')].map((row) => {
                const cells = [...row.children], whole = row.getBoundingClientRect().width;
                return { whole: Math.abs(cells[0].getBoundingClientRect().width - whole) < 1 && Math.abs(cells[8].getBoundingClientRect().width - whole) < 1, named: cells.slice(3, 7).map((cell) => getComputedStyle(cell, '::before').content).join('') };
              });
              return JSON.stringify({ rows, steps });
            })()
            """;

        using var driven = JsonDocument.Parse(await browser.EvaluateAsync(PlansOrigin + "/" + SinglePageApp.RunRoute, SiteCopy.Windows.OrderBy(window => window.Width).First(), Read));
        var rows = driven.RootElement.GetProperty("rows").EnumerateArray().ToArray();
        var steps = driven.RootElement.GetProperty("steps").EnumerateArray().ToArray();

        // A step's name and what it said each take the row whole, and its figures are named where the headings are not drawn.
        Assert.NotEmpty(steps);
        Assert.All(steps, step => Assert.True(step.GetProperty("whole").GetBoolean(), step.ToString()));
        Assert.All(steps, step => Assert.Equal("\"Rows \"\"Model calls \"\"Requests \"\"Spend \"", step.GetProperty("named").GetString()));

        Assert.Contains(rows, row => row.GetProperty("warns").GetBoolean());
        Assert.Contains(rows, row => !row.GetProperty("warns").GetBoolean());

        foreach (var row in rows)
        {
            Assert.True(row.GetProperty("order").GetBoolean() && row.GetProperty("beside").GetBoolean(), row.ToString());
            Assert.True(row.GetProperty("clear").GetBoolean(), row.ToString());
            Assert.Equal(row.GetProperty("warns").GetBoolean(), row.GetProperty("shaded").GetBoolean());
            Assert.Equal("\"Last\"\"Next\"", row.GetProperty("named").GetString());
        }
    }
}
