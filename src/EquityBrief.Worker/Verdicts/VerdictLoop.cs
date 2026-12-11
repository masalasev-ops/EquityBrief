using EquityBrief.Core.Candidates;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Verdicts;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Verdicts;

// The changes a monthly run passed that run on paper as a variant on an index: each variant whose registered parameters hold
// a passed change, walked over the per-rule test's test years as the per-rule test walks it, and today's rule of its family
// beside it over the same years, each as one account with its beta, its same-sector line and its Sharpe ratio and worst fall.
// see: Each change the monthly run passed is walked as the per-rule test walks its variant, beside today's rule over the same test years
public static class VerdictLoop
{
    public const string Prefix = VerdictChangeKeys.Prefix;

    public const string TodaySuffix = VerdictChangeKeys.TodaySuffix;

    public const string NoToday = "no live or provisional rule of its family stands on the index";

    public const string BookChange = "a book's change: the per-rule test walks it a month at a time and keeps no holding of it to walk as an account";

    // A passed change running as a variant, the variant as the per-rule test walked it and its registration, and today's rule
    // of its family with its own, none where none stands.
    public sealed record Change(LoopPass Pass, RuleUnderTest Variant, RegisterRow Row, RuleUnderTest? Today, RegisterRow? TodayRow);

    // The key a change's line is stored under, and today's rule's beside it.
    public static string Key(LoopPass pass) => VerdictChangeKeys.Of(pass.Family, pass.Run, pass.Proposal);

    public static string TodayKey(LoopPass pass) => VerdictChangeKeys.TodayOf(pass.Family, pass.Run, pass.Proposal);

    public static bool IsChange(string family) => family.StartsWith(Prefix, StringComparison.Ordinal);

    public static bool IsToday(string family) => IsChange(family) && family.EndsWith(TodaySuffix, StringComparison.Ordinal);

    // Each variant the per-rule test walked whose registration holds a change the monthly run passed on its family, as the
    // paper accounts name it, with the first rule of its family that is not a variant; a change two variants hold, the first.
    public static IReadOnlyList<Change> Changes(IReadOnlyList<RuleUnderTest> walked, IReadOnlyList<RegisterRow> standing, IReadOnlyList<LoopPass> passes)
    {
        var changes = new List<Change>();

        foreach (var variant in walked.Where(rule => rule.Standing == RuleTests.Variant))
        {
            if (standing.LastOrDefault(row => row.Candidate == variant.Rule && row.Event == "registered") is not { } row
                || LoopPass.Of(variant.Family, row.Parameters, passes) is not { } pass
                || changes.Any(one => Key(one.Pass) == Key(pass)))
            {
                continue;
            }

            var today = walked.FirstOrDefault(rule => rule.Family == variant.Family && rule.Standing != RuleTests.Variant);

            changes.Add(new Change(pass, variant, row, today, today is null ? null : standing.FirstOrDefault(one => one.Candidate == today.Rule)));
        }

        return changes;
    }

    // A change's half and today's rule's over the per-rule test's test years, each from the year its verdict is judged from.
    public static (VerdictHalf Change, VerdictHalf Today) Halves(LoopRead read, Change change, IReadOnlyDictionary<string, LoopChange> approved, DateOnly? newest)
    {
        VerdictHalf Of(RuleUnderTest rule, RegisterRow row) =>
            rule.Book ? VerdictHalf.Unwalked(VerdictHalf.Recent, BookChange) : VerdictWalks.StandingHalf(read, rule, row, approved, RuleTests.CutoffOf(rule, newest)?.Year);

        return (
            Of(change.Variant, change.Row),
            change.Today is { } today && change.TodayRow is { } todayRow ? Of(today, todayRow) : VerdictHalf.Unwalked(VerdictHalf.Recent, NoToday));
    }

    // The local model's cutoff the newest reading version whose history read is complete states, which the per-rule test
    // judges a rule reading a release reading from; none before one is.
    public static async Task<DateOnly?> NewestCutoffAsync(string databaseFile, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);

        return await ReleaseReadings.CompleteVersionsAsync(connection, null, cancellation) is [var newest, ..]
            ? await ReleaseReadings.CutoffAsync(connection, newest, cancellation)
            : null;
    }

    // A change's line heading in words.
    public static string Words(string family)
    {
        var today = IsToday(family);
        var parts = (today ? family[Prefix.Length..^TodaySuffix.Length] : family[Prefix.Length..]).Split(' ');

        return parts.Length < 3
            ? family
            : today
                ? $"today's {parts[0]} rule, beside the change {parts[2]} of {parts[1]}"
                : $"the {parts[0]} change {parts[2]} of {parts[1]}, as it runs on paper";
    }
}
