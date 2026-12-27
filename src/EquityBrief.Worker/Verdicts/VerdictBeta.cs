using System.Globalization;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Verdicts;

// A half's beta: its closed picks holding a beta reading on their nights, those holding none, which are left out of both
// lines, the mean of the readings, and the mean result after beta over the picks whose fund move is held.
public sealed record VerdictBeta(int Picks, int NoReading, double? Beta, int AfterPicks, double? AfterBeta);

// How jumpy a rule's picks are: each closed pick's beta its ledger reading on the night that listed it, and its result after
// beta its result less its beta times its index's fund's move from that night's close to the close of the session it sold
// on, stated in its risk as the fund line states a result's edge over the fund, a book's holding in the dollar it bought.
// see: A pick's beta is its ledger reading on its night, and its result after beta takes its fund's move times that beta
public static class VerdictBetas
{
    public static int Place { get; } = LedgerReadings.IndexOf("beta");

    // A pick the half closed: one the account could walk, with its result and the session it sold on, its lead in the half's mean.
    public static bool Closed(VerdictPick pick) =>
        pick.NoTrade is null && !pick.Outlying && pick.Result is not null && pick.Sold is not null && pick.Buy is { } buy && buy > 0m
        && (pick.BookHoldings is not null || (pick.Stop is { } stop && stop < buy));

    // The versions before the catalogue's now under which the build's rows from the long history read beta as the version
    // now reads it, each to within a thousandth: the move after them changed the night's beta alone, so a night's own row
    // under one of them is not taken.
    // see: A pick's beta is read off a history row of the readings version before, its beta within a thousandth of today's
    public static IReadOnlySet<string> HistoryBetaUnchangedUnder { get; } = new HashSet<string>(StringComparer.Ordinal) { "2fb4eb142f91" };

    // The beta a stored list of readings holds, none where the list was read under another catalogue whose history beta
    // differs, where a night wrote it under another catalogue, or where it holds none.
    public static double? Of(string readings, string pin, string source)
    {
        if (pin != LedgerReadings.Version && !(source == Ledger.SetupLedger.BuildSource && HistoryBetaUnchangedUnder.Contains(pin)))
        {
            return null;
        }

        var values = System.Text.Json.JsonSerializer.Deserialize<double?[]>(readings) ?? [];

        return Place < values.Length && values[Place] is { } beta && double.IsFinite(beta) ? beta : null;
    }

    const string BarsTo = @"
        SELECT session_date, high, low, close, volume, open, raw_close FROM bar
        WHERE ticker = $ticker AND session_date <= $night ORDER BY session_date DESC LIMIT $count;
    ";

    // A stock's beta on a night its readings hold none of use for, worked by the ledger's own function over the year of the
    // stock's stored prices to the night, a year the store falls short of reaching back into the pulled history as the night
    // reads it, against its index's own series; none where the stock holds no price on the night or the year is short or
    // holds a gap.
    // see: A pick whose night holds no usable beta reading has it worked by the ledger's own function from the stored prices
    public static async Task<double?> WorkedAsync(SqliteConnection connection, string ticker, DateOnly night, IReadOnlyList<(DateOnly Session, double Close)> market, CancellationToken cancellation)
    {
        var bars = new List<SweepBar>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = BarsTo;
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$count", FactorReadings.YearBars);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                bars.Add(new SweepBar(
                    DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Money.FromStorage(reader.GetString(1)),
                    Money.FromStorage(reader.GetString(2)),
                    Money.FromStorage(reader.GetString(3)),
                    reader.GetInt64(4),
                    Money.FromStorage(reader.GetString(5)),
                    reader.IsDBNull(6) ? 0m : Money.FromStorage(reader.GetString(6))));
            }
        }

        if (bars.Count == 0 || bars[0].Session != night)
        {
            return null;
        }

        bars.Reverse();

        if (bars.Count < FactorReadings.YearBars)
        {
            bars.InsertRange(0, await Indices.IndexFamilies.BeforeTheYearAsync(connection, null, ticker, bars[0], FactorReadings.YearBars - bars.Count, cancellation));
        }

        // A year missing a session inside it is read by nothing, the exchange's table saying which day was one.
        // see: Bars are never interpolated
        for (var at = 1; at < bars.Count; at++)
        {
            if (bars[at - 1].Session >= Core.Bars.ExchangeClosures.CoveredFrom && bars[at].Session <= Core.Bars.ExchangeClosures.CoveredThrough
                && Core.Bars.ExchangeClosures.SessionsBetween(bars[at - 1].Session, bars[at].Session).Count != 0)
            {
                return null;
            }
        }

        return FactorReadings.Beta(bars, bars.Count - 1, market, FactorReadings.YearBars - 1) is { } beta && double.IsFinite(beta) ? beta : null;
    }

    // A closed pick's result after beta, none where the fund holds no close on or before either session.
    public static double? AfterBeta(VerdictPick pick, double beta, IReadOnlyList<(DateOnly Session, decimal Close)> fund)
    {
        if (!Closed(pick) || CloseOn(fund, pick.Listed) is not { } from || CloseOn(fund, pick.Sold!.Value) is not { } to || from <= 0m)
        {
            return null;
        }

        var result = pick.Result!.Value;
        var price = Statistic.FromPrice(pick.Buy!.Value);
        var risk = pick.BookHoldings is not null ? price : price - Statistic.FromPrice(pick.Stop!.Value);

        return FundLine.Edge(result, price, risk, Statistic.FromPrice(from), Statistic.FromPrice(to)) is { } overFund
            ? result - (beta * (result - overFund))
            : null;
    }

    // The fund's close on a session, or on the last session before it that it holds one on.
    static decimal? CloseOn(IReadOnlyList<(DateOnly Session, decimal Close)> fund, DateOnly session)
    {
        decimal? held = null;

        foreach (var (day, close) in fund)
        {
            if (day > session)
            {
                break;
            }

            held = close;
        }

        return held;
    }

    // The half's beta over its closed picks, each with its reading and its result after beta.
    public static VerdictBeta Over(IReadOnlyList<(VerdictPick Pick, double? Beta, double? After)> picks)
    {
        var closed = picks.Where(one => Closed(one.Pick)).ToArray();
        var read = closed.Where(one => one.Beta is not null).ToArray();
        var after = read.Where(one => one.After is not null).ToArray();

        return new VerdictBeta(
            read.Length,
            closed.Length - read.Length,
            read.Length > 0 ? read.Average(one => one.Beta!.Value) : null,
            after.Length,
            after.Length > 0 ? after.Average(one => one.After!.Value) : null);
    }
}
