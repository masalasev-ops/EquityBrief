using System.Collections.Concurrent;
using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// What a strategy's earlier settings picked, ordered, bought and sold, left out of whatever draws a page: each table holding any of
// it is read through a view of the same name without the rows listed before the first session of the settings running now. The
// views stand in the connection and nowhere in the store, whose rows all stay.
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public sealed partial class PaperReads
{
    // A table a setting's picks, orders and trades stand in, the column holding the night each was listed on, and the strategy
    // whose own step writes it where no column of it names one. A pick's reading for its card stands here with the pick: its odds,
    // its reviewer's line, the news read for its order, each check of its price and the account of its trade. Fundamentals keeps its
    // picks as the word its answer of each stock holds, so its night's answers stand here too.
    public sealed record ListedRows(string Table, string Listed, string? Strategy = null);

    public static IReadOnlyList<ListedRows> OfASetting { get; } =
    [
        new("account_fill", "session_date"),
        new("decision_card", "session_date"),
        new("dip_pick", "session_date", DipRule.Name),
        new("dip_trade", "session_date", DipRule.Name),
        new("family_pick", "session_date"),
        new("family_result", "session_date"),
        new("family_trade", "session_date"),
        new("fill_check", "listed"),
        new("heavyweight_holding", "entered_on", HeavyweightRule.Name),
        new("heavyweight_rule_holding", "entered_on", HeavyweightRule.Name),
        new("improving_result", "session_date", ImprovingRule.Name),
        new("improving_trade", "chosen_on", ImprovingRule.Name),
        new("index_family_pick", "session_date"),
        new("index_family_result", "session_date"),
        new("index_family_trade", "session_date"),
        new("index_heavyweight_holding", "entered_on", HeavyweightRule.Name),
        new("index_heavyweight_rule_holding", "entered_on", HeavyweightRule.Name),
        new("index_rule_trade", "session_date"),
        new(ToldChanges, "session_date"),
        new("order_news", "listed"),
        new("plan_odds", "session_date"),
        new("plan_state", "listed"),
        new("quality_holding", "chosen_on", QualityRule.Name),
        new("range_fill", "session_date"),
        new("reach_check", "listed"),
        new("review", "night"),
        new("rule_pick", "session_date"),
        new("trade_story", "listed"),
        new("trail_stop", "listed_on"),
    ];

    // A night's order changes state no night a pick was listed on: those of a night before the first session of the settings running
    // now are all an earlier setting's, and one of a night since says so in its own words.
    const string ToldChanges = "order_change";

    // Every table holding what a rule picked, ordered, bought, held or answered or came to when tested, by the name it was registered
    // under, with the column that names it, and the register itself.
    public static IReadOnlyDictionary<string, string> NamesItsRule { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["account_fill"] = "owner",
        ["candidate_register"] = "candidate",
        ["dip_trade"] = "rule",
        ["family_trade"] = "candidate",
        ["heavyweight_rule_holding"] = "candidate",
        ["heavyweight_rule_night"] = "candidate",
        ["improving_night"] = "rule",
        ["improving_result"] = "rule",
        ["improving_trade"] = "rule",
        ["index_heavyweight_rule_holding"] = "candidate",
        ["index_heavyweight_rule_night"] = "candidate",
        ["index_rule_trade"] = "candidate",
        ["loop_rule"] = "rule",
        ["loop_rule_unit"] = "rule",
        ["loop_rule_year"] = "rule",
        ["quality_holding"] = "rule",
        ["quality_night"] = "rule",
        ["quality_result"] = "rule",
        ["range_fill"] = "owner",
        ["rule_night"] = "rule",
        ["rule_pick"] = "rule",
        ["trade_fill"] = "owner",
    };

    // The sums' own line on a strategy's paper account since it started running, stored beside its halves over past years: of the
    // settings running now where the sums that worked it started once those had begun.
    public static IReadOnlyList<string> OfItsAccount { get; } = ["verdict_account", "verdict_market", "verdict_trade", "verdict_week", "verdict_year"];

    const string RegisteredRows = @"
        SELECT id, candidate, evaluator, event, retires, registered_at, parameters, evidence, evaluator_version
        FROM main.candidate_register ORDER BY id;
    ";

    // The settings running in a store by the newest row of its register and the session its next night works, with the newest instant
    // any row was registered at: from that instant on the same rows answer the same until that session has passed.
    static readonly ConcurrentDictionary<string, (long Newest, string Stopped, DateOnly Next, DateTimeOffset Through, IReadOnlyList<RunningSetting> Running)> OfTheRunning = new(StringComparer.OrdinalIgnoreCase);

    // The settings each strategy runs in a store as of an instant, none in a store that holds no register yet.
    public static IReadOnlyList<RunningSetting> RunningOn(SqliteConnection connection, string databaseFile, DateTimeOffset at)
    {
        if (Counted(connection, HoldsARegister) == 0)
        {
            return [];
        }

        var (newest, stopped, next) = (Counted(connection, NewestRegistered), StoppedStrategies.NamesJson, RunningSettings.NextWorked(at));

        if (OfTheRunning.TryGetValue(databaseFile, out var kept) && kept.Newest == newest && kept.Stopped == stopped && kept.Next == next && at >= kept.Through)
        {
            return kept.Running;
        }

        var register = RegisterOf(connection);
        var through = register.Count > 0 ? register.Max(row => row.RegisteredAt) : DateTimeOffset.MinValue;
        var running = RunningSettings.Of(register, at);

        if (at >= through)
        {
            OfTheRunning[databaseFile] = (newest, stopped, next, through, running);
        }

        return running;
    }

    static List<CandidateRow> RegisterOf(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();

        command.CommandText = RegisteredRows;

        var rows = new List<CandidateRow>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            rows.Add(new CandidateRow(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                DateTimeOffset.ParseExact(reader.GetString(5), "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.GetString(8)));
        }

        return rows;
    }

    // What a table's row must hold to be of no replaced setting: a night at or after the first session of the settings its strategy
    // runs on its index, and any night where the row is of none of them.
    static IEnumerable<string> KeptFrom(IReadOnlyList<RunningSetting> running, string table, IReadOnlySet<string> columns)
    {
        if (running.Count == 0)
        {
            yield break;
        }

        if (table == ToldChanges)
        {
            yield return $"instr(words, '{OrderChanges.UnderRevision}') = 0";
            yield return $"instr(words, '{PaperBooks.BeforeRegistration}') = 0";
        }

        if (table == "run_log")
        {
            yield return $"(stage IS NOT '{ReplacedTrades.Step}' OR outcome IS NOT '{ReplacedTrades.StepDone}')";
        }

        // A version that ran on beside the one in its place listed trades of its own after that one began, under a name of its own, and
        // stood on the register as a variant does, which a page of a night before it was stopped would still draw it as.
        // see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled
        // see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
        if (NamesItsRule.TryGetValue(table, out var named) && running.SelectMany(one => one.NoLongerDrawn).ToArray() is { Length: > 0 } gone)
        {
            yield return $"IFNULL({named}, '') NOT IN ({string.Join(", ", gone.Select(name => $"'{name.Replace("'", "''", StringComparison.Ordinal)}'"))})";
        }

        if (OfItsAccount.Contains(table))
        {
            var begun = running.Select(one => $"WHEN index_code = '{one.Index}' AND family = '{one.Strategy}' THEN '{Stated(one.Began, StatedBy.Run)}'");

            yield return $"(half <> 'live' OR {StampOf("run_id", StatedBy.Run)} >= CASE {string.Join(' ', begun)} ELSE '' END)";
        }

        if (OfASetting.FirstOrDefault(rows => rows.Table == table) is not { } listed)
        {
            yield break;
        }

        // Every row of the AI stock picker's fixed-5 account, which is stopped, by the name it carries.
        // see: The AI stock picker's fixed-5 account is stopped, its trades sold at the next open and its orders cancelled
        if (columns.Contains("who"))
        {
            yield return $"instr(who, '{OrderChanges.FixedFiveUnder}') = 0";
        }

        // The S&P 500's own tables name no index.
        var indexed = columns.Contains("index_code");
        string[] starts =
        [
            .. running
                .Where(one => (indexed || one.Index == QualityRule.LargeIndex) && (listed.Strategy is null || listed.Strategy == one.Strategy))
                .Select(one => $"WHEN {string.Join(" AND ", RowsOf(one, listed, indexed, columns))} THEN '{one.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}'"),
        ];

        if (starts.Length > 0)
        {
            yield return $"{listed.Listed} >= CASE {string.Join(' ', starts)} ELSE '' END";
        }
    }

    static IEnumerable<string> RowsOf(RunningSetting one, ListedRows listed, bool indexed, IReadOnlySet<string> columns)
    {
        yield return indexed ? $"index_code = '{one.Index}'" : "1";

        if (listed.Strategy is null)
        {
            yield return columns.Contains("family")
                ? $"family IN ({string.Join(", ", RunningSettings.FamiliesOf(one.Strategy).Select(family => $"'{family}'"))})"
                : $"who = '{SetupNames.WhoOf(one.Strategy, OwnStepCandidate.NameOf(one.Index))}'";
        }
    }
}
