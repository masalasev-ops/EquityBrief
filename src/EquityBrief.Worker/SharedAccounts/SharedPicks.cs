using System.Text.Json;
using System.Text.Json.Serialization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Readings;

namespace EquityBrief.Worker.SharedAccounts;

// One part of a trade sold while the rest was held, as the accounts count it.
public sealed record SharedPart(DateOnly On, decimal Price, decimal Sold, bool Raises);

public sealed record SharedClose(DateOnly Session, decimal Close);

// One order a strategy's past walk placed: its stock and the night that listed it; where it bought, the prices and the days an
// account trades it at and its parts; why it is no trade where it is none; its strategy's own ranking, its stock's rise over the
// six months before it bought and its industry; and its lead over the index's other stocks in dollars a share, none where its walk
// measured none.
public sealed record SharedPick(
    string Ticker,
    DateOnly Listed,
    DateOnly? Bought,
    decimal? Buy,
    decimal? Stop,
    DateOnly? Ended,
    decimal? Sale,
    int Place,
    int? Holdings,
    bool AtTheOpen,
    string? NoTrade,
    double? Order,
    double? ThenBy,
    double? Rise,
    string? Industry,
    double? Lead,
    IReadOnlyList<SharedPart> Parts)
{
    // What its first take-profit would gain over what its stop would lose at the price it paid, how many typical daily moves the open
    // it bought at stood under the price ordered, and the same holding ordered one, two and three weeks later, none for a strategy
    // that does not reshuffle.
    // see: Four trade checks are tested on the shared accounts at three settings each at most, and none goes live without the operator's yes
    public double? Reward { get; init; }

    public double? Under { get; init; }

    public IReadOnlyList<SharedPick>? Later { get; init; }

    // Whether its strategy sells at the next open after the close that decides a sale, so the sale is paid in at that open, and the
    // close that decided it, which is where it sold where its stock never opened again.
    // see: Fundamentals sells at the next open after the close that decides it
    public bool AtTheNextOpen { get; init; }

    public DateOnly? Decided { get; init; }

    // The trade an account takes, at a cost more a share where one is given; none for an order that is no trade.
    public PaperTrade? Trade(decimal more = 0m) =>
        Bought is not { } bought || Buy is not { } buy ? null
        : new PaperTrade(Ticker, bought, buy, Stop, Ended, Sale, buy * more, Place, BookHoldings: Holdings, Listed: Listed, FiredOn: Decided)
        {
            Parts = [.. Parts.Select(part => new PartSale(part.On, part.Price, part.Sold, part.Raises))],
            AtTheNextOpen = AtTheNextOpen,
        };
}

// One strategy's years to 2018 or from 2019: its sessions, its orders and each held stock's closes; what its own past account ended
// with and how many trades it bought, which the shared walk under the accounts' own order of the day must come out at; or why the
// years were not walked.
public sealed record SharedHalf(
    string Half,
    string? Why,
    IReadOnlyList<DateOnly> Sessions,
    IReadOnlyList<SharedPick> Picks,
    IReadOnlyDictionary<string, IReadOnlyList<SharedClose>> Closes,
    decimal? Known,
    int? KnownTrades);

// One running strategy: its rule, the sessions its trades are given to end in, the chance of luck of its past results worked now and
// the one the store held with the run that worked it, and its two halves.
public sealed record SharedStrategy(
    string Family,
    string Rule,
    int Cap,
    double? Chance,
    int Blocks,
    double? ChanceStored,
    string? ChanceRun,
    IReadOnlyList<SharedHalf> Halves);

// Every order the running strategies of one index would have placed, kept in one file, so the shared account is walked again without
// the store and by any other program.
// see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
public sealed record SharedPicks(
    string Index,
    DateOnly Through,
    DateTimeOffset WorkedAt,
    string Fund,
    IReadOnlyList<SharedClose> FundCloses,
    IReadOnlyList<DateOnly> Calendar,
    IReadOnlyList<SharedStrategy> Strategies)
{
    // Each stock's industries as it stood in them, by the day each began.
    public IReadOnlyDictionary<string, IReadOnlyList<IndustryFrom>>? Industries { get; init; }

    // The order the strategies take turns in.
    public static IReadOnlyList<string> Turns { get; } =
        [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, HeavyweightRule.Name, QualityRule.Name, ImprovingRule.Name];

    // A ranking may be endless, which a strategy gives a stock it reads nothing of so it stands last, and is kept as it is.
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public static async Task WriteAsync<T>(string path, T held, CancellationToken cancellation)
    {
        await using var file = File.Create(path);
        await JsonSerializer.SerializeAsync(file, held, Json, cancellation);
    }

    public static async Task<SharedPicks> ReadAsync(string path, CancellationToken cancellation)
    {
        await using var file = File.OpenRead(path);

        return await JsonSerializer.DeserializeAsync<SharedPicks>(file, Json, cancellation)
            ?? throw new InvalidOperationException("the file of picks holds nothing");
    }
}
