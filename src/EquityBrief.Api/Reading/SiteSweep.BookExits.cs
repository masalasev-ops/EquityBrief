using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// An account selling at the close past a trade's stop or its take-profit has no page and no card saying it sells at the next open,
// and one selling at the next open none saying it sells at that close: the rule's own page, marked with when it sells, and each
// card of a stock's page, by whose trade it is and the night that listed it.
// see: One function states how an account sells and every page states an exit by it
// see: Fundamentals sells at the next open after the close that decides it
public static partial class SiteSweep
{
    // What an exit at the next open opens with, "at the next open after a close" below or at or above its price.
    const string AtTheNextOpen = "next open after a close";

    // What an exit at that close opens with, "at the close of a day that closes" below or at or above its price.
    const string AtItsClose = "close of a day that closes";

    public static IEnumerable<string> BookExits(string html)
    {
        foreach (var (mark, never, said) in new[]
        {
            ("close", AtTheNextOpen, "the page says a trade sells at the next open, and its account sells at the close"),
            ("open", AtItsClose, "the page says a trade sells at that close, and its account sells at the next open"),
        })
        {
            if (html.Contains($"data-sells-at=\"{mark}\"", StringComparison.Ordinal) && Visible(html).Contains(never, StringComparison.OrdinalIgnoreCase))
            {
                yield return said;
            }
        }

        foreach (Match card in KeyedCard().Matches(html))
        {
            var who = WebUtility.HtmlDecode(card.Groups["who"].Value);

            if (!SetupNames.IsBook(who))
            {
                continue;
            }

            var atThatClose = !DateOnly.TryParseExact(card.Groups["listed"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var listed) || HowItSells.WhoAtThatClose(who, listed);

            if (Visible(card.Groups["body"].Value).Contains(atThatClose ? AtTheNextOpen : AtItsClose, StringComparison.OrdinalIgnoreCase))
            {
                yield return atThatClose
                    ? $"the card of {who}'s trade says it sells at the next open, and its account sells at the close"
                    : $"the card of {who}'s trade says it sells at that close, and its account sells at the next open";
            }
        }
    }

    [GeneratedRegex("<article\\b[^>]*\\bdata-key=\"(?<who>[^\"|]*)\\|(?:[^\"|]*\\|(?<listed>[0-9-]{10}))?[^\"]*\"[^>]*>(?<body>.*?)</article>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex KeyedCard();
}
