using EquityBrief.Core.Components;
using EquityBrief.Tests.Harness;
using DataStore = EquityBrief.Core.Components.Store;
using Declared = EquityBrief.Core.Components.ComponentAccess;

namespace EquityBrief.Tests.Checks;

// rules-choose-the-stocks, 17.7: the fitted model's store joins the check. A score fitted by code to the ledger is a rule,
// so what touches its store is held as a rule's code is: its one writer is the walk-forward tester, and no component
// touching it but the read surface, which draws it, declares a read of what a language model wrote, a model or the
// search among its feeds, or a read of the operator's trades or record.
// see: A fitted statistical model is a rule
// see: Rules choose the stocks from stored data and a pinned local model's readings of documents with their names removed, and a model judges a stock only for the AI stock picker's own account
public partial class RulesChooseTheStocks
{
    const string ReadSurface = "ReadApi";

    // What a component touching the fitted model's store declares that it may not.
    internal static IReadOnlyList<string> TouchesTheModelAndReadsWhatItMayNot(string name, Declared access) =>
        access.On(DataStore.LoopModel) == Touch.None || name == ReadSurface
            ? []
            : [.. ReadsAModel(name, access), .. ReadsTheOperatorsOwn(name, access)];

    [Fact]
    public void TheFittedModelsStoreIsWrittenByTheTesterAloneAndTouchedByNothingThatReadsAModelOrTheOperatorsTrades()
    {
        var components = ShippedComponents.All();
        var touching = components.Where(component => component.Access.On(DataStore.LoopModel) != Touch.None).ToArray();
        var writing = touching.Where(component => (component.Access.On(DataStore.LoopModel) & (Touch.Insert | Touch.Update | Touch.Delete)) != Touch.None).ToArray();

        // The scope, by name: the tester writes it, and the decision cards and the read surface read it; from 17.15 the
        // night's family evaluator, lister and recorder and the index families read the challenger's trees a rule's hooks
        // name by their key; from 21.3 the score audit reads each stored model to place the settled setups of its fold's
        // year, a read-only check that decides nothing; and from 24.36 the reviewer reads each family's newest score for the
        // readings it matches a pick on, as the decision cards do, writing no model and deciding nothing.
        // see: The learned score's challenger is a tree ensemble fitted by FastTree and scored by code from its stored trees, put only where it passes and earns more than the ridge score
        // see: A read-only check changes no rule, and an exit's pricing changes only by a fill step on the operator's word
        Assert.Equal(
            ["DecisionCards", "FamilyEvaluator", "FamilyLister", "FamilyRecorder", "IndexFamilies", "PlanOddsDesk", ReadSurface, "ReviewerDesk", "ScoreAudit", "WalkForwardTester"],
            touching.Select(component => component.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["WalkForwardTester"], writing.Select(component => component.Name));
        Assert.Empty(touching.SelectMany(component => TouchesTheModelAndReadsWhatItMayNot(component.Name, component.Access)));
    }

    [Fact]
    public void TheReaderOfWhatTouchesTheModelFindsAPlantedReadAndPassesAClearOne()
    {
        var takenToo = new Declared([new StoreTouch(DataStore.LoopModel, Touch.Insert), new StoreTouch(DataStore.TakenTrade, Touch.Read)], []);
        var asking = new Declared([new StoreTouch(DataStore.LoopModel, Touch.Read)], [Feed.ResearchModel]);
        var clear = new Declared([new StoreTouch(DataStore.LoopModel, Touch.Insert), new StoreTouch(DataStore.Setup, Touch.Read)], []);
        var elsewhere = new Declared([new StoreTouch(DataStore.TakenTrade, Touch.Read)], []);

        Assert.Equal(["Planted reads taken_trade"], TouchesTheModelAndReadsWhatItMayNot("Planted", takenToo));
        Assert.Equal(["Planted asks ResearchModel"], TouchesTheModelAndReadsWhatItMayNot("Planted", asking));
        Assert.Empty(TouchesTheModelAndReadsWhatItMayNot("Clear", clear));
        Assert.Empty(TouchesTheModelAndReadsWhatItMayNot("Elsewhere", elsewhere));
    }
}
