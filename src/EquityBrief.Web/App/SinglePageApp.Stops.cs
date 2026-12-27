using System.Globalization;
using System.Text;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

public sealed partial class SinglePageApp
{
    // What the two rows of an account are read with, said once over the tables.
    public const string StopsLede = "Each account trades two more ways on paper beside its own. The first sells at today's stop during the day. The second sells at the way its own earlier years rank best, a stop that follows the price up among them. A day that reaches both the stop and the take-profit counts as stopped, and a stock opening under its stop sells at that open. Its long test is a study of its own: the figure as an account sells today is that account walked again by it, so it can differ slightly from the long test's own record above.";

    // What the tables are, said once over every index's, each index's table under its own name. No control: nothing here is decided
    // before the run that reads it.
    // see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027
    static string StopsTables(IReadOnlyList<(string Code, string Name, IReadOnlyList<string> Families)> indices, IReadOnlyList<StopAccount> accounts, DateOnly night) =>
        indices.Count == 0
            ? string.Empty
            : $"<div class=\"tp-stops-of\"><h3 class=\"lm-h\">{Escaped(StopsSaid.Title)}</h3><p class=\"lm-small\">{Escaped(StopsLede)}</p>{string.Concat(indices.Select(index => StopsTable(index.Code, index.Name, index.Families, accounts, night)))}</div>";

    // One index's accounts, each with its two versions selling at a stop another way: what each does, its long test beside its
    // account's own figures with its counts, and its paper record.
    static string StopsTable(string code, string name, IReadOnlyList<string> families, IReadOnlyList<StopAccount> accounts, DateOnly night)
    {
        // A strategy's long test by the sums' run that worked it. The AI stock picker's row reads its own ended trades and is no test
        // of past years.
        PastResult? TestOf(string family) =>
            family != StopVariants.Picker && accounts.FirstOrDefault(one => one.Index == code && one.Account == family) is { } account && (account.Long is not null || account.Recent is not null)
                ? PastResult.Of(code, family, account.Run)
                : null;

        var html = new StringBuilder($"<h4 class=\"lm-h\">{Escaped(name)}</h4><div class=\"tbl-wrap\"><table class=\"lm-table tp-stops\" data-index=\"{Escaped(name)}\"><thead><tr><th>Setup</th><th>How it sells</th><th>Long test</th><th>Paper record</th></tr></thead><tbody>");

        foreach (var family in families.Append(StopVariants.Picker))
        {
            var account = accounts.FirstOrDefault(one => one.Index == code && one.Account == family) ?? new StopAccount(code, family, null, null, []);
            var setup = account.IsPicker ? "The AI stock picker" : MarkRenderer.FamilyName(family);

            foreach (var kind in StopVariants.Kinds)
            {
                var setting = StopsSaid.SettingOf(account, kind, accounts);

                html.Append($"<tr data-family=\"{Escaped(family)}\" data-version=\"{kind}\"><td data-h=\"Setup\">{Escaped(setup)}</td>");

                if (setting is null)
                {
                    html.Append($"<td data-h=\"How it sells\">{Escaped(OldResults.Waits() ? StopsSaid.NoneChosen + "." : StopsSaid.NotChosen)}</td><td data-h=\"Long test\">{OldResults.NoneYetSaid(TakeProfitDue.NotTested)}</td><td data-h=\"Paper record\">{TakeProfitDue.NotTrading}</td></tr>");

                    continue;
                }

                html.Append($"<td data-h=\"How it sells\">{Escaped(StopsSaid.Does(account, setting) + (kind == StopVariants.Chosen ? " " + StopsSaid.ChosenBy(account) : string.Empty))}</td>");
                html.Append($"<td data-h=\"Long test\"{TestOf(family)?.Attributes}>{StopsTested(account, setting, kind)}</td><td data-h=\"Paper record\">{Escaped(StopsSaid.Paper(account, kind, night))}</td></tr>");
            }
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    // A version's long test: each half against the account's own figure, its counts beneath, and for a book what its stop's close
    // is worth against the next open, drawn once on its first row.
    static string StopsTested(StopAccount account, StopSetting setting, string kind)
    {
        var marks = string.Concat(new[] { ("long", account.Long), ("recent", account.Recent) }.SelectMany(half =>
            new[] { StopSetting.AsToday, setting }.Select(one => half.Item2?.At(one)).OfType<StopLevel>().Select(level =>
                $"<span{StoredFigures.Mark(StoredFigures.Row(StoredFigures.StopDay, account.Index, account.Account, half.Item1, level.Place.ToString(CultureInfo.InvariantCulture)), ("edge", level.Edge))}></span>")));
        var both = kind == StopVariants.Stop ? StopsSaid.BothWays(account) : null;

        return $"{marks}{Escaped((account.IsPicker ? StopsSaid.PickersOwn + " " : string.Empty) + string.Join(" ", StopsSaid.Long(account, setting)))}"
            + $"<small class=\"tp-counts\">{Escaped(string.Join(" ", StopsSaid.Counts(account, setting)))}</small>"
            + (both is null ? string.Empty : $"<small class=\"tp-counts\">{Escaped(both)}</small>");
    }
}
