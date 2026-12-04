using System.Reflection;
using System.Text.RegularExpressions;
using EquityBrief.Worker.Ledger;

namespace EquityBrief.Tests.Store;

public class SetupSessionIndexTests
{
    // The plan is read off a migrated store for the statements the ledger itself runs, read from the ledger rather than
    // copied here, so a statement or the index changing shape turns this red.
    [Theory]
    [InlineData("BusinessAgain", "session_date=? AND ticker=?")]
    [InlineData("InsidersAgain", "session_date=? AND ticker=?")]
    [InlineData("NightsSetupTickers", "session_date=?")]
    public void TheFilingsRefreshsSecondReadFindsTheNightsSetupsThroughTheSessionIndexAndReadsNoWholeTable(string statement, string searched)
    {
        var plan = PlanOf((string)typeof(SetupLedger).GetField(statement, BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!);

        Assert.Contains(plan, step => Regex.IsMatch(step, $@"^SEARCH setup USING (COVERING )?INDEX setup_session \({Regex.Escape(searched)}\)$"));
        Assert.DoesNotContain(plan, step => step.StartsWith("SCAN setup", StringComparison.Ordinal));
    }

    // The Ledger page's newest closed setups of a family come off their own index, already in order, with nothing of another
    // family's read; and the same read without the page's own last condition, as every rule's and night's is written, does not
    // touch that index, so none of theirs comes in another order for it.
    [Fact]
    public void TheLedgersNewestClosedSetupsOfAFamilyAreReadOffAnIndexNoOtherReadUses()
    {
        var sql = (string)typeof(EquityBrief.Api.Reading.ReadApi).GetField("LedgerSettledOf", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!;

        Assert.Equal(["SEARCH setup USING INDEX setup_settled (index_code=? AND family=?)"], PlanOf(sql));
        Assert.DoesNotContain(PlanOf(sql.Replace(" AND index_code <> ''", string.Empty, StringComparison.Ordinal)), step => step.Contains("setup_settled", StringComparison.Ordinal));
    }

    static List<string> PlanOf(string sql)
    {
        using var store = new TemporaryStore().Migrated();
        using var connection = store.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "EXPLAIN QUERY PLAN " + sql;

        foreach (var name in Regex.Matches(sql, @"\$\w+").Select(match => match.Value).Distinct(StringComparer.Ordinal))
        {
            command.Parameters.AddWithValue(name, DBNull.Value);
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
