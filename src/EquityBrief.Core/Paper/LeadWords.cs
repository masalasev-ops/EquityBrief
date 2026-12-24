using System.Globalization;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;

namespace EquityBrief.Core.Paper;

// A lead, how much more or less a strategy's trades made than the stocks they are compared with, worded by one piece wherever a
// page or a report states one, so it is never read as what the trades made themselves.
public static class LeadWords
{
    public const string Level = "no more and no less";

    // The places a lead per $1 risked is drawn to beside another rule's, a tenth of a cent, and a book's in points.
    public const string TenthOfACent = "$0.000";

    public const string Points = "0.00";

    // The stocks a strategy's trades are compared with: a swing trade's and the AI stock picker's with the index's others, a
    // book's holdings with every stock of the index, and the sector heavyweights' with their sector's largest.
    public static string Stocks(string family) =>
        family == HeavyweightRule.Name ? "its own sector's largest stocks"
        : BookSetups.IsBook(family) ? "the index's stocks"
        : "the index's other stocks";

    public static string Than(string family) =>
        $"than {Stocks(family)} {(BookSetups.IsBook(family) ? "over the same days" : "bought the same way")}";

    // A lead's size with no sign, the word beside it saying which way it goes.
    public static string Size(double lead, string places) => Math.Abs(lead).ToString(places, CultureInfo.InvariantCulture);

    // Which way a lead goes, neither where it is drawn as nought.
    // see: A difference that rounds to nought is drawn with no sign and called neither less nor worse
    public static string Way(double lead, string places) =>
        !Size(lead, places).Any(digit => digit is >= '1' and <= '9') ? Level : lead > 0 ? "more" : "less";

    // A lead in its own words: "$0.24 more per $1 risked", or a book's "0.36 points a month less".
    public static string Said(bool book, double? lead) =>
        lead is not { } held ? NoFigure
        : book ? (Way(held, Points) == Level ? Level : $"{Size(held, Points)} points a month {Way(held, Points)}")
        : Way(held, SignedFigure.Cents) == Level ? Level + " per $1 risked"
        : $"{Size(held, SignedFigure.Cents)} {Way(held, SignedFigure.Cents)} per $1 risked";

    // The second lead of a sentence whose first has given the unit: "$0.24 more", or a book's "0.36 points less".
    public static string Beside(bool book, double? lead) =>
        lead is not { } held ? NoFigure
        : Way(held, book ? Points : SignedFigure.Cents) is var way && way == Level ? Level
        : Size(held, book ? Points : SignedFigure.Cents) + (book ? " points " : " ") + way;

    const string NoFigure = "no figure";
}
