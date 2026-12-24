using System.Globalization;
using System.Text;
using EquityBrief.Core.Judge;

namespace EquityBrief.Web.App;

// From 24.33 the picker's own rules for the index the page reads: each version made from a rule that passed, as a row that
// unfolds into five tabs, its case at the newest monthly run with Promote, and Stop on an older replaced version; the line
// where no rule has passed; and the running version's failing line above them.
// see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
// see: A running picker version trailing its index's fund and random picks is marked failing, and its index's paper versions are bounded by the survivors' rules
public sealed partial class SinglePageApp
{
    public const string PickerPressRoute = "/picker/press/";

    public static IReadOnlyList<(string Key, string Name)> RuleTabs { get; } =
    [
        ("choose", "How it chooses"),
        ("why", "Why each step"),
        ("did", "How it did"),
        ("examples", "Example trades"),
        ("changed", "What changed"),
    ];

    public const string RuleTabsWaiting = "Drawn once its rule's test has run over the readings for every stock on every session: each step's kept tenths and count, and its bar chart of next month's return by tenth.";

    public const string ExamplesWaiting = "Drawn once its rule's test has run over the readings for every stock on every session: three closed trades from history, the most recent in each of three different years.";

    // "Qualified by version 2's rule: Every member of the S&P 600 each night, ..."
    public static string QualifiedWords(int made, string words) =>
        string.Create(CultureInfo.InvariantCulture, $"Qualified by version {made}'s rule: {words}");

    public static string OwnRules(JudgeView view, UniverseChoice chosen)
    {
        var html = new StringBuilder();

        // The closed picks a failing line and a version's case state are the record's own, which the page draws no rows of.
        if (view.FailingLine is { } failing)
        {
            html.Append($"<p class=\"notice warn\" data-failing data-record-count>{Escaped("Its running version is failing. " + failing)}</p>");
        }

        if (view.OwnVersions.Count == 0)
        {
            return html.Append($"<p class=\"empty\" data-rules=\"none\" data-summary>{Escaped(view.NoOwnRuleLine ?? NoOwnRule)} Each rule code keeps for the {Escaped(chosen.Name)} will show here as a row that unfolds into five tabs: How it chooses, Why each step, How it did, Example trades and What changed.</p>").ToString();
        }

        html.Append(CultureInfo.InvariantCulture, $"<p data-summary data-count-of=\"own-rules\" data-count=\"{view.OwnVersions.Count}\" data-count-shown=\"{view.OwnVersions.Count}\">Showing {view.OwnVersions.Count} of {view.OwnVersions.Count} versions made from its own rules, newest first.</p><ol class=\"own-rules\">");

        foreach (var version in view.OwnVersions.OrderByDescending(one => one.Made))
        {
            html.Append(OwnRuleRow(version, chosen));
        }

        return html.Append("</ol>").ToString();
    }

    static string StandingWords(string standing) => standing switch
    {
        "running" => "running",
        "replaced" => "replaced, still run on paper",
        "stopped" => "stopped",
        _ => "on paper",
    };

    // A version's name and how it stands: one trading on paper by its one name, which says so, and any other by its number.
    static string StandingAs(PickerVersionView version, string indexName) =>
        StandingWords(version.Standing) is "on paper" ? PaperVersionName(version.Made, indexName) : PickerNames.Short(indexName, version.Made) + ", " + StandingWords(version.Standing);

    static string OwnRuleRow(PickerVersionView version, UniverseChoice chosen)
    {
        var made = version.Made.ToString(CultureInfo.InvariantCulture);
        var id = $"own-{chosen.Word}-{made}";
        var html = new StringBuilder();

        html.Append($"<li class=\"own-rule\" data-version=\"{made}\" data-standing=\"{Escaped(version.Standing)}\" data-row-of=\"own-rules\"><details><summary><span class=\"own-rule-h\">{Escaped(StandingAs(version, chosen.Name))}</span> <span class=\"own-rule-w\">{Escaped(version.Words)}</span></summary>");

        if (version.Failing is { } failing)
        {
            html.Append($"<p class=\"notice warn\" data-failing data-record-count>{Escaped(failing)}</p>");
        }

        html.Append("<div class=\"rule-tabs-box\">");

        foreach (var (key, _) in RuleTabs)
        {
            html.Append($"<input type=\"radio\" class=\"rule-tab\" name=\"{id}-tab\" id=\"{id}-{key}\" value=\"{key}\"{(key == "choose" ? " checked" : string.Empty)}>");
        }

        html.Append("<nav class=\"judge-tabs rule-tabs\" aria-label=\"Choose what the rule shows\">");

        foreach (var (key, name) in RuleTabs)
        {
            html.Append($"<label for=\"{id}-{key}\" data-tab=\"{key}\">{Escaped(name)}</label>");
        }

        html.Append("</nav>");
        html.Append(version.Line.Length == 0
            ? $"<div class=\"rule-panel\" data-tab=\"choose\"><p>{Escaped(version.Words)}</p><p class=\"lm-small\">Made {Escaped(version.MadeOn.ToString("d MMM yyyy", CultureInfo.InvariantCulture))} from the month's lessons; its What changed tab lists them.</p></div>"
            : $"<div class=\"rule-panel\" data-tab=\"choose\"><p>{Escaped(version.Words)}</p><p class=\"rule-line\"><code>{Escaped(version.Line)}</code></p><p class=\"lm-small\">Made {Escaped(version.MadeOn.ToString("d MMM yyyy", CultureInfo.InvariantCulture))}. Each night code finds the stocks it qualifies, which take the place of the picker's own marks, and the picker picks the best quarter of them, rounded up and at most 5.</p></div>");
        html.Append($"<div class=\"rule-panel\" data-tab=\"why\"><p class=\"empty\">{Escaped(RuleTabsWaiting)}</p></div>");
        html.Append($"<div class=\"rule-panel\" data-tab=\"did\">{DidPanel(version, chosen)}</div>");
        html.Append($"<div class=\"rule-panel\" data-tab=\"examples\"><p class=\"empty\">{Escaped(ExamplesWaiting)}</p></div>");
        html.Append($"<div class=\"rule-panel\" data-tab=\"changed\">{ChangedPanel(version)}</div>");
        html.Append("</div>");
        html.Append(CaseBox(version, chosen));
        html.Append("</details></li>");

        return html.ToString();
    }

    static string PerDollar(double? value) => value is { } one ? SignedDollars(one) : "no result yet";

    static string DidPanel(PickerVersionView version, UniverseChoice chosen)
    {
        var html = new StringBuilder("<table class=\"rule-did\"><thead><tr><th>Over</th><th>Closed trades</th><th>Per $1 risked</th></tr></thead><tbody>");

        string Row(string over, int? trades, string figure) =>
            $"<tr><td>{Escaped(over)}</td><td class=\"num\">{(trades is { } count ? count.ToString(CultureInfo.InvariantCulture) : "-")}</td><td class=\"num\">{Escaped(figure)}</td></tr>";

        html.Append(Row("2005 to 2018, against random picks from the index", version.EarlyTrades, version.EarlyEdge is { } early ? Dollars(early) + " more" : "no result"));
        html.Append(Row("From 2019, against random picks from the index", version.LateTrades, version.LateEdge is { } late ? Dollars(late) + " more" : "no result"));
        html.Append(Row(string.Create(CultureInfo.InvariantCulture, $"Live, over the {version.Nights} night{(version.Nights == 1 ? string.Empty : "s")} it ran"), version.Closed, PerDollar(version.Mean)));
        html.Append(Row("The running version, the same nights", null, PerDollar(version.Running)));
        html.Append(Row($"The {chosen.Name} fund, the same nights", null, PerDollar(version.Fund)));
        html.Append(Row($"Random picks from the {chosen.Name}, the same nights", null, PerDollar(version.Random)));

        return html.Append("</tbody></table><p class=\"lm-small\">Its figure from 2019 is shown to you alone: the picker was told only passed or failed.</p>").ToString();
    }

    static string ChangedPanel(PickerVersionView version)
    {
        // A version made from the month's lessons: the lessons it reads before its second round.
        // see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
        if (version.Lessons is { Count: > 0 } lessons)
        {
            return $"<p>Made from the month's lessons{(version.ParentMade is { } on ? $" on version {on.ToString(CultureInfo.InvariantCulture)}" : string.Empty)}, which it reads before its second round:</p><ul class=\"rule-lessons\" data-lessons=\"{lessons.Count.ToString(CultureInfo.InvariantCulture)}\">{string.Concat(lessons.Select(lesson => $"<li{Marks.ReaderText.AsFiledMark}>{Escaped(lesson)}</li>"))}</ul>";
        }

        if (version.ParentMade is not { } parent || version.ParentLine is not { } line)
        {
            return "<p>The first version made from one of its own rules in this index: nothing before it to change.</p>";
        }

        var html = new StringBuilder();
        var from = parent.ToString(CultureInfo.InvariantCulture);

        html.Append($"<p>Made from <span class=\"rule-parent\" data-parent=\"{from}\">version {from}</span>, its row in this list.</p>");
        html.Append($"<p class=\"grp\">Added</p><ul>{string.Concat(version.Added.Select(part => $"<li><code>{Escaped(part)}</code></li>"))}</ul>");
        html.Append($"<p class=\"grp\">Removed</p><ul>{string.Concat(version.Removed.Select(part => $"<li><code>{Escaped(part)}</code></li>"))}</ul>");
        html.Append($"<p class=\"grp\">Side by side</p><p class=\"rule-line\">Version {from}: <code>{Escaped(line)}</code></p><p class=\"rule-line\">Version {version.Made.ToString(CultureInfo.InvariantCulture)}: <code>{Escaped(version.Line)}</code></p>");

        return html.ToString();
    }

    static string CaseBox(PickerVersionView version, UniverseChoice chosen)
    {
        var made = version.Made.ToString(CultureInfo.InvariantCulture);
        var action = $"{PickerPressRoute}{Uri.EscapeDataString(chosen.Code)}/{made}";
        var key = "picker|" + chosen.Code + "|" + made;
        var html = new StringBuilder($"<div class=\"loop-decision\" data-loop-key=\"{Escaped(key)}\" data-case=\"{(version.Stands ? "stands" : "short")}\"><p data-case-line data-record-count>{Escaped(version.CaseLine)}</p>");

        if (version.Pressed is { } said)
        {
            html.Append($"<p class=\"loop-decided\" data-decision=\"waiting\"><b>Waiting</b>: {Escaped(said)}</p>");
        }
        else if (version.Standing == "paper")
        {
            html.Append($"<div class=\"lm-buttons\"><form class=\"loop-press\" method=\"post\" action=\"{Escaped(action)}\" data-loop-key=\"{Escaped(key)}\"><input type=\"hidden\" name=\"press\" value=\"promote\"><button type=\"submit\"{(version.CanPromote ? string.Empty : " disabled")}>Promote</button></form></div>");
        }
        else if (version.CanStop)
        {
            html.Append($"<div class=\"lm-buttons\"><form class=\"loop-press\" method=\"post\" action=\"{Escaped(action)}\" data-loop-key=\"{Escaped(key)}\"><input type=\"hidden\" name=\"press\" value=\"stop\"><button type=\"submit\" class=\"btn-2\">Stop</button></form></div>");
        }

        return html.Append("<p class=\"loop-said\" aria-live=\"polite\"></p></div>").ToString();
    }
}
