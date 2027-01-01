using System.Globalization;
using Wording = EquityBrief.Core.Families.RuleWording.WaitingVariants;

namespace EquityBrief.Web.Marks;

// A background variant entered to wait for a slot: its name, the live rule it moves from, the session its live rule's orders
// are walked after, whether it has registered since, and its record over the orders that ended beside the live rule's.
public sealed record WaitingVariantRow(
    string Candidate,
    string Live,
    DateOnly WalkedFrom,
    bool Registered,
    int Ended,
    int UnderFloor,
    int Filled,
    double? Result,
    int LiveFilled,
    double? LiveResult)
{
    // What it moves from its live rule's settings, by each setting's name.
    public IReadOnlyDictionary<string, double> Moves { get; init; } = new Dictionary<string, double>(StringComparer.Ordinal);
}

public sealed partial class MarkRenderer
{
    public const string TestsWaitingHeading = "Tests waiting for your yes";

    public const string WaitingLead = "Each is followed every night on its rule's own orders: it buys where the rule bought, unless the stock opened further under its price than the test allows. None of them starts as a test until you say yes, and no test is stopped to make room for one.";

    // The tests entered to wait, each with its record so far; none where none was ever entered.
    // see: A background variant a full family has no room for is walked each night from its live rule's own orders and registers in the first slot that frees
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    public static string WaitingVariants(IReadOnlyList<WaitingVariantRow> rows)
    {
        if (rows.Count == 0)
        {
            return string.Empty;
        }

        var waiting = rows.Count(row => !row.Registered);

        return $"<section class=\"waiting-variants\" data-waiting=\"{waiting.ToString(CultureInfo.InvariantCulture)}\"><h3>{TestsWaitingHeading}</h3>"
            + $"<p>{WaitingLead}</p><ol>"
            + string.Concat(rows.Select(row =>
                $"<li data-candidate=\"{Escaped(row.Candidate)}\" data-registered=\"{(row.Registered ? "1" : "0")}\"><b>{Escaped(row.Candidate)}</b>"
                + $"<br>{Escaped(Wording.WalkedFrom(row.WalkedFrom))}{(row.Registered ? "; " + Wording.Registered : string.Empty)}"
                + $"<br>{Escaped(Wording.Line(row.Ended, row.UnderFloor, row.Filled, row.Result, row.LiveFilled, row.LiveResult))}</li>"))
            + $"</ol><p class=\"note\">{Wording.Unlike}</p></section>";
    }
}
