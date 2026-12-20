using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// Accounts' card of what is coming up held to its own counts and to the night's record: ten trading days, each day and each choice
// counting the lines drawn under it, every line for a trade still open or an order still waiting, and every waiting order whose
// last day falls inside the ten among them on that day.
// see: What is coming up for the open trades and waiting orders is worked by one function that Accounts and a stock's page both draw
public static partial class SiteSweep
{
    static readonly Regex ComingCard = new("<div data-choices data-coming=\"(?<due>\\d+)\" data-night=\"(?<night>[0-9-]+)\">", RegexOptions.CultureInvariant);

    static readonly Regex ComingCell = new("<button type=\"button\" class=\"cu-cell(?<closed> closed)?\" data-coming-day=\"(?<day>[0-9-]+)\" data-due=\"(?<due>\\d+)\"", RegexOptions.CultureInvariant);

    static readonly Regex ComingDrawn = new("<div class=\"cu-line\" data-nc-of=\"(?<kind>[a-z-]+)\" data-on=\"(?<on>[0-9-]+)\" data-keys=\"(?<keys>[^\"]*)\"", RegexOptions.CultureInvariant);

    public static IEnumerable<string> ComingHeld(string html, OrderStatusBook book)
    {
        if (ComingCard.Match(html) is not { Success: true } card)
        {
            yield break;
        }

        var lines = ComingDrawn.Matches(html).Select(line => (
            Kind: line.Groups["kind"].Value,
            On: line.Groups["on"].Value,
            Keys: WebUtility.HtmlDecode(line.Groups["keys"].Value).Split('\n', StringSplitOptions.RemoveEmptyEntries))).ToArray();
        Match[] cells = [.. ComingCell.Matches(html).Cast<Match>()];
        var trading = cells.Count(cell => !cell.Groups["closed"].Success);

        if (trading != ComingUp.Sessions)
        {
            yield return $"What is coming up draws {trading} trading days, not {ComingUp.Sessions}";
        }

        if (int.Parse(card.Groups["due"].Value, CultureInfo.InvariantCulture) != lines.Length)
        {
            yield return $"What is coming up says {card.Groups["due"].Value} due and draws {lines.Length}";
        }

        foreach (var cell in cells)
        {
            var drawn = lines.Count(line => line.On == cell.Groups["day"].Value);

            if (int.Parse(cell.Groups["due"].Value, CultureInfo.InvariantCulture) != drawn)
            {
                yield return $"What is coming up says {cell.Groups["due"].Value} due on {cell.Groups["day"].Value} and draws {drawn}";
            }
        }

        if (!book.Recorded || card.Groups["night"].Value != book.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
        {
            yield break;
        }

        var states = book.States.GroupBy(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        foreach (var (kind, on, keys) in lines)
        {
            foreach (var key in keys)
            {
                if (states.GetValueOrDefault(key) is not { Kind: OrderStatus.Bought or OrderStatus.Waiting } state)
                {
                    yield return $"What is coming up draws {key.Replace('|', ' ')}, which the night's record holds neither open nor waiting";
                }
                else if (kind == ComingUp.LastDay && state.LastDay?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) != on)
                {
                    yield return $"What is coming up draws the last day of {state.Ticker} of {state.Listed.ToString("d MMM", CultureInfo.InvariantCulture)} on {on}, and the night's record says \"{state.Words}\"";
                }
            }
        }

        var ending = lines.Where(line => line.Kind == ComingUp.LastDay).SelectMany(line => line.Keys).ToHashSet(StringComparer.Ordinal);
        var days = cells.Select(cell => cell.Groups["day"].Value).ToHashSet(StringComparer.Ordinal);

        foreach (var (key, state) in states)
        {
            if (state is { Kind: OrderStatus.Waiting, LastDay: { } last } && days.Contains(last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) && !ending.Contains(key))
            {
                yield return $"What is coming up leaves out the last day of {state.Ticker} of {state.Listed.ToString("d MMM", CultureInfo.InvariantCulture)}, {state.Who}";
            }
        }
    }
}
