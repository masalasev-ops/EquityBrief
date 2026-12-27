using System.Globalization;
using System.Text;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.App;

// One survivor as the page draws it: its number, its words and line, the night it passed, its newest state and why, the name
// it registered under, the results of the picks it was walked to while it queued, the session it registered on, the nights
// it has been walked, and the results of the trades its variant made after it registered.
public sealed record SurvivorRow(
    long Id,
    string Words,
    string Line,
    DateOnly Passed,
    string State,
    string? Candidate,
    string Why,
    IReadOnlyList<double?> Queued,
    DateOnly? RegisteredOn,
    int Nights)
{
    public int RegisteredClosed { get; init; }

    public double? RegisteredPerDollar { get; init; }

    // What the reviewer stored for its picks while it queued: the picks reviewed, those holding a figure, and the mean of
    // what history expected of those per $1 risked.
    public int Reviewed { get; init; }

    public int Figured { get; init; }

    public double? Expected { get; init; }

    // Each night a passed book idea has run on paper, oldest first, and the members leading it on the newest; none for a rule's.
    public IReadOnlyList<(DateOnly Session, double Worth, double Benchmark)>? BookDays { get; init; }

    public IReadOnlyList<string> Leaders { get; init; } = [];

    // The strategy whose page lists it: a ranked group of stocks registers on the Quality step, every other idea on its own setup.
    public string Family { get; init; } = string.Empty;

    public string Strategy => BookDays is not null ? EquityBrief.Core.Families.QualityRule.Name : Family;

    // The run whose test it passed.
    public string? Ran { get; init; }
}

// The survivors on the Improvement loop page for the index it reads: those running in the background as their setup's
// variants, those waiting for a slot with why, in the order they passed, and those retired, to make room or from the queue on
// the operator's word, each with its one record carried across its registration and why.
// see: A survivor that has to queue is walked each night as a record drawn among no buys and carries it when a slot opens
// see: A queued survivor is retired by hand on the operator's word with why, its picks kept and no night walking it again
public sealed partial class SinglePageApp
{
    public const string SurvivorsLede = "From the night it passes, a survivor is walked every night by itself, as a variant of its setup's running revision where it has a slot, like a paper account no one trades. No survivor sets the buys on Home or Plans.";

    // What a survivor is beside the notebook's count of passes, which holds passes that never run by themselves; not said while the
    // notebook counts no old test.
    public const string SurvivorsCounted = "The notebook on Every idea tested counts every pass, among them the tests of the buy and sell points and the monthly run's changes, which you decide on and which do not run here.";

    public const string QueueLine = "A setup runs at most nine rules. Where it is full, the variant with the lowest result per $1 risked over the same nights makes room, never the running revision and never one that has run under 63 nights. Where none can go yet, or where its setup cannot yet run a part of its line, the survivor waits here. It is still walked every night from the night it passed, its picks stored and shown among no buys, and it keeps that record when it gets its slot. The one that passed first goes first. A ranked group of stocks that passed runs on an account of its own here, its stocks bought and sold on paper alone, and is judged in points a month against the same money spread equally over the index's stocks.";

    // A strategy's own page lists its own ideas alone, and says in one line where it has none; This month lists every one.
    // see: Each strategy's page lists its own ideas that passed, and the plan they all share is said once above them
    public string SurvivorsRegion(UniverseChoice chosen, IReadOnlyList<SurvivorRow> survivors, string? strategy = null)
    {
        if (strategy is not null)
        {
            survivors = [.. survivors.Where(one => one.Strategy == strategy)];

            if (survivors.Count == 0)
            {
                return Cards.Computed("Survivors and the queue", $"<p class=\"empty\" data-survivors=\"none\" data-strategy=\"{Escaped(strategy)}\" data-summary>No idea for {Escaped(EquityBrief.Web.Marks.MarkRenderer.FamilyName(strategy))} has passed the tester on the {Escaped(chosen.Name)} yet, so none runs by itself.</p>", title: "Ideas that passed, running by themselves", lede: Escaped(SurvivorsLede), region: "loop-survivors");
            }
        }

        if (survivors.Count == 0)
        {
            return Cards.Computed("Survivors and the queue", $"<p class=\"empty\" data-survivors=\"none\" data-summary>No idea from the researcher, the searches over the long history or your own has passed the tester on the {Escaped(chosen.Name)} yet, so none runs by itself.{(OldResults.Waits(chosen.Code) ? string.Empty : " " + Escaped(SurvivorsCounted))}</p>", title: "Ideas that passed, running by themselves", lede: Escaped(SurvivorsLede), region: "loop-survivors");
        }

        var running = survivors.Where(one => one.State == Survivors.Registered).ToArray();
        var waiting = survivors.Where(one => one.State == Survivors.Queued).ToArray();
        var retired = survivors.Where(one => one.State == Survivors.Retired).ToArray();
        var html = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"<p data-summary data-survivors=\"count\">On the {Escaped(chosen.Name)}: {running.Length} running in the background, {waiting.Length} waiting for a slot, {retired.Length} retired.</p>"));

        // Where the test an idea passed is left out as old, the day it passed stands as the day it went on paper, which is all it
        // still says, and so do the heading over the days and the card's own.
        bool Counts(SurvivorRow one) => OldResults.Counts(one.Ran, chosen.Code, one.Strategy, OldResults.ReadByAnIdea(one.Family));

        var passes = survivors.All(Counts);
        var since = passes ? "Passed" : "On paper since";

        string Passed(SurvivorRow one) => Counts(one)
            ? $"<span{Marks.PastResult.Of(chosen.Code, one.Strategy, one.Ran).Attributes}>{PassedOn(one.Passed)}</span>"
            : PassedOn(one.Passed);

        string Expected(SurvivorRow one) =>
            one.Reviewed == 0 ? OldResults.NoneByHandOr(ExpectedWords(0, 0, null), chosen.Code) : ExpectedWords(one.Reviewed, one.Figured, one.Expected);

        // The plan every rule idea listed shares is said once above them, and each row keeps what is its own.
        string?[] plans = [.. survivors.Where(one => one.BookDays is null).Select(one => PlanOf(IdeaWords.Plain(one.Words)))];
        var shared = plans.Length > 1 && plans.All(plan => plan is not null && plan == plans[0]) ? plans[0] : null;

        string Own(SurvivorRow one) => shared is null || one.BookDays is not null ? IdeaWords.Plain(one.Words) : WithoutPlan(IdeaWords.Plain(one.Words));

        if (shared is not null)
        {
            html.Append($"<p class=\"lm-p\" data-survivors-share>{Escaped(SharedPlanOpening)} {Escaped(shared)}</p>");
        }

        html.Append("<p class=\"lm-h\">Running in the background</p>");
        html.Append(running.Length == 0 ? "<p class=\"empty\">None yet.</p>" : Table(["Variant", since, "Nights walked", $"Closed trades, of the {PromotionRule.Trades} a case needs", "Per $1 risked"], running.Select(one =>
        {
            var (closed, made) = Survivors.Record(one.Queued, one.RegisteredClosed, one.RegisteredPerDollar);

            return (one.State, new[] { $"{Escaped(one.Candidate ?? string.Empty)}<span class=\"lm-small\" data-plain>{Escaped(Own(one))}</span>{IdeaWords.AsTested(LineCode(one.Line))}", Passed(one), Number(one.Nights), string.Create(CultureInfo.InvariantCulture, $"{closed} of {PromotionRule.Trades}"), Made(made) });
        })));

        html.Append("<p class=\"lm-h\">Waiting for a slot</p>");
        html.Append($"<p class=\"lm-p\">{Escaped(QueueLine)}</p>");
        html.Append(waiting.Length == 0 ? "<p class=\"empty\">None waiting.</p>" : Table(["#", "Survivor", since, "Nights walked", "Its record so far", ExpectedHeading, "Why it waits"], waiting.Select((one, at) =>
        {
            var (closed, made) = Survivors.Record(one.Queued, 0, null);

            // see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
            if (one.BookDays is { } days)
            {
                return (one.State, new[] { Number(at + 1), $"{Escaped(IdeaWords.Plain(one.Words))}{IdeaWords.AsTested(LineCode(one.Line))}", Passed(one), Number(days.Count), $"{Escaped(BookRecordWords(days))}{(one.Leaders.Count == 0 ? string.Empty : $"<span class=\"lm-small\" data-book-leaders=\"{one.Leaders.Count}\">Leading it now: {Escaped(string.Join(", ", one.Leaders))}</span>")}", "judged by its months alone", Escaped(one.Why) });
            }

            return (one.State, new[] { Number(at + 1), $"{Escaped(Own(one))}{IdeaWords.AsTested(LineCode(one.Line))}", Passed(one), Number(one.Nights), RecordWords(closed, made), Escaped(Expected(one)), Escaped(one.Why) });
        })));
        html.Append($"<p class=\"lm-p\" data-survivor-expected>{Escaped(ExpectedNote)}</p>");

        if (OldResults.WaitsByHand(chosen.Code) && waiting.Any(one => one.BookDays is null && one.Reviewed == 0))
        {
            html.Append($"<p class=\"lm-p\" data-none-yet>{Escaped(OldResults.ByHandAlone)}</p>");
        }

        html.Append("<p class=\"lm-h\">Retired</p>");
        html.Append(retired.Length == 0 ? "<p class=\"empty\">None retired.</p>" : Table(["Survivor", since, "Its record", "Why"], retired.Select(one =>
        {
            var (closed, made) = Survivors.Record(one.Queued, one.RegisteredClosed, one.RegisteredPerDollar);

            return (one.State, new[] { $"{Escaped(one.Candidate ?? Own(one))}{(one.Candidate is null ? string.Empty : $"<span class=\"lm-small\" data-plain>{Escaped(Own(one))}</span>")}{IdeaWords.AsTested(LineCode(one.Line))}", Passed(one), RecordWords(closed, made), Escaped(one.Why) });
        })));

        return Cards.Computed("Survivors and the queue", html.ToString(), title: passes ? "Ideas that passed, running by themselves" : "Ideas running on paper by themselves", lede: Escaped(SurvivorsLede), region: "loop-survivors");
    }

    public const string SharedPlanOpening = "Every idea listed here is bought and sold the same way:";

    // An idea's words are what it reads, then its plan as a sentence of its own.
    static string? PlanOf(string words) => words.IndexOf(". ", StringComparison.Ordinal) is var at and >= 0 ? words[(at + 2)..] : null;

    static string WithoutPlan(string words) => words.IndexOf(". ", StringComparison.Ordinal) is var at and >= 0 ? words[..(at + 1)] : words;

    public const string ExpectedHeading = "What history expected";

    public const string ExpectedNote = "What history expected is, for each pick it was walked to, what the past setups its own line keeps that are most like that pick made under its own plan, averaged over its picks. It is those setups' record, not these stocks' chance.";

    // What history expected of a queued survivor's picks: none reviewed yet, too few past cases like any of them, or the mean
    // of the figures per $1 risked over the picks holding one.
    // see: A queued survivor's picks are matched among the setups its own line keeps, walked under its own plan
    public static string ExpectedWords(int reviewed, int figured, double? expected) =>
        reviewed == 0 ? "no pick reviewed yet"
        : figured == 0 || expected is not { } mean ? "too few past cases like its picks to count"
        : string.Create(CultureInfo.InvariantCulture, $"{Made(mean)} per $1, over {figured} of its {reviewed} {(reviewed == 1 ? "pick" : "picks")}");

    public static string RecordWords(int closed, double? made) =>
        closed == 0 ? "none closed" : string.Create(CultureInfo.InvariantCulture, $"{closed} closed, {Made(made)} per $1");

    // An idea's line as the grammar writes it, a book idea's marked as worded since it opens on the grammar's own word.
    static string LineCode(string line) =>
        line.StartsWith(BookGrammar.Family + " ", StringComparison.Ordinal)
            ? $"<code class=\"idea-line\" {EquityBrief.Web.Marks.ReaderText.AsWorded}>{Escaped(IdeaWords.NamesPlain(line))}</code>"
            : $"<code class=\"idea-line\">{Escaped(EquityBrief.Web.Marks.ReaderText.Words(IdeaWords.NamesPlain(line)))}</code>";

    // A book's record on paper: its mean points a month over the whole months since the one it began in, or before one has
    // ended what it and the index's members held equally have made since its first night.
    public static string BookRecordWords(IReadOnlyList<(DateOnly Session, double Worth, double Benchmark)> days)
    {
        if (days.Count == 0)
        {
            return "no night yet";
        }

        var months = BookWalk.MonthsOf(days).Where(month => (month.Ended.Year, month.Ended.Month) != (days[0].Session.Year, days[0].Session.Month)).ToArray();

        return months.Length == 0
            ? string.Create(CultureInfo.InvariantCulture, $"no whole month yet: {(days[^1].Worth - 1) * 100:+0.0;-0.0;0.0}% against the index's {(days[^1].Benchmark - 1) * 100:+0.0;-0.0;0.0}%")
            : string.Create(CultureInfo.InvariantCulture, $"{months.Average(month => month.Points):+0.00;-0.00;0.00} points a month over {months.Length} whole {(months.Length == 1 ? "month" : "months")}");
    }

    static string Made(double? made) => made is { } value ? Core.SignedFigure.Of(value, Core.SignedFigure.Cents) : "none closed";

    static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    static string PassedOn(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    static string Table(IReadOnlyList<string> headings, IEnumerable<(string State, string[] Cells)> rows)
    {
        var html = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"lm-table survivors-table\"" + Marks.RepeatedRows.Records(Marks.RepeatedRows.Survivors) + "><thead><tr>");

        html.Append(string.Concat(headings.Select(heading => $"<th>{Escaped(heading)}</th>")));
        html.Append("</tr></thead><tbody>");

        foreach (var (state, cells) in rows)
        {
            html.Append($"<tr data-survivor=\"{Escaped(state)}\">");
            html.Append(string.Concat(cells.Select((cell, at) => $"<td data-h=\"{Escaped(headings[at])}\">{cell}</td>")));
            html.Append("</tr>");
        }

        return html.Append("</tbody></table></div>").ToString();
    }
}
