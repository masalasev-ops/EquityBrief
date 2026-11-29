using System.Globalization;
using EquityBrief.Core.History;

namespace EquityBrief.Worker.History;

// From the operator's answer of 2026-11-29 the differences of 1% or more off a stock's own prices the check still finds, which
// only a source could settle, settled asking none: each stock-session marked unreliable with its reading named and listed, one
// a mark already skips left as it stands. Without the word it lists them and writes nothing.
// see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
public sealed partial class SecondSourceFill
{
    public const string Unasked = "marked: no source asked, on the operator's answer of 2026-11-29";

    public async Task<IReadOnlyList<Settled>> MarkUnaskedAsync(IReadOnlyList<SessionDifference> differences, bool word, TextWriter output, CancellationToken cancellation = default)
    {
        var runId = RunId(SettleStage);
        var startedAt = Instant(clock.UtcNow);
        MarkedSessions standing;

        await using (var connection = await OpenAsync(cancellation))
        {
            standing = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);
        }

        SessionDifference[] priced = [.. differences.Where(one => CheckSettling.Group(one) == CheckSettling.Priced).OrderBy(one => one.Index, StringComparer.Ordinal).ThenBy(one => one.Ticker, StringComparer.Ordinal).ThenBy(one => one.Session)];
        SessionDifference[] unmarked = [.. priced.Where(one => !standing.Skips(one.Ticker, one.Session))];

        foreach (var one in priced)
        {
            output.WriteLine(FormattableString.Invariant($"{SettleStage}: {Named(one.Index)}, {one.Ticker} {one.Session:yyyy-MM-dd}, {one.Reading}: the table's {Figure(one.Table)}, the other side's {Figure(one.Other)}{(standing.Skips(one.Ticker, one.Session) ? ", a mark already skips it" : string.Empty)}"));
        }

        output.WriteLine(FormattableString.Invariant($"{SettleStage}: {priced.Length} difference(s) off their own prices on {priced.Select(one => (one.Ticker, one.Session)).Distinct().Count()} stock-session(s), {unmarked.Select(one => (one.Ticker, one.Session)).Distinct().Count()} to mark unreliable; no source asked"));

        if (!word)
        {
            output.WriteLine($"{SettleStage}: nothing written; give '--word' to mark them");

            return [];
        }

        Settled[] settled = [.. unmarked.Select(one => new Settled("difference", one.Index, one.Ticker, one.Session, one.Reading, CheckSettling.Priced, Unasked, null, 1))];

        await WriteSettledAsync(runId, differences, settled, [], [.. unmarked.Select(one => (one.Ticker, one.Session, one.Session, one.Reading, MarkedSessions.Unreliable, "a difference of 1% or more off its own prices no source was asked to settle"))], [], cancellation);
        await LogSettleAsync(runId, startedAt, settled, cancellation);
        output.WriteLine(FormattableString.Invariant($"{SettleStage}: {settled.Length} marked unreliable"));

        return settled;
    }

    static string Figure(double? value) => value is { } held ? held.ToString("0.######", CultureInfo.InvariantCulture) : "none";
}
