using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.History;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Verdicts;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Verdicts;

// What a line of the sums was worked from, in words, through the last session it was worked over and under the run that worked
// it: one line a half or live account, one a rule's revisions and one for the changes a monthly run passed on an index. None is
// the last session where the line was not walked, whose words then name the newest session the store held.
// see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand
public sealed record VerdictBasis(string Index, string Family, string Half, DateOnly? Through, string Words, string WorkedRun)
{
    public const string Revisions = "revisions";

    // The one line the changes the monthly run passed on an index are worked under.
    public const string Changes = "changes";

    // The row an index's opens, highs and lows through a session stand in, one for every line worked to that session, and what
    // a line worked again because one of them moved says moved.
    public const string Prices = "prices";

    public const string Months = "opens, highs and lows";

    const string Between = "; ";

    const string Names = ": ";

    public (string Index, string Family, string Half) Key => (Index, Family, Half);

    public static string Say(IEnumerable<(string Part, string Value)> parts) => string.Join(Between, parts.Select(one => one.Part + Names + one.Value));

    // The parts that moved between two sets of words, by name.
    public static string Moved(string before, string now)
    {
        static Dictionary<string, string> Read(string words) =>
            words.Split(Between).Select(one => one.Split(Names, 2)).Where(one => one.Length == 2).DistinctBy(one => one[0]).ToDictionary(one => one[0], one => one[1], StringComparer.Ordinal);

        var (was, held) = (Read(before), Read(now));

        return string.Join(", ", was.Keys.Union(held.Keys, StringComparer.Ordinal).Where(part => was.GetValueOrDefault(part) != held.GetValueOrDefault(part)));
    }
}

// What the filings, the results releases, the share counts and splits a company's size is read from and the sector funds hold, read
// once a run for every index: each row by its content, added up by the day it was filed, accepted, took hold or closed on, so a
// figure restated in place moves what read it where a count of the rows would not. The funds' closes are those the night stores; the
// earlier ones are said by the pulls and builds that wrote them.
public sealed class VerdictFacts
{
    const string Facts = @"
        SELECT filed, cik, concept, period_start, period_end, dollars, form, accession FROM long_fact
        UNION ALL
        SELECT filed, cik, concept, period_start, period_end, dollars, form, accession FROM filed_fact;";

    // Each quarter's share count as every fetch stored it, each split, and the company each stock is on file under now, which stands
    // on every day.
    const string Sizes = @"
        SELECT filing_date, ticker, period_end, shares, basis_session FROM reported_quarter
        WHERE shares IS NOT NULL AND filing_date IS NOT NULL AND basis_session IS NOT NULL
        UNION ALL
        SELECT ex_date, ticker, new_shares, old_shares, '' FROM long_split
        UNION ALL
        SELECT ex_date, ticker, new_shares, old_shares, '' FROM split_event
        UNION ALL
        SELECT '', ticker, COALESCE(cik, ''), '', '' FROM (SELECT ticker, cik, MAX(fetched_at) FROM company GROUP BY ticker);";

    static readonly string Funds = $"SELECT session_date, series, close FROM market_bar WHERE series IN ({string.Join(", ", GicsSectors.Funds.Values.Order(StringComparer.Ordinal).Select(fund => $"'{fund}'"))});";

    readonly Dictionary<string, ulong> facts = new(StringComparer.Ordinal);
    readonly Dictionary<string, ulong> releases = new(StringComparer.Ordinal);
    readonly Dictionary<string, ulong> sizes = new(StringComparer.Ordinal);
    readonly Dictionary<string, ulong> funds = new(StringComparer.Ordinal);
    readonly string version;

    VerdictFacts(string version) => this.version = version;

    public static async Task<VerdictFacts> ReadAsync(string databaseFile, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);

        var newest = (await EquityBrief.Data.ReleaseReadings.CompleteVersionsAsync(connection, null, cancellation)).FirstOrDefault();
        var cutoff = await EquityBrief.Data.ReleaseReadings.CutoffAsync(connection, newest, cancellation);
        var held = new VerdictFacts(FormattableString.Invariant($"{newest} read to {cutoff:yyyy-MM-dd}"));

        await AddAsync(connection, Facts, held.facts, cancellation);
        await AddAsync(connection, Sizes, held.sizes, cancellation);
        await AddAsync(connection, Funds, held.funds, cancellation);

        foreach (var (filer, filed) in await EquityBrief.Data.ReleaseReadings.ForLedgerAsync(connection, newest, cancellation))
        {
            foreach (var one in filed)
            {
                Add(held.releases, one.Accepted.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), FormattableString.Invariant($"{filer}|{one.Accepted:O}|{one.Answer?.Results}|{one.Answer?.Outlook}|{one.Answer?.Tone}|{one.Answer?.Demand}"));
            }
        }

        return held;
    }

    public string FactsTo(DateOnly to) => $"{To(facts, to)}, releases {version}: {To(releases, to)}";

    public string SizesTo(DateOnly to) => To(sizes, to);

    public string FundsTo(DateOnly to) => To(funds, to);

    static async Task AddAsync(SqliteConnection connection, string sql, Dictionary<string, ulong> held, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(cancellation);
        var row = new StringBuilder();

        while (await reader.ReadAsync(cancellation))
        {
            row.Clear();

            for (var at = 0; at < reader.FieldCount; at++)
            {
                row.Append(reader.GetString(at)).Append('|');
            }

            Add(held, reader.GetString(0), row.ToString());
        }
    }

    static void Add(Dictionary<string, ulong> held, string day, string row)
    {
        Span<byte> hash = stackalloc byte[32];

        SHA256.HashData(Encoding.UTF8.GetBytes(row), hash);
        held[day] = unchecked(held.GetValueOrDefault(day) + BitConverter.ToUInt64(hash));
    }

    static string To(Dictionary<string, ulong> held, DateOnly to)
    {
        var last = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var sum = 0UL;

        foreach (var (day, one) in held)
        {
            sum = unchecked(sum + (string.CompareOrdinal(day, last) <= 0 ? one : 0UL));
        }

        return sum.ToString("x16", CultureInfo.InvariantCulture);
    }
}

// Everything the sums read for one index, said part by part through a session: each rule's registration with its code version,
// its plan or exit, each stock's prices as they traded and its volumes, its spans, its report days and its sector, the index's
// setups, its fund, its market series, the Treasury bills, each pick's stored beta, the filings' facts, what each company's size is
// read from and the builds and pulls of the long history. A price restated for a dividend or a split paid since is the same price as
// it traded, so neither moves a line. The sources the sums work with are said by the suite's own hash of them, so any change to one
// works every line again.
// see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand
// see: A sums line's opens, highs and lows are compared a month at a time to within the rounding a dividend leaves
public sealed class VerdictInputs
{
    readonly string index;
    readonly DateOnly newest;
    readonly AccountSettings settings;
    readonly IReadOnlyList<SweepName> names;
    readonly IReadOnlyList<RegisterRow> live;
    readonly IReadOnlyList<(string Family, string Rule)> books;
    readonly IReadOnlyDictionary<string, bool> rebuilt;
    readonly IReadOnlyList<(DateOnly Session, decimal Close)> fund;
    readonly IReadOnlyList<(DateOnly Session, decimal Close)> market;
    readonly IReadOnlyDictionary<DateOnly, double> vix;
    readonly IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills;
    readonly VerdictSectorMap sectors;
    readonly string filter;
    readonly string builds;
    readonly string pulls;
    readonly IReadOnlyList<(string Family, DateOnly Session, string Plan)> setups;
    readonly VerdictFacts facts;
    readonly Dictionary<(string Part, DateOnly To), string> said = [];

    VerdictInputs(
        string index,
        DateOnly newest,
        AccountSettings settings,
        IReadOnlyList<SweepName> names,
        IReadOnlyList<RegisterRow> live,
        IReadOnlyList<(string Family, string Rule)> books,
        IReadOnlyDictionary<string, bool> rebuilt,
        IReadOnlyList<(DateOnly Session, decimal Close)> fund,
        IReadOnlyList<(DateOnly Session, decimal Close)> market,
        IReadOnlyDictionary<DateOnly, double> vix,
        IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills,
        VerdictSectorMap sectors,
        string filter,
        string builds,
        string pulls,
        IReadOnlyList<(string Family, DateOnly Session, string Plan)> setups,
        VerdictFacts facts)
    {
        (this.index, this.newest, this.settings, this.names, this.live, this.books, this.rebuilt) = (index, newest, settings, names, live, books, rebuilt);
        (this.fund, this.market, this.vix, this.bills, this.sectors, this.filter, this.builds, this.pulls) = (fund, market, vix, bills, sectors, filter, builds, pulls);
        (this.setups, this.facts) = (setups, facts);
    }

    public DateOnly Newest => newest;

    const string Setups = @"
        SELECT family, session_date, ticker, entry, stop, target, trail, cap, company_value FROM long_setup WHERE index_code = $index AND live_pass = 1 AND session_date < $standing
        UNION ALL
        SELECT family, session_date, ticker, entry, stop, target, trail, cap, company_value FROM long_setup WHERE index_code = $index AND live_pass = 1 AND session_date >= $standing
        UNION ALL
        SELECT family, session_date, ticker, entry, stop, target, trail, cap, company_value FROM setup WHERE index_code = $index AND live_pass = 1 AND session_date >= $standing
        ORDER BY family, session_date, ticker, entry;";

    // Every finished pull and purge of the pulled years. A pull's rows are only ever added whole or taken out whole, so its run
    // says what they hold.
    const string Pulls = "SELECT stage, MAX(run_id), COUNT(*) FROM run_log WHERE outcome <> 'failed' AND (stage LIKE 'history-pull%' OR stage = 'history-purge') GROUP BY stage ORDER BY stage;";

    // The newest finished run of each step that builds the long history or the ledger's history of the index.
    const string Builds = @"
        SELECT stage, MAX(substr(run_id, length(run_id) - 15)) FROM run_log
        WHERE outcome = 'ok' AND (stage IN ('long-members', 'long-prices', 'long-facts', 'long-ledger', 'long-fill', 'filing-text')
            OR (stage IN ('ledger-build', 'ledger-build-long') AND run_id LIKE stage || '-' || $index || '-%'))
        GROUP BY stage ORDER BY stage;";

    public static async Task<VerdictInputs> ReadAsync(
        string databaseFile,
        string index,
        DateOnly newest,
        AccountSettings settings,
        IReadOnlyList<RegisterRow> live,
        IReadOnlyList<(string Family, string Rule)> books,
        IReadOnlyDictionary<string, bool> rebuilt,
        IReadOnlyList<(DateOnly Session, decimal Close)> fund,
        IReadOnlyList<(DateOnly Session, decimal Close)> market,
        IReadOnlyDictionary<DateOnly, double> vix,
        IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills,
        VerdictSectorMap sectors,
        VerdictFacts facts,
        Action<string> progress,
        CancellationToken cancellation)
    {
        var read = await new LongHistoryReader(databaseFile).ReadAsync(index, newest, progress, cancellation);
        var filter = index == WalkForwardTester.LargeIndex && await WalkForwardTester.OpenVersionAsync(databaseFile, cancellation) is { } open
            ? Hash(open.Version + "|" + System.Text.Json.JsonSerializer.Serialize(open.Settings))
            : "none";

        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);

        async Task<List<T>> RowsAsync<T>(string sql, Func<SqliteDataReader, T> of)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = sql;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$standing", Text(LongLedger.StandingFrom));

            var rows = new List<T>();

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                rows.Add(of(reader));
            }

            return rows;
        }

        var setups = await RowsAsync(Setups, reader => (
            reader.GetString(0),
            Day(reader.GetString(1)),
            string.Join('|', Enumerable.Range(1, 8).Select(at => reader.IsDBNull(at) ? string.Empty : Convert.ToString(reader.GetValue(at), CultureInfo.InvariantCulture)))));
        var builds = await RowsAsync(Builds, reader => reader.GetString(0) + " " + reader.GetString(1));
        var pulls = await RowsAsync(Pulls, reader => reader.GetString(1) + " " + reader.GetInt64(2).ToString(CultureInfo.InvariantCulture));

        return new VerdictInputs(
            index,
            newest,
            settings,
            [.. read.Names.OrderBy(name => name.Ticker, StringComparer.Ordinal).ThenBy(name => name.Bars.Length == 0 ? DateOnly.MinValue : name.Bars[0].Session)],
            live,
            books,
            rebuilt,
            fund,
            market,
            vix,
            bills,
            sectors,
            filter,
            Hash(string.Join(';', builds)),
            Hash(string.Join(';', pulls)),
            setups,
            facts);
    }

    // Each stock's opens, highs and lows as they traded, a month at a time through a session, which every line but a rule's live
    // account reads beside its closes.
    public string Months(DateOnly to) => Once("months", to, day => VerdictPrices.Months(names, day));

    // The stored beta of each pick a line closed, by its night and stock, none where the store holds none and the beta is worked
    // from the stored prices.
    public static string Betas(IEnumerable<((DateOnly Night, string Ticker) Pick, double? Stored)> picks) =>
        Hash(string.Join('\n', picks.OrderBy(one => one.Pick.Night).ThenBy(one => one.Pick.Ticker, StringComparer.Ordinal).Select(one => FormattableString.Invariant($"{one.Pick.Night:yyyy-MM-dd}|{one.Pick.Ticker}|{one.Stored:R}"))));

    // What a half of a rule's record stands on through a session, or through the newest where it was not walked, with the betas
    // stored for its closed picks. Both halves are read off a walk of the long history, whose costs read every company's size; the
    // half to 2018 and a book wait for the long ledger's rebuild too.
    public string OfHalf(string family, string half, DateOnly? through, string betas)
    {
        var to = through ?? newest;
        var book = VerdictSums.IsBook(family);

        return VerdictBasis.Say(
        [
            ("code", VerdictCode.Sources),
            ("registration", RuleOf(family)),
            ("plan", book ? Exit(family) : "the registration's"),
            ("account", AccountOf(VerdictSums.Account)),
            .. through is null ? [("newest session", Text(newest))] : Array.Empty<(string, string)>(),
            ("long history", (half == VerdictHalf.Long || book ? rebuilt.GetValueOrDefault(family) ? "rebuilt " : "being rebuilt " : string.Empty) + builds),
            ("pulls", pulls),
            ("prices", Once("prices", to, Prices)),
            ("volumes", VolumesTo(to)),
            ("members", Once("members", to, Members)),
            ("setups", Once("setups " + family, to, _ => SetupsOf(family, to))),
            ("fund", FundTo(to)),
            ("market", MarketTo(to)),
            ("bills", BillsTo(to)),
            ("betas", betas),
            ("facts", facts.FactsTo(to)),
            ("sizes", facts.SizesTo(to)),
            .. book ? [("sector funds", facts.FundsTo(to))] : Array.Empty<(string, string)>(),
            .. family == SetupFamilies.Pullback ? [("price checks", filter)] : Array.Empty<(string, string)>(),
        ]);
    }

    // What a rule's live account stands on: its trades, its value at each close and its fund beside it, as Accounts walks them.
    public string OfLive(string family, PaperWorked worked)
    {
        if (worked.Views.FirstOrDefault(view => view.Family == family && view.Standing == PaperAccountView.Live) is not { Walk: { } walk })
        {
            return VerdictBasis.Say([("code", VerdictCode.Sources), ("registration", RuleOf(family)), ("account", AccountOf(settings)), ("newest session", Text(newest))]);
        }

        return VerdictBasis.Say(
        [
            ("code", VerdictCode.Sources),
            ("registration", RuleOf(family)),
            ("account", AccountOf(settings)),
            ("trades", Hash(string.Join('\n', walk.Trades.Select(Trade)))),
            ("closes", Hash(walk.Values.Select(one => (one.Session, Statistic.FromPrice(one.Value))))),
            ("fund", Hash(worked.FundCloses.OrderBy(one => one.Key).Select(one => (one.Key, Statistic.FromPrice(one.Value))))),
            ("bills", BillsTo(newest)),
        ]);
    }

    // What a rule's revisions stand on: its registrations, retired and standing, what its accounts bought under each and the picks
    // they bought none of, the past stocks of both a changed plan is walked over, and the session the walk of a plan against the
    // one before it ends on.
    public string OfRevisions(string family, RevisionsRead? read) => VerdictBasis.Say(
    [
        ("code", VerdictCode.Sources),
        ("registration", RuleOf(family)),
        ("revisions", Hash(string.Join('\n', (read?.Source.Revisions ?? []).Select(one => one.ToString())))),
        ("trades", Rows(read?.Trades.SelectMany(revision => revision.Value.Select(one => FormattableString.Invariant($"{revision.Key}|{one.Trade}|{one.Result:R}"))))),
        ("picks not bought", Rows(read?.Unbought.Select(row => FormattableString.Invariant($"{row.Listed:yyyy-MM-dd}|{row.Ticker}|{row.Order.Json()}|{row.Why}|{row.WhyOn:yyyy-MM-dd}")))),
        ("past stocks", Rows(read?.Past.Select(one => FormattableString.Invariant($"{one.Key.Listed:yyyy-MM-dd}|{one.Key.Ticker}|{one.Value.Entry:R}|{one.Value.Stop:R}|{one.Value.Target:R}|{one.Value.Trail:R}|{one.Value.Cap}|{one.Value.CompanyValue:R}")))),
        ("account", AccountOf(settings)),
        ("pulls", pulls),
        ("prices", Once("prices", newest, Prices)),
        ("volumes", VolumesTo(newest)),
        ("newest session", Text(newest)),
    ]);

    // Rows a line read, by how many there are and what they hold, in whatever order they were read.
    static string Rows(IEnumerable<string>? rows) =>
        rows?.Order(StringComparer.Ordinal).ToArray() is { } held ? FormattableString.Invariant($"{held.Length} ") + Hash(string.Join('\n', held)) : "none";

    // What the AI stock picker's accounts stand on, one set of words for each account's own line, with the betas stored for its
    // picks and every stock's typical daily move on its nights.
    public string OfPicker(PickerWalked account, string betas, string typicals) => VerdictBasis.Say(
    [
        ("code", VerdictCode.Sources),
        ("account", AccountOf(settings)),
        ("picks", Hash(string.Join('\n', account.Picks.Select(pick => FormattableString.Invariant($"{pick.Night:yyyy-MM-dd}|{pick.Ticker}|{pick}"))))),
        ("trades", Hash(string.Join('\n', account.Walk.Trades.Select(Trade)))),
        ("closes", Hash(account.Walk.Values.Select(one => (one.Session, Statistic.FromPrice(one.Value))))),
        ("pulls", pulls),
        ("prices", Once("prices", newest, Prices)),
        ("members", Once("members", newest, Members)),
        ("typical moves", typicals),
        ("fund", FundTo(newest)),
        ("market", MarketTo(newest)),
        ("bills", BillsTo(newest)),
        ("betas", betas),
        ("newest session", Text(newest)),
    ]);

    // Every stock's typical daily move on each night, as the store holds it.
    public static string Typicals(IEnumerable<(DateOnly Night, IReadOnlyDictionary<string, double> Moves)> nights) =>
        Hash(string.Join('\n', nights.OrderBy(one => one.Night).SelectMany(one => one.Moves.OrderBy(move => move.Key, StringComparer.Ordinal).Select(move => FormattableString.Invariant($"{one.Night:yyyy-MM-dd}|{move.Key}|{move.Value:R}")))));

    // What the changes a monthly run passed on the index stand on, through a session: each with the registration that holds it
    // and today's rule of its family beside it, and the betas stored for their closed picks.
    public string OfChanges(IReadOnlyList<LoopPass> passes, IReadOnlyList<RegisterRow> standing, DateOnly? through, string betas)
    {
        var to = through ?? newest;
        var held = standing.Where(row => passes.Any(pass => LoopPass.Of(pass.Family, row.Parameters, passes) is not null));

        return VerdictBasis.Say(
        [
            ("code", VerdictCode.Sources),
            ("changes", Hash(string.Join('\n', passes.Select(pass => $"{pass.Family}|{pass.Run}|{pass.Proposal}")))),
            ("registration", Hash(string.Join('\n', held.Concat(live).Select(Registered)))),
            .. through is null ? [("newest session", Text(newest))] : Array.Empty<(string, string)>(),
            ("long history", builds),
            ("pulls", pulls),
            ("prices", Once("prices", to, Prices)),
            ("volumes", VolumesTo(to)),
            ("members", Once("members", to, Members)),
            ("setups", Once("setups", to, _ => SetupsOf(null, to))),
            ("fund", FundTo(to)),
            ("market", MarketTo(to)),
            ("bills", BillsTo(to)),
            ("betas", betas),
            ("facts", facts.FactsTo(to)),
            ("sector funds", facts.FundsTo(to)),
            ("price checks", filter),
        ]);
    }

    string RuleOf(string family) =>
        Hash(string.Join('\n', live.Where(row => books.Any(book => book.Family == family)
            ? books.Any(book => book.Family == family && book.Rule == row.Candidate)
            : PriceFamilyOf(row) == family).OrderBy(row => row.Id).Select(Registered)));

    // The price family a live rule's registration walks on the index, as the test of the buy and sell points reads it.
    string? PriceFamilyOf(RegisterRow row) => CandidateEvaluators.Find(row.Evaluator) switch
    {
        DipCandidate dip => dip.Index == index ? Core.Loop.PlanPoints.DipName : null,
        IndexRuleCandidate rule => rule.Index == index ? rule.SetupFamily : null,
        FamilyRuleEvaluator rule => index == WalkForwardTester.LargeIndex ? rule.Family : null,
        SwingFilterRule => index == WalkForwardTester.LargeIndex ? SetupFamilies.Pullback : null,
        _ => null,
    };

    static string Registered(RegisterRow row) => FormattableString.Invariant($"{row.Id}|{row.Candidate}|{row.Evaluator}|{row.EvaluatorVersion}|{row.Parameters}");

    string Exit(string family)
    {
        var exit = Core.Loop.BookExits.Of(family, index);

        return Hash(exit.ToString()!);
    }

    static string AccountOf(AccountSettings account) => FormattableString.Invariant($"${account.Size:0.##} at {account.RiskPercent:0.####}% a trade and {account.PositionCap:0.####}% in one stock");

    static string Trade(PaperTaken one) => FormattableString.Invariant($"{one.Trade}|{one.Shares}|{one.Skipped}|{one.LeftOut}");

    string BillsTo(DateOnly to) => Once("bills", to, _ => Hash(bills.Where(one => one.Session <= to).Select(one => (one.Session, one.ThreeMonth))));

    string FundTo(DateOnly to) => Once("fund", to, _ => Hash(fund.Where(one => one.Session <= to).Select(one => (one.Session, Statistic.FromPrice(one.Close)))));

    // The index's own series and the VIX.
    string MarketTo(DateOnly to) => Once("market", to, _ => Hash(market.Where(one => one.Session <= to).Select(one => (one.Session, Statistic.FromPrice(one.Close)))) + " " + Hash(vix.Where(one => one.Key <= to).OrderBy(one => one.Key).Select(one => (one.Key, one.Value))));

    string VolumesTo(DateOnly to) => Once("volumes", to, day => VerdictPrices.Volumes(names, day));

    string Once(string part, DateOnly to, Func<DateOnly, string> work) =>
        said.TryGetValue((part, to), out var held) ? held : said[(part, to)] = work(to);

    // Each stock's closes as they traded through a session.
    string Prices(DateOnly to)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> bar = stackalloc byte[12];

        foreach (var name in names)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(name.Ticker + "\n"));

            foreach (var one in name.Bars)
            {
                if (one.Session > to)
                {
                    break;
                }

                BitConverter.TryWriteBytes(bar, one.Session.DayNumber);
                BitConverter.TryWriteBytes(bar[4..], (long)(decimal.Round(one.RawClose == 0m ? one.Close : one.RawClose, 4) * 10000m));
                hash.AppendData(bar);
            }
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset())[..16];
    }

    // Each stock's spans in the index, its report days, its splits and its sector, through a session.
    string Members(DateOnly to) => Hash(string.Join('\n', names.Select(name => string.Join(
        '|',
        name.Ticker,
        string.Join(',', name.Spans.Where(span => span.Joined is not { } joined || joined <= to).Select(span => Text(span.Joined) + ">" + (span.Left is { } left && left <= to ? Text(left) : string.Empty))),
        string.Join(',', name.Prints.Where(day => day <= to).Select(Text)),
        string.Join(',', name.Surprises.Where(one => one.EventDate <= to).Select(one => FormattableString.Invariant($"{one.EventDate:yyyy-MM-dd} {one.Percent:R}"))),
        string.Join(',', name.Splits.Where(one => one.Day <= to).Select(one => FormattableString.Invariant($"{one.Day:yyyy-MM-dd} {one.Ratio:R}"))),
        sectors.On(name.Ticker, to)))));

    string SetupsOf(string? family, DateOnly to)
    {
        var held = setups.Where(one => (family is null || one.Family == family) && one.Session <= to).Select(one => one.Plan).ToArray();

        return FormattableString.Invariant($"{held.Length} ") + Hash(string.Join('\n', held));
    }

    static string Hash(IEnumerable<(DateOnly Session, double Value)> values) =>
        Hash(string.Join('\n', values.Select(one => FormattableString.Invariant($"{one.Session.DayNumber} {one.Value:R}"))));

    static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    static string Text(DateOnly? day) => day is { } held ? Text(held) : string.Empty;

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
