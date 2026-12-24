using System.Text.RegularExpressions;

namespace EquityBrief.Core.Paper;

// The two checks an account is put to beside its figures: that it names no other stock, and that the reason it gives for the sale
// is the one its page gives, which the trade's facts state.
// see: An account naming another stock or giving another reason than its page is refused
public static partial class TradeStoryPrompt
{
    public const string AnotherReason = "another reason for the sale than its page gives";

    // Everything the two checks refuse of an account already written, held to its trade's facts as they are worked today.
    public static IReadOnlyList<(string Cause, string Said)> AnotherStockOrReason(TradeStoryWords words, IReadOnlyList<string> facts, string ticker) =>
        [.. words.All.SelectMany(one => AnotherStockOrReason(one, facts, ticker))];

    static IEnumerable<(string Cause, string Said)> AnotherStockOrReason(TradeStorySentence sentence, IReadOnlyList<string> facts, string ticker)
    {
        var known = facts.SelectMany(CapitalsOf).Append(ticker).ToHashSet(StringComparer.Ordinal);

        if (CapitalsOf(sentence.Text).FirstOrDefault(word => !known.Contains(word)) is { } other)
        {
            yield return (AnotherStock, $"\"{sentence.Text}\" names {other}, which is not {ticker} and stands in no fact. Name no stock but {ticker}.");
        }

        var given = ReasonsFor(sentence.Text, facts);

        if (ReasonsIn(sentence.Text).FirstOrDefault(said => !given.Any(one => one.Words == said.Words || one.AlsoIs == said.Words)) is { } reason)
        {
            yield return (AnotherReason, $"\"{sentence.Text}\" gives {reason.Words} as why it sold, and the facts do not. Copy the fact that says what made it sell.");
        }
    }

    static IEnumerable<string> CapitalsOf(string text) => Capitals().Matches(text).Select(match => match.Value);

    // A reason a trade sells for, by the words that say it came to that, and the plainer reason it also is.
    sealed record SaleReason(string Words, Regex Said, string? AlsoIs = null);

    const string Stop = "stop(?:-loss)?(?: price)?";

    // The words that say a trade came to one of its prices, whichever way round, and never that the price was set there, raised, or
    // not reached: a stop is come to from above and a take-profit from below.
    static Regex CameTo(string level, string past) => new(
        $@"(?<!\b(?:never|not|without)\b[^.,;]{{0,24}})\b(?:{past}|hit|reach(?:ed|ing)|touch(?:ed|ing)|cross(?:ed|ing)|trigger(?:ed|ing)|(?:rose|climbed|fell|dropped|got|came) to|at|on|by|because of|due to|thanks to)"
        + $@" (?:its|the|a) (?:(?:own|raised|new|higher|first|original) )?(?:\$[\d.,]+ )?{level}\b"
        + $@"|\b{level} (?:(?:was|is|had been|got) )?(?:hit|reached|met|passed|broken|triggered|made it|sold it|ended it)\b",
        Plain);

    static readonly SaleReason[] SaleReasons =
    [
        new("its trailing stop", CameTo("trailing " + Stop, "below|under|through|broke"), "its stop"),
        new("its stop", CameTo(Stop, "below|under|through|broke")),
        new("its take-profit", CameTo("(?:take-profit|profit target|target)(?: price)?", "above|over|past|met|passed")),
        new("its take-profit", new Regex(@"\btook (?:its |the |a )?profits?\b", Plain)),
        new("its plan's first sale price", CameTo("(?:plan's )?(?:first )?sale price", "above|over|past|met|passed")),
        new("its time limit", new Regex(@"(?<!\b(?:before|within|never|not|without)\b[^.,;]{0,24})\btime limit\b", Plain)),
        new("its own exit signal", new Regex(@"\bexit signal\b|\bexit of its own\b", Plain)),
        new("leaving the index", new Regex(@"\b(?:left|leaving) the (?:index|S&P)|\b(?:dropped|removed|taken) (?:out of|from) the (?:index|S&P)", Plain)),
        new("no longer being the leader", new Regex(@"\bno longer (?:[\w']+ ){1,4}leader\b", Plain)),
        new("no longer being among those it buys", new Regex(@"\bno longer (?:among|one of) (?:those|the)\b", Plain)),
        new("its rule retiring", new Regex(@"\brule (?:was |had )?retired\b", Plain)),
        new("no longer qualifying", new Regex(@"\bno longer qualif|\bstopped qualifying\b", Plain)),
        new("its score falling", new Regex(@"\bscore\b", Plain)),
        new("its 200-day average", new Regex(@"\b200-day average\b", Plain)),
    ];

    static IEnumerable<SaleReason> ReasonsIn(string text) => SaleReasons.Where(one => one.Said.IsMatch(text));

    // The reasons the facts give for what a sentence tells: the rest's where it speaks of the rest alone, the parts' where it
    // speaks of a part alone, and both for any other. A trade sold whole has the one.
    static SaleReason[] ReasonsFor(string sentence, IReadOnlyList<string> facts)
    {
        var (parts, rest) = (string.Join(". ", facts.Where(fact => PartFact().IsMatch(fact))), string.Empty);

        foreach (var fact in facts)
        {
            if (fact.StartsWith(TradeStoryFacts.MadeTheRestSell, StringComparison.Ordinal))
            {
                rest = "It sold on " + fact[TradeStoryFacts.MadeTheRestSell.Length..];
            }
            else if (fact.EndsWith(TradeStoryFacts.MadeItSell, StringComparison.Ordinal))
            {
                // One naming a part's reason and the rest's names the part's first.
                var at = TheRestSaid().Match(fact) is { Success: true } both ? both.Index : 0;

                (parts, rest) = (at > 0 ? parts + ". " + fact[..at] : parts, fact[at..]);
            }
        }

        var (ofTheRest, ofAPart) = (parts.Length > 0 && TheRest().IsMatch(sentence), parts.Length > 0 && APart().IsMatch(sentence));

        return [.. ofTheRest || !ofAPart ? ReasonsIn(rest) : [], .. ofAPart || !ofTheRest ? ReasonsIn(parts) : []];
    }

    const string Shares = "half|two thirds|three quarters|a third|a quarter|a sixth|an eighth";

    [GeneratedRegex("^It sold (?:" + Shares + ") of ", RegexOptions.CultureInvariant)]
    private static partial Regex PartFact();

    [GeneratedRegex(", and (?=.* for the rest\\b)|, and the rest ", RegexOptions.CultureInvariant)]
    private static partial Regex TheRestSaid();

    [GeneratedRegex(@"\b(?:the rest|the remainder|the remaining|what was left)\b", Plain)]
    private static partial Regex TheRest();

    [GeneratedRegex(@"\b(?:" + Shares + @"|part)\b", Plain)]
    private static partial Regex APart();
}
