using System.Globalization;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.OrderNews;

// A morning's answer for one order of a stock as its row holds it, one worked again after a press among them, and whether nothing reads
// the order after it: a later morning has been read without it, or it buys at an open and that day was its last.
public sealed record OrderAnswer(string Index, string Who, DateOnly Listed, DateOnly Day, DateTimeOffset ReadAt, OrderMorning Answer, bool Ended = false);

// What marking a story as the wrong one changed for its stock: the orders it held back that have been freed since, those something else
// still holds, those the next check is still to read again and those that ended first, or that it held none.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public static class MarkedChange
{
    // The days before a mark whose answers it could have changed, and after it that its orders are followed for.
    public const int DaysBefore = 5;

    public const int DaysAfter = 20;

    public const string HeldNone = "It held no order";

    public static string Of(MarkedStory story, string? direction, IReadOnlyList<OrderAnswer> answers)
    {
        (OrderAnswer Then, OrderAnswer Now)[] held =
        [
            .. answers.GroupBy(one => (one.Index, one.Who, one.Listed))
                .Where(order => order.LastOrDefault(one => one.ReadAt <= story.At) is { Answer.Stops: true } then && HeldBy(then.Answer, story.Key))
                .Select(order => (order.Last(one => one.ReadAt <= story.At), order.Last())),
        ];

        if (held.Length == 0)
        {
            return HeldNone + direction switch
            {
                "negative" => ". One less bad story on its page",
                "positive" => ". One less good story on its page",
                _ => string.Empty,
            };
        }

        OrderAnswer[] freed = [.. held.Where(one => one.Now.Answer.State == OrderMorning.ClearState).Select(one => one.Now)];
        OrderAnswer[] ended = [.. held.Select(one => one.Now).Except(freed).Where(now => now.Ended)];
        OrderAnswer[] waiting = [.. held.Select(one => one.Now).Except(ended).Where(now => HeldBy(now.Answer, story.Key))];
        OrderAnswer[] others = [.. held.Select(one => one.Now).Except(freed).Except(ended).Except(waiting)];

        if (held.Length == 1)
        {
            return freed.Length == 1 ? "Freed its order " + When(freed[0], story.At)
                : ended.Length == 1 ? "Nothing: its order ended while the news still held it"
                : waiting.Length == 1 ? "Nothing yet: the next check reads its order again"
                : "Nothing yet: " + Holds(others[0].Answer) + " the order";
        }

        return string.Join(". ", new[]
        {
            freed.Length == 0 ? null : FormattableString.Invariant($"Freed {freed.Length} of its {held.Length} orders {When(freed[^1], story.At)}"),
            waiting.Length == 0 ? null : FormattableString.Invariant($"The next check reads {waiting.Length} of its {held.Length} orders again"),
            others.Length == 0 ? null : FormattableString.Invariant($"{others.Length} of its {held.Length} orders {(others.Length == 1 ? "is" : "are")} still held: {Holds(others[0].Answer)} {(others.Length == 1 ? "it" : "them")}"),
            ended.Length == 0 ? null : FormattableString.Invariant($"{ended.Length} of its {held.Length} orders ended while the news still held {(ended.Length == 1 ? "it" : "them")}"),
        }.OfType<string>());
    }

    static bool HeldBy(OrderMorning answer, string key) =>
        answer.Bad.Concat(answer.Waiting).Any(story => story.Key == key) || (answer.Industry is { Holds: true, Event: { } hurts } && hurts.Key == key);

    static string Holds(OrderMorning answer) => answer.Reasons.FirstOrDefault() switch
    {
        OrderMorning.YourWordReason => "your word still holds",
        OrderMorning.NotReadReason => "news that could not be read still holds",
        OrderMorning.BoughtOutReason => "its company's buyout still holds",
        OrderMorning.ResultsReason => "its results still hold",
        OrderMorning.BadIndustryReason => "bad news of its industry still holds",
        _ => "another story still holds",
    };

    // The check of the day it was marked on that read the order again, or the day whose morning did.
    static string When(OrderAnswer freed, DateTimeOffset marked)
    {
        var local = TimeZoneInfo.ConvertTime(freed.ReadAt, SessionZones.ResolveSessionZone(SessionZones.UnitedStates));
        var at = TimeOnly.FromDateTime(local.DateTime);

        return freed.Day == OrderNewsDays.DayOf(marked) && ReachChecks.Slots.Any(slot => slot <= at)
            ? "at " + ReachChecks.Words(ReachChecks.Slots.Last(slot => slot <= at))
            : "on " + freed.Day.ToString("d MMM", CultureInfo.InvariantCulture);
    }
}
