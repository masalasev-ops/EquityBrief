using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What the older versions page says of accounts made up for it, each sentence written out by hand: one that ended ahead and behind its
// fund, one that still holds a trade, one of a strategy stopped and the fixed 5's, and a strategy with no older version. With it, the
// line a strategy's own page says of what its running version changed.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public partial class FixtureExpectations
{
    // A page's words with a space where each tag stood.
    static string SpacedText(string page) => Regex.Replace(Regex.Replace(page, "<[^>]+>", " "), "\\s+", " ");

    static RuleRevision ThirdFrom(DateOnly from, DateOnly? until) => new(3, from, until, 3, 3, "the live rule", new Dictionary<string, double>());

    static readonly OlderVersion SecondOfDrift = new(DriftRule.Name, "MID", 2, Day("2026-10-21"), Day("2026-11-09"), null)
    {
        Next = ThirdFrom(Day("2026-11-10"), Day("2026-11-13")),
        Changed = new("drift-400", Day("2026-11-10"), "It sold at the close.", "It sells at the next open.", "You asked for it."),
    };

    static OlderTrade SoldTrade(string ticker, string bought, decimal buy, string ended, decimal sale, decimal dividends, bool byItsEnd) => new(
        new StatementTrade(new PaperTrade(ticker, Day(bought), buy, null, Day(ended), sale, 0.06m, 1), 100, (100 * buy) + 3m, (100 * sale) - 3m, false, true) { Dividends = dividends },
        byItsEnd ? null : "its time ran out",
        byItsEnd);

    static OlderAccount AccountOf(OlderVersion version, decimal made, decimal fundMade, params OlderTrade[] trades) =>
        new(version, new PaperStatement(100_000m, 100_000m + made, 100_000m + made, [.. trades.Select(trade => trade.Stated)], decimal.ToDouble(fundMade / 100_000m)), Day("2026-11-09"), trades, [], 0, []);

    static string OlderDrawn(OlderAccount? account, bool copying = false, params OlderVersion[] versions)
    {
        var strategy = account?.Version.Strategy ?? DriftRule.Name;

        return WebUtility.HtmlDecode(SinglePageApp.OlderVersionsRegion(
            new OlderVersionsView([(DriftRule.Name, false), (DipRule.Name, true), (OlderVersions.FixedFive, true)], strategy, versions, Day("2026-12-30")) { Account = account },
            Universes.Of("400"),
            copying: copying));
    }

    // $1,014 made in GAIN, $20 of it a dividend, and $506 lost in LOSS: $508 in all, where the fund made $1,000 and then $200.
    [Fact]
    public void WhatAnOlderVersionMadeAndWhatBecameOfItsOrdersIsSaidAsItWas()
    {
        var gain = SoldTrade("GAIN", "2026-10-23", 50m, "2026-11-05", 60m, 20m, byItsEnd: false);
        var loss = SoldTrade("LOSS", "2026-10-22", 40m, "2026-11-09", 35m, 0m, byItsEnd: true);
        var ended = AccountOf(SecondOfDrift, 508m, 1_000m, gain, loss) with { PassedOver = [("CASH", PaperAccount.UnderTheCash)] };
        var page = OlderDrawn(ended, versions: [SecondOfDrift, SecondOfDrift with { Number = 1 }]);
        var said = SpacedText(page);

        Assert.All(
            new[]
            {
                "It ended up $508", "The fund, IJH, was $492 ahead of it over the same days.", "2 sold, 1 of them for a gain",
                "What this version did It sold at the close.", "What revision 3 did instead It sold at the next open.", "Why it changed You asked for it.",
                "Closed because its version was replaced, sold at the open", "$20 of what they got back is dividends.",
                "1 order reached its price and bought nothing, because it had too little cash left: CASH.",
            },
            words => Assert.True(said.Contains(words, StringComparison.Ordinal), $"\"{words}\" is not on it: {said}"));

        // The two cost $9,006 and got back $5,997 and $20 for the one and $3,497 for the other; the newest sale stands first.
        Assert.Contains("Every trade, 2 $9,006 $9,514 +$508", said, StringComparison.Ordinal);
        Assert.True(page.IndexOf("data-ticker=\"LOSS\"", StringComparison.Ordinal) is > 0 and var first && first < page.IndexOf("data-ticker=\"GAIN\"", StringComparison.Ordinal));
        Assert.Equal(SinglePageApp.OlderAddress(Universes.Of("400"), DriftRule.Name, 2), OrderNewsPages.PickedIn(page, "version"));

        // Over a fund that made less it is ahead.
        Assert.Contains("The fund, IJH, was $308 behind it over the same days.", SpacedText(OlderDrawn(ended with { Statement = ended.Statement with { Fund = 0.002 } })), StringComparison.Ordinal);

        // Where the version in its place is the one the strategy runs now, what that one does is said as it is.
        var runs = SpacedText(OlderDrawn(ended with { Version = SecondOfDrift with { Next = ThirdFrom(Day("2026-11-10"), null) } }));

        Assert.Contains("What revision 3 does instead It sells at the next open.", runs, StringComparison.Ordinal);

        // One that still holds a trade has made it so far, and that trade is worth what it is now.
        var held = gain with { Stated = gain.Stated with { Trade = gain.Stated.Trade with { Ended = null, Sale = null }, Open = true }, Why = null };
        var open = SpacedText(OlderDrawn(AccountOf(SecondOfDrift, 1_014m, 1_000m, held)));

        Assert.All(
            new[] { "It is up $1,014 so far", "The fund, IJH, is $14 behind it over the same days.", "none sold yet, 1 still open", "Still open", "It still has 1 trade open" },
            words => Assert.True(open.Contains(words, StringComparison.Ordinal), $"\"{words}\" is not on it: {open}"));
    }

    // A strategy stopped and the fixed 5 were replaced by nothing, and each trade their stop closed says which stop it was. A strategy with
    // no older version on an index says so, and the copy of the site names none.
    [Fact]
    public void AStoppedStrategysPageSaysYouStoppedItAndAPageWithNothingToShowSaysWhy()
    {
        var loss = SoldTrade("LOSS", "2026-10-22", 40m, "2026-11-09", 35m, 0m, byItsEnd: true);
        var stopped = new OlderVersion(DipRule.Name, "MID", 4, Day("2026-10-21"), Day("2026-11-06"), null) { Stopped = Day("2026-11-08"), ClosedAt = Day("2026-11-09") };
        var dip = SpacedText(OlderDrawn(AccountOf(stopped, -506m, 0m, loss) with { Cancelled = ["WAIT"] }));
        var five = SpacedText(OlderDrawn(AccountOf(stopped with { Strategy = OlderVersions.FixedFive, Number = 1 }, -506m, 0m, loss)));

        Assert.Contains("Closed because you stopped the strategy, sold at the open", dip, StringComparison.Ordinal);
        Assert.Contains("1 of its orders was still waiting when you stopped it, WAIT. It was cancelled.", dip, StringComparison.Ordinal);
        Assert.Contains("You stopped Short-term dip on all three indexes on 8 Nov 2026: its trades were sold at the open on 9 Nov 2026 and its orders were cancelled.", dip, StringComparison.Ordinal);
        Assert.Contains("Closed because you stopped the account, sold at the open", five, StringComparison.Ordinal);
        Assert.Contains("You stopped this account on 8 Nov 2026", five, StringComparison.Ordinal);

        // A trade its time limit sold says at the close or at the next open, as its version did.
        Assert.Equal(
            ["Reached its time limit, sold at that close", "Reached its time limit, sold at the next open"],
            new[] { true, false }.Select(close => Regex.Match(OlderDrawn(AccountOf(stopped, -506m, 0m, loss with { Why = "its time limit", ByItsEnd = false, AtItsLastClose = close })), "role=\"cell\"><b>([^<]+)</b>").Groups[1].Value));

        Assert.Contains("Strong earnings has no older version and no stopped test on the S&P 400.", SpacedText(OlderDrawn(null)), StringComparison.Ordinal);

        var copy = OlderDrawn(null, copying: true, SecondOfDrift);

        Assert.Contains("This copy of the site holds no older version. Open the app to pick one.", copy, StringComparison.Ordinal);
        Assert.DoesNotContain("data-older-pick", copy, StringComparison.Ordinal);
    }

    // A site of three pages, every other answering one line. Accounts links Strong earnings' older versions on the S&P 400 and draws a
    // trade of one; their page offers two; and the page of the second says $5 more than its trades made and tells no full story. The sweep
    // of every page opens that second page by its choice alone and finds all three.
    [Fact]
    public async Task TheSweepOfEveryPageOpensEachOlderVersionAndLooksForOneOnEveryOtherPage()
    {
        var ended = AccountOf(SecondOfDrift, 508m, 1_000m, SoldTrade("GAIN", "2026-10-23", 50m, "2026-11-05", 60m, 20m, byItsEnd: false), SoldTrade("LOSS", "2026-10-22", 40m, "2026-11-09", 35m, 0m, byItsEnd: true));
        var index = Universes.Of("400");
        var (accounts, picked, second) = (SiteSweep.OnIndex(SinglePageApp.PaperAccountsRoute, index), SinglePageApp.OlderAddress(index, DriftRule.Name), SinglePageApp.OlderAddress(index, DriftRule.Name, 2));
        var who = SetupNames.WhoOf(DriftRule.Name, "S&P 400");
        var site = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [accounts] = $"<a href=\"{WebUtility.HtmlEncode(picked)}\">Older versions</a><table><tr data-key=\"{WebUtility.HtmlEncode(who)}|LOSS|2026-10-22\"></tr></table>",
            [picked] = OlderDrawn(null, versions: [SecondOfDrift, SecondOfDrift with { Number = 1 }]),
            [second] = OlderDrawn(ended with { Statement = ended.Statement with { Now = ended.Statement.Now + 5m } }, versions: [SecondOfDrift, SecondOfDrift with { Number = 1 }]),
        }.ToDictionary(page => SinglePageApp.ServerRouteOf(SiteCopy.Canonical(page.Key))!, page => page.Value, StringComparer.Ordinal);
        var sweep = await SiteSweep.RunAsync(
            route => Task.FromResult((200, site.GetValueOrDefault(route, "<p>Nothing here.</p>"))),
            _ => Task.FromResult<OrderStatusBook?>(null),
            new DateOnly(2026, 12, 1),
            _ => { },
            older: SiteSweep.OlderRule.Of(RegisterOfTheOlder(), OlderReadAt));

        Assert.Equal(["it draws LOSS of 2026-10-22, a trade of an older version of " + who], sweep.Findings.Where(one => one.Kind == SiteSweepResult.States).Select(one => one.Words));
        Assert.Equal([.. StoryLacking, "its trades made $508.00 by their lines, and it says $513.00"], sweep.Findings.Where(one => one.Kind == SiteSweepResult.Money).Select(one => one.Words));
    }

    // A strategy whose second version runs from 29 December: of two orders with a plan and two with none, the pair placed on the 28th is on
    // neither of its lists of orders and the pair placed on the 29th waits.
    [Fact]
    public void AnOrderPlacedBeforeTheRunningVersionIsOnNoListOfItsStrategys()
    {
        DateOnly[] sessions = [Day("2026-12-28"), Day("2026-12-29"), Day("2026-12-30")];

        static decimal? Close(string ticker, DateOnly on) => 55m;

        PlannedTradeRow Waiting(string ticker, DateOnly listed) =>
            new("the live rule", "MID", DriftRule.Name, ticker, listed, 1, 50m, 47m, null, null, 63, PlanOrder.FromJson(WaitingPlan(20))!, null, null, false, null, null, null);

        var account = new PaperAccountSource("list-drift", DriftRule.Name, PaperAccountView.Live, "Live", "words", null, false, [], sessions[1], Listed: "the live rule", Unfilled: [("OLDB", sessions[0], PaperAccount.Waiting), ("NEWB", sessions[1], PaperAccount.Waiting)])
        {
            Revisions = [new(1, Day("2026-10-21"), sessions[0], null), new(2, sessions[1], null, null)],
        };
        var views = PaperBooks.Views([account], [], [], AccountSettings.Example, sessions, sessions[2], Close, _ => null);
        var page = PaperScreen.Page([account], views, sessions[2], sessions, Close, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, DriftRule.Name, "IJH", _ => null, settings: AccountSettings.Example);
        var drawn = RevisionScreen.WithOrders(page, [account], [Waiting("OLDA", sessions[0]), Waiting("NEWA", sessions[1])], sessions[2], sessions, Close, _ => null);

        Assert.Equal(["NEWA", "NEWB"], drawn.Waiting.Values.SelectMany(rows => rows).Select(row => row.Ticker).Order(StringComparer.Ordinal));
        Assert.Empty(drawn.Left.Values.SelectMany(rows => rows));
    }

    // Strong earnings on the S&P 400 runs what the change of 28 December put live, and its page says what that one changed and none of the
    // four before it.
    [Fact]
    public void AStrategysPageSaysWhatTheVersionItRunsNowChanged()
    {
        var register = RegisterOfTheOlder();
        CandidateRow[] lineage = [.. RuleRegister.Registrations(DriftRule.Name, false, OwnStepCandidate.NameOf("MID"), register).Where(row => FamilyRecords.IsLive(row.Candidate))];
        var rule = lineage[^1].Candidate;
        var source = PaperBooks.Started(new PaperAccountSource("list-drift", DriftRule.Name, PaperAccountView.Live, "Live", rule, null, false, [], null, rule), [], lineage[^1], [], lineage);
        var changed = RevisionScreen.Changed([source], register, "MID");

        Assert.Equal(PlainChanges.All.Last(line => line.Evaluator == "drift-400"), Assert.Single(changed).Value);
        Assert.Equal(("list-drift", Day("2026-12-28")), (Assert.Single(changed).Key, Assert.Single(changed).Value.From));

        // The page says it once, in those words, and the card of the running version's plan says none of it in the settings' own.
        var head = new PaperAccountView("list-drift", DriftRule.Name, PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, Day("2026-10-21"))
        {
            Revisions = [new RevisionView(1, Day("2026-10-21"), Day("2026-12-27"), null), new RevisionView(2, Day("2026-12-28"), null, "The longest hold went from 63 to 40")],
        };
        var page = new PaperPageView([head], [], [], new PaperNotBought([]), [], null)
        {
            Changed = changed,
            Plans = new Dictionary<string, PlanRowsView>(StringComparer.Ordinal) { ["list-drift"] = new("A jump.", "At the open.", "At its stop.", "At a target.", "40 trading days.") },
        };
        var card = SpacedText(WebUtility.HtmlDecode(new MarkRenderer().RevisionCard(page, head, new PaperLink("400"))));

        Assert.Equal(1, Regex.Count(SpacedText(WebUtility.HtmlDecode(MarkRenderer.HistoryCard(page, head))), Regex.Escape(Assert.Single(changed).Value.After)));
        Assert.Contains("40 trading days.", card, StringComparison.Ordinal);
        Assert.DoesNotContain("longest hold went", card, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Changed from", card, StringComparison.OrdinalIgnoreCase);
    }
}
