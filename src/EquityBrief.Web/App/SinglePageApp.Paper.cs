using System.Globalization;
using System.Text;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// Paper trading, section 15.21: what the page is and the account's line with the form behind its press, a tile a family's
// live or provisional account beside the index's fund with the chart beneath, what the system bought, what the variants
// did differently, a rule's scorecard and your own trades, each part's choice kept in the link.
// see: A rule's scorecard draws its test years and its record since it went live as two halves, and never adds them together
// see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
public sealed partial class SinglePageApp
{
    // How paper trading is read, opened from its fold.
    public const string PaperGuide =
        "Each rule buys its picks on paper in its own copy of an account of your size. A rule's revision is a run of its settings and code that left them unchanged: the revision running now buys the picks you see on Home and Plans, each variant is the running revision with one setting changed and buys its own picks, and Your own trades holds the trades you took from the cards. Each trade is bought after the night that picked it at its order's price, in its range from that night's close, or at the open where it opens under them, sized off its own account's value at its buy, by its risk or in equal amounts as its rule's page says, and never more than a tenth of that account in one stock; a pick the free cash cannot buy is skipped and counted, and each trade pays its round trip, half at its buy and half at its sale. The statement draws each running revision's account from what it started with to what it holds now, its return since it started running beside the index's fund over the same days, and every row adds up; the chart draws each account's return session by session, and a key's press hides or shows its line. An account counts only the trades its running revision bought. How it has done puts two records beside each other and never adds them together: its trades since it started running, which are not evidence until they reach the count a verdict needs, and the test on earlier years that chose it.";

    // From 22.17 how the read-only copy's paper trading is read, and what it is, which name no variant and no version.
    public const string PlainPaperGuide =
        "Each account takes one family's live rule's trades, the page's own list. Each trade is bought after the night that listed it at its order's price, in its range from that night's close, or at the open where it opens under them, and sized off the account's value at its buy, one the free cash cannot buy is skipped and counted, and each pays its round trip, half at its buy and half at its sale. The tiles draw each family's account's return since its record began beside the index's fund over the same days, and the chart draws each account's return session by session; a key's press hides or shows its line.";

    public const string PlainPaperWhat = "Every stock a rule lists is bought on paper after the night that listed it, at the price its order sets, in a copy of the account each rule keeps, so you can see what each rule bought and how each trade stands.";

    // The one sentence saying what the page is.
    public const string PaperWhat = "Every stock a rule lists is bought on paper after the night that listed it, at the price its order sets, in a copy of your account each rule keeps, so you can see what each rule bought, how each trade stands, what its variants did differently and how the rule scores.";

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
        (decimal Size, decimal Risk, decimal Cap)? example = null,
        string? part = null)
    {
        var region = new StringBuilder();
        var accounts = page.Accounts;
        var drawn = night is { } day ? day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "none";
        var drawnPart = marks.Copying && part is not (AccountsPartName or ClosedPartName) ? null : part;
        var heading = PaperHeading(drawnPart, page, rule) + ": " + reading.Titled;
        var walked = settings ?? example;

        region.Append(Invariant($"<section class=\"paper\" data-universe=\"{reading.Word}\" data-night=\"{drawn}\" data-accounts=\"{accounts.Count}\" data-family=\"{Escaped(link.Family ?? "none")}\" data-walked=\"{(walked is null ? "false" : "true")}\" data-example=\"{(settings is null && example is not null ? "true" : "false")}\" data-bought=\"{(link.Closed ? "closed" : "open")}\" data-show=\"{Escaped(link.Show ?? "none")}\" data-variants=\"{Escaped(variants)}\" data-rule=\"{Escaped(rule)}\">"));
        region.Append(Cards.Masthead(
            heading,
            $"<span class=\"m-screen\">{Escaped(heading)}</span>",
            night is null ? "No night is stored yet" : Escaped(drawnPart switch
            {
                OrdersPart => Invariant($"What to place at your broker before the open and what changed, from the night of {drawn}"),
                AccountsPartName => Invariant($"Each rule trades its own copy of your account: how each stands and every trade open now, as of the close of {drawn}"),
                ClosedPartName => Invariant($"Every trade the rules have bought and sold on paper, with what it made or lost and why it sold, as of the close of {drawn}"),
                MinePartName => Invariant($"The trades you recorded with \"I bought this\", apart from the system's, as of the close of {drawn}"),
                RulePartName => Invariant($"The rule's plan, its trades and how it has done, as of the close of {drawn}"),
                _ => Invariant($"Every rule's paper account on the {reading.Name}, as of the close of {drawn}"),
            })));
        region.Append(selector);

        // Which strategies run other settings from the next night on, on every page but the operator's own trades, none of which is
        // left out.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        region.Append(night is { } on && part != MinePartName ? MarkRenderer.NewSettingsLine(reading.Code, on) : string.Empty);

        // Until the operator saves an account, every account is walked on the example and the page says so at its top.
        if (settings is null && example is { } shown)
        {
            region.Append(Invariant($"<p class=\"notice paper-example\" data-example=\"true\"><b>Example account</b>: each rule's account started with {shown.Size:#,0} dollars. Change the account to save your own, and every account is walked on yours.</p>"));
        }

        // The account's line: the size each rule's copy starts with, how each strategy sizes a trade, and the operator's own limit, which
        // their own trades alone are held to.
        // see: Each rule's paper account sizes a position by its risk and caps it at a tenth of the account, whatever a pick's card is capped at
        // see: Every page gives an order the shares its strategy's own account buys
        var line = walked is { } used
            ? Invariant($"<p class=\"paper-line\" data-size=\"{(settings is null ? "example" : "kept")}\" data-cap=\"{EquityBrief.Core.Cards.PaperAccount.AccountCap.ToString(CultureInfo.InvariantCulture)}\"><span>Account <b>${used.Size:#,0}</b></span><span>Each rule trades its own copy of this account.</span><span data-sizes>{Escaped(EquityBrief.Core.Paper.HowItSizes.OfAll(accounts.Where(account => account.Head).Select(account => account.Family), used.Risk))}</span><span>Your own trades can take up to {used.Cap * 100:0.##}% in one stock, your own limit.</span></p>")
            : "<p class=\"paper-line degraded\">No account is kept: set the three to walk the accounts.</p>";

        // The read-only copy draws each family's live or provisional account alone, with its earlier trades in their fold: no
        // variant, no version named, no setting and no trade of the operator's.
        // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
        var plain = marks.Copying;

        // The page by revisions; the read-only copy keeps its own plain parts.
        // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
        // Each of the pages its own part, and the route that names none of them every one after another, which the pages' proofs
        // read in one.
        // see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
        if (!plain)
        {
            region.Append(part is null or OrdersPart ? OrderChangesCard(page.OrderChanges, night, reading.Code, page.Statuses, page.Morning, page.WaitingCash) : string.Empty);
            region.Append(part is null or AccountsPartName ? AccountsPart(marks, night, page, link with { Rule = null, Pick = null, Tab = null, Page = 1 }, settings, proposedCap, example, line) : string.Empty);
            region.Append(part is null or ClosedPartName ? ClosedPart(marks, night, page, link, walked is not null) : string.Empty);
            region.Append(part is null or RulePartName ? RulePart(marks, night, page, link with { Rule = rule }) : string.Empty);
            region.Append(part is null or MinePartName ? MinePart(marks, night, page, link) : string.Empty);
            region.Append("</section>");

            return ReaderText.Page(region.ToString());
        }

        if (part == ClosedPartName)
        {
            region.Append(ClosedPart(marks, night, page, link, walked is not null));
            region.Append("</section>");

            return ReaderText.Page(region.ToString());
        }

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.PaperAccountSaid(settings, example) + Invariant($"<p class=\"paper-what\">{Escaped(plain ? PlainPaperWhat : PaperWhat)}</p>") + line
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

        // Every rule's open trades, and the line to Closed trades, where the closed ones stand.
        // see: Closed trades is a page of its own whose tabs and pages turn with no server and whose sums are the statement's own rows
        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary(MarkRenderer.PaperBoughtSaid(page), counts: true) + marks.PaperOpenNow(page) + MarkRenderer.ClosedTradesAt(page, link.Universe),
            title: "What the system bought",
            lede: "The live and provisional rules' open trades, newest first, each bought after the night that listed it at the price its order sets and sized from that night's close and stop.",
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
            lede: "Each variant is its rule with a setting changed, trading in the background and never on Home or Plans: what it changes, the trades it shared with its rule and those it took alone.",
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

    // The fold on a screen opening how it is read, in words wherever it stands.
    public const string GuideWords = "How to read this page";

    static string Guide(string guide) =>
        $"<details class=\"guide\"><summary>{GuideWords}</summary><p class=\"guide-b\">{Escaped(guide)}</p></details>";
}
