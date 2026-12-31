using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace EquityBrief.Core.News;

// A story's label as the store keeps it: its kind, its direction for the company, and what the story says of it, none where the
// model gave no words or gave a figure in them.
public sealed record NewsLabel(string Kind, string Direction, string? Reason);

// What the model answered of one story and one company: whose news it is, and its label where it is the company's.
public sealed record NewsAnswer(string About, NewsLabel Label);

// The question each stored news story is asked of the local model: whose news it is, and only then what it says of the company, its
// kind and its direction. It is versioned, so a label records the question it was given, and a changed question is a new version that
// asks again. What the story says is shown to the reader and every number in prose must exist in the facts file, so words holding a
// digit are not kept and the label stands without them. The answer's fields and their fixed lists are held by the schema the local
// model answers in.
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
// see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own
public static partial class NewsInstruction
{
    public const int Version = 3;

    // The version the paid labeller wrote every one of its labels under, which a comparison against the paid labels reads them under.
    public const int PaidVersion = 1;

    // The lane and the section a label's call is recorded under, which the feeds read to shape the answer.
    public const string Lane = "news";
    public const string Section = "news label";

    public static bool IsLabel(string section) => string.Equals(section, Section, StringComparison.Ordinal);

    // The nine kinds a story is answered with, each with the name the first version stored it by and what the question says it covers.
    public static readonly (string Key, string Name, string Covers)[] KindsWritten =
    [
        ("results", "results", "the company has just reported a quarter's or a year's results"),
        ("guidance", "guidance", "the company has just given or changed its own forecast"),
        ("product", "product", "a product, a service, a customer's contract or an approval of a product"),
        ("legal", "legal or regulatory", "a lawsuit, an investigation, a fine, or a government's or a regulator's act"),
        ("deal", "deal", "a business or a stake bought or sold, a merger or a partnership"),
        (Analyst, "analyst change", "a bank, a broker or a research firm has just changed its rating or its price target of the shares"),
        ("management", "management", "an executive or a director comes, goes or changes post"),
        (Opinion, "opinion or promotional", "a writer or an analyst weighs the shares, their price, their prospects or the company, lists or compares them, or a computed rank or a fair value is given, whatever results or forecast it leans on"),
        ("other", "other", "anything else that happened, as its shares rising or falling, money raised, a plant, a breakdown or an attack on its systems"),
    ];

    public static readonly string[] Kinds = [.. KindsWritten.Select(kind => kind.Key)];

    // The kind whose story is asked the second question, and the two it is stored as where an analyst did change something.
    public const string Analyst = "analyst";
    public const string Rating = "rating";
    public const string Target = "target";

    // The kind whose direction is someone's view rather than an event, which the pages set apart.
    public const string Opinion = "opinion";

    // A stored kind as its key: the first version's labels stored the readable names, and a key stands as itself.
    public static string KeyOf(string kind) =>
        KindsWritten.FirstOrDefault(written => string.Equals(written.Name, kind, StringComparison.Ordinal)) is { Key: { } key } ? key : kind;

    // What a label says happened, in the words the pages draw.
    public static string NameOf(string kind, string? direction = null) => (KeyOf(kind), direction) switch
    {
        ("guidance", _) => "its own forecast",
        ("product", _) => "a product or a contract",
        ("legal", _) => "legal or regulatory",
        ("deal", _) => "a deal",
        (Rating, "negative") => "an analyst cut its rating",
        (Rating, "positive") => "an analyst raised its rating",
        (Target, "negative") => "an analyst cut its price target",
        (Target, "positive") => "an analyst raised its price target",
        (Rating or Target or Analyst, _) => "an analyst's change",
        ("management", _) => "a change of management",
        (Opinion, _) => "opinion or promotional",
        ("other", _) => "other news",
        var (key, _) => key,
    };

    public static bool IsOpinion(string? kind) => kind is not null && string.Equals(KeyOf(kind), Opinion, StringComparison.Ordinal);

    // The opinion kind as every version stored it, which a query leaves out by.
    public static readonly string[] OpinionStored = [Opinion, "opinion or promotional"];

    public static readonly string[] Directions = ["positive", "negative", "neutral"];

    // The causes an answer is kept as unreadable with. A digit in the reason and more than one sentence are the older versions' alone.
    public const string NotJson = "not JSON";
    public const string WhoseOutsideTheSet = "whose news outside the set";
    public const string KindOutsideTheSet = "a kind outside the set";
    public const string DirectionOutsideTheSet = "a direction outside the set";
    public const string DigitInTheReason = "a digit in the reason";
    public const string NotOneSentence = "not one sentence";
    public const string CutOff = "cut off at the budget";
    public const string Refused = "refused by the model";

    // Why a story could not be labelled, as its page says it.
    // see: A story the labeller read and could not label says so with why, and the proof passes a page that states it
    public static string WhyNotLabelled(string? cause) => cause switch
    {
        NotJson => "the model's answer could not be read",
        WhoseOutsideTheSet => "the model did not say whose news it is",
        KindOutsideTheSet => "the model named a kind of story outside the nine",
        DirectionOutsideTheSet => "the model named a direction outside the three",
        DigitInTheReason => "the model's reason kept a figure, and a label's reason may hold none",
        NotOneSentence => "the model's reason was not one sentence",
        CutOff => "the model's answer ran past its length limit",
        Refused => "the model refused it",
        _ => cause ?? "the labeller gave no cause",
    };

    public static readonly string[] Causes = [NotJson, WhoseOutsideTheSet, KindOutsideTheSet, DirectionOutsideTheSet, DigitInTheReason, NotOneSentence, CutOff, Refused];

    // How many characters of an article's text are stored, and how many the question sends.
    public const int TextCharacters = 8000;
    public const int SentCharacters = 1500;

    // The most characters the answer says of the company in.
    public const int SaysCharacters = 160;

    // What the model says of a company its story says nothing of.
    const string NamedOnly = "named only";

    public static readonly string System = string.Join("\n",
        "You are given the title and the opening of one news story and the name of one listed company that its publisher tagged it with. Say whether the story is that company's own news, and what it says of the company.",
        "",
        "Answer with a JSON object holding exactly four fields, in this order and nothing else.",
        $"\"says\" is what the story says of that company, in at most fifteen words and no figure, or \"{NamedOnly}\" where it says nothing of it.",
        $"\"about\" is one of: {string.Join("; ", WhoseNews.Answers)}.",
        $"\"kind\" is one of: {string.Join(", ", Kinds)}.",
        $"\"direction\" is one of: {string.Join(", ", Directions)}.",
        "",
        "Say its news where the story is about the company, its shares, its products or its people, or says something the company did or that happened to it, alone or beside other companies, in the title or in the text. A story that weighs whether its shares are worth buying is its news, and so is one that lists it among a few shares worth buying, one that compares it with another company, and one of what it did that moved another company's shares.",
        "Say only named where the story is about another company, person, product, industry or market and names this company without news of it: as a customer, a supplier, a rival, an example or a platform another company's product runs on; as one of the players in a market research report; as the firm of an analyst, an adviser, an investor or a lender who speaks of someone else or of a market; as the host of a conference; as the owner or sponsor of a fund that is what the story is about, even where the fund carries its name; as a former employer; or as one of a list of shares that moved with the whole market.",
        "Say another company of the same name or ticker where the name or the ticker in the story is that of a different company from the one given.",
        "",
        "The kind is what the story reports of the company, and not a subject it only discusses:",
        string.Join("\n", KindsWritten.Select(kind => $"{kind.Key}: {kind.Covers}.")),
        "",
        "The direction is what the story means for that company and no other. Positive where what happened is good for it, its shares rose, or the writer speaks for buying them; negative where what happened is bad for it, its shares fell, or the writer speaks against buying them or calls them dear; neutral where it is neither, or as much one as the other.");

    // One story as either question is asked it: the company and its ticker, the title, and the opening of the stored text.
    public static string Prompt(string company, string ticker, string title, string text) =>
        Asked(company, ticker, title, text, "Opening", SentCharacters);

    internal static string Asked(string company, string ticker, string title, string text, string part, int characters)
    {
        var plain = Spaces().Replace(text.Replace("\r", string.Empty, StringComparison.Ordinal), " ");

        return $"Company: {company} ({ticker})\nTitle: {title.Replace("&amp;", "&", StringComparison.Ordinal)}\n\n{part}:\n{(plain.Length > characters ? plain[..characters] : plain)}";
    }

    // The schema the answer is held to, its fields in the order the question asks them: what the story says before whose it is.
    public static JsonObject Schema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["says"] = new JsonObject { ["type"] = "string", ["maxLength"] = SaysCharacters },
            ["about"] = OneOf(WhoseNews.Answers),
            ["kind"] = OneOf(Kinds),
            ["direction"] = OneOf(Directions),
        },
        ["required"] = new JsonArray("says", "about", "kind", "direction"),
        ["additionalProperties"] = false,
    };

    internal static JsonObject OneOf(IEnumerable<string> answers) =>
        new() { ["type"] = "string", ["enum"] = new JsonArray([.. answers.Select(answer => (JsonNode?)answer)]) };

    // Both questions with their schemas and what each sends, as one figure: a run of the marked test is a test of these words alone.
    // see: A change of the news question or its model goes live only after the marked stories are read again
    public static string Hash => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",
        System, Schema().ToJsonString(), SentCharacters, AnalystInstruction.System, AnalystInstruction.Schema().ToJsonString(), AnalystInstruction.SentCharacters))));

    // The answer read by code, or the cause it cannot be read: every check runs on the text the model answered, whatever held it to
    // the schema.
    public static (NewsAnswer? Answer, string? Cause) Read(string text)
    {
        if (Parsed(text) is not { } answer)
        {
            return (null, NotJson);
        }

        var about = Word(answer, "about");
        var kind = Word(answer, "kind");
        var direction = Word(answer, "direction");

        return about is null || !WhoseNews.Answers.Contains(about, StringComparer.Ordinal) ? (null, WhoseOutsideTheSet)
            : kind is null || !Kinds.Contains(kind, StringComparer.Ordinal) ? (null, KindOutsideTheSet)
            : direction is null || !Directions.Contains(direction, StringComparer.Ordinal) ? (null, DirectionOutsideTheSet)
            : (new NewsAnswer(about, new NewsLabel(kind, direction, SaidOf(answer["says"]))), null);
    }

    // The label of a company's own story as it is stored: an analyst's story is his change of the rating or of the target, up or down,
    // and an opinion where the second question found no such change in it.
    public static NewsLabel Stored(NewsLabel label, string? analyst) => label.Kind != Analyst ? label : analyst switch
    {
        AnalystInstruction.RatingCut => label with { Kind = Rating, Direction = "negative" },
        AnalystInstruction.RatingRaised => label with { Kind = Rating, Direction = "positive" },
        AnalystInstruction.TargetCut => label with { Kind = Target, Direction = "negative" },
        AnalystInstruction.TargetRaised => label with { Kind = Target, Direction = "positive" },
        _ => label with { Kind = Opinion },
    };

    // The answer's object, a line break inside a string read as a space, since a model that breaks its line still answers.
    internal static JsonObject? Parsed(string text)
    {
        var plain = text.Trim().Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        var start = plain.IndexOf('{', StringComparison.Ordinal);
        var end = plain.LastIndexOf('}');

        try
        {
            return start >= 0 && end > start ? JsonNode.Parse(plain[start..(end + 1)]) as JsonObject : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string? Word(JsonObject answer, string field) =>
        answer[field] is JsonValue value && value.TryGetValue<string>(out var said) ? said.Trim().ToLowerInvariant() : null;

    // What the story says of the company, none where the model named it only or kept a figure.
    static string? SaidOf(JsonNode? says) =>
        says is JsonValue value && value.TryGetValue<string>(out var said)
        && string.Join(' ', said.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) is { Length: > 0 } words
        && !words.Any(char.IsDigit) && !string.Equals(words.TrimEnd('.'), NamedOnly, StringComparison.OrdinalIgnoreCase)
            ? words
            : null;

    [GeneratedRegex("[ \t]+")]
    private static partial Regex Spaces();
}

// The second question, asked of an analyst's story alone: whether an analyst has just changed the company's rating or its price target,
// and which way, since a story of an analyst's praise or of a model's fair value says neither and no line may say it does.
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
public static class AnalystInstruction
{
    public const string RatingCut = "rating cut";
    public const string TargetCut = "price target cut";
    public const string RatingRaised = "rating raised";
    public const string TargetRaised = "price target raised";
    public const string NoChange = "none of these";

    public static IReadOnlyList<string> Answers { get; } = [RatingCut, TargetCut, RatingRaised, TargetRaised, NoChange];

    // The change is often told of further down than a story's opening, so more of it is sent.
    public const int SentCharacters = 5000;

    // The most characters the words that say it are copied in.
    public const int WordsCharacters = 240;

    public static readonly string System = string.Join("\n",
        "You are given a news story and the name of one listed company. Say whether the story reports that an analyst has just changed a rating or a price target of that company's shares.",
        "",
        "Answer with a JSON object holding exactly two fields, in this order and nothing else.",
        "\"words\" copies from the title or the story the words that say it, at most twenty five, or is \"none\".",
        $"\"what\" is one of: {string.Join("; ", Answers)}.",
        "",
        "A rating is cut where a bank, a broker or a research firm moves its advice on the company's shares down, as from buy to hold, or where the story says it downgraded them, and raised where it moves up. A price target is cut or raised where such a firm lowers or lifts the price it expects the company's shares to reach.",
        "Where a rating and a price target both changed, answer for the rating, whichever way the target went. Where several firms changed theirs, answer what most of them did.",
        "Say none of these where the rating or the target is another company's, was kept, repeated or given for the first time, so where coverage only starts; where the story gives a fair value or a valuation of a model or a writer, a computed rank or grade such as a Zacks Rank, an average of analysts' ratings or targets, or changed estimates of earnings or sales; where somebody only praises the shares or speaks ill of them, buys or sells them, or names them among picks; or where the change is weeks old.");

    public static string Prompt(string company, string ticker, string title, string text) =>
        NewsInstruction.Asked(company, ticker, title, text, "Story", SentCharacters);

    public static JsonObject Schema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["words"] = new JsonObject { ["type"] = "string", ["maxLength"] = WordsCharacters },
            ["what"] = NewsInstruction.OneOf(Answers),
        },
        ["required"] = new JsonArray("words", "what"),
        ["additionalProperties"] = false,
    };

    // What the analyst changed, none where the answer cannot be read.
    public static string? Read(string text) =>
        NewsInstruction.Parsed(text) is { } answer && NewsInstruction.Word(answer, "what") is { } what && Answers.Contains(what, StringComparer.Ordinal) ? what : null;
}
