using System.Text.RegularExpressions;

namespace EquityBrief.Core.Candidates;

// A sentence that says what a running version does, as said of one that runs no more: its verbs in the past. It knows the verbs those
// sentences use and no others, which the suite holds over every version.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public static class PastWords
{
    static readonly (Regex Now, string Then)[] Verbs =
    [
        .. new[]
        {
            ("the stop its setup placed when", "the stop set when"),
            ("the price its setup placed when", "the price set when"),
            ("the first price band above the price it buys at where the stock turned down before", "the first price zone above the price it paid where the stock had turned down before"),
            ("its hold score", "the score it needed to stay"),
            ("does not", "did not"),
            ("are not", "were not"),
            ("are worth today", "were worth that day"),
            ("is(?= (?:picked|chosen|split|counted|strong|stored|at least|over|none|too close)\\b)", "was"),
            ("stop is", "stop was"),
            ("moves(?= the stop| up to)", "moved"),
            ("(?<=check itself )stays", "stayed"),
            ("asks for", "asked for"),
            ("beats", "beat"),
            ("bounces", "bounced"),
            ("buys", "bought"),
            ("closes", "closed"),
            ("comes before", "came before"),
            ("dips and turns", "dipped and turned"),
            ("dips to a price band where it bounced before, and turns", "dipped to a price zone where it had bounced before, and turned"),
            ("drops", "dropped"),
            ("falls", "fell"),
            ("finds", "found"),
            ("flags", "flagged"),
            ("goes into", "went into"),
            ("holds", "held"),
            ("held while they lead", "held while they led"),
            ("leaves", "left"),
            ("looks for", "looked for"),
            ("(?<=They )mention", "mentioned"),
            ("(?<=They )say", "said"),
            ("names", "named"),
            ("needs", "needed"),
            ("opens", "opened"),
            ("passes over", "passed over"),
            ("qualifies", "qualified"),
            ("runs", "ran"),
            ("sells", "sold"),
            ("still shows", "still showed"),
            ("none stands", "none stood"),
            ("takes(?= profit)", "took"),
            ("waits", "waited"),
        }.Select(verb => (new Regex(@"(?<!\w)" + verb.Item1 + @"(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), verb.Item2)),
    ];

    public static string Of(string sentence)
    {
        foreach (var (now, then) in Verbs)
        {
            sentence = now.Replace(sentence, match => char.IsUpper(match.Value[0]) ? char.ToUpperInvariant(then[0]) + then[1..] : then);
        }

        return sentence;
    }
}
