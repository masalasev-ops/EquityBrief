using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// Selling at the take-profit during the day beside selling after a close, in the sentences the standing entry, the Improvement
// loop and the monthly run's report all state, so the three read alike.
// see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
public static class TakeProfitSaid
{
    // A half's years, as every page names the long history's two halves.
    public const string Early = "2005 to 2018";

    public const string Late = "From 2019";

    // The long test's sentences: each half's lead during the day against its lead after a close over the same picks, the level that
    // tests best where it is another than the rule's own, and how many trades were left out and how many days held both.
    public static IReadOnlyList<string> Long(TakeProfitAccount account)
    {
        var book = BookSetups.IsBook(account.Account);
        var said = new List<string>();

        foreach (var (years, half) in new[] { (Early, account.Long), (Late, account.Recent) })
        {
            if (half.FirstOrDefault(level => level.Level == 0) is not { } own)
            {
                said.Add($"{years}: {OldResults.NoneYetOr("not tested yet")}.");

                continue;
            }

            said.Add(string.Create(CultureInfo.InvariantCulture, $"{years}, against {LeadWords.Stocks(account.Account)}: {LeadWords.Said(book, own.Day)} selling during the day, and {LeadWords.Beside(book, own.Close)} after a close, over {own.Counted:#,0} {(book ? "months" : "picks")}."));

            if (TakeProfitAccount.Best(half) is { Level: > 0, Multiple: { } multiple } best)
            {
                said.Add(string.Create(CultureInfo.InvariantCulture, $"{(years == Early ? $"Over {years}" : years)} a take-profit at {multiple:0.##} times the risk tests better during the day, {LeadWords.Said(book, best.Day)}, where the rule's own stands at {own.Multiple:0.##}."));
            }
        }

        return said;
    }

    // Each half's lead selling after a close, over the picks its lead during the day is read over, so the two stand like with like.
    public static IReadOnlyList<string> AfterAClose(TakeProfitAccount account)
    {
        var book = BookSetups.IsBook(account.Account);

        return
        [
            .. new[] { (Years: Early, Half: account.Long), (Years: Late, Half: account.Recent) }.Select(one =>
                one.Half.FirstOrDefault(level => level.Level == 0) is not { } own
                    ? $"{one.Years}: {OldResults.NoneYetOr("not tested yet")}."
                    : string.Create(CultureInfo.InvariantCulture, $"{one.Years}: {LeadWords.Said(book, own.Close)} {LeadWords.Than(account.Account)}, over {own.Counted:#,0} {(book ? "months" : "picks")}.")),
        ];
    }

    // What the long test counted beside its figures, one line a half it walked.
    public static IReadOnlyList<string> Counts(TakeProfitAccount account) =>
    [
        .. new[] { (Years: Early, Half: account.Long), (Years: Late, Half: account.Recent) }
            .Where(one => one.Half.Any(level => level.Level == 0))
            .Select(one =>
            {
                var own = one.Half.First(level => level.Level == 0);
                var left = own.LeftOut is { } refused ? string.Create(CultureInfo.InvariantCulture, $"; {refused:#,0} left out, since the accounts would refuse them") : string.Empty;
                var unread = own.Unread > 0 ? string.Create(CultureInfo.InvariantCulture, $"; {own.Unread:#,0} not walked again, in neither figure") : string.Empty;

                return string.Create(CultureInfo.InvariantCulture, $"{one.Years}: {own.InTheDay:#,0} sold during a day, {own.HeldBoth:#,0} met the stop and the take-profit on one day and count as stopped{left}{unread}.");
            }),
    ];

    // The paper record's sentence: the variant's against its account's over the nights from the day it was entered.
    public static string Paper(TakeProfitAccount account, DateOnly night)
    {
        if (account.Paper is not { } paper)
        {
            return TakeProfitDue.NotTrading;
        }

        var book = BookSetups.IsBook(account.Account);
        var day = PromotionRule.Record(book, paper.Day, paper.Starts, night);
        var close = PromotionRule.Record(book, paper.Close, paper.Starts, night);
        var since = "since " + paper.Starts.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        return day.Closed + close.Closed == 0
            ? $"Trading {since}; no trade has ended yet."
            : $"{Record(book, day)} selling during the day, against {Record(book, close)} after a close, {since}.";
    }

    public static string Record(bool book, PromotionRecord record) =>
        record.Figure is not { } made ? "none ended"
        : (book && record.Months == 0 ? Figure(book, made).Replace(" points a month", " points so far", StringComparison.Ordinal) : Figure(book, made))
            + string.Create(CultureInfo.InvariantCulture, $" over {record.Closed:#,0} ended");

    // A swing rule's figure per $1 risked and a book's in points a month, as the pages write the two.
    public static string Figure(bool book, double? figure) =>
        figure is not { } made ? "no figure"
        : book ? SignedFigure.Of(made, "0.00") + " points a month"
        : SignedFigure.Of(made, SignedFigure.Cents);

    // What the report of the monthly run that decides it opens with: the entry's title, then each account's sentences.
    public static IReadOnlyList<string> Report(IReadOnlyList<TakeProfitAccount> accounts, DateOnly night) =>
    [
        TakeProfitDue.Title + ".",
        "Press your choice on the case for promotion, under the Improvement loop.",
        .. accounts.SelectMany(account => new[]
        {
            $"  {OwnStepCandidate.NameOf(account.Index)}, {(account.IsPicker ? "the AI stock picker" : SetupNames.ShortOf(account.Account))}:",
            "    Long test. " + (account.IsPicker ? TakeProfitDue.NoLongTest : string.Join(" ", Long(account))),
            "    On paper. " + Paper(account, night),
        }),
        string.Empty,
    ];
}
