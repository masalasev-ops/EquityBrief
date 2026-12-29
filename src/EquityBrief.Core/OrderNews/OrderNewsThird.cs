using System.Text.Json;
using System.Text.Json.Nodes;

namespace EquityBrief.Core.OrderNews;

// What the model answered at its third look at a story: whom the sentence is about, as the text writes it, and each fact it was
// asked for, in the one word of its list.
public sealed record ThirdAnswer(string Whom, IReadOnlyDictionary<string, string> Says)
{
    public bool Is(string field, string word) => Says.TryGetValue(field, out var said) && string.Equals(said, word, StringComparison.Ordinal);

    public string? Of(string field) => Says.GetValueOrDefault(field);

    // The answer as its row holds it, and read back from it.
    public string ToJson() => new JsonObject([new(OrderNewsThird.Whom, Whom), .. Says.Select(one => KeyValuePair.Create<string, JsonNode?>(one.Key, one.Value))]).ToJsonString(Json);

    public static ThirdAnswer FromJson(string json)
    {
        var read = JsonSerializer.Deserialize<Dictionary<string, string>>(json, Json) ?? throw new FormatException("A stored third look holds nothing.");

        return new ThirdAnswer(
            read.GetValueOrDefault(OrderNewsThird.Whom) ?? throw new FormatException("A stored third look names nobody its sentence is about."),
            read.Where(one => one.Key != OrderNewsThird.Whom).ToDictionary(one => one.Key, one => one.Value, StringComparer.Ordinal));
    }

    static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}

// The third look, put to each story both looks before it held of a kind that stops a buy, over its whole numbered text: whom the
// sentence is about, and then what the text states, each fact a field of its own answered in one word of a short list. No field
// asks whether the news is bad, how much it weighs or whether to buy; code decides that from the facts, the story's own day and
// what the shares did on it.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public static class OrderNewsThird
{
    public const string Whom = "whom";
    public const string When = "when";
    public const string Claim = "claim";
    public const string What = "what";
    public const string Goes = "goes";
    public const string Earnings = "earnings";
    public const string Sales = "sales";
    public const string Forecast = "forecast";

    // When what the sentence says happened.
    public const string Old = "old";
    public const string NotYet = "not yet";

    public const string Yes = OrderNewsQuestion.Yes;
    public const string No = OrderNewsQuestion.No;
    public const string CannotTell = OrderNewsQuestion.CannotTell;

    // What a text says of its company's earnings, its sales and its own forecast.
    public const string Under = "under";
    public const string Lowered = "lowered";
    public const string Withdrawn = "withdrawn";
    public const string NotSaid = "not said";

    // What a sale of shares or of debt is, who a case is brought against, when an executive goes, and what else happened.
    public const string ForCash = "cash";
    public const string Convertible = "convertible";
    public const string Against = "against";
    public const string AtOnce = "at once";
    public const string Inquiry = "inquiry";
    public const string Harm = "harm";

    // The longest name an answer may give for whom a sentence is about.
    const int LongestName = 80;

    // One fact asked for: its field, how it is asked, and each word it may be answered in with what the word says.
    sealed record Fact(string Name, string Asks, IReadOnlyList<(string Word, string Says)> Words);

    const string Whole = "is what the text says of [company] and of nobody else, read from the whole text, and is one of:";

    static readonly Fact Happened = new(When, "is one of:",
    [
        ("recent", "it happened or was announced shortly before this text was written, or the text does not say that it is older"),
        (Old, "the text itself shows that it happened weeks, months or years before, by a date, a quarter gone by or words such as last year"),
        (NotYet, "it has not happened, and is a risk, a possibility or somebody's view"),
    ]);

    static readonly Fact Claimed = new(Claim, "is one of:",
    [
        (Yes, "the text says exactly that of [company]"),
        (No, "it says something else or something milder"),
        (CannotTell, "it does not say enough"),
    ]);

    static readonly IReadOnlyList<(string Word, string Says)> AgainstExpected =
    [
        (Under, "the text says it was under what was expected, such as an estimate or a forecast"),
        ("over", "the text says it was over what was expected, or in line with it"),
        ("fell", "the text says only that it fell from an earlier period, and sets it against nothing expected"),
        (NotSaid, "none of these, or the text says it only of one division, region or product"),
    ];

    static readonly IReadOnlyList<Fact> Shortfall =
    [
        new(Earnings, "is the whole company's profit or earnings a share for the period it reported, and is one of:", AgainstExpected),
        new(Sales, "is the whole company's sales or revenue for that period, and is one of:", AgainstExpected),
        new(Forecast, "is its own forecast of its sales, its earnings, its margin or its cash, and is one of:",
        [
            (Lowered, "it lowered a forecast it had given before, whether or not it raised another"),
            (Under, "it lowered none, and a forecast it gave is under what was expected"),
            ("down", "it forecasts that a figure will fall from an earlier period, and the text sets that against nothing expected and nothing it had forecast before"),
            (Withdrawn, "it withdrew its forecast because it is being bought or is merging"),
            ("fine", "it raised or kept its forecasts, or gave them in line with what was expected or over it"),
            (NotSaid, "the text gives no forecast that [company] itself made"),
        ]),
    ];

    static readonly IReadOnlyList<Fact> Sale =
    [
        Happened,
        new(What, Whole,
        [
            (ForCash, "it is selling new shares of its own for cash, or set up a programme to"),
            (Convertible, "it is selling debt that can turn into its shares"),
            ("purchase", "it is paying for another company with its own shares"),
            ("loan", "it is selling plain notes or bonds, or taking a loan, that cannot turn into its shares"),
            ("holders", "its holders are selling shares they already have"),
            ("none", "none of these"),
        ]),
    ];

    static readonly IReadOnlyList<Fact> Case =
    [
        Happened,
        new(What, Whole,
        [
            (Against, "a lawsuit, an investigation, a recall or a ban against it or its products was filed, opened, ordered or let go on, or it was fined"),
            ("paid", "it agreed to pay to end a case or an investigation against it"),
            ("ended", "a case or an investigation against it was dropped, dismissed or won by it"),
            ("its own", "it brings the case itself, or is paid by others"),
            ("advert", "a law firm looks for its shareholders to join a case"),
            ("none", "none of these, or a case against another company or its industry"),
        ]),
    ];

    static readonly IReadOnlyList<Fact> Departure =
    [
        new(Goes, Whole,
        [
            (AtOnce, "a chief executive, a finance chief or another of its most senior executives left or was removed at once or within days of the news, or goes with only an interim successor named"),
            ("later", "one of its most senior executives will go weeks or months after the news, or retires as planned"),
            ("below", "only a member of its board, or somebody below its most senior executives, goes, or an executive of its moves to another post in it"),
            ("none", "none of these, or it happened at another company"),
        ]),
    ];

    static readonly IReadOnlyList<Fact> Event =
    [
        Happened,
        new(What, Whole,
        [
            (Inquiry, "a regulator, a court or the police look into it or its products"),
            (Harm, "something else happened at the company itself that harms its business, such as an accident, a strike, a breach of its systems or a product that failed"),
            ("none", "nothing happened at the company itself, or only its share price moved, or the text gives somebody's view"),
        ]),
    ];

    // What a story of a kind the text can only say or not say is held to, in the kind's strict words.
    static readonly IReadOnlyDictionary<string, string> Claims = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [OrderNewsKinds.Lost] = "it lost a customer, a contract, an approval or a product it already had",
        [OrderNewsKinds.Accounts] = "it filed its accounts late, or has to correct accounts it had filed",
        [OrderNewsKinds.Dividend] = "it cut or stopped its own dividend",
        [OrderNewsKinds.Deal] = "a deal of its failed, or it paid too much for one",
        [OrderNewsKinds.Credit] = "its own credit rating was cut",
    };

    static IReadOnlyList<Fact> Facts(string kind) => kind switch
    {
        OrderNewsKinds.Results or OrderNewsKinds.Forecast => Shortfall,
        OrderNewsKinds.Shares => Sale,
        OrderNewsKinds.Legal => Case,
        OrderNewsKinds.Executive => Departure,
        OrderNewsKinds.Other => Event,
        _ when Claims.ContainsKey(kind) => [Happened, Claimed],
        _ => throw new ArgumentException($"A story of the kind {kind} is put to no third look.", nameof(kind)),
    };

    // The words of a kind's third look at the sentence its first named.
    public static string Instruction(string kind, int sentence)
    {
        var facts = Facts(kind);
        var results = ReferenceEquals(facts, Shortfall);

        return OrderNewsQuestion.Opening
            + (Claims.TryGetValue(kind, out var claim)
                ? FormattableString.Invariant($"The claim, said to rest on sentence [{sentence}]: {claim}.\n\n")
                : FormattableString.Invariant($"The sentence it rests on is [{sentence}].\n\n"))
            + $"Answer with a JSON object holding exactly {Number(facts.Count + 1)} fields, in this order and nothing else."
            + (results ? " The last three are read from the whole text and say what it tells of [company] and of nobody else." : string.Empty)
            + "\n\"" + Whom + "\" "
            + (results ? FormattableString.Invariant($"is the company whose results or forecast sentence [{sentence}] gives, written as the text writes it: [company], or another company's own name.")
                : kind == OrderNewsKinds.Executive ? "is the company the sentence says it happened to, written as the text writes it, such as [company], or another company's own name."
                : "is the one company, industry or market that sentence says it happened to, written as the text writes it, such as [company], or another company's own name.")
            + string.Concat(facts.Select(fact => $"\n\"{fact.Name}\" {fact.Asks}" + string.Concat(fact.Words.Select(word => $"\n  \"{word.Word}\": {word.Says}."))));
    }

    public static JsonObject Schema(string kind) => OrderNewsQuestion.Object(
    [
        (Whom, new JsonObject { ["type"] = "string", ["maxLength"] = LongestName }),
        .. Facts(kind).Select(fact => (fact.Name, OrderNewsQuestion.Listed(fact.Words.Select(word => word.Word)))),
    ]);

    // The third look's answer read by code, or why it could not be: every field asked for stands, each in a word of its own list.
    public static (ThirdAnswer? Answer, string? Cause) Read(string kind, string? content, string? finish)
    {
        if (OrderNewsQuestion.Parsed(content, finish) is not ({ } read, null))
        {
            return (null, OrderNewsQuestion.Parsed(content, finish).Cause);
        }

        var says = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var fact in Facts(kind))
        {
            if (OrderNewsQuestion.Word(read, fact.Name) is not { } said || !fact.Words.Any(word => word.Word == said))
            {
                return (null, OrderNewsQuestion.OutsideTheList);
            }

            says[fact.Name] = said;
        }

        return OrderNewsQuestion.Written(read, Whom) is { } whom ? (new ThirdAnswer(whom, says), null) : (null, OrderNewsQuestion.OutsideTheList);
    }

    static string Number(int fields) => fields switch
    {
        2 => "two",
        3 => "three",
        4 => "four",
        _ => throw new ArgumentOutOfRangeException(nameof(fields)),
    };
}
