using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// The words the build uses of itself, put into the reader's words as a page is sent. The writers keep the words they store, which
// the accounts, the registered rules and the runs' own lines are matched by, and what a page composes with them passes through here
// on its way out, after the strategies' names. A word with two meanings is read by the words about it: a setup is a past case where
// the sentence counts or compares cases, and a strategy everywhere else. A word someone else wrote is never read, since the step
// that calls this passes over it.
// see: The build's own words are put into the reader's words from one list as a page is sent
public static partial class CodeWords
{
    // Each word of the build's and what a page draws in its place, as section 15.23 lists them and the glossary of no page needs to.
    public static IReadOnlyList<(string Word, string Words)> List { get; } =
    [
        ("setup", "strategy for the rule, and past case for an example of it"),
        ("family", "strategy"),
        ("walked", "followed day by day"),
        ("not walked", "not followed"),
        ("the swing filter", "the price checks"),
        ("the tester", "the four checks"),
        ("book", "the strategy's account"),
        ("the grammar", "the list of changes the system can try"),
        ("the 20th hundredth", "higher than 20%"),
        ("member-session", "stock-day"),
        ("the within-night null's 95th percentile", "what shuffling the same nights' picks reached 1 time in 20"),
        ("paid lane", "paid model"),
        ("local lane", "local model"),
        ("finding(s)", "1 finding, and 2 findings"),
        ("GSPC", "S&P 500"),
        ("MID", "S&P 400"),
        ("SML", "S&P 600"),
        ("AAN_old", "AAN, an earlier listing"),
        ("R45.htm", "the filing's tables"),
        ("history-pull-20261025T101500Z", "the run of 25 Oct 2026"),
        ("base-10 logarithm", "a scale where each step is ten times the one before"),
        ("null", "what is missing, or why"),
        ("a build stage a stored line quotes, as 23.10", "what that stage changed, as the second restart"),
    ];

    // Whether a text may hold one of the words, read once before any phrase is.
    [GeneratedRegex(@"setup|famil|walk|: limit\b|swing filter|tester|\bbooks?\b|grammar|hundredth|-session|name-night|percentile|\bnull|\blanes?\b|\((?:s|es|ies)\)|\b(?:GSPC|MID|SML)\b|_old|\.html?\b|\d{8}T\d{6}(?:\.\d+)?Z|logarithm|approval withdrawn|\bentry ""\d|registered (?:again )?at \d|on the evidence: \d|\d's (?:answers|second restart|pin move)\b|\d correction of\b|\b(?:accounts|variants) of \d|\bwith \d{1,2}\.\d{1,2}[a-z]? of \d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Any();

    // A build stage a stored line names inside a sentence, by what that stage changed in the entry that landed it.
    static readonly IReadOnlyDictionary<string, string> Stages = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["21.4"] = "the one move of the pins",
        ["23.10"] = "the second restart",
    };

    // The words that follow a setup where the sentence means an example the rule found before and not the rule.
    const string OfACase = @"like|most like|that ended|ended|entered|whose whole|whose edge|the reason|a year|at the ledger's|in the ledger|had it|had lost|kept \d|have ended|have come|have finished|have closed|a bar|that set a bar|that came|read over|read alike|since \d";

    static readonly (Regex Words, MatchEvaluator Put)[] Phrases =
    [
        // A build stage a stored line quotes: an entry's heading and a registration's evidence by the words after its number, which
        // say what the stage changed, and a stage a sentence names by what it changed.
        // see: The build's own words are put into the reader's words from one list as a page is sent
        Of(@"\b(?<entry>[Tt]he entry "")\d{1,2}\.\d{1,2}[a-z]? - ", found => found.Groups["entry"].Value),
        Of(@"\b(?<on>on the evidence: )\d{1,2}\.\d{1,2}[a-z]?(?: to \d{1,2}\.\d{1,2}[a-z]?)?: ", found => found.Groups["on"].Value),
        Of(@"\b(?<said>registered (?:again )?at) (?<stage>\d{1,2}\.\d{1,2}[a-z]?)\b(?!\.\d)", found => Stages.TryGetValue(found.Groups["stage"].Value, out var words) ? found.Groups["said"].Value + " " + words : found.Value),

        Of(@"\b(?<on>on the evidence: )\d{1,2}\.\d{1,2}[a-z]?(?: and \d{1,2}\.\d{1,2}[a-z]?)? (?=corrections?\b)", found => found.Groups["on"].Value + "the "),
        Of(@"\b(?<on>on the evidence: )\d{1,2}\.\d{1,2}[a-z]? on (?=(?:the operator's|your) ruling\b)", found => found.Groups["on"].Value),
        Of(@"\b\d{1,2}\.\d{1,2}[a-z]?'s (?=answers\b|second restart\b|pin move\b)", _ => "the "),
        Of(@"\bthe \d{1,2}\.\d{1,2}[a-z]? (?=correction of\b)", _ => "the "),
        Of(@"\b(?<of>two (?:books|accounts)|variants) of \d{1,2}\.\d{1,2}[a-z]?(?= (?:stand|are)\b)", found => found.Groups["of"].Value),
        Of(@"\bwith \d{1,2}\.\d{1,2}[a-z]? of (?=\d{4}-\d{2}-\d{2}\b|\d{1,2} [A-Z][a-z]{2} \d{4}\b)", _ => "on "),

        // The stored reason of the one approval the operator did not give.
        // see: An approval the operator did not give is never counted as theirs and its entry says so
        Of(@"the approval withdrawn on (?:the operator's|your) word", _ => "an approval you had not given undone on your word"),

        // A line of a job's counts as "setup(s)" the stocks a strategy found, each on one day, and never the strategies.
        Of(@"\b(?<own>(?:finished|history|settled(?: \w+){0,2}?|tonight['’]s) |long )?setup\(s\)", found => found.Groups["own"].Value switch
        {
            "" => "past case(s)",
            "long " => "long-history case(s)",
            var own => own + "case(s)",
        }),

        // A word counted: "1 finding", "2 findings", and one with no figure before it as several.
        Of(@"(?<n>\d[\d,]*(?:\.\d+)?)(?<on>\s+(?:[^\s\d.;:,()][^\s.;:,()]*\s+){0,4}?)(?<word>[A-Za-z][A-Za-z-]*?)\((?<many>s|es|ies)\)", found => found.Groups["n"].Value + found.Groups["on"].Value + Counted(found.Groups["word"].Value, found.Groups["many"].Value, found.Groups["n"].Value is "1")),
        Of(@"(?<word>[A-Za-z][A-Za-z-]*?)\((?<many>s|es|ies)\)", found => Counted(found.Groups["word"].Value, found.Groups["many"].Value, one: false)),

        // A run by its own id, its seconds whole or with their fraction, and a file by its own name.
        Of(@",? from the pull history-pull-(?<on>\d{8})T\d{6}(?:\.\d+)?Z(?<after>,?)", found => ", collected on " + Day(found.Groups["on"].Value) + found.Groups["after"].Value),
        Of(@"the pull history-pull-(?<on>\d{8})T\d{6}(?:\.\d+)?Z", found => "collected on " + Day(found.Groups["on"].Value)),
        Of(@"by fit partner-(?:[A-Z]+-)?(?<on>\d{8})T\d{6}(?:\.\d+)?Z", found => "by the sums of " + Day(found.Groups["on"].Value)),
        Of(@"(?<![\\/\w-])(?:[A-Za-z]+-)+(?<on>\d{8})T\d{6}(?:\.\d+)?Z(?!\.db)", found => "the run of " + Day(found.Groups["on"].Value)),
        Of(@"\b[Ff]rom [\w.-]+\.html?, the exhibit to", _ => "From the exhibit to"),
        Of(@"\bR\d+\.html?\b", _ => "the filing's tables"),
        Of(@"(?<![/\\\w.-])[\w-]+\.html?\b", _ => "the filing's document"),

        // Why an order bought nothing, kept as the one word its ending is.
        Of(@"(?<=\b[Nn]ot bought(?: by [^:.]{1,24})?: )limit\b", _ => "the price never came down to the order's"),

        // An index and a stock's earlier listing by their codes.
        Of(@"\bGSPC\b", _ => "S&P 500"),
        Of(@"\bMID\b", _ => "S&P 400"),
        Of(@"\bSML\b", _ => "S&P 600"),
        Of(@"\b(?<code>[A-Z][A-Z.-]*)_old(?<which>\d*)(?<dated>(?=\s+\d))?\b", found => found.Groups["code"].Value + (found.Groups["which"].Value is { Length: > 0 } which ? ", earlier listing " + which : ", an earlier listing") + (found.Groups["dated"].Success ? "," : string.Empty)),

        // What a search is read against.
        Said(@"above the within-night null's 95th percentile of", "above what shuffling the same nights' picks reached 1 time in 20,"),
        Said(@"the within-night null's 95th percentile", "what shuffling the same nights' picks reached 1 time in 20"),
        Said(@"the 95th percentile of the mean's size with the results shuffled within each night", "the size of gain that shuffling the same nights' results reached 1 time in 20"),
        Of(@"ranks at the (?<n>\d+)(?:st|nd|rd|th) percentile of (?<whom>[^.;]+?)'s stocks\b", found => "is higher than " + found.Groups["n"].Value + "% of " + found.Groups["whom"].Value + "'s stocks"),
        Of(@"(?<n>\d+)(?:st|nd|rd|th) percentile", found => "place above " + found.Groups["n"].Value + "%"),
        Said(@"what the calibrated null says a (setup|pick) with no edge wins", "what a pick with no edge would win by luck"),
        Said(@"calibrated null", "what luck alone would do"),
        Said(@"break-even and null", "break-even and luck alone"),

        Of(@", the (?<n>\d+)(?:st|nd|rd|th) hundredth of those it learned on", found => ", higher than " + found.Groups["n"].Value + "% of those it learned from"),
        Of(@"\b(?<t>[Tt])he (?<n>\d+)(?:st|nd|rd|th) hundredth of", found => Cased("higher than ", found.Groups["t"].Value) + found.Groups["n"].Value + "% of"),
        Said(@"in hundredths of the members", "as the share of the members it stands above"),

        // How much of a stock trades, and how large a company is, read on a scale of tens.
        Of(@"the base-10 logarithm of the mean of close times volume over the (?<n>\d+) (?<over>sessions to the session|trading days to the trading day)", found => "the dollars traded in it a day, averaged over the " + found.Groups["n"].Value + " trading days to the day and read on a scale where each step is ten times the one before"),
        Of(@"the base-10 logarithm of the mean over the (?<n>\d+) (?:sessions to the session|trading days to the trading day) of the absolute daily return over the close times the volume", found => "how far its price moves for each dollar traded, averaged over the " + found.Groups["n"].Value + " trading days to the day and read on a scale where each step is ten times the one before"),
        Said(@"the base-10 logarithm of the company's value on the session", "the company's value on the day, read on a scale where each step is ten times the one before,"),

        Said(@"(member|stock|name)-sessions", "stock-days"),
        Said(@"(member|stock|name)-session", "stock-day"),
        Said(@"name-nights", "stock-nights"),
        Said(@"name-night", "stock-night"),

        // The models that write.
        Said(@"(paid|local) lane's", "$1 model's"),
        Said(@"(paid|local) lane", "$1 model"),
        Said(@"(two|both) lanes", "$1 models"),
        Said(@"lanes", "models"),
        Said(@"lane", "model"),

        // The checks a pick and an idea pass.
        Said(@"swing filter's checks", "price checks"),
        Said(@"swing filter's", "price checks'"),
        Of(@"\b(?<s>[Ss])wing filter (?<verb>is|has|was|reads|lists|leaves|keeps|needs|asks|runs|holds|finds|admits|passes)\b", found => Cased("price checks ", found.Groups["s"].Value) + Several(found.Groups["verb"].Value)),
        Said(@"swing filter", "price checks"),
        Said(@"the tester's newest run", "the newest monthly run of the four checks"),
        Said(@"the newest tester run's", "the newest monthly run's"),
        Said(@"tester runs?", "run of the four checks"),
        Said(@"the tester's bar", "the bar the four checks set"),
        Said(@"tester's", "four checks'"),
        Of(@"\b(?<t>[Tt])ester (?<verb>is|has|was|reads|puts|needs|asks|runs|finds|passes|holds|tests|judges)\b", found => Cased("four checks ", found.Groups["t"].Value) + Several(found.Groups["verb"].Value)),
        Said(@"tester", "four checks"),
        Said(@"in the grammar", "from the list of changes the system can try"),
        Said(@"the grammar", "the list of changes the system can try"),
        Said(@"grammar", "list of changes the system can try"),

        // What is followed day by day.
        Said(@"queued walked", "queued and followed"),
        Said(@"nights walked", "nights followed"),
        Said(@"cannot walk", "cannot follow"),
        Said(@"not been walked", "not been followed"),
        Said(@"not walked", "not followed"),
        Said(@"the rule's own walk", "the rule's own account"),
        Said(@"the walk reads", "the test reads"),
        Said(@"the walk", "the following"),
        Said(@"walked (again|as|every|each|night|on|in|from|over|under|to|here|after|alone|beside|with|at|by)", "followed $1"),
        Said(@"walked", "followed day by day"),
        Said(@"walks", "follows"),
        Said(@"walking", "following"),
        Said(@"walk", "follow"),

        // An account that buys and sells at a reshuffle.
        Said(@"event-book setups", "cases of an event strategy"),
        Said(@"an event-book setup", "a case of an event strategy"),
        Of(@"^book (?<n>\d+) ·", found => found.Groups["n"].Value + " holdings ·"),
        Said(@"the monthly books reshuffled", "the monthly strategies reshuffled"),
        Said(@"monthly books'", "monthly strategies'"),
        Said(@"(a|its|their) book's (holding|variant|own exits)", "$1 monthly strategy's $2"),
        Said(@"its monthly strategy's", "its strategy's"),
        Said(@"for a book", "for a monthly strategy"),
        Said(@"(its|their) book (does|sells)", "$1 strategy $2"),
        Said(@"books carried", "accounts carried"),
        Said(@"books'", "accounts'"),
        Said(@"a book's", "an account's"),
        Said(@"a book(?! value)", "an account"),
        Said(@"book's", "account's"),
        Said(@"(this|the|a|each|its|their|own|one|beside the|no) book(?! value)", "$1 account"),
        Said(@"(the|these|those|both|two|three|our|monthly) books", "$1 accounts"),
        Of(@"(?<![\w’-])book(?<s>s?)(?![\w-]| value)", found => "account" + found.Groups["s"].Value),

        // A past case, where the sentence counts or compares them.
        Said(@"the setup ledger", "the Ledger"),
        Said(@"setup ledger", "ledger"),
        Said(@"near-setups", "near cases"),
        Said(@"near-setup", "near case"),
        Of(@"\b(?<e>[Ee])very setup (?=(?:its|the family's|the strategy's) loose (?:gates|steps)\b)", found => Cased("every past case ", found.Groups["e"].Value)),
        Said(@"every setup it keeps", "every stock it keeps"),
        Said(@"every setup the price families flagged", "every stock the price strategies flagged"),
        Said(@"every figure in these setups", "every figure in these plans"),
        Said(@"the setups it alone rejected", "the cases it alone rejected"),
        Said(@"no setup has had", "no case has had"),
        Said(@"points a setup against", "points a case against"),
        Said(@"whose setups", "whose cases"),
        Said(@"setups drawn", "cases drawn"),
        Said(@"resolved setups", "finished cases"),
        Said(@"long setups", "long-history cases"),
        Said(@"how ((?:[\w'’-]+ ){1,5})setups (have ended|ended|have come)", "how $1cases $2"),
        Of(@"\b(?<w>(?i:past|finished|settled|resolved|matched|ended))(?<own>(?: [\w&'’-]+,?){0,7}?) setups\b(?<owns>'?)", found => found.Groups["w"].Value + found.Groups["own"].Value + " cases" + found.Groups["owns"].Value),
        Of(@"\b(?<w>(?i:closed|these|those|enough|middle|earlier|newest|few|more|fewer|every other|similar|comparable|such))(?<own>(?: [\w&'’-]+){0,2}?) setups\b(?<owns>'?)", found => found.Groups["w"].Value + found.Groups["own"].Value + " cases" + found.Groups["owns"].Value),
        Of(@"\b(?<w>past|finished|settled|resolved|closed) setup\b", found => found.Groups["w"].Value + " case"),
        Of(@"\b(?<n>\d[\d,]*) (?<s>setups?)(?<after>,? (?:" + OfACase + @"|\d+ passing|passing))", found => found.Groups["n"].Value + (found.Groups["s"].Value == "setup" ? " case" : " cases") + found.Groups["after"].Value),
        Of(@"\b(?<s>[Ss])etups(?= (?:" + OfACase + @"))", found => Cased("past cases", found.Groups["s"].Value)),
        Of(@"\b(?<s>[Ss])etup(?= (?:like this|most like|against the))", found => Cased("past case", found.Groups["s"].Value)),
        Of(@"^(?<by>(?:After|Before): )?(?<s>[Ss])etups$", found => found.Groups["by"].Value + Cased("past cases", found.Groups["s"].Value)),

        // The step of a price check that asks for a dip, which the store keeps under the same word.
        Of(@"^setup$", _ => "dip check"),
        Said(@"through setup", "through the dip"),
        Said(@"the setup gate", "the dip check"),
        Of(@"(?<=\d )the setup(?=, \d)", _ => "the pattern it looks for"),
        Said(@"by setup alone", "by the dip alone"),
        Said(@"a setup, a trigger", "a dip, a trigger"),
        Said(@"no setup band", "no band"),
        Said(@"no setup passed; the trigger", "no dip passed; the trigger"),
        Said(@"the setup is a", "it is a"),

        // The rule itself.
        Of(@"\b(?:a|the) family of (?<n>\d[\d,]*)", found => found.Groups["n"].Value + " rules tested together"),
        Said(@"swing family candidates", "price-check candidates"),
        Said(@"setup (?:families|types)", "strategies"),
        Said(@"setup (?:family|type)", "strategy"),
        Said(@"setups", "strategies"),
        Said(@"setup", "strategy"),
        Said(@"families", "strategies"),
        Said(@"family", "strategy"),
    ];

    // A text in the reader's words, and any other as it stands. A web address is a document's own and is passed over whole.
    public static string Read(string text)
    {
        if (!Any().IsMatch(text))
        {
            return text;
        }

        var read = new System.Text.StringBuilder();
        var at = 0;

        foreach (Match address in Address().Matches(text))
        {
            read.Append(Put(text[at..address.Index])).Append(address.Value);
            at = address.Index + address.Length;
        }

        return read.Append(Put(text[at..])).ToString();

        static string Put(string part) => Phrases.Aggregate(part, (done, phrase) => phrase.Words.Replace(done, phrase.Put));
    }

    // A word of the build's a text still draws, which no phrase here put, with the word as it stands, a web address passed over:
    // read by the one reader the sweep and a written account's check read it by.
    public static string? Left(string text) => Core.StoredWords.Left(text);

    static Regex Address() => Core.StoredWords.Address();

    static (Regex, MatchEvaluator) Of(string pattern, MatchEvaluator put) => (new Regex(pattern, RegexOptions.CultureInvariant | RegexOptions.Compiled), put);

    // A phrase in small letters, or opening a sentence with a capital, and never a name: "Family Dollar" and "Book Profits" are
    // written by others. What is drawn in its place opens as the phrase did.
    static (Regex, MatchEvaluator) Said(string phrase, string words)
    {
        var first = phrase[0] == '(' ? phrase.IndexOf(')') + 1 : 1;
        var opens = "(?i:" + phrase[..first] + ")" + phrase[first..];
        var read = new Regex(@"(?<![\w’-])(?<![A-Z][\w&'’-]* (?=[A-Z]))(?<all>" + opens + @")(?![\w-]|(?<=\b[A-Z][\w-]*) [A-Z])", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        var inner = new Regex("^(?:" + opens + ")$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        return (read, found =>
        {
            var was = found.Groups["all"].Value;
            var put = inner.Replace(was, words);

            return char.IsUpper(was[0]) ? string.Concat(put[..1].ToUpperInvariant(), put.AsSpan(1)) : put;
        });
    }

    static string Cased(string words, string like) => char.IsUpper(like[0]) ? string.Concat(words[..1].ToUpperInvariant(), words.AsSpan(1)) : words;

    static string Counted(string word, string many, bool one) => (many, one) switch
    {
        ("ies", true) => word.EndsWith('y') ? word : word + "y",
        ("ies", false) => (word.EndsWith('y') ? word[..^1] : word) + "ies",
        ("es", false) => word + "es",
        (_, true) => word,
        _ => word + "s",
    };

    // A verb said of one thing, said of several.
    static string Several(string verb) => verb switch
    {
        "is" => "are",
        "has" => "have",
        "was" => "were",
        "passes" => "pass",
        _ => verb[..^1],
    };

    static string Day(string digits) =>
        DateOnly.TryParseExact(digits, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on) ? DateWords.Of(on) : digits;
}
