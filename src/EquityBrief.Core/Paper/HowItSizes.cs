using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;

namespace EquityBrief.Core.Paper;

// How each strategy's account sizes a trade, as its walk works it, in the words every page says it in: a price strategy by what
// its stop would lose, held to a tenth of the account in one stock, and a book in equal parts of its account whatever stop its
// exit places.
// see: Each rule's paper account sizes a position by its risk and caps it at a tenth of the account, whatever a pick's card is capped at
// see: A book's card states the shares its account buys, an equal share of its book whatever stop its exit places
public static class HowItSizes
{
    static string Most { get; } = FormattableString.Invariant($"{PaperAccount.AccountCap * 100:0.##}%");

    // What the account a share of it is taken of is counted as, on the operator's choice of 2026-12-30 that the page says it.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public const string Counted = "The account is counted as its cash plus what its open trades cost, not what they are worth today.";

    // One strategy's, a book's told the parts its account is split into where its rule states them.
    public static string Of(string family, decimal risk, int? parts) =>
        (PaperBooks.HoldingsOf(family, parts) is { } split
            ? FormattableString.Invariant($"Equal amounts: its account is split into {split} equal parts, so {Part(split)} of it goes into each stock, however far away its stop is. It does not size a trade by its risk.")
            : FormattableString.Invariant($"By its risk: as many shares as would lose {risk:0.##}% of its account at its stop, but never more than {Most} of its account in one stock."))
        + " " + Counted;

    // Every strategy's together, for a page that draws them all.
    public static string OfAll(IEnumerable<string> families, decimal risk)
    {
        string[] stand = [.. families.Distinct(StringComparer.Ordinal).OrderBy(SetupFamilies.OrderOf)];
        string[] byRisk = [.. stand.Where(family => !HowItSells.IsBook(family)).Select(StrategyNames.Of)];
        string[] equal = [.. stand.Where(HowItSells.IsBook).Select(StrategyNames.Of)];

        return string.Join(" ", new[]
        {
            byRisk.Length == 0 ? null : FormattableString.Invariant($"{Joined(byRisk)} {(byRisk.Length == 1 ? "puts" : "put")} up to {risk:0.##}% of {(byRisk.Length == 1 ? "its" : "their")} account at risk on a trade."),
            equal.Length == 0 ? null : FormattableString.Invariant($"{Joined(equal)} {(equal.Length == 1 ? "puts" : "put")} an equal amount in each stock and {(equal.Length == 1 ? "does" : "do")} not size by risk."),
            FormattableString.Invariant($"No strategy puts more than {Most} of its account in one stock."),
            Counted.Replace("The account is", "Each account is", StringComparison.Ordinal),
        }.OfType<string>());
    }

    static string Part(int split)
    {
        var part = Math.Min(100m / split, PaperAccount.AccountCap * 100);
        var said = FormattableString.Invariant($"{part:0.#}%");

        return part == Math.Round(part, 1) ? said : "about " + said;
    }

    static string Joined(string[] names) =>
        names.Length == 1 ? names[0] : string.Join(", ", names[..^1]) + " and " + names[^1];
}
