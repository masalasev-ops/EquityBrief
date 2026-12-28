using System.Globalization;
using System.Text.Json;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// What a page hands its cards beyond what the night stored: the operator's open taken trades, the trades taken from the cards
// drawn, whether the page draws the card's presses, and the setting the short-term dip's night ran on, the provisional
// setting where the page hands none. An export hands none.
public sealed record CardContext(IReadOnlyList<TakenTradeRow> Open, IReadOnlyList<TakenTradeRow> Taken, bool Pressable, IReadOnlyList<TakenRecordRow>? Records = null, EquityBrief.Core.Families.DipSetting? Dip = null, CardOpenFloorView? OpenFloor = null, IReadOnlyDictionary<string, DateOnly>? NewestReports = null, IReadOnlyDictionary<string, IReadOnlyList<DateOnly>>? ReportDays = null)
{
    public static CardContext None { get; } = new([], [], false);

    // What each rule's account of the page's index was worth at the end of the night the page draws, which its plans are sized on; none
    // on an export and the read-only copy, whose cards state no size.
    // see: Every page gives an order the shares its strategy's own account buys
    public EquityBrief.Core.Paper.RuleAccounts? Accounts { get; init; }

    // From the 22.6 correction of 2026-11-09 each setup's record over the long history, by index and family, which every
    // page drawing a pick's card hands it, the read-only copy's among them.
    public SetupRecords LongRecords { get; init; } = SetupRecords.None;

    // Each pick's review, handed to the cards of a page the operator reads and never to the read-only copy.
    public PickReviews Reviews { get; init; } = PickReviews.None;

    // What the rules' accounts of the page's index had made of every order by the newest night, which a card says its own pick came
    // to from; none where a page hands none, whose card says it is not recorded.
    // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
    public (string Index, EquityBrief.Core.Paper.OrderStatusBook Orders)? Became { get; init; }

    // What the rules' accounts of the page's index held and waited on at the end of the night the page draws, which a card reads the
    // trade behind it from and the day its figures are drawn on; none where a page hands none, whose cards read what is stored.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    public (string Index, EquityBrief.Core.Paper.OrderStatusBook Orders)? Held { get; init; }

    // How each card's plan tends to end, handed to the cards as the reviews are.
    public PlanOddsHeld Odds { get; init; } = PlanOddsHeld.None;

    // The candidate register, off which a sector heavyweights card states how its index's live rule sells; none where a page
    // hands none, whose card names no way.
    // see: One function states how an account sells and every page states an exit by it
    public IReadOnlyList<CandidateRow>? Register { get; init; }
}

// The projection from the cards the night stored to the cards a page draws in place beneath each pick. It reads back
// each line's verdict and words and the rule's record as the night wrote them, words the rule's management from the
// stored plan, and works out two things alone where the card is drawn, since the store holds neither: the plan's size on
// its rule's own account, and the sixth line from the operator's open trades.
// see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
// see: A pick's card advises on the trade and removes no pick, and code computes every figure on it
public static class CardScreen
{
    // A stored card as the page draws it.
    public static DecisionCardView View(DecisionCardRow row, CardContext? context = null)
    {
        var given = context ?? CardContext.None;

        using var lines = JsonDocument.Parse(row.Lines);
        List<CardLineView> drawn =
        [
            .. lines.RootElement.EnumerateArray().Select(line => new CardLineView(
                line.GetProperty("line").GetInt32(),
                line.GetProperty("name").GetString() ?? string.Empty,
                line.GetProperty("verdict").GetString() ?? string.Empty,
                line.GetProperty("words").GetString() ?? string.Empty)),
        ];

        // A page reading the night's newest reports draws the line saying none is on file as a note where the stock reported lately,
        // its next report the estimate the stock's page states where its reports a year back give one.
        // see: A page draws one next report date, the calendar's where it stands and otherwise one estimate stated with its source
        if (given.NewestReports?.GetValueOrDefault(row.Ticker) is { } reported && reported != default)
        {
            var estimated = given.ReportDays?.GetValueOrDefault(row.Ticker) is { } days ? EquityBrief.Core.Cards.CardLines.EstimatedReport(days, row.Night, reported) : null;

            for (var at = 0; at < drawn.Count; at++)
            {
                if (drawn[at].Name == EquityBrief.Core.Cards.CardLines.EarningsName
                    && drawn[at].Words.StartsWith("No report date is on file for it, ", StringComparison.Ordinal)
                    && EquityBrief.Core.Cards.CardLines.ReportedRecently(reported, row.Night, row.Cap, estimated) is { } said)
                {
                    drawn[at] = new CardLineView(drawn[at].Number, drawn[at].Name, said.Mark, said.Words);
                }
            }
        }

        // The sixth line reads the operator's own trades, so a page drawing no presses, an export among them, draws none.
        if (given.Pressable)
        {
            var concentration = EquityBrief.Core.Cards.CardLines.Concentration(row.Ticker, row.Sector, [.. given.Open.Select(trade => (trade.Ticker, trade.Sector))]);

            drawn.Add(new CardLineView(concentration.Number, concentration.Name, concentration.Mark, concentration.Words));
        }

        var heavyweights = string.Equals(row.Family, EquityBrief.Core.Families.HeavyweightRule.Name, StringComparison.Ordinal);
        var dip = string.Equals(row.Family, EquityBrief.Core.Families.DipRule.Name, StringComparison.Ordinal);

        // How a monthly setup with no time limit sells beside its stop and its take-profit: the heavyweights as the rule live on
        // their index at the card's night was registered, and the others at their reshuffle.
        var sales = !EquityBrief.Core.Loop.PlanOdds.SellsWithNoTimeLimit(row.Family) ? null
            : !heavyweights ? new EquityBrief.Core.Paper.BookSales()
            : given.Register is { } register ? EquityBrief.Core.Paper.RuleRegister.HeavyweightSalesOn(row.Index, row.Night, register)
            : null;

        // A stock its rules met again draws the plan of the order that waits for it, or of the trade its account holds it on, and none
        // of its own, which no order was placed on.
        // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
        var (again, trade, placed) = Behind(row, given.Held);
        var standing = placed is null ? null : PlannedOf(row, placed);
        var waits = standing is null ? null : placed;
        var ordered = standing?.Order ?? EquityBrief.Core.Loop.PlanOrder.FromJson(row.Plan);
        var cap = standing?.Cap ?? row.Cap;

        // From 23.10 a card whose family's live rule trades a plan buying at a level draws that level, how long it waits, the
        // plan's stop placed from it and its target, and is sized on them.
        // see: A plan that buys at a zone draws the price it waits for and how long it waits beside tonight's close on every card
        var zone = ordered is { } waited && row.Entry is { } tonight ? ZoneOfOrder(waited, tonight) : null;
        var (sizedEntry, stopDrawn, targetDrawn) = zone is { } planned
            ? (planned.Zone.NoBuy ? default(decimal?) : planned.Zone.Price, planned.Stop, planned.Target)
            : (row.Entry, row.Stop, row.Target);

        // From the operator's order of 2026-11-14 the price the card's plan takes profit at: a plan buying at a price works it
        // from that price, and one buying at the next open from tonight's close and the stop placed from it.
        // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
        var takeProfit = BookTakeProfit(row)
            ?? zone?.Zone.Sale?.TakeProfit
            ?? (zone is null && ordered is { TakeProfit: not null } order && row.Entry is { } close
                && EquityBrief.Core.Loop.PlanPoints.StopOf(order.Stop, EquityBrief.Core.Prices.Statistic.FromPrice(close), order.RuleStop, order.ZoneStop, order.TypicalDay) is { } placedStop
                ? TakeProfitOf(order, EquityBrief.Core.Prices.Statistic.FromPrice(close), placedStop)
                : null);

        // The order the plan drawn was placed as: the earlier one that waits, or the card's own.
        var asPlaced = waits ?? (given.Held is { } states && states.Index == row.Index ? states.Orders.OfFamily(row.Family, row.Ticker, row.Night) : null);

        var card = new DecisionCardView(
            row.Index,
            row.Night,
            row.Family,
            row.Ticker,
            row.Rule,
            row.Entry,
            stopDrawn,
            targetDrawn,
            drawn,
            row.Record is { } stored ? Record(stored) : null,
            // From the 23.10 correction of 2026-11-13 a plan buying at a price is managed by the sale it was registered with.
            // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
            zone?.Zone.Sale is { } planSale ? planSale.Steps()
            : dip
                ? EquityBrief.Core.Cards.Management.ForDip(stopDrawn, (given.Dip ?? EquityBrief.Core.Families.DipRule.Provisional).ExitLevel, cap, takeProfit?.Price)
                : EquityBrief.Core.Cards.Management.For(stopDrawn, targetDrawn, row.Trail, cap, heavyweights, takeProfit?.Price, sales, takeProfit?.Half == true),
            MoneyOf(row, given.Accounts, asPlaced, sizedEntry, stopDrawn, targetDrawn),
            [
                .. given.Taken
                    .Where(taken => taken.Ticker == row.Ticker && taken.Index == row.Index && taken.Family == row.Family && taken.Night == row.Night)
                    .Select(taken => new CardTakenView(taken.TakenAt, taken.Fill, taken.FillDate, taken.Provisional, taken.ExitPrice, taken.ExitDate, taken.FollowedThrough is not null, taken.EndedOn, taken.EndReason, taken.EndPrice)),
            ],
            given.Pressable,
            row.Hits is { } hitsStored ? Hits(hitsStored) : null,
            given.Pressable && (given.Records ?? []).FirstOrDefault(mine => mine.Index == row.Index && mine.Family == row.Family) is { } kept
                ? new CardOperatorRecordView(kept.Unit, kept.Won, kept.Lost, kept.Ended, kept.Open, kept.Average, EquityBrief.Core.Cards.TakenWalk.RecordMinimum, heavyweights || dip || EquityBrief.Core.Families.SetupFamilies.Named(row.Family) is { Trails: true },
                    new CardSameNightsView(kept.SameNights, kept.RuleListed, kept.RuleWon, kept.RuleLost, kept.RuleEnded, kept.RuleAverage))
                : null,
            row.Similar is { } similar ? new CardScoreView(row.ScoreRank, EquityBrief.Core.Cards.CardSimilar.Read(similar)) : null,
            row.Approved,
            Cap: cap,
            Trail: row.Trail,
            OpenFloor: row.Index == ReadApi.OpenFloorIndex && string.Equals(row.Family, EquityBrief.Core.Families.DriftRule.Name, StringComparison.Ordinal) ? given.OpenFloor : null)
        {
            EntryCheck = row.EntryCheck,
            LongRecord = given.LongRecords.Of(row.Index, row.Family),
            Zone = waits is { } since && zone is { } waitedFor ? waitedFor.Zone with { PlacedOn = since.Listed } : zone?.Zone,
            Sales = sales,
            TimeLimit = given.Register is null ? null : EquityBrief.Core.Paper.RuleRegister.CardTimeLimit(row.Family, row.Index, row.Night, given.Register),
            TakeProfit = takeProfit,
            HeldAgain = waits is null ? again : again! with { TonightAt = ZoneOf(row.Plan, row.Entry) is { Zone: { NoBuy: false } own } ? own.Price : null },
            Waits = waits,
            DrawnOn = given.Held?.Orders.Day,
            ReportMoves = row.ReportMoves,
            TypicalDay = ordered?.TypicalDay,
            TripEach = row.RoundTrip,
            TripWarnsAt = RoundTripWarnsAt(row.Settings),
            // An order buying at the open is read against the price it pays, which its night's card cannot say. One that waits was
            // placed, and is read no more.
            // see: An account reads a stop for being too close from the price it pays, and an order waiting at a price is also read from that price before it is placed
            NotPlaced = waits is null
                && row.Night >= EquityBrief.Core.Paper.OrderGates.TooCloseFrom
                && sizedEntry is { } buyAt
                && ordered is { } placing
                && EquityBrief.Core.Loop.TradeExit.WaitsAt(placing) is not null
                && EquityBrief.Core.Paper.OrderGates.StopTooClose(buyAt, stopDrawn, placing.TypicalDay)
                    ? EquityBrief.Core.Paper.OrderGates.TooClose
                    : null,
            Reviewed = given.Reviews.For(row.Index, row.Night, row.Family, row.Ticker) is { } reviewed
                ? given.Became is { } became && became.Index == row.Index ? reviewed.AsOrdered(became.Orders.OfFamily(row.Family, row.Ticker, row.Night)) : reviewed
                : null,
            Odds = given.Odds.For(row.Index, row.Night, row.Family, row.Ticker, row.Plan, row.Entry, row.Stop, row.Target, row.Cap),
        };

        return trade is not null ? AsHeld(card, row, trade) : card.Unplaced ? card.WithNoOrder() : card;
    }

    // A plan's size on the account of the rule that buys it, at the price its order buys at: the shares of the order that account placed,
    // and where it placed none the shares it would buy that night.
    // see: Every page gives an order the shares its strategy's own account buys
    static CardMoneyView? MoneyOf(DecisionCardRow row, EquityBrief.Core.Paper.RuleAccounts? accounts, EquityBrief.Core.Paper.OrderStatus? order, decimal? entry, decimal? stop, decimal? target)
    {
        var price = order?.Paid ?? order?.Price ?? entry;
        var family = order?.Family ?? row.Family;

        if (accounts?.SizeOf(family, order, price, stop, EquityBrief.Core.Paper.PaperBooks.HoldingsOf(family, row.BookHoldings), row.RoundTrip) is not { } plan)
        {
            return null;
        }

        return new CardMoneyView(
            plan.Shares,
            plan.AtRisk,
            plan.Value,
            plan.ShareOfAccount,
            plan.RoundTrip,
            plan.Capped,
            plan.WholeAtRisk,
            accounts.Settings.RiskPercent,
            target is { } aim && price is { } at && aim > at ? plan.Shares * (aim - at) : null,
            ReferenceEquals(accounts.Settings, EquityBrief.Core.Cards.AccountSettings.Example))
        {
            At = price,
            AtMost = order is { Ranged: true, Paid: null },
            Order = order is { Shares: > 0 } ? EquityBrief.Core.Paper.OrderStatuses.Key(order.Who, order.Ticker, order.Listed) : null,
        };
    }

    // The card with the trade its rule's account holds in the stock in its plan's place, sold as that trade's own plan sells it from
    // the price paid, by the order as it stood on the night drawn.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    public static DecisionCardView AsHeld(DecisionCardView card, DecisionCardRow row, EquityBrief.Core.Paper.OrderStatus trade)
    {
        var planned = PlannedOf(row, trade) is { } kept ? EquityBrief.Core.Paper.PlannedTrades.StandingOn(kept, card.Drawn) : null;
        var sale = planned is not null && trade.Paid is { } paid
            ? PlanOf(planned.Order with { Level = EquityBrief.Core.Prices.Statistic.FromPrice(paid), Range = null }).Sale
            : null;
        var limit = HeldAgainView.Of(row.HeldAgain) is { } marked && marked.Night == trade.Listed && marked.Family == trade.Family ? row.HeldTrade?.Cap : null;

        return card.AsHeld(trade, planned, sale, limit);
    }

    // The order a stock's live rule placed under a plan for a trade or an order of its account's, none for a book's.
    static EquityBrief.Core.Paper.PlannedTradeRow? PlannedOf(DecisionCardRow row, EquityBrief.Core.Paper.OrderStatus state) =>
        row.Planned.FirstOrDefault(one => one.Family == state.Family && one.Listed == state.Listed);

    // The mark of a stock its rules met again, with what the account holding it had made of the trade by the end of the night drawn,
    // and that trade or the order still waiting, neither for a stock its own rule ordered all the same. A page handed no accounts, or
    // one whose account holds nothing on it, reads the trade its rule keeps.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    static (HeldAgainView? Again, EquityBrief.Core.Paper.OrderStatus? Trade, EquityBrief.Core.Paper.OrderStatus? Waits) Behind(DecisionCardRow row, (string Index, EquityBrief.Core.Paper.OrderStatusBook Orders)? accounts)
    {
        if (HeldAgainView.Of(row.HeldAgain) is not { } marked)
        {
            return (null, null, null);
        }

        // Its own rule's order of the night, which its card draws as any idea's; no trade or order stands behind it.
        if (marked.Alone)
        {
            return (marked with { LastClose = row.Entry }, null, null);
        }

        var kept = row.HeldTrade;
        var again = marked with { LastClose = row.Entry };

        // A page of a later night draws the mark as the card's own night left it, which the accounts of that later night do not say.
        if (accounts is { } held && held.Orders.Day == row.Night && (marked.Index.Length == 0 || marked.Index == held.Index))
        {
            var placed = marked.Night is { } night ? held.Orders.OfFamily(marked.Family, row.Ticker, night) : null;

            if (placed is not null && held.Orders.StillWaited(placed))
            {
                return (again with { Stop = placed.Stop ?? kept?.Stop, TakeProfit = placed.TakeProfit ?? kept?.Sale }, null, marked.Ordered ? null : placed);
            }

            if (held.Orders.HeldOn(marked.Family, row.Ticker) is { Paid: { } paid } trade)
            {
                return (again with { Night = trade.Listed, Fill = paid, BoughtOn = trade.BoughtOn, Stop = trade.Stop ?? kept?.Stop, TakeProfit = trade.TakeProfit ?? kept?.Sale }, marked.Ordered ? null : trade, null);
            }

            if (placed is { Unbought: true })
            {
                return (again with { Ended = placed.Reason ?? kept?.Ended ?? placed.Words }, null, null);
            }
        }

        again = again with { Fill = kept?.Fill, BoughtOn = kept?.FilledOn, Stop = kept?.Stop, TakeProfit = kept?.Sale, Ended = kept?.Ended };

        if (kept is not { Ended: null } || marked is not { Ordered: false, Night: { } listed })
        {
            return (again, null, null);
        }

        var own = new EquityBrief.Core.Paper.OrderStatus(marked.Index.Length > 0 ? marked.Index : row.Index, string.Empty, row.Ticker, listed, kept.Fill is null ? EquityBrief.Core.Paper.OrderStatus.Waiting : EquityBrief.Core.Paper.OrderStatus.NotRecorded)
        {
            Family = marked.Family,
            BoughtOn = kept.FilledOn,
            Paid = kept.Fill,
            On = kept.FilledOn,
            Stop = kept.Stop,
            TakeProfit = kept.Sale,
        };

        return kept.Fill is null ? (again, null, own) : (again, own, null);
    }

    // The share of its risk a trade's round trip is warned at, as the settings of the card's own night state it.
    static double RoundTripWarnsAt(string settings)
    {
        using var stored = JsonDocument.Parse(settings.Length == 0 ? "{}" : settings);

        return stored.RootElement.ValueKind == JsonValueKind.Object
            && stored.RootElement.TryGetProperty("roundTripRisks", out var at)
            && at.ValueKind == JsonValueKind.String
            && double.TryParse(at.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var share)
                ? share
                : EquityBrief.Core.Cards.CardSettings.DefaultRoundTripRisks;
    }

    // The zone a card's traded plan buys at: the price its level waits for, or the most a buy at the next open in a range pays with the
    // range's floor, the trading days it waits, tonight's close and, where its sale names no target, the trading days after which it
    // sells; with its stop placed from that price and its target. None where the card holds no plan, its plan buys at the next open at
    // any price or no close is stored.
    // see: A plan that buys at a zone draws the price it waits for and how long it waits beside tonight's close on every card
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public static (ZoneBuy Zone, decimal? Stop, decimal? Target)? ZoneOf(string? plan, decimal? close)
    {
        if (EquityBrief.Core.Loop.PlanOrder.FromJson(plan) is not { } order || close is not { } tonight)
        {
            return null;
        }

        return ZoneOfOrder(order, tonight);
    }

    // The zone an order buying at a price waits for from tonight's close, as above.
    public static (ZoneBuy Zone, decimal? Stop, decimal? Target)? ZoneOfOrder(EquityBrief.Core.Loop.PlanOrder order, decimal tonight)
    {
        // From the 23.10 correction of 2026-11-10 an order the stock's levels placed no price for, read by the typical move it holds
        // none of, places no buy, and its card draws none of the next open's prices in the plan's place.
        if (EquityBrief.Core.Loop.TradeExit.WaitsAt(order) is not { } level)
        {
            return order.TypicalDay > 0 ? null : (new ZoneBuy(0m, order.Window, tonight, null, NoBuy: true), null, null);
        }

        var (stopAt, sale) = PlanOf(order);

        return (
            new ZoneBuy(EquityBrief.Core.Prices.Statistic.ToPrice(level), order.Window, tonight, order.Target is null ? order.Cap : null)
            {
                Sale = sale,
                Ranged = order.Range is not null,
                Floor = order.Range?.Floor is { } under ? EquityBrief.Core.Prices.Statistic.ToPrice(under) : null,
            },
            stopAt,
            order.Target is { } aimed ? EquityBrief.Core.Prices.Statistic.ToPrice(aimed) : null);
    }

    // The stop an order buying at a price places from that price, and the sale it was registered with worked from it; none of
    // either where its levels placed no price.
    // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
    public static (decimal? Stop, PlanSaleView? Sale) PlanOf(EquityBrief.Core.Loop.PlanOrder order)
    {
        if (EquityBrief.Core.Loop.TradeExit.WaitsAt(order) is not { } level)
        {
            return (null, null);
        }

        var stop = EquityBrief.Core.Loop.PlanPoints.StopOf(order.Stop, level, order.RuleStop, order.ZoneStop, order.TypicalDay);
        decimal? stopAt = stop is { } placed ? EquityBrief.Core.Prices.Statistic.ToPrice(placed) : null;
        decimal? targetAt = order.Target is { } aimed ? EquityBrief.Core.Prices.Statistic.ToPrice(aimed) : null;

        // From the 23.10 correction of 2026-11-13 the sale the plan was registered with, worked from the price it waits for: its
        // staged levels above that price, each selling an equal share.
        var sale = new PlanSaleView(
            PlanSaleView.KindOf(order.Words),
            EquityBrief.Core.Prices.Statistic.ToPrice(level),
            stopAt,
            targetAt,
            [.. order.Staged.Where(staged => staged > level).Order().Select(staged => EquityBrief.Core.Prices.Statistic.ToPrice(staged))],
            order.Trail is { } trail ? EquityBrief.Core.Prices.Statistic.ToPrice(trail) : null,
            order.RsiAbove,
            order.Cap)
        {
            TakeProfit = stop is { } from ? TakeProfitOf(order, level, from) : null,
        };

        return (stopAt, sale);
    }

    // From the operator's order of 2026-11-14 the price an order takes profit at from a buy and the stop placed from it, through
    // the core's one function the walk sells at; none for an order placed before, which takes profit at none.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    // A half at or above the order's own target never sells, a close at the target selling the whole first, so the card draws
    // the whole at the target in the half's place, as the walk sells it.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    // A plan selling half first draws the half's price with both steps in words beneath it, as the account draws it; staged
    // sales draw a tile a step of their own.
    public static TakeProfitView? TakeProfitOf(EquityBrief.Core.Loop.PlanOrder order, double buy, double stop) =>
        order.Half && EquityBrief.Core.Loop.TradeExit.Of(order, buy, stop) is { First: { } first } exit && exit.StepsWords() is { } steps
            ? new TakeProfitView(EquityBrief.Core.Prices.Statistic.ToPrice(first), EquityBrief.Core.Loop.TakeProfitSource.Own, Buy: EquityBrief.Core.Prices.Statistic.ToPrice(buy), Stop: EquityBrief.Core.Prices.Statistic.ToPrice(stop)) { Steps = steps, AddedOn = order.TakeProfitAddedOn }
        : order.Half && EquityBrief.Core.Loop.TradeExit.Of(order, buy, stop) is { Half: null, Whole: { } whole }
            ? new TakeProfitView(EquityBrief.Core.Prices.Statistic.ToPrice(whole), EquityBrief.Core.Loop.TakeProfitSource.Own, Buy: EquityBrief.Core.Prices.Statistic.ToPrice(buy), Stop: EquityBrief.Core.Prices.Statistic.ToPrice(stop)) { AddedOn = order.TakeProfitAddedOn }
        : order.TakeProfitFrom(buy, stop) is { } placed
            ? new TakeProfitView(
                EquityBrief.Core.Prices.Statistic.ToPrice(placed.Price),
                placed.Source,
                placed.TurnedDownOn,
                placed.Multiple,
                EquityBrief.Core.Prices.Statistic.ToPrice(buy),
                EquityBrief.Core.Prices.Statistic.ToPrice(stop))
            {
                // On the operator's rulings of 2026-11-14 and 2026-11-15 its shape, and for a half how the other half sells.
                Half = order.Half,
                Placing = order.Placing,
                OtherHalf = !order.Half ? null
                    : order.Target is { } aim && aim > buy ? "at $" + EquityBrief.Core.Prices.Statistic.ToPrice(aim).ToString("N2", System.Globalization.CultureInfo.InvariantCulture)
                    : order.Trail is { } distance ? TakeProfitView.TrailingHalf(EquityBrief.Core.Prices.Statistic.ToPrice(placed.Price), EquityBrief.Core.Prices.Statistic.ToPrice(buy), EquityBrief.Core.Prices.Statistic.ToPrice(distance))
                    : FormattableString.Invariant($"after {order.Cap} trading days"),
                OtherHalfTrails = order.Half && !(order.Target is { } own && own > buy) && order.Trail is not null,
                AddedOn = order.TakeProfitAddedOn,
            }
            : null;

    // A book's card's take-profit as its night stored it, its target that price and its stop the one the book added under the
    // buy; none for any other card.
    static TakeProfitView? BookTakeProfit(DecisionCardRow row)
    {
        if (row.TakeProfitFrom is not { } stored || row.Target is not { } price)
        {
            return null;
        }

        var (source, on, multiple) = EquityBrief.Core.Loop.TakeProfit.FromStored(stored);

        // On the operator's rulings of 2026-11-14 and 2026-11-15 the exit the book trades, its stop's moves and its shape.
        // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
        var exit = EquityBrief.Core.Loop.BookExits.Of(row.Family, row.Index);
        var half = EquityBrief.Core.Loop.TakeProfit.IsHalf(stored);

        return new TakeProfitView(price, source, on, multiple, row.Entry, row.Stop, exit.Moves)
        {
            Half = half,
            Placing = exit.Placing,
            OtherHalf = half ? TakeProfitView.BookOtherHalf(row.Family) : null,
        };
    }

    // What could hit the trade, as the night stored it on the card.
    static CardHitsView Hits(string stored)
    {
        using var document = JsonDocument.Parse(stored);
        var hits = document.RootElement;
        var reactions = hits.GetProperty("reactions");
        var dividend = hits.TryGetProperty("dividend", out var paid) && paid.ValueKind == JsonValueKind.Object ? paid : (JsonElement?)null;

        double? Number(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

        DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return new CardHitsView(
            Day(hits.GetProperty("through").GetString()!),
            reactions.GetProperty("count").GetInt32(),
            Number(reactions, "medianTypical"),
            Number(reactions, "medianRisks"),
            reactions.GetProperty("pastTheStop").GetInt32(),
            dividend is { } on ? Day(on.GetProperty("date").GetString()!) : null,
            dividend is { } declared && declared.GetProperty("declared").GetBoolean(),
            dividend is { } amount && amount.GetProperty("amount").GetString() is { } text ? decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture) : null,
            dividend is { } risks ? Number(risks, "inRisks") : null,
            dividend is { } percent ? Number(percent, "inPercent") : null,
            [.. hits.GetProperty("events").EnumerateArray().Select(one => (Day(one.GetProperty("date").GetString()!), one.GetProperty("name").GetString()!))],
            [.. hits.GetProperty("pastTheTable").EnumerateArray().Select(kind => kind.GetString()!)],
            hits.TryGetProperty("dividendUnread", out var unread) && unread.ValueKind == JsonValueKind.True);
    }

    static CardRecordView Record(string stored)
    {
        using var document = JsonDocument.Parse(stored);
        var record = document.RootElement;

        double? Number(string name) => record.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

        int? Whole(string name) => record.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;

        return new CardRecordView(
            record.GetProperty("rule").GetString() ?? string.Empty,
            record.GetProperty("trades").GetInt32(),
            Number("won"),
            Number("average"),
            record.GetProperty("unit").GetString() ?? string.Empty,
            Whole("medianSessions"),
            Whole("heldSessions"),
            Number("heldShare") ?? EquityBrief.Core.Cards.CardSettings.DefaultHeldShare,
            Number("worstClose"),
            DateOnly.ParseExact(record.GetProperty("from").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateOnly.ParseExact(record.GetProperty("through").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            record.GetProperty("membership").GetString() ?? string.Empty);
    }

    // Each family's picks with the cards the night stored for them, matched by family and stock; a pick the night
    // stored no card for is drawn as it was.
    public static IReadOnlyList<FamilyCardView> WithCards(IReadOnlyList<FamilyCardView> cards, IReadOnlyList<DecisionCardRow> stored, CardContext? context = null)
    {
        var byPick = stored
            .Where(row => row.HeldAgain is null)
            .GroupBy(row => (row.Family, row.Ticker))
            .ToDictionary(group => group.Key, group => View(group.First(), context));

        // From the operator's order of 2026-11-14 the cards of the stocks a setup's rules met again while a trade holds them,
        // drawn in the section of the setup that matched, a group of their own.
        // see: A stock a setup's rules met again while a trade holds it is drawn as a full card of its own, bought again by nothing and counted in nothing
        return
        [
            .. cards.Select(card => card with
            {
                // From the operator's correction of 2026-11-24, item 2, a stock its family's live rule already holds is never one of
                // its picks, whatever the night's list said.
                // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
                Picks =
                [
                    .. card.Picks
                        .Where(pick => !stored.Any(row => row.HeldAgain is not null && row.Family == card.Family && row.Ticker == pick.Row.Ticker))
                        .Select(pick => byPick.TryGetValue((card.Family, pick.Row.Ticker), out var view) ? pick with { Card = view } : pick),
                ],
                HeldAgain = [.. stored.Where(row => row.HeldAgain is not null && row.Family == card.Family).OrderBy(row => row.Ticker, StringComparer.Ordinal).Select(row => View(row, context))],
            }).Select(NotHeldBack),
        ];
    }

    // A strategy's panel with each stock its own rule ordered on the night left out of those an earlier pick held back, their count and
    // their notes.
    // see: A rule's own account buys a stock another rule's account holds, and Home and Plans draw it as an idea also held by that rule
    static FamilyCardView NotHeldBack(FamilyCardView card)
    {
        var ordered = card.HeldAgain.Where(again => again.HeldAgain is { Ordered: true }).Select(again => again.Ticker).ToHashSet(StringComparer.Ordinal);
        HeldBackView[] freed = [.. card.HeldBackBy.Where(held => ordered.Contains(held.Ticker))];

        return freed.Length == 0 ? card : card with
        {
            HeldBack = card.HeldBack - freed.Length,
            HeldBackBy = [.. card.HeldBackBy.Except(freed)],
            Notes = [.. card.Notes.Where(note => !freed.Any(held => held.Open == note))],
        };
    }

    // On the operator's ruling of 2026-11-15 on the review of PR 699 each stock the Fundamentals family or Quality at a fair
    // price chose and has not bought yet, with the stop and the take-profit its card placed from the close it was chosen at;
    // a stock with its own stop, one bought, keeps it.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    public static ImprovingCardView WithBookCards(ImprovingCardView card, IReadOnlyList<DecisionCardRow> stored)
    {
        var byTicker = BookCards(stored, EquityBrief.Core.Families.ImprovingRule.Name);

        return card with
        {
            Improving = [.. card.Improving.Select(row => row.Stop is null && byTicker.TryGetValue(row.Ticker, out var booked) ? row with { Stop = booked.Stop, TakeProfit = BookTakeProfit(booked) } : row)],
        };
    }

    public static QualityCardView WithBookCards(QualityCardView card, IReadOnlyList<DecisionCardRow> stored)
    {
        var byTicker = BookCards(stored, EquityBrief.Core.Families.QualityRule.Name);

        return card with
        {
            Cells = [.. card.Cells.Select(cell => cell.Stop is null && cell.SinceBought is null && byTicker.TryGetValue(cell.Ticker, out var booked) ? cell with { Stop = booked.Stop, TakeProfit = BookTakeProfit(booked) } : cell)],
        };
    }

    static Dictionary<string, DecisionCardRow> BookCards(IReadOnlyList<DecisionCardRow> stored, string family) =>
        stored.Where(row => row.Family == family && row.HeldAgain is null && row.Stop is not null)
            .GroupBy(row => row.Ticker, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

    // The sector heavyweights' holdings, each with the card of the night its book bought it on.
    public static HeavyweightCardView WithCards(HeavyweightCardView card, IReadOnlyList<DecisionCardRow> bought, CardContext? context = null)
    {
        var byBuy = bought
            .GroupBy(row => (row.Ticker, row.Night))
            .ToDictionary(group => group.Key, group => View(group.First(), context));

        return card with
        {
            Holdings = [.. card.Holdings.Select(holding => byBuy.TryGetValue((holding.Ticker, holding.HeldSince), out var view) ? holding with { Card = view } : holding)],
        };
    }
}
