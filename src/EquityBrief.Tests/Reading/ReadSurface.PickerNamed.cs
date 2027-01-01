using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Each version of the picker kept on paper is named for what it tests on every page and in every message, and one no store names a test
// for keeps its number; the name its orders are kept under is not touched.
// see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
// see: Everything running lists each test as what its rule does and what the test does instead
public partial class ReadSurface
{
    static void MadeSkipping(TemporaryStore store, int made = 2) =>
        store.Execute(
            "INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES " +
            $"('GSPC', 1, NULL, NULL, NULL, 'past cases', NULL, '2026-11-20', 'r', '2026-11-20T13:00:00Z'), ('GSPC', {made}, NULL, NULL, NULL, 'held dropped', NULL, '2026-12-16', 'r', '2026-12-16T06:00:00Z');");

    // A version that took the running one's place is the running account, since the night it began and not the first picker's.
    // see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
    [Fact]
    public void AVersionThatTookTheRunningOnesPlaceIsNamedAsRunningSinceItsOwnNight()
    {
        var made = new PickerVersionsRead(
            [],
            [new("GSPC", 3, "paper", new DateOnly(2026, 11, 29), 1), new("GSPC", 3, "running", new DateOnly(2026, 12, 15), 2), new("MID", 3, "running", new DateOnly(2026, 12, 21), 3)],
            new Dictionary<string, int>(),
            new DateOnly(2026, 12, 18));

        Assert.Equal("The AI stock picker, version 3, running since 15 Dec", JudgeScreen.VersionNumbers("GSPC", "S&P 500", [], [], made).Running);
        Assert.Equal("The AI stock picker", JudgeScreen.VersionNumbers("MID", "S&P 400", [], [], made).Running);
    }

    [Fact]
    public async Task EachVersionKeptOnPaperIsNamedForWhatItTestsAndOneWithNoTestReadKeepsItsNumber()
    {
        using var store = new TemporaryStore().Migrated();

        MadeSkipping(store);

        var tests = await new PaperReads(store.DatabaseFile).PickerTestsAsync();

        Assert.Equal([(("S&P 500", 1), "Reads how past cases ended"), (("S&P 500", 2), "Skips stocks it holds")], tests.OrderBy(one => one.Key.Made).Select(one => (one.Key, one.Value)));

        var (two, one, small) = (OrderChanges.VersionWho(2, "S&P 500"), OrderChanges.VersionWho(1, "S&P 500"), OrderChanges.VersionWho(2, "S&P 600"));

        Assert.Equal("version 2 of the AI stock picker on the S&P 500 (paper only)", two);

        using (PickerNames.Use(tests))
        {
            Assert.Equal("Skips stocks it holds, a test on paper", OrderChanges.RuleOf(two));
            Assert.Equal(("skips-stocks-it-holds-a-test-on-paper", "Skips stocks it holds, a test on paper", true), SinglePageApp.OrderTabFor(two));
            Assert.Equal("the version that skips stocks it holds, a test on paper, on the S&P 500", OrderChanges.AsDrawn(two));
            Assert.Equal("Skips stocks it holds, a test on paper, on the S&P 500", OrderChanges.AsDrawn(OrderChanges.AccountOf(two)));
            Assert.Equal("Skips stocks it holds, a test on paper", EquityBrief.Api.Reading.NightChangesScreen.Named(OrderChanges.AsDrawn(two), "S&P 500"));
            Assert.Equal(("Skips stocks it holds, a test on paper", "Reads how past cases ended, a test on paper"), (SinglePageApp.PaperVersionName(2, "S&P 500"), SinglePageApp.PaperVersionName(1, "S&P 500")));
            Assert.Equal(("The version that skips stocks it holds", "The version that reads how past cases ended"), (PickerNames.Short("S&P 500", 2), PickerNames.Short("S&P 500", 1)));

            // Another version of the index is named for its own test, and the same number on an index that has none keeps its number.
            Assert.Equal(("reads-how-past-cases-ended-a-test-on-paper", "Reads how past cases ended, a test on paper", true), SinglePageApp.OrderTabFor(one));
            Assert.Equal("version 2, kept on paper to compare, on the S&P 600", OrderChanges.AsDrawn(small));

            // The running version's fixed 5 and a version it replaced each have a tab of their own name, out of the running picker's.
            Assert.Equal("The running version's fixed-5 variant, a test on paper", SinglePageApp.OrderTabFor(OrderChanges.FixedFiveWho("p2", "S&P 500")).Name);
            Assert.Equal("An earlier version, replaced", SinglePageApp.OrderTabFor(OrderChanges.EarlierWho("p1", "S&P 500")).Name);
            Assert.Equal("picker", SinglePageApp.OrderTabOf(OrderChanges.Picker + " on the S&P 500"));

            // The phone message names it and the row it is written from keeps the name it is compared by.
            var night = new DateOnly(2026, 12, 15);
            var change = new OrderChange(OrderChanges.NewOrders,"GSPC", two, "AAA", $"AAA, {two}: buy 10 shares at the open") { Row = new OrderRow { Rule = "Version 2 of the AI stock picker" } };
            var message = OrderChanges.Message(new OrderSummary(night, [change], false));

            Assert.Contains("== Skips stocks it holds, a test on paper, on the S&P 500 ==", message, StringComparison.Ordinal);
            Assert.Contains("- AAA, the version that skips stocks it holds, a test on paper, on the S&P 500: buy 10 shares at the open", message, StringComparison.Ordinal);
            Assert.DoesNotContain("ersion 2", message, StringComparison.Ordinal);
            Assert.Equal(two, change.Who);
        }

        // Out of the request that named it, every version is drawn by its number, and the words a row is written with stand as they were.
        Assert.Equal(("Version 2 of the AI stock picker", "Version 2, kept on paper to compare"), (OrderChanges.RuleOf(two), StrategyNames.Read(OrderChanges.RuleOf(two))));
    }

    // The picker's page and the orders' page, each drawn over a store holding the version, name it and never its number.
    [Fact]
    public async Task ThePagesNameTheVersionSkippingTheStocksItHolds()
    {
        using var store = PickerIndexStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        MadeSkipping(store, made: 3);
        store.Execute("INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('GSPC', 3, 'paper', '2026-11-20', 'made', '2026-11-20T13:00:00Z');");

        var picker = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge?universe=500"));

        Assert.Contains("<b>Skips stocks it holds, a test on paper.</b>", picker, StringComparison.Ordinal);
        Assert.DoesNotContain("ersion 3, kept on paper", picker, StringComparison.Ordinal);

        using var changed = StatesStore();
        using var surface = new Host(changed.Root);
        using var reader = surface.CreateClient();
        var who = OrderChanges.VersionWho(3, "S&P 500");

        MadeSkipping(changed, made: 3);
        changed.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES " +
            $"('order-changes-named', '{StatesDay}', 'new', 0, 'GSPC', '{who}', 'AAA', 'AAA, {who}: buy 10 shares at the open', 0, '2026-10-06T09:00:00Z', NULL);");

        var orders = WebUtility.HtmlDecode(await reader.GetStringAsync("/screens/paper/orders?universe=500"));

        Assert.Contains("Skips stocks it holds, a test on paper", orders, StringComparison.Ordinal);
        Assert.DoesNotContain("ersion 3, kept on paper", orders, StringComparison.Ordinal);
        Assert.DoesNotContain("ersion 3 of the AI stock picker", System.Text.RegularExpressions.Regex.Replace(orders, "<[^>]+>", " "), StringComparison.Ordinal);
    }
}
