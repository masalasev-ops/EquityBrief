using EquityBrief.Core.EntryCheck;

namespace EquityBrief.Web.Marks;

// A name split for the first time, as the night's reader kept it.
public sealed record SplitNameRow(string Name, string Spaced, string Ticker, string Source);

public sealed partial class MarkRenderer
{
    // The Entry check region of a stock a family lists: every reading as a plain sentence, and the state a dashed outline saying
    // it is not set. The read-only copy draws the sentences and leaves out the outline, which speaks of the test. A pick's wait
    // plan is drawn open as a way in not traded, its stop named as its own.
    // see: The entry check reads a member's bars every night into a table of its own, and no rule reads it
    // see: A pick's page heads its rule's plan as traded and draws every other way in open beneath it, headed as not traded
    public string EntryCheck(EntryReading? reading, decimal? buy, decimal? stop, string? family, IReadOnlyList<EquityBrief.Core.Cards.FlagBand>? bands = null) =>
        EntryCheck(reading, buy, stop, family, bands, trades: true);

    // The same of a stock whose card is drawn, every line that names a stop reading the one plan that card draws: the price it buys
    // at, its own stop and the strategy it is of. A card no order was placed for names none.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    public string EntryCheck(EntryReading? reading, DecisionCardView card, IReadOnlyList<EquityBrief.Core.Cards.FlagBand>? bands = null) =>
        EntryCheck(reading, card.Buys, card.Stop, card.PlanFamily, bands, trades: !card.Unplaced);

    string EntryCheck(EntryReading? reading, decimal? buy, decimal? stop, string? family, IReadOnlyList<EquityBrief.Core.Cards.FlagBand>? bands, bool trades)
    {
        if (reading is null)
        {
            return string.Empty;
        }

        var rule = family is null ? null : (EquityBrief.Core.Families.SetupFamilies.Named(family)?.Label ?? family).ToLowerInvariant();

        string Line(string key, string? said) =>
            said is null ? string.Empty : $"<p class=\"entry-line\" data-entry=\"{key}\">{Escaped(said)}</p>";

        return $"<section class=\"entry-check\" id=\"entry-check\" data-ticker=\"{Escaped(reading.Ticker)}\"><h3>Entry check</h3>" +
            Line("stretch", EntryWords.Stretch(reading)) +
            Line("hot-run", EntryWords.HotRun(reading)) +
            Line("gap", EntryWords.Gap(reading, buy, stop, rule)) +
            Line("highest", EntryWords.Highest(reading)) +
            Line("older", EntryWords.Older(reading)) +
            (reading.ReleaseOn is null ? $"<p class=\"entry-state\" data-entry=\"one-off\">{Escaped(EntryWords.NoReleaseStored)}</p>" : Line("one-off", EntryWords.OneOff(reading))) +
            (rule is not null && reading is { WaitLow: not null, WaitHigh: not null } && EntryWords.Wait(reading) is { } wait
                ? $"<p class=\"entry-line\" data-entry=\"wait\" data-traded=\"false\">{Escaped(wait)}</p>" + $"<p class=\"another-stops\">{Escaped(EquityBrief.Core.Cards.PlanWords.OwnStops(reading.WaitStop is { } own ? [own] : [], stop, trades ? rule : null))}</p>" + WaitFlags(reading, bands)
                : Line("wait", EntryWords.Wait(reading))) +
            (Copying ? string.Empty : $"<p class=\"entry-state\">{Escaped(EntryWords.StateNotSet)}</p>") +
            "</section>";
    }

    // The wait plan's flags: bought at the middle of its zone, its stop and its first exit.
    // see: A plan's arithmetic is flagged beside it as information and changes nothing the plan does
    static string WaitFlags(EntryReading reading, IReadOnlyList<EquityBrief.Core.Cards.FlagBand>? bands) =>
        reading is { WaitLow: { } low, WaitHigh: { } high, WaitStop: { } stop }
            ? FlagsOf(EquityBrief.Core.Cards.PlanFlags.Of((low + high) / 2, stop, reading.WaitExit, bands ?? [], "its first exit"))
            : string.Empty;

    // The names a page split for the first time on this night, none where none was; the source a filing's segment or an insider's title.
    // see: A name split for the first time is listed on the run page the night it first appears
    public static string SplitNames(IReadOnlyList<SplitNameRow> names) =>
        names.Count == 0
            ? string.Empty
            : $"<section class=\"split-names\" data-names=\"{names.Count.ToString(Invariant)}\"><h3>Names split for the first time tonight</h3><ul>" +
                string.Concat(names.Select(name => $"<li data-name=\"{Escaped(name.Name)}\">{Escaped(name.Name)} reads \"{Escaped(name.Spaced)}\": {Escaped(name.Ticker)}, {(name.Source == "insider" ? "an insider's title" : "a segment in its filing")}</li>")) +
                "</ul></section>";

    // A figure dated before the newest report says so.
    // see: A figure fetched before the newest report says so with its fetch date, and a company's value names the day its shares were filed
    public static string SetBeforeWords(DateOnly report) => FormattableString.Invariant($"Set before the {report:d MMM} report");

    // Whether a figure fetched on a day was fetched before the newest report, the words saying so where it was.
    public static string? SetBeforeOf(DateOnly? fetched, DateOnly? report) =>
        fetched is { } day && report is { } newest && day < newest ? SetBeforeWords(newest) : null;

    public static string SetBefore(DateOnly? set, DateOnly? report) =>
        set is { } day && report is { } newest && day < newest ? $"<p class=\"set-before\" data-report=\"{DayOf(newest)}\">{Escaped(SetBeforeWords(newest))}</p>" : string.Empty;

    public static string FetchedBefore(DateOnly? fetched, DateOnly? report) =>
        fetched is { } day && report is { } newest && day < newest
            ? $"<p class=\"fetched-before\" data-fetched-on=\"{DayOf(day)}\">The provider's figures here were fetched on {DayOf(day)}, before the {DayOf(newest)} report.</p>"
            : string.Empty;

    // The card's one line under the buy: the flags that apply, or that none does, and the link to the stock's own page.
    public static string EntryCheckLine(EntryReading? reading, string ticker) =>
        reading is null
            ? string.Empty
            : EntryLine(EntryWords.Flags(reading).Count, EntryWords.CardLine(reading), ticker);

    // An idea's line on Home, in Home's plain words.
    // see: Home's line of an idea's entry check says each flag in plain words, and dates a day as d Mon yyyy
    public static string HomeEntryCheckLine(EntryReading? reading, string ticker) =>
        reading is null
            ? string.Empty
            : EntryLine(EntryWords.HomeFlags(reading).Count, EntryWords.HomeLine(reading), ticker);

    static string EntryLine(int flags, string line, string ticker) =>
        $"<p class=\"entry-card-line\" data-entry-flags=\"{flags.ToString(Invariant)}\">{Escaped(line)} <a href=\"{ChartRoute}{Uri.EscapeDataString(ticker)}?{App.SinglePageApp.TabKey}={App.SinglePageApp.ValueTab}\">{Escaped(EntryWords.See)}</a></p>";
}
