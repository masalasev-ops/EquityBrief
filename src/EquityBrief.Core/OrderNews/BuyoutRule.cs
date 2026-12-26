using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Core.OrderNews;

// What one filing says of its own company: that it has agreed to be bought out, that such a deal ended or was completed, or neither,
// where it buys another, changes its own form or tells of no deal.
public enum BuyoutWord
{
    Nothing,
    Buyer,
    OwnChange,
    Agreed,
    Ended,
    Completed,
}

// What a filing says and the sentence it rests on, the company in it as "the company", with whether an agreement takes the place of
// an earlier one the same filing ends.
public sealed record BuyoutRead(BuyoutWord Word, string? Sentence = null, bool Anew = false);

// Whether a filing says its own company is being bought out, by code from its words and the items it reports: another company merges
// into it and leaves it another's subsidiary, it merges into another, its shares turn into cash or into another's shares, or an offer
// is made for all of them. A company that buys another, sells a part of itself or changes its own form says none of these of itself.
// see: A company that has agreed to be bought out is bought by no order while the deal stands
public static class BuyoutRule
{
    // The items of an 8-K an agreement, its end and a change of control are reported under, whose words are read however long ago it
    // was filed.
    public static IReadOnlyList<string> Items { get; } = [Signed, Terminated, ControlChanged];

    // How far back a deal that still stands can have been agreed.
    public const int Years = 3;

    // How long an agreement stands on its own report. A deal for a listed company has its holders' vote or an offer to them filed
    // well within it, so one with neither by then is no deal, whatever its words were read to say.
    public const int ProvenWithin = 120;

    const string Signed = "1.01";
    const string Terminated = "1.02";
    const string Completion = "2.01";
    const string Delisted = "3.01";
    const string RightsChanged = "3.03";
    const string ControlChanged = "5.01";

    // How long before its filing the agreement a filing reports can have been signed, where it is a new one and no telling again of
    // one reported before.
    const int NewWithin = 31;

    // The longest a sentence is read, which only a list of terms run together passes.
    const int SentenceRead = 6_000;

    // The forms a deal alone files: what its holders vote on, what they are offered, and what the two companies tell them of it.
    static readonly string[] Papers = ["PREM14A", "DEFM14A", "PREM14C", "DEFM14C", "SC 14D9", "SC TO-T", "SC 13E3", "425"];

    public static bool IsAPaper(string form) => Papers.Any(start => form.StartsWith(start, StringComparison.Ordinal));

    // The sign a sentence shows of its company.
    enum Sign
    {
        MergedAway,
        PerhapsMergedAway,
        SharesTurned,
        HoldersPaid,
        Offered,
        Acquired,
        Buys,
        OwnMerger,
    }

    public static BuyoutRead Of(string words, IReadOnlyList<string> items, IReadOnlyList<string> names, DateOnly filed)
    {
        var plain = BuyoutText.Plain(words);

        bool Reports(string item) => items.Contains(item, StringComparer.Ordinal);

        if (!TellsOfADeal.IsMatch(plain))
        {
            return new BuyoutRead(BuyoutWord.Nothing);
        }

        if ((Reports(ControlChanged) && !Reports(Signed)) || (Reports(Completion) && (Reports(Delisted) || Reports(ControlChanged))))
        {
            return new BuyoutRead(BuyoutWord.Completed);
        }

        var text = BuyoutText.Of(plain, names);
        var signs = new List<(Sign Sign, string Sentence)>();
        var own = ItsOwn.In(text.Sentences);
        string? ended = null;
        var signed = false;

        foreach (var sentence in text.Sentences.Select(whole => own.AsTheCompany(whole[..Math.Min(whole.Length, SentenceRead)])))
        {
            ended ??= SaysItEnded(sentence) ? sentence : null;

            if ((sentence.Contains(BuyoutText.Company, StringComparison.Ordinal) || own.IsIn(sentence)) && !Covenant.IsMatch(sentence))
            {
                signed |= Reports(Signed) && SaysItWasSignedNow(sentence, filed);
                signs.AddRange(SignsOf(sentence, own).Select(sign => (sign, sentence)));
            }
        }

        bool Shows(params Sign[] any) => signs.Any(one => any.Contains(one.Sign));

        if (ended is not null && !(signed && Shows(Sign.MergedAway, Sign.PerhapsMergedAway, Sign.SharesTurned, Sign.HoldersPaid, Sign.Acquired)))
        {
            return new BuyoutRead(BuyoutWord.Ended, Said(ended));
        }

        // The buyer's own report turns the other's shares too, so what it does itself decides: it says that it acquires another and
        // never that it is acquired, or another comes out as its own and it neither merges away nor is acquired for its shares.
        if ((own.Acquires && !Shows(Sign.Acquired)) || ((text.IsTheBuyer || Shows(Sign.Buys)) && !Shows(Sign.MergedAway) && !(Shows(Sign.Acquired) && Shows(Sign.SharesTurned))))
        {
            return new BuyoutRead(BuyoutWord.Buyer);
        }

        if (signs.Find(one => one.Sign is not (Sign.Buys or Sign.OwnMerger)) is not { Sentence: { } first })
        {
            return new BuyoutRead(Shows(Sign.OwnMerger) ? BuyoutWord.OwnChange : BuyoutWord.Nothing);
        }

        if ((Shows(Sign.OwnMerger) || text.Sentences.Any(ChangesItsForm.IsMatch)) && !Shows(Sign.MergedAway, Sign.Acquired))
        {
            return new BuyoutRead(BuyoutWord.OwnChange);
        }

        // One told of beside a completion that changed what the company's own shares are is done.
        return Reports(Completion) && Reports(RightsChanged) ? new BuyoutRead(BuyoutWord.Completed) : new BuyoutRead(BuyoutWord.Agreed, Said(first), Anew: ended is not null);
    }

    // The filing of the deal that stands on a day after every one read, none where none was agreed, the last agreed has ended or
    // closed, or it has gone past what its own report proves with no paper of a deal filed since. It is the deal's first, or the one
    // that took an earlier deal's place, since a later one only tells of it again.
    public static T? Standing<T>(IEnumerable<(T Filing, DateTimeOffset At, BuyoutRead Read)> filings, IReadOnlyList<DateOnly> papers, DateOnly day) where T : class
    {
        (T Filing, DateOnly On)? deal = null;

        foreach (var (filing, at, read) in filings.OrderBy(one => one.At))
        {
            var on = OrderNewsDays.DayOf(at);

            deal = read.Word switch
            {
                BuyoutWord.Agreed => !read.Anew && deal is { } before && CouldStand(before.On, papers, on) ? before : (filing, on),
                BuyoutWord.Ended or BuyoutWord.Completed => null,
                _ => deal,
            };
        }

        return deal is { } last && CouldStand(last.On, papers, day) ? last.Filing : null;
    }

    // Whether what was agreed in a filing of one day can still be a deal on another.
    public static bool CouldStand(DateOnly filed, IReadOnlyList<DateOnly> papers, DateOnly day) =>
        day.DayNumber - filed.DayNumber <= ProvenWithin || papers.Any(on => on >= filed && on <= day);

    static string Said(string sentence) =>
        sentence.Replace(BuyoutText.Company, "the company", StringComparison.Ordinal).Replace(BuyoutText.Point, ".", StringComparison.Ordinal).Replace(BuyoutText.LikeItsOwn, string.Empty, StringComparison.Ordinal);

    static bool SaysItEnded(string sentence) => EndsADeal.IsMatch(sentence) && !OnlyIf.IsMatch(sentence);

    // Whether a sentence tells of an agreement signed for this filing: the newest day it names stands shortly before it, and it does
    // not look back to an earlier report.
    static bool SaysItWasSignedNow(string sentence, DateOnly filed)
    {
        if (!Enters.IsMatch(sentence) || SaysTerminated.IsMatch(sentence) || LooksBack.IsMatch(sentence))
        {
            return false;
        }

        DateOnly[] days =
        [
            .. Dates.Matches(sentence)
                .Select(date => DateOnly.TryParseExact(date.Groups[1].Value + " " + date.Groups[2].Value + " " + date.Groups[3].Value, "MMMM d yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? (DateOnly?)day : null)
                .OfType<DateOnly>()
                .Where(day => day <= filed),
        ];

        return days.Length == 0 || filed.DayNumber - days.Max().DayNumber <= NewWithin;
    }

    // The companies a filing names as its own company's subsidiaries, and those of them the company itself comes under: a new parent
    // it formed, which stands for it from then on. What else comes under such a parent joins the company there where no cash is paid
    // for a share, and is bought by it where some is.
    sealed record ItsOwn(IReadOnlyList<string> Named, IReadOnlyList<string> Parents, bool Acquires, bool PaysCash)
    {
        public static ItsOwn In(IReadOnlyList<string> sentences)
        {
            string[][] named = [.. sentences.SelectMany(sentence => ItsOwnSubsidiary.Matches(sentence)).Select(one => one.Groups.Values.Skip(1).Select(name => name.Value.Trim()).Where(name => name.Length > 0).ToArray())];
            string[] above = [.. sentences.SelectMany(sentence => ComesUnder.Matches(sentence)).Select(under => under.Groups[1].Value)];

            return new ItsOwn(Of(named), Of(named.Where(names => names.Any(name => above.Any(parent => parent.StartsWith(name, StringComparison.Ordinal))))), sentences.Any(AcquiresAnother.IsMatch), sentences.Any(PaysCashForAShare.IsMatch));

            // Every name each of some companies is given in the text.
            static string[] Of(IEnumerable<string[]> companies) => [.. companies.SelectMany(names => names).Distinct(StringComparer.Ordinal)];
        }

        // A sentence with such a parent written as the company, but where another is said to belong to it.
        public string AsTheCompany(string sentence) => Parents.Aggregate(sentence, (said, parent) =>
            new Regex(@"(?<!\b(?:subsidiar(?:y|ies) of|owned by) (?:the )?)(?<![A-Z][\w&'\-]* )\b" + Regex.Escape(parent) + @"\b", RegexOptions.CultureInvariant, BuyoutText.Longest).Replace(said, BuyoutText.Company));

        public bool IsIn(string sentence) => Named.Any(name => sentence.Contains(name, StringComparison.Ordinal));

        public bool Is(string words) => Named.Any(name => words.StartsWith(name, StringComparison.Ordinal));

        public bool IsAParent(string words) => Parents.Any(name => words.StartsWith(name, StringComparison.Ordinal));
    }

    static IEnumerable<Sign> SignsOf(string sentence, ItsOwn own)
    {
        foreach (var merger in Mergers(sentence, own))
        {
            yield return merger;
        }

        if (TurnsItsShares(sentence))
        {
            yield return Sign.SharesTurned;
        }

        if (PaysItsHolders.Match(sentence) is { Success: true } paid && !paid.Groups["after"].Value.Contains(BuyoutText.Company, StringComparison.Ordinal) && !HandsOutShares.IsMatch(sentence))
        {
            yield return Sign.HoldersPaid;
        }

        if (TakesOverAnother.IsMatch(sentence))
        {
            yield return Sign.Buys;
        }
        else if (OffersForItsShares.IsMatch(sentence) && !OtherPaper.IsMatch(sentence))
        {
            yield return Sign.Offered;
        }

        if (IsAcquired.IsMatch(sentence) && !NotTheWhole.IsMatch(sentence))
        {
            yield return Sign.Acquired;
        }
    }

    // Each merger a sentence states, by which side of "with and into" the company stands on and whose subsidiary comes out of it. One
    // that puts the company under a subsidiary of its own is a change of its own form, and one that puts another there too joins the
    // two under a new parent. What comes out of a merger into the company is the company, so what that merges into takes it over. The
    // two sides' banks merge either way round, which says nothing of the two.
    static IEnumerable<Sign> Mergers(string sentence, ItsOwn own)
    {
        var into = Into.Matches(sentence).ToArray();
        var survived = false;

        for (var at = 0; at < into.Length; at++)
        {
            var before = sentence[(at == 0 ? 0 : into[at - 1].Index + into[at - 1].Length)..into[at].Index];
            var after = into[at].Index + into[at].Length;
            var ends = at + 1 < into.Length ? after + BeforeTheLastStep(sentence[after..into[at + 1].Index]) : sentence.Length;
            var merged = LastStep.Replace(before, string.Empty);
            var party = at > 0 && merged.Length == before.Length ? merged[NameItOpensOn.Match(merged).Length..] : merged;
            var survivor = sentence[after..Math.Min(ends, after + 700)];
            string[] owners = [.. OwnersIn(survivor)];
            string[] sides = [.. OwnersIn(merged)];
            var anothers = owners.Any(owner => !IsTheCompanys(owner));
            var itsOwn = owners.Any(IsTheCompanys);
            var itself = TheCompanyItself.IsMatch(survivor);

            if (itself)
            {
                yield return anothers ? Sign.MergedAway
                    : itsOwn || sides.Any(own.IsAParent) ? Sign.OwnMerger
                    : MadeToMerge.IsMatch(party) && !sides.Any(IsTheCompanys) ? Sign.PerhapsMergedAway : Sign.Buys;
            }
            else if ((Merges.IsMatch(merged) || (survived && TheSurvivorMerges.IsMatch(merged))) && !EndsOnItsSubsidiary.IsMatch(merged))
            {
                yield return itsOwn || own.Is(survivor) || (OfItsOwn.IsMatch(survivor) && !anothers) ? Sign.OwnMerger : Sign.MergedAway;
            }
            else if ((itsOwn || sides.Any(IsTheCompanys)) && !OfABank.IsMatch(merged))
            {
                yield return !own.PaysCash && owners.Concat(sides).Any(own.IsAParent) ? Sign.MergedAway : Sign.Buys;
            }

            survived = itself;
        }

        IEnumerable<string> OwnersIn(string words) => OwnedBy.Matches(words).Select(owner => (owner.Groups[1].Success ? owner.Groups[1] : owner.Groups[2]).Value);

        bool IsTheCompanys(string owner) => owner.StartsWith(BuyoutText.Company, StringComparison.Ordinal) || own.Is(owner);

        // What stands between two mergers tells of the first up to where the next one's own words begin.
        static int BeforeTheLastStep(string between) => LastStep.Match(between) is { Success: true } next ? next.Length : between.Length;
    }

    // Whether every share of the company turns into something else, and is no share of its own or of what survives, nor a right, an
    // option or a preferred share alone.
    static bool TurnsItsShares(string sentence) =>
        SharesTurn.Match(sentence) is { Success: true } turned
        && !OtherThanShares.IsMatch(turned.Value[..turned.Value.IndexOf(BuyoutText.Company, StringComparison.Ordinal)])
        && !InTheEventOf.IsMatch(sentence)
        && !IntoTheSurvivors.IsMatch(turned.Groups["after"].Value)
        && !IntoItsOwn.IsMatch(turned.Groups["after"].Value);

    const string Co = @"\[co\]";

    const string Plan = "(?:merger|transaction|combination|arrangement|reorgani[sz]ation|acquisition|amalgamation|implementation) agreement|agreement and plan of|plan of merger";

    const string EveryShareOf =
        "(?:(?:all|the|entire|remaining|issued|and|to be issued|outstanding|of|common|ordinary|capital|equity|voting|share|shares|stock|interests?|securities|units|in)(?:,? |, )){0,14}"
        + @"(?:[^,;()]{0,30}(?:nominal|par) value[^,;()]{0,30}(?: ?\([^()]{0,60}\))?,? (?:of|in) (?:the )?)?";

    const string NotItsOwn = "(?! ?(?:'s?|Holdings|Notes|Interests|common stock from))";

    static readonly Regex TellsOfADeal = Of(
        "plan of merger|merger agreement|plan of (?:amalgamation|reorgani[sz]ation|arrangement)|combination agreement|scheme of arrangement|transaction agreement|arrangement agreement|agreement and plan|purchase agreement",
        @"(?:tender|exchange|cash) offer|definitive agreement|\bmerger\b");

    static readonly Regex ChangesItsForm = Of(@"251\(g\)|holding company (?:reorgani[sz]ation|structure|formation)|reincorporat|redomicil|redomestic");

    static readonly Regex Into = Of(@"\bwith and into (?:the )?");

    // What is the company's is not the company.
    static readonly Regex TheCompanyItself = new("^" + Co + "(?!')", RegexOptions.CultureInvariant, BuyoutText.Longest);

    // A merger into a company that bears the company's name, or into its subsidiary, is one of its own where nothing says who owns it.
    static readonly Regex OfItsOwn = new("^(?:." + BuyoutText.LikeItsOwn + @"|its (?:[\w-]+,? ){0,4}subsidiary\b)", RegexOptions.CultureInvariant, BuyoutText.Longest);

    // Between two mergers the words open on the name the first one merges into, which is not what merges next.
    static readonly Regex NameItOpensOn = new(@"^[^,;()]*?(?=,|;| \(| with | and )", RegexOptions.CultureInvariant, BuyoutText.Longest);

    // A list of mergers states each after its number or after when it follows, and only the last before the words is the one they are of.
    static readonly Regex LastStep = new(
        @"^.*(?:\((?:i{1,3}|iv|v|[1-9]|[a-e])\) |; |, pursuant to which,? |\band,? (?:immediately|promptly|then|thereafter|following|after|as soon as)\b[^,;]{0,80}, (?=[A-Z\[]))",
        RegexOptions.CultureInvariant,
        BuyoutText.Longest);

    static readonly Regex OwnedBy = Of(
        @"\bsubsidiar(?:y|ies) of (?:the )?(\[co\](?!'s? (?:parent|acqui))|[A-Za-z][^,.;()]{0,40})",
        @"\bowned(?:,)? (?:directly |indirectly |solely |or )*by (?:the )?(\[co\]|[A-Za-z][^,.;()]{0,40})");

    static readonly Regex MadeToMerge = Of(@"merger ?(?:sub|co)|\bsub\b|subsidiary|acquisition|purchaser|newco");

    const string CalledSo = @"(?: ?\((?:the |or )?""\s*([^""]{2,40}?)\s*""(?: or (?:the )?""\s*([^""]{2,40}?)\s*"")?\))?";

    static readonly Regex ItsOwnSubsidiary = Of(
        Co + @"(?:,[^,;()]{0,60})?(?: ?\([^()]{0,60}\))?,? and its (?:(?:direct|indirect|new|newly[- ]formed|wholly[- ]owned),? )*subsidiary,? ([A-Z][^,;()]{1,60})(?:,[^;()]{0,120})?" + CalledSo,
        @"(?-i:([A-Z][\w&'\-\u0001]*(?: [A-Z][\w&'\-\u0001]*){0,6}))(?:,? (?:Inc|LLC|Corp|LP|Ltd))?" + CalledSo + @", an? (?:[^,;()]{0,80} )?subsidiary of (?:the )?\[co\](?!')" + CalledSo);

    // The company comes out of a merger as another's subsidiary, or becomes one.
    static readonly Regex ComesUnder = Of(
        Co + @"(?: and [^,.;()]{1,60}?)?(?: (?:as|being|the|to|will|shall|would|then|thereafter))* (?:surviv|becom|continu)\w*(?:[^,.;()]|, (?=(?:direct|indirect|wholly)\b)){0,140}?\bsubsidiar(?:y|ies) of (?:the )?([A-Za-z][^,.;()]{0,40})");

    static readonly Regex AcquiresAnother = Of(
        @"(?<!\bof (?:the )?)" + Co + @"(?:,[^,.;]{0,80},)? (?:will|would|shall|to|has agreed to|agreed to|agrees to|is to) acquire (?:(?:(?:substantially )?all\b|100%)[^.;]{0,90}? of )?(?:the )?"
        + @"(?-i:(?>[A-Z][\w&\-]*(?: [A-Z][\w&\-]*)*))(?!')");

    static readonly Regex PaysCashForAShare = Of(@"\bright to receive\b[^;]{0,200}?\$\s?\d[^ ]*(?: per share)? in cash\b");

    static readonly Regex EndsOnItsSubsidiary = new(@"(?:subsidiary of|owned by) (?:the )?\[co\][^.;]{0,120}$", RegexOptions.CultureInvariant, BuyoutText.Longest);

    static readonly Regex Merges = Of(
        Co + @"\s*(?:\([^()]{0,160}\)\s*)?(?:,(?! and (?-i:[A-Z]))[^,]{0,80},\s*)?(?:will|shall|would|is to|to|is|be|being|agreed to|and|has)?\s*(?:then |also |subsequently |immediately |thereafter |be |automatically )*"
            + @"(?:merged?|merging|merger|consolidated?)?\s*(?:\([^()]{0,160}\)\s*)?,?\s*$",
        "merger of (?:the )?" + Co + @"\s*$");

    static readonly Regex TheSurvivorMerges = Of(@"\bsurviving (?:entity|corporation|company) (?:will|shall|would) (?:then |also |subsequently |immediately |thereafter |be |automatically )*merged?\s*$");

    static readonly Regex OfABank = Of(@"\bbank\b");

    // An award of shares, or how many shares of all its classes there are, is no share that turns.
    static readonly Regex SharesTurn = Of(
        @"\b(?:each|every|all)\b(?! classes\b|,?(?: an?)? ""?\[co\] [^.;,]{0,60}?\b(?:awards?|units?)\b)[^.;]{0,170}?(?:\bshares? of (?:the )?(?:(?:class [a-z]|voting|common|capital|ordinary|outstanding|issued|and|public|series [a-z]) )*(?:stock|shares?)?"
        + @"(?:,? (?:with )?(?:no |without |nominal |a )?par value[^;.]{0,60}?| \([^()]{0,120}\)|, | )*(?:of|in) (?:the )?\[co\]|\bshares? (?:of|in) (?:the )?\[co\]"
        + @"|\[co\](?:'s?)? (?:(?:issued|and|outstanding|class [a-z]|common|ordinary|capital|voting|public) )*(?:stock|shares?)\b)"
        + @"[^;]{0,1500}?(?:right to receive|exchanged for|converted (?:automatically )?into|converted to)(?<after>[^;.]{0,220})");

    static readonly Regex OtherThanShares = Of(@"\b(?:awards?|options?|warrants?|units?|rsus?|notes?|holders?|psus?|deferred|rights?|preferred)\b");

    static readonly Regex InTheEventOf = Of("in the event of (?:a|any) (?:merger|reorgani)");

    static readonly Regex IntoTheSurvivors = Of("^[^;.]{0,60}(?:the|such|its) surviv");

    static readonly Regex IntoItsOwn = Of(@"^[^;.,]{0,80}\bshares? of (?:the )?(?:[\w-]+ ){0,4}?\[co\]");

    static readonly Regex PaysItsHolders = Of(
        @"(?:holders? of (?:the )?(?:shares of )?(?:common stock of )?\[co\](?!'?s? [^.;,]{0,40}?\b(?:notes?|preferred|debentures?|bonds|warrants?|options?)\b)|\[co\](?:'s?)? (?:stockholders|shareholders|unitholders|common stockholders)|(?:stockholders|shareholders|unitholders) of (?:the )?\[co\])"
        + @"[^.;]{0,120}?(?:will|would|to|shall|are entitled to) (?:be entitled to )?(?:elect to )?receive[^.;]{0,200}?(?:\$\s?\d[^.;]{0,60}?(?:per|in cash|for each)|in cash|shares? of|for each)(?<after>[^.;]{0,120})");

    // A company that hands its holders the shares of a part of itself pays them nothing for their own.
    static readonly Regex HandsOutShares = Of(@"\bno (?:further )?action\b|\bspin-?off\b|\bdistribut");

    // What is offered for the shares can be the company's own, so nothing after "for" says whose shares are bought.
    static readonly Regex OffersForItsShares = Of(
        @"\b(?:tender|exchange|cash)?\s*offer\b[^.;]{0,260}?\bto (?:purchase|acquire|exchange)[^.;]{0,140}?\b(?:any and all|all|each)\b[^.;]{0,160}?(?:shares|stock)(?:(?! for )[^.;]){0,220}?(?:of|in) (?:the )?\[co\]");

    static readonly Regex TakesOverAnother = Of(
        @"\b(?:become|becoming|surviv\w+[^.;]{0,60}? as|continu\w+[^.;]{0,60}? as) (?:a |an )?(?:(?:direct|indirect|new|wholly[- ]owned|or|and),? )*subsidiary of (?:the )?\[co\]",
        @"\bsubsidiar(?:y|ies) of (?:the )?\[co\][^.;]{0,120}?\b(?:will|would|shall|to) (?:commence|make|launch)[^.;]{0,60}?\boffer");

    // What a loan forbids its borrower names every deal there is.
    static readonly Regex Covenant = Of(@"\b(?:shall|will) not\b[^.;]{0,80}?\b(?:permit|be a party)\b|\bnor (?:shall|will) (?:it|they|any)\b[^.;]{0,40}?\bpermit\b|\brestricted subsidiar");

    static readonly Regex OtherPaper = Of(@"\bnotes\b|debentures|preferred");

    // Between an agreement and "to be acquired" no paper stands, since then it is the paper that is bought and not the company.
    static readonly Regex IsAcquired = Of(
        Co + @"(?: \([^()]{0,80}\))?,?[^.;]{0,60}?\b(?:agreement|agreed|agrees)\b(?:(?!\b(?:shares?|stock|notes|assets|securities)\b)[^.;]){0,60}?\bto be(?:ing)? (?:acquired|purchased|taken private|bought)\b",
        Co + " (?:will|would|is to|shall) be (?:acquired|purchased|taken private) by",
        @"\bagree(?:ment|d|s)?\b[^.;]{0,200}?(?<!\bnot )\b(?:will|would|to|shall) (?:acquire|purchase|buy) " + EveryShareOf + Co + NotItsOwn,
        @"\b(?:will|would|shall) (?:acquire|purchase|buy) " + EveryShareOf + Co + NotItsOwn);

    static readonly Regex NotTheWhole = Of(
        @"\b(?:options?|warrants?|rights?|awards?|units?|obligation|elect)\b[^.;]{0,60}?to (?:acquire|purchase|buy)",
        @"(?:proposal|withdr\w+|interest|considering|intention|unsolicited)[^.;]{0,80}?to (?:acquire|purchase|buy)");

    static readonly Regex EndsADeal = Of(
        @"\b(?:agreed|agree|elected|decided|determined|delivered|provided|gave|given|sent|received|exercised|notice|notif\w+|mutual\w*)\b[^.;]{0,200}?\bterminat\w*[^.;]{0,160}?(?:" + Plan + ")",
        @"\bterminat(?:ed|ing)\b[^.;]{0,90}?(?:" + Plan + ")",
        "(?:" + Plan + @")[^.;]{0,420}?\b(?:was|has been|were|have been|is|had been|been|be) (?:\w+ly )?(?:and \w+ly )?terminated",
        "(?:" + Plan + @")[^.;]{0,120}?\bterminated (?:automatically|by its terms|in accordance|effective|on)",
        @"terminat(?:ion|e) of (?:the |its |their )?(?:\w+ ){0,4}?(?:" + Plan + ")");

    // The words that make an end a condition and no event. The month is a capital word, so "may" is read as written.
    static readonly Regex OnlyIf = new(
        @"\bmay\b|(?i:\b(?:if|might|could|unless|in the event|(?:upon|or) (?:the |any |a )?(?:valid |such )?terminat\w*|any termination|circumstances|right to terminate|rights? of|termination (?:fee|rights?|date)|prior to (?:the )?terminat\w*|until|would be required"
        + @"|either party|earlier of|earliest|subject to|(?:will|shall) terminate|terminates? upon)\b)",
        RegexOptions.CultureInvariant,
        BuyoutText.Longest);

    static readonly Regex Enters = Of(@"\bentered into\b[^.;]{0,120}?\b(?:" + Plan + ")", @"\benter(?:ed)? into\b[^.;]{0,80}?\bdefinitive (?:merger |transaction )?agreement");

    static readonly Regex SaysTerminated = Of("terminat");

    static readonly Regex LooksBack = Of(@"\bas previously|\bpreviously (?:announced|disclosed|reported|entered)|\bas (?:disclosed|reported|announced)\b|\bpreviously-(?:announced|disclosed)");

    static readonly Regex Dates = new(@"\b(January|February|March|April|May|June|July|August|September|October|November|December) (\d{1,2}),? (\d{4})\b", RegexOptions.CultureInvariant, BuyoutText.Longest);

    static Regex Of(params string[] ways) => new(string.Join('|', ways), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, BuyoutText.Longest);
}
