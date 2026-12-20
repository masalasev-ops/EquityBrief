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

// Everything the sums read for one index, said part by part through a session: each rule's registration with its code version,
// its plan or exit, each stock's closes as they traded, its spans, its report days and its sector, the index's setups, its fund,
// its market series, the Treasury bills, the filings' facts and the builds of the long history. A close restated for a dividend
// or a split paid since is the same close as it traded, so neither moves a line. The sources the sums work with are said by the
// suite's own hash of them, so any change to one works every line again.
// see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand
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
    readonly string readings;
    readonly IReadOnlyList<(string Family, DateOnly Session, string Plan)> setups;
    readonly IReadOnlyList<(string Filed, long Facts)> facts;
    readonly IReadOnlyList<(string Session, long Rows)> betas;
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
        string readings,
        IReadOnlyList<(string Family, DateOnly Session, string Plan)> setups,
        IReadOnlyList<(string Filed, long Facts)> facts,
        IReadOnlyList<(string Session, long Rows)> betas)
    {
        (this.index, this.newest, this.settings, this.names, this.live, this.books, this.rebuilt) = (index, newest, settings, names, live, books, rebuilt);
        (this.fund, this.market, this.vix, this.bills, this.sectors, this.filter, this.builds, this.readings) = (fund, market, vix, bills, sectors, filter, builds, readings);
        (this.setups, this.facts, this.betas) = (setups, facts, betas);
    }

    const string Setups = @"
        SELECT family, session_date, ticker, entry, stop, target, trail, cap, company_value FROM long_setup WHERE index_code = $index AND live_pass = 1 AND session_date < $standing
        UNION ALL
        SELECT family, session_date, ticker, entry, stop, target, trail, cap, company_value FROM long_setup WHERE index_code = $index AND live_pass = 1 AND session_date >= $standing
        UNION ALL
        SELECT family, session_date, ticker, entry, stop, target, trail, cap, company_value FROM setup WHERE index_code = $index AND live_pass = 1 AND session_date >= $standing
        ORDER BY family, session_date, ticker, entry;";

    const string Facts = "SELECT filed, COUNT(*) FROM filed_fact GROUP BY filed ORDER BY filed;";

    const string LongFacts = "SELECT COUNT(*) FROM long_fact;";

    const string Betas = "SELECT session_date, COUNT(*) FROM session_reading WHERE index_code = $index GROUP BY session_date ORDER BY session_date;";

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
        var longFacts = await RowsAsync(LongFacts, reader => reader.GetInt64(0));
        var versions = await EquityBrief.Data.ReleaseReadings.CompleteVersionsAsync(connection, null, cancellation);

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
            FormattableString.Invariant($"{longFacts[0]} of the long history, releases read whole at {Hash(string.Join(',', versions))}"),
            setups,
            await RowsAsync(Facts, reader => (reader.GetString(0), reader.GetInt64(1))),
            await RowsAsync(Betas, reader => (reader.GetString(0), reader.GetInt64(1))));
    }

    // What a half of a rule's record stands on through a session, or through the newest where it was not walked.
    public string OfHalf(string family, string half, DateOnly? through)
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
            .. half == VerdictHalf.Long || book ? [("long history", (rebuilt.GetValueOrDefault(family) ? "rebuilt" : "being rebuilt") + " " + builds)] : Array.Empty<(string, string)>(),
            ("prices", Once("prices", to, Prices)),
            ("members", Once("members", to, Members)),
            ("setups", Once("setups " + family, to, _ => SetupsOf(family, to))),
            ("fund", Once("fund", to, _ => Hash(fund.Where(one => one.Session <= to).Select(one => (one.Session, Statistic.FromPrice(one.Close)))))),
            ("market", Once("market", to, _ => Hash(market.Where(one => one.Session <= to).Select(one => (one.Session, Statistic.FromPrice(one.Close)))) + " " + Hash(vix.Where(one => one.Key <= to).OrderBy(one => one.Key).Select(one => (one.Key, one.Value))))),
            ("bills", BillsTo(to)),
            ("betas", Once("betas", to, _ => Count(betas, to))),
            .. book ? [("facts", Count(facts, to) + ", " + readings)] : Array.Empty<(string, string)>(),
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

    // What a rule's revisions stand on: its registrations, retired and standing, what its account bought under each, and the
    // session the walk of a plan against the one before it ends on.
    public string OfRevisions(string family, PaperWorked worked)
    {
        var view = worked.Views.FirstOrDefault(one => one.Family == family && one.Standing == PaperAccountView.Live);
        var source = view is null ? null : worked.Sources.FirstOrDefault(one => one.Key == view.Key);

        return VerdictBasis.Say(
        [
            ("code", VerdictCode.Sources),
            ("registration", RuleOf(family)),
            ("revisions", Hash(string.Join('\n', (source?.Revisions ?? []).Select(one => one.ToString())))),
            ("trades", view?.Walk is { } walk ? Hash(string.Join('\n', walk.Trades.Select(Trade))) : "none"),
            ("account", AccountOf(settings)),
            ("newest session", Text(newest)),
        ]);
    }

    // What the AI stock picker's accounts stand on, one set of words for each account's own line.
    public string OfPicker(PickerWalked account) => VerdictBasis.Say(
    [
        ("code", VerdictCode.Sources),
        ("account", AccountOf(settings)),
        ("picks", Hash(string.Join('\n', account.Picks.Select(pick => FormattableString.Invariant($"{pick.Night:yyyy-MM-dd}|{pick.Ticker}|{pick}"))))),
        ("trades", Hash(string.Join('\n', account.Walk.Trades.Select(Trade)))),
        ("closes", Hash(account.Walk.Values.Select(one => (one.Session, Statistic.FromPrice(one.Value))))),
        ("prices", Once("prices", newest, Prices)),
        ("bills", BillsTo(newest)),
        ("newest session", Text(newest)),
    ]);

    // What the changes a monthly run passed on the index stand on, through a session: each with the registration that holds it
    // and today's rule of its family beside it.
    public string OfChanges(IReadOnlyList<LoopPass> passes, IReadOnlyList<RegisterRow> standing, DateOnly? through)
    {
        var to = through ?? newest;
        var held = standing.Where(row => passes.Any(pass => LoopPass.Of(pass.Family, row.Parameters, passes) is not null));

        return VerdictBasis.Say(
        [
            ("code", VerdictCode.Sources),
            ("changes", Hash(string.Join('\n', passes.Select(pass => $"{pass.Family}|{pass.Run}|{pass.Proposal}")))),
            ("registration", Hash(string.Join('\n', held.Concat(live).Select(Registered)))),
            .. through is null ? [("newest session", Text(newest))] : Array.Empty<(string, string)>(),
            ("prices", Once("prices", to, Prices)),
            ("members", Once("members", to, Members)),
            ("setups", Once("setups", to, _ => SetupsOf(null, to))),
            ("bills", BillsTo(to)),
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

    static string Count(IReadOnlyList<(string Day, long Rows)> held, DateOnly to)
    {
        var last = Text(to);

        return held.Where(one => string.CompareOrdinal(one.Day, last) <= 0).Sum(one => one.Rows).ToString(CultureInfo.InvariantCulture);
    }

    static string Hash(IEnumerable<(DateOnly Session, double Value)> values) =>
        Hash(string.Join('\n', values.Select(one => FormattableString.Invariant($"{one.Session.DayNumber} {one.Value:R}"))));

    static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    static string Text(DateOnly? day) => day is { } held ? Text(held) : string.Empty;

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
