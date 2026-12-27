using System.Globalization;
using System.Net;
using System.Text;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// How a card's plan tends to end as the store holds it: the plan in the stock's typical daily moves that night and the past
// setups like the pick walked under it; where the plan odds step has walked none yet, the plan alone, worked from the night's
// own rows, its past setups still to be worked.
// see: A plan card draws its distances and random bar from the night's own rows before its past setups are worked
public sealed record PlanOddsView(double TypicalMove, double StopMoves, double? TakeMoves, int Sessions, int Cases, int Took, int Timed, int Stopped, double? Mean, bool Worked = true)
{
    // Where the past cases ended at the time limit with no stop and no take-profit, in typical daily moves from the buy: the
    // median last close and the last closes' 25th and 75th percentiles; none before the step stored them.
    public (double Median, double Low, double High)? Ends { get; init; }

    // The trading days its rule holds a trade where the step worked its row over others; none where the two are one.
    // see: A card whose odds were worked over other days than its rule holds says both, and its stored row stays
    public int? RuleHolds { get; init; }

    // The plan its past cases were walked under, in its words, where that is another than the card's own: every figure of the view is
    // that plan's. None where the two are one.
    // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
    public string? Under { get; init; }

    // What the past bar says while the past setups are not worked, and the probable price while too few or none of them say one.
    public string WaitingWords { get; init; } = PlanOdds.Waiting;

    public string NoPriceWords { get; init; } = PlanOdds.ProbableTooFew;

    public static PlanOddsView Unworked(double typicalMove, double stopMoves, double? takeMoves, int sessions, string waiting = PlanOdds.Waiting) =>
        new(typicalMove, stopMoves, takeMoves, sessions, 0, 0, 0, 0, null, Worked: false) { WaitingWords = waiting };

    // The same where the older past cases were taken off, which both places then say.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    public PlanOddsView TakenOff(string words) => this with { WaitingWords = words, NoPriceWords = words };
}

// The probable price row as a card draws it: its label, its value, the class its value is drawn in, the stop's red under the
// buy and the take-profit's green at it or above, a neutral one under the fewest past cases, and its small line.
public sealed record ProbableRowView(string Label, string Value, string Kind, string Line, bool Past);

// The block every plan card draws under its prices: two bars of how 10 trades with the plan tend to end, the past setups like
// the pick and the same plan were prices to move at random, each piece naming itself; a line saying what the random bar is;
// one sentence comparing them and how long a move of the take-profit's size usually takes the stock; and what the past setups
// made per $1 risked after costs. Under the fewest past setups the first bar says so and the random bar still shows. And each
// stop and take-profit's distance from the buy, as a percentage and in typical daily moves, and under the take-profit the
// probable price at the plan's time limit.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
public static class PlanOddsMark
{
    public const string OwnExit = "sold by its own exit";

    public static string Block(PlanOddsView odds)
    {
        var html = new StringBuilder();
        var random = PlanOdds.Random(odds.StopMoves, odds.TakeMoves, odds.Sessions);
        var counted = odds.Worked && odds.Cases >= PlanOdds.Fewest;
        var past = new PastOdds(odds.Cases, odds.Took, odds.Timed, odds.Stopped, odds.Mean);
        var pastBar = !odds.Worked ? $"<span class=\"mbar-none\" data-waiting>{WebUtility.HtmlEncode(odds.WaitingWords)}</span>"
            : counted ? Bar(PlanOdds.OutOfTen(past.Chance), odds.TakeMoves is not null, soft: false)
            : $"<span class=\"mbar-none\" data-too-few>{PlanOdds.TooFew}</span>";

        html.Append("<div class=\"odds\" data-odds>");
        html.Append(CultureInfo.InvariantCulture, $"<div class=\"oh\">{WebUtility.HtmlEncode(odds.Under is { } under ? PlanOdds.HeadingUnder(under) : PlanOdds.Heading)}</div><div class=\"glance\">");
        html.Append(CultureInfo.InvariantCulture, $"<div data-bar=\"past\"><span data-past-label>{(counted ? PlanOdds.PastLabelOf(odds.Cases) : PlanOdds.PastLabel)}</span>{pastBar}</div>");
        html.Append(random is { } chance
            ? string.Create(CultureInfo.InvariantCulture, $"<div data-bar=\"random\"><span>{PlanOdds.RandomLabel}</span>{Bar(PlanOdds.OutOfTen(chance), odds.TakeMoves is not null, soft: true)}</div>")
            : string.Empty);
        html.Append("</div>");
        html.Append(odds.Under is null ? string.Empty : $"<p class=\"rnote\" data-another-plan>{PlanOdds.AnotherPlan}</p>");
        html.Append(odds.RuleHolds is { } holds ? $"<p class=\"rnote\" data-other-days=\"{holds.ToString(CultureInfo.InvariantCulture)}\">{WebUtility.HtmlEncode(PlanOdds.OtherDays(odds.Sessions, holds))}</p>" : string.Empty);

        // What running out of time means on this plan, under the bars.
        // see: Each bar of a plan card names its pieces as so many in 10 and what running out of time means
        html.Append(random is null && !counted ? string.Empty : $"<p class=\"rnote\" data-timed-note>{WebUtility.HtmlEncode(PlanOdds.TimedLine(odds.Sessions, odds.TakeMoves is not null))}</p>");

        // What the random bar is, under the two bars.
        // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
        html.Append(random is null ? string.Empty : $"<p class=\"rnote\" data-random-note>{WebUtility.HtmlEncode(PlanOdds.RandomNote)}</p>");

        var lines = new List<string>();

        if (counted && random is { } against)
        {
            lines.Add(PlanOdds.Compared(past.Chance, against, odds.TakeMoves is not null));
        }

        if (PlanOdds.Weeks(odds.TakeMoves) is { } weeks)
        {
            lines.Add(PlanOdds.WeeksLine(weeks));
        }

        html.Append(lines.Count == 0 ? string.Empty : $"<p class=\"vsub\" data-odds-line>{WebUtility.HtmlEncode(string.Join(" ", lines))}</p>");
        html.Append(counted && odds.Mean is { } mean ? $"<p class=\"exp\" data-mean>{WebUtility.HtmlEncode(PlanOdds.MeanLine(mean))}</p>" : string.Empty);

        return html.Append("</div>").ToString();
    }

    // What stands in the block's place on a card that holds no odds: why it holds none.
    // see: A card whose book sells at its reshuffle holds no odds and says so, and a card missing its time limit is reported
    public static string None(string why) => $"<div class=\"odds\" data-odds-none><p class=\"rnote\">{WebUtility.HtmlEncode(why)}</p></div>";

    // One bar of 10 trades, each piece as wide as its count and naming itself as so many in 10, a piece of none left out;
    // beneath it the same pieces in words, which a narrow screen reads in place of the words inside them.
    static string Bar((int Take, int Time, int Stop) counts, bool takesProfit, bool soft)
    {
        var html = new StringBuilder($"<span class=\"mbar-wrap\"><span class=\"mbar{(soft ? " soft" : string.Empty)}\">");
        var caption = new List<string>();

        foreach (var (count, kind, ended) in new[]
        {
            (counts.Take, "bw", takesProfit ? PlanOdds.TookProfit : OwnExit),
            (counts.Time, "bt", PlanOdds.RanOutOfTime),
            (counts.Stop, "bl", PlanOdds.Stopped),
        })
        {
            if (count > 0)
            {
                var words = PlanOdds.PieceWords(count, ended);

                html.Append(CultureInfo.InvariantCulture, $"<i class=\"{kind}\" style=\"width:{count * 10}%\" data-piece=\"{kind}\"><b>{words}</b></i>");
                caption.Add(string.Create(CultureInfo.InvariantCulture, $"<span class=\"{kind}\">{words}</span>"));
            }
        }

        return html.Append("</span><span class=\"mcap\">").Append(string.Join(" · ", caption)).Append("</span></span>").ToString();
    }

    // The probable price at the plan's time limit from its buy: the past cases' median last close and their middle half where
    // the step stored them from the fewest past cases or more, else too few and the range the stock would usually end in at
    // random. None where the buy, the typical move or the time limit sets none.
    // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
    public static ProbableRowView? Probable(decimal buy, PlanOddsView? odds)
    {
        if (odds is null)
        {
            return null;
        }

        var past = odds.Worked && odds.Cases >= PlanOdds.Fewest ? odds.Ends : null;

        return PlanOdds.ProbableRow(odds.Sessions, buy, odds.TypicalMove, past) is { } row
            ? new ProbableRowView(
                row.Label,
                row.Price is { } price ? "$" + price.ToString("N2", CultureInfo.InvariantCulture) : odds.NoPriceWords,
                row.Price is null ? "probable-none" : row.Under ? "stop" : "aim",
                row.Line,
                row.Price is not null)
            : null;
    }

    // The probable price row as a list of a card's prices draws it: its label, its value in its class and its small line.
    public static string ProbableRow(decimal buy, PlanOddsView? odds, string extra = "") =>
        Probable(buy, odds) is { } row
            ? $"<div data-probable=\"{(row.Past ? "past" : "too-few")}\"{extra}><span>{WebUtility.HtmlEncode(row.Label)}</span><b class=\"{row.Kind}\">{WebUtility.HtmlEncode(row.Value)}</b><small class=\"dist\" data-probable-line>{WebUtility.HtmlEncode(row.Line)}</small></div>"
            : string.Empty;

    // A stop's or a take-profit's distance from the buy beside its price, in the typical daily move the plan was placed by.
    public static string Distance(decimal buy, decimal price, PlanOddsView? odds) =>
        PlanOdds.DistanceWords(buy, price, odds?.TypicalMove) is { } words ? $"<small class=\"dist\" data-distance>{WebUtility.HtmlEncode(words)}</small>" : string.Empty;
}
