using System.Text;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// What the reviewer stored for a pick: the past cases like it that closed before its night, those reaching the
// take-profit and their mean per $1 risked, none where too few did; the readings they were matched on; the plan in the line's
// words, none where it is the pick's own; and the pick's own result per $1 risked once it closed, with the session it closed on.
public sealed record PickReviewView(int? Cases, int? Reached, double? Mean, IReadOnlyList<string> MatchedOn, string? Plan, double? Real, DateOnly? ClosedOn)
{
    // A book's holding, matched among its book's past holdings and judged in points a month against the index's stocks.
    public bool Book { get; init; }

    // The mean of what the past cases like each of the night's random picks made under the same plan, none where the reviewer
    // drew none; drawn on the AI stock picker's card.
    public double? Random { get; init; }
}

public sealed partial class MarkRenderer
{
    // The reviewer's stored line in the card's one section of setups most like
    // the pick, the readings matched on under a fold, and the pick's own result beside it once it closed, under the setup's heading
    // and never as the stock's own.
    // see: The reviewer matches each pick among the past cases like it that closed before its night, and a seeded draw of the night's members the same way
    public static string ReviewedPart(PickReviewView reviewed, string named)
    {
        var expected = reviewed.Cases is { } cases && reviewed.Reached is { } reached && reviewed.Mean is { } mean ? new Expectation(cases, reached, mean) : null;
        var line = reviewed.Book ? Reviewer.BookLine(expected) : reviewed.Plan is { } plan ? PickerCases.Line(expected, plan) : Reviewer.Line(expected);
        var body = new StringBuilder();

        static string Dollars(double value) => EquityBrief.Core.SignedFigure.Loss(value, EquityBrief.Core.SignedFigure.Cents);

        // A book's holding: what its book's past holdings like it did, under the book's heading, with no result of its own
        // beside it, which its book's card draws.
        // see: A book's holdings are matched among its past holdings like a pick and judged in points a month against the index's stocks
        if (reviewed.Book)
        {
            body.Append(Formatted($"<p class=\"card-review\" data-cases=\"{(expected?.Cases.ToString(Invariant) ?? "none")}\" data-book=\"true\">{Escaped(line)}</p>"));

            if (reviewed.MatchedOn.Count > 0)
            {
                var defined = reviewed.MatchedOn.Select(column => EquityBrief.Core.Ledger.LedgerReadings.All.FirstOrDefault(reading => reading.Column == column)?.Definition ?? column);

                body.Append(Formatted($"<details class=\"fold card-push\"><summary>The readings the past holdings were matched on</summary><div class=\"fold-b\"><p class=\"card-note\">Matched on {Counted(reviewed.MatchedOn.Count, "reading", "readings")}: {Escaped(ReaderWords.Plain(string.Join("; ", defined)))}.</p></div></details>"));
            }

            return body.Append(Formatted($"<p class=\"card-caution\">These are past holdings like this one on the {Escaped(named)}, not this stock's chance.</p>")).ToString();
        }

        body.Append(Formatted($"<p class=\"card-review\" data-cases=\"{(expected?.Cases.ToString(Invariant) ?? "none")}\" data-real=\"{(reviewed.Real is { } held ? held.ToString("R", Invariant) : "open")}\">{Escaped(line)}</p>"));
        body.Append(reviewed.Real is { } real && reviewed.ClosedOn is { } closed
            ? Formatted($"<p class=\"card-review-real\">This pick closed on {closed.ToString("d MMM yyyy", Invariant)}: it came to {Dollars(real)} per $1 risked{(expected is { } had ? Formatted($", against the {Dollars(had.Mean)} the past cases like it made on average") : string.Empty)}.</p>")
            : "<p class=\"card-review-real\">This pick is still open; what it comes to stands here beside the past cases once it closes.</p>");

        // Random picks of the same night under the same plan, matched the same way, so the pick reads as better or worse than
        // random by history.
        // see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
        if (reviewed.Random is { } random)
        {
            body.Append(Formatted($"<p class=\"card-review-random\" data-random=\"{random.ToString("R", Invariant)}\">Random picks, {Escaped(EquityBrief.Core.Judge.PickerReviewed.DrawWords)} of the {Escaped(named)}, under the same plan and matched the same way, made {Dollars(random)} per $1 risked on average by their past cases.</p>"));
        }

        if (reviewed.MatchedOn.Count > 0)
        {
            var defined = reviewed.MatchedOn.Select(column => EquityBrief.Core.Ledger.LedgerReadings.All.FirstOrDefault(reading => reading.Column == column)?.Definition ?? column);

            body.Append(Formatted($"<details class=\"fold card-push\"><summary>The readings the past cases were matched on</summary><div class=\"fold-b\"><p class=\"card-note\">Matched on {Counted(reviewed.MatchedOn.Count, "reading", "readings")}: {Escaped(ReaderWords.Plain(string.Join("; ", defined)))}.</p></div></details>"));
        }

        body.Append(Formatted($"<p class=\"card-caution\">These are past cases like this one on the {Escaped(named)}, not this stock's chance.</p>"));

        return body.ToString();
    }
}
