using EquityBrief.Api.Reading;
using EquityBrief.Core.Components;
using EquityBrief.Core.OrderNews;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.OrderNews;
using EquityBrief.Worker.Winners;
using DataStore = EquityBrief.Core.Components.Store;
using Declared = EquityBrief.Core.Components.ComponentAccess;

namespace EquityBrief.Tests.Checks;

// rules-choose-the-stocks, the read before a buy: the local model answers one fixed question about each story of a stock an order
// could buy, and its answers reach that read alone. The reader is no deciding component and its code sits under none of the
// deciding folders; it writes its own ten tables and the run log alone; no other component touches the eight that hold its pin,
// the stories, which a press that marks one alone reads beside it, the model's answers to them, whose news it said each is and the
// filings a company's own sale is told from; and no source under the folders an account's orders are worked, priced and filled in
// names where a model's output is stored. What code then gave each order that morning is read by the one reader of the accounts and by
// the months' winners, and from which day code told that a stock's company is being bought out by that reader alone; both are written
// by the read alone, and no source under the deciding folders names either.
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
public partial class RulesChooseTheStocks
{
    internal static readonly DataStore[] OrderNewsTables =
        [DataStore.OrderNewsPin, DataStore.OrderNewsRead, DataStore.OrderStory, DataStore.OrderStoryAnswer, DataStore.OrderStoryWhose, DataStore.OrderNews, DataStore.OrderAgreement, DataStore.IndustryStory, DataStore.IndustryStoryAnswer, DataStore.StockDeal];

    // What code answered from them, which the accounts are worked from: each order's own answer, and the days a stock's company was
    // being bought out.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    internal static readonly DataStore[] AnsweredByCode = [DataStore.OrderNews, DataStore.StockDeal];

    internal static readonly string[] OrderNewsFolders = ["src/EquityBrief.Core/OrderNews", "src/EquityBrief.Worker/OrderNews"];

    // The components beside the read that read what code answered.
    internal static readonly string[] OrderAnswerReaders = [nameof(PaperReads), nameof(WinnersKeeper)];

    // The stories themselves, which the read surface reads at a press of Wrong story, to keep the one marked as it stood.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    internal static readonly DataStore[] StoriesMarked = [DataStore.OrderStory, DataStore.IndustryStory];

    internal static readonly string[] StoryMarkers = [nameof(ReadApi)];

    // How a source names an order's answer, the mornings the accounts are worked over or the days a company was being bought out.
    internal static readonly string[] OrderAnswerWords = ["order_news", nameof(DataStore.OrderNews), nameof(HeldMornings), "stock_deal", nameof(DataStore.StockDeal)];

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

    // Every table of the read a component touches, less what code answered where a reader of the answers only reads it, and less the
    // stories where the press that marks one only reads them.
    static IReadOnlyList<string> TouchesTheRead(string name, Declared access) =>
    [
        .. OrderNewsTables
            .Where(table => access.On(table) != Touch.None)
            .Where(table => !AnsweredByCode.Contains(table) || !OrderAnswerReaders.Contains(name) || access.On(table) != Touch.Read)
            .Where(table => !StoriesMarked.Contains(table) || !StoryMarkers.Contains(name) || access.On(table) != Touch.Read)
            .Select(table => $"{name} touches {table}"),
    ];

    static IReadOnlyList<string> NamesAnOrdersAnswer(string file, string text) =>
        [.. OrderAnswerWords.Where(word => text.Contains(word, StringComparison.Ordinal)).Select(word => $"{file} names {word}")];

    [Fact]
    public void TheModelsAnswersOfAStoryReachTheReadBeforeABuyAndNothingElse()
    {
        Assert.DoesNotContain(Deciding, one => one.Name == nameof(OrderNewsReader));
        Assert.Empty(OrderNewsFolders.Intersect(Folders, StringComparer.Ordinal));
        Assert.All(OrderNewsFolders.Concat(AccountFolders), folder => Assert.True(Directory.Exists(Path.Combine(Repository.Root, folder)), folder));

        var writing = WritesBeyondTheRead(nameof(OrderNewsReader), OrderNewsReader.Access);

        Assert.True(writing.Count == 0, $"The read before a buy writes beyond its own tables: {string.Join("; ", writing)}.");
        Assert.All(OrderNewsTables, table => Assert.Equal(Touch.Read | Touch.Insert, OrderNewsReader.Access.On(table)));

        // The scope, in numbers: every shipped component but the reader, and none touches one of its tables but the readers of an
        // order's answer, each of which reads it and decides nothing.
        var others = ShippedComponents.All().Where(component => component.Name != nameof(OrderNewsReader)).ToArray();
        var touching = others.SelectMany(component => TouchesTheRead(component.Name, component.Access)).ToArray();

        Assert.True(others.Length >= 60, $"Read {others.Length} shipped components beside the reader, expected at least 60.");
        Assert.True(touching.Length == 0, $"Of the {others.Length} components beside the reader, these touch its tables: {string.Join("; ", touching)}.");
        // The reader of the accounts reads both, and the months' winners only whether an order was held back.
        Assert.Equal(
            ["PaperReads Read OrderNews", "PaperReads Read StockDeal", "WinnersKeeper Read OrderNews"],
            OrderAnswerReaders.SelectMany(reader => AnsweredByCode
                .Select(table => (Table: table, Touched: others.Single(component => component.Name == reader).Access.On(table)))
                .Where(one => one.Touched != Touch.None)
                .Select(one => $"{reader} {one.Touched} {one.Table}")));
        Assert.DoesNotContain(Deciding, one => OrderAnswerReaders.Contains(one.Name));

        var deciding = SourcesUnderTheFolders();
        var answered = deciding.SelectMany(file => NamesAnOrdersAnswer(file, File.ReadAllText(Path.Combine(Repository.Root, file)))).ToArray();

        Assert.True(deciding.Length >= 100, $"Read {deciding.Length} sources under the deciding folders, expected at least 100.");
        Assert.True(answered.Length == 0, $"Of the {deciding.Length} sources under the deciding folders, these name an order's answer from the read before a buy: {string.Join("; ", answered)}.");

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

        // An order's own answer: read by the reader of the accounts, written by it or read by another a fault, and named by no
        // source that decides a pick.
        var answer = new Declared([new StoreTouch(DataStore.OrderNews, Touch.Read)], []);

        Assert.Empty(TouchesTheRead(nameof(PaperReads), answer));
        Assert.Equal(["a filler touches OrderNews"], TouchesTheRead("a filler", answer));
        Assert.Equal(["PaperReads touches OrderNews"], TouchesTheRead(nameof(PaperReads), new Declared([new StoreTouch(DataStore.OrderNews, Touch.Read | Touch.Insert)], [])));
        Assert.Equal(["PaperReads touches OrderStoryAnswer"], TouchesTheRead(nameof(PaperReads), planted));

        // The stories: read by the press that marks one, read by another or written by it a fault, and no answer of the model read by it.
        var story = new Declared([new StoreTouch(DataStore.OrderStory, Touch.Read)], []);

        Assert.Empty(TouchesTheRead(nameof(ReadApi), story));
        Assert.Equal(["a filler touches OrderStory"], TouchesTheRead("a filler", story));
        Assert.Equal(["ReadApi touches OrderStory"], TouchesTheRead(nameof(ReadApi), new Declared([new StoreTouch(DataStore.OrderStory, Touch.Read | Touch.Insert)], [])));
        Assert.Equal(["ReadApi touches OrderStoryAnswer"], TouchesTheRead(nameof(ReadApi), planted));

        // And the days a stock's company was being bought out the same.
        var deal = new Declared([new StoreTouch(DataStore.StockDeal, Touch.Read)], []);

        Assert.Empty(TouchesTheRead(nameof(PaperReads), deal));
        Assert.Equal(["a filler touches StockDeal"], TouchesTheRead("a filler", deal));
        Assert.Equal(["FamilyLister.cs names stock_deal"], NamesAnOrdersAnswer("FamilyLister.cs", "SELECT stands FROM stock_deal WHERE ticker = $ticker;"));
        Assert.Equal(["FamilyLister.cs names order_news"], NamesAnOrdersAnswer("FamilyLister.cs", "SELECT state FROM order_news WHERE ticker = $ticker;"));
        Assert.Empty(NamesAnOrdersAnswer("Clean.cs", "SELECT close FROM bar WHERE ticker = $ticker;"));
    }
}
