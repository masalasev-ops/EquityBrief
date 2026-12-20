using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Facts;

namespace EquityBrief.Core.Research;

// What a figure in prose is read as.
//
// Only the first is a number the facts file has to hold. The others are numbers
// that are not figures: a year standing alone, a quarter's label, the length of a
// window an average is taken over, and a date, each of which is checked in its
// own way or exempted by rule, and the last is a figure written so nothing can
// match it, which is refused rather than passed.
public enum FigureKind
{
    Figure,
    Year,
    Label,
    Window,
    Date,
    Unmatchable,
}

// One number read out of a sentence.
//
// `Magnitude` is the number as written with its separators removed and its sign
// dropped, `Decimals` is the precision the prose itself states, and `Scale` is
// the multiplier its unit word carries. Precision is read off the prose rather
// than chosen, because what the rule allows is a rounding of a computed value at
// the precision a sentence states and never a number nobody computed.
public sealed record ProseFigure(
    string Text,
    FigureKind Kind,
    decimal Magnitude,
    int Decimals,
    decimal Scale,
    bool Percent,
    DateOnly? Date,
    int? Month,
    int? Day);

// One sentence and the documents it cites, by their position in the section's
// own source list, whether it cites the night's stored figures, and the claims it
// cites by their number in the list the short version and the headline are handed.
public sealed record ProseSentence(string Text, IReadOnlyList<int> Citations, bool CitesNight = false, IReadOnlyList<int>? Claims = null)
{
    public IReadOnlyList<int> ClaimsCited => Claims ?? [];
}

// One thing wrong with a section, with the text a person needs to see.
public sealed record ClaimFinding(string Sentence, string Offending, string Reason);

// The checker's reading of one section.
public sealed record ClaimVerdict(IReadOnlyList<ClaimFinding> Findings, bool NoAdmissibleSource)
{
    public bool Passes => Findings.Count == 0 && !NoAdmissibleSource;

    // The line a surface draws and the reason a row stores, in one place so the
    // two cannot describe one refusal differently.
    public string Reason =>
        NoAdmissibleSource
            ? ClaimRules.NoAdmissibleSource
            : string.Join("; ", Findings.Select(finding => $"{finding.Reason}: {finding.Offending}"));
}

// The claim checker's rules, as functions of the text, the facts file and the
// stored documents a section cites.
//
// Two rules and they fail apart. Every figure in the prose is a rounding of a
// value the facts file holds, at the precision the prose states.
// see: Every number in written prose must exist in the facts file
// And every sentence names a stored document that admissibility admitted, by a
// marker the section's source list resolves, or the night's stored figures.
// see: Every researched claim must name a stored source document
// see: A sentence names the night's stored figures by [N] and a document by its marker, and a figure in a sentence citing documents alone is one they state
//
// The checker reads the admissibility verdict on the row and never applies the
// test again, which 6.0 ruled: the test runs on a document as it is fetched, and
// the runner is what fetches.
public static class ClaimRules
{
    // ---- the sections ----

    // Figure 12.2's lane table, in its own order and by its own names, which is
    // what the `section` column holds. `claim-admissibility` reads the table back
    // against this list in both directions, so a section added to the figure and
    // not here, or named differently in either, is a failure rather than a
    // section the checker holds to the wrong rule.
    public static readonly string[] Sections =
    [
        "The cause of each large move",
        "What the company sells",
        "The segment commentary",
        "What management said",
        "The industry cycle",
        "The dated calendar items",
        "The two cases",
        "The risks, each with what would confirm it",
        "The short version",
        "The headline",
    ];

    // The two sections written last, from the claims the checker accepted in every other section, and held to those
    // claims rather than to documents.
    // see: The short version and the headline are written last from the accepted claims alone, and code writes each where none is accepted
    public const string ShortVersionSection = "The short version";
    public const string HeadlineSection = "The headline";

    public static readonly string[] WrittenLast = [ShortVersionSection, HeadlineSection];

    public static bool IsWrittenLast(string section) => WrittenLast.Contains(section, StringComparer.Ordinal);

    // A section no pass writes: its stored rows stand, no page draws them, and a name
    // holding nothing else holds no research.
    // see: The key under each figure is retired with the overnight queue that wrote it, and its stored rows are drawn nowhere
    public const string RetiredKey = "The key under each figure";

    // The one section held to a third rule, because every sentence in it is about a
    // move the facts file dates. A document published months after a move cannot
    // be what caused it, and the first draft a model wrote for this section said
    // exactly that about a February move and an August release.
    // see: A cause of a move rests only on a document published inside that move
    public const string CauseSection = "The cause of each large move";

    // The one section whose every date is a document's rather than the facts file's,
    // because what it lists is events a filing or an article dates that fall after the
    // night the file was computed for, and the file carries none of them. A date in it is
    // held to a document the sentence cites and to that night.
    // see: A dated calendar item's date rests on a document the sentence cites and falls after the night the facts were computed for
    public const string CalendarSection = "The dated calendar items";

    // The one section written per theme rather than per name, into the theme store, and
    // read by every name whose industry the theme is. A theme has no facts file, so every
    // figure in it is refused, which is the rule and not a gap in it.
    // see: Industry research is per theme, not per name
    // see: A theme section states no figure, because nothing the store holds is computed for an industry
    public const string CycleSection = "The industry cycle";

    // ---- the reasons ----

    public const string UnmatchedFigure = "a figure the facts file does not hold";
    public const string UnmatchableFigure = "a figure written in words, which nothing can match";
    public const string UnknownWindow = "a window the facts file names no figure for";
    public const string UnknownDate = "a date the facts file does not hold";
    public const string Uncited = "a sentence naming no document";
    public const string CitationOutOfRange = "a citation past the section's own source list";
    public const string NotStored = "a citation to a document that is not stored";
    public const string RefusedSource = "a citation to a document admissibility refused";
    public const string NoAdmissibleSource = "no admissible source was found";
    public const string CauseNamingNoMove = "a cause naming the session of no move the facts file holds";
    public const string CauseOutsideItsMove = "a citation to a document published outside the move it gives the cause of";
    public const string DateNoCitedDocumentCarries = "a date no document the sentence cites carries";
    public const string DateNotAfterTheNight = "a date on or before the night the facts file was computed for";
    public const string FigureNamedForAnotherPeriod = "a figure the facts file holds for a period longer than a quarter, in a sentence naming a period of another length";
    public const string ClaimOfCandour = "a sentence claiming candour in the word the corpus bans";
    public const string EmDashed = "a sentence carrying an em dash";
    public const string TwoCasesWithoutSides = "two cases not written as the bull case and the bear case";
    public const string FigureNoCitedDocumentHolds = "a figure no document the sentence cites states";
    public const string UnusableAnswer = "an answer written as a JSON object or list rather than prose";
    public const string QuotationNoCitedDocumentHolds = "a quotation no document the sentence cites holds word for word";
    public const string FigureAnotherRegionOwns = "a figure another region of the page draws";
    public const string ClaimUncited = "a sentence naming no claim";
    public const string ClaimOutOfRange = "a citation past the claims listed";
    public const string NotAClaim = "a citation to a document or the night's figures where the claims alone are cited";
    public const string FigureNoCitedClaimStates = "a figure no claim the sentence cites states";
    public const string FigureTheTilesShow = "a figure the tiles under the headline show";
    public const string QuotationNoCitedClaimHolds = "a quotation no claim the sentence cites holds word for word";
    public const string DateNoCitedClaimCarries = "a date neither the facts file nor a claim the sentence cites carries";
    public const string HeadlineFigure = "a figure in the headline";
    public const string HeadlineSentences = "a headline of more than one sentence";
    public const string ShortVersionTooManyParagraphs = "a short version of more than three paragraphs";
    public const string ShortVersionLongParagraph = "a paragraph of the short version holding more than five sentences";
    public const string NoClaims = "no claims stored beside it to hold it to";
    public const string GrowthAsAMultiple = "a growth on a year earlier written as a number of times the earlier figure";
    public const string TwoCasesLongSide = "a case of more than six sentences";

    // The short version is the page's summary: three paragraphs of a few sentences, each choosing the claims that matter
    // most, since the regions beneath draw every claim in full. A draft restating every claim reads as the page again, and
    // its retry is told the bound it passed.
    // see: The short version and the headline are written last from the accepted claims alone, and code writes each where none is accepted
    public const int ShortVersionParagraphs = 3;
    public const int ShortVersionParagraphSentences = 5;

    // The one section read from the newest and the previous results releases, in the release's own words: what management
    // said of its guidance against the release before, what is working and what is not. The words its three parts open on.
    // see: What management said is written from the newest and the previous results releases, and a quotation in any section appears word for word in a document it cites
    public const string ManagementSection = "What management said";
    public const string GuidanceOpens = "On guidance";
    public const string WorkingOpens = "What is working";
    public const string NotWorkingOpens = "What is not working";

    // The mark a sentence cites the night's stored figures by: those the night computed and those code copied from a
    // filing or the provider, which is the facts file. A figure in a sentence citing it is held to the facts file
    // alone, and one in a sentence citing documents and not it is held to their text as well.
    // see: A sentence names the night's stored figures by [N] and a document by its marker, and a figure in a sentence citing documents alone is one they state
    public const string NightMark = "[N]";

    // The first day a pass wrote sections the checker held a figure to the documents its sentence cites, and a researched
    // section dated before it is drawn saying so. A press runs the newest night's build, so the date is the day the store
    // holds no section written without the check after, read off the passes the store holds and not off a merge.
    public static readonly DateOnly CitationCheckFrom = new(2026, 10, 10);

    // ---- the two cases ----

    // The section holding the case for a name and the case against it, and the words each case opens on.
    public const string TwoCasesSection = "The two cases";
    public const string CaseFor = "The bull case";
    public const string CaseAgainst = "The bear case";

    // Each case is the points that matter most and what it needs at the next report, a sentence each, read beside the
    // short version that sums the page up: a case restating every accepted claim reads as the page again.
    // see: Each of the two cases holds at most six sentences, the last saying what it needs at the next report
    public const int TwoCasesSideSentences = 6;

    // A section's claims in the order they were written: each sentence as the checker reads it, each
    // paragraph read on its own so a paragraph's end is always a claim's end.
    public static IReadOnlyList<string> Rows(string prose) =>
    [
        .. prose.Split(["\r\n\r\n", "\n\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(paragraph => Sentences(paragraph))
            .Select(sentence => sentence.Text),
    ];

    // The two cases cut into the case for and the case against, where the rows open on the bull case: the
    // case against starts at the first row opening on the bear case, whichever paragraph that row is in,
    // and runs to the end. None where the rows say neither, since a boundary guessed at would put one
    // case's words under the other's. The page draws the two halves by this cut and the checker refuses
    // a draft it cannot make.
    // see: The two cases are asked to argue a fact on one side only, and a draft doing otherwise is counted rather than refused
    public static (IReadOnlyList<string> For, IReadOnlyList<string> Against)? CaseSides(IReadOnlyList<string> rows)
    {
        if (rows.Count == 0 || !rows[0].StartsWith(CaseFor, StringComparison.Ordinal))
        {
            return null;
        }

        var against = -1;

        for (var at = 1; at < rows.Count; at++)
        {
            if (rows[at].StartsWith(CaseAgainst, StringComparison.Ordinal))
            {
                against = at;

                break;
            }
        }

        return against < 0 ? null : ([.. rows.Take(against)], [.. rows.Skip(against)]);
    }

    // The figures the case for carries that the case against carries too: a figure of the case for matched by one of
    // the case against, both percentages or neither, whose values agree within the coarser of the two roundings the
    // prose writes, each as the case for wrote it and once. None where the cut cannot be made, which the checker
    // refuses, so a draft whose sides nobody can tell apart is not read as carrying nothing on both. Dates, years,
    // labels and windows are not figures here, since one date may rightly open both cases.
    // see: The two cases are asked to argue a fact on one side only, and a draft doing otherwise is counted rather than refused
    public static IReadOnlyList<string>? FiguresOnBothSides(string prose)
    {
        if (CaseSides(Rows(prose)) is not { } sides)
        {
            return null;
        }

        static ProseFigure[] Read(IEnumerable<string> rows) =>
            [.. rows.SelectMany(Figures).Where(figure => figure.Kind == FigureKind.Figure)];

        static decimal Value(ProseFigure figure) => figure.Magnitude * figure.Scale;

        static decimal HalfUnit(ProseFigure figure)
        {
            var unit = 1m;

            for (var place = 0; place < figure.Decimals; place++)
            {
                unit /= 10m;
            }

            return unit * figure.Scale / 2m;
        }

        var against = Read(sides.Against);

        return
        [
            .. Read(sides.For)
                .Where(one => against.Any(other =>
                    other.Percent == one.Percent && Math.Abs(Value(one) - Value(other)) <= Math.Max(HalfUnit(one), HalfUnit(other))))
                .Select(one => one.Text)
                .Distinct(StringComparer.Ordinal),
        ];
    }

    // What a two cases draft the cut cannot make is missing, which is what its refusal names in place of
    // one of the draft's own sentences.
    static string? SidesMissing(IReadOnlyList<string> rows) =>
        rows.Count == 0 || CaseSides(rows) is not null
            ? null
            : !rows[0].StartsWith(CaseFor, StringComparison.Ordinal)
                ? "the first sentence does not open on \"" + CaseFor + "\""
                : "no sentence opens on \"" + CaseAgainst + "\"";

    // The corpus's two prose rules, held to every written sentence of every section as they
    // are to every file the repository tracks. The word is assembled from its parts, as the
    // corpus's own check assembles it, so this file is not an occurrence of it; any form of
    // it is refused, as the corpus refuses one.
    // see: A written sentence carrying the word the corpus bans or an em dash is refused as an uncited one is
    static readonly string BannedWord = "hon" + "est";

    static readonly string EmDash = ((char)0x2014).ToString();

    // Whether a written sentence carries the word the corpus bans or an em dash.
    public static bool UnfitWords(string text) =>
        text.Contains(BannedWord, StringComparison.OrdinalIgnoreCase) || text.Contains(EmDash, StringComparison.Ordinal);

    // ---- the check ----

    // One section against its facts file and the stored rows its source list
    // resolves to, in the list's order, with a null where an id resolves to no
    // stored row. The risks are checked with the fields their prose was composed
    // from, which a risks draft stored without is refused for.
    public static ClaimVerdict Check(
        string section,
        string prose,
        IReadOnlyList<Fact> facts,
        IReadOnlyList<StoredDocument?> sources,
        DateOnly? night = null,
        string? parts = null)
    {
        // The short version and the headline rest on the claims handed to them and on no document.
        if (IsWrittenLast(section))
        {
            return CheckWrittenLast(section, prose, facts, parts);
        }

        // A section whose source list holds nothing admitted has no sentence that
        // could be written, so it is not read at all. It goes to fallback on its
        // first check rather than being handed a retry, because a rewrite cannot
        // create a source.
        if (!sources.Any(source => source is { Admitted: true }))
        {
            return new ClaimVerdict([], NoAdmissibleSource: true);
        }

        // An answer that is JSON is no section in any of them, an empty answer stored as an error object among them, and
        // its sentences are not read. The risks are asked for as an object, so one that is not their fields is refused as
        // that, and its retry told to answer with the object the section asks for rather than in prose.
        if (IsJson(prose))
        {
            // A field the answer repeats is named, its retry told to give each field once.
            return new ClaimVerdict(
                [JsonAnswers.RepeatedField(prose) is { } repeated ? new ClaimFinding(string.Empty, repeated, RiskFields.RepeatsAField)
                    : RiskFields.IsRisks(section) ? new ClaimFinding(string.Empty, "the answer", RiskFields.NotFields) : new ClaimFinding(string.Empty, Excerpt(prose), UnusableAnswer)],
                NoAdmissibleSource: false);
        }

        var findings = new List<ClaimFinding>();
        var cause = string.Equals(section, CauseSection, StringComparison.Ordinal);
        var stated = new Dictionary<int, DocumentFigures>();
        var calendar = string.Equals(section, CalendarSection, StringComparison.Ordinal);
        var moves = cause ? MoveWindows.In(facts) : [];

        // The two cases are refused where the case for and the case against cannot be told apart, since
        // the page draws them as two halves and a rule reading one side against the other has none to read.
        if (string.Equals(section, TwoCasesSection, StringComparison.Ordinal) && Rows(prose) is var rows)
        {
            if (SidesMissing(rows) is { } missing)
            {
                findings.Add(new ClaimFinding(rows[0], missing, TwoCasesWithoutSides));
            }
            else if (CaseSides(rows) is { } sides)
            {
                foreach (var side in new[] { sides.For, sides.Against }.Where(side => side.Count > TwoCasesSideSentences))
                {
                    findings.Add(new ClaimFinding(string.Empty, Excerpt(side[TwoCasesSideSentences]), TwoCasesLongSide));
                }
            }
        }

        // The risks' fields, and the fact names and levels in their prose read past by the number rule, since
        // a fact's name may carry digits and a level is held by a rule of its own.
        // see: Each risk is returned as fields and confirmed by a listed fact or an event of one kind, and no two risks share either
        var risks = RiskFields.IsRisks(section);
        IReadOnlyList<string> fieldNames = risks ? RiskFields.NamedByFields(parts) : [];

        // The figures the section's own region draws, which are the only ones it writes as figures.
        // see: Each figure of the facts file is owned by one region of the page, and a written section writes only the figures its own region owns
        IReadOnlyList<Fact>? owned = FactOwners.Governs(section) ? FactOwners.Split(section, facts).Own : null;

        if (risks)
        {
            findings.AddRange(RiskFields.Check(parts, facts));
        }

        foreach (var sentence in Sentences(prose))
        {
            var named = PeriodsNamed(sentence.Text);

            if (cause)
            {
                findings.AddRange(CauseFindings(sentence, moves, sources));
            }

            if (sentence.Citations.Count == 0 && !sentence.CitesNight)
            {
                findings.Add(new ClaimFinding(sentence.Text, sentence.Text, Uncited));
            }

            // A figure in a sentence citing documents and not the night's figures is one a document it cites states, as
            // well as one the facts file holds.
            var heldToDocuments = sentence.Citations.Count > 0 && !sentence.CitesNight;

            if (sentence.Text.Contains(BannedWord, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new ClaimFinding(sentence.Text, sentence.Text, ClaimOfCandour));
            }

            if (sentence.Text.Contains(EmDash, StringComparison.Ordinal))
            {
                findings.Add(new ClaimFinding(sentence.Text, sentence.Text, EmDashed));
            }

            foreach (var cited in sentence.Citations)
            {
                if (cited < 1 || cited > sources.Count)
                {
                    findings.Add(new ClaimFinding(sentence.Text, $"D{cited}", CitationOutOfRange));
                }
                else if (sources[cited - 1] is not { } source)
                {
                    findings.Add(new ClaimFinding(sentence.Text, $"D{cited}", NotStored));
                }
                else if (!source.Admitted)
                {
                    findings.Add(new ClaimFinding(sentence.Text, $"D{cited} ({source.Admissibility})", RefusedSource));
                }
            }

            // A quotation is a document's own words, word for word in a document the sentence cites, so a paraphrase set in
            // quotation marks is refused as a figure no document states is. A sentence citing nothing is refused whole by its
            // own rule, and its quotations are not read again, which would name every string of an answer cut short as JSON.
            // see: What management said is written from the newest and the previous results releases, and a quotation in any section appears word for word in a document it cites
            if (sentence.Citations.Count > 0 || sentence.CitesNight)
            {
                foreach (var quoted in Quotations(sentence.Text).Where(quoted => !QuotedByACitedDocument(quoted, sentence, sources)))
                {
                    findings.Add(new ClaimFinding(sentence.Text, quoted, QuotationNoCitedDocumentHolds));
                }

                // A quotation left open runs past the end of the sentence it sits in, where no reading of the sentence can
                // hold its words to what it cites, so the sentence is refused whole by the same rule.
                if (LeavesAQuotationOpen(sentence.Text))
                {
                    findings.Add(new ClaimFinding(sentence.Text, sentence.Text, QuotationNoCitedDocumentHolds));
                }
            }

            var scanned = fieldNames.Aggregate(sentence.Text, (text, name) => text.Replace(name, " ", StringComparison.OrdinalIgnoreCase));

            foreach (var figure in Figures(WithoutHeldPeriods(scanned, facts)))
            {
                var reason = figure.Kind switch
                {
                    FigureKind.Figure when !Matches(figure, facts) => UnmatchedFigure,
                    FigureKind.Figure when GrowthWrittenAsAMultiple(figure, sentence.Text, facts) => GrowthAsAMultiple,
                    FigureKind.Figure when owned is not null && !Matches(figure, owned) => FigureAnotherRegionOwns,
                    FigureKind.Figure when NamedForAnotherPeriod(figure, facts, named) => FigureNamedForAnotherPeriod,
                    FigureKind.Figure when heldToDocuments && !StatedByACitedDocument(figure, sentence, sources, stated) => FigureNoCitedDocumentHolds,
                    FigureKind.Window when !IsAWindow(figure, facts) => UnknownWindow,
                    FigureKind.Date when calendar => CalendarDate(figure, sentence, sources, night),
                    FigureKind.Date when !IsADate(figure, facts) => UnknownDate,
                    FigureKind.Unmatchable => UnmatchableFigure,
                    _ => null,
                };

                if (reason is not null)
                {
                    findings.Add(new ClaimFinding(
                        sentence.Text,
                        reason == FigureAnotherRegionOwns ? figure.Text + ", drawn in " + RegionDrawing(figure, facts) : figure.Text,
                        reason));
                }
            }
        }

        return new ClaimVerdict(findings, NoAdmissibleSource: false);
    }

    // A figure written as a number of times an earlier one, "1.50 times the year-earlier figure", that the facts file holds
    // only as a growth. A growth is the rise as a fraction of the earlier figure, so 1.50 is a rise of 150 per cent and the
    // later figure is two and a half times the earlier one: matched on its value alone the sentence passes and says the
    // wrong thing.
    // see: A growth is written as a rise in per cent and never as a number of times the earlier figure
    static bool GrowthWrittenAsAMultiple(ProseFigure figure, string sentence, IReadOnlyList<Fact> facts) =>
        !figure.Percent
        && (figure.Text.EndsWith('x') || Regex.IsMatch(sentence, @"(?<![\d.,])" + Regex.Escape(figure.Text) + @"\s+times\b"))
        && facts.Where(fact => Matches(figure, [fact])).ToArray() is { Length: > 0 } held
        && held.All(fact => fact.Name.Contains("growth", StringComparison.Ordinal));

    // The region drawing a figure a section may not write: the first fact it rounds to, in the facts file's order.
    static string RegionDrawing(ProseFigure figure, IReadOnlyList<Fact> facts) =>
        facts.Where(fact => Matches(figure, [fact])).Select(FactOwners.Of).OfType<string>().FirstOrDefault() ?? "another region";

    // ---- the two sections written last ----

    // The short version or the headline against the claims stored beside it, numbered as it was handed them, and the
    // facts file. Every sentence cites a claim and nothing else; every figure is one the facts file holds, one a claim the
    // sentence cites states at the precision the prose writes, and none the tiles show; a quotation is a cited claim's
    // words; and the headline is one sentence carrying no figure but a digit of the company's own name.
    // see: The short version and the headline are written last from the accepted claims alone, and code writes each where none is accepted
    static ClaimVerdict CheckWrittenLast(string section, string prose, IReadOnlyList<Fact> facts, string? parts)
    {
        if (IsJson(prose))
        {
            return new ClaimVerdict([new ClaimFinding(string.Empty, Excerpt(prose), UnusableAnswer)], NoAdmissibleSource: false);
        }

        if (AcceptedClaims.Read(parts) is not { Count: > 0 } claims)
        {
            return new ClaimVerdict([new ClaimFinding(string.Empty, "the stored claims", NoClaims)], NoAdmissibleSource: false);
        }

        var findings = new List<ClaimFinding>();
        var headline = string.Equals(section, HeadlineSection, StringComparison.Ordinal);
        var sentences = Sentences(prose);
        var company = facts.FirstOrDefault(fact => fact.Name == CompanyNameFact)?.Value;

        // The claims as a source list reads them, so a figure and a quotation are held to the cited claims by the rules a
        // cited document's are held by.
        IReadOnlyList<StoredDocument?> stated =
        [
            .. claims.Select((claim, at) => (StoredDocument?)new StoredDocument(
                "claim " + (at + 1).ToString(CultureInfo.InvariantCulture), string.Empty, claim.Text, null, default, claim.Text, Admissibility.Accepted)),
        ];

        if (headline && sentences.Count > 1)
        {
            findings.Add(new ClaimFinding(prose.Trim(), prose.Trim(), HeadlineSentences));
        }

        if (!headline)
        {
            string[] paragraphs = prose.Split(["\r\n\r\n", "\n\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (paragraphs.Length > ShortVersionParagraphs)
            {
                findings.Add(new ClaimFinding(string.Empty, Excerpt(paragraphs[ShortVersionParagraphs]), ShortVersionTooManyParagraphs));
            }

            foreach (var paragraph in paragraphs.Where(paragraph => Sentences(paragraph).Count > ShortVersionParagraphSentences))
            {
                findings.Add(new ClaimFinding(string.Empty, Excerpt(paragraph), ShortVersionLongParagraph));
            }
        }

        var read = new Dictionary<int, DocumentFigures>();

        foreach (var sentence in sentences)
        {
            var asClaims = sentence with { Citations = sentence.ClaimsCited, CitesNight = false };

            if (sentence.ClaimsCited.Count == 0)
            {
                findings.Add(new ClaimFinding(sentence.Text, sentence.Text, ClaimUncited));
            }

            if (sentence.Citations.Count > 0 || sentence.CitesNight)
            {
                findings.Add(new ClaimFinding(sentence.Text, string.Join(", ", sentence.Citations.Select(cited => "D" + cited.ToString(CultureInfo.InvariantCulture)).Concat(sentence.CitesNight ? ["N"] : [])), NotAClaim));
            }

            foreach (var cited in sentence.ClaimsCited.Where(cited => cited < 1 || cited > claims.Count))
            {
                findings.Add(new ClaimFinding(sentence.Text, "C" + cited.ToString(CultureInfo.InvariantCulture), ClaimOutOfRange));
            }

            if (sentence.Text.Contains(BannedWord, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new ClaimFinding(sentence.Text, sentence.Text, ClaimOfCandour));
            }

            if (sentence.Text.Contains(EmDash, StringComparison.Ordinal))
            {
                findings.Add(new ClaimFinding(sentence.Text, sentence.Text, EmDashed));
            }

            foreach (var quoted in Quotations(sentence.Text).Where(quoted => !QuotedByACitedDocument(quoted, asClaims, stated)))
            {
                findings.Add(new ClaimFinding(sentence.Text, quoted, QuotationNoCitedClaimHolds));
            }

            var scanned = company is { Length: > 0 } name ? sentence.Text.Replace(name, " ", StringComparison.Ordinal) : sentence.Text;

            foreach (var figure in Figures(scanned))
            {
                var reason = figure.Kind switch
                {
                    FigureKind.Figure when headline => HeadlineFigure,
                    FigureKind.Figure when !Matches(figure, facts) => UnmatchedFigure,
                    FigureKind.Figure when facts.Any(fact => FactOwners.IsTile(fact) && Matches(figure, [fact])) => FigureTheTilesShow,
                    FigureKind.Figure when !StatedByACitedDocument(figure, asClaims, stated, read) => FigureNoCitedClaimStates,
                    FigureKind.Window when !IsAWindow(figure, facts) => UnknownWindow,
                    FigureKind.Date when !IsADate(figure, facts) && CalendarDate(figure, asClaims, stated, null) is not null => DateNoCitedClaimCarries,
                    FigureKind.Unmatchable => UnmatchableFigure,
                    _ => null,
                };

                if (reason is not null)
                {
                    findings.Add(new ClaimFinding(sentence.Text, figure.Text, reason));
                }
            }
        }

        return new ClaimVerdict(findings, NoAdmissibleSource: false);
    }

    // The fact naming the company, whose digits a headline may carry.
    const string CompanyNameFact = "company name";

    // ---- the cause of a move ----

    // One sentence of the cause section against the moves the facts file dates.
    //
    // A sentence names a move by the session it ended on, which is how the section
    // is asked for and the only date the file held for a move before 6.6. A sentence
    // naming no move's session is about nothing a cause can be checked against, so
    // it is refused rather than passed on its citation alone. And every admitted
    // document it cites has to have been published inside every move it names,
    // because a sentence naming two moves says the document caused both.
    //
    // Only admitted documents are read here. A citation that resolves to nothing, or
    // to a refusal, is already a finding of the citation rule, and a second finding
    // for the same marker would state one fault twice.
    static IEnumerable<ClaimFinding> CauseFindings(
        ProseSentence sentence,
        IReadOnlyList<MoveWindow> moves,
        IReadOnlyList<StoredDocument?> sources)
    {
        var dates = Figures(sentence.Text).Where(figure => figure.Kind == FigureKind.Date).ToArray();

        var named = moves
            .Where(move => dates.Any(date => date.Date is { } full
                ? full == move.To
                : date.Month == move.To.Month && date.Day == move.To.Day))
            .ToArray();

        if (named.Length == 0)
        {
            yield return new ClaimFinding(sentence.Text, sentence.Text, CauseNamingNoMove);

            yield break;
        }

        foreach (var cited in sentence.Citations.Distinct())
        {
            if (cited < 1 || cited > sources.Count || sources[cited - 1] is not { Admitted: true } source)
            {
                continue;
            }

            foreach (var move in named.Where(move => source.PublishedOn is not { } published || !MoveWindows.Holds(move, published)))
            {
                var published = source.PublishedOn is { } on ? Iso(on) : "on no stated date";
                var ended = Iso(move.To);

                var span = move.From is { } from
                    ? "the move ending " + ended + " measured from " + Iso(from)
                    : "the move ending " + ended + ", whose start the facts file does not carry";

                yield return new ClaimFinding(
                    sentence.Text,
                    "D" + cited.ToString(CultureInfo.InvariantCulture) + " published " + published + ", outside " + span,
                    CauseOutsideItsMove);
            }
        }
    }

    // ---- a dated calendar item ----

    // One date of the calendar section, against the documents its sentence cites and
    // the night the facts file was computed for.
    //
    // The date has to be one an admitted document the sentence cites states, read by the
    // reader that reads the prose, so a date the model wrote from nowhere is refused
    // however plausible, and a date in the form the document writes it matches in the
    // form the sentence writes it. And a full date has to fall after the night, because
    // the section lists what is coming: the first draft a model wrote for it named the
    // day an article was published beside the days of the conferences it announced.
    // A month and a day with no year are held to the documents alone, since which year
    // they fall in is what they do not say.
    // see: A dated calendar item's date rests on a document the sentence cites and falls after the night the facts were computed for
    static string? CalendarDate(ProseFigure figure, ProseSentence sentence, IReadOnlyList<StoredDocument?> sources, DateOnly? night)
    {
        var carried = sentence.Citations
            .Distinct()
            .Where(cited => cited >= 1 && cited <= sources.Count)
            .Select(cited => sources[cited - 1])
            .OfType<StoredDocument>()
            .Where(source => source.Admitted && source.Body is { Length: > 0 })
            .Any(source => DatesIn(source.Body!).Any(date => figure.Date is { } full
                ? date.Date == full || date.Date is null && date.Month == full.Month && date.Day == full.Day
                : date.Month == figure.Month && date.Day == figure.Day));

        if (!carried)
        {
            return DateNoCitedDocumentCarries;
        }

        return figure.Date is { } stated && night is { } computed && stated <= computed ? DateNotAfterTheNight : null;
    }

    // Every date a document's text states, read by the prose's own date reader.
    static IEnumerable<ProseFigure> DatesIn(string body) =>
        Figures(body).Where(figure => figure.Kind == FigureKind.Date);

    // ---- a figure a cited document states ----

    // A document's figures as the prose's own reader reads them, with the scales its tables state they are written in.
    sealed record DocumentFigures(IReadOnlyList<ProseFigure> Figures, IReadOnlyList<decimal> Scales);

    // A statement of the unit a document's tables are written in: "(in millions, except per share amounts)", "(Millions
    // of Dollars)" or "in thousands".
    static readonly Regex StatedScale = new(
        @"\bin\s+(?<unit>thousands|millions|billions)\b|\b(?<unit>thousands|millions|billions)\s+of\s+(?:U\.?S\.?\s+)?dollars\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture);

    public static IReadOnlyList<decimal> ScalesStated(string body) =>
    [
        .. StatedScale.Matches(body)
            .Select(match => ScaleOf(string.Empty, match.Groups["unit"].Value.TrimEnd('s', 'S')))
            .Distinct(),
    ];

    // Whether a figure is one an admitted document the sentence cites states: a figure of its text at the precision the
    // prose writes, read at its own unit or, written bare, at a scale the document states its tables in, a percentage
    // only against a percentage. The facts file is not read here, since a figure in such a sentence is held to it apart.
    static bool StatedByACitedDocument(ProseFigure figure, ProseSentence sentence, IReadOnlyList<StoredDocument?> sources, Dictionary<int, DocumentFigures> stated)
    {
        var target = figure.Magnitude * figure.Scale;
        var tolerance = 0.5m * Unit(figure.Decimals) * figure.Scale;

        foreach (var cited in sentence.Citations.Distinct())
        {
            if (cited < 1 || cited > sources.Count || sources[cited - 1] is not { Admitted: true, Body: { Length: > 0 } body })
            {
                continue;
            }

            if (!stated.TryGetValue(cited, out var read))
            {
                stated[cited] = read = new DocumentFigures([.. Figures(body).Where(one => one.Kind == FigureKind.Figure)], ScalesStated(body));
            }

            foreach (var one in read.Figures.Where(one => one.Percent == figure.Percent))
            {
                var readings = one.Scale == 1m && !one.Percent
                    ? read.Scales.Select(scale => one.Magnitude * scale).Prepend(one.Magnitude)
                    : [one.Magnitude * one.Scale];

                if (readings.Any(value => Math.Abs(value - target) <= tolerance))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // ---- a quotation a cited document holds ----

    // A span set in straight or curly double quotation marks and holding a letter, with the punctuation a sentence closes a
    // quotation on taken off its end.
    static readonly Regex Quoted = new("\"(?<words>[^\"]+)\"|“(?<words>[^”]+)”", RegexOptions.Compiled | RegexOptions.ExplicitCapture);

    public static IReadOnlyList<string> Quotations(string sentence) =>
    [
        .. Quoted.Matches(sentence)
            .Select(match => match.Groups["words"].Value.Trim().TrimEnd('.', ',', ';', ':').Trim())
            .Where(words => words.Any(char.IsLetter)),
    ];

    // Whether an admitted document the sentence cites holds a quotation word for word: its words in its order, read
    // without regard to case, to curly or straight quotation marks and apostrophes, or to how its spaces fall.
    public static bool QuotedByACitedDocument(string quoted, ProseSentence sentence, IReadOnlyList<StoredDocument?> sources)
    {
        var wanted = Plain(quoted);

        return wanted.Length > 0 && sentence.Citations
            .Distinct()
            .Where(cited => cited >= 1 && cited <= sources.Count)
            .Select(cited => sources[cited - 1])
            .OfType<StoredDocument>()
            .Where(source => source.Admitted && source.Body is { Length: > 0 })
            .Any(source => Plain(source.Body!).Contains(wanted, StringComparison.OrdinalIgnoreCase));
    }

    // Whether a sentence opens a quotation it does not close, or closes one it did not open: an odd count of straight
    // double marks, or curly ones that do not pair.
    public static bool LeavesAQuotationOpen(string sentence) =>
        sentence.Count(character => character == '"') % 2 == 1
        || sentence.Count(character => character == '“') != sentence.Count(character => character == '”');

    // Text with its quotation marks and apostrophes made straight and every run of white space one space.
    static string Plain(string text) =>
        Regex.Replace(
            text.Replace('‘', '\'').Replace('’', '\'').Replace('“', '"').Replace('”', '"'),
            @"\s+",
            " ").Trim();

    // ---- an answer that is not prose ----

    static bool IsJson(string prose)
    {
        var trimmed = prose.Trim();

        if (trimmed.Length == 0 || (trimmed[0] != '{' && trimmed[0] != '['))
        {
            return false;
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(trimmed);

            return document.RootElement.ValueKind is System.Text.Json.JsonValueKind.Object or System.Text.Json.JsonValueKind.Array;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    static string Excerpt(string prose)
    {
        var trimmed = prose.Trim();

        return trimmed.Length <= 80 ? trimmed : trimmed[..80] + "...";
    }

    // ---- sentences and citations ----

    // A citation is a D and the document's position in the section's source list,
    // in square brackets. A position rather than an id, because a model copying a
    // thirty-two character id into prose is a model given the chance to get one
    // character wrong, and the list is stored beside the prose in the order the
    // prose cites it.
    static readonly Regex Citation = new(@"\[D(\d+)\]", RegexOptions.Compiled);

    // A claim the short version and the headline cite, by its number in the list they were handed.
    static readonly Regex ClaimCitation = new(@"\[C(\d+)\]", RegexOptions.Compiled);

    // Any mark, a document's, a claim's or the night's figures', which is what a sentence's end and a figure's reading
    // pass over.
    static readonly Regex Marker = new(@"\[(?:D\d+|C\d+|N)\]", RegexOptions.Compiled);

    // The marks taken out of a sentence handed on as a claim, which carries its own number instead.
    public static string Unmarked(string sentence) =>
        Regex.Replace(Marker.Replace(sentence, string.Empty), @"\s+([.!?,;:])", "$1").Trim();

    // Words a period ends without ending a sentence. The four captured articles
    // carry "vs." in a title and "Inc." in a company name, and a split after either
    // leaves a fragment with no citation, which the citation rule would refuse
    // for being a sentence it is not. "Bros." and "Cos." end the names of two index
    // members, and "Jr." and "Sr." a person's, and 6.11's production run found a cause
    // refused for a split after "Bros." and again after "Jr.". "a.m." and "p.m." time an
    // event a calendar item names, and a split after either left the start of one such item
    // standing as a sentence citing nothing.
    static readonly HashSet<string> Abbreviations = new(StringComparer.OrdinalIgnoreCase)
    {
        "vs", "Inc", "Corp", "Co", "Cos", "Bros", "Ltd", "Plc", "St", "Mr", "Mrs", "Ms", "Dr", "Jr", "Sr", "No", "approx", "est",
        "e.g", "i.e", "U.S", "U.K", "a.m", "p.m", "Jan", "Feb", "Mar", "Apr", "Jun", "Jul", "Aug", "Sep", "Sept",
        "Oct", "Nov", "Dec",
    };

    // Whether a sentence states a figure the tiles under the headline show, which the written-last sections never write,
    // read as the check on them reads it.
    public static bool StatesATileFigure(string text, IReadOnlyList<Fact> facts) =>
        Figures(text).Any(figure => figure.Kind == FigureKind.Figure && facts.Any(fact => FactOwners.IsTile(fact) && Matches(figure, [fact])));

    public static IReadOnlyList<ProseSentence> Sentences(string prose)
    {
        var sentences = new List<ProseSentence>();
        var start = 0;

        foreach (Match boundary in Regex.Matches(prose, @"[.!?](?:\s*\[(?:D\d+|C\d+|N)\])*(?=\s+|$)"))
        {
            var end = boundary.Index + boundary.Length;

            // A period after an abbreviation or a single initial does not end the
            // sentence it sits in.
            if (prose[boundary.Index] == '.' && EndsWithAbbreviation(prose[start..boundary.Index]))
            {
                continue;
            }

            Add(sentences, prose[start..end]);
            start = end;
        }

        Add(sentences, prose[start..]);

        return sentences;
    }

    static void Add(List<ProseSentence> sentences, string text)
    {
        var trimmed = text.Trim();

        if (trimmed.Length == 0)
        {
            return;
        }

        var citations = Citation.Matches(trimmed)
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToArray();

        var night = trimmed.Contains(NightMark, StringComparison.Ordinal);

        var claims = ClaimCitation.Matches(trimmed)
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToArray();

        // A run of markers standing alone after a terminator belongs to the
        // sentence it follows, which is where a writer who puts the citation after
        // the full stop means it to go.
        if (Marker.Replace(trimmed, string.Empty).Trim().Length == 0 && sentences.Count > 0)
        {
            var previous = sentences[^1];

            sentences[^1] = previous with
            {
                Text = previous.Text + " " + trimmed,
                Citations = [.. previous.Citations, .. citations],
                CitesNight = previous.CitesNight || night,
                Claims = [.. previous.ClaimsCited, .. claims],
            };

            return;
        }

        sentences.Add(new ProseSentence(trimmed, citations, night, claims));
    }

    static bool EndsWithAbbreviation(string before)
    {
        var word = Regex.Match(before, @"([A-Za-z][A-Za-z.]*)$");

        if (!word.Success)
        {
            return false;
        }

        var token = word.Groups[1].Value.TrimEnd('.');

        return Abbreviations.Contains(token) || (token.Length == 1 && char.IsUpper(token[0]));
    }

    // ---- figures ----

    // Proper names that carry digits and are not figures. Stated rather than
    // matched on a shape, because the shape of an index name is the shape of a
    // number and a rule keyed on capital letters before digits would exempt
    // "Q3 revenue of 94" along with it.
    //
    // A stored move's own name is not one of them, and that is a limit kept rather
    // than a gap: the facts file names a move "move 4", a draft calling it that is
    // refused for a 4 the file holds no figure for, and a rule exempting the name
    // would exempt "shares move 4%" with it. 6.11's production run met it once, on
    // KEYS's cause, and the retry named the move's session instead.
    public static readonly string[] NamesCarryingDigits = ["S&P 500"];

    // Phrases carrying a number word that name a period rather than state a
    // quantity. One, and it is here because both filed releases the fixture holds
    // report "the twelve months ended", which is the standard reporting period and
    // not a count anybody computed.
    public static readonly string[] PeriodsInWords = ["twelve months", "Twelve months"];

    static readonly Regex IsoDate = new(@"\b(\d{4})-(\d{2})-(\d{2})\b", RegexOptions.Compiled);

    static readonly Regex MonthDate = new(
        @"\b(January|February|March|April|May|June|July|August|September|October|November|December|Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec)\.?\s+(\d{1,2})(?:st|nd|rd|th)?(?:,\s*(\d{4}))?\b",

        // Case sensitive, because "may" is a verb far more often than it is a
        // month, and a sentence saying revenue may 5 per cent would otherwise read
        // as a date.
        RegexOptions.Compiled);

    // A quarter or half label, or a fiscal year. What these carry is which period
    // a sentence is about, and a wrong period is caught by the figure beside it
    // failing to match the period's value rather than by the label, save where the
    // file holds that figure for a longer period alone, which `PeriodName` reads.
    //
    // A time of day is a label too. Both filed releases announce their call at an
    // hour, and "2:00 p.m." read as two figures was the "00" the measurement found.
    static readonly Regex Label = new(
        @"\b(?:Q[1-4]|H[12]|FY\s?\d{2,4}|fiscal\s+\d{4}|\d{1,2}:\d{2}(?:\s?[ap]\.?m\.?)?)(?![A-Za-z0-9])",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // A number, with what the prose writes around it. Separators inside the digits
    // are read as separators, a unit word attached or following is a scale, and a
    // letter scale counts only where it is attached, because "5 m" is as likely to
    // be a sentence about a metre as about a million.
    //
    // A period is a unit of time as the other three are, from 6.6: the first key a
    // model wrote from a facts file called the relative strength index "14 periods",
    // the reader took the 14 for a figure, and an unrelated move of 13.89 per cent
    // rounded to it, which is the coincidence a whole number is weakest against,
    // passed for the wrong reason.
    //
    // A number is read only where it stands as one. Digits inside a name, the 17
    // of a phone or the 100 of a chip, are part of the name, so a number may not
    // start after a letter, a digit or a decimal point, and may not end before a
    // letter or a digit unless what follows is one of the suffixes read here.
    static readonly Regex Number = new(
        @"(?<![A-Za-z0-9.,])(?<currency>[$€£])?(?<digits>\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?)"
        + @"(?:(?<attached>tn|bn|t|k|m|b|x)(?![A-Za-z0-9])|\s?(?<percent>%|per\s?cent\b)|\s(?<word>trillion|billion|million|thousand)\b)?"
        + @"(?<window>-(?:day|session|week|period)s?\b|\s(?:day|session|week|period)s?\b)?"
        + @"(?<ordinal>st|nd|rd|th)?"
        + @"(?![A-Za-z0-9]|\.\d)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // A number written in words, which no rule can compare with a stored value.
    // From eleven up and the scale words on their own. One to ten and their
    // ordinals are ordinary language and are not read at all, which is a stated
    // limit rather than a gap nobody saw: "two segments" where there are three
    // passes this rule.
    static readonly Regex NumberWord = new(
        @"\b(?:eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundreds?|thousands?|millions?|billions?|trillions?|dozens?)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // A window written in words, "the twenty-day average" or "fourteen periods", is a count
    // before a unit of time as one in digits is, and is held to the facts file the same way.
    // From eleven up, as the words read below are, so "a five-day move" stays language.
    // see: A sentence names the night's stored figures by [N] and a document by its marker, and a figure in a sentence citing documents alone is one they state
    static readonly Regex WindowInWords = new(
        @"\b(?<words>(?:(?:one|two|three|four|five|six|seven|eight|nine)[ -])?"
        + @"(?:eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred)"
        + @"(?:[ -](?:one|two|three|four|five|six|seven|eight|nine))?)"
        + @"[ -](?:day|session|week|period)s?\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    static readonly string[] Units =
    [
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
        "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen",
    ];

    static readonly string[] Tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    // The number a window's words name: units and tens added, a hundred multiplying what came
    // before it, so "two hundred" is 200 and "twenty-one" is 21.
    public static decimal ValueInWords(string words)
    {
        var value = 0m;

        foreach (var word in words.ToLowerInvariant().Split(' ', '-'))
        {
            var unit = Array.IndexOf(Units, word);
            var ten = Array.IndexOf(Tens, word);

            value = word == "hundred" ? Math.Max(value, 1m) * 100m
                : unit >= 0 ? value + unit
                : ten >= 2 ? value + ten * 10
                : value;
        }

        return value;
    }

    public static IReadOnlyList<ProseFigure> Figures(string sentence)
    {
        var text = Marker.Replace(sentence, " ");

        foreach (var name in NamesCarryingDigits.Concat(PeriodsInWords))
        {
            text = text.Replace(name, new string(' ', name.Length), StringComparison.Ordinal);
        }

        var figures = new List<ProseFigure>();

        // Dates first, and each is blanked once read, so the digits inside a date
        // are never read again as a year, a day and a figure.
        text = Blank(text, IsoDate, match =>
        {
            figures.Add(new ProseFigure(
                match.Value, FigureKind.Date, 0m, 0, 1m, false,
                DateOnly.TryParseExact(match.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                    ? date
                    : null,
                null,
                null));
        });

        text = Blank(text, MonthDate, match =>
        {
            var month = MonthOf(match.Groups[1].Value);
            var day = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            var year = match.Groups[3].Success ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : 0;

            DateOnly? date = year > 0 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
                ? new DateOnly(year, month, day)
                : null;

            figures.Add(new ProseFigure(match.Value, FigureKind.Date, 0m, 0, 1m, false, date, month, day));
        });

        text = Blank(text, Label, match =>
            figures.Add(new ProseFigure(match.Value, FigureKind.Label, 0m, 0, 1m, false, null, null, null)));

        text = Blank(text, Number, match =>
        {
            var digits = match.Groups["digits"].Value.Replace(",", string.Empty, StringComparison.Ordinal);
            var magnitude = decimal.Parse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            var point = digits.IndexOf('.', StringComparison.Ordinal);
            var decimals = point < 0 ? 0 : digits.Length - point - 1;
            var percent = match.Groups["percent"].Success;
            var scale = ScaleOf(match.Groups["attached"].Value, match.Groups["word"].Value);

            // A window is a bare count before a unit of time. A percentage or a
            // scaled amount before one is a figure about that period, which is
            // what "10.86% week over week" is, and the live measurement found five
            // of those read as windows before this was written.
            var window = match.Groups["window"].Success
                && !percent
                && scale == 1m
                && !match.Groups["currency"].Success
                && !match.Groups["attached"].Success;

            var kind = window
                ? FigureKind.Window
                : IsAYear(match, magnitude, decimals, percent, scale)
                    ? FigureKind.Year
                    : match.Groups["ordinal"].Success && decimals == 0 && magnitude is >= 1m and <= 10m
                        ? FigureKind.Label
                        : FigureKind.Figure;

            figures.Add(new ProseFigure(match.Value.Trim(), kind, magnitude, decimals, scale, percent, null, null, null));
        });

        text = Blank(text, WindowInWords, match =>
            figures.Add(new ProseFigure(match.Value, FigureKind.Window, ValueInWords(match.Groups["words"].Value), 0, 1m, false, null, null, null)));

        Blank(text, NumberWord, match =>
            figures.Add(new ProseFigure(match.Value, FigureKind.Unmatchable, 0m, 0, 1m, false, null, null, null)));

        return figures;
    }

    // A four-digit whole number between 1900 and 2100 with nothing written around
    // it that makes it a quantity. A year on its own carries no claim about a
    // value, and the figure that would carry one, the revenue of that year, is
    // read and matched on its own.
    static bool IsAYear(Match match, decimal magnitude, int decimals, bool percent, decimal scale) =>
        decimals == 0
        && !percent
        && scale == 1m
        && !match.Groups["currency"].Success
        && !match.Groups["attached"].Success
        && !match.Groups["digits"].Value.Contains(',', StringComparison.Ordinal)
        && magnitude is >= 1900m and <= 2100m;

    static decimal ScaleOf(string attached, string word) =>
        (attached.ToLowerInvariant(), word.ToLowerInvariant()) switch
        {
            ("tn", _) or (_, "trillion") => 1_000_000_000_000m,
            ("bn", _) or ("b", _) or (_, "billion") => 1_000_000_000m,
            ("m", _) or (_, "million") => 1_000_000m,
            ("k", _) or (_, "thousand") => 1_000m,
            _ => 1m,
        };

    static readonly string[] MonthNames =
        ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

    static int MonthOf(string name) =>
        Array.IndexOf(MonthNames, name[..3].ToLowerInvariant()) + 1;

    static string Blank(string text, Regex pattern, Action<Match> read) =>
        pattern.Replace(text, match =>
        {
            read(match);

            return new string(' ', match.Length);
        });

    // ---- a period longer than a quarter ----

    // The periods a sentence names, by their length in months: a quarter by its word or its
    // label, a half by its label or as a first or second half, and three, six, nine or twelve
    // months by their count in words or in digits. A year named by no count of months, the
    // year to date and a half written alone are not read, the last being as often a share.
    static readonly Regex PeriodName = new(
        @"\b(?<quarter>quarter(?:ly|s)?|Q[1-4])\b"
        + @"|\b(?<half>(?:first|second)[-\s]half|H[12])\b"
        + @"|(?:\b(?<words>three|six|nine|twelve)|(?<![\d.,])(?<digits>3|6|9|12))[-\s]months?\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    static readonly Dictionary<string, int> MonthsInWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["three"] = 3,
        ["six"] = 6,
        ["nine"] = 9,
        ["twelve"] = 12,
    };

    static HashSet<int> PeriodsNamed(string sentence) =>
    [
        .. PeriodName.Matches(sentence).Select(name =>
            name.Groups["quarter"].Success ? SegmentPeriods.QuarterMonths
            : name.Groups["half"].Success ? 6
            : name.Groups["words"].Success ? MonthsInWords[name.Groups["words"].Value]
            : int.Parse(name.Groups["digits"].Value, CultureInfo.InvariantCulture)),
    ];

    // A figure every fact it matches is a segment figure for a period longer than a quarter,
    // in a sentence naming a period of any other length. A figure that also matches any other
    // fact passes, since the match is on existence rather than attribution.
    // see: A segment figure held for a period longer than a quarter is asked for by that period and refused where its sentence names a period of another length
    static bool NamedForAnotherPeriod(ProseFigure figure, IReadOnlyList<Fact> facts, HashSet<int> named)
    {
        if (named.Count == 0)
        {
            return false;
        }

        var held = new HashSet<int>();

        foreach (var fact in facts.Where(fact => Matches(figure, [fact])))
        {
            if (SegmentPeriods.LongerThanAQuarter(fact) is not { } period)
            {
                return false;
            }

            held.Add(period.Months);
        }

        return held.Count > 0 && !named.IsSubsetOf(held);
    }

    // The months of a period the file names, as "12 months", blanked as the periods in
    // words are, so the length of the period a figure is held for is not read as a figure.
    static string WithoutHeldPeriods(string sentence, IReadOnlyList<Fact> facts)
    {
        foreach (var months in facts.Select(SegmentPeriods.LongerThanAQuarter).OfType<(int Months, string Ended)>().Select(period => period.Months).Distinct())
        {
            sentence = Regex.Replace(
                sentence,
                @"(?<![\d.,])" + months.ToString(CultureInfo.InvariantCulture) + @"(?:-|\s)months?\b",
                match => new string(' ', match.Length));
        }

        return sentence;
    }

    // ---- matching ----

    // Whether a figure is a rounding of a value the facts file holds.
    //
    // The tolerance is half a unit at the precision the prose states, scaled by
    // the prose's own unit word, so "$109.4 billion" is a rounding of
    // 109417000000 and "$109 billion" is too, while "$110 billion" is not. A
    // percentage is also tried against a fraction, because the margins are
    // stored as fractions of one and written as percentages.
    //
    // It matches the magnitude and not the sign. The sign of a move is carried by
    // the words around it, "fell 3.2%", and a match on the signed value would
    // refuse every such sentence written from a stored negative. The cost is
    // stated: "rose 3.2%" written from a stored fall passes this rule.
    //
    // And it matches existence rather than attribution. A figure that happens to
    // equal an unrelated fact passes, and how often that happens over real prose
    // is measured in 6.4's record rather than assumed to be rare.
    public static bool Matches(ProseFigure figure, IReadOnlyList<Fact> facts)
    {
        var target = figure.Magnitude * figure.Scale;
        var tolerance = 0.5m * Unit(figure.Decimals) * figure.Scale;

        foreach (var value in NumericValues(facts))
        {
            if (Math.Abs(value - target) <= tolerance)
            {
                return true;
            }

            // Only a value stored as a fraction is also read as a percentage, and
            // what marks one is a fractional part below ten. Without that, a
            // strength of 2 matched "200%", which is one of the seven coincident
            // matches the measurement found in four captured articles.
            if (figure.Percent
                && value < 10m
                && value != decimal.Truncate(value)
                && Math.Abs(value * 100m - target) <= tolerance)
            {
                return true;
            }
        }

        return false;
    }

    // A window is a number the facts file carries in the name of a figure, the
    // 200 of `sma200`, or as a count it holds, the five sessions of the largest
    // move. "The 100-day average" names no figure the file holds and is refused.
    public static bool IsAWindow(ProseFigure figure, IReadOnlyList<Fact> facts) =>
        facts.Any(fact => Regex.Matches(fact.Name, @"\d+")
                .Any(digits => decimal.Parse(digits.Value, CultureInfo.InvariantCulture) == figure.Magnitude))
            || NumericValues(facts).Any(value => value == figure.Magnitude);

    // A full date has to be one the file holds. A month and day with no year have
    // to be the month and day of one it holds.
    public static bool IsADate(ProseFigure figure, IReadOnlyList<Fact> facts) =>
        DateValues(facts).Any(date => figure.Date is { } full
            ? date == full
            : date.Month == figure.Month && date.Day == figure.Day);

    static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static decimal Unit(int decimals)
    {
        var unit = 1m;

        for (var index = 0; index < decimals; index++)
        {
            unit /= 10m;
        }

        return unit;
    }

    static IEnumerable<decimal> NumericValues(IReadOnlyList<Fact> facts)
    {
        foreach (var fact in facts)
        {
            if (decimal.TryParse(
                    fact.Value,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var value))
            {
                yield return Math.Abs(value);
            }
        }
    }

    static IEnumerable<DateOnly> DateValues(IReadOnlyList<Fact> facts)
    {
        foreach (var fact in facts)
        {
            if (DateOnly.TryParseExact(fact.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                yield return date;
            }
        }
    }
}
