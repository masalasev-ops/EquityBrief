using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using static System.FormattableString;

namespace EquityBrief.Web.App;

// What a new test made on past prices, drawn beneath it where it waits for the operator's yes: its account beside its rule's and the
// fund's over the same days, each judged by the middle of its runs with the lowest and the highest beside it, and how many of the runs
// it ended ahead in.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public sealed partial class SinglePageApp
{
    // What an idea with no past result says under its name; nothing of one that has one, and nothing of the AI stock picker's, which
    // can have none.
    static string RunningUnworked(WaitingIdea idea) =>
        idea.Past.Count > 0 || idea.Strategy == EverythingRunning.Picker ? string.Empty
            : idea.NeverRuns is null ? "<small data-past=\"owed\">No past result yet</small>"
            : "<small data-past=\"never\">Can't run as a test yet</small>";

    static string RunningPast(WaitingIdea idea, int columns)
    {
        if (idea.Past.Count == 0)
        {
            return string.Empty;
        }

        var html = new StringBuilder(Invariant($"<tr class=\"er-past\" {RepeatedRows.PastOfMark}=\"{Escaped(idea.Key)}\" data-past-in=\"{Escaped(idea.Strategy)} {Escaped(idea.Index)}\"><td colspan=\"{columns}\">"));

        foreach (var half in idea.Past)
        {
            html.Append(Invariant($"<div class=\"er-half\" data-past-half=\"{half.Half}\" data-past-test=\"{half.Test.Middle:0.00}\" data-past-rule=\"{half.Rule.Middle:0.00}\" data-past-fund=\"{half.FundEnd:0.00}\" data-past-ahead=\"{half.Ahead}\">"));
            html.Append(FormattableString.Invariant($"<b class=\"er-years\">{half.From:yyyy} to {half.To:yyyy}</b>"));
            html.Append(Made("This test", MarkRenderer.Whole(half.Test.Middle), RangeOf(half.Test, half.TestTrades)));
            html.Append(Made("The rule", MarkRenderer.Whole(half.Rule.Middle), RangeOf(half.Rule, half.RuleTrades)));
            html.Append(Made("The fund", MarkRenderer.Whole(half.FundEnd), string.Empty));
            html.Append(Made("Ahead of the rule in", Invariant($"{half.Ahead:#,0} of {half.Test.Count:#,0} runs"), string.Empty)).Append("</div>");
        }

        return html.Append("</td></tr>").ToString();

        static string Made(string label, string figure, string beneath) =>
            Invariant($"<span class=\"er-made\"><i>{label}</i><b>{figure}</b>{(beneath.Length == 0 ? string.Empty : "<small>" + beneath + "</small>")}</span>");

        static string RangeOf(SharedRuns runs, int trades) => Invariant($"{MarkRenderer.Whole(runs.Low)} to {MarkRenderer.Whole(runs.High)}, {MarkRenderer.Many(trades, "trade", "trades")}");
    }

    // How many of what waits could not start even on a yes, and why: those whose result is not worked beside their rule as it runs now,
    // those asking what no test does, and what of the AI stock picker's can have no past result at all.
    static string RunningNotYet(IReadOnlyList<WaitingIdea> ideas)
    {
        var owed = ideas.Count(idea => idea.Strategy != EverythingRunning.Picker && idea.NeverRuns is null && idea.Past.Count == 0);
        var never = ideas.Count(idea => idea.NeverRuns is not null);
        var pickers = ideas.Count(idea => idea.Strategy == EverythingRunning.Picker);

        return Said("owed", owed, "has no result on past prices beside its rule as it runs now, so it can't start, even with your yes", "have no result on past prices beside their rule as it runs now, so they can't start, even with your yes")
            + Said("never", never, "asks for something a test can't do yet, so it can't start", "ask for something a test can't do yet, so they can't start")
            + (pickers == 0 ? string.Empty : "<p class=\"er-note\" data-running-picker-past>The AI stock picker's ideas have no result on past prices. The model has read about those years, so a test on them would show nothing. Each can only be judged from the day it starts.</p>");

        static string Said(string which, int count, string one, string many) =>
            count == 0 ? string.Empty : Invariant($"<p class=\"er-note\" data-running-{which}=\"{count}\">{count:#,0} of these {(count == 1 ? one : many)}.</p>");
    }

    // How a past result is read, once above the tables that draw one.
    static string RunningPastRead(IReadOnlyList<WaitingIdea> ideas) =>
        ideas.Select(idea => idea.Past).FirstOrDefault(past => past.Count > 0) is not { } past ? string.Empty
            : Invariant($"<p class=\"er-note\" data-past-read>Under each test stands what $100,000 became on past prices. It is the middle of {past[0].Test.Count:#,0} runs, with the lowest and the highest beneath. In each run the orders of a day are bought in another order, since past prices can't say which came first, and the test and its rule buy in the same order. Trading costs are taken off and dividends are in. The rule's settings were chosen on these years, so a past result is no proof.</p>");
}
