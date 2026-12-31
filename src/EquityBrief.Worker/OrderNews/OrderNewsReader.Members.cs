using EquityBrief.Core.Configuration;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// What one read of the members' company reports came to: its run, how many members it was to read, how many it read whole, those
// that could not be read and those with no number at the SEC, those whose companies are being bought out, how many no longer stood as
// kept, the reports it kept, and what stopped it short or none.
public sealed record MembersRead(string RunId, int Members, int Read, IReadOnlyList<string> NotRead, IReadOnlyList<string> NoNumber, IReadOnlyList<string> Standing, int Changed, int Reports, string? Stop);

// Whether the company of each stock in the three indexes is being bought out, told from its own reports to the SEC by the rule an
// order's stock is told by. The AI stock picker's paper versions and the random picks it is compared with buy stocks no order names,
// so their buys are stopped by this read and the picker's own by its order's. A trading morning's read of them follows the orders'
// own, in the same start, over the members that one did not tell; it asks the SEC alone, puts nothing to the model, answers for no
// order, and changes nothing of what the orders' read came to. The first read of all takes the reports of three years, so the
// mornings read none until one started by hand has been through every member.
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
// see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
public sealed partial class OrderNewsReader
{
    public const string MembersStage = "member-deals";

    // When a morning's read of the members ends: ten minutes before the day's first price check.
    public static TimeOnly MembersUntil { get; } = new(9, 50);

    public const string MembersLate = "not reached by 9:50 am";

    public const string NoReportAtAll = "the SEC answered for none of them";

    const string MembersOn = @"
        SELECT DISTINCT ticker FROM membership
        WHERE (joined IS NULL OR joined <= $session) AND (""left"" IS NULL OR ""left"" > $session)
        ORDER BY ticker;";

    const string MembersReadThrough = "SELECT EXISTS (SELECT 1 FROM run_log WHERE stage = $stage AND outcome = 'ok');";

    // The members a read would ask the SEC for, with the number each files under and none for those it holds none of, and whether a
    // read has been through them all before.
    public async Task<(IReadOnlyList<(string Ticker, string? Cik)> Members, bool ReadBefore)> MembersToReadAsync(CancellationToken cancellation = default)
    {
        await using var connection = await OpenAsync(cancellation);

        var ciks = await CiksAsync(connection, cancellation);
        var members = new List<(string, string?)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = MembersOn;
            command.Parameters.AddWithValue("$session", Text(OrderNewsDays.FirstWhole(clock.UtcNow)));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                members.Add((reader.GetString(0), ciks.GetValueOrDefault(reader.GetString(0))));
            }
        }

        await using var before = connection.CreateCommand();

        before.CommandText = MembersReadThrough;
        before.Parameters.AddWithValue("$stage", MembersStage);

        return (members, (long)(await before.ExecuteScalarAsync(cancellation))! == 1);
    }

    // The members' read of a morning, after its orders' own has ended and been told. Whatever becomes of it, the orders' read stands
    // as it was.
    async Task MembersAfterAsync(DateOnly day, IReadOnlySet<string> told, TextWriter output, TextWriter error, CancellationToken cancellation)
    {
        try
        {
            var until = OrderNewsDays.At(day, MembersUntil, clock.SessionZone);

            if (clock.UtcNow >= until || (await MembersToReadAsync(cancellation)).ReadBefore is false)
            {
                return;
            }

            await MembersAsync(until, output, told, cancellation);
        }
        catch (Exception broke) when (broke is not OperationCanceledException)
        {
            await error.WriteLineAsync($"{MembersStage}: the read of the members' company reports broke off: {broke.Message}");
        }
    }

    // Each member read in turn, less those already told, until an end where one is given. A member whose reports cannot be read is
    // counted and named, and stands as it was kept; the rest are read.
    public async Task<MembersRead> MembersAsync(DateTimeOffset? until, TextWriter output, IReadOnlySet<string>? told = null, CancellationToken cancellation = default)
    {
        var working = new Working(RunIdFor(clock.UtcNow, MembersStage), clock.UtcNow, until, output);
        var asked = archive.Documents;
        var (members, _) = await MembersToReadAsync(cancellation);
        (string Ticker, string Cik)[] toRead = [.. members.Where(member => member.Cik is not null && told?.Contains(member.Ticker) != true).Select(member => (member.Ticker, member.Cik!))];
        string[] noNumber = [.. members.Where(member => member.Cik is null).Select(member => member.Ticker)];
        var night = await NightBeforeAsync(OrderNewsDays.FirstWhole(clock.UtcNow), cancellation);
        var companies = await new PaperReads(databaseFile).PaperStocksAsync([.. toRead.Select(member => member.Ticker)], night);
        var (read, notRead, standing) = (0, new List<string>(), new List<string>());

        await output.WriteLineAsync(FormattableString.Invariant($"{MembersStage}: the company reports of {toRead.Length} stocks in the three indexes are read for whether each is being bought out"));

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);

        if (until is { } end && end > clock.UtcNow)
        {
            limit.CancelAfter(end - clock.UtcNow);
        }

        try
        {
            foreach (var (ticker, cik) in toRead)
            {
                await HandRuns.GiveWayAsync(dataRoot, MembersStage, output, wait, cancellation: limit.Token);

                if (Over(working))
                {
                    working.Stop = MembersLate;

                    break;
                }

                try
                {
                    var (whole, deal, changed) = await MemberAsync(working, ticker, cik, companies.TryGetValue(ticker, out var stock) ? stock.Company : null, limit.Token);

                    if (whole)
                    {
                        read++;
                    }
                    else
                    {
                        notRead.Add(ticker);
                    }

                    if (deal is not null)
                    {
                        standing.Add(ticker);
                    }

                    if (changed)
                    {
                        await output.WriteLineAsync($"  {ticker,-6} {(deal is null ? "is no longer being bought out" : $"is being bought out: {deal.Title}, {deal.Sentence}")}");
                    }
                }
                catch (Exception broke) when (broke is not OperationCanceledException || !limit.IsCancellationRequested)
                {
                    notRead.Add(ticker);
                    await output.WriteLineAsync($"  {ticker,-6} could not be read: {broke.Message}");
                }
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            working.Stop = MembersLate;
        }

        if (read == 0 && notRead.Count > 0)
        {
            working.Stop ??= NoReportAtAll;
        }

        var run = new MembersRead(working.RunId, toRead.Length, read, notRead, noNumber, standing, working.DealsKept, working.Reports, working.Stop);
        var said = Said(run);

        await output.WriteLineAsync($"{MembersStage}: {said}");
        await RecordAsync(
            working,
            run.Stop is null ? "ok" : "stopped",
            new { said, members = run.Members, read = run.Read, notRead = run.NotRead, noNumber = run.NoNumber, standing = run.Standing, changed = run.Changed, reports = run.Reports, stop = run.Stop },
            MembersStage,
            calls: 0,
            archive.Documents - asked,
            cancellation);

        return run;
    }

    // One member: its reports an agreement, its end or a change of control was made under, back over the years a deal can stand, each
    // not kept already fetched and kept, then what they say as the rule reads them. Whether every one of them was read, the filing
    // its deal stands by, and whether it no longer stood as kept.
    async Task<(bool Whole, StoryRead? Deal, bool Changed)> MemberAsync(Working working, string ticker, string cik, string? company, CancellationToken cancellation)
    {
        var day = OrderNewsDays.FirstWhole(clock.UtcNow);
        var from = day.AddYears(-BuyoutRule.Years);
        Reports reports;

        await using (var connection = await OpenAsync(cancellation))
        {
            reports = new Reports(from, need: null, await ReportsKeptAsync(connection, ticker, cancellation));
        }

        var (cause, list) = await FilingsAsync(cik, need: null, Today(), new HashSet<string>(), [], reports, cancellation);

        if (reports.Rows.Count > 0)
        {
            await using var connection = await OpenAsync(cancellation);
            await using var transaction = await connection.BeginTransactionAsync(cancellation);

            await KeepReportsAsync(connection, working, ticker, clock.UtcNow, reports.Rows, cancellation);
            await transaction.CommitAsync(cancellation);
        }

        if (list is null)
        {
            return (false, null, false);
        }

        var deal = await BoughtOutAsync(ticker, company, from, list, day, cancellation);

        return (cause is null, deal, await KeepDealAsync(working, ticker, deal, whole: cause is null, cancellation));
    }

    static string Said(MembersRead run) =>
        FormattableString.Invariant($"{run.Read} of {run.Members} companies' reports read, {run.Standing.Count} being bought out and {run.Changed} changed since the last read")
        + (run.NotRead.Count == 0 ? string.Empty : FormattableString.Invariant($"; {run.NotRead.Count} could not be read"))
        + (run.NoNumber.Count == 0 ? string.Empty : FormattableString.Invariant($"; {run.NoNumber.Count} with no number at the SEC"))
        + FormattableString.Invariant($"; {run.Reports} new {(run.Reports == 1 ? "report" : "reports")} kept")
        + (run.Stop is { } stop ? "; stopped: " + stop : string.Empty);
}
