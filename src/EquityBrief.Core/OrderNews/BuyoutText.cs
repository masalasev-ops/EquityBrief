using System.Text;
using System.Text.RegularExpressions;

namespace EquityBrief.Core.OrderNews;

// A filing's words as the rule that tells a company being bought out reads them: sentence by sentence, with every name the filing
// gives its own company written as one mark, so a sentence says who buys whom whatever the two are called.
sealed record BuyoutText(IReadOnlyList<string> Sentences, bool IsTheBuyer)
{
    public const string Company = "[co]";

    // What a decimal point is written as, so that no full stop inside a figure ends a sentence.
    public const string Point = "\u00b7";

    // What stands after the first letter of the filer's name inside another company's longer one, so that the filer is not read in it.
    public const string LikeItsOwn = "\u0001";

    // The most characters read of a filing, past any agreement's own report and the press release beside it.
    const int Read = 160_000;

    // The longest a pattern may work on a text, so one that would run on breaks the read and no order is bought on it.
    public static readonly TimeSpan Longest = TimeSpan.FromSeconds(20);

    // The names are those the company goes by outside the text. Where the text writes none of them, or calls "the Company" by a name
    // that shares a telling word with one, that name is the filer's too, since a report can write its filer's name its own way. It is
    // another's where the text gives the filer's own name a word of its own, as a buyer's report of a company with a like name does.
    public static BuyoutText Of(string plain, IReadOnlyList<string> names)
    {
        var text = plain;

        List<string> own = [.. names.SelectMany(Forms).Distinct(StringComparer.OrdinalIgnoreCase)];

        // A name that ends on the filer's after a word of its own is another company's where the text calls it by a name of its own.
        foreach (var other in own.SelectMany(name => EndingOn(text, name)).Distinct(StringComparer.OrdinalIgnoreCase).Where(longer => !own.Any(Written(longer).IsMatch) && HasAnotherName(longer)).ToArray())
        {
            text = AsAnothers(other);
        }

        var defined = TheCompanyDefined.Match(text);

        string AsAnothers(string longer) =>
            Written(longer).Replace(text, found => own.Aggregate(found.Value, (said, name) => Written(name).Replace(said, one => one.Value.Insert(1, LikeItsOwn))));

        bool HasAnotherName(string longer) => CalledAfter(text, longer).Any(name => !Roles.Contains(name) && !BuyerRoles.Contains(name) && !own.Contains(name, StringComparer.OrdinalIgnoreCase));

        bool SharesAWord(string name) => names.SelectMany(Telling).Intersect(Telling(name), StringComparer.OrdinalIgnoreCase).Any();

        if (defined.Success && NameAtTheEnd.Match(defined.Groups[1].Value) is { Success: true } filer && filer.Groups[1].Length > 2
            && (!own.Any(name => Written(name).IsMatch(text)) || (SharesAWord(filer.Groups[1].Value) && !own.Any(name => CalledAfter(text, name).Any()))))
        {
            own.AddRange(Forms(filer.Groups[1].Value).Except(own));
        }

        string[] called = [.. own.SelectMany(name => CalledAfter(text, name)).Distinct(StringComparer.Ordinal)];
        own.AddRange(called.Where(name => !Roles.Contains(name) && !BuyerRoles.Contains(name)).Except(own));

        // A longer name that begins with the filer's is another company's, as its bank's and its subsidiaries' are, and so is what the
        // text calls that company by.
        string[] others = [.. own.SelectMany(name => LongerThan(text, name)).Where(longer => !own.Any(name => IsWithin(longer, name))).Distinct(StringComparer.Ordinal)];

        foreach (var other in others.SelectMany(longer => CalledAfter(text, longer).Where(name => own.Any(one => name.StartsWith(one + " ", StringComparison.OrdinalIgnoreCase))).Append(longer)).Distinct(StringComparer.Ordinal))
        {
            text = AsAnothers(other);
        }

        // The Company is the filer wherever the text does not first give that word to another.
        string[] roles =
        [
            .. !defined.Success || own.Any(name => Written(name).IsMatch(defined.Groups[1].Value)) ? ["company"] : Array.Empty<string>(),
            .. called.Select(name => name.ToLowerInvariant()).Distinct(StringComparer.Ordinal).Where(name => name != "company" && (Roles.Contains(name) || BuyerRoles.Contains(name))),
        ];

        foreach (var name in own.OrderByDescending(name => name.Length).ThenBy(name => name, StringComparer.Ordinal))
        {
            text = Pattern(@"(?:\bthe )?" + WrittenAs(name) + Suffixes, name.Length > 4 ? RegexOptions.IgnoreCase : RegexOptions.None).Replace(text, Company);
        }

        foreach (var role in roles)
        {
            var written = char.ToUpperInvariant(role[0]) + role[1..];

            text = Pattern(BuyerRoles.Contains(role) ? @"\b(?:[Tt]he )?" + written + @"\b" : @"\b[Tt]he " + written + @"\b|\b" + written + "(?= (?i:common|ordinary|share|stock|class|capital))").Replace(text, Company);
        }

        return new BuyoutText([.. SentenceEnds.Split(Repeated.Replace(text, Company + " "))], called.Any(BuyerRoles.Contains));
    }

    // One line of plain characters whose full stops end sentences alone: a decimal point becomes a raised one, and the stop after a
    // short form or between initials goes.
    public static string Plain(string words)
    {
        var text = Spaces.Replace(Lettered(words), " ");

        text = DecimalPoint.Replace(text, Point);
        text = ShortForm.Replace(text, "$1");
        text = Initials.Replace(text, found => found.Value.Replace(".", string.Empty, StringComparison.Ordinal));

        return text[..Math.Min(text.Length, Read)];
    }

    // Words in plain letters and marks alone, their accents dropped, so a name and a text that write one company two ways meet.
    static string Lettered(string words) =>
        Accents.Replace(Characters.Aggregate(words, (said, pair) => said.Replace(pair.Of, pair.As, StringComparison.Ordinal)).Normalize(NormalizationForm.FormD), string.Empty);

    static readonly (string Of, string As)[] Characters =
    [
        ("\u201c", "\""), ("\u201d", "\""), ("\u0093", "\""), ("\u0094", "\""), ("\u2019", "'"), ("\u2018", "'"), ("\u0092", "'"),
        ("\u200b", string.Empty), ("\u00a0", " "), ("\u2011", "-"), ("\u2013", "-"), ("\u2014", " - "),
    ];

    // The forms a text can write a company's name in: without what says its legal form, and without the words that say what kind of
    // company it is. One common word, or two letters, is no name to look for.
    static IEnumerable<string> Forms(string name)
    {
        var plain = Stops.Replace(Initials.Replace(StateAfter.Replace(Lettered(name), string.Empty), found => found.Value.Replace(".", string.Empty, StringComparison.Ordinal)), " ");
        string[] words = plain.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string[] forms = [.. new[] { Without(LegalForms), Without(KindsOfCompany) }.Where(form => form is not [var one] || (one.Length > 2 && !CommonWords.Contains(one))).Select(form => string.Join(' ', form)).Distinct(StringComparer.Ordinal)];

        return forms.Length > 0 ? forms : [string.Join(' ', words)];

        string[] Without(IReadOnlySet<string> endings)
        {
            var (from, to) = (0, words.Length);

            while (to - from > 1 && endings.Contains(words[to - 1]))
            {
                to--;
            }

            while (to - from > 1 && words[from].Equals("the", StringComparison.OrdinalIgnoreCase))
            {
                from++;
            }

            return words[from..to];
        }
    }

    // The words of a name that tell its company from another.
    static IEnumerable<string> Telling(string name) =>
        Stops.Replace(name, " ").Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(word => word.Length > 2 && !KindsOfCompany.Contains(word) && !CommonWords.Contains(word));

    // What a text calls a company in the brackets right after its name.
    static IEnumerable<string> CalledAfter(string text, string name) =>
        Pattern(WrittenAs(name) + Suffixes + InBrackets, RegexOptions.IgnoreCase).Matches(text)
            .SelectMany(found => Quoted.Matches(found.Groups[1].Value))
            .Select(quoted => quoted.Groups[1].Value.Trim(' ', ','))
            .Where(called => BuyerRoles.Contains(called) || !OfTheDeal.IsMatch(called));

    // The names a text writes that go on from one, up to their legal form or to a bank's own word.
    static IEnumerable<string> LongerThan(string text, string name) =>
        Pattern("(?<longer>" + WrittenAs(name) + @"(?-i:(?: (?:[A-Z][\w&'\-]*|of|&)){1,6}?)),? (?-i:LLC|LP|Inc|Corp|Ltd|NA)\b|(?<longer>" + WrittenAs(name) + @"(?-i:(?: [A-Z][\w&'\-]*){0,4}? Bank))\b", RegexOptions.IgnoreCase)
            .Matches(text)
            .Select(found => found.Groups["longer"].Value);

    // The names a text writes more than once that end on one after a capital word, but for the words a sentence opens on and those
    // that tell the company from what it was or will be.
    static IEnumerable<string> EndingOn(string text, string name) =>
        Pattern(@"(?<![A-Za-z0-9])(?!(?:the|an?|and|or|of|by|for|from|in|on|at|to|with|between|among|under|if|when|as|that|this|each|both|old|new|legacy|former|formerly) )(?-i:[A-Z][\w&'\-]*) " + WrittenAs(name), RegexOptions.IgnoreCase)
            .Matches(text)
            .GroupBy(found => found.Value, StringComparer.OrdinalIgnoreCase)
            .Where(same => same.Count() > 1)
            .Select(same => same.Key);

    // Whether a longer name is the filer's own all the same: the start of a name of its own, or one with no more after it than what
    // says what kind of company it is.
    static bool IsWithin(string longer, string name) =>
        name.StartsWith(longer, StringComparison.OrdinalIgnoreCase) || Pattern("^" + WrittenAs(name) + Suffixes + "$", RegexOptions.IgnoreCase).IsMatch(longer);

    static string WrittenAs(string name) => "(?<![A-Za-z0-9])" + string.Join(@"[ ,.\-]+", name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(WordAs)) + "(?![A-Za-z0-9])";

    // One word of a name in the ways a text writes it: "&" is "and", a short form its whole word, and an apostrophe may be left out.
    static string WordAs(string word) => word.ToUpperInvariant() switch
    {
        "&" or "AND" => "(?:&|and)",
        "CORP" or "CORPORATION" => "Corp(?:oration)?",
        "CO" or "COMPANY" => "Co(?:mpany)?",
        [.., _, _, _, 'S'] => Regex.Escape(word[..^1]) + "'?" + word[^1],
        _ => Regex.Escape(word),
    };

    static Regex Written(string name) => Pattern(WrittenAs(name), RegexOptions.IgnoreCase);

    static Regex Pattern(string pattern, RegexOptions options = RegexOptions.None) => new(pattern, options | RegexOptions.CultureInvariant, Longest);

    static IReadOnlySet<string> Words(string words) => words.Split(' ').ToHashSet(StringComparer.OrdinalIgnoreCase);

    // The words a text calls one side of a deal by, which name its filer only where they stand right after its name.
    static readonly IReadOnlySet<string> Roles = Words("company corporation partnership trust registrant issuer target seller");

    static readonly IReadOnlySet<string> BuyerRoles = new HashSet<string>(["parent", "buyer", "purchaser", "acquiror", "acquirer", "acquisition company"], StringComparer.OrdinalIgnoreCase);

    static readonly IReadOnlySet<string> LegalForms = Words("incorporated inc corporation corp company co companies cos limited ltd plc nv sa ag se lp llp llc the de new & and na md pa in");

    static readonly IReadOnlySet<string> KindsOfCompany = Words(
        "incorporated inc corporation corp company co companies cos limited ltd plc nv sa ag se lp llp llc holdings holding group trust bancorp bancorporation bancshares the de new & and na md pa in international industries enterprises");

    static readonly IReadOnlySet<string> CommonWords = Words(
        "american first united general national pacific southern western central energy global new north south us standard universal federal community financial bank equitable capital summit heritage independent independence columbia "
        + "home target match gap block visa apple dollar key best church service public essential option simply safety select premier veritex city trade world life health care legacy progress express construction insight chart impact catalyst");

    const string Suffixes =
        @"(?:[ ,]+(?:Incorporated|Inc|Corporation|Corp|(?:(?:&|and) )?(?:Company|Companies|Co)|Limited|Ltd|plc|NV|SA|LP|LLC|Holdings|Holding|Group|Trust|Bancorp|Bancorporation|Bancshares|Financial|International|Industries)\b)*";

    const string InBrackets = @"\s*,?\s*(?:(?:a|an|the) [^()"",;]{0,140}?)?,?((?:\s*\((?:[^()]|\([^()]*\)){0,240}\)){1,3})";

    static readonly Regex Spaces = Pattern(@"\s+");
    static readonly Regex DecimalPoint = Pattern(@"(?<=\d)\.(?=\d)");
    static readonly Regex ShortForm = Pattern(@"\b((?i:Inc|Corp|Co|Ltd)|No|Mr|Ms|Mrs|Dr|St|Jr|Sr|Cos|Bros|vs|Sec|Art|plc)\.(?=[ ,;)""'])");
    static readonly Regex Initials = Pattern(@"\b(?:[A-Za-z]\.){2,}");
    static readonly Regex Stops = Pattern("[.,*]");
    static readonly Regex StateAfter = Pattern(@"[/\\][A-Za-z ]{2,12}[/\\]?\s*$");
    static readonly Regex Accents = Pattern(@"\p{Mn}+");
    static readonly Regex Quoted = Pattern(@"""\s*(?:the |our )?([^""]{2,50}?)\s*,?""", RegexOptions.IgnoreCase);
    static readonly Regex Repeated = Pattern(@"(?:\[co\][ ,]*){2,}");
    static readonly Regex SentenceEnds = Pattern(@"(?<=[.])\s+(?=[A-Z(""\[])");
    static readonly Regex TheCompanyDefined = Pattern(
        @"([^()""]{0,170})\s?(?:\((?:[^()""]{0,60})\)\s*)?\((?:(?:[^()""]*""[^""]+""[^()""]*){0,3}?(?:the |our )?""\s*(?:the )?Company\s*,?""|(?:[^()""]{1,40} or )?the Company\))");

    static readonly Regex NameAtTheEnd = Pattern(
        @"([A-Z][\w&'.\-]*(?:[ ,]+(?:[A-Z][\w&'.\-]*|of|and|the|&))*?)(?:[ ,]+(?:Inc|Incorporated|Corp|Corporation|Company|Co|Ltd|Limited|plc|LLC|LP)\b)?\s*,?\s*(?:(?:a|an) [^()"",;]*)?,?\s*$");

    // The words that define a part of the deal and no company.
    static readonly Regex OfTheDeal = Pattern(
        @"merger|agreement|stock|share|board|transaction|closing|time|option|rsu|psu|unit|fee|plan|consideration|holder|part(?:y|ies)|registration|proxy|s-4|director|award|note|bank\b|sub\b|subsidiary|offer|effective|date|filing"
        + @"|commission|sec\b|nyse|nasdaq|parent|buyer|purchaser|acquir|surviv|combin|form|report|series|loan|credit|facility|indenture|bylaws|charter|executive|officer|employ",
        RegexOptions.IgnoreCase);
}
