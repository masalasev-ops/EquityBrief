using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Worker.Paper;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the account audit's crossing check over six constructed sessions worked by hand: an order at $98 the
// third session trades down to $97.50 is a breach where the account did not buy and none where it bought; the same order
// across a dividend, the two sessions before it stored at 0.99 of their prices as traded, still crossed on the third session;
// a bought trade still held after its $103 take-profit closed at $103.50 is a breach on that close; an AI stock picker trade
// held after a close under its stop is a breach. Each line saying the bars did not act is held to the walk's reasons: a quote
// under the provider's low states both prices, a close under the stop sells at the next open, and a buy the stored low reached
// with no reason is a breach. The fill check watches only the give-up price once a half's take-profit has been used.
// see: The account audit holds each order and trade to the first session its prices as traded cross its price, and each line saying the bars did not act names one of the walk's four reasons
// see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
public partial class FixtureExpectations
{
    const string Crossing = "the live swing filter, version 5";

    // SixSessions' prices as stored, each session's close as traded given by the ratio named, 1 where none.
    static IReadOnlyDictionary<string, IReadOnlyList<StoredSession>> CrossingBars(params double[] adjusted)
    {
        var bars = SixSessions();

        return new Dictionary<string, IReadOnlyList<StoredSession>>(StringComparer.Ordinal)
        {
            ["XYZ"] =
            [
                .. bars.Sessions.Select((session, at) =>
                {
                    var factor = at < adjusted.Length ? adjusted[at] : 1.0;

                    return new StoredSession(session, bars.Opens[at] * factor, Math.Max(bars.Opens[at], bars.Closes[at]) * factor, bars.Lows[at] * factor, bars.Closes[at] * factor, bars.Closes[at]);
                }),
            ],
        };
    }

    static PlannedTradeRow CrossingRow(DateOnly? filledOn = null, decimal? fill = null, DateOnly? endedOn = null) =>
        new(Crossing, "GSPC", "Bounce in an uptrend", "XYZ", SixSessions().Sessions[0], 1, 100m, 95m, 103m, null, 10, OrderAt(98), filledOn, fill, filledOn is null, endedOn, null, null);

    [Fact]
    public void TheAuditNamesTheFirstSessionAnOrderOrTradesPricesAsTradedCrossWhereTheAccountDidNotAct()
    {
        var sessions = SixSessions().Sessions;
        var night = sessions[^1];

        // The third session opens at $98.50 and trades down to $97.50, under the order at $98: the account bought nothing.
        var missed = Assert.Single(AccountAudit.Crossings([CrossingRow()], [], CrossingBars(), night));

        Assert.Equal((sessions[2], AccountAudit.Crossed, "its buy at $98.00, the session opening at $98.50 and trading down to $97.50 as it traded, and the account did not buy"), (missed.On, missed.Rule, missed.Amount));

        // Bought there at $98 and sold at the sixth session's open after the fifth closed at $103.50, over its $103: nothing.
        Assert.Empty(AccountAudit.Crossings([CrossingRow(sessions[2], 98m, sessions[5])], [], CrossingBars(), night));

        // A dividend before the third session: the first two stored at 0.99 of their prices as traded. The order is never
        // scaled, so the third session's low as traded, $97.50, still crosses it.
        var dividend = Assert.Single(AccountAudit.Crossings([CrossingRow()], [], CrossingBars(0.99, 0.99), night));

        Assert.Equal(sessions[2], dividend.On);

        // Bought at $98 and still held: its stop two typical days under, $96, and its take-profit at $103, which the fifth
        // session's close of $103.50 reached, selling at the sixth's open.
        var held = Assert.Single(AccountAudit.Crossings([CrossingRow(sessions[2], 98m)], [], CrossingBars(), night));

        Assert.Equal((sessions[4], "its take-profit at $103.00, the session closing at $103.50 as it traded, and the account did not sell at the next open"), (held.On, held.Amount));

        // An AI stock picker trade bought on the second session at $99.50 with its stop at $98.60: the third closes at $98.40.
        var picked = new PaperTrade("XYZ", sessions[1], 99.5m, 98.6m, null, null, null, 1, Listed: sessions[0], Target: 110m);
        var picker = new AccountAudit.Account("GSPC", "the AI stock picker on the S&P 500", AccountAudit.PickerAccount, AuditSettings(), [Took(picked, 10)], []);
        var stopped = Assert.Single(AccountAudit.Crossings([], [picker], CrossingBars(), night));

        Assert.Equal((sessions[2], "its stop at $98.60, the session closing at $98.40 as it traded, and the account did not sell at the next open"), (stopped.On, stopped.Amount));
        Assert.Empty(AccountAudit.Crossings([], [picker with { Walked = [Took(picked with { Ended = sessions[3], Sale = 99m }, 10)] }], CrossingBars(), night));
    }

    [Fact]
    public void ALineSayingTheBarsDidNotActIsABreachUnlessTheWalkNamesItsReason()
    {
        var sessions = SixSessions().Sessions;
        var on = sessions[2];
        var bars = CrossingBars();

        // The check read a low of $97.40 against a buy at $97.45, and the provider's bar holds the low at $97.50.
        var quote = AccountAudit.Explained(
            [new DiffersLine("GSPC", Crossing, "XYZ", "its buy at $97.45")],
            [new CheckRead(Crossing, "XYZ", ReachChecks.Buy, 97.45, null, 97.4, 98.6, 98.3)],
            bars,
            on);

        Assert.Equal(((AccountAudit.Breach?)null, "the provider's bar reads its low at $97.50 and the check read $97.40"), Assert.Single(quote));

        // A stop at $98.50: the session closed at $98.40, under it, and sells at the next open.
        var closed = AccountAudit.Explained(
            [new DiffersLine("GSPC", Crossing, "XYZ", "its stop at $98.50")],
            [new CheckRead(Crossing, "XYZ", ReachChecks.Stop, 98.5, sessions[1], 97.5, 98.6, 98.4)],
            bars,
            on);

        Assert.Equal(((AccountAudit.Breach?)null, "it closed at $98.40, under its stop at $98.50, and sells at the next open"), Assert.Single(closed));

        // A buy at $98 the stored low of $97.50 reached, which the night did not buy: no reason, so a breach naming the session.
        var (breach, reason) = Assert.Single(AccountAudit.Explained(
            [new DiffersLine("GSPC", Crossing, "XYZ", "its buy at $98.00")],
            [new CheckRead(Crossing, "XYZ", ReachChecks.Buy, 98, null, 97.5, 98.6, 98.4)],
            bars,
            on));

        Assert.Equal((on, AccountAudit.Differs, string.Empty), (breach!.On, breach.Rule, reason));
    }

    // The same session, closing at $98.40. A book sells at the close under its stop of $98.50, and at the close over its
    // take-profit of $98.30, so a take-profit line of a book that did not sell there has no reason and is a breach naming the
    // close, where a rule's trade waits for the next open.
    // see: One function states how an account sells and every page states an exit by it
    [Fact]
    public void ABooksLineIsReadAsSoldAtThatCloseAndHasNoReasonWhereItsTakeProfitsCloseSoldNothing()
    {
        var sessions = SixSessions().Sessions;
        var on = sessions[2];
        var book = SetupNames.WhoOf(EquityBrief.Core.Families.HeavyweightRule.Name, "S&P 500");
        (AccountAudit.Breach? Breach, string Reason) Read(string who, string kind, double price) =>
            Assert.Single(AccountAudit.Explained(
                [new DiffersLine("GSPC", who, "XYZ", (kind == ReachChecks.Stop ? "its stop at $" : "its take-profit at $") + price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))],
                [new CheckRead(who, "XYZ", kind, price, on, 97.5, 98.6, 98.4)],
                CrossingBars(),
                on));

        Assert.Equal((null, "it closed at $98.40, under its stop at $98.50, and sells at that close"), Read(book, ReachChecks.Stop, 98.5));
        Assert.Equal((null, "it closed at $98.40, at or over its take-profit at $98.30, and sells at the next open"), Read(Crossing, ReachChecks.TakeProfit, 98.3));

        var (breach, reason) = Read(book, ReachChecks.TakeProfit, 98.3);

        Assert.Equal((AccountAudit.Differs, "its take-profit at $98.30, the session closing at $98.40 as it traded, and its account did not sell at that close", string.Empty), (breach!.Rule, breach.Amount, reason));
    }

    [Fact]
    public void TheFillCheckWatchesOnlyTheGiveUpPriceOnceAHalfsTakeProfitHasBeenUsed()
    {
        // Bought at $45.45, its stop at $40.59, half sold at $55.16 and the rest given up $3 under its highest close. The closes
        // since the buy reached $56.11, so the stop is watched at $53.11 and no take-profit is watched.
        var trade = new PaperTrade("TENB", new DateOnly(2026, 11, 24), 45.45m, 40.59m, null, null, null, 1, Listed: new DateOnly(2026, 11, 23), Target: 55.16m, Trail: 3m);
        var watched = Assert.Single(FillCheck.GiveUpWatched("SML", "the AI stock picker on the S&P 600", trade, [48.54m, 55.97m, 56.11m, 54.2m], 3m));

        Assert.Equal((ReachChecks.Stop, 53.11m), (watched.Kind, watched.Price));

        // The check's choice for the trade: once a close reached its half's take-profit, the give-up price alone; before, its
        // take-profit and its stop.
        Assert.Equal([(ReachChecks.Stop, 53.11m)], FillCheck.PickerTradeWatched("SML", "the AI stock picker on the S&P 600", trade, [48.54m, 55.97m, 56.11m, 54.2m]).Select(one => (one.Kind, one.Price)));
        Assert.Equal([(ReachChecks.TakeProfit, 55.16m), (ReachChecks.Stop, 40.59m)], FillCheck.PickerTradeWatched("SML", "the AI stock picker on the S&P 600", trade, [48.54m, 52m]).Select(one => (one.Kind, one.Price)));

        // Its trailing price has risen over that stop before its half was reached, $49 behind a highest close of $52, so a close
        // under $49 sells the whole and $49 is what the check watches.
        // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
        Assert.Equal([(ReachChecks.TakeProfit, 55.16m), (ReachChecks.Stop, 49m)], FillCheck.PickerTradeWatched("SML", "the AI stock picker on the S&P 600", trade with { StandsAt = 49m }, [48.54m, 52m]).Select(one => (one.Kind, one.Price)));

        // A rule's trade whose plan sold half and names no further price is watched at its buy alone, the stop its sale moved up.
        // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
        var parted = trade with { Target = null, Trail = null, StandsAt = 45.45m, Parts = [new PartSale(new DateOnly(2026, 12, 4), 55.70m, 0.5m, true)] };

        Assert.Equal([(ReachChecks.Stop, 45.45m)], FillCheck.RuleTradeWatched("SML", "a rule", parted, null, []).Select(one => (one.Kind, one.Price)));
    }

    // A book's range buy at $47.31 as traded, its night stored at $46.52 against $47.00 as traded, is carried back to the stored
    // scale with the ratio taken first, $46.8268340425532, and never the product divided after, which differs in its last digit:
    // the replay over two copies holds the fill step to the figure as it was made.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    [Fact]
    public void ARangesBuyIsCarriedBackToTheStoredScaleWithItsRatioTakenFirst()
    {
        Assert.NotEqual(47.31 * (46.52 / 47.0), 47.31 * 46.52 / 47.0);
        Assert.Equal(46.8268340425532, EquityBrief.Worker.Fills.TradeFiller.CarriedToStored(47.31, 46.52, 47.0));
    }

    // A book's range watched by the fill check is built from its night's close as it traded, as the fill step builds it: a night
    // stored at $100 after a later dividend, traded at $102, gives the range the fill step gives from $102.
    // see: The pages and the fill checks compare an order's level with the session's prices as they traded, as the night's walk does
    [Fact]
    public void TheFillChecksRangeIsBuiltFromItsNightsCloseAsItTraded()
    {
        Assert.Equal(102m, FillCheck.ClosedAsTraded(100m, 102m));
        Assert.Equal(100m, FillCheck.ClosedAsTraded(100m, null));
        Assert.Equal(100m, FillCheck.ClosedAsTraded(100m, 0m));
        Assert.Equal(EquityBrief.Core.Loop.BookRanges.Of(102, 2), EquityBrief.Core.Loop.BookRanges.Of(EquityBrief.Core.Prices.Statistic.FromPrice(FillCheck.ClosedAsTraded(100m, 102m)), 2));
    }

    // A live rule's trade listed on a night at a take-profit of $110 and a stop of $95, its stock split 2 for 1 two sessions
    // later: the stored closes since the night read 50, 51 and 52 and the closes as traded 100, 51 and 52. The live quote is read
    // on the newest shares, so the check watches its take-profit at $55 and its stop at $47.50; a dividend since the night, the
    // closes as traded 101, 51 and 52, moves neither, and a waiting order's ceiling and floor follow the split as its levels do.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    [Fact]
    public void TheFillCheckWatchesALiveTradeOnTheNewestSharesASplitSinceItsNightMovingItsLevels()
    {
        var listed = new DateOnly(2026, 11, 23);
        var trade = new PaperTrade("SPL", listed.AddDays(1), 100m, 95m, null, null, null, 1, Listed: listed, Target: 110m);
        (double, double)[] split = [(50, 100), (51, 51), (52, 52)];
        (double, double)[] dividend = [(100, 101), (101, 101), (102, 102)];

        Assert.Equal(0.5, FillCheck.SplitsSince(split));
        Assert.Equal([(ReachChecks.TakeProfit, 55m), (ReachChecks.Stop, 47.5m)], FillCheck.RuleTradeWatched("GSPC", Crossing, trade, null, split).Select(one => (one.Kind, one.Price)));
        Assert.Equal([(ReachChecks.TakeProfit, 110m), (ReachChecks.Stop, 95m)], FillCheck.RuleTradeWatched("GSPC", Crossing, trade, null, dividend).Select(one => (one.Kind, one.Price)));
        Assert.Equal([(ReachChecks.Stop, 48m)], FillCheck.RuleTradeWatched("GSPC", Crossing, trade with { Target = null }, 96m, split).Select(one => (one.Kind, one.Price)));

        var order = new Watched("GSPC", ReachChecks.Buy, Crossing, "SPL", listed, null, 101m, 96m);

        Assert.Equal((50.5m, (decimal?)48m), FillCheck.OnNewestShares([order], FillCheck.SplitsSince(split)).Select(one => (one.Price, one.Floor)).Single());
    }

    [Fact]
    public void TheWalkAsTradedAcceptanceHoldsEachRuleItsReplayShowedDifferingToItsTablesAndNoOtherRule()
    {
        // The five lines the replay of the walk as traded printed, each rule and its table as the record names them.
        var record = EquityBrief.Worker.Replay.ReplayCompare.Header("2026-12-09", 4357) + "\n" + string.Join("\n",
            new (string Table, string Owner)[]
            {
                ("family_trade", "the live drift rule within 3 sessions, up 0.5 typical moves on 2 times the volume, the target at 2.5 times the risk"),
                ("index_rule_trade", "the background S&P 400 pullback rule at a strength of 0.5, 1 to 5 typical moves deep, a dry-up under 1.5, fresh within 3, 2 times the risk, the stop 0.5 to 4 moves, the market at 0.45 and band strength 0, the profit gate"),
                ("index_rule_trade", "the live S&P 400 drift rule within 10 sessions, up 0.5 typical moves on 1.25 times the volume, the target at 3 times the risk, the stop at least 1 typical move beneath, the profit gate, bought on its first close under the close before it within 10 sessions of the reaction, its stop where its listing set it"),
                ("index_rule_trade", "the live S&P 600 drift rule within 3 sessions, up 0.5 typical moves on 1.25 times the volume, the target at 2.5 times the risk, the stop at least 1 typical move beneath, the profit gate, held 63 sessions, the market check off, its print's quarter's revenue above the same quarter's a year before, both as first filed and stored before the night"),
                ("trade_fill", "the live swing filter, version 5 | GSPC"),
            }
            .Select(one => EquityBrief.Worker.Replay.ReplayCompare.DiffersOpening + one.Table + "\t" + one.Owner + "\t1 row(s) old, 1 new"));
        var acceptance = EquityBrief.Worker.Candidates.ReplayAcceptances.Named("walk-as-traded")!;
        var differing = EquityBrief.Worker.Replay.ReplayCompare.DifferingTables(record);

        EquityBrief.Core.Candidates.RegisterRow Row(string candidate) => new(1, candidate, "rule", "test", "evaluator", "{}", "1", "registered", null, DateTimeOffset.UnixEpoch, null);

        Assert.Equal(5, differing.Count);
        Assert.All(differing, rule => Assert.True(acceptance.Accepts(Row(rule.Key)) && rule.Value.IsSubsetOf(acceptance.Tables), rule.Key));
        Assert.False(acceptance.Accepts(Row("the live breakout rule at a 126-session high")));
    }
}
