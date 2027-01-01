using System.Text.Json;
using System.Text.Json.Serialization;
using EquityBrief.Core.News;

namespace EquityBrief.Core.OrderNews;

// One story or filing of a stock as a morning's answer reads it: what the model's answers and code's rule come to, the kind of news
// and the sentence it rests on as it was written. Its date is the earliest any copy of it carried.
public sealed record StoryRead(string Id, DateTimeOffset At, string Title, string? Link, string Source, string State, string? Kind = null, string? Sentence = null)
{
    // Held by both looks and of a kind that stops a buy, and bad by code's rule where a third look was asked.
    public const string Bad = "bad";

    // One that would stop a buy by what is still to come: the first close after it, or the filing of its sale.
    public const string Waits = "waits";

    // One both looks held and code let go by what the third look found, whose why is kept.
    public const string LetGo = "let-go";

    // A yes to both looks, of the kind that is an opinion and stops none.
    public const string Opinion = "opinion";

    public const string Clear = "clear";

    // One the model could not tell about, or whose yes its second look did not hold.
    public const string Unclear = "unclear";

    // One the model has not answered in a way code can read.
    public const string Unread = "unread";

    // One code kept from the model, whose why is kept, which only the trial of the question reads.
    public const string Dropped = "dropped";

    // The filing a company agreed to be bought out in, told by code from its words and by no model.
    public const string Agreed = "agreed";

    // Why code let it go or dropped it, or what it waits for.
    public string? Why { get; init; }

    // The day its trading days count from where it is not its own: its company's results, which it tells of.
    public DateOnly? From { get; init; }

    // The last day a story that waits keeps a buy waiting to.
    public DateOnly? Settled { get; init; }

    // How far the shares fell on it, in typical days, where that is a large fall on the company's own news, which stops a buy
    // whatever its words came to. Its state stays what they came to.
    public double? Fell { get; init; }

    // How the stock has traded since the news it tells of, where it is one that stops a buy: from its company's results where its days
    // count from those, and from its own instant beside it where the shares' fall on it stops one too.
    public PriceSince? Since { get; init; }

    [JsonIgnore]
    public PriceSince? SinceItself { get; init; }

    // What an analyst changed, a rating or a price target, up or down, or that he changed neither; none where it was not asked, as on
    // every answer written before it was.
    // see: Every news line is about the right company and says what its story says, whether or not it stops a buy
    public string? Change { get; init; }

    // The morning it stopped no buy from once its stock had held its price, none while it stops one or where its days ran out first.
    // see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own
    public DateOnly? Freed { get; init; }

    [JsonIgnore]
    public bool Passes => Since is { Passes: true };

    [JsonIgnore]
    public DateOnly On => OrderNewsDays.DayOf(At);

    [JsonIgnore]
    public DateOnly CountsFrom => From ?? On;

    // What tells it from every other story, which its button marks it by.
    [JsonIgnore]
    public string Key => StoryKey.Of(Link, Title, At);

    // What the first two answers come to, the second look left out where it is not asked about.
    public static string StateOf(string? answer, string? kind, string? second, bool secondLook = true) => answer switch
    {
        null => Unread,
        OrderNewsQuestion.No => Clear,
        OrderNewsQuestion.Yes when secondLook && second is null => Unread,
        OrderNewsQuestion.Yes when !secondLook || second == OrderNewsQuestion.Yes => OrderNewsKinds.Stops(kind) ? Bad : Opinion,
        _ => Unclear,
    };
}

// A stock's next results as the read finds them: the day, and whether it is an estimate.
public sealed record NextResults(DateOnly On, bool Estimated = false)
{
    // The first date the provider's calendar states from a day on, or the estimate where it states none; the day itself is passed
    // over by both where its results came out before the read.
    // see: Results due within 5 trading days stop a buy
    public static NextResults? Of(DateOnly day, IEnumerable<DateOnly> stated, bool outToday, DateOnly? estimated)
    {
        bool Due(DateOnly on) => on > day || (on == day && !outToday);

        return stated.Where(Due).Order().Select(on => new NextResults(on)).FirstOrDefault()
            ?? (estimated is { } about && Due(about) ? new NextResults(about, Estimated: true) : null);
    }
}

// Everything one morning's read found of one stock: the instant it was read at, its stories and filings, what of it could not be
// read and why, why the model could not be asked, whether the SEC holds it under a number on file, its next results, the filing its
// company agreed to be bought out in where that deal still stands, and the fund it fell with.
public sealed record StockRead(string Ticker, DateTimeOffset At, IReadOnlyList<StoryRead> Stories)
{
    public StoryRead? BoughtOut { get; init; }

    public IReadOnlyList<string> NotRead { get; init; } = [];

    public string? ModelCause { get; init; }

    public bool Filer { get; init; } = true;

    public NextResults? Results { get; init; }

    public string? FellWith { get; init; }

    public IndustryNews? Industry { get; init; }

    // The morning each story its earlier mornings let go was let go on, and whether this read lets one go itself, which a morning's
    // does and a check of the day and a trade read afterwards do not.
    public IReadOnlyDictionary<string, DateOnly> Freed { get; init; } = new Dictionary<string, DateOnly>();

    public bool Frees { get; init; }
}

// The answer of one morning for one order: every reason it does not buy that day, each kept, and what else its line says. An
// order that was not read has no answer but that.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public sealed record OrderMorning(DateOnly Day, DateOnly Listed, DateOnly From, DateTimeOffset At, bool Stops)
{
    public const string ClearState = "clear";

    public const string HeldState = "held";

    // A reason was found on an order the news does not stop, the AI stock picker's or its partner's, whose company is not being
    // bought out.
    public const string ShownState = "shown";

    public static IReadOnlyList<string> States { get; } = [ClearState, HeldState, ShownState];

    public const string NotReadReason = "not-read";

    public const string BoughtOutReason = "bought-out";

    public const string ResultsReason = "results";

    public const string BadNewsReason = "bad-news";

    public const string NotSettledReason = "not-settled";

    public const string BadIndustryReason = "bad-industry-news";

    public const string YourWordReason = "your-word";

    // Why the operator held it from buying that day, in their own words, none where they did not.
    // see: The operator's word holds a strategy's order from buying for one day, written beside the morning's answer and never over it
    public string? OnYourWord { get; init; }

    // What of its stock could not be read, each part with why.
    public IReadOnlyList<string> NotRead { get; init; } = [];

    // The filing its company agreed to be bought out in, which stops a buy on every day that deal stands.
    // see: A company that has agreed to be bought out is bought by no order while the deal stands
    public StoryRead? BoughtOut { get; init; }

    // Whether that alone stops an order the rest of the news does not: the AI stock picker's and its partner's. Every answer written
    // before those orders were stopped by one holds none, and stopped nothing.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool StoppedByABuyout { get; init; }

    // Its next results where a date or an estimate is on file and they are not out already.
    public NextResults? Results { get; init; }

    // The trading days from the day to them, today counting as nought.
    public int? ResultsIn { get; init; }

    // Its bad stories and filings still within their 10 trading days, first those its stock has not held its price since or that no
    // price lifts, and of each the one that stops a buy longest first; those let go once it had held its price; and those past their
    // days. One that stands here for its shares' fall alone holds how far they fell.
    public IReadOnlyList<StoryRead> Bad { get; init; } = [];

    public IReadOnlyList<StoryRead> Freed { get; init; } = [];

    public IReadOnlyList<StoryRead> Past { get; init; } = [];

    // Those that would stop it by what is still to come, the one waited for longest first.
    public IReadOnlyList<StoryRead> Waiting { get; init; } = [];

    // Those both looks held and code let go, each with why, which its row keeps and its line does not name.
    public IReadOnlyList<StoryRead> LetGo { get; init; } = [];

    public IReadOnlyList<StoryRead> Opinions { get; init; } = [];

    public int Unclear { get; init; }

    public string? FellWith { get; init; }

    public bool Filer { get; init; } = true;

    // How its index's fund moved before the morning, for its line alone: no reason holds an order for it. None on an answer written
    // before the reads told it, and on one no read of a day's orders wrote.
    // see: Each order's check before the open tells how its index's fund moved, and holds no order for it
    public MarketMove? Market { get; init; }

    // What the morning made of its industry's news, none where nothing bad was found and all of it was read.
    // see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled
    public IndustryNews? Industry { get; init; }

    [JsonIgnore]
    public bool ResultsStop => ResultsIn <= OrderNewsDays.ResultsWithin;

    // The last day its bad news stops a buy on, by the stories its stock has not passed where there is one, none where none is still
    // within its days.
    [JsonIgnore]
    public DateOnly? BadThrough => Bad.Count == 0 ? null : (Bad.Any(story => !story.Passes) ? Bad.Where(story => !story.Passes) : Bad).Max(story => OrderNewsDays.Through(story.CountsFrom));

    // The morning it could buy again from once its stock had held its price, none where no earlier morning held it for a story let go.
    [JsonIgnore]
    public DateOnly? AgainFrom => Freed.Where(HeldBefore).Max(story => story.Freed);

    bool HeldBefore(StoryRead story)
    {
        var (own, read) = (OrderNewsDays.Step(Listed, 1), OrderNewsDays.FirstRead(story.At));

        return (own > read ? own : read) < story.Freed;
    }

    // Every reason that applies, in the order the line gives them.
    [JsonIgnore]
    public IReadOnlyList<string> Reasons =>
    [
        .. OnYourWord is not null ? [YourWordReason] : Array.Empty<string>(),
        .. NotRead.Count > 0 ? [NotReadReason] : Array.Empty<string>(),
        .. BoughtOut is not null ? [BoughtOutReason] : Array.Empty<string>(),
        .. Bad.Count > 0 ? [BadNewsReason] : Array.Empty<string>(),
        .. Waiting.Count > 0 ? [NotSettledReason] : Array.Empty<string>(),
        .. Industry is { Holds: true } ? [BadIndustryReason] : Array.Empty<string>(),
        .. ResultsStop ? [ResultsReason] : Array.Empty<string>(),
    ];

    [JsonIgnore]
    public string State => Reasons.Count == 0 ? ClearState : Stops || StoppedByABuyout ? HeldState : ShownState;

    // Every story its line could tell of, an opinion only where something was cut.
    [JsonIgnore]
    public IEnumerable<StoryRead> Told =>
        Bad.Concat(Waiting).Concat(Freed).Concat(Past).Concat(Opinions.Where(story => OrderNewsWords.Cut(story) is not null)).Concat(Industry?.Event is { } hurts ? [hurts] : []);

    // The answer with some stories left out of what it tells of.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    public OrderMorning Without(IReadOnlySet<string> stories)
    {
        StoryRead[] Left(IReadOnlyList<StoryRead> told) => [.. told.Where(story => !stories.Contains(story.Key))];

        return this with
        {
            Bad = Left(Bad),
            Waiting = Left(Waiting),
            Freed = Left(Freed),
            Past = Left(Past),
            Opinions = Left(Opinions),
            Industry = Industry?.Event is { } hurts && stories.Contains(hurts.Key) ? null : Industry,
        };
    }

    // An order's answer from what the morning's read found of its stock: the stories from the tenth trading day before its pick to
    // the read, each bad one stopping it for the 10 trading days of what it tells of, and each that waits stopping it that day. A
    // story the model gave no answer to leaves it unread only while that story could still have stopped the day. Its bad stories are
    // let go together, on a morning all of its news was read, none of it is still to settle and the stock has held its price since
    // each; one let go stays so, and what comes out after it holds the order for itself.
    // see: Bad company news stops a buy for 10 trading days from the story's own date
    // see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own
    // see: Results due within 5 trading days stop a buy
    public static OrderMorning Of(OrderToRead order, StockRead stock)
    {
        var from = OrderNewsDays.From(order.Listed);
        StoryRead[] stories = [.. stock.Stories.Where(story => story.On >= from && story.At <= stock.At).OrderByDescending(story => story.At).ThenBy(story => story.Id, StringComparer.Ordinal)];
        var bad = BadOf(stories);
        var unread = stories.Count(story => story.State == StoryRead.Unread && OrderNewsDays.StopsOn(story.On, order.Day));
        IReadOnlyList<string> notRead = unread == 0
            ? stock.NotRead
            : [.. stock.NotRead, (unread == 1 ? "the model gave no answer to 1 story" : FormattableString.Invariant($"the model gave no answer to {unread} stories")) + (stock.ModelCause is { } cause ? ": " + cause : string.Empty)];

        bool StandsBad(StoryRead story) => bad.Any(one => one.Id == story.Id);
        StoryRead LetGoOn(StoryRead story) => stock.Freed.TryGetValue(story.Id, out var on) ? story with { Freed = on } : story;

        StoryRead[] waiting = [.. stories.Where(story => story.State == StoryRead.Waits && !StandsBad(story)).OrderByDescending(story => story.Settled)];
        StoryRead[] standing = [.. bad.Where(story => OrderNewsDays.StopsOn(story.CountsFrom, order.Day)).Select(story => story.Since is { Keeps: not null } ? story : LetGoOn(story))];
        StoryRead[] holds = [.. standing.Where(story => story.Freed is null).OrderBy(story => story.Passes)];
        var letGo = stock.Frees && holds.Length > 0 && holds.All(story => story.Passes) && notRead.Count == 0 && waiting.Length == 0;

        return new OrderMorning(order.Day, order.Listed, from, stock.At, order.Stops)
        {
            NotRead = notRead,
            BoughtOut = stock.BoughtOut,
            StoppedByABuyout = !order.Stops && stock.BoughtOut is not null,
            Results = stock.Results,
            ResultsIn = stock.Results is { } due ? OrderNewsDays.To(order.Day, due.On) : null,
            Bad = letGo ? [] : holds,
            Freed = [.. letGo ? holds.Select(story => story with { Freed = order.Day }) : [], .. standing.Where(story => story.Freed is not null).OrderByDescending(story => story.Freed)],
            Past = [.. bad.Where(story => !OrderNewsDays.StopsOn(story.CountsFrom, order.Day)).Select(LetGoOn)],
            Waiting = waiting,
            LetGo = [.. stories.Where(story => story.State == StoryRead.LetGo)],
            Opinions = [.. stories.Where(story => story.State == StoryRead.Opinion)],
            Unclear = stories.Count(story => !StandsBad(story) && (story.State == StoryRead.Unclear || (story.State == StoryRead.Unread && !OrderNewsDays.StopsOn(story.On, order.Day)))),
            FellWith = stock.FellWith,
            Filer = stock.Filer,
            Industry = stock.Industry?.For(order),
        };
    }

    // The stories of a stock's that stop a buy for 10 trading days, the one that stops it longest first: every one bad by its words,
    // and before them the newest its shares fell far on where it stops a buy longer than any of them its stock has not held its price
    // since, held as bad for that fall alone. Of several out that day it is one whose title says something fell, and then the last of them.
    // see: A fall of three typical days or more on a company's own news stops a buy whatever the check makes of the words
    public static IReadOnlyList<StoryRead> BadOf(IReadOnlyList<StoryRead> stories)
    {
        StoryRead[] byWords = [.. stories.Where(story => story.State == StoryRead.Bad).Select(story => story with { Fell = null }).OrderByDescending(story => story.CountsFrom)];
        var byFall = stories.Where(story => story.Fell is not null)
            .OrderByDescending(story => story.On).ThenByDescending(story => OrderStoryTitles.SaysAFall(story.Title)).ThenByDescending(story => story.At)
            .FirstOrDefault();

        return byFall is null || byWords.Any(story => story.CountsFrom >= byFall.On && !story.Passes)
            ? byWords
            : [byFall with { State = StoryRead.Bad, Why = null, From = null, Settled = null, Since = byFall.SinceItself ?? byFall.Since }, .. byWords.Where(story => story.Id != byFall.Id)];
    }

    // An order whose stock was never reached, with why, and what of its industry holds it already.
    public static OrderMorning Unreached(OrderToRead order, DateTimeOffset at, string why, IndustryNews? industry = null) =>
        new(order.Day, order.Listed, OrderNewsDays.From(order.Listed), at, order.Stops) { NotRead = [why], Industry = industry?.For(order) };

    // The answer as its row holds it, and read back from it.
    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static OrderMorning FromJson(string json) => JsonSerializer.Deserialize<OrderMorning>(json, Json) ?? throw new FormatException("A stored morning's answer holds nothing.");

    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
}

// Whether a stock fell with its industry or the market over the days its news was read: down at least a typical daily move, its
// sector's fund or its index's down at least half as much in per cent over the same days. It explains a fall and stops nothing.
public static class FellWith
{
    public const string Sector = "sector";

    public const string Index = "index";

    // How much of the stock's own fall a fund's has to be.
    public const double Share = 0.5;

    // The first and the last close of a stretch, as traded on one count of shares.
    public static string? Of((double First, double Last)? stock, double? typicalMove, (double First, double Last)? sector, (double First, double Last)? index)
    {
        if (stock is not { First: > 0 } own || typicalMove is not > 0 || own.First - own.Last < typicalMove)
        {
            return null;
        }

        var fell = Fall(own);

        return sector is { First: > 0 } industry && Fall(industry) >= Share * fell ? Sector
            : index is { First: > 0 } market && Fall(market) >= Share * fell ? Index
            : null;
    }

    static double Fall((double First, double Last) closes) => (closes.First - closes.Last) / closes.First;
}
