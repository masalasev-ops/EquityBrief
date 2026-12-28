using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Releases;

namespace EquityBrief.Worker.OrderNews;

// The one order an operator's word names: the strategy that placed it, on its index, and its stock.
public sealed record NamedOrder(string Index, string Family, string Ticker);

// An order of a strategy's held from buying for a day on the operator's word. Its morning's answer is written once more beside itself
// with their reason added, so each account and page reads it held that day, and no stored price, order, trade or answer is changed. A
// read of the same morning made again keeps the word. It binds until the day's own night has worked its orders, and is refused after.
// see: The operator's word holds a strategy's order from buying for one day, written beside the morning's answer and never over it
public sealed partial class OrderNewsReader
{
    public const string OnWord = "word";

    const string NewestAnswer = @"
        SELECT rowid, detail FROM order_news
        WHERE session_date = $day AND slot = $slot AND index_code = $index AND who = $who AND ticker = $ticker AND listed = $listed
        ORDER BY rowid DESC
        LIMIT 1;";

    const string NewestSession = "SELECT MAX(session_date) FROM bar;";

    // Whether the order is held for today: written with the word given and printed alone without it. It says why where it is not.
    public async Task<bool> HoldAsync(NamedOrder named, string why, bool write, TextWriter output, TextWriter error, CancellationToken cancellation = default)
    {
        var day = clock.SessionDateAt(clock.UtcNow);

        async Task<bool> RefusedAsync(string because)
        {
            await error.WriteLineAsync($"{Stage}: {named.Ticker} is not held: {because}");

            return false;
        }

        if (ReleaseCalendar.Exchange.IsSession(day) != true)
        {
            return await RefusedAsync($"{Text(day)} is no trading day");
        }

        await using var connection = await OpenAsync(cancellation);

        await using (var newest = connection.CreateCommand())
        {
            newest.CommandText = NewestSession;

            if (await newest.ExecuteScalarAsync(cancellation) is string stored && Day(stored) >= day)
            {
                return await RefusedAsync($"the night of {Text(day)} has worked its orders already");
            }
        }

        var (orders, _) = await OrdersAsync(day, cancellation);

        if (orders.Where(one => one.Index == named.Index && one.Family == named.Family && one.Ticker == named.Ticker).ToArray() is not [var order])
        {
            return await RefusedAsync($"no order of that strategy's on {named.Index} could buy it on {Text(day)}");
        }

        await using var select = connection.CreateCommand();

        select.CommandText = NewestAnswer;

        foreach (var (name, value) in new[] { ("$day", Text(day)), ("$slot", Morning), ("$index", order.Index), ("$who", order.Who), ("$ticker", order.Ticker), ("$listed", Text(order.Listed)) })
        {
            select.Parameters.AddWithValue(name, value);
        }

        long row;
        OrderMorning stands;

        await using (var reader = await select.ExecuteReaderAsync(cancellation))
        {
            if (!await reader.ReadAsync(cancellation))
            {
                return await RefusedAsync("the morning's own read has not answered it yet");
            }

            (row, stands) = (reader.GetInt64(0), OrderMorning.FromJson(reader.GetString(1)));
        }

        var held = stands with { OnYourWord = why.Trim().TrimEnd('.') };

        await output.WriteLineAsync(LineOf(new OrderRead(order, held)));

        if (stands.OnYourWord == held.OnYourWord)
        {
            await output.WriteLineAsync($"{Stage}: it is held so already, so nothing is written");

            return true;
        }

        if (!write)
        {
            await output.WriteLineAsync($"{Stage}: nothing is written without the word");

            return true;
        }

        var working = new Working(RunIdFor(clock.UtcNow), clock.UtcNow, null, output);

        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText = InsertOnYourWord;
            insert.Parameters.AddWithValue("$run_id", working.RunId);
            insert.Parameters.AddWithValue("$state", held.State);
            insert.Parameters.AddWithValue("$reasons", string.Join(',', held.Reasons));
            insert.Parameters.AddWithValue("$detail", held.ToJson());
            insert.Parameters.AddWithValue("$read_at", Instant(working.Started));
            insert.Parameters.AddWithValue("$row", row);

            working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
        }

        await RecordAsync(working, "ok", new { said = $"{order.Ticker}, {OrderChanges.AsDrawn(order.Who)}: held for {OrderChanges.Day(day)} on the operator's word: {held.OnYourWord}", kind = OnWord, session = Text(day), held = 1 }, cancellation);
        await output.WriteLineAsync($"{Stage}: 1 row added under the run {working.RunId}, and nothing that stood is changed");

        return true;
    }
}
