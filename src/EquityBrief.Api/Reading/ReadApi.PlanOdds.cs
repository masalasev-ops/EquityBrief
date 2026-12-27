using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// How each card's plan tends to end as the plan odds step wrote it, keyed by its index, night, family and stock; and each card
// stock's typical daily move on its night as the entry check stored it, from which a card the step has not reached yet works
// its plan in typical moves, its distances, its random bar and where it would usually end at random.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
// see: A plan card draws its distances and random bar from the night's own rows before its past setups are worked
public sealed record PlanOddsHeld(IReadOnlyDictionary<(string Index, DateOnly Night, string Family, string Ticker), PlanOddsView> Held)
{
    public static PlanOddsHeld None { get; } = new(new Dictionary<(string, DateOnly, string, string), PlanOddsView>());

    // Each card stock's typical daily move on its night, by night and stock.
    public IReadOnlyDictionary<(DateOnly Night, string Ticker), double> Typical { get; init; } = new Dictionary<(DateOnly, string), double>();

    // Whether a card the step has not reached works its own plan here: only where the odds were read for a page the operator
    // reads, never for the read-only copy or an export, which are handed none.
    public bool Works { get; init; }

    // The candidate register, off which a card naming no time limit is read over the most sessions its index's live rule holds.
    // see: The Fundamentals card reads its plan over the rule's most sessions held, for the card alone
    public IReadOnlyList<CandidateRow> Register { get; init; } = [];

    public PlanOddsView? For(string index, DateOnly night, string family, string ticker) =>
        Held.GetValueOrDefault((index, night, family, ticker));

    // A card's odds: the step's row where it wrote one, saying the days its rule holds where the row was worked over others, else
    // the card's plan in its night's typical moves with its past setups still to be worked; none where the plan sets no stop or
    // time limit or the night stored no typical move.
    // see: A card whose odds were worked over other days than its rule holds says both, and its stored row stays
    public PlanOddsView? For(string index, DateOnly night, string family, string ticker, string? plan, decimal? close, decimal? stop, decimal? target, int? cap)
    {
        var ruleHolds = RuleRegister.CardTimeLimit(family, index, night, Register);

        if (For(index, night, family, ticker) is { } stored)
        {
            return PlanOdds.TimeLimitOf(plan, cap, ruleHolds) is { } days && days != stored.Sessions ? stored with { RuleHolds = days } : stored;
        }

        return Works && close is { } tonight
            && PlanOdds.PlanOf(plan, tonight, stop, target, cap, Typical.TryGetValue((night, ticker), out var move) ? move : null, ruleHolds) is { Typical: { } typical } placed
            && PlanOdds.MovesOf(placed.Buy, placed.Stop, placed.Take, typical) is { } moves
                ? Unworked(PlanOddsView.Unworked(typical, moves.Stop, moves.Take, placed.Cap), index)
                : null;
    }

    static PlanOddsView Unworked(PlanOddsView plan, string index) =>
        OldResults.WaitsByHand(index) ? plan.TakenOff(OldResults.NoneYet) : plan;

    // A book's buy on its night, by the stop and take-profit its card placed from the close it was chosen at; none where its
    // family sets no time limit, as a book selling at its reshuffle.
    // see: The Fundamentals card reads its plan over the rule's most sessions held, for the card alone
    public PlanOddsView? For(string index, DateOnly night, PlanlessBuyView buy) =>
        For(index, night, buy.Family, buy.Ticker, null, buy.Buy, buy.Stop, buy.TakeProfit?.Price, null);
}

public sealed partial class ReadApi
{
    const string PlanOddsRead = @"
        SELECT index_code, session_date, family, ticker, typical_move, stop_moves, take_moves, sessions, cases, took, timed, stopped, mean,
               end_median, end_low, end_high
        FROM plan_odds
        ORDER BY pass;";

    const string CardTypicalRead = @"
        SELECT entry.ticker, entry.session_date, entry.typical_day
        FROM (SELECT DISTINCT ticker, session_date FROM decision_card) AS card
        JOIN entry_reading AS entry ON entry.ticker = card.ticker AND entry.session_date = card.session_date
        WHERE entry.typical_day IS NOT NULL AND entry.typical_day > 0;";

    // What the past cases like each pick of an index made on average per $1 risked after costs and how many they were, as the step
    // last worked them, by the family, the night and the stock.
    // see: The open trades are drawn between their stops and take-profits, and one with no stored odds counts at its price now
    public async Task<IReadOnlyDictionary<(string Family, DateOnly Listed, string Ticker), (double? Mean, int Cases)>> OddsOnAsync(string index)
    {
        var odds = new Dictionary<(string, DateOnly, string), (double?, int)>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT family, session_date, ticker, mean, cases FROM plan_odds WHERE index_code = $index ORDER BY pass;";
        command.Parameters.AddWithValue("$index", index);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            odds[(reader.GetString(0), Day(reader.GetString(1)), reader.GetString(2))] = (reader.IsDBNull(3) ? null : reader.GetDouble(3), reader.GetInt32(4));
        }

        return odds;
    }

    // Every card's odds the step wrote, and each card stock's typical daily move on its night.
    public async Task<PlanOddsHeld> PlanOddsAsync()
    {
        var odds = new Dictionary<(string, DateOnly, string, string), PlanOddsView>();
        var typical = new Dictionary<(DateOnly, string), double>();

        await using var connection = Open();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PlanOddsRead;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                odds[(reader.GetString(0), Day(reader.GetString(1)), reader.GetString(2), reader.GetString(3))] = new PlanOddsView(
                    reader.GetDouble(4),
                    reader.GetDouble(5),
                    reader.IsDBNull(6) ? null : reader.GetDouble(6),
                    reader.GetInt32(7),
                    reader.GetInt32(8),
                    reader.GetInt32(9),
                    reader.GetInt32(10),
                    reader.GetInt32(11),
                    reader.IsDBNull(12) ? null : reader.GetDouble(12))
                {
                    Ends = reader.IsDBNull(13) || reader.IsDBNull(14) || reader.IsDBNull(15) ? null : (reader.GetDouble(13), reader.GetDouble(14), reader.GetDouble(15)),
                };
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = CardTypicalRead;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                typical[(Day(reader.GetString(1)), reader.GetString(0))] = reader.GetDouble(2);
            }
        }

        return new PlanOddsHeld(odds) { Typical = typical, Works = true, Register = await RegisteredCandidatesAsync() };

        static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
