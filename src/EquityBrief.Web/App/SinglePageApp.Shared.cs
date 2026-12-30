using System.Globalization;
using System.Text;

using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// The shared account's page and its card on Accounts: one lot of cash taking the orders of all six strategies on an index, beside their
// own accounts and in none of their totals.
// see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
public sealed partial class SinglePageApp
{
    public const string SharedEntry = "Shared account";

    public const string SharedRoute = "#/paper/shared";

    public const string SharedScreen = "/screens/paper/shared";

    // Which page of each of its lists an address names.
    public const string SharedCashKey = "cash";

    public const string SharedHeldKey = "held";

    public const string SharedWaitingKey = "waiting";

    public const string SharedSoldKey = "sold";

    // The page of each list drawn.
    public sealed record SharedPages(int Cash = 1, int Held = 1, int Waiting = 1, int Sold = 1);

    // The page's address on an index with one of its lists turned to a page, the others where they stand.
    static string SharedAddress(UniverseChoice chosen, SharedPages pages)
    {
        var address = new StringBuilder(SharedRoute + "?" + Universes.Query + "=" + chosen.Word);

        foreach (var (key, page) in new[] { (SharedCashKey, pages.Cash), (SharedHeldKey, pages.Held), (SharedWaitingKey, pages.Waiting), (SharedSoldKey, pages.Sold) })
        {
            address.Append(page > 1 ? Invariant($"&{key}={page}") : string.Empty);
        }

        return address.ToString();
    }

    // The page. An index that runs no shared account says why, and one whose account has not opened yet says when it does.
    public string SharedRegion(MarkRenderer marks, SharedPaper? shared, DateOnly? night, UniverseChoice chosen, decimal started, SharedPages pages, string selector = "")
    {
        var html = new StringBuilder();
        var heading = PaperMenu + ", " + SharedEntry + ": " + chosen.Titled;
        var stamp = Cards.Night(night);

        html.Append(Invariant($"<section class=\"shared-account\" data-index=\"{Escaped(chosen.Code)}\" data-shared=\"{(shared is not null ? "open" : SharedPaper.RunsOn(chosen.Code) ? "not-yet" : "none")}\"{(shared is null ? string.Empty : MarkRenderer.SharedSays(shared))}>"));
        html.Append(Cards.Masthead(heading, $"<span class=\"m-screen\">{Escaped(heading)}</span>", night is { } on ? "One lot of cash for the orders of all six strategies, as of the close of " + on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "No night is stored yet"));
        html.Append(selector);
        html.Append(Invariant($"<div class=\"ap-title\"><div><div class=\"lbl\">{PaperMenu}</div><h1>{SharedEntry}, {Escaped(chosen.Name)}</h1><p class=\"lede\">"));
        html.Append(SharedPaper.RunsOn(chosen.Code)
            ? Invariant($"One paper account of ${started:#,0} that takes the orders of all six strategies on the {Escaped(chosen.Name)}: what it made, what the fund made, what it holds and what it had no cash for. ")
            : string.Empty);
        html.Append(Invariant($"<a href=\"{PaperAccountsRoute}?{Universes.Query}={chosen.Word}\">Back to {PaperAccountsEntry}</a></p></div></div>"));

        if (shared is null)
        {
            html.Append(SharedPaper.RunsOn(chosen.Code)
                ? MarkRenderer.SharedPastNotice(chosen.Code) + Cards.Computed(SharedEntry, MarkRenderer.SharedNotYet(started), title: "Not open yet", region: "shared-none")
                    + Cards.Computed("How it works", MarkRenderer.SharedHow(chosen.Name), title: SharedHowTitle, region: "shared-how")
                : Cards.Computed(SharedEntry, MarkRenderer.SharedNone(chosen.Code, chosen.Name), title: $"None on the {Escaped(chosen.Name)}", region: "shared-none"));

            return html.Append("</section>").ToString();
        }

        var (open, sold) = (shared.Statement.OpenCount, shared.Statement.ClosedCount);
        var strategies = Cards.Computed("By strategy", MarkRenderer.SharedStrategies(shared), title: "Which strategy its trades came from", region: "shared-strategies");
        var held = Cards.Computed("Open now", MarkRenderer.SharedOpen(shared), title: open == 0 ? "No open trades" : Invariant($"{open:#,0} {(open == 1 ? "trade" : "trades")} it still holds"), region: "shared-open");
        var waiting = Cards.Computed("Waiting", MarkRenderer.SharedWaiting(shared, pages.Waiting, to => SharedAddress(chosen, pages with { Waiting = to })), title: MarkRenderer.SharedWaitingHeading(shared), region: "shared-waiting");
        var finished = Cards.Computed("Finished", MarkRenderer.SharedFinished(shared, pages.Sold, to => SharedAddress(chosen, pages with { Sold = to })), title: sold == 0 ? "No finished trades" : Invariant($"{sold:#,0} {(sold == 1 ? "trade" : "trades")} it has sold"), region: "shared-finished");
        var passed = Cards.Computed("Passed over", MarkRenderer.SharedPassed(shared, pages.Cash, pages.Held, to => SharedAddress(chosen, pages with { Cash = to }), to => SharedAddress(chosen, pages with { Held = to })), title: MarkRenderer.SharedPassedHeading(shared), region: "shared-passed");

        html.Append(MarkRenderer.SharedPastNotice(chosen.Code));
        html.Append(Cards.Computed("Is it making money?", MarkRenderer.SharedVerdict(shared), stamp: stamp, region: "shared-money"));

        // Until it has bought, what waits is all there is to read, and stands first.
        html.Append(shared.Statement.Trades.Count == 0 ? waiting + strategies + held : strategies + held + waiting);
        html.Append(finished + passed);
        html.Append(Cards.Computed("How it works", MarkRenderer.SharedHow(chosen.Name), title: SharedHowTitle, region: "shared-how"));

        return html.Append("</section>").ToString();
    }

    const string SharedHowTitle = "The same orders, one lot of cash";

    // The account's card on Accounts, beneath the statement of the six.
    public static string SharedCard(SharedPaper? shared, DateOnly? night, UniverseChoice chosen, decimal started) =>
        shared is not null ? Cards.Computed(SharedEntry, MarkRenderer.SharedOnAccounts(shared, chosen.Name, SharedAddress(chosen, new SharedPages())), title: "One " + Invariant($"${started:#,0}") + " for all six strategies' orders", stamp: Cards.Night(night), region: "shared-account")
        : SharedPaper.RunsOn(chosen.Code) ? Cards.Computed(SharedEntry, MarkRenderer.SharedNotYet(started), title: "Not open yet", region: "shared-account")
        : Cards.Computed(SharedEntry, MarkRenderer.SharedNone(chosen.Code, chosen.Name), title: $"None on the {Escaped(chosen.Name)}", region: "shared-account");
}
