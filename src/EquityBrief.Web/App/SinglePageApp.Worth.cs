using System.Text;

using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// Is each strategy worth running, a page under Paper trading over all three indexes, which opens on the report's first part: why the
// paper trades the settings running now bought lost money.
// see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page
public sealed partial class SinglePageApp
{
    public const string WorthEntry = "Is each strategy worth running?";

    public const string WorthRoute = "#/paper/worth";

    public const string WorthScreen = "/screens/paper/worth";

    const string WorthPart = "Early report, part 1";

    public static string WorthRegion(WorthView? view)
    {
        var html = new StringBuilder("<section class=\"worth-page\">");

        html.Append(Cards.Masthead(
            WorthEntry,
            $"<span class=\"m-screen\">{WorthEntry}</span> <span class=\"pill\">Early</span>",
            "<span class=\"asof-words\">The settings running now, on all three indexes</span>"));

        if (view is null)
        {
            return html.Append("<p class=\"nc-empty\">No night is stored yet, so no trade stands here.</p></section>").ToString();
        }

        string Card(string title, string body, string region) =>
            Cards.Computed(WorthPart, body, title: title, stamp: Cards.Night(view.Night), region: region);

        html.Append(Card("Why the paper trades lost money", MarkRenderer.WorthSummary(view.Caused), "worth-early"));

        if (view.Caused.Trades.Count > 0)
        {
            html.Append(Card("By size of company", MarkRenderer.WorthSizes(view.Caused, view.Standings), "worth-sizes"));
            html.Append(Card("The causes, and what was known before each buy", MarkRenderer.WorthCauses(view.Caused), "worth-causes"));
            html.Append(Card("Three ideas to test", MarkRenderer.WorthChecks(view.Caused), "worth-checks"));
            html.Append(Card("Every trade", MarkRenderer.WorthTrades(view), "worth-trades"));
        }

        return html.Append("</section>").ToString();
    }
}
