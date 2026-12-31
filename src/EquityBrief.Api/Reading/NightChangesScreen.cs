using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The card of what changed on a night, from what that night and the one stored before it hold: its lines with the account each
// happened in, the operator's own trades beside the rules', and the AI stock picker's accounts on a page of their own.
// see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
// see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
public static class NightChangesScreen
{
    const string InASentence = "the version ";

    // An account's name on a page of one index: that index, which the page names, left off it, and a capital where it opens. The
    // version named for what it does is called a version inside a sentence alone, and here its name stands by itself.
    public static string Named(string account, string index)
    {
        var name = account.Replace(", on the " + index, string.Empty, StringComparison.Ordinal).Replace(" on the " + index, string.Empty, StringComparison.Ordinal);

        name = name.StartsWith(InASentence, StringComparison.Ordinal) ? name[InASentence.Length..] : name;

        return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
    }

    // Whether an order or trade stands on the picker's page: one of its accounts', and neither a rule's nor the operator's own.
    public static bool OfThePickers(OrderStatus state) => state.Family is null && state.Who != MarkRenderer.YourOwnTrade;

    // The rules' accounts walked to a night, each rule's running one and each of its earlier revisions' own, which the day's money
    // of their page adds up.
    public static PaperWalk[] RulesWalks(PaperAccounts paper, AccountSettings settings, DateOnly night)
    {
        var sources = paper.Sources.ToDictionary(source => source.Key, StringComparer.Ordinal);

        return
        [
            .. paper.Views.Where(view => view.Head).Select(view => view.Walk).OfType<PaperWalk>(),
            .. paper.Views.Where(view => view.Head && sources.ContainsKey(view.Key)).SelectMany(view => PaperBooks.EarlierWalks(sources[view.Key], settings, paper.Sessions ?? [], night, paper.Close)).Select(one => one.Walk),
        ];
    }

    // The lines, the picker's live account's before those of each version kept on paper, which stand account by account; the
    // rules' in the order the night stored them. A rule's sale carries the result its account holds, where one is given.
    public static IReadOnlyList<NightChangeLine> Lines(
        IReadOnlyList<NightChange> changes,
        Func<OrderStatus, string> account,
        IReadOnlyDictionary<string, string?> companies,
        Func<OrderStatus, StatementTrade?>? stated = null,
        IReadOnlyList<OrderStatus>? newest = null) =>
    [
        .. changes.Select(change => (change.Kind == NightChanges.Sold && stated?.Invoke(change.State) is { } held
                ? new NightChangeLine(change, account(change.State), companies.GetValueOrDefault(change.State.Ticker), held.Result) { Stated = held }
                : new NightChangeLine(change, account(change.State), companies.GetValueOrDefault(change.State.Ticker))) with { Stands = Stands(change.State, newest) })
            .OrderBy(line => ComingUp.OnPaperOnly(line.Change.State.Who))
            .ThenBy(line => ComingUp.OnPaperOnly(line.Change.State.Who) ? line.Account : string.Empty, StringComparer.Ordinal),
    ];

    // An order or a trade as the newest night holds it, where a night before it is drawn: one bought then may have sold since, and an
    // order then waiting been bought. A strategy's order that ended with nothing bought has no row, and neither has one of a version
    // replaced since.
    static OrderStatus? Stands(OrderStatus drawn, IReadOnlyList<OrderStatus>? newest) =>
        newest is null ? drawn
        : newest.FirstOrDefault(state => state.Who == drawn.Who && state.Ticker == drawn.Ticker && state.Listed == drawn.Listed) is not { } now ? null
        : now is { Family: not null, Kind: OrderStatus.NotBought or OrderStatus.Expired or OrderStatus.Cancelled } ? null
        : now;

    // The operator's own trades on an index as of a night, each as an order the card's one function reads beside the accounts'.
    public static IReadOnlyList<OrderStatus> Yours(IReadOnlyList<TakenTradeRow> taken, string index, DateOnly night) =>
    [
        .. taken.Where(row => row.Index == index && row.FillDate <= night).Select(row =>
        {
            var ended = row.ExitDate ?? row.EndedOn;
            var sold = ended is { } on && on <= night;

            return new OrderStatus(index, MarkRenderer.YourOwnTrade, row.Ticker, row.Night, sold ? OrderStatus.Sold : OrderStatus.Bought)
            {
                BoughtOn = row.FillDate,
                Paid = row.Fill,
                Stop = row.Stop,
                TakeProfit = row.Target,
                On = sold ? ended : row.FillDate,
                SoldAt = sold ? row.ExitPrice ?? row.EndPrice : null,
                Reason = sold ? row.EndReason : null,
            };
        }),
    ];
}
