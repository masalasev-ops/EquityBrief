using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Each page of what changed on a night held to what the night stored, both ways: each line names an order or trade the record
// holds as the line says it and of the accounts the page is of, and each buy, sale and new order the record dates to that night
// in one of those accounts is a line of the card.
// see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
// see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
public static partial class SiteSweep
{
    static readonly Regex ChangesCardOf = new("<section class=\"card night-changes\"[^>]*?data-accounts=\"(?<accounts>[a-z]+)\"[^>]*?data-night=\"(?<night>\\d{4}-\\d{2}-\\d{2})\" data-previous=\"(?<previous>\\d{4}-\\d{2}-\\d{2})\"", RegexOptions.CultureInvariant);

    static readonly Regex ChangeDrawn = new("<div class=\"nc-line\" data-change=\"(?<kind>[a-z]+)\" data-key=\"(?<key>[^\"]+)\"", RegexOptions.CultureInvariant);

    public static IEnumerable<string> ChangesDrawn(string html, OrderStatusBook book)
    {
        if (ChangesCardOf.Match(html) is not { Success: true } card
            || !DateOnly.TryParseExact(card.Groups["night"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night)
            || !DateOnly.TryParseExact(card.Groups["previous"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var previous)
            || night != book.Day || !book.Recorded)
        {
            yield break;
        }

        var pickers = card.Groups["accounts"].Value == MarkRenderer.ChangesOfThePicker;
        var states = book.States.GroupBy(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var drawn = new HashSet<(string Kind, string Key)>();

        foreach (Match line in ChangeDrawn.Matches(html))
        {
            var (kind, key) = (line.Groups["kind"].Value, WebUtility.HtmlDecode(line.Groups["key"].Value));
            var yours = key.StartsWith(MarkRenderer.YourOwnTrade + "|", StringComparison.Ordinal);

            drawn.Add((kind, key));

            if (yours && !pickers)
            {
                continue;
            }

            if (states.GetValueOrDefault(key) is not { } state)
            {
                yield return $"What changed draws {key.Replace('|', ' ')} as {kind}, which the night's record does not hold";
            }
            else if (NightChangesScreen.OfThePickers(state) != pickers)
            {
                yield return $"What changed draws {state.Ticker} of {state.Listed.ToString("d MMM", CultureInfo.InvariantCulture)}, {state.Who}, which the other page of what changed holds";
            }
            else if (!Happened(kind, state, previous))
            {
                yield return $"What changed draws {state.Ticker} of {state.Listed.ToString("d MMM", CultureInfo.InvariantCulture)}, {state.Who}, as {kind}, and the night's record says \"{state.Words}\"";
            }
        }

        foreach (var (key, state) in states.Where(pair => NightChangesScreen.OfThePickers(pair.Value) == pickers))
        {
            foreach (var kind in new[] { NightChanges.Bought, NightChanges.Sold, NightChanges.Placed })
            {
                if (Happened(kind, state, previous) && (kind != NightChanges.Placed || state.Listed == night) && !drawn.Contains((kind, key)))
                {
                    yield return $"What changed leaves out {state.Ticker} of {state.Listed.ToString("d MMM", CultureInfo.InvariantCulture)}, {state.Who}, {kind} on the night: \"{state.Words}\"";
                }
            }
        }
    }

    static bool Happened(string kind, OrderStatus state, DateOnly previous) => kind switch
    {
        NightChanges.Bought => state.Kind is OrderStatus.Bought or OrderStatus.Sold && state.BoughtOn > previous,
        NightChanges.Sold => state.Kind == OrderStatus.Sold && state.On > previous,
        NightChanges.Placed => state.Kind == OrderStatus.Waiting,
        NightChanges.Ended => state.Unbought,
        NightChanges.Stops => state is { Kind: OrderStatus.Bought, Stop: not null },
        _ => false,
    };
}
