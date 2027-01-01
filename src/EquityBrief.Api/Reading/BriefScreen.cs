using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Ladders;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Quarters;
using EquityBrief.Core.Report;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// One setup's standing tonight on a stock's index as the night's stored answers give it: on the list under it, passed
// and held off the list, one step short naming the step, not close, no recent report, or for the sector heavyweights
// held or not held in its book; from 22.13 for the Fundamentals family bought at the next open, held from an earlier
// night, flagged on its results release or not held; for a book chosen and not bought yet; and not read where the night
// stored no answer for the stock. The step of a stock a book chose is what a morning's news does to keep it from buying.
public sealed record BriefStanding(string Family, string State, string? Step = null, int Missed = 0);

// The states a setup's chip names.
public static class BriefStates
{
    public const string Listed = "listed";
    public const string Passed = "passed";
    public const string Short = "short";
    public const string NotClose = "not-close";
    public const string NoReport = "no-report";
    public const string Held = "held";
    public const string HeldTrade = "held-trade";
    public const string NotHeld = "not-held";
    public const string Bought = "bought";
    public const string Waits = "waits";
    public const string Flagged = "flagged";
    public const string NotRead = "not-read";
}

// The rule listing the stock tonight: its family, the decision card the night stored for the pick, none where it stored
// none, and for the dip the sessions its exit's average of closes reads.
public sealed record BriefListed(string Family, DecisionCardRow? Card, int? DipExitLevel = null);

// From the 22.1 correction of 2026-11-11 the short-term dip's open trade a stock is held on, on any index: the card its
// listing night stored, the exit its dial read that night, the night that listed it and its fill.
// see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
public sealed record BriefHeld(string Family, DecisionCardRow Card, int? DipExitLevel, DateOnly Listed, decimal? Fill)
{
    // From the 23.10 correction of 2026-11-13 a trade a live rule's plan bought once its price traded, with the stop that plan
    // placed from its fill and its target, none for a trade bought at the next open.
    // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
    public bool Planned { get; init; }

    public decimal? PlanStop { get; init; }

    // How far the plan's own sale trails its stop, none where that stop stays where it was placed.
    // see: A trade under a plan trails its stop only where the plan's own sale does, and a stored raised stop is read for no other
    public decimal? PlanTrail { get; init; }

    public decimal? PlanTarget { get; init; }

    // Whether it has sold part of itself, so no target its listing night placed stands where the plan names no next one.
    public bool PartSold { get; init; }
}

// The answers the night stored that a stock's standing under each setup is read from: on the S&P 500 the swing filter's
// row and the family evaluator's results with the night's picks; on the S&P 400 and 600 the index families' results and
// picks, from 22.13 the fundamentals-first family's on no index; the dip's results and picks; whether the heavyweights'
// book holds the stock, none where the night kept no book; from 22.13 the Fundamentals family's answers and trades; and
// from the 22.9 correction of 2026-11-01 Quality at a fair price's holdings as of the night, none where none were read.
public sealed record BriefAnswers(
    string Ticker,
    bool Large,
    GateResultRow? Gate,
    IReadOnlyList<FamilyResultRow> FamilyResults,
    IReadOnlyList<FamilyPickRow> FamilyPicks,
    IReadOnlyList<IndexResultRow> IndexResults,
    IReadOnlyList<FamilyPickRow> IndexPicks,
    IReadOnlyList<IndexResultRow> DipResults,
    IReadOnlyList<DipPickRow> DipPicks,
    bool? Held,
    IReadOnlyList<ImprovingResultRow>? ImprovingResults = null,
    IReadOnlyList<ImprovingTradeRow>? ImprovingTrades = null,
    IReadOnlyList<QualityHoldingRow>? QualityHoldings = null,
    bool DipHeld = false,
    string? IndexHeld = null)
{
    // Each book whose account has still to buy the stock its strategy chose, by its family, which holds nothing of it yet.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public IReadOnlyDictionary<string, StillToBuy> StillToBuy { get; init; } = new Dictionary<string, StillToBuy>();
}

// What a stock's brief read is written from, each read as the full page or the decision card reads it: the stock's
// membership row with its trend and nearest bands, the newest value of each indicator series, its reported quarters'
// readings, its six-month return's place among its index's members, the analysts' newest reading, the rule listing it
// tonight, the night's levels plan, the account, each setup's standing, its next report, its stored report moves, its
// insiders' open-market trades, the reward to risk the trade step read on the levels plan's first tranche, and from the
// 22.13 correction of 2026-11-01 the last session the Fundamentals family's open trade in the stock can be held to.
public sealed record BriefInputs(
    string Ticker,
    string? IndexName,
    DateOnly? Night,
    UniverseRow? Member,
    IReadOnlyDictionary<string, double?> Latest,
    Readings? Business,
    double? HalfYear,
    AnalystReading? Analysts,
    BriefListed? Listed,
    IReadOnlyList<PlanRow> Levels,
    bool LadderWorked,
    AccountSettings? Account,
    IReadOnlyList<BriefStanding> Standing,
    DateOnly? NextReport,
    IReadOnlyList<double> ReportMoves,
    EquityBrief.Core.Insiders.InsiderView? Insiders,
    double? LevelsRewardToRisk = null,
    FundamentalScoreRow? Score = null,
    DateOnly? FundamentalsHeldThrough = null,
    bool SizedOnExample = false,
    string? ShortHistoryWhy = null,
    DateOnly? NewestReport = null,
    BriefHeld? Held = null)
{
    // For a stock a monthly setup bought tonight the card the night stored for it, none on a night before its card held a stop,
    // and the settings the Fundamentals rule live on its index is registered at.
    public DecisionCardRow? Booked { get; init; }

    public ImprovingSweepSetting Fundamentals { get; init; } = ImprovingGrid.Starting;

    // The shares and money of the picked stock on its rule's own account, as its card draws them; none where that account buys none, and
    // on the read-only copy.
    // see: Every page gives an order the shares its strategy's own account buys
    public CardMoneyView? Money { get; init; }
}

// A stock's brief read, written by code from templates over the figures the full page and the decision card already
// work: each through the same core function, none worked out a second way, and a figure not stored said so in its line.
// see: The chart page opens on a brief read written by code from stored figures, and no rule reads it
public static class BriefScreen
{
    public static BriefView Of(BriefInputs inputs)
    {
        var member = inputs.Member;
        var close = member?.Close;
        var plan = PlanOf(inputs);

        return new BriefView(
            Summary(inputs),
            [
                new BriefPanel("chart", "The chart says", [Trend(member), Bands(member), Momentum(inputs.Latest), HalfYear(inputs)]),
                new BriefPanel("business", "The business says", [FundamentalsScreen.Line(inputs.Score), Sales(inputs.Business), Margin(inputs.Business), Multiple(inputs), Analysts(inputs.Analysts, inputs.NewestReport)]),
                new BriefPanel("way-in", "If you want in", WayIn(inputs, plan)),
            ],
            [.. inputs.Standing.Select(standing => Chip(standing, inputs.Night))],
            WatchFor(inputs, plan, close)) 
        {
            OwnPlan = inputs.Listed is null && inputs.Held is null && !inputs.Standing.Any(one => one.State == BriefStates.Bought),
            Reads = inputs.Listed is { } listed && inputs.Night is { } tonight ? (listed.Family, tonight)
                : inputs.Held is { } held ? (held.Family, held.Listed)
                : inputs.Standing.FirstOrDefault(one => one.State == BriefStates.Bought) is { } bought && inputs.Night is { } boughtOn ? (bought.Family, boughtOn)
                : null,
        };
    }

    // Each setup's standing on the stock's index tonight in the page's order, read off the answer the night stored for the
    // stock by the function its card reads it with: on the list from the night's picks; one step short as the card's table
    // of the stocks one gate short counts it; no recent report where the S&P 500 drift's answer stops at its report;
    // held where the heavyweights' book holds it; and not read where the night stored no answer for the stock. From 22.13
    // the fundamentals-first family's standing is read on no index and the Fundamentals family's stands in its place.
    // see: A member that missed exactly one gate and no exclusion is drawn close to a buy point nearest first, and recommends nothing
    // see: Business first leaves Tonight, paper trading and Past picks while its rule keeps running out of sight
    public static IReadOnlyList<BriefStanding> Standing(BriefAnswers answers)
    {
        var ticker = answers.Ticker;
        var standing = new List<BriefStanding>();

        bool OnTheList(IReadOnlyList<FamilyPickRow> picks, string family) =>
            picks.Any(pick => pick.Ticker == ticker && pick.Family == family && pick.State == FamilyList.Listed);

        if (answers.Large)
        {
            standing.Add(answers.Gate is not { } gate
                ? new BriefStanding(SetupFamilies.Pullback, BriefStates.NotRead)
                : OnTheList(answers.FamilyPicks, SetupFamilies.Pullback) ? new BriefStanding(SetupFamilies.Pullback, BriefStates.Listed)
                : gate.Passed ? new BriefStanding(SetupFamilies.Pullback, BriefStates.Passed)
                : CloseScreen.MissedOne(gate) ? new BriefStanding(SetupFamilies.Pullback, BriefStates.Short, TonightScreen.FilterRowOf(gate).Gates.First(one => !one.Passed).Name, 1)
                : new BriefStanding(SetupFamilies.Pullback, BriefStates.NotClose));

            foreach (var family in new[] { BreakoutRule.Name, DriftRule.Name })
            {
                var result = answers.FamilyResults.FirstOrDefault(one => one.Ticker == ticker && one.Family == family);
                var missed = result is null ? null : FamilyRule.GatesOf(result.Gates).FirstOrDefault(one => !one.Passed);

                standing.Add(result is null
                    ? new BriefStanding(family, BriefStates.NotRead)
                    : OnTheList(answers.FamilyPicks, family) ? new BriefStanding(family, BriefStates.Listed)
                    : result.Passed ? new BriefStanding(family, BriefStates.Passed)
                    : result.Missed == 1 && result.Exclusions.Count == 0 && missed is not null ? new BriefStanding(family, BriefStates.Short, missed.Name, 1)
                    : family == DriftRule.Name && missed?.Name == DriftRule.Print ? new BriefStanding(family, BriefStates.NoReport, Missed: result.Missed)
                    : new BriefStanding(family, BriefStates.NotClose, Missed: result.Missed));
            }
        }

        IReadOnlyList<SetupFamily> indexFamilies = answers.Large ? [] : SetupFamilies.InPageOrder;

        foreach (var family in indexFamilies.Select(one => one.Name))
        {
            var result = answers.IndexResults.FirstOrDefault(one => one.Ticker == ticker && one.Family == family);

            var heldOn = family == answers.IndexHeld;

            standing.Add(result is null
                ? new BriefStanding(family, heldOn ? BriefStates.HeldTrade : BriefStates.NotRead)
                : OnTheList(answers.IndexPicks, family) ? new BriefStanding(family, BriefStates.Listed)
                : heldOn ? new BriefStanding(family, BriefStates.HeldTrade)
                : result.Passed ? new BriefStanding(family, BriefStates.Passed)
                : TonightScreen.IndexCloseAcross([result], [])?.FirstOrDefault() is { } close ? new BriefStanding(family, BriefStates.Short, close.Gate, 1)
                : new BriefStanding(family, BriefStates.NotClose));
        }

        var improving = answers.ImprovingResults?.FirstOrDefault(one => one.Ticker == ticker);
        var fundamentals = answers.StillToBuy.GetValueOrDefault(ImprovingRule.Name);

        standing.Add(new BriefStanding(
            ImprovingRule.Name,
            improving is { Status: ImprovingRule.Bought } ? BriefStates.Bought
            : fundamentals is not null ? BriefStates.Waits
            : answers.ImprovingTrades?.Any(trade => trade.Ticker == ticker && trade.EndReason == ImprovingRule.Open) == true ? BriefStates.Held
            : improving is { Status: ImprovingRule.Flagged } ? BriefStates.Flagged
            : improving is null ? BriefStates.NotRead
            : BriefStates.NotHeld,
            fundamentals?.KeptOut));

        // The dip's stands where the operator has not stopped it.
        // see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
        if (!Core.Candidates.StoppedStrategies.Is(DipRule.Name))
        {
            var dip = answers.DipResults.FirstOrDefault(one => one.Ticker == ticker);

            standing.Add(dip is null
                ? new BriefStanding(DipRule.Name, answers.DipHeld ? BriefStates.HeldTrade : BriefStates.NotRead)
                : answers.DipPicks.Any(pick => pick.Ticker == ticker && pick.State == FamilyList.Listed) ? new BriefStanding(DipRule.Name, BriefStates.Listed)
                : answers.DipHeld ? new BriefStanding(DipRule.Name, BriefStates.HeldTrade)
                : dip.Passed ? new BriefStanding(DipRule.Name, BriefStates.Passed)
                : TonightScreen.DipCloseAcross([dip], []).FirstOrDefault() is { } near ? new BriefStanding(DipRule.Name, BriefStates.Short, near.Gate, 1)
                : new BriefStanding(DipRule.Name, BriefStates.NotClose));
        }

        var heavyweight = answers.StillToBuy.GetValueOrDefault(SetupFamilies.SectorHeavyweights.Name);

        standing.Add(new BriefStanding(
            SetupFamilies.SectorHeavyweights.Name,
            answers.Held switch
            {
                true => heavyweight is null ? BriefStates.Held : BriefStates.Waits,
                false => BriefStates.NotHeld,
                null => BriefStates.NotRead,
            },
            heavyweight?.KeptOut));

        // From the 22.9 correction of 2026-11-01 Quality at a fair price's, after the heavyweights' as its card follows
        // theirs on Tonight: bought at the next open where it chose the stock on the night, still to buy where it chose it on an
        // earlier one and has not, held where it holds it, and not read where the night read no holdings.
        // see: Quality at a fair price holds the companies the scorecard rates strongest that are not dear against their own history, reshuffled on each month's first session
        var quality = answers.QualityHoldings?.FirstOrDefault(one => one.Ticker == ticker && one.EndedOn is null);
        var chosen = answers.StillToBuy.GetValueOrDefault(QualityRule.Name);

        standing.Add(new BriefStanding(
            QualityRule.Name,
            answers.QualityHoldings is null ? BriefStates.NotRead
            : quality is { BoughtOn: null } ? chosen is { ChosenEarlier: true } ? BriefStates.Waits : BriefStates.Bought
            : quality is not null ? BriefStates.Held
            : BriefStates.NotHeld,
            chosen?.KeptOut));

        return standing;
    }

    // ---- the summary line ----

    static string Summary(BriefInputs inputs)
    {
        var member = inputs.Member;
        var trend = member?.TrendState switch
        {
            TrendState.Uptrend => "is in an uptrend",
            TrendState.Downtrend => "is in a downtrend",
            TrendState.Range => "is moving sideways",
            TrendState.NotClassified => "has a trend its stored bars cannot classify",
            _ => "has no trend read for the night",
        };

        return $"{inputs.Ticker} {trend}, {BandsPhrase(member)}. {BusinessPhrase(inputs.Business)}. {StandingPhrase(inputs.Standing)}.";
    }

    static string BandsPhrase(UniverseRow? member)
    {
        if (member?.Close is not { } close || member.TypicalMove is not > 0)
        {
            return "with no close and typical day's move to read its bands against";
        }

        var support = Inside(close, member.SupportFloor, member.NearestSupport)
            ? "inside its support band"
            : Distances.InTypicalDays(close, member.NearestSupport, member.TypicalMove) is { } below
                ? Away(below, "above its nearest support", "at its nearest support")
                : "with no support band below it";
        var resistance = Inside(close, member.NearestResistance, member.ResistanceCeiling)
            ? "inside its resistance band"
            : Distances.InTypicalDays(close, member.NearestResistance, member.TypicalMove) is { } above
                ? Away(above, "below its nearest resistance", "at its nearest resistance")
                : "with no resistance level in the last year of bars";

        return support + " and " + resistance;
    }

    static string BusinessPhrase(Readings? business) => business?.State switch
    {
        null => "No reading of its reported quarters is stored for the night",
        FundamentalState.NotEnoughQuarters => "Too few of its reported quarters are stored to read its business",
        FundamentalState.NoFundamentalsYet => "No reported quarter is stored for it yet",
        { } state => $"Its business reads {state}, from sales and operating margin",
    };

    // The rules' standing tonight: the setup listing it or buying it, or the one holding it, or the one that chose it and has
    // still to buy it, or the one flagging it, or the one it is fewest steps short of in the page's order, or that none is close.
    static string StandingPhrase(IReadOnlyList<BriefStanding> standing)
    {
        if (standing.FirstOrDefault(one => one.State is BriefStates.Listed or BriefStates.Bought) is { } listed)
        {
            return $"Tonight {Label(listed.Family)} picked it";
        }

        if (standing.FirstOrDefault(one => one.State is BriefStates.HeldTrade) is { } trade)
        {
            return $"Tonight it is held on the open trade {Label(trade.Family)} picked it for";
        }

        if (standing.FirstOrDefault(one => one.State is BriefStates.Held) is { } held)
        {
            return $"Tonight it is in the {Label(held.Family)} setup's holdings";
        }

        if (standing.FirstOrDefault(one => one.State is BriefStates.Waits) is { } waits)
        {
            return $"The {Label(waits.Family)} setup chose it and has not bought it yet";
        }

        if (standing.FirstOrDefault(one => one.State is BriefStates.Flagged) is { } flagged)
        {
            return $"Tonight {Label(flagged.Family)} flagged it from its results release, waiting for its filing";
        }

        if (standing.FirstOrDefault(one => one.State is BriefStates.Passed) is { } passed)
        {
            return $"Tonight it qualified for {Label(passed.Family)} but is not among tonight's picks";
        }

        return standing.Where(one => one.State is BriefStates.Short).OrderBy(one => one.Missed).ThenBy(one => SetupFamilies.OrderOf(one.Family)).FirstOrDefault() is { } closest
            ? $"Tonight the closest setup is {Label(closest.Family)}, {StepShort(closest.Family, closest.Step)}"
            : standing.Count == 0 || standing.All(one => one.State is BriefStates.NotRead)
                ? "No setup's answer for it is stored tonight"
                : "Tonight no setup is one step from it";
    }

    // ---- the chart panel ----

    static BriefLine Trend(UniverseRow? member) => member?.TrendState switch
    {
        TrendState.Uptrend => new BriefLine("trend", "Trend: an uptrend.", member.TrendState),
        TrendState.Downtrend => new BriefLine("trend", "Trend: a downtrend.", member.TrendState),
        TrendState.Range => new BriefLine("trend", "Trend: moving sideways.", member.TrendState),
        TrendState.NotClassified => new BriefLine("trend", "Trend: its stored bars cannot classify it.", member.TrendState),
        _ => new BriefLine("trend", "Trend: not read for the night."),
    };

    static BriefLine Bands(UniverseRow? member)
    {
        if (member?.Close is not { } close)
        {
            return new BriefLine("bands", "Its bands: no close is stored to read them against.");
        }

        var support = member.NearestSupport is { } edge
            ? member.SupportFloor is { } floor && Inside(close, floor, edge)
                ? "inside its support band at " + Zone(floor, edge)
                : Distances.InTypicalDays(close, edge, member.TypicalMove) is { } below
                    ? Invariant($"support at ${Price(edge)}, ") + Away(below, "below", "at the price")
                    : Invariant($"support at ${Price(edge)}, its distance not read")
            : "no support band below";
        var resistance = member.NearestResistance is { } top
            ? member.ResistanceCeiling is { } ceiling && Inside(close, top, ceiling)
                ? "inside its resistance band at " + Zone(top, ceiling)
                : Distances.InTypicalDays(close, top, member.TypicalMove) is { } above
                    ? Invariant($"resistance at ${Price(top)}, ") + Away(above, "above", "at the price")
                    : Invariant($"resistance at ${Price(top)}, its distance not read")
            : "no resistance level in the last year of bars";

        return new BriefLine("bands", Capitalised(support) + "; " + resistance + ".");
    }

    // Momentum in words, each reading against the middle the core states for it: the 14-session relative strength
    // against 50 and the trend momentum line against zero.
    static BriefLine Momentum(IReadOnlyDictionary<string, double?> latest)
    {
        var rsi = latest.GetValueOrDefault(IndicatorSeries.Rsi14);
        var trend = latest.GetValueOrDefault(IndicatorSeries.MacdHist);

        if (rsi is not { } strength || trend is not { } line)
        {
            return new BriefLine("momentum", "Momentum: not read for the night.");
        }

        var rsiUp = strength > IndicatorSeries.NeutralOf(IndicatorSeries.Rsi14);
        var lineUp = line > IndicatorSeries.NeutralOf(IndicatorSeries.MacdHist);
        var words = rsiUp && lineUp ? "rising" : !rsiUp && !lineUp ? "falling" : "mixed";

        return new BriefLine(
            "momentum",
            Invariant($"Momentum {words}: relative strength {strength:0.0} {(rsiUp ? "above" : "at or below")} its middle of 50, the trend momentum line {(lineUp ? "above" : "at or below")} zero."),
            strength.ToString(CultureInfo.InvariantCulture));
    }

    static BriefLine HalfYear(BriefInputs inputs) =>
        inputs.HalfYear is { } share
            ? new BriefLine("strength", $"Six months: its return ranks at the {Ordinal((int)Math.Round(share * 100, MidpointRounding.AwayFromZero))} percentile of the {inputs.IndexName ?? "index"}'s stocks.", share.ToString(CultureInfo.InvariantCulture))
            : new BriefLine("strength", "Six months: its return against the index's stocks is not read.");

    // ---- the business panel ----

    static BriefLine Sales(Readings? business)
    {
        if (business?.Trajectory is not { Absent: null, Quarters.Count: >= QuarterReadings.TrajectoryQuarters } trajectory)
        {
            return new BriefLine("sales", "Sales: too few quarters are stored to read them against a year earlier.");
        }

        var (newer, older) = (trajectory.Quarters[0], trajectory.Quarters[1]);
        var pace = Pace(newer.SalesGrowth, older.SalesGrowth);

        return new BriefLine(
            "sales",
            Invariant($"Sales {Change(newer.SalesGrowth)} on a year in the quarter to {newer.Quarter:yyyy-MM-dd}, {pace} the {Signed(older.SalesGrowth)} of the quarter before."),
            newer.SalesGrowth.ToString(CultureInfo.InvariantCulture));
    }

    // How a quarter's change on a year compares with the one before it, both rising or both falling: the pace of the rise or
    // of the fall, so a smaller fall is slower. A rise beside a fall, or nothing beside either, has no pace to compare.
    // see: The brief says a smaller fall is slower and sets a rise beside a fall with no pace
    public static string Pace(decimal newer, decimal older) =>
        newer == older ? "the same as"
        : newer > 0m && older > 0m ? newer > older ? "faster than" : "slower than"
        : newer < 0m && older < 0m ? newer < older ? "faster than" : "slower than"
        : "against";

    static BriefLine Margin(Readings? business)
    {
        if (business?.Trajectory is not { Absent: null, Quarters.Count: >= QuarterReadings.TrajectoryQuarters } trajectory)
        {
            return new BriefLine("margin", "Operating margin: too few quarters are stored to read it against a year earlier.");
        }

        var newer = trajectory.Quarters[0];
        var side = newer.Margin > newer.MarginYearEarlier ? "wider than" : newer.Margin < newer.MarginYearEarlier ? "narrower than" : "the same as";

        return new BriefLine(
            "margin",
            Invariant($"Operating margin {Percent(newer.Margin)}, {side} the {Percent(newer.MarginYearEarlier)} of a year earlier."),
            newer.Margin.ToString(CultureInfo.InvariantCulture));
    }

    // The stock's one earnings multiple: the scorecard's where it holds one, against its industry's median, and the
    // provider's otherwise, against the range of its own quarters as the provider reports them.
    static BriefLine Multiple(BriefInputs inputs)
    {
        if (inputs.Score is { Multiple: { } filed } score)
        {
            var industry = score.IndustryMultiple is { } median && inputs.IndexName is { } index
                ? Invariant($"; its industry's median on the {index} is {median:0.0}")
                : string.Empty;

            return new BriefLine("multiple", $"It trades at {MarkRenderer.EarningsMultiple(filed, filed: true)}{industry}.", filed.ToString("R", CultureInfo.InvariantCulture));
        }

        var business = inputs.Business;

        if (business?.Valuation is not { Multiple: { } multiple, Low: { } low, High: { } high, Position: { } position })
        {
            return new BriefLine("multiple", business?.Valuation.Absent is { } absent
                ? $"Earnings multiple: not read, {absent}."
                : "Earnings multiple: not read for the night.");
        }

        return new BriefLine(
            "multiple",
            $"It trades at {MarkRenderer.EarningsMultiple(multiple, filed: false)}, " + Invariant($"{position} of its own range of {low:0.0} to {high:0.0}."),
            multiple.ToString(CultureInfo.InvariantCulture));
    }

    // The analysts' figures each labelled as theirs and dated by the fetch that kept them.
    // see: The name page draws the analysts' figures each labelled as theirs and dated by its fetch, and no written sentence states one
    static BriefLine Analysts(AnalystReading? analysts, DateOnly? newestReport)
    {
        if (analysts?.Target is not { } target || analysts.TargetAgainstPrice is not { } against)
        {
            return new BriefLine("analysts", "The analysts' mean target: not stored.");
        }

        var year = analysts.Revisions.FirstOrDefault(row => row.Period == EstimatePeriod.CurrentYear);
        var moved = year is { Up30: { } up, Down30: { } down }
            ? Invariant($"; over 30 days {up} raised and {down} cut their estimate for the year")
            : "; which way their estimates moved over 30 days is not stored";

        return new BriefLine(
            "analysts",
            Invariant($"The analysts' mean target, as fetched on {analysts.FetchedOn:yyyy-MM-dd}: {Price(target)}, {Math.Abs(against):0.0}% {(against >= 0 ? "above" : "below")} the price{moved}.{(EquityBrief.Web.Marks.MarkRenderer.SetBeforeOf(analysts.FetchedOn, newestReport) is { } setBefore ? " " + setBefore + "." : string.Empty)}"),
            target.ToString(CultureInfo.InvariantCulture));
    }

    // ---- the way in ----

    // The plan the way in reads: the listing rule's buy and stop, or the levels plan's first tranche; none where neither
    // is stored.
    sealed record WayInPlan(decimal Buy, decimal? Stop, int? Cap, decimal? Target = null);

    static WayInPlan? PlanOf(BriefInputs inputs)
    {
        if (inputs.Listed is { } listed)
        {
            return listed.Card is { Entry: { } entry } card ? new WayInPlan(entry, card.Stop, card.Cap) : null;
        }

        return inputs.Levels.FirstOrDefault(row => row.Kind == PlanKind.Tranche && row.Traded) is { } tranche
            ? new WayInPlan(tranche.HighEdge, tranche.Stop, null, inputs.Levels.FirstOrDefault(row => row.Kind == PlanKind.Exit && row.Traded)?.LowEdge)
            : null;
    }

    static IReadOnlyList<BriefLine> WayIn(BriefInputs inputs, WayInPlan? plan)
    {
        if (inputs.Listed is { Card: null } uncarded)
        {
            return
            [
                new BriefLine("buy", $"Picked tonight by {Label(uncarded.Family)}."),
                new BriefLine("stop", "Its pick's card is not stored for the night, so its stop is not read here."),
                new BriefLine("exit", "Its target or exit is not read here either."),
                new BriefLine("size", "No plan is stored to size."),
            ];
        }

        // From the 23.10 correction of 2026-11-13 a pick its live rule's plan buys at a price: the price it waits for and how long,
        // and the stop and the sale that plan was registered with; none where its levels set no price tonight.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
        if (inputs.Listed is { Card: { Entry: { } close } planned } listedOnAPlan && CardScreen.ZoneOf(planned.Plan, close) is { } zoned)
        {
            if (zoned.Zone is not { NoBuy: false, Sale: { } plannedSale } zone)
            {
                return
                [
                    new BriefLine("buy", $"Picked tonight by {Label(listedOnAPlan.Family)}. {MarkRenderer.NoBuyTonight}"),
                    new BriefLine("stop", "No stop is placed, since no buy is."),
                    new BriefLine("exit", "No sale either."),
                    new BriefLine("size", "No plan is stored to size."),
                ];
            }

            var planSteps = plannedSale.Steps();

            // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
            var waitsFor = zone.Ranged
                ? Invariant($"Picked tonight by {Label(listedOnAPlan.Family)}. ") + zone.RangeWords() + Invariant($" Tonight's close was {Figures.Dollars(close)}.")
                : Invariant($"Picked tonight by {Label(listedOnAPlan.Family)}: buy only if it dips to about {Price(zone.Price)} within {zone.Within} trading days; if it never does, there is no trade.");

            return
            [
                new BriefLine("buy", waitsFor, zone.Price.ToString(CultureInfo.InvariantCulture)),
                new BriefLine("stop", planSteps[0]),
                new BriefLine("exit", string.Join(" ", planSteps.Skip(1))),
                .. OnItsRulesAccount(inputs, planned.Stop),
            ];
        }

        if (inputs.Listed is { Card: { Entry: { } entry } card } listed)
        {
            var steps = listed.Family == DipRule.Name
                ? Management.ForDip(card.Stop, listed.DipExitLevel ?? DipRule.Provisional.ExitLevel, card.Cap)
                : Management.For(card.Stop, card.Target, card.Trail, card.Cap, listed.Family == HeavyweightRule.Name);

            // A live book's pick buys in its range from tonight's close, and a rule's with no plan, the drift's, at the next open.
            // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
            var buys = inputs.Night is { } night && EquityBrief.Core.Loop.BookRanges.RangedFamily(listed.Family, night)
                && inputs.Member?.TypicalMove is { } move && EquityBrief.Core.Loop.BookRanges.Of(Statistic.FromPrice(entry), move) is { } range
                    ? Invariant($"Picked tonight by {Label(listed.Family)}. ") + EquityBrief.Core.Loop.BookRanges.CardWords(Statistic.ToPrice(range.Ceiling), range.Floor is { } floor ? Statistic.ToPrice(floor) : null) + Invariant($" Tonight's close was {Figures.Dollars(entry)}.")
                    : Invariant($"Picked tonight by {Label(listed.Family)}: buy at the next open, at whatever price it opens; tonight's close {Figures.Dollars(entry)}.");

            return
            [
                new BriefLine("buy", buys, entry.ToString(CultureInfo.InvariantCulture)),
                new BriefLine("stop", steps.Count > 0 ? steps[0] : "No stop is stored."),
                new BriefLine("exit", steps.Count > 1 ? string.Join(" ", steps.Skip(1)) : "No target or exit is stored."),
                .. OnItsRulesAccount(inputs, card.Stop),
            ];
        }

        // From the 22.1 correction of 2026-11-11 a stock held on the short-term dip's open trade: the trade first, its fill, and
        // its stop and its exits as the card its listing night stored states them.
        // see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
        if (inputs.Held is { } held)
        {
            var heldStop = held.Planned ? held.PlanStop ?? held.Card.Stop : held.Card.Stop;
            var steps = held.Family == DipRule.Name
                ? Management.ForDip(heldStop, held.DipExitLevel ?? DipRule.Provisional.ExitLevel, held.Card.Cap)
                : Management.For(heldStop, held.Planned ? held.PlanTarget ?? (held.PartSold ? null : held.Card.Target) : held.Card.Target, held.Planned ? held.PlanTrail : held.Card.Trail, held.Card.Cap, held.Family == HeavyweightRule.Name, family: held.Family, listed: held.Listed);

            if (held is { PartSold: true, PlanTarget: null })
            {
                steps = [.. steps.Select(step => step == Management.SetFromTheBuy ? Management.NoPriceOnTheRest : step)];
            }

            var boughtAt = held.Planned ? ", bought when its plan's price traded"
                : EquityBrief.Core.Loop.BookRanges.RangedFamily(held.Family, held.Listed) ? ", bought inside its price range"
                : ", bought at the next open";

            return
            [
                new BriefLine("buy", Invariant($"Held on the trade {Label(held.Family)} picked it for on {held.Listed:d MMM yyyy}{boughtAt}{(held.Fill is { } fill ? " at $" + Price(fill) : string.Empty)}."), held.Fill?.ToString(CultureInfo.InvariantCulture)),
                new BriefLine("stop", steps.Count > 0 ? steps[0] : "No stop is stored."),
                new BriefLine("exit", steps.Count > 1 ? string.Join(" ", steps.Skip(1)) : "No target or exit is stored."),
            ];
        }

        // A stock the Fundamentals family or Quality at a fair price bought tonight: its buy as its plan states it, the
        // stop and the take-profit its card placed, moved with the price it buys at as its plan's are, and its rule's own sale.
        // see: A Fundamentals trade is held while its score stays at seven in nine, and judged against an equal-weighted hold of its index's members after its round trip
        // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
        if (inputs.Standing.FirstOrDefault(one => one.State == BriefStates.Bought) is { } bought)
        {
            var setting = inputs.Fundamentals;
            var range = inputs.Booked is { Entry: { } chosenAt } && inputs.Night is { } boughtOn && EquityBrief.Core.Loop.BookRanges.RangedFamily(bought.Family, boughtOn)
                && inputs.Member?.TypicalMove is { } typical ? EquityBrief.Core.Loop.BookRanges.Of(Statistic.FromPrice(chosenAt), typical) : null;
            var buyAt = range is { } most ? Statistic.ToPrice(most.Ceiling) : inputs.Booked?.Entry;
            var moved = buyAt - inputs.Booked?.Entry;
            var (stopAt, takeAt) = (inputs.Booked?.Stop + moved, inputs.Booked?.Target + moved);
            var closes = EquityBrief.Core.Paper.HowItSells.AtThatClose(bought.Family, inputs.Night);
            var exits = Management.BookExit(stopAt, takeAt, inputs.Booked?.TakeProfitFrom is { } from && EquityBrief.Core.Loop.TakeProfit.IsHalf(from), closes);
            var sells = (stopAt is null && takeAt is null ? "It sells " : "It also sells ") + (closes ? "when " : "at the next open after ");

            return
            [
                new BriefLine("buy", (range is { } one
                    ? $"Picked tonight by {Label(bought.Family)}. " + EquityBrief.Core.Loop.BookRanges.CardWords(Statistic.ToPrice(one.Ceiling), one.Floor is { } floor ? Statistic.ToPrice(floor) : null)
                    : $"Picked tonight by {Label(bought.Family)}: buy at the next open.")
                    + (bought.Step is { } kept ? " " + char.ToUpperInvariant(kept[0]) + kept[1..] + "." : string.Empty)),
                new BriefLine("stop", stopAt is null ? "No stop is stored for it." : exits[0]),
                new BriefLine("exit", (takeAt is null ? string.Empty : exits[1] + " ") + sells + (bought.Family == ImprovingRule.Name
                    ? !closes
                        ? Invariant($"a new filing drops its score below {MarkRenderer.InEveryNine(setting.HoldInNine)},{(setting.SoldUnderAverage ? " a close under its 200-day average," : string.Empty)} {setting.Sessions} trading days held, or its last day in the index.")
                        : Invariant($"a new filing drops its score below {MarkRenderer.InEveryNine(setting.HoldInNine)},{(setting.SoldUnderAverage ? " on a close under its 200-day average," : string.Empty)} after {setting.Sessions} trading days, or on its last day in the index.")
                    : $"{new EquityBrief.Core.Paper.BookSales().When}, or on its last day in the index.")),
                .. OnItsRulesAccount(inputs, stopAt),
            ];
        }

        if (!inputs.LadderWorked)
        {
            return
            [
                new BriefLine("buy", "Not among tonight's picks, and " + NameScreen.PlanForTheLargeIndexAlone + "."),
                new BriefLine("stop", "No stop is stored."),
                new BriefLine("exit", "Its bands stand on its full page."),
                new BriefLine("size", "No plan is stored to size."),
            ];
        }

        var tranche = inputs.Levels.FirstOrDefault(row => row.Kind == PlanKind.Tranche && row.Traded);
        var sale = inputs.Levels.FirstOrDefault(row => row.Kind == PlanKind.Exit && row.Traded);

        if (tranche is null)
        {
            return
            [
                new BriefLine("buy", inputs.ShortHistoryWhy is { } tooShort ? "Not among tonight's picks. " + tooShort + "." : "Not among tonight's picks, and no levels plan is stored for the night."),
                new BriefLine("stop", "No stop is stored."),
                new BriefLine("exit", "No first sale is stored."),
                new BriefLine("size", "No plan is stored to size."),
            ];
        }

        return
        [
            new BriefLine("buy", "Not among tonight's picks. The night's levels plan buys in its first zone at " + Zone(tranche.LowEdge, tranche.HighEdge) + ".", tranche.HighEdge.ToString(CultureInfo.InvariantCulture)),
            new BriefLine("stop", tranche.Stop is { } stop ? Invariant($"Its stop: a daily close below {Price(stop)}.") : "Its first zone has no stop beneath it."),
            new BriefLine("exit", sale is null
                ? "No first sale is stored."
                : "Its first sale at " + Zone(sale.LowEdge, sale.HighEdge) + (inputs.LevelsRewardToRisk is { } ratio ? Invariant($": risk $1 to make ${ratio:0.00}.") : ".")),
            .. Size(inputs, plan),
        ];
    }

    // No account is handed only to the read-only copy, whose reader never sees this line.
    static readonly BriefLine NoAccount = new("size", "Your account is not set:", Href: MarkRenderer.AccountRoute, LinkWords: "set your account's size and risk", After: " to see a size.");

    static BriefLine[] OnTheExample(bool example, string says) =>
        example ? [new BriefLine("size-example", says, Href: MarkRenderer.AccountRoute, LinkWords: "set your account's size and risk", After: ".")] : [];

    // The levels plan's size, which no rule's account buys: on the account saved, or on the example until one is, which says so and links
    // the settings.
    // see: A pick's plan is sized on the example account until the operator saves their own
    static IReadOnlyList<BriefLine> Size(BriefInputs inputs, WayInPlan? plan)
    {
        if (inputs.Account is not { } account)
        {
            return [NoAccount];
        }

        BriefLine[] saying = [new BriefLine("size-own", SinglePageApp.SizedForYou), .. OnTheExample(inputs.SizedOnExample, AccountSettings.ExampleSaid)];

        if (plan is null || PositionSize.Of(account, plan.Buy, plan.Stop, null, null) is not { } size)
        {
            return [new BriefLine("size", "No size: the plan states no stop under its buy."), .. saying];
        }

        var toTarget = plan.Target is { } target && target > plan.Buy
            ? Invariant($", ${(size.Shares * (target - plan.Buy)).ToString("N2", CultureInfo.InvariantCulture)} to the target")
            : string.Empty;

        return
        [
            new BriefLine(
                "size",
                Invariant($"{(inputs.SizedOnExample ? "On the example account" : "Your size")}: {size.Shares:N0} shares, ${size.Value.ToString("N2", CultureInfo.InvariantCulture)}, {size.ShareOfAccount:0.0%} of the account, ${size.AtRisk.ToString("N2", CultureInfo.InvariantCulture)} at risk to the stop{toTarget}."),
                size.Shares.ToString(CultureInfo.InvariantCulture)),
            .. saying,
        ];
    }

    // A pick's shares and money on its rule's own account, as its card and Orders draw them: its order's own, or what that account would
    // buy where it placed none.
    // see: Every page gives an order the shares its strategy's own account buys
    static IReadOnlyList<BriefLine> OnItsRulesAccount(BriefInputs inputs, decimal? stop)
    {
        if (inputs.Account is null)
        {
            return [NoAccount];
        }

        if (inputs.Money is not { } money)
        {
            return [new BriefLine("size", "No size: its rule's account would buy none of it.")];
        }

        var held = Invariant($"{(money.Order is null ? " it would be " : ": ")}{money.Shares:N0} {(money.Shares == 1 ? "share" : "shares")}, {(money.AtMost ? "up to " : string.Empty)}{EquityBrief.Core.Paper.OrderChanges.Dollars(money.Value)}, {money.ShareOfAccount:0.0%} of the account");
        var risked = !money.WholeAtRisk ? Invariant($", {EquityBrief.Core.Paper.OrderChanges.Dollars(money.AtRisk)} at risk to the stop{(money.ToTarget is { } toTarget ? $", {EquityBrief.Core.Paper.OrderChanges.Dollars(toTarget)} to the target" : string.Empty)}.")
            : stop is null ? ", the whole position at risk."
            : ", its fixed share of the account in each stock.";

        return
        [
            new BriefLine("size", SinglePageApp.RuleAccountLabel + held + risked, money.Shares.ToString(CultureInfo.InvariantCulture)) { OrderKey = money.Order },
            .. OnTheExample(money.Example, AccountSettings.ExampleStarts),
        ];
    }

    // ---- the chips ----

    static BriefChip Chip(BriefStanding standing, DateOnly? night) => new(
        standing.Family,
        Label(standing.Family),
        standing.State,
        standing.State switch
        {
            BriefStates.Listed => "picked tonight",
            BriefStates.Passed => "qualified, not among tonight's picks",
            BriefStates.Short => StepShort(standing.Family, standing.Step),
            BriefStates.NotClose => "not close",
            BriefStates.NoReport => "no recent report",
            BriefStates.Held => "in its holdings",
            BriefStates.HeldTrade => "held on its open trade",
            BriefStates.NotHeld => "not in its holdings",
            // see: A page states the settings its strategy runs with, and a check reads each beside its rule
            BriefStates.Bought when standing.Step is null && night is { } on && EquityBrief.Core.Loop.BookRanges.RangedFamily(standing.Family, on) => "bought at the next trading day's open, inside its price range",
            BriefStates.Bought when standing.Step is null => "bought at the next trading day's open",
            BriefStates.Bought or BriefStates.Waits => "chosen, not bought yet" + (standing.Step is { } kept ? ": " + kept : string.Empty),
            BriefStates.Flagged => "flagged, waiting for its filing",
            _ => "not read tonight",
        });

    // ---- what to watch for ----

    // From the 22.13 correction of 2026-11-01 the last session the Fundamentals family's open trade can be held to at its
    // rule's sessions: counted from its buy as every page counts a hold, or from the next open where it is chosen and not yet
    // bought.
    // see: The Fundamentals family buys a company whose newly read filing lifts its scorecard to eight in nine, and flags one whose release reads better
    public static DateOnly FundamentalsHeldThrough(DateOnly night, DateOnly? boughtOn, int sessions) =>
        boughtOn is { } bought ? EquityBrief.Core.Paper.ComingUp.LimitEnds(bought, sessions) : CardHitsReading.HoldThrough(night, sessions);

    // A report inside a typical hold, the hold the decision card reads, or from the 22.13 correction of 2026-11-01 inside
    // the Fundamentals family's own hold where that family keeps a trade in the stock and no swing rule lists it; report
    // moves past the first stop's distance by the card's own reading of them; and insiders' open-market selling over 90
    // days. None where none applies.
    static string? WatchFor(BriefInputs inputs, WayInPlan? plan, decimal? close)
    {
        var said = new List<string>();

        if (inputs.Night is { } night && inputs.NextReport is { } report && report > night)
        {
            if (plan?.Cap is null && inputs.FundamentalsHeldThrough is { } through)
            {
                if (report <= through)
                {
                    said.Add(Invariant($"its report on {report:yyyy-MM-dd} falls inside the {ImprovingRule.Label} hold, which ends by {through:yyyy-MM-dd}"));
                }
            }
            else if (report <= CardHitsReading.HoldThrough(night, plan?.Cap))
            {
                said.Add(Invariant($"its report on {report:yyyy-MM-dd} falls inside a typical hold"));
            }
        }

        if (plan is { Stop: { } stop } && CardHitsReading.Reactions(inputs.ReportMoves, close, inputs.Member?.TypicalMove, plan.Buy, stop) is { MedianRisks: > 1 } moves)
        {
            said.Add(Invariant($"its reports have moved it a median {moves.MedianRisks:0.0} times the first stop's distance"));
        }

        if (inputs.Insiders?.Ninety is { Sold: > 0 } sold)
        {
            said.Add($"insiders sold {Figures.Money(sold.Sold)} in the open market over 90 days");
        }

        return said.Count == 0 ? null : "Watch for: " + string.Join("; ", said) + ".";
    }

    // ---- words ----

    static string Label(string family) => MarkRenderer.FamilyName(family);

    // One step short, naming the step missed in the reader's words where the word list holds it.
    static string StepShort(string family, string? step) => ReaderWords.Missed(family, step) is { } words ? "one step short: " + words : "one step short";

    static bool Inside(decimal close, decimal? low, decimal? high) => low is { } bottom && high is { } top && close >= bottom && close <= top;

    // A distance in typical days' moves with the side it lies on, or the words for one that rounds to none.
    static string Away(double days, string side, string at) =>
        Math.Round(days, 1) == 0 ? at : Invariant($"{days:0.0} typical {(Math.Round(days, 1) == 1 ? "day's move" : "days' moves")} {side}");

    static string Zone(decimal low, decimal high) => low == high ? "$" + Price(low) : "$" + Price(low) + " to $" + Price(high);

    static string Ordinal(int number) =>
        number.ToString(CultureInfo.InvariantCulture) + ((number % 100) is 11 or 12 or 13 ? "th" : (number % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    static string Price(decimal? price) => price is { } held ? Figures.Price(held) : "none";

    static string Percent(decimal share) => (share * 100m).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    static string Signed(decimal share) => (share * 100m).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "%";

    static string Change(decimal growth) => growth > 0m ? "up " + Percent(growth) : growth < 0m ? "down " + Percent(-growth) : "level";

    static string Capitalised(string words) => char.ToUpperInvariant(words[0]) + words[1..];

    static string Invariant(FormattableString text) => FormattableString.Invariant(text);
}
