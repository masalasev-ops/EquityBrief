using System.Globalization;
using EquityBrief.Api.Reading;
using EquityBrief.Core.History;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The marking page reads the sessions either side of a mark and no more, and lists what its tests say over every session a code
// traded: the sixty-third move back counted, the sixth session after it counted, the long history's row kept where both hold a
// session and a session it holds without volume read from neither.
// see: A history-ends mark ends only the member span it falls in, and a mark inside a span the stock trades on past is settled by its filer and its prices
public partial class ReadSurface
{
    [Fact]
    public async Task TheMarkingPageReadsASpanAroundAMarkAndListsWhatEverySessionWouldSay()
    {
        using var store = new TemporaryStore().Migrated();

        // Weekday sessions from 2010-01-04, the mark on the 101st. Of the 63 moves up to it the first 32 are near 5% and the last 31
        // a tenth of a percent, so their median is near 5% and the 15% move after it carries on; over one move fewer it would jump.
        var days = Enumerable.Range(0, 200).Select(day => new DateOnly(2010, 1, 4).AddDays(day)).Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday).Take(130).ToArray();
        const int mark = 100;

        static decimal Close(int at) => at > mark ? 11.50m : at is >= 38 and <= 69 ? (at % 2 == 0 ? 10.50m : 10.00m) : at % 2 == 0 ? 10.00m : 10.01m;

        // What each code trades to and the spans it is a member over.
        (string Ticker, int Last, (int Joined, int? Left)[] Spans)[] codes =
        [
            ("SIX", 107, [(0, null)]),
            ("FIVE", 106, [(0, null)]),
            ("AWAY", 107, [(0, 50)]),
            ("BOTH", 106, [(0, 50), (103, null)]),
        ];

        var expected = new List<(string Ticker, string Price)>();

        foreach (var (ticker, last, spans) in codes)
        {
            var traded = new List<SweepBar>();

            foreach (var at in Enumerable.Range(0, last + 1))
            {
                var day = days[at].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var close = Close(at).ToString("0.00", CultureInfo.InvariantCulture);

                // SIX stands whole in the long history, so each side's sessions are one table's alone; the rest pass between the two.
                var inLong = ticker == "SIX" || at is <= 80 or (>= 101 and <= 103);

                // The session after the mark stands in the long history with no share traded.
                if (inLong)
                {
                    store.Execute(FormattableString.Invariant($"INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES ('{ticker}', '{day}', '{close}', '{close}', '{close}', '{close}', NULL, {(at == 101 ? 0 : 1000)}, 'r');"));
                }

                // The store's own sessions from the 61st, a price of its own where the long history holds the session.
                if (at >= 60)
                {
                    var own = inLong ? "99.00" : close;

                    store.Execute(FormattableString.Invariant($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('{ticker}', '{day}', '{own}', '{own}', '{own}', '{own}', 1000, 'bulk', '2010-07-01T21:10:00Z', '{own}');"));
                }

                if (at != 101)
                {
                    traded.Add(new SweepBar(days[at], Close(at), Close(at), Close(at), 1000, Close(at)));
                }
            }

            foreach (var (joined, left) in spans)
            {
                store.Execute(FormattableString.Invariant($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('MID', '{ticker}', '{days[joined]:yyyy-MM-dd}', {(left is { } end ? FormattableString.Invariant($"'{days[end]:yyyy-MM-dd}'") : "NULL")}, 'fund', 'r');"));
            }

            store.Execute(FormattableString.Invariant($"INSERT INTO session_mark (ticker, session_date, kind, says, ruled, run_id) VALUES ('{ticker}', '{days[mark]:yyyy-MM-dd}', 'history ends', 'e', '2026-11-08T00:00:00Z', 'r');"));

            if (LongMarks.Odd(days[mark], [.. spans.Select(span => ("MID", days[span.Joined], span.Left is { } end ? days[end] : (DateOnly?)null))], [.. traded.Select(bar => bar.Session)]))
            {
                expected.Add((ticker, LongMarks.PriceOf(traded, days[mark], days)));
            }
        }

        store.Execute("INSERT INTO long_market_bar (series, session_date, open, high, low, close, run_id) VALUES " + string.Join(", ", days.Select(day => FormattableString.Invariant($"('GSPC', '{day:yyyy-MM-dd}', '1', '1', '1', '1', 'r')"))) + ";");

        var view = await new ReadApi(store.DatabaseFile, SystemClock.ForUnitedStatesSessions()).MarkingAsync();

        Assert.Equal([("BOTH", LongMarks.Continues), ("SIX", LongMarks.Continues)], expected.OrderBy(one => one.Ticker, StringComparer.Ordinal));
        Assert.Equal(expected.OrderBy(one => one.Ticker, StringComparer.Ordinal), view.ToRule.Select(row => (row.Ticker, row.Price)).OrderBy(one => one.Ticker, StringComparer.Ordinal));
        Assert.All(view.ToRule, row => Assert.Equal((days[mark], LongMarks.NotOnFile), (row.Session, row.Filer)));
    }
}
