using System.Globalization;
using System.Text;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// One row of a setup's failure list as the page draws it: its setup, the early years or the live nights, and the row.
public sealed record ResearchFailureView(string Family, string Population, FailureRow Row);

// One idea of the week as the page draws it: its setup, its rank, its line and sentence, what became of it, and where it
// was tested the notebook's verdict and why.
public sealed record ResearchIdeaView(string Family, int Rank, string Line, string Reason, string Outcome, string? Verdict, string? Why)
{
    // The run that tested it, where the notebook holds its row.
    public string? Ran { get; init; }
}

// The researcher's newest week: the day it ran, what it came to and its words, and its failure lists and ideas on the index.
public sealed record ResearchWeekView(string Day, string Outcome, string Detail, IReadOnlyList<ResearchFailureView> Failures, IReadOnlyList<ResearchIdeaView> Ideas, string Index = "")
{
    public string? Run { get; init; }
}

// This week's research on the Improvement loop page for the index it reads: when the researcher last ran and what it came
// to; each idea it gave, its sentence above its line, and whether it was tested with its verdict, held already or waiting a
// week; and on a card of its own each setup's failure list, where its losers gather over the early years and since the restart.
// see: The researcher reads each rule's failure list over the early years and the nights since the restart, and the later years as one word
public sealed partial class SinglePageApp
{
    public const string ResearchLede = "Each Sunday the local model reads where each setup's losers gather and the notebook, the later years only as passed or failed, and proposes up to three ideas a setup in the grammar. At most 10 are tested a week; the rest wait for the next. It also proposes one ranked group of stocks an index to hold and reshuffle, from where the losing holdings of the three setups that hold such groups gather, tested the same week beside the ten.";

    public string ResearchRegion(UniverseChoice chosen, ResearchWeekView? week)
    {
        if (week is null)
        {
            return Cards.Computed("This week's ideas", "<p class=\"empty\" data-research=\"none\" data-summary>The researcher has not run yet. It runs each Sunday morning.</p>", title: "What the researcher proposed", lede: Escaped(ResearchLede), region: "loop-research");
        }

        // An idea whose test is left out stays with no result beside it.
        // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
        var given = week.Ideas.Where(one => one.Outcome == "tested").ToArray();
        var became = given.Length > 0 && given.All(one => one.Verdict is null) && OldResults.WaitsByHand(chosen.Code) ? "with " + OldResults.NoneYet : "tested";
        var html = new StringBuilder(week.Outcome == "failed"
            ? $"<p data-summary data-research=\"failed\">The week of {Escaped(DayOf(week.Day))} failed: the model answered nothing on either asking, so the week is counted as failed.</p>"
            : MarkRenderer.CountsInWords(string.Create(CultureInfo.InvariantCulture, $"<p data-summary data-research=\"week\">The week of {Escaped(DayOf(week.Day))} on the {Escaped(chosen.Name)}: {week.Ideas.Count} idea(s), {given.Length} {became}, {week.Ideas.Count(one => one.Outcome == "waiting")} waiting, {week.Ideas.Count(one => one.Outcome == "held")} already in the notebook.</p>")));

        if (week.Ideas.Count == 0)
        {
            html.Append("<p class=\"empty\">No idea on this index this week.</p>");
        }
        else
        {
            html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table research-table\"><thead><tr><th>Strategy</th>" + Meanings.Short("What it proposes", "What it proposes to change, and why") + "<th>What became of it</th></tr></thead><tbody>");

            foreach (var idea in week.Ideas)
            {
                var said = idea.Outcome switch
                {
                    "tested" when idea.Verdict is { } verdict => $"<b>{Escaped(VerdictWords(verdict))}</b> {Escaped(EquityBrief.Web.Marks.ReaderText.Words(IdeaWords.Why(idea.Why ?? string.Empty)))}",
                    "tested" => OldResults.NoneByHandSaid("Tested; its result was not written.", chosen.Code),
                    "held" => "Already in the notebook, so not tested again.",
                    _ => "Waits for next week's tests.",
                };
                var tested = idea is { Outcome: "tested", Verdict: not null } ? PastResult.Of(chosen.Code, idea.Family, idea.Ran) : null;

                html.Append(CultureInfo.InvariantCulture, $"<tr data-research=\"{Escaped(idea.Outcome)}\"><td data-h=\"Strategy\">{FamilyTag(idea.Family)}</td><td data-h=\"The idea\">{MarkRenderer.LoopChips(IdeaWords.Chips(IdeaWords.OfLine(idea.Line)))}<p class=\"lm-small\" data-why-tried>Why the researcher tried it: {Marks.ReaderText.AsWritten(Escaped(idea.Reason))}</p>{IdeaWords.AsTested(LineCode(idea.Line))}</td><td data-h=\"What became of it\"{tested?.Attributes}>{said}</td></tr>");
            }

            html.Append("</tbody></table></div>");
        }

        return Cards.Computed("This week's ideas", html.ToString(), title: "What the researcher proposed", lede: Escaped(ResearchLede), region: "loop-research") + LosersGather(week);
    }

    // Where each strategy's losers gather, every strategy the researcher reads, over the early years and since the restart, each
    // with its closed picks and losers.
    string LosersGather(ResearchWeekView week)
    {
        var html = new StringBuilder("<p data-summary>For each strategy, the readings its losing trades share more often than its trades as a whole do. The researcher reads these before it proposes anything.</p>");

        // The books' lists after the setups', each strategy the loop reads named, one the week stored no list for saying so.
        // see: The researcher asks for one book idea an index a week from the books' failure lists, tested beside the ten rule ideas
        // see: A loop page stands under one status line, and a list of strategies says why one holds nothing
        var books = EquityBrief.Core.Paper.SetupNames.Short.Keys.Where(one => EquityBrief.Core.Ledger.BookSetups.IsBook(one) && (week.Failures.Any(row => row.Family == one) || LoopFamilies.Contains(one, StringComparer.Ordinal)));

        var families = EquityBrief.Core.Candidates.StoppedStrategies.Running(IdeaGrammar.Families).Concat(books).Distinct(StringComparer.Ordinal).ToArray();
        var gathered = families.Select(family => (Family: family, Early: Holds(family, "early"), Live: Holds(family, "live"))).ToArray();

        // The early years' lists are read off the rows a strategy's rule marked over past years, as the week's run found them; the
        // others are the trades made since the restart, which stand while the early ones are left out.
        // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
        var leftOut = OldResults.Now is not null && OldResults.From(week.Index, string.Empty, PastSetupsRead.To2018) is null;

        bool Holds(string family, string population) => week.Failures.Any(row => row.Family == family && row.Population == population);
        bool Stored(string family) => leftOut || Holds(family, "early") || Holds(family, "live") || !EquityBrief.Core.Ledger.BookSetups.IsBook(family);

        html.Append(leftOut ? $"<p class=\"lm-small\" data-none-yet>The lists over 2005 to 2018: {Escaped(OldResults.ByHandAlone)}</p>" : string.Empty);
        html.Append("<div class=\"lp-losers-all\" data-strategy-list>");
        html.Append(NoneGather([.. gathered.Where(one => Stored(one.Family))], leftOut));

        foreach (var family in families)
        {
            if (Stored(family) && !Holds(family, "early") && !Holds(family, "live"))
            {
                continue;
            }

            if (!week.Failures.Any(row => row.Family == family) && EquityBrief.Core.Ledger.BookSetups.IsBook(family))
            {
                const string None = "This week's run stored no reading of where its losers gather";

                html.Append($"<section class=\"lp-losers\" data-losers=\"{Escaped(family)}\" data-strategy=\"{Escaped(family)}\" data-empty=\"true\" data-empty-why=\"{None}\"><h4>{FamilyTag(family)}</h4><p class=\"lm-small\">{None}.</p></section>");

                continue;
            }

            html.Append($"<section class=\"lp-losers\" data-losers=\"{Escaped(family)}\" data-strategy=\"{Escaped(family)}\"><h4>{FamilyTag(family)}</h4><div class=\"lp-pair\">");

            foreach (var (population, words) in new[] { ("early", "Over 2005 to 2018"), ("live", "Since the rules restarted") })
            {
                var rows = week.Failures.Where(one => one.Family == family && one.Population == population).Select(one => one.Row).ToArray();

                html.Append($"<div{(population == "early" && rows.Length > 0 ? PastResult.Of(week.Index, family, week.Run).Attributes : string.Empty)}>");

                if (rows.Length == 0)
                {
                    html.Append(CultureInfo.InvariantCulture, $"<p class=\"lm-small\" data-failures=\"{population}\">{words}: {(population == "early" && leftOut ? OldResults.NoneYet : "none, as the list's first line says")}</p></div>");

                    continue;
                }

                html.Append(CultureInfo.InvariantCulture, $"<p class=\"lm-small\">{words}, of {rows[0].Picks:N0} closed picks, {rows[0].Losers:N0} losers:</p>");
                html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table failure-table\"><thead><tr><th>Reading</th><th>Band</th><th class=\"r\">Share of its losers</th><th class=\"r\">Share of its picks</th><th class=\"r\">Picks in the band</th></tr></thead><tbody>");

                foreach (var row in rows)
                {
                    html.Append(CultureInfo.InvariantCulture, $"<tr data-failures=\"{population}\"{StoredFigures.Mark(StoredFigures.Row(StoredFigures.Failure, week.Index, family, population, row.Reading + (row.Highest ? ".1" : ".0")), ("picks", row.Picks), ("losers", row.Losers), ("in_band", row.InBand), ("losers_in_band", row.LosersInBand))}><td data-h=\"Reading\">{Escaped(ReadingNames.Of(row.Reading))}</td><td data-h=\"Band\">{Escaped(row.Band)}</td><td data-h=\"Share of its losers\" class=\"r num\">{row.LosersShare:0%}</td><td data-h=\"Share of its picks\" class=\"r num\">{row.PicksShare:0%}</td><td data-h=\"Picks in the band\" class=\"r num\">{row.InBand:N0}</td></tr>");
                }

                html.Append("</tbody></table></div></div>");
            }

            html.Append("</div></section>");
        }

        html.Append("</div>").Append(MarkRenderer.StrategyListEnd);

        return Cards.Computed("Where each strategy's losers gather", html.ToString(), title: "The readings its losing trades share", region: "loop-losers");
    }

    // The strategies and the years in which no reading holds enough closed picks where the losers gather, said once over the list; a
    // strategy with none in either has no part of its own and stands in this line alone. With the early years left out it reads the
    // trades since the restart alone.
    // see: A repeated explanation is said once and a grouped row opens to every row it holds
    static string NoneGather(IReadOnlyList<(string Family, bool Early, bool Live)> read, bool leftOut)
    {
        const string Why = "No reading holds enough of its closed picks in a band where its losers gather";

        static string Names(IReadOnlyList<string> named) => named.Count == 1 ? named[0] : string.Join(", ", named.SkipLast(1)) + " and " + named[^1];

        string? Of(string years, Func<(string Family, bool Early, bool Live), bool> held, bool own) =>
            read.Where(held).Select(one => own ? $"<span data-strategy=\"{Escaped(one.Family)}\" data-empty=\"true\" data-empty-why=\"{Why}\">{FamilyTag(one.Family)}</span>" : FamilyTag(one.Family)).ToArray() is { Length: > 0 } named
                ? Names(named) + " " + years
                : null;

        string[] parts =
        [
            .. (leftOut
                ? [Of("since the rules restarted", one => !one.Live, true)]
                : new[]
                {
                    Of("over 2005 to 2018 and since the rules restarted", one => !one.Early && !one.Live, true),
                    Of("over 2005 to 2018 alone", one => !one.Early && one.Live, false),
                    Of("since the rules restarted alone", one => one.Early && !one.Live, false),
                }).OfType<string>(),
        ];

        return parts.Length == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"<p class=\"lm-small\" data-none-gather>No reading holds {FailureList.LeastInBand} of its closed picks in a band where its losers gather: {string.Join("; ", parts)}.</p>");
    }

    static string DayOf(string day) =>
        DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on) ? on.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : day;
}
