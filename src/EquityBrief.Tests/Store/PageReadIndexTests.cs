using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Time;
using EquityBrief.Data;

namespace EquityBrief.Tests.Store;

// The pages' reads of one indicator on a night, the nights holding an average and of the members' readings on a night or of
// one stock come off the two indexes migration 199 adds, and the members' stories' nights, the sources refused over a window,
// a code's filings around a mark and every stock's labels night to night off the four of migration 200 that stand, and the
// same reads without their last term, as every rule's and night's is written, touch none of them; no partial index names a
// column a write sets again but the three stated; and the accounts' answer is kept across a write by a run that changes no
// account, and worked again after one that may.
// see: A page's read of a table walks a key, and the accounts' answer is kept until a run that can change an account writes
// see: The pages' slowest reads after the night come off five more indexes that no rule or night reads
// see: A page's index names no column the night writes again on rows it already holds
public class PageReadIndexTests
{
    // The partial indexes naming a column, in their key or their condition, that a write of the shipped source sets again on a
    // row the table holds, "*" for a write replacing the whole row: the ladder's label is set on each stock's row of the night
    // alone, a setup is settled once, from open, and a report request's state moves as the drain takes it and settles it, so
    // none moves an entry of a row the index has held night after night.
    static readonly Dictionary<string, string[]> SetAgain = new(StringComparer.Ordinal)
    {
        ["ladder_by_state"] = ["*", "trend_state"],
        ["research_request_one_outstanding_per_name"] = ["state"],
        ["setup_settled"] = ["settled"],
    };

    [Fact]
    public void NoPartialIndexNamesAColumnAWriteSetsAgainButTheThreeStated()
    {
        var indexes = new List<(string Name, string Table, string Sql)>();

        using (var store = new TemporaryStore().Migrated())
        using (var connection = store.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT name, tbl_name, sql FROM sqlite_master WHERE type = 'index' AND sql LIKE '% WHERE %';";

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                indexes.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        var set = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        void Sets(string table, string column)
        {
            if (!set.TryGetValue(table, out var columns))
            {
                set[table] = columns = new HashSet<string>(StringComparer.Ordinal);
            }

            columns.Add(column);
        }

        foreach (var file in Directory.EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}EquityBrief.Tests{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.EndsWith("SchemaMigrations.cs", StringComparison.Ordinal)))
        {
            var text = File.ReadAllText(file);

            foreach (Match insert in Regex.Matches(text, @"INSERT\s+(OR\s+(\w+)\s+)?INTO\s+(\w+)\b(.*?);", RegexOptions.Singleline | RegexOptions.IgnoreCase))
            {
                if (insert.Groups[2].Value.Equals("REPLACE", StringComparison.OrdinalIgnoreCase))
                {
                    Sets(insert.Groups[3].Value, "*");
                }

                if (Regex.Match(insert.Groups[4].Value, @"DO\s+UPDATE\s+SET\s+(.*?)(?:\bWHERE\b|$)", RegexOptions.Singleline | RegexOptions.IgnoreCase) is { Success: true } update)
                {
                    foreach (Match column in Regex.Matches(update.Groups[1].Value, @"(\w+)\s*="))
                    {
                        Sets(insert.Groups[3].Value, column.Groups[1].Value);
                    }
                }
            }

            foreach (Match update in Regex.Matches(text, @"UPDATE\s+(\w+)\s+SET\s+(.*?)(?:\bWHERE\b|;)", RegexOptions.Singleline | RegexOptions.IgnoreCase))
            {
                foreach (Match column in Regex.Matches(update.Groups[2].Value, @"(\w+)\s*="))
                {
                    Sets(update.Groups[1].Value, column.Groups[1].Value);
                }
            }
        }

        var named = new SortedDictionary<string, string[]>(StringComparer.Ordinal);

        foreach (var (name, table, sql) in indexes)
        {
            var on = Regex.Match(sql, @"\((.*?)\)\s+WHERE\s+(.*)$", RegexOptions.Singleline);
            var columns = on.Groups[1].Value.Split(',').Select(column => column.Trim().Split(' ')[0])
                .Concat(Regex.Matches(on.Groups[2].Value, @"\b[a-z_]+\b").Select(word => word.Value))
                .Append("*")
                .ToHashSet(StringComparer.Ordinal);
            string[] again = [.. columns.Where(column => set.GetValueOrDefault(table)?.Contains(column) == true).Order(StringComparer.Ordinal)];

            if (again.Length > 0)
            {
                named[name] = again;
            }
        }

        Assert.Contains(indexes, index => index.Name == "indicator_by_name");
        Assert.Equal(SetAgain.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}: {string.Join(", ", pair.Value)}"),
            named.Select(pair => $"{pair.Key}: {string.Join(", ", pair.Value)}"));
    }

    // The index the reads of the stored stories take, whose last term each carries with the days it may read and not in its own text.
    // see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
    const string StoriesIndex = "news_article_by_session";

    public static TheoryData<string, string, string, string> Statements => new()
    {
        { "PaperReads", "TypicalMoveRows", "indicator_by_name", " AND session_date <> ''" },
        { "PaperReads", "PickerCostRows", "member_reading_by_session", " AND ticker <> ''" },
        { "ReadApi", "TypicalMovesOn", "indicator_by_name", " AND session_date <> ''" },
        { "ReadApi", "JudgeTypicals", "indicator_by_name", " AND session_date <> ''" },
        { "ReadApi", "SessionsOfTheAverageUpTo", "indicator_by_name", " AND session_date <> ''" },
        { "ReadApi", "AverageHeldOn", "indicator_by_name", " AND session_date <> ''" },
        { "ReadApi", "AveragesOnSessions", "indicator_by_name", " AND session_date <> ''" },
        { "ReadApi", "NewsMoodOn", StoriesIndex, " AND a.article_id <> ''" },
        { "ReadApi", "NewsForName", StoriesIndex, " AND a.article_id <> ''" },
        { "ReadApi", "NewsCountsOn", StoriesIndex, " AND a.article_id <> ''" },
        { "ReadApi", "RefusedDocumentsInWindow", "source_document_by_fetched", " AND id <> ''" },
        { "ReadApi", "FilingsAroundAMark", "long_filing_by_filed", " AND filed <> ''" },
        { "ReadApi", "LabelFlips", "ladder_by_state", " WHERE as_of <> ''" },
        { "ReadApi", "MemberReadingOn", "member_reading_by_session", " AND ticker <> ''" },
        { "ReadApi", "NewestMemberReading", "member_reading_by_session", " AND ticker <> ''" },
        { "ReadApi", "RatedFourTimes", "member_reading_by_session", " WHERE ticker <> ''" },
        { "ReadApi", "JudgeCosts", "member_reading_by_session", " AND ticker <> ''" },
        { "ReadApi", "IndustryOf", "member_reading_by_session", " AND ticker <> ''" },
        { "ReadApi", "PeerValuesOf", "member_reading_by_session", " AND m.ticker <> ''" },
    };

    [Theory]
    [MemberData(nameof(Statements))]
    public void APagesReadComesOffItsIndexAndTheSameReadWithoutItsLastTermDoesNot(string type, string statement, string index, string term)
    {
        var owner = type == "PaperReads" ? typeof(PaperReads) : typeof(ReadApi);
        var held = owner.GetField(statement, BindingFlags.NonPublic | BindingFlags.Static)!;
        var sql = (string)(held.IsLiteral ? held.GetRawConstantValue()! : held.GetValue(null)!);

        Assert.Contains(term, sql, StringComparison.Ordinal);

        var plan = PlanOf(sql);

        // A stock's newest reading walks the index down from the newest night and stops at its first row; no read scans the table
        // or walks any other key of it.
        Assert.Contains(plan, step => Regex.IsMatch(step, $@"INDEX {index}\b"));
        Assert.DoesNotContain(plan, step => Regex.IsMatch(step, @"^SCAN (indicator|member_reading|news_article|source_document|long_filing|ladder)$") || Regex.IsMatch(step, $@"^SCAN (indicator|member_reading|news_article|source_document|long_filing|ladder) USING (COVERING )?INDEX (?!{index}\b)"));
        Assert.DoesNotContain(PlanOf(sql.Replace(term, string.Empty, StringComparison.Ordinal)), step => step.Contains(index, StringComparison.Ordinal));
    }

    // Every statement in the shipped source carrying either last term is one of the pages' reads above, so no rule's or night's
    // read comes off either index; the order changes read the accounts through the same reader the pages do, into tables keyed
    // as the rows are. The reads of the stored stories carry theirs through StoriesRead, and StoriesReadTests holds every one of them.
    // One more is the news study's, run by hand, of what each member was worth on a night.
    [Fact]
    public void NoStatementButThePagesReadsCarriesEitherIndexsLastTerm()
    {
        var named = Statements.Where(row => (string)row[2] != StoriesIndex).Select(row => (string)row[1]).Append("SizesNear").ToHashSet(StringComparer.Ordinal);
        var carrying = Directory.EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}EquityBrief.Tests{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.EndsWith("SchemaMigrations.cs", StringComparison.Ordinal)
                && !file.EndsWith("StoriesRead.cs", StringComparison.Ordinal))
            .SelectMany(file => Carrying(File.ReadAllText(file)))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(named.Order(StringComparer.Ordinal), carrying.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task TheAccountsAnswerIsKeptAcrossARunThatChangesNoAccountAndWorkedAgainAfterOneThatMay()
    {
        using var store = new TemporaryStore().Migrated();

        var at = DateTimeOffset.Parse("2026-12-05T15:00:00Z", CultureInfo.InvariantCulture);
        var api = new ReadApi(store.DatabaseFile, FixedClock.At(at, SessionZones.UnitedStates));

        void Logged(string run, string stage) => store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) " +
            $"VALUES ('{run}', '{stage}', '2026-12-05T15:00:00Z', '2026-12-05T15:00:00Z', 'ok', 0, 0, 0, '0', NULL);");

        Logged("night-20261205T000000Z", "close");

        var first = await api.AccountsWrittenAsync();

        // The labeller, the ratings, a report's paid call, the store's copy, the sweep and the read of the news before a buy write
        // and move nothing.
        foreach (var (run, stage) in new[]
        {
            ("label-news-1", "news-labels"), ("analysts-refresh-1", "analysts-refresh"), ("research-1-KEYS", "research call: The two cases"),
            ("backup-1", "store-backup"), ("site-sweep-1", "site-sweep"), ("read-api-1", "read-api"), ("order-news-1", "order-news"),
            ("member-deals-1", "member-deals"),
        })
        {
            Logged(run, stage);
            Assert.Equal(first, await api.AccountsWrittenAsync());
        }

        // The night's order changes, the fill check and the monthly run each may.
        var seen = new HashSet<string>(StringComparer.Ordinal) { first };

        foreach (var (run, stage) in new[] { ("order-changes-1", "order-changes"), ("fill-check-1", "fill-check"), ("loop-month-1", "loop-month-facts") })
        {
            Logged(run, stage);
            Assert.True(seen.Add(await api.AccountsWrittenAsync()), stage);
        }

        // A rule's fill, what an account did where the news held its buy or its range moved it, and a night's order changes, written with
        // no run log row of their own.
        var unfilled = await api.AccountsWrittenAsync();

        store.Execute("INSERT INTO trade_fill (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, filled_at) " +
            "VALUES ('index_rule_trade', 'GSPC', 'breakout', 'AAA', '2026-12-04', '2026-12-05', '10', NULL, NULL, NULL, NULL, NULL, NULL, '2026-12-05T15:00:00Z');");
        var filled = await api.AccountsWrittenAsync();

        Assert.NotEqual(unfilled, filled);

        store.Execute("INSERT INTO account_fill (run_id, night, index_code, owner, family, ticker, session_date, state, first_held, last_held, takes_half, written_at) " +
            "VALUES ('night-20261205T000000Z', '2026-12-05', 'GSPC', 'breakout', 'breakout', 'AAA', '2026-12-04', 'waiting', '2026-12-05', '2026-12-05', 0, '2026-12-06T02:00:00Z');");
        Assert.NotEqual(filled, filled = await api.AccountsWrittenAsync());

        store.Execute("INSERT INTO range_fill (run_id, night, index_code, owner, family, ticker, session_date, state, takes_half, written_at) " +
            "VALUES ('night-20261205T000000Z', '2026-12-05', 'GSPC', 'quality', 'quality', 'AAA', '2026-12-04', 'waiting', 0, '2026-12-06T02:00:00Z');");
        Assert.NotEqual(filled, filled = await api.AccountsWrittenAsync());

        store.Execute("INSERT INTO order_change(run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) " +
            "VALUES ('order-changes-20261205', '2026-12-05', 'new', -1, '', '', '', 'None tonight', 0, '2026-12-06T02:00:00Z', NULL);");

        Assert.NotEqual(filled, filled = await api.AccountsWrittenAsync());

        store.Execute("INSERT INTO stock_deal (ticker, from_day, stands, accession, published_at, title, link, sentence, read_at, run_id) " +
            "VALUES ('AAA', '2026-12-07', 1, '0000000001-26-000001', '2026-12-04T21:30:00Z', 'An agreement signed', 'https://www.sec.gov/a', 'It is to be acquired.', '2026-12-05T15:00:00Z', 'member-deals-1');");
        Assert.NotEqual(filled, await api.AccountsWrittenAsync());

        // A trade the page records, its exit and its forgetting, and a promotion pressed.
        var before = await api.AccountsWrittenAsync();

        store.Execute("INSERT INTO taken_trade (ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap) " +
            "VALUES ('AAA', '2026-12-05T15:00:00Z', 'GSPC', 'pullback', '2026-12-04', 'Energy', '10', '2026-12-05', 0, 1, '9', '12', NULL, 10);");
        var taken = await api.AccountsWrittenAsync();

        store.Execute("UPDATE taken_trade SET exit_price = '11', exit_date = '2026-12-06' WHERE ticker = 'AAA';");
        var exited = await api.AccountsWrittenAsync();

        Assert.NotEqual(before, taken);
        Assert.NotEqual(taken, exited);

        store.Execute("INSERT INTO promotion_press (index_code, family, variant, press, undoes, month, pressed_at) VALUES ('GSPC', 'pullback', 'v', 'promote', NULL, '2026-12', '2026-12-05T15:00:00Z');");
        var pressed = await api.AccountsWrittenAsync();

        Assert.NotEqual(exited, pressed);

        // Ten minutes on, the same writes read as another answer.
        var later = new ReadApi(store.DatabaseFile, FixedClock.At(at + ReadApi.StatusesKeptAtMost, SessionZones.UnitedStates));

        Assert.Equal(pressed, await api.AccountsWrittenAsync());
        Assert.NotEqual(pressed, await later.AccountsWrittenAsync());
        Assert.All(ReadApi.QuietStages, stage => Assert.False(string.IsNullOrWhiteSpace(stage)));
    }

    // The constants of a source file whose text, up to the line it ends on, carries either last term; and every other
    // statement carrying one, named by its line.
    static IEnumerable<string> Carrying(string source)
    {
        var lines = source.Split('\n');
        string? open = null;

        for (var at = 0; at < lines.Length; at++)
        {
            if (Regex.Match(lines[at], @"const string (\w+) =") is { Success: true } named)
            {
                open = named.Groups[1].Value;
            }

            if (new[] { "session_date <> ''", "ticker <> ''", "id <> ''", "filed <> ''", "as_of <> ''" }.Any(term => lines[at].Contains(term, StringComparison.Ordinal)))
            {
                yield return open ?? $"line {at + 1}";
            }

            if (Regex.IsMatch(lines[at], @";""?;?\s*$"))
            {
                open = null;
            }
        }
    }

    static List<string> PlanOf(string sql)
    {
        using var store = new TemporaryStore().Migrated();
        using var connection = store.Open();
        EquityBrief.Api.Reading.ReadApi.Functions(connection);
        using var command = connection.CreateCommand();
        command.CommandText = "EXPLAIN QUERY PLAN " + sql;

        foreach (var name in Regex.Matches(sql, @"\$\w+").Select(match => match.Value).Distinct(StringComparer.Ordinal))
        {
            command.Parameters.AddWithValue(name, name is "$tickers" or "$nights" ? "[]" : DBNull.Value);
        }

        var plan = new List<string>();

        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                plan.Add(reader.GetString(3));
            }
        }

        return plan;
    }
}
