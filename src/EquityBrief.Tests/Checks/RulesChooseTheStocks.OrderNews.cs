using EquityBrief.Core.Components;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.OrderNews;
using DataStore = EquityBrief.Core.Components.Store;
using Declared = EquityBrief.Core.Components.ComponentAccess;

namespace EquityBrief.Tests.Checks;

// rules-choose-the-stocks, the read before a buy: the local model answers one fixed question about each story of a stock an order
// could buy, and its answers reach that read alone. The reader is no deciding component and its code sits under none of the
// deciding folders; it writes its own five tables and the run log alone; no other component touches one of the five; and no source
// under the folders an account's orders are worked, priced and filled in names where a model's output is stored.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public partial class RulesChooseTheStocks
{
    internal static readonly DataStore[] OrderNewsTables = [DataStore.OrderNewsPin, DataStore.OrderNewsRead, DataStore.OrderStory, DataStore.OrderStoryAnswer, DataStore.OrderNews];

    internal static readonly string[] OrderNewsFolders = ["src/EquityBrief.Core/OrderNews", "src/EquityBrief.Worker/OrderNews"];

    // The folders an account's orders are worked, priced and filled in.
    internal static readonly string[] AccountFolders =
    [
        "src/EquityBrief.Core/Paper",
        "src/EquityBrief.Core/Quotes",
        "src/EquityBrief.Worker/Paper",
        "src/EquityBrief.Worker/Quotes",
        "src/EquityBrief.Worker/Fills",
    ];

    // What the reader writes beyond its own tables and the run log.
    static IReadOnlyList<string> WritesBeyondTheRead(string name, Declared access) =>
    [
        .. access.Stores
            .Where(touch => (touch.Touch & (Touch.Insert | Touch.Update | Touch.Delete)) != Touch.None)
            .Where(touch => touch.Store != DataStore.RunLog && !OrderNewsTables.Contains(touch.Store))
            .Select(touch => $"{name} writes {touch.Store}"),
    ];

    static IReadOnlyList<string> TouchesTheRead(string name, Declared access) =>
        [.. OrderNewsTables.Where(table => access.On(table) != Touch.None).Select(table => $"{name} touches {table}")];

    [Fact]
    public void TheModelsAnswersOfAStoryReachTheReadBeforeABuyAndNothingElse()
    {
        Assert.DoesNotContain(Deciding, one => one.Name == nameof(OrderNewsReader));
        Assert.Empty(OrderNewsFolders.Intersect(Folders, StringComparer.Ordinal));
        Assert.All(OrderNewsFolders.Concat(AccountFolders), folder => Assert.True(Directory.Exists(Path.Combine(Repository.Root, folder)), folder));

        var writing = WritesBeyondTheRead(nameof(OrderNewsReader), OrderNewsReader.Access);

        Assert.True(writing.Count == 0, $"The read before a buy writes beyond its own tables: {string.Join("; ", writing)}.");
        Assert.All(OrderNewsTables, table => Assert.Equal(Touch.Read | Touch.Insert, OrderNewsReader.Access.On(table)));

        // The scope, in numbers: every shipped component but the reader, and none touches one of its tables.
        var others = ShippedComponents.All().Where(component => component.Name != nameof(OrderNewsReader)).ToArray();
        var touching = others.SelectMany(component => TouchesTheRead(component.Name, component.Access)).ToArray();

        Assert.True(others.Length >= 60, $"Read {others.Length} shipped components beside the reader, expected at least 60.");
        Assert.True(touching.Length == 0, $"Of the {others.Length} components beside the reader, these touch its tables: {string.Join("; ", touching)}.");

        var sources = SourcesUnder(AccountFolders);
        var naming = sources.SelectMany(file => NamesAModelsOutput(file, File.ReadAllText(Path.Combine(Repository.Root, file)))).ToArray();

        Assert.True(sources.Length >= 50, $"Read {sources.Length} sources under the accounts' folders, expected at least 50.");
        Assert.True(naming.Length == 0, $"Of the {sources.Length} sources under the accounts' folders, these name where a model's output is stored: {string.Join("; ", naming)}.");
    }

    [Fact]
    public void AReadOfTheModelsAnswersOfAStoryIsFoundWhereverItIsPlanted()
    {
        var planted = new Declared([new StoreTouch(DataStore.Bar, Touch.Read), new StoreTouch(DataStore.OrderStoryAnswer, Touch.Read)], []);
        var clean = new Declared([new StoreTouch(DataStore.Bar, Touch.Read)], []);

        Assert.Equal(["a filler touches OrderStoryAnswer"], TouchesTheRead("a filler", planted));
        Assert.Empty(TouchesTheRead("a filler", clean));
        Assert.Equal(["a family reads order_story_answer"], ReadsAModel("a family", planted));
        Assert.Equal(["TradeFiller.cs names order_story_answer"], NamesAModelsOutput("TradeFiller.cs", "SELECT answer FROM order_story_answer WHERE story_id = $id;"));
        Assert.Equal(["the read writes TradeFill"], WritesBeyondTheRead("the read", new Declared([new StoreTouch(DataStore.TradeFill, Touch.Insert), new StoreTouch(DataStore.OrderNews, Touch.Insert)], [])));
    }
}
