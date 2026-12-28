using System.Text;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// Paper trading by revisions: the account's card; every rule's running revision as a tile with every running revision
// together against the index's fund and the chart beneath; the Rule and Show controls; the running revision, or the variant
// Show draws; how it has done; its variants, each unfolding to its own trades; and your own trades.
// see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
public sealed partial class SinglePageApp
{
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public const string RevisionsWhat = "A rule changes only through a new revision, and each revision's account starts again from the day it started running. Every trade, total and result on these pages is of the revisions running now. What an earlier one bought is kept and counts in none of them, and where a change is being compared, the rule's own page draws the revision it replaced beside it. A variant is a copy of the running revision with one thing changed, traded on paper beside it.";

    static string VariantsSaid(IReadOnlyList<PaperAccountView> accounts, PaperAccountView head, string name)
    {
        var count = accounts.Count(account => account.Family == head.Family && account.Standing == PaperAccountView.Variant);

        return count == 0
            ? Invariant($"{MarkRenderer.FamilyName(head.Family)} has no variant of {name.ToLowerInvariant()} trading on paper.")
            : Invariant($"{count} {(count == 1 ? "variant" : "variants")} of {name.ToLowerInvariant()} {(count == 1 ? "trades" : "trade")} on paper, each with one thing changed.");
    }

    // Accounts: the account each rule trades a copy of with the form behind its press; the line of every running revision
    // together, the chart and a card a rule; the AI accounts' cards; every trade open now; the line to Closed trades, where every
    // account's closed trades stand; and how to read them, closed.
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

        // Where every open trade stands, first on the page where the accounts are walked.
        // see: The open trades are drawn between their stops and take-profits, and one with no stored odds counts at its price now
        region.Append(walked is null ? string.Empty : Cards.Computed(
            "Open trades",
            MarkRenderer.OpenOutlook(page),
            title: MarkRenderer.OpenOutlookTitle(page),
            stamp: Cards.Night(night),
            region: "open-outlook"));

        // And what is due over the next ten trading days for what they hold and wait to buy.
        // see: What is coming up for the open trades and waiting orders is worked by one function that Accounts and a stock's page both draw
        region.Append(walked is null || page.Due is not { } due ? string.Empty : Cards.Computed(
            "Coming up",
            MarkRenderer.ComingUpCard(due),
            title: MarkRenderer.ComingUpHeading,
            stamp: Cards.Night(night),
            region: "coming-up"));

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary("Each rule buys its picks on paper in its own copy of an account of your size, so you can see what it bought, how each trade stands and how it has done.") + line
                + Invariant($"<p class=\"paper-change\"><a href=\"{PaperSizeRoute}&amp;{Universes.Query}={link.Universe}\">Change the account</a></p>"),
            title: "Each rule's trades, in your money",
            region: "account"));

        // The account form, a card the menu opens by its own name, first where no account is kept yet and last otherwise.
        // see: The account settings live in a file of their own under the data root and in nothing the store or the logs hold
        var sized = Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(AccountUse) + AccountForm(settings?.Size, settings?.Risk, settings?.Cap, proposedCap),
            title: PaperSizeEntry,
            region: PaperSizeAt);

        region.Append(walked is null ? sized : string.Empty);

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary("The revision of each rule running now, whose picks you see on Home and Plans. Each card opens its rule.")
                + MarkRenderer.RunningLine(page.Combined, page.Fund, link.Universe)
                + (walked is null ? "<p class=\"degraded\" data-paper-chart=\"unset\">Set your account above to draw the accounts.</p>" : marks.PaperChart(accounts, link.Family, page.Combined, link, page.FundCloses, page.Fund?.Fund) + MarkRenderer.StrategiesOnTheChart(accounts, Universes.Of(link.Universe).Name))
                + MarkRenderer.PickerCards(page.Pickers, link.Universe),
            title: "Every rule, the revision running now",
            stamp: Cards.Night(night),
            region: "paper-chart"));

        // Every rule's account as a statement that adds up, its open trades beneath, with every result showing.
        // see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(walked is { } size
                    ? Invariant($"Each rule trades its own copy of a ${size.Size:#,0} account. Each row is what it started with, plus its closed and open results.")
                    : "Each rule trades its own copy of your account. Each row is what it started with, plus its closed and open results.")
                + MarkRenderer.StatementSummary(page, link)
                + MarkRenderer.StatementOpen(page)
                + MarkRenderer.ClosedTradesAt(page, link.Universe)
                + MarkRenderer.StatementUntaken(page)
                + Invariant($"<details class=\"guide paper-guide\"><summary>How to read these accounts</summary><p class=\"guide-b\">{Escaped(RevisionsWhat + " " + PaperGuide)}</p></details>"),
            title: "Every rule's account",
            stamp: Cards.Night(night),
            region: "paper-statement"));
        region.Append(walked is null ? string.Empty : sized);

        return region.ToString();
    }

    // A rule's page: the rules as links; how the rule reached the revision running now, that revision, how it has done, the one a change
    // replaced beside it, and its variants; or the variant or the replaced revision the address names. An address naming any other
    // earlier revision draws the rule's page as it stands.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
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

        var pickedVariant = accounts.FirstOrDefault(account => account.Family == chosen.Family && account.Standing is PaperAccountView.Variant or PaperAccountView.Beside && account.Key == link.Pick);
        var drawnLink = link with { Rule = chosen.Family, Pick = pickedVariant?.Key };
        var name = chosen.Revision?.Name ?? "its starting settings";
        var family = MarkRenderer.FamilyName(chosen.Family);

        region.Append(MarkRenderer.RuleLinks(accounts, chosen.Family, link));

        if (pickedVariant is not null)
        {
            // A variant's page names the rule it belongs to and links back to it.
            region.Append(Invariant($"<p class=\"rule-back\"><a href=\"{Escaped((drawnLink with { Pick = null, Tab = null, Page = 1 }).Href)}\">Back to {Escaped(family)}, {Escaped(chosen.Revision?.Tag is { } tag ? Uncapitalised(tag) : "its starting settings")}</a></p>"));
            region.Append(Cards.Computed(
                family,
                MarkRenderer.CardSummary(pickedVariant.Replaced is { } was
                    ? MarkRenderer.BesideSaid(was)
                    : Invariant($"A copy of {(chosen.Revision?.Name ?? "the rule").ToLowerInvariant()} with one thing changed, traded on paper beside it and never as picks.")) + marks.VariantCard(page, chosen, pickedVariant, drawnLink),
                title: pickedVariant.Replaced is { } ran
                    ? family + ", " + Uncapitalised(ran.Name)
                    : family + ", variant: " + Uncapitalised(MarkRenderer.VariantName(pickedVariant)),
                stamp: Cards.Night(night),
                region: "paper-revision"));

            return region.ToString();
        }

        // The run that worked it over past years, named on the cards that draw it, so the sweep can tell an old one.
        // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
        var worked = page.Sums is { } run && run.Of(chosen.Family) is { HoldsPastYears: true } ? PastResult.Of(SameFigures.IndexOf(link.Universe), chosen.Family, run.RunId) : null;

        // The rule's history above its running revision, each revision drawn once.
        // see: A revision's reason is a committed line citing the decision, entry or approval it came from
        region.Append(Cards.Computed(
            family,
            MarkRenderer.HistoryCard(page, chosen),
            title: MarkRenderer.HistoryTitle(chosen),
            stamp: Cards.Night(night),
            region: "paper-history"));

        region.Append(Cards.Computed(
            family,
            Invariant($"<p class=\"card-summary\" data-summary>The plan {Escaped(name.ToLowerInvariant())} follows, its trades and how it has done. Every price on this card comes from the plan below.</p>") + marks.RevisionCard(page, chosen, drawnLink),
            title: family + ", " + name.ToLowerInvariant(),
            stamp: Cards.Night(night),
            region: "paper-revision"));

        region.Append(Cards.Computed(
            family,
            MarkRenderer.CardSummary("Two records, never added together: its trades since it started running, and the monthly test that judges it over past years.") + marks.HowItHasDone(page, chosen, drawnLink),
            title: "How " + name.ToLowerInvariant() + " has done",
            stamp: Cards.Night(night),
            region: "paper-scorecard"));

        // The revision a change replaced, beside the one running now; in the hours before that one's first night, that it goes on.
        // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
        if (accounts.FirstOrDefault(account => account.Family == chosen.Family && account.Replaced is not null) is { Replaced: { } replaced } beside)
        {
            region.Append(Cards.Computed(family, MarkRenderer.CardSummary(MarkRenderer.BesideSaid(replaced)) + marks.BesideCard(page, chosen, beside, drawnLink), title: MarkRenderer.BesideTitle(replaced), stamp: Cards.Night(night), region: MarkRenderer.BesideRegion));
        }
        else if (chosen.NewFrom is not null && RunningSettings.BesideOf(SameFigures.IndexOf(link.Universe), chosen.Family) is { } coming)
        {
            region.Append(Cards.Computed(family, MarkRenderer.CardSummary(MarkRenderer.BesideFrom(coming)), title: MarkRenderer.BesideTitle(coming), stamp: Cards.Night(night), region: MarkRenderer.BesideRegion));
        }

        // see: Each strategy runs on paper without the news check beside its account
        if (page.News is { } news && night is { } on)
        {
            region.Append(Cards.Computed(family, MarkRenderer.NewsCheckCard(news, chosen, on), title: MarkRenderer.NewsCheckTitle, stamp: Cards.Night(night), region: "paper-news"));
        }

        // The sums' three cards beside the record, none of them a check it has to pass.
        // see: Beta and the same-sector comparison stand beside the four checks and decide nothing
        region.Append(Cards.Computed(family, MarkRenderer.AccountCard(page, chosen), title: MarkRenderer.AccountTitle, stamp: Cards.Night(night), region: "paper-sums-account", past: worked));
        region.Append(Cards.Computed(family, MarkRenderer.YearsCard(page, chosen), title: MarkRenderer.YearsTitle, stamp: Cards.Night(night), region: "paper-sums-years", past: worked));
        region.Append(Cards.Computed(family, MarkRenderer.SourcesCard(page, chosen), title: MarkRenderer.SourcesTitle, stamp: Cards.Night(night), region: "paper-sums-sources", past: worked));

        region.Append(Cards.Computed(
            family,
            MarkRenderer.CardSummary(VariantsSaid(accounts, chosen, name)) + marks.VariantsOf(page, chosen, drawnLink),
            title: "Variants of " + name.ToLowerInvariant(),
            stamp: Cards.Night(night),
            region: "paper-variants"));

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
