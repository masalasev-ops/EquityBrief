using System.Globalization;
using EquityBrief.Core.Ledger;

namespace EquityBrief.Core.Loop;

// A reading recipe: a new reading made from fields the store holds, one line of a closed set of operations a session at a
// time: a change over a number of sessions, a ratio of two terms, an average over a number of sessions, a rank within the
// index or the industry, a difference from its own history, the industry's rank among the index's industries by its
// members' mean, the lead of the S&P 500's members of the stock's industry over the stock, and the same season of the years
// before. A term is a field of the ledger's catalogue or one stored beside it, or an operation over terms, at most two
// operations deep, each span from a closed list. A recipe stands apart from the catalogue: it is computed into a table of
// its own as a reading on test, and a rule reads one only where its registration names it in what it also requires, worked
// on the night from the sessions before and the night's own readings.
// see: A reading recipe is a closed set of operations over stored fields and is kept apart from the pinned catalogue
// see: The industry's rank and its lead and the same season are three recipe operations read from the session and those before it
// see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
public abstract record RecipeTerm
{
    public abstract int Depth { get; }

    public abstract string Canonical { get; }

    // The fields the term reads, each once.
    public abstract IEnumerable<string> Fields { get; }

    // Whether the term ranks within the industry anywhere.
    public abstract bool ByIndustry { get; }
}

public sealed record RecipeField(string Column) : RecipeTerm
{
    public override int Depth => 0;

    public override string Canonical => Column;

    public override IEnumerable<string> Fields => [Column];

    public override bool ByIndustry => false;
}

public sealed record RecipeOperation(string Operation, RecipeTerm First, RecipeTerm? Second, int Span, string? Within) : RecipeTerm
{
    public override int Depth => 1 + Math.Max(First.Depth, Second?.Depth ?? 0);

    public override string Canonical => Operation switch
    {
        Recipes.Ratio => $"{Operation}({First.Canonical},{Second!.Canonical})",
        Recipes.Rank => $"{Operation}({First.Canonical},{Within})",
        Recipes.IndustryRank or Recipes.Lead => $"{Operation}({First.Canonical})",
        _ => string.Create(CultureInfo.InvariantCulture, $"{Operation}({First.Canonical},{Span})"),
    };

    public override IEnumerable<string> Fields => First.Fields.Concat(Second?.Fields ?? []).Distinct(StringComparer.Ordinal);

    public override bool ByIndustry => (Operation == Recipes.Rank && Within == Recipes.Industry) || Operation is Recipes.IndustryRank or Recipes.Lead || First.ByIndustry || (Second?.ByIndustry ?? false);
}

// What a recipe's line was read as: the term, or why it was refused, and each field it names that the store does not
// hold, which is listed for the operator and blocks nothing.
public sealed record RecipeRead(RecipeTerm? Term, string? Why, IReadOnlyList<string> Lacking);

// The members' readings a recipe is computed over, a session at a time: for each session of the calendar, whether each
// member stood in the index then, and its figure of each field the recipe reads, by the field's place in the catalogue;
// and its industry as it stood where one is held; and from 24.38 the S&P 500's own panel, which a stock's industry's lead is
// read from, itself where the index is the S&P 500. A panel cut after a session holds nothing later, which the check reads a
// recipe's figure again over.
public sealed class RecipePanel(
    IReadOnlyList<DateOnly> calendar,
    IReadOnlyDictionary<string, bool[]> members,
    IReadOnlyDictionary<int, IReadOnlyDictionary<string, double?[]>> fields,
    Func<string, int, string?>? industryOf = null,
    RecipePanel? large = null)
{
    public RecipePanel Large => large ?? this;

    // The S&P 500 panel's place of a session of this one, none where it holds none on that day.
    public int? LargeAt(int session)
    {
        if (large is null)
        {
            return session;
        }

        var (low, high) = (0, large.Calendar.Count);

        while (low < high)
        {
            var middle = (low + high) / 2;

            (low, high) = large.Calendar[middle] < calendar[session] ? (middle + 1, high) : (low, middle);
        }

        return low < large.Calendar.Count && large.Calendar[low] == calendar[session] ? low : null;
    }

    public IReadOnlyList<DateOnly> Calendar => calendar;

    public IEnumerable<string> Members => members.Keys;

    public bool HoldsIndustries => industryOf is not null;

    public string? IndustryOf(string ticker, int session) => industryOf?.Invoke(ticker, session);

    // A panel from each member's catalogue readings on each session, with those stored beside the catalogue after them where a
    // row holds them, none on a session it stood in no index.
    public static RecipePanel Of(IReadOnlyList<DateOnly> calendar, IReadOnlyDictionary<string, IReadOnlyList<double?[]?>> rows, Func<string, int, string?>? industryOf = null, RecipePanel? large = null) => new(
        calendar,
        rows.ToDictionary(pair => pair.Key, pair => Enumerable.Range(0, calendar.Count).Select(at => at < pair.Value.Count && pair.Value[at] is not null).ToArray(), StringComparer.Ordinal),
        Enumerable.Range(0, LedgerReadings.Count + Recipes.Stored.Count).ToDictionary(
            place => place,
            place => (IReadOnlyDictionary<string, double?[]>)rows.ToDictionary(pair => pair.Key, pair => Enumerable.Range(0, calendar.Count).Select(at => at < pair.Value.Count && pair.Value[at] is { } row && place < row.Length ? row[place] : null).ToArray(), StringComparer.Ordinal)),
        industryOf,
        large);

    // A member's reading of a field on a session, none where it was no member then or the field holds none.
    public double? Value(string ticker, int place, int session) =>
        MemberOn(ticker, session) && fields.TryGetValue(place, out var byMember) && byMember.TryGetValue(ticker, out var figures) && session < figures.Length
            ? figures[session]
            : null;

    public bool MemberOn(string ticker, int session) =>
        session >= 0 && session < calendar.Count && members.TryGetValue(ticker, out var on) && session < on.Length && on[session];

    // The same panel with every session after the one named removed.
    public RecipePanel Through(int session) => new(
        [.. calendar.Take(session + 1)],
        members.ToDictionary(pair => pair.Key, pair => pair.Value.Take(session + 1).ToArray(), StringComparer.Ordinal),
        fields.ToDictionary(pair => pair.Key, pair => (IReadOnlyDictionary<string, double?[]>)pair.Value.ToDictionary(one => one.Key, one => one.Value.Take(session + 1).ToArray(), StringComparer.Ordinal)),
        industryOf is null ? null : (ticker, at) => at <= session ? industryOf(ticker, at) : null,
        large?.Through(large.Calendar.Count(day => day <= calendar[session]) - 1));
}

public static class Recipes
{
    // A recipe named as a reading, by its number with no leading nought; none where the name is no recipe's.
    public const string Prefix = "recipe_";

    public static long? NumberOf(string reading) =>
        reading.StartsWith(Prefix, StringComparison.Ordinal) && reading.Length > Prefix.Length && reading[Prefix.Length] != '0'
        && long.TryParse(reading[Prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var recipe)
            ? recipe
            : null;

    public const string Change = "change";
    public const string Ratio = "ratio";
    public const string Average = "average";
    public const string Rank = "rank";
    public const string History = "history";

    // From 24.38: the industry's rank among the index's industries by its members' mean of a term, after Moskowitz and Grinblatt
    // (1999); the S&P 500's members of the stock's industry, the stock left out, less the stock, after Hou (2007); and a term
    // over the same season of the years before, after Heston and Sadka (2008).
    public const string IndustryRank = "industryrank";
    public const string Lead = "lead";
    public const string Season = "season";

    public const string Index = "index";
    public const string Industry = "industry";

    // The years before the same season is read over, and the sessions of a year and of the month that follows a day.
    public static IReadOnlyList<int> Years { get; } = [3, 5];

    public const int YearSessions = 252;

    public const int MonthSessions = 21;

    // The spans a change, an average or a difference from its own history may read, in sessions.
    public static IReadOnlyList<int> Spans { get; } = [5, 10, 21, 63, 126, 252];

    // The most operations a recipe nests.
    public const int MostDepth = 2;

    public static IReadOnlyList<string> Operations { get; } = [Change, Ratio, Average, Rank, History, IndustryRank, Lead, Season];

    // The readings stored beside the catalogue, which no rule's version pins: from 24.38 how much the stock's newest quarterly or
    // annual report's words moved since the same quarter's a year before.
    // see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
    public const string FilingTextChange = "filing_text_change";

    public static IReadOnlyList<string> Stored { get; } = [FilingTextChange];

    // The fields a recipe may read: the ledger's catalogue, which the readings of every member on every session hold, and the
    // readings stored beside it.
    public static IReadOnlyList<string> Fields { get; } = [.. LedgerReadings.All.Select(reading => reading.Column), .. Stored];

    // A field's place among the catalogue's and, after them, those stored beside it.
    public static int PlaceOf(string column) =>
        Stored.ToList().IndexOf(column) is var beside and >= 0 ? LedgerReadings.Count + beside : LedgerReadings.IndexOf(column);

    // What the store lacks for ranking within an industry: each member's industry as it stood on each session.
    public const string IndustryAsItStood = "each member's industry as it stood on each session";

    // A line read into a term: spaces and case set aside, every operation of the closed list with its operands and span,
    // at most two deep; a field the store does not hold refuses the line and is listed beside it.
    public static RecipeRead Parse(string text)
    {
        var reader = new Reader(text.ToLowerInvariant());
        var lacking = new List<string>();
        RecipeTerm? term;
        string? why = null;

        try
        {
            term = reader.Term(lacking);
            reader.End();
        }
        catch (FormatException refused)
        {
            return new RecipeRead(null, refused.Message, lacking.Distinct(StringComparer.Ordinal).ToArray());
        }

        if (lacking.Count > 0)
        {
            why = "it names a field the store does not hold: " + string.Join(", ", lacking.Distinct(StringComparer.Ordinal));
            term = null;
        }
        else if (term.Depth > MostDepth)
        {
            why = string.Create(CultureInfo.InvariantCulture, $"it nests {term.Depth} operations, and a recipe nests at most {MostDepth}");
            term = null;
        }
        else if (term is RecipeField)
        {
            why = "it is a field of the catalogue already, and a recipe makes a new reading from one";
            term = null;
        }

        return new RecipeRead(term, why, lacking.Distinct(StringComparer.Ordinal).ToArray());
    }

    // What the store lacks before the reports' words have been read.
    public const string ReportsWords = "how much each quarterly and annual report's words moved, read from the SEC";

    // What a recipe needs that the store lacks, beside the fields its line names: each member's industry as it stood where
    // it reads one and the store holds none, and the reports' words where it reads them and none has been read.
    public static IReadOnlyList<string> Needs(RecipeTerm term, bool holdsIndustries, bool holdsWords = true) =>
    [
        .. term.ByIndustry && !holdsIndustries ? [IndustryAsItStood] : Array.Empty<string>(),
        .. term.Fields.Contains(FilingTextChange, StringComparer.Ordinal) && !holdsWords ? [ReportsWords] : Array.Empty<string>(),
    ];

    // The sessions before its own a term's figure reads at most: a change and a difference from its own history their span, an
    // average its span less the session itself, the same season its years less the month after each, and every operation its
    // terms' own beside its own.
    public static int Lookback(RecipeTerm term) => term switch
    {
        RecipeOperation { Operation: Change or History } operation => operation.Span + Lookback(operation.First),
        RecipeOperation { Operation: Average } operation => operation.Span - 1 + Lookback(operation.First),
        RecipeOperation { Operation: Season } operation => (operation.Span * YearSessions) - MonthSessions + Lookback(operation.First),
        RecipeOperation operation => Math.Max(Lookback(operation.First), operation.Second is { } second ? Lookback(second) : 0),
        _ => 0,
    };

    // A member's figure of a term on a session, read from that session and those before it alone.
    public static double? Evaluate(RecipeTerm term, RecipePanel panel, string ticker, int session)
    {
        if (!panel.MemberOn(ticker, session))
        {
            return null;
        }

        switch (term)
        {
            case RecipeField field:
                return panel.Value(ticker, PlaceOf(field.Column), session);

            case RecipeOperation { Operation: IndustryRank } byIndustry:
                return IndustryRankOf(byIndustry.First, panel, ticker, session);

            case RecipeOperation { Operation: Lead } lead:
                return LeadOf(lead.First, panel, ticker, session);

            case RecipeOperation { Operation: Season } season:
                return SeasonOf(season.Span, session, at => Evaluate(season.First, panel, ticker, at));

            case RecipeOperation { Operation: Change } change:
                return session - change.Span >= 0 && Evaluate(change.First, panel, ticker, session) is { } now && Evaluate(change.First, panel, ticker, session - change.Span) is { } then
                    ? now - then
                    : null;

            case RecipeOperation { Operation: Ratio } ratio:
                return Evaluate(ratio.First, panel, ticker, session) is { } top && Evaluate(ratio.Second!, panel, ticker, session) is { } bottom && bottom != 0
                    ? top / bottom
                    : null;

            case RecipeOperation { Operation: Average } average:
                return Mean(average.First, panel, ticker, session - average.Span + 1, session);

            case RecipeOperation { Operation: History } history:
                return Evaluate(history.First, panel, ticker, session) is { } today && Mean(history.First, panel, ticker, session - history.Span, session - 1) is { } before
                    ? today - before
                    : null;

            case RecipeOperation { Operation: Rank } rank:
                return RankOf(rank, panel, ticker, session);

            default:
                return null;
        }
    }

    // The mean of a term over the sessions from one to another, none where any of them holds none.
    static double? Mean(RecipeTerm term, RecipePanel panel, string ticker, int from, int to)
    {
        if (from < 0)
        {
            return null;
        }

        var sum = 0.0;

        for (var at = from; at <= to; at++)
        {
            if (Evaluate(term, panel, ticker, at) is not { } value)
            {
                return null;
            }

            sum += value;
        }

        return sum / (to - from + 1);
    }

    // A member's place among the members holding the term on the session, within the index or its own industry as it
    // stood: the share of the others standing below it, a tie counting half, from 0 at the bottom to 1 at the top; none
    // where fewer than two hold it, or where it ranks within an industry the panel holds none of.
    static double? RankOf(RecipeOperation rank, RecipePanel panel, string ticker, int session)
    {
        if (Evaluate(rank.First, panel, ticker, session) is not { } own)
        {
            return null;
        }

        string? industry = null;

        if (rank.Within == Industry && (industry = panel.IndustryOf(ticker, session)) is null)
        {
            return null;
        }

        var below = 0.0;
        var others = 0;

        foreach (var peer in panel.Members)
        {
            if (string.Equals(peer, ticker, StringComparison.Ordinal) || (industry is not null && !string.Equals(panel.IndustryOf(peer, session), industry, StringComparison.Ordinal)))
            {
                continue;
            }

            if (Evaluate(rank.First, panel, peer, session) is not { } value)
            {
                continue;
            }

            others++;
            below += value < own ? 1 : value == own ? 0.5 : 0;
        }

        return others == 0 ? null : below / others;
    }

    // A member's industry's place among the industries holding the term on the session: each industry's mean over its members
    // holding it, and the share of the others' standing below its own, a tie counting half; none where it holds no industry,
    // where no member of its industry holds the term, or where its industry stands alone.
    static double? IndustryRankOf(RecipeTerm term, RecipePanel panel, string ticker, int session)
    {
        if (panel.IndustryOf(ticker, session) is not { } own)
        {
            return null;
        }

        var means = panel.Members
            .Where(peer => panel.MemberOn(peer, session))
            .Select(peer => (Industry: panel.IndustryOf(peer, session), Value: Evaluate(term, panel, peer, session)))
            .Where(one => one.Industry is not null && one.Value is not null)
            .GroupBy(one => one.Industry!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Average(one => one.Value!.Value), StringComparer.Ordinal);

        return PlaceAmong(own, means);
    }

    static double? PlaceAmong(string own, IReadOnlyDictionary<string, double> means) =>
        means.TryGetValue(own, out var mine) && means.Count > 1
            ? means.Where(pair => pair.Key != own).Sum(pair => pair.Value < mine ? 1 : pair.Value == mine ? 0.5 : 0) / (means.Count - 1)
            : null;

    // The mean of a term over the S&P 500's members of a member's industry on the session, the member left out, less its own;
    // none where the member holds no industry or none of it, or where no S&P 500 member of its industry does.
    static double? LeadOf(RecipeTerm term, RecipePanel panel, string ticker, int session)
    {
        if (panel.IndustryOf(ticker, session) is not { } industry || Evaluate(term, panel, ticker, session) is not { } own || panel.LargeAt(session) is not { } at)
        {
            return null;
        }

        var leaders = panel.Large.Members
            .Where(peer => peer != ticker && panel.Large.MemberOn(peer, at) && panel.Large.IndustryOf(peer, at) == industry)
            .Select(peer => Evaluate(term, panel.Large, peer, at))
            .OfType<double>()
            .ToArray();

        return leaders.Length == 0 ? null : leaders.Average() - own;
    }

    // A term over the month that followed this day in each of the years before, averaged; none where one of them holds none.
    static double? SeasonOf(int years, int session, Func<int, double?> figure)
    {
        var sum = 0.0;

        for (var year = 1; year <= years; year++)
        {
            var at = session - (year * YearSessions) + MonthSessions;

            if (at < 0 || figure(at) is not { } value)
            {
                return null;
            }

            sum += value;
        }

        return sum / years;
    }

    // Every member's figure of a term on every session of the panel at once, worked a node at a time as Evaluate works one
    // figure, so a rank reads each member's figure on the session once.
    public static IReadOnlyDictionary<string, double?[]> All(RecipeTerm term, RecipePanel panel)
    {
        var sessions = panel.Calendar.Count;
        string[] members = [.. panel.Members];

        double?[] Masked(string ticker, Func<int, double?> figure)
        {
            var figures = new double?[sessions];

            for (var at = 0; at < sessions; at++)
            {
                figures[at] = panel.MemberOn(ticker, at) ? figure(at) : null;
            }

            return figures;
        }

        static double? MeanOf(double?[] figures, int from, int to)
        {
            if (from < 0)
            {
                return null;
            }

            var sum = 0.0;

            for (var at = from; at <= to; at++)
            {
                if (figures[at] is not { } value)
                {
                    return null;
                }

                sum += value;
            }

            return sum / (to - from + 1);
        }

        if (term is RecipeField field)
        {
            var place = PlaceOf(field.Column);

            return members.ToDictionary(ticker => ticker, ticker => Masked(ticker, at => panel.Value(ticker, place, at)), StringComparer.Ordinal);
        }

        var operation = (RecipeOperation)term;
        var first = All(operation.First, panel);

        switch (operation.Operation)
        {
            case Change:
                return members.ToDictionary(ticker => ticker, ticker => Masked(ticker, at => at - operation.Span >= 0 && first[ticker][at] is { } now && first[ticker][at - operation.Span] is { } then ? now - then : null), StringComparer.Ordinal);

            case Ratio:
                var second = All(operation.Second!, panel);

                return members.ToDictionary(ticker => ticker, ticker => Masked(ticker, at => first[ticker][at] is { } top && second[ticker][at] is { } bottom && bottom != 0 ? top / bottom : null), StringComparer.Ordinal);

            case Average:
                return members.ToDictionary(ticker => ticker, ticker => Masked(ticker, at => MeanOf(first[ticker], at - operation.Span + 1, at)), StringComparer.Ordinal);

            case History:
                return members.ToDictionary(ticker => ticker, ticker => Masked(ticker, at => first[ticker][at] is { } today && MeanOf(first[ticker], at - operation.Span, at - 1) is { } before ? today - before : null), StringComparer.Ordinal);

            case Season:
                return members.ToDictionary(ticker => ticker, ticker => Masked(ticker, at => SeasonOf(operation.Span, at, place => first[ticker][place])), StringComparer.Ordinal);

            case IndustryRank:
                var placed = members.ToDictionary(ticker => ticker, _ => new double?[sessions], StringComparer.Ordinal);

                for (var at = 0; at < sessions; at++)
                {
                    var means = MeansOf(panel, first, members, at).ToDictionary(pair => pair.Key, pair => pair.Value.Sum / pair.Value.Count, StringComparer.Ordinal);

                    foreach (var ticker in members.Where(ticker => panel.MemberOn(ticker, at)))
                    {
                        placed[ticker][at] = panel.IndustryOf(ticker, at) is { } own ? PlaceAmong(own, means) : null;
                    }
                }

                return placed;

            case Lead:
                var large = ReferenceEquals(panel.Large, panel) ? first : All(operation.First, panel.Large);
                string[] leaders = [.. panel.Large.Members];
                var leads = members.ToDictionary(ticker => ticker, _ => new double?[sessions], StringComparer.Ordinal);

                for (var at = 0; at < sessions; at++)
                {
                    if (panel.LargeAt(at) is not { } there)
                    {
                        continue;
                    }

                    var sums = MeansOf(panel.Large, large, leaders, there);

                    foreach (var ticker in members.Where(ticker => panel.MemberOn(ticker, at)))
                    {
                        if (panel.IndustryOf(ticker, at) is not { } industry || first[ticker][at] is not { } own || !sums.TryGetValue(industry, out var held))
                        {
                            continue;
                        }

                        // The stock itself left out where it stands among the S&P 500's members of its industry.
                        var among = large.TryGetValue(ticker, out var its) && panel.Large.IndustryOf(ticker, there) == industry ? its[there] : null;
                        var (sum, count) = (held.Sum - (among ?? 0), held.Count - (among is null ? 0 : 1));

                        leads[ticker][at] = count == 0 ? null : (sum / count) - own;
                    }
                }

                return leads;

            default:
                var ranks = members.ToDictionary(ticker => ticker, _ => new double?[sessions], StringComparer.Ordinal);

                for (var at = 0; at < sessions; at++)
                {
                    var session = at;
                    var groups = members
                        .Where(ticker => panel.MemberOn(ticker, session) && first[ticker][session] is not null)
                        .GroupBy(ticker => operation.Within == Industry ? panel.IndustryOf(ticker, session) : Index, StringComparer.Ordinal);

                    foreach (var group in groups.Where(group => group.Key is not null))
                    {
                        string[] held = [.. group];

                        foreach (var ticker in held)
                        {
                            var own = first[ticker][session]!.Value;
                            var below = 0.0;

                            foreach (var peer in held)
                            {
                                if (!string.Equals(peer, ticker, StringComparison.Ordinal))
                                {
                                    var value = first[peer][session]!.Value;

                                    below += value < own ? 1 : value == own ? 0.5 : 0;
                                }
                            }

                            ranks[ticker][session] = held.Length < 2 ? null : below / (held.Length - 1);
                        }
                    }
                }

                return ranks;
        }
    }

    // Each industry's sum of a term over the members holding it on a session, and how many hold it.
    static Dictionary<string, (double Sum, int Count)> MeansOf(RecipePanel panel, IReadOnlyDictionary<string, double?[]> figures, IReadOnlyList<string> members, int session)
    {
        var sums = new Dictionary<string, (double Sum, int Count)>(StringComparer.Ordinal);

        foreach (var ticker in members)
        {
            if (figures[ticker][session] is { } value && panel.IndustryOf(ticker, session) is { } industry)
            {
                var held = sums.GetValueOrDefault(industry);

                sums[industry] = (held.Sum + value, held.Count + 1);
            }
        }

        return sums;
    }

    // Whether a figure reads nothing after its session: worked again over the panel with every later session removed, and
    // the same, a figure or none on both.
    public static bool ReadsNothingLater(Func<RecipePanel, string, int, double?> figure, RecipePanel panel, string ticker, int session) =>
        (figure(panel, ticker, session), figure(panel.Through(session), ticker, session)) switch
        {
            (null, null) => true,
            ({ } full, { } cut) => full.Equals(cut),
            _ => false,
        };

    sealed class Reader(string text)
    {
        int at;

        public RecipeTerm Term(List<string> lacking)
        {
            var name = Name();

            if (!Peek('('))
            {
                if (!Fields.Contains(name, StringComparer.Ordinal))
                {
                    lacking.Add(name);
                }

                return new RecipeField(name);
            }

            if (!Operations.Contains(name, StringComparer.Ordinal))
            {
                throw new FormatException($"'{name}' is no operation of the recipes' closed list: {string.Join(", ", Operations)}");
            }

            Expect('(');

            var first = Term(lacking);

            if (name is IndustryRank or Lead)
            {
                Expect(')');

                return new RecipeOperation(name, first, null, 0, null);
            }

            Expect(',');

            RecipeOperation operation;

            switch (name)
            {
                case Season:
                    var years = Number();

                    if (!Years.Contains(years))
                    {
                        throw new FormatException(string.Create(CultureInfo.InvariantCulture, $"the same season is read over {string.Join(" or ", Years)} years, not {years}"));
                    }

                    operation = new RecipeOperation(name, first, null, years, null);
                    break;

                case Ratio:
                    operation = new RecipeOperation(name, first, Term(lacking), 0, null);
                    break;

                case Rank:
                    var within = Name();

                    if (within is not (Index or Industry))
                    {
                        throw new FormatException($"a rank is read within the {Index} or the {Industry}, not '{within}'");
                    }

                    operation = new RecipeOperation(name, first, null, 0, within);
                    break;

                default:
                    var span = Number();

                    if (!Spans.Contains(span))
                    {
                        throw new FormatException(string.Create(CultureInfo.InvariantCulture, $"a span of {span} sessions is not one of the closed list: {string.Join(", ", Spans)}"));
                    }

                    operation = new RecipeOperation(name, first, null, span, null);
                    break;
            }

            Expect(')');

            return operation;
        }

        public void End()
        {
            Skip();

            if (at != text.Length)
            {
                throw new FormatException($"the line goes on past its recipe at '{text[at..]}'");
            }
        }

        string Name()
        {
            Skip();

            var start = at;

            while (at < text.Length && (char.IsAsciiLetterLower(text[at]) || char.IsAsciiDigit(text[at]) || text[at] == '_'))
            {
                at++;
            }

            if (at == start)
            {
                throw new FormatException(at < text.Length ? $"a field or an operation was expected at '{text[at..]}'" : "the line ends where a field or an operation was expected");
            }

            return text[start..at];
        }

        int Number()
        {
            Skip();

            var start = at;

            while (at < text.Length && char.IsAsciiDigit(text[at]))
            {
                at++;
            }

            return at > start && int.TryParse(text[start..at], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : throw new FormatException("a span of sessions was expected");
        }

        bool Peek(char wanted)
        {
            Skip();

            return at < text.Length && text[at] == wanted;
        }

        void Expect(char wanted)
        {
            if (!Peek(wanted))
            {
                throw new FormatException(at < text.Length ? $"'{wanted}' was expected at '{text[at..]}'" : $"'{wanted}' was expected where the line ends");
            }

            at++;
        }

        void Skip()
        {
            while (at < text.Length && char.IsWhiteSpace(text[at]))
            {
                at++;
            }
        }
    }
}
