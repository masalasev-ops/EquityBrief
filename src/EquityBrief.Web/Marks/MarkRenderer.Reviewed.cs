using System.Text;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// Where the pick itself stands beside the past cases like it: not recorded yet, which is also what a card says that was handed no
// answer; still to close, whether it waits to be bought or is held; closed; its order ended without a buy; or no order placed on it.
public enum PickStands
{
    NotRecorded,
    Open,
    Closed,
    Unbought,
    NotOrdered,
}

// What the reviewer stored for a pick: the past cases like it that closed before its night, those that ended well and their mean
// per $1 risked, none where too few did; the readings they were matched on; the plan they were run under in the line's words,
// none where they were run under their setup's own settings; and the pick's own result per $1 risked once it closed, with the
// session it closed on, or the session its order ended on without a buy.
public sealed record PickReviewView(int? Cases, int? Reached, double? Mean, IReadOnlyList<string> MatchedOn, string? Plan, double? Real, DateOnly? ClosedOn)
{
    // A book's holding, matched among its book's past holdings and judged in points a month against the index's stocks.
    public bool Book { get; init; }

    // The mean of what the past cases like each of the night's random picks made under the same plan, none where the reviewer
    // drew none; drawn on the AI stock picker's card.
    public double? Random { get; init; }

    // How a past case was counted as one that ended well, in the line's words.
    public string Ended { get; init; } = Reviewer.ReachedTheTakeProfit;

    public PickStands Stands { get; init; }

    // The view with what its account made of the pick, from the one read of each order's state, its result worked from its prices
    // alone as every page works it; an account holding no order for it placed none.
    // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
    public PickReviewView AsOrdered(OrderStatus? order) => order switch
    {
        null => this with { Stands = PickStands.NotOrdered },
        { Kind: OrderStatus.NotRecorded } => this with { Stands = PickStands.NotRecorded },
        { Kind: OrderStatus.Sold } => this with { Stands = PickStands.Closed, Real = TradeWords.PerDollar(order), ClosedOn = order.On },
        { Unbought: true } => this with { Stands = PickStands.Unbought, ClosedOn = order.EndedOn },
        _ => this with { Stands = PickStands.Open },
    };
}

public sealed partial class MarkRenderer
{
    // The reviewer's stored line in the card's one section of setups most like
    // the pick, the readings matched on under a fold, and what became of the pick itself beside it, under the setup's heading
    // and never as the stock's own.
    // see: The reviewer matches each pick among the past cases like it that closed before its night, and a seeded draw of the night's members the same way
    public static string ReviewedPart(PickReviewView reviewed, string named)
    {
        var expected = reviewed.Cases is { } cases && reviewed.Reached is { } reached && reviewed.Mean is { } mean ? new Expectation(cases, reached, mean) : null;
        var line = reviewed.Book ? Reviewer.BookLine(expected) : Reviewer.Line(expected, reviewed.Plan ?? Reviewer.TheSetup, reviewed.Ended);
        var body = new StringBuilder();

        // A book's holding: what its book's past holdings like it did, under the book's heading, with no result of its own
        // beside it, which its book's card draws.
        // see: A book's holdings are matched among its past holdings like a pick and judged in points a month against the index's stocks
        if (reviewed.Book)
        {
            body.Append(Formatted($"<p class=\"card-review\" data-cases=\"{(expected?.Cases.ToString(Invariant) ?? "none")}\" data-book=\"true\">{Escaped(line)}</p>"));

            if (reviewed.MatchedOn.Count > 0)
            {
                body.Append(Formatted($"<details class=\"fold card-push\"><summary>The readings the past holdings were matched on</summary><div class=\"fold-b\"><p class=\"card-note\">Matched on {Counted(reviewed.MatchedOn.Count, "reading", "readings")}: {Escaped(ReadingWords.Of(reviewed.MatchedOn))}.</p></div></details>"));
            }

            return body.Append(Formatted($"<p class=\"card-caution\">These are past holdings like this one on the {Escaped(named)}, not this stock's chance.</p>")).ToString();
        }

        body.Append(Formatted($"<p class=\"card-review\" data-cases=\"{(expected?.Cases.ToString(Invariant) ?? "none")}\" data-real=\"{(reviewed.Real is { } held ? held.ToString("R", Invariant) : "none")}\">{Escaped(line)}</p>"));
        body.Append(Formatted($"<p class=\"card-review-real\" data-stands=\"{reviewed.Stands.ToString().ToLowerInvariant()}\">{OwnLine(reviewed, expected)}</p>"));

        // Random picks of the same night under the same plan, matched the same way, so the pick reads as better or worse than
        // random by history.
        // see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
        if (reviewed.Random is { } random)
        {
            body.Append(Formatted($"<p class=\"card-review-random\" data-random=\"{random.ToString("R", Invariant)}\">Random picks, {Escaped(EquityBrief.Core.Judge.PickerReviewed.DrawWords)} of the {Escaped(named)}, under the same plan and matched the same way, made {PerDollarRisked(random)} per $1 risked on average by their past cases after trading costs.</p>"));
        }

        if (reviewed.MatchedOn.Count > 0)
        {
            body.Append(Formatted($"<details class=\"fold card-push\"><summary>The readings the past cases were matched on</summary><div class=\"fold-b\"><p class=\"card-note\">Matched on {Counted(reviewed.MatchedOn.Count, "reading", "readings")}: {Escaped(ReadingWords.Of(reviewed.MatchedOn))}.</p></div></details>"));
        }

        body.Append(Formatted($"<p class=\"card-caution\">These are past cases like this one on the {Escaped(named)}, not this stock's chance.</p>"));

        return body.ToString();
    }

    static string PerDollarRisked(double value) => EquityBrief.Core.SignedFigure.Loss(value, EquityBrief.Core.SignedFigure.Cents);

    // What became of the pick itself, beside its past cases: its result is worked from its prices alone and theirs has its trading
    // costs taken off, and each says so.
    // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
    static string OwnLine(PickReviewView reviewed, Expectation? expected)
    {
        var on = reviewed.ClosedOn is { } day ? " on " + day.ToString("d MMM yyyy", Invariant) : string.Empty;

        return reviewed.Stands switch
        {
            PickStands.Open => "This pick has not closed yet; what it comes to stands here beside the past cases once it closes.",
            PickStands.Closed when reviewed.Real is { } real =>
                $"This pick closed{on}: it came to {PerDollarRisked(real)} per $1 risked before trading costs"
                + (expected is { } held ? $", against the {PerDollarRisked(held.Mean)} the past cases like it made on average after them." : "."),
            PickStands.Closed => $"This pick closed{on}.",
            PickStands.Unbought => $"This pick's order ended without a buy{on}, so it has no result of its own.",
            PickStands.NotOrdered => "Its setup's account placed no order on this pick, so it has no result of its own.",
            _ => "What became of this pick is not recorded yet.",
        };
    }
}
