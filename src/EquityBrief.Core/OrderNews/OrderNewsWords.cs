using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.OrderNews;

// A stretch of an order's news line: the page's own words, or a story's title, whose words are its writer's, with the address it
// leads to where one is on file.
public sealed record LinePart(string Text, string? Link = null, bool Title = false);

// The one line every order that could buy carries of its news, in the words every place says it in: what was read from which day,
// each reason it does not buy, and what else was found that stops nothing.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public static class OrderNewsWords
{
    public const string NotReadWords = "News not read, so not bought";

    public const string FellWithWords = "Fell with its industry or the market, no news of its own";

    public const string PickerWords = "It does not stop the AI stock picker";

    public const string NoFilerWords = "No SEC filings on file, so its news alone was read";

    public const string NoResultsWords = "No results date on file";

    // What a story opens on that would stop a buy by what is still to come.
    public const string NotSettledWords = "News not settled yet: ";

    // What the filing of a deal opens on under which a stock's company is being bought out, and how long it stops a buy.
    public const string BoughtOutWords = "Its company has agreed to be bought out: ";

    public const string WhileItStands = "It stops buys for as long as the deal stands";

    // What an order the operator held for the day opens their reason on.
    public const string OnYourWordWords = "Held back today on your word: ";

    // What news that hurts a stock's whole industry opens on, what an order says once it may buy again, and what one says whose
    // industry's news could not be read, by whether that news holds it already.
    public const string BadIndustryWords = "Bad industry news: ";

    public const string SettledWords = "The news has not got worse and the stock has settled";

    public const string IndustryNotReadWords = "Its industry's news could not be read, so its company's news alone decides";

    public const string StillHeldUnread = "Its industry's news could not be read today, so it stays held";

    // What the line's last sentence opens on, which tells of the index's fund and stops nothing.
    public const string MarketWords = "Market, for information only: ";

    public static IReadOnlyList<LinePart> Line(OrderMorning morning) => Line(morning, _ => string.Empty);

    // A day's line: its morning's answer with what the day's checks found since, each story found since with when it came out
    // beside the check that first saw the price, since a day's low does not say when it was reached.
    public static IReadOnlyList<LinePart> Line(OrderDayNews news) => Line(news.Whole!, story => Since(news, story));

    static string Since(OrderDayNews news, StoryRead story) =>
        !news.FoundSince(story) ? string.Empty
        : story.At <= news.Morning!.At ? ", which the read at " + Time(news.Morning.At) + " did not find"
        : ", came out at " + Time(story.At) + (news.Seen is not { } seen || news.Morning.State == OrderMorning.HeldState ? string.Empty
            : story.At > seen.At ? ", after the buy"
            : "; " + ReachChecks.SeenBy(seen.Slot) + " first saw the price");

    static IReadOnlyList<LinePart> Line(OrderMorning morning, Func<StoryRead, string> since)
    {
        var said = new List<IReadOnlyList<LinePart>>();

        said.Add(Say(morning.NotRead.Count == 0 ? "News read from " + Day(morning.From) : morning.Stops ? NotReadWords : "News not read"));

        if (morning.OnYourWord is { } word)
        {
            said.Add(Say(OnYourWordWords + word));
        }

        if (morning.BoughtOut is { } deal)
        {
            said.Add([new(BoughtOutWords), .. Named(deal, deal.On.Year == morning.Day.Year ? string.Empty : deal.On.ToString(" yyyy", CultureInfo.InvariantCulture)), .. Picked(morning, deal), .. Added(since(deal))]);
            said.Add(Say(WhileItStands));
        }

        if (morning.Bad.Count > 0)
        {
            var longest = morning.Bad[0];
            var more = morning.Bad.Skip(1).Count(story => story.Fell is null);

            said.Add([Opens(longest), .. Named(longest), .. Picked(morning, longest), .. Added(since(longest))]);
            said.Add(Say("It stops buys to " + Day(morning.BadThrough!.Value) + Counted(longest)));

            if (more > 0)
            {
                said.Add(Say(Count(more, "more bad story", "more bad stories")));
            }
        }
        else if (morning.Past.Count > 0)
        {
            var newest = morning.Past[0];
            var what = newest.Fell is { } fell ? "Its shares' fall of " + Moves(fell) + " on its own news of " : "Bad company news of ";

            said.Add([new(FormattableString.Invariant($"{what}{Day(newest.On)}, which stopped buys to {Day(OrderNewsDays.Through(newest.CountsFrom))}{Counted(newest)}: ")), Titled(newest), new(", " + newest.Source)]);
        }

        if (morning.Waiting.Count > 0)
        {
            var longest = morning.Waiting[0];

            said.Add([new(NotSettledWords), .. Named(longest), .. Picked(morning, longest), .. Added(since(longest))]);
            said.Add(Say(longest.Why == OrderStoryRule.ItsFiling
                ? "It stops buys until its SEC filing is in, to " + Day(longest.Settled!.Value) + " at the latest"
                : "It stops buys until its shares have closed on " + Day(longest.Settled!.Value)));

            if (morning.Waiting.Count > 1)
            {
                said.Add(Say(Count(morning.Waiting.Count - 1, "more story not settled yet", "more stories not settled yet")));
            }
        }

        if (morning.Industry is { Holds: true, Event: { } hurts } industry)
        {
            said.Add([new(BadIndustryWords), .. Named(hurts), .. Added(since(hurts))]);
            said.Add(Say("It stops buys today" + ReadAgain(morning.Day, industry.ReadAgainOn)));

            if (industry.NotRead is not null)
            {
                said.Add(Say(StillHeldUnread));
            }
        }

        if (morning.ResultsStop)
        {
            said.Add(Say(Results(morning.Results!, morning.ResultsIn!.Value)));
        }

        if (morning.Industry is { BeforeOpen: { } moved })
        {
            said.Add(Say("Its shares were " + Stood(moved.Move) + " their last close at " + Time(moved.At) + ", before the open, which decides nothing"));
        }

        if (Restarted(morning) is { } again)
        {
            said.Add(Say(again));
        }
        else if (morning.Reasons.Count == 0 && morning.Past.Count == 0)
        {
            said.Add(Say("Nothing bad found, read at " + Time(morning.At)));

            if (morning.FellWith is not null)
            {
                said.Add(Say(FellWithWords));
            }
        }

        if (morning.Opinions.Count > 0)
        {
            said.Add([new("An analyst cut its rating: "), .. Named(morning.Opinions[0])]);
            said.Add(Say("It stops no buy"));
        }

        if (morning.Unclear > 0)
        {
            said.Add(Say(Count(morning.Unclear, "story unclear", "stories unclear")));
        }

        if (!morning.Filer)
        {
            said.Add(Say(NoFilerWords));
        }

        if (morning.Industry is { Holds: false, NotRead: not null })
        {
            said.Add(Say(IndustryNotReadWords));
        }

        if (morning.Results is null && morning.NotRead.Count == 0)
        {
            said.Add(Say(NoResultsWords));
        }

        if (!morning.Stops && morning.Reasons.Count > 0)
        {
            said.Add(Say(PickerWords));
        }

        if (morning.Market is { } market)
        {
            said.Add(Say(Moved(market)));
        }

        return [.. said.SelectMany((sentence, at) => at == 0 ? sentence : [new LinePart(". "), .. sentence])];
    }

    // How its index's fund moved over the last trading day and over the last five, each to a tenth of a per cent, or that its prices
    // could not be read.
    // see: Each order's check before the open tells how its index's fund moved, and holds no order for it
    static string Moved(MarketMove market)
    {
        var fund = "the " + OwnStepCandidate.NameOf(market.Index) + "'s fund";

        if (market is not { OverADay: { } aDay, OverFive: { } five })
        {
            return "Market: the prices of " + fund + " could not be read, which stops no buy";
        }

        var ((did, much), (since, over)) = (Went(aDay), Went(five));
        var last = FormattableString.Invariant($"over the last {MarketMove.Days} trading days");

        return MarketWords + fund + " " + did + much + " on " + Day(market.On)
            + (did != since ? " and " + since + over : much.Length == 0 ? " or" : " and" + over)
            + " " + last;
    }

    // When an order its industry's news holds is read again: the next morning, or the day of it where that is not tomorrow, and never
    // on the last day it could buy.
    static string ReadAgain(DateOnly day, DateOnly? next) =>
        next is not { } on ? ", the last day of this order" : " and is read again " + (on == day.AddDays(1) ? "tomorrow" : "on " + Day(on));

    // How far a stock stood from its last close, to a tenth of a per cent.
    static string Stood(double move) =>
        Math.Round(move * 100, 1, MidpointRounding.AwayFromZero) switch
        {
            0 => "level with",
            var tenths => Math.Abs(tenths).ToString("0.0", CultureInfo.InvariantCulture) + (tenths > 0 ? "% over" : "% under"),
        };

    // Which way a fund went and by how much, none where that is under half a tenth of a per cent either way.
    static (string Did, string Much) Went(double move) =>
        Math.Round(move * 100, 1, MidpointRounding.AwayFromZero) switch
        {
            0 => ("did not move", string.Empty),
            var tenths => (tenths > 0 ? "rose" : "fell", " " + Math.Abs(tenths).ToString("0.0", CultureInfo.InvariantCulture) + "%"),
        };

    public static string Text(IEnumerable<LinePart> line) => string.Concat(line.Select(part => part.Text));

    // What stood against a buy on the morning it was made, for a page telling of the trade afterwards: the results due, or the story
    // whose days the stop ran on.
    public static IReadOnlyList<LinePart> ResultsDue(OrderMorning morning) => Say(Results(morning.Results!, morning.ResultsIn!.Value));

    public static IReadOnlyList<LinePart> BadNews(OrderMorning morning) =>
        morning.Bad.Count > 0 ? [Opens(morning.Bad[0]), .. Named(morning.Bad[0])] : [new(NotSettledWords), .. Named(morning.Waiting[0])];

    // What an order says from the night it is placed to its first read.
    public static string ToBeRead(DateOnly day) => "News to be read at " + ReachChecks.Words(OrderNewsDays.ReadsFrom) + " on " + Day(day);

    // Why an order does not buy that day in a few words, for a list that names many: each reason that holds, in the line's order.
    // Bad industry news is said after the others and whole, since its story is why.
    public static string Briefly(OrderMorning morning) => string.Join(". ", new[]
    {
        string.Join(" and ", morning.Reasons.Where(reason => reason != OrderMorning.BadIndustryReason).Select(reason => Shortly(morning, reason))),
        morning.Industry is { Holds: true, Event: { } hurts } industry
            ? Text([new(BadIndustryWords), .. Named(hurts), new(". It stops buys today" + ReadAgain(morning.Day, industry.ReadAgainOn))])
            : string.Empty,
    }.Where(words => words.Length > 0));

    // What an order says once it may buy again after its industry's news held it, none for any other.
    public static string? Restarted(OrderMorning morning) =>
        morning.Reasons.Count == 0 && morning.Industry?.AgainFor(morning.Listed) is { } again ? "Can buy again from " + Day(again) + ". " + SettledWords : null;

    static string Shortly(OrderMorning morning, string reason) => reason switch
    {
        OrderMorning.YourWordReason => "held on your word: " + morning.OnYourWord,
        OrderMorning.NotReadReason => "news not read",
        OrderMorning.BoughtOutReason => "its company is being bought out",
        OrderMorning.BadNewsReason => (morning.Bad[0].Fell is null ? "bad company news" : "a large fall on its own news") + ", which stops buys to " + Day(morning.BadThrough!.Value),
        OrderMorning.NotSettledReason => "news not settled yet",
        OrderMorning.ResultsReason => morning.Results!.Estimated ? "results expected about " + Day(morning.Results.On)
            : morning.ResultsIn == 0 ? "results due today"
            : "results due on " + Day(morning.Results.On),
        _ => throw new ArgumentException($"A morning holds no order for '{reason}'.", nameof(morning)),
    };

    static string Results(NextResults next, int days) =>
        (next.Estimated ? "Results expected about " + Day(next.On) : days == 0 ? "Results due today, " + Day(next.On) : "Results due on " + Day(next.On))
        + (days == 0 ? string.Empty : ", in " + Count(days, "trading day", "trading days"));

    // What a bad story opens on: how far its company's shares fell on it, or that it is bad news.
    static LinePart Opens(StoryRead story) => new(story.Fell is { } fell ? "Its shares fell " + Moves(fell) + " on its own news: " : "Bad company news: ");

    static IEnumerable<LinePart> Named(StoryRead story, string year = "") => [Titled(story), new(", " + story.Source + ", " + Day(story.On) + year)];

    static IEnumerable<LinePart> Picked(OrderMorning morning, StoryRead story) => Added(story.On <= morning.Listed ? ", before it was picked" : string.Empty);

    static IEnumerable<LinePart> Added(string words) => words.Length == 0 ? [] : [new LinePart(words)];

    static string Moves(double fell) => fell.ToString("0.0", CultureInfo.InvariantCulture) + " typical days' moves";

    // The results a story's days count from, where they are not its own.
    static string Counted(StoryRead story) => story.From is { } results ? ", counted from its results of " + Day(results) : string.Empty;

    static LinePart Titled(StoryRead story) => new("\"" + story.Title + "\"", story.Link, Title: true);

    static IReadOnlyList<LinePart> Say(string words) => [new(words)];

    static string Count(int count, string one, string many) => count.ToString("#,0", CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    static string Time(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, SessionZones.ResolveSessionZone(SessionZones.UnitedStates));

        return ReachChecks.Words(new TimeOnly(local.Hour, local.Minute));
    }
}
