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

    // The stopped test an address names, in a version's place.
    public const string OlderTestKey = "test";

    // The page on an index, a strategy and a version picked where they are.
    public static string OlderAddress(UniverseChoice chosen, string? strategy = null, int? number = null) =>
        OlderRoute + "?" + Universes.Query + "=" + chosen.Word
        + (strategy is null ? string.Empty : "&" + OlderOfKey + "=" + strategy)
        + (strategy is null || number is null ? string.Empty : Invariant($"&{OlderVersionKey}={number}"));

    // The page on a strategy's stopped test.
    public static string OlderTestAddress(UniverseChoice chosen, string strategy, string test) => OlderAddress(chosen, strategy) + "&" + OlderTestKey + "=" + test;

    // The address the bar's index menu opens the page at with an index after it: the strategy picked kept.
    public static string OlderIndexRoute(string? strategy) => OlderRoute + (strategy is null ? string.Empty : "?" + OlderOfKey + "=" + strategy);

    public static string OlderVersionsRegion(OlderVersionsView view, UniverseChoice chosen, string selector = "", bool copying = false)
    {
        var html = new StringBuilder();
        var heading = PaperMenu + ", " + OlderEntry;
        var version = view.Account?.Version;

        html.Append(Invariant($"<section class=\"older-versions shared-account\" data-index=\"{Escaped(chosen.Code)}\" data-older=\"{Escaped(OlderPicked(view) is { } picked ? view.Strategy + " " + picked : "none")}\">"));
        html.Append(Cards.Masthead(heading, $"<span class=\"m-screen\">{Escaped(heading)}</span>", "Closed experiments, shown only when you pick one"));
        html.Append(selector);
        html.Append($"<div class=\"ap-title\"><div><div class=\"lbl\">{PaperMenu}</div><h1>{OlderEntry}</h1><p class=\"lede\">Settings a strategy no longer trades by, and tests and accounts that were stopped. They buy nothing. They are on this page only, and in no count or total anywhere else.</p></div></div>");
        html.Append(Cards.Computed(OlderEntry, copying ? MarkRenderer.CardSummary("This copy of the site holds no older version. Open the app to pick one.") : OlderChoices(view, chosen), title: "Pick one to look at", region: "older-pick"));

        if (view.NeverRan is { } never)
        {
            html.Append(MarkRenderer.OlderNeverRan(never, chosen.Name));
            html.Append(Cards.Computed("Did it do better than its rule?", MarkRenderer.OlderFollowed(never), region: "older-money"));
            html.Append(Cards.Computed(OlderChange, MarkRenderer.OlderChanged(never.Line, never.Why), title: MarkRenderer.OlderStoppedBy(never.ByItself, never.Stopped), region: "older-replaced"));

            return html.Append("</section>").ToString();
        }

        if (view.Account is not { } account || version is null)
        {
            return html.Append("</section>").ToString();
        }

        var (counted, trades) = MarkRenderer.OlderTrades(view);

        html.Append(MarkRenderer.OlderHead(version, chosen.Name));
        html.Append(Cards.Computed("Did it make money?", MarkRenderer.OlderMoney(account), region: "older-money"));

        if (version.Test is { } test)
        {
            html.Append(Cards.Computed(OlderChange, MarkRenderer.OlderChanged(test.Line, test.Why, version, view.Night), title: MarkRenderer.OlderStoppedBy(test.ByItself, version.Stopped), region: "older-replaced"));
        }
        else
        {
            var (replacedBy, replaced) = MarkRenderer.OlderReplaced(version, view.NextRunsNow, view.Night);

            html.Append(Cards.Computed("What replaced it", replaced, title: replacedBy, region: "older-replaced"));
        }

        html.Append(Cards.Computed("Its settings", MarkRenderer.OlderSettings(view.Settings), title: "What it looked for, and how it bought and sold", region: "older-settings"));
        html.Append(Cards.Computed("Its trades", trades, title: counted, region: "older-trades"));
        html.Append(version.Story is { } story ? Cards.Computed(MarkRenderer.OlderStoryTitle, MarkRenderer.OlderStory(account, story, NextAddress(view, chosen)), id: MarkRenderer.OlderStoryAt, region: "older-story") : string.Empty);

        return html.Append("</section>").ToString();
    }

    // Where the version that took the picked one's place is drawn: its strategy's own page while it is the one running, and its own view
    // of this page where it trades no more.
    static string? NextAddress(OlderVersionsView view, UniverseChoice chosen) =>
        view.Account?.Version.Next is not { } next ? null
        : view.NextRunsNow ? Invariant($"{PaperRuleRoute}{view.Strategy}?{Universes.Query}={chosen.Word}")
        : view.Versions.Any(one => one.Number == next.Number) ? OlderAddress(chosen, view.Strategy, next.Number)
        : null;

    const string OlderChange = "What it changed, and why it stopped";

    // What the page's address picked of a strategy: a version by its number or a stopped test by its key; none while neither is.
    static string? OlderPicked(OlderVersionsView view) =>
        view.NeverRan?.Key ?? (view.Account?.Version is { } version ? version.Test?.Key ?? Invariant($"{version.Number}") : null);

    // The three choices, each option the address it opens.
    static string OlderChoices(OlderVersionsView view, UniverseChoice chosen)
    {
        static string Option(string address, string words, bool on) => $"<option value=\"{Escaped(address)}\"{(on ? " selected" : string.Empty)}>{Escaped(words)}</option>";

        string Strategies(string label, bool stopped) =>
            view.Strategies.Where(one => one.Stopped == stopped).ToArray() is { Length: > 0 } those
                ? $"<optgroup label=\"{label}\">" + string.Concat(those.Select(one => Option(OlderAddress(chosen, one.Strategy), MarkRenderer.OlderName(one.Strategy), one.Strategy == view.Strategy))) + "</optgroup>"
                : string.Empty;

        static string Group(string label, IReadOnlyList<string> options) =>
            options.Count == 0 ? string.Empty : $"<optgroup label=\"{label}\">{string.Concat(options)}</optgroup>";

        var picked = OlderPicked(view);
        var none = view.Versions.Count + view.Tests.Count + view.Waited.Count == 0;
        var version = view.Strategy is not { } of ? "<select disabled aria-label=\"Version\"><option>Choose a strategy first</option></select>"
            : none ? $"<select disabled aria-label=\"Version\"><option>None on the {Escaped(chosen.Name)}</option></select>"
            : "<select data-goto data-older-pick=\"version\" aria-label=\"Version\">" + Option(OlderAddress(chosen, of), "Choose a version or a test", picked is null)
                + Group("Older versions", [.. view.Versions.Select(one => Option(OlderAddress(chosen, of, one.Number), MarkRenderer.OlderChoice(one), Invariant($"{one.Number}") == picked))])
                + Group("Tests stopped",
                [
                    .. view.Tests.Select(one => Option(OlderTestAddress(chosen, of, one.Test!.Key), MarkRenderer.OlderChoice(one), one.Test.Key == picked)),
                    .. view.Waited.Select(one => Option(OlderTestAddress(chosen, of, one.Key), one.Line.Name + ", never started", one.Key == picked)),
                ]) + "</select>";
        var nothing = picked is not null ? string.Empty
            : $"<p class=\"pk-note\" data-older-nothing>{(view.Strategy is { } strategy && none ? $"{Escaped(MarkRenderer.OlderName(strategy))} has no older version and no stopped test on the {Escaped(chosen.Name)}." : "Nothing is shown until you pick a strategy, and then a version or a test.")}</p>";

        return "<div class=\"ov-row\"><label>Strategy<select data-goto data-older-pick=\"strategy\" aria-label=\"Strategy\">" + Option(OlderAddress(chosen), "Choose a strategy", view.Strategy is null)
            + Strategies("Running today", stopped: false) + Strategies("Stopped", stopped: true) + "</select></label>"
            + "<label>Index<select data-goto data-older-pick=\"index\" aria-label=\"Index\">" + string.Concat(Universes.Offered.Select(index => Option(OlderAddress(index, view.Strategy), index.Name + ", " + index.Cap, index == chosen))) + "</select></label>"
            + "<label>Version or test" + version + "</label></div>" + nothing;
    }
}
