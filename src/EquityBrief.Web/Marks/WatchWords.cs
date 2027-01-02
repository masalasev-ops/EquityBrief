using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Filter;
using static System.FormattableString;

namespace EquityBrief.Web.Marks;

// The watch list in the operator's words: each check a stock misses under the strategy it is closest to, what the price checks found of
// it in sentences with its own figures, how near it is to a price where it turned before, and what a plan could make. Code writes each
// from what the night stored, and a check this table does not know is said as the night stored it, in the reader's words.
// see: The watch list says in whole sentences what each stock still misses and how near it is to a price where it turned before
public static partial class WatchWords
{
    public const string NoAnswer = "No answer is stored for this night.";

    public const string NoPlan = "No plan tonight";

    // The mark of a cell that says what one stock's own night found of it, which several stocks' rows may say alike.
    public const string OfStock = "data-of-stock";

    // Every check a stock misses under a strategy, one each: the checks it failed, in their order, each with what it found of the stock,
    // and then what leaves the stock out whatever it passes.
    public static IReadOnlyList<WatchMiss> Misses(string family, IEnumerable<Gate> checks, IEnumerable<string> leftOut) =>
    [
        .. checks.Where(check => !check.Passed).Select(check => new WatchMiss(
            Capital((family == SwingGates.Pullback ? TrendOrStrengthAlone(check) : null) ?? ReaderWords.MissedBy(family, check.Name, check.Reason) ?? ReaderWords.Plain(check.Reason)),
            family == SwingGates.Pullback ? Stopped(check) : Capital(ReaderWords.Plain(check.Reason)))),
        .. leftOut.Select(why => new WatchMiss(Capital(LeftOut(why)))),
    ];

    // Bounce reads the trend and the strength in one check, so a stock that misses one of the two alone is said to miss that one. None
    // where it misses both, where the night could not read one of them, or where the check reads neither.
    static string? TrendOrStrengthAlone(Gate check) =>
        check.Values.GetValueOrDefault("trend state") is { } state && Figure(check, "strength") is { } strength && Figure(check, "floor") is { } floor
            ? (state == SwingGates.Uptrend, strength >= floor) switch
            {
                (false, true) => "not in an uptrend",
                (true, false) => "not strong enough",
                _ => null,
            }
            : null;

    // "It misses 3 checks."
    public static string Missed(int checks) =>
        checks == 0 ? "It passed every check tonight." : Invariant($"It misses {checks} {(checks == 1 ? "check" : "checks")}.");

    // What the price checks say of a stock on a night: that it passed them, what leaves it out though it did, or the first it failed.
    public static string PriceChecks(bool passed, int? place, IReadOnlyList<Gate> checks, IReadOnlyList<string> leftOut) =>
        passed ? "It passed every check" + (place is { } at ? Invariant($", and is number {at} of the night's picks.") : ".")
        : checks.FirstOrDefault(check => !check.Passed) is { } stopped ? Stopped(stopped)
        : leftOut.Count > 0 ? "It passed every check and is left out: " + string.Join(", and ", leftOut.Select(LeftOut)) + "."
        : NoAnswer;

    // A trend state in the word the watch list draws it by.
    public static string Trend(string? state) => state switch
    {
        "uptrend" => "Moving up",
        "downtrend" => "Moving down",
        "range" => "Moving sideways",
        null => "Not stored",
        _ => "Could not be read",
    };

    // How near the close is to the nearest price below where it bounced before and the nearest above where it turned down before.
    public static string Distance(double? toSupport, double? toResistance)
    {
        if (toSupport is null && toResistance is null)
        {
            return "No price where it turned before is on record near it.";
        }

        static string Side(double? days, string from, string none) =>
            days is not { } far ? none : Math.Round(far, 1) == 0 ? "at the nearest price " + from : Invariant($"{Moves(far)} {(from == Bounced ? "above" : "below")} the nearest price {from}");

        return Capital(Side(toSupport, Bounced, "no price below it where it bounced before")) + ", and " + Side(toResistance, TurnedDown, "no price above it where it turned down before") + ".";
    }

    public static string Reward(decimal? ratio) =>
        ratio is { } made and > 0 ? Invariant($"Could make ${made:0.00} for every $1 at risk") : NoPlan;

    // The trading days to the next results, those due on the night's own day said so.
    public static string ResultsIn(int sessions) =>
        sessions <= 0 ? "due that day" : Invariant($"{sessions} trading {(sessions == 1 ? "day" : "days")}");

    const string Bounced = "where it bounced before";

    const string TurnedDown = "where it turned down before";

    // What leaves a stock out though it passes every check, as the night stored it.
    static string LeftOut(string why) => why switch
    {
        SwingGates.EarningsExclusion => "its next results are due too soon",
        SwingGates.SuspectExclusion => "one of its stored prices looks wrong",
        SwingGates.GapExclusion => "a day's price is missing",
        _ => ReaderWords.Plain(why),
    };

    // The check a stock stopped at, in sentences with its own figures.
    static string Stopped(Gate check) => check.Name switch
    {
        SwingGates.Market => Market(check),
        SwingGates.Trend => TrendAndStrength(check),
        SwingGates.Setup => Dip(check),
        SwingGates.Trigger => TurnedUp(check),
        SwingGates.Trade => Plan(check),
        _ => Fallback(check),
    };

    static string Fallback(Gate check) =>
        Capital(ReaderWords.Missed(SwingGates.Pullback, check.Name) ?? ReaderWords.Plain(check.Reason)) + ".";

    static string Market(Gate check) =>
        Figure(check, "breadth") is { } share && Figure(check, "floor") is { } floor
            ? Invariant($"The market check is closed: {FloorShare.Whole(share, [floor])} of S&P 500 stocks are above their average price of the last 200 days, and it needs {FloorShare.Whole(floor, [])}.")
            : "The market check could not be read tonight, so it is closed.";

    static string TrendAndStrength(Gate check)
    {
        var state = check.Values.GetValueOrDefault("trend state");

        if (state is null or "none" || Figure(check, "strength") is not { } strength || Figure(check, "floor") is not { } floor)
        {
            return state is null or "none" ? "No trend is stored for it tonight." : "It has too little price history to compare with the index's other stocks.";
        }

        var up = state == SwingGates.Uptrend;
        var strong = strength >= floor;
        var moving = state switch { "range" => "It is moving sideways, not up.", "downtrend" => "It is moving down, not up.", _ => "Which way it is moving could not be read." };
        var against = Invariant($"stronger than {FloorShare.Whole(strength, [floor])} of the index's stocks, and it needs {FloorShare.Whole(floor, [])}.");

        return up ? "It is moving up, but it is not strong enough: " + against
            : strong ? moving + " It is strong enough: " + against
            : moving + " It is not strong enough either: " + against;
    }

    // The dip's three parts, each missed one a sentence: how far it fell from its high, whether trading slowed on the way, and whether it
    // stands at a price where it bounced before.
    static string Dip(Gate check)
    {
        var said = new List<string>();
        var atItsHigh = check.Reason.Contains(Core.Families.RuleWording.SwingGates.HighOnTheNight, StringComparison.Ordinal);

        if (!atItsHigh && DepthMissed().Match(check.Reason) is { Success: true } depth)
        {
            double Of(string part) => double.Parse(depth.Groups[part].Value, CultureInfo.InvariantCulture);

            said.Add(Of("depth") < Of("low")
                ? Invariant($"It has fallen only {Moves(Of("depth"), Of("low"))} from its high, and it needs at least {Of("low"):0.##}.")
                : Invariant($"It has fallen {Moves(Of("depth"), Of("high"))} from its high, and more than {Of("high"):0.##} is too far."));
        }

        if (atItsHigh)
        {
            said.Add("It reached its high tonight, so it has not dipped yet.");
        }
        else if (VolumeMissed().Match(check.Reason) is { Success: true } volume)
        {
            said.Add(Invariant($"Trading did not slow down enough on the way down: {volume.Groups["volume"].Value} times its usual amount, and it needs less than {volume.Groups["ceiling"].Value}."));
        }

        if (check.Reason.Contains(Core.Families.RuleWording.SwingGates.InsideNoBand, StringComparison.Ordinal))
        {
            said.Add("It is not at a price where it bounced before.");
        }

        return said.Count > 0 ? string.Join(" ", said) : "Whether it has dipped could not be read tonight.";
    }

    static string TurnedUp(Gate check)
    {
        var days = check.Values.GetValueOrDefault("arrival window") is { } window && int.TryParse(window, NumberStyles.Integer, CultureInfo.InvariantCulture, out var held) ? held : 1;

        // A reason opening on "no" names what was not stored to read it against.
        return check.Values.GetValueOrDefault("event tonight") switch
        {
            _ when check.Reason.StartsWith("no ", StringComparison.Ordinal) => "Whether it has just turned back up could not be read tonight.",
            "yes" => days == 1 ? "It turned back up before tonight, so it is too late to buy." : Invariant($"It turned back up {days} or more trading days ago, so it is too late to buy."),
            _ => days == 1 ? "It has not turned back up: it closed no higher than the day before's highest price." : Invariant($"It has not turned back up in the last {days} trading days."),
        };
    }

    // The plan's two parts: what it could make for every $1 at risk, and how far under the price its stop would sit.
    static string Plan(Gate check)
    {
        if (RewardRead().Match(check.Reason) is not { Success: true } read)
        {
            return check.Reason == Core.Families.RuleWording.SwingGates.NoSetupBand ? "It is not at a price where it bounced before, so there is nowhere to put its stop."
                : check.Reason is Core.Families.RuleWording.SwingGates.NoBandClearAbove or Core.Families.RuleWording.SwingGates.NoBandAbove ? "No price where it turned down before is far enough above it to sell at."
                : "No plan could be worked out for it tonight.";
        }

        double Of(string part) => double.Parse(read.Groups[part].Value, CultureInfo.InvariantCulture);
        var said = new List<string>();

        if (read.Groups["reward"].Value == "below")
        {
            // Cut to the cent rather than rounded, so one a hair under what it needs never reads as it.
            said.Add(Invariant($"It could make only ${Math.Floor(Of("ratio") * 100) / 100:0.00} for every $1 at risk, and it needs ${Of("floor"):0.00}."));
        }

        if (read.Groups["stop"].Value == "outside")
        {
            said.Add(Of("moves") < Of("low")
                ? Invariant($"Its stop would sit only {Moves(Of("moves"), Of("low"))} below its price, and it needs at least {Of("low"):0.##}.")
                : Invariant($"Its stop would sit {Moves(Of("moves"), Of("high"))} below its price, and more than {Of("high"):0.##} is too far."));
        }

        return string.Join(" ", said);
    }

    static double? Figure(Gate check, string key) =>
        check.Values.GetValueOrDefault(key) is { } held && double.TryParse(held, NumberStyles.Float, CultureInfo.InvariantCulture, out var figure) ? figure : null;

    // A distance in a normal day's move of the stock, to a tenth: a part of one, one, or several; to a hundredth where a tenth would
    // read as the bound it is held against.
    static string Moves(double days, double? bound = null)
    {
        var told = Math.Round(days, 1, MidpointRounding.AwayFromZero);

        if (told == bound)
        {
            told = Math.Round(days, 2, MidpointRounding.AwayFromZero);
        }

        return told < 1 ? Invariant($"{told:0.##} of a normal day's move")
            : told == 1 ? "1 normal day's move"
            : Invariant($"{told:0.##} normal days' moves");
    }

    static string Capital(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    [GeneratedRegex(@"depth (?<depth>-?[\d.]+) outside (?<low>[\d.]+) to (?<high>[\d.]+) typical moves")]
    private static partial Regex DepthMissed();

    [GeneratedRegex(@"dry-up (?<volume>[\d.]+) not below (?<ceiling>[\d.]*\d)")]
    private static partial Regex VolumeMissed();

    [GeneratedRegex(@"^reward to risk (?<ratio>-?[\d.]+) (?<reward>at or above|below) (?<floor>[\d.]+); the stop (?<moves>-?[\d.]+) typical moves below the entry, (?<stop>inside|outside) (?<low>[\d.]+) to (?<high>[\d.]+)$")]
    private static partial Regex RewardRead();
}
