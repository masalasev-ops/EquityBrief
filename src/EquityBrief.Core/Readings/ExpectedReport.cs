namespace EquityBrief.Core.Readings;

// When a company is expected to report next, worked from the days it reported before alone, and how its trading crowded
// around them. The stored days to the next report are counted to the day the report came and so read ahead in the history;
// this reads nothing after the session.
// see: The earnings announcement premium buys at most 5 new stocks a night on an index, ordered by how its past reports crowded its trading
// see: A company's next report is expected 52 weeks after the same quarter's a year before, worked from its past report days alone
public static class ExpectedReport
{
    // The weeks between a quarter's report and the same quarter's a year later, which keeps the weekday.
    public const int WeeksApart = 52;

    // A report made this near before an expected day is that quarter's own, come early.
    public const int AlreadyWithinDays = 45;

    // The past reports a stock's crowding reads, the sessions either side of each and the sessions before them it is read
    // against: three reports and the quarter before the oldest stand inside the year of bars a night holds, where four do not,
    // so the night works the figure the history was tested on.
    public const int Reports = 3;

    public const int Around = 1;

    public const int Before = 63;

    // The day a company is expected to report next after a session: the earliest day 52 weeks after one it reported on that
    // stands after the session and is not a quarter already reported; none where none is.
    public static DateOnly? After(IReadOnlyList<DateOnly> reports, DateOnly session)
    {
        DateOnly? next = null;

        foreach (var report in reports.Where(day => day <= session))
        {
            var expected = report.AddDays(7 * WeeksApart);
            var made = reports.Any(day => day > report && day <= session && expected.DayNumber - day.DayNumber is >= 0 and <= AlreadyWithinDays);

            if (expected > session && !made && (next is not { } held || expected < held))
            {
                next = expected;
            }
        }

        return next;
    }

    // The weekdays from a session to the expected report, the report's own counted, as the stored days to the next report count
    // them; none where none is expected.
    public static int? WeekdaysTo(IReadOnlyList<DateOnly> reports, DateOnly session)
    {
        if (After(reports, session) is not { } expected)
        {
            return null;
        }

        var weekdays = 0;

        for (var day = session.AddDays(1); day <= expected; day = day.AddDays(1))
        {
            weekdays += day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 0 : 1;
        }

        return weekdays;
    }

    // Each day a company stands so many weekdays before the report expected next on that day, oldest first.
    public static IReadOnlyList<DateOnly> DaysBefore(IReadOnlyList<DateOnly> reports, int weekdays) =>
    [
        .. reports.Select(report => report.AddDays(7 * WeeksApart)).Distinct().Order()
            .Select(expected => (Expected: expected, Day: Back(expected, weekdays)))
            .Where(one => After(reports, one.Day) == one.Expected)
            .Select(one => one.Day),
    ];

    // The weekday so many weekdays before a day.
    static DateOnly Back(DateOnly day, int weekdays)
    {
        for (var left = weekdays; left > 0;)
        {
            day = day.AddDays(-1);
            left -= day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 0 : 1;
        }

        return day;
    }

    // How a stock's trading crowded around its past reports: over its last three whose session and the one either side stand by
    // the session given, its shares a day on those three sessions over its shares a day in the 63 before them, averaged; none
    // where it holds fewer than three with those sessions whole. The sessions are in order, each with its shares traded.
    public static double? Crowding(IReadOnlyList<DateOnly> sessions, IReadOnlyList<double> volumes, IReadOnlyList<DateOnly> reports, int at)
    {
        var read = new List<double>();

        foreach (var report in reports.Where(day => day <= sessions[at]).OrderDescending())
        {
            var (low, high) = (0, at + 1);

            while (low < high)
            {
                var middle = (low + high) / 2;

                (low, high) = sessions[middle] < report ? (middle + 1, high) : (low, middle);
            }

            var from = low - Around - Before;

            if (low + Around > at || from < 0)
            {
                continue;
            }

            double Mean(int first, int count) => Enumerable.Range(first, count).Average(place => volumes[place]);

            if (Mean(from, Before) is > 0 and var usual)
            {
                read.Add(Mean(low - Around, (2 * Around) + 1) / usual);
            }

            if (read.Count == Reports)
            {
                return read.Average();
            }
        }

        return null;
    }
}
