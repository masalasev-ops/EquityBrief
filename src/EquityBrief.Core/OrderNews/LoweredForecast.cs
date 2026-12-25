using System.Text.RegularExpressions;

namespace EquityBrief.Core.OrderNews;

// Whether a text itself says that a forecast came down from an earlier one, in a word for it and of a figure that counts: sales,
// earnings, a margin, income or cash, or none named. The model takes a fall forecast from an earlier period, or a lowered measure
// of costs or of orders, for a lowered forecast at times, so its word for one stands only beside such a sentence.
// see: A lowered forecast stops a buy whatever the shares did, and a small miss only where they fell on it
public static class LoweredForecast
{
    // The line a page that prints another site's story ends it with, the titles of other companies' stories standing beneath it.
    const string OtherStories = "Original Article";

    public static bool SaidIn(IEnumerable<string> sentences) => sentences.TakeWhile(sentence => sentence != OtherStories).Any(Says);

    public static bool Says(string sentence) =>
        (CameDown.IsMatch(sentence) || (SetAgainstAnEarlier.IsMatch(sentence) && !WentUp.IsMatch(sentence)))
        && (Counted.IsMatch(sentence) || !OfAnotherMeasure.IsMatch(sentence));

    const string Forecast = "(?:guidance|guide|outlook|forecasts?|projections?|expectations?|targets?|goals?|view)";

    // Words that say a move only with the way it went beside them, as in "adjusted its guidance downward".
    const string Turned = "(?:revis|adjust|updat|reset|guid|mov|shift)(?:e|es|ed|ing|s|t|ting)?";
    const string Down = "(?:down|downwards?|lower)";

    const string Lowering =
        @"(?:lower(?:s|ed|ing)?|cut(?:s|ting)?|trim(?:s|med|ming)?|reduc(?:e|es|ed|ing)|slash(?:es|ed|ing)?|par(?:es|ed|ing)|drop(?:s|ped|ping)?"
        + @"|(?:dial|scal|walk|pull)(?:e|es|ed|s|ing)? (?:back|down)|" + Turned + @"\b.{0,60}\b" + Down + ")";

    // What stands after the forecast it lowered, where a word that is an adjective too would read "guidance for lower costs" as one.
    const string Lowered =
        @"(?:lowered|cut|trimmed|reduced|slashed|pared|dropped|declined|fell|(?:dialed|scaled|walked|pulled) (?:back|down)|down from|lower than|" + Turned + @"\b.{0,60}\b" + Down + ")";

    const string AnEarlier = @"(?:from|than|below|versus|vs\.?|compared (?:to|with)|under) (?:its |our |the |their |a )?(?:previous|prior|earlier|initial|original)\b";

    static readonly Regex CameDown = Of(
        @"\b" + Lowering + @"\b.{0,90}\b" + Forecast + @"\b",
        @"\b" + Forecast + @"\b.{0,90}\b" + Lowered + @"\b",
        @"\b" + Turned + @"\b.{0,40}\b" + Forecast + @"\b.{0,60}\b" + Down + @"\b");

    static readonly Regex SetAgainstAnEarlier = Of(
        @"\b" + AnEarlier + @".{0,40}\b" + Forecast + @"\b",
        @"\b" + Forecast + @"\b.{0,90}\b" + AnEarlier);

    static readonly Regex WentUp = Of(
        @"\b(?:rais(?:e|es|ed|ing)|increas(?:e|es|ed|ing)|lift(?:s|ed|ing)?|boost(?:s|ed|ing)?|hik(?:e|es|ed|ing)|up from|higher|upped|above)\b");

    static readonly Regex Counted = Of(
        @"\b(?:sales|revenues?|earnings|EPS|profits?|profitability|income|margins?|EBITDA|EBIT|cash[- ]flows?|NII|comparable|comps?|growth)\b");

    // Another measure is what the forecast is of only where it stands right before the forecast's own word.
    static readonly Regex OfAnotherMeasure = Of(
        @"\b(?:operating leverage|signings?|orders?|bookings?|costs?|expenses?|spending|cap(?:ital )?ex(?:penditures?)?|tax rate|loans?|deposits?|provisions?|charge[- ]offs?|deliver(?:y|ies)|price)"
        + @"(?:\W+\w+){0,2}?\W+" + Forecast + @"\b");

    static Regex Of(params string[] ways) => new(string.Join('|', ways), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
