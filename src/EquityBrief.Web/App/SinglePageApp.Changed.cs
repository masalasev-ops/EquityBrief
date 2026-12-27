using System.Text;

using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// What changed since yesterday, a page under Paper trading of the rules' accounts and the operator's own trades and one under the
// AI stock picker of its accounts, each the one card over one night and the night before it, with the stored nights to choose from.
// see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
public sealed partial class SinglePageApp
{
    public const string ChangedEntry = "What changed since yesterday";

    public const string PaperChangedRoute = "#/paper/changed";

    public const string PickerChangedRoute = "#/picker/changed";

    // The server routes of the two pages.
    public const string PaperChangedScreen = "/screens/paper/changed";

    public const string PickerChangedScreen = "/screens/picker-changed";

    public static string ChangedRoute(bool pickers) => pickers ? PickerChangedRoute : PaperChangedRoute;

    // A night's address on a page, its index left to the shell.
    public static string ChangedNightRoute(bool pickers) => ChangedRoute(pickers) + "?" + JudgeTradesLink.NightKey + "=";

    // The line drawn where the index holds no two nights in a row to read apart.
    public static string NoNightsToCompare(UniverseChoice chosen) =>
        $"No two nights of the {chosen.Name} have stored their orders and trades yet, so there is nothing to compare.";

    // The nights are those the page can be opened at, none where it offers no choice, as on the read-only copy.
    public string ChangedRegion(MarkRenderer marks, NightChangesView? view, UniverseChoice chosen, bool pickers, IReadOnlyList<DateOnly> nights, string selector = "")
    {
        var html = new StringBuilder();

        html.Append(Invariant($"<section class=\"changed-page\" data-index=\"{Escaped(chosen.Code)}\" data-changed=\"{(pickers ? MarkRenderer.ChangesOfThePicker : MarkRenderer.ChangesOfTheRules)}\">"));
        html.Append(Cards.Masthead(
            ChangedEntry + (pickers ? ", " + PickerMenu : string.Empty) + ": " + chosen.Titled,
            $"<span class=\"m-screen\">{ChangedEntry}: {Escaped(chosen.Titled)}</span>",
            $"<span class=\"asof-words\">{(pickers ? "The AI stock picker's accounts" : marks.Copying ? "The rules' accounts" : "The rules' accounts and your own trades")}</span>"
                + (view is null ? string.Empty : Cards.NightPicker(view.Night, nights, ChangedNightRoute(pickers), ChangedRoute(pickers) + IndexPart(chosen, '?'), IndexPart(chosen, '&')))));
        html.Append(selector);

        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        html.Append(pickers || view is null ? string.Empty : MarkRenderer.NewSettingsLine(chosen.Code, view.Night));
        html.Append(view is null ? Invariant($"<p class=\"nc-empty\" data-no-nights>{Escaped(NoNightsToCompare(chosen))}</p>") : marks.NightChangesCard(view));

        return html.Append("</section>").ToString();
    }
}
