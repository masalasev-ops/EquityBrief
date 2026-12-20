using EquityBrief.Core.Families;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// Paper trading's pages, each at an address of its own from 24.57: Orders, Accounts, Closed trades from 26.14, a rule, and Your
// trades. The page was
// one until then, and each address it answered opens the page that holds what it named: one naming a rule, what of it to draw,
// a tab or a page of one opens the rule's page; one naming the chart's span or the trades of every rule opens Accounts; the
// account's own address opens Accounts; and the bare address opens Orders, which stood at the top of it. The shell's script
// and the map the sweep and the read-only copy read both move an address by the lists here.
// see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
public sealed partial class SinglePageApp
{
    public const string PaperMenu = "Paper trading";

    public const string PaperOrdersRoute = "#/paper/orders";

    public const string PaperAccountsRoute = "#/paper/accounts";

    // A rule's page, its family after it; a variant of it or an earlier revision after that.
    public const string PaperRuleRoute = "#/paper/rule/";

    public const string PaperMineRoute = "#/paper/mine";

    public const string PaperOrdersEntry = "Orders";

    public const string PaperAccountsEntry = "Accounts";

    public const string PaperRuleEntry = "Rules";

    public const string PaperMineEntry = "Your trades";

    // The account form's own entry, which opens Accounts at its card.
    public const string PaperSizeEntry = "Account size and risk";

    public const string PaperSizeAt = "account-size";

    public const string PaperSizeRoute = PaperAccountsRoute + "?" + OpensAtKey + "=" + PaperSizeAt;

    // The server route of the pages, a page's part, a rule and what of it is drawn each in its place.
    public const string PaperServerPattern = "/screens/paper/{part?}/{ruled?}/{shown?}";

    // The parts the server draws the pages by, as each address names its own.
    public const string OrdersPart = "orders";

    public const string AccountsPartName = "accounts";

    public const string RulePartName = "rule";

    public const string MinePartName = "mine";

    public static IReadOnlyList<string> PaperParts { get; } = [OrdersPart, AccountsPartName, ClosedPartName, RulePartName, MinePartName];

    // The page's name at its top: its entry's words, and on a rule's page its rule's name after them.
    static string PaperHeading(string? part, PaperPageView page, string rule) => part switch
    {
        OrdersPart => PaperOrdersEntry,
        AccountsPartName => PaperAccountsEntry,
        ClosedPartName => PaperClosedEntry,
        RulePartName => PaperRuleEntry + " · " + MarkRenderer.FamilyName(page.Accounts.Where(account => account.Head).OrderBy(account => SetupFamilies.OrderOf(account.Family)).Select(account => account.Family) is var families && families.Contains(rule) ? rule : families.FirstOrDefault() ?? rule),
        MinePartName => PaperMineEntry,
        _ => PaperMenu,
    };

    // The keys an address of the one page named a rule's part by, and those it named every rule's accounts by.
    public static IReadOnlyList<string> OldRuleKeys { get; } =
        [PaperLink.RuleKey, PaperLink.PickKey, PaperLink.TabKey, PaperLink.PageKey, PaperLink.UnfoldKey, PaperLink.VariantTabKey, PaperLink.VariantPageKey, PaperLink.VariantsKey];

    public static IReadOnlyList<string> OldAccountKeys { get; } = [PaperLink.FamilyKey, PaperLink.SpanKey];

    // The keys an address of Accounts named its lists of closed trades by, which Closed trades holds.
    // see: Closed trades is a page of its own whose tabs and pages turn with no server and whose sums are the statement's own rows
    public static IReadOnlyList<string> OldClosedKeys { get; } = [PaperLink.ShowKey, PaperLink.BoughtKey];

    // The rule a page opens on where an address names none.
    public static string FirstRule => SetupFamilies.Order[0];

    // An address of the one page as the page that holds it now, its path and its query, and any other as it stands.
    // Past picks' address and each of its filters and trade logs opens Accounts on the index it named, whose closed
    // trades and monthly-test column hold what it drew.
    // see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
    public static (string Path, string Query) PaperMoved(string path, string query)
    {
        if (path is not (PaperRoute or AccountRoute or PicksRoute or PaperAccountsRoute))
        {
            return (path, query);
        }

        var pairs = query.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair => pair.Split('=', 2)).Select(pair => (Key: pair[0], Value: pair.Length > 1 ? pair[1] : string.Empty)).ToList();

        if (path == PicksRoute)
        {
            return (PaperAccountsRoute, string.Join("&", pairs.Where(pair => pair.Key == Universes.Query).Select(pair => pair.Key + "=" + pair.Value)));
        }

        // One naming a list of trades opens Closed trades at the strategy it named.
        if ((path == PaperAccountsRoute || !pairs.Any(pair => OldRuleKeys.Contains(pair.Key))) && pairs.Any(pair => OldClosedKeys.Contains(pair.Key)))
        {
            return (PaperClosedRoute, string.Join("&", pairs.Where(pair => pair.Key is Universes.Query or PaperLink.ShowKey && pair.Value.Length > 0).Select(pair => pair.Key + "=" + pair.Value)));
        }

        if (path == PaperAccountsRoute)
        {
            return (path, query);
        }

        string? Take(string key)
        {
            var held = pairs.FindIndex(pair => pair.Key == key);

            if (held < 0)
            {
                return null;
            }

            var value = pairs[held].Value;

            pairs.RemoveAt(held);

            return value.Length == 0 ? null : value;
        }

        string Kept() => string.Join("&", pairs.Select(pair => pair.Key + "=" + pair.Value));

        if (path == AccountRoute)
        {
            return (PaperAccountsRoute, Kept());
        }

        if (pairs.Any(pair => OldRuleKeys.Contains(pair.Key)))
        {
            // What of the rule was drawn, or the variant unfolded beneath it, is the last part of its address, the variant's own
            // tab and page the page's.
            var rule = Take(PaperLink.RuleKey) ?? Take(PaperLink.VariantsKey) ?? FirstRule;
            var unfolded = Take(PaperLink.UnfoldKey);
            var (variantTab, variantPage) = (Take(PaperLink.VariantTabKey), Take(PaperLink.VariantPageKey));
            var drawn = Take(PaperLink.PickKey) ?? unfolded;

            Take(PaperLink.VariantsKey);

            if (unfolded is not null && drawn == unfolded)
            {
                Take(PaperLink.TabKey);
                Take(PaperLink.PageKey);

                if (variantTab is not null)
                {
                    pairs.Add((PaperLink.TabKey, variantTab));
                }

                if (variantPage is not null)
                {
                    pairs.Add((PaperLink.PageKey, variantPage));
                }
            }

            return (PaperRuleRoute + rule + (drawn is null ? string.Empty : "/" + drawn), Kept());
        }

        return (pairs.Any(pair => OldAccountKeys.Contains(pair.Key)) ? PaperAccountsRoute : PaperOrdersRoute, Kept());
    }

    // The server route each of the pages is asked for at.
    static string? PaperServerRoute(string path, string asked)
    {
        if (path.StartsWith(PaperRuleRoute, StringComparison.Ordinal))
        {
            var parts = path[PaperRuleRoute.Length..].Split('/', 2);
            var rule = parts[0].Length == 0 ? FirstRule : Uri.UnescapeDataString(parts[0]);

            return "/screens/paper/rule/" + Uri.EscapeDataString(rule) + (parts.Length > 1 && parts[1].Length > 0 ? "/" + Uri.EscapeDataString(Uri.UnescapeDataString(parts[1])) : string.Empty) + asked;
        }

        if (path.StartsWith(ReplayRoute, StringComparison.Ordinal))
        {
            return ReplayScreen + (asked.Length > 0 ? asked + "&" : "?") + TradeKey + "=" + Uri.EscapeDataString(Uri.UnescapeDataString(path[ReplayRoute.Length..]));
        }

        return path switch
        {
            PaperOrdersRoute => "/screens/paper/orders" + asked,
            PaperAccountsRoute => "/screens/paper/accounts" + asked,
            PaperClosedRoute => "/screens/paper/closed" + asked,
            PaperMineRoute => "/screens/paper/mine" + asked,
            _ => null,
        };
    }
}
