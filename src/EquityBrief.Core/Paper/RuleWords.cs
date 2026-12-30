using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// What an index's families ran on, read off the settings its night stored: the floors and the gate every rule of the
// index shares, the cost its trades pay, the market check's floor, each family's own settings, from 15.5 the families
// whose registered live rule the night read their list by, and from 20.11 the instant the night read the register as
// of, none for a night stored before it.
// see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own
// see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read
public sealed record IndexRuleSettings(
    decimal LowestPrice,
    decimal DollarVolumeFloor,
    int DollarVolumeSessions,
    int? ProfitQuarters,
    string? Costs,
    double MarketFloor,
    string Pullback,
    int PullbackCap,
    IReadOnlyDictionary<string, string> Breakout,
    IReadOnlyDictionary<string, string> Drift,
    IReadOnlyDictionary<string, string> Heavyweights,
    IReadOnlyList<string>? ReadByLiveRule = null,
    string? Fundamentals = null,
    IReadOnlyDictionary<string, string>? Approved = null,
    string? FundamentalsSetting = null,
    DateTimeOffset? RegisterAt = null)
{
    // The settings as the night stored them, each family's dials read off its key.
    public static IndexRuleSettings Read(string stored)
    {
        using var document = JsonDocument.Parse(stored);
        var root = document.RootElement;
        var floors = root.GetProperty("floors");
        var pullback = root.GetProperty("pullback");

        static IReadOnlyDictionary<string, string> Dials(JsonElement root, string name) =>
            root.TryGetProperty(name, out var key) && key.ValueKind == JsonValueKind.String
                ? key.GetString()!.Split('|').Select(dial => dial.Split('=', 2)).Where(parts => parts.Length == 2).ToDictionary(parts => parts[0], parts => parts[1], StringComparer.Ordinal)
                : new Dictionary<string, string>(StringComparer.Ordinal);

        DateTimeOffset? registerAt = root.TryGetProperty("registerAt", out var instant) && instant.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParseExact(instant.GetString(), "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var read)
                ? read
                : null;

        return new IndexRuleSettings(
            floors.GetProperty("price").GetDecimal(),
            floors.GetProperty("dollarVolume") is { ValueKind: JsonValueKind.Number } dollars ? dollars.GetDecimal() : 0m,
            floors.GetProperty("sessions").GetInt32(),
            root.TryGetProperty("profitGate", out var gate) && gate.ValueKind == JsonValueKind.Object ? gate.GetProperty("quarters").GetInt32() : null,
            root.TryGetProperty("costs", out var costs) && costs.ValueKind == JsonValueKind.String ? costs.GetString() : null,
            root.GetProperty("marketFloor").GetDouble(),
            pullback.GetProperty("setting").GetString() ?? string.Empty,
            pullback.GetProperty("cap").GetInt32(),
            Dials(root, "breakout"),
            Dials(root, "drift"),
            Dials(root, "heavyweights"),
            root.TryGetProperty("live", out var live) && live.ValueKind == JsonValueKind.Array
                ? [.. live.EnumerateArray().Select(rule => rule.TryGetProperty("family", out var family) ? family.GetString() ?? string.Empty : string.Empty)]
                : [],
            root.TryGetProperty("fundamentals", out var fundamentals) && fundamentals.ValueKind == JsonValueKind.Object && fundamentals.TryGetProperty("words", out var words)
                ? words.GetString()
                : null,
            root.TryGetProperty("approved", out var approved) && approved.ValueKind == JsonValueKind.Object
                ? approved.EnumerateObject().Where(change => change.Value.ValueKind == JsonValueKind.String).ToDictionary(change => change.Name, change => change.Value.GetString()!, StringComparer.Ordinal)
                : null,
            root.TryGetProperty("fundamentals", out var business) && business.ValueKind == JsonValueKind.Object && business.TryGetProperty("setting", out var held)
                ? held.GetString()
                : null,
            registerAt);
    }
}

// Each card's rule in words, written by code from the settings its index's rule holds and never by hand, so a setting
// changed changes the words: the S&P 500's from the settings its live rules run at, and the S&P 400's and 600's from
// the settings their night stored, with each way they differ from the S&P 500's.
// see: Every page reads one index at a time chosen under Universe, and every figure names its index
public static class RuleWords
{
    // The line the drift's card carries on the S&P 400 and 600: what others published against it, and no result of an
    // older test of the tool's own.
    // see: The 400's and 600's earnings drift lists from the first night with the evidence against it on its card
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    public const string DriftEvidence = "Published evidence finds this drift gone outside microcaps (Martineau 2022).";

    static string Number(double value) =>
        double.IsPositiveInfinity(value) ? "off" : value.ToString("0.##", CultureInfo.InvariantCulture);

    static string Dial(IReadOnlyDictionary<string, string> dials, string name) =>
        dials.TryGetValue(name, out var value) ? value : "not stored";

    static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    // ---- the S&P 500's ----

    // The pullback at the settings of the swing filter version its night ran under. A rule running a plan states it in place of its
    // setup's own stop and target, whose reading is then the room it asks of a stock.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public static string Pullback(FilterSettings settings, PlanCombination? plan = null) =>
        Invariant($"A stock stronger than {settings.StrengthFloor * 100:0}% of the members, in an uptrend, falls {Number(settings.DepthLow)} to {Number(settings.DepthHigh)} typical moves into a support band")
        + (double.IsPositiveInfinity(settings.DryUpCeiling) ? string.Empty : Invariant($" on volume under {Number(settings.DryUpCeiling)} times its average"))
        + Invariant($" and turns back up within {settings.ArrivalSessions} sessions, with no report due in the next {settings.EarningsWindowSessions}. ")
        + (plan is null
            ? Invariant($"Stop {Number(settings.StopLow)} to {Number(settings.StopHigh)} typical moves below, target at the next band above and at least {Number(settings.RewardToRiskFloor)} times the risk.")
            : Invariant($"The next price band above is at least {Number(settings.RewardToRiskFloor)} times the risk away, read from a stop {Number(settings.StopLow)} to {Number(settings.StopHigh)} typical moves below. ")
                + RuleSentences.ItsPlan(plan, Invariant($"{Number(settings.StopLow)} to {Number(settings.StopHigh)} typical moves below"), "the next price band above"));

    public static string Breakout(BreakoutSettings settings, PlanCombination? plan = null) =>
        Breakout(settings.HighSessions.ToString(CultureInfo.InvariantCulture), Number(settings.VolumeMultiple), Number(settings.RangeCeiling), Number(settings.StopMoves), plan);

    public static string Drift(DriftSettings settings, PlanCombination? plan = null) =>
        Drift(settings.WindowSessions.ToString(CultureInfo.InvariantCulture), Number(settings.ReactionMoves), Number(settings.VolumeMultiple), Number(settings.TargetRiskMultiple), plan);

    // A night is given where the words are of its own rule, which before the range bought at the next open.
    public static string Heavyweights(HeavyweightSettings settings, DateOnly? night = null) =>
        Heavyweights(
            settings.Largest == HeavyweightRule.EveryCompany ? "every" : settings.Largest.ToString(CultureInfo.InvariantCulture),
            settings.LookBack.ToString(CultureInfo.InvariantCulture),
            settings.Leaders.ToString(CultureInfo.InvariantCulture),
            settings.FundReturn ? "the sector fund's" : "their sector's members' mean",
            settings.HighBeta ? "their beta against the index at least one" : null,
            settings.Weekly ? "week" : "month",
            settings.SoldOnLeading && settings.SoldUnderAverage ? "both" : settings.SoldUnderAverage ? "break" : "drop",
            "of the index",
            night);

    // ---- the S&P 400's and 600's ----

    // What every rule of the index shares and the S&P 500's rules do not: the floors, the profit check, the index's own
    // ranking, the rule's own market check, and the cost its trades pay. Each rule reads a check of its own: the
    // provisional swing rule's, as the fundamentals-first family's, the index's own breadth at the floor its night stored,
    // closing its own list alone, and the sector heavyweights' book none.
    // see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose
    public static string Differs(IndexRuleSettings settings, string index, bool book = false) =>
        Invariant($"Unlike the S&P 500's rules, a stock is read only at ${settings.LowestPrice:0.##} or more and trading at least ${settings.DollarVolumeFloor:#,0} a day over {settings.DollarVolumeSessions} sessions")
        + (settings.ProfitQuarters is { } quarters ? Invariant($", and only where its net income over its last {quarters} quarters sums above zero") : string.Empty)
        + Invariant($"; it is ranked among the {index}'s own members, and ")
        + (book ? "its book reads no market check" : Invariant($"its list closes while the {index}'s own breadth is under {settings.MarketFloor * 100:0}%"))
        + (settings.Costs is { } costs ? $"; each trade's result is read after {costs}, half paid at each end." : ".");

    public static string Pullback(IndexRuleSettings settings, string index) =>
        Invariant($"A stock dips into a support band and turns back up, on the sweep's base setting: {settings.Pullback}; held at most {settings.PullbackCap} sessions. ")
        + Differs(settings, index) + Approved(settings, SetupFamilies.Pullback);

    public static string Breakout(IndexRuleSettings settings, string index) =>
        Breakout(Dial(settings.Breakout, "high"), Dial(settings.Breakout, "volume"), Dial(settings.Breakout, "ceiling"), Dial(settings.Breakout, "stop"))
        + " " + Differs(settings, index) + Approved(settings, BreakoutRule.Name);

    public static string Drift(IndexRuleSettings settings, string index) =>
        Drift(Dial(settings.Drift, "window"), Dial(settings.Drift, "reaction"), Dial(settings.Drift, "volume"), Dial(settings.Drift, "target"))
        + " " + Differs(settings, index) + Approved(settings, DriftRule.Name);

    // The change an approval set on the family, where the night read it at one.
    // see: An approved change is applied by the night's own build on the index it was approved on alone
    public static string Approved(IndexRuleSettings settings, string family) =>
        settings.Approved is { } approved && approved.TryGetValue(family, out var words) ? $" It stands at a change approved on the Improvement loop: {words}." : string.Empty;

    // The fundamentals-first family on any index, in the words its night's settings state, its business read from the
    // facts the company filed before the night as first filed; on the S&P 400 and 600 with the floors their rules read.
    // see: The fundamentals-first family buys an improving business in an uptrend at the pullback's buy point
    public static string Fundamentals(IndexRuleSettings settings, string index) =>
        Invariant($"A company with {settings.Fundamentals ?? FundamentalsRule.Provisional.Words}, its four newest quarters and its newest quarter profitable, closing above its 200-day average with the 50-day above it, bought at a pullback's buy point on the sweep's base setting and held at most {settings.PullbackCap} sessions; its business read from the facts it filed before the night as first filed. ")
        + (index == "S&P 500" ? "Read on the S&P 500 by the S&P 400's and 600's step, apart from its own families." : Differs(settings, index));

    // The index's sector heavyweights, naming the design and the sector comparison its index reads.
    public static string Heavyweights(IndexRuleSettings settings, string index, string fund, DateOnly? night = null)
    {
        var dials = settings.Heavyweights;
        var members = Dial(dials, "sector") == "members";

        return Heavyweights(
                Dial(dials, "size"),
                Dial(dials, "look-back"),
                Dial(dials, "leaders"),
                members ? $"their sector's members' mean in the {index}" : "the sector fund's",
                Dial(dials, "beta") == "off" ? null : $"their beta against {fund} at least one",
                Dial(dials, "rebalance"),
                Dial(dials, "exit"),
                $"of the {index}",
                night)
            + (members ? $" Design (a): a sector's return is its members' mean within the {index}, since no sector fund is read at the index's level. " : $" Design (a), a sector's return its fund's. ")
            + Differs(settings, index, book: true);
    }

    // ---- the words both share ----

    static string Breakout(string high, string volume, string ceiling, string stop, PlanCombination? plan = null) =>
        $"A stock closes above its highest price of the {high} sessions before on {Number(volume)} times its average volume"
        + (ceiling is "off" or "not stored" ? string.Empty : Invariant($", after its daily ranges narrowed to at most {Number(ceiling)} of those over the {BreakoutRule.RangeSessions} sessions before them"))
        + (plan is null
            ? $". Stop {Number(stop)} typical moves below, raised as the price climbs and never lowered; no target."
            : ". " + RuleSentences.ItsPlan(plan, $"{Number(stop)} typical moves below", "its stop, raised as the price climbs and never lowered"));

    static string Drift(string window, string reaction, string volume, string target, PlanCombination? plan = null) =>
        $"A company beats its estimate and the stock closes up at least {Number(reaction)} typical moves on {Number(volume)} times its usual volume. "
        + (plan is null
            ? $"Bought within {window} sessions while it holds above that day's low. Stop at that day's low, target {RuleWording.DriftTarget(Number(target))}."
            : $"Picked within {window} sessions while it holds above that day's low. " + RuleSentences.ItsPlan(plan, "that day's low", RuleWording.DriftTarget(Number(target))));

    static string Heavyweights(string size, string lookBack, string leaders, string comparison, string? beta, string period, string exit, string within, DateOnly? night) =>
        $"On each {period}'s first session, or the first after it whose stored year holds the closes its readings need, among each sector's {(size == "every" ? "companies" : size + " largest companies")} {within} by value, the {leaders} whose {lookBack}-session returns beat {comparison} by the most, where they beat it at all, their close above their 50-day average and that above their 200-day"
        + (beta is null ? string.Empty : ", " + beta)
        + ", bought " + (night is { } read ? BookRanges.HowItBuys(HeavyweightRule.Name, read) : BookRanges.InRangeShort) + ". "
        + exit switch
        {
            "break" => "Sold at a close under its 200-day average.",
            "both" => $"Sold at the close of a later {period}'s rebalance where it no longer leads, or at a close under its 200-day average.",
            _ => $"Held while it leads: sold at the close of a later {period}'s rebalance where the rule would no longer buy it.",
        };

    static string Number(string stored) =>
        double.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? Number(value) : stored;
}
