using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The page of everything running as the read surface sends it over a constructed store: a test registered beside Strong earnings on the
// S&P 600 and one waiting for a place are each told beside the version that strategy runs, every total and every line is what the store
// holds on each index and for each choice, and a test stopped is on the page no more with nothing else done.
// see: Everything running lists each test as what its rule does and what the test does instead
public partial class FixtureExpectations
{
    internal static readonly string[] EverythingRunningClaims =
    [
        CheckReach.Key("15.21 Paper trading", "Everything running"),
    ];

    public partial class OrderNewsPages
    {
        const string LaterAfterReports = "a later small earnings";

        static string[] RunningPages =>
        [
            .. Universes.Offered.SelectMany(index => new[] { string.Empty, "&of=" + DriftRule.Name, "&of=" + EverythingRunning.Picker, "&of=" + EverythingRunningView.TheShared, "&of=" + EverythingRunningView.TheWaiting }
                .Select(picked => $"paper/running?universe={index.Word}{picked}")),
        ];

        static Task<RunningHeld> HeldAt(TemporaryStore store, DateTimeOffset at) =>
            new ReadApi(store.DatabaseFile, FixedClock.At(at, SessionZones.UnitedStates)).RunningHeldAsync(OrderSecondDay);

        static string[] FoundOn(string page, RunningHeld held) => [.. SiteSweep.RunningCounts(page, held), .. SiteSweep.RunningStatements(page, held)];

        [Fact]
        public async Task EverythingRunningSaysWhatTheStoreHoldsAndATestStoppedLeavesItByItself()
        {
            using var store = await StoppedAfterRunningOn();
            var live = FromTheFifth(BoughtInFull.Single(order => order.Index == "SML"));
            var window = Query(store, $"SELECT json_extract(parameters, '$.windowSessions') FROM candidate_register WHERE candidate = '{live}' AND event = 'registered' ORDER BY id DESC LIMIT 1;").Single();

            store.Execute(
                "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, registered_at) "
                + $"SELECT (SELECT MAX(id) + 1 FROM candidate_register), '{LaterAfterReports}', rule, test, evaluator, json_set(parameters, '$.windowSessions', 9), evaluator_version, 'registered', '2027-01-06T22:00:00Z' "
                + $"FROM candidate_register WHERE candidate = '{live}' AND event = 'registered' ORDER BY id DESC LIMIT 1;");
            store.Execute(RowOf(
                "waiting_variant",
                ("id", 1), ("candidate", "a waiting small earnings"), ("live", live), ("evaluator", EvaluatorOf(BoughtInFull.Single(order => order.Index == "SML"))), ("moves", """{"windowSessions":9}"""),
                ("walked_from", "2027-01-05"), ("entered_at", "2027-01-05T22:00:00Z"), ("evidence", "constructed"), ("run_id", "constructed")));

            var (read, stopped) = (InNewYork(OrderSecondDay, 21, 30), InNewYork(OrderSecondDay, 21, 45));
            var (pages, held) = (await MarkupAt(store, read, RunningPages), await HeldAt(store, read));

            // The one test and the one waiting; every other strategy runs with none, and neither version replaced is one of them.
            Assert.Equal([RuleRegister.Slug(LaterAfterReports)], held.Rules.SelectMany(rule => rule.Tests));
            Assert.Equal([(DriftRule.Name, "SML")], held.Waiting);
            Assert.All(pages, page => Assert.Equal([], FoundOn(page.Value, held)));

            var drawn = pages["paper/running?universe=600&of=drift"];
            var row = Regex.Match(drawn, "<tr data-running-test=\"([^\"]*)\".*?</tr>", RegexOptions.Singleline);
            var told = Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(row.Value, "<[^>]+>", " ")), "\\s+", " ");

            Assert.Equal(RuleRegister.Slug(LaterAfterReports), row.Groups[1].Value);
            Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"Buys later after the report Within {window} trading days of the report Within 9 More buys"), told, StringComparison.Ordinal);
            Assert.Contains("Version 2, since", drawn, StringComparison.Ordinal);
            Assert.Contains("data-running-waits=\"drift SML\"", pages["paper/running?universe=600&of=waiting"], StringComparison.Ordinal);
            Assert.Contains("No tests run on this index.", pages["paper/running?universe=500&of=drift"], StringComparison.Ordinal);

            // The bar's menu opens the page on another index with the strategy kept.
            Assert.Contains("data-index-route=\"#/paper/running?of=drift\"", drawn, StringComparison.Ordinal);

            var (code, said) = await RegisterVerbAt(store, stopped, "--retire", LaterAfterReports, "--evidence", "the operator's word");

            Assert.True(code == 0, said);

            var (after, kept) = (await MarkupAt(store, stopped.AddMinutes(5), RunningPages), await HeldAt(store, stopped.AddMinutes(5)));

            Assert.Equal((held.Accounts, held.Tests - 1, 1), (kept.Accounts, kept.Tests, kept.Waiting.Count));
            Assert.All(after, page => Assert.Equal([], FoundOn(page.Value, kept)));
            Assert.DoesNotContain("data-running-test=", after["paper/running?universe=600&of=drift"], StringComparison.Ordinal);

            // The page as it stood before is found, on its total, on its lists and by the row itself.
            Assert.Contains("it draws Strong earnings's a-later-small-earnings 1 time, and the store holds it 0 times", FoundOn(drawn, kept));

            // The waiting one registered since is one of its rule's tests, and waits no more.
            store.Execute(
                "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, registered_at) "
                + "SELECT (SELECT MAX(id) + 1 FROM candidate_register), 'a waiting small earnings', rule, test, evaluator, json_set(parameters, '$.windowSessions', 9), evaluator_version, 'registered', '2027-01-07T02:55:00Z' "
                + $"FROM candidate_register WHERE candidate = '{live}' AND event = 'registered' ORDER BY id DESC LIMIT 1;");

            var (once, holds) = (await MarkupAt(store, stopped.AddMinutes(20), RunningPages), await HeldAt(store, stopped.AddMinutes(20)));

            Assert.Equal((held.Tests, 0), (holds.Tests, holds.Waiting.Count));
            Assert.All(once, page => Assert.Equal([], FoundOn(page.Value, holds)));
            Assert.Contains("data-running-test=\"a-waiting-small-earnings\"", once["paper/running?universe=600&of=drift"], StringComparison.Ordinal);
            Assert.DoesNotContain("data-running-pick=\"waiting\"", once["paper/running?universe=600&of=waiting"], StringComparison.Ordinal);
        }

        // A test registered on 22 Dec beside a strategy whose version running began on a later day: its account was opened again with
        // that version, so both pages say that day and neither the day it was entered. The sweep finds the one said otherwise.
        [Fact]
        public async Task ATestsDayIsTheDayItsPresentAccountBeganOnBothPages()
        {
            const string Early = "an earlier small earnings";

            using var store = await StoppedAfterRunningOn();
            var live = FromTheFifth(BoughtInFull.Single(order => order.Index == "SML"));

            store.Execute(
                "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, registered_at) "
                + $"SELECT (SELECT MAX(id) + 1 FROM candidate_register), '{Early}', rule, test, evaluator, json_set(parameters, '$.windowSessions', 9), evaluator_version, 'registered', '2026-12-22T22:00:00Z' "
                + $"FROM candidate_register WHERE candidate = '{live}' AND event = 'registered' ORDER BY id DESC LIMIT 1;");

            var pages = await MarkupAt(store, InNewYork(OrderSecondDay, 21, 30), "paper/running?universe=600&of=drift", "paper/rule/drift?universe=600");
            var (running, own) = (pages["paper/running?universe=600&of=drift"], pages["paper/rule/drift?universe=600"]);
            var began = Regex.Match(running, "data-running-index=\"SML\".*?Version 2, since (?<on>\\d+ \\w+)", RegexOptions.Singleline).Groups["on"].Value;
            var cell = $"data-l=\"Since\">{began}</td>";

            Assert.NotEqual("22 Dec", began);
            Assert.Contains($"data-running-test=\"{RuleRegister.Slug(Early)}\"", running, StringComparison.Ordinal);
            Assert.Contains(cell, running, StringComparison.Ordinal);
            Assert.Contains($"<span class=\"row-note\">since {began} ", own, StringComparison.Ordinal);

            Dictionary<string, SiteSweep.Drawn> Drew(string html, int status = 200) => new(StringComparer.Ordinal)
            {
                [SiteSweep.RulePageOf(DriftRule.Name, Universes.Small)] = new("/screens/paper/rule/drift?universe=600", "S&P 600", string.Empty, status, html, TimeSpan.Zero, true),
            };

            Assert.Empty(SiteSweep.RunningDates(running, Drew(own)));
            Assert.Equal(
                $"it says Strong earnings's test \"Buys later after the report\" began on 22 Dec, and that test's own page says {began}",
                Regex.Replace(Assert.Single(SiteSweep.RunningDates(running.Replace(cell, "data-l=\"Since\">22 Dec</td>", StringComparison.Ordinal), Drew(own))), " \\d{4}$", string.Empty));

            // A page of its own that was not drawn, or did not answer, says nothing of it.
            Assert.Empty(SiteSweep.RunningDates(running.Replace(cell, "data-l=\"Since\">22 Dec</td>", StringComparison.Ordinal), Drew(own, 500)));
            Assert.Empty(SiteSweep.RunningDates(running.Replace(cell, "data-l=\"Since\">22 Dec</td>", StringComparison.Ordinal), new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal)));
        }
    }
}
