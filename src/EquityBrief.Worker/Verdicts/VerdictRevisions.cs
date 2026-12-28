using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Verdicts;

// One revision of a live rule on its index as the sums store it: its number and the sessions it ran, what changed going into
// it, why and where that came from, what the next revision changed, its trades, those closed with how many are compared and
// why the rest are not, the mean result of those closed per $1 risked and of those compared less their benchmark, and whether
// the change altered a trade, with how many of its trades were walked again and how many of those the revision before would not
// have bought on the same day.
public sealed record VerdictRevision(
    string Index,
    string Family,
    int Number,
    DateOnly From,
    DateOnly? Until,
    string Changed,
    string Why,
    string? WhyFrom,
    string? Next,
    int Trades,
    ComparedCount Closed,
    double? Result,
    double? Edge,
    string Altered,
    int? Walked,
    int? Differing,
    string AlteredWords);

// What a live rule's revisions are read from before any of their lines is worked: its account, its registrations and the
// revisions they make, each revision's own trades by its name, the picks it bought none of, and of both the past stocks the
// ledger holds that a changed plan is walked over.
public sealed record RevisionsRead(
    string Family,
    PaperAccountSource Source,
    IReadOnlyList<CandidateRow> Lineage,
    IReadOnlyList<RuleRevision> Revisions,
    IReadOnlyDictionary<string, (PaperTrade Trade, double? Result)[]> Trades,
    IReadOnlyList<PlannedTradeRow> Unbought,
    IReadOnlyDictionary<(string Ticker, DateOnly Listed), PlanPointTest.FlaggedSetup> Past);

// Each live rule's revisions, read from the register and the changes in its code as the rule page reads them, each with its
// line from the committed reasons list or none, its trades as the account holds them, and whether its change altered a trade:
// where its settings changed its plan alone, the trades counted beside it are each walked under the plan before it and under
// its own, through the plan test's walker unchanged, and with them each pick its own plan bought none of.
// see: A revision changed no trade where the revision before it lists the same trades over its sessions
// see: Only a change to a rule's plan alone is walked against the revision before it, and any other revision says it was not walked
// see: A revision's reason is a committed line citing the decision, entry or approval it came from
public static class VerdictRevisions
{
    public const string First = "first";
    public const string Code = "code";
    public const string Same = "same";
    public const string Differs = "differs";
    public const string NotWalked = "not walked";

    public const string FirstSettings = RevisionView.FirstSettings;
    public const string FirstWords = "Its first revision";
    public const string CodeWords = "A change in code, which by its own entry changes what the rule's trades do";
    public const string NotWalkedOnItsList = "Not walked: the change is in which stocks the rule lists, and the walk reads the stocks the rule lists at its settings today";
    public const string NotWalkedAsABook = "Not walked: a book is not walked again under an earlier revision's settings";
    public const string NotWalkedOnItsIndex = "Not walked: no walk of its plan reads its index";

    // The plan keys a registration states, a change in which alone the walk compares.
    const string PlanKey = "plan_";

    // What changed going into a revision, as a code change's sentence reads.
    public static string CodeChanged(string sentence) => "A change in how it trades: " + sentence;

    // Whether the change altered a trade, in words, from the counts of a revision's own trades and of the picks it bought none of.
    static string SameWords(int before, int trades) => trades switch
    {
        0 => FormattableString.Invariant($"it bought nothing, and revision {before} would have bought nothing either"),
        1 => FormattableString.Invariant($"revision {before} would have bought the same trade on the same day"),
        _ => FormattableString.Invariant($"revision {before} would have bought the same {trades} trades on the same days"),
    };

    static string DiffersWords(int before, int trades, int differing, int missed) => (trades, differing) switch
    {
        (0, _) => FormattableString.Invariant($"it bought nothing, and revision {before} would have bought {missed} {(missed == 1 ? "trade" : "trades")}"),
        (1, 0) => FormattableString.Invariant($"revision {before} would have bought its one trade on the same day, and {missed} it did not"),
        (_, 0) => FormattableString.Invariant($"revision {before} would have bought its {trades} trades on the same days, and {missed} it did not"),
        _ => FormattableString.Invariant($"{(trades == 1 ? "its one trade" : FormattableString.Invariant($"{differing} of its {trades} trades"))} {(differing == 1 ? "is one" : "are ones")} revision {before} would not have bought on the same day")
            + (missed > 0 ? FormattableString.Invariant($", and revision {before} would have bought {missed} it did not") : string.Empty),
    };

    static string NoneWalked(int count, string what) =>
        count == 1 ? $"its one {what} could not be walked again" : FormattableString.Invariant($"none of its {count} {what}s could be walked again");

    static string UnworkedWords(int trades, int picks) =>
        trades + picks == 0 ? string.Empty
        : "; " + string.Join(" and ", new[]
        {
            trades > 0 ? FormattableString.Invariant($"{trades} more of its trades") : null,
            picks > 0 ? FormattableString.Invariant($"{picks} {(picks == 1 ? "pick" : "picks")} it did not buy") : null,
        }.OfType<string>()) + " could not be walked again";

    // Every live rule's revisions of an index as read, by its family.
    public static async Task<IReadOnlyDictionary<string, RevisionsRead>> ReadAsync(
        string databaseFile,
        string index,
        string name,
        bool large,
        PaperWorked worked,
        AccountSettings? settings,
        DateOnly night,
        CancellationToken cancellation)
    {
        var held = new Dictionary<string, RevisionsRead>(StringComparer.Ordinal);

        foreach (var view in worked.Views.Where(view => view.Standing == PaperAccountView.Live))
        {
            if (worked.Sources.FirstOrDefault(source => source.Key == view.Key) is not { Revisions.Count: > 0 } source)
            {
                continue;
            }

            var lineage = Lineage(worked.Read.Register, view.Family, large, name);
            var walks = PaperBooks.EarlierWalks(source, settings, worked.Sessions, night, worked.Close);
            var read = new RevisionsRead(
                view.Family,
                source,
                lineage,
                PaperBooks.RevisionsOf(lineage),
                TradesOf(source, view, PaperBooks.TakenOf(walks)),
                Unbought([.. worked.Read.Planned.Where(row => row.Family == view.Family && row.Owner == InForce(lineage, row.Listed))], [.. walks.SelectMany(one => one.Walk.Trades), .. view.Walk?.Trades ?? []]),
                new Dictionary<(string Ticker, DateOnly Listed), PlanPointTest.FlaggedSetup>());

            held[view.Family] = read with
            {
                Past = await VerdictWalks.SetupsOfAsync(
                    databaseFile,
                    index,
                    view.Family,
                    Changes(read).Where(change => change.Unwalked is null).SelectMany(change => read.Trades[change.Drawn.Name].Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).Concat(UnboughtBy(read, change.Drawn).Select(row => (row.Ticker, row.Listed)))),
                    cancellation),
            };
        }

        return held;
    }

    // The revision lines of the rules given, each rule's revisions in order.
    public static async Task<IReadOnlyList<VerdictRevision>> OfAsync(
        string databaseFile,
        string index,
        IEnumerable<RevisionsRead> rules,
        (PlanPointTest.Walker Walker, DateOnly Through, IReadOnlyList<DateOnly> Calendar)? walk,
        DateOnly night,
        CancellationToken cancellation)
    {
        IReadOnlyList<RegisterRow> rows;

        await using (var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            rows = await PlanPointTest.RegisterRowsAsync(connection, null, cancellation);
        }

        var lines = new List<VerdictRevision>();

        foreach (var read in rules)
        {
            var altered = Changes(read).ToDictionary(
                change => change.Drawn.Number,
                change => change.Unwalked ?? Altered(read, change.Drawn, change.Before!, change.Now!, rows, index, walk!.Value, night, cancellation));

            lines.AddRange(Lines(index, read.Family, read.Lineage.Count > 0 ? read.Lineage[0].Evaluator : null, read.Source.Revisions, read.Revisions, RevisionReasons.All, Counts(read.Trades, night), altered));
        }

        return lines;
    }

    // Each change of settings after a rule's first revision, with the revisions either side of it and why it is not walked, none
    // where it is.
    static IEnumerable<(RevisionView Drawn, RuleRevision? Before, RuleRevision? Now, Alteration? Unwalked)> Changes(RevisionsRead read) =>
        read.Source.Revisions.Skip(1)
            .Select(drawn => (Drawn: drawn, Before: read.Revisions.FirstOrDefault(one => one.Number == drawn.Number - 1), Now: read.Revisions.FirstOrDefault(one => one.Number == drawn.Number)))
            .Where(change => change.Now?.Code is null)
            .Select(change => (change.Drawn, change.Before, change.Now, Unwalked(read.Source.Book, change.Before, change.Now, PlanPoints.Families.Contains(read.Family))));

    // Whether a change altered a trade, with how many of the revision's own trades were walked again and how many of those the
    // revision before it would not have bought on the same day.
    public sealed record Alteration(string Altered, int? Walked, int? Differing, string Words);

    // A rule's revision lines from the revisions its page draws, the revisions its registrations make, the reasons list, each
    // revision's trades by its name and, for each settings change, whether it altered a trade: the first reads as its first,
    // a change in code as one, one going back to an earlier one's settings as that, and any other change with no line in the list as
    // no reason recorded.
    public static IReadOnlyList<VerdictRevision> Lines(
        string index,
        string family,
        string? evaluator,
        IReadOnlyList<RevisionView> drawn,
        IReadOnlyList<RuleRevision> revisions,
        IReadOnlyList<RevisionReason> reasons,
        IReadOnlyDictionary<string, (int Trades, ComparedCount Closed, double? Result, double? Edge)> counted,
        IReadOnlyDictionary<int, Alteration> altered)
    {
        var lines = new List<VerdictRevision>();

        for (var at = 0; at < drawn.Count; at++)
        {
            var one = drawn[at];
            var revision = revisions.FirstOrDefault(each => each.Number == one.Number);
            var reason = evaluator is null ? null
                : revision is not null ? RevisionReasons.Of(evaluator, revision, revisions, reasons)
                : reasons.FirstOrDefault(line => line.Evaluator == evaluator && line.From == one.From);
            var (trades, closed, result, edge) = counted.TryGetValue(one.Name, out var held) ? held : (0, ComparedCount.Of([]), null, null);
            var changed = at == 0 ? FirstSettings : revision?.Code is { } code ? CodeChanged(code) : one.Changed ?? RevisionView.CodeOnly;
            var next = at + 1 < drawn.Count ? drawn[at + 1].Changed ?? revisions.FirstOrDefault(each => each.Number == drawn[at + 1].Number)?.Code : null;
            var alteration = at == 0
                ? new Alteration(First, null, null, FirstWords)
                : revision?.Code is not null
                    ? new Alteration(Code, null, null, CodeWords)
                    : altered.GetValueOrDefault(one.Number) ?? new Alteration(NotWalked, null, null, NotWalkedOnItsIndex);

            lines.Add(new VerdictRevision(
                index,
                family,
                one.Number,
                one.From,
                one.Until,
                changed,
                reason?.Why ?? RevisionReasons.NoReason,
                reason?.Source,
                next,
                trades,
                closed,
                result,
                edge,
                alteration.Altered,
                alteration.Walked,
                alteration.Differing,
                alteration.Words));
        }

        return lines;
    }

    // Why a settings change is not walked, or none where it is: a book is not, nor a change in anything but the plan, nor a
    // rule no walk of its plan reads.
    public static Alteration? Unwalked(bool book, RuleRevision? before, RuleRevision? now, bool walkable) =>
        book ? new Alteration(NotWalked, null, null, NotWalkedAsABook)
        : now is null || before is null || RuleRevisions.Changed(before.Settings, now.Settings).Any(key => !key.StartsWith(PlanKey, StringComparison.Ordinal))
            ? new Alteration(NotWalked, null, null, NotWalkedOnItsList)
        : !walkable ? new Alteration(NotWalked, null, null, NotWalkedOnItsIndex)
        : null;

    // Whether a walked change altered a trade, from the revision's own trades, each whether the plan before it bought it on the
    // same day, and the picks it bought none of, each whether the plan before bought it; none for one that could not be walked
    // again. A running revision's answer names the day it was counted to, since its trades go on after it.
    // see: Whether a change altered a trade is counted over the trades its revision's account bought and the picks its plan bought none of
    public static Alteration Compared(int before, IReadOnlyList<bool?> trades, IReadOnlyList<bool?> unbought, DateOnly? to = null)
    {
        var walked = trades.Count(one => one is not null);
        var differing = trades.Count(one => one is false);
        var missed = unbought.Count(one => one is true);

        if (trades.Count > 0 ? walked == 0 : unbought.Count > 0 && unbought.All(one => one is null))
        {
            return new Alteration(NotWalked, null, null, "Not walked: " + (trades.Count > 0 ? NoneWalked(trades.Count, "trade") : "it bought nothing, and " + NoneWalked(unbought.Count, "pick")));
        }

        var altered = differing > 0 || missed > 0;
        var opens = (altered ? "Yes" : "No") + (to is { } day ? ", to " + RevisionView.Day(day) : string.Empty) + ": ";

        return new Alteration(
            altered ? Differs : Same,
            walked,
            differing,
            opens + (altered ? DiffersWords(before, walked, differing, missed) : SameWords(before, walked)) + UnworkedWords(trades.Count - walked, unbought.Count(one => one is null)));
    }

    // The rule's live registrations of its family on its index, as the rule page reads them.
    static IReadOnlyList<CandidateRow> Lineage(IReadOnlyList<CandidateRow> register, string family, bool large, string name) =>
        [.. RuleRegister.Registrations(family, large, name, register).Where(row => FamilyRecords.IsLive(row.Candidate))];

    // Each revision's trades as the rule page counts them, by the revision's name: those its own account bought, how many of
    // them closed and how many of those are compared, and their mean result per $1 risked and less their benchmark, the second
    // over the compared alone.
    public static IReadOnlyDictionary<string, (int Trades, ComparedCount Closed, double? Result, double? Edge)> Counts(
        PaperAccountSource source,
        PaperAccountView view,
        AccountSettings? settings,
        IReadOnlyList<DateOnly> sessions,
        DateOnly night,
        Func<string, DateOnly, decimal?> close) =>
        Counts(TradesOf(source, view, PaperBooks.EarlierTaken(source, settings, sessions, night, close)), night);

    static IReadOnlyDictionary<string, (int Trades, ComparedCount Closed, double? Result, double? Edge)> Counts(IReadOnlyDictionary<string, (PaperTrade Trade, double? Result)[]> trades, DateOnly night) =>
        trades.ToDictionary(
            revision => revision.Key,
            revision =>
            {
                var ended = revision.Value.Where(one => one.Trade.Ended is { } end && end <= night).ToArray();
                double[] risks = [.. ended.Where(one => one.Trade.Stop is not null && one.Result is not null).Select(one => one.Result!.Value)];
                double[] edges = [.. ended.Where(one => one.Trade.Edge is not null).Select(one => one.Trade.Edge!.Value)];
                double? result = risks.Length > 0 ? risks.Average() : null;
                double? edge = edges.Length > 0 ? edges.Average() : null;

                return (revision.Value.Length, ComparedCount.Of([.. ended.Select(one => (one.Trade.Edge, one.Trade.Uncompared))]), result, edge);
            },
            StringComparer.Ordinal);

    // Each revision's own trades by its name. The running revision's are the live account's own walk's; an earlier one's those
    // it listed that its own account bought.
    static IReadOnlyDictionary<string, (PaperTrade Trade, double? Result)[]> TradesOf(
        PaperAccountSource source,
        PaperAccountView view,
        IReadOnlyDictionary<(string Ticker, DateOnly Listed), PaperTaken> own)
    {
        string? NotBought(PaperTrade trade) =>
            own.GetValueOrDefault((trade.Ticker, trade.ListedOn)) is { } taken ? taken.Skipped : source.NotTaken.GetValueOrDefault((trade.Ticker, trade.ListedOn));

        var earlier = (source.Earlier ?? []).Select(one => (one.Trade, one.Result, one.Version))
            .Concat(source.Same.Select(one => (one.Trade, one.Result, Version: PaperBooks.VersionAt(source.Revisions, one.Trade.ListedOn))))
            .Where(one => NotBought(one.Trade) is null)
            // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
            .Where(one => own.GetValueOrDefault((one.Trade.Ticker, one.Trade.ListedOn)) is not { LeftOut: true })
            .ToArray();
        (PaperTrade Trade, double? Result)[] running = view.Walk is { } walk
            ? [.. walk.Trades.Where(one => one.Skipped is null && !one.LeftOut).Select(one => (one.Trade, source.Trades.FirstOrDefault(held => held.Trade == one.Trade).Result))]
            : [.. source.Trades.Where(one => source.Takes(one.Trade)).Select(one => (one.Trade, one.Result))];

        return source.Revisions.ToDictionary(
            drawn => drawn.Name,
            drawn => drawn.Running ? running : [.. earlier.Where(one => one.Version == drawn.Name).Select(one => (one.Trade, one.Result))],
            StringComparer.Ordinal);
    }

    // The name the live rule in force on a night listed under, a rule a change replaced listing on beside it under its own.
    static string? InForce(IReadOnlyList<CandidateRow> lineage, DateOnly night) =>
        lineage.OrderBy(row => row.RegisteredAt).ThenBy(row => row.Id).LastOrDefault(row => FamilyRecords.FirstSession(row.RegisteredAt) <= night)?.Candidate;

    // The picks of a live rule its own plan bought none of, whichever revision listed them: an order no fill bought, and one its
    // account refused for where its plan sets the stop. Not a pick of a stock the account held that night or still waited on,
    // which it never ordered, nor one it had no cash or no size for, which no plan decides.
    // see: An account buys only what it ordered, so a pick of a stock it held or waited on that night is never bought by its walk
    static IReadOnlyList<PlannedTradeRow> Unbought(IReadOnlyList<PlannedTradeRow> listed, IReadOnlyList<PaperTaken> taken)
    {
        PaperTrade[] bought = [.. taken.Where(one => one.Skipped is null).Select(one => one.Trade)];
        var refused = taken.Where(one => one.Skipped is OrderGates.TooClose or OrderGates.OpenedUnder or OrderGates.BoughtTooClose).Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).ToHashSet();
        var picks = new List<PlannedTradeRow>();

        static bool Waited(PlannedTradeRow order, DateOnly night) =>
            !order.Order.PlacesNoPrice()
            && !(order.Listed >= OrderGates.TooCloseFrom && PlannedTrades.Price(order) is { } price && OrderGates.StopTooClose(price, OrderChanges.StopFromTheBuy(order, price), order.Order.TypicalDay))
            && OrderChanges.DecidedOn(order) > night;

        foreach (var row in listed.Where(row => row.Fill is null || refused.Contains((row.Ticker, row.Listed))).OrderBy(row => row.Listed).ThenBy(row => row.Place))
        {
            if (!bought.Any(trade => trade.Ticker == row.Ticker && trade.ListedOn <= row.Listed && !(trade.Ended <= row.Listed))
                && !picks.Any(order => order.Ticker == row.Ticker && (order.Listed == row.Listed || Waited(order, row.Listed))))
            {
                picks.Add(row);
            }
        }

        return picks;
    }

    static IEnumerable<PlannedTradeRow> UnboughtBy(RevisionsRead read, RevisionView drawn) =>
        read.Unbought.Where(row => PaperBooks.VersionAt(read.Source.Revisions, row.Listed) == drawn.Name);

    // Whether a changed plan altered a trade, each of the revision's own trades and each pick it bought none of walked from the
    // past stock the ledger holds of it under the plan the revision before stated and under its own. A trade is the same where the
    // plan before bought it on the day its account did, or on the day its own plan's walk buys it; one neither walk buys says
    // nothing. A pick is one the plan before would have bought where it buys on a day its own does not, before the revision was
    // replaced and its orders with it.
    static Alteration Altered(
        RevisionsRead read,
        RevisionView drawn,
        RuleRevision before,
        RuleRevision now,
        IReadOnlyList<RegisterRow> rows,
        string index,
        (PlanPointTest.Walker Walker, DateOnly Through, IReadOnlyList<DateOnly> Calendar) walk,
        DateOnly night,
        CancellationToken cancellation)
    {
        PaperTrade[] trades = [.. read.Trades[drawn.Name].Select(one => one.Trade)];
        PlannedTradeRow[] unbought = [.. UnboughtBy(read, drawn)];
        var days = VerdictWalks.BoughtOn(
            walk,
            [.. trades.Select(trade => (trade.Ticker, trade.ListedOn)).Concat(unbought.Select(row => (row.Ticker, row.Listed))).Select(read.Past.GetValueOrDefault)],
            [PlanOf(rows, read.Lineage, before.FirstId, index, read.Family), PlanOf(rows, read.Lineage, now.FirstId, index, read.Family)],
            cancellation);

        bool? SameDay(PaperTrade trade, IReadOnlyList<DateOnly?>? day) =>
            day is not [var was, var its] || (was is null && its is null) ? null : was is not null && (was == its || was == trade.Bought);

        bool? BoughtBefore(PlannedTradeRow row, IReadOnlyList<DateOnly?>? day) =>
            day is not [var was, var its] ? null
            : was is { } on && on != its && !(PlanOrderWords.IsReplaced(row.Why) && on >= PlannedTrades.EndedUnfilledOn(row.Listed, row.Order, row.Why, row.WhyOn));

        return Compared(
            before.Number,
            [.. trades.Select((trade, at) => SameDay(trade, days[at]))],
            [.. unbought.Select((row, at) => BoughtBefore(row, days[trades.Length + at]))],
            drawn.Running ? night : null);
    }

    // The plan a revision's first registration states for its family, read as the test of the buy and sell points reads it at the
    // instant that registration stood, or the plan the test reads where it states none.
    static PlanCombination PlanOf(IReadOnlyList<RegisterRow> rows, IReadOnlyList<CandidateRow> lineage, long first, string index, string family) =>
        lineage.FirstOrDefault(row => row.Id == first) is { } row
            ? PlanPointTest.LivePlans(rows, row.RegisteredAt, index).GetValueOrDefault(family) ?? VerdictWalks.Traded
            : VerdictWalks.Traded;
}
