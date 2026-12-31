using System.Text;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using static System.FormattableString;

namespace EquityBrief.Web.App;

// The older versions page under Paper trading: a strategy, an index and a version picked, and nothing drawn until all three are. Each
// choice is an address of the page, so the index it shows and the one in the bar's menu are one: either changed opens the page on it,
// with the strategy kept and the version, which was that index's own, let go.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public sealed partial class SinglePageApp
{
    public const string OlderEntry = "Older versions";

    public const string OlderRoute = "#/paper/older";

    public const string OlderScreen = "/screens/paper/older";

    // The strategy and the version an address names.
    public const string OlderOfKey = "of";

    public const string OlderVersionKey = "version";

    // The page on an index, a strategy and a version picked where they are.
    public static string OlderAddress(UniverseChoice chosen, string? strategy = null, int? number = null) =>
        OlderRoute + "?" + Universes.Query + "=" + chosen.Word
        + (strategy is null ? string.Empty : "&" + OlderOfKey + "=" + strategy)
        + (strategy is null || number is null ? string.Empty : Invariant($"&{OlderVersionKey}={number}"));

    // The address the bar's index menu opens the page at with an index after it: the strategy picked kept.
    public static string OlderIndexRoute(string? strategy) => OlderRoute + (strategy is null ? string.Empty : "?" + OlderOfKey + "=" + strategy);

    public static string OlderVersionsRegion(OlderVersionsView view, UniverseChoice chosen, string selector = "", bool copying = false)
    {
        var html = new StringBuilder();
        var heading = PaperMenu + ", " + OlderEntry;
        var version = view.Account?.Version;

        html.Append(Invariant($"<section class=\"older-versions shared-account\" data-index=\"{Escaped(chosen.Code)}\" data-older=\"{(version is null ? "none" : version.Strategy + " " + version.Number)}\">"));
        html.Append(Cards.Masthead(heading, $"<span class=\"m-screen\">{Escaped(heading)}</span>", "Closed experiments, shown only when you pick one"));
        html.Append(selector);
        html.Append($"<div class=\"ap-title\"><div><div class=\"lbl\">{PaperMenu}</div><h1>{OlderEntry}</h1><p class=\"lede\">Settings a strategy no longer trades by, and accounts you have stopped. They buy nothing. They are on this page only, and in no count or total anywhere else.</p></div></div>");
        html.Append(Cards.Computed(OlderEntry, copying ? MarkRenderer.CardSummary("This copy of the site holds no older version. Open the app to pick one.") : OlderChoices(view, chosen), title: "Pick one to look at", region: "older-pick"));

        if (view.Account is not { } account || version is null)
        {
            return html.Append("</section>").ToString();
        }

        var (replacedBy, replaced) = MarkRenderer.OlderReplaced(version, view.NextRunsNow, view.Night);
        var (counted, trades) = MarkRenderer.OlderTrades(view);

        html.Append(MarkRenderer.OlderHead(version, chosen.Name));
        html.Append(Cards.Computed("Did it make money?", MarkRenderer.OlderMoney(account), region: "older-money"));
        html.Append(Cards.Computed("What replaced it", replaced, title: replacedBy, region: "older-replaced"));
        html.Append(Cards.Computed("Its settings", MarkRenderer.OlderSettings(view.Settings), title: "What it looked for, and how it bought and sold", region: "older-settings"));
        html.Append(Cards.Computed("Its trades", trades, title: counted, region: "older-trades"));

        return html.Append("</section>").ToString();
    }

    // The three choices, each option the address it opens.
    static string OlderChoices(OlderVersionsView view, UniverseChoice chosen)
    {
        static string Option(string address, string words, bool on) => $"<option value=\"{Escaped(address)}\"{(on ? " selected" : string.Empty)}>{Escaped(words)}</option>";

        string Strategies(string label, bool stopped) =>
            view.Strategies.Where(one => one.Stopped == stopped).ToArray() is { Length: > 0 } those
                ? $"<optgroup label=\"{label}\">" + string.Concat(those.Select(one => Option(OlderAddress(chosen, one.Strategy), MarkRenderer.OlderName(one.Strategy), one.Strategy == view.Strategy))) + "</optgroup>"
                : string.Empty;

        var picked = view.Account?.Version.Number;
        var version = view.Strategy is null ? "<select disabled aria-label=\"Version\"><option>Choose a strategy first</option></select>"
            : view.Versions.Count == 0 ? $"<select disabled aria-label=\"Version\"><option>None on the {Escaped(chosen.Name)}</option></select>"
            : "<select data-goto data-older-pick=\"version\" aria-label=\"Version\">" + Option(OlderAddress(chosen, view.Strategy), "Choose a version", picked is null)
                + string.Concat(view.Versions.Select(one => Option(OlderAddress(chosen, view.Strategy, one.Number), MarkRenderer.OlderChoice(one), one.Number == picked))) + "</select>";
        var nothing = view.Account is not null ? string.Empty
            : $"<p class=\"pk-note\" data-older-nothing>{(view.Strategy is { } strategy && view.Versions.Count == 0 ? $"{Escaped(MarkRenderer.OlderName(strategy))} has no older version on the {Escaped(chosen.Name)}." : "Nothing is shown until you pick a strategy and a version.")}</p>";

        return "<div class=\"ov-row\"><label>Strategy<select data-goto data-older-pick=\"strategy\" aria-label=\"Strategy\">" + Option(OlderAddress(chosen), "Choose a strategy", view.Strategy is null)
            + Strategies("Running today", stopped: false) + Strategies("Stopped", stopped: true) + "</select></label>"
            + "<label>Index<select data-goto data-older-pick=\"index\" aria-label=\"Index\">" + string.Concat(Universes.Offered.Select(index => Option(OlderAddress(index, view.Strategy), index.Name + ", " + index.Cap, index == chosen))) + "</select></label>"
            + "<label>Version" + version + "</label></div>" + nothing;
    }
}
