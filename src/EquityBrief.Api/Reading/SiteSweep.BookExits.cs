using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// A book sells at the close past a holding's stop or its take-profit, so no page of a book and no card of a book's trade may say
// it sells at the next open: the rule's own page, marked as a book's, and each card of a stock's page whose trade a book placed.
// see: One function states how an account sells and every page states an exit by it
public static partial class SiteSweep
{
    // What an exit at the next open opens with, "at the next open after a close" below or at or above its price.
    const string AtTheNextOpen = "next open after a close";

    public static IEnumerable<string> BookExits(string html)
    {
        if (html.Contains("data-sells-at=\"close\"", StringComparison.Ordinal) && Visible(html).Contains(AtTheNextOpen, StringComparison.OrdinalIgnoreCase))
        {
            yield return "the page says a trade sells at the next open, and its account sells at the close";
        }

        foreach (Match card in KeyedCard().Matches(html))
        {
            var who = WebUtility.HtmlDecode(card.Groups["who"].Value);

            if (SetupNames.IsBook(who) && Visible(card.Groups["body"].Value).Contains(AtTheNextOpen, StringComparison.OrdinalIgnoreCase))
            {
                yield return $"the card of {who}'s trade says it sells at the next open, and its account sells at the close";
            }
        }
    }

    [GeneratedRegex("<article\\b[^>]*\\bdata-key=\"(?<who>[^\"|]*)\\|[^\"]*\"[^>]*>(?<body>.*?)</article>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex KeyedCard();
}
