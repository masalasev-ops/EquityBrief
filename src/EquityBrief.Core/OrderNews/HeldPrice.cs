using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.OrderNews;

// How a stock has traded since the bad news a story tells of: how far its latest close stands from the last one before the news as a
// part of that close, a dividend paid in between counted, none where no close since is stored; whether it has traded a whole session
// since; whether it has held its price; and why the story stops buys for all of its days whatever the price does, where it does.
// see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own
public sealed record PriceSince(double? Move, bool Whole, bool Held, string? Keeps = null)
{
    [JsonIgnore]
    public bool Passes => Held && Keeps is null;
}

// Whether a stock has held its price since a story's news, and which news stops a buy for its ten trading days whatever the price
// does. A close or a typical move the store does not hold leaves the price not held.
// see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own
public static class HeldPriceRule
{
    // How many typical days' moves the latest close may stand under the last one before the news.
    public const double Within = 0.5;

    // Its own forecast cut or withdrawn, accounts filed late or to be corrected, an investigation, and a fall of three typical days'
    // moves or more on the news. A company being bought out has a reason of its own that no price lifts.
    public const string Forecast = "forecast";
    public const string Accounts = "accounts";
    public const string Investigation = "investigation";
    public const string LargeFall = "large-fall";

    public static IReadOnlyList<string> Kept { get; } = [Forecast, Accounts, Investigation, LargeFall];

    // The item of an 8-K that says accounts already filed can no longer be relied on.
    public const string NotReliedOn = "4.02";

    // How a stock has traded since an instant by the morning of a day. A dividend its closes do not carry yet is added to the latest.
    public static PriceSince Since(DateTimeOffset news, DateOnly day, Func<DateOnly, double?> close, Func<DateOnly, double?> typicalMove, Func<DateOnly, DateOnly, double> owed, string? keeps)
    {
        var before = ReleaseCalendar.Exchange.SessionBefore(OrderNewsDays.FirstToClose(news))!.Value;
        var latest = ReleaseCalendar.Exchange.SessionBefore(day)!.Value;
        var whole = latest >= OrderNewsDays.FirstWhole(news);

        if (latest <= before || close(before) is not { } from || from <= 0 || close(latest) is not { } closed)
        {
            return new PriceSince(null, whole, false, keeps);
        }

        var stands = closed + owed(before, latest);

        return new PriceSince(stands / from - 1, whole, whole && typicalMove(before) is { } typical && from - stands <= Within * typical, keeps);
    }

    // Why a bad story stops buys whatever the price does, none where it does not: by the kind both looks held, what the third look
    // stated of the company's own forecast, a filing's own items, an inquiry its title or its sentence names, and how its shares fell.
    // A forecast the third look stated as no cut is none, whatever the first called it.
    public static string? KeepsBy(string? kind, ThirdAnswer? third, IReadOnlyList<string> items, string title, string? sentence, double? fell) =>
        IsACut(kind, third) ? Forecast
        : kind == OrderNewsKinds.Accounts || items.Contains(NotReliedOn, StringComparer.Ordinal) ? Accounts
        : third?.Is(OrderNewsThird.What, OrderNewsThird.Inquiry) == true || NamesAnInquiry(title) || NamesAnInquiry(sentence) ? Investigation
        : fell is not null ? LargeFall
        : null;

    static bool IsACut(string? kind, ThirdAnswer? third) =>
        third?.Of(OrderNewsThird.Forecast) switch
        {
            OrderNewsThird.Lowered or OrderNewsThird.Withdrawn => true,
            null or OrderNewsThird.NotSaid => kind == OrderNewsKinds.Forecast,
            _ => false,
        };

    // How much a dividend owed adds, a share, over the sessions after one and up to another.
    public static double Owed(IEnumerable<(DateOnly ExDate, double Amount)> waits, DateOnly before, DateOnly latest) =>
        waits.Where(wait => wait.ExDate > before && wait.ExDate <= latest).Sum(wait => wait.Amount);

    // Whether words name an inquiry into somebody, or an authority putting questions to them.
    public static bool NamesAnInquiry(string? words) => words is not null && (Inquiries.IsMatch(words) || Questioned.IsMatch(words));

    static readonly Regex Inquiries = new(
        @"\b(?:investigat\w*|prob(?:e|es|ed|ing)|[ie]nquir(?:y|ies)|subpoena\w*|testif(?:y|ies|ied|ying)|testimony|scrutin\w*|look(?:s|ed|ing)? into|examin(?:es?|ed|ing|ation)|raid(?:s|ed)?|indict\w*|grand jury|wells notice)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    const string Authority =
        @"\b(?:lawmakers?|legislators?|senators?|congress\w*|regulators?|prosecutors?|police|officials?|authorit(?:y|ies)|watchdogs?|commission\w*|committees?|attorneys? general|department|agenc(?:y|ies))\b";

    static readonly Regex Questioned = new(
        Authority + @".{0,80}\bquestion\w*|\bquestion\w*.{0,80}" + Authority,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
