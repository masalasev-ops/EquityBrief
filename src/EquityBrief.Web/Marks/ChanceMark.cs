using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// The one piece every page draws a chance of luck through: a small scale running from a certainty at the left to one in ten
// thousand at the right, the odds the result needs marked across it and the chance a dot on it, green where it is as rare as it
// needs to be and red where it is not, with the same said in words beside it. A chance no test read draws the empty scale.
// see: Every chance is drawn as about 1 in N beside the odds it needs
public static class ChanceMark
{
    const double Wide = 96;

    const double High = 12;

    // The dot's own half width, which holds it inside the scale at both ends.
    const double Dot = 4;

    public static string Draw(double? chance, double needs) =>
        Opened(chance, needs) + Scale(chance, needs) + "<span class=\"chance-said\">" + ChanceWords.Said(chance, needs) + "</span></span>";

    // The same scale drawn wide for a rule's scorecard, its three zones drawn apart and named beneath it: easily luck down to the
    // level one test is read at, maybe luck down to the odds the rule needs, and real past them.
    public static string Zoned(PaperLuck luck)
    {
        const double Across = 300;
        const double Mark = 8;

        var easily = Across * ChanceWords.Place(LoopGate.Level);
        var maybe = Across * ChanceWords.Place(LoopGate.Bar);
        var at = Math.Clamp(Across * ChanceWords.Place(luck.Chance), Mark, Across - Mark);
        var met = ChanceWords.Meets(luck.Chance, LoopGate.Bar) ? 1 : 0;

        return string.Create(
            CultureInfo.InvariantCulture,
            $"<figure class=\"luck\" data-chance=\"{luck.Chance:R}\" data-needs=\"{LoopGate.Bar:R}\" data-met=\"{met}\"><svg class=\"luck-scale\" viewBox=\"0 0 {Across} 40\" aria-hidden=\"true\"><rect class=\"ls-easily\" x=\"0\" y=\"7\" width=\"{easily - 2:0.##}\" height=\"10\" rx=\"5\"></rect><rect class=\"ls-maybe\" x=\"{easily:0.##}\" y=\"7\" width=\"{maybe - easily - 2:0.##}\" height=\"10\"></rect><rect class=\"ls-real\" x=\"{maybe:0.##}\" y=\"7\" width=\"{Across - maybe:0.##}\" height=\"10\" rx=\"5\"></rect><circle class=\"ls-mark\" cx=\"{at:0.##}\" cy=\"12\" r=\"7\"></circle><text class=\"ls-word\" x=\"0\" y=\"34\">{PaperAccount.EasilyLuck}</text><text class=\"ls-word\" x=\"{easily:0.##}\" y=\"34\">{PaperAccount.MaybeLuck}</text><text class=\"ls-word\" x=\"{Across}\" y=\"34\" text-anchor=\"end\">{PaperAccount.Real}</text></svg></figure>");
    }

    static string Opened(double? chance, double needs) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"<span class=\"chance\" data-chance=\"{(chance is { } read ? read.ToString("R", CultureInfo.InvariantCulture) : "none")}\" data-needs=\"{needs:R}\"{(chance is { } held ? $" data-met=\"{(ChanceWords.Meets(held, needs) ? 1 : 0)}\"" : string.Empty)}>");

    // The words beside the scale say what it draws, so it is drawn for the eye alone.
    static string Scale(double? chance, double needs)
    {
        var needed = At(needs);
        var track = string.Create(
            CultureInfo.InvariantCulture,
            $"<svg class=\"chance-scale\" viewBox=\"0 0 {Wide} {High}\" width=\"{Wide}\" height=\"{High}\" aria-hidden=\"true\"><rect class=\"ch-track\" x=\"0\" y=\"4\" width=\"{Wide}\" height=\"4\" rx=\"2\"></rect>");
        var line = string.Create(CultureInfo.InvariantCulture, $"<line class=\"ch-needs\" x1=\"{needed:0.##}\" y1=\"0\" x2=\"{needed:0.##}\" y2=\"{High}\"></line>");
        var dot = chance is { } read
            ? string.Create(CultureInfo.InvariantCulture, $"<circle class=\"ch-dot {(ChanceWords.Meets(read, needs) ? "met" : "unmet")}\" cx=\"{At(read):0.##}\" cy=\"6\" r=\"{Dot}\"></circle>")
            : string.Empty;

        return track + line + dot + "</svg>";
    }

    static double At(double chance) => Dot + (ChanceWords.Place(chance) * (Wide - (2 * Dot)));
}
