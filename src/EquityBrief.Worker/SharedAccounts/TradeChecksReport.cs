using System.Globalization;
using System.Text;
using EquityBrief.Core;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Verdicts;

namespace EquityBrief.Worker.SharedAccounts;

// The four checks' results on one index as the operator reads them: what each came to in a line, then a table a check over the years it
// is judged on and the years its setting was chosen on, each figure as the walk gave it.
// see: Four trade checks are tested on the shared accounts at three settings each at most, and none goes live without the operator's yes
public static class TradeChecksReport
{
    static string Money(decimal value) => SharedReport.Money(value);

    static string Ahead(decimal by) => Math.Round(by) == 0m ? "level with" : $"{Money(Math.Abs(by))} {(by > 0m ? "ahead of" : "behind")}";

    static string Plus(decimal value) => SignedFigure.Of(value, SignedFigure.Whole);

    static string Count(TradeSum? sum) => sum is { } one ? FormattableString.Invariant($"{one.Trades:N0}, {Money(Math.Abs(one.Dollars))}") : string.Empty;

    static string Years(TradeSpan span) => FormattableString.Invariant($"{span.From:MMMM yyyy} to {span.To:MMMM yyyy}");

    static string Lower(string words) => char.ToLowerInvariant(words[0]) + words[1..];

    public static string Page(SharedPicks picks, TradeResult result)
    {
        var page = new StringBuilder();

        void Line(string text = "") => page.Append(text).Append('\n');

        Line($"# Four trade checks on the shared account: {SharedReport.Caps(result.Index)}");
        Line();
        Line(SharedReport.NotProof);
        Line();
        Line($"Worked on {SharedReport.Day(DateOnly.FromDateTime(picks.WorkedAt.UtcDateTime))} on prices to {SharedReport.Day(result.Through)}. Each account begins with {Money(SharedResults.Account.Size)}. Dividends are counted on both sides. None of these checks is live.");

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

        for (var at = 0; at < result.Tables.Count; at++)
        {
            Line(FormattableString.Invariant($"{at + 1}. **{result.Tables[at].Check.Heading}.** {Answer(result.Tables[at])}"));
        }

        Line();

        for (var at = 0; at < result.Tables.Count; at++)
        {
            Table(FormattableString.Invariant($"## {at + 1}. {result.Tables[at].Check.Heading}"), result, result.Tables[at], Line);
        }

        Line("## How it was worked");
        Line();
        Line("- **The account** is the shared account of the test before this one, with the same orders, sizes, costs and way of handing out cash. Only the check is added.");
        Line("- **A setting is chosen on the earlier years alone,** by which ended with the most, today's rule among them. It is judged on the later years.");
        Line("- **Losses avoided and gains missed** are the trades today's rule made that the check refused, with what each lost or made there.");
        Line("- **Everything else that changed** is what the freed cash bought instead, and the sizes that moved with it.");
        Line(FormattableString.Invariant($"- **Chance of luck** is how often luck alone would do as well against today's rule, over every year together, with all {result.Settings} settings on this index counted. A result {ChanceWords.Needs(LoopGate.Bar)} before it counts."));
        Line($"- **Random orders** hand the cash out by chance {SharedDraws.Draws} times, today's rule and the check on the same draw each time.");
        Line("- **No news is stored for past years,** so the news check before the open is not in these results.");

        if (result.Faults.Count == 0)
        {
            Line("- **Checked:** today's rule in each table ends with the same dollars as the shared account's own test.");
        }

        return page.ToString();
    }

    // What a check came to, in a line: the setting the earlier years chose and what it did on the later ones.
    public static string Answer(TradeTable table)
    {
        var before = table.Check.JudgedFrom - 1;

        if (table.Spans.FirstOrDefault(span => span.Judged) is not { } judged)
        {
            return $"There are no trades from {table.Check.JudgedFrom} on to judge it by.";
        }

        if (table.NothingToChooseOn)
        {
            var most = judged.Columns.Skip(1).MaxBy(column => column.Figures.End)!;

            return $"There are no trades to {before} to choose a setting on, so none is chosen. From {table.Check.JudgedFrom} the best of them, {Lower(most.Words)}, ended {Ahead(most.Against)} today's rule. {ChanceSaid(most)}";
        }

        if (table.Chosen is not { } chosen)
        {
            return $"Today's rule made the most on the years to {before}, so no setting is chosen.";
        }

        var column = judged.Columns[chosen];

        return $"On the years to {before} the best setting was {Lower(column.Words)}. From {table.Check.JudgedFrom} it ended with {Money(column.Figures.End)}, {Ahead(column.Against)} today's rule. The fund ended with {Money(judged.FundEnd)}. {ChanceSaid(column)}";
    }

    // How far a gain is the check's own: which order found cash on which day moves an account as much, so the same check is read over
    // every random order beside the one way the account hands its cash out.
    static string ChanceSaid(TradeColumn column) =>
        FormattableString.Invariant($"With the cash handed out in random order {SharedDraws.Draws} times, it beat today's rule {column.DrawsAbove} times. Chance of luck: {Lower(SharedReport.Chance(column.Luck))}.");

    // Why a check could not read some of today's trades, which it lets through.
    static string Unread(TradeCheck check) =>
        check.InParts.Count > 0 ? "belong to the other strategies"
        : check.Settings[0].Checks.LeastReward is not null ? "have no take-profit or no stop to read"
        : check.Settings[0].Checks.MostUnder is not null ? "were bought at their own price during the day, not at the open"
        : "have no industry stored for that day";

    static void Table(string heading, TradeResult result, TradeTable table, Action<string> line)
    {
        void Line(string text = "") => line(text);

        Line(heading);
        Line();
        Line(table.Check.Does);
        Line();
        Line(FormattableString.Invariant($"From {table.Check.JudgedFrom}, this check could read {table.Read:N0} of today's {table.Read + table.Unread:N0} trades.") + (table.Unread > 0 ? FormattableString.Invariant($" The other {table.Unread:N0} {Unread(table.Check)}, so they are bought as today.") : string.Empty));
        Line();

        foreach (var span in table.Spans.OrderByDescending(one => one.Judged))
        {
            Line($"**{(span.Judged ? "The years it is judged on" : "The years its setting was chosen on")}, {Years(span)}**");
            Line();
            Line($"| | {string.Join(" | ", span.Columns.Select((column, at) => column.Words + (at > 0 && at == table.Chosen ? " (chosen)" : string.Empty)))} | The fund, {result.Fund} |");
            Line("|---|" + string.Concat(span.Columns.Select(_ => "---|")) + "---|");

            void Row(string words, Func<TradeColumn, string> of, string fund = "", string? today = null) =>
                Line($"| {words} | {string.Join(" | ", span.Columns.Select((column, at) => at == 0 && today is not null ? today : of(column)))} | {fund} |");

            Row("What $100,000 became", column => $"**{Money(column.Figures.End)}**", $"**{Money(span.FundEnd)}**");
            Row("Against today's rule", column => Plus(column.Against), today: string.Empty);
            Row("Gain a year", column => SharedReport.Percent(column.Figures.GainAYear), SharedReport.Percent(span.FundGainAYear));
            Row("Worst fall", column => SharedReport.Fall(column.Figures.Fall), SharedReport.Fall(span.FundFall));
            Row("In stocks on an average day", column => SharedReport.Percent(column.Figures.InStocks), "100.0%");
            Row("Trades", column => column.Figures.Trades.ToString("#,0", CultureInfo.InvariantCulture));

            if (table.Check.InParts.Count > 0)
            {
                Row("Losing trades that lost less", column => Count(column.Moved?[0]), today: string.Empty);
                Row("Losing trades that lost more", column => Count(column.Moved?[1]), today: string.Empty);
                Row("Winning trades that made more", column => Count(column.Moved?[2]), today: string.Empty);
                Row("Winning trades that made less", column => Count(column.Moved?[3]), today: string.Empty);
            }
            else
            {
                Row("Losses avoided", column => Count(column.LossesAvoided), today: string.Empty);
                Row("Gains missed", column => Count(column.GainsMissed), today: string.Empty);
            }

            Row("Everything else that changed", column => Plus(column.Else), today: string.Empty);
            Row(FormattableString.Invariant($"Random orders where it beat today's rule, of {SharedDraws.Draws}"), column => column.DrawsAbove.ToString(CultureInfo.InvariantCulture), today: string.Empty);
            Row("The middle random order", column => Money(column.MiddleDraw));

            if (span.Judged)
            {
                Row("Chance of luck, over all the years", column => SharedReport.Chance(column.Luck), today: string.Empty);
            }

            Line();
        }
    }
}
