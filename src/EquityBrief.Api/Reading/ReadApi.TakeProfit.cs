using System.Globalization;
using EquityBrief.Api.Passes;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// Selling at the take-profit during the day on the pages: each account's long test and paper records through Paper trading's one
// reader, and the operator's word, written only from the monthly run that decides it.
// see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
public sealed partial class ReadApi
{
    public Task<IReadOnlyList<TakeProfitAccount>> TakeProfitAccountsAsync() => KeptAsync("take-profit-accounts", Paper.TakeProfitAccountsAsync);

    // Each account's stops tested another way, drawn beneath the take-profit's.
    public Task<IReadOnlyList<StopAccount>> StopAccountsAsync() => KeptAsync("stop-accounts", Paper.StopAccountsAsync);

    public Task<TakeProfitWord?> TakeProfitWordAsync() => Paper.TakeProfitWordAsync();

    // Whether the entry's control counts today, by the session's own day.
    public bool TakeProfitCanBeDecided => TakeProfitDue.CanDecide(clock.SessionDateAt(clock.UtcNow));

    public async Task<RequestWritten> DecideTakeProfitAsync(bool duringTheDay)
    {
        if (!TakeProfitCanBeDecided)
        {
            return new RequestWritten(false, TakeProfitDue.Refused);
        }

        await using var connection = Open();
        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertTakeProfitWord;
        insert.Parameters.AddWithValue("$press", duringTheDay ? TakeProfitVariants.DuringTheDay : TakeProfitVariants.AfterAClose);
        insert.Parameters.AddWithValue("$pressed_at", clock.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

        await insert.ExecuteNonQueryAsync();

        return new RequestWritten(true, duringTheDay ? TakeProfitDue.Chosen : TakeProfitDue.KeptAsItIs);
    }
}
