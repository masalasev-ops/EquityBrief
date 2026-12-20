using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the correction of 2026-12-01 to 24.53's pass. A trade is sized from the price it buys at from the
// first session the rule binds, worked by hand; the picks proof's account part holds the order changes and Reached today to
// each account's walk, share counts and all; a pick its account holds places no order; the order changes drawn a tab an
// account copy each tab's rows as plain lines for a broker, line by line; a held card whose order its fill step ended reads
// ended; a plan taking profit in steps says each; the S&P 400's and 600's reward to risk is worked from the night's bands; and
// the picker's draw of a night is stored once with its seed and read back the same.
// see: A trade is sized from the price it buys at and an order from the price it buys at with the stop its plan places from it
// see: The picks proof holds the order changes and Reached today to each account's walk, account by account with every share count
// see: The order changes are drawn a tab an account with each order in a broker's words, and copied as a list for a broker
// see: The picker's random draw of a night is stored with its seed and every comparison of that night reads it
public partial class FixtureExpectations
{
    [Fact]
    public void ATradeBoughtFromTheFirstSessionTheRuleBindsIsSizedFromThePriceItBoughtAt()
    {
        // EBAY's plan was set at the night's close of 115.59 and bought at 111.33 with its stop at 96.24. Sized from the close,
        // $1,000 / (115.59 - 96.24) = 51.68 buys 51 shares, risking 51 x 15.09 = $769.59 at the price paid; sized from the price
        // paid, $1,000 / 15.09 = 66.27 buys 66, risking $995.94, the account's 1%.
        var before = PaperAccount.SizedAtTheBuyFrom.AddDays(-1);
        var from = PaperAccount.SizedAtTheBuyFrom;

        PaperTrade Ebay(DateOnly bought) => new("EBAY", bought, 111.33m, 96.24m, null, null, null, 1, Planned: 115.59m);

        long SharesOf(DateOnly bought) =>
            PaperAccount.Walk(AccountSettings.Example, [Ebay(bought)], [bought], (_, _) => 111.33m).Trades.Single().Shares;

        Assert.Equal(51, SharesOf(before));
        Assert.Equal(66, SharesOf(from));
        Assert.Equal(115.59m, Ebay(before).SizedAt);
        Assert.Equal(111.33m, Ebay(from).SizedAt);
    }

    // The account part of the picks proof over a constructed night: a rules' fill of 66 shares and a picker's pick its cash
    // missed. Stored as the accounts walked them it finds nothing; a fill line naming 51 shares, a fill line for the pick the cash
    // missed and Reached today recording that pick bought each come back.
    [Fact]
    public void ThePicksProofHoldsTheOrderChangesAndReachedTodayToEachAccountsWalk()
    {
        var night = ChangeNight;
        var ebay = new PaperTrade("EBAY", night, 111.33m, 96.24m, null, null, null, 1, Target: 141.50m);
        var idxx = new PaperTrade("IDXX", night, 730.11m, 686.60m, null, null, null, 2, Target: 817.13m);
        var rules = new AccountOrders("Bounce in an uptrend on the S&P 500", false, [ebay], [], "pullback") { Walked = [new PaperTaken(ebay, 66, null)] };
        var picker = new PickerAccountOrders(OrderChanges.Picker + " on the S&P 500", [new PickerOrder("IDXX", ChangePrevious, null, idxx, null, null) { Skipped = PaperAccount.UnderTheCash }]);
        IndexOrders[] indices = [new IndexOrders("GSPC", "S&P 500", [], [rules], [], new Dictionary<string, decimal>(StringComparer.Ordinal)) { PickerAccounts = [picker] }];
        var stored = OrderChanges.Of(night, ChangePrevious, indices).Changes;
        var book = new OrderStatusBook(night, true, OrderStatuses.Of(indices[0], night, true));
        var idxxRecorded = AccountProof.RecordedOf(ReachChecks.Reached, 730.11m, new TimeOnly(10, 0), book.Of(picker.Who, "IDXX", ChangePrevious));

        Assert.Equal("Not bought: " + OrderStatuses.NoFreeCash, idxxRecorded);
        Assert.Empty(AccountProof.Check(night, indices, stored, [new AccountProof.ReachedBuy("GSPC", picker.Who, "IDXX", idxxRecorded)]));

        // A fill line naming the shares a close would size, 51, against the account's 66.
        var fill = stored.Single(change => change.List == OrderChanges.Filled);
        OrderChange[] wrongShares = [.. stored.Where(change => change != fill), fill with { Row = fill.Row! with { Shares = 51 } }];

        Assert.Equal(["EBAY: Bounce in an uptrend on the S&P 500: the account bought 66 shares and the order changes say 51 shares"], AccountProof.Check(night, indices, wrongShares, []).Select(line => line.Ticker + ": " + line.Words));

        // The order read in place of the account: the pick the cash missed drawn as a fill, and Reached today recording it bought.
        OrderChange[] orderRead = [.. stored.Where(change => change.Ticker != "IDXX"), new OrderChange(OrderChanges.Filled, "GSPC", picker.Who, "IDXX", "IDXX, the AI stock picker on the S&P 500: bought at $730.11")];

        Assert.Equal(
            ["IDXX: the AI stock picker on the S&P 500: the order changes name a fill the account bought none of", "IDXX: the AI stock picker on the S&P 500: the order changes name a fill no account's walk made", "IDXX: the AI stock picker on the S&P 500: Reached today records it bought and the account bought none of it"],
            AccountProof.Check(night, indices, orderRead, [new AccountProof.ReachedBuy("GSPC", picker.Who, "IDXX", "Bought at $730.11")]).Select(line => line.Ticker + ": " + line.Words));
    }

    // MSCI on the S&P 500's pullback, its first listed 17 Nov and bought 20 Nov and its second listed 24 Nov and bought 25 Nov, both
    // before the night of 1 Dec the rule binds from: the walk buys both and the proof names neither. The same second trade listed
    // on 1 Dec is bought by no walk; and were an account ever to have bought one, the rules' or the picker's, the proof names it.
    [Fact]
    public void NoAccountBuysAStockItHoldsFromTheNightTheRuleBindsAndTheProofNamesOneThatDid()
    {
        var binds = OrderChanges.OneHoldingFrom;
        var first = new PaperTrade("MSCI", new DateOnly(2026, 11, 20), 618.4682m, 554.3555m, null, null, null, 1, Listed: new DateOnly(2026, 11, 17));
        PaperTrade Second(DateOnly listed) => new("MSCI", listed.AddDays(1), 631m, 612.78m, null, null, null, 1, Listed: listed);
        var early = Second(new DateOnly(2026, 11, 24));
        var late = Second(binds);

        IReadOnlyList<string?> Walked(PaperTrade second) =>
            [.. PaperAccount.Walk(AccountSettings.Example with { PositionCap = PaperAccount.AccountCap }, [first, second], [first.Bought, second.Bought], (_, _) => 600m, oneHoldingFrom: binds).Trades.Select(one => one.Skipped)];

        Assert.Equal([null, null], Walked(early));
        Assert.Equal([null, PaperAccount.HeldAlready], Walked(late));

        IReadOnlyList<string> Proof(PaperTrade second)
        {
            var rules = new AccountOrders("Bounce in an uptrend on the S&P 500", false, [first, second], [], "pullback") { Walked = [new PaperTaken(first, 12, null), new PaperTaken(second, 15, null)] };
            var picker = new PickerAccountOrders(OrderChanges.Picker + " on the S&P 500", [.. new[] { first, second }.Select(one => new PickerOrder("MSCI", one.ListedOn, null, one, null, null) { Shares = 12 })]);

            return [.. AccountProof.Check(new DateOnly(2026, 12, 20), [new IndexOrders("GSPC", "S&P 500", [], [rules], [], new Dictionary<string, decimal>(StringComparer.Ordinal)) { PickerAccounts = [picker] }], [], []).Select(line => line.Words)];
        }

        Assert.Empty(Proof(early));
        Assert.Equal(
            ["Bounce in an uptrend on the S&P 500: bought again on 2 Dec while it held the stock already", "the AI stock picker on the S&P 500: bought again on 2 Dec while it held the stock already"],
            Proof(late));
    }

    // From the first night the rule binds, a picker's pick of a stock its account holds places no order: no new order line, no
    // line saying it was not bought, and the session's checks watch nothing of it.
    [Fact]
    public void APickItsAccountHoldsPlacesNoOrderAndNoListNamesIt()
    {
        var night = OrderChanges.OneHoldingFrom;
        var held = new PaperTrade("AIZ", night.AddDays(-6), 319.75m, 300m, null, null, null, 1);
        var earlier = new PickerOrder("AIZ", night.AddDays(-7), new BuyRange(325, 310), held, null, null) { Shares = 31 };
        var again = new PickerOrder("AIZ", night, new BuyRange(331.08, 316.58), null, null, null) { Stop = 312m };
        var picker = new PickerAccountOrders(OrderChanges.Picker + " on the S&P 500", [earlier, again], AccountSettings.Example, 100_000m);
        var summary = OrderChanges.Of(night, night.AddDays(-1), [new IndexOrders("GSPC", "S&P 500", [], [], [], new Dictionary<string, decimal>(StringComparer.Ordinal)) { PickerAccounts = [picker] }]);

        Assert.True(OrderChanges.PlacesNoOrder(picker.Orders, again, night));
        Assert.False(OrderChanges.PlacesNoOrder(picker.Orders, earlier, night));
        Assert.DoesNotContain(summary.Changes, change => change.Ticker == "AIZ");
    }

    // The section over a constructed night holding orders on every account and every index: each tab's copied list, read off
    // its rows, is the broker's lines worked by hand, line by line.
    [Fact]
    public void TheOrderChangesCopyEachTabsRowsAsTheBrokersLinesLineByLine()
    {
        var night = ChangeNight;
        var close = new Dictionary<string, decimal>(StringComparer.Ordinal) { ["EBAY"] = 113.27m };

        // The rules' EBAY on the S&P 500, a limit at 111.33 over its plan's stop of 96.24: 66 shares, worked above.
        var row = new PlannedTradeRow("the live Bounce in an uptrend on the S&P 500", "GSPC", "pullback", "EBAY", night, 1, 115.59m, 113.63m, null, null, 10,
            new PlanOrder("the average within 3 sessions", PlanPoints.Average, 111.33, 3, PlanPoints.TypicalStop(2), 113.63, null, 7.545, null, [], null, null, 10),
            null, null, false, null, null, null);
        var account = new AccountOrders("Bounce in an uptrend on the S&P 500", false, [], [], "pullback") { Settings = AccountSettings.Example, Worth = 100_000m };

        // The picker's VFC on the S&P 400 in its range 18.96 to 21.26 over a stop at 18.00: 3.26 a share at the top, $1,000 /
        // 3.26 = 306.7, 306 shares, under the cap's 470, $6,505.56.
        PickerAccountOrders Picker(string who, string ticker) =>
            new(who, [new PickerOrder(ticker, night, new BuyRange(21.26, 18.96), null, null, null) { Stop = 18m }], AccountSettings.Example, 100_000m);

        IndexOrders[] indices =
        [
            new IndexOrders("GSPC", "S&P 500", [row], [account], [], close) { PickerAccounts = [Picker(OrderChanges.VersionWho(1, "S&P 500"), "APP")] },
            new IndexOrders("MID", "S&P 400", [], [], [], new Dictionary<string, decimal>(StringComparer.Ordinal)) { PickerAccounts = [Picker(OrderChanges.Picker + " on the S&P 400", "VFC"), Picker(OrderChanges.VersionWho(2, "S&P 400"), "SIRI")] },
            new IndexOrders("SML", "S&P 600", [], [], [], new Dictionary<string, decimal>(StringComparer.Ordinal)) { PickerAccounts = [Picker(OrderChanges.PartnerWhoOn("S&P 600"), "KSS")] },
        ];
        var summary = OrderChanges.Of(night, ChangePrevious, indices);
        var html = SinglePageApp.OrderChangesCard(summary, night, "GSPC");
        var last = PlanOrderWords.LastDay(night, 3).ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture);
        var ranged = PlanOrderWords.LastDay(night, BuyRanges.OrderSessions).ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture);

        string Panel(string tab, string index) =>
            Regex.Match(SinglePageApp.OrderChangesCard(summary, night, index), $"<div class=\"oc-panel\" role=\"tabpanel\" data-oc-panel=\"{tab}\".*?</details></div>", RegexOptions.Singleline).Value;

        IReadOnlyList<string> Copied(string tab, string index) =>
            [.. Regex.Matches(Panel(tab, index), "data-broker=\"([^\"]*)\"").SelectMany(match => System.Net.WebUtility.HtmlDecode(match.Groups[1].Value).Split('\n', StringSplitOptions.RemoveEmptyEntries))];

        // "Copy all three indices" on a tab, the same whichever index the page reads: each index's lines under its name, and one
        // with none left out.
        string AllCopied(string tab, string index) => System.Net.WebUtility.HtmlDecode(Regex.Match(Panel(tab, index), "data-oc-all=\"([^\"]*)\"").Groups[1].Value);

        string Ranged(string ticker) => $"Buy 306 {ticker} at the open if at or under $21.26; above it, a limit at $21.26 for 2 days; under $18.96, no trade good until {ranged}";

        // Each tab draws the orders of the index the page reads and no other's, and no page draws an index chip.
        // see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
        Assert.Equal([$"Buy 66 EBAY limit $111.33 good until {last}"], Copied("rules", "GSPC"));
        Assert.Empty(Copied("rules", "MID"));
        Assert.Equal([Ranged("VFC")], Copied("picker", "MID"));
        Assert.Empty(Copied("picker", "GSPC"));
        Assert.Equal([Ranged("KSS")], Copied("partner", "SML"));
        Assert.Equal("S&P 400\n" + Ranged("VFC"), AllCopied("picker", "GSPC"));
        Assert.Equal($"S&P 500\nBuy 66 EBAY limit $111.33 good until {last}", AllCopied("rules", "SML"));
        Assert.Equal(
            $"S&P 500\nBuy 66 EBAY limit $111.33 good until {last}\n\nS&P 400\n{Ranged("VFC")}\n\nS&P 600\n{Ranged("KSS")}",
            SinglePageApp.AllIndicesLines(summary.Changes.Where(change => change.Ticker is "EBAY" or "VFC" or "KSS").Reverse()));
        Assert.DoesNotContain("data-oc-index", html, StringComparison.Ordinal);
        Assert.Contains($"<button type=\"button\" class=\"oc-btn\" data-oc-copy-all>{SinglePageApp.CopyAllLabel}</button>", html, StringComparison.Ordinal);
        // Each paper version a tab of its own, out of the running picker's, which holds its own orders alone; the partner's tab
        // always drawn; every new order sized; and no line above the tabs counting the night.
        // see: The order changes draw a tab for each account and each paper version, and no line above the tabs
        Assert.Equal([Ranged("APP")], Copied("version-1-kept-on-paper-to-compare", "GSPC"));
        Assert.Equal([Ranged("SIRI")], Copied("version-2-kept-on-paper-to-compare", "MID"));
        Assert.Equal(
            ["rules", "picker", "partner", "version-1-kept-on-paper-to-compare", "version-2-kept-on-paper-to-compare"],
            Regex.Matches(html, "data-oc-tab=\"([a-z0-9-]+)\"").Select(match => match.Groups[1].Value));

        // Each version's tab reads its one name, which says it is on paper, the page's plain words leaving it as worded.
        // see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
        Assert.Contains("<span class=\"oc-tab-n\" data-as-worded>Version 1, kept on paper to compare</span>", ReaderText.Page(html), StringComparison.Ordinal);
        Assert.DoesNotContain("Revision 1", ReaderText.Page(html), StringComparison.Ordinal);
        Assert.All(summary.Of(OrderChanges.NewOrders), line => Assert.NotNull(line.Row?.Shares));
        Assert.DoesNotContain("Tonight: ", html, StringComparison.Ordinal);
        Assert.DoesNotContain("new orders to place, ", html, StringComparison.Ordinal);
        Assert.Contains($"From the night of {OrderChanges.Day(night)}, for ", html, StringComparison.Ordinal);
        Assert.Contains("<b>Sold:</b> none", html, StringComparison.Ordinal);
        Assert.Contains("<details class=\"oc-could\"", html, StringComparison.Ordinal);

        // A fill's exits to set, each its own line.
        Assert.Equal(["Sell 66 EBAY if it closes below $96.24", "Sell 66 EBAY limit $141.50"], new OrderRow { Bought = 111.33m, Shares = 66, Stop = 96.24m, TakeProfit = 141.50m }.BrokerLines("EBAY"));
        Assert.Empty(new OrderRow { Bought = 172.80m, Shares = 26, ExitWords = "Sells on its own exit. " + OrderRow.NoOrderToPlace }.BrokerLines("TGT"));
    }

    // A held card whose account's order of its night was ended by its fill step waits for nothing: it is not drawn waiting and
    // says why; and AAON's plan, half at its staged level and half of the rest at three times the risk, says each step.
    [Fact]
    public void AnOrderItsFillStepEndedReadsEndedAndAPlanInStepsSaysEachStep()
    {
        var hae = new HeldAgainView("pullback", new DateOnly(2026, 11, 11), "MID") { Ended = "cancelled: its revision was replaced on 16 Nov" };

        Assert.False(hae.Waiting);
        Assert.Equal(HeldAgainView.EndedLabel, hae.Labelled);
        Assert.Contains("its account's order of that night bought nothing: cancelled: its revision was replaced on 16 Nov. No order waits for it.", hae.Line("HAE", "pullback"), StringComparison.Ordinal);
        Assert.True(new HeldAgainView("pullback", new DateOnly(2026, 11, 11), "MID").Waiting);

        // AAON bought at 64.58 over its stop at 52.37 risks 12.21: three times it is 36.63, so 101.21 rounds to the half's 101.22.
        Assert.Equal(
            "half at $89.31; half of what is left at $101.22, the stop on the rest then moved up to the buy; the rest at its time limit or its stop",
            new TradeExit(null, 101.22, [89.31], false, 60).StepsWords());
        Assert.Null(new TradeExit(141.5, null, [], false, 63).StepsWords());
    }

    // The S&P 400's and 600's reward to risk from the night's bands: a close of 50 between support at 45 to 46 and resistance
    // at 56 to 57 has 6 up for 5 down, 1.2; with no resistance above, or no support below, it says which.
    [Fact]
    public void TheRewardToRiskOfAMemberWithNoPlanIsWorkedFromItsBands()
    {
        (decimal, decimal, string)[] bands = [(45m, 46m, Core.Levels.LevelSeries.Support), (56m, 57m, Core.Levels.LevelSeries.Resistance), (60m, 61m, Core.Levels.LevelSeries.Resistance)];

        Assert.Equal((1.2, null), Worker.Judge.JudgeFactReader.BandRewardToRisk(50m, bands) is var (reward, missing) ? (Math.Round(reward!.Value, 6), missing) : default);
        Assert.Equal((null, JudgeFacts.NoResistanceAbove), Worker.Judge.JudgeFactReader.BandRewardToRisk(62m, bands));
        Assert.Equal((null, JudgeFacts.NoSupportBelow), Worker.Judge.JudgeFactReader.BandRewardToRisk(44m, bands));
        Assert.True(Worker.Judge.JudgeFactReader.PlanTradesNoExit("{\"arithmetic\":{\"absent\":\"no exit is traded, so there is no reward to measure\"}}"));
        Assert.Equal(JudgeFacts.NoResistanceAbove, Worker.Judge.JudgeFactReader.Shown([], null, null, null, [], [], null, (0, 0), JudgeFacts.NoResistanceAbove)["reward_to_risk"]);
    }

    // A night's draw is stored once with its seed and read back the same; a night drawn for none reads none.
    [Fact]
    public async Task ThePickersDrawOfANightIsStoredOnceWithItsSeedAndReadBackTheSame()
    {
        using var store = new TemporaryStore().Migrated();
        var night = new DateOnly(2026, 12, 2);
        string[] members = [.. Enumerable.Range(0, 150).Select(at => "T" + at.ToString("000", System.Globalization.CultureInfo.InvariantCulture))];
        var drawn = Reviewer.Draw(members, "GSPC", night, PickerReviewed.Family);

        await using (var connection = store.Open())
        {
            Assert.Null(await Worker.Judge.PickerReview.StoredDrawAsync(connection, "GSPC", night));

            await using (var transaction = connection.BeginTransaction())
            {
                await Worker.Loop.ReviewerDesk.StoreDrawAsync(connection, transaction, "GSPC", night, drawn, members.Length, new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero));
                transaction.Commit();
            }

            Assert.Equal(drawn, await Worker.Judge.PickerReview.StoredDrawAsync(connection, "GSPC", night));
        }

        Assert.Equal(100, drawn.Count);
        Assert.Equal(["GSPC|2026-12-02|the AI stock picker|150"], Query(store, "SELECT seed || '|' || drawn_from FROM picker_draw;"));
        Assert.Equal("100 of the night's members drawn at random", PickerReviewed.DrawWords);
    }
}
