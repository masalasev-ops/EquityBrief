using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// Each result on past prices the page of everything running draws beneath an idea, held to the store's rows of it: the years, what the
// test, its rule and the fund became, and in how many of the runs the test ended ahead. The figures are read off the words as a reader
// sees them and never through the code that draws them, so a figure said of another test or of an older working is found.
// see: A new test is worked on past prices in the same 200 runs as its rule, and starts only where that result stands beside the rule's settings now
public static partial class SiteSweep
{
    const int RunningPastAssertions = 1;

    public static IEnumerable<string> RunningPasts(string html, RunningHeld held)
    {
        foreach (Match row in RunningPastRow().Matches(html))
        {
            if (WebUtility.HtmlDecode(row.Groups["in"].Value).Split(' ') is not [var strategy, var index])
            {
                yield return $"it draws a past result of {row.Groups["in"].Value}, which names no strategy on an index";

                continue;
            }

            foreach (Match half in RunningPastHalf().Matches(row.Groups["body"].Value))
            {
                var said = Plain(half.Groups["said"].Value);

                if (!held.Pasts.Any(past => past.Family == strategy && past.Index == index && Worded(past.Result) == said))
                {
                    yield return $"it says of a test of {RunningNamed(strategy)} on the {NameOfIndex(index)}: \"{said}\", and the store holds no such result";
                }
            }
        }
    }

    // A stored result in the words a reader sees, the money in whole dollars.
    static string Worded(TestPastHalf half)
    {
        static string Dollars(decimal money) => "$" + decimal.Round(money, MidpointRounding.AwayFromZero).ToString("#,0", CultureInfo.InvariantCulture);

        return string.Join(
            " ",
            FormattableString.Invariant($"{half.From.Year} to {half.To.Year}"),
            $"This test {Dollars(half.Test.Middle)} {Dollars(half.Test.Low)} to {Dollars(half.Test.High)}, {RunningMany(half.TestTrades, "trade")}",
            $"The rule {Dollars(half.Rule.Middle)} {Dollars(half.Rule.Low)} to {Dollars(half.Rule.High)}, {RunningMany(half.RuleTrades, "trade")}",
            $"The fund {Dollars(half.FundEnd)}",
            FormattableString.Invariant($"Ahead of the rule in {half.Ahead:#,0} of {half.Test.Count:#,0} runs"));
    }

    [GeneratedRegex("<tr class=\"er-past\" data-past-of=\"[^\"]*\" data-past-in=\"(?<in>[^\"]*)\"[^>]*>(?<body>.*?)</tr>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex RunningPastRow();

    [GeneratedRegex("<div class=\"er-half\"[^>]*>(?<said>.*?)</div>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex RunningPastHalf();
}
