using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Time;
using EquityBrief.Core.Verdicts;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.SharedAccounts;

// Every order the running strategies of an index would have placed over the long history, each strategy walked as the verdict sums
// walk its account, with what that account ended with and the chance of luck of its results. It reads the store and writes nothing
// to it.
// see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
public sealed class SharedGather(IClock clock, string databaseFile, string dataRoot, TextWriter output, Func<Task> safePoint)
{
    // The newest chance of luck the store holds of a live rule over the long history, with the run that worked it.
    const string StoredChance = @"
        SELECT adjusted, run_id FROM loop_rule
        WHERE history = 'long' AND standing = 'live' AND index_code = $index AND family = $family
        ORDER BY substr(run_id, length(run_id) - 15) DESC LIMIT 1;";

    public async Task<SharedPicks?> OfAsync(string index, CancellationToken cancellation)
    {
        var started = clock.UtcNow;
        IReadOnlyList<RegisterRow> standing;

        await using (var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            standing = ShadowColumn.StandingAt(await PlanPointTest.RegisterRowsAsync(connection, null, cancellation), started);
        }

        var live = standing.Where(row => FamilyRecords.IsLive(row.Candidate)).ToArray();
        var (prices, books) = VerdictSums.Rules(standing, started, index);

        if (await VerdictWalks.LongReadAsync(clock, databaseFile, dataRoot, index, live, output, cancellation) is not { } over)
        {
            return null;
        }

        var fundName = PaperBooks.Fund(index);
        var fund = (await over.LongHistory.SeriesOfAsync([fundName], over.Through, cancellation)).SelectMany(series => series.Closes).Select(one => (one.Session, Close: Statistic.ToPrice(one.Close))).ToArray();
        var industries = await over.StandingHistory.IndustriesAsync(cancellation);
        IReadOnlyDictionary<string, IReadOnlyList<IndustryFrom>> stood;

        await using (var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            stood = await RecipeNight.IndustriesAsync(connection, cancellation);
        }

        var newest = await new WalkForwardTester(clock, databaseFile, dataRoot, output).NewestCutoffAsync(cancellation);
        var strategies = new List<SharedStrategy>();

        async Task Add(string family, string rule, IReadOnlyList<RuleUnderTest> walked, IEnumerable<VerdictHalf> halves)
        {
            var judged = walked.FirstOrDefault(one => one.Rule == rule) is { } own ? RuleTests.JudgeLong(over.Read, [own], newest)[0] : null;
            var (stored, run) = await StoredAsync(index, family, cancellation);

            strategies.Add(new SharedStrategy(
                family,
                rule,
                judged?.Rule.Cap ?? 0,
                judged?.Verdict?.Adjusted,
                judged?.Verdict?.Blocks ?? 0,
                stored,
                run,
                [.. halves.Select(half => HalfOf(index, family, half, industries, fund))]));

            foreach (var half in strategies[^1].Halves)
            {
                output.WriteLine(FormattableString.Invariant($"{SharedAccountTest.Verb}: {StrategyNames.Of(family)} on {index}, {half.Half}: ") + (half.Why ?? FormattableString.Invariant($"{half.Picks.Count} orders, its own account ended with ${half.Known:N0}")));
            }
        }

        foreach (var family in prices)
        {
            await safePoint();

            var walk = VerdictWalks.WalkOf(over, family);

            if (walk.FirstOrDefault(one => one.Standing == RuleTests.Live) is not { } rule)
            {
                continue;
            }

            await Add(family, rule.Rule, walk, new[] { VerdictHalf.Long, VerdictHalf.Recent }.Select(half => VerdictWalks.HalfOf(half, over.Read, walk, over.Inputs.Standing, over.Inputs.Approved, family, output.WriteLine)));
        }

        await safePoint();

        var lay = await VerdictWalks.BookLayAsync(over, output, cancellation);
        var walks = BookRisk.LiveBooks(live, index, lay, over.Inputs.Quality, over.Inputs.Improving).ToArray();

        foreach (var (family, rule) in books)
        {
            await safePoint();

            if (walks.FirstOrDefault(one => one.Rule == rule) is not { Tape: { } tape, Book: { } book } || live.FirstOrDefault(one => one.Candidate == rule) is not { } row)
            {
                throw new InvalidOperationException($"the {family} book on {index} could not be walked at its running settings, so the shared account would be without it");
            }

            await Add(family, rule, VerdictWalks.WalkOf(over, family), BookHalvesOf(over.Read, over.Inputs.Quality, over.Inputs.Improving, index, family, row, tape, book, output));
        }

        return new SharedPicks(
            index,
            over.Through,
            started,
            fundName,
            [.. fund.Select(one => new SharedClose(one.Session, one.Close))],
            over.Read.Calendar,
            [.. strategies.OrderBy(one => SharedPicks.Turns.ToList().IndexOf(one.Family))])
        {
            Industries = strategies.SelectMany(one => one.Halves).SelectMany(half => half.Picks).Select(pick => pick.Ticker).Distinct(StringComparer.Ordinal)
                .Where(stood.ContainsKey).ToDictionary(ticker => ticker, ticker => stood[ticker], StringComparer.Ordinal),
        };
    }

    // One rule's two halves at the settings its row states, the row standing in its running rule's place: a price strategy's off the one
    // walk of its live rule, and a monthly one's holdings at the exit it trades.
    public static async Task<IReadOnlyList<VerdictHalf>> HalvesOfAsync(VerdictWalks.LongRead over, string index, string family, RegisterRow row, TextWriter output, CancellationToken cancellation)
    {
        if (family is not (QualityRule.Name or HeavyweightRule.Name or ImprovingRule.Name))
        {
            var walk = VerdictWalks.WalkOf(over, family);

            return [.. new[] { VerdictHalf.Long, VerdictHalf.Recent }.Select(half => VerdictWalks.HalfOf(half, over.Read, walk, over.Inputs.Standing, over.Inputs.Approved, family, output.WriteLine))];
        }

        var lay = await VerdictWalks.BookLayAsync(over, output, cancellation);
        var (_, _, tape, book) = BookRisk.LiveBooks([row], index, lay, over.Inputs.Quality, over.Inputs.Improving).FirstOrDefault(one => one.Rule == row.Candidate);

        return tape is null || book is null
            ? throw new InvalidOperationException($"the {family} book on {index} could not be walked at the settings given")
            : BookHalvesOf(over.Read, over.Inputs.Quality, over.Inputs.Improving, index, family, row, tape, book, output);
    }

    // A monthly rule's holdings in each half, the earlier years first, at the number of holdings its own row states.
    public static IReadOnlyList<VerdictHalf> BookHalvesOf(LoopRead read, QualityLay? quality, ImprovingLay? improving, string index, string family, RegisterRow row, HeavyweightTape tape, LiveBookWalk book, TextWriter output)
    {
        var parameters = CandidateEvaluator.Read(row.Parameters);
        var exit = BookExits.Of(family, index);
        var holdings = family == QualityRule.Name ? QualityCandidate.SettingsOf(parameters).Holdings : PaperBooks.BookHoldings;
        var (recent, early) = VerdictWalks.BookHalves(
            read,
            family,
            tape,
            book((exit.Moves, exit.Multiple), exit.Half, exit.Placing),
            holdings,
            rebuilt: true,
            output.WriteLine,
            (book, exit),
            RankedBy(index, family, parameters, tape, quality, improving));

        return [early, recent];
    }

    // What a monthly strategy ranks its picks by on the night it chose them: Quality the share of its checks passed and then how
    // cheap the stock is against its own past; Fundamentals the rise in its score and then how much faster its sales grew; and Sector
    // heavyweights the stock's own return over its rule's look-back.
    public static Func<HeavyweightTrade, (double? Order, double? ThenBy)> RankedBy(string index, string family, IReadOnlyDictionary<string, double> parameters, HeavyweightTape tape, QualityLay? quality, ImprovingLay? improving)
    {
        if (family == QualityRule.Name)
        {
            return trade => quality is not null && quality.Readings.TryGetValue(trade.Entry, out var read) && read[trade.Name] is { } one
                ? (QualityRule.Share(one.Passed, one.Applied), one.Place)
                : (null, null);
        }

        if (family == ImprovingRule.Name)
        {
            return trade => improving is not null && improving.Filings[trade.Name].Cast<ImprovingFiling?>().FirstOrDefault(filing => filing!.Value.Session == trade.Entry) is { } one
                ? (ImprovingRule.Rise(one.Passed, one.Applied, one.PassedBefore, one.AppliedBefore), one.GrowthChange)
                : (null, null);
        }

        var (back, skipped) = index == WalkForwardTester.LargeIndex ? (RuleTests.SettingOf(parameters).LookBack, 0)
            : IndexRules.TwelveOne(parameters) ? (HeavyweightSix.TwelveMonths, HeavyweightSix.SkippedMonth)
            : parameters.GetValueOrDefault(IndexHeavyweightCandidate.DesignParameter) == IndexHeavyweightCandidate.DesignA ? ((int)parameters[IndexHeavyweightCandidate.LookBackParameter], 0)
            : ((int)parameters.GetValueOrDefault(IndexHeavyweightCandidate.WindowParameter, HeavyweightSix.BaseWindow), 0);

        return trade => trade.Entry >= back && tape.Close[trade.Name] is var closes && closes[trade.Entry - back] > 0 && double.IsFinite(closes[trade.Entry - skipped])
            ? ((closes[trade.Entry - skipped] / closes[trade.Entry - back]) - 1, null)
            : (null, null);
    }

    // One half as the file keeps it, its orders placed in their night's own order as the sums place them, with what the sums' own
    // walk of its account ended with.
    public static SharedHalf HalfOf(string index, string family, VerdictHalf half, IReadOnlyDictionary<string, string> industries, IReadOnlyList<(DateOnly Session, decimal Close)> fund)
    {
        if (half.Why is { } why)
        {
            return new SharedHalf(half.Half, why, [], [], new Dictionary<string, IReadOnlyList<SharedClose>>(), null, null);
        }

        var places = new Dictionary<DateOnly, int>();
        var known = VerdictSums.Line(index, family, half, fund, []);

        return new SharedHalf(
            half.Half,
            null,
            half.Sessions,
            [.. half.Picks.Select(pick => PickOf(pick, pick.BookHoldings is null ? places[pick.Listed] = places.GetValueOrDefault(pick.Listed) + 1 : 1, industries.GetValueOrDefault(pick.Ticker), Reshuffles(family) ? LaterWeeks : 0))],
            half.Closes.GroupBy(one => one.Key.Ticker, StringComparer.Ordinal).ToDictionary(one => one.Key, one => (IReadOnlyList<SharedClose>)[.. one.OrderBy(held => held.Key.Session).Select(held => new SharedClose(held.Key.Session, held.Value))], StringComparer.Ordinal),
            known.Walk is { Values: [.., var last] } ? last.Value : null,
            known.Walk?.Trades.Count(one => one.Skipped is null));
    }

    // The monthly strategies that choose their stocks on each month's first session, and the weeks after it a part is bought on.
    // see: A monthly reshuffle bought in two or four parts a week apart is tested against buying it all on the day
    public static bool Reshuffles(string family) => family == QualityRule.Name || family == HeavyweightRule.Name;

    public const int LaterWeeks = 3;

    public static SharedPick PickOf(VerdictPick pick, int place, string? industry, int later = 0)
    {
        var trade = pick.Trade(place);

        return new SharedPick(
            pick.Ticker,
            pick.Listed,
            trade?.Bought,
            trade?.Buy,
            trade?.Stop,
            trade?.Ended,
            trade?.Sale,
            place,
            pick.BookHoldings,
            pick.AtTheOpen,
            trade is null ? pick.NoTrade ?? "it bought nothing" : null,
            pick.Order,
            pick.ThenBy,
            pick.Rise,
            industry,
            trade is not null && pick.Edge is { } edge && edge * (pick.Risk ?? Statistic.FromPrice(trade.Buy)) is var lead && double.IsFinite(lead) ? lead : null,
            [.. trade?.Parts.Select(part => new SharedPart(part.On, part.Price, part.Sold, part.Raises)) ?? []])
        {
            AtTheNextOpen = pick.AtTheNextOpen,
            Decided = pick.Decided,
            Reward = pick.Reward,
            Under = pick.Under,
            Later = later > 0 && pick.WeeksLater is { } weeks ? [.. Enumerable.Range(1, later).Select(week => PickOf(weeks(week), place, industry))] : null,
        };
    }

    async Task<(double? Chance, string? Run)> StoredAsync(string index, string family, CancellationToken cancellation)
    {
        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = StoredChance;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$family", family);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation) ? (reader.IsDBNull(0) ? null : reader.GetDouble(0), reader.GetString(1)) : (null, null);
    }
}
