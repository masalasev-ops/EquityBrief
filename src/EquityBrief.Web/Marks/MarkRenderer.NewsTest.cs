using System.Text;
using EquityBrief.Core.News;

namespace EquityBrief.Web.Marks;

// A story the operator marked as the wrong one for a stock, as Run lists it: when it was marked and what that changed.
public sealed record MarkedStoryRow(string Ticker, string Key, string Title, string? Link, DateTimeOffset At, string Changed);

// The newest reading of the marked stories, none where none is stored, and every story the operator marked and has not taken back.
public sealed record NewsTestView(NewsTestResult? Newest, IReadOnlyList<MarkedStoryRow> Marked);

// The test of the news lines under its row on Run: how many of the lines drawn were about another company or said what their story does
// not, before the one check of whose news a story is and now, beside the aim, and the stories the operator marked since.
// see: A change of the news question or its model goes live only after the marked stories are read again
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public sealed partial class MarkRenderer
{
    public const string NewsTestWhat = "The test of the news lines";

    public const string NewsTestNext = "When the question or the model changes";

    public const string NewsTestAim = "At most 1 in 20";

    public const string NewsTestMissedAim = "None that was caught before";

    // What its row says it found.
    public static string NewsTestFound(NewsTestResult? newest) =>
        newest is null ? "No reading of the marked stories is stored yet"
        : Formatted($"{newest.WrongNow:#,0} of {newest.ShownNow:#,0} lines wrong, {(newest.FewEnoughWrong ? "inside the aim" : "over the aim")}")
            + (newest.NewlyMissed == 0 ? string.Empty : "; " + Counted(newest.NewlyMissed, "piece of real bad news", "pieces of real bad news") + " missed that was caught before");

    public static string NewsTestCard(NewsTestView view)
    {
        var html = new StringBuilder("<h3 class=\"ws-h\">Is each news line about the right company, and does it say what happened?</h3>");

        html.Append(view.Newest is { } newest
            ? Formatted($"<p class=\"ws-p\">{newest.Random:#,0} stored stories picked at random were marked by hand first. The local model and the code then read them without seeing the marks.</p>") + NewsTestTable(newest)
            : "<p class=\"ws-p\">The marked stories have not been read yet.</p>");
        html.Append("<p class=\"pk-note\">It is run again whenever the question or the model changes, with every story you marked wrong added. Until it has run, the change can't go live.</p>");
        html.Append(Formatted($"<h3 class=\"ws-h\" data-marked-stories=\"{view.Marked.Count}\">Stories you marked wrong, {view.Marked.Count:#,0}</h3>"));

        if (view.Marked.Count == 0)
        {
            return html.Append("<p class=\"ws-p\">None. The \"Wrong story\" button stands beside each news line.</p>").ToString();
        }

        html.Append("<div class=\"tbl-wrap\"><table class=\"list-table ws-tbl ws-marked\"><thead><tr><th>Stock</th><th>Story</th><th>Marked</th><th>What it changed</th><th></th></tr></thead><tbody>");

        foreach (var row in view.Marked)
        {
            var title = row.Link is { } link
                ? Formatted($"<a class=\"news-title\" href=\"{Sent(link)}\" rel=\"noopener\" target=\"_blank\"{ReaderText.AsFiledMark}>{Sent(row.Title)}</a>")
                : ReaderText.AsWritten(Sent(row.Title));

            html.Append(Formatted($"<tr data-marked-story=\"{Escaped(row.Ticker)}|{Escaped(row.Key)}\"><td data-l=\"Stock\"><a class=\"name-link\" href=\"{App.SinglePageApp.NameRoute}{Uri.EscapeDataString(row.Ticker)}\">{Escaped(row.Ticker)}</a></td><td data-l=\"Story\">{title}</td>"));
            html.Append(Formatted($"<td data-l=\"Marked\">{Escaped(Short(DateWords.Day(row.At)))}, {Escaped(DateWords.Clock(row.At))}</td><td data-l=\"What it changed\">{Escaped(row.Changed)}</td><td>{WrongStory.TakeBack(row.Ticker, row.Key)}</td></tr>"));
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    static string NewsTestTable(NewsTestResult newest)
    {
        static string Row(string what, string before, string now, string aim, bool sum) =>
            Formatted($"<tr{(sum ? " class=\"ws-sum\"" : string.Empty)}><th scope=\"row\">{Escaped(what)}</th><td class=\"r num\" data-l=\"Before\">{Escaped(before)}</td><td class=\"r num\" data-l=\"Now\">{Escaped(now)}</td>{(aim.Length == 0 ? "<td></td>" : Formatted($"<td data-l=\"Aim\">{Escaped(aim)}</td>"))}</tr>");

        static string Plain(string what, int before, int now) => Row(what, Formatted($"{before:#,0}"), Formatted($"{now:#,0}"), string.Empty, sum: false);

        return "<div class=\"tbl-wrap\"><table class=\"list-table ws-tbl ws-test\"><thead><tr><th>What was counted</th><th class=\"r\">Before</th><th class=\"r\">Now</th><th>Aim</th></tr></thead><tbody>"
            + Plain("News lines shown", newest.ShownBefore, newest.ShownNow)
            + Plain("About the wrong company", newest.CompanyBefore, newest.CompanyNow)
            + Plain("Wrong label", newest.LabelBefore, newest.LabelNow)
            + Row("Wrong in all", OneInAbout(newest.WrongBefore, newest.ShownBefore), OneInAbout(newest.WrongNow, newest.ShownNow), NewsTestAim, sum: true)
            + Row("Real bad news missed", Formatted($"{newest.MissedBefore:#,0} of {newest.BadNews:#,0}"), Formatted($"{newest.MissedNow:#,0} of {newest.BadNews:#,0}"), NewsTestMissedAim, sum: true)
            + "</tbody></table></div>"
            + (newest.LeftOut == 0 ? string.Empty : Formatted($"<p class=\"ws-p\">{Counted(newest.LeftOut, "story of a company's own was", "stories of a company's own were")} left out that a line told of before.</p>"));
    }

    // "5, about 1 in 24".
    static string OneInAbout(int wrong, int shown) =>
        wrong == 0 ? "0" : Formatted($"{wrong:#,0}, {Core.Cards.ChanceWords.ShareOf(wrong, shown)}");
}
