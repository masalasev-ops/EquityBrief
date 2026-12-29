using System.Net;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A version put live in another's place: what the old one still holds or waits on that night, and what it held until it was closed, keeps
// no order of the new one from being placed and marks no buy of its as a second. Within one version both still do.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
// see: No account holds one stock twice or places an order for a stock it holds or waits on
public partial class ReadSurface
{
    // The S&P 400's Strong earnings: it bought HELD on 3 December and has waited for WAIT since the 9th. On the night of the 28th both are
    // picked again, each to be bought at the next open in its range, by the version given.
    static IndexOrders PickedAgain(string by, IReadOnlyList<RevisionView> revisions, IReadOnlyList<PaperTaken> walked, IReadOnlyList<PaperTaken> earlier, DateOnly? bought = null)
    {
        const string Listed = "the live S&P 400 drift rule";
        var night = new DateOnly(2026, 12, 28);

        PlannedTradeRow Row(string owner, string ticker, DateOnly listed, DateOnly? filled) => new(
            owner, "MID", DriftRule.Name, ticker, listed, 1, 50m, 46m, null, 3m, 63,
            listed == night
                ? new PlanOrder("words", PlanPoints.NextOpen, null, 2, PlanPoints.TypicalStop(2), 46, null, 2, null, [], null, null, 63) { Range = new BuyRange(51, 46) }
                : new PlanOrder("words", "2.23 typical days under the close", 45, 20, PlanPoints.TypicalStop(2), 41, null, 2, null, [], null, null, 63),
            filled, filled is null ? null : listed == night ? 50m : 45m, false, null, null, null);

        return new IndexOrders(
            "MID",
            "S&P 400",
            [Row(Listed, "HELD", new(2026, 12, 1), new(2026, 12, 3)), Row(Listed, "WAIT", new(2026, 12, 9), null), Row(by, "HELD", night, bought), Row(by, "WAIT", night, bought)],
            [
                new AccountOrders(SetupNames.WhoOf(DriftRule.Name, "S&P 400"), false, [.. walked.Select(one => one.Trade)], [], DriftRule.Name)
                {
                    Walked = walked, EarlierWalked = earlier, Revisions = revisions, Settings = AccountSettings.Example, Worth = 100_000m,
                },
            ],
            [],
            new Dictionary<string, decimal>(StringComparer.Ordinal) { ["HELD"] = 50m, ["WAIT"] = 50m });
    }

    static PaperTaken HundredOf(string ticker, DateOnly listed, DateOnly bought, decimal at) =>
        new(new PaperTrade(ticker, bought, at, at - 4m, null, null, null, 1, Listed: listed), 100, null);

    static string[] StatesOf(IndexOrders orders, DateOnly night) =>
    [
        .. OrderStatuses.Of(orders, night, recorded: true)
            .Select(state => FormattableString.Invariant($"{state.Ticker} of {state.Listed:d MMM}: {state.Kind}{(state.Ranged ? " in its range" : string.Empty)}{(state.BoughtAgain ? " again" : string.Empty)}"))
            .Order(StringComparer.Ordinal),
    ];

    [Fact]
    public void WhatTheReplacedVersionHoldsOrWaitsOnStopsNoOrderOfTheNewOneAndMarksNoBuyOfIts()
    {
        const string Fresh = "the live S&P 400 drift rule, from 2026-12-28";
        var (night, next) = (new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 29));
        RevisionView[] revisions = [new(4, new(2026, 11, 16), night, null), new(5, night, null, null)];
        PaperTaken[] earlier = [HundredOf("HELD", new(2026, 12, 1), new(2026, 12, 3), 45m)];

        // That night both of its orders wait to buy at the open, beside the old one's holding and its own waiting order.
        Assert.Equal(["HELD of 1 Dec: bought", "HELD of 28 Dec: waiting in its range", "WAIT of 28 Dec: waiting in its range", "WAIT of 9 Dec: waiting"], StatesOf(PickedAgain(Fresh, revisions, [], earlier), night));

        // The next day it has bought both, neither of them again.
        PaperTaken[] both = [HundredOf("HELD", night, next, 50m), HundredOf("WAIT", night, next, 50m)];

        Assert.Equal(["HELD of 1 Dec: bought", "HELD of 28 Dec: bought", "WAIT of 28 Dec: bought", "WAIT of 9 Dec: waiting"], StatesOf(PickedAgain(Fresh, revisions, both, earlier, bought: next), next));
    }

    [Fact]
    public void OneVersionPlacesNoOrderForAStockItHoldsOrWaitsOnItself()
    {
        var night = new DateOnly(2026, 12, 28);
        RevisionView[] one = [new(4, new(2026, 11, 16), null, null)];
        var picked = PickedAgain("the live S&P 400 drift rule", one, [HundredOf("HELD", new(2026, 12, 1), new(2026, 12, 3), 45m)], []);

        Assert.Equal(["HELD of 1 Dec: bought", "HELD of 28 Dec: not-bought", "WAIT of 28 Dec: not-bought", "WAIT of 9 Dec: waiting"], StatesOf(picked, night));
        Assert.All(OrderStatuses.Of(picked, night, recorded: true).Where(state => state.Listed == night), state => Assert.Equal(PaperAccount.HeldAlready, state.RawReason));
    }

    // The read-only copy says of a pick what its strategy looks for and nothing of how it buys, since one index's rule buys at the next
    // open where another's waits for a lower price.
    // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
    [Fact]
    public void TheCopySaysWhatAPickIsHereForAndNothingOfHowItsStrategyBuys()
    {
        Assert.All(new[] { SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name }, family =>
        {
            var pick = new FamilyPickCell(new ListingCell("NEW", new(2026, 12, 28), 1, 0, 50m, []), 1, 50m, 45m, 60m, false, 2m, "closed at 50.00", []);
            var card = new FamilyCardView(family, "Strong", "h", "e", "r", 1, 1, null, 0, [], [], null) { Picks = [pick] };
            var why = WebUtility.HtmlDecode(Assert.Single(Blocks(new MarkRenderer { Copying = true }.FamilyCard(card), "<td class=\"why\">.*?</td>")));

            Assert.Equal($"<td class=\"why\">{MarkRenderer.SetupWords[family].Looks}</td>", why);
            Assert.DoesNotContain("bought", why, StringComparison.Ordinal);
        });
        Assert.Equal("A stock jumps after beating earnings.", MarkRenderer.SetupWords[DriftRule.Name].Looks);
    }
}
