using System.Globalization;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.OrderNews;

// A stretch of an order's news line, with the address its words lead to where they are a story's title.
public sealed record LinePart(string Text, string? Link = null);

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

    public static IReadOnlyList<LinePart> Line(OrderMorning morning)
    {
        var said = new List<IReadOnlyList<LinePart>>();

        said.Add(Say(morning.NotRead.Count == 0 ? "News read from " + Day(morning.From) : morning.Stops ? NotReadWords : "News not read"));

        if (morning.Bad.Count > 0)
        {
            var newest = morning.Bad[0];

            said.Add([new("Bad company news: "), .. Named(newest), .. newest.On <= morning.Listed ? [new LinePart(", before it was picked")] : Array.Empty<LinePart>()]);
            said.Add(Say("It stops buys to " + Day(morning.BadThrough!.Value)));

            if (morning.Bad.Count > 1)
            {
                said.Add(Say(Count(morning.Bad.Count - 1, "more bad story", "more bad stories")));
            }
        }
        else if (morning.Past.Count > 0)
        {
            var newest = morning.Past[0];

            said.Add([new(FormattableString.Invariant($"Bad company news of {Day(newest.On)}, which stopped buys to {Day(OrderNewsDays.Through(newest.On))}: ")), Titled(newest), new(", " + newest.Source)]);
        }

        if (morning.ResultsStop)
        {
            said.Add(Say(Results(morning.Results!, morning.ResultsIn!.Value)));
        }

        if (morning.Reasons.Count == 0 && morning.Past.Count == 0)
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

        if (morning.Results is null && morning.NotRead.Count == 0)
        {
            said.Add(Say(NoResultsWords));
        }

        if (!morning.Stops && morning.Reasons.Count > 0)
        {
            said.Add(Say(PickerWords));
        }

        return [.. said.SelectMany((sentence, at) => at == 0 ? sentence : [new LinePart(". "), .. sentence])];
    }

    public static string Text(IEnumerable<LinePart> line) => string.Concat(line.Select(part => part.Text));

    // What an order says from the night it is placed to its first read.
    public static string ToBeRead(DateOnly day) => "News to be read at " + ReachChecks.Words(OrderNewsDays.ReadsFrom) + " on " + Day(day);

    static string Results(NextResults next, int days) =>
        (next.Estimated ? "Results expected about " + Day(next.On) : days == 0 ? "Results due today, " + Day(next.On) : "Results due on " + Day(next.On))
        + (days == 0 ? string.Empty : ", in " + Count(days, "trading day", "trading days"));

    static IEnumerable<LinePart> Named(StoryRead story) => [Titled(story), new(", " + story.Source + ", " + Day(story.On))];

    static LinePart Titled(StoryRead story) => new("\"" + story.Title + "\"", story.Link);

    static IReadOnlyList<LinePart> Say(string words) => [new(words)];

    static string Count(int count, string one, string many) => count.ToString("#,0", CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    static string Time(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, SessionZones.ResolveSessionZone(SessionZones.UnitedStates));

        return ReachChecks.Words(new TimeOnly(local.Hour, local.Minute));
    }
}
