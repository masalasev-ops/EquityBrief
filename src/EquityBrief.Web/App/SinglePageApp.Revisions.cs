using System.Text;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// Paper trading by revisions: the account's card; every rule's running revision as a tile with every running revision
// together against the index's fund and the chart beneath; the Rule and Show controls; the revision Show draws; how it has
// done; its variants, each unfolding to its own trades; its earlier revisions, folded; and your own trades.
// see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
public sealed partial class SinglePageApp
{
    public const string RevisionsWhat = "A rule changes only through a new revision. Each revision keeps its own trades and its own record from the day it started running, so nothing an earlier revision did is mixed into a later one. A variant is a copy of the running revision with one thing changed, traded on paper beside it.";

    public const string EveryRunningRevision = "Every rule, the revisions running now";

    // Past picks' Rule and Show controls, in its Account list's place: the rules first, every rule's running revision as the
    // key's absence; and for a rule chosen, its running revision, its variants by their one change and its earlier revisions
    // with the dates they ran, each choice a trade log kept in the link.
    // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
    public static string PicksControls(IReadOnlyList<PaperAccountView> accounts, string? chosen)
    {
        var heads = accounts.Where(account => account.Head).OrderBy(account => EquityBrief.Core.Families.SetupFamilies.OrderOf(account.Family)).ToArray();
        var key = chosen?.Split('#')[0];
        var picked = accounts.FirstOrDefault(account => account.Key == key);
        var head = picked is null ? null : heads.FirstOrDefault(one => one.Family == picked.Family);
        var html = new StringBuilder("<div class=\"pick-bar\" data-controls=\"rule-show\" data-as-worded>");

        html.Append(Invariant($"<label><span class=\"universe-lbl\">Rule</span> <select data-merge-key=\"{PaperScreenAccountKey}\" aria-label=\"The rule whose trades are drawn\"><option value=\"\"{(head is null ? " selected" : string.Empty)}>{Escaped(EveryRunningRevision)}</option>"));

        foreach (var one in heads)
        {
            html.Append(Invariant($"<option value=\"{Escaped(one.Key)}\"{(head?.Key == one.Key ? " selected" : string.Empty)}>{Escaped(MarkRenderer.FamilyName(one.Family))}</option>"));
        }

        html.Append("</select></label>");

        // Every rule chosen, Show draws the revisions running now, and a rule chosen lists what of it can be drawn.
        if (head is null)
        {
            html.Append(Invariant($"<label><span class=\"universe-lbl\">Show</span> <select data-merge-key=\"{PaperScreenAccountKey}\" aria-label=\"What of the rules is drawn\"><option value=\"\" selected>The revisions running now</option></select></label>"));
        }
        else
        {
            html.Append(Invariant($"<label><span class=\"universe-lbl\">Show</span> <select data-merge-key=\"{PaperScreenAccountKey}\" aria-label=\"What of the rule is drawn\"><option value=\"{Escaped(head.Key)}\"{(chosen == head.Key ? " selected" : string.Empty)}>{Escaped(head.Revision?.Tag ?? "Its starting settings")}</option>"));

            var variants = accounts.Where(account => account.Family == head.Family && account.Standing == PaperAccountView.Variant).ToArray();

            if (variants.Length > 0)
            {
                html.Append(Invariant($"<optgroup label=\"Variants of {Escaped(head.Revision?.Name.ToLowerInvariant() ?? "the rule")}\">"));

                foreach (var variant in variants)
                {
                    html.Append(Invariant($"<option value=\"{Escaped(variant.Key)}\"{(chosen == variant.Key ? " selected" : string.Empty)}>{Escaped(MarkRenderer.VariantName(variant))}</option>"));
                }

                html.Append("</optgroup>");
            }

            var earlier = head.Revisions.Where(revision => !revision.Running).Reverse().ToArray();

            if (earlier.Length > 0)
            {
                html.Append("<optgroup label=\"Earlier revisions, no longer running\">");

                foreach (var revision in earlier)
                {
                    var value = MarkRenderer.EarlierKey(head.Key, revision.Number);

                    html.Append(Invariant($"<option value=\"{Escaped(value)}\"{(chosen == value ? " selected" : string.Empty)}>{Escaped(revision.Tag)}</option>"));
                }

                html.Append("</optgroup>");
            }

            html.Append("</select></label>");
        }

        return html.Append("</div>").ToString();
    }

    static string VariantsSaid(IReadOnlyList<PaperAccountView> accounts, PaperAccountView head, string name)
    {
        var count = accounts.Count(account => account.Family == head.Family && account.Standing == PaperAccountView.Variant);

        return count == 0
            ? Invariant($"{MarkRenderer.FamilyName(head.Family)} has no variant of {name.ToLowerInvariant()} trading on paper.")
            : Invariant($"{count} {(count == 1 ? "variant" : "variants")} of {name.ToLowerInvariant()} {(count == 1 ? "trades" : "trade")} on paper, each with one thing changed.");
    }

    // The link key Past picks keeps the chosen trade log under.
    public const string PaperScreenAccountKey = "account";

    // Accounts: the account each rule trades a copy of with the form behind its press; the line of every running revision
    // together, the chart and a card a rule; the AI accounts' cards; every trade open now; the folds of every account's trades
    // together and of each account's own; and how to read them, closed.
    string AccountsPart(
        MarkRenderer marks,
        DateOnly? night,
        PaperPageView page,
        PaperLink link,
        (decimal Size, decimal Risk, decimal Cap)? settings,
        decimal proposedCap,
        (decimal Size, decimal Risk, decimal Cap)? example,
        string line)
    {
        var region = new StringBuilder();
        var accounts = page.Accounts;
        var walked = settings ?? example;

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary("Each rule buys its picks on paper in its own copy of an account of your size, so you can see what it bought, how each trade stands and how it has done.") + line
                + Invariant($"<details class=\"paper-change\"{(walked is null ? " open" : string.Empty)}><summary>Change the account</summary>{AccountForm(settings?.Size, settings?.Risk, settings?.Cap, proposedCap)}</details>"),
            title: "Each rule's trades, in your money",
            region: "account"));

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary("The revision of each rule running now, whose picks you see on Home and Tonight. Each card opens its rule.")
                + MarkRenderer.RunningLine(page.Combined, page.Fund)
                + (walked is null ? "<p class=\"degraded\" data-paper-chart=\"unset\">Set your account above to draw the accounts.</p>" : marks.PaperChart(accounts, link.Family, page.Combined, link, page.FundCloses, page.Fund?.Fund))
                + MarkRenderer.PickerCards(page.Pickers, link.Universe),
            title: "Every rule, the revision running now",
            stamp: Cards.Night(night),
            region: "paper-chart"));

        // Every rule's account as a statement that adds up, its open and closed trades beneath, with every result showing.
        // see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(walked is { } size
                    ? Invariant($"Each rule trades its own copy of a ${size.Size:#,0} account, risking {size.Risk:0.##}% a trade and at most a tenth of it in one stock. Each row is what it started with, plus its closed and open results.")
                    : "Each rule trades its own copy of your account. Each row is what it started with, plus its closed and open results.")
                + MarkRenderer.StatementSummary(page, link)
                + MarkRenderer.StatementOpen(page)
                + MarkRenderer.StatementClosed(page)
                + MarkRenderer.StatementUntaken(page)
                + (walked is null ? string.Empty : Invariant($"<details class=\"paper-combined-fold\"><summary>Every running revision's trades together</summary>{marks.PaperCombined(page.Combined)}</details>"))
                + Invariant($"<details class=\"guide paper-guide\"><summary>How to read these accounts</summary><p class=\"guide-b\">{Escaped(RevisionsWhat + " " + PaperGuide)}</p></details>"),
            title: "Every rule's account",
            stamp: Cards.Night(night),
            region: "paper-statement"));

        return region.ToString();
    }

    // A rule's page: the rules as links; the revision running now, or the variant or the earlier revision the address names;
    // and for the running revision how it has done, its variants and its earlier revisions, each opening a page of its own.
    string RulePart(MarkRenderer marks, DateOnly? night, PaperPageView page, PaperLink link)
    {
        var region = new StringBuilder();
        var accounts = page.Accounts;
        var heads = accounts.Where(account => account.Head).OrderBy(account => EquityBrief.Core.Families.SetupFamilies.OrderOf(account.Family)).ToArray();

        if ((heads.FirstOrDefault(head => head.Family == link.Rule) ?? heads.FirstOrDefault()) is not { } chosen)
        {
            region.Append("<p class=\"degraded\" data-rule=\"none\">No rule stands on this index yet.</p>");

            return region.ToString();
        }

        var variants = accounts.Where(account => account.Family == chosen.Family && account.Standing == PaperAccountView.Variant).ToArray();
        var pickedVariant = variants.FirstOrDefault(variant => variant.Key == link.Pick);
        var pickedRevision = link.Pick is { } pick && pick.StartsWith(PaperLink.RevisionPrefix, StringComparison.Ordinal) && int.TryParse(pick[PaperLink.RevisionPrefix.Length..], System.Globalization.CultureInfo.InvariantCulture, out var number)
            ? chosen.Revisions.FirstOrDefault(revision => revision.Number == number && !revision.Running)
            : null;
        var pickKept = pickedVariant is not null || pickedRevision is not null ? link.Pick : null;
        var drawnLink = link with { Rule = chosen.Family, Pick = pickKept };
        var revision = pickedRevision ?? chosen.Revision;
        var name = revision?.Name ?? "its starting settings";
        var family = MarkRenderer.FamilyName(chosen.Family);

        region.Append(MarkRenderer.RuleLinks(accounts, chosen.Family, link));

        // A variant's or an earlier revision's page names the rule it belongs to and links back to it.
        if (pickKept is not null)
        {
            region.Append(Invariant($"<p class=\"rule-back\"><a href=\"{Escaped((drawnLink with { Pick = null, Tab = null, Page = 1 }).Href)}\">Back to {Escaped(family)}, {Escaped(chosen.Revision?.Tag is { } tag ? Uncapitalised(tag) : "its starting settings")}</a></p>"));
        }

        if (pickedVariant is not null)
        {
            region.Append(Cards.Computed(
                family,
                MarkRenderer.CardSummary(Invariant($"A copy of {(chosen.Revision?.Name ?? "the rule").ToLowerInvariant()} with one thing changed, traded on paper beside it and never as picks.")) + marks.VariantCard(page, chosen, pickedVariant, drawnLink),
                title: family + ", variant: " + Uncapitalised(MarkRenderer.VariantName(pickedVariant)),
                stamp: Cards.Night(night),
                region: "paper-revision"));

            return region.ToString();
        }

        region.Append(Cards.Computed(
            MarkRenderer.FamilyName(chosen.Family),
            Invariant($"<p class=\"card-summary\" data-summary>The plan {Escaped(name.ToLowerInvariant())} follows, its trades and how it has done. Every price on this card comes from the plan below.</p>") + marks.RevisionCard(page, chosen, revision, drawnLink),
            title: MarkRenderer.FamilyName(chosen.Family) + ", " + name.ToLowerInvariant(),
            stamp: Cards.Night(night),
            region: "paper-revision"));

        if (pickedRevision is null)
        {
            region.Append(Cards.Computed(
                MarkRenderer.FamilyName(chosen.Family),
                MarkRenderer.CardSummary("Two records, never added together: its trades since it started running, and the monthly test that judges it over past years.") + marks.HowItHasDone(page, chosen),
                title: "How " + name.ToLowerInvariant() + " has done",
                stamp: Cards.Night(night),
                region: "paper-scorecard"));

            region.Append(Cards.Computed(
                MarkRenderer.FamilyName(chosen.Family),
                MarkRenderer.CardSummary(VariantsSaid(accounts, chosen, name)) + marks.VariantsOf(page, chosen, drawnLink) + MarkRenderer.EarlierRevisionsOf(page, chosen, drawnLink),
                title: "Variants of " + name.ToLowerInvariant(),
                stamp: Cards.Night(night),
                region: "paper-variants"));
        }
        else
        {
            region.Append(Cards.Computed(
                MarkRenderer.FamilyName(chosen.Family),
                MarkRenderer.CardSummary(Invariant($"{MarkRenderer.FamilyName(chosen.Family)} ran {chosen.Revisions.Count(one => !one.Running)} earlier {(chosen.Revisions.Count(one => !one.Running) == 1 ? "revision" : "revisions")} before the one running now.")) + MarkRenderer.EarlierRevisionsOf(page, chosen, drawnLink),
                title: "Earlier revisions of " + MarkRenderer.FamilyName(chosen.Family),
                stamp: Cards.Night(night),
                region: "paper-variants"));
        }

        return region.ToString();
    }

    static string Uncapitalised(string words) =>
        words.Length == 0 || (words.Length > 1 && char.IsUpper(words[1])) ? words : char.ToLowerInvariant(words[0]) + words[1..];

    // Your trades: the trades you marked as taken on a pick's card, apart from the system's.
    static string MinePart(MarkRenderer marks, DateOnly? night, PaperPageView page, PaperLink link)
    {
        var you = page.Accounts.FirstOrDefault(account => account.Standing == PaperAccountView.You);

        return Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(MarkRenderer.PaperYoursSaid(you)) + marks.PaperYours(you, link.Universe) + MarkRenderer.YourRows(page.Yours),
            title: "Your own trades",
            stamp: Cards.Night(night),
            region: "paper-yours");
    }
}
