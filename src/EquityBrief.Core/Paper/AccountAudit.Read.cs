using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Providers;

namespace EquityBrief.Core.Paper;

// Every account the pages draw on the three indices, read through the one reader the pages, the order changes and the picks
// proof read: each rule's and book's live or provisional account, each variant, each earlier revision walked as its own account,
// the shared account, and each of the AI stock picker's accounts, its running version's, each paper and earlier version's, the fixed 5 that was
// stopped and the trained partner's. The operator's own trades are not an account the system places.
// see: Every account is audited from its first day against each sizing and gate rule from the day it began, and a new breach fails the night's proof
public static partial class AccountAudit
{
    public static async Task<IReadOnlyList<Account>> AccountsAsync(IPaperReads reads, DateOnly night, AccountSettings settings)
    {
        var accounts = new List<Account>();
        var capped = settings with { PositionCap = PaperAccount.AccountCap };

        foreach (var index in AccountOrderWork.Indices)
        {
            var name = Candidates.OwnStepCandidate.NameOf(index);
            var worked = await PaperWork.WorkAsync(reads, index, name, index is not (FundHoldings.MidCapIndex or FundHoldings.SmallCapIndex), night, settings, yours: false);
            var sources = worked.Sources.ToDictionary(source => source.Key, StringComparer.Ordinal);

            foreach (var view in worked.Views.Where(view => view.Standing != PaperAccountView.You && view.Walk is not null))
            {
                var source = sources.GetValueOrDefault(view.Key);
                var who = SetupNames.WhoOf(view.Family, name);
                var kind = !view.Head ? VariantAccount : source is { Book: true } ? BookAccount : RuleAccount;

                accounts.Add(new Account(index, view.Head ? who : who + ": " + view.Name, kind, capped, view.Walk!.Trades, source?.Unbought ?? []));

                if (view.Head && source is not null)
                {
                    foreach (var (version, walk) in PaperBooks.EarlierWalks(source, settings, worked.Sessions, night, worked.Close))
                    {
                        accounts.Add(new Account(index, who + ": " + version, EarlierAccount, capped, walk.Trades, []));
                    }
                }
            }

            // see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
            if (SharedPaper.OpenOn(index, night))
            {
                accounts.Add(new Account(index, SharedAccount + " on the " + name, SharedAccount, capped, AsItBought(await SharedPaper.WalkAsync(reads, worked, settings, night)), []));
            }

            IReadOnlyList<PickerAccountOrders> pickers =
            [
                .. await AccountOrderWork.PickerAccountsAsync(reads, index, name, night, settings),
                .. await AccountOrderWork.PageAccountsAsync(reads, index, name, night, settings),
                .. await AccountOrderWork.StoppedFixedFiveAsync(reads, index, name, night, settings) is { } stopped ? [stopped] : Array.Empty<PickerAccountOrders>(),
            ];

            foreach (var picker in pickers)
            {
                accounts.Add(new Account(index, picker.Who, PickerAccount, PickerAccounts.Capped(settings), Taken(picker), [.. picker.Orders.Where(order => order.Trade is null || order.NotBought is not null).Select(order => new PaperOrder(order.Ticker, order.Night, OrderChanges.DecidedOn(order)))]));
            }
        }

        return accounts;
    }

    // The shared account's orders as its walk took them, each placed by when its walk came to it, which is the order they are replayed in.
    public static IReadOnlyList<PaperTaken> AsItBought(SharedWalk walk) =>
        [.. walk.Orders.Select((one, at) => new PaperTaken(one.Order.Trade with { Place = at }, one.Shares, one.Skipped))];

    // A picker account's picks as its walk took them: the shares each bought, or why it bought none.
    static IReadOnlyList<PaperTaken> Taken(PickerAccountOrders picker) =>
    [
        .. picker.Orders
            .Where(order => order.Trade is not null && order.NotBought is null)
            .Select(order => new PaperTaken(order.Trade!, order.Shares ?? 0, order.Shares is null ? order.Skipped ?? PaperAccount.NotSized : null)),
    ];
}
