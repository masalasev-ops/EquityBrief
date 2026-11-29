using System.Globalization;
using System.Net;
using System.Text;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// How a card's plan tends to end as the store holds it: the plan in the stock's typical daily moves that night and the past
// setups like the pick walked under it.
public sealed record PlanOddsView(double TypicalMove, double StopMoves, double? TakeMoves, int Sessions, int Cases, int Took, int Timed, int Stopped, double? Mean);

// The block every plan card draws under its prices: two bars of how 10 trades with the plan tend to end, the past setups like
// the pick and the same plan were prices to move at random, each piece naming itself; one sentence comparing them and how long
// a move of the take-profit's size usually takes the stock; and what the past setups made per $1 risked after costs. Under the
// fewest past setups the first bar says so and the random bar still shows. And each stop and take-profit's distance from the
// buy, as a percentage and in typical daily moves.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
public static class PlanOddsMark
{
    public const string OwnExit = "sold by its own exit";

    public static string Block(PlanOddsView odds)
    {
        var html = new StringBuilder();
        var random = PlanOdds.Random(odds.StopMoves, odds.TakeMoves, odds.Sessions);
        var counted = odds.Cases >= PlanOdds.Fewest;
        var past = new PastOdds(odds.Cases, odds.Took, odds.Timed, odds.Stopped, odds.Mean);

        html.Append("<div class=\"odds\" data-odds>");
        html.Append(CultureInfo.InvariantCulture, $"<div class=\"oh\">{PlanOdds.Heading}</div><div class=\"glance\">");
        html.Append(CultureInfo.InvariantCulture, $"<div data-bar=\"past\"><span>{PlanOdds.PastLabel}</span>{(counted ? Bar(PlanOdds.OutOfTen(past.Chance), odds.TakeMoves is not null, soft: false) : $"<span class=\"mbar-none\" data-too-few>{PlanOdds.TooFew}</span>")}</div>");
        html.Append(random is { } chance
            ? string.Create(CultureInfo.InvariantCulture, $"<div data-bar=\"random\"><span>{PlanOdds.RandomLabel}</span>{Bar(PlanOdds.OutOfTen(chance), odds.TakeMoves is not null, soft: true)}</div>")
            : string.Empty);
        html.Append("</div>");

        var lines = new List<string>();

        if (counted && random is { } against)
        {
            lines.Add(PlanOdds.Compared(past.Chance, against));
        }

        if (PlanOdds.Weeks(odds.TakeMoves) is { } weeks)
        {
            lines.Add(PlanOdds.WeeksLine(weeks));
        }

        html.Append(lines.Count == 0 ? string.Empty : $"<p class=\"vsub\" data-odds-line>{WebUtility.HtmlEncode(string.Join(" ", lines))}</p>");
        html.Append(counted && odds.Mean is { } mean ? $"<p class=\"exp\" data-mean>{WebUtility.HtmlEncode(PlanOdds.MeanLine(mean))}</p>" : string.Empty);

        return html.Append("</div>").ToString();
    }

    // One bar of 10 trades, each piece as wide as its count and naming itself, a piece of none left out; beneath it the same
    // pieces in words, which a narrow screen reads in place of the words inside them.
    static string Bar((int Take, int Time, int Stop) counts, bool takesProfit, bool soft)
    {
        var html = new StringBuilder($"<span class=\"mbar-wrap\"><span class=\"mbar{(soft ? " soft" : string.Empty)}\">");
        var caption = new List<string>();

        foreach (var (count, kind, words) in new[]
        {
            (counts.Take, "bw", takesProfit ? "take profit" : OwnExit),
            (counts.Time, "bt", "out of time"),
            (counts.Stop, "bl", "stopped"),
        })
        {
            if (count > 0)
            {
                html.Append(CultureInfo.InvariantCulture, $"<i class=\"{kind}\" style=\"width:{count * 10}%\" data-piece=\"{kind}\"><b>{count} {words}</b></i>");
                caption.Add(string.Create(CultureInfo.InvariantCulture, $"<span class=\"{kind}\">{count} {words}</span>"));
            }
        }

        return html.Append("</span><span class=\"mcap\">").Append(string.Join(" · ", caption)).Append("</span></span>").ToString();
    }

    // A stop's or a take-profit's distance from the buy beside its price, in the typical daily move the plan was placed by.
    public static string Distance(decimal buy, decimal price, PlanOddsView? odds) =>
        PlanOdds.DistanceWords(buy, price, odds?.TypicalMove) is { } words ? $"<small class=\"dist\" data-distance>{WebUtility.HtmlEncode(words)}</small>" : string.Empty;
}
