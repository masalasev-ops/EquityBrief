using EquityBrief.Core.Providers;

namespace EquityBrief.Core.History;

// On the operator's ruling of 2026-11-28 on the 9:45 pm report, item 2: each of the S&P 500's drawn membership differences
// held to IVV's quarter-end holdings filed with the SEC as form N-PORT, the filing on each side of its session. A code is
// read as held where a holding of common stock is valued a share at its traded close on the quarter's last session, to the
// cent, since the fund values a holding at that close, the two sides of one difference read as one holding where both hold
// it; where the ledger's members alone hold a code, the table agrees with a filing where the fund does not hold it, or where
// the table holds the same instrument or another code of the same company that session, read through the store's renames.
// The index is brought to the operator only where more than 2 of the drawn disagree with every side read.
// see: The S&P 500's membership proof holds each drawn difference to IVV's N-PORT filings on each side of its session
public static class MembershipProof
{
    public const string Index = "GSPC";

    // IVV's series within the trust its filings sit under.
    public const string Series = "S000004310";

    // How far a holding's value a share may stand from a code's traded close and still be that code: one cent.
    public const decimal Cent = 0.01m;

    // The tenths of the table's members on a quarter's last session a filing must hold to the cent to be read as the index's
    // fund, so a series that is not IVV is refused rather than read.
    public const int FundTenths = 9;

    // How many of the drawn may disagree with every side before the index is brought to the operator.
    public const int Allowed = 2;

    // One drawn difference: the code, its session, and whether the table holds it where the ledger's members do not.
    public sealed record Draw(string Ticker, DateOnly Session, bool TableHolds);

    // One filing on a side of a session: the quarter's end it is as of, and the holding valued at the code's close, none where
    // none is.
    public sealed record Side(DateOnly Period, string? Holding);

    // A drawn difference held to the filing before its session and the one after, each none where the archive holds none
    // read, and the code the table holds the same instrument under that session, none where it holds none.
    public sealed record Held(Draw Draw, Side? Before, Side? After, string? SameAs)
    {
        public bool? AgreesBefore => Before is { } side ? Agrees(Draw, side.Holding, SameAs) : null;

        public bool? AgreesAfter => After is { } side ? Agrees(Draw, side.Holding, SameAs) : null;

        // Disagreeing with every side read, at least one read.
        public bool Disagrees => (Before is not null || After is not null) && AgreesBefore != true && AgreesAfter != true;
    }

    // The holding of common stock valued a share at the traded close to the cent, the first by name where two are; none where
    // none is or the close is not a price.
    public static string? Holding(IEnumerable<FiledHolding> equity, decimal tradedClose) => Holdings(equity, tradedClose).FirstOrDefault();

    // Every holding of common stock valued a share at the traded close to the cent, by name; none where the close is not a
    // price.
    public static IReadOnlyList<string> Holdings(IEnumerable<FiledHolding> equity, decimal tradedClose) =>
        tradedClose <= 0m
            ? []
            : [.. equity.Where(holding => holding.ValuePerShare is { } value && Math.Abs(value - tradedClose) <= Cent)
                .Select(holding => holding.Name)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];

    // The holding each side of one difference is read as: a name both sides hold at the code's close, the first by name, so a
    // price another company shares to the cent on one side is not read as the code; each side's own first where they share
    // none.
    public static (string? Before, string? After) Paired(IReadOnlyList<string> before, IReadOnlyList<string> after) =>
        before.Intersect(after, StringComparer.Ordinal).Order(StringComparer.Ordinal).FirstOrDefault() is { } both
            ? (both, both)
            : (before.FirstOrDefault(), after.FirstOrDefault());

    // The code the table holds a drawn code's company under on its session through the store's renames: another code linked
    // to it as one company that the table holds as a member then, the first by code; none where it holds none.
    public static string? RenamedAs(string ticker, IEnumerable<string> tableMembers, LongCompanies companies)
    {
        var members = tableMembers.ToHashSet(StringComparer.Ordinal);

        return companies.Linked(ticker).Where(members.Contains).Order(StringComparer.Ordinal).FirstOrDefault();
    }

    // Whether the table's side agrees with one filing.
    public static bool Agrees(Draw draw, string? holding, string? sameAs) =>
        draw.TableHolds ? holding is not null : holding is null || sameAs is not null;

    // Whether a filing is the index's fund: the share of the closes given that a holding is valued at to the cent.
    public static bool IsTheFund(IReadOnlyList<FiledHolding> equity, IReadOnlyList<decimal> memberCloses) =>
        memberCloses.Count > 0 && memberCloses.Count(close => Holding(equity, close) is not null) * 10 >= memberCloses.Count * FundTenths;

    // Whether the index goes to the operator: more than 2 of the drawn disagreeing with every side read.
    public static bool Brought(IReadOnlyList<Held> held) => held.Count(one => one.Disagrees) > Allowed;
}
