namespace EquityBrief.Core.Loop;

// A member's readings on a night with the figures of the recipes a standing rule reads beside them: the catalogue's readings
// by their places, as every reader of them indexes them, and each recipe's figure by its number, none where the member holds
// none or the night worked no such recipe.
// see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
public sealed class RecipeReadings(IReadOnlyList<double?> catalogue, IReadOnlyDictionary<long, double?> recipes) : IReadOnlyList<double?>
{
    public double? this[int index] => catalogue[index];

    public int Count => catalogue.Count;

    public double? Recipe(long recipe) => recipes.GetValueOrDefault(recipe);

    // The same recipes' figures beside other catalogue readings of the member.
    public RecipeReadings With(IReadOnlyList<double?> readings) => new(readings, recipes);

    public IEnumerator<double?> GetEnumerator() => catalogue.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
