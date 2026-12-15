namespace EquityBrief.Core.Judge;

// One question of a version's second round as it was asked: its sheets in the order shown, how many it ranked, the ask it was
// in the night's order, and its winners with their choices in rank order.
public sealed record RankedGroup<T>(IReadOnlyList<T> Members, int Count, int Ask, IReadOnlyList<(T Member, JudgeChoice Choice)> Winners);

// What the second round came to with the struck stocks out: its last question's winners in rank order, how many questions were
// asked again and how many reused, or why it stopped.
public sealed record HeldDroppedRound<T>(IReadOnlyList<(T Member, JudgeChoice Choice)> Ranked, int Asked, int Reused, string? Stopped);

// A version of the picker made from the running version with every stock its own account holds or has an order waiting for
// struck out. It takes the running version's marks less the struck stocks, and walks the running version's second round as
// it was asked, round by round: a question one of the struck stocks won a place in is asked again without it, and so is each
// question after it that a winner it changed passes into, each kept as the running version formed it, the struck stock's
// place left empty; every other question's stored answer is reused as it stands. A struck stock a question did not rank
// changes nothing there. So it asks a few questions a night where a full second round would ask them all.
// see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through
public static class PickerHeldDropped
{
    public static async Task<HeldDroppedRound<T>> RankAsync<T>(
        IReadOnlyList<IReadOnlyList<RankedGroup<T>>> rounds,
        Func<T, string> key,
        IReadOnlySet<string> struck,
        int ranking,
        Func<IReadOnlyList<T>, int, int, bool, Task<IReadOnlyList<(T Member, JudgeChoice Choice)>?>> ask)
    {
        if (rounds.Count == 0)
        {
            return new HeldDroppedRound<T>([], 0, 0, null);
        }

        var asked = 0;
        var reused = 0;
        IReadOnlyList<IReadOnlyList<(T Member, JudgeChoice Choice)>> before = [];

        for (var round = 0; round < rounds.Count; round++)
        {
            var groups = rounds[round];
            var final = round == rounds.Count - 1;
            var now = new List<IReadOnlyList<(T Member, JudgeChoice Choice)>>();

            // Each place of this round's pool as the running version filled it: the question of the round before whose winner
            // it was, and that winner's rank there.
            var places = round == 0 ? [] : rounds[round - 1].SelectMany((group, at) => group.Winners.Select((_, rank) => (Group: at, Rank: rank))).ToArray();
            var start = 0;

            foreach (var group in groups)
            {
                IReadOnlyList<T> members;
                bool changed;

                if (round == 0)
                {
                    members = [.. group.Members.Where(member => !struck.Contains(key(member)))];
                    changed = group.Winners.Any(winner => struck.Contains(key(winner.Member)));
                }
                else
                {
                    var kept = new List<T>();

                    for (var at = start; at < start + group.Members.Count; at++)
                    {
                        var (from, rank) = places[at];

                        if (rank < before[from].Count)
                        {
                            kept.Add(before[from][rank].Member);
                        }
                    }

                    members = kept;
                    changed = kept.Count != group.Members.Count || kept.Where((member, at) => key(member) != key(group.Members[at])).Any();
                    start += group.Members.Count;
                }

                var count = Math.Min(ranking, members.Count);

                if (!changed && count == group.Count)
                {
                    now.Add(group.Winners);
                    reused++;

                    continue;
                }

                if (members.Count == 0)
                {
                    now.Add([]);

                    continue;
                }

                var answer = await ask(members, count, group.Ask, final);

                asked++;

                if (answer is null)
                {
                    return new HeldDroppedRound<T>([], asked, reused, "a question of round two could not be read twice");
                }

                now.Add(answer);
            }

            before = now;
        }

        return new HeldDroppedRound<T>([.. before.SelectMany(winners => winners)], asked, reused, null);
    }
}
