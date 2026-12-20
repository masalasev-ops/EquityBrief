using System.Net;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The picker's version made from the running one with the stocks its own account holds struck out is named for what it does on
// every page and in every message, and every other version keeps its number; the name its orders are kept under is not touched.
// see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
public partial class ReadSurface
{
    static void MadeSkipping(TemporaryStore store, int made = 2) =>
        store.Execute(
            "INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES " +
            $"('GSPC', 1, NULL, NULL, NULL, 'past cases', NULL, '2026-11-20', 'r', '2026-11-20T13:00:00Z'), ('GSPC', {made}, NULL, NULL, NULL, 'held dropped', NULL, '2026-12-16', 'r', '2026-12-16T06:00:00Z');");

    [Fact]
    public async Task TheVersionSkippingTheStocksItHoldsIsNamedForWhatItDoesAndEveryOtherKeepsItsNumber()
    {
        using var store = new TemporaryStore().Migrated();

        MadeSkipping(store);

        var skipping = await new PaperReads(store.DatabaseFile).SkippingVersionsAsync();

        Assert.Equal([("S&P 500", 2)], skipping);

        var (two, one, small) = (OrderChanges.VersionWho(2, "S&P 500"), OrderChanges.VersionWho(1, "S&P 500"), OrderChanges.VersionWho(2, "S&P 600"));

        Assert.Equal("version 2 of the AI stock picker on the S&P 500 (paper only)", two);

        using (PickerNames.Use(skipping))
        {
            Assert.Equal("AI picker, skipping stocks it holds", OrderChanges.RuleOf(two));
            Assert.Equal(("ai-picker-skipping-stocks-it-holds", "AI picker, skipping stocks it holds", true), SinglePageApp.OrderTabFor(two));
            Assert.Equal("the AI picker, skipping stocks it holds (paper only) on the S&P 500", OrderChanges.AsDrawn(two));
            Assert.Equal("AI picker, skipping stocks it holds (paper only) on the S&P 500", OrderChanges.AsDrawn(OrderChanges.AccountOf(two)));
            Assert.Equal(("AI picker, skipping stocks it holds", "AI picker version 1"), (SinglePageApp.PaperVersionName(2, "S&P 500"), SinglePageApp.PaperVersionName(1, "S&P 500")));

            // Another version of the index, and the same number on another index, keep their own.
            Assert.Equal(("ai-picker-version-1", "AI picker version 1", true), SinglePageApp.OrderTabFor(one));
            Assert.Equal("AI picker version 2 (paper only) on the S&P 600", OrderChanges.AsDrawn(small));

            // The phone message names it and the row it is written from keeps the name it is compared by.
            var night = new DateOnly(2026, 12, 15);
            var change = new OrderChange(OrderChanges.NewOrders,"GSPC", two, "AAA", $"AAA, {two}: buy 10 shares at the open") { Row = new OrderRow { Rule = "Version 2 of the AI stock picker" } };
            var message = OrderChanges.Message(new OrderSummary(night, [change], false));

            Assert.Contains("== AI picker, skipping stocks it holds (paper only) on the S&P 500 ==", message, StringComparison.Ordinal);
            Assert.Contains("- AAA, the AI picker, skipping stocks it holds (paper only) on the S&P 500: buy 10 shares at the open", message, StringComparison.Ordinal);
            Assert.DoesNotContain("ersion 2", message, StringComparison.Ordinal);
            Assert.Equal(two, change.Who);
        }

        // Out of the request that named it, every version is drawn by its number, and the words a row is written with stand as they were.
        Assert.Equal(("Version 2 of the AI stock picker", "AI picker version 2"), (OrderChanges.RuleOf(two), StrategyNames.Read(OrderChanges.RuleOf(two))));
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

        Assert.Contains("<b>AI picker, skipping stocks it holds (paper only).</b>", picker, StringComparison.Ordinal);
        Assert.DoesNotContain("AI picker version 3", picker, StringComparison.Ordinal);

        using var changed = StatesStore();
        using var surface = new Host(changed.Root);
        using var reader = surface.CreateClient();
        var who = OrderChanges.VersionWho(3, "S&P 500");

        MadeSkipping(changed, made: 3);
        changed.Execute(
            "INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES " +
            $"('order-changes-named', '{StatesDay}', 'new', 0, 'GSPC', '{who}', 'AAA', 'AAA, {who}: buy 10 shares at the open', 0, '2026-10-06T09:00:00Z', NULL);");

        var orders = WebUtility.HtmlDecode(await reader.GetStringAsync("/screens/paper/orders?universe=500"));

        Assert.Contains("AI picker, skipping stocks it holds", orders, StringComparison.Ordinal);
        Assert.DoesNotContain("AI picker version 3", orders, StringComparison.Ordinal);
        Assert.DoesNotContain("ersion 3 of the AI stock picker", System.Text.RegularExpressions.Regex.Replace(orders, "<[^>]+>", " "), StringComparison.Ordinal);
    }
}
