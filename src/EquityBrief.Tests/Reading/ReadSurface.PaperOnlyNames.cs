using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A paper-only account's name as a page or a message draws it: "(paper only)" before the index, the index once in a heading,
// and the name its orders are kept under as it was.
// see: The same buy held by several accounts is one card naming each, and every picker account is named by its version
public partial class ReadSurface
{
    static readonly DateOnly NamedNight = new(2026, 12, 10);

    static readonly Dictionary<string, int> NamedVersions = new(StringComparer.Ordinal) { ["p1"] = 1, ["p2"] = 2 };

    static string? NamedOn(string who) =>
        StockPlans.AccountName(who, "S&P 400", NamedVersions, "p2") ?? StockPlans.AccountName(who, "S&P 600", NamedVersions, "p2");

    // OKTA as 10 Dec 2026 held it: the running picker and its fixed 5 on the S&P 400 holding one buy alike, and a rule on the S&P
    // 600 holding another, so the page names each account's index. The shared heading names theirs once, after both.
    [Fact]
    public void ASharedBuysHeadingNamesItsIndexOnceOnAPageOfTwoIndexesAndNoneOnAPageOfOne()
    {
        var listed = new DateOnly(2026, 12, 3);

        OrderStatus Held(string index, string who, long shares = 120) => new(index, who, "OKTA", listed, OrderStatus.Bought) { BoughtOn = listed.AddDays(1), Paid = 82.5m, Shares = shares, Stop = 78m, Money = $"{shares} shares" };

        var running = Held("MID", OrderChanges.Picker + " on the S&P 400");
        var five = Held("MID", OrderChanges.FixedFiveWho("p2", "S&P 400"));
        var earlier = Held("MID", OrderChanges.EarlierWho("p1", "S&P 400"));
        var small = Held("SML", SetupNames.WhoOf("pullback", "S&P 600"), 40) with { Family = "pullback" };

        IReadOnlyList<string> Headings(params OrderStatus[] states) =>
            [.. StockPlans.Of("OKTA", new OrderStatusBook(NamedNight, true, states), 84m, [], null, null, _ => null, "400", NamedOn).Live.Where(card => card.Picker).Select(card => card.Rule)];

        Assert.Equal(["The AI stock picker, version 2, and its fixed-5 variant (paper only) on the S&P 400: the same trade"], Headings(running, five, small));
        Assert.Equal(["The AI stock picker, version 2, and its fixed-5 variant (paper only): the same trade"], Headings(running, five));
        Assert.Equal(["The AI stock picker, version 2, Version 1 (paper only), and Version 2's fixed-5 variant (paper only) on the S&P 400: the same trade"], Headings(running, earlier, five, small));
        Assert.Equal(["Version 1 (paper only) on the S&P 400"], Headings(earlier, small));

        // Two accounts on two indexes each keep their own.
        Assert.Equal(
            "The AI stock picker, version 2 on the S&P 400, and Bounce in an uptrend on the S&P 600: the same trade",
            StockPlans.SameTradeHeading(["The AI stock picker, version 2 on the S&P 400", "Bounce in an uptrend on the S&P 600"]));
    }

    // Every paper-only account on every index, drawn by each page and message that names one: a stock's card, its flag and the
    // line of an order reached and not bought, Reached today, the order changes' tab and phone message, the checks' messages, and
    // the findings of the proof and of the sweep. Each says "(paper only)" and none after the index.
    [Fact]
    public void EveryPaperOnlyAccountIsDrawnWithPaperOnlyBeforeItsIndexAndKeptUnderTheNameItHad()
    {
        var listed = new DateOnly(2026, 12, 3);
        var slot = new TimeOnly(10, 0);
        var other = new OrderStatus("GSPC", SetupNames.WhoOf("pullback", "S&P 500"), "OKTA", listed, OrderStatus.Bought) { Family = "pullback", BoughtOn = listed, Paid = 70m, Shares = 9, Stop = 60m };
        var read = 0;

        foreach (var (index, name) in new[] { ("MID", "S&P 400"), ("SML", "S&P 600") })
        {
            var universe = Universes.ByCode(index)!;

            foreach (var (who, kept) in new[]
            {
                (OrderChanges.VersionWho(1, name), $"version 1 of the AI stock picker on the {name} (paper only)"),
                (OrderChanges.PartnerWhoOn(name), $"the trained partner on the {name} (paper only)"),
                (OrderChanges.EarlierWho("p1", name), $"the AI stock picker on the {name}, its version under prompt p1 (paper only)"),
                (OrderChanges.FixedFiveWho("p2", name), $"the AI stock picker on the {name}, a fixed 5 under prompt p2 (paper only)"),
            })
            {
                // The name its orders, its stored rows and every key are kept under.
                Assert.Equal(kept, who);

                var held = new OrderStatus(index, who, "OKTA", listed, OrderStatus.Bought) { BoughtOn = listed.AddDays(1), Paid = 82.5m, Shares = 120, Stop = 78m, Money = "120 shares, $9,900, risking $540" };
                var reached = new OrderStatus(index, who, "OKTA", listed, OrderStatus.NotBought) { ReachedOn = NamedNight, On = NamedNight, Reason = OrderStatuses.NoFreeCash };
                var sold = other with { Kind = OrderStatus.Sold, SoldAt = 61m, On = NamedNight };

                StockPlansView Page(Func<string, string?>? named, params OrderStatus[] states) =>
                    StockPlans.Of("OKTA", new OrderStatusBook(NamedNight, true, states), 84m, [], null, null, _ => null, "400", named);

                var card = Page(null, held, other).Every.Single(plan => plan.Picker);

                Assert.Equal(OrderStatuses.Key(who, "OKTA", listed), card.StatusKey);

                var change = new OrderChange(OrderChanges.NewOrders, index, who, "OKTA", $"OKTA, {who}: buy at the open");
                var summary = new OrderSummary(NamedNight, [change], false);
                var watched = new Watched(index, ReachChecks.Buy, who, "OKTA", listed, null, 82.5m);
                var row = new ReachedRowView(ReachChecks.Buy, who, "OKTA", null, listed, null, 82.5m, 82m, slot, true) { FilledAt = 82.5m };
                var proof = new PicksProofResult(NamedNight, DateTimeOffset.UnixEpoch, PicksProofResult.Failed, 1, [new PicksProofLine(index, "OKTA", $"{who}: a new order for a stock its account holds or waits on")]);

                string[] drawn =
                [
                    new MarkRenderer().StockPlans(Page(null, held, other)),
                    new MarkRenderer().StockPlans(Page(NamedOn, held, other)),
                    Page(null, reached, sold).Reached!,
                    Page(NamedOn, reached, sold).Reached!,
                    card.Flag,
                    new SinglePageApp().ReachedRegion(new ReachedView(NamedNight, false, NamedNight, slot, (NamedNight, slot), 1, 1, [row], [], [], []), universe),
                    SinglePageApp.OrderChangesCard(summary, NamedNight, index),
                    OrderChanges.Message(summary),
                    ReachChecks.Message(watched, name, slot, null),
                    FillCheck.Message(NamedNight, [watched], new Dictionary<string, DayLow>(StringComparer.Ordinal) { ["OKTA"] = new("OKTA", DateTimeOffset.UnixEpoch, 82m) }),
                    MarkRenderer.ProofBanner([proof], "#/run"),
                    MarkRenderer.ProofCard([proof]),
                    proof.Message(),
                    SiteSweepResult.Line(new SiteSweepFinding("A stock (#/chart/OKTA)", string.Empty, string.Empty, SiteSweepResult.States, $"OKTA: {who}'s plan placed 3 Dec is not drawn")),
                ];

                foreach (var (words, at) in drawn.Select((one, at) => (Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(one, "<[^>]+>", " ")), @"\s+", " "), at)))
                {
                    Assert.True(words.Contains("(paper only)", StringComparison.Ordinal), $"{at}, {who}: {words}");
                    Assert.DoesNotMatch(@"on the S&P \d{3}(, [a-z0-9 ]+)? \(paper only\)", words);
                    read++;
                }

                // A line a night stored keeps the name it had.
                Assert.Equal($"OKTA, {kept}: buy at the open", change.Shown);
            }
        }

        Assert.Equal(2 * 4 * 14, read);

        // Words naming a rule's account or the running picker's are left alone.
        Assert.Equal("Bounce in an uptrend on the S&P 400, $1,000 (paper only)", OrderChanges.AsDrawn("Bounce in an uptrend on the S&P 400, $1,000 (paper only)"));
        Assert.Equal("the AI stock picker on the S&P 400: buy", OrderChanges.AsDrawn("the AI stock picker on the S&P 400: buy"));
    }
}
