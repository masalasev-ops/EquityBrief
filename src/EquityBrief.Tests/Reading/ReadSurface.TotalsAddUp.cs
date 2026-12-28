using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// What the strategies' accounts together made over their fund, which is what the rows above it come to: over made-up accounts begun on two
// days, on both pages that draw it, and in the night's check, which adds every total up from the page as it is drawn and names one its rows
// do not come to.
// see: The total of what the accounts made over their fund is the sum of the rows above it, on every page
public partial class ReadSurface
{
    // Four accounts of $100,000. One lost $5,000 while its fund made 10% from the first day, so it stands $15,000 behind. Two began later,
    // since when the fund lost 5%: one made $2,000.60 and stands $7,000.60 ahead, the other $300.50 and $5,300.50 ahead. The fourth has not
    // begun. In whole dollars, as each row draws it, they come to $2,698 behind. Counted from the first day for all four, they would stand
    // $42,699 behind.
    [Fact]
    public void WhatTheAccountsMadeOverTheirFundTogetherIsTheSumOfTheirRowsEachFromItsOwnFirstDay()
    {
        static PaperStatement Stood(decimal made, double? fund) => new(100_000m, 100_000m + made, 100_000m + made, [], fund);

        PaperStatement[] rows = [Stood(-5_000m, 0.10), Stood(2_000.60m, -0.05), Stood(300.50m, -0.05), Stood(0m, null)];
        var together = PaperStatement.Together(rows) with { Fund = 0.10 };

        Assert.Equal([-15_000m, 7_000.60m, 5_300.50m, null], rows.Select(row => row.AccountAgainst));
        Assert.Equal((-2_698m, 0.10, -2_698.90m), (together.AccountAgainst, together.Fund, together.Made));

        // No total where no row states one, nor where an account that has bought states none.
        Assert.Null(PaperStatement.Together([Stood(0m, null)]).AccountAgainst);
        Assert.Null(PaperStatement.Together([]).AccountAgainst);
        Assert.Null(PaperStatement.Together([.. rows, StoodAt(1, 0, 50m)]).AccountAgainst);
    }

    // The constructed week's Bounce stands $186 ahead of the S&P 400's fund and its Breakout $50 behind, on both pages that draw a total.
    [Fact]
    public async Task EachTotalAPageDrawsIsWhatItsRowsComeToAndOneThatIsNotIsNamedByTheNightsCheck()
    {
        using var store = await WeekBesideItsFund();
        var drawn = await PagesOfFigures(store, Universes.Of("400"), FiguresStrategies, asSent: true);

        string[] Named(FiguresProof.DrawnPages pages) => [.. FiguresProof.Of("MID", FiguresStrategies, pages).Select(line => line.Words)];

        static string Whole(string strategy) => $"MID {strategy} {SameFigures.AccountAgainst}";

        static string[] WholeOn(string html) =>
            [.. FiguresProof.Read(FiguresProof.Accounts, html).Figures.Where(one => one is { Index: "MID", Name: SameFigures.AccountAgainst }).Select(one => one.Strategy + " " + one.Drawn).Order(StringComparer.Ordinal)];

        Assert.Equal(["breakout -$50", "pullback +$186", "together +$136"], WholeOn(drawn.Accounts));
        Assert.Equal(["breakout -$50", "pullback +$186", "together +$136"], WholeOn(drawn.Worth));
        Assert.Empty(Named(drawn));

        // The line under Accounts' table says which of its totals counts from one first day and which adds up its rows.
        Assert.Equal(
            "The last row counts every account, and IJH, from 28 Sep, the day the first of them began. An account that began later kept its start in cash until its own first day. Its whole account against the fund is the sum of the rows above, each from its own first day.",
            Read(Assert.Single(Blocks(drawn.Accounts, "<p class=\"sh-line\" data-together-from>.*?</p>"))));

        const string Together = "The strategies together on the S&P 400, ";
        const string OnAccounts = Together + "its whole account against the fund: the total on Accounts says ";
        const string OnWorth = Together + "its whole account against the fund: the total on \"Is each strategy worth running?\" says ";

        // A total the pages agree on that its rows do not come to, which no comparison of one page with another finds.
        Assert.Equal(
            [OnAccounts + "-$1,096, and its rows come to +$136.", OnWorth + "-$1,096, and its rows come to +$136."],
            Named(drawn with { Accounts = Redrawn(drawn.Accounts, Whole(SameFigures.Together), "-$1,096"), Worth = Redrawn(drawn.Worth, Whole(SameFigures.Together), "-$1,096") }));

        // One row a dollar out breaks the sum it stands in, beside being another figure than the other pages'.
        Assert.Equal(
            [
                "Breakout on the S&P 400, its whole account against the fund: Accounts says -$51; its own page, Home and \"Is each strategy worth running?\" say -$50.",
                OnAccounts + "+$136, and its rows come to +$135.",
            ],
            Named(drawn with { Accounts = Redrawn(drawn.Accounts, Whole(BreakoutRule.Name), "-$51") }));

        // Any other money is rounded on each of its seven rows and on its total, so $4 apart is rounding and $5 is not; a count is added to
        // the unit.
        static string OfTheAccounts(string figure) => $"MID {SameFigures.Together} {figure}";

        FiguresProof.Page As(string figure, string said) => FiguresProof.Read(FiguresProof.Accounts, Redrawn(drawn.Accounts, OfTheAccounts(figure), said));

        string[] Totals(FiguresProof.Page page) => [.. FiguresProof.Totals("MID", FiguresStrategies, [page]).Select(line => line.Words)];

        var cash = FiguresProof.Read(FiguresProof.Accounts, drawn.Accounts).Figures.First(one => one is { Index: "MID", Strategy: SameFigures.Together, Name: SameFigures.Cash }).Drawn;
        var held = decimal.Parse(cash.TrimStart('$'), System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Empty(Totals(As(SameFigures.Cash, FormattableString.Invariant($"${held + 4:#,0}"))));
        Assert.Equal([FormattableString.Invariant($"{Together}free cash: the total on Accounts says ${held + 5:#,0}, and its rows come to {cash}.")], Totals(As(SameFigures.Cash, FormattableString.Invariant($"${held + 5:#,0}"))));
        Assert.Equal([Together + "open trades: the total on Accounts says 6, and its rows come to 5."], Totals(As(SameFigures.Open, "6 open")));

        // Each figure the last row adds up is held, whichever it is: the day it counts from and the three returns are no sums.
        string[] added = [.. FiguresProof.Read(FiguresProof.Accounts, drawn.Accounts).Figures.Where(one => one is { Index: "MID", Strategy: SameFigures.Together }).Select(one => one.Name).Distinct()
            .Except([SameFigures.Since, SameFigures.Return, SameFigures.RuleReturn, SameFigures.Fund])];

        Assert.True(added.Length > 6, string.Join(", ", added));
        Assert.All(added, figure => Assert.Contains(": the total on Accounts says ", Assert.Single(Totals(As(figure, "987,654 or $987,654"))), StringComparison.Ordinal));
    }
}
