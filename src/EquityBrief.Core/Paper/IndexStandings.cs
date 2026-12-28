using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;

namespace EquityBrief.Core.Paper;

// One strategy's account on an index as every page counts and sums it: the day the setting it runs on began, none before one has, and
// its statement with its two comparisons with the index's fund.
public sealed record StrategyStanding(string Family, DateOnly? Since, PaperStatement Account);

// The strategies running on an index, each with the one set of figures every page draws, and their accounts together, whose two returns
// count from the first day any of them began for the accounts and the fund alike: one that began later held what it started with in cash
// until then. What the whole accounts made over the fund is the sum of theirs, each from its own first day.
// see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
// see: The accounts together count from the first day any of them began, for the strategies and the fund alike
// see: The total of what the accounts made over their fund is the sum of the rows above it, on every page
public sealed record IndexStandings(string Index, DateOnly Night, DateOnly? From, IReadOnlyList<StrategyStanding> Strategies, PaperStatement Together)
{
    public PaperStatement? Of(string family) => Strategies.FirstOrDefault(one => one.Family == family)?.Account;

    public static IndexStandings Of(string index, DateOnly night, PaperWorked worked, AccountSettings settings, TradesCaused caused)
    {
        StrategyStanding[] strategies =
        [
            .. worked.Views.Where(view => view.Head).OrderBy(view => SetupFamilies.OrderOf(view.Family)).Select(head => new StrategyStanding(
                head.Family,
                head.Since,
                Set(PaperStatement.OfAccount(head.Walk, settings.Size, worked.Close), caused.Tally(index + " " + head.Family)))),
        ];
        var from = strategies.Select(one => one.Since).Min();
        var fund = from is { } start ? PaperAccount.FundOver([.. worked.Sessions.Where(session => session >= start && session <= night)], worked.Fund).Return : null;

        return new IndexStandings(index, night, from, strategies, Set(PaperStatement.Together(strategies.Select(one => one.Account)) with { Fund = fund }, caused.Tally(index)));
    }

    // An account that has bought nothing has no stock to set beside the fund.
    static PaperStatement Set(PaperStatement account, TradeTally trades) =>
        account with { StocksAgainst = trades.Count == 0 ? null : trades.AgainstTheFund };
}
