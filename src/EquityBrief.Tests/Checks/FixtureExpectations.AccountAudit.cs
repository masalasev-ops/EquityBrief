using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Worker.Paper;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the account audit over constructed accounts, each rule planted once and worked by hand with the day it
// began, the same buy a day before it began listed under no rule, and a clean account listing nothing; the night's proof failing
// on a breach its kept list did not hold and not on one it held; a buy sized at what the tenth leaves after what the account
// already holds in the stock; and a book's next-open order refused while an earlier order for the stock waits.
// see: Every account is audited from its first day against each sizing and gate rule from the day it began, and a new breach fails the night's proof
// see: No buy takes a stock past a tenth of its account, counting every open trade and waiting order in it
public partial class FixtureExpectations
{
    const string Audited = "Bounce in an uptrend on the S&P 500";

    static DateOnly Nov(int day) => new(2026, 11, day);

    static AccountSettings AuditSettings(decimal size = 100_000m) => new(size, 1m, PaperAccount.AccountCap);

    static PaperTrade AuditTrade(string ticker, DateOnly listed, DateOnly bought, decimal buy = 50m, decimal? stop = 45m) =>
        new(ticker, bought, buy, stop, null, null, null, 1, Listed: listed);

    static PaperTaken Took(PaperTrade trade, long shares) => new(trade, shares, null);

    static AccountAudit.Account AuditAccount(string kind, IReadOnlyList<PaperTaken> walked, IReadOnlyList<PaperOrder>? unbought = null, AccountSettings? settings = null) =>
        new("GSPC", Audited, kind, settings ?? AuditSettings(), walked, unbought ?? []);

    static string[] AuditLines(AccountAudit.Account account, params AccountAudit.ToldOrder[] told) =>
        [.. AccountAudit.Check([account], told).Select(breach => breach.Line)];

    [Fact]
    public void TheAccountAuditNamesEachRuleBrokenWithTheDayItBeganAndNoneBeforeIt()
    {
        Assert.Equal(Nov(25), AccountAudit.RulesOneHoldingFrom);
        Assert.Equal(Nov(7), AccountAudit.CapFrom);
        Assert.Equal(new DateOnly(2026, 10, 5), AccountAudit.BookShareFrom);

        // MSCI bought on 25 Nov, 150 shares at $50, and listed again on 26 Nov and bought on 27 Nov, 100 more: ordered while it
        // held the first, bought while it held it, and $12,500 in the stock of an account worth $100,000 at cost.
        Assert.Equal(
            [
                $"{Audited} | MSCI | 2026-11-26 | No order for a stock it holds or waits on (from 25 Nov 2026) | ordered while it held 150 shares bought on 2026-11-25",
                $"{Audited} | MSCI | 2026-11-27 | At most 10% of the account in one stock, counting what it holds (from 7 Nov 2026) | $12,500 in the stock, 12.5% of $100,000",
                $"{Audited} | MSCI | 2026-11-27 | One position a stock (from 25 Nov 2026) | bought 100 shares while it held 150 shares bought on 2026-11-25",
            ],
            AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(AuditTrade("MSCI", Nov(24), Nov(25)), 150), Took(AuditTrade("MSCI", Nov(26), Nov(27)), 100)])));

        // The same two buys before any of the three began list nothing.
        Assert.Empty(AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(AuditTrade("MSCI", new(2026, 11, 2), new(2026, 11, 3)), 150), Took(AuditTrade("MSCI", new(2026, 11, 4), new(2026, 11, 5)), 100)])));

        // 240 shares at $40 with the stop at $35: $1,200 at risk where 1% of $100,000 is $1,000, and $9,600 in the stock, under
        // the tenth. Halved on a graded night, 150 shares put $750 at risk where $500 was allowed.
        Assert.Equal(
            [$"{Audited} | RISK | 2026-11-10 | At most its risk setting a trade, half on a graded night (from its first day) | $1,200 at risk, 1.2% of $100,000 where $1,000 was allowed"],
            AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(AuditTrade("RISK", Nov(9), Nov(10), 40m, 35m), 240)])));
        Assert.Equal(
            [$"{Audited} | HALF | 2026-11-10 | At most its risk setting a trade, half on a graded night (from its first day) | $750 at risk, 0.8% of $100,000 where $500 was allowed"],
            AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(AuditTrade("HALF", Nov(9), Nov(10), 40m, 35m) with { Halved = true }, 150)])));

        // A book's holding with no stop, 120 shares at $50 where a twentieth of the account is $5,000; on 2 Oct, before the
        // equal share began, nothing.
        var holding = AuditTrade("BOOK", new(2026, 10, 5), new(2026, 10, 6), 50m, null) with { BookHoldings = 20 };

        Assert.Equal(
            [$"{Audited} | BOOK | 2026-10-06 | A holding with no stop at an equal share of its book (from 5 Oct 2026) | $6,000 where a 20th of the account is $5,000"],
            AuditLines(AuditAccount(AccountAudit.BookAccount, [Took(holding, 120)])));
        Assert.Empty(AuditLines(AuditAccount(AccountAudit.BookAccount, [Took(holding with { Bought = new(2026, 10, 2), Listed = new(2026, 10, 1) }, 120)])));

        // An account of $10,000 buys $7,500 of one stock and then $5,000 of another with $2,500 left, before the tenth began.
        Assert.Equal(
            [$"{Audited} | CASH | 2026-11-03 | No buy without the cash (from its first day) | cost $5,000 with $2,500 in cash"],
            AuditLines(AuditAccount(
                AccountAudit.RuleAccount,
                [Took(AuditTrade("FIRST", new(2026, 11, 1), new(2026, 11, 2), 50m, null), 150), Took(AuditTrade("CASH", new(2026, 11, 2), new(2026, 11, 3), 50m, null), 100)],
                settings: AuditSettings(10_000m))));

        // An order of 1 Dec at $50 with its stop at $49 and a typical day of 4, a dollar under where half a day is two; listed on
        // 30 Nov, before the gate began, nothing.
        var close = AuditTrade("CLOSE", Dec(1), Dec(2), 50m, 49m) with { TypicalDay = 4.0, OrderPrice = 50m };

        Assert.Equal(
            [$"{Audited} | CLOSE | 2026-12-01 | No order whose stop is under half a typical day below its buy (from 1 Dec 2026) | stop $49.00 under a buy of $50.00, a typical day 4.00"],
            AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(close, 100)])));
        Assert.Empty(AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(close with { Listed = Nov(30) }, 100)])));

        // Bought at the open at $50 over a stop of $49, the same breach read from the price paid; its plan set at a close of $52
        // is no part of it, and one opening at $51 is none.
        var paid = close with { OrderPrice = null, Planned = 52m };

        Assert.Equal(
            [$"{Audited} | CLOSE | 2026-12-01 | No order whose stop is under half a typical day below its buy (from 1 Dec 2026) | stop $49.00 under a buy of $50.00, a typical day 4.00"],
            AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(paid, 100)])));
        Assert.Empty(AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(paid with { Buy = 51m }, 100)])));

        // Bought at $44 on 2 Dec with its stop at $45; bought on 1 Dec, before the gate began, nothing.
        var under = AuditTrade("UNDER", Nov(30), Dec(2), 44m, 45m);

        Assert.Equal(
            [$"{Audited} | UNDER | 2026-12-02 | Nothing bought at or under its stop (from 2 Dec 2026) | bought at $44.00 with its stop at $45.00"],
            AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(under, 100)])));
        Assert.Empty(AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(under with { Bought = Dec(1) }, 100)])));

        // The order changes told an order on 1 Dec bought on 4 Dec and another on 2 Dec while the first still waited.
        Assert.Equal(
            [$"{Audited} | WAIT | 2026-12-02 | No order for a stock it holds or waits on (from 25 Nov 2026) | ordered while its order of 2026-12-01 still waited"],
            AuditLines(
                AuditAccount(AccountAudit.RuleAccount, [Took(AuditTrade("WAIT", Dec(1), Dec(4)), 100)], [new PaperOrder("WAIT", Dec(2), Dec(5))]),
                new AccountAudit.ToldOrder("GSPC", Audited, "WAIT", Dec(1)),
                new AccountAudit.ToldOrder("GSPC", Audited, "WAIT", Dec(2))));

        // An order the order changes never told was refused, so the same account lists nothing.
        Assert.Empty(AuditLines(
            AuditAccount(AccountAudit.RuleAccount, [Took(AuditTrade("WAIT", Dec(1), Dec(4)), 100)], [new PaperOrder("WAIT", Dec(2), Dec(5))]),
            new AccountAudit.ToldOrder("GSPC", Audited, "WAIT", Dec(1))));

        // The AI stock picker's account holds one position from its first night, a variant's from 1 Dec.
        PaperTaken[] twice = [Took(AuditTrade("PICK", new(2026, 10, 1), new(2026, 10, 2)), 50), Took(AuditTrade("PICK", new(2026, 10, 2), new(2026, 10, 5)), 50)];

        Assert.Contains(
            $"{Audited} | PICK | 2026-10-05 | One position a stock (from its first day) | bought 50 shares while it held 50 shares bought on 2026-10-02",
            AuditLines(AuditAccount(AccountAudit.PickerAccount, twice)));
        Assert.Empty(AuditLines(AuditAccount(AccountAudit.VariantAccount, twice)));

        // A clean account: two stocks bought within every rule.
        Assert.Empty(AuditLines(AuditAccount(AccountAudit.RuleAccount, [Took(AuditTrade("ONE", Dec(1), Dec(2)), 100), Took(AuditTrade("TWO", Dec(1), Dec(2)), 100)])));
    }

    [Fact]
    public void TheNightsProofFailsOnABreachItsKeptListDidNotHoldAndNotOnOneItHeld()
    {
        AccountAudit.Breach[] breaches =
        [
            new("GSPC", Audited, "OLD", Nov(27), AccountAudit.Named(AccountAudit.OnePosition, Nov(25)), "bought 1 share while it held 1 share bought on 2026-11-25"),
            new("GSPC", Audited, "NEW", Dec(4), AccountAudit.Named(AccountAudit.Cash, null), "cost $5,000 with $2,500 in cash"),
        ];

        // With no list kept, only what is dated on the night fails it; with a list kept, only what the list did not hold.
        Assert.Equal(["NEW"], AccountAudit.New(breaches, null, Dec(4)).Select(breach => breach.Ticker));
        Assert.Equal(["NEW"], AccountAudit.New(breaches, [breaches[0].Line], Dec(7)).Select(breach => breach.Ticker));
        Assert.Empty(AccountAudit.New(breaches, [.. breaches.Select(breach => breach.Line)], Dec(7)));

        // A passing proof fails on the new breach, its line opening "Account audit: ", and stays as it was on one already kept.
        var passed = new PicksProofResult(Dec(7), DateTimeOffset.UnixEpoch, PicksProofResult.Passed, 0, []);
        var failed = PicksProofKeeper.WithAudit(passed, breaches, [breaches[0].Line], Dec(7));

        Assert.Equal((PicksProofResult.Failed, 1), (failed.Outcome, failed.Mismatches));
        Assert.Equal(["Account audit: " + breaches[1].Line], failed.Lines.Select(line => line.Words));
        Assert.Same(passed, PicksProofKeeper.WithAudit(passed, breaches, [.. breaches.Select(breach => breach.Line)], Dec(7)));
    }

    // Over a constructed store holding no account the proof passes and the night's list is kept empty under the data root, where
    // the next night's proof reads it.
    [Fact]
    public async Task TheKeeperKeepsTheNightsAuditListUnderTheDataRoot()
    {
        using var store = new TemporaryStore().Migrated();

        ProofListed(store, ProofNight);

        var kept = await KeptAsync(store, ProofNight, new PicksProofResult(ProofNight, new DateTimeOffset(2026, 11, 28, 1, 30, 0, TimeSpan.Zero), PicksProofResult.Passed, 0, []), new RecordedNtfy(System.Net.HttpStatusCode.OK));

        Assert.Equal(PicksProofResult.Passed, kept!.Outcome);
        Assert.Equal(string.Empty, File.ReadAllText(Path.Combine(store.Root, PicksProofKeeper.AuditFile)));
    }

    [Fact]
    public void ABuySizesAtWhatTheTenthLeavesAfterWhatTheAccountAlreadyHoldsInTheStock()
    {
        var settings = AuditSettings();

        // $7,500 held of a tenth of $10,000 leaves $2,500, 50 shares at $50, where the risk alone would buy 200.
        Assert.Equal((50L, true), PositionSize.Of(settings, 50m, 45m, null, null, 7_500m) is { } plan ? (plan.Shares, plan.Capped) : default);
        Assert.Equal(0L, PositionSize.Of(settings, 50m, 45m, null, null, 10_000m)?.Shares);
        Assert.Equal(200L, PositionSize.Of(settings, 50m, 45m, null, null)?.Shares);

        // Walked with no held stock skipped: 200 shares bought on 2 Dec fill the tenth, so a second buy listed on 2 Dec buys none,
        // while the same pair listed before 1 Dec buys 200 twice, as it did.
        DateOnly[] sessions = [Nov(25), Nov(27), Nov(30), Dec(1), Dec(2), Dec(3)];

        long[] Shares(params PaperTrade[] trades) =>
            [.. PaperAccount.Walk(settings, trades, sessions, (_, _) => 50m).Trades.OrderBy(one => one.Trade.Bought).Select(one => one.Shares)];

        Assert.Equal([200L, 0L], Shares(AuditTrade("CAP", Dec(1), Dec(2)), AuditTrade("CAP", Dec(2), Dec(3))));
        Assert.Equal([200L, 200L], Shares(AuditTrade("CAP", Nov(24), Nov(25)), AuditTrade("CAP", Nov(26), Nov(27))));
    }

    [Fact]
    public void ANextOpenOrderIsNotPlacedForAStockAnEarlierOrderStillWaitsOn()
    {
        var night = new IndexOrders(
            "GSPC",
            "S&P 500",
            [],
            [
                new AccountOrders(
                    "New high on the S&P 500",
                    false,
                    [],
                    [("WWW", Dec(1), PaperAccount.Waiting), ("WWW", Dec(2), PaperAccount.Waiting), ("VVV", Dec(2), PaperAccount.Waiting)]),
            ],
            [],
            new Dictionary<string, decimal>(StringComparer.Ordinal));

        Assert.Equal(
            ["VVV, New high on the S&P 500: buy at the next open"],
            OrderChanges.Of(Dec(2), Dec(1), [night]).Of(OrderChanges.NewOrders).Select(change => change.Words));
    }
}
