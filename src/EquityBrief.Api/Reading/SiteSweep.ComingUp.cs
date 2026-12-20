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
    static readonly Regex ComingCard = new("<div data-choices data-coming=\"(?<due>\\d+)\" data-night=\"(?<night>[0-9-]+)\"", RegexOptions.CultureInvariant);

    static readonly Regex ComingCell = new("<button type=\"button\" class=\"cg-cell(?<closed> closed)?\" data-coming-day=\"(?<day>[0-9-]+)\"(?<dues>[^>]*)>", RegexOptions.CultureInvariant);

    static readonly Regex ComingDrawn = new("<div class=\"cg-line\" data-nc-of=\"(?<kind>[a-z-]+)\" data-on=\"(?<on>[0-9-]+)\" data-keys=\"(?<keys>[^\"]*)\" data-whose=\"(?<whose>[a-z ]*)\"", RegexOptions.CultureInvariant);

    static readonly Regex ComingWhose = new("data-whose-choice=\"(?<whose>[a-z]+)\" data-due=\"(?<due>\\d+)\"", RegexOptions.CultureInvariant);

    static bool OnPaper(string key) => ComingUp.OnPaperOnly(key.Split('|')[0]);

    public static IEnumerable<string> ComingHeld(string html, OrderStatusBook book)
    {
        if (ComingCard.Match(html) is not { Success: true } card)
        {
            yield break;
        }

        var lines = ComingDrawn.Matches(html).Select(line => (
            Kind: line.Groups["kind"].Value,
            On: line.Groups["on"].Value,
            Keys: WebUtility.HtmlDecode(line.Groups["keys"].Value).Split('\n', StringSplitOptions.RemoveEmptyEntries),
            Whose: line.Groups["whose"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))).ToArray();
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

        // Each choice of whose items to show, the whole of it and each day of it, counts the lines it shows.
        foreach (Match choice in ComingWhose.Matches(html))
        {
            var whose = choice.Groups["whose"].Value;
            var shown = lines.Where(line => line.Whose.Contains(whose, StringComparer.Ordinal)).ToArray();

            if (int.Parse(choice.Groups["due"].Value, CultureInfo.InvariantCulture) != shown.Length)
            {
                yield return $"What is coming up says {choice.Groups["due"].Value} due for {whose} and shows {shown.Length}";
            }

            foreach (var cell in cells)
            {
                var said = Regex.Match(cell.Groups["dues"].Value, $" data-due-{whose}=\"(?<due>\\d+)\"", RegexOptions.CultureInvariant).Groups["due"].Value;
                var drawn = shown.Count(line => line.On == cell.Groups["day"].Value).ToString(CultureInfo.InvariantCulture);

                if (said != drawn)
                {
                    yield return $"What is coming up says {said} due for {whose} on {cell.Groups["day"].Value} and shows {drawn}";
                }
            }
        }

        // A line of a paper-only account alone stands under no choice of the rules' and the picker's, nor the other way.
        foreach (var line in lines)
        {
            var (paper, yours) = (line.Keys.Any(OnPaper), line.Kind == ComingUp.Reshuffle || line.Keys.Any(key => !OnPaper(key)));

            if (line.Whose.Contains(ComingUp.PaperOnly, StringComparer.Ordinal) != paper || line.Whose.Contains(ComingUp.Yours, StringComparer.Ordinal) != yours)
            {
                yield return $"What is coming up shows {string.Join(", ", line.Keys).Replace('|', ' ')} of {line.On} under \"{string.Join(' ', line.Whose)}\", and it is {(paper && yours ? "both kinds'" : paper ? "a paper-only account's" : "the rules' or the picker's")}";
            }
        }

        if (!book.Recorded || card.Groups["night"].Value != book.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
        {
            yield break;
        }

        var states = book.States.GroupBy(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        foreach (var (kind, on, keys, _) in lines)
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
