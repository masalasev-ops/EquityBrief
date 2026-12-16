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
// the change altered a trade, with the trades its walk bought and how many of them the revision before would not have.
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

// Each live rule's revisions, read from the register and the changes in its code as the rule page reads them, each with its
// line from the committed reasons list or none, its trades as the account holds them, and whether its change altered a trade:
// a revision whose settings changed its plan alone is walked with the plan before it over the same nights, through the plan
// test's walker unchanged, and the two lists of trades compared stock by stock and night by night.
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

    public const string FirstSettings = "Its first settings";
    public const string FirstWords = "Its first revision";
    public const string CodeWords = "A change in code, which by its own entry changes what the rule's trades do";
    public const string NotWalkedOnItsList = "Not walked: the change is in which stocks the rule lists, and the walk reads the stocks the rule lists at its settings today";
    public const string NotWalkedAsABook = "Not walked: a book is not walked again under an earlier revision's settings";
    public const string NotWalkedOnItsIndex = "Not walked: no walk of its plan reads its index";

    // The plan keys a registration states, a change in which alone the walk compares.
    const string PlanKey = "plan_";

    // What changed going into a revision, as a code change's sentence reads.
    public static string CodeChanged(string sentence) => "A change in how it trades: " + sentence;

    // Whether the change altered a trade, in words, from the two walks' counts.
    public static string SameWords(int before, int walked) =>
        FormattableString.Invariant($"No: revision {before} would have bought the same {walked} {(walked == 1 ? "trade" : "trades")} on the same days");

    public static string DiffersWords(int before, int walked, int differing, int missed) =>
        FormattableString.Invariant($"Yes: {differing} of its {walked} {(walked == 1 ? "trade is one" : "trades are ones")} revision {before} would not have bought")
        + (missed > 0 ? FormattableString.Invariant($", and revision {before} would have bought {missed} it did not") : string.Empty);

    // The revision lines of every live rule of an index, in the order its accounts stand and each rule's revisions in order.
    public static async Task<IReadOnlyList<VerdictRevision>> OfAsync(
        string databaseFile,
        string index,
        string name,
        bool large,
        PaperWorked worked,
        (PlanPointTest.Walker Walker, DateOnly Through, IReadOnlyList<DateOnly> Calendar)? walk,
        AccountSettings? settings,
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

        foreach (var view in worked.Views.Where(view => view.Standing == PaperAccountView.Live))
        {
            if (worked.Sources.FirstOrDefault(source => source.Key == view.Key) is not { Revisions.Count: > 0 } source)
            {
                continue;
            }

            var lineage = Lineage(worked.Read.Register, view.Family, large, name);
            var revisions = PaperBooks.RevisionsOf(lineage);
            var counted = Counts(source, view, settings, worked.Sessions, night, worked.Close);
            var altered = new Dictionary<int, Alteration>();

            foreach (var drawn in source.Revisions.Skip(1))
            {
                var now = revisions.FirstOrDefault(one => one.Number == drawn.Number);
                var before = revisions.FirstOrDefault(one => one.Number == drawn.Number - 1);

                if (now?.Code is not null)
                {
                    continue;
                }

                altered[drawn.Number] = Unwalked(source.Book, before, now, walk is not null && PlanPoints.Families.Contains(view.Family))
                    ?? Compared(before!.Number, await BoughtAsync(databaseFile, index, view.Family, rows, lineage, before, now!, drawn, walk!.Value.Walker, night, cancellation));
            }

            lines.AddRange(Lines(index, view.Family, lineage.Count > 0 ? lineage[0].Evaluator : null, source.Revisions, revisions, RevisionReasons.All, counted, altered));
        }

        return lines;
    }

    // Whether a change altered a trade, with the trades the revision's walk bought and how many of them the revision before
    // would not have.
    public sealed record Alteration(string Altered, int? Walked, int? Differing, string Words);

    // A rule's revision lines from the revisions its page draws, the revisions its registrations make, the reasons list, each
    // revision's trades by its name and, for each settings change, whether it altered a trade: the first reads as its first,
    // a change in code as one, and a change with no line in the list as no reason recorded.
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
            var reason = evaluator is null ? null : reasons.FirstOrDefault(line => line.Evaluator == evaluator && line.From == one.From);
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

    // Whether a walked change altered a trade, from each setup over the revision's nights bought under the plan before it and
    // under its own: the same where each was bought under both or neither, otherwise how many of its own the plan before would
    // not have bought and how many the plan before would have bought it did not.
    public static Alteration Compared(int before, IReadOnlyList<(bool Before, bool Now)> bought)
    {
        var walked = bought.Count(one => one.Now);
        var differing = bought.Count(one => one.Now && !one.Before);
        var missed = bought.Count(one => one.Before && !one.Now);

        return differing == 0 && missed == 0
            ? new Alteration(Same, walked, 0, SameWords(before, walked))
            : new Alteration(Differs, walked, differing, DiffersWords(before, walked, differing, missed));
    }

    // The rule's live registrations of its family on its index, as the rule page reads them.
    static IReadOnlyList<CandidateRow> Lineage(IReadOnlyList<CandidateRow> register, string family, bool large, string name) =>
        [.. RuleRegister.Registrations(family, large, name, register).Where(row => FamilyRecords.IsLive(row.Candidate))];

    // Each revision's trades as the rule page counts them, by the revision's name: those its own account bought, how many of
    // them closed and how many of those are compared, and their mean result per $1 risked and less their benchmark, the second
    // over the compared alone. The running revision's are the live account's own walk's; an earlier one's those it listed that
    // its own account bought.
    public static IReadOnlyDictionary<string, (int Trades, ComparedCount Closed, double? Result, double? Edge)> Counts(
        PaperAccountSource source,
        PaperAccountView view,
        AccountSettings? settings,
        IReadOnlyList<DateOnly> sessions,
        DateOnly night,
        Func<string, DateOnly, decimal?> close)
    {
        decimal? Close(string ticker, DateOnly session) => close(ticker, session);

        var own = PaperBooks.TakenOf(PaperBooks.EarlierWalks(source, settings, sessions, night, Close));

        string? NotBought(PaperTrade trade) =>
            own.GetValueOrDefault((trade.Ticker, trade.ListedOn)) is { } taken ? taken.Skipped : source.NotTaken.GetValueOrDefault((trade.Ticker, trade.ListedOn));

        var earlier = (source.Earlier ?? []).Select(one => (one.Trade, one.Result, one.Version))
            .Concat(source.Same.Select(one => (one.Trade, one.Result, Version: PaperBooks.VersionAt(source.Revisions, one.Trade.ListedOn))))
            .Where(one => NotBought(one.Trade) is null)
            // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
            .Where(one => own.GetValueOrDefault((one.Trade.Ticker, one.Trade.ListedOn)) is not { LeftOut: true })
            .ToArray();
        var running = view.Walk is { } walk
            ? walk.Trades.Where(one => one.Skipped is null && !one.LeftOut).Select(one => (one.Trade, source.Trades.FirstOrDefault(held => held.Trade == one.Trade).Result)).ToArray()
            : [.. source.Trades.Where(one => source.Takes(one.Trade)).Select(one => (one.Trade, one.Result))];
        var counted = new Dictionary<string, (int, ComparedCount, double?, double?)>(StringComparer.Ordinal);

        foreach (var drawn in source.Revisions)
        {
            (PaperTrade Trade, double? Result)[] trades = drawn.Running
                ? running
                : [.. earlier.Where(one => one.Version == drawn.Name).Select(one => (one.Trade, one.Result))];
            var ended = trades.Where(one => one.Trade.Ended is { } end && end <= night).ToArray();
            double[] risks = [.. ended.Where(one => one.Trade.Stop is not null && one.Result is not null).Select(one => one.Result!.Value)];
            double[] edges = [.. ended.Where(one => one.Trade.Edge is not null).Select(one => one.Trade.Edge!.Value)];

            counted[drawn.Name] = (trades.Length, ComparedCount.Of([.. ended.Select(one => (one.Trade.Edge, one.Trade.Uncompared))]), risks.Length > 0 ? risks.Average() : null, edges.Length > 0 ? edges.Average() : null);
        }

        return counted;
    }

    // Each setup of the revision's nights walked under the plan the revision before stated and under its own, through the plan
    // test's walker unchanged: whether each bought it.
    static async Task<(bool Before, bool Now)[]> BoughtAsync(
        string databaseFile,
        string index,
        string family,
        IReadOnlyList<RegisterRow> rows,
        IReadOnlyList<CandidateRow> lineage,
        RuleRevision before,
        RuleRevision now,
        RevisionView drawn,
        PlanPointTest.Walker walker,
        DateOnly night,
        CancellationToken cancellation)
    {
        var planBefore = PlanOf(rows, lineage, before.FirstId, index, family);
        var planNow = PlanOf(rows, lineage, now.FirstId, index, family);
        var setups = (await VerdictWalks.SetupsAsync(databaseFile, index, family, cancellation))
            .Where(setup => setup.Session >= drawn.From && setup.Session <= (drawn.Until ?? night))
            .ToArray();
        var bought = new (bool Before, bool Now)[setups.Length];

        Parallel.For(0, setups.Length, new ParallelOptions { CancellationToken = cancellation }, at =>
        {
            var worked = walker.WorkedUnder(setups[at], [planBefore, planNow]);

            bought[at] = (worked.Count > 0 && worked[0].Pick is { Filled: true }, worked.Count > 1 && worked[1].Pick is { Filled: true });
        });

        return bought;
    }

    // The plan a revision's first registration states for its family, read as the test of the buy and sell points reads it at the
    // instant that registration stood, or the plan the test reads where it states none.
    static PlanCombination PlanOf(IReadOnlyList<RegisterRow> rows, IReadOnlyList<CandidateRow> lineage, long first, string index, string family) =>
        lineage.FirstOrDefault(row => row.Id == first) is { } row
            ? PlanPointTest.LivePlans(rows, row.RegisteredAt, index).GetValueOrDefault(family) ?? VerdictWalks.Traded
            : VerdictWalks.Traded;
}
