using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// The old results of past years left out of whatever draws a page: each table holding any is read through a view of the same name
// without them, or with the columns they stand in emptied. The views stand in the connection and nowhere in the store, whose
// rows all stay.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
public sealed partial class PaperReads
{
    // How a row states when it was worked: by the name of its run, which carries the run's start, by a day or by an instant.
    public enum StatedBy
    {
        Run,
        Day,
        Instant,
    }

    // What a card copied when it was written, by the table holding the result it copied.
    public sealed record CopiedFrom(string Table, string Worked, StatedBy Form);

    // A table past results stand in, the column stating when each was worked, and which stored past setups it counts. Where only
    // some of its rows are a past test's, what tells them; where a row holds more than the result, the columns emptied in its
    // place; and where the row copies a result worked before it, where that result stands.
    public sealed record PastResults(string Table, string Worked, StatedBy Form, PastSetupsRead Over = PastSetupsRead.None)
    {
        public string? Only { get; init; }

        public IReadOnlyList<string> Emptied { get; init; } = [];

        public CopiedFrom? Copied { get; init; }

        // Where a row filled in later names, in a key of its own, the run that worked it.
        public string? Key { get; init; }
    }

    const string OfThePicker = "family LIKE 'the AI stock picker%'";

    // The third half the sums store is a strategy's own paper account since it started running.
    const string OverPastYears = "half <> 'live'";

    // The AI stock picker's rows of the stops' test read its own ended trades since its first night.
    const string OverItsRules = "family <> '" + StopVariants.Picker + "'";

    // An idea tested over every stock of every past day, and a search over the long history, each read by its own walk of the prices.
    static string CountsNoSetup => $"(IFNULL(family, '') IN ({string.Join(", ", OldResults.OverEveryStock.Select(family => $"'{family}'"))}) OR IFNULL(source_key, '') LIKE 'long_search|%')";

    public static IReadOnlyList<PastResults> OfAPastTest { get; } =
    [
        new("book_record", "run_id", StatedBy.Run),
        new("buy_range_width", "run_id", StatedBy.Run, PastSetupsRead.Both),
        new("decision_card", "session_date", StatedBy.Day) { Emptied = ["record"], Copied = new("rule_record", "recorded_at", StatedBy.Instant) },
        new("decision_card", "session_date", StatedBy.Day, PastSetupsRead.Both) { Emptied = ["alternative"], Copied = new("plan_point", "run_id", StatedBy.Run) },
        new("decision_card", "session_date", StatedBy.Day, PastSetupsRead.Since2019) { Emptied = ["score_rank", "similar"], Copied = new("loop_model", "run_id", StatedBy.Run) },
        new("fill_odds", "run_id", StatedBy.Run, PastSetupsRead.Both),
        new("ledger_summary", "refreshed_at", StatedBy.Instant, PastSetupsRead.Since2019),
        new("long_reading", "run_id", StatedBy.Run),
        new("long_search", "run_id", StatedBy.Run),
        new("loop_alarm", "reference", StatedBy.Run, PastSetupsRead.Since2019),
        new("loop_finding", "run_id", StatedBy.Run, PastSetupsRead.Since2019),
        new("loop_link", "run_id", StatedBy.Run, PastSetupsRead.Since2019),
        new("loop_model", "run_id", StatedBy.Run, PastSetupsRead.Since2019),
        new("loop_pooled", "run_id", StatedBy.Run),
        new("loop_proposal", "run_id", StatedBy.Run, PastSetupsRead.Since2019),
        new("loop_reading", "run_id", StatedBy.Run, PastSetupsRead.Since2019),
        new("loop_reference", "run_id", StatedBy.Run, PastSetupsRead.Since2019),
        new("loop_rule", "run_id", StatedBy.Run),
        new("loop_rule_unit", "run_id", StatedBy.Run),
        new("loop_rule_year", "run_id", StatedBy.Run),
        new("loop_run", "run_id", StatedBy.Run),
        new("loop_test", "run_id", StatedBy.Run, PastSetupsRead.Since2019),
        new("notebook", "run_id", StatedBy.Run) { Key = "source_key", Only = $"tested_on IS NOT NULL AND {CountsNoSetup}" },
        new("notebook", "run_id", StatedBy.Run, PastSetupsRead.Since2019) { Key = "source_key", Only = "tested_on IS NOT NULL AND source = 'the monthly run'" },
        new("notebook", "run_id", StatedBy.Run, PastSetupsRead.Both) { Key = "source_key", Only = $"tested_on IS NOT NULL AND source <> 'the monthly run' AND NOT {CountsNoSetup}" },
        new("partner_cell", "run_id", StatedBy.Run),
        new("partner_run", "run_id", StatedBy.Run),
        new("picker_past_case", "run_id", StatedBy.Run),
        new("picker_rule", "written_at", StatedBy.Instant),
        new("picker_version", "written_at", StatedBy.Instant) { Emptied = ["tested"] },
        new("plan_odds", "written_at", StatedBy.Instant, PastSetupsRead.Both),
        new("plan_point", "run_id", StatedBy.Run, PastSetupsRead.Both),
        new("promotion_case", "run_id", StatedBy.Run),
        new("promotion_case_words", "run_id", StatedBy.Run),
        new("release_answer_edge", "run_id", StatedBy.Run, PastSetupsRead.Since2019),
        new("research_failure", "run_id", StatedBy.Run, PastSetupsRead.To2018) { Only = "population = 'early'" },
        new("review", "run_id", StatedBy.Run) { Only = OfThePicker },
        new("review", "run_id", StatedBy.Run, PastSetupsRead.Both) { Only = "NOT " + OfThePicker },
        new("stop_day", "run_id", StatedBy.Run) { Only = OverItsRules },
        new("sweep_answer", "recorded_at", StatedBy.Instant) { Emptied = ["answer", "trades", "edge", "year_edges", "without_largest", "settings_read", "meeting", "luck", "tester_run", "adjusted", "tester_passed"] },
        new("take_profit_day", "run_id", StatedBy.Run),
        new("verdict_account", "run_id", StatedBy.Run) { Only = OverPastYears },
        new("verdict_market", "run_id", StatedBy.Run) { Only = OverPastYears },
        new("verdict_trade", "run_id", StatedBy.Run) { Only = OverPastYears },
        new("verdict_week", "run_id", StatedBy.Run) { Only = OverPastYears },
        new("verdict_year", "run_id", StatedBy.Run) { Only = OverPastYears },
    ];

    // Later than any stamp, day or instant a row states.
    const string NoneCounts = "~";

    static readonly string[] Indexes = [QualityRule.LargeIndex, FundHoldings.MidCapIndex, FundHoldings.SmallCapIndex];

    // What a table's row must hold to be of no old result, its row kept whole where it is no past test's.
    static IEnumerable<string> KeptFromOld(IReadOnlyList<RunningSetting> running, string table, IReadOnlySet<string> columns) =>
        OldResults.Now is null
            ? []
            : OfAPastTest.Where(rows => rows.Table == table && rows.Emptied.Count == 0 && columns.Contains(rows.Worked))
                .Select(rows => Counts(running, rows, columns) is var counts && rows.Only is { } only ? $"CASE WHEN {only} THEN {counts} ELSE 1 END" : counts);

    // The columns of a table read empty where the result in them is old, each with what lets it stand.
    static IReadOnlyDictionary<string, string> EmptiedOfOld(IReadOnlyList<RunningSetting> running, string table, IReadOnlySet<string> columns)
    {
        var emptied = new Dictionary<string, string>(StringComparer.Ordinal);

        if (OldResults.Now is not null)
        {
            foreach (var rows in OfAPastTest.Where(rows => rows.Table == table && columns.Contains(rows.Worked)))
            {
                foreach (var column in rows.Emptied.Where(columns.Contains))
                {
                    emptied[column] = Counts(running, rows, columns);
                }
            }
        }

        return emptied;
    }

    static string Counts(IReadOnlyList<RunningSetting> running, PastResults rows, IReadOnlySet<string> columns)
    {
        var own = $"{StampOf(rows.Key is { } key ? $"COALESCE(kept.{key}, kept.{rows.Worked})" : "kept." + rows.Worked, rows.Form)} >= {FromOf(running, rows.Form, rows.Over, "kept.", columns)}";

        // A copy counts where the result it copied does, worked on or before the day it was copied.
        return rows.Copied is not { } copied
            ? own
            : $"{own} AND EXISTS (SELECT 1 FROM main.{copied.Table} AS worked WHERE worked.index_code = kept.index_code AND worked.family = kept.family"
                + $" AND {StampOf("worked." + copied.Worked, copied.Form)} >= {FromOf(running, copied.Form, rows.Over, "kept.", columns)}"
                + $" AND {DayOf("worked." + copied.Worked, copied.Form)} <= kept.{rows.Worked})";
    }

    // A run's name carries its start after its words, at the first capital T of it.
    static string StampOf(string column, StatedBy form) =>
        form == StatedBy.Run ? $"CASE WHEN instr({column}, 'T') > 8 THEN substr({column}, instr({column}, 'T') - 8, 15) ELSE '' END" : $"IFNULL({column}, '')";

    static string DayOf(string column, StatedBy form) =>
        form == StatedBy.Run
            ? $"substr({column}, instr({column}, 'T') - 8, 4) || '-' || substr({column}, instr({column}, 'T') - 4, 2) || '-' || substr({column}, instr({column}, 'T') - 2, 2)"
            : $"substr({column}, 1, 10)";

    // The instant from which a table's rows count, as its own column states one: the index's and the strategy's where it names
    // them, and the latest of them where it names none.
    static string FromOf(IReadOnlyList<RunningSetting> running, StatedBy form, PastSetupsRead over, string prefix, IReadOnlySet<string> columns)
    {
        string? index = columns.Contains("index_code") ? prefix + "index_code" : null;
        string? strategy = columns.Contains("family") ? prefix + "family" : null;
        string[] strategies = [.. running.Select(one => one.Strategy).Distinct(StringComparer.Ordinal)];

        string Of(string[] indexes, string family) =>
            indexes.Select(one => OldResults.From(one, family, over)).ToArray() is var each && each.Any(one => one is null) ? NoneCounts : Stated(each.Max()!.Value, form);

        var other = Of(Indexes, string.Empty);
        var cases = new List<string>();

        foreach (var (named, indexes) in index is null ? [(null, Indexes)] : Indexes.Select(one => ((string?)one, new[] { one })))
        {
            var ofIndex = Of(indexes, string.Empty);
            var on = named is null ? null : $"{index} = '{named}'";

            cases.AddRange(strategy is null
                ? []
                : strategies.Select(one => (Name: one, From: Of(indexes, one))).Where(one => one.From != ofIndex)
                    .Select(one => $"WHEN {(on is null ? string.Empty : on + " AND ")}{strategy} = '{one.Name}' THEN '{one.From}'"));

            if (on is not null && ofIndex != other)
            {
                cases.Add($"WHEN {on} THEN '{ofIndex}'");
            }
        }

        return cases.Count == 0 ? $"'{other}'" : $"CASE {string.Join(' ', cases)} ELSE '{other}' END";
    }

    static string Stated(DateTimeOffset at, StatedBy form) => form switch
    {
        StatedBy.Run => at.UtcDateTime.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture),
        StatedBy.Day => SessionZones.NewYorkDay(at).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
    };

    const string HoldsARunLog = "SELECT COUNT(*) FROM main.sqlite_master WHERE type = 'table' AND name = 'run_log';";

    const string RunsNamed = @"
        SELECT run_id, stage, started_at, ended_at, outcome, detail
        FROM main.run_log WHERE run_id >= $from AND run_id < $from || '~' ORDER BY started_at;";

    // What the run log says of past results as of an instant: each time an index's past setups were worked whole since the tests were
    // corrected, and the monthly run new results come after.
    public static PastResultsHeld PastResultsOn(SqliteConnection connection, DateTimeOffset at)
    {
        var held = Counted(connection, HoldsARunLog) > 0;

        (string Run, string Stage, DateTimeOffset Started, bool Ended, bool Ok, string Detail)[] Runs(string named)
        {
            if (!held)
            {
                return [];
            }

            using var command = connection.CreateCommand();

            command.CommandText = RunsNamed;
            command.Parameters.AddWithValue("$from", named);

            var rows = new List<(string, string, DateTimeOffset, bool, bool, string)>();

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                rows.Add((
                    reader.GetString(0),
                    reader.GetString(1),
                    DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                    !reader.IsDBNull(3),
                    !reader.IsDBNull(4) && reader.GetString(4) == "ok",
                    reader.IsDBNull(5) ? string.Empty : reader.GetString(5)));
            }

            return [.. rows.Where(row => row.Item3 <= at)];
        }

        // The builds that wrote every session of a span as long as any built before it: one of a month or a year is a trial, and one
        // that finds sessions standing leaves them as they were worked.
        DateTimeOffset[] Whole(string named)
        {
            var corrected = RunningSetting.StartOf(OldResults.TestsCorrected);
            var whole = new List<DateTimeOffset>();
            string? first = null;
            string? last = null;

            foreach (var row in Runs(named).Where(row => row is { Ended: true, Ok: true }))
            {
                if (SpanWorked().Match(row.Detail) is not { Success: true } span)
                {
                    continue;
                }

                var (from, to) = (span.Groups["from"].Value, span.Groups["to"].Value);

                (first, last) = (first is null || string.CompareOrdinal(from, first) < 0 ? from : first, last is null || string.CompareOrdinal(to, last) > 0 ? to : last);

                if (row.Started >= corrected && (from, to) == (first, last) && span.Groups["worked"].Value == span.Groups["held"].Value)
                {
                    whole.Add(row.Started);
                }
            }

            return [.. whole];
        }

        var sums = Runs(SumsRuns).Where(row => row.Ended).Select(row => row.Started).ToArray();
        var months = Runs(MonthlyRunState.RunPrefix);

        return new PastResultsHeld(
            [.. Indexes.Select(index => new PastSetupsBuilt(index, Whole($"ledger-build-{index}-"), Whole($"ledger-build-long-{index}-")))],
            OldResults.ComingOf(
                SessionZones.NewYorkDay(at),
                run => months.Where(row => MonthlyRunState.MonthOf(row.Run) == run.ToString("yyyy-MM", CultureInfo.InvariantCulture)).Select(row => (DateTimeOffset?)row.Started).FirstOrDefault(),
                began => sums.Any(one => one >= began)));
    }

    const string SumsRuns = "verdict-sums-";

    [GeneratedRegex(@" over (?<from>\d{4}-\d{2}-\d{2}) to (?<to>\d{4}-\d{2}-\d{2}),.*? (?<worked>\d+) session\(s\) (?:written|read) of the (?<held>\d+)\b", RegexOptions.CultureInvariant)]
    private static partial Regex SpanWorked();
}
