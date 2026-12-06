using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Data;
using EquityBrief.Worker.Candidates;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// The survivors' desk over a book idea that passed: registered by itself as a version on its index's Quality step, ranking
// every member by its line, where the family has room or a version past its minimum makes room, as a rule's survivor is on
// its setup, and queued otherwise. While it queues it runs each night by itself on an account of its own, 1 at its first
// night, walked by the one tester's walk over the night's own readings and the stored bars from the night it passed; each
// night's worth, the index's members held equally beside it, the share in stocks and the members leading are stored once
// and drawn among no buys; and it is admitted again each night. It runs on paper as every version does and goes live only
// on the operator's approval.
// see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
public sealed partial class SurvivorDesk
{
    // The test a book's registration states, the one it passed.
    public const string BookTest = "the one tester's book walk: " + BookTestRun.BuiltOn;

    // The calendar days before a book's first night its typical moves are worked from.
    const int BarsBefore = 45;

    const string BookReadings = "SELECT ticker, session_date{0} FROM ledger_reading WHERE index_code = $index AND session_date >= $from AND session_date < $until ORDER BY session_date, ticker;";

    const string BookBars = @"
        SELECT ticker, session_date, open, high, low, close FROM bar
        WHERE session_date >= $from AND ticker IN (SELECT DISTINCT ticker FROM ledger_reading WHERE index_code = $index AND session_date >= $passed);";

    const string BookQueue = @"
        SELECT s.id, s.line, s.cuts, s.passed_on, (SELECT MAX(n.session_date) FROM survivor_book_night n WHERE n.survivor_id = s.id)
        FROM survivor s
        WHERE s.family = $family
          AND (SELECT t.state FROM survivor_state t WHERE t.survivor_id = s.id ORDER BY t.at DESC, t.rowid DESC LIMIT 1) = 'queued'
        ORDER BY s.passed_on, s.id;";

    // A book that passed, written as a survivor and admitted: registered on its index's Quality step, registered in the place
    // of the version it retires, or queued with why.
    public async Task<SurvivorAdmission> AdmitBookAsync(long notebookId, BookLine line, IReadOnlyDictionary<string, double[]> cuts, DateOnly passedOn, string runId, CancellationToken cancellation = default)
    {
        var id = await InsertAsync(notebookId, line.Index, BookGrammar.Family, line.Canonical, cuts, passedOn, runId, cancellation);

        return await DecideBookAsync(id, line, cuts, passedOn, runId, cancellation);
    }

    async Task<SurvivorAdmission> DecideBookAsync(long id, BookLine line, IReadOnlyDictionary<string, double[]> cuts, DateOnly night, string runId, CancellationToken cancellation)
    {
        var admission = await SlotsAsync(line.Index, QualityRule.Name, night) is { } slots
            ? Survivors.Placed(slots)
            : new SurvivorAdmission(Survivors.Queued, null, Survivors.BookWaits);

        if (admission.Outcome == Survivors.Registered)
        {
            admission = await RegisterBookAsync(id, line, cuts, admission, night, runId, cancellation);
        }

        await StateAsync(id, admission.Outcome, admission.Outcome == Survivors.Registered ? NameOf(BookGrammar.Family, (int)id) : null, admission.Why, runId, cancellation);

        return admission;
    }

    // The book registered as a version of its index's Quality family at the running revision's settings with its line, its
    // rule's words what the line does, as its page draws them.
    async Task<SurvivorAdmission> RegisterBookAsync(long id, BookLine line, IReadOnlyDictionary<string, double[]> cuts, SurvivorAdmission admission, DateOnly night, string runId, CancellationToken cancellation)
    {
        var registrar = new CandidateRegistrar(clock, databaseFile);
        var (live, variants) = await StandingAsync(line.Index, QualityRule.Name, night);

        if (live is null)
        {
            return new SurvivorAdmission(Survivors.Queued, null, Survivors.BookWaits);
        }

        IReadOnlyDictionary<string, double> parameters;
        string rule;

        try
        {
            parameters = Survivors.BookParameters(line, CandidateEvaluator.Read(live.Parameters), cuts);
            rule = BookHook.Of(parameters)!.PartsWords;
        }
        catch (ArgumentException refused)
        {
            return new SurvivorAdmission(Survivors.Queued, null, "Its line cannot be stated on the Quality step: " + refused.Message);
        }

        if (await MakeRoomAsync(id, admission, live, variants, registrar, runId, cancellation) is { } making)
        {
            return making;
        }

        var candidate = NameOf(BookGrammar.Family, (int)id);

        if (Survivors.TouchesRunning(candidate, live.Candidate))
        {
            return new SurvivorAdmission(Survivors.Queued, null, "A survivor never registers as a running revision.");
        }

        var outcome = await registrar.RegisterAsync(candidate, rule, BookTest, live.Evaluator, parameters, runId, cancellation);

        return outcome.Id is null
            ? new SurvivorAdmission(Survivors.Queued, null, "The registrar refused it: " + outcome.Detail)
            : admission;
    }

    // Each queued book walked to the newest night stored, each of its nights not yet stored written, and admitted again past
    // the newest night it holds, with how many books were walked, nights written and books registered.
    async Task<(int Books, int Nights, int Registered)> WalkTheBooksAsync(string runId, CancellationToken cancellation)
    {
        var queued = new List<(long Id, BookLine Line, IReadOnlyDictionary<string, double[]> Cuts, DateOnly Passed, DateOnly? Stored)>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = BookQueue;
            command.Parameters.AddWithValue("$family", BookGrammar.Family);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (BookGrammar.Parse(reader.GetString(1)).Line is { } line)
                {
                    queued.Add((reader.GetInt64(0), line, JsonSerializer.Deserialize<Dictionary<string, double[]>>(reader.GetString(2))!, Day(reader.GetString(3)), reader.IsDBNull(4) ? null : Day(reader.GetString(4))));
                }
            }
        }

        var (written, registered) = (0, 0);

        foreach (var (id, line, cuts, passed, stored) in queued)
        {
            var panel = await BookPanels.ReadAsync(connection, line.Index, [.. line.Weights.Select(weight => weight.Reading)], BookReadings, passed, clock.UtcNow.Year, token => BookBarsAsync(connection, line.Index, passed, token), cancellation: cancellation);
            var night = stored ?? passed;

            foreach (var day in BookWalk.DaysOf(line, panel, cuts).Where(day => stored is not { } newest || day.Session > newest))
            {
                night = day.Session > night ? day.Session : night;

                await using var command = connection.CreateCommand();

                command.CommandText = InsertBookNight;
                command.Parameters.AddWithValue("$survivor_id", id);
                command.Parameters.AddWithValue("$session", Text(day.Session));
                command.Parameters.AddWithValue("$worth", day.Worth);
                command.Parameters.AddWithValue("$benchmark", day.Benchmark);
                command.Parameters.AddWithValue("$invested", day.Invested);
                command.Parameters.AddWithValue("$reshuffled", day.Reshuffles ? 1 : 0);
                command.Parameters.AddWithValue("$leaders", JsonSerializer.Serialize(day.Leaders));
                command.Parameters.AddWithValue("$run_id", runId);
                written += await command.ExecuteNonQueryAsync(cancellation);
            }

            if ((await DecideBookAsync(id, line, cuts, night, runId, cancellation)).Outcome == Survivors.Registered)
            {
                registered++;
            }
        }

        return (queued.Count, written, registered);
    }

    static async IAsyncEnumerable<BookBar> BookBarsAsync(SqliteConnection connection, string index, DateOnly passed, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = BookBars;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$from", Text(passed.AddDays(-BarsBefore)));
        command.Parameters.AddWithValue("$passed", Text(passed));

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        double Price(int column) => Statistic.FromPrice(Money.FromStorage(reader.GetString(column)));

        while (await reader.ReadAsync(cancellation))
        {
            yield return new BookBar(reader.GetString(0), Day(reader.GetString(1)), Price(2), Price(3), Price(4), Price(5));
        }
    }

    // The books' part of the step's words, none where no book is queued.
    static string BookWords(int books, int nights, int registered) =>
        books == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"; {books} book(s) queued walked, {nights} night(s) written, {registered} registered");
}
