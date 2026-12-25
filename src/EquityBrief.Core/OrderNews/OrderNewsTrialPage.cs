using System.Globalization;
using EquityBrief.Core.Paper;

namespace EquityBrief.Core.OrderNews;

// One reading of the trial: the version of the question and the model it was read by, whether the version puts a yes to a third
// look, the night its trades stand as of, each trade with whether every story of its days was answered, the orders counted apart,
// the day a trade is one of them from, the trades drawn for marking, and each mark by the story it reads under.
public sealed record TrialReading(
    long Version,
    string Model,
    bool ThirdLook,
    DateOnly Night,
    IReadOnlyList<(TrialRead Read, bool Whole)> Trades,
    IReadOnlyList<(TrialRead Read, bool Whole)> Apart,
    DateOnly? Since,
    IReadOnlySet<string> Drawn,
    IReadOnlyDictionary<(string Ticker, string Story), TrialMark> Marks);

// A reading of the trial as its reader answers it: what it comes to against the limit, its two counts with and without the second
// look, by strategy and index and by how many stories each stock had, and two numbered lists, every story that would have stopped
// a buy and every trade whose bad news was missed. A trade not read whole stands in no count.
// see: The news question is tried on every paper trade before it stops a buy
public static class OrderNewsTrialPage
{
    public static IReadOnlyList<string> Lines(TrialReading reading)
    {
        TrialRead[] read = [.. reading.Trades.Where(one => one.Whole).Select(one => one.Read)];
        TrialRead[] apart = [.. reading.Apart.Where(one => one.Whole).Select(one => one.Read)];
        var (both, first) = (Count(read, true), Count(read, false));
        var unread = reading.Trades.Count - read.Length;
        var stopping = Stopping(read, reading);
        var stoppingApart = Stopping(apart, reading);
        var missed = MissedRows(read, reading);

        return
        [
            Text($"# The news question tried on the paper trades: version {reading.Version}"),
            string.Empty,
            FormattableString.Invariant($"{Many(reading.Trades.Count, "paper trade", "paper trades")} as the night of {reading.Night:d MMM yyyy} left them, each read by {reading.Model} as if on the morning of its buy") + (unread == 0 ? ", every one whole." : Text($". {unread} could not be read whole and stand in no count.")),
            Text($"Wrong stops are counted over all {read.Length} trades read. Misses are counted on {both.Marked} of them, drawn by a fixed seed and marked before any answer was seen."),
            string.Empty,
            "**" + Capital(OrderNewsTrial.Verdict(both)) + ".**",
            .. both.Missed > both.Caught ? [string.Empty, Text($"**It missed more of the {both.Marked} marked trades than it rightly stopped among them: {both.Missed} missed, {both.Caught} rightly stopped.**")] : Array.Empty<string>(),
            string.Empty,
            $"| | {(reading.ThirdLook ? "With its later looks" : "With the second look")} | The first look alone |",
            "|---|---|---|",
            Row($"Buys stopped by news, of {read.Length}", both.Stopped, first.Stopped),
            Row($"Of those, stopped wrongly", both.Wrongly, first.Wrongly),
            Row($"Resting on stories not marked yet", both.Unmarked, first.Unmarked),
            Row($"Of the {both.Marked} marked, trades with real bad company news", both.WithBad, first.WithBad),
            Row($"Of those, missed", both.Missed, first.Missed),
            Row($"Of the {both.Marked} marked, rightly stopped", both.Caught, first.Caught),
            Row($"Stories and filings read", both.Stories, first.Stories),
            string.Empty,
            Text($"Results due within {OrderNewsDays.ResultsWithin} trading days stop {Many(read.Count(one => one.Morning.ResultsStop), "buy", "buys")} of the {read.Length}, {read.Count(one => one.Morning.ResultsStop && OrderNewsTrial.Stopping(one).Count > 0)} of them stopped by news too. They are in neither count."),
            string.Empty,
            Text($"A fall of {FirstClose.Large:0} typical days' moves or more on the company's own news stops {Many(read.Count(OrderNewsTrial.StoppedByAFall), "buy", "buys")} of the {read.Length}, {read.Count(one => OrderNewsTrial.StoppedByAFall(one) && OrderNewsTrial.Stopping(one).Count > 0)} of them stopped by news too. They are in neither count."),
            string.Empty,
            "## By strategy and index",
            string.Empty,
            .. Table("Strategy and index", OrderNewsTrial.ByStrategy(read, one => one.Trade).Select(group => (OrderChanges.AsDrawn(group.First().Trade.Order.Who), group.ToArray()))),
            string.Empty,
            "## By how many stories and filings the stock had",
            string.Empty,
            .. Table("Stories", OrderNewsTrial.Bands.Select(band => (band.Name, read.Where(one => OrderNewsTrial.BandOf(one.Stories.Count) == band.Name).ToArray()))),
            string.Empty,
            "## Every story or filing that would have stopped a buy",
            string.Empty,
            .. stopping.Count == 0 ? ["None."] : StoppingTable(reading, stopping, 1),
            string.Empty,
            Text($"## Every one of the {both.Marked} marked trades whose bad news was missed"),
            string.Empty,
            .. missed.Count == 0 ? ["None."] : (string[])[
                "| # | Stock | Strategy and index | Story | Out | Within its 10 trading days at the buy | Where it was lost | How the trade ended | My reading |",
                "|---|---|---|---|---|---|---|---|---|",
                .. missed.Select((row, at) => Text($"| {at + 1} | {row}")),
            ],
            string.Empty,
            "## Counted apart: the orders the corrections of the question never saw",
            string.Empty,
            Text($"{Many(reading.Apart.Count, "order", "orders")}: every one waiting now") + (reading.Since is { } since ? FormattableString.Invariant($", and every trade picked from {since:d MMM yyyy} on") : string.Empty) + Text($". {Many(Count(apart, true).Stopped, "is", "are")} stopped by news, {Count(apart, true).Wrongly} of them wrongly and {Count(apart, true).Unmarked} resting on stories not marked yet. Their misses are not counted."),
            string.Empty,
            .. stoppingApart.Count == 0 ? [] : StoppingTable(reading, stoppingApart, stopping.Count + 1),
        ];

        TrialCount Count(IReadOnlyCollection<TrialRead> of, bool secondLook) => OrderNewsTrial.Count(of, reading.Drawn, reading.Marks, secondLook);

        IEnumerable<string> Table(string what, IEnumerable<(string Name, TrialRead[] Read)> rows) =>
        [
            $"| {what} | Read | Stopped by news | Wrongly | Wrongly for every 100 stories | Marked | With real bad news | Missed | First look alone: stopped | Wrongly | Missed | Stopped by results |",
            "|---|---|---|---|---|---|---|---|---|---|---|---|",
            .. rows.Select(row =>
            {
                var (two, one) = (Count(row.Read, true), Count(row.Read, false));

                return Text($"| {row.Name} | {two.Read} | {two.Stopped} | {two.Wrongly} | {(two.WrongPerHundred is { } per ? per.ToString("0.0", CultureInfo.InvariantCulture) : "no story")} | {two.Marked} | {two.WithBad} | {two.Missed} | {one.Stopped} | {one.Wrongly} | {one.Missed} | {row.Read.Count(read => read.Morning.ResultsStop)} |");
            }),
        ];
    }

    // One row a story that stopped a buy under either count, with every buy of its stock it stopped, the stocks in their order.
    static IReadOnlyList<string> Stopping(IReadOnlyList<TrialRead> reads, TrialReading reading) =>
    [
        .. reads
            .SelectMany(read => OrderNewsTrial.Stopping(read, secondLook: false).Select(first => (Read: read, First: first)))
            .GroupBy(one => (one.Read.Trade.Order.Ticker, one.First.Id))
            .OrderBy(group => group.Key.Ticker, StringComparer.Ordinal).ThenByDescending(group => group.First().First.At)
            .Select(group =>
            {
                var story = group.First().First;
                var trades = string.Join("; ", group.Select(one => Text($"{OrderChanges.AsDrawn(one.Read.Trade.Order.Who)}, {(one.Read.Trade.Order.Day <= reading.Night ? "bought" : "waiting for")} {one.Read.Trade.Order.Day:d MMM}: {one.Read.Trade.Outcome}")));

                return Text($"{group.Key.Ticker} | {Titled(story)} | {story.On:d MMM} | {story.Kind} | {Cell(story.Sentence ?? "none")} | {Held([.. group.Select(one => one.Read)], story.Id)} | {trades} | {Reading(reading, group.Key.Ticker, story.Id)} |");
            }),
    ];

    // Whether a story still stops a buy once its later looks are read, on the first of its buys it does stop, and why where it stops
    // none of them.
    static string Held(IReadOnlyList<TrialRead> reads, string id)
    {
        if (reads.SelectMany(read => OrderNewsTrial.Stopping(read)).FirstOrDefault(story => story.Id == id) is { } stops)
        {
            return stops.State == StoryRead.Waits
                ? FormattableString.Invariant($"yes, to {stops.Settled:d MMM}: {stops.Why}")
                : "yes" + (stops.From is { } results ? FormattableString.Invariant($", counted from its results of {results:d MMM}") : string.Empty);
        }

        return reads.SelectMany(read => read.Stories).FirstOrDefault(story => story.Id == id) is { State: StoryRead.LetGo or StoryRead.Bad } gone
            ? "no: " + (gone.Why ?? "its 10 trading days are over")
            : "no, so it stops nothing";
    }

    static IEnumerable<string> StoppingTable(TrialReading reading, IReadOnlyList<string> rows, int from) =>
    [
        $"| # | Stock | Story | Out | Kind | The sentence it rests on | {(reading.ThirdLook ? "Its later looks hold" : "Its second look holds")} | The buys it stopped | My reading |",
        "|---|---|---|---|---|---|---|---|---|",
        .. rows.Select((row, at) => Text($"| {at + from} | {row}")),
    ];

    static IReadOnlyList<string> MissedRows(IReadOnlyList<TrialRead> reads, TrialReading reading) =>
    [
        .. reads
            .Where(read => reading.Drawn.Contains(read.Trade.Key))
            .OrderBy(read => read.Trade.Order.Ticker, StringComparer.Ordinal).ThenBy(read => read.Trade.Order.Day)
            .SelectMany(read => OrderNewsTrial.Missed(read, reading.Marks).Select(story => Text($"{read.Trade.Order.Ticker} | {OrderChanges.AsDrawn(read.Trade.Order.Who)} | {Titled(story)} | {story.On:d MMM} | {(OrderNewsDays.StopsOn(story.On, read.Trade.Order.Day) ? "yes" : "no, so it would have stopped nothing")} | {OrderNewsTrial.LostAt(read, story)} | {read.Trade.Outcome} | {Reading(reading, read.Trade.Order.Ticker, story.Id)} |"))),
    ];

    static string Reading(TrialReading reading, string ticker, string story) =>
        reading.Marks.TryGetValue((ticker, story), out var mark) ? (mark.Bad ? "Real bad news: " : "Not bad news: ") + Cell(mark.Why) : "not marked yet";

    static string Titled(StoryRead story) => (story.Link is { } link ? $"[{Cell(story.Title)}]({link})" : Cell(story.Title)) + ", " + story.Source;

    // Words as a table's cell holds them: on one line, with nothing that would end the cell or the title of a link.
    static string Cell(string words) =>
        string.Join(' ', words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Replace("|", "\\|", StringComparison.Ordinal).Replace("[", "(", StringComparison.Ordinal).Replace("]", ")", StringComparison.Ordinal);

    static string Row(FormattableString what, int both, int first) => Text($"| {Text(what)} | {both:#,0} | {first:#,0} |");

    static string Many(int count, string one, string many) => Text($"{count:#,0} {(count == 1 ? one : many)}");

    static string Capital(string words) => char.ToUpperInvariant(words[0]) + words[1..];

    static string Text(FormattableString words) => FormattableString.Invariant(words);
}
