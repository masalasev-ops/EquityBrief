using System.Globalization;
using System.Text;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Verdicts;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Worker.SharedAccounts;

// The shared account's results as the operator reads them, a page of tables for one index and the list of its trades, each figure as
// the walk gave it.
// see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
public static class SharedReport
{
    public const string NotProof = "The strategies' picks were chosen using these same years, so this past result is not proof. The paper account is the real test.";

    public const string TheOtherTwo = "Quality's and Fundamentals' picks were also chosen using the years from 2019.";

    internal static string Money(decimal value) => (value < 0m ? "-$" : "$") + Math.Abs(value).ToString("#,0", CultureInfo.InvariantCulture);

    internal static string Percent(double? value) => value is { } one ? (100 * one).ToString("0.0", CultureInfo.InvariantCulture) + "%" : "none";

    internal static string Day(DateOnly day) => day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    static string Month(DateOnly day) => day.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    internal static string Caps(string index) => OwnStepCandidate.NameOf(index) switch
    {
        "S&P 400" => "Mid caps, S&P 400",
        "S&P 600" => "Small caps, S&P 600",
        var name => "Large caps, " + name,
    };

    static string Named(string way) => SharedResults.Words(Enum.Parse<SharedCash>(way));

    internal static string Fall(VerdictFall? fall) => fall is { } one ? $"{Percent(one.Fall)}, from {Month(one.High)} to {Month(one.Low)}" : "none";

    public static string Page(SharedPicks picks, SharedResult result)
    {
        var page = new StringBuilder();
        var late = result.Halves.First(half => half.Half == VerdictHalf.Recent);
        var early = result.Halves.First(half => half.Half == VerdictHalf.Long);

        void Line(string text = "") => page.Append(text).Append('\n');

        Line($"# One shared account: {Caps(result.Index)}");
        Line();
        Line(NotProof);
        Line();
        Line($"Worked on {Day(DateOnly.FromDateTime(picks.WorkedAt.UtcDateTime))} on prices to {Day(result.Through)}. Each account begins with {Money(SharedResults.Account.Size)}. Dividends are counted on both sides.");

        if (result.Faults.Count > 0)
        {
            Line();
            Line("**Do not use these figures. These checks do not agree:**");
            Line();

            foreach (var fault in result.Faults)
            {
                Line("- " + fault);
            }
        }

        Line();
        Line("## The answer");
        Line();

        if (late.Ways.FirstOrDefault(way => way.Way == result.Chosen) is { } chosen)
        {
            var behind = late.FundEnd - chosen.Figures.End;

            Line($"- From {Month(late.From)} the shared account became **{Money(chosen.Figures.End)}**. The fund, {result.Fund}, became **{Money(late.FundEnd)}**. The account ended {Money(Math.Abs(behind))} {(behind > 0m ? "behind" : "ahead")}.");
        }

        Line(result.TooClose
            ? $"- **Short cash goes to the strategies in turn.** The two ways are too close to tell apart on the years to 2018: {Percent(result.PairsAsFarApart)} of the pairs of random orders differ by as much."
            : $"- **{Named(result.Chosen)}** did better on the years to 2018, so it is the way chosen. Only {Percent(result.PairsAsFarApart)} of the pairs of random orders differ by as much.");
        Line();

        foreach (var half in new[] { late, early })
        {
            Half(result, half, Line);
        }

        Line("## The chance it is luck");
        Line();
        Line($"How often luck alone would do as well against the index's other stocks, over every year together. A result {ChanceWords.Needs(LoopGate.Bar)} before it counts. The two ways are read as two tries.");
        Line();
        Line("| | Chance of luck |");
        Line("|---|---|");

        foreach (var way in result.Luck)
        {
            Line($"| {Named(way.Way)} | {Chance(way.Chance)} |");
        }

        Line();
        Line("Each strategy's own, worked again now, beside the one stored before:");
        Line();
        Line("| Strategy | Now | Stored before |");
        Line("|---|---|---|");

        foreach (var strategy in picks.Strategies)
        {
            Line($"| {StrategyNames.Of(strategy.Family)} | {Chance(strategy.Chance)} | {Chance(strategy.ChanceStored)}{(strategy.ChanceRun is { Length: > 16 } run ? $", worked {RunDay(run)}" : string.Empty)} |");
        }

        Line();
        Line("## What was chosen on the years from 2019");
        Line();
        Line("| Strategy | Which stocks it picks | Its buying or selling prices |");
        Line("|---|---|---|");

        foreach (var strategy in picks.Strategies)
        {
            Line($"| {StrategyNames.Of(strategy.Family)} | Yes | {(SharedResults.PricesChosenLate.Contains(strategy.Family, StringComparer.Ordinal) ? "Yes" : "No")} |");
        }

        Line();
        Line("## How it was worked");
        Line();
        Line("- **What goes in:** every order the running strategies would have placed at today's settings, also those their own accounts had no cash for.");
        Line("- **Each day:** sales and buys at the open, then orders that reach their price, then sales at the close. A sale at the close pays for buys from the next day.");
        Line("- **One stock is never held twice.** A second order for a stock already held is passed over.");
        Line("- **An order that finds no cash** on its day is not tried again.");
        Line("- **Which of two orders reached its price first** in a day can't be told from daily prices. The way chosen decides, and the random orders show how much that matters.");
        Line("- **No news is stored for past years,** so the news check before the open is not in these results.");
        Line("- **A trade still open** on the last day counts at that day's close.");

        if (result.Faults.Count == 0)
        {
            Line("- **Checked:** each strategy walked alone the way its own account trades ends with the same dollars as that account, and every account's trades add up to its gain.");
        }

        return page.ToString();
    }

    static void Half(SharedResult result, SharedHalfResult half, Action<string> line)
    {
        void Line(string text = "") => line(text);

        var late = half.Half == VerdictHalf.Recent;

        if (half.Ways.Count == 0 || half.To == default)
        {
            return;
        }

        Line(late ? $"## From {Month(half.From)} to {Day(half.To)}" : $"## The years to 2018, from {Month(half.From)}");
        Line();

        if (!late)
        {
            Line("These years choose the way. Some strategies have no trades until later in them, so they rest mostly on the first ones below.");
            Line();
        }

        Line($"| | {string.Join(" | ", half.Ways.Select(way => Named(way.Way) + (way.Way == result.Chosen ? " (chosen)" : string.Empty)))} | The fund, {result.Fund} |");
        Line("|---|" + string.Concat(half.Ways.Select(_ => "---|")) + "---|");

        void Row(string words, Func<SharedWay, string> of, string fund = "") => Line($"| {words} | {string.Join(" | ", half.Ways.Select(of))} | {fund} |");

        Row("What $100,000 became", way => $"**{Money(way.Figures.End)}**", $"**{Money(half.FundEnd)}**");
        Row("Gain a year", way => Percent(way.Figures.GainAYear), Percent(half.FundGainAYear));
        Row("Worst fall", way => Fall(way.Figures.Fall), Fall(half.FundFall));
        Row("In stocks on an average day", way => Percent(way.Figures.InStocks), "100.0%");
        Row("Trades", way => way.Figures.Trades.ToString("#,0", CultureInfo.InvariantCulture));
        Row("Ended trades that made money", way => Percent(way.Figures.Ended > 0 ? 1.0 * way.Figures.Won / way.Figures.Ended : null));
        Row("Most in one industry", way => way.Figures.Industry is { } industry ? $"{Percent(way.Figures.InIndustry)}, {industry}, {Month(way.Figures.IndustryOn!.Value)}" : "none");
        Row("Less what its 5 best trades made", way => Money(way.Figures.WithoutFive));
        Row("Less what its 10 best trades made", way => Money(way.Figures.WithoutTen));
        Row("With 0.3% more cost a trade", way => Money(way.AtMoreCost));
        Row("Passed over, stock already held", way => way.Figures.HeldAlready.ToString("#,0", CultureInfo.InvariantCulture));
        Row("Passed over, no cash", way => way.Figures.NoCash.ToString("#,0", CultureInfo.InvariantCulture));
        Row("Passed over, other", way => way.Figures.NotBought.ToString("#,0", CultureInfo.InvariantCulture));

        if (half.Draws.Count > 0)
        {
            Row($"Random orders it beat, of {half.Draws.Count}", way => way.AboveDraws.ToString(CultureInfo.InvariantCulture));
            Line();
            Line($"**{half.Draws.Count} random orders** of handing out the cash ended between {Money(half.Draws[0])} and {Money(half.Draws[^1])}, the middle one at {Money(half.Draws[half.Draws.Count / 2])}.");
        }

        Line();
        Line("**Each strategy alone,** with the whole account to itself:");
        Line();
        Line("| Strategy | Under the same rules of the day | Trades | Its own past account today |");
        Line("|---|---|---|---|");

        foreach (var one in half.Alone)
        {
            Line(one.Why is { } why
                ? $"| {StrategyNames.Of(one.Family)} | Not walked: {why} | | |"
                : $"| {StrategyNames.Of(one.Family)}{(one.From is { } from && from.Year != half.From.Year ? $", from {from.Year}" : string.Empty)} | {Money(one.End ?? 0m)} | {one.Trades:N0} | {Money(one.Known ?? 0m)} |");
        }

        if (late && half.WithoutFour is { } rest)
        {
            Line();
            Line($"**Without Bounce, Breakout, Strong earnings and Sector heavyweights,** whose buying or selling prices were also chosen on the years from 2019, the account became {Money(rest.End)} over {rest.Trades:N0} trades. {TheOtherTwo}");
        }

        Line();
    }

    internal static string Chance(double? chance) => chance is { } read ? ChanceWords.Odds(read, LoopGate.Bar) : ChanceWords.Unread;

    // The day a run's own name carries at its end.
    static string RunDay(string run) =>
        DateOnly.TryParseExact(run[^16..^8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? Day(day) : run;

    // Every order offered, a line each, as a spreadsheet opens it.
    public static string Trades(SharedResult result)
    {
        var list = new StringBuilder();

        static string Cell(object? value) => value switch
        {
            null => string.Empty,
            DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            decimal price => price.ToString("0.####", CultureInfo.InvariantCulture),
            string words when words.AsSpan().IndexOfAny(',', '"') >= 0 => "\"" + words.Replace("\"", "\"\"") + "\"",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
        };

        void Line(params object?[] cells) => list.Append(string.Join(',', cells.Select(Cell))).Append('\n');

        Line("Years", "Who the cash goes to", "Chosen", "Strategy", "Stock", "Industry", "Picked on", "Bought", "Sold", "Price paid", "Price sold", "Shares", "Made in dollars", "Account worth at the buy", "Why it was passed over");

        foreach (var row in result.Rows)
        {
            Line(
                row.Half == VerdictHalf.Recent ? "From 2019" : "To 2018",
                Named(row.Way),
                row.Chosen ? "Yes" : "No",
                row.Strategy,
                row.Ticker,
                row.Industry,
                row.Listed,
                row.Bought,
                row.PassedOver is null ? row.Sold : null,
                row.Buy,
                row.PassedOver is null ? row.Sale : null,
                row.Shares,
                row.Made is { } made ? Math.Round(made, 2) : null,
                Math.Round(row.Worth, 2),
                row.PassedOver);
        }

        return list.ToString();
    }
}
