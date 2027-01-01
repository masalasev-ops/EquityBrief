namespace EquityBrief.Core.OrderNews;

// The check that first saw an order's price reached on a day, and the time of the quote it read that off.
public sealed record PriceSeen(TimeOnly Slot, DateTimeOffset At);

// An order's news over one trading day: the answer of the morning's own read, the newest of the checks that read it again once its
// price was reached, and the check that first saw that price.
public sealed record OrderDayNews(OrderMorning? Morning, OrderMorning? Later = null, PriceSeen? Seen = null)
{
    // The stories the day's answers told of that the operator has marked as the wrong ones since, and the check of the day still to
    // come that reads the order again without them, none once the last has run.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    public IReadOnlyList<MarkedStory> Marked { get; init; } = [];

    public TimeOnly? NextCheck { get; init; }

    // Whether the day is the last an order whose story was marked could buy on, after which no morning reads it again.
    public bool LastDay { get; init; }

    // The day's answers with those stories left out of them.
    public OrderDayNews WithoutTheMarked()
    {
        var keys = Marked.Select(story => story.Key).ToHashSet(StringComparer.Ordinal);

        return this with { Morning = Morning?.Without(keys), Later = Later?.Without(keys) };
    }

    // The day's answer as its line says it, none where nothing was read. What stopped the buy that morning stands to the day's
    // end, whatever a check found since; a story a check found stands beside it; and a check that could not read the rest adds
    // only the stories it did find.
    public OrderMorning? Whole
    {
        get
        {
            if (Morning is not { } morning || Later is not { } later)
            {
                return Morning ?? Later;
            }

            var read = later.NotRead.Count == 0 ? later : morning;
            StoryRead[] bad = [.. With(later.Bad, morning.Bad).Where(story => morning.Freed.All(one => one.Id != story.Id)).OrderBy(story => story.Passes).ThenByDescending(story => story.CountsFrom)];

            return read with
            {
                Stops = morning.Stops,
                NotRead = morning.NotRead,
                OnYourWord = morning.OnYourWord,
                BoughtOut = morning.BoughtOut ?? later.BoughtOut,
                StoppedByABuyout = morning.StoppedByABuyout,
                Bad = bad,
                Freed = morning.Freed,
                Waiting = [.. With(later.Waiting, morning.Waiting).Where(story => bad.All(one => one.Id != story.Id)).OrderByDescending(story => story.Settled)],
                Results = morning.ResultsStop ? morning.Results : read.Results,
                ResultsIn = morning.ResultsStop ? morning.ResultsIn : read.ResultsIn,
                Market = morning.Market ?? read.Market,
                Industry = morning.Industry is { Holds: true } || later.Industry is not { Holds: true } ? morning.Industry : later.Industry,
            };
        }
    }

    static IEnumerable<StoryRead> With(IReadOnlyList<StoryRead> newer, IReadOnlyList<StoryRead> older) =>
        newer.Concat(older.Where(story => newer.All(one => one.Id != story.Id)));

    // Whether the morning's own read did not hold a story that stands in the day's answer.
    public bool FoundSince(StoryRead story) =>
        Morning is { NotRead.Count: 0 } morning && morning.BoughtOut?.Id != story.Id && morning.Industry?.Event?.Id != story.Id && !morning.Bad.Concat(morning.Waiting).Any(one => one.Id == story.Id);
}

// What a page or a message says of an order's news on a trading day: whether the news keeps it from buying that day, and the line.
public sealed record OrderNewsSaid(DateOnly Day, string State, IReadOnlyList<LinePart> Line)
{
    // Its morning's read is still to come.
    public const string ToCome = "to-come";

    public bool Held => State == OrderMorning.HeldState;

    public string Text => OrderNewsWords.Text(Line);

    // What its morning's read answered, none where its read is still to come or a check alone read it.
    public OrderMorning? Morning { get; init; }

    // The stock it is of, which a story's button marks the story for.
    public string? Ticker { get; init; }
}

// Every order's news on one trading day, the one place a page, a list or a message takes an order's line from. It says nothing
// where no morning's read stops a buy yet, and an order on a day one does whose morning holds no answer reads as not read.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public sealed class OrderNewsBook(DateOnly day, bool binds, bool toCome, IReadOnlyDictionary<(string Index, string Who, string Ticker, DateOnly Listed), OrderDayNews> answers)
{
    // Why an order with no answer on a morning that stopped buys was not read.
    public const string NoAnswer = "no read that morning";

    public DateOnly Day => day;

    // Whether the mornings' reads stopped buys by the day.
    public bool Binds => binds;

    public static OrderNewsBook None(DateOnly day) => new(day, false, false, new Dictionary<(string, string, string, DateOnly), OrderDayNews>());

    // An order's line on the day, none for one whose news is not read: the news stops a strategy's order, and one of the picker's
    // only where its company is being bought out.
    public OrderNewsSaid? Of(string index, string who, string ticker, DateOnly listed)
    {
        var stops = OrdersToRead.Stopped(who);

        if (!stops && !OrdersToRead.ShownAlone(who))
        {
            return null;
        }

        var read = binds ? answers.GetValueOrDefault((index, who, ticker, listed)) ?? new OrderDayNews(null) : new OrderDayNews(null);

        if (read.Morning is null && toCome)
        {
            return new OrderNewsSaid(day, OrderNewsSaid.ToCome, [new LinePart(OrderNewsWords.ToBeRead(day))]);
        }

        if (!binds)
        {
            return null;
        }

        var answered = read.Morning is null && (stops || read.Later is null)
            ? read with { Morning = new OrderMorning(day, listed, OrderNewsDays.From(listed), default, stops) { NotRead = [NoAnswer] } }
            : read;

        // What a check finds after the open stops no buy that day, so a strategy's order stands as its morning answered.
        return new OrderNewsSaid(day, stops ? answered.Morning!.State : answered.Whole!.State, OrderNewsWords.Line(answered, ticker)) { Morning = answered.Morning, Ticker = ticker };
    }
}
