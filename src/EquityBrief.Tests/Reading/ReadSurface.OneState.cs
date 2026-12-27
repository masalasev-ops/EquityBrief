using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// One trade drawn on six pages: the same state, stop, take-profit, shares and cost on every one, each read by the sweep as the
// page draws it and held to the trade's one record.
// see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
public partial class ReadSurface
{
    // The facts a sweep reads, each with a figure no account holds planted in its place.
    static readonly string[] FiveFacts = ["state", SinglePageApp.StopFact, SinglePageApp.TakeProfitFact, SinglePageApp.SharesFact, SinglePageApp.CostFact];

    // A page as drawn with one fact of one trade drawn otherwise, none where the page draws no such fact of a live trade.
    static string? PlantedFact(string html, string fact, string states)
    {
        foreach (Match opened in Regex.Matches(html, $"<(?<tag>article|tr|p|dl|div)\\b[^>]*\\bdata-state=\"(?<state>{states})\" data-key=\"[^\"]*\"[^>]*>", RegexOptions.CultureInvariant))
        {
            if (opened.Value.Contains("data-names-only", StringComparison.Ordinal) && fact != "state")
            {
                continue;
            }

            if (fact == "state")
            {
                var state = opened.Groups["state"];

                return html[..state.Index] + "sold" + html[(state.Index + state.Length)..];
            }

            var end = html.IndexOf("</" + opened.Groups["tag"].Value + ">", opened.Index, StringComparison.Ordinal);

            foreach (var (mark, figure) in fact switch
            {
                SinglePageApp.SharesFact => new[] { (SinglePageApp.SharesFact, "(?<figure>\\d[\\d,]*)"), (SinglePageApp.MoneyFact, "(?<figure>\\d[\\d,]*) shares") },
                SinglePageApp.CostFact => [(SinglePageApp.CostFact, "\\$(?<figure>\\d[\\d,]*)"), (SinglePageApp.MoneyFact, "\\$(?<figure>\\d[\\d,]*)")],
                _ => [(fact, "\\$(?<figure>\\d[\\d,.]*\\d)")],
            })
            {
                if (Regex.Match(html[opened.Index..end], $"data-fact=\"{mark}\"[^>]*>[^<]*?{figure}", RegexOptions.CultureInvariant) is { Success: true } drawn)
                {
                    var at = opened.Index + drawn.Groups["figure"].Index;

                    return html[..at] + (fact is SinglePageApp.SharesFact or SinglePageApp.CostFact ? "7,777" : "7,777.77") + html[(at + drawn.Groups["figure"].Length)..];
                }
            }

            // A trade taking profit at no price, drawn with one.
            if (Regex.Match(html[opened.Index..end], $"data-fact=\"{fact}\"[^>]*>", RegexOptions.CultureInvariant) is { Success: true } none)
            {
                var at = opened.Index + none.Index + none.Length;

                return html[..at] + "$7,777.77 " + html[at..];
            }
        }

        return null;
    }

    static async Task<string[]> PlantedFindingsAsync(SiteSweep.Drawn page, string fact, OrderStatusBook book, string states)
    {
        if (PlantedFact(page.Html, fact, states) is not { } planted)
        {
            return [];
        }

        var (found, _) = await SiteSweep.CheckAsync(page with { Html = planted }, new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal), _ => Task.FromResult<OrderStatusBook?>(book), timed: false);

        return [.. found.Where(one => one.Kind == SiteSweepResult.States).Select(one => one.Words)];
    }

    // The S&P 400's night of 5 Oct: M1 bought on it by the breakout, M2 still waiting and M3 held, read on M1's page, Orders,
    // Accounts and Home; Plans on the night of 2 Oct that picked M1; and the AI stock picker's trades of its twelve nights. No page
    // differs from the record, and each of the five facts drawn otherwise on each page is found.
    [Fact]
    public async Task ADifferenceInEachOfTheFiveFactsOnEachPageIsFoundByTheSweep()
    {
        // The index's rules read the night of 5 Oct as they read 2 Oct's, so Plans draws the order bought on it and the one waiting.
        using var bought = SweptNight(night => night.Execute(
            "INSERT INTO index_family_night (index_code, session_date, members, breadth, market_open, settings, rebalanced) " +
            $"SELECT index_code, '{StatesDay}', members, breadth, market_open, settings, rebalanced FROM index_family_night WHERE index_code = 'MID' AND session_date = '{IndexNight}';"));
        using var picked = PlanTradesStore();
        using var pickers = PickerTabsStore();

        picked.Execute($"INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES ('order-changes-20261002', '{IndexNight}', 'new', -1, '', '', '', 'None tonight', 0, '2026-10-03T02:00:00Z', NULL);");

        pickers.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('ZZZ', '2026-11-20', '[]', 0, '{}', '[]');");
        pickers.Execute("INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES ('order-changes-20261120', '2026-11-20', 'new', -1, '', '', '', 'None tonight', 0, '2026-11-21T02:00:00Z', NULL);");

        var missed = new List<string>();

        foreach (var (named, store, index, address) in new[]
        {
            ("Home, one bought", bought, Universes.Mid, SiteSweep.OnIndex(SinglePageApp.HomeRoute, Universes.Mid)),
            ("Home, one waiting", bought, Universes.Mid, SiteSweep.OnIndex(SinglePageApp.HomeRoute, Universes.Mid)),
            ("Plans, a new idea", picked, Universes.Mid, SiteSweep.OnIndex(SinglePageApp.TonightRoute, Universes.Mid)),
            ("Plans, one bought on the day", bought, Universes.Mid, MarkRenderer.PlanHref("M1", Universes.Mid.Word)),
            ("Plans, one waiting", bought, Universes.Mid, MarkRenderer.PlanHref("M2", Universes.Mid.Word)),
            ("Orders", bought, Universes.Mid, SiteSweep.OnIndex(SinglePageApp.PaperOrdersRoute, Universes.Mid)),
            ("Accounts", bought, Universes.Mid, SiteSweep.OnIndex(SinglePageApp.PaperAccountsRoute, Universes.Mid)),
            ("a stock's page", bought, Universes.Mid, SinglePageApp.ChartRoute + "M1"),
            ("the picker's trades", pickers, Universes.Large, SiteSweep.OnIndex(SinglePageApp.PickerTradesRoute, Universes.Large)),
        })
        {
            var read = new ReadApi(store.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions());
            var book = await read.OrderStatusesAsync(index.Code, (await read.NewestNightAsync())!.Value, AccountSettings.Example);
            var page = await DrawnOnAsync(store, address, index);

            missed.AddRange(SiteSweep.TradeFacts(page.Html, book).Select(line => $"{named}, as drawn: {line}"));

            // Accounts says beneath each cost what the buy cost to trade, so the one cost drawn says it holds none of it.
            if (named == "Accounts" && !Regex.IsMatch(page.Html, "data-fact=\"cost\">\\$[\\d,]+<span class=\"row-note\" data-to-trade>\\+ (?:under \\$1|\\$[\\d,]+) to trade</span>"))
            {
                missed.Add("Accounts: a cost with nothing said of the cost of trading");
            }

            // Home draws its bought and its waiting orders as two kinds of card, each planted in.
            var states = named switch { "Home, one bought" => OrderStatus.Bought, "Home, one waiting" => OrderStatus.Waiting, _ => OrderStatus.Bought + "|" + OrderStatus.Waiting };

            // M1 takes profit at no price, so its bought card has no such line; one that has it is drawn below.
            foreach (var fact in FiveFacts.Where(one => named != "Home, one bought" || one != SinglePageApp.TakeProfitFact))
            {
                if ((await PlantedFindingsAsync(page, fact, book, states)).Length == 0)
                {
                    missed.Add($"{named}: {fact}, of {SiteSweep.FactsDrawn(page.Html).Count()} facts drawn at {page.Address}, which answered {page.Status}");
                }
            }
        }

        // A new idea on Home draws its order's two prices and no shares of the rule's account, and each price is held to the order.
        var night = DateOnly.Parse(IndexNight, CultureInfo.InvariantCulture);
        var orders = await new ReadApi(picked.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync(Universes.Mid.Code, night, AccountSettings.Example);
        var home = await DrawnOnAsync(picked, SiteSweep.OnIndex(SinglePageApp.HomeRoute, Universes.Mid), Universes.Mid);
        var idea = Regex.Match(home.Html, "<article class=\"home-idea fam-edge[^>]*data-key=\"[^\"]*\\|M1\\|[^\"]*\".*?</article>", RegexOptions.Singleline).Value;

        missed.AddRange(SiteSweep.TradeFacts(home.Html, orders).Select(line => $"Home, a new idea, as drawn: {line}"));

        foreach (var fact in new[] { SinglePageApp.StopFact, SinglePageApp.TakeProfitFact })
        {
            // M1 sells on a rising price and takes profit at none, so a take-profit is planted where that price is named.
            var drawn = Regex.Match(idea, $"data-fact=\"{fact}\">(?<figure>[^<]+)<").Groups["figure"];

            if (!drawn.Success || !SiteSweep.TradeFacts(idea[..drawn.Index] + "$7,777.77" + idea[(drawn.Index + drawn.Length)..], orders).Any())
            {
                missed.Add($"Home, a new idea: {fact} in {idea}");
            }
        }

        // A new idea's plan whose card set 96 and 108 draws the 95 and 110 its account's order holds.
        var order = new OrderStatus(Universes.Mid.Code, SetupNames.WhoOf("pullback", Universes.Mid.Name), "M1", night, OrderStatus.Waiting) { Family = "pullback", Price = 100m, Stop = 95m, TakeProfit = 110m, Shares = 50 };
        var plan = new MarkRenderer().PlanArticle(
            new PlanEntryView(PlanEntryView.New, "pullback", "M1") { Card = new DecisionCardView(Universes.Mid.Code, night, "pullback", "M1", "The pullback", 100m, 96m, 108m, [], null, Cap: 20), Close = 100m, Placed = order }, night, shown: true);

        Assert.Equal([new SiteSweep.DrawnFact(OrderStatuses.Key(order.Who, "M1", night), SinglePageApp.StopFact, "$95.00"), new(OrderStatuses.Key(order.Who, "M1", night), SinglePageApp.TakeProfitFact, "$110.00")], SiteSweep.FactsDrawn(plan).Where(one => one.Fact is SinglePageApp.StopFact or SinglePageApp.TakeProfitFact));

        var filled = order with { Kind = OrderStatus.Bought, BoughtOn = night, Paid = 100m };
        var boughtCard = MarkRenderer.BoughtGroup([new WaitingOrderView("pullback", "M1", night, 100m, night) { Paid = 100m, Status = filled }], Universes.Mid.Name, night);

        Assert.Contains(new SiteSweep.DrawnFact(OrderStatuses.Key(order.Who, "M1", night), SinglePageApp.TakeProfitFact, "$110.00"), SiteSweep.FactsDrawn(boughtCard));

        Assert.True(missed.Count == 0, string.Join("\n", missed));
    }

    // M1's plan on the night of 2 Oct, on the example and on a saved half of it: one size, the rule's own account's, and none worked
    // beside it for the reader. Home sizes an idea its order placed or one bought at the next open, so its card is drawn from one: an
    // order's size is marked as that order's, and one with no order says it is what the account would buy.
    // see: Every page gives an order the shares its strategy's own account buys
    [Fact]
    public async Task APlanStatesOneSizeAndItIsItsRulesOwnAccounts()
    {
        using var store = PlanTradesStore();

        async Task<string> PlanAsync() => Blocks((await DrawnOnAsync(store, MarkRenderer.PlanHref("M1", Universes.Mid.Word), Universes.Mid)).Html, "<article class=\"pl-plan[^>]*data-plan=\"M1\".*?</article>").Single();

        static string HomeOn(string? order) => new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with
        {
            Ideas = [new HomeIdea(EquityBrief.Core.Families.SetupFamilies.Pullback, "HAND", null, "A dip.", 100m, 90m, 125m, false, null) { OnItsAccount = "250 shares, $12,500", OrderKey = order }],
        }, string.Empty);

        var plan = await PlanAsync();

        AccountFile.Write(store.Root, new AccountSettings(50_000m, 1m, AccountSettings.ProposedCap));

        var own = await PlanAsync();
        var sized = new[] { plan, own }.Select(drawn => Regex.Match(Stripped(drawn), @"On the rule's account (?<shares>[\d,]+) shares, \$[\d,]+, risking \$[\d,]+, before trading costs")).ToArray();

        Assert.All(sized, one => Assert.True(one.Success, Stripped(plan)));
        Assert.All([plan, own], drawn => Assert.Single(Regex.Matches(drawn, "data-figure=\"[a-z-]*account\"")));
        Assert.All([plan, own], drawn => Assert.DoesNotContain("your account", Stripped(drawn).Replace("set your account's size and risk", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase));

        // Its order waits at $48.00 with its stop near it, so a tenth of each account sizes it: $10,000 and $5,000 over $48.00.
        Assert.Equal(["208", "104"], sized.Select(one => one.Groups["shares"].Value).ToArray());

        var key = OrderStatuses.Key(SetupNames.WhoOf("pullback", Universes.Mid.Name), "HAND", DateOnly.Parse(IndexNight, CultureInfo.InvariantCulture));

        Assert.Contains("On the rule's account 250 shares, $12,500, before trading costs if it is bought", Stripped(HomeOn(null)), StringComparison.Ordinal);
        Assert.DoesNotContain(SiteSweep.FactsDrawn(HomeOn(null)), one => one.Fact == SinglePageApp.MoneyFact);
        Assert.DoesNotContain("if it is bought", Stripped(HomeOn(key)), StringComparison.Ordinal);
        Assert.Contains(new SiteSweep.DrawnFact(key, SinglePageApp.MoneyFact, "250 shares, $12,500, before trading costs"), SiteSweep.FactsDrawn(HomeOn(key)));
    }

    // M2 on the S&P 400, held by the sector heavyweights' book with a stop of 41.25 and a take-profit of 67.50 and waiting under the
    // breakout, and M3, held by the breakout: each card says how its own account sells, the book's at that day's close and the swing
    // rule's at the next open.
    [Fact]
    public async Task ASwingRulesHoldingAndABooksEachSayHowTheirOwnAccountSells()
    {
        using var store = SweptNight();

        store.Execute("UPDATE index_heavyweight_holding SET stop = '41.25', take_profit = '67.5' WHERE index_code = 'MID' AND ticker = 'M2';");
        store.Execute($"INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('M2', '{StatesDay}', '50', '51', '49', '50.4', '50.4', 1000, 'eod', '{StatesDay}T22:00:00Z');");
        await new EquityBrief.Worker.Paper.OrderChangesRun(EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.Root, new QuietPhone()).RunAsync(DateOnly.Parse(StatesDay, CultureInfo.InvariantCulture), word: true, TextWriter.Null);

        string[] Held(string html, string family) =>
            [.. Regex.Matches(html, "<article class=\"sk-plan.*?</article>", RegexOptions.Singleline).Select(card => card.Value).Where(card => card.Contains($"data-state=\"bought\" data-key=\"{WebUtility.HtmlEncode(SetupNames.WhoOf(family, Universes.Mid.Name))}|", StringComparison.Ordinal))];

        var book = Stripped(Assert.Single(Held((await DrawnOnAsync(store, SinglePageApp.ChartRoute + "M2", Universes.Mid)).Html, EquityBrief.Core.Families.HeavyweightRule.Name)));
        var swing = Stripped(Assert.Single(Held((await DrawnOnAsync(store, SinglePageApp.ChartRoute + "M3", Universes.Mid)).Html, "breakout")));

        Assert.Contains("Sells at the close of a day that closes below its stop · at or above its take-profit $41.25 · $67.50", book, StringComparison.Ordinal);
        Assert.Contains("Sells at the next open after a close below its stop · at or above its take-profit", swing, StringComparison.Ordinal);
        Assert.DoesNotContain("at the close of a day", swing, StringComparison.Ordinal);
        Assert.DoesNotContain("at the next open", book, StringComparison.Ordinal);
    }

    // One pick of 2 Oct ordered at 147.50 by the live bounce, its stop 4 typical days of 4.4375 under it, 129.75, and by its
    // paper-only variant, its stop 3 under it, 134.1875: the live row carries its account's record and the variant's none of it,
    // neither its shares nor its fate, the variant's order still waiting once the live account has bought. A night still being
    // written is written for both.
    [Theory]
    [InlineData(OrderStatus.Waiting, true)]
    [InlineData(OrderStatus.Bought, true)]
    [InlineData(OrderStatus.NotRecorded, false)]
    public void AVariantsOrderNeverReadsTheLiveRulesRecord(string kind, bool apart)
    {
        var listed = LeftOutDays[1];
        var night = LeftOutDays[^1];

        static EquityBrief.Core.Loop.PlanOrder Order(double days) =>
            new("words", "1.13 typical days under the close", 147.5, 10, EquityBrief.Core.Loop.PlanPoints.TypicalStop(days), 140, null, 4.4375, null, [], null, null, 63);

        PlannedTradeRow Row(string owner, double days) =>
            new(owner, "MID", "pullback", "MTN", listed, 1, 152.61m, 149.06m, null, null, 10, Order(days), null, null, false, null, null, null);

        var live = new PaperAccountSource("list-pullback", "pullback", PaperAccountView.Live, "Live", "words", null, false, [], listed, Listed: "the live pullback rule");
        var variant = new PaperAccountSource("variant", "pullback", PaperAccountView.Variant, "V1", "a tighter stop", null, false, [], listed, Listed: "a tighter stop");
        var record = new OrderStatus("MID", SetupNames.WhoOf("pullback", "S&P 400"), "MTN", listed, kind) { Family = "pullback", Price = 147.5m, Stop = 129.75m, Shares = 67, BoughtOn = kind == OrderStatus.Bought ? LeftOutDays[2] : null, Paid = kind == OrderStatus.Bought ? 147.5m : null };
        var views = PaperBooks.Views([live, variant], [], [], AccountSettings.Example, LeftOutDays, night, LeftOutClose, _ => null);
        var page = PaperScreen.Page([live, variant], views, night, LeftOutDays, LeftOutClose, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, "pullback", "SPY", _ => null, settings: AccountSettings.Example);
        var drawn = RevisionScreen.WithOrders(page, [live, variant], [Row("the live pullback rule", 4), Row("a tighter stop", 3)], night, LeftOutDays, (_, _) => 150m, _ => null, new OrderStatusBook(night, true, [record]));

        var tighter = Assert.Single(drawn.Waiting["variant"]);

        Assert.Equal((147.5m, 134.1875m, apart ? null : record), (tighter.BuyPrice, tighter.Stop, tighter.Status));
        Assert.Equal(kind == OrderStatus.Bought ? [] : new OrderStatus?[] { record }, (drawn.Waiting.GetValueOrDefault("list-pullback") ?? []).Select(row => row.Status));
        Assert.All(drawn.Waiting.GetValueOrDefault("list-pullback") ?? [], row => Assert.Equal(129.75m, row.Stop));
    }

    // One page as the surface sends it, as the sweep asks for it.
    static async Task<SiteSweep.Drawn> DrawnOnAsync(TemporaryStore store, string address, UniverseChoice index)
    {
        using var host = new Host(store.Root, asSent: true);
        using var client = host.CreateClient();
        using var answer = await client.GetAsync(SinglePageApp.ServerRouteOf(address));

        return new SiteSweep.Drawn(address, index.Name, string.Empty, (int)answer.StatusCode, await answer.Content.ReadAsStringAsync(), TimeSpan.Zero, true);
    }
}
