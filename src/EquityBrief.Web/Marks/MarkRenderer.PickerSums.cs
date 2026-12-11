using System.Globalization;
using System.Text;
using EquityBrief.Core.Verdicts;

namespace EquityBrief.Web.Marks;

// One AI stock picker account's card off the newest finished sums run, beneath its statement: the measures a rule's page draws,
// worked on the account's closed trades since its first night, and its weeks of results until a Sharpe ratio and a worst fall
// stand; each figure as its row stores it and none worked here.
// see: The AI stock picker's accounts are summed as their page walks them, each pick against the same plan on every member and its sector
// see: Beta and the same-sector comparison stand beside the four checks and decide nothing
public sealed partial class MarkRenderer
{
    public const string PickerSumsFoot = "Shown beside the account's statement. They are not part of the picker's record.";

    public const string PickerNotWalked = "The verdict sums do not walk this account, so these measures are not worked out for it.";

    // The card's title: a version of the picker by its number, any other account by its own words.
    public static string PickerSumsTitle(string named) => named + ": where its result came from";

    // The card for the account the page has chosen, by its family in the sums, none where the sums do not walk it, its name and
    // its first night.
    public static string PickerSumsCard(VerdictSumsView? sums, string? family, string named, DateOnly first)
    {
        var html = new StringBuilder(FormattableString.Invariant($"<section class=\"card\" data-card=\"picker-sums\" data-region=\"picker-sums\" data-family=\"{Escaped(family ?? "none")}\" data-sums-run=\"{Escaped(sums?.RunId ?? "none")}\"><div class=\"card-h\"><div><div class=\"lbl\">Beside its statement</div><h2>{Escaped(PickerSumsTitle(named))}</h2></div></div><div class=\"card-b\">"));

        html.Append(CardSummary(FormattableString.Invariant($"The same measures each rule's page draws, worked on this account's closed trades since its first night, {RevisionView.Day(first)}, so the picker is judged on the same footing as the rules.")));

        if (sums is null)
        {
            return html.Append(NotYet()).Append("</div></section>").ToString();
        }

        if (family is null || sums.Of(family)?.Half(VerdictHalves.Live) is not { } account)
        {
            return html.Append(FormattableString.Invariant($"<p class=\"degraded\" data-sums=\"not-walked\">{Escaped(PickerNotWalked)}</p>")).Append("</div></section>").ToString();
        }

        var against = IndexOfFund(account.Fund);

        static string Figure(double? figure) => figure is { } value ? value.ToString("R", CultureInfo.InvariantCulture) : "none";

        string Row(string row, string label, double? figure, string said) =>
            FormattableString.Invariant($"<tr data-row=\"{row}\" data-figure=\"{Figure(figure)}\"><td>{Escaped(label)}</td><td>{Escaped(said)}</td></tr>");

        html.Append("<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl sums-halves\" data-picker-sums><tbody>");
        html.Append(Row("beta", BetaRow, account.Beta, BetaSaid(account, against)));
        html.Append(Row("after", AfterBetaRow, account.AfterBeta, AfterBetaSaid(account, false)));
        html.Append(Row("sector", SectorRow, account.SectorEdge, SectorSaid(account, false)));
        html.Append(Row("picking", PickingRow, account.PickingShare, PickingSaid(account, against, false)));
        html.Append("</tbody></table></div>");

        var wait = VerdictArithmetic.LiveLineWait;

        html.Append(account.Weeks < wait
            ? FormattableString.Invariant($"<p class=\"sh-line\" data-live-weeks=\"{account.Weeks}\" data-live-to-go=\"{wait - account.Weeks}\">A Sharpe ratio and a worst fall need {wait} weeks of results; this account has {account.Weeks}, so they show in {wait - account.Weeks} more weeks.</p>")
            : FormattableString.Invariant($"<p class=\"sh-line\" data-live-weeks=\"{account.Weeks}\" data-live-to-go=\"0\" data-sharpe=\"{Figure(account.Sharpe)}\">Over its {account.Weeks} weeks: Sharpe ratio {Ratio(account.Sharpe)} against Treasury bills ({account.Fund}: {Ratio(account.FundSharpe)}); worst fall {(account.Fall is { } fall ? Fallen(fall) : "none")} ({account.Fund}: {(account.FundFall is { } fundFall ? Fallen(fundFall) : "none")}).</p>"));

        html.Append(CountedApart(account, string.Empty));
        html.Append(FormattableString.Invariant($"<p class=\"plan-foot\">{Escaped(PickerSumsFoot)}</p>"));

        return html.Append(Stamp(sums)).Append("</div></section>").ToString();
    }
}
