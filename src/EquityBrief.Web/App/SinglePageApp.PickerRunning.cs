using System.Globalization;
using System.Text;
using EquityBrief.Core.Judge;

namespace EquityBrief.Web.App;

// Which version of the AI stock picker an index runs and since when, the rule every version works by, the other versions trading
// on paper there with each one's difference and result so far, how a version comes to replace the running one, and the line an
// account's page carries where its record was corrected.
// see: Each index's card names its running version and the night it began, and the picker's early account is The first picker
public sealed partial class SinglePageApp
{
    public static string NumberedVersion(int number) => string.Create(CultureInfo.InvariantCulture, $"Version {number}");

    // A version on paper is named as its tab of the order changes names it, its number counted apart from the running version's.
    // see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
    // see: The picker's paper version skipping the stocks it holds is named for what it does wherever a page or a message names it
    public static string PaperVersionName(int made, string indexName) =>
        PickerNames.Skips(indexName, made) ? PickerNames.Skipping : PickerNames.OnPaper(made);

    // A version the running one took the place of, by its number and the running one's.
    public static string ReplacedName(JudgeView view, int number) => PickerNames.Replaced(number, view.Record?.Number);

    // The running version as each of the picker's pages names its account.
    public static string RunningName(JudgeView view) =>
        PickerNames.RunningAs(view.RunningVersion?.Name ?? (view.Record is { } record ? NumberedVersion(record.Number) : null), view.RunningVersion?.Since);

    // "Version 2, running since 23 Nov"
    public static string RunningWords((string Name, DateOnly Since) running) =>
        string.Create(CultureInfo.InvariantCulture, $"{running.Name}, running since {running.Since:d MMM}");

    public static string FixedRuleWords { get; } = string.Create(
        CultureInfo.InvariantCulture,
        $"It has no rule of its own. What is fixed is its setup: the facts it reads about every stock of its index, with names, tickers and dates removed; its instructions; the cap of {JudgePrompt.MostPicks} picks a night; a fixed menu of holds ({string.Join(", ", JudgeMenu.Holds.SkipLast(1).Select(hold => hold.Words))} or {JudgeMenu.Holds[^1].Words}) and two ways to sell ({JudgeMenu.Shapes[0]}, or {JudgeMenu.Shapes[1]}); and every price, which code sets. Each night it marks the stocks it rates worth buying, ranks them and picks the best quarter of them. Each pick is the model's own choice, until one of its own rules passes and you switch it to that rule.");

    static string FixedRuleLine() => $"<p class=\"judge-fixed-rule\" data-fixed-rule>{Escaped(FixedRuleWords)}</p>";

    public const string HowAVersionChanges =
        "How a version changes: at each monthly run the picker reads its closed picks and writes the month's lessons, which make a new version. The new version trades on paper only. It replaces the running version only when you click Promote on its row under the picker's own rules.";

    // One line a version: its name, how it differs, and its own account so far.
    static string OtherVersions(JudgeView view, UniverseChoice chosen)
    {
        var running = view.RunningVersion is { } now ? now.Name : "the running version";
        var rows = new List<(string Key, string Name, string How, string Result)>();

        string Account(JudgeVersionView version, string key) => OwnAccountWords(version, new JudgeTradesLink(chosen.Word, key).Href());

        if (view.FixedFive is { } five)
        {
            rows.Add(("fixed-five", PickerNames.FixedFive(five.Number), $"Takes the first {JudgePrompt.MostPicks} stocks {NumberedVersion(five.Number).ToLowerInvariant()} ranked each night, where {NumberedVersion(five.Number).ToLowerInvariant()} takes the best quarter of those it marked.", Account(five, "fixed-five")));
        }

        if (view.Partner is { } partner)
        {
            rows.Add((PartnerKey, PickerNames.Partner, $"No language model: a score fitted to the index's own past ranks every stock, and it buys the top {PartnerPicks.Count} under one plan.", Account(partner, PartnerKey)));
        }

        foreach (var paper in view.OnPaper)
        {
            rows.Add((
                string.Create(CultureInfo.InvariantCulture, $"paper-{paper.Made}"),
                PaperVersionName(paper.Made, chosen.Name),
                paper.How,
                paper.Account is { } account ? PaperAccountWords(account) : string.Create(CultureInfo.InvariantCulture, $"Made on {paper.MadeOn:d MMM}; it has not run a night yet.")));
        }

        foreach (var earlier in view.Earlier)
        {
            var key = string.Create(CultureInfo.InvariantCulture, $"version-{earlier.Number}");

            rows.Add((key, ReplacedName(view, earlier.Number), string.Create(CultureInfo.InvariantCulture, $"{running} took its place after the night of {earlier.Last:d MMM}. It picks no more, and its trades run to their ends."), Account(earlier, key)));
        }

        if (view.Across is { } across)
        {
            rows.Add(("across", AcrossName, string.Create(CultureInfo.InvariantCulture, $"Picked from all 1,500 stocks at once on the night of {across.First:d MMM}{(across.Last > across.First ? string.Create(CultureInfo.InvariantCulture, $" to {across.Last:d MMM}") : string.Empty)}, before each index had a version of its own. It picks no more, and its trades run to their ends."), Account(across, "across")));
        }

        if (rows.Count == 0)
        {
            return $"<p class=\"empty\" data-other-versions=\"0\" data-summary>No other version trades on paper in the {Escaped(chosen.Name)} yet.</p>";
        }

        var html = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"<ul class=\"judge-others\" data-other-versions=\"{rows.Count}\">"));

        foreach (var (key, name, how, result) in rows)
        {
            html.Append($"<li data-other=\"{Escaped(key)}\"><b>{Escaped(name)}.</b> {Escaped(how)} <span class=\"judge-others-r\">{result}</span></li>");
        }

        return html.Append("</ul>").ToString();
    }

    // A paper version's account so far, its trades listed on its own tab of the order changes and on the trades page where an
    // address opens one, so its counts are marked as the account's own record, which the page drawing them holds no rows of.
    public static string PaperAccountWords(JudgeVersionView version)
    {
        var change = version.Values.Count > 0 ? Math.Round(ReturnFrom(version.Values[^1].Value, version.Values[0].Value) * 100, 1) : 0.0;
        var open = version.Picks.Count(pick => pick.Held is { Skipped: null, Ended: null });
        var closed = version.Picks.Count(pick => pick.Held is { Skipped: null, Ended: not null });

        return string.Create(CultureInfo.InvariantCulture, $"Its own account: {(change == 0.0 ? 0.0 : change):0.0}% since {Open(version.First):ddd d MMM}, <span data-record-count>{open} open, {closed} closed</span>.");
    }

    // The line an account's page carries where the account was walked again without a pick it never bought.
    // see: An account walked again without a pick it never bought says so on its page, and the change stays in the store
    static string CorrectedLine(JudgeView view, TradesAccount account) =>
        PickerAccounts.CorrectedOn(view.Index, account.Key is "fixed-five" or RecordKey) is { } said
            ? $"<p class=\"notice\" data-corrected>{Escaped(said)}</p>"
            : string.Empty;
}
