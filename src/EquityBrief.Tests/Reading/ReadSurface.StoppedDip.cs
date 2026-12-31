using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.App;
using EquityBrief.Worker.Candidates;

namespace EquityBrief.Tests.Reading;

// read-surface, the site with the short-term dip stopped, every page a sweep draws over a constructed night on which the
// dip was live and listed a stock. No page names it, by its name, in an address or on an element, where before the stop the pages
// that draw a strategy did; the sweep finds nothing on them it did not find before; and a trade of it the operator marked as
// bought is drawn as it was.
// see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
public partial class ReadSurface
{
    static readonly Regex TheDipNamed = new("short-term dips?|=\"dip\"|=dip\\b|/dip\\b|dip-(?:500|400|600|family)|dip (?:rule|famil|strateg)", RegexOptions.IgnoreCase);

    // The pages that drew the dip on this night before its stop: its picks, its accounts, its rule and its strategy's own pages.
    static readonly string[] PagesOfTheDip =
    [
        "/screens/home?universe=400",
        $"/screens/tonight/{IndexNight}?universe=400",
        "/screens/paper/accounts?universe=400",
        "/screens/paper/rule/dip?universe=400",
        "/screens/loop?strategy=dip&universe=400",
        "/screens/loop?part=research&universe=400",
    ];

    static DateTimeOffset TheStop => new(2026, 10, 4, 18, 5, 0, TimeSpan.Zero);

    static async Task StopTheDip(TemporaryStore store)
    {
        var (code, said) = await FixtureExpectations.RegisterVerbAt(store, TheStop, RegisterVerb.Stop, DipRule.Name, "--evidence", "the operator's order to stop Short-term dip");

        Assert.True(code == 0, said);
    }

    // A week's research on the S&P 400, an idea of the dip's and one of the pullback's in it, and where the pullback's losers gather.
    static void AWeeksResearch(TemporaryStore store) =>
        store.Execute(
            "INSERT INTO research_idea (run_id, index_code, family, rank, line, reason, outcome, notebook_id, written_at) VALUES "
            + "('local-run-research-2', 'MID', 'pullback', 1, 'event pullback(400) · buy next open · stop 1 typical days · take profit none · sell after 63 sessions', 'Its losers gather where momentum is weakest.', 'waiting', NULL, '2026-10-04T15:00:00Z'), "
            + "('local-run-research-2', 'MID', 'dip', 1, 'event dip(400) · buy next open · stop 1 typical days · take profit none · sell after 10 sessions', 'The deepest falls recover.', 'waiting', NULL, '2026-10-04T15:00:00Z'); "
            + "INSERT INTO research_failure (run_id, index_code, family, population, reading, highest, picks, losers, in_band, losers_in_band) VALUES ('local-run-research-2', 'MID', 'pullback', 'early', 'rsi', 0, 1000, 500, 300, 210); "
            + "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES ('local-run-research-2', 'research', '2026-10-04T13:00:00Z', '2026-10-04T15:00:00Z', 'ok', 2, 34, 0, '0', 'the week');");

    [Fact]
    public async Task NoPageOfTheSiteNamesAStoppedStrategyAndATradeOfItTheOperatorBoughtIsStillDrawn()
    {
        var (store, _) = await FrozenDipStore();

        using (store)
        {
            AWeeksResearch(store);

            using (var host = new Host(store.Root, asSent: true))
            using (var client = host.CreateClient())
            {
                foreach (var page in PagesOfTheDip)
                {
                    Assert.True(TheDipNamed.IsMatch(await client.GetStringAsync(page)), page + " names no dip while it runs.");
                }
            }

            var before = await SweepAsync(store);

            await StopTheDip(store);

            var after = await SweepAsync(store);

            Assert.True(before.Pages.Count(page => TheDipNamed.IsMatch(page.Html)) > 20, $"{before.Pages.Count(page => TheDipNamed.IsMatch(page.Html))} of {before.Pages.Count} pages name it while it runs.");
            Assert.True(after.Pages.Count > 100, $"{after.Pages.Count} pages drawn.");
            Assert.All(after.Pages, page => Assert.Equal(200, page.Status));

            static string Beside(string html) =>
                TheDipNamed.Match(html) is { Success: true } named ? html[Math.Max(0, named.Index - 160)..Math.Min(html.Length, named.Index + 80)] : string.Empty;

            // The one page that may name it is the older versions', whose choices hold it among the stopped, and every one drawn does.
            // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
            static bool Older(string address) => address.StartsWith(SinglePageApp.OlderRoute, StringComparison.Ordinal);

            Assert.True(after.Pages.Count(page => Older(page.Address)) > 3, "The older versions' page was not swept.");
            Assert.All(after.Pages.Where(page => Older(page.Address)), page => Assert.Matches(TheDipNamed, page.Html));

            var naming = after.Pages.Where(page => !Older(page.Address) && TheDipNamed.IsMatch(page.Html)).Select(page => page.Address + ": " + Beside(page.Html)).ToArray();

            Assert.True(naming.Length == 0, naming.Length + " pages name it once it is stopped:\n" + string.Join("\n", naming.Take(12)));

            static string[] Found(SiteSweep.Sweep sweep) => [.. sweep.Findings.Where(finding => !OfItsTime(finding)).Select(finding => finding.Kind + ": " + SiteSweepResult.Line(finding))];

            Assert.Empty(Found(after).Except(Found(before)));

            using (var host = new Host(store.Root, asSent: true))
            using (var client = host.CreateClient())
            {
                // An address of its own draws a page that names it nowhere and no error, since a link to it may be kept somewhere.
                foreach (var page in PagesOfTheDip)
                {
                    Assert.DoesNotMatch(TheDipNamed, await client.GetStringAsync(page));
                }

                Assert.DoesNotContain("M2", await client.GetStringAsync("/screens/paper/mine?universe=400"), StringComparison.Ordinal);

                store.Execute(
                    "INSERT INTO taken_trade (ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap, exit_price, exit_date, followed_through) VALUES " +
                    $"('M2', '2026-10-02T14:00:00Z', 'MID', '{DipRule.Name}', '2026-09-30', 'Energy', '50', '2026-10-01', 0, 1, '44', NULL, NULL, 5, NULL, NULL, NULL);");

                var mine = await client.GetStringAsync("/screens/paper/mine?universe=400");

                Assert.Contains("M2", mine, StringComparison.Ordinal);
                Assert.Contains("Short-term dip", mine, StringComparison.Ordinal);
            }
        }
    }

    // The answers a process keeps between pages, asked for with the dip running and then with it stopped: two surfaces of one process
    // over one file nothing writes between, a minute before the stop and a minute after it, on one day and inside one span of the
    // ten minutes a state is kept for.
    [Fact]
    public async Task AnAnswerKeptWhileAStrategyRanIsNeverGivenToAPageDrawnAfterItsStop()
    {
        var (store, _) = await FrozenDipStore();

        using (store)
        {
            AWeeksResearch(store);
            await StopTheDip(store);

            using var before = new Host(store.Root, FixedClock.At(TheStop.AddMinutes(-1), SessionZones.UnitedStates), asSent: true);
            using var after = new Host(store.Root, FixedClock.At(TheStop.AddMinutes(1), SessionZones.UnitedStates), asSent: true);
            using var running = before.CreateClient();
            using var stopped = after.CreateClient();

            var written = File.GetLastWriteTimeUtc(store.DatabaseFile);

            foreach (var page in PagesOfTheDip)
            {
                Assert.True(TheDipNamed.IsMatch(await running.GetStringAsync(page)), page + " names no dip while it runs.");
                Assert.False(TheDipNamed.IsMatch(await stopped.GetStringAsync(page)), page + " names it once it is stopped.");
            }

            Assert.Equal(written, File.GetLastWriteTimeUtc(store.DatabaseFile));
        }
    }
}
