using EquityBrief.Core.OrderNews;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// What a reading of the paper trades answered over a copy of the store, brought into the store itself, so the model is not asked the
// same of them twice. It is the copy's newest reading alone, each answer as it was written there but for the number its version of the
// question has here, and none of it where this store's version asks another question, of another model or by another setting. The
// stories themselves stay in the copy: each answer carries the title, the link and the sentence it rests on.
public sealed partial class OrderNewsReader
{
    public const string NoReading = "the copy holds no reading of the paper trades";

    public const string AnotherQuestion = "the copy's reading was not made by the question, the model and the settings this store's version holds";

    const string ReadingAnswers = @"
        SELECT session_date, slot, index_code, who, ticker, listed, run_id, family, last_day, price, stops, binds, state, reasons, detail, pin, read_at FROM order_news
        WHERE slot = '" + Trade + @"' AND run_id = COALESCE($run_id, (SELECT run_id FROM order_news WHERE slot = '" + Trade + @"' ORDER BY rowid DESC LIMIT 1))
        ORDER BY session_date, index_code, who, ticker, listed;";

    static readonly string[] AnswerKey = ["session_date", "slot", "index_code", "who", "ticker", "listed", "run_id"];

    // Every answer of one reading of the paper trades, or of the newest where none is named.
    static async Task<IReadOnlyList<StoredRow>> ReadingAsync(SqliteConnection connection, string? run, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = ReadingAnswers;
        command.Parameters.AddWithValue("$run_id", (object?)run ?? DBNull.Value);

        return await BroughtRows.RowsAsync(command, cancellation);
    }

    // The newest reading of the paper trades in the store a folder holds, added to this one with the word and only counted without it.
    public async Task<bool> BringAsync(string folder, bool word, TextWriter output, TextWriter error, CancellationToken cancellation = default)
    {
        var (file, refused) = BroughtRows.CopyIn(folder, databaseFile);

        if (refused is not null)
        {
            return await Refused(refused);
        }

        IReadOnlyList<StoredRow> answers;
        OrderNewsPin? there;
        OrderNewsPin? here;

        await using (var copy = await BroughtRows.ReadingAsync(file, cancellation))
        {
            answers = await ReadingAsync(copy, null, cancellation);
            there = answers.Count > 0 && answers[0]["pin"] is long version ? await PinNumberedAsync(copy, version, cancellation) : null;
        }

        await using (var store = await BroughtRows.ReadingAsync(databaseFile, cancellation))
        {
            here = await NewestPinAsync(store, cancellation);
        }

        if (answers.Count == 0)
        {
            return await Refused(NoReading);
        }

        if (here is null)
        {
            return await Refused(NoPin);
        }

        if (there is null || !AsksAlike(there, here))
        {
            return await Refused(AnotherQuestion);
        }

        var run = (string)answers[0]["run_id"];

        await output.WriteLineAsync(FormattableString.Invariant($"{Stage}: the copy's newest reading of the paper trades is {run}, of {answers.Count} answers; its version {there.Id} of the question is version {here.Id} here"));

        return await BroughtRows.AddAsync(
            databaseFile,
            dataRoot,
            new BroughtInto(Stage, AnswerKey, (store, stop) => ReadingAsync(store, run, stop), InsertOrder),
            [.. answers.Select(answer => answer.With("pin", here.Id))],
            word,
            output,
            error,
            cancellation);

        async Task<bool> Refused(string why)
        {
            await error.WriteLineAsync($"{Stage}: {why}, so nothing is brought");

            return false;
        }
    }
}
