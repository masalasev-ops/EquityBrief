using EquityBrief.Core.OrderNews;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// An order's morning answered again after the operator marked a story of its stock as the wrong one, or took that back. It is the same
// morning worked once more from what the store keeps, with nothing asked of a news provider and no story in it the morning had not
// found: the story marked counts for nothing, so a hold resting on it alone is lifted and one with a second reason stands. The new
// answer is written beside the old, which is changed in nothing. An order whose price was reached already that day, or that buys at
// the open, keeps the answer it stood under then, since what it did that day is done.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public sealed partial class OrderNewsReader
{
    public const string OnPress = "press";

    // Each order's newest answer of a morning whose stock had a story marked, or a mark taken back, since that answer was given.
    const string PressedSince = @"
        SELECT one.rowid, one.index_code, one.who, one.ticker, one.listed, one.detail
        FROM order_news AS one
        WHERE one.session_date = $day AND one.slot = $slot
          AND one.rowid = (
              SELECT MAX(same.rowid) FROM order_news AS same
              WHERE same.session_date = one.session_date AND same.slot = one.slot AND same.index_code = one.index_code
                AND same.who = one.who AND same.ticker = one.ticker AND same.listed = one.listed)
          AND EXISTS (SELECT 1 FROM news_press AS pressed WHERE pressed.ticker = one.ticker AND pressed.pressed_at > one.read_at)
        ORDER BY one.ticker, one.rowid;";

    sealed record Standing(OrderToRead Order, long Row, OrderMorning Morning);

    // How many orders were answered again and changed, and how many of those can buy now that could not, in the words the check says
    // it in; none where no story of theirs was marked since their morning.
    public async Task<string?> AfterPressesAsync(DateOnly day, IReadOnlySet<(string Index, string Who, string Ticker, DateOnly Listed)> reached, DateTimeOffset? until, TextWriter output, CancellationToken cancellation = default)
    {
        var rows = await PressedSinceAsync(day, cancellation);

        if (rows.Count == 0)
        {
            return null;
        }

        var working = new Working(RunIdFor(clock.UtcNow) + "-" + OnPress, clock.UtcNow, until, output);
        var (every, night, _) = await WorkedAsync(day, cancellation);
        Standing[] stand =
        [
            .. every.Where(order => rows.ContainsKey((order.Index, order.Who, order.Ticker, order.Listed)))
                .Select(order => rows[(order.Index, order.Who, order.Ticker, order.Listed)] is var (row, morning) ? new Standing(order, row, morning) : null!)
                .Where(one => one.Morning.NotRead.Count == 0 && !(one.Order.Stops && (one.Order.Price is null || reached.Contains((one.Order.Index, one.Order.Who, one.Order.Ticker, one.Order.Listed))))),
        ];

        if (stand.Length == 0)
        {
            return null;
        }

        var (changed, freed) = (0, 0);

        try
        {
            OrderToRead[] orders = [.. stand.Select(one => one.Order)];

            var known = await KnownAsync(orders, null, night, cancellation);

            working.Known = known;
            working.Industries = market is null ? null : await IndustriesAsync(orders, day, Morning, fromTheStore: true, cancellation);

            foreach (var stock in stand.GroupBy(one => (one.Order.Ticker, one.Morning.At)))
            {
                foreach (var (one, again) in await AnsweredAgainAsync(working, known, day, stock.Key.Ticker, stock.Key.At, [.. stock], cancellation))
                {
                    await KeepAgainAsync(working, one.Row, again, cancellation);

                    changed++;
                    freed += one.Morning.State == OrderMorning.HeldState && again.State != OrderMorning.HeldState ? 1 : 0;

                    await output.WriteLineAsync(LineOf(new OrderRead(one.Order, again)));
                }
            }
        }
        finally
        {
            await ReleaseModelAsync(working, CancellationToken.None);
        }

        if (changed == 0)
        {
            return null;
        }

        var said = FormattableString.Invariant($"{changed} order(s) answered again after a story of theirs was marked as the wrong one or taken back, {freed} of them no longer held back");

        await RecordAsync(working, "ok", new { said, kind = OnPress, session = Text(day), night = Text(night), orders = changed, freed }, cancellation);

        return said;
    }

    async Task<IReadOnlyDictionary<(string Index, string Who, string Ticker, DateOnly Listed), (long Row, OrderMorning Morning)>> PressedSinceAsync(DateOnly day, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = PressedSince;
        command.Parameters.AddWithValue("$day", Text(day));
        command.Parameters.AddWithValue("$slot", Morning);

        var rows = new Dictionary<(string, string, string, DateOnly), (long, OrderMorning)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            rows[(reader.GetString(1), reader.GetString(2), reader.GetString(3), Day(reader.GetString(4)))] = (reader.GetInt64(0), OrderMorning.FromJson(reader.GetString(5)));
        }

        return rows;
    }

    // One stock's orders answered as at their morning's own instant, each that comes to another answer than it stands under. What that
    // morning read of the results, a buyout, the market and the price before the open stands as it was read.
    async Task<IReadOnlyList<(Standing One, OrderMorning Again)>> AnsweredAgainAsync(Working working, Known known, DateOnly day, string ticker, DateTimeOffset at, IReadOnlyList<Standing> stand, CancellationToken cancellation)
    {
        var need = NeededFrom(stand.Select(one => one.Order));
        var stories = await StoriesOfAsync(working, known, ticker, need, story => OrderNewsDays.DayOf(story) >= need && story <= at, ask: true, cancellation, asOf: at);

        if (working.Industries is { } industries)
        {
            industries.AsOf = at;
        }

        var industry = await IndustryAsync(working, known, ticker, day, Morning, cancellation);
        var read = new StockRead(ticker, at, [.. stories.Own.Select(one => ReadAt(known, ticker, stories, one, day, at))])
        {
            ModelCause = working.Model.Why,
            Filer = known.Ciks.ContainsKey(ticker),
            Freed = await FreedAsync(ticker, day, atACheck: false, cancellation),
            Frees = true,
        };

        return
        [
            .. stand.Select(one => (One: one, Again: OrderMorning.Of(one.Order, read with
                {
                    BoughtOut = one.Morning.BoughtOut,
                    Results = one.Morning.Results,
                    FellWith = one.Morning.FellWith,
                    Industry = industry is { Holds: true } ? industry with { BeforeOpen = one.Morning.Industry?.BeforeOpen } : industry,
                }) with
                {
                    Market = one.Morning.Market,
                    OnYourWord = one.Morning.OnYourWord,
                }))
                .Where(one => one.Again.NotRead.Count == 0 && one.Again.ToJson() != one.One.Morning.ToJson()),
        ];
    }

    async Task KeepAgainAsync(Working working, long row, OrderMorning again, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);

        working.Rows += await InsertAgainAsync(connection, working, row, again, clock.UtcNow, cancellation);
    }

    // An order's answer that stands written once more beside itself, changed as given, under this run.
    static async Task<int> InsertAgainAsync(SqliteConnection connection, Working working, long row, OrderMorning again, DateTimeOffset at, CancellationToken cancellation)
    {
        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertAnsweredAgain;
        insert.Parameters.AddWithValue("$run_id", working.RunId);
        insert.Parameters.AddWithValue("$state", again.State);
        insert.Parameters.AddWithValue("$reasons", string.Join(',', again.Reasons));
        insert.Parameters.AddWithValue("$detail", again.ToJson());
        insert.Parameters.AddWithValue("$read_at", Instant(at));
        insert.Parameters.AddWithValue("$row", row);

        return await insert.ExecuteNonQueryAsync(cancellation);
    }
}
