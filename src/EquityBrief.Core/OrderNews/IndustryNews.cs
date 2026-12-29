using System.Text.Json.Serialization;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.OrderNews;

// How far a stock stood from its last close at an instant before the open, for its line alone.
public sealed record MoveBeforeOpen(double Move, DateTimeOffset At);

// A story that hurts a stock's industry as a morning found it, what it told beside an event known already, and whether the stock
// has traded a whole session since it and settled by that morning.
public sealed record IndustryStory(StoryRead Story, string? Told = null, bool Settled = false);

// Bad news of a stock's industry as one morning leaves it: the story of the event, whether it stops a buy that day, the day a buy
// could be made again from once the stock settled, why the industry's news could not be read where it could not, and how far the
// stock stood from its last close before the open.
// see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled
public sealed record IndustryNews(bool Holds)
{
    public StoryRead? Event { get; init; }

    public DateOnly? Again { get; init; }

    // The morning its event was found on that the stock had settled from already, which stops no buy: a later story of that event is
    // then told as one.
    // see: The industry's news is read from the previous morning's check on, and an event the stock has settled from holds nothing
    public DateOnly? Passed { get; init; }

    public string? NotRead { get; init; }

    public MoveBeforeOpen? BeforeOpen { get; init; }

    // The next day an order it holds is read on, none on the last day that order could buy.
    public DateOnly? ReadAgainOn { get; init; }

    public IndustryNews For(OrderToRead order) =>
        Holds ? this with { ReadAgainOn = OrderNewsDays.Step(order.Day, 1) is var next && next <= order.LastDay ? next : null } : this;

    [JsonIgnore]
    public bool Restarted => !Holds && Again is not null;

    // The day an order picked on a night could buy again from, none for one placed on that day or after it, which the event never
    // kept from buying.
    public DateOnly? AgainFor(DateOnly listed) => Restarted && listed < Again ? Again : null;
}

// What code makes of an industry's news for one stock on one day. A story of an event that is new to it stops its buys that day,
// unless the shares have settled from it already. A stock held already stays held while its industry's news could not be read, where
// the news says the event has got worse, and until the shares have traded a whole session since the event and lost no more than a
// typical day's move in the latest one.
// see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled
// see: The industry's news is read from the previous morning's check on, and an event the stock has settled from holds nothing
public static class IndustryRule
{
    // What a story tells beside the event that is known already.
    public const string Same = "same";

    public const string Worse = "worse";

    public const string Another = "another";

    public static IReadOnlyList<string> Told { get; } = [Same, Worse, Another];

    // How many typical days' moves the latest close may stand under the one before it for a stock to have settled.
    public const double SettledWithin = 1.0;

    public static IndustryNews? Of(IndustryNews? before, IReadOnlyList<IndustryStory> found, string? notRead, DateOnly day, bool settled)
    {
        IndustryStory[] events = [.. found.Where(one => IsNew(before?.Event, one.Told)).OrderBy(one => one.Story.At).ThenBy(one => one.Story.Id, StringComparer.Ordinal)];
        var started = events.FirstOrDefault(one => !one.Settled)?.Story;
        var passed = events.LastOrDefault(one => one.Settled)?.Story;

        return started is not null ? new IndustryNews(true) { Event = started, NotRead = notRead }
            : before is not { Event: { } held } ? passed is not null ? new IndustryNews(false) { Event = passed, Passed = day, NotRead = notRead } : notRead is null ? null : new IndustryNews(false) { NotRead = notRead }
            : !before.Holds ? before with { Event = passed ?? held, Passed = passed is null ? before.Passed : day, NotRead = notRead, BeforeOpen = null }
            : notRead is null && settled ? new IndustryNews(false) { Event = passed ?? held, Again = day, Passed = passed is null ? null : day }
            : new IndustryNews(true) { Event = held, NotRead = notRead };
    }

    // Whether a story tells of an event beside the one that is known: the first there is, one that has got worse, or another.
    public static bool IsNew(StoryRead? known, string? told) => told is Worse or Another || (told is null && known is null);

    // What an earlier morning left of a stock's industry news as a day's read takes it up. No order of the stock's stood on the
    // mornings between, so one the shares had settled by on any of them could be bought again from that morning.
    public static IndustryNews? TakenUp(IndustryNews? left, DateOnly on, DateOnly day, Func<DateOnly, bool> settled)
    {
        if (left is not { Holds: true, Event: { } held })
        {
            return left;
        }

        for (var morning = OrderNewsDays.Step(on, 1); morning < day; morning = OrderNewsDays.Step(morning, 1))
        {
            if (settled(morning))
            {
                return new IndustryNews(false) { Event = held, Again = morning };
            }
        }

        return left;
    }

    // Whether a stock has settled by the morning of a day: the latest session to have closed was traded whole after the event, and
    // its close stood no more than a typical day's move under the close before it. A close or a move the store does not hold
    // settles nothing.
    public static bool Settled(DateTimeOffset eventAt, DateOnly day, Func<DateOnly, double?> close, Func<DateOnly, double?> typicalMove)
    {
        var latest = ReleaseCalendar.Exchange.SessionBefore(day)!.Value;
        var before = ReleaseCalendar.Exchange.SessionBefore(latest)!.Value;

        return latest >= OrderNewsDays.FirstWhole(eventAt)
            && close(latest) is { } closed
            && close(before) is { } from
            && typicalMove(before) is { } typical
            && from - closed <= SettledWithin * typical;
    }
}
