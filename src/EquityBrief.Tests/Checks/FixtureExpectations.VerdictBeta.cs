using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the verdict sums' beta. Over constructed picks and a constructed fund, worked by hand, each closed
// pick's beta its reading on its night and its result after beta, a pick that is no trade and one holding no reading left
// out of both lines, the second counted; and over a constructed store a run reading each closed pick's beta off the
// readings held for its night under the catalogue's version now or a history row under the version before, one read under
// another version, and a night's row under the version before, read by neither; and a night whose readings hold none of
// use worked from the stock's stored prices, as the same line worked here by its definition gives it.
// see: A pick's beta is its ledger reading on its night, and its result after beta takes its fund's move times that beta
// see: A pick's beta is read off a history row of the readings version before, its beta within a thousandth of today's
public partial class FixtureExpectations
{
    static JsonElement BetaExpected => SumsExpected("beta");

    [Fact]
    public void EachClosedPicksBetaAndResultAfterBetaAreTheOnesWorkedByHand()
    {
        var expected = BetaExpected;
        var constructed = expected.GetProperty("constructed");
        var fundAnchors = constructed.GetProperty("fund");
        var sessions = Enumerable.Range(0, 220)
            .Select(day => new DateOnly(2020, 2, 3).AddDays(day))
            .Where(day => day <= new DateOnly(2020, 8, 31) && day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            .ToArray();
        var closes = SumsCloses(sessions, fundAnchors.GetProperty("anchors"));
        var missing = SumsDay(fundAnchors.GetProperty("missing").GetString()!);
        (DateOnly Session, decimal Close)[] fund = [.. sessions.Select((session, at) => (session, closes[at])).Where(one => one.session != missing)];
        var readings = new Dictionary<(DateOnly Night, string Ticker), double>();
        var picks = new List<VerdictPick>();

        foreach (var pick in constructed.GetProperty("picks").EnumerateArray())
        {
            string? Text(string name) => pick.GetProperty(name).ValueKind == JsonValueKind.Null ? null : pick.GetProperty(name).GetString();
            var ticker = Text("ticker")!;
            var listed = SumsDay(Text("listed")!);
            DateOnly? sold = Text("sold") is { } day ? SumsDay(day) : null;
            decimal? buy = Text("buy") is { } price ? SumsMoney(price) : null;
            decimal? stop = Text("stop") is { } level ? SumsMoney(level) : null;
            int? holdings = pick.TryGetProperty("bookHoldings", out var held) ? held.GetInt32() : null;
            string? noTrade = pick.TryGetProperty("noTrade", out var why) ? why.GetString() : null;

            picks.Add(new VerdictPick(ticker, listed, listed, sold, Number(pick.GetProperty("result")), null, null, buy, stop, null, noTrade, holdings));

            if (Number(pick.GetProperty("reading")) is { } beta)
            {
                readings[(listed, ticker)] = beta;
            }
        }

        var line = VerdictSums.Betas(
            VerdictLine.Unwalked("GSPC", "pullback", VerdictHalf.Recent, VerdictLine.Walked, "constructed", 100_000m) with { Rows = [.. picks.Select(pick => (pick, (Core.Cards.PaperTaken?)null))] },
            readings,
            fund);

        // Each pick's beta and its result after beta.
        var rows = expected.GetProperty("rows").EnumerateArray().ToArray();

        Assert.Equal(rows.Length, line.RowBetas.Count);

        for (var at = 0; at < rows.Length; at++)
        {
            AssertSumsNumber(rows[at].GetProperty("beta"), line.RowBetas[at].Beta, 15);
            AssertSumsNumber(rows[at].GetProperty("afterBeta"), line.RowBetas[at].After, 12);
        }

        // The half's beta over its closed picks holding a reading, the one holding none counted apart.
        var half = expected.GetProperty("half");

        Assert.NotNull(line.Beta);
        Assert.Equal(half.GetProperty("picks").GetInt32(), line.Beta.Picks);
        Assert.Equal(half.GetProperty("noReading").GetInt32(), line.Beta.NoReading);
        AssertSumsNumber(half.GetProperty("beta"), line.Beta.Beta, 15);
        Assert.Equal(half.GetProperty("afterPicks").GetInt32(), line.Beta.AfterPicks);
        AssertSumsNumber(half.GetProperty("afterBeta"), line.Beta.AfterBeta, 12);

        // The live line holds no beta.
        Assert.Null(VerdictSums.Betas(VerdictLine.Unwalked("GSPC", "pullback", VerdictHalf.Live, VerdictLine.NotWalked, "none", 0m), readings, fund).Beta);
    }

    // A reading list holding a beta at its place under the catalogue's version now, the rest none.
    static string BetaReadings(double beta)
    {
        var values = new double?[LedgerReadings.Count];

        values[VerdictBetas.Place] = beta;

        return JsonSerializer.Serialize(values);
    }

    [Fact]
    public async Task ARunReadsEachClosedPicksBetaOffItsNightsReadingsAndCountsThoseHoldingNone()
    {
        var sessions = SumsSessions(SumsExpected("account").GetProperty("constructed"));
        using var store = SumsStore(sessions);
        var feed = RecordedTreasuryYieldFeed.FromFolder(SumsFixture);

        Assert.Equal(0, await new VerdictSums(SumsClock(0), store.DatabaseFile, store.Root, feed).RunAsync(proof: false, new StringWriter()));

        const string first = "verdict-sums-20261207T150000Z";
        const string closedPicks = "half = 'recent' AND taken <> 'no trade' AND result IS NOT NULL AND sold IS NOT NULL AND buy IS NOT NULL AND stop IS NOT NULL";
        var closed = Query(store, $"SELECT listed || '|' || ticker FROM verdict_trade WHERE run_id = '{first}' AND {closedPicks} ORDER BY ordinal;");

        Assert.True(closed.Count >= 3, $"Read {closed.Count} closed pick(s), expected at least 3.");
        Assert.Equal([FormattableString.Invariant($"0|{closed.Count}||")], Query(store, $"SELECT beta_picks || '|' || no_beta || '|' || COALESCE(beta, '') || '|' || COALESCE(after_beta, '') FROM verdict_account WHERE run_id = '{first}' AND half = 'recent';"));

        // Two closed picks hold a beta on their nights, and a third one read under another version of the catalogue.
        void Reading(string pick, string readings, string pin)
        {
            var (night, ticker) = (pick.Split('|')[0], pick.Split('|')[1]);

            store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('GSPC', '{night}', '{ticker}', '{readings}', '{pin}', 'build');");
        }

        Reading(closed[0], BetaReadings(1.25), LedgerReadings.Version);
        Reading(closed[1], BetaReadings(0.75), LedgerReadings.Version);
        Reading(closed[2], BetaReadings(2.0), LedgerReadings.Version + "-before");

        Assert.Equal(0, await new VerdictSums(SumsClock(7), store.DatabaseFile, store.Root, feed).RunAsync(proof: false, new StringWriter()));

        const string second = "verdict-sums-20261214T150000Z";

        Assert.Equal([FormattableString.Invariant($"2|{closed.Count - 2}|2")], Query(store, $"SELECT beta_picks || '|' || no_beta || '|' || after_beta_picks FROM verdict_account WHERE run_id = '{second}' AND half = 'recent';"));
        Assert.Equal(1.0, SumsReal(store, $"SELECT beta FROM verdict_account WHERE run_id = '{second}' AND half = 'recent';")!.Value, 15);
        Assert.Equal(["1.25", "0.75"], Query(store, $"SELECT beta FROM verdict_trade WHERE run_id = '{second}' AND beta IS NOT NULL ORDER BY ordinal;"));

        // Each stored result after beta is its result less its beta times SPY's move from its night's close to its sale's,
        // in its own risk, read back off the store.
        foreach (var row in Query(store, $"SELECT listed || '|' || sold || '|' || result || '|' || buy || '|' || stop || '|' || beta || '|' || after_beta FROM verdict_trade WHERE run_id = '{second}' AND beta IS NOT NULL ORDER BY ordinal;"))
        {
            var parts = row.Split('|');
            double Close(string day) => double.Parse(Text(store, $"SELECT close FROM long_market_bar WHERE series = 'SPY' AND session_date <= '{day}' ORDER BY session_date DESC LIMIT 1;"), CultureInfo.InvariantCulture);
            var (result, buy, stop, beta) = (Real(parts[2]), Real(parts[3]), Real(parts[4]), Real(parts[5]));

            Assert.Equal(result - (beta * ((Close(parts[1]) / Close(parts[0])) - 1) * buy / (buy - stop)), Real(parts[6]), 12);
        }

        Assert.Equal(0L, Scalar(store, $"SELECT COUNT(*) FROM verdict_trade WHERE run_id = '{second}' AND after_beta IS NOT NULL AND beta IS NULL;"));
    }

    [Fact]
    public async Task ARunReadsAPicksBetaOffAHistoryRowOfTheVersionBeforeAndNotOffANightsRowOfIt()
    {
        const string before = "2fb4eb142f91";

        Assert.NotEqual(before, LedgerReadings.Version);
        Assert.Equal([before], VerdictBetas.HistoryBetaUnchangedUnder);

        var sessions = SumsSessions(SumsExpected("account").GetProperty("constructed"));
        using var store = SumsStore(sessions);
        var feed = RecordedTreasuryYieldFeed.FromFolder(SumsFixture);

        Assert.Equal(0, await new VerdictSums(SumsClock(0), store.DatabaseFile, store.Root, feed).RunAsync(proof: false, new StringWriter()));

        const string first = "verdict-sums-20261207T150000Z";
        const string closedPicks = "half = 'recent' AND taken <> 'no trade' AND result IS NOT NULL AND sold IS NOT NULL AND buy IS NOT NULL AND stop IS NOT NULL";
        var closed = Query(store, $"SELECT listed || '|' || ticker FROM verdict_trade WHERE run_id = '{first}' AND {closedPicks} ORDER BY ordinal;");

        Assert.True(closed.Count >= 4, $"Read {closed.Count} closed pick(s), expected at least 4.");

        void Reading(string pick, double beta, string pin, string source)
        {
            var (night, ticker) = (pick.Split('|')[0], pick.Split('|')[1]);

            store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('GSPC', '{night}', '{ticker}', '{BetaReadings(beta)}', '{pin}', '{source}');");
        }

        // A history row under the version before, one under the version now, a night's row under the version before and a
        // history row under a version whose history beta read differs.
        Reading(closed[0], 1.5, before, "build");
        Reading(closed[1], 0.5, LedgerReadings.Version, "build");
        Reading(closed[2], 3.0, before, "night");
        Reading(closed[3], 4.0, before + "-earlier", "build");

        Assert.Equal(0, await new VerdictSums(SumsClock(7), store.DatabaseFile, store.Root, feed).RunAsync(proof: false, new StringWriter()));

        const string second = "verdict-sums-20261214T150000Z";

        Assert.Equal([FormattableString.Invariant($"2|{closed.Count - 2}")], Query(store, $"SELECT beta_picks || '|' || no_beta FROM verdict_account WHERE run_id = '{second}' AND half = 'recent';"));
        Assert.Equal(1.0, SumsReal(store, $"SELECT beta FROM verdict_account WHERE run_id = '{second}' AND half = 'recent';")!.Value, 15);
        Assert.Equal([$"{closed[0]}|1.5", $"{closed[1]}|0.5"], Query(store, $"SELECT listed || '|' || ticker || '|' || beta FROM verdict_trade WHERE run_id = '{second}' AND beta IS NOT NULL ORDER BY ordinal;"));

        // The year before the store's own put in, the index's and the third pick's pulled: the night whose row neither version's
        // list gives a beta has it worked from the stored prices, and no figure of the row under the version before is read.
        var (night, stock) = (closed[2].Split('|')[0], closed[2].Split('|')[1]);
        var start = SumsText(sessions[0]);
        var opening = Query(store, $"SELECT close FROM bar WHERE ticker = '{stock}' AND session_date = '{start}';").Single();
        DateOnly[] yearBefore = [.. Enumerable.Range(0, 365).Select(day => new DateOnly(2019, 1, 1).AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];

        store.Execute("INSERT INTO pulled_bar (ticker, session_date, open, high, low, close, raw_close, volume, pull) VALUES "
            + string.Join(", ", yearBefore.Select((day, at) => (day, Close: SumsCents(40m + (at % 9)))).Append((sessions[0], opening)).Select(one => $"('{stock}', '{SumsText(one.Item1)}', '{one.Item2}', '{one.Item2}', '{one.Item2}', '{one.Item2}', '{one.Item2}', 1000, 'p1')")) + ";");
        store.Execute("INSERT INTO long_market_bar (series, session_date, open, high, low, close, run_id) VALUES "
            + string.Join(", ", yearBefore.Select((day, at) => (day, Close: SumsCents(2900m + (10 * (at % 7))))).Select(one => $"('{EquityBrief.Worker.Loop.PlanPointTest.Market}', '{SumsText(one.day)}', '{one.Close}', '{one.Close}', '{one.Close}', '{one.Close}', 'r')")) + ";");

        Assert.Equal(0, await new VerdictSums(SumsClock(14), store.DatabaseFile, store.Root, feed).RunAsync(proof: false, new StringWriter()));

        const string third = "verdict-sums-20261221T150000Z";
        double[] Closes(string sql) => [.. Query(store, sql).Select(Real)];
        double[] Moves(double[] closes) => [.. closes.Skip(1).Zip(closes, (after, prior) => (after / prior) - 1)];
        var own = Moves(Closes($"SELECT close FROM (SELECT session_date, close FROM bar WHERE ticker = '{stock}' AND session_date <= '{night}' UNION ALL SELECT session_date, close FROM pulled_bar WHERE ticker = '{stock}' AND session_date < '{start}' ORDER BY session_date DESC LIMIT 252) ORDER BY session_date;"));
        var on = Moves(Closes($"SELECT close FROM (SELECT session_date, close FROM long_market_bar WHERE series = '{EquityBrief.Worker.Loop.PlanPointTest.Market}' AND session_date <= '{night}' ORDER BY session_date DESC LIMIT 252) ORDER BY session_date;"));
        var slope = own.Zip(on, (one, other) => (one - own.Average()) * (other - on.Average())).Sum() / on.Sum(other => Math.Pow(other - on.Average(), 2));

        Assert.Equal(251, own.Length);
        Assert.Equal(slope, SumsReal(store, $"SELECT beta FROM verdict_trade WHERE run_id = '{third}' AND listed = '{night}' AND ticker = '{stock}';")!.Value, 9);
        Assert.Equal((1.5, 0.5), (SumsReal(store, $"SELECT beta FROM verdict_trade WHERE run_id = '{third}' AND ticker = '{closed[0].Split('|')[1]}' AND listed = '{closed[0].Split('|')[0]}';"), SumsReal(store, $"SELECT beta FROM verdict_trade WHERE run_id = '{third}' AND ticker = '{closed[1].Split('|')[1]}' AND listed = '{closed[1].Split('|')[0]}';")));
    }

    // A stock moving half as far again as its index each session, a year of sessions to the night with the odd one set apart so
    // the slope is no round figure, held to a slope worked here from the two return series: from the stored year, from a stored
    // year that starts late with the sessions before it pulled at another scale, and none where a session is missing, where the
    // stock holds no price on the night and where the year is short.
    // see: A pick whose night holds no usable beta reading has it worked by the ledger's own function from the stored prices
    [Fact]
    public async Task ABetaWorkedFromTheStoredPricesIsTheSlopeOfTheStocksReturnsOnItsIndexsOverTheYear()
    {
        using var store = new TemporaryStore().Migrated();
        DateOnly[] sessions = [.. Enumerable.Range(0, 400).Select(day => new DateOnly(2025, 11, 3).AddDays(day)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && EquityBrief.Core.Bars.ExchangeClosures.IsSession(day)).Take(253)];
        var night = sessions[^1];
        var index = new double[sessions.Length];
        var stock = new decimal[sessions.Length];

        (index[0], stock[0]) = (5_000, 100m);

        for (var at = 1; at < sessions.Length; at++)
        {
            var move = 0.01 * Math.Sin(at);

            index[at] = index[at - 1] * (1 + move);
            stock[at] = Math.Round(stock[at - 1] * (1 + Statistic.ToPrice((1.5 * move) + (at % 7 == 0 ? 0.004 : -0.0005))), 4, MidpointRounding.AwayFromZero);
        }

        void Bars(string table, string ticker, IEnumerable<int> at, decimal scale)
        {
            var (columns, tail) = table == "bar" ? ("source, observed_at", "'eod', '2026-12-01T22:00:00Z'") : ("pull", "'p1'");

            foreach (var one in at)
            {
                var close = (stock[one] * scale).ToString(CultureInfo.InvariantCulture);

                store.Execute($"INSERT INTO {table} (ticker, session_date, open, high, low, close, volume, raw_close, {columns}) VALUES ('{ticker}', '{sessions[one]:yyyy-MM-dd}', '{close}', '{close}', '{close}', '{close}', 1000, '{close}', {tail});");
            }
        }

        Bars("bar", "WHOLE", Enumerable.Range(1, 252), 1m);
        Bars("bar", "LATE", Enumerable.Range(60, 193), 1m);
        Bars("pulled_bar", "LATE", Enumerable.Range(0, 100), 2m);
        Bars("bar", "GAP", Enumerable.Range(0, 253).Where(at => at != 130), 1m);
        Bars("bar", "SHORT", Enumerable.Range(60, 193), 1m);
        Bars("bar", "AWAY", Enumerable.Range(0, 252), 1m);

        (DateOnly Session, double Close)[] market = [.. sessions.Select((session, at) => (session, index[at]))];

        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={store.DatabaseFile};Mode=ReadOnly");
        await connection.OpenAsync();

        Task<double?> Worked(string ticker) => VerdictBetas.WorkedAsync(connection, ticker, night, market, default);

        // The slope by its definition, the covariance over the variance, worked here from the 251 pairs of returns.
        double[] own = [.. Enumerable.Range(2, 251).Select(at => Statistic.FromPrice(stock[at]) / Statistic.FromPrice(stock[at - 1]) - 1)];
        double[] on = [.. Enumerable.Range(2, 251).Select(at => index[at] / index[at - 1] - 1)];
        var slope = own.Zip(on, (one, other) => (one - own.Average()) * (other - on.Average())).Sum() / on.Sum(other => Math.Pow(other - on.Average(), 2));

        Assert.InRange(slope, 1.4, 1.6);
        Assert.Equal(slope, (await Worked("WHOLE"))!.Value, 9);
        Assert.Equal(slope, (await Worked("LATE"))!.Value, 9);
        Assert.Null(await Worked("GAP"));
        Assert.Null(await Worked("SHORT"));
        Assert.Null(await Worked("AWAY"));
    }

    static double Real(string text) => double.Parse(text, CultureInfo.InvariantCulture);
}
