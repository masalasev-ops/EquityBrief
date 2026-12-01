using System.Globalization;
using System.Text;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// Paper trading, section 15.21: what the page is and the account's line with the form behind its press, a tile a family's
// live or provisional account beside the index's fund with the chart beneath, what the system bought, what the variants
// did differently, a rule's scorecard and your own trades, each part's choice kept in the link. An account's trades are its
// trade log on Past picks.
// see: A rule's scorecard draws its test years and its record since it went live as two halves, and never adds them together
// see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
public sealed partial class SinglePageApp
{
    // How paper trading is read, opened from its fold.
    public const string PaperGuide =
        "Each rule buys its picks on paper in its own copy of an account of your size. A rule's revision is a run of its settings and code that left them unchanged: the revision running now buys the picks you see on Home and Tonight, each variant is the running revision with one setting changed and buys its own picks, and Your own trades holds the trades you took from the cards. Each trade is bought at the open of the session after the night that picked it, sized off the account's value at its buy by the card's own sizing, risking the risk setting and holding at most a tenth of the account; a pick the free cash cannot buy is skipped and counted, and each trade pays its round trip, half at its buy and half at its sale. The tiles draw each running revision's return since it started running beside the index's fund over the same days, and the chart draws each account's return session by session; a key's press hides or shows its line. A revision's account counts only its own trades, and the trades of earlier revisions stay under their own revision, left out of every figure of the running one. How it has done puts two records beside each other and never adds them together: its trades since it started running, which are not evidence until they reach the count a verdict needs, and the test on earlier years that chose it.";

    // From 22.17 how the read-only copy's paper trading is read, and what it is, which name no variant and no version.
    public const string PlainPaperGuide =
        "Each account takes one family's live rule's trades, the page's own list. Each trade is bought at the open of the session after the night that listed it and sized off the account's value at its buy, one the free cash cannot buy is skipped and counted, and each pays its round trip, half at its buy and half at its sale. The tiles draw each family's account's return since its record began beside the index's fund over the same days, and the chart draws each account's return session by session; a key's press hides or shows its line.";

    public const string PlainPaperWhat = "Every stock a rule lists is bought on paper at the open of the session after the night that listed it, in a copy of the account each rule keeps, so you can see what each rule bought and how each trade stands.";

    // The one sentence saying what the page is.
    public const string PaperWhat = "Every stock a rule lists is bought on paper at the open of the session after the night that listed it, in a copy of your account each rule keeps, so you can see what each rule bought, how each trade stands, what its variants did differently and how the rule scores.";

    public string PaperRegion(
        MarkRenderer marks,
        UniverseChoice reading,
        DateOnly? night,
        PaperPageView page,
        PaperLink link,
        string variants,
        string rule,
        (decimal Size, decimal Risk, decimal Cap)? settings,
        decimal proposedCap,
        string selector = "",
        (decimal Size, decimal Risk, decimal Cap)? example = null)
    {
        var region = new StringBuilder();
        var accounts = page.Accounts;
        var drawn = night is { } day ? day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "none";
        var heading = "Paper trading: " + reading.Titled;
        var walked = settings ?? example;

        region.Append(Invariant($"<section class=\"paper\" data-universe=\"{reading.Word}\" data-night=\"{drawn}\" data-accounts=\"{accounts.Count}\" data-family=\"{Escaped(link.Family ?? "none")}\" data-walked=\"{(walked is null ? "false" : "true")}\" data-example=\"{(settings is null && example is not null ? "true" : "false")}\" data-bought=\"{(link.Closed ? "closed" : "open")}\" data-show=\"{Escaped(link.Show ?? "none")}\" data-variants=\"{Escaped(variants)}\" data-rule=\"{Escaped(rule)}\">"));
        region.Append(Cards.Masthead(
            heading,
            $"<span class=\"m-screen\">{Escaped(heading)}</span>",
            night is null ? "No night is stored yet" : Invariant($"Every rule's paper account on the {Escaped(reading.Name)}, as of the close of {drawn}")));
        region.Append(selector);

        // Until the operator saves an account, every account is walked on the example and the page says so at its top.
        if (settings is null && example is { } shown)
        {
            region.Append(Invariant($"<p class=\"notice paper-example\" data-example=\"true\"><b>Example account</b>: {shown.Size:#,0} dollars, {shown.Risk:0.##} per cent of it risked a trade. Change the account to save your own, and every account is walked on yours.</p>"));
        }

        // The account's line, the settings each rule's copy is walked on, a position at most a tenth of it whatever a pick's
        // card is capped at, the form behind its press.
        // see: Each rule's paper account sizes a position by its risk and caps it at a tenth of the account, whatever a pick's card is capped at
        var line = walked is { } used
            ? Invariant($"<p class=\"paper-line\" data-size=\"{(settings is null ? "example" : "kept")}\" data-cap=\"{EquityBrief.Core.Cards.PaperAccount.AccountCap.ToString(CultureInfo.InvariantCulture)}\"><span>Account <b>${used.Size:#,0}</b></span><span>Risk a trade <b>{used.Risk:0.##}%</b></span><span>Most in one stock <b>{EquityBrief.Core.Cards.PaperAccount.AccountCap * 100:0.##}%</b></span><span>Each rule trades its own copy of this account; a pick's card is capped at {used.Cap * 100:0.##}%.</span></p>")
            : "<p class=\"paper-line degraded\">No account is kept: set the three to walk the accounts.</p>";

        // The read-only copy draws each family's live or provisional account alone, with its earlier trades in their fold: no
        // variant, no version named, no setting and no trade of the operator's.
        // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
        var plain = marks.Copying;

        // The page by revisions; the read-only copy keeps its own plain parts.
        // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
        if (!plain)
        {
            region.Append(OrderChangesCard(page.OrderChanges, night));
            region.Append(RevisionsLayout(marks, night, page, link, settings, proposedCap, example, line));
            region.Append("</section>");

            return ReaderText.Page(region.ToString());
        }

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.PaperAccountSummary(settings, example) + Invariant($"<p class=\"paper-what\">{Escaped(plain ? PlainPaperWhat : PaperWhat)}</p>") + line
                + Invariant($"<details class=\"paper-change\"{(walked is null ? " open" : string.Empty)}><summary>Change the account</summary>{AccountForm(settings?.Size, settings?.Risk, settings?.Cap, proposedCap)}</details>"),
            title: "Each rule's trades, in your money",
            region: "account"));

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(MarkRenderer.PaperChartSaid(accounts, page.Fund, walked is not null)) + Guide(plain ? PlainPaperGuide : PaperGuide) + marks.PaperTiles(accounts, page.Fund, page.Combined, walked?.Size) + (plain ? string.Empty : MarkRenderer.PaperFamilies(accounts, link))
                + (walked is null ? "<p class=\"degraded\" data-paper-chart=\"unset\">Set your account above to draw the accounts.</p>" : marks.PaperChart(accounts, plain ? null : link.Family, page.Combined, plain ? null : link, page.FundCloses, page.Fund?.Fund)),
            title: "Each rule since its record began",
            lede: "Each family's live or provisional rule, its return on your size beside the index's fund over the same days, and beneath, each account's return in per cent of its size, session by session.",
            stamp: Cards.Night(night),
            region: "paper-chart"));

        // From 21.11 every live rule's trades in one account of your size, from the 21.11 correction of 2026-11-07 each live
        // rule's own account given an equal share of it.
        // see: The averaged account gives each live rule's own account an equal share, from the day every one of them counts
        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(MarkRenderer.PaperCombinedSaid(page.Combined, walked is not null)) + (walked is null ? "<p class=\"degraded\" data-combined=\"unset\">Set your account above to walk the averaged account.</p>" : marks.PaperCombined(page.Combined)),
            title: EquityBrief.Web.Marks.PaperCombinedView.Name,
            lede: "Each live setup's own account given an equal share of one account of your size, from the day every one of them counts: what following every rule at once would have done.",
            stamp: Cards.Night(night),
            region: "paper-combined"));

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(MarkRenderer.PaperBoughtSaid(page)) + marks.PaperBought(page, link),
            title: "What the system bought",
            lede: "The live and provisional rules' trades, newest first, each bought at the open after the night that listed it and sized from that night's close and stop.",
            stamp: Cards.Night(night),
            region: "paper-bought"));

        if (plain)
        {
            region.Append(Cards.Computed(
                "Paper trading",
                marks.PlainScorecard(page),
                title: "Rule scorecard",
                lede: "Each family's live rule: the trades it has finished since it went live and its account's return so far.",
                stamp: Cards.Night(night),
                region: "paper-scorecard"));
            region.Append("</section>");

            return ReaderText.Page(region.ToString());
        }

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(MarkRenderer.PaperVariantsSaid(page, variants)) + marks.PaperVariants(page, link, variants),
            title: "What the variants did differently",
            lede: "Each variant is its rule with a setting changed, trading in the background and never on Tonight: what it changes, the trades it shared with its rule and those it took alone.",
            stamp: Cards.Night(night),
            region: "paper-variants"));

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(MarkRenderer.PaperScorecardSaid(page, rule)) + marks.PaperScorecard(page, link, rule),
            title: "Rule scorecard",
            lede: "On history: over the test years, did the rule beat the same plan bought on every stock in the index that night, and is the gap bigger than luck would give a rule picking at random? Since it went live: how its own trades have done, counted toward the count a verdict needs. The two are never added together.",
            stamp: Cards.Night(night),
            region: "paper-scorecard"));

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(MarkRenderer.PaperYoursSaid(accounts.FirstOrDefault(account => account.Standing == PaperAccountView.You))) + marks.PaperYours(accounts.FirstOrDefault(account => account.Standing == PaperAccountView.You), reading.Word),
            title: "Your own trades",
            lede: "The trades you took from a pick's card on this index, as an account of your size, apart from the system's.",
            stamp: Cards.Night(night),
            region: "paper-yours"));
        region.Append("</section>");

        // see: Paper trading, the Loop page and the Ledger draw every stored word through one table of phrases into the reader's words
        return ReaderText.Page(region.ToString());
    }

    // From the operator's order of 2026-11-28 the night's order changes on the three indices at the top of the page, each list
    // under its heading and "None tonight" under one holding none, and the 4:30 pm check's differences where it ran; where the
    // night wrote none, the section says so and draws no list.
    // see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message
    public static string OrderChangesCard(EquityBrief.Core.Paper.OrderSummary? summary, DateOnly? night)
    {
        var body = new StringBuilder();

        if (summary is null)
        {
            body.Append(Invariant($"<p class=\"oc-none\" data-order-changes=\"none\">No order changes are written for {(night is { } day ? day.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : "this night")} yet. They are written after the AI stock picker's picks, at the end of each night.</p>"));
        }
        else
        {
            // Each account in a section of its own under its heading, the rules first.
            // see: The order changes and Reached today draw each account in a section of its own, the rules first
            foreach (var (account, lists) in EquityBrief.Core.Paper.OrderChanges.Sections(summary))
            {
                body.Append(Invariant($"<div class=\"oc-account\" data-account=\"{Escaped(account)}\"><h3 class=\"oc-acct\">{Escaped(account)}</h3>"));

                foreach (var (heading, lines) in lists)
                {
                    body.Append(Invariant($"<div class=\"oc-list\"><p class=\"oc-h\">{Escaped(heading)}</p><ul>"));

                    foreach (var line in lines)
                    {
                        body.Append(Invariant($"<li{(line == EquityBrief.Core.Paper.OrderChanges.NoneTonight ? " class=\"oc-empty\"" : string.Empty)}>{Escaped(line)}</li>"));
                    }

                    body.Append("</ul></div>");
                }

                body.Append("</div>");
            }
        }

        return Invariant($"<section class=\"card oc-card\" id=\"order-changes\" data-card=\"order-changes\" data-changes=\"{summary?.Changes.Count.ToString(CultureInfo.InvariantCulture) ?? "none"}\"><div class=\"card-h\"><div><h2>Order changes</h2></div></div><div class=\"card-b\">{MarkRenderer.CardSummary(OrderChangesSaid(summary))}<p class=\"tn-sub\">What to do with your orders tonight, for every rule, book and the AI stock picker on the three indices, every price read from the paper accounts.</p>{body}</div></section>");
    }

    // The card's sentence: how many orders to place, fills, sales and orders ended tonight, and how many could fill tomorrow.
    public static string OrderChangesSaid(EquityBrief.Core.Paper.OrderSummary? summary)
    {
        if (summary is null)
        {
            return "Tonight's order changes are not written yet.";
        }

        // Each order counted once, by its account and its stock, however many lines name it.
        int Count(string list) => summary.Of(list).Select(change => (change.Index, change.Who, change.Ticker)).Distinct().Count();

        return Invariant($"Tonight: {Count(EquityBrief.Core.Paper.OrderChanges.NewOrders)} new {(Count(EquityBrief.Core.Paper.OrderChanges.NewOrders) == 1 ? "order" : "orders")} to place, {Count(EquityBrief.Core.Paper.OrderChanges.Filled)} filled, {Count(EquityBrief.Core.Paper.OrderChanges.Sold)} sold, {Count(EquityBrief.Core.Paper.OrderChanges.Ended)} to remove and {Count(EquityBrief.Core.Paper.OrderChanges.CouldFill)} that could fill tomorrow.");
    }

    // The trade log's selector on Past picks: the page's own lists first, the live and provisional rules' trades, then
    // each family's live or provisional account and its variants in the one family order, then You, the choice kept in
    // the link; the lists are the key's absence.
    public static string AccountSelector(IReadOnlyList<PaperAccountView> accounts, string? chosen)
    {
        var html = new StringBuilder();

        html.Append(Invariant($"<label class=\"account-pick\" data-account=\"{Escaped(chosen ?? "lists")}\"><span class=\"universe-lbl\">Account</span> <select data-merge-key=\"account\" aria-label=\"The account whose trades are drawn\">"));
        html.Append(Invariant($"<option value=\"\"{(chosen is null ? " selected" : string.Empty)}>Live and provisional lists</option>"));

        foreach (var account in accounts.Where(one => one.Standing != PaperAccountView.You).OrderBy(one => EquityBrief.Core.Families.SetupFamilies.OrderOf(one.Family)).ThenBy(one => one.Head ? 0 : 1).Concat(accounts.Where(one => one.Standing == PaperAccountView.You)))
        {
            html.Append(Invariant($"<option value=\"{Escaped(account.Key)}\" title=\"{Escaped(account.Words)}\"{(account.Key == chosen ? " selected" : string.Empty)}>{Escaped(account.Standing == PaperAccountView.You ? "You" : FamilyLabel(account.Family) + " · " + account.Name)}</option>"));
        }

        html.Append("</select></label>");

        return html.ToString();
    }

    // Beside the lists' trades: each family's live or provisional rule's test years verdict and its record's label,
    // apart, and the line about entries.
    // Each rule's running revision by its tag, the monthly test that judges it, and its trades since it started running.
    public static string ListsVerdicts(IReadOnlyList<PaperAccountView> accounts) =>
        "<div class=\"paper-heads\" data-as-worded><p><b>Each rule's running revision: the monthly test that judges it, and its trades since it started running.</b></p><ul>"
        + string.Concat(accounts.Where(one => one.Head).OrderBy(one => EquityBrief.Core.Families.SetupFamilies.OrderOf(one.Family)).Select(account =>
            Invariant($"<li data-family=\"{Escaped(account.Family)}\" data-verdict=\"{Escaped(account.Verdict)}\"><span class=\"fam-tag\" data-family=\"{Escaped(account.Family)}\"><span class=\"fam-swatch\" data-family=\"{Escaped(account.Family)}\"></span>{Escaped(FamilyLabel(account.Family))}</span> {Escaped(account.Revision?.Tag ?? "Its starting settings, not yet registered")}. Its monthly test: {Escaped(account.Verdict)}{(account.Years.Count > 0 ? "; " + Escaped(EquityBrief.Core.Loop.RuleVerdict.Chosen) : string.Empty)}. Since it started running: {account.Trades} {(account.Trades == 1 ? "trade" : "trades")}{(account.TooFew is { } few ? Invariant($", <span class=\"too-few\">{Escaped(few)}</span>") : string.Empty)}.</li>")))
        + Invariant($"</ul><p class=\"paper-entry\">{Escaped(MarkRenderer.EntryPriceLine)}</p></div>");

    public string AccountLogRegion(MarkRenderer marks, UniverseChoice reading, DateOnly? night, IReadOnlyList<PaperAccountView> accounts, PaperAccountView account, IReadOnlyList<PaperTradeView> trades, IReadOnlyList<PaperTradeView>? earlier = null, string? chosen = null)
    {
        var region = new StringBuilder();
        var heading = "Past picks: " + reading.Titled;

        // The log names the revision or the variant whose trades it draws.
        var earlierRevision = chosen is { } asked && asked.Contains('#', StringComparison.Ordinal)
            ? account.Revisions.FirstOrDefault(revision => MarkRenderer.EarlierKey(account.Key, revision.Number) == asked)
            : null;
        var whose = account.Standing == PaperAccountView.You ? "Your trades"
            : account.Standing == PaperAccountView.Variant ? FamilyLabel(account.Family) + ", variant: " + MarkRenderer.VariantName(account)
            : FamilyLabel(account.Family) + ", " + (earlierRevision?.Tag ?? account.Revision?.Tag ?? "its starting settings, not yet registered");

        region.Append(Invariant($"<section class=\"picks\" data-universe=\"{reading.Word}\" data-account=\"{Escaped(account.Key)}\" data-trades=\"{trades.Count}\">"));
        region.Append(Cards.Masthead(heading, $"<span class=\"m-screen\">{Escaped(heading)}</span>", Escaped(account.Standing == PaperAccountView.You ? "Your trades on the " + reading.Name : "The trades of " + whose)));
        region.Append(PicksControls(accounts, chosen ?? account.Key));
        region.Append(Cards.Computed(
            "Trade log",
            marks.PaperLog(account, trades, earlier ?? []),
            title: Escaped(whose),
            lede: Escaped(account.Words),
            stamp: Cards.Night(night),
            region: "paper-log"));
        region.Append("</section>");

        return region.ToString();
    }

    // The fold on a screen opening how it is read, in words wherever it stands.
    public const string GuideWords = "How to read this page";

    static string Guide(string guide) =>
        $"<details class=\"guide\"><summary>{GuideWords}</summary><p class=\"guide-b\">{Escaped(guide)}</p></details>";

    static string FamilyLabel(string family) =>
        family == EquityBrief.Core.Families.HeavyweightRule.Name
            ? EquityBrief.Core.Families.SetupFamilies.SectorHeavyweights.Heading
            : family == EquityBrief.Core.Families.QualityRule.Name
                ? EquityBrief.Core.Families.QualityRule.Label
                : family == EquityBrief.Core.Families.ImprovingRule.Name
                    ? EquityBrief.Core.Families.ImprovingRule.Label
                    : EquityBrief.Core.Families.SetupFamilies.Named(family)?.Label ?? family;
}
