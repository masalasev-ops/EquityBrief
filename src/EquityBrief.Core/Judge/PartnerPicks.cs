using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Judge;

// One of the trained partner's picks of a night: its place among the index's members by the partner's score, the stock and
// its score.
public sealed record PartnerPick(int Rank, string Ticker, double Score);

// The trained partner as an account of its own: each night code scores every member of the index with the partner's stored
// fit on the night's readings and takes the top 5, bought within the picker's range and sold under the 2-week plan taking
// profit on the whole at 2 times the risk, the stop 2 typical daily moves under the price paid. It is no rule, is shown no
// model's words and places no rules' trade.
// see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
public static class PartnerPicks
{
    public const int Count = 5;

    public const string Hold = "2 weeks";

    public const string Shape = JudgeMenu.Whole;

    public const double StopMoves = 2;

    public const string AccountName = "The trained partner";

    // The night's top 5 by the partner's score, highest first and a tie by the stock's symbol; a member a reading the fit weighs
    // is not held for is not scored.
    public static IReadOnlyList<PartnerPick> Top(IScoreModel model, IEnumerable<(string Ticker, IReadOnlyList<double?> Readings)> members) =>
    [
        .. members
            .Select(member => (member.Ticker, Score: model.Score(member.Readings)))
            .Where(scored => scored.Score is not null)
            .OrderByDescending(scored => scored.Score!.Value)
            .ThenBy(scored => scored.Ticker, StringComparer.Ordinal)
            .Take(Count)
            .Select((scored, at) => new PartnerPick(at + 1, scored.Ticker, scored.Score!.Value)),
    ];

    // Whether the AI stock picker's account does better than the partner's: a verdict only once each side has closed the firm
    // count of trades the scoreboard waits for, then the higher mean result per $1 risked, and not told apart before it or on
    // a tie.
    public static string AgainstThePartner(JudgeScoreboard picker, JudgeScoreboard partner) =>
        picker.Closed < JudgeScore.Firm || partner.Closed < JudgeScore.Firm || picker.PerDollar is not { } own || partner.PerDollar is not { } theirs
            ? JudgeScore.NotToldApart
            : own > theirs ? JudgeScore.Better
            : own < theirs ? JudgeScore.Worse
            : JudgeScore.NotToldApart;
}
