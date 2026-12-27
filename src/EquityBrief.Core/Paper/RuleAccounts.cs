using EquityBrief.Core.Cards;

namespace EquityBrief.Core.Paper;

// What each running strategy's own account is worth at the end of a night, which every page sizes that strategy's plans on. An order the
// account placed has the shares its own record holds, whoever draws it; a plan the account placed no order on has the shares it would
// buy that night, by the settings' risk a trade and at most a tenth of it in one stock, or at a book's equal share.
// see: Every page gives an order the shares its strategy's own account buys
public sealed record RuleAccounts(AccountSettings Settings, IReadOnlyDictionary<string, decimal> Worth)
{
    // An account that has not begun stands at what it starts with.
    public static RuleAccounts Of(PaperWorked worked, AccountSettings settings) =>
        new(settings, worked.Views.Where(view => view.Head).ToDictionary(head => head.Family, head => head.Walk is { } walk ? walk.Cash + walk.Invested : settings.Size, StringComparer.Ordinal));

    // A plan's size on its strategy's account at the price it buys at, an order's own shares where it holds a record of them; none where
    // the strategy runs no account or the plan sizes no share.
    public PositionPlan? SizeOf(string family, OrderStatus? order, decimal? buy, decimal? stop, int? bookHoldings, decimal? roundTripAShare = null)
    {
        if (!Worth.TryGetValue(family, out var worth) || worth <= 0m)
        {
            return null;
        }

        var bought = PositionSize.AsItsAccountBuys(Settings with { Size = worth, PositionCap = PaperAccount.AccountCap }, buy, stop, bookHoldings, roundTripAShare) is { Shares: > 0 } plan ? plan : null;

        if (order?.Shares is not > 0 || order.Shares == bought?.Shares || buy is not { } price)
        {
            return bought;
        }

        var (shares, value) = (order.Shares.Value, order.Shares.Value * price);
        var whole = bookHoldings is > 0 || stop is null;

        return new PositionPlan(
            shares,
            whole ? value : shares * (price - stop!.Value),
            value,
            value / worth,
            roundTripAShare is { } trip ? decimal.Round(shares * trip, 2, MidpointRounding.AwayFromZero) : null,
            bought?.Capped ?? false,
            whole);
    }
}
