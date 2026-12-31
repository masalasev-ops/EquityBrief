using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A paper-only account's name as a page or a message draws it: what it is there to test, the index once in a heading, and the name
// its orders are kept under as it was; and a stock's page, which draws each account that has the stock under a tab of its own.
// see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
// see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
public partial class ReadSurface
{
    static readonly DateOnly NamedNight = new(2026, 12, 10);

    static readonly PickerAccountNames NamedVersions = new(new Dictionary<string, int>(StringComparer.Ordinal) { ["p1"] = 1, ["p2"] = 2 }, "p2", "The AI stock picker, version 2, running since 23 Nov");

    static string? NamedOn(string who) =>
        StockPlans.AccountName(who, "S&P 400", NamedVersions) ?? StockPlans.AccountName(who, "S&P 600", NamedVersions);

    // OKTA as 10 Dec 2026 held it: the running picker and a rule on the S&P 400 holding one buy alike, and a rule on the S&P 600
    // holding another, so each account's tab and card name its index, the strategies in the page's order and the picker after them.
    // On a page of one index none names it, and the picker's stopped fixed 5 has neither.
    [Fact]
    public void EachAccountsTabAndCardNameItsIndexOnAPageOfTwoIndexesAndNoneOnAPageOfOne()
    {
        var listed = new DateOnly(2026, 12, 3);

        OrderStatus Held(string index, string who, string? family = null, long shares = 120) => new(index, who, "OKTA", listed, OrderStatus.Bought) { Family = family, BoughtOn = listed.AddDays(1), Paid = 82.5m, Shares = shares, Stop = 78m, Money = $"{shares} shares" };

        var running = Held("MID", OrderChanges.Picker + " on the S&P 400");
        var rule = Held("MID", SetupNames.WhoOf("breakout", "S&P 400"), "breakout");
        var five = Held("MID", OrderChanges.FixedFiveWho("p2", "S&P 400"));
        var small = Held("SML", SetupNames.WhoOf("pullback", "S&P 600"), "pullback", 40);

        IReadOnlyList<(string Tab, string Card)> Accounts(params OrderStatus[] states) =>
            [.. StockPlans.Of("OKTA", new OrderStatusBook(NamedNight, true, states), 84m, [], null, null, _ => null, "400", NamedOn).Accounts.Select(account => (account.Name, Assert.Single(account.Live).Rule))];

        Assert.Equal(
            [
                ("Bounce in an uptrend on the S&P 600", "Bounce in an uptrend on the S&P 600"),
                ("New high on the S&P 400", "New high on the S&P 400"),
                ("The AI stock picker on the S&P 400", "The AI stock picker, version 2, running since 23 Nov on the S&P 400"),
            ],
            Accounts(running, rule, five, small));
        Assert.Equal([("New high", "New high"), ("The AI stock picker", "The AI stock picker, version 2, running since 23 Nov")], Accounts(running, rule, five));
        Assert.Equal([("The AI stock picker", "The AI stock picker, version 2, running since 23 Nov")], Accounts(running, five));
    }

    // One stock held on one index by the running version and by every other account of the picker's: a tab each for the running one,
    // plain statistics' and the two versions kept beside it, those three marked as kept to compare, and none for a version replaced
    // or the stopped fixed 5, whose trades are drawn nowhere. The times it was picked are the running version's alone.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    [Fact]
    public void AStocksPageGivesEachVersionKeptOnPaperATabAndTheReplacedOnesNone()
    {
        var listed = new DateOnly(2026, 12, 3);

        OrderStatus Held(string who, int at) => new("MID", who, "PLTR", listed.AddDays(-at), OrderStatus.Bought) { BoughtOn = listed.AddDays(1 - at), Paid = 82.5m + at, Shares = 120 + at, Stop = 78m, Money = $"{120 + at} shares" };

        var book = new OrderStatusBook(NamedNight, true,
        [
            Held(OrderChanges.VersionWho(1, "S&P 400"), 1), Held(OrderChanges.Picker + " on the S&P 400", 0), Held(OrderChanges.VersionWho(2, "S&P 400"), 2),
            Held(OrderChanges.EarlierWho("p1", "S&P 400"), 3), Held(OrderChanges.FixedFiveWho("p2", "S&P 400"), 4), Held(OrderChanges.PartnerWhoOn("S&P 400"), 5),
        ]);
        var view = StockPlans.Of("PLTR", book, 84m, [], null, null, _ => null, "400", NamedOn);
        var html = new MarkRenderer().StockPlans(view);

        Assert.Equal(["The AI stock picker, version 2, running since 23 Nov"], view.Every.Select(plan => plan.Rule));
        Assert.Equal("The AI stock picker, version 2, running since 23 Nov, bought", view.Every.Single().Flag);
        Assert.Equal(
            [("The AI stock picker", false), (PartnerPicks.AccountName, true), ("Version 1", true), ("Version 2", true)],
            view.Accounts.Select(account => (account.Name, account.Compared)));
        Assert.Equal(4, Regex.Matches(html, "<article class=\"sk-plan[^>]*data-key=").Count);
        Assert.Equal(3, Regex.Matches(html, MarkRenderer.KeptToCompare + ", still held").Count);
        Assert.DoesNotContain("paper only", Regex.Replace(html, "<[^>]+>", " "), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("replaced", html, StringComparison.Ordinal);
        Assert.DoesNotContain("fixed-5", html, StringComparison.Ordinal);

        // Where no strategy and not the running picker has it the page says so and opens on the first account that does.
        var compared = StockPlans.Of("PLTR", new OrderStatusBook(NamedNight, true, [.. book.States.Where(state => state.Who != OrderChanges.Picker + " on the S&P 400")]), 84m, [], null, null, _ => null, "400", NamedOn);

        Assert.Equal((0, PartnerPicks.AccountName), (compared.Live.Count, compared.Accounts.Single(account => account.Key == compared.Open).Name));
        Assert.Contains(MarkRenderer.NotOfItsOwn, new MarkRenderer().StockPlans(compared), StringComparison.Ordinal);
        Assert.DoesNotContain(MarkRenderer.NoLivePlan, new MarkRenderer().StockPlans(compared), StringComparison.Ordinal);

        // The sweep asks for every card the accounts with a tab hold, a version kept on paper's among them, and for none of the others'.
        var planted = html.Replace(WebUtility.HtmlEncode(OrderStatuses.Key(OrderChanges.VersionWho(1, "S&P 400"), "PLTR", listed.AddDays(-1))), string.Empty, StringComparison.Ordinal);

        Assert.Empty(SiteSweep.PlansDrawn("PLTR", html, book));
        Assert.StartsWith($"PLTR: {OrderChanges.VersionWho(1, "S&P 400")}'s plan placed 2 Dec is not drawn", Assert.Single(SiteSweep.PlansDrawn("PLTR", planted, book)), StringComparison.Ordinal);
    }

    // Every paper-only account on every index, drawn by each page and message that names one: Reached today, the order changes' tab,
    // whose mark of a paper account stands beside a name that does not say so itself, and phone message, the checks' messages, and the findings of the proof and of the sweep. Each says the account's one name and
    // none the words its orders are kept under; and a stock's page draws none among the times it was picked.
    [Fact]
    public void EveryPaperOnlyAccountIsDrawnByItsOneNameAndKeptUnderTheNameItHad()
    {
        var listed = new DateOnly(2026, 12, 3);
        var slot = new TimeOnly(10, 0);
        var other = new OrderStatus("GSPC", SetupNames.WhoOf("pullback", "S&P 500"), "OKTA", listed, OrderStatus.Bought) { Family = "pullback", BoughtOn = listed, Paid = 70m, Shares = 9, Stop = 60m };
        var read = 0;

        foreach (var (index, name) in new[] { ("MID", "S&P 400"), ("SML", "S&P 600") })
        {
            var universe = Universes.ByCode(index)!;

            foreach (var (who, kept, said) in new[]
            {
                (OrderChanges.VersionWho(1, name), $"version 1 of the AI stock picker on the {name} (paper only)", "ersion 1, kept on paper to compare"),
                (OrderChanges.PartnerWhoOn(name), $"the trained partner on the {name} (paper only)", "tatistics only, no AI, kept on paper to compare"),
                (OrderChanges.EarlierWho("p1", name), $"the AI stock picker on the {name}, its version under prompt p1 (paper only)", "n earlier version, replaced"),
                (OrderChanges.FixedFiveWho("p2", name), $"the AI stock picker on the {name}, a fixed 5 under prompt p2 (paper only)", "he running version's fixed-5 variant, a test on paper"),
            })
            {
                // The name its orders, its stored rows and every key are kept under.
                Assert.Equal(kept, who);

                var held = new OrderStatus(index, who, "OKTA", listed, OrderStatus.Bought) { BoughtOn = listed.AddDays(1), Paid = 82.5m, Shares = 120, Stop = 78m, Money = "120 shares, $9,900, risking $540" };
                var reached = new OrderStatus(index, who, "OKTA", listed, OrderStatus.NotBought) { ReachedOn = NamedNight, On = NamedNight, Reason = OrderStatuses.NoFreeCash };

                Assert.All(StockPlans.Of("OKTA", new OrderStatusBook(NamedNight, true, [held, other]), 84m, [], null, null, _ => null, "400", NamedOn).Every, plan => Assert.Equal(other.Family, plan.Family));
                Assert.Null(StockPlans.Of("OKTA", new OrderStatusBook(NamedNight, true, [reached]), 84m, [], null, null, _ => null, "400", NamedOn).Reached);

                var change = new OrderChange(OrderChanges.NewOrders, index, who, "OKTA", $"OKTA, {who}: buy at the open");
                var summary = new OrderSummary(NamedNight, [change], false);
                var watched = new Watched(index, ReachChecks.Buy, who, "OKTA", listed, null, 82.5m);
                var row = new ReachedRowView(ReachChecks.Buy, who, "OKTA", null, listed, null, 82.5m, 82m, slot, true) { FilledAt = 82.5m };
                var proof = new PicksProofResult(NamedNight, DateTimeOffset.UnixEpoch, PicksProofResult.Failed, 1, [new PicksProofLine(index, "OKTA", $"{who}: a new order for a stock its account holds or waits on")]);

                string[] drawn =
                [
                    new SinglePageApp().ReachedRegion(new ReachedView(NamedNight, false, NamedNight, slot, (NamedNight, slot), 1, 1, [row], [], [], []), universe),
                    SinglePageApp.OrderChangesCard(summary, NamedNight, index),
                    OrderChanges.Message(summary),
                    ReachChecks.Message(watched, name, slot, null),
                    FillCheck.Message(NamedNight, [watched], new Dictionary<string, DayLow>(StringComparer.Ordinal) { ["OKTA"] = new("OKTA", DateTimeOffset.UnixEpoch, 82m) }),
                    MarkRenderer.ProofCard([proof]),
                    proof.Message(),
                    SiteSweepResult.Line(new SiteSweepFinding("A stock (#/chart/OKTA)", string.Empty, string.Empty, SiteSweepResult.States, $"OKTA: {who}'s plan placed 3 Dec is not drawn")),
                    who,
                ];

                foreach (var (words, at) in drawn.Select((one, at) => (StrategyNames.Read(Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(one.Replace("<span class=\"oc-paper\">(paper only)</span>", string.Empty, StringComparison.Ordinal), "<[^>]+>", " ")), @"\s+", " ")), at)))
                {
                    Assert.True(words.Contains(said, StringComparison.Ordinal), $"{at}, {who}: {words}");
                    Assert.DoesNotMatch(@"under prompt|\(paper only\)|AI stock picker \(|ersion \d+ of the", words);
                    read++;
                }

                // A line a night stored keeps the name it had.
                Assert.Equal($"OKTA, {kept}: buy at the open", change.Shown);
            }
        }

        Assert.Equal(2 * 4 * 9, read);

        // Words naming a rule's account or the running picker's are left alone.
        Assert.Equal("Bounce in an uptrend on the S&P 400, $1,000 (paper only)", OrderChanges.AsDrawn("Bounce in an uptrend on the S&P 400, $1,000 (paper only)"));
        Assert.Equal("the AI stock picker on the S&P 400: buy", OrderChanges.AsDrawn("the AI stock picker on the S&P 400: buy"));
        Assert.Equal("the AI stock picker, version 2, running since 23 Nov", PickerNames.Drawn("the AI stock picker, version 2, running since 23 Nov"));
    }
}
