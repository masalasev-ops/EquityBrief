using System.Globalization;
using EquityBrief.Core.History;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Sweep;

namespace EquityBrief.Worker.History;

// The S&P 500's membership proof, by hand on the operator's ruling of 2026-11-28 on the 9:45 pm report: each drawn
// difference held to IVV's N-PORT filings on each side of its session, one request a filing, writing nothing.
// see: The S&P 500's membership proof holds each drawn difference to IVV's N-PORT filings on each side of its session
public sealed partial class SecondSourceFill
{
    // The filings read around a session: those filed from 120 days before it to 200 after, which hold the quarter's end
    // before it and the one after.
    const int FiledBefore = 120;

    const int FiledAfter = 200;

    public async Task<IReadOnlyList<MembershipProof.Held>> MembersAsync(IReadOnlyList<MembershipProof.Draw> draws, IFundSnapshotFeed archive, TextWriter output, CancellationToken cancellation = default)
    {
        var reader = new LongHistoryReader(databaseFile);
        var through = await reader.NewestStoredSessionAsync(cancellation);
        var inputs = await reader.ReadAsync(MembershipProof.Index, through, null, cancellation);
        var companies = await reader.LinkedCompaniesAsync(cancellation);
        var filings = (await archive.FilingsAsync(MembershipProof.Series, cancellation)).Where(filing => filing.Form == FundSnapshots.Form).OrderBy(filing => filing.Filed).ToArray();
        var read = new Dictionary<string, FundSnapshot?>(StringComparer.Ordinal);
        var named = inputs.Names.GroupBy(name => name.Ticker, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var held = new List<MembershipProof.Held>();

        SweepBar? BarOf(string ticker, DateOnly session) =>
            named.TryGetValue(ticker, out var names) ? names.SelectMany(name => name.Bars).Where(bar => bar.Session == session).Select(bar => (SweepBar?)bar).FirstOrDefault() : null;

        async Task<decimal> TradedAsync(string ticker, DateOnly session) =>
            BarOf(ticker, session) is { RawClose: > 0m } bar ? bar.RawClose : (await reader.ProviderCloseAsync(ticker, session, cancellation))?.RawClose ?? 0m;

        DateOnly? LastSession(DateOnly period) => inputs.Sessions.Where(session => session <= period).Select(session => (DateOnly?)session).LastOrDefault();

        async Task<FundSnapshot?> SnapshotAsync(FundFiling filing)
        {
            if (read.TryGetValue(filing.Accession, out var known))
            {
                return known;
            }

            FundSnapshot? snapshot = null;

            try
            {
                var answer = await archive.SnapshotAsync(filing.Accession, cancellation);

                if (answer.Series == MembershipProof.Series && LastSession(answer.Period) is { } last)
                {
                    var closes = inputs.Names.Where(name => name.MemberOn(last)).Select(name => name.Bars.Where(bar => bar.Session == last).Select(bar => bar.RawClose).FirstOrDefault()).Where(close => close > 0m).ToArray();
                    var equity = answer.Equity.ToArray();

                    snapshot = MembershipProof.IsTheFund(equity, closes) ? answer : null;
                    output.WriteLine(FormattableString.Invariant($"members-proof: the filing {filing.Accession} as of {answer.Period:yyyy-MM-dd}, {equity.Length} holding(s) of common stock, {(snapshot is null ? "refused: under 90% of the table's members held at their closes" : "read")}"));
                }
            }
            catch (Exception failure) when (failure is FormatException or ProviderRefusal)
            {
                output.WriteLine($"members-proof: the filing {filing.Accession} could not be read: {failure.Message}");
            }

            read[filing.Accession] = snapshot;

            return snapshot;
        }

        foreach (var draw in draws)
        {
            var around = new List<FundSnapshot>();

            foreach (var filing in filings.Where(filing => filing.Filed > draw.Session.AddDays(-FiledBefore) && filing.Filed <= draw.Session.AddDays(FiledAfter)))
            {
                if (await SnapshotAsync(filing) is { } snapshot)
                {
                    around.Add(snapshot);
                }
            }

            async Task<(DateOnly Period, IReadOnlyList<string> Names)?> SideAsync(FundSnapshot? snapshot) =>
                snapshot is null || LastSession(snapshot.Period) is not { } last
                    ? null
                    : (snapshot.Period, MembershipProof.Holdings(snapshot.Equity, await TradedAsync(draw.Ticker, last)));

            // The two sides read as one holding where both hold it at the code's close.
            var earlier = await SideAsync(around.Where(one => one.Period <= draw.Session).MaxBy(one => one.Period));
            var later = await SideAsync(around.Where(one => one.Period > draw.Session).MinBy(one => one.Period));
            var (beforeName, afterName) = MembershipProof.Paired(earlier?.Names ?? [], later?.Names ?? []);
            var before = earlier is { } first ? new MembershipProof.Side(first.Period, beforeName) : null;
            var after = later is { } second ? new MembershipProof.Side(second.Period, afterName) : null;

            // The table holding the same instrument under another code, or another code of the same company through the store's
            // renames.
            var own = BarOf(draw.Ticker, draw.Session);
            var tableMembers = inputs.Names.Where(name => name.Ticker != draw.Ticker && name.MemberOn(draw.Session)).ToArray();
            var sameAs = draw.TableHolds
                ? null
                : (own is { } bar
                    ? tableMembers.Where(name => name.Bars.Any(other => other.Session == draw.Session && other.Close == bar.Close && other.Volume == bar.Volume)).Select(name => name.Ticker).Order(StringComparer.Ordinal).FirstOrDefault()
                    : null)
                  ?? MembershipProof.RenamedAs(draw.Ticker, tableMembers.Select(name => name.Ticker), companies);
            var one = new MembershipProof.Held(draw, before, after, sameAs);

            held.Add(one);
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"members-proof: {draw.Ticker} {draw.Session:yyyy-MM-dd}, {(draw.TableHolds ? "the table holds it and the ledger's members do not" : "the ledger's members hold it and the table does not")}; before: {Said(before)}; after: {Said(after)}{(sameAs is null ? string.Empty : $"; the table holds it as {sameAs}")}: {(one.Disagrees ? "disagrees with the table" : "agrees with the table")}"));
        }

        output.WriteLine(FormattableString.Invariant($"members-proof: {held.Count(one => one.Disagrees)} of {held.Count} disagree with every side read; {(MembershipProof.Brought(held) ? "more than 2, so the index goes to the operator" : "accepted on the table's side")}; {archive.Requests} request(s) to the archive"));

        return held;
    }

    static string Said(MembershipProof.Side? side) =>
        side is null ? "no filing read"
        : side.Holding is { } holding ? FormattableString.Invariant($"{side.Period:yyyy-MM-dd} holds it as {holding}")
        : FormattableString.Invariant($"{side.Period:yyyy-MM-dd} does not hold it");
}
