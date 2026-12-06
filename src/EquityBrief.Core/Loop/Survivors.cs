using System.Globalization;
using EquityBrief.Core.Families;

namespace EquityBrief.Core.Loop;

// A variant of a setup as the room for a survivor reads it: its registered name, whether it is the setup's running revision,
// the nights it has run and its result per $1 risked over the nights it shares with the survivor's setup, none before any
// trade of it has closed.
public sealed record SurvivorSlot(string Name, bool Running, int Nights, double? PerDollar);

// What a survivor's admission comes to: registered in a slot the setup has free, registered in the place of the variant it
// retires, or queued and why.
public sealed record SurvivorAdmission(string Outcome, string? Retires, string Why);

// The survivors' rules: an idea the one tester passed is walked from that night by itself. Where its setup's variants can run
// every part of its line it registers as one of them, in a slot the setup has free, or in the place of the variant with the
// lowest result per $1 risked over the same nights that has run its minimum of nights and is not the running revision;
// where none can go, or where its setup cannot yet run a part of its line, it queues, walked each night as a record whose
// picks are drawn among no buys, and carries that record when it registers. Nothing here registers, approves or retires a
// running revision.
// see: A survivor that has to queue is walked each night as a record drawn among no buys and carries it when a slot opens
// see: A passed idea registers by itself as its setup's variant where it has room or a variant past its minimum makes room, and queues where none can go
public static class Survivors
{
    public const string Registered = "registered";

    public const string Queued = "queued";

    // Why a book that passed queues where its index's Quality step runs no rule to register it beside.
    // see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
    public const string BookWaits = "Its index's Quality step runs no rule to register it beside, so it runs on paper by itself until one does.";

    public const string Retired = "retired";

    // The nights a variant runs before it can be retired to make room, a quarter of the market's year.
    public const int MinimumNights = 63;

    // A setup holds its running revision and at most this many rules in all.
    public static int Room => Candidates.CandidateFamily.Maximum;

    // Why a setup's variants cannot yet run a line, none where they can: a variant buys what the setup's live setting passes
    // and lists at most a number a night in an order. From the January pin move every price family holds a trade at the time
    // limit its rule states and lists the cap a night its rule states, so a line naming either registers them as its settings.
    // see: Each price family's time limit and cap a night are registered settings, today's where a rule states none
    public static string? CannotRunYet(IdeaLine line)
    {
        // From 24.38 no rule buys the earnings premium, so an idea of it that passes runs as a setup on test.
        // see: The earnings announcement premium buys at most 5 new stocks a night on an index, ordered by how its past reports crowded its trading
        if (line.Before is not null)
        {
            return "no setup buys stocks before their reports, so it runs on test by itself, its picks shown as on test and no buy";
        }

        // A rule reads a recipe in what it also requires and orders by none.
        // see: An idea may read a recipe by its number and waits to run until its setup reads recipes
        // see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
        if (line.OrderBy is { } order && IdeaGrammar.RecipeOf(order) is not null)
        {
            return "its setup's variants order by no reading made by a recipe";
        }

        // From 24.35 a filter's line is the S&P 500 swing filter at other dials, which its variant registers as its settings,
        // and the filter takes every member it fires on; the band strength it states none of.
        if (line.Filter is { } filter)
        {
            return line.Index != "GSPC" ? "its index's rule reads other gates beside the swing filter's dials, which its variants hold at the live rule's"
                : filter.Band != 0 ? "the swing filter states no band strength, and the line reads one"
                : double.IsPositiveInfinity(filter.DryUp) ? "the swing filter states a dry-up ceiling, and the line reads none"
                : line.Cap is not null ? "the swing filter takes every member it fires on, and the line caps a night"
                : null;
        }

        if (line.Loose)
        {
            return "its setup's variants buy only what its live setting passes, and the line reads every setup its loose gates pass";
        }

        return line.Cap is not null && line.OrderBy is not null
            ? null
            : "its setup lists at most a number a night in an order, and the line buys every setup it keeps";
    }

    // The time limit a variant registered at the running revision's settings would hold its trades at: the time limit they
    // state, the dip's limit dial, an S&P 400 or 600 rule's hold where it states one, or the family's own.
    public static int RunningTimeLimit(IdeaLine line, IReadOnlyDictionary<string, double> running) =>
        running.TryGetValue(RuleHooks.TimeLimitParameter, out var stated) ? (int)stated
        : line.Family == "dip" && running.TryGetValue(Candidates.DipCandidate.LimitParameter, out var dial) ? (int)dial
        : running.TryGetValue(Candidates.IndexRuleCandidate.HoldParameter, out var hold) && hold > 0 ? (int)hold
        : IdeaGrammar.FamilyTimeLimit(line.Family);

    // The variant's registered settings: the running revision's own, each condition as a level its readings must meet, the
    // line's plan, and its order as a score of its one reading, highest first or lowest first. A band's lower edge is read
    // as the least figure above the early years' cut point under it, so the variant keeps what the tester kept.
    public static IReadOnlyDictionary<string, double> Parameters(IdeaLine line, IReadOnlyDictionary<string, double> running, IReadOnlyDictionary<string, double[]> cuts)
    {
        var settings = new Dictionary<string, double>(running, StringComparer.Ordinal);

        foreach (var condition in line.Conditions)
        {
            var levels = cuts[condition.Reading];

            if (condition.From > 1)
            {
                settings[RuleHooks.AlsoPrefix + condition.Reading + RuleHooks.AboveSuffix] = Math.BitIncrement(levels[condition.From - 2]);
            }

            if (condition.To < IdeaGrammar.Tenths)
            {
                settings[RuleHooks.AlsoPrefix + condition.Reading + RuleHooks.BelowSuffix] = levels[condition.To - 1];
            }
        }

        foreach (var (name, value) in PlanHook.ParametersOf(PlanOf(line)))
        {
            settings[name] = value;
        }

        // From the January pin move the line's time limit where the running revision's settings hold another, stated once in
        // an S&P 400 or 600 rule's hold's place, and its cap a night where they list another.
        if (line.Sessions != RunningTimeLimit(line, running))
        {
            settings[RuleHooks.TimeLimitParameter] = line.Sessions;

            if (settings.TryGetValue(Candidates.IndexRuleCandidate.HoldParameter, out var hold) && hold > 0)
            {
                settings[Candidates.IndexRuleCandidate.HoldParameter] = 0;
            }
        }

        if (line.Cap is { } cap && cap != (running.TryGetValue(RuleHooks.PerNightParameter, out var most) ? (int)most : SetupFamilies.ListedANight))
        {
            settings[RuleHooks.PerNightParameter] = cap;
        }

        // From 24.35 a filter's dials as the swing filter's settings, the market gate off where the breadth is.
        if (line.Filter is { } filter)
        {
            settings["strengthFloor"] = filter.Strength;
            settings["depthLow"] = filter.DepthLow;
            settings["depthHigh"] = filter.DepthHigh;
            settings["dryUpCeiling"] = filter.DryUp;
            settings["arrivalSessions"] = filter.Arrival;
            settings["rewardToRiskFloor"] = filter.Reward;
            settings["stopLow"] = filter.StopLow;
            settings["stopHigh"] = filter.StopHigh;

            if (double.IsNegativeInfinity(filter.Breadth))
            {
                settings[Candidates.SwingFilterRule.MarketGateParameter] = 0;
            }
            else
            {
                settings["breadthFloor"] = filter.Breadth;
            }
        }

        if (line.OrderBy is { } order)
        {
            settings[RuleHooks.ScorePrefix + order] = line.Highest ? 1 : -1;
        }

        return settings;
    }

    // A book's version's registered settings on its index's Quality step: the running revision's own, less any book line they
    // state, with the book's line and the early years' cut points its test read, so it ranks every member of the index by
    // its line and applies none of the family's pass test.
    // see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
    public static IReadOnlyDictionary<string, double> BookParameters(BookLine line, IReadOnlyDictionary<string, double> running, IReadOnlyDictionary<string, double[]> cuts)
    {
        var settings = running.Where(pair => !BookHook.IsParameter(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        foreach (var (name, value) in BookHook.ParametersOf(line, cuts))
        {
            settings[name] = value;
        }

        return settings;
    }

    // The plan a line buys and sells by: its buy, its stop in typical days under the buy, sold on its time limit, taking
    // profit on the whole or on half at its multiple of the risk; or from 24.35 sold at the first band above the buy, the live
    // pullback rule's sale, falling back to its multiple of the risk where no band stands above, as that rule registers it:
    // its sale the first band and its take-profit the multiple of the risk alone.
    public static PlanCombination PlanOf(IdeaLine line)
    {
        var stop = PlanPoints.TypicalStop(line.StopDays);

        if (line.Shape == IdeaGrammar.FirstBand)
        {
            var band = new PlanCombination(line.Entry, line.Window, stop, PlanPoints.FirstBand);

            return line.Multiple is { } fallBack ? band.TakingAtRisk(fallBack) : band;
        }

        // From the operator's answers of 2026-11-23 half at the multiple and the rest at the first band or by the rule's sale,
        // as the S&P 400's and 600's live pullback rules register theirs.
        if (line.Shape is IdeaGrammar.HalfThenBand or IdeaGrammar.HalfThenRule)
        {
            return new PlanCombination(line.Entry, line.Window, stop, line.Shape == IdeaGrammar.HalfThenBand ? PlanPoints.FirstBand : PlanPoints.RuleSale).Halving(line.Multiple!.Value);
        }

        // The two shapes the operator added: in three parts, held to the time limit otherwise; and half then the staged sales,
        // keeping the last part.
        // see: The two take-profit shapes the operator added sell in three parts where no turned-down price stands above the buy, or keep the last part on the close reaching the half's price and the last staged level together
        if (line.Shape == IdeaGrammar.Thirds)
        {
            return new PlanCombination(line.Entry, line.Window, stop, PlanPoints.TimeLimit).InThirds();
        }

        if (line.Shape == IdeaGrammar.HalfThenStagedKeepingLast)
        {
            return new PlanCombination(line.Entry, line.Window, stop, PlanPoints.StagedSales).Halving(line.Multiple!.Value) with { KeepLast = true };
        }

        var plan = new PlanCombination(line.Entry, line.Window, stop, PlanPoints.TimeLimit);

        return line.Shape switch
        {
            IdeaGrammar.Whole => plan.TakingAtRisk(line.Multiple!.Value),
            IdeaGrammar.Half => plan.Halving(line.Multiple!.Value),
            _ => plan,
        };
    }

    // Where a survivor goes: queued where its setup cannot yet run its line; registered where the setup holds fewer than its
    // room; registered in the place of the variant with the lowest result per $1 risked over the same nights among those
    // past the minimum, never the running revision and never one with no closed trade, the oldest first where two tie; and
    // queued where none can go.
    public static SurvivorAdmission Admit(IdeaLine line, IReadOnlyList<SurvivorSlot> standing) =>
        CannotRunYet(line) is { } why ? new SurvivorAdmission(Queued, null, char.ToUpperInvariant(why[0]) + why[1..] + ".") : Placed(standing);

    // Where a survivor its setup can run goes among the setup's slots, a book's on its index's Quality step as a rule's on
    // its own setup.
    public static SurvivorAdmission Placed(IReadOnlyList<SurvivorSlot> standing)
    {
        if (standing.Count < Room)
        {
            return new SurvivorAdmission(Registered, null, string.Create(CultureInfo.InvariantCulture, $"Its setup held {standing.Count} of its {Room}."));
        }

        var retirable = standing
            .Select((slot, at) => (slot, at))
            .Where(one => !one.slot.Running && one.slot.Nights >= MinimumNights && one.slot.PerDollar is not null)
            .OrderBy(one => one.slot.PerDollar)
            .ThenBy(one => one.at)
            .Select(one => one.slot)
            .FirstOrDefault();

        if (retirable is not null)
        {
            return new SurvivorAdmission(Registered, retirable.Name, string.Create(CultureInfo.InvariantCulture, $"Its setup held all {Room}; {retirable.Name} made room, the lowest per $1 risked of those past {MinimumNights} nights."));
        }

        var nearest = standing.Where(slot => !slot.Running && slot.Nights < MinimumNights).Select(slot => slot.Nights).DefaultIfEmpty(0).Max();

        return new SurvivorAdmission(Queued, null, string.Create(CultureInfo.InvariantCulture, $"All {Room} slots held; none can make room yet, the nearest having run {nearest} of the {MinimumNights} nights."));
    }

    // A setup's slots as the case page's row reads them: its running revision, then each variant with the nights it ran and
    // its result per $1 risked over the nights it shares with the running revision.
    public static IReadOnlyList<SurvivorSlot> SlotsOf(PromotionRowView row) =>
    [
        new SurvivorSlot(string.Empty, true, int.MaxValue, row.Running?.Figure),
        .. row.Variants.Select(variant => new SurvivorSlot(variant.Variant, false, variant.Sessions, variant.Same.Closed > 0 ? variant.Same.Figure : null)),
    ];

    // Whether a name a survivor's admission would write or retire is the setup's running revision's, which it never touches.
    public static bool TouchesRunning(string candidate, string running) =>
        string.Equals(candidate, running, StringComparison.Ordinal) || Candidates.FamilyRecords.IsLive(candidate);

    // A queued pick walked under its line from the night it was stored: bought at the next open, stopped its typical days
    // under the price it paid, taking profit as its line says and sold on its time limit, its result in the risk it took
    // before costs; none while its walk is still open, and none for a line buying at a level or selling at the first band,
    // which a queued pick is stored without.
    public static double? PickResult(IdeaLine line, double typicalMove, IReadOnlyList<(double Open, double Close)> fromTheNight)
    {
        if (line.Entry != PlanPoints.NextOpen || IdeaGrammar.SellsByPlace(line.Shape) || fromTheNight.Count < 2 || !(typicalMove > 0))
        {
            return null;
        }

        var closes = fromTheNight.Select(bar => bar.Close).ToArray();
        var opens = fromTheNight.Select(bar => bar.Open).ToArray();
        var fill = opens[1];
        var stop = fill - (line.StopDays * typicalMove);
        var sale = new PlanSale(null, null, []);

        if (line.Multiple is { } multiple)
        {
            sale = TakeProfit.Shaped(sale, fill, stop, _ => null, multiple, TakeProfitPlacing.Risk, line.Shape == IdeaGrammar.Half);
        }

        return PlanPoints.Walk(closes, opens, 1, fill, stop, sale, line.Sessions) is { } outcome ? (outcome.Sold - fill) / (fill - stop) : null;
    }

    // A survivor's record carried across its registration: the picks it was walked to while it queued and the trades its
    // variant closed after, one record, its closed count and their mean per $1 risked, each closed result weighing alike.
    public static (int Closed, double? PerDollar) Record(IReadOnlyList<double?> queued, int registeredClosed, double? registeredPerDollar)
    {
        var walked = queued.OfType<double>().ToArray();
        var after = registeredPerDollar is not null ? registeredClosed : 0;
        var closed = walked.Length + after;

        return (closed, closed == 0 ? null : (walked.Sum() + (after * (registeredPerDollar ?? 0))) / closed);
    }
}
