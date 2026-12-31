using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-05, item 4: on the night of 4 Dec 2026 the sweep found LFST's chart drawing a trade
// bought that no account held. It was held by version 1 of the AI stock picker on the S&P 600, a paper-only account, and its
// flag read "AI pick"; the page had been opened under the S&P 500, whose accounts' read the sweep held it to.
// see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
public partial class ReadSurface
{
    static readonly DateOnly ChartNight = new(2026, 12, 4);

    static OrderStatusBook ChartBook(string index, params OrderStatus[] states) => new(ChartNight, true, states);

    [Fact]
    public void EachFlagNamesTheAccountHoldingItsPlanAndAVersionKeptOnPaperIsAmongTheTimesItQualifiedInNone()
    {
        var listed = new DateOnly(2026, 11, 30);
        var bought = new DateOnly(2026, 12, 1);
        var version = new OrderStatus("SML", "version 1 of the AI stock picker on the S&P 600" + OrderChanges.PaperOnly, "LFST", listed, OrderStatus.Bought) { BoughtOn = bought, Paid = 14.01m, Shares = 714 };
        var running = new OrderStatus("SML", "the AI stock picker on the S&P 600", "LFST", listed.AddDays(-7), OrderStatus.Sold) { BoughtOn = listed.AddDays(-6), Paid = 13m, Shares = 700, On = listed.AddDays(-1), SoldAt = 13.5m };
        var rule = new OrderStatus("SML", SetupNames.WhoOf("breakout", "S&P 600"), "LFST", listed.AddDays(1), OrderStatus.Waiting) { Family = "breakout", Price = 13.9m };

        var view = StockPlans.Of("LFST", ChartBook("SML", version, running, rule), 14.4m, [], null, null, _ => null, "600");
        var flags = view.Every.ToDictionary(plan => plan.Listed, plan => plan.Flag);

        Assert.Equal(2, flags.Count);
        Assert.Equal("The AI stock picker, bought", flags[listed.AddDays(-7)]);
        Assert.Equal("New high, waiting", flags[listed.AddDays(1)]);

        // Each of the three accounts has a tab, the strategy's first and the version's last, and the chart holds a flag of each, the
        // version's naming it as its own account is named.
        // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
        Assert.Equal([false, false, true], view.Accounts.Select(account => account.Compared));
        Assert.Equal(["breakout", null, null], view.Accounts.Select(account => account.Family));
        Assert.Equal(view.Accounts.Select(account => account.Key).Order(StringComparer.Ordinal), view.Flagged.Select(plan => plan.Account).Order(StringComparer.Ordinal));
        Assert.Equal("Version 1, kept on paper to compare, bought", view.Flagged.Single(plan => plan.Listed == listed).Flag);
    }

    [Fact]
    public async Task AStocksPageOpenedUnderAnotherIndexIsHeldToTheAccountsOfTheIndexEachOfItsPlansNames()
    {
        var listed = new DateOnly(2026, 11, 30);
        const string Who = "the AI stock picker on the S&P 600";
        var held = new OrderStatus("SML", Who, "LFST", listed, OrderStatus.Bought) { BoughtOn = listed.AddDays(1), Paid = 14.01m, Shares = 714, Money = "714 shares, $10,000, risking $980" };
        var books = new Dictionary<string, OrderStatusBook>(StringComparer.Ordinal)
        {
            ["GSPC"] = ChartBook("GSPC"),
            ["MID"] = ChartBook("MID"),
            ["SML"] = ChartBook("SML", held),
        };

        string Html(string who) => $"<article class=\"sk-plan\" data-state=\"bought\" data-key=\"{System.Net.WebUtility.HtmlEncode(OrderStatuses.Key(who, "LFST", listed))}\"><p>Bought 1 Dec</p><dt>Bought</dt><dd data-words>{System.Net.WebUtility.HtmlEncode(held.Words["Bought ".Length..])}</dd><p>714 shares, $10,000, risking $980</p></article>";

        SiteSweep.Drawn Page(string address, params string[] who) => new(address, "S&P 500", string.Empty, 200, string.Concat(who.Select(Html)), TimeSpan.FromMilliseconds(10), true);

        async Task<IReadOnlyList<SiteSweepFinding>> States(SiteSweep.Drawn page) =>
            [.. (await SiteSweep.CheckAsync(page, new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal), code => Task.FromResult<OrderStatusBook?>(books[code]), away: false)).Found.Where(finding => finding.Kind is SiteSweepResult.States or SiteSweepResult.Money)];

        Assert.Empty(await States(Page("#/chart/LFST", Who)));
        Assert.Empty(await States(Page("#/name/LFST", Who)));

        // A plan no account on any index holds is still found, and an index's own page is held to that index's accounts alone.
        Assert.Contains(await States(Page("#/chart/LFST", "version 2 of the AI stock picker on the S&P 600 (paper only)")), finding => finding.Words.EndsWith("and no account holds it", StringComparison.Ordinal));
        Assert.Contains(await States(Page("#/paper/orders", Who)), finding => finding.Words.EndsWith("and no account holds it", StringComparison.Ordinal));

        // A version kept on paper holds one too, which a stock's page draws under a tab of its own: the page drawing both is clean, and
        // the one that leaves either out is named by the plan it does not draw.
        // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
        var version = OrderChanges.VersionWho(1, "S&P 600");

        books["SML"] = ChartBook("SML", held, held with { Who = version });

        Assert.Empty(await States(Page("#/chart/LFST", Who, version)));
        Assert.StartsWith($"LFST: {Who}'s plan placed 30 Nov is not drawn", Assert.Single(await States(Page("#/chart/LFST", version))).Words, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.PlansDrawn("LFST", Html(Who) + Html(version), books["SML"]));
        Assert.Equal([$"LFST: {version}'s plan placed 30 Nov is not drawn; the record says \"{held.Words}\""], SiteSweep.PlansDrawn("LFST", Html(Who), books["SML"]));
    }
}
