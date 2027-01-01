using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.News;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.OrderNews;

// One stored session of a stock, its prices on one count of shares.
public readonly record struct StoryBar(DateOnly Session, double High, double Low, double Close);

// The first close after something came out: its session, whether it was over by the read and is stored, and how far the shares moved
// on it from the close before, in typical days; none where too few sessions are stored before it to say what a typical day is.
// A typical day is the plain mean of the true ranges of the 14 sessions before it.
public sealed record FirstClose(DateOnly Session, bool Over, double? Moved = null)
{
    public const int TypicalSessions = 14;

    // The move, in typical days, a fall or a rise counts from.
    public const double Counts = 1;

    // The fall, in typical days, that stops a buy on a company's own news whatever a look makes of the words.
    public const double Large = 3;

    // Where it came out inside a session, the close of the next, the first the shares traded whole since, moved from the same close
    // before.
    public FirstClose? Whole { get; init; }

    // The close that settles whether the shares fell on it.
    public FirstClose Settles => Whole ?? this;

    public bool Rose => Over && Moved >= Counts;

    public bool Fell => (Over && Moved <= -Counts) || Whole is { Fell: true };

    // How far the shares fell on it where that is a large fall, by the further of its two closes that are over.
    public double? LargeFall => new[] { Over ? Moved : null, Whole is { Over: true } whole ? whole.Moved : null }.Min() is { } moved && moved <= -Large ? -moved : null;

    // The first stored close after an instant as a read finds it. Where none is over and stored, the session waited for is the
    // first that closes after the instant, or the read's own day where that one has gone by without being stored.
    public static FirstClose Of(IReadOnlyList<StoryBar> bars, DateTimeOffset after, DateTimeOffset read)
    {
        var (first, whole) = (OrderNewsDays.FirstToClose(after), OrderNewsDays.FirstWhole(after));
        var from = IndexOf(first);
        var close = Read(from, first);

        return whole > first ? close with { Whole = Read(IndexOf(whole), whole) } : close;

        int IndexOf(DateOnly session) => Enumerable.Range(0, bars.Count).FirstOrDefault(at => bars[at].Session >= session, bars.Count);

        FirstClose Read(int at, DateOnly session)
        {
            if (at < bars.Count && OrderNewsDays.ClosesAt(bars[at].Session) <= read)
            {
                return new FirstClose(bars[at].Session, true, MovedTo(bars, from, at));
            }

            var day = OrderNewsDays.OnOrAfter(OrderNewsDays.DayOf(read));

            return new FirstClose(session > day ? session : day, false);
        }
    }

    // How far a session closed from the close before the first one, in typical days.
    static double? MovedTo(IReadOnlyList<StoryBar> bars, int first, int at)
    {
        if (first <= TypicalSessions)
        {
            return null;
        }

        var typical = Enumerable.Range(first - TypicalSessions, TypicalSessions).Average(one => TrueRange(bars[one], bars[one - 1].Close));

        return typical > 0 ? (bars[at].Close - bars[first - 1].Close) / typical : null;
    }

    static double TrueRange(StoryBar bar, double before) => Math.Max(bar.High - bar.Low, Math.Max(Math.Abs(bar.High - before), Math.Abs(bar.Low - before)));
}

// The last results of a company's that a story could tell of: the day they came out and the first close after them.
public sealed record LastResults(DateOnly On, FirstClose Close)
{
    // The instant they came out at, as a read finds it, or none where none is on file: the newest on file by the story's day whose
    // first close is no later than the story's own, so a preview printed on the morning of a report due after the close tells of the
    // one before it. Days on file a trading day apart or less are one report, out at the earliest hour stated of it, the calendar's
    // before the open or after the close or a filing's own; one nothing states the hour of came out before its day's open.
    public static DateTimeOffset? OutAt(IEnumerable<(DateOnly On, EventTiming Timing)> days, IEnumerable<DateTimeOffset> filed, DateTimeOffset story, DateTimeOffset read)
    {
        var (by, closes) = (OrderNewsDays.DayOf(story), OrderNewsDays.FirstToClose(story));
        (DateTimeOffset At, bool Stated)[] known =
        [
            .. days.Select(day => (At: HourOf(day.On, day.Timing), Stated: day.Timing != EventTiming.Unstated))
                .Concat(filed.Select(filing => (At: filing, Stated: true)))
                .Where(one => one.At <= read && OrderNewsDays.DayOf(one.At) <= by && OrderNewsDays.FirstToClose(one.At) <= closes),
        ];

        if (known.Length == 0)
        {
            return null;
        }

        var first = OrderNewsDays.Step(known.Max(one => OrderNewsDays.DayOf(one.At)), -1);

        return known.Where(one => OrderNewsDays.DayOf(one.At) >= first).OrderByDescending(one => one.Stated).ThenBy(one => one.At).First().At;
    }

    static DateTimeOffset HourOf(DateOnly on, EventTiming timing) =>
        OrderNewsDays.At(on, timing == EventTiming.After ? new TimeOnly(17, 0) : new TimeOnly(8, 0), SessionZones.ResolveSessionZone(SessionZones.UnitedStates));
}

// What code holds of a story both looks held, as it decides on it: the stock and its company's name, the kind and the sentence the
// first look named with the sentence's words as written, whether it is a filing of the company's own, the day it came out, what the
// third look answered, the first close after it, the company's last results by its day, whether a sentence of its text says a
// forecast was lowered, and whether a filing that sells the company's shares stands beside it.
public sealed record HeldStory(string Ticker, string? Company, string Kind, int Sentence, string Words, bool Filing, DateOnly On, ThirdAnswer Third, FirstClose Close)
{
    public LastResults? Results { get; init; }

    public bool SaysLowered { get; init; }

    public bool SaleFiled { get; init; }
}

// What code makes of such a story on a day: whether it is bad news, waits for what settles it, is let go or stays unclear; why; the
// day its trading days count from where that is not its own; and the last day it waits to.
public sealed record StoryVerdict(string State, string? Why = null, DateOnly? From = null, DateOnly? Settled = null);

// How code decides from the third look's facts whether a story stops a buy. A shortfall counts from the results it tells of: its own
// forecast lowered, as a sentence of the text says, whatever the shares did; both its earnings and its sales short unless the shares
// rose a typical day on it; and short in one part only where they fell one by the close of a whole session since. Every other kind
// counts where its text opens on something that happened to this company lately, unless the shares rose a typical day on it. Where a
// close that could show a fall is still to come and the fall would make the story bad, the buy waits for it.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
// see: Bad company news stops a buy for 10 trading days from the story's own date
// see: A lowered forecast stops a buy whatever the shares did, and a small miss only where they fell on it
public static class OrderStoryRule
{
    // The number of the last sentence a news story opens on, its title nought. A filing is read whole.
    public const int Opening = 3;

    // The trading days after its results a company's shortfall is still the news of them and not told again.
    public const int NewsOfResults = 3;

    // The days a month has been over by when a story names it alone, before what happened in it is told again.
    public const int MonthOver = 25;

    // The trading days before a sale of shares is told of, and after, that its filing is looked for over.
    public const int SaleFiledBefore = 10;
    public const int SaleFiledAfter = 1;

    public const string AnotherCompany = "another company's news";
    public const string ToldAgain = "told again";
    public const string InPassing = "told in passing";
    public const string NotHappened = "has not happened";
    public const string Milder = "its text says something milder";
    public const string NothingShort = "nothing of its own fell short";
    public const string ShortInPart = "short in one part, and its shares did not fall a typical day on it";
    public const string NotSaidLowered = "no sentence of it says a forecast was lowered, and its shares did not fall a typical day on it";
    public const string RoseOnIt = "its shares rose a typical day or more on it";
    public const string NoFall = "its shares did not fall a typical day on it";
    public const string NoFiling = "no filing of it came";
    public const string StopsNone = "what its text says of it stops no buy";

    // What a story that waits is waiting for.
    public const string ItsClose = "its shares have not closed since";
    public const string ItsFiling = "its SEC filing is not in yet";

    // The days a sale's own filing is looked for over: from the tenth trading day before the first the story could trade on to the
    // one after it.
    public static (DateOnly From, DateOnly Through) SaleDays(DateOnly story)
    {
        var first = OrderNewsDays.OnOrAfter(story);

        return (OrderNewsDays.Step(first, -SaleFiledBefore), OrderNewsDays.Step(first, SaleFiledAfter));
    }

    // What a story comes to on the day of a read. One that is bad as its closes stand is bad; one that stops no buy as they stand,
    // and would stop that day's had a close still to come fallen, waits for that close. Something else that harms the business
    // waits for none, since that kind is the vaguest of them.
    public static StoryVerdict Of(HeldStory story, DateOnly day)
    {
        var (stands, _) = Judge(story, day, toCome: false);

        if (StopsOn(stands) || story.Kind == OrderNewsKinds.Other)
        {
            return stands;
        }

        var (fallen, by) = Judge(story, day, toCome: true);

        return StopsOn(fallen) && by?.Settles is { Over: false } settles ? new StoryVerdict(StoryRead.Waits, ItsClose, fallen.From, settles.Session) : stands;

        bool StopsOn(StoryVerdict verdict) => verdict.State == StoryRead.Waits || (verdict.State == StoryRead.Bad && OrderNewsDays.StopsOn(verdict.From ?? story.On, day));
    }

    // How far the shares fell on a story, in typical days, where that is a large fall and the story is the company's own news: a
    // filing of its own, or a news story its title gives as its own. It says nothing of an analyst's opinion, nor of a story the
    // third look or the question of whose news it is found another company's, and it waits for no close still to come.
    // see: A fall of three typical days or more on a company's own news stops a buy whatever the check makes of the words
    public static double? FellOn(StoryRead story, bool filing, string ticker, string? company, MemberNames members, FirstClose close) =>
        close.LargeFall is { } fell && story.State != StoryRead.Opinion && story.Why != AnotherCompany && (filing || OrderStoryTitles.OwnNews(story.Title, ticker, company, members))
            ? fell
            : null;

    // The story judged by its facts and the closes it is read by, with the close a bad one rests on. A close still to come is
    // neither a rise nor a fall, or a fall where asked for so.
    static (StoryVerdict Verdict, FirstClose? By) Judge(HeldStory story, DateOnly day, bool toCome)
    {
        var third = story.Third;

        if (OrderStoryWhom.IsAnothers(story.Ticker, story.Company, third.Whom, story.Words))
        {
            return LetGo(AnotherCompany);
        }

        if (story.Kind is OrderNewsKinds.Results or OrderNewsKinds.Forecast)
        {
            return Shortfall();
        }

        if (!story.Filing && story.Sentence > Opening)
        {
            return LetGo(InPassing);
        }

        if (third.Is(OrderNewsThird.When, OrderNewsThird.NotYet))
        {
            return LetGo(NotHappened);
        }

        if (third.Is(OrderNewsThird.When, OrderNewsThird.Old) || OfAMonthOver(story.Words, story.On))
        {
            return LetGo(ToldAgain);
        }

        if (third.Is(OrderNewsThird.Claim, OrderNewsThird.No))
        {
            return LetGo(Milder);
        }

        if (third.Is(OrderNewsThird.Claim, OrderNewsThird.CannotTell))
        {
            return (new StoryVerdict(StoryRead.Unclear), null);
        }

        if (story.Close.Rose)
        {
            return LetGo(RoseOnIt);
        }

        return story.Kind switch
        {
            OrderNewsKinds.Shares when third.Is(OrderNewsThird.What, OrderNewsThird.ForCash) => Sale(),
            OrderNewsKinds.Shares when third.Is(OrderNewsThird.What, OrderNewsThird.Convertible) => Bad(story.On, story.Close),
            OrderNewsKinds.Legal when third.Is(OrderNewsThird.What, OrderNewsThird.Against) => Bad(story.On, story.Close),
            OrderNewsKinds.Other when third.Is(OrderNewsThird.What, OrderNewsThird.Inquiry) => Bad(story.On, story.Close),
            OrderNewsKinds.Other when third.Is(OrderNewsThird.What, OrderNewsThird.Harm) => WhereItFell(),
            OrderNewsKinds.Executive when third.Is(OrderNewsThird.Goes, OrderNewsThird.AtOnce) => WhereItFell(),
            OrderNewsKinds.Deal => WhereItFell(),
            OrderNewsKinds.Shares or OrderNewsKinds.Legal or OrderNewsKinds.Other or OrderNewsKinds.Executive =>
                LetGo(StopsNone + ": " + (third.Of(OrderNewsThird.What) ?? third.Of(OrderNewsThird.Goes))),
            _ => Bad(story.On, story.Close),
        };

        // A shortfall and what it counts from: its company's last results where the story came out within three trading days of
        // them or tells of them later; its own day where it is a filing of the company's own, or a news story that opens on it
        // and whose own first close fell, since a forecast can be cut between two reports.
        (StoryVerdict, FirstClose?) Shortfall()
        {
            var (from, close) = (story.On, story.Close);

            if (story.Results is { } last && (story.On < OrderNewsDays.Step(last.On, NewsOfResults + 1) || !(story.Filing || (story.Sentence <= Opening && Fell(story.Close)))))
            {
                if (OrderNewsDays.Through(last.On) < story.On)
                {
                    return LetGo(ToldAgain);
                }

                (from, close) = (last.On, last.Close);
            }

            var (earnings, sales) = (third.Is(OrderNewsThird.Earnings, OrderNewsThird.Under), third.Is(OrderNewsThird.Sales, OrderNewsThird.Under));
            var (lowered, under) = (third.Is(OrderNewsThird.Forecast, OrderNewsThird.Lowered), third.Is(OrderNewsThird.Forecast, OrderNewsThird.Under));

            return lowered && story.SaysLowered ? Bad(from, close)
                : earnings && sales ? (close.Rose ? LetGo(RoseOnIt) : Bad(from, close))
                : earnings || sales || under || lowered ? (Fell(close) ? Bad(from, close) : LetGo(lowered ? NotSaidLowered : ShortInPart))
                : LetGo(NothingShort);
        }

        // New shares sold for cash, which a company cannot do without a filing of its own: bad beside it, waited for while it can
        // still come, and let go past that.
        (StoryVerdict, FirstClose?) Sale() =>
            story.SaleFiled ? Bad(story.On, story.Close)
            : SaleDays(story.On).Through is var last && day <= last ? (new StoryVerdict(StoryRead.Waits, ItsFiling, Settled: last), null)
            : LetGo(NoFiling);

        (StoryVerdict, FirstClose?) WhereItFell() => Fell(story.Close) ? Bad(story.On, story.Close) : LetGo(NoFall);

        bool Fell(FirstClose close) => close.Fell || (toCome && !close.Settles.Over);

        (StoryVerdict, FirstClose?) Bad(DateOnly from, FirstClose by) => (new StoryVerdict(StoryRead.Bad, From: from == story.On ? null : from), by);

        static (StoryVerdict, FirstClose?) LetGo(string why) => (new StoryVerdict(StoryRead.LetGo, why), null);
    }

    // Whether every month the sentence names was over well before the story came out, a month with no year the nearest of its name,
    // so a December story of what starts in January means the one to come. May and March read as months only beside a year, being
    // words of their own.
    static bool OfAMonthOver(string words, DateOnly on)
    {
        var over = new List<DateOnly>();

        foreach (Match named in MonthNamed.Matches(words))
        {
            var month = Months.IndexOf(named.Groups["month"].Value.ToLowerInvariant()) + 1;

            if (month is 3 or 5 && !named.Groups["year"].Success)
            {
                continue;
            }

            var ahead = (month - on.Month + 12) % 12;
            var year = named.Groups["year"].Success ? int.Parse(named.Groups["year"].Value, CultureInfo.InvariantCulture) : on.AddMonths(ahead < 6 ? ahead : ahead - 12).Year;

            over.Add(new DateOnly(year, month, 1).AddMonths(1));
        }

        return over.Count > 0 && over.All(end => on.DayNumber - end.DayNumber > MonthOver);
    }

    static readonly List<string> Months = ["january", "february", "march", "april", "may", "june", "july", "august", "september", "october", "november", "december"];

    static readonly Regex MonthNamed = new(
        @"\b(?<month>" + string.Join('|', Months) + @")\b(?:\s+[0-9]{1,2}(?![0-9]),?)?\s*(?<year>20[0-9]{2})?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
