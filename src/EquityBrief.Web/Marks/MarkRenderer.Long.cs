using System.Text;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using LeadWords = EquityBrief.Core.Paper.LeadWords;

namespace EquityBrief.Web.Marks;

// One rule's verdict over the long history, as the scorecard draws it: passed or not, its chance of luck, the years better of
// those counted and its units, or why it was not walked; the family's first test year on the index; its units and total edge
// after costs over the years its setting never saw, before 2019, and over those it was chosen on; and the checks it missed.
public sealed record PaperLongVerdict(
    string Family,
    string Standing,
    bool Passed,
    double? Adjusted,
    int? Better,
    int? Counted,
    int? Units,
    string? Why,
    int FirstTestYear,
    int NeverSeenUnits,
    double NeverSeenTotal,
    int ChosenUnits,
    double ChosenTotal,
    bool Book)
{
    public IReadOnlyList<string> Missed { get; init; } = [];

    // The run that walked it.
    public string? Run { get; init; }

    // The rule in words, as its test stores it.
    public string? Words { get; init; }

    // The first year of each part that holds a trade, or a month of a book, none for a part holding none; and the newest year read.
    public int? NeverSeenFrom { get; init; }

    public int? ChosenFrom { get; init; }

    public int? Through { get; init; }

    // Each part's lead over the stocks its test compares it with: for each dollar risked, a book's in points a month; none for a part
    // holding nothing.
    public double? NeverSeenLead => Lead(NeverSeenUnits, NeverSeenTotal, Book);

    public double? ChosenLead => Lead(ChosenUnits, ChosenTotal, Book);

    static double? Lead(int units, double total, bool book) => units == 0 ? null : book ? total / units * 100 : total / units;

    // Why it holds no trade before 2019, none where it holds one: its fund holdings begin later, its own test does, or its test
    // walked those years and found none.
    public string? NoneBefore
    {
        get
        {
            var standing = LongLedger.StandingFrom.Year;

            return NeverSeenUnits > 0 || Why is not null ? null
                : FirstTestYear < standing ? FormattableString.Invariant($"The long test walked no trade of it from {FirstTestYear} to {standing - 1}, so its long record reads its years from {standing} alone.")
                : Family == EquityBrief.Core.Families.HeavyweightRule.Name ? MarkRenderer.HeavyweightHoldingsLine
                : FormattableString.Invariant($"Its test over the long history begins in {FirstTestYear}, so its record holds nothing before {standing}.");
        }
    }

    // One rule's rows of the test over the long history as every page reads them, a rule's own page, its picks' cards, Home and
    // Tonight alike.
    // see: A card draws its rule's record through the one piece its rule's page reads
    public static PaperLongVerdict Of(string index, EquityBrief.Core.Paper.RuleTestRow rule, IEnumerable<EquityBrief.Core.Paper.RuleTestYearRow> years)
    {
        EquityBrief.Core.Paper.RuleTestYearRow[] own = [.. years.Where(year => year.Family == rule.Family && year.Rule == rule.Rule).OrderBy(year => year.Year)];
        EquityBrief.Core.Paper.RuleTestYearRow[] before = [.. own.Where(year => year.Year < LongLedger.StandingFrom.Year)];
        EquityBrief.Core.Paper.RuleTestYearRow[] since = [.. own.Where(year => year.Year >= LongLedger.StandingFrom.Year)];

        return new PaperLongVerdict(
            rule.Family,
            rule.Standing,
            rule.Passed,
            rule.Adjusted,
            rule.Better,
            rule.Counted,
            rule.Units,
            rule.Why,
            LongTest.FirstTestYear(rule.Family, index),
            before.Sum(year => year.Units),
            before.Sum(year => year.Total),
            since.Sum(year => year.Units),
            since.Sum(year => year.Total),
            rule.Unit == MarkRenderer.LoopPoints)
        {
            Missed = RuleVerdict.Missed(rule.Gate, rule.Stable, rule.Trimmed, rule.Counts),
            Run = rule.RunId,
            Words = rule.Words,
            NeverSeenFrom = before.FirstOrDefault(year => year.Units > 0)?.Year,
            ChosenFrom = since.FirstOrDefault(year => year.Units > 0)?.Year,
            Through = own.LastOrDefault()?.Year,
        };
    }

    // The row of a family's running rule, and never a variant's.
    public static PaperLongVerdict? RunningOf(IEnumerable<PaperLongVerdict> rows, string family) =>
        rows.FirstOrDefault(row => row.Family == family && row.Standing != PaperAccountView.Variant);
}

// From 23.7 the scorecard's part over the long history beneath the verdict across the three indices: the rule's own verdict
// from its family's first test year with the years its setting never saw drawn apart from those it was chosen on, and the
// rules summed across the three indices over the same history. Every figure is the long step's row.
// see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
public sealed partial class MarkRenderer
{
    public const string LongHeading = "Over the long history";

    public static string LongPart(PaperLongVerdict? own, LoopPooledRow? pooled)
    {
        var html = new StringBuilder();
        var book = own?.Book ?? false;

        html.Append(Formatted($"<div class=\"score-long\" data-long=\"{(own is null ? "none" : own.Why is not null ? "not walked" : own.Passed ? "passed" : "did not pass")}\"><h4>{LongHeading}</h4>"));

        if (own is null)
        {
            return html.Append("<p class=\"degraded\" data-long-line=\"none\">No monthly run has tested this rule over the long history yet.</p></div>").ToString();
        }

        if (own.Why is { } why)
        {
            html.Append(Formatted($"<p class=\"degraded\" data-long-line=\"why\">{Escaped(Capitalised(why))}.</p>"));
        }
        else
        {
            var word = own.Passed ? "passed" : "did not pass";

            html.Append(Formatted($"<p data-long-line=\"verdict\"><span class=\"pill\" data-long-verdict=\"{word}\">{word}</span> from {own.FirstTestYear}: {ChanceMark.Draw(own.Adjusted, LoopGate.Bar)} better in {own.Better ?? 0} of {Counted(own.Counted ?? 0, "year", "years")}, {(own.Units ?? 0).ToString("N0", Invariant)} {(book ? "months" : "trades")}.</p>"));
            html.Append(MissedLine(own));
            html.Append(LongYears("never seen", Formatted($"The years its setting never saw, {own.NeverSeenFrom ?? own.FirstTestYear} to {LongLedger.StandingFrom.Year - 1}"), own.Family, own.NeverSeenUnits, own.NeverSeenLead, book));
            html.Append(LongYears("chosen on", Formatted($"The years it was chosen on, {own.ChosenFrom ?? LongLedger.StandingFrom.Year} on"), own.Family, own.ChosenUnits, own.ChosenLead, book));
        }

        html.Append(Formatted($"<p data-long-pooled=\"{(pooled is null ? "none" : pooled.Passed ? "passed" : "did not pass")}\">{PooledHeading}: {PooledCell(pooled)}</p>"));

        return html.Append("</div>").ToString();
    }

    // What a rule better in enough of its years failed that check by: the check needs the latest full year better as well.
    const string LatestYearNotBetter = " (its latest full year has to be better too)";

    static bool InMostYears(PaperLongVerdict own) =>
        own.Counted is > 0 and var counted && own.Better is { } better && better * LoopScreens.StableIn >= counted * LoopScreens.StableOf;

    // Which of the test's four checks the rule missed over the long history, read from the stored row's own checks.
    static string MissedLine(PaperLongVerdict own) =>
        own.Passed || own.Missed.Count == 0
            ? string.Empty
            : $"<p data-long-missed=\"{own.Missed.Count.ToString(Invariant)}\">{(own.Missed.Count == 1 ? "The check it failed: " : "The checks it failed: ")}{Escaped(string.Join(", ", own.Missed.Select((check, at) => (at == 0 ? check : char.ToLowerInvariant(check[0]) + check[1..]) + (check == RuleVerdict.MostYears && InMostYears(own) ? LatestYearNotBetter : string.Empty))))}.</p>";

    // A rule's units over some years with how much more or less each made than the stocks its test compares it with, in the three
    // parts a page may mark apart: how many, the lead itself and what it is against. A swing rule's trades are per $1 risked, and a
    // book's months in points a month.
    // see: A card draws its rule's record through the one piece its rule's page reads
    static (string Counted, string Lead, string Against) UnitsParts(string family, int units, double? lead, bool book)
    {
        var counted = Formatted($"{units:N0} {(book ? (units == 1 ? "month" : "months") : (units == 1 ? "trade" : "trades"))}");

        if (units == 0 || lead is not { } led)
        {
            return (counted, string.Empty, string.Empty);
        }

        var places = book ? LeadWords.Points : LeadWords.TenthOfACent;
        var way = LeadWords.Way(led, places);

        return (
            $"{counted}, {(units == 1 ? "making" : "each making")} ",
            (way == LeadWords.Level ? way : LeadWords.Size(led, places) + (book ? " points " : " ") + way) + (book ? string.Empty : " per $1 risked"),
            $" {LeadWords.Than(family)}, after costs");
    }

    static string UnitsWithLead(string family, int units, double? lead, bool book)
    {
        var (counted, made, against) = UnitsParts(family, units, lead, book);

        return counted + made + against;
    }

    static string LongYears(string side, string said, string family, int units, double? lead, bool book) =>
        $"<p data-long-years=\"{side}\">{Escaped(said)}: {Escaped(UnitsWithLead(family, units, lead, book))}.</p>";
}
