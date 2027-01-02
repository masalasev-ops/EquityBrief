using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using EquityBrief.Core.News;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Store;

// Every story and label is kept for good, so each statement that reads the stored stories says for itself which days it may read,
// through the one piece of text StoriesRead holds; no statement of the shipped source removes a story, and the one that removes a
// label takes an answer that could not be read and nothing else; and the store refuses either whatever asks.
// see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
public class StoriesReadTests
{
    // The statements that read the stories now, a floor so a check that found none can't pass.
    const int Statements = 12;

    [Fact]
    public void EveryReadOfTheStoredStoriesSaysWhichDaysItMayRead()
    {
        var read = Shipped().SelectMany(file => Reads(Path.GetFileName(file), File.ReadAllText(file))).ToArray();

        Assert.True(read.Length >= Statements, $"{read.Length} reads of the stored stories found, of at least {Statements}");
        Assert.Empty(read.Where(line => !line.Limited).Select(line => $"{line.Where} reads {line.As} for no stated days"));

        // One reader goes back past the newest 31 days, the news study, which draws nothing and picks nothing.
        Assert.Equal(["TradeNewsStudy.cs"], Shipped().Where(file => File.ReadAllText(file).Contains("StoriesRead.Before(", StringComparison.Ordinal)).Select(file => Path.GetFileName(file)!));
    }

    // A read that leaves the days out, one that states them for another name than its own, and one naming the table with no name of
    // its own are each found, and the same read stating them is not.
    [Theory]
    [InlineData("SELECT COUNT(*) FROM news_article a WHERE a.ticker = $ticker;", false)]
    [InlineData("SELECT COUNT(*) FROM news_article a WHERE \" + StoriesRead.Of(\"b\") + \";", false)]
    [InlineData("SELECT COUNT(*) FROM news_article WHERE ticker = $ticker;", false)]
    [InlineData("SELECT 1 FROM news_label l JOIN news_article a ON a.ticker = l.ticker WHERE l.profile = $profile;", false)]
    [InlineData("SELECT COUNT(*) FROM news_article a WHERE \" + StoriesRead.Of(\"a\") + \";", true)]
    [InlineData("SELECT (SELECT 1 FROM news_article a WHERE \" + StoriesRead.Of(\"a\") + \"), (SELECT 1 FROM news_article a);", false)]
    public void AReadThatLeavesTheDaysOutIsFound(string statement, bool limited)
    {
        var read = Reads("Planted.cs", $"    static readonly string Planted = @\"{statement}\";\n").ToArray();

        Assert.NotEmpty(read);
        Assert.Equal(limited, read.All(line => line.Limited));
    }

    [Fact]
    public void NoStatementRemovesAStoryAndTheOneThatRemovesALabelTakesAnUnreadableAnswer()
    {
        string[] stories = [.. Shipped().Where(file => Regex.IsMatch(File.ReadAllText(file), @"(DELETE\s+FROM|REPLACE\s+INTO|UPDATE|DROP\s+TABLE(\s+IF\s+EXISTS)?)\s+news_article\b", RegexOptions.IgnoreCase)).Select(file => Path.GetFileName(file))];
        (string File, string Statement)[] labels =
        [
            .. Shipped().SelectMany(file => Regex.Matches(File.ReadAllText(file), @"(DELETE\s+FROM|REPLACE\s+INTO|UPDATE|DROP\s+TABLE(\s+IF\s+EXISTS)?)\s+news_label\b.*?;", RegexOptions.Singleline | RegexOptions.IgnoreCase)
                .Select(match => (Path.GetFileName(file), match.Value))),
        ];

        Assert.Empty(stories);

        var (where, statement) = Assert.Single(labels);

        Assert.Equal("NewsLabeller.cs", where);
        Assert.StartsWith("DELETE FROM news_label", statement, StringComparison.Ordinal);
        Assert.Contains("WHERE outcome = 'unreadable' AND ", statement, StringComparison.Ordinal);
    }

    // The store itself refuses, whatever asks: a story and a label of any age stay, and an answer that could not be read can go.
    [Fact]
    public void TheStoreRefusesToDeleteAStoryOrALabelButAnUnreadableAnswer()
    {
        using var store = new TemporaryStore().Migrated();

        foreach (var (id, outcome) in new[] { ("old", "labelled"), ("unread", "unreadable") })
        {
            store.Execute("INSERT INTO news_article (ticker, article_id, link, title, source, published_at, text, length, admissibility, session_date) " +
                $"VALUES ('AAA', '{id}', 'https://example.com/{id}', 'Alpha Corp wins', 'example.com', '2020-01-02T12:00:00Z', 'Alpha Corp won.', 15, 'accepted', '2020-01-02');");
            store.Execute("INSERT INTO news_label (ticker, article_id, profile, instruction_version, model, outcome, cause, kind, direction, reason, labelled_at, run_id) " +
                $"VALUES ('AAA', '{id}', 'local', 1, 'm', '{outcome}', {(outcome == "labelled" ? "NULL, 'other', 'positive', 'It won.'" : "'cut off', NULL, NULL, NULL")}, '2020-01-03T00:00:00Z', 'run');");
        }

        foreach (var refused in new[]
        {
            "DELETE FROM news_article;",
            "DELETE FROM news_article WHERE session_date < '2020-02-02';",
            "DELETE FROM news_label WHERE article_id = 'old';",
            "DELETE FROM news_label;",
        })
        {
            Assert.Contains("is kept for good", Assert.Throws<SqliteException>(() => store.Execute(refused)).Message, StringComparison.Ordinal);
        }

        store.Execute("DELETE FROM news_label WHERE article_id = 'unread';");

        Assert.Equal(["2", "1"], Counted(store, "news_article", "news_label"));
    }

    // The days read are counted back from the newest night any story was stored on: the last of them is read and the day before it not.
    [Fact]
    public void TheDaysReadAreTheNewestThirtyOneCountedFromTheNewestNightStored()
    {
        using var store = new TemporaryStore().Migrated();

        var newest = new DateOnly(2026, 12, 31);

        foreach (var back in new[] { 0, NewsReach.Days, NewsReach.Days + 1, 400 })
        {
            var day = newest.AddDays(-back).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            store.Execute("INSERT INTO news_article (ticker, article_id, link, title, source, published_at, text, length, admissibility, session_date) " +
                FormattableString.Invariant($"VALUES ('AAA', 'b{back}', 'https://example.com/{back}', 'Alpha Corp', 'example.com', '{day}T12:00:00Z', 'Alpha.', 6, 'accepted', '{day}');"));
        }

        using var connection = store.Open();
        using var command = connection.CreateCommand();

        command.CommandText = "SELECT group_concat(article_id, ' ') FROM (SELECT a.article_id FROM news_article a WHERE " + StoriesRead.Of("a") + " ORDER BY a.session_date DESC);";

        Assert.Equal("b0 b31", (string)command.ExecuteScalar()!);
        Assert.Equal(new DateOnly(2026, 11, 30), NewsReach.From(newest));

        // The newest night, and the stories a night adds to the size stated before it, come off the index by night, so neither goes
        // through every story kept.
        var added = (string)typeof(StoriesRead).GetField("StoryBytes", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!;

        foreach (var read in new[] { $"SELECT {StoriesRead.From};", added.Replace("$after", "'2026-12-30'", StringComparison.Ordinal) })
        {
            command.CommandText = "EXPLAIN QUERY PLAN " + read;

            using var plan = command.ExecuteReader();
            var steps = new List<string>();

            while (plan.Read())
            {
                steps.Add(plan.GetString(3));
            }

            Assert.Contains(steps, step => step.Contains("SEARCH news_article USING", StringComparison.Ordinal) && step.Contains("INDEX news_article_by_night", StringComparison.Ordinal));
        }
    }

    static string[] Counted(TemporaryStore store, params string[] tables)
    {
        using var connection = store.Open();

        return
        [
            .. tables.Select(table =>
            {
                using var command = connection.CreateCommand();
                command.CommandText = $"SELECT COUNT(*) FROM {table};";

                return Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)!;
            }),
        ];
    }

    static IEnumerable<string> Shipped() => Directory.EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.cs", SearchOption.AllDirectories)
        .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}EquityBrief.Tests{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            && !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            && !file.EndsWith("SchemaMigrations.cs", StringComparison.Ordinal)
            && !file.EndsWith("StoriesRead.cs", StringComparison.Ordinal));

    // Each time a statement names the stories' table to read it, by the name the statement gives it, with whether the statement states
    // the days as often as it names the table so. A statement runs from the line declaring it or setting a command's text to the line
    // that ends it.
    static IEnumerable<(string Where, string As, bool Limited)> Reads(string file, string source)
    {
        var lines = source.Split('\n');

        for (var at = 0; at < lines.Length; at++)
        {
            if (!Regex.IsMatch(lines[at], @"\bstring \w+ =|CommandText =|ExecuteAsync\("))
            {
                continue;
            }

            var first = at;

            while (!Regex.IsMatch(lines[at], @";\s*$") || Regex.Matches(string.Join('\n', lines[first..(at + 1)]), "\"").Count % 2 != 0)
            {
                at++;
            }

            var statement = string.Join('\n', lines[first..(at + 1)]);

            foreach (var name in Regex.Matches(statement, @"\b(?:FROM|JOIN)\s+news_article\b(?:\s+(?:AS\s+)?(?!WHERE\b|ON\b|ORDER\b|GROUP\b|CROSS\b|LEFT\b|JOIN\b)([a-z]\w*))?")
                .GroupBy(match => match.Groups[1].Value, StringComparer.Ordinal))
            {
                var stated = name.Key.Length == 0 ? 0 : Regex.Matches(statement, $@"StoriesRead\.(?:Of|Before)\(""{name.Key}""\)").Count;

                yield return ($"{file}:{first + 1}", name.Key.Length == 0 ? "the stories' table" : name.Key, stated >= name.Count());
            }
        }
    }
}
