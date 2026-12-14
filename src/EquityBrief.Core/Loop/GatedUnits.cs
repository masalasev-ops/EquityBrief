using System.Collections;

namespace EquityBrief.Core.Loop;

// A walk's units that say what the walk left out: the session of every trade it left out because the paper accounts would
// refuse it.
// see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
public interface IGatedUnits
{
    IReadOnlyList<int> LeftOut { get; }
}

// A walk's units, each trade's session of entry and its edge, with the sessions of the trades it left out. A list of units
// that is not one of these says nothing of what its walk left out, so a test read from it counts as one that left out none,
// and is put to no one.
public sealed class GatedUnits(IEnumerable<(int Entry, double? Edge)> units, IEnumerable<int> leftOut) : IReadOnlyList<(int Entry, double? Edge)>, IGatedUnits
{
    readonly (int Entry, double? Edge)[] held = [.. units];

    public IReadOnlyList<int> LeftOut { get; } = [.. leftOut];

    public int Count => held.Length;

    public (int Entry, double? Edge) this[int index] => held[index];

    public IEnumerator<(int Entry, double? Edge)> GetEnumerator() => ((IEnumerable<(int Entry, double? Edge)>)held).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => held.GetEnumerator();

    // The sessions a list's walk left trades out on, none where the list does not say.
    public static IReadOnlyList<int>? LeftOutOf(IReadOnlyList<(int Entry, double? Edge)>? units) => (units as IGatedUnits)?.LeftOut;

    // A walk's trades as units, those it left out apart from them.
    public static GatedUnits Of<T>(IEnumerable<T> trades, Func<T, (int Entry, double? Edge)> unitOf, Func<T, bool> leftOut)
    {
        T[] walked = [.. trades];

        return new GatedUnits(walked.Where(one => !leftOut(one)).Select(unitOf), walked.Where(leftOut).Select(one => unitOf(one).Entry));
    }

    // Units made from a walk's own, by a filter or a join, with what the walks they came from left out; a plain list where any
    // of them does not say.
    public static IReadOnlyList<(int Entry, double? Edge)> From(IEnumerable<(int Entry, double? Edge)> units, IReadOnlyList<int>? leftOut) =>
        leftOut is null ? [.. units] : new GatedUnits(units, leftOut);
}
