using System.Globalization;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.OrderNews;

// A story the operator marked as the wrong one for a stock: what tells it from every other, its title, where it stands and when it
// was marked.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public sealed record MarkedStory(string Key, string Title, string? Link, DateTimeOffset At);

// What an order's line says once a story of its stock was marked: which story and when, that it counts for that stock no longer, and
// what still holds the order or which check can free it. The day's answers stand as they were written, and the line leaves the story
// out of them.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public static class MarkedLine
{
    // Each marked story's own sentence, its title and when it was marked, closed by the button that takes it back.
    public static IReadOnlyList<IReadOnlyList<LinePart>> Sentences(OrderDayNews news) => [.. news.Marked.Select(marked => (IReadOnlyList<LinePart>)[.. Told(news, marked), TakesBack(marked)])];

    // What a held order's line says in place of its own, none where bad news of another story still holds it, which its own line tells
    // of: nothing else holds it and the next check of the day can free it, or what still holds it.
    public static IReadOnlyList<IReadOnlyList<LinePart>>? InPlace(OrderDayNews news, OrderMorning left, string ticker)
    {
        if (!left.Reasons.All(NamesNoStory))
        {
            return null;
        }

        IReadOnlyList<LinePart> last = left.Reasons.Count > 0
            ? [new("The order is still held back: " + string.Join(", and ", left.Reasons.Select(reason => Still(left, reason))))]
            : [new(news is { NextCheck: { } next, Seen: null }
                ? "The " + ReachChecks.Words(next) + " check reads the news again and can free it"
                : "It stays held back on " + Day(left.Day) + (news.LastDay ? ", its last day" : ", and the next morning's read leaves that story out"))];
        LinePart[] counts = [new(NoLongerCounts(ticker) + (left.Reasons.Count > 0 ? string.Empty : ", and nothing else holds this order"))];

        return news.Marked.Count == 1
            ? [Told(news, news.Marked[0]), counts, [.. last, TakesBack(news.Marked[0])]]
            : [.. Sentences(news), counts, last];
    }

    public static string NoLongerCounts(string ticker) => "It no longer counts for " + ticker;

    static IReadOnlyList<LinePart> Told(OrderDayNews news, MarkedStory marked) =>
    [
        new("You marked "),
        new("\"" + marked.Title + "\"", marked.Link, Title: true),
        new(" as the wrong story " + When(marked.At, news.Whole!.Day)),
    ];

    static LinePart TakesBack(MarkedStory marked) => new(string.Empty) { Story = marked.Key, Marked = true };

    // Whether a reason is told whole in a few words, where bad news is told by its story and stands in the line itself.
    static bool NamesNoStory(string reason) => reason is OrderMorning.YourWordReason or OrderMorning.NotReadReason or OrderMorning.BoughtOutReason or OrderMorning.ResultsReason;

    static string Still(OrderMorning left, string reason) => reason switch
    {
        OrderMorning.YourWordReason => "on your word, " + left.OnYourWord,
        OrderMorning.NotReadReason => "not all of its news could be read",
        OrderMorning.BoughtOutReason => "its company is being bought out",
        _ => left.Results!.Estimated ? "its results are expected about " + Day(left.Results.On)
            : left.ResultsIn == 0 ? "its results are due today"
            : "its results are due on " + Day(left.Results.On),
    };

    // "at 8:52 am" on the day the line is of, "on 7 Jan at 8:52 am" on any other.
    public static string When(DateTimeOffset at, DateOnly day)
    {
        var local = TimeZoneInfo.ConvertTime(at, SessionZones.ResolveSessionZone(SessionZones.UnitedStates));
        var on = DateOnly.FromDateTime(local.DateTime);

        return (on == day ? string.Empty : "on " + Day(on) + " ") + "at " + ReachChecks.Words(new TimeOnly(local.Hour, local.Minute));
    }

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);
}
