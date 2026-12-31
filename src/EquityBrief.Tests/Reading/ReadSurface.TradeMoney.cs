using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A trade's money drawn one way on every page of a night: each per cent beside it is that money over the trade's cost with trading
// costs, and a replay draws the cost, buy, sale and result its Closed trades row or the picker's trades row draws.
// see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
public partial class ReadSurface
{
    // The pages a constructed night draws its trades' money on: the lists asked for, each trade's replay they link to, and the
    // stock page of each trade they draw a per cent for.
    static async Task<Dictionary<string, SiteSweep.Drawn>> MoneyPagesAsync(TemporaryStore store, UniverseChoice index, params string[] lists)
    {
        var pages = new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal);

        foreach (var address in lists)
        {
            pages[address] = await DrawnOnAsync(store, address, index);
        }

        foreach (var page in pages.Values.ToArray())
        {
            var more = Regex.Matches(page.Html, "data-replay-link href=\"(?<to>[^\"]+)\"").Select(link => WebUtility.HtmlDecode(link.Groups["to"].Value))
                .Concat(SiteSweep.CostShares(page.Html).Where(share => share.Key is not null).Select(share => SinglePageApp.ChartRoute + share.Key!.Split('|')[1]));

            foreach (var address in more.Distinct(StringComparer.Ordinal).Where(address => !pages.ContainsKey(address)))
            {
                pages[address] = await DrawnOnAsync(store, address, index);
            }
        }

        return pages;
    }

    static async Task<string[]> TradeMoneyFound(IReadOnlyDictionary<string, SiteSweep.Drawn> pages)
    {
        var found = new List<string>();

        foreach (var page in pages.Values)
        {
            var (said, _) = await SiteSweep.CheckAsync(page, pages, _ => Task.FromResult<OrderStatusBook?>(null), timed: false);

            found.AddRange(said.Where(one => one.Kind == SiteSweepResult.TradeMoney).Select(one => $"{page.Address}: {one.Words}"));
        }

        return [.. found];
    }

    // One per cent of cost with its words at their whole length, as two pages drawing one trade are held to each other.
    static SiteSweep.CostShare InFull(SiteSweep.CostShare share) => share with { Words = share.InFull };

    // Each replay a list links to draws one per cent of cost for its trade, with the cost, buy, sale and result the list's row draws.
    static string[] RepliesHeldToTheirRows(IReadOnlyDictionary<string, SiteSweep.Drawn> pages, string list, int replays)
    {
        var rows = SiteSweep.CostShares(pages[list].Html).Where(share => share.Key is not null).ToLookup(share => share.Key!, StringComparer.Ordinal);
        var replayed = pages.Values.Where(page => page.Address.StartsWith(SinglePageApp.ReplayRoute, StringComparison.Ordinal)).ToArray();
        var missed = new List<string>();

        if (replayed.Length < replays)
        {
            missed.Add($"{replayed.Length} replays drawn from {list}, fewer than {replays}");
        }

        foreach (var page in replayed)
        {
            var shares = SiteSweep.CostShares(page.Html).Where(share => share.Key is not null).ToArray();

            if (shares.Length != 1 || !rows[shares[0].Key!].Any())
            {
                missed.Add($"{page.Address} draws {shares.Length} per cents of cost, of keys {string.Join(", ", shares.Select(share => share.Key))}, none on {list}");
                continue;
            }

            var row = rows[shares[0].Key!].First();

            if (InFull(row) != InFull(shares[0]) || row.Sale is null)
            {
                missed.Add($"{page.Address} draws {shares[0]} where {list} draws {row}");
            }
        }

        return [.. missed];
    }

    // One per cent of cost on a page drawn otherwise: its money moved by a dollar, or its per cent by two tenths.
    static string PlantedCostShare(string html, bool money)
    {
        var span = Regex.Match(html, money ? "data-oc-result=\"(?<at>-?\\d+\\.\\d\\d)\"" : "data-oc\\b[^>]*>(?:<span[^>]*>)?(?<at>[+\\-]?\\d+\\.\\d)%");

        Assert.True(span.Success, "no per cent of cost to plant in");

        var at = span.Groups["at"];
        var moved = decimal.Parse(at.Value, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) + (money ? 1m : 0.2m);

        return html[..at.Index] + moved.ToString(money ? "0.00" : "+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + html[(at.Index + at.Length)..];
    }

    // The S&P 400's four trades sold each its own way: Closed trades, Accounts, What changed and Home, each sale's replay and each
    // stock's page draw every trade's money one way and each per cent as its money over its cost; a money or a per cent planted
    // otherwise on Closed trades is found on that page and against its replay.
    [Fact]
    public async Task AReplayDrawsTheCostBuySaleAndResultOfItsClosedTradesRowAndEachPerCentIsItsMoneyOverItsCost()
    {
        using var store = await FourSalesStore();

        // T1 pays a twentieth of its $4 risk a share to trade, so its result over its cost, about 2.0%, is not its 2.5% in price.
        store.Execute("UPDATE index_family_trade SET cost = 0.05 WHERE ticker = 'T1';");

        var closed = SiteSweep.OnIndex(SinglePageApp.PaperClosedRoute, Universes.Mid);
        var pages = await MoneyPagesAsync(
            store,
            Universes.Mid,
            closed,
            SiteSweep.OnIndex(SinglePageApp.PaperAccountsRoute, Universes.Mid),
            SiteSweep.OnIndex(SinglePageApp.PaperChangedRoute, Universes.Mid),
            SiteSweep.OnIndex(SinglePageApp.HomeRoute, Universes.Mid));

        var found = await TradeMoneyFound(pages);

        Assert.Equal([], found);
        Assert.Equal([], RepliesHeldToTheirRows(pages, closed, 4));
        Assert.Contains(SiteSweep.CostShares(pages[closed].Html), share => share.Key is { } key && key.Contains("|T1|", StringComparison.Ordinal) && share.Result != (share.Sale - share.Buy) * 25m);

        // Every trade's per cent on Closed trades is drawn on its stock's page too, so the two are compared.
        foreach (var share in SiteSweep.CostShares(pages[closed].Html).Where(share => share.Key is not null))
        {
            Assert.Contains(SiteSweep.CostShares(pages[SinglePageApp.ChartRoute + share.Key!.Split('|')[1]].Html), drawn => drawn.Key == share.Key && drawn.Result == share.Result);
        }

        foreach (var money in new[] { true, false })
        {
            var planted = new Dictionary<string, SiteSweep.Drawn>(pages, StringComparer.Ordinal) { [closed] = pages[closed] with { Html = PlantedCostShare(pages[closed].Html, money) } };
            var plantedFound = await TradeMoneyFound(planted);

            Assert.Contains(plantedFound, one => one.StartsWith(closed + ": ", StringComparison.Ordinal) && one.Contains("comes to", StringComparison.Ordinal));
            Assert.Contains(plantedFound, one => one.StartsWith(closed + ": ", StringComparison.Ordinal) && one.Contains("drawn otherwise on", StringComparison.Ordinal));
        }
    }

    // The AI stock picker and its earlier version on the S&P 500, each with a trade sold: their trades pages, each sale's replay and
    // each stock's page draw every trade's money one way, each replay the cost, buy, sale and result its row on the picker's trades
    // draws.
    [Fact]
    public async Task APickersReplayDrawsTheCostBuySaleAndResultOfItsRowOnThePickersTrades()
    {
        using var store = PickerStatesStore();

        foreach (var account in new[] { "version-2", SinglePageApp.RecordKey })
        {
            var trades = $"{SinglePageApp.PickerTradesRoute}?{Universes.Query}={Universes.Large.Word}&{JudgeTradesLink.AccountKey}={account}";
            var pages = await MoneyPagesAsync(store, Universes.Large, trades);
            var found = await TradeMoneyFound(pages);

            Assert.Equal([], found);
            Assert.Equal([], RepliesHeldToTheirRows(pages, trades, 1));
        }
    }

    // One line of a page: the money drawn, its per cent of cost with the money and cost its mark states, and what stands after it.
    static string CostLine(string money, decimal result, decimal cost, string after = "") =>
        string.Create(CultureInfo.InvariantCulture, $"<p><b>{money}</b> <span data-oc data-oc-result=\"{result:0.00}\" data-oc-cost=\"{cost:0.00}\" data-oc-buy=\"40.00\">+4.6% of cost, with trading costs</span>{after}</p>");

    // A cost drawn after a mark of $1,003.75, in its line as "on $X" with what it paid to trade or in its table row's cost cell,
    // is found where it stands $90 off and passes where it is the mark's.
    [Fact]
    public void ACostDrawnAfterAPerCentOfCostIsHeldToTheCostItsMarkStates()
    {
        static string Row(string price) =>
            $"<tr><td class=\"r num\" data-cost=\"1003.75\">{price}<span class=\"row-note\" data-to-trade>+ $4 to trade</span></td><td>{CostLine("+$46", 46.25m, 1_003.75m)}</td></tr>";

        Assert.Empty(SiteSweep.OfCostDrawn(CostLine("+$46", 46.25m, 1_003.75m, ", on $1,000 and $4 to trade")));
        Assert.Empty(SiteSweep.OfCostDrawn(CostLine("+$46", 46.25m, 1_003.75m, ", on $1,003.75")));
        Assert.Empty(SiteSweep.OfCostDrawn(Row("$1,000")));

        Assert.Equal(
            ["\"+4.6% of cost, with trading costs\" stands on a cost drawn as on $1,090 and $4 to trade, where its mark states $1,003.75"],
            SiteSweep.OfCostDrawn(CostLine("+$46", 46.25m, 1_003.75m, ", on $1,090 and $4 to trade")));
        Assert.Single(SiteSweep.OfCostDrawn(CostLine("+$46", 46.25m, 1_003.75m, ", on $913.75")));
        Assert.Single(SiteSweep.OfCostDrawn(Row("$1,090")));
    }

    // Money drawn to the cent is held to the cent: beside a mark of $46.25, "$46.26" is found and "$46.25" passes, as whole
    // dollars pass within half of one.
    [Fact]
    public void MoneyDrawnToTheCentBesideAPerCentOfCostIsHeldToTheCent()
    {
        Assert.Empty(SiteSweep.OfCostDrawn(CostLine("+$46.25", 46.25m, 1_003.75m)));
        Assert.Empty(SiteSweep.OfCostDrawn(CostLine("+$46", 46.25m, 1_003.75m)));
        Assert.Equal(["\"+4.6% of cost, with trading costs\" stands beside +$46.26, where its mark states $46.25"], SiteSweep.OfCostDrawn(CostLine("+$46.26", 46.25m, 1_003.75m)));
        Assert.Single(SiteSweep.OfCostDrawn(CostLine("+$47", 46.25m, 1_003.75m)));
    }

    // "Under $1" stands for less than a dollar either way: beside a mark of $5.00 it is found and beside $0.40 it passes.
    [Fact]
    public void UnderADollarBesideAPerCentOfCostStandsForLessThanADollarEitherWay()
    {
        Assert.Empty(SiteSweep.OfCostDrawn(CostLine("under $1", 0.40m, 1_003.75m)));
        Assert.Empty(SiteSweep.OfCostDrawn(CostLine("under $1", -0.40m, 1_003.75m)));
        Assert.Equal(["\"+4.6% of cost, with trading costs\" stands beside under $1, where its mark states $5.00"], SiteSweep.OfCostDrawn(CostLine("under $1", 5m, 1_003.75m)));
    }

    // A page alone: a per cent that is not its money over its cost, and one with no per cent, are each found; one that is, whichever
    // way its half rounds, is not; and one trade drawn two ways on one page is found.
    [Fact]
    public void APerCentOfCostIsHeldToItsMoneyOverItsCostToTheTenth()
    {
        static string Span(string key, decimal result, decimal cost, string words) =>
            string.Create(CultureInfo.InvariantCulture, $"<span class=\"row-note\" data-oc data-oc-key=\"{key}\" data-oc-result=\"{result:0.00}\" data-oc-cost=\"{cost:0.00}\" data-oc-buy=\"50.00\" data-oc-sale=\"45.00\">{words}</span>");

        // -$90 on $1,000 is -9.0%; $1.50 on $1,000 is 0.15%, drawn +0.1% or +0.2% as its half rounds, and $1.60 is 0.16%, +0.2%.
        Assert.Empty(SiteSweep.OfCostFaults(Span("a|AAA|2026-12-01", -90m, 1_000m, "-9.0% of cost, with trading costs")));
        Assert.Empty(SiteSweep.OfCostFaults(Span("a|AAA|2026-12-01", 1.5m, 1_000m, "+0.1% of cost, with trading costs")));
        Assert.Empty(SiteSweep.OfCostFaults(Span("a|AAA|2026-12-01", 1.5m, 1_000m, "+0.2% of cost, with trading costs")));
        Assert.Single(SiteSweep.OfCostFaults(Span("a|AAA|2026-12-01", 1.6m, 1_000m, "+0.1% of cost, with trading costs")));
        Assert.Equal(
            ["\"-10.0% of cost, with trading costs\" stands beside -$90.00 on a cost of $1,000.00, which comes to -9.0%"],
            SiteSweep.OfCostFaults(Span("a|AAA|2026-12-01", -90m, 1_000m, "-10.0% of cost, with trading costs")));
        Assert.Single(SiteSweep.OfCostFaults(Span("a|AAA|2026-12-01", -90m, 1_000m, "of cost, with trading costs")));

        var page = new SiteSweep.Drawn("#/paper/closed", "S&P 500", string.Empty, 200, Span("a|AAA|2026-12-01", -90m, 1_000m, "-9.0% of cost, with trading costs") + Span("a|AAA|2026-12-01", -91m, 1_000m, "-9.1% of cost, with trading costs"), TimeSpan.Zero, true);

        Assert.Equal(["AAA's trade listed 1 Dec 2026 in a is drawn two ways on this page: its profit or loss is -$90.00 here and -$91.00 there"], SiteSweep.OfCostAcross(page, new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal)));
        Assert.Empty(SiteSweep.OfCostAcross(page with { Newest = false }, new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal)));
    }

    // A page works its per cent from the trade's own figures and its mark states them to the cent. $349.72 on $7,520.84 stands for
    // $349.715 to $349.725 on $7,520.835 to $7,520.845, so for 4.64994% to 4.65008%, drawn +4.6% or +4.7%; a cent more is past
    // the half and a cent less short of it. $20.15 on $10.00 stands for 201.349% to 201.651% and -$9.50 on it for -95.098% to
    // -94.903%, where the cost's half cent counts as much as the money's.
    [Theory]
    [InlineData("349.72", "7520.84", "+4.6", true)]
    [InlineData("349.72", "7520.84", "+4.7", true)]
    [InlineData("349.72", "7520.84", "+4.5", false)]
    [InlineData("349.72", "7520.84", "+4.8", false)]
    [InlineData("349.73", "7520.84", "+4.6", false)]
    [InlineData("349.73", "7520.84", "+4.7", true)]
    [InlineData("349.71", "7520.84", "+4.7", false)]
    [InlineData("349.71", "7520.84", "+4.6", true)]
    [InlineData("20.15", "10.00", "+201.2", false)]
    [InlineData("20.15", "10.00", "+201.3", true)]
    [InlineData("20.15", "10.00", "+201.7", true)]
    [InlineData("20.15", "10.00", "+201.8", false)]
    [InlineData("-9.50", "10.00", "-95.2", false)]
    [InlineData("-9.50", "10.00", "-95.1", true)]
    [InlineData("-9.50", "10.00", "-94.9", true)]
    [InlineData("-9.50", "10.00", "-94.8", false)]
    public void APerCentOfCostIsHeldToWhatItsMoneyAndItsCostToTheCentMayStandFor(string result, string cost, string drawn, bool passes)
    {
        string[] found = [.. SiteSweep.OfCostFaults($"<span class=\"row-note\" data-oc data-oc-key=\"a|AAA|2026-12-01\" data-oc-result=\"{result}\" data-oc-cost=\"{cost}\" data-oc-buy=\"50.00\">{drawn}% of cost, with trading costs, so far</span>")];

        Assert.Equal(passes ? 0 : 1, found.Length);
        Assert.All(found, words => Assert.StartsWith($"\"{drawn}% of cost, with trading costs, so far\" stands beside ", words, StringComparison.Ordinal));
    }
}
