using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Cards;

// The words of a card's checklist lines where the plan it draws or the night it is drawn on is not the one they were stored for: its
// cost to trade on that plan, and its next report from that night. The stored rows keep the words of their own night.
// see: A card labels the rule's checks and the plan it trades apart, each with its own figures and its own reward against risk
// see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
public static partial class CardLinesDrawn
{
    // The cost line with the cost of the plan drawn in the place of the one it was stored with, and whether it is warned on as the
    // night warns on its own: a share of that plan's own risk, or per cent of the buy where it sets no stop, the cost a share read at
    // the price the plan buys at. None where the line states no cost, a figure is missing or the plan risks nothing any more, whose
    // stored line stands.
    public static (string Words, bool Warns)? Cost(string words, decimal? tripEach, decimal? close, decimal? buys, decimal? stop, double warnsAt)
    {
        if (tripEach is not { } trip || close is not { } at || at <= 0m || buys is not { } buy || (stop is { } under && under >= buy) || !RoundTrip().IsMatch(words))
        {
            return null;
        }

        var share = stop is { } floor ? Statistic.FromRatio(trip * buy / at / (buy - floor)) : Statistic.FromRatio(trip / at * 100m);
        var over = stop is not null && share >= warnsAt;
        var said = "its round trip at the published table is " + (stop is null
            ? FormattableString.Invariant($"{share:0.00}% of the buy, read in per cent since the rule sets no stop")
            : FormattableString.Invariant($"{share:0.000} of the trade's risk") + (over ? FormattableString.Invariant($", at or over the card's {warnsAt:0.00}") : string.Empty));
        var drawn = RoundTrip().Replace(words, _ => said, 1);

        return (drawn, over || drawn.Contains("ot held: ", StringComparison.Ordinal));
    }

    // The report line of a card of an earlier night on a page of a later one: its count of days said to run from its own night, and
    // a report that has come since said to have passed, no later one being stored with the card. None on its own night.
    public static (string Words, bool Passed)? Report(string words, DateOnly night, DateOnly drawn)
    {
        if (drawn <= night)
        {
            return null;
        }

        if (NextReport().Match(words) is { Success: true } next
            && DateOnly.TryParseExact(next.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on)
            && (on < drawn || (on == drawn && words.Contains(" before the open", StringComparison.Ordinal))))
        {
            return (FormattableString.Invariant($"The next report held on the night of {night:yyyy-MM-dd}, about {on:yyyy-MM-dd}, has passed, and this card holds no later date."), true);
        }

        return (AfterTheNight().Replace(words, FormattableString.Invariant($"after the night of {night:yyyy-MM-dd}")), false);
    }

    [GeneratedRegex(@"its round trip at the published table is [\d.,]+(?:% of the buy, read in per cent since the rule sets no stop| of the trade's risk(?:, at or over the card's [\d.]+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex RoundTrip();

    [GeneratedRegex(@"(?:next report, on|its next is about|it is estimated about) (\d{4}-\d{2}-\d{2})", RegexOptions.CultureInvariant)]
    private static partial Regex NextReport();

    [GeneratedRegex(@"\bafter the night\b(?! of )", RegexOptions.CultureInvariant)]
    private static partial Regex AfterTheNight();
}
