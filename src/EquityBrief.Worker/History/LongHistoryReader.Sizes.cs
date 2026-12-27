using EquityBrief.Core.Families;
using EquityBrief.Core.History;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Prices;
using EquityBrief.Data;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.History;

// Each company's size over all the years a long read covers: its share counts as the provider holds them from its balance sheets, as the
// night values it, with the count its own filings state on their cover page where the provider holds none or where the shares the
// index's own fund held say the provider's is wrong and the filing's is not, so a stock taken over or renamed since holds a size too.
// see: A company's value on a session is the newest share count filed before it times the session's close, the two on one basis by every plain split between the count's day and the session
// see: A past company's size reads every split and every count filed since the pull, and its own filing's count where the provider's is missing or its fund bears out the other
public sealed partial class LongHistoryReader
{
    // How far a provider's count is held to the nearest cover count, five quarters.
    public const int CurrentDays = 456;

    // A filer whose newest filing is older than this has stopped, two quarters and the days it may take over the second.
    public const int StoppedDays = 200;

    // A cover count is read only where the provider files none within this many days of it, a quarter and its days late.
    public const int BesideDays = 100;

    // Two counts further apart than half as much again are two answers, of which the shares the index's own fund held bear out one at most.
    public const decimal TwoAnswers = 1.5m;

    // A cover count this many times its neighbours, or that part of them, is a slip of scale and is not read.
    public const decimal Slip = 3m;

    // The shares a fund held over a company's own, beside the middle one of the index's: more than this and the count is too small, less than
    // the other and it is too large, further than any company's closely held part takes it.
    public const decimal TooSmall = 1.6m;

    public const decimal TooLarge = 0.2m;

    // The splits every table holds, a code's own by day.
    static readonly string[] SplitTables =
    [
        "SELECT ticker, ex_date, new_shares, old_shares FROM long_split WHERE ex_date <= $through ORDER BY ticker, ex_date;",
        "SELECT ticker, ex_date, new_shares, old_shares FROM split_event WHERE ex_date <= $through ORDER BY ticker, ex_date;",
    ];

    // A code's last close before a day and its first on or after it, as traded and as stored, off one table so the two stand at one scale.
    static readonly (string Before, string After)[] ClosesAcross =
    [
        ("SELECT raw_close, close FROM long_bar WHERE ticker = $ticker AND session_date < $day ORDER BY session_date DESC LIMIT 1;",
            "SELECT raw_close, close FROM long_bar WHERE ticker = $ticker AND session_date >= $day ORDER BY session_date LIMIT 1;"),
        ("SELECT raw_close, close FROM bar WHERE ticker = $ticker AND session_date < $day ORDER BY session_date DESC LIMIT 1;",
            "SELECT raw_close, close FROM bar WHERE ticker = $ticker AND session_date >= $day ORDER BY session_date LIMIT 1;"),
    ];

    const string CoverCounts = @"
        SELECT cik, period_end, filed, dollars FROM long_fact WHERE concept = 'EntityCommonStockSharesOutstanding' AND filed <= $through
        UNION
        SELECT cik, period_end, filed, dollars FROM filed_fact WHERE concept = 'EntityCommonStockSharesOutstanding' AND filed <= $through;";

    const string FundShares = @"
        SELECT index_code, period, ticker, shares FROM long_holding WHERE ticker IS NOT NULL AND shares IS NOT NULL
        UNION ALL
        SELECT index_code, period, ticker, shares FROM pulled_holding WHERE ticker IS NOT NULL AND shares IS NOT NULL;";

    // A company that filed under a code, and the days it did.
    sealed record CodeFiler(string Cik, DateOnly From, DateOnly To);

    // Each code's share counts, its splits and its company over all the years a long read covers: the pull's, with each quarter's
    // count and each company the nights have stored since, a quarter as its newest fetch filed it, and with the splits of the years
    // before the pull's first and since its last. The provider restates a count to the day it is asked, so one read against a close of
    // 2010 needs every split between the two. A split is left out where the closes on both sides of its day step nearer to none than
    // to it, and a count filed before a split it was not restated for is brought to that split's basis.
    // see: A split is read only where a split table holds it and the closes step by it, and a step no table holds is listed and never read
    public async Task<HeavyweightHistory> SizesAsync(HeavyweightHistory pulled, string index, DateOnly through, CancellationToken cancellation = default)
    {
        await using var connection = await OpenAsync(cancellation);

        var companies = new Dictionary<string, (string? Cik, string? Sector)>(pulled.Companies, StringComparer.Ordinal);
        var newer = new Dictionary<string, (string? Cik, string? Sector)>(StringComparer.Ordinal);

        await foreach (var row in RowsAsync(connection, "SELECT ticker, cik, sector FROM company ORDER BY fetched_at;", [], cancellation))
        {
            newer[row.GetString(0)] = (row.IsDBNull(1) ? null : row.GetString(1), row.IsDBNull(2) ? null : row.GetString(2));
        }

        foreach (var (ticker, one) in newer)
        {
            var held = companies.GetValueOrDefault(ticker);

            companies[ticker] = (held.Cik ?? one.Cik, held.Sector ?? one.Sector);
        }

        var quarters = pulled.Counts.ToDictionary(pair => pair.Key, pair => pair.Value.Select(count => count.PeriodEnd).ToHashSet(), StringComparer.Ordinal);
        var since = new Dictionary<(string Ticker, DateOnly PeriodEnd), FiledCount>();

        await foreach (var row in RowsAsync(
            connection,
            "SELECT ticker, period_end, filing_date, shares, basis_session FROM reported_quarter WHERE shares IS NOT NULL AND filing_date IS NOT NULL AND basis_session IS NOT NULL AND filing_date <= $through ORDER BY fetched_at;",
            [("$through", Text(through))],
            cancellation))
        {
            var (ticker, end) = (row.GetString(0), Day(row.GetString(1)));

            if (quarters.GetValueOrDefault(ticker)?.Contains(end) is not true)
            {
                since[(ticker, end)] = new FiledCount(end, Day(row.GetString(2)), Money.FromStorage(row.GetString(3)), Day(row.GetString(4)));
            }
        }

        var counts = pulled.Counts.ToDictionary(pair => pair.Key, pair => pair.Value.ToList(), StringComparer.Ordinal);

        foreach (var ((ticker, _), count) in since)
        {
            (counts.TryGetValue(ticker, out var held) ? held : counts[ticker] = []).Add(count);
        }

        var splits = pulled.Splits.ToDictionary(pair => pair.Key, pair => pair.Value.ToList(), StringComparer.Ordinal);

        foreach (var table in SplitTables)
        {
            await foreach (var row in RowsAsync(connection, table, [("$through", Text(through))], cancellation))
            {
                var split = new FiledSplit(Day(row.GetString(1)), Money.FromStorage(row.GetString(2)), Money.FromStorage(row.GetString(3)));
                var held = splits.TryGetValue(row.GetString(0), out var list) ? list : splits[row.GetString(0)] = [];

                if (!held.Any(one => Math.Abs(one.ExDate.DayNumber - split.ExDate.DayNumber) <= StoredSplits.WithinDays && Math.Abs((one.NewShares * split.OldShares / (one.OldShares * split.NewShares)) - 1m) <= 0.01m))
                {
                    held.Add(split);
                }
            }
        }

        foreach (var (ticker, held) in splits)
        {
            var read = new List<FiledSplit>();

            foreach (var split in held.Where(one => one.Plain).OrderBy(one => one.ExDate))
            {
                if (await SteppedAsync(connection, ticker, split, cancellation))
                {
                    read.Add(split);
                }
            }

            read.AddRange(held.Where(one => !one.Plain));
            splits[ticker] = read;

            if (counts.TryGetValue(ticker, out var filed))
            {
                counts[ticker] = [.. Restated(filed, read)];
            }
        }

        var filer = companies.Keys.Where(ticker => (newer.GetValueOrDefault(ticker).Cik ?? companies[ticker].Cik) is not null).ToDictionary(ticker => ticker, ticker => (newer.GetValueOrDefault(ticker).Cik ?? companies[ticker].Cik)!.TrimStart('0'), StringComparer.Ordinal);

        counts = await WithCoverAsync(connection, index, through, counts, splits, filer, cancellation);

        return pulled with
        {
            Companies = companies,
            Counts = counts.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<FiledCount>)pair.Value, StringComparer.Ordinal),
            Splits = splits.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<FiledSplit>)pair.Value, StringComparer.Ordinal),
        };
    }

    // Whether the closes across a split's day step by it: what a close as traded stands at over the close as stored, which takes the
    // split and any dividend out, before the day against after it, nearer the split's own ratio than none. A split with no close held
    // on one side is taken as its table holds it.
    static async Task<bool> SteppedAsync(SqliteConnection connection, string ticker, FiledSplit split, CancellationToken cancellation)
    {
        foreach (var (before, after) in ClosesAcross)
        {
            if (await OverStoredAsync(connection, before, ticker, split.ExDate, cancellation) is { } then && await OverStoredAsync(connection, after, ticker, split.ExDate, cancellation) is { } now)
            {
                var step = Math.Log(then / now);

                return Math.Abs(step - Math.Log(Statistic.FromRatio(split.NewShares / split.OldShares))) <= Math.Abs(step);
            }
        }

        return true;
    }

    static async Task<double?> OverStoredAsync(SqliteConnection connection, string statement, string ticker, DateOnly day, CancellationToken cancellation)
    {
        await foreach (var row in RowsAsync(connection, statement, [("$ticker", ticker), ("$day", Text(day))], cancellation))
        {
            return !row.IsDBNull(0) && Money.FromStorage(row.GetString(0)) is var traded && Money.FromStorage(row.GetString(1)) is var stored && traded > 0m && stored > 0m
                ? Statistic.FromRatio(traded / stored)
                : null;
        }

        return null;
    }

    // A code's counts with each filed before a split its provider never restated it for brought to that split's basis: told by the
    // counts filed on each side of the day, both asked after it, standing further apart than half way to the split's own ratio.
    static IEnumerable<FiledCount> Restated(IReadOnlyList<FiledCount> filed, IReadOnlyList<FiledSplit> splits)
    {
        var counts = filed.OrderBy(one => one.PeriodEnd).ThenBy(one => one.Filed).ToArray();

        foreach (var split in splits.Where(one => one.Plain && StoredSplits.Steps(Statistic.FromRatio(one.NewShares / one.OldShares))).OrderBy(one => one.ExDate))
        {
            var before = counts.LastOrDefault(one => one.PeriodEnd < split.ExDate && one.Basis >= split.ExDate);
            var after = counts.FirstOrDefault(one => one.PeriodEnd >= split.ExDate && one.Basis >= split.ExDate);

            if (before is null || after is null || before.Shares <= 0m || after.Shares <= 0m)
            {
                continue;
            }

            var ratio = split.NewShares / split.OldShares;
            var (step, full) = (Math.Log(Statistic.FromRatio(after.Shares / before.Shares)), Math.Log(Statistic.FromRatio(ratio)));

            if (Math.Abs(step - full) < Math.Abs(step))
            {
                counts = [.. counts.Select(one => one.PeriodEnd < split.ExDate && one.Basis >= split.ExDate ? one with { Shares = one.Shares * ratio } : one)];
            }
        }

        return counts;
    }

    async Task<Dictionary<string, List<FiledCount>>> WithCoverAsync(
        SqliteConnection connection,
        string index,
        DateOnly through,
        Dictionary<string, List<FiledCount>> provider,
        IReadOnlyDictionary<string, List<FiledSplit>> splits,
        IReadOnlyDictionary<string, string> company,
        CancellationToken cancellation)
    {
        var cover = new Dictionary<string, List<FiledCount>>(StringComparer.Ordinal);

        await foreach (var row in RowsAsync(connection, CoverCounts, [("$through", Text(through))], cancellation))
        {
            var (end, shares) = (Day(row.GetString(1)), Money.FromStorage(row.GetString(3)));

            if (shares > 0m)
            {
                var cik = row.GetString(0).TrimStart('0');

                (cover.TryGetValue(cik, out var list) ? list : cover[cik] = []).Add(new FiledCount(end, Day(row.GetString(2)), shares, end));
            }
        }

        var filings = new Dictionary<string, CodeFiler>(StringComparer.Ordinal);

        await foreach (var row in RowsAsync(connection, "SELECT ticker, cik, MIN(filed), MAX(filed) FROM long_filing GROUP BY ticker, cik;", [], cancellation))
        {
            filings[row.GetString(0)] = new CodeFiler(row.GetString(1).TrimStart('0'), Day(row.GetString(2)), Day(row.GetString(3)));
        }

        var open = new HashSet<(string, string)>();
        var members = new HashSet<string>(StringComparer.Ordinal);

        await foreach (var row in RowsAsync(connection, "SELECT index_code, ticker, \"left\" FROM long_span;", [], cancellation))
        {
            if (row.IsDBNull(2) || Day(row.GetString(2)) > through)
            {
                open.Add((row.GetString(0), row.GetString(1)));
            }

            if (row.GetString(0) == index)
            {
                members.Add(row.GetString(1));
            }
        }

        var bases = filings.Keys.GroupBy(LongRenames.BaseOf, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Select(code => filings[code].Cik).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);

        // The companies that filed under a code, in turn: the one its filings are kept of, and from where that one stopped, or from the first
        // count of the other where the index holds the code to this day, the company the code is on file under now.
        IReadOnlyList<CodeFiler> FilersOf(string code, string within)
        {
            var filed = filings.GetValueOrDefault(code);
            var now = company.GetValueOrDefault(code);

            if (filed is null && now is null)
            {
                return LongRenames.ByHand.FirstOrDefault(link => link.Ticker == code) is { Later: { } later } && later != code
                    ? FilersOf(later, within)
                    : bases.GetValueOrDefault(LongRenames.BaseOf(code)) is [var one] ? [new CodeFiler(one, DateOnly.MinValue, DateOnly.MaxValue)] : [];
            }

            if (filed is null || now is null || filed.Cik == now)
            {
                return [new CodeFiler(filed?.Cik ?? now!, DateOnly.MinValue, DateOnly.MaxValue)];
            }

            var turned = filed.To < through.AddDays(-StoppedDays)
                ? filed.To.AddDays(1)
                : open.Contains((within, code)) && cover.GetValueOrDefault(now) is { Count: > 0 } theirs ? theirs.Min(one => one.Filed) : (DateOnly?)null;

            return turned is { } day ? [new CodeFiler(filed.Cik, DateOnly.MinValue, day.AddDays(-1)), new CodeFiler(now, day, DateOnly.MaxValue)] : [new CodeFiler(filed.Cik, DateOnly.MinValue, DateOnly.MaxValue)];
        }

        // What one share on a day became by another day, by the code's own plain splits.
        decimal Became(string code, DateOnly from, DateOnly to)
        {
            var step = 1m;

            foreach (var split in splits.GetValueOrDefault(code) ?? [])
            {
                if (split.Plain && split.ExDate > from && split.ExDate <= to)
                {
                    step = step * split.NewShares / split.OldShares;
                }
                else if (split.Plain && split.ExDate > to && split.ExDate <= from)
                {
                    step = step * split.OldShares / split.NewShares;
                }
            }

            return step;
        }

        IEnumerable<FiledCount> Kept(string code, IReadOnlyList<FiledCount> filed)
        {
            var counts = filed.OrderBy(one => one.PeriodEnd).ThenBy(one => one.Filed).ToArray();

            for (var at = 0; at < counts.Length; at++)
            {
                var near = Enumerable.Range(Math.Max(0, at - 3), Math.Min(counts.Length, at + 4) - Math.Max(0, at - 3)).Where(other => other != at)
                    .Select(other => counts[other].Shares * Became(code, counts[other].PeriodEnd, counts[at].PeriodEnd)).ToArray();

                if (near.Length == 0 || Middle(near) is var middle && counts[at].Shares <= middle * Slip && counts[at].Shares * Slip >= middle)
                {
                    yield return counts[at];
                }
            }
        }

        var codesOf = filings.Select(pair => (Code: pair.Key, pair.Value.Cik)).Concat(company.Select(pair => (Code: pair.Key, Cik: pair.Value))).Distinct()
            .Where(pair => provider.ContainsKey(pair.Code))
            .GroupBy(pair => pair.Cik, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(pair => pair.Code).Order(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        var made = new Dictionary<(string Code, string Within), (List<FiledCount> Cover, List<FiledCount> Provider)>();

        (List<FiledCount> Cover, List<FiledCount> Provider) Both(string code, string within)
        {
            if (made.TryGetValue((code, within), out var held))
            {
                return held;
            }

            var filers = FilersOf(code, within);
            var own = provider.GetValueOrDefault(code) ?? [];
            var covers = filers.SelectMany(filer => Kept(code, cover.GetValueOrDefault(filer.Cik) ?? []).Where(one => one.Filed >= filer.From && one.Filed <= filer.To)).ToList();
            var provided = own.ToList();

            foreach (var filer in filers)
            {
                foreach (var other in (codesOf.GetValueOrDefault(filer.Cik) ?? []).Where(other => other != code))
                {
                    var theirs = FilersOf(other, within);

                    provided.AddRange(provider[other]
                        .Where(one => one.Filed >= filer.From && one.Filed <= filer.To && theirs.Any(their => their.Cik == filer.Cik && one.Filed >= their.From && one.Filed <= their.To))
                        .Where(one => !provided.Any(mine => Math.Abs(mine.PeriodEnd.DayNumber - one.PeriodEnd.DayNumber) < 45))
                        .Select(one => one with { Shares = one.Shares / Became(other, one.Filed, one.Basis), Basis = one.Filed })
                        .ToArray());
                }
            }

            return made[(code, within)] = (covers, provided);
        }

        // The shares outstanding on a day as they traded that day.
        decimal? OutstandingOn(string code, IReadOnlyList<FiledCount> counts, DateOnly day) =>
            CompanyValue.CountOn(day, counts) is { Shares: > 0m } count ? count.Shares * Became(code, count.Basis, day) : null;

        var funds = new Dictionary<(string Index, DateOnly Period), List<(string Ticker, decimal Shares)>>();

        await foreach (var row in RowsAsync(connection, FundShares, [], cancellation))
        {
            if (Money.FromStorage(row.GetString(3)) is > 0m and var shares && Day(row.GetString(1)) is var period && period <= through)
            {
                var key = (row.GetString(0), period);

                (funds.TryGetValue(key, out var list) ? list : funds[key] = []).Add((row.GetString(2), shares));
            }
        }

        // For each code the two answer two ways, how many more quarters the fund's holding bears out the cover's than the provider's.
        var borne = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var ((within, period), held) in funds)
        {
            var answers = held.Select(one => (one.Ticker, one.Shares, Cover: OutstandingOn(one.Ticker, Both(one.Ticker, within).Cover, period), Provider: OutstandingOn(one.Ticker, Both(one.Ticker, within).Provider, period)))
                .Where(one => one is { Cover: not null, Provider: not null }).ToArray();
            var agreed = answers.Where(one => Math.Abs((one.Cover!.Value / one.Provider!.Value) - 1m) <= 0.1m).Select(one => one.Shares / one.Cover!.Value).ToArray();

            if (agreed.Length < 20)
            {
                continue;
            }

            var middle = Middle(agreed);

            bool Fits(decimal shares, decimal count) => shares / count is var part && part <= middle * TooSmall && part >= middle * TooLarge;

            foreach (var (ticker, shares, ours, theirs) in answers)
            {
                if (ours!.Value <= theirs!.Value * TwoAnswers && theirs.Value <= ours.Value * TwoAnswers)
                {
                    continue;
                }

                borne[ticker] = borne.GetValueOrDefault(ticker) + (Fits(shares, ours.Value) ? 1 : 0) - (Fits(shares, theirs.Value) ? 1 : 0);
            }
        }

        List<FiledCount> Merged(string code)
        {
            var (covers, provided) = Both(code, index);

            if (covers.Count == 0 || provided.Count == 0)
            {
                return covers.Count == 0 ? provided : covers;
            }

            // What a cover count is times the provider's own nearest it, on one basis; none where no cover count was filed near it.
            decimal? Against(FiledCount one, int within) =>
                covers.Where(cover => Math.Abs(cover.Filed.DayNumber - one.Filed.DayNumber) <= within).MinBy(cover => Math.Abs(cover.Filed.DayNumber - one.Filed.DayNumber)) is { } nearest && one.Shares > 0m
                    ? nearest.Shares * Became(code, nearest.Basis, one.Basis) / one.Shares
                    : null;

            var wrong = borne.GetValueOrDefault(code) > 0
                ? provided.Where(one => Against(one, CurrentDays) is { } times && (times > TwoAnswers || times * TwoAnswers < 1m)).ToHashSet()
                : [];
            var pairs = provided.Select(one => (one.Filed, Times: Against(one, 20))).Where(pair => pair.Times is not null).Select(pair => (pair.Filed, Times: pair.Times!.Value)).OrderBy(pair => pair.Filed).ToArray();

            // By what one source stands to the other over the eight quarters nearest a day that both hold.
            decimal Times(DateOnly filed) =>
                (pairs.Where(pair => pair.Filed > filed).Take(8).Select(pair => pair.Times).ToArray() is { Length: > 0 } after ? after : pairs.Where(pair => pair.Filed <= filed).TakeLast(8).Select(pair => pair.Times).ToArray()) is { Length: > 0 } beside
                    && Middle(beside) is var times && times is < 0.8m or > 1.25m
                    ? times
                    : 1m;

            var together = provided.Where(one => !wrong.Contains(one))
                .Select(one => wrong.Count > 0 && Against(one, CurrentDays) is null ? one with { Shares = one.Shares * Times(one.Filed) } : one)
                .ToList();
            var standing = together.Select(one => one.Filed.DayNumber).ToArray();

            together.AddRange(covers
                .Where(cover => !standing.Any(filed => Math.Abs(filed - cover.Filed.DayNumber) <= BesideDays))
                .Select(cover => wrong.Count > 0 ? cover : cover with { Shares = cover.Shares / Times(cover.Filed) }));

            return together;
        }

        var counts = provider.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        foreach (var code in members)
        {
            counts[code] = Merged(code);
        }

        return counts;
    }

    static decimal Middle(IReadOnlyCollection<decimal> values)
    {
        var sorted = values.Order().ToArray();

        return sorted.Length == 0 ? 0m : sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[(sorted.Length / 2) - 1] + sorted[sorted.Length / 2]) / 2m;
    }
}
