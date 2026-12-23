namespace EquityBrief.Core.OrderNews;

// One kind of bad company news the question may name: the key the model answers with, what it covers as the question says it, and
// whether a story of it stops a buy.
public sealed record OrderNewsKind(string Key, string Covers, bool Stops = true);

// The fixed list of what may have happened to a company that explains a fall in its price or makes buying it now worse. An
// analyst's cut is an opinion about the company and nothing that happened to it, so it is shown and stops no buy.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public static class OrderNewsKinds
{
    public const string Analyst = "analyst";

    public const string Other = "other";

    // What the model answers where nothing of the list is reported.
    public const string None = "none";

    public static IReadOnlyList<OrderNewsKind> All { get; } =
    [
        new("results", "it reported results, or gave a forecast, short of what was expected"),
        new("forecast", "it cut or withdrew its own forecast"),
        new("shares", "it sold or offered new shares, or debt that can turn into shares"),
        new("legal", "an investigation, a lawsuit, a recall, a fine or a ban"),
        new("lost", "it lost a customer, a contract, an approval or a product"),
        new("executive", "a senior executive left or was removed without notice"),
        new("accounts", "it filed its accounts late, or has to correct accounts it had filed"),
        new("dividend", "it cut or stopped its dividend"),
        new("deal", "a deal of its failed, or it paid too much for one"),
        new("credit", "its credit rating was cut"),
        new(Analyst, "an analyst cut its rating or its price target", Stops: false),
        new(Other, "another event at the company that explains a fall in its price or makes buying its shares now worse"),
    ];

    public static IReadOnlyList<string> Keys { get; } = [.. All.Select(kind => kind.Key), None];

    public static OrderNewsKind? Of(string? key) => All.FirstOrDefault(kind => string.Equals(kind.Key, key, StringComparison.Ordinal));

    // Whether a story of a kind stops a buy: every kind of the list but the one that is an opinion.
    public static bool Stops(string? key) => Of(key) is { Stops: true };
}
