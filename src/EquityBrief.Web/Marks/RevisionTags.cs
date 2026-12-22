using System.Globalization;

namespace EquityBrief.Web.Marks;

// The tag every pick on Home and Tonight carries under its setup's tag:
// the revision that placed it, "Revision x, running since <date>", or for a pick an earlier revision placed "Revision x, ran
// <date> to <date>", opening that revision on Paper trading. The revisions of each family on the index a page reads are
// handed in for the one request drawing it; a page drawn with none handed in draws no tag.
// see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
public static class RevisionTags
{
    static readonly AsyncLocal<(string Universe, IReadOnlyDictionary<string, IReadOnlyList<RevisionView>> Families, DateOnly? Night)?> Held = new();

    // The revisions every tag drawn in the current request reads, until the returned scope is disposed, and the night a page
    // drawing a rule's own line is of; none for a page drawing no such line or of no one night.
    public static IDisposable Use(string universe, IReadOnlyDictionary<string, IReadOnlyList<RevisionView>> families, DateOnly? night = null)
    {
        var before = Held.Value;

        Held.Value = (universe, families, night);

        return new Scope(() => Held.Value = before);
    }

    // The night a rule's own line names its revision as of: the page's, or the newest where none is handed in.
    // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
    static DateOnly Drawn => Held.Value?.Night ?? DateOnly.MaxValue;

    // Whether a day came after the night the page draws, none of its facts; never on a page of no one night.
    public static bool Later(DateOnly day) => day > Drawn;

    // The revision of a family running on the night the page draws, and its tag.
    public static RevisionView? Then(string family) => At(family, Drawn);

    public static string ForThen(string family) => For(family, Drawn);

    // The first session a family's rule ran, its first revision's, none where no revision of it is handed in. The day handed to a
    // card is its newest registration's, which registering a rule again moves, and its first registration's may be no session.
    public static DateOnly? FirstRan(string family) =>
        Held.Value is { } held && held.Families.TryGetValue(family, out var revisions) && revisions.Count > 0 ? revisions[0].From : null;

    // How a live rule's card says since when it runs: the tag of the revision running on the page's night; the day it first ran
    // where that night came before its first; or the day it was registered where no revision is handed in.
    public static string RunningThen(string family, DateOnly registered) =>
        Then(family) is { } revision ? revision.Tag
        : FirstRan(family) is { } first ? "First ran " + RevisionView.Day(first)
        : "Running since " + RevisionView.Day(registered);

    // The freeze beside that tag: only on a night inside the freeze, and only beside the revision still running, since one
    // replaced since was not frozen until the freeze's end.
    public static string FrozenThen(string family, DateOnly registered) =>
        Held.Value is { Night: { } night } && !EquityBrief.Core.Candidates.RuleFreezeDates.Holds(night)
        || Held.Value is { } held && held.Families.ContainsKey(family) && Then(family) is not { Running: true }
            ? string.Empty
            : RuleFreeze.Beside(registered);

    // Each family's revisions from its running rule's account.
    public static IReadOnlyDictionary<string, IReadOnlyList<RevisionView>> Of(IEnumerable<PaperAccountView> accounts) =>
        accounts.Where(account => account.Head && account.Revisions.Count > 0).GroupBy(account => account.Family, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Revisions, StringComparer.Ordinal);

    // The revision that placed a pick of a family listed on a night, none where none is handed in or none ran then.
    public static RevisionView? At(string family, DateOnly listed) =>
        Held.Value is { } held && held.Families.TryGetValue(family, out var revisions) ? revisions.LastOrDefault(revision => revision.From <= listed) : null;

    // The tag itself, a link to that revision on Paper trading; nothing where no revision is read. An order an earlier
    // revision placed and still waits on says so: "Placed by revision x, ran <date> to <date>".
    public static string For(string family, DateOnly listed, bool order = false)
    {
        if (Held.Value is not { } held || At(family, listed) is not { } revision)
        {
            return string.Empty;
        }

        var link = new PaperLink(held.Universe, Rule: family) { Pick = revision.Running ? null : PaperLink.RevisionPrefix + revision.Number.ToString(CultureInfo.InvariantCulture) };

        return "<a class=\"vtag\" data-revision=\"" + revision.Number.ToString(CultureInfo.InvariantCulture) + "\" data-family=\"" + System.Net.WebUtility.HtmlEncode(family) + "\" href=\"" + System.Net.WebUtility.HtmlEncode(link.Href) + "\">" + System.Net.WebUtility.HtmlEncode(order && !revision.Running ? PlacedBy(revision) : revision.Tag) + "</a>";
    }

    // From the operator's correction of 2026-11-24 a waiting order's card names its revision as one short chip, "Revision 7 ·
    // since 16 Nov" or "Revision 3 · ran 10 to 13 Nov", the full words its title; nothing where no revision is read.
    public static string Short(string family, DateOnly listed)
    {
        if (Held.Value is not { } held || At(family, listed) is not { } revision)
        {
            return string.Empty;
        }

        var link = new PaperLink(held.Universe, Rule: family) { Pick = revision.Running ? null : PaperLink.RevisionPrefix + revision.Number.ToString(CultureInfo.InvariantCulture) };
        var full = revision.Running ? revision.Tag : PlacedBy(revision);

        return "<a class=\"vtag wo-rev-chip\" data-revision=\"" + revision.Number.ToString(CultureInfo.InvariantCulture) + "\" data-family=\"" + System.Net.WebUtility.HtmlEncode(family) + "\" title=\"" + System.Net.WebUtility.HtmlEncode(full) + "\" href=\"" + System.Net.WebUtility.HtmlEncode(link.Href) + "\">" + System.Net.WebUtility.HtmlEncode(ShortWords(revision)) + "</a>";
    }

    // "Revision 7 · since 16 Nov", or for one no longer running "Revision 3 · ran 10 to 13 Nov", its month named once where both
    // days fall in one.
    public static string ShortWords(RevisionView revision)
    {
        static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

        if (revision.Running || revision.Until is not { } until)
        {
            return revision.Name + " · since " + Day(revision.From);
        }

        var from = revision.From.Month == until.Month && revision.From.Year == until.Year ? revision.From.Day.ToString(CultureInfo.InvariantCulture) : Day(revision.From);

        return revision.Name + " · ran " + from + " to " + Day(until);
    }

    // When the revision running on the page's night started, as a record's line says it: "Revision 7 started running on
    // 16 Nov 2026"; the day its rule first ran where that night came before its first; or the day it was registered where no
    // revision is handed in.
    public static string StartedRunning(string family, DateOnly registered) =>
        Then(family) is { } revision
            ? revision.Name + " started running on " + RevisionView.Day(revision.From)
            : "It started running on " + RevisionView.Day(FirstRan(family) ?? registered);

    // The account an order of a family listed on a night buys into: the running revision's, or for an order an earlier
    // revision placed that revision's own, apart from the running revision's; nothing where no revision is read.
    public static string BuysInto(string family, DateOnly listed) =>
        At(family, listed) is not { } revision ? string.Empty
        : revision.Running ? "Bought in " + revision.Name.ToLowerInvariant() + "'s account."
        : "Bought in " + revision.Name.ToLowerInvariant() + "'s own account, not the running revision's.";

    public static string PlacedBy(RevisionView revision) => "Placed by " + revision.Name.ToLowerInvariant() + ", ran " + RevisionView.Ran(revision.From, revision.Until!.Value);

    sealed class Scope(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
