using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Filter;
using EquityBrief.Worker.Filter;
using EquityBrief.Core.Ladders;
using EquityBrief.Core.Moves;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quarters;
using EquityBrief.Core.Research;
using EquityBrief.Core.Returns;
using EquityBrief.Core.Rules;
using EquityBrief.Core.Shortlist;
using EquityBrief.Core.Spending;
using EquityBrief.Core.Swings;
using EquityBrief.Core.Volume;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Bars;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Quarters;
using EquityBrief.Worker.Research;
using EquityBrief.Worker.Rules;
using EquityBrief.Worker.Sweep;
using Microsoft.Extensions.Configuration;

namespace EquityBrief.Tests.Checks;

// pinned-constants: the versions the specs state against the build files, section
// 17's figures against what holds them, and the listed restatements against the code.
//
// CHANGELOG.md and PROGRESS.md are records and are not read; a decision that stands is.
public class PinnedConstants
{
    const string Framework = @"net[0-9]+\.[0-9]+";
    const string Band = @"[0-9]+\.[0-9]+\.[0-9]xx";

    // The specs, which is where a version may be stated. Records are exempt for
    // the reason given above. Read once so both checks scan the same population
    // and neither can quietly narrow to the file that happens to state it.
    //
    // The rules files are in it, because a constant stated in one is a constant
    // stated in a spec: they carry CLAUDE.md's own text, and a version that moved
    // in the file that loads for a session working in `tools/` is exactly the one
    // that would go unread.
    internal static IReadOnlyDictionary<string, string> Specs() =>
        Corpus.SpecsAndRules.ToDictionary(spec => spec, Corpus.Read, StringComparer.Ordinal);

    [Fact]
    public void EveryFigureSectionSeventeenStatesInDigitsIsHeldByTheCodeOrNamedForWhatItIs()
    {
        var limits = ArchitectureTables.In(File.ReadAllText(Repository.Architecture)).Single(table => table.Heading == Scope.LimitsTable);
        var stated = StatedFigures.InValues(limits);
        var census = SectionSeventeen(limits, Corpus.Read("docs/PROGRESS.md"), stated);

        Assert.Empty(StatedFigures.Unheld(stated, census));
    }

    // The reports a trial or a review runs over, which the shipped settings hold rather than a constant, since the
    // operator sets it.
    static decimal ShippedTrialReports(string field = ResearchLane.TrialField) =>
        decimal.Parse(
            new ConfigurationBuilder()
                .AddJsonFile(Providers.ResearchModelFeedTests.ShippedConfiguration)
                .Build()[ModelProfiles.JobField(ModelProfiles.ResearchJob, field) + ":Reports"]!,
            CultureInfo.InvariantCulture);

    static IReadOnlyList<HeldFigure> SectionSeventeen(
        ArchitectureTable limits,
        string progress,
        IReadOnlyList<(string Row, string Stated)> stated)
    {
        bool Recorded(string figure) => Regex.IsMatch(progress, $@"(?<![\d.,]){Regex.Escape(figure)}(?![\d]|[.,]\d)");

        bool Landed(string checkpoint) => Regex.IsMatch(progress, $@"^### {Regex.Escape(checkpoint)} - ", RegexOptions.Multiline);

        const string Zero = "a limit of zero, which nightly-cost counts over a recorded night";
        const string Measured = "a measurement the record carries";
        const string Checkpoint = "the checkpoint that measured it";

        const string Calls = "Model calls in the nightly run";
        const string Clock = "Nightly wall clock, at index size";
        const string Retry = "Per-request timeout and the night's deadline";
        const string Budget = "Weighted-call budget";        const string Admissible = "Source admissibility";
        const string Significance = "Significance threshold";
        const string Versions = "Rule versions scored at once";
        const string BlocksRow = "Blocks a record is judged over";
        const string LooksRow = "Looks a candidate's verdict is read at";
        const string CalibrationRow = "The calibrated bar";
        const string PowerRow = "Power stated at a look";
        const string CandidatesRow = "The three candidates' numbers";
        const string SweepGridRow = "Sweep grid";
        const string SweepStart = "Sweep starting point";
        const string SweepVariantsRow = "Sweep variants";
        const string SweepRun = "Sweep run";
        const string SweepEdgeRow = "Sweep edge";
        const string SweepConditionsRow = "Sweep conditions";
        const string SweepPointInTimeRow = "Sweep point in time";
        const string SweepSearchRow = "Sweep search";

        return
        [
            new(Calls, "0", 0, Zero),
            new("Per-name network calls in the nightly run", "0", 0, Zero),
            new("Per-name network calls in the nightly run", "20", Core.Providers.SubstituteBars.Most, "SubstituteBars.Most"),
            new("Per-name network calls in the nightly run", "0.005", Core.Providers.SubstituteBars.Tolerance, "SubstituteBars.Tolerance"),
            new("Per-name network calls in the nightly run", "20", Core.Bars.LateBars.Most, "LateBars.Most"),
            new(Clock, "40", (decimal)RetryPolicy.WallClock.TotalMinutes, "RetryPolicy.WallClock in minutes"),
            new(Clock, "503", null, Measured, () => Recorded("503")),
            new(Clock, "580", null, Measured, () => Recorded("580")),
            new(Clock, "701", null, Measured, () => Recorded("701")),
            new(Clock, "29", null, Measured, () => Recorded("29")),
            new(Clock, "35", null, Measured, () => Recorded("35")),
            new(Retry, "3", RetryPolicy.Standard.Attempts, "RetryPolicy.Standard.Attempts"),
            new(Retry, "2", (decimal)RetryPolicy.Standard.WaitBefore(2).TotalSeconds, "the wait before the second attempt"),
            new(Retry, "4", (decimal)RetryPolicy.Standard.WaitBefore(3).TotalSeconds, "the wait before the third attempt"),
            new(Retry, "30", (decimal)RetryPolicy.Standard.Timeout.TotalSeconds, "RetryPolicy.Standard.Timeout in seconds"),
            new(Retry, "90", (decimal)RetryPolicy.News.Timeout.TotalSeconds, "RetryPolicy.News.Timeout in seconds"),
            new(Retry, "120", (decimal)RetryPolicy.Standard.Deadline.TotalMinutes, "RetryPolicy.Standard.Deadline in minutes"),
            new("Waiting on another writer", "600", StoreConnection.WaitSeconds, "StoreConnection.WaitSeconds"),
            new(Budget, "100,000", ProviderWeights.DailyAllowance, "ProviderWeights.DailyAllowance"),
            new(Budget, "100", ProviderWeights.BulkEndOfDay, "ProviderWeights.BulkEndOfDay"),
            new(Budget, "1", ProviderWeights.HistoricalPerTicker, "ProviderWeights.HistoricalPerTicker"),
            new(Budget, "10", ProviderWeights.Fundamentals, "ProviderWeights.Fundamentals"),
            new(Budget, "5", ProviderWeights.News, "ProviderWeights.News"),
            new(Budget, "1", ProviderWeights.EarningsCalendar, "ProviderWeights.EarningsCalendar"),
            new("Provider stop of a pull", "25,000", ProviderStop.WeightedCalls, "ProviderStop.WeightedCalls"),
            // 17.2's cards, the figures in each row's order.
            new("Forming list thresholds", "1.5", (decimal)Core.Cards.FormingSettings.DefaultWithinMoves, "FormingSettings.DefaultWithinMoves"),
            new("Forming list thresholds", "1", (decimal)Core.Cards.FormingSettings.DefaultRangeCeiling, "FormingSettings.DefaultRangeCeiling"),
            new("Forming list thresholds", "10", Core.Cards.FormingSettings.DefaultRows, "FormingSettings.DefaultRows"),
            new("Forming list thresholds", "20", Core.Cards.FormingSettings.DefaultEarningsWithinSessions, "FormingSettings.DefaultEarningsWithinSessions"),
            // 17.3's setup ledger, the figures in each row's order, the two rows standing between the forming list's and
            // the stretch mark's.
            new("Setup ledger's loose gates", "0.20", (decimal)Core.Ledger.SetupGates.PullbackStrength, "SetupGates.PullbackStrength"),
            new("Setup ledger's loose gates", "0.5", (decimal)Core.Ledger.SetupGates.PullbackDepthLow, "SetupGates.PullbackDepthLow"),
            new("Setup ledger's loose gates", "12", (decimal)Core.Ledger.SetupGates.PullbackDepthHigh, "SetupGates.PullbackDepthHigh"),
            new("Setup ledger's loose gates", "14", Core.Ledger.SetupGates.PullbackFreshness, "SetupGates.PullbackFreshness"),
            new("Setup ledger's loose gates", "0.5", (decimal)Core.Ledger.SetupGates.PullbackRewardToRisk, "SetupGates.PullbackRewardToRisk"),
            new("Setup ledger's loose gates", "63", Core.Ledger.SetupGates.BreakoutHighSessions, "SetupGates.BreakoutHighSessions"),
            new("Setup ledger's loose gates", "1", (decimal)Core.Ledger.SetupGates.BreakoutVolume, "SetupGates.BreakoutVolume"),
            new("Setup ledger's loose gates", "20", Core.Families.BreakoutRule.RangeSessions, "BreakoutRule.RangeSessions"),
            new("Setup ledger's loose gates", "1.25", (decimal)Core.Ledger.SetupGates.BreakoutRangeCeiling, "SetupGates.BreakoutRangeCeiling"),
            new("Setup ledger's loose gates", "20", Core.Families.BreakoutRule.RangeSessions, "BreakoutRule.RangeSessions"),
            new("Setup ledger's loose gates", "0.25", (decimal)Core.Ledger.SetupGates.DriftReactionMoves, "SetupGates.DriftReactionMoves"),
            new("Setup ledger's loose gates", "5", Core.Ledger.SetupGates.LowestPrice, "SetupGates.LowestPrice"),
            new("Setup ledger's loose gates", "0.6", (decimal)Core.Ledger.SetupGates.FundamentalsCash, "SetupGates.FundamentalsCash"),
            new("Setup ledger's loose gates", "2", Core.Families.DipRule.RsiSessions, "DipRule.RsiSessions"),
            new("Setup ledger's loose gates", "20", (decimal)Core.Ledger.SetupGates.DipRsiUnder, "SetupGates.DipRsiUnder"),
            new("Setup ledger's loose gates", "1", (decimal)Core.Ledger.SetupGates.DipFallMoves, "SetupGates.DipFallMoves"),
            new("Setup ledger's loose gates", "3", Core.Ledger.LedgerReadings.DropSessions, "LedgerReadings.DropSessions"),
            new("Setup ledger's loose gates", "252", Core.Ledger.HeavyweightPaths.Cap, "HeavyweightPaths.Cap"),
            new("Setup ledger's loose gates", "6", Core.Ledger.BookSetups.QualityFloorInNine, "BookSetups.QualityFloorInNine"),
            new("Setup ledger's loose gates", "9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("Setup ledger's loose gates", "6", Core.Ledger.BookSetups.ImprovingBuyInNine, "BookSetups.ImprovingBuyInNine"),
            new("Setup ledger's loose gates", "9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("Setup ledger's loose gates", "5", Core.Ledger.BookSetups.ImprovingHoldInNine, "BookSetups.ImprovingHoldInNine"),
            new("Setup ledger's loose gates", "9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("Setup ledger's loose gates", "252", Core.Ledger.BookSetups.Cap, "BookSetups.Cap"),
            new("Setup ledger's history budget", "1.5", (decimal)Core.Ledger.SetupGates.BudgetGigabytes, "SetupGates.BudgetGigabytes"),
            new("Filings refresh", "10", (decimal)EquityBrief.Worker.Ledger.FilingsRefresher.Limit.TotalMinutes, "FilingsRefresher.Limit in minutes"),
            new("Filings refresh", "10", EquityBrief.Worker.Ledger.FilingsRefresher.DaysANight, "FilingsRefresher.DaysANight"),
            new("Filings refresh", "7", EquityBrief.Worker.Ledger.FilingsRefresher.FirstLookBack, "FilingsRefresher.FirstLookBack"),
            new("Filings refresh", "10", EquityBrief.Worker.Ledger.FilingsRefresher.RequestsASecond, "FilingsRefresher.RequestsASecond"),
            new("Filings refresh", "2015", Core.Ledger.FiledFacts.FirstPeriodEnd.Year, "FiledFacts.FirstPeriodEnd's year"),
            new("Insiders' trades", "90", Core.Insiders.InsiderReadings.WindowDays, "InsiderReadings.WindowDays"),
            new("Insiders' trades", "2023", Core.Insiders.InsiderReadings.PlanBoxFrom.Year, "InsiderReadings.PlanBoxFrom's year"),
            new("Insiders' trades", "365", Core.Insiders.InsiderView.YearDays, "InsiderView.YearDays"),
            new("Insiders' trades", "2018", SecEdgarInsiderDataSet.Span(SecEdgarInsiderDataSet.FirstQuarter).First.Year, "SecEdgarInsiderDataSet.FirstQuarter's year"),
            new("Insiders' trades", "10", EquityBrief.Worker.Insiders.InsiderTrades.RequestsASecond, "InsiderTrades.RequestsASecond"),
            new("Insiders' trades", "40", EquityBrief.Worker.Insiders.InsiderTrades.NamedDifferences, "InsiderTrades.NamedDifferences"),
            new("The tester's folds", "2022", Core.Loop.LoopFolds.FirstTestYear, "LoopFolds.FirstTestYear"),
            new("The tester's bar", "0.05", (decimal)Core.Loop.LoopGate.Level, "LoopGate.Level"),
            new("The tester's bar", "12", Core.Loop.LoopGate.RunsAYear, "LoopGate.RunsAYear"),
            new("The tester's bar", "63", Core.Returns.Blocks.Sessions, "Blocks.Sessions"),
            new("The tester's bar", "8", Core.Returns.Blocks.Floor, "Blocks.Floor"),
            new("The tester's bar", "24", Core.Loop.LoopGate.Enumerated, "LoopGate.Enumerated"),
            new("The tester's bar", "24", Core.Loop.LoopGate.Enumerated, "LoopGate.Enumerated, the draws past it"),
            new("The tester's fixed level", "0.05", (decimal)Core.Loop.LoopGate.Level, "LoopGate.Level"),
            new("The tester's fixed level", "12", Core.Loop.LoopGate.RunsAYear, "LoopGate.RunsAYear"),
            new("The tester's stability screen", "3", Core.Loop.LoopScreens.StableOf, "LoopScreens.StableOf"),
            new("The tester's stability screen", "5", Core.Loop.LoopScreens.StableIn, "LoopScreens.StableIn"),
            new("The tester's stability screen", "50", Core.Loop.LoopScreens.YearTrades, "LoopScreens.YearTrades"),
            new("The tester's stability screen", "12", Core.Loop.LoopScreens.YearMonths, "LoopScreens.YearMonths"),
            new("The tester's floors", "300", Core.Loop.LoopScreens.SwingTrades, "LoopScreens.SwingTrades"),
            new("The tester's floors", "36", Core.Loop.LoopScreens.BookMonths, "LoopScreens.BookMonths"),
            new("The tester's floors", "5", Core.Loop.LoopScreens.LeftOut, "LoopScreens.LeftOut"),
            new("The tester's floors", "300", EquityBrief.Worker.Sweep.FamilySweep.TradeFloor, "FamilySweep.TradeFloor, read in proportion"),
            new("The tester's floors", "6", EquityBrief.Worker.Sweep.FamilySweep.YearsBeating, "FamilySweep.YearsBeating, read in proportion"),
            new("The tester's floors", "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new("The exit menu", "31", Core.Loop.ExitMenu.Swing.Count, "ExitMenu.Swing's count"),
            new("The exit menu", "0.5", (decimal)Core.Loop.ExitMenu.BreakEvenRisks[0], "ExitMenu.BreakEvenRisks[0]"),
            new("The exit menu", "1", (decimal)Core.Loop.ExitMenu.BreakEvenRisks[1], "ExitMenu.BreakEvenRisks[1]"),
            new("The exit menu", "1.5", (decimal)Core.Loop.ExitMenu.BreakEvenRisks[2], "ExitMenu.BreakEvenRisks[2]"),
            new("The exit menu", "2", (decimal)Core.Loop.ExitMenu.BreakEvenRisks[3], "ExitMenu.BreakEvenRisks[3]"),
            new("The exit menu", "1.5", (decimal)Core.Loop.ExitMenu.TrailMoves[0], "ExitMenu.TrailMoves[0]"),
            new("The exit menu", "2", (decimal)Core.Loop.ExitMenu.TrailMoves[1], "ExitMenu.TrailMoves[1]"),
            new("The exit menu", "3", (decimal)Core.Loop.ExitMenu.TrailMoves[2], "ExitMenu.TrailMoves[2]"),
            new("The exit menu", "1", (decimal)Core.Loop.ExitMenu.TrailAfterRisks[1], "ExitMenu.TrailAfterRisks[1]"),
            new("The exit menu", "2", (decimal)Core.Loop.ExitMenu.TrailAfterRisks[2], "ExitMenu.TrailAfterRisks[2]"),
            new("The exit menu", "1.5", (decimal)Core.Loop.ExitMenu.TargetRisks[0], "ExitMenu.TargetRisks[0]"),
            new("The exit menu", "2", (decimal)Core.Loop.ExitMenu.TargetRisks[1], "ExitMenu.TargetRisks[1]"),
            new("The exit menu", "2.5", (decimal)Core.Loop.ExitMenu.TargetRisks[2], "ExitMenu.TargetRisks[2]"),
            new("The exit menu", "3", (decimal)Core.Loop.ExitMenu.TargetRisks[3], "ExitMenu.TargetRisks[3]"),
            new("The exit menu", "4", (decimal)Core.Loop.ExitMenu.TargetRisks[4], "ExitMenu.TargetRisks[4]"),
            new("The exit menu", "10", Core.Loop.ExitMenu.TimeSessions[0], "ExitMenu.TimeSessions[0]"),
            new("The exit menu", "20", Core.Loop.ExitMenu.TimeSessions[1], "ExitMenu.TimeSessions[1]"),
            new("The exit menu", "40", Core.Loop.ExitMenu.TimeSessions[2], "ExitMenu.TimeSessions[2]"),
            new("The exit menu", "0.5", (decimal)Core.Loop.ExitMenu.TimeRisks[1], "ExitMenu.TimeRisks[1]"),
            new("The exit menu", "2", (decimal)Core.Loop.ExitMenu.HalfTargetWhereTheTrailHasNone, "ExitMenu.HalfTargetWhereTheTrailHasNone"),
            new("The exit menu", "2", (decimal)Core.Loop.ExitMenu.HalfTrailMoves[0], "ExitMenu.HalfTrailMoves[0]"),
            new("The exit menu", "3", (decimal)Core.Loop.ExitMenu.HalfTrailMoves[1], "ExitMenu.HalfTrailMoves[1]"),
            new("The exit menu", "5", Core.Loop.ExitMenu.TimeStopSessions[0], "ExitMenu.TimeStopSessions[0]"),
            new("The exit menu", "10", Core.Loop.ExitMenu.TimeStopSessions[1], "ExitMenu.TimeStopSessions[1]"),
            new("The exit menu", "20", Core.Loop.ExitMenu.TimeStopSessions[2], "ExitMenu.TimeStopSessions[2]"),
            new("The exit menu", "1", (decimal)Core.Loop.ExitMenu.HalfBreakEvenRisk, "ExitMenu.HalfBreakEvenRisk"),
            new("The autopsy's proposals", "5", Worker.Loop.ExitProcedures.Proposals, "ExitProcedures.Proposals"),
            new("The autopsy's proposals", "300", Worker.Sweep.FamilySweep.TradeFloor, "FamilySweep.TradeFloor, read in proportion"),
            new("The autopsy's proposals", "6", Worker.Sweep.FamilySweep.YearsBeating, "FamilySweep.YearsBeating, read in proportion"),
            new("The autopsy's proposals", "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new("The conditions' search", "0.1", (decimal)Core.Loop.ConditionSearch.Cuts[0], "ConditionSearch.Cuts[0]"),
            new("The conditions' search", "0.9", (decimal)Core.Loop.ConditionSearch.Cuts[^1], "ConditionSearch.Cuts' last"),
            new("The conditions' search", "300", Worker.Sweep.FamilySweep.TradeFloor, "FamilySweep.TradeFloor, read in proportion"),
            new("The conditions' search", "5", Worker.Loop.ConditionProcedures.Proposals, "ConditionProcedures.Proposals"),
            new("Which readings go with winners", "2022", Core.Loop.LoopFolds.FirstTestYear, "LoopFolds.FirstTestYear"),
            new("Which readings go with winners", "30", Core.Ledger.ReadingLinks.YearFloor, "ReadingLinks.YearFloor"),
            new("Which readings go with winners", "199", Core.Ledger.ReadingLinks.Draws, "ReadingLinks.Draws, the arrangements read whole"),
            new("Which readings go with winners", "199", Core.Ledger.ReadingLinks.Draws, "ReadingLinks.Draws"),
            new("Which readings go with winners", "20261016", Core.Ledger.ReadingLinks.Seed, "ReadingLinks.Seed"),
            new("Which readings go with winners", "0.95", (decimal)Core.Ledger.ReadingLinks.Percentile, "ReadingLinks.Percentile"),
            new("The conditions' null", "199", Core.Loop.ConditionSearch.Shuffles, "ConditionSearch.Shuffles, the arrangements read whole"),
            new("The conditions' null", "199", Core.Loop.ConditionSearch.Shuffles, "ConditionSearch.Shuffles"),
            new("The conditions' null", "20261010", Core.Loop.ConditionSearch.Seed, "ConditionSearch.Seed"),
            new("The conditions' null", "0.95", (decimal)Core.Loop.ConditionSearch.NullQuantile, "ConditionSearch.NullQuantile"),
            new("The learned score's fit", "1", Core.Loop.RidgeScore.LookAhead.Count, "RidgeScore.LookAhead, counted"),
            new("The learned score's fit", "1", (decimal)Core.Loop.RidgeScore.RiskFloorMoves, "RidgeScore.RiskFloorMoves"),
            new("The learned score's fit", "0.01", (decimal)Core.Loop.RidgeScore.Clip, "RidgeScore.Clip"),
            new("The learned score's fit", "0.99", 1 - (decimal)Core.Loop.RidgeScore.Clip, "one less RidgeScore.Clip"),
            new("The learned score's fit", "10", (decimal)Core.Loop.RidgeScore.Lambda, "RidgeScore.Lambda"),
            new("The learned score's fit", "0.95", (decimal)Core.Loop.RidgeScore.Coverage, "RidgeScore.Coverage"),
            new("The learned score's fit", "10", Core.Loop.RidgeScore.RowsAWeight, "RidgeScore.RowsAWeight"),
            new("The learned score's fit", "100", Worker.Loop.TreeFit.Trees, "TreeFit.Trees"),
            new("The learned score's fit", "8", Worker.Loop.TreeFit.Leaves, "TreeFit.Leaves"),
            new("The learned score's fit", "50", Worker.Loop.TreeFit.LeafRows, "TreeFit.LeafRows"),
            new("The learned score's fit", "0.1", (decimal)Worker.Loop.TreeFit.Rate, "TreeFit.Rate"),
            new("The learned score's fit", "0.8", (decimal)Worker.Loop.TreeFit.Fraction, "TreeFit.Fraction"),
            new("The learned score's fit", "17", Worker.Loop.TreeFit.Seed, "TreeFit.Seed"),
            new("The learned score's proposals", "3", Worker.Loop.ScoreProcedures.LeftOff.Count, "ScoreProcedures.LeftOff, counted"),
            new("The learned score's proposals", "0.2", (decimal)Worker.Loop.ScoreProcedures.LeftOff[1]!.Value, "ScoreProcedures.LeftOff[1]"),
            new("The learned score's proposals", "0.4", (decimal)Worker.Loop.ScoreProcedures.LeftOff[2]!.Value, "ScoreProcedures.LeftOff[2]"),
            new("The exposure", "5", Core.Loop.RuleHooks.ExposureFull, "RuleHooks.ExposureFull"),
            new("The exposure", "2", Core.Loop.RuleHooks.ExposureHalf, "RuleHooks.ExposureHalf"),
            new("The exposure", "252", Core.Ledger.LedgerReadings.VixMedianSessions, "LedgerReadings.VixMedianSessions"),
            new("The ranking", "5", Core.Loop.RuleHooks.RankingPicks, "RuleHooks.RankingPicks"),
            new("The time limit and the cap a night", "252", Core.Loop.RuleHooks.LongestTimeLimit, "RuleHooks.LongestTimeLimit"),
            new("The time limit and the cap a night", "63", Core.Families.BreakoutRule.CapSessions, "BreakoutRule.CapSessions, the pullback's alike"),
            new("The time limit and the cap a night", "60", Core.Families.DriftRule.CapSessions, "DriftRule.CapSessions"),
            new("The time limit and the cap a night", "5", Core.Families.SetupFamilies.ListedANight, "SetupFamilies.ListedANight"),
            new("The buy range on a rule's plan", "0.5", (decimal)Core.Loop.BuyRanges.Ceilings[0], "BuyRanges.Ceilings"),
            new("The buy range on a rule's plan", "1", (decimal)Core.Loop.BuyRanges.Ceilings[1], "BuyRanges.Ceilings"),
            new("The buy range on a rule's plan", "1.5", (decimal)Core.Loop.BuyRanges.Ceilings[2], "BuyRanges.Ceilings"),
            new("The buy range on a rule's plan", "2", (decimal)Core.Loop.BuyRanges.Ceilings[3], "BuyRanges.Ceilings"),
            new("The buy range on a rule's plan", "1", (decimal)Core.Loop.BuyRanges.Floors[0]!.Value, "BuyRanges.Floors"),
            new("The buy range on a rule's plan", "2", (decimal)Core.Loop.BuyRanges.Floors[1]!.Value, "BuyRanges.Floors"),
            new("The buy range on a rule's plan", "2", Core.Loop.BuyRanges.OrderSessions, "BuyRanges.OrderSessions"),
            new("The scored years", "2019", Core.Sweep.SweepFigures.FirstYear, "SweepFigures.FirstYear"),
            new("The scored years", "2026", Core.Sweep.SweepFigures.FirstYear + Core.Sweep.SweepFigures.LeastYears - 1, "SweepFigures.FirstYear and LeastYears, the eighth"),
            new("The scored years", "2027", Core.Sweep.SweepFigures.FirstYear + Core.Sweep.SweepFigures.LeastYears, "SweepFigures.FirstYear and LeastYears, the ninth"),
            new("The scored years", "6", Core.Sweep.SweepMeasures.YearsBeating, "SweepMeasures.YearsBeating"),
            new("The scored years", "8", Core.Sweep.SweepFigures.LeastYears, "SweepFigures.LeastYears"),
            new("The scored years", "7", ((Core.Sweep.SweepMeasures.YearsBeating * (Core.Sweep.SweepFigures.LeastYears + 1)) + Core.Sweep.SweepFigures.LeastYears - 1) / Core.Sweep.SweepFigures.LeastYears, "SweepFigures.Share at nine years"),
            new("The scored years", "9", Core.Sweep.SweepFigures.LeastYears + 1, "SweepFigures.LeastYears, one more"),
            new("The scored years", "5", Worker.Sweep.SweepPlateau.YearsEitherMayWin, "SweepPlateau.YearsEitherMayWin"),
            new("The scored years", "8", Core.Sweep.SweepFigures.LeastYears, "SweepFigures.LeastYears, the plateau's"),
            new("The scored years", "22", Core.Sweep.SweepMeasures.BlockFloor, "SweepMeasures.BlockFloor"),
            new("The scored years", "30", Core.Sweep.SweepFigures.LeastBlocks - 1, "SweepFigures.LeastBlocks, the whole ones"),
            new("Choosing a version by its record", "126", Core.Loop.VersionChoices.Windows[0], "VersionChoices.Windows[0]"),
            new("Choosing a version by its record", "252", Core.Loop.VersionChoices.Windows[1], "VersionChoices.Windows[1]"),
            new("Choosing a version by its record", "504", Core.Loop.VersionChoices.Windows[2], "VersionChoices.Windows[2]"),
            new("Choosing a version by its record", "50", Core.Loop.VersionChoices.TradeFloor, "VersionChoices.TradeFloor"),
            new("Choosing a version by its record", "12", Core.Loop.VersionChoices.MonthFloor, "VersionChoices.MonthFloor"),
            new("The case for promotion's rule", "2019", Core.History.LongLedger.StandingFrom.Year, "LongLedger.StandingFrom's year, the long history judged from"),
            new("The case for promotion's rule", "50", Core.Loop.PromotionRule.Trades, "PromotionRule.Trades"),
            new("The case for promotion's rule", "12", Core.Loop.PromotionRule.Months, "PromotionRule.Months"),
            new("The combined paper account", "0.1", Core.Cards.PaperAccount.AccountCap, "PaperAccount.AccountCap"),
            new("The readings the operator chose", "252", Core.Ledger.LedgerReadings.RelativeStrengthSessions, "LedgerReadings.RelativeStrengthSessions"),
            new("The readings the operator chose", "21", Core.Ledger.LedgerReadings.ClusterSessions, "LedgerReadings.ClusterSessions"),
            new("The readings the operator chose", "21", Core.Ledger.LedgerReadings.RatingActionSessions, "LedgerReadings.RatingActionSessions"),
            new("The readings the operator chose", "30", Core.Ledger.LedgerReadings.RevisionDays, "LedgerReadings.RevisionDays"),
            new("Setups like a pick", "250", Core.Loop.SimilarSetups.Nearest, "SimilarSetups.Nearest"),
            new("Setups like a pick", "6", Core.Loop.SimilarSetups.Matched, "SimilarSetups.Matched"),
            new("Setups like a pick", "21", Core.Loop.SimilarSetups.TickerSessions, "SimilarSetups.TickerSessions"),
            new("Setups like a pick", "30", Core.Loop.SimilarSetups.Fewest, "SimilarSetups.Fewest"),
            new("Setups like a pick", "90", Core.Loop.SimilarSetups.IntervalPercent, "SimilarSetups.IntervalPercent"),
            new("Setups like a pick", "1.645", Math.Round((decimal)Core.Loop.SimilarSetups.Z, 3), "SimilarSetups.Z, to three places"),
            new("The live alarm", "0.05", (decimal)Core.Loop.LiveAlarm.Quantile, "LiveAlarm.Quantile"),
            new("The live alarm", "10,000", Core.Loop.LiveAlarm.Draws, "LiveAlarm.Draws"),
            new("The live alarm", "20261011", Core.Loop.LiveAlarm.Seed, "LiveAlarm.Seed"),
            new("The live alarm", "4", Core.Loop.LiveAlarm.WeeksABlock, "LiveAlarm.WeeksABlock"),
            new("The live alarm", "5", Core.Loop.LiveAlarm.FewestUnits, "LiveAlarm.FewestUnits"),
            new("The live alarm", "2", Core.Loop.LiveAlarm.Running, "LiveAlarm.Running"),
            new("The monthly run", "0.5", (decimal)EquityBrief.Worker.Ledger.SetupLedger.RebuildShortfallShare * 100, "SetupLedger.RebuildShortfallShare in per cent"),
            new("The monthly run", "10", EquityBrief.Worker.Ledger.SetupLedger.RebuildShortfallFloor, "SetupLedger.RebuildShortfallFloor"),
            new("The monthly run", "10", Core.Configuration.MonthlyHours.Opens.Hour - 12, "MonthlyHours.Opens, the hour after noon"),
            new("The monthly run", "8", Core.Configuration.MonthlyHours.Closes.Hour, "MonthlyHours.Closes's hour"),
            new("The monthly run", "08", Core.Configuration.MonthlyHours.ProofEnds.Hour, "MonthlyHours.ProofEnds's hour"),
            new("The monthly run", "15", Core.Configuration.MonthlyHours.ProofEnds.Minute, "MonthlyHours.ProofEnds's minute"),
            new("The monthly run", "8", Core.Configuration.MonthlyHours.Closes.Hour, "MonthlyHours.Closes's hour"),
            new("The monthly run", "10", Core.Configuration.MonthlyHours.LabellingStarts.Hour, "MonthlyHours.LabellingStarts's hour"),
            new("The monthly run", "00", Core.Configuration.MonthlyHours.LabellingStarts.Minute, "MonthlyHours.LabellingStarts's minute"),
            new("The monthly run", "6", null, "the scheduler's own limit for the task, which tools/register-tasks sets", () => Corpus.Read("tools/register-tasks").Contains("$six = New-TimeSpan -Days 6", StringComparison.Ordinal)),
            new("The monthly run's housekeeping asks", "220", EquityBrief.Worker.Quarters.QuarterFetcher.MonthlyFilerAsks, "QuarterFetcher.MonthlyFilerAsks"),
            new("The monthly run's housekeeping asks", "11", EquityBrief.Worker.Quarters.QuarterFetcher.WeightOfAnAsk, "QuarterFetcher.WeightOfAnAsk"),
            new("The fundamentals-first family", "1.0", (decimal)Core.Families.FundamentalsRule.Provisional.CashFloor, "FundamentalsRule.Provisional.CashFloor"),
            new("The fundamentals-first family", "63", Worker.Indices.IndexNightRead.PullbackCap, "IndexNightRead.PullbackCap"),
            new("The fundamentals-first family", "5", Core.Families.SetupFamilies.ListedANight, "SetupFamilies.ListedANight"),
            new("The fundamentals-first search", "27", Core.Families.FundamentalsRule.Grid.Count, "FundamentalsRule.Grid, counted"),
            new("The fundamentals-first search", "5", (decimal)Core.Families.FundamentalsRule.GrowthFloors[1] * 100, "FundamentalsRule.GrowthFloors[1] in per cent"),
            new("The fundamentals-first search", "10", (decimal)Core.Families.FundamentalsRule.GrowthFloors[2] * 100, "FundamentalsRule.GrowthFloors[2] in per cent"),
            new("The fundamentals-first search", "0.8", (decimal)Core.Families.FundamentalsRule.CashFloors[0], "FundamentalsRule.CashFloors[0]"),
            new("The fundamentals-first search", "1.0", (decimal)Core.Families.FundamentalsRule.CashFloors[1], "FundamentalsRule.CashFloors[1]"),
            new("The fundamentals-first search", "1.2", (decimal)Core.Families.FundamentalsRule.CashFloors[2], "FundamentalsRule.CashFloors[2]"),
            new("The fundamentals-first search", "5", Core.Families.SetupFamilies.ListedANight, "SetupFamilies.ListedANight"),
            new("The fundamentals-first search", "300", Worker.Sweep.FamilySweep.TradeFloor, "FamilySweep.TradeFloor"),
            new("The fundamentals-first search", "6", Worker.Sweep.FamilySweep.YearsBeating, "FamilySweep.YearsBeating"),
            new("The fundamentals-first search", "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new("The fundamentals-first search", "2", Worker.Sweep.SweepIdeas.RecentYearsBetter, "SweepIdeas.RecentYearsBetter"),
            new("The fundamentals-first search", "3", Worker.Sweep.SweepIdeas.RecentYears, "SweepIdeas.RecentYears"),
            new("The fundamentals-first search", "3.6", Math.Round((decimal)Worker.Loop.FundamentalsSearch.Luck(Core.Families.FundamentalsRule.Grid.Count), 1), "FundamentalsSearch.Luck over the grid, to one place"),
            new("The fundamentals-first search", "27", Core.Families.FundamentalsRule.Grid.Count, "FundamentalsRule.Grid, counted"),
            // The short-term dip's provisional rule, 22.1, the figures in the row's order.
            new("The short-term dip", "200", Core.Families.DipRule.TrendSessions, "DipRule.TrendSessions"),
            new("The short-term dip", "200", Core.Families.DipRule.TrendSessions, "DipRule.TrendSessions"),
            new("The short-term dip", "2", Core.Families.DipRule.RsiSessions, "DipRule.RsiSessions"),
            new("The short-term dip", "10", (decimal)Core.Families.DipRule.Provisional.RsiUnder, "DipRule.Provisional.RsiUnder"),
            new("The short-term dip", "3", Core.Families.DipRule.Provisional.DropSessions, "DipRule.Provisional.DropSessions"),
            new("The short-term dip", "4", (decimal)Core.Families.DipRule.Provisional.StopMoves, "DipRule.Provisional.StopMoves"),
            new("The short-term dip", "5", Core.Families.DipRule.Provisional.ExitAverage, "DipRule.Provisional.ExitAverage"),
            new("The short-term dip", "10", Core.Families.DipRule.Provisional.TimeLimit, "DipRule.Provisional.TimeLimit"),
            new("The short-term dip", "5", Core.Families.SetupFamilies.ListedANight, "SetupFamilies.ListedANight"),
            new("The short-term dip", "2", Core.Families.DipRule.RsiSessions, "DipRule.RsiSessions"),
            new("The short-term dip's sweep grid", "2", Core.Families.DipRule.RsiSessions, "DipRule.RsiSessions"),
            new("The short-term dip's sweep grid", "5", (decimal)IndexSweepRunner.DipDrops[0], "IndexSweepRunner.DipDrops[0]"),
            new("The short-term dip's sweep grid", "10", (decimal)IndexSweepRunner.DipDrops[1], "IndexSweepRunner.DipDrops[1]"),
            new("The short-term dip's sweep grid", "15", (decimal)IndexSweepRunner.DipDrops[2], "IndexSweepRunner.DipDrops[2]"),
            new("The short-term dip's sweep grid", "3", IndexSweepRunner.DipDropSessions, "IndexSweepRunner.DipDropSessions"),
            new("The short-term dip's sweep grid", "2", (decimal)-IndexSweepRunner.DipDrops[3], "IndexSweepRunner.DipDrops[3] in moves"),
            new("The short-term dip's sweep grid", "3", (decimal)-IndexSweepRunner.DipDrops[4], "IndexSweepRunner.DipDrops[4] in moves"),
            new("The short-term dip's sweep grid", "4", (decimal)-IndexSweepRunner.DipDrops[5], "IndexSweepRunner.DipDrops[5] in moves"),
            new("The short-term dip's sweep grid", "200", (decimal)IndexSweepRunner.DipTrends[0], "IndexSweepRunner.DipTrends[0]"),
            new("The short-term dip's sweep grid", "50", (decimal)IndexSweepRunner.DipTrends[1], "IndexSweepRunner.DipTrends[1]"),
            new("The short-term dip's sweep grid", "200", (decimal)IndexSweepRunner.DipTrends[0], "IndexSweepRunner.DipTrends[0]"),
            new("The short-term dip's sweep grid", "5", (decimal)IndexSweepRunner.DipExitAverage, "IndexSweepRunner.DipExitAverage"),
            new("The short-term dip's sweep grid", "2", Core.Families.DipRule.RsiSessions, "DipRule.RsiSessions"),
            new("The short-term dip's sweep grid", "65", (decimal)IndexSweepRunner.DipExitRsi, "IndexSweepRunner.DipExitRsi"),
            new("The short-term dip's sweep grid", "5", IndexSweepRunner.DipLimits[0], "IndexSweepRunner.DipLimits[0]"),
            new("The short-term dip's sweep grid", "7", IndexSweepRunner.DipLimits[1], "IndexSweepRunner.DipLimits[1]"),
            new("The short-term dip's sweep grid", "10", IndexSweepRunner.DipLimits[2], "IndexSweepRunner.DipLimits[2]"),
            new("The short-term dip's sweep grid", "3", (decimal)IndexSweepRunner.DipStops[0], "IndexSweepRunner.DipStops[0]"),
            new("The short-term dip's sweep grid", "4", (decimal)IndexSweepRunner.DipStops[1], "IndexSweepRunner.DipStops[1]"),
            new("The short-term dip's sweep grid", "0.35", (decimal)IndexSweepRunner.OwnBreadthFloors[0], "IndexSweepRunner.OwnBreadthFloors[0]"),
            new("The short-term dip's sweep grid", "0.40", (decimal)IndexSweepRunner.OwnBreadthFloors[1], "IndexSweepRunner.OwnBreadthFloors[1]"),
            new("The short-term dip's sweep grid", "0.45", (decimal)IndexSweepRunner.OwnBreadthFloors[2], "IndexSweepRunner.OwnBreadthFloors[2]"),
            new("The short-term dip's sweep grid", "0.50", (decimal)IndexSweepRunner.OwnBreadthFloors[3], "IndexSweepRunner.OwnBreadthFloors[3]"),
            new("The short-term dip's sweep grid", "0.45", (decimal)IndexSweepRunner.LargeBreadthFloor, "IndexSweepRunner.LargeBreadthFloor"),
            new("The short-term dip's sweep grid", "200", IndexSweepRunner.FundTrendSessions, "IndexSweepRunner.FundTrendSessions"),
            new("The short-term dip's sweep grid", "252", IndexSweepRunner.VixMedianSessions, "IndexSweepRunner.VixMedianSessions"),
            new("The short-term dip's sweep grid", "10", SweepDials.Settings, "SweepDials.Settings"),
            new("The short-term dip's sweep grid", "3", (decimal)IndexSweepRunner.DipLargestSessionMoves, "IndexSweepRunner.DipLargestSessionMoves"),
            new("The short-term dip's sweep grid", "1.5", (decimal)IndexSweepRunner.DipDropVolume, "IndexSweepRunner.DipDropVolume"),
            new("The short-term dip's sweep grid", "50", IndexSweepRunner.DipVolumeSessions, "IndexSweepRunner.DipVolumeSessions"),
            new("The short-term dip's sweep grid", "6", SweepIdeas.YearsBetter, "SweepIdeas.YearsBetter"),
            new("The short-term dip's sweep grid", "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new("The short-term dip's sweep grid", "2", SweepIdeas.RecentYearsBetter, "SweepIdeas.RecentYearsBetter"),
            new("The short-term dip's sweep grid", "3", SweepIdeas.RecentYears, "SweepIdeas.RecentYears"),
            new("The short-term dip's sweep grid", "6", SweepDials.KeptOn, "SweepDials.KeptOn"),
            new("The short-term dip's sweep grid", "10", SweepDials.Settings, "SweepDials.Settings"),
            new("The short-term dip's sweep grid", "5", FamilySweep.PerNight, "FamilySweep.PerNight"),
            // 22.8's fundamentals scorecard, the figures in the row's order.
            new("The fundamentals scorecard's numbers","9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("The fundamentals scorecard's numbers","170", Core.Ledger.FiledFacts.SixMonthsFewest, "FiledFacts.SixMonthsFewest"),
            new("The fundamentals scorecard's numbers","195", Core.Ledger.FiledFacts.SixMonthsMost, "FiledFacts.SixMonthsMost"),
            new("The fundamentals scorecard's numbers","7", Core.Ledger.FundamentalScorecard.Checks - Core.Ledger.FundamentalScorecard.NotForFinancials.Count, "the checks less FundamentalScorecard.NotForFinancials"),
            new("The fundamentals scorecard's numbers","8", Core.Ledger.FundamentalScorecard.StrongInNine, "FundamentalScorecard.StrongInNine"),
            new("The fundamentals scorecard's numbers","9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("The fundamentals scorecard's numbers","5", Core.Ledger.FundamentalScorecard.MixedInNine, "FundamentalScorecard.MixedInNine"),
            new("The fundamentals scorecard's numbers","9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("The fundamentals scorecard's numbers","5", Core.Ledger.FundamentalScorecard.FewestRead, "FundamentalScorecard.FewestRead"),
            new("The fundamentals scorecard's numbers","0.02", (decimal)Core.Ledger.FundamentalScorecard.ShareTolerance, "FundamentalScorecard.ShareTolerance"),
            new("The fundamentals scorecard's numbers","45", Core.Ledger.FundamentalScorecard.CountYearWithin, "FundamentalScorecard.CountYearWithin"),
            new("The fundamentals scorecard's numbers","1.4", (decimal)Core.Ledger.FundamentalScorecard.SplitStep, "FundamentalScorecard.SplitStep"),
            new("The fundamentals scorecard's numbers","5", Core.Ledger.StoredSplits.WithinDays, "StoredSplits.WithinDays"),
            new("The fundamentals scorecard's numbers","0.10", (decimal)Core.Ledger.StoredSplits.RatioWithin, "StoredSplits.RatioWithin"),
            new("The fundamentals scorecard's numbers","3", EquityBrief.Worker.Fundamentals.FundamentalScorer.IndustryFewest, "FundamentalScorer.IndustryFewest"),
            new("The fundamentals scorecard's numbers", "45", EquityBrief.Worker.Fundamentals.FundamentalScorer.NewerAfter, "FundamentalScorer.NewerAfter"),
            // 22.9's Quality at a fair price, the figures in the row's order.
            new("Quality at a fair price's starting settings", "7", Core.Families.QualityRule.Starting.ScoreFloorInNine, "QualityRule.Starting.ScoreFloorInNine"),
            new("Quality at a fair price's starting settings", "9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("Quality at a fair price's starting settings", "0.5", (decimal)Core.Families.QualityRule.MedianPlace, "QualityRule.MedianPlace"),
            new("Quality at a fair price's starting settings", "12", Core.Ledger.ValuationReading.Quarters, "ValuationReading.Quarters"),
            new("Quality at a fair price's starting settings", "10", Core.Families.QualityRule.Starting.Holdings, "QualityRule.Starting.Holdings"),
            // 22.13's Fundamentals family, the figures in the row's order.
            new("The Fundamentals family's starting settings", "8", Core.Families.ImprovingRule.Starting.BuyInNine, "ImprovingRule.Starting.BuyInNine"),
            new("The Fundamentals family's starting settings", "9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("The Fundamentals family's starting settings", "7", Core.Families.ImprovingRule.Starting.HoldInNine, "ImprovingRule.Starting.HoldInNine"),
            new("The Fundamentals family's starting settings", "9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("The Fundamentals family's starting settings", "7", Core.Families.ImprovingRule.Starting.HoldInNine, "ImprovingRule.Starting.HoldInNine"),
            new("The Fundamentals family's starting settings", "126", Core.Families.ImprovingRule.Starting.Sessions, "ImprovingRule.Starting.Sessions"),
            new("The Fundamentals family's starting settings", "63", Core.Families.ImprovingRule.FlagSessions, "ImprovingRule.FlagSessions"),
            // 22.14's history test, the figures in the row's order.
            new("The Fundamentals family's history test", "144", Core.Families.ImprovingGrid.Settings.Count, "ImprovingGrid.Settings' count"),
            new("The Fundamentals family's history test", "7", Core.Families.ImprovingGrid.BuyLevels[0], "ImprovingGrid.BuyLevels[0]"),
            new("The Fundamentals family's history test", "8", Core.Families.ImprovingGrid.BuyLevels[1], "ImprovingGrid.BuyLevels[1]"),
            new("The Fundamentals family's history test", "9", Core.Families.ImprovingGrid.BuyLevels[2], "ImprovingGrid.BuyLevels[2]"),
            new("The Fundamentals family's history test", "9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("The Fundamentals family's history test", "6", Core.Families.ImprovingGrid.HoldLevels[0], "ImprovingGrid.HoldLevels[0]"),
            new("The Fundamentals family's history test", "7", Core.Families.ImprovingGrid.HoldLevels[1], "ImprovingGrid.HoldLevels[1]"),
            new("The Fundamentals family's history test", "9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("The Fundamentals family's history test", "63", Core.Families.ImprovingGrid.SessionLevels[0], "ImprovingGrid.SessionLevels[0]"),
            new("The Fundamentals family's history test", "126", Core.Families.ImprovingGrid.SessionLevels[1], "ImprovingGrid.SessionLevels[1]"),
            new("The Fundamentals family's history test", "252", Core.Families.ImprovingGrid.SessionLevels[2], "ImprovingGrid.SessionLevels[2]"),
            new("The Fundamentals family's history test", "48", Core.Families.QualityRule.MonthsHeldFloor, "QualityRule.MonthsHeldFloor"),
            new("The Fundamentals family's history test", "6", Core.Families.QualityRule.YearsAboveFloor, "QualityRule.YearsAboveFloor"),
            new("The Fundamentals family's history test", "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new("The Fundamentals family's history test", "2020", IndexSweepRunner.ImprovingNamedYears[0], "IndexSweepRunner.ImprovingNamedYears[0]"),
            new("The Fundamentals family's history test", "2022", IndexSweepRunner.ImprovingNamedYears[1], "IndexSweepRunner.ImprovingNamedYears[1]"),
            new("The Fundamentals family's history test", "2025", IndexSweepRunner.ImprovingNamedYears[2], "IndexSweepRunner.ImprovingNamedYears[2]"),
            new("The Fundamentals family's history test", "2026", IndexSweepRunner.ImprovingNamedYears[3], "IndexSweepRunner.ImprovingNamedYears[3]"),
            new("The Fundamentals family's history test", "5", Worker.Sweep.FamilySweep.LargestLeftOut, "FamilySweep.LargestLeftOut"),
            new("The Fundamentals family's history test", "144", Core.Families.ImprovingGrid.Settings.Count, "ImprovingGrid.Settings' count"),
            // 22.10's history test, the figures in the row's order.
            new("Quality at a fair price's history test", "72", Core.Families.QualityRule.Grid.Count, "QualityRule.Grid's settings"),
            new("Quality at a fair price's history test", "6", Core.Families.QualityRule.Floors[0], "QualityRule.Floors[0]"),
            new("Quality at a fair price's history test", "7", Core.Families.QualityRule.Floors[1], "QualityRule.Floors[1]"),
            new("Quality at a fair price's history test", "8", Core.Families.QualityRule.Floors[2], "QualityRule.Floors[2]"),
            new("Quality at a fair price's history test", "9", Core.Ledger.FundamentalScorecard.Checks, "FundamentalScorecard.Checks"),
            new("Quality at a fair price's history test", "12", Core.Ledger.ValuationReading.Quarters, "ValuationReading.Quarters"),
            new("Quality at a fair price's history test", "200", Worker.Sweep.QualityLay.TrendSessions, "QualityLay.TrendSessions"),
            new("Quality at a fair price's history test", "10", Core.Families.QualityRule.Books[0], "QualityRule.Books[0]"),
            new("Quality at a fair price's history test", "20", Core.Families.QualityRule.Books[1], "QualityRule.Books[1]"),
            new("Quality at a fair price's history test", "48", Core.Families.QualityRule.MonthsHeldFloor, "QualityRule.MonthsHeldFloor"),
            new("Quality at a fair price's history test", "6", Core.Families.QualityRule.YearsAboveFloor, "QualityRule.YearsAboveFloor"),
            new("Quality at a fair price's history test", "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new("Quality at a fair price's history test", "2020", IndexSweepRunner.QualityNamedYears[0], "IndexSweepRunner.QualityNamedYears[0]"),
            new("Quality at a fair price's history test", "2022", IndexSweepRunner.QualityNamedYears[1], "IndexSweepRunner.QualityNamedYears[1]"),
            new("Quality at a fair price's history test", "2025", IndexSweepRunner.QualityNamedYears[2], "IndexSweepRunner.QualityNamedYears[2]"),
            new("Quality at a fair price's history test", "2026", IndexSweepRunner.QualityNamedYears[3], "IndexSweepRunner.QualityNamedYears[3]"),
            new("Quality at a fair price's history test", "5", Worker.Sweep.FamilySweep.LargestLeftOut, "FamilySweep.LargestLeftOut"),
            new("Quality at a fair price's history test", "72", Core.Families.QualityRule.Grid.Count, "QualityRule.Grid's settings"),
            new("Stretch mark", "95", (decimal)Math.Round(Core.Cards.RuleStretch.Share * 100), "RuleStretch.Share in per cent"),
            new("Stretch mark", "30", Core.Cards.RuleStretch.CompletedStretchesFloor, "RuleStretch.CompletedStretchesFloor"),
            new("Stretch mark", "504", Core.Cards.RuleStretch.SessionsFloor, "RuleStretch.SessionsFloor"),
            new("Bar history kept", "1", BarFetcher.RetentionYears, "BarFetcher.RetentionYears"),
            new("Backfill", "5", Backfill.RetryNights, "Backfill.RetryNights"),
            new("Backfill", "7", Backfill.WeeklyRetryDays, "Backfill.WeeklyRetryDays"),
            new("Level window", "60", VolumeProfileSeries.Window, "VolumeProfileSeries.Window"),
            new("Swing lookback", "3", SwingSeries.Lookback, "SwingSeries.Lookback"),
            new("Tranches, exits", "3", LadderSeries.MostTranches, "LadderSeries.MostTranches"),
            new("Tranches, exits", "5", LadderSeries.MostExits, "LadderSeries.MostExits"),
            new("Earnings horizon", "20", ShortlistSeries.EarningsHorizonSessions, "ShortlistSeries.EarningsHorizonSessions"),
            new("List display", "20", SinglePageApp.TonightDrawn, "SinglePageApp.TonightDrawn"),
            new("Research passes per name per open", "1", null, "a count the runner keeps by refusing a second pass on the same day, which no constant holds", () => FixtureExpectations.Reach.Covers(Scope.LimitsTable, "Research passes per name per open")),
            new("Research staleness triggers", "90", Staleness.BaselineDays, "Staleness.BaselineDays"),
            new("Spend cap", "10", SpendCaps.DefaultDay, "SpendCaps.DefaultDay"),
            new("Spend cap", "50", SpendCaps.DefaultMonth, "SpendCaps.DefaultMonth"),
            new("Section trial", "3", ShippedTrialReports(), "the shipped EquityBrief:Models:Research:Trial:Reports"),
            new("Section review", "3", ShippedTrialReports(ResearchLane.ReviewField), "the shipped EquityBrief:Models:Research:Review:Reports"),
            new("Report rates", "20", EquityBrief.Web.Marks.ReportsView.RateWindow, "ReportsView.RateWindow"),
            new("Report rates", "20", EquityBrief.Web.Marks.ReportsView.RateWindow, "ReportsView.RateWindow, for the two cases' count"),
            new("Paid model retirement warning", "30", ModelProfiles.RetirementWarningDays, "ModelProfiles.RetirementWarningDays"),
            new("News labelling window", "30", Worker.News.NewsLabeller.WindowDays, "NewsLabeller.WindowDays"),
            new("News labelling window", "8,000", Core.News.NewsInstruction.TextCharacters, "NewsInstruction.TextCharacters"),
            new("Whose news a story is", "600", Core.News.StoryMatch.Opening, "StoryMatch.Opening"),
            new("Whose news a story is", "1,500", Core.News.NewsInstruction.SentCharacters, "NewsInstruction.SentCharacters"),
            new("Whose news a story is", "160", Core.News.NewsInstruction.SaysCharacters, "NewsInstruction.SaysCharacters"),
            new("Whose news a story is", "5,000", Core.News.AnalystInstruction.SentCharacters, "AnalystInstruction.SentCharacters"),
            new("Whose news a story is", "20", Core.News.NewsTestResult.OneIn, "NewsTestResult.OneIn"),
            new("News labeller time limit", "20", Worker.News.NewsLimits.DefaultTimeLimitMinutes, "NewsLimits.DefaultTimeLimitMinutes"),
            new("News labeller month limit", "5", Worker.News.NewsLimits.DefaultMonthLimit, "NewsLimits.DefaultMonthLimit"),
            // The local run's reading settings, 20.1.
            new("Local reading's settings", "0", (decimal)Core.Releases.ReadingSettings.Temperature, "ReadingSettings.Temperature"),
            new("Local reading's settings", "20261018", Core.Releases.ReadingSettings.Seed, "ReadingSettings.Seed"),
            new("Local reading's settings", "256", Core.Releases.ReadingSettings.AnswerTokens, "ReadingSettings.AnswerTokens"),
            new("Local reading's settings", "1", Core.Releases.ReadingSettings.AskedAgain, "ReadingSettings.AskedAgain"),
            // From 20.3 the days a slot reads and the late slot's start a night reads by.
            new("Local reading's settings", "7", Worker.Local.LocalRun.SlotReadsDays, "LocalRun.SlotReadsDays"),
            new("Local reading's settings", "21", Core.Releases.LocalSlots.LateStart.Hour, "LocalSlots.LateStart's hour"),
            new("Local reading's settings", "40", Core.Releases.LocalSlots.LateStart.Minute, "LocalSlots.LateStart's minute"),
            // From the 20.3 correction of 2026-10-22 the fit of a release past the model's window.
            new("Local reading's settings", "1,024", Core.Releases.ReleaseFit.Margin, "ReleaseFit.Margin"),
            new("Local reading's settings", "3", Core.Releases.ReleaseFit.Cuts, "ReleaseFit.Cuts"),
            // The release fetch's settings, 20.2.
            new("Release fetch's settings", "10", Worker.Local.ReleaseFetch.DaysASlot, "ReleaseFetch.DaysASlot"),
            new("Release fetch's settings", "7", Worker.Local.ReleaseFetch.FirstLookBack, "ReleaseFetch.FirstLookBack"),
            new("Release fetch's settings", "10", Worker.Local.ReleaseFetch.CurrentPages, "ReleaseFetch.CurrentPages"),
            new("Release fetch's settings", "100", Core.Releases.ResultsReleases.CurrentPageSize, "ResultsReleases.CurrentPageSize"),
            new("Release fetch's settings", "10", Worker.Local.ReleaseFetch.RequestsASecond, "ReleaseFetch.RequestsASecond"),
            new("Release fetch's settings", "12", Worker.Local.ReleaseFetch.MonthsBefore, "ReleaseFetch.MonthsBefore"),
            // The release reading's samples, 20.3.
            new("Release reading's samples", "200", Core.Releases.ReleaseSamples.ProbeCount, "ReleaseSamples.ProbeCount"),
            new("Release reading's samples", "100", Core.Releases.ReleaseSamples.ReferenceCount, "ReleaseSamples.ReferenceCount"),
            new("Release reading's samples", "20261018", Core.Releases.ReleaseSamples.Seed, "ReleaseSamples.Seed"),
            new("Release reading's samples", "2026", Core.Releases.ReleaseSamples.Before.Year, "ReleaseSamples.Before's year"),
            // The ledger's release readings' window, 20.8.
            new("Ledger's release readings' window", "95", Core.Ledger.LedgerReleases.WindowDays, "LedgerReleases.WindowDays"),
            new("Live quotes a day", "500", Core.Quotes.QuoteLimits.DailyCap, "QuoteLimits.DailyCap"),
            new("Quote interval", "5", Core.Quotes.QuoteLimits.IntervalMinutes, "QuoteLimits.IntervalMinutes"),
            // The analysts' asks of Yahoo, 20.13.
            new("Analyst asks a day", "100", Core.Analysts.AnalystLimits.DailyCap, "AnalystLimits.DailyCap"),
            new("Analyst ask interval", "10", Core.Analysts.AnalystLimits.AskAgainMinutes, "AnalystLimits.AskAgainMinutes"),
            new("TipRanks press wait", "15", Core.Analysts.AnalystLimits.RatingsWaitDays, "AnalystLimits.RatingsWaitDays"),
            // The new readings' sources, 21.6.
            new("The ratings refresh", "80", Core.Analysts.AnalystLimits.RefreshCap, "AnalystLimits.RefreshCap"),
            new("The ratings refresh", "100", Core.Analysts.AnalystLimits.DailyCap, "AnalystLimits.DailyCap"),
            new("The ratings refresh", "20", Core.Analysts.AnalystLimits.RefreshReserve, "AnalystLimits.RefreshReserve"),
            new("The ratings refresh", "3", Worker.Analysts.RatingsRefresh.FailuresInARow, "RatingsRefresh.FailuresInARow"),
            new("The ratings refresh", "2", (decimal)Worker.Analysts.RatingsRefresh.Between.TotalSeconds, "RatingsRefresh.Between in seconds"),
            new("The night's estimate trends", "50", Core.Providers.EstimateTrends.PageSymbols, "EstimateTrends.PageSymbols"),
            new("The night's estimate trends", "1", Core.Providers.ProviderWeights.EstimateTrends, "ProviderWeights.EstimateTrends"),
            new("FINRA's short interest", "500", Core.Providers.ShortInterests.SymbolsARequest, "ShortInterests.SymbolsARequest"),
            new("FINRA's short interest", "5,000", Core.Providers.ShortInterests.RecordsAnAnswer, "ShortInterests.RecordsAnAnswer"),
            new("FINRA's short interest", "45", Worker.Shorts.ShortInterestReader.FirstLookBackDays, "ShortInterestReader.FirstLookBackDays"),
            new("FINRA's short interest", "2", Worker.Ledger.SetupLedger.ShortInterestSettlementsRead, "SetupLedger.ShortInterestSettlementsRead"),
            new("The AI stock picker's facts", "24.3", null, Checkpoint, () => Landed("24.3")),
            new("The AI stock picker's facts", "5", Core.Judge.JudgeFacts.MidSizeFrom / 1_000_000_000m, "JudgeFacts.MidSizeFrom in billions"),
            new("The AI stock picker's facts", "20", Core.Judge.JudgeFacts.LargeFrom / 1_000_000_000m, "JudgeFacts.LargeFrom in billions"),
            new("The AI stock picker's facts", "200", Core.Judge.JudgeFacts.VeryLargeFrom / 1_000_000_000m, "JudgeFacts.VeryLargeFrom in billions"),
            new("The AI stock picker's facts", "252", Core.Judge.JudgeFacts.YearSessions, "JudgeFacts.YearSessions"),
            new("The AI stock picker's facts", "21", Core.Judge.JudgeFacts.MonthSessions, "JudgeFacts.MonthSessions"),
            new("The AI stock picker's facts", "30", Core.Judge.JudgeFacts.NewsDays, "JudgeFacts.NewsDays"),
            new("The naming test", "24.3", null, Checkpoint, () => Landed("24.3")),
            new("The naming test", "100",Core.Judge.JudgeNaming.SampleSize, "JudgeNaming.SampleSize"),
            new("The naming test", "2", Core.Judge.JudgeNaming.MostNamed, "JudgeNaming.MostNamed"),
            new("The naming test", "100", Core.Judge.JudgeNaming.Hundred, "JudgeNaming.Hundred"),
            new("The naming test", "5", EquityBrief.Worker.Judge.JudgeNamingTest.MostRefused, "JudgeNamingTest.MostRefused"),
            new("The naming test", "100", Core.Judge.JudgeNaming.Hundred, "JudgeNaming.Hundred"),
            new("The AI stock picker's menu", "24.4", null, Checkpoint, () => Landed("24.4")),
            new("The AI stock picker's menu", "5", Core.Judge.JudgeMenu.Holds[0].Sessions, "JudgeMenu.Holds, a week's sessions"),
            new("The AI stock picker's menu", "10", Core.Judge.JudgeMenu.Holds[1].Sessions, "JudgeMenu.Holds, two weeks' sessions"),
            new("The AI stock picker's menu", "20", Core.Judge.JudgeMenu.Holds[2].Sessions, "JudgeMenu.Holds, four weeks' sessions"),
            new("The AI stock picker's menu", "63", Core.Judge.JudgeMenu.Holds[3].Sessions, "JudgeMenu.Holds, three months' sessions"),
            new("The AI stock picker's menu", "1", (decimal)Core.Judge.JudgeMenu.Holds[0].StopMoves, "JudgeMenu.Holds, a week's stop in typical moves"),
            new("The AI stock picker's menu", "1.5", (decimal)Core.Judge.JudgeMenu.Holds[1].StopMoves, "JudgeMenu.Holds, two weeks' stop in typical moves"),
            new("The AI stock picker's menu", "2", (decimal)Core.Judge.JudgeMenu.Holds[2].StopMoves, "JudgeMenu.Holds, four weeks' stop in typical moves"),
            new("The AI stock picker's menu", "3", (decimal)Core.Judge.JudgeMenu.Holds[3].StopMoves, "JudgeMenu.Holds, three months' stop in typical moves"),
            new("The AI stock picker's menu", "2", Core.Judge.JudgeMenu.TargetRisks, "JudgeMenu.TargetRisks"),
            new("The AI stock picker's menu", "2", EquityBrief.Worker.Judge.JudgePicker.Attempts, "JudgePicker.Attempts"),
            new("The AI stock picker's menu", "24.24", null, Checkpoint, () => Landed("24.24")),
            // From 24.24 the picker within each index.
            new("The AI stock picker within each index", "24.24", null, Checkpoint, () => Landed("24.24")),
            new("The AI stock picker within each index", "10", Core.Judge.JudgeFacts.Tenths, "JudgeFacts.Tenths"),
            new("The AI stock picker within each index", "50", Core.Judge.JudgePrompt.BatchSize, "JudgePrompt.BatchSize"),
            new("The AI stock picker within each index", "16", Core.Judge.JudgePrompt.SheetsPerAsk, "JudgePrompt.SheetsPerAsk"),
            new("The AI stock picker within each index", "4", Core.Judge.JudgePrompt.QuarterOf, "JudgePrompt.QuarterOf"),
            new("The AI stock picker within each index", "5", Core.Judge.JudgePrompt.MostPicks, "JudgePrompt.MostPicks, the cap"),
            new("The AI stock picker within each index", "5", Core.Judge.JudgePrompt.MostPicks, "JudgePrompt.MostPicks, the name a fixed 5"),
            new("The AI stock picker within each index", "5", Core.Judge.JudgePrompt.MostPicks, "JudgePrompt.MostPicks, the first 5 it takes"),
            new("The idea grammar and the one tester", "24.26", null, Checkpoint, () => Landed("24.26")),
            new("The idea grammar and the one tester", "3", Core.Loop.IdeaGrammar.MostConditions, "IdeaGrammar.MostConditions"),
            new("The idea grammar and the one tester", "2018", Core.Loop.IdeaTester.EarlyThrough, "IdeaTester.EarlyThrough"),
            new("The idea grammar and the one tester", "2019", Core.Loop.IdeaTester.LateFrom, "IdeaTester.LateFrom"),
            new("The idea grammar and the one tester", "52", Core.Loop.IdeaTester.RunsAYear, "IdeaTester.RunsAYear"),
            new("The reports' words", "24.38", null, Checkpoint, () => Landed("24.38")),
            new("The reports' words", "2018", Core.History.FilingText.From.Year, "FilingText.From"),
            new("The reports' words", "20", Core.History.FilingText.DaysApart, "FilingText.DaysApart"),
            new("The stocks about to report", "24.38", null, Checkpoint, () => Landed("24.38")),
            new("The stocks about to report", "5", Core.Loop.IdeaGrammar.DaysBefore[0], "IdeaGrammar.DaysBefore"),
            new("The stocks about to report", "7", Core.Loop.IdeaGrammar.DaysBefore[1], "IdeaGrammar.DaysBefore"),
            new("The stocks about to report", "10", Core.Loop.IdeaGrammar.DaysBefore[2], "IdeaGrammar.DaysBefore"),
            new("The stocks about to report", "52", Core.Readings.ExpectedReport.WeeksApart, "ExpectedReport.WeeksApart"),
            new("The stocks about to report", "45", Core.Readings.ExpectedReport.AlreadyWithinDays, "ExpectedReport.AlreadyWithinDays"),
            new("The stocks about to report", "3", Core.Readings.ExpectedReport.Reports, "ExpectedReport.Reports"),
            new("The stocks about to report", "63", Core.Readings.ExpectedReport.Before, "ExpectedReport.Before"),
            new("The stocks about to report", "5", Core.Loop.IdeaGrammar.MostBeforeReports, "IdeaGrammar.MostBeforeReports"),
            new("The stocks about to report", "50", Web.App.SinglePageApp.OnTestClosed, "SinglePageApp.OnTestClosed"),
            new("The books' grammar", "24.37", null, Checkpoint, () => Landed("24.37")),
            new("The books' grammar", "3", Core.Loop.BookGrammar.MostReadings, "BookGrammar.MostReadings"),
            new("The books' grammar", "1", Core.Loop.BookGrammar.Weights[0], "BookGrammar.Weights"),
            new("The books' grammar", "2", Core.Loop.BookGrammar.Weights[1], "BookGrammar.Weights"),
            new("The books' grammar", "3", Core.Loop.BookGrammar.Weights[2], "BookGrammar.Weights"),
            new("The books' grammar", "5", Core.Loop.BookGrammar.Holds[0], "BookGrammar.Holds"),
            new("The books' grammar", "10", Core.Loop.BookGrammar.Holds[1], "BookGrammar.Holds"),
            new("The books' grammar", "20", Core.Loop.BookGrammar.Holds[2], "BookGrammar.Holds"),
            new("The books' grammar", "10", (int)Math.Round(Core.Loop.BookWalk.MostOfTheAccount * 100), "BookWalk.MostOfTheAccount"),
            new("The books' grammar", "5", Core.Loop.BookGrammar.Spans[0].Sessions, "BookGrammar.Spans"),
            new("The books' grammar", "10", Core.Loop.BookGrammar.Spans[1].Sessions, "BookGrammar.Spans"),
            new("The books' grammar", "21", Core.Loop.BookGrammar.Spans[2].Sessions, "BookGrammar.Spans"),
            new("The books' grammar", "63", Core.Loop.BookGrammar.Spans[3].Sessions, "BookGrammar.Spans"),
            new("The researcher's week", "24.28", null, Checkpoint, () => Landed("24.28")),
            new("The researcher's week", "8", Core.Loop.FailureList.MostRows, "FailureList.MostRows"),
            new("The researcher's week", "3", Core.Loop.FailureList.BandTenths, "FailureList.BandTenths"),
            new("The researcher's week", "30", Core.Loop.FailureList.LeastInBand, "FailureList.LeastInBand"),
            new("The researcher's week", "3", Core.Loop.ResearchPrompt.MostIdeas, "ResearchPrompt.MostIdeas"),
            new("The researcher's week", "10", Worker.Loop.Researcher.TestsAWeek, "Researcher.TestsAWeek"),
            new("The researcher's week", "8", Worker.Loop.Researcher.CapHours, "Researcher.CapHours"),
            new("The picker's own rules", "24.32", null, Checkpoint, () => Landed("24.32")),
            new("The picker's own rules", "3", Core.Loop.PickerRules.MostAnIndex, "PickerRules.MostAnIndex"),
            new("The picker's own rules", "5", Core.Loop.PickerRules.MostPicks, "PickerRules.MostPicks"),
            new("The picker's own rules", "20", Worker.Loop.PickerRuleDesk.SummaryReadings, "PickerRuleDesk.SummaryReadings"),
            new("The picker's own rules", "21", Core.Loop.PickerSummaries.MonthSessions, "PickerSummaries.MonthSessions"),
            new("The picker's own rules", "50", Core.Loop.PickerRules.ClosedTrades, "PickerRules.ClosedTrades"),
            new("The picker's own rules", "2019", Core.Loop.IdeaTester.LateFrom, "IdeaTester.LateFrom"),
            new("The AI judge's review", "24.34", null, Checkpoint, () => Landed("24.34")),
            new("The AI judge's review", "4", Core.Judge.JudgeReview.Weeks, "JudgeReview.Weeks"),
            new("The AI judge's review", "30", Core.Judge.JudgeReview.ClosedPicks, "JudgeReview.ClosedPicks"),
            new("The AI judge's review", "2", Core.Judge.JudgeReview.LeanTenths, "JudgeReview.LeanTenths"),
            new("The AI judge's review", "3", Core.Judge.JudgeReview.MostLeanings, "JudgeReview.MostLeanings"),
            new("The AI judge's review", "2", Core.Judge.JudgeReview.MostAsks, "JudgeReview.MostAsks"),
            new("The picker's lessons", "24.42", null, Checkpoint, () => Landed("24.42")),
            new("The picker's lessons", "30", Core.Judge.PickerLessons.ClosedPicks, "PickerLessons.ClosedPicks"),
            new("The picker's lessons", "5", Core.Judge.PickerLessons.MostLessons, "PickerLessons.MostLessons"),
            new("The picker's lessons", "60", Core.Judge.PickerLessons.MostPicks, "PickerLessons.MostPicks"),
            new("The picker's lessons", "60", Core.Judge.JudgeReplay.VersionNights, "JudgeReplay.VersionNights"),
            new("The picker's versions", "24.33", null, Checkpoint, () => Landed("24.33")),
            new("The picker's versions", "50", Core.Loop.PromotionRule.Trades, "PromotionRule.Trades"),
            new("The picker's versions", "30", Core.Judge.PickerVersions.FailingFloor, "PickerVersions.FailingFloor"),
            new("The picker's versions", "9", Core.Loop.Survivors.Room, "Survivors.Room"),
            new("The buy range", "24.29", null, Checkpoint, () => Landed("24.29")),
            new("The buy range", "0.5", (decimal)Core.Loop.BuyRanges.Ceilings[0], "BuyRanges.Ceilings"),
            new("The buy range", "1", (decimal)Core.Loop.BuyRanges.Ceilings[1], "BuyRanges.Ceilings"),
            new("The buy range", "1.5", (decimal)Core.Loop.BuyRanges.Ceilings[2], "BuyRanges.Ceilings"),
            new("The buy range", "2", (decimal)Core.Loop.BuyRanges.Ceilings[3], "BuyRanges.Ceilings"),
            new("The buy range", "1", (decimal)Core.Loop.BuyRanges.Floors[0]!.Value, "BuyRanges.Floors"),
            new("The buy range", "2", (decimal)Core.Loop.BuyRanges.Floors[1]!.Value, "BuyRanges.Floors"),
            new("The buy range", "2", Core.Loop.BuyRanges.OrderSessions, "BuyRanges.OrderSessions"),
            new("The buy range", "100", Core.Loop.PlanPoints.FewestFills, "PlanPoints.FewestFills"),
            new("The pullbacks' search", "24.35", null, Checkpoint, () => Landed("24.35")),
            new("The pullbacks' search", "3", Worker.Loop.PullbackSearch.Strengths.Count, "PullbackSearch.Strengths, a level each"),
            new("The pullbacks' search", "81", Worker.Loop.PullbackSearch.Strengths.Count * Worker.Loop.PullbackSearch.Breadths.Count * Worker.Loop.PullbackSearch.Depths.Count * Worker.Loop.PullbackSearch.Rewards.Count, "PullbackSearch's first stage"),
            new("The pullbacks' search", "14", Worker.Loop.PullbackSearch.SecondStageCount, "PullbackSearch.SecondStageCount"),
            new("The pullbacks' search", "15", Core.Sweep.IdeaFilter.EarningsWindow, "IdeaFilter.EarningsWindow"),
            new("The pullbacks' search", "0.25", (decimal)Core.Loop.IdeaGrammar.Distances[0], "IdeaGrammar.Distances, the least"),
            new("The pullbacks' search", "3", (decimal)Core.Loop.IdeaGrammar.Distances[^1], "IdeaGrammar.Distances, the most"),
            new("The long history's renames and spans", "24.19", null, Checkpoint, () => Landed("24.19")),
            new("The long history's renames and spans", "20", Core.History.LongRenames.RatioDays, "LongRenames.RatioDays"),
            new("The long history's renames and spans", "0.1", Core.History.LongRenames.CloseTolerance * 100m, "LongRenames.CloseTolerance, as a per cent"),
            new("The long history's renames and spans", "99", Core.History.LongRenames.CloseShare * 100m, "LongRenames.CloseShare, as a per cent"),
            new("The long history's renames and spans", "25", Core.History.LongRenames.VolumeTolerance * 100m, "LongRenames.VolumeTolerance, as a per cent"),
            new("The long history's renames and spans", "80", Core.History.LongRenames.VolumeShare * 100m, "LongRenames.VolumeShare, as a per cent"),
            new("The long history's renames and spans", "63", Core.History.LongMarks.QuarterSessions, "LongMarks.QuarterSessions"),
            new("The long history's renames and spans", "0.01", Core.History.LongRenames.OneSeriesMove * 100m, "LongRenames.OneSeriesMove, as a per cent"),
            new("The long history's renames and spans", "20", Core.History.LongRenames.RatioDays, "LongRenames.RatioDays, the one-series moves"),
            new("The long history's renames and spans", "63", Core.History.LongMarks.QuarterSessions, "LongMarks.QuarterSessions, the one-series stop"),
            new("The long history's renames and spans", "2", Core.History.LongSpans.BehindMargin, "LongSpans.BehindMargin"),
            new("The long history's renames and spans", "1", Core.History.LongPulled.ApartBy * 100m, "LongPulled.ApartBy, as a per cent"),
            new("The long history's renames and spans", "50", (decimal)Core.History.LongPulled.MostSessions * 100m, "LongPulled.MostSessions, as a per cent"),
            new("The long history's renames and spans", "10,000", Core.History.LongPulled.ThinVolume, "LongPulled.ThinVolume"),
            new("The long history's renames and spans", "1", Core.History.LongPulled.ApartBy * 100m, "LongPulled.ApartBy, a step"),
            new("The long history's renames and spans", "2", Core.History.LongPulled.OneRatioWithin * 100m, "LongPulled.OneRatioWithin, as a per cent"),
            new("The long history's renames and spans", "90", (decimal)Core.History.LongPulled.OneRatioShare * 100m, "LongPulled.OneRatioShare, as a per cent"),
            new("The long history's renames and spans", "21", Core.History.LongPulled.StepWindow, "LongPulled.StepWindow"),
            new("Second sources' fill", "24.19", null, Checkpoint, () => Landed("24.19")),
            new("Second sources' fill", "20", Core.History.SecondSources.Side, "SecondSources.Side"),
            new("Second sources' fill", "0.25", Core.History.SecondSources.CloseBand * 100m, "SecondSources.CloseBand, as a per cent"),
            new("Second sources' fill", "0.5", Core.History.SecondSources.VolumeBand * 100m, "SecondSources.VolumeBand, as a per cent"),
            new("Second sources' fill", "50", Core.History.TiingoAllowance.PerHour, "TiingoAllowance.PerHour"),
            new("Second sources' fill", "1,000", Core.History.TiingoAllowance.PerDay, "TiingoAllowance.PerDay"),
            new("Second sources' fill", "500", Core.History.TiingoAllowance.CodesPerMonth, "TiingoAllowance.CodesPerMonth"),
            new("The check's settling", "24.19", null, Checkpoint, () => Landed("24.19")),
            new("The check's settling", "1", (decimal)Core.History.CheckSettling.Accepted * 100m, "CheckSettling.Accepted, accepted under it"),
            new("The check's settling", "1", (decimal)Core.History.CheckSettling.Accepted * 100m, "CheckSettling.Accepted, settled at it or more"),
            new("The check's settling", "260", Core.History.CheckSettling.SettledSessions, "CheckSettling.SettledSessions"),
            new("The check's settling", "1", Core.History.PriceAudit.Agree * 100m, "PriceAudit.Agree, as a per cent"),
            new("The check's settling", "5", Core.History.PriceAudit.WildMultiple, "PriceAudit.WildMultiple"),
            new("The check's settling", "20", Core.History.PriceAudit.TypicalSessions, "PriceAudit.TypicalSessions"),
            new("The check's settling", "20", Core.History.PriceAudit.AroundSessions, "PriceAudit.AroundSessions"),
            new("Order changes", "24.47", null, Checkpoint, () => Landed("24.47")),
            new("Order changes", "1", (decimal)Core.Paper.OrderChanges.CouldFillWithin, "OrderChanges.CouldFillWithin"),
            new("Fill odds", "24.47", null, Checkpoint, () => Landed("24.47")),
            new("Fill odds", "0.5", (decimal)Core.Paper.FillOdds.BandWidth, "FillOdds.BandWidth"),
            new("Fill odds", "30", Core.Paper.FillOdds.FewestOrders, "FillOdds.FewestOrders"),
            new("The fill check", "24.47", null, Checkpoint, () => Landed("24.47")),
            new("The fill check", "15", Core.Providers.EodhdDayLowFeed.Page, "EodhdDayLowFeed.Page"),
            new("The session's checks", "10", Core.Quotes.ReachChecks.Slots[0].Hour, "ReachChecks.Slots, the morning check's hour"),
            new("The session's checks", "3", Core.Quotes.ReachChecks.Slots[1].Hour - 12, "ReachChecks.Slots, the afternoon check's hour after noon"),
            new("The session's checks", "1,500", Core.Quotes.ReachChecks.DayCap, "ReachChecks.DayCap"),
            new("The session's checks", "5", SinglePageApp.ReachedEvery / 60000, "SinglePageApp.ReachedEvery, in minutes"),
            new("The read before a buy", "10", Core.OrderNews.OrderNewsDays.Before, "OrderNewsDays.Before"),
            new("The read before a buy", "3", Core.OrderNews.OrderNewsDays.AskedAgain, "OrderNewsDays.AskedAgain"),
            new("The read before a buy", "120", Worker.OrderNews.OrderNewsReader.ResultsAhead, "OrderNewsReader.ResultsAhead"),
            new("The read before a buy", "10", Core.OrderNews.OrderNewsDays.Stops, "OrderNewsDays.Stops"),
            new("The read before a buy", "5", Core.OrderNews.OrderNewsDays.ResultsWithin, "OrderNewsDays.ResultsWithin"),
            new("The read before a buy", "8,000", Core.OrderNews.OrderNewsText.StoryCharacters, "OrderNewsText.StoryCharacters"),
            new("The read before a buy", "600", Core.OrderNews.OrderNewsText.SentenceCharacters, "OrderNewsText.SentenceCharacters"),
            new("The read before a buy", "128", Core.OrderNews.OrderNewsQuestion.AnswerTokens, "OrderNewsQuestion.AnswerTokens"),
            new("The read before a buy", "1", Core.Releases.ReadingSettings.AskedAgain, "ReadingSettings.AskedAgain"),
            new("The read before a buy", "2", Worker.OrderNews.OrderNewsReader.TimeoutsAllowed, "OrderNewsReader.TimeoutsAllowed"),
            new("The read before a buy", "3", Core.OrderNews.OrderStoryRule.Opening, "OrderStoryRule.Opening"),
            new("The read before a buy", "3", Core.OrderNews.OrderStoryRule.NewsOfResults, "OrderStoryRule.NewsOfResults"),
            new("The read before a buy", "25", Core.OrderNews.OrderStoryRule.MonthOver, "OrderStoryRule.MonthOver"),
            new("The read before a buy", "10", Core.OrderNews.OrderStoryRule.SaleFiledBefore, "OrderStoryRule.SaleFiledBefore"),
            new("The read before a buy", "1", Core.OrderNews.OrderStoryRule.SaleFiledAfter, "OrderStoryRule.SaleFiledAfter"),
            new("The read before a buy", "14", Core.OrderNews.FirstClose.TypicalSessions, "FirstClose.TypicalSessions"),
            new("The read before a buy", "1", (decimal)Core.OrderNews.FirstClose.Counts, "FirstClose.Counts, in typical days"),
            new("The read before a buy", "3", (decimal)Core.OrderNews.FirstClose.Large, "FirstClose.Large, in typical days"),
            new("The read before a buy", "8", Core.OrderNews.OrderNewsDays.ReadsFrom.Hour, "OrderNewsDays.ReadsFrom, its hour"),
            new("The read before a buy", "30", Core.OrderNews.OrderNewsDays.ReadsFrom.Minute, "OrderNewsDays.ReadsFrom, its minutes"),
            new("The read before a buy", "9", Core.OrderNews.OrderNewsDays.ReadsUntil.Hour, "OrderNewsDays.ReadsUntil, its hour"),
            new("The read before a buy", "25", Core.OrderNews.OrderNewsDays.ReadsUntil.Minute, "OrderNewsDays.ReadsUntil, its minutes"),
            new("The read before a buy", "20", Core.OrderNews.MorningWords.Lines, "MorningWords.Lines"),
            new("The read before a buy", "10", (decimal)Worker.Paper.FillCheck.NewsWithin.TotalMinutes, "FillCheck.NewsWithin, in minutes"),
            new("The read before a buy", "3", Core.OrderNews.BuyoutRule.Years, "BuyoutRule.Years"),
            new("The read before a buy", "120", Core.OrderNews.BuyoutRule.ProvenWithin, "BuyoutRule.ProvenWithin, in days"),
            new("The read before a buy", "5", Core.OrderNews.MarketMove.Days, "MarketMove.Days, in trading days"),
            new("The read before a buy", "4", Worker.OrderNews.OrderNewsReader.LargestRead, "OrderNewsReader.LargestRead"),
            new("The read before a buy", "2,500", Core.OrderNews.IndustryQuestion.StoryCharacters, "IndustryQuestion.StoryCharacters"),
            new("The read before a buy", "0.75", (decimal)Worker.OrderNews.OrderNewsReader.IndustryShare, "OrderNewsReader.IndustryShare, of the read's time"),
            new("The read before a buy", "1", (decimal)Core.OrderNews.IndustryRule.SettledWithin, "IndustryRule.SettledWithin, in typical days"),
            new("The read before a buy", "0.5", (decimal)Core.OrderNews.HeldPriceRule.Within, "HeldPriceRule.Within, in typical days"),
            new("The news question's trial", "100", Core.OrderNews.OrderNewsTrial.MarkedTrades, "OrderNewsTrial.MarkedTrades"),
            new("The news question's trial", "20261223", Core.OrderNews.OrderNewsTrial.Seed, "OrderNewsTrial.Seed"),
            new("The news question's trial", "1", 10m / Core.OrderNews.OrderNewsTrial.WrongOneIn, "OrderNewsTrial.WrongOneIn, one of the ten"),
            new("The news question's trial", "10", Core.OrderNews.OrderNewsTrial.WrongOneIn, "OrderNewsTrial.WrongOneIn"),
            new("The news question's trial", "20", Core.OrderNews.OrderNewsTrial.SmallestJudged, "OrderNewsTrial.SmallestJudged"),
            new("The news question's trial", "1", Core.OrderNews.OrderNewsTrial.Bands[1].From, "OrderNewsTrial.Bands, the second from"),
            new("The news question's trial", "5", Core.OrderNews.OrderNewsTrial.Bands[1].To, "OrderNewsTrial.Bands, the second to"),
            new("The news question's trial", "6", Core.OrderNews.OrderNewsTrial.Bands[2].From, "OrderNewsTrial.Bands, the third from"),
            new("The news question's trial", "20", Core.OrderNews.OrderNewsTrial.Bands[2].To, "OrderNewsTrial.Bands, the third to"),
            new("The news question's trial", "20", Core.OrderNews.OrderNewsTrial.Bands[3].From - 1, "OrderNewsTrial.Bands, the fourth past"),
            new("Why a paper trade lost money", "0.5", (decimal)Core.Paper.TradeCauses.ThroughMoves, "TradeCauses.ThroughMoves, in typical days"),
            new("Why a paper trade lost money", "1", (decimal)Core.Paper.TradeCauses.FellMoves, "TradeCauses.FellMoves, in typical days"),
            new("Why a paper trade lost money", "1", (decimal)Core.Paper.TradeCauses.LeastReward, "TradeCauses.LeastReward"),
            new("Why a paper trade lost money", "1", (decimal)Core.Paper.TradeCauses.OnResultsMoves, "TradeCauses.OnResultsMoves, in typical days"),
            new("Why a paper trade lost money", "0.5", (decimal)Core.Paper.TradeCauses.FundShare, "TradeCauses.FundShare"),
            new("Why a paper trade lost money", "2", Core.Paper.WhyTradesLost.Parts[0], "WhyTradesLost.Parts, the first"),
            new("Why a paper trade lost money", "4", Core.Paper.WhyTradesLost.Parts[1], "WhyTradesLost.Parts, the second"),
            new("Why a paper trade lost money", "5", Core.Paper.WhyTradesLost.SessionsApart, "WhyTradesLost.SessionsApart"),
            new("The Ledger page's verdict", "24.59", null, Checkpoint, () => Landed("24.59")),
            new("The Ledger page's verdict", "2019", Core.Ledger.LedgerVerdict.FirstYear, "LedgerVerdict.FirstYear"),
            new("The Ledger page's verdict", "5", (decimal)Core.Ledger.LedgerVerdict.BeatsFrom * 100m, "LedgerVerdict.BeatsFrom, in cents, under which it barely beats"),
            new("The Ledger page's verdict", "5", (decimal)Core.Ledger.LedgerVerdict.BeatsFrom * 100m, "LedgerVerdict.BeatsFrom, in cents, from which it beats"),
            new("The books' buy range", "2", (decimal)Core.Loop.BookRanges.Widths.Floor!.Value, "BookRanges.Widths, the floor"),
            new("The books' buy range", "2", Core.Loop.BuyRanges.OrderSessions, "BuyRanges.OrderSessions"),
            new("Making room for a survivor", "9", Core.Loop.Survivors.Room, "Survivors.Room, with room"),
            new("Making room for a survivor", "9", Core.Loop.Survivors.Room, "Survivors.Room, full"),
            new("Reading recipes", "24.30", null, Checkpoint, () => Landed("24.30")),
            new("Reading recipes", "5", Core.Loop.Recipes.Spans[0], "Recipes.Spans, a week"),
            new("Reading recipes", "10", Core.Loop.Recipes.Spans[1], "Recipes.Spans, two weeks"),
            new("Reading recipes", "21", Core.Loop.Recipes.Spans[2], "Recipes.Spans, a month"),
            new("Reading recipes", "63", Core.Loop.Recipes.Spans[3], "Recipes.Spans, a quarter"),
            new("Reading recipes", "126", Core.Loop.Recipes.Spans[4], "Recipes.Spans, half a year"),
            new("Reading recipes", "252", Core.Loop.Recipes.Spans[5], "Recipes.Spans, a year"),
            new("Reading recipes", "2", Core.Loop.Recipes.MostDepth, "Recipes.MostDepth"),
            new("Reading recipes", "20", Worker.Loop.RecipeDesk.CheckedSessions, "RecipeDesk.CheckedSessions"),
            new("Reading recipes", "24.38", null, Checkpoint, () => Landed("24.38")),
            new("Reading recipes", "3", Core.Loop.Recipes.Years[0], "Recipes.Years"),
            new("Reading recipes", "5", Core.Loop.Recipes.Years[1], "Recipes.Years"),
            new("Reading recipes", "252", Core.Loop.Recipes.YearSessions, "Recipes.YearSessions"),
            new("Reading recipes", "21", Core.Loop.Recipes.MonthSessions, "Recipes.MonthSessions"),
            new("The trained partner", "24.31", null, Checkpoint, () => Landed("24.31")),
            new("The trained partner", "2005", Core.Loop.Partner.TrainFrom, "Partner.TrainFrom"),
            new("The trained partner", "2014", Core.Loop.Partner.TrainThrough, "Partner.TrainThrough"),
            new("The trained partner", "2015", Core.Loop.Partner.CheckFrom, "Partner.CheckFrom"),
            new("The trained partner", "2018", Core.Loop.Partner.CheckThrough, "Partner.CheckThrough"),
            new("The trained partner", "21", Core.Loop.Partner.LabelSessions, "Partner.LabelSessions, the month after"),
            new("The trained partner", "21", Core.Loop.Partner.LabelSessions, "Partner.LabelSessions, a row each"),
            new("The trained partner", "5", Core.Loop.Partner.Parts, "Partner.Parts"),
            new("The trained partner", "10", Core.Loop.Partner.MostImportant, "Partner.MostImportant"),
            new("The reviewer", "24.36", null, Checkpoint, () => Landed("24.36")),
            new("The reviewer", "250", Core.Loop.Reviewer.Nearest, "Reviewer.Nearest"),
            new("The reviewer", "30", Core.Loop.Reviewer.Fewest, "Reviewer.Fewest"),
            new("The reviewer", "100", Core.Loop.Reviewer.RandomMembers, "Reviewer.RandomMembers"),
            new("The AI stock picker's four accounts", "24.5", null, Checkpoint, () => Landed("24.5")),
            new("The AI stock picker's four accounts", "0.5", (decimal)Core.Judge.JudgeAccounts.Widths.Ceiling, "JudgeAccounts.Widths, the ceiling"),
            new("The AI stock picker's four accounts", "2", (decimal)Core.Judge.JudgeAccounts.Widths.Floor!.Value, "JudgeAccounts.Widths, the floor"),
            new("The AI stock picker's four accounts", "2", Core.Loop.BuyRanges.OrderSessions, "BuyRanges.OrderSessions, the picker's order"),
            new("The AI stock picker's four accounts", "1,000", Core.Judge.JudgeAccounts.RandomDraws, "JudgeAccounts.RandomDraws"),
            new("The AI stock picker's four accounts", "8", Core.Judge.JudgeAccounts.Plans.Count, "JudgeAccounts.Plans, every hold with every take-profit"),
            new("The facts an AI stock picker pick names", "24.14", null, Checkpoint, () => Landed("24.14")),
            new("The facts an AI stock picker pick names", "3", Core.Judge.JudgePrompt.FewestFields, "JudgePrompt.FewestFields"),
            new("The facts an AI stock picker pick names", "5", Core.Judge.JudgePrompt.MostFields, "JudgePrompt.MostFields"),
            new("Report windows", "8", Core.Report.QuarterLines.GrowthQuarters, "QuarterLines.GrowthQuarters"),
            new("Report windows", "12", Core.Report.QuarterLines.MarginQuarters, "QuarterLines.MarginQuarters"),
            new("Report windows", "12", Core.Report.AnalystView.Months, "AnalystView.Months"),
            new("Report windows", "90", Core.Report.AnalystView.TrendDays[0], "AnalystView.TrendDays, the first"),
            new("Report windows", "60", Core.Report.AnalystView.TrendDays[1], "AnalystView.TrendDays, the second"),
            new("Report windows", "30", Core.Report.AnalystView.TrendDays[2], "AnalystView.TrendDays, the third"),
            new("Report windows", "7", Core.Report.AnalystView.TrendDays[3], "AnalystView.TrendDays, the fourth"),
            new("Report windows", "365", Core.Report.DividendSafety.TrailingDays, "DividendSafety.TrailingDays"),
            new("Dividend history run", "1", Core.Providers.ProviderWeights.HistoricalPerTicker, "ProviderWeights.HistoricalPerTicker"),
            new("Typical earnings move", "4", Core.Moves.EarningsMoves.FewestPrints, "EarningsMoves.FewestPrints"),
            new("Calendar days", "90", Core.Cards.PageCalendar.Days, "PageCalendar.Days"),
            new("Figures checked", "500,000", Core.Report.FiguresChecked.RoundingDollars, "FiguresChecked.RoundingDollars"),
            new("Figures checked", "0.001", Core.Report.FiguresChecked.RoundingShare, "FiguresChecked.RoundingShare"),
            new("Figures checked", "400", Core.Report.FiguresChecked.DaysRead, "FiguresChecked.DaysRead"),
            new("Figures checked", "7", Core.Report.FiguresChecked.SameQuarterWithin, "FiguresChecked.SameQuarterWithin"),
            new("Store copies", "2", Core.Configuration.StoreCopies.Kept, "StoreCopies.Kept"),
            new("Store copies", "20", (decimal)Core.Configuration.StoreCopies.WaitsAtMost.TotalHours, "StoreCopies.WaitsAtMost in hours"),
            new("Store copies", "30", (decimal)Worker.Backup.StoreBackup.Between.TotalSeconds, "StoreBackup.Between in seconds"),
            new("Store copies", "10", (decimal)Worker.Backup.StoreBackup.PastTheLabellersLimit.TotalMinutes, "StoreBackup.PastTheLabellersLimit in minutes"),
            new("News stories read", "31", Core.News.NewsReach.Days, "NewsReach.Days"),
            new("A report named for its cost", "2", SpendCaps.ReportNamedAbove, "SpendCaps.ReportNamedAbove"),
            new("Risk kinds", "7", RiskFields.Kinds.Length, "RiskFields.Kinds.Length"),
            new("Theme search parameters", "3", ThemeSearch.ResultsASite, "ThemeSearch.ResultsASite"),
            new("Theme search parameters", "10", ThemeSearch.MostPages, "ThemeSearch.MostPages"),
            new("Theme search parameters", "5", ThemeSearch.MentionsPerTenThousand, "ThemeSearch.MentionsPerTenThousand"),
            new("Theme search parameters", "10,000", ThemeSearch.CountedOver, "ThemeSearch.CountedOver"),
            new("Theme search parameters", "30,000", ThemeSearch.CharactersAPage, "ThemeSearch.CharactersAPage"),
            new("Sector sites", "1", SourceMeasurement.PagesToJoin, "SourceMeasurement.PagesToJoin"),
            new(Admissible, "6.3", null, Checkpoint, () => Landed("6.3")),
            new(Admissible, "3", Admissibility.SentencesInAParagraph, "Admissibility.SentencesInAParagraph"),
            new(Admissible, "40", Admissibility.WordsInAParagraph, "Admissibility.WordsInAParagraph"),
            new(Admissible, "1", Admissibility.RiskWarningsThatRefuse, "Admissibility.RiskWarningsThatRefuse"),
            new(Admissible, "1", Admissibility.InvitationsBesideAProduct, "Admissibility.InvitationsBesideAProduct"),
            new(Admissible, "411", null, Measured, () => Recorded("411")),
            new("Setup resolution", "63", ForwardReturnSeries.SetupSessionCap, "ForwardReturnSeries.SetupSessionCap"),
            new("Minimum resolved setups", "250", ReasonVerdict.MinimumResolved, "ReasonVerdict.MinimumResolved"),
            new("Minimum resolved setups", "60", ReasonVerdict.MinimumSessions, "ReasonVerdict.MinimumSessions"),
            new("Minimum resolved setups", "400", ReasonVerdict.MinimumBeforeALiveReasonIsRetired, "ReasonVerdict.MinimumBeforeALiveReasonIsRetired"),
            new("Family size and correction", "9", CandidateFamily.Maximum, "CandidateFamily.Maximum"),
            new("Distinct trials", "0.05", (decimal)ReasonVerdict.Significance, "ReasonVerdict.Significance"),
            new(Significance, "0.05", (decimal)ReasonVerdict.Significance, "ReasonVerdict.Significance"),
            new(Significance, "6", ReasonVerdict.LiveFamily, "ReasonVerdict.LiveFamily"),
            new(Significance, "9", CandidateFamily.Maximum, "CandidateFamily.Maximum"),
            new(BlocksRow, "63", Blocks.Sessions, "Blocks.Sessions"),
            new(BlocksRow, "8", Blocks.Floor, "Blocks.Floor"),
            new(LooksRow, "8", Looks.At[0], "Looks.At[0]"),
            new(LooksRow, "12", Looks.At[1], "Looks.At[1]"),
            new(LooksRow, "16", Looks.At[2], "Looks.At[2]"),
            new(LooksRow, "8", Blocks.Floor, "Blocks.Floor, which the first look is read at"),
            new(CalibrationRow, "4000", NullWin.Paths, "NullWin.Paths"),
            new(CalibrationRow, "63", NullWin.VolatilityWindow, "NullWin.VolatilityWindow"),
            new(CalibrationRow, "20260922", NullWin.Seed, "NullWin.Seed"),
            new(CalibrationRow, "10", (decimal)NullWin.CostBasisPoints, "NullWin.CostBasisPoints"),
            new(CalibrationRow, "30", (decimal)NullWin.SensitivityBasisPoints, "NullWin.SensitivityBasisPoints"),
            new(CandidatesRow, "1", (decimal)ArrivedAndNarrow.ProposedWidth, "ArrivedAndNarrow.ProposedWidth"),
            new(CandidatesRow, "2", (decimal)VolumeAgainstTheNight.ProposedMultiple, "VolumeAgainstTheNight.ProposedMultiple"),
            new(CandidatesRow, "0.5", (decimal)CrossedByAMargin.SettledMargin, "CrossedByAMargin.SettledMargin"),
            new(PowerRow, "80", (decimal)Looks.PowerStatedAt * 100, "Looks.PowerStatedAt as a percentage"),
            new(PowerRow, "0.43", null, Measured, () => Recorded("0.43")),
            new(PowerRow, "3.26", null, Measured, () => Recorded("3.26")),
            new(PowerRow, "2.61", null, Measured, () => Recorded("2.61")),
            new(PowerRow, "1.43", null, Measured, () => Recorded("1.43")),
            new(Versions, "2", RuleVersions.MostOfTheMergeDistance, "RuleVersions.MostOfTheMergeDistance"),
            new(Versions, "4", RuleVersions.MostPerRule, "RuleVersions.MostPerRule"),
            new(Versions, "4", LadderRules.All.Count - 1, "the ladder rules other than the merge distance"),
            new(Versions, "18", RuleVersions.MostAtOnce, "RuleVersions.MostAtOnce"),
            new("Reports the night asks for", "6", RequestDrain.NightAsksFor, "RequestDrain.NightAsksFor"),
            new("Names a family lists", "5", Core.Families.SetupFamilies.ListedANight, "SetupFamilies.ListedANight"),
            new("Breakout high window", "126", Core.Families.BreakoutRule.HighSessions, "BreakoutRule.HighSessions"),
            new("Breakout high window", "251", Core.Families.BreakoutRule.ProvisionalHighSessions, "BreakoutRule.ProvisionalHighSessions"),
            new("Breakout volume multiple", "1.5", (decimal)Core.Families.BreakoutRule.VolumeMultiple, "BreakoutRule.VolumeMultiple"),
            new("Breakout range window", "20", Core.Families.BreakoutRule.RangeSessions, "BreakoutRule.RangeSessions"),
            new("Breakout range window", "20", Core.Families.BreakoutRule.RangeSessions, "BreakoutRule.RangeSessions"),
            new("Breakout range ceiling", "0.85", (decimal)Core.Families.BreakoutRule.RangeCeiling, "BreakoutRule.RangeCeiling"),
            new("Breakout range ceiling", "1.0", (decimal)Core.Families.BreakoutRule.ProvisionalRangeCeiling, "BreakoutRule.ProvisionalRangeCeiling"),
            new("Breakout stop", "1.5", (decimal)Core.Families.BreakoutRule.StopMoves, "BreakoutRule.StopMoves"),
            new("Breakout stop", "2", (decimal)Core.Families.BreakoutRule.ProvisionalStopMoves, "BreakoutRule.ProvisionalStopMoves"),
            new("Breakout session cap", "63", Core.Families.BreakoutRule.CapSessions, "BreakoutRule.CapSessions"),
            new("Drift window", "3", Core.Families.DriftRule.WindowSessions, "DriftRule.WindowSessions"),
            new("Drift window", "5", Core.Families.DriftRule.ProvisionalWindowSessions, "DriftRule.ProvisionalWindowSessions"),
            new("Drift reaction", "0.5", (decimal)Core.Families.DriftRule.ReactionMoves, "DriftRule.ReactionMoves"),
            new("Drift reaction", "1.0", (decimal)Core.Families.DriftRule.ProvisionalReactionMoves, "DriftRule.ProvisionalReactionMoves"),
            new("Drift volume multiple", "2.0", (decimal)Core.Families.DriftRule.VolumeMultiple, "DriftRule.VolumeMultiple"),
            new("Drift volume multiple", "1.5", (decimal)Core.Families.DriftRule.ProvisionalVolumeMultiple, "DriftRule.ProvisionalVolumeMultiple"),
            new("Drift target", "2", (decimal)Core.Families.DriftRule.TargetBandMoves, "DriftRule.TargetBandMoves"),
            new("Drift target", "2.5", (decimal)Core.Families.DriftRule.TargetRiskMultiple, "DriftRule.TargetRiskMultiple"),
            new("Drift target", "1", (decimal)Core.Families.DriftRule.VariantStopFloorMoves, "DriftRule.VariantStopFloorMoves"),
            new("Drift session cap", "60", Core.Families.DriftRule.CapSessions, "DriftRule.CapSessions"),
            new("Leader sectors", "3", Core.Families.LeaderRule.TopSectors, "LeaderRule.TopSectors"),
            new("Leader sectors", "126", SwingReadings.ReturnLongSessions, "SwingReadings.ReturnLongSessions"),
            new("Leader share", "4", Core.Families.LeaderRule.QuarterOf, "LeaderRule.QuarterOf"),
            new("Sector ranking floor", "5", Core.Families.LeaderRule.SectorFloor, "LeaderRule.SectorFloor"),
            new("Pullback base", "2", (decimal)Worker.Filter.ShapeCommand.FreezeRewardToRiskFloor, "ShapeCommand.FreezeRewardToRiskFloor"),
            // The analysts' revisions, 14.6.
            new("Estimates raised", "30", Core.Quarters.EstimateReading.Days, "EstimateReading.Days"),
            new("A family rule's list", "5", Core.Families.SetupFamilies.ListedANight, "SetupFamilies.ListedANight"),
            new("Market switches", "200", Worker.Candidates.TheSetupFamilies.BreakoutSwitch.IndexAverageSessions, "TheSetupFamilies.BreakoutSwitch.IndexAverageSessions"),
            new("Market switches", "10", Worker.Candidates.TheSetupFamilies.DriftSwitch.VixLookbackSessions, "TheSetupFamilies.DriftSwitch.VixLookbackSessions"),
            new("Market switches", "400", Worker.Bars.MarketSeriesFetcher.WindowDays, "MarketSeriesFetcher.WindowDays"),
            new("Group floor", "5", Groups.Floor, "Groups.Floor"),
            new("Peer return window", "60", PeerReadings.ReturnWindow, "PeerReadings.ReturnWindow"),
            new("Peers drawn", "10", PeerPicks.Shown, "PeerPicks.Shown"),
            new("Peer likeness floor", "60", PeerPicks.FewestSessions, "PeerPicks.FewestSessions"),
            new("Relative strength windows", "63", SwingReadings.ReturnShortSessions, "SwingReadings.ReturnShortSessions"),
            new("Relative strength windows", "126", SwingReadings.ReturnLongSessions, "SwingReadings.ReturnLongSessions"),
            new("Recent high window", "20", SwingReadings.HighWindow, "SwingReadings.HighWindow"),
            new("Range tightness windows", "10", SwingReadings.TightShortSessions, "SwingReadings.TightShortSessions"),
            new("Range tightness windows", "50", SwingReadings.TightLongSessions, "SwingReadings.TightLongSessions"),
            new("Breadth", "200", SwingReadings.BreadthAverageSessions, "SwingReadings.BreadthAverageSessions"),
            new("Breadth", "50", SwingReadings.ContextAverageSessions, "SwingReadings.ContextAverageSessions"),
            new("Market gate", "50", (decimal)FilterSettings.ProposedBreadthFloor * 100, "FilterSettings.ProposedBreadthFloor as a percentage"),
            new("Market gate", "45", (decimal)FilterCounts.LowerBreadthFloor * 100, "FilterCounts.LowerBreadthFloor as a percentage"),
            new("Market gate", "50", (decimal)FilterSettings.ProposedBreadthFloor * 100, "FilterSettings.ProposedBreadthFloor as a percentage, the second floor counted"),
            new("Market label", "60", (decimal)MarketLabel.HealthyFrom * 100, "MarketLabel.HealthyFrom as a percentage"),
            new("Market label", "200", SwingReadings.BreadthAverageSessions, "SwingReadings.BreadthAverageSessions"),
            new("Pullback depth", "2", (decimal)FilterSettings.ProposedDepthLow, "FilterSettings.ProposedDepthLow"),
            new("Pullback depth", "5", (decimal)FilterSettings.ProposedDepthHigh, "FilterSettings.ProposedDepthHigh"),
            new("Volume dry-up", "1.0", (decimal)FilterSettings.ProposedDryUpCeiling, "FilterSettings.ProposedDryUpCeiling"),
            new("Trade reward to risk", "2", (decimal)FilterSettings.ProposedRewardToRiskFloor, "FilterSettings.ProposedRewardToRiskFloor"),
            new("Trade stop distance", "1.0", (decimal)FilterSettings.ProposedStopLow, "FilterSettings.ProposedStopLow"),
            new("Trade stop distance", "2.5", (decimal)FilterSettings.ProposedStopHigh, "FilterSettings.ProposedStopHigh"),
            new("Earnings exclusion", "15", FilterSettings.ProposedEarningsWindowSessions, "FilterSettings.ProposedEarningsWindowSessions"),
            new("Trigger arrival window", "3", FilterSettings.ProposedArrivalSessions, "FilterSettings.ProposedArrivalSessions"),
            new("Event session share", "25", (decimal)ShapeClock.EventShare * 100, "ShapeClock.EventShare as a percentage"),
            new("Event volume ratio", "1.8", (decimal)ShapeClock.EventVolumeRatio, "ShapeClock.EventVolumeRatio"),
            new("Shape calibration nights", "60", ShapeClock.CalibrationNights, "ShapeClock.CalibrationNights"),
            new("Gate bands", "38", ShapeClock.GateBands[0].Low, "ShapeClock.GateBands[0].Low"),
            new("Gate bands", "347", ShapeClock.GateBands[0].High, "ShapeClock.GateBands[0].High"),
            new("Gate bands", "14", ShapeClock.GateBands[1].Low, "ShapeClock.GateBands[1].Low"),
            new("Gate bands", "126", ShapeClock.GateBands[1].High, "ShapeClock.GateBands[1].High"),
            new("Gate bands", "6", ShapeClock.GateBands[2].Low, "ShapeClock.GateBands[2].Low"),
            new("Gate bands", "56", ShapeClock.GateBands[2].High, "ShapeClock.GateBands[2].High"),
            new("Gate bands", "1", ShapeClock.GateBands[3].Low, "ShapeClock.GateBands[3].Low"),
            new("Gate bands", "12", ShapeClock.GateBands[3].High, "ShapeClock.GateBands[3].High"),
            new("List band", "1", ShapeClock.ListLow, "ShapeClock.ListLow"),
            new("List band", "9", ShapeClock.ListHigh, "ShapeClock.ListHigh"),
            new("Shape lever ranges", "0.40", (decimal)ShapeProposals.LeverRanges[0].From / 100, "ShapeProposals.LeverRanges[0].From in hundredths"),
            new("Shape lever ranges", "0.95", (decimal)ShapeProposals.LeverRanges[0].To / 100, "ShapeProposals.LeverRanges[0].To in hundredths"),
            new("Shape lever ranges", "0.01", (decimal)ShapeProposals.LeverRanges[0].Hundredths / 100, "ShapeProposals.LeverRanges[0].Hundredths in hundredths"),
            new("Shape lever ranges", "0.50", (decimal)ShapeProposals.LeverRanges[1].From / 100, "ShapeProposals.LeverRanges[1].From in hundredths"),
            new("Shape lever ranges", "2.00", (decimal)ShapeProposals.LeverRanges[1].To / 100, "ShapeProposals.LeverRanges[1].To in hundredths"),
            new("Shape lever ranges", "0.05", (decimal)ShapeProposals.LeverRanges[1].Hundredths / 100, "ShapeProposals.LeverRanges[1].Hundredths in hundredths"),
            new("Shape lever ranges", "1.00", (decimal)ShapeProposals.LeverRanges[3].From / 100, "ShapeProposals.LeverRanges[3].From in hundredths"),
            new("Shape lever ranges", "4.00", (decimal)ShapeProposals.LeverRanges[3].To / 100, "ShapeProposals.LeverRanges[3].To in hundredths"),
            new("Shape lever ranges", "0.10", (decimal)ShapeProposals.LeverRanges[3].Hundredths / 100, "ShapeProposals.LeverRanges[3].Hundredths in hundredths"),
            new("Swing trade plan", "1", (decimal)SwingGates.ClearStopMoves, "SwingGates.ClearStopMoves"),
            new("Swing trade plan", "2", (decimal)SwingGates.ClearTargetMoves, "SwingGates.ClearTargetMoves"),
            new("The swing family", "1", (decimal)TheSwingFamily.VariantDepthLow, "TheSwingFamily.VariantDepthLow"),
            new("The swing family", "3", (decimal)TheSwingFamily.VariantDepthHigh, "TheSwingFamily.VariantDepthHigh"),
            new("The swing family", "3", TheSwingFamily.VariantBestOf, "TheSwingFamily.VariantBestOf"),
            new("The swing family", "9", TheSwingFamily.For("1", FilterSettings.Proposed).Count, "the registrations TheSwingFamily writes"),
            new("The swing family", "0.05", (decimal)ReasonVerdict.Significance, "ReasonVerdict.Significance"),
            new("Swing plan outcome", "63", ForwardReturnSeries.CapOf(ForwardReturnSeries.Swing), "ForwardReturnSeries.CapOf(ForwardReturnSeries.Swing)"),
            new("Twenty-session outcome", "20", ForwardReturnSeries.CapOf(ForwardReturnSeries.SwingTwenty), "ForwardReturnSeries.CapOf(ForwardReturnSeries.SwingTwenty)"),
            new("Quarters step", "15", (decimal)QuarterFetcher.Limit.TotalMinutes, "QuarterFetcher.Limit in minutes"),
            new("Quarters step", "5", QuarterFetcher.RetryNights, "QuarterFetcher.RetryNights"),
            new("Quarters step", "7", QuarterFetcher.WeeklyRetryDays, "QuarterFetcher.WeeklyRetryDays"),
            new("Quarters fill", "260", QuarterFetcher.FillPerNight, "QuarterFetcher.FillPerNight"),
            new("Quarter prices", "3", QuarterFetch.PriceYears, "QuarterFetch.PriceYears"),
            new("Quarter prices", "1", ProviderWeights.HistoricalPerTicker, "ProviderWeights.HistoricalPerTicker"),
            new("Trajectory quarters", "2", QuarterReadings.TrajectoryQuarters, "QuarterReadings.TrajectoryQuarters"),
            new("Estimate record", "8", QuarterReadings.RecordQuarters, "QuarterReadings.RecordQuarters"),
            new("Estimate record", "4", QuarterReadings.RecordMinimum, "QuarterReadings.RecordMinimum"),
            new("Met tolerance", "0.01", QuarterReadings.MetCents, "QuarterReadings.MetCents"),
            new("Met tolerance", "1", QuarterReadings.MetShare * 100, "QuarterReadings.MetShare as a percentage"),
            new("Earnings quality", "4", QuarterReadings.QualityQuarters, "QuarterReadings.QualityQuarters"),
            new("Earnings quality", "1.0", QuarterReadings.QualityLow, "QuarterReadings.QualityLow"),
            new("Earnings quality", "1.0", QuarterReadings.QualityLow, "QuarterReadings.QualityLow, where the middle band starts"),
            new("Earnings quality", "2.0", QuarterReadings.QualityHigh, "QuarterReadings.QualityHigh, where the middle band ends"),
            new("Earnings quality", "2.0", QuarterReadings.QualityHigh, "QuarterReadings.QualityHigh"),
            new("Valuation position", "12", QuarterFetch.Kept, "QuarterFetch.Kept"),
            new("Valuation position", "8", QuarterReadings.ValuationMinimum, "QuarterReadings.ValuationMinimum"),
            new("Weighted calls a quarters ask", "11", QuarterFetcher.WeightOfAnAsk, "QuarterFetcher.WeightOfAnAsk"),
            new("Weighted calls a quarters ask", "10", ProviderWeights.Fundamentals, "ProviderWeights.Fundamentals"),
            new("Weighted calls a quarters ask", "1", ProviderWeights.HistoricalPerTicker, "ProviderWeights.HistoricalPerTicker"),
            new("Weighted calls a quarters ask", "10", ProviderWeights.Fundamentals, "ProviderWeights.Fundamentals, what an ask storing nothing costs"),
            // The sweep's rows, each figure in the order its row states it, the rows in the table's order.
            new(SweepGridRow,"46,656", Core.Sweep.SweepAxes.Designs(selectionOnly: false).Count, "the designs SweepAxes holds"),
            new(SweepGridRow,"54,432", Core.Sweep.SweepAxes.AllCombinations, "SweepAxes.AllCombinations"),
            new(SweepGridRow,"7,776", Core.Sweep.SweepAxes.AllCombinations - Core.Sweep.SweepAxes.Designs(selectionOnly: false).Count, "the combinations SweepAxes leaves out"),
            new(SweepGridRow,"19,683", Core.Sweep.SweepGrid.Coarse.Variations, "SweepGrid.Coarse.Variations"),
            new(SweepGridRow,"300", Core.Sweep.SweepMeasures.TradeFloor, "SweepMeasures.TradeFloor"),
            new(SweepGridRow,"6", Core.Sweep.SweepMeasures.YearsBeating, "SweepMeasures.YearsBeating"),
            new(SweepGridRow,"8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new(SweepGridRow,"100", Worker.Sweep.SweepStages.ViableForARank, "SweepStages.ViableForARank"),
            new(SweepGridRow,"5", Worker.Sweep.SweepSearch.Carried, "SweepSearch.Carried"),
            new(SweepGridRow,"2,016,000", Core.Sweep.SweepGrid.Fine.Variations, "SweepGrid.Fine.Variations"),
            new(SweepStart, "0.05", (decimal)Worker.Sweep.SweepSearch.PlateauMargin, "SweepSearch.PlateauMargin"),
            new(SweepStart, "0.05", (decimal)Worker.Sweep.SweepSearch.PlateauMargin, "SweepSearch.PlateauMargin, across the designs"),
            new(SweepStart, "6", Core.Sweep.SweepMeasures.YearsBeating, "SweepMeasures.YearsBeating"),
            new(SweepStart, "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new(SweepStart, "300", Core.Sweep.SweepMeasures.TradeFloor, "SweepMeasures.TradeFloor"),
            new(SweepStart, "22", Core.Sweep.SweepMeasures.BlockFloor, "SweepMeasures.BlockFloor"),
            new(SweepStart, "30", Core.Sweep.SweepFigures.WholeBlocks, "SweepFigures.WholeBlocks"),
            new(SweepStart, "60", (decimal)Core.Sweep.SweepMeasures.ListingShare * 100, "SweepMeasures.ListingShare as a percentage"),
            new(SweepStart, "3", Core.Sweep.SweepMeasures.RecentYears, "SweepMeasures.RecentYears"),
            new(SweepStart, "0.03", (decimal)Worker.Sweep.SweepSearch.OtherMargins[0], "SweepSearch.OtherMargins, the first"),
            new(SweepStart, "0.08", (decimal)Worker.Sweep.SweepSearch.OtherMargins[1], "SweepSearch.OtherMargins, the second"),
            new(SweepStart, "3", (decimal)Worker.Sweep.SweepReport.MissingThreshold * 100, "SweepReport.MissingThreshold as a percentage"),
            new(SweepVariantsRow, "23", Worker.Sweep.SweepPlateau.StructuralNeighbours(Core.Sweep.SweepDesign.Live).Count, "SweepPlateau.StructuralNeighbours of the live design"),
            new(SweepVariantsRow, "5", Worker.Sweep.SweepPlateau.YearsEitherMayWin, "SweepPlateau.YearsEitherMayWin"),
            new(SweepVariantsRow, "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new(SweepVariantsRow, "25", (decimal)Worker.Sweep.SweepPlateau.OutsideFloor * 100, "SweepPlateau.OutsideFloor as a percentage"),
            new(SweepVariantsRow, "30", Worker.Sweep.SweepPlateau.TradesAYear, "SweepPlateau.TradesAYear"),
            new(SweepVariantsRow, "6", Worker.Sweep.SweepPlateau.MostVariants, "SweepPlateau.MostVariants"),
            new(SweepVariantsRow, "3", Worker.Sweep.SweepPlateau.StrongestReported, "SweepPlateau.StrongestReported"),
            new(SweepVariantsRow, "3", Worker.Sweep.SweepPlateau.StrongestReported, "SweepPlateau.StrongestReported, the ones that follow"),
            new(SweepRun, "20", Worker.Sweep.SweepRunner.FirstSessions, "SweepRunner.FirstSessions"),
            new(SweepRun, "100", Worker.Sweep.SweepRunner.SessionsPerChunk, "SweepRunner.SessionsPerChunk"),
            new(SweepRun, "50", Worker.Sweep.SweepRunner.DesignsPerChunk, "SweepRunner.DesignsPerChunk"),
            new(SweepRun, "50", Worker.Sweep.SweepRunner.CrossingsPerChunk, "SweepRunner.CrossingsPerChunk"),
            new(SweepRun, "23", Worker.Sweep.SweepRunner.PauseFrom.Hours, "SweepRunner.PauseFrom's hour"),
            new(SweepRun, "00", Worker.Sweep.SweepRunner.PauseFrom.Minutes, "SweepRunner.PauseFrom's minute"),
            new(SweepRun, "2", Worker.Sweep.SweepRunner.ClearPolls, "SweepRunner.ClearPolls"),
            new(SweepRun, "60", (decimal)Worker.Sweep.SweepRunner.Poll.TotalSeconds, "SweepRunner.Poll in seconds"),
            new(SweepRun, "7", (decimal)(Worker.Sweep.SweepRunner.GiveUpWaitingAt + (TimeSpan.FromHours(24) - Worker.Sweep.SweepRunner.PauseFrom)).TotalHours, "SweepRunner's wait for a night that never came, in hours from the window's opening"),
            new(SweepRun, "5", (decimal)Worker.Sweep.SweepRunner.Longest.TotalDays, "SweepRunner.Longest in days"),
            new(SweepRun, "5", (decimal)Worker.Sweep.SweepRunner.Longest.TotalDays, "SweepRunner.Longest in days, the sample's bound"),
            new(SweepEdgeRow, "8", Core.Sweep.SweepAxes.Exits, "SweepAxes.Exits"),
            new(SweepEdgeRow, "63", Core.Returns.ForwardReturnSeries.SetupSessionCap, "ForwardReturnSeries.SetupSessionCap"),
            new(SweepEdgeRow, "5", Worker.Sweep.SweepStages.LargestLeftOut, "SweepStages.LargestLeftOut"),
            new(SweepEdgeRow, "20", (decimal)Worker.Sweep.SweepReport.ResultBound, "SweepReport.ResultBound"),
            new(SweepConditionsRow, "7", Core.Sweep.SweepConditions.Count, "SweepConditions.Count"),
            new(SweepConditionsRow, "31", Core.Sweep.SweepConditions.Settings.Count, "SweepConditions.Settings"),
            new(SweepConditionsRow, "252", Core.Sweep.SweepConditions.HighSessions, "SweepConditions.HighSessions"),
            new(SweepConditionsRow, "126", SwingReadings.ReturnLongSessions, "SwingReadings.ReturnLongSessions"),
            new(SweepConditionsRow, "50", Core.Sweep.SweepConditions.VolumeSessions, "SweepConditions.VolumeSessions"),
            new(SweepConditionsRow, "10", Worker.Sweep.SweepSearch.DesignsTried, "SweepSearch.DesignsTried"),
            new(SweepConditionsRow, "6", Worker.Sweep.SweepSearch.YearsUpToKeep, "SweepSearch.YearsUpToKeep"),
            new(SweepConditionsRow, "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new(SweepConditionsRow, "2", Worker.Sweep.SweepSearch.RecentYearsUpToKeep, "SweepSearch.RecentYearsUpToKeep"),
            new(SweepConditionsRow, "3", Core.Sweep.SweepMeasures.RecentYears, "SweepMeasures.RecentYears"),
            new(SweepConditionsRow, "300", Core.Sweep.SweepMeasures.TradeFloor, "SweepMeasures.TradeFloor"),
            new(SweepConditionsRow, "6", Worker.Sweep.SweepSearch.DesignsKeeping, "SweepSearch.DesignsKeeping"),
            new(SweepConditionsRow, "10", Worker.Sweep.SweepSearch.DesignsTried, "SweepSearch.DesignsTried, the ones a setting is kept on"),
            new(SweepConditionsRow, "10", Worker.Sweep.SweepSearch.DesignsTried, "SweepSearch.DesignsTried, crossed in step (c)"),
            new(SweepConditionsRow, "19", Worker.Sweep.SweepSearch.SelectionNeighbours(Core.Sweep.SweepDesign.Live.Selection).Count, "SweepSearch.SelectionNeighbours of the live selection"),
            new(SweepConditionsRow, "5", Worker.Sweep.SweepSearch.Carried, "SweepSearch.Carried"),
            new(SweepPointInTimeRow, "25", Worker.Sweep.SweepPointInTime.SamplesAYear, "SweepPointInTime.SamplesAYear"),
            new(SweepPointInTimeRow, "13", Worker.Sweep.SweepPointInTime.CandidateSamplesAYear, "SweepPointInTime.CandidateSamplesAYear"),
            new(SweepPointInTimeRow, "12", Worker.Sweep.SweepPointInTime.SamplesAYear - Worker.Sweep.SweepPointInTime.CandidateSamplesAYear, "SweepPointInTime's member-sessions a year"),
            new(SweepPointInTimeRow, "200", Worker.Sweep.SweepPointInTime.YearOfBars, "SweepPointInTime.YearOfBars"),
            new(SweepPointInTimeRow, "200", Worker.Sweep.SweepPointInTime.SamplesAYear * Core.Sweep.SweepFigures.Years, "SweepPointInTime's samples over the eight years"),
            new(SweepPointInTimeRow, "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new(SweepSearchRow, "5", Worker.Sweep.SweepSearch.Carried, "SweepSearch.Carried"),
            new(SweepSearchRow, "10,000", Worker.Sweep.SweepSearch.TimedPoints, "SweepSearch.TimedPoints"),
            new(SweepSearchRow, "4", (decimal)Worker.Sweep.SweepSearch.SampleBudget.TotalHours, "SweepSearch.SampleBudget in hours"),
            new(SweepSearchRow, "10,000,000", Worker.Sweep.SweepSearch.MostSampled, "SweepSearch.MostSampled"),
            new(SweepSearchRow, "0.05", (decimal)Worker.Sweep.SweepSearch.PlateauMargin, "SweepSearch.PlateauMargin"),
            new(SweepSearchRow, "100", Worker.Sweep.SweepSearch.Leaders, "SweepSearch.Leaders"),
            new(SweepSearchRow, "6", Worker.Sweep.SweepSearch.MostDepth, "SweepSearch.MostDepth"),
            new(SweepSearchRow, "2", Core.Sweep.SweepSpace.Beyond, "SweepSpace.Beyond"),
            new(SweepSearchRow, "14", Core.Sweep.SweepGrid.Extended.Freshness[^1], "SweepGrid.Extended's longest freshness"),
            new(SweepSearchRow, "16", (decimal)Core.Sweep.SweepGrid.Widened.DepthHighs[^1], "SweepGrid.Widened's deepest high"),
            new(SweepSearchRow, "21", Core.Sweep.SweepGrid.Widened.Freshness[^1], "SweepGrid.Widened's longest freshness"),
            new(SweepSearchRow, "19", Core.Sweep.SweepSpace.For([1, 2, 3, 4, 5, 6, 7]).Count, "the dials of a space holding every condition"),
            new(SweepSearchRow, "3", Worker.Sweep.SweepSearch.SliceReach, "SweepSearch.SliceReach"),
            new(SweepSearchRow, "5", (decimal)Worker.Sweep.SweepRunner.Longest.TotalDays, "SweepRunner.Longest in days"),
            new("Ideas on the base", "2", (decimal)Worker.Sweep.SweepIdeas.BaseRewardToRisk, "SweepIdeas.BaseRewardToRisk"),
            new("Ideas on the base", "200", Worker.Sweep.SweepIdeas.SlowAverage, "SweepIdeas.SlowAverage, a member's own"),
            new("Ideas on the base", "10", Worker.Sweep.SweepIdeas.Lookback, "SweepIdeas.Lookback, breadth's"),
            new("Ideas on the base", "252", Worker.Sweep.SweepIdeas.HighLowWindow, "SweepIdeas.HighLowWindow"),
            new("Ideas on the base", "50", Worker.Sweep.SweepIdeas.FastAverage, "SweepIdeas.FastAverage"),
            new("Ideas on the base", "200", Worker.Sweep.SweepIdeas.SlowAverage, "SweepIdeas.SlowAverage, the index's"),
            new("Ideas on the base", "20", (decimal)Worker.Sweep.SweepIdeas.VixLevel, "SweepIdeas.VixLevel"),
            new("Ideas on the base", "10", Worker.Sweep.SweepIdeas.Lookback, "SweepIdeas.Lookback, the VIX's"),
            new("Ideas on the base", "3", Worker.Sweep.SweepIdeas.BestOf, "SweepIdeas.BestOf"),
            new("Ideas on the base", "2", (decimal)Worker.Sweep.SweepIdeas.TrailTwoMoves, "SweepIdeas.TrailTwoMoves"),
            new("Ideas on the base", "3", (decimal)Worker.Sweep.SweepIdeas.TrailThreeMoves, "SweepIdeas.TrailThreeMoves"),
            new("Ideas on the base", "63", Worker.Sweep.SweepIdeas.Cap, "SweepIdeas.Cap"),
            new("Ideas on the base", "1", (decimal)Core.Sweep.SweepGrid.Extended.StopBounds[Worker.Sweep.SweepIdeas.AtLeastAMove].Low, "SweepGrid.Extended's stop setting at least a move"),
            new("Ideas on the base", "10", Worker.Sweep.SweepIdeas.ShortHold, "SweepIdeas.ShortHold"),
            new("Ideas on the base", "20", Worker.Sweep.SweepIdeas.MiddleHold, "SweepIdeas.MiddleHold"),
            new("Ideas test", "6", Worker.Sweep.SweepIdeas.YearsBetter, "SweepIdeas.YearsBetter"),
            new("Ideas test", "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new("Ideas test", "2", Worker.Sweep.SweepIdeas.RecentYearsBetter, "SweepIdeas.RecentYearsBetter"),
            new("Ideas test", "3", Worker.Sweep.SweepIdeas.RecentYears, "SweepIdeas.RecentYears, the years"),
            new("Ideas test", "3", Worker.Sweep.SweepIdeas.RecentYears, "SweepIdeas.RecentYears, together"),
            new("Ideas test", "5", Worker.Sweep.SweepIdeas.LargestLeftOut, "SweepIdeas.LargestLeftOut"),
            new("Ideas test", "1,000", Worker.Sweep.SweepIdeas.TradeFloor, "SweepIdeas.TradeFloor"),
            new("Ideas test", "40", (decimal)Worker.Sweep.SweepIdeas.NightFloor * 100, "SweepIdeas.NightFloor as a percentage"),
            new("Breakout sweep grid", "126", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[0].Levels[0], "BreakoutSweep.Grid, the shorter high window"),
            new("Breakout sweep grid", "251", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[0].Levels[1], "BreakoutSweep.Grid, the year's high window"),
            new("Breakout sweep grid", "1.25", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[1].Levels[0], "BreakoutSweep.Grid, the lowest volume multiple"),
            new("Breakout sweep grid", "1.5", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[1].Levels[1], "BreakoutSweep.Grid, the middle volume multiple"),
            new("Breakout sweep grid", "2.0", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[1].Levels[2], "BreakoutSweep.Grid, the highest volume multiple"),
            new("Breakout sweep grid", "0.85", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[2].Levels[0], "BreakoutSweep.Grid, the tighter range ceiling"),
            new("Breakout sweep grid", "1.0", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[2].Levels[1], "BreakoutSweep.Grid, the provisional range ceiling"),
            new("Breakout sweep grid", "1.5", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[3].Levels[0], "BreakoutSweep.Grid, the nearest stop"),
            new("Breakout sweep grid", "2", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[3].Levels[1], "BreakoutSweep.Grid, the provisional stop"),
            new("Breakout sweep grid", "3", (decimal)Worker.Sweep.BreakoutSweep.Grid.Dials[3].Levels[2], "BreakoutSweep.Grid, the widest stop"),
            new("Drift sweep grid", "3", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[0].Levels[0], "DriftSweep.Grid, the shortest window"),
            new("Drift sweep grid", "5", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[0].Levels[1], "DriftSweep.Grid, the provisional window"),
            new("Drift sweep grid", "10", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[0].Levels[2], "DriftSweep.Grid, the longest window"),
            new("Drift sweep grid", "0.5", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[1].Levels[0], "DriftSweep.Grid, the smallest rise"),
            new("Drift sweep grid", "1.0", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[1].Levels[1], "DriftSweep.Grid, the provisional rise"),
            new("Drift sweep grid", "1.5", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[1].Levels[2], "DriftSweep.Grid, the largest rise"),
            new("Drift sweep grid", "1.25", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[2].Levels[0], "DriftSweep.Grid, the lowest volume multiple"),
            new("Drift sweep grid", "1.5", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[2].Levels[1], "DriftSweep.Grid, the provisional volume multiple"),
            new("Drift sweep grid", "2.0", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[2].Levels[2], "DriftSweep.Grid, the highest volume multiple"),
            new("Drift sweep grid", "2.0", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[3].Levels[0], "DriftSweep.Grid, the nearest target"),
            new("Drift sweep grid", "2.5", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[3].Levels[1], "DriftSweep.Grid, the rule's target"),
            new("Drift sweep grid", "3.0", (decimal)Worker.Sweep.DriftSweep.Grid.Dials[3].Levels[2], "DriftSweep.Grid, the farthest target"),
            new("Leader sweep grid", "2", (decimal)Worker.Sweep.LeaderSweep.Grid.Dials[0].Levels[0], "LeaderSweep.Grid, the fewest sectors"),
            new("Leader sweep grid", "3", (decimal)Worker.Sweep.LeaderSweep.Grid.Dials[0].Levels[1], "LeaderSweep.Grid, the rule's sectors"),
            new("Leader sweep grid", "4", (decimal)Worker.Sweep.LeaderSweep.Grid.Dials[0].Levels[2], "LeaderSweep.Grid, the most sectors"),
            // The heavyweights' sweep, 14.5.
            new("Heavyweights' sweep grid", "5", Worker.Sweep.HeavyweightSweep.Sizes[0], "HeavyweightSweep.Sizes[0]"),
            new("Heavyweights' sweep grid", "10", Worker.Sweep.HeavyweightSweep.Sizes[1], "HeavyweightSweep.Sizes[1]"),
            new("Heavyweights' sweep grid", "63", Worker.Sweep.HeavyweightSweep.LookBacks[0], "HeavyweightSweep.LookBacks[0]"),
            new("Heavyweights' sweep grid", "126", Worker.Sweep.HeavyweightSweep.LookBacks[1], "HeavyweightSweep.LookBacks[1]"),
            new("Heavyweights' sweep grid", "251", Worker.Sweep.HeavyweightSweep.LookBacks[2], "HeavyweightSweep.LookBacks[2]"),
            new("Heavyweights' sweep grid", "1", Worker.Sweep.HeavyweightSweep.LeaderCounts[0], "HeavyweightSweep.LeaderCounts[0]"),
            new("Heavyweights' sweep grid", "2", Worker.Sweep.HeavyweightSweep.LeaderCounts[1], "HeavyweightSweep.LeaderCounts[1]"),
            // 17.1's searches, the figures in each row's order.
            new("Heavyweights' six settings a design", "6", Worker.Sweep.HeavyweightSix.Settings, "HeavyweightSix.Settings"),
            new("Heavyweights' six settings a design", "252", Worker.Sweep.HeavyweightSix.TwelveMonths, "HeavyweightSix.TwelveMonths"),
            new("Heavyweights' six settings a design", "21", Worker.Sweep.HeavyweightSix.SkippedMonth, "HeavyweightSix.SkippedMonth"),
            new("Heavyweights' six settings a design", "2", Worker.Sweep.HeavyweightSix.DesignB[4].PerIndustry, "HeavyweightSix.DesignB's fifth members an industry"),
            new("Heavyweights' six settings a design", "0.87", Math.Round((decimal)Worker.Sweep.HeavyweightSix.Luck, 2), "HeavyweightSix.Luck to two places"),
            new("Index second stage's added levels", "10", 10, "the drift's hold of 10 the second stage reads, stated in its level"),
            new("Index second stage's added levels", "5", (decimal)Worker.Sweep.IndexSweepRunner.LeastSurprise, "IndexSweepRunner.LeastSurprise"),
            new("Index second stage's added levels", "10", (decimal)Worker.Sweep.IndexSweepRunner.LargeSurprise, "IndexSweepRunner.LargeSurprise"),
            new("Index second stage's added levels", "126", 126, "the switches' shorter window, stated in its level"),
            new("Index second stage's added levels", "252", 252, "the switches' longer window, stated in its level"),
            new("Index second stage's added levels", "10", Worker.Sweep.SweepEntries.PullbackSessions, "SweepEntries.PullbackSessions"),
            new("Index second stage's added levels", "0.75", Worker.Sweep.SweepEntries.TopQuarter, "SweepEntries.TopQuarter"),
            new("Index second stage's added levels", "10", Worker.Sweep.SweepEntries.PullbackSessions, "SweepEntries.PullbackSessions"),
            new("Mid cap pullback's half steps", "0.75", (decimal)Core.Sweep.SweepGrid.Extended.StrengthBars[Worker.Sweep.IndexSweepRunner.NamedPullback.Strength], "NamedPullback's strength"),
            new("Mid cap pullback's half steps", "2", (decimal)Core.Sweep.SweepGrid.Extended.DepthLows[Worker.Sweep.IndexSweepRunner.NamedPullback.DepthLow], "NamedPullback's depth low"),
            new("Mid cap pullback's half steps", "4", (decimal)Core.Sweep.SweepGrid.Extended.DepthHighs[Worker.Sweep.IndexSweepRunner.NamedPullback.DepthHigh], "NamedPullback's depth high"),
            new("Mid cap pullback's half steps", "8", Core.Sweep.SweepGrid.Extended.Freshness[Worker.Sweep.IndexSweepRunner.NamedPullback.Freshness], "NamedPullback's freshness"),
            new("Mid cap pullback's half steps", "2", (decimal)Core.Sweep.SweepGrid.Extended.RewardToRiskFloors[Worker.Sweep.IndexSweepRunner.NamedPullback.RewardToRisk], "NamedPullback's reward to risk"),
            new("Mid cap pullback's half steps", "6", Core.Sweep.SweepGrid.Extended.BandStrengths[Worker.Sweep.IndexSweepRunner.NamedPullback.Band], "NamedPullback's band strength"),
            new("Mid cap pullback's half steps", "0.5", (decimal)Core.Sweep.SweepGrid.Extended.MarketFloors[Worker.Sweep.IndexSweepRunner.NamedPullback.Market], "NamedPullback's market floor"),
            new("Mid cap pullback's half steps", "0.5", (decimal)Core.Sweep.SweepGrid.Extended.StopBounds[Worker.Sweep.IndexSweepRunner.NamedPullback.Stop].Low, "NamedPullback's stop's low"),
            new("Mid cap pullback's half steps", "2.5", (decimal)Core.Sweep.SweepGrid.Extended.StopBounds[Worker.Sweep.IndexSweepRunner.NamedPullback.Stop].High, "NamedPullback's stop's high"),
            new("Mid cap pullback's half steps", "2", Worker.Sweep.IndexSweepRunner.HalfSteps(Worker.Sweep.IndexSweepRunner.NamedPullback).Neighbours.Count(one => one.Dial == "stop"), "HalfSteps' stop neighbours"),
            new("Mid cap pullback's half steps", "17", Worker.Sweep.IndexSweepRunner.HalfSteps(Worker.Sweep.IndexSweepRunner.NamedPullback).Neighbours.Count, "HalfSteps' neighbours"),
            new("Mid cap pullback's half steps", "3", Worker.Sweep.SweepExits.Trail + 1, "SweepExits' three exits, the trail's index and one"),
            new("Mid cap pullback's half steps", "2", (decimal)Worker.Sweep.SweepExits.TrailMoves, "SweepExits.TrailMoves"),
            new("Family sweep floors", "300", Worker.Sweep.FamilySweep.TradeFloor, "FamilySweep.TradeFloor"),
            new("Family sweep floors", "6", Worker.Sweep.FamilySweep.YearsBeating, "FamilySweep.YearsBeating"),
            new("Family sweep floors", "8", Core.Sweep.SweepFigures.Years, "SweepFigures.Years"),
            new("Family sweep floors", "8", Worker.Sweep.FamilySweep.Variants, "FamilySweep.Variants"),
            new("Family sweep test", "63", Core.Returns.Blocks.Sessions, "Blocks.Sessions"),
            new("Family sweep test", "0.05", (decimal)Core.Returns.ReasonVerdict.Significance, "ReasonVerdict.Significance"),
            // The readings the S&P 400's and 600's rules read, 15.2, the figures in the row's order.
            new("Liquidity floors of the 400's and 600's rules", "5", Core.Readings.MemberReadings.LowestPrice, "MemberReadings.LowestPrice"),
            new("Liquidity floors of the 400's and 600's rules", "50", Core.Readings.MemberReadings.DollarVolumeSessions, "MemberReadings.DollarVolumeSessions"),
            new("Liquidity floors of the 400's and 600's rules", "10,000,000", Core.Readings.MemberReadings.MidCapDollarVolume, "MemberReadings.MidCapDollarVolume"),
            new("Liquidity floors of the 400's and 600's rules", "5,000,000", Core.Readings.MemberReadings.SmallCapDollarVolume, "MemberReadings.SmallCapDollarVolume"),
            // The rest of the readings, 15.2's second pull request, the figures in the row's order.
            new("Readings of the 400's and 600's rules", "251", Core.Readings.MemberReadings.YearSessions, "MemberReadings.YearSessions"),
            new("Readings of the 400's and 600's rules", "21", Core.Readings.MemberReadings.IndustryWindows[0], "MemberReadings.IndustryWindows' first"),
            new("Readings of the 400's and 600's rules", "63", Core.Readings.MemberReadings.IndustryWindows[1], "MemberReadings.IndustryWindows' second"),
            new("Readings of the 400's and 600's rules", "20", Core.Readings.MemberReadings.PeerSessions, "MemberReadings.PeerSessions"),
            new("Readings of the 400's and 600's rules", "126", Core.Readings.IndexSwitches.SmallWindows[0], "IndexSwitches.SmallWindows' first"),
            new("Readings of the 400's and 600's rules", "252", Core.Readings.IndexSwitches.SmallWindows[1], "IndexSwitches.SmallWindows' second"),
            new("Readings of the 400's and 600's rules", "50", Core.Readings.IndexSwitches.CreditAverageSessions, "IndexSwitches.CreditAverageSessions"),
            new("Readings of the 400's and 600's rules", "63", Core.Readings.IndexSwitches.CreditChangeSessions, "IndexSwitches.CreditChangeSessions"),
            // The pulls' readings, 14.2, the figures in each row's order.
            new("Company value", "10", Core.Families.FiledSplit.PlainMost, "FiledSplit.PlainMost"),
            new("Sector on a session", "2018", Core.Families.GicsSectors.First.Year, "GicsSectors.First's year"),
            new("Sector on a session", "14", Core.Families.GicsSectors.Moves.Count, "GicsSectors.Moves"),
            new("Sector on a session", "2023", Core.Families.GicsSectors.MovedAfter.Year, "GicsSectors.MovedAfter's year"),
            new("Sector on a session", "8", Core.Families.GicsSectors.Moves.Count(move => move.To == Core.Families.GicsSectors.Financials), "the moves GicsSectors.Moves makes to Financials"),
            new("Sector on a session", "3", Core.Families.GicsSectors.Moves.Count(move => move.To == Core.Families.GicsSectors.Industrials), "the moves GicsSectors.Moves makes to Industrials"),
            new("Sector on a session", "3", Core.Families.GicsSectors.Moves.Count(move => move.To == Core.Families.GicsSectors.ConsumerStaples), "the moves GicsSectors.Moves makes to Consumer Staples"),
            new("Rank by company", "50", Core.Families.CompanyRank.DollarVolumeSessions, "CompanyRank.DollarVolumeSessions"),
            new("Revenue as first filed", "80", Core.Families.FirstFiledRevenue.QuarterFewest, "FirstFiledRevenue.QuarterFewest"),
            new("Revenue as first filed", "100", Core.Families.FirstFiledRevenue.QuarterMost, "FirstFiledRevenue.QuarterMost"),
            new("Revenue as first filed", "350", Core.Families.FirstFiledRevenue.YearFewest, "FirstFiledRevenue.YearFewest"),
            new("Revenue as first filed", "380", Core.Families.FirstFiledRevenue.YearMost, "FirstFiledRevenue.YearMost"),
            new("Revenue as first filed", "260", Core.Families.FirstFiledRevenue.NineMonthsFewest, "FirstFiledRevenue.NineMonthsFewest"),
            new("Revenue as first filed", "285", Core.Families.FirstFiledRevenue.NineMonthsMost, "FirstFiledRevenue.NineMonthsMost"),
            new("Revenue as first filed", "6", Core.Families.FirstFiledRevenue.Concepts.Count, "FirstFiledRevenue.Concepts"),
            new("Archive requests", "10", HistoryPull.ArchiveRequestsASecond, "HistoryPull.ArchiveRequestsASecond"),
            // The sector heavyweights' settings, 14.3, at the freeze of 14.6, and the registrations it wrote.
            new("Heavyweights' size cut", "10", Core.Families.HeavyweightRule.Largest, "HeavyweightRule.Largest"),
            new("Heavyweights' look-back", "251", Core.Families.HeavyweightRule.LookBack, "HeavyweightRule.LookBack"),
            new("Heavyweights' leaders", "2", Core.Families.HeavyweightRule.Leaders, "HeavyweightRule.Leaders"),
            new("Heavyweights' leaders", "1", (decimal)Core.Families.HeavyweightRule.BetaFloor, "HeavyweightRule.BetaFloor"),
            new("Heavyweights' leaders", "251", Core.Families.HeavyweightRule.BetaReturns, "HeavyweightRule.BetaReturns"),
            new("Heavyweights' rebalance and exits", "252", Core.Families.HeavyweightRule.SessionsNeeded(Core.Families.HeavyweightRule.Live), "HeavyweightRule.SessionsNeeded(HeavyweightRule.Live)"),
            new("Heavyweights' registrations", "3", Worker.Candidates.TheSetupFamilies.Heavyweights.Count - 1, "TheSetupFamilies.Heavyweights' variants"),
            new("Heavyweights' registrations", "63", Core.Returns.Blocks.Sessions, "Blocks.Sessions"),
            // The context checks, 14.4.
            new("A print's revenue quarter", "100", Core.Families.RevenueGrowth.ReportedWithin, "RevenueGrowth.ReportedWithin"),
            new("A print's revenue quarter", "7", Core.Families.RevenueGrowth.YearBeforeWithin, "RevenueGrowth.YearBeforeWithin"),
            new("RSI fall order", "14", Core.Indicators.IndicatorSeries.Wilder, "IndicatorSeries.Wilder"),
            new("RSI fall order", "3", Worker.Sweep.SweepIdeas.BestOf, "SweepIdeas.BestOf"),
            // The decision card's values, 16.1, each the default its settings block reads where it names none.
            new("Card sector place", "3", Core.Cards.CardSettings.DefaultSectorBottom, "CardSettings.DefaultSectorBottom"),
            new("Card sector place", "63", Core.Cards.CardLines.SectorSessions, "CardLines.SectorSessions"),
            new("Card cover floor", "2", Core.Cards.CardSettings.DefaultCoverFloor, "CardSettings.DefaultCoverFloor"),
            new("Card held share", "0.75", (decimal)Core.Cards.CardSettings.DefaultHeldShare, "CardSettings.DefaultHeldShare"),
            new("Card round trip", "0.10", (decimal)Core.Cards.CardSettings.DefaultRoundTripRisks, "CardSettings.DefaultRoundTripRisks"),
            // The card's plan in money and its sixth line, 16.2.
            new("Card position cap", "0.2", Core.Cards.AccountSettings.ProposedCap, "AccountSettings.ProposedCap"),
            new("Card sector open trades", "2", Core.Cards.CardLines.SectorOpenWarnAt, "CardLines.SectorOpenWarnAt"),
            // What could hit a pick and the operator's record, 16.3.
            new("Dividend calendar sessions", "21", Worker.Calendar.CalendarFetcher.DividendSessions, "CalendarFetcher.DividendSessions"),
            new("Operator's record minimum", "20", Core.Cards.TakenWalk.RecordMinimum, "TakenWalk.RecordMinimum"),
            new("Card hold with no cap", "21", Core.Cards.CardHitsReading.UncappedSessions, "CardHitsReading.UncappedSessions"),
            // The dividend's steps a card reads its interval from where none is kept, the 16.3 correction of 2026-10-10.
            new("Dividend step", "0.0002", Core.Cards.CardHitsReading.SmallestStep, "CardHitsReading.SmallestStep"),
            new("Dividend step", "0.20", Core.Cards.CardHitsReading.LargestStep, "CardHitsReading.LargestStep"),
            new("Near a level", "1", (decimal)Api.Reading.UniverseScreen.NearLevel, "UniverseScreen.NearLevel"),
            new("Correction notice age", "30", Web.App.SinglePageApp.CorrectionAgeDays, "SinglePageApp.CorrectionAgeDays"),
            new("Queue window", "14", Api.Reading.QueueScreen.Window, "QueueScreen.Window"),
            new("Report page's day limits", "45", Core.Cards.CardLines.ClearOfTheNewest, "CardLines.ClearOfTheNewest"),
            new("Report page's day limits", "200", Core.Report.OldFilings.MostDays, "OldFilings.MostDays"),
            // The data check, 23.1.
            new("The data check's volume", "31", Core.History.DataCheck.Around, "DataCheck.Around"),
            new("The data check's volume", "31", Core.History.DataCheck.Around, "DataCheck.Around"),
            new("The data check's volume", "100,000", (decimal)Core.History.DataCheck.ThinMedian, "DataCheck.ThinMedian"),
            new("The data check's volume", "0.25", (decimal)Core.History.DataCheck.NoVolumeShare, "DataCheck.NoVolumeShare"),
            new("The data check's volume", "1.5", (decimal)Core.History.DataCheck.HeavyMultiple, "DataCheck.HeavyMultiple"),
            new("The data check's jumps", "0.25", Core.History.DataCheck.JumpLimit, "DataCheck.JumpLimit"),
            new("The data check's jumps", "10", Core.History.DataCheck.WideStocks, "DataCheck.WideStocks"),
            new("The data check's jumps", "3", Core.History.DataCheck.SpikeSessions, "DataCheck.SpikeSessions"),
            new("The data check's jumps", "0.10", Core.History.DataCheck.SpikeWithin, "DataCheck.SpikeWithin"),
            new("The data check's starts to read", "0.25", (decimal)Core.History.DataCheck.WhenIssuedShare, "DataCheck.WhenIssuedShare"),
            new("The data check's starts to read", "31", Core.History.DataCheck.Around, "DataCheck.Around"),
            new("The data check's starts to read", "20", Core.History.DataCheck.EmergenceGap, "DataCheck.EmergenceGap"),
            new("A history's end", "10", Core.History.HistoryEnd.RemovalTakesEffect, "HistoryEnd.RemovalTakesEffect"),
            new("A history's end", "30", Core.History.HistoryEnd.ListingMoveDays, "HistoryEnd.ListingMoveDays"),
            new("The verdict across the indices", "63", Core.Returns.Blocks.Sessions, "Blocks.Sessions"),
            new("The verdict across the indices", "0.05", (decimal)Core.Loop.LoopGate.Level, "LoopGate.Level"),
            new("The verdict across the indices", "12", Core.Loop.LoopGate.RunsAYear, "LoopGate.RunsAYear"),
            new("The verdict across the indices", "2", Core.Loop.PooledJudge.FewestIndices, "PooledJudge.FewestIndices"),
            new("The verdict across the indices", "0.05", (decimal)Core.Loop.PooledJudge.FalsePassesAYear(1), "PooledJudge.FalsePassesAYear(1)"),

            // The per-rule test over the long history, 23.7, the figures in the row's order.
            new("The per-rule test over the long history", "2008", Core.Loop.LongTest.PriceFirstTestYear, "LongTest.PriceFirstTestYear"),
            new("The per-rule test over the long history", "2016", Core.Loop.LongTest.FirstTestYear(Core.Families.DriftRule.Name, "GSPC"), "LongTest.Measured's drift"),
            new("The per-rule test over the long history", "2016", Core.Loop.LongTest.FirstTestYear(Core.Families.ImprovingRule.Name, "GSPC"), "LongTest.Measured's Fundamentals on the S&P 500"),
            new("The per-rule test over the long history", "2016", Core.Loop.LongTest.FirstTestYear(Core.Families.ImprovingRule.Name, "MID"), "LongTest.Measured's Fundamentals on the S&P 400"),
            new("The per-rule test over the long history", "2017", Core.Loop.LongTest.FirstTestYear(Core.Families.ImprovingRule.Name, "SML"), "LongTest.Measured's Fundamentals on the S&P 600"),
            new("The per-rule test over the long history", "2023", Core.Loop.LongTest.FirstTestYear(Core.Families.HeavyweightRule.Name, "GSPC"), "LongTest.Measured's heavyweights on the S&P 500"),
            new("The per-rule test over the long history", "2015", Core.Loop.LongTest.FirstTestYear(Core.Families.HeavyweightRule.Name, "MID"), "LongTest.Measured's heavyweights on the S&P 400"),
            new("The per-rule test over the long history", "2016", Core.Loop.LongTest.FirstTestYear(Core.Families.HeavyweightRule.Name, "SML"), "LongTest.Measured's heavyweights on the S&P 600"),
            new("The per-rule test over the long history", "3", (decimal)Core.Loop.LongTest.Cap.TotalHours, "LongTest.Cap"),
            new("The per-rule test over the long history", "2", (decimal)Core.Loop.LongTest.StandardErrors, "LongTest.StandardErrors"),
            new("The per-rule test over the long history", "0.15", (decimal)Core.Loop.LongTest.Margin, "LongTest.Margin"),
            new("The per-rule test over the long history", "42,489", Core.Loop.LongTest.FewestDraws, "LongTest.FewestDraws"),
            new("The per-rule test over the long history", "20,000", Core.Loop.LongTest.LeastDraws, "LongTest.LeastDraws"),
            new("The per-rule test over the long history", "3", (decimal)Core.Loop.LongTest.Cap.TotalHours, "LongTest.Cap"),

            // The buy and sell points, 23.8, the figures in the row's order.
            new("The buy and sell points", "3", Core.Loop.PlanPoints.Zones.Count, "PlanPoints.Zones"),
            new("The buy and sell points", "20", Core.Loop.PlanPoints.AverageSessions, "PlanPoints.AverageSessions"),
            new("The buy and sell points", "5", Core.Loop.PlanPoints.Windows[0], "PlanPoints.Windows"),
            new("The buy and sell points", "10", Core.Loop.PlanPoints.Windows[1], "PlanPoints.Windows"),
            new("The buy and sell points", "20", Core.Loop.PlanPoints.Windows[2], "PlanPoints.Windows"),
            new("The buy and sell points", "0.75", (decimal)Core.Loop.PlanPoints.TypicalDays[0], "PlanPoints.TypicalDays"),
            new("The buy and sell points", "1", (decimal)Core.Loop.PlanPoints.TypicalDays[1], "PlanPoints.TypicalDays"),
            new("The buy and sell points", "1.5", (decimal)Core.Loop.PlanPoints.TypicalDays[2], "PlanPoints.TypicalDays"),
            new("The buy and sell points", "2", (decimal)Core.Loop.PlanPoints.TypicalDays[3], "PlanPoints.TypicalDays"),
            new("The buy and sell points", "296", Core.Loop.PlanPoints.Combinations.Count, "PlanPoints.Combinations"),
            new("The buy and sell points", "100", Core.Loop.PlanPoints.FewestFills, "PlanPoints.FewestFills"),

            // The sector splits, 23.9, the figures in the row's order.
            new("The sector splits", "5", Core.History.SectorSplits.ChangeDays, "SectorSplits.ChangeDays"),
            new("The sector splits", "20", Core.History.SectorSplits.AverageDays, "SectorSplits.AverageDays"),
            new("The sector splits", "63", Core.History.SectorSplits.ReturnDays, "SectorSplits.ReturnDays"),
            new("The sector splits", "20", Core.History.SectorSplits.AverageDays, "SectorSplits.AverageDays"),
            new("The sector splits", "50", Core.History.SectorSplits.SideTrades, "SectorSplits.SideTrades"),
            new("The sector splits", "126", Web.App.SinglePageApp.NewsMoodSessions, "SinglePageApp.NewsMoodSessions"),

            // The long history's membership, 23.3, the figures in the rows' order.
            new("The long history's stop", "0.90", (decimal)Core.History.LongFloors.HoldingsStop, "LongFloors.HoldingsStop"),
            new("The long history's stop", "0.90", Core.History.LongFloors.ValueStop, "LongFloors.ValueStop"),
            new("The long history's stop", "0.5", Core.History.LongFloors.FellBy, "LongFloors.FellBy"),
            new("The long history's stop", "2004", Core.History.LongFloors.LowerFrom, "LongFloors.LowerFrom"),
            new("The long history's stop", "2008", Core.History.LongFloors.LowerThrough, "LongFloors.LowerThrough"),
            new("The long history's hand check", "30", Worker.History.LongMembers.SampleOf, "LongMembers.SampleOf"),
            new("The long history's hand check", "2", Worker.History.LongMembers.WrongAtMost, "LongMembers.WrongAtMost"),
            new("The long history's hand check", "30", Worker.History.LongMembers.SampleOf, "LongMembers.SampleOf"),
            new("The long history's keys", "2", Core.History.LongMatching.PriceQuarters, "LongMatching.PriceQuarters"),
            new("The long history's keys", "2", Core.History.LongMatching.PriceQuarters, "LongMatching.PriceQuarters, the fewest quarter ends a run holds"),
            new("The long history's keys", "2", Core.History.LongMatching.LongestRun, "LongMatching.LongestRun"),
            new("The long history's keys", "25", Core.History.LongNames.RareAt, "LongNames.RareAt"),
            new("The long history's keys", "4", Core.History.LongNames.OlderForms, "LongNames.OlderForms"),
            new("The long history's keys", "6", Worker.History.LongMembers.FilersRead, "LongMembers.FilersRead"),
            new("The long history's left-out kinds", "12", Core.History.LongLeaving.MonthsBefore, "LongLeaving.MonthsBefore"),
            new("The long history's left-out kinds", "24", Core.History.LongLeaving.MonthsAfter, "LongLeaving.MonthsAfter"),
            new("The long history's left-out kinds", "15", Core.History.LongLeaving.WentOnAfterMonths, "LongLeaving.WentOnAfterMonths"),

            // The long history's prices, 23.4, the figures in the row's order.
            new("The long history's prices", "2004", Core.History.LongPrices.From.Year, "LongPrices.From's year"),
            new("The long history's prices", "3", Core.History.LongPrices.RequestsACode, "LongPrices.RequestsACode"),
            new("The long history's prices", "1.2", (decimal)Core.History.LongPrices.SecondsARequest, "LongPrices.SecondsARequest"),
            new("The long history's prices", "2018", Core.History.LongPrices.PrintsBefore.Year, "LongPrices.PrintsBefore's year"),
            new("The long history's prices", "0.98", (decimal)Core.History.LongPrices.SpanPricedShare, "LongPrices.SpanPricedShare"),
            new("The long history's prices", "0.95", (decimal)Core.History.LongPrices.OneSeriesShare, "LongPrices.OneSeriesShare"),
            new("The long history's prices", "20", Core.History.LongPrices.OneSeriesSessions, "LongPrices.OneSeriesSessions"),
            new("The long history's prices", "2012", Core.History.LongSpans.ProviderFrom.Year, "LongSpans.ProviderFrom's year"),
            new("The long history's prices", "5", Core.History.LongPrices.CountMargin, "LongPrices.CountMargin"),
            new("The long history's prices", "2018", Core.History.LongPrices.FallbackFrom.Year, "LongPrices.FallbackFrom's year"),
            new("The long history's prices", "10", Core.History.LongPrices.DepartedDays, "LongPrices.DepartedDays"),

            // The long history's first test years, 23.5, the figures in the row's order.
            new("The long history's first test years", "0.7", (decimal)Worker.History.LongFactPull.SecondsARequest, "LongFactPull.SecondsARequest"),
            new("The long history's first test years", "2015", Core.History.LongFacts.Before.Year, "LongFacts.Before's year"),
            new("The long history's first test years", "3", Core.History.LongFirstYears.LearningYears, "LongFirstYears.LearningYears"),
            new("The long history's first test years", "0.90", (decimal)Core.History.LongFirstYears.ScoreShare, "LongFirstYears.ScoreShare"),
            new("The long history's first test years", "400", Worker.History.LongFirstYearReader.CountWithinDays, "LongFirstYearReader.CountWithinDays"),
            new("The long history's first test years", "1", Core.History.LongFirstYears.EstimateWithin, "LongFirstYears.EstimateWithin"),
            new("The long history's first test years", "0.80", (decimal)Core.History.LongFirstYears.SurpriseShare, "LongFirstYears.SurpriseShare"),
            new("The long history's first test years", "2019", Core.History.LongFirstYears.DriftFallback, "LongFirstYears.DriftFallback"),
            new("The long history's first test years", "30", Worker.History.LongFirstYearReader.PricedAfterDays, "LongFirstYearReader.PricedAfterDays"),
            new("The long history's first test years", "3", Worker.History.LongFirstYearReader.Largest, "LongFirstYearReader.Largest"),

            // The long tables' budget, 23.6, the figures in the row's order.
            new("The long tables' budget", "4.5", (decimal)Core.History.LongLedger.BudgetGigabytes, "LongLedger.BudgetGigabytes"),
            new("The long tables' budget", "5.82", (decimal)Core.History.LongLedger.StoreBeforeGigabytes, "LongLedger.StoreBeforeGigabytes"),
            new("The long tables' budget", "2005", Core.History.LongLedger.From.Year, "LongLedger.From's year"),
            new("The long tables' budget", "2018", Core.History.LongLedger.Through.Year, "LongLedger.Through's year"),
            new("The long tables' budget", "2019", Core.History.LongLedger.StandingFrom.Year, "LongLedger.StandingFrom's year"),
            new("The long tables' budget", "25", Worker.Ledger.SetupLedger.CheckPerYear, "SetupLedger.CheckPerYear"),
            new("The long tables' budget", "2", (decimal)Core.History.LongLedger.OlderJumpsTimes, "LongLedger.OlderJumpsTimes"),
            new("The long tables' budget", "20", (decimal)Core.History.LongLedger.OutlyingRisks, "LongLedger.OutlyingRisks"),
            new("The live line's wait", "26", Core.Verdicts.VerdictArithmetic.LiveLineWait, "VerdictArithmetic.LiveLineWait"),
            new("The bar's search and light", "8", SinglePageApp.FoundShown, "SinglePageApp.FoundShown"),
            new("The bar's search and light", "5", SinglePageApp.LightEvery / 60000, "SinglePageApp.LightEvery, in minutes"),
            new("A page's headings", "30", EquityBrief.Web.Marks.Headings.Column, "Headings.Column"),
            new("A page's headings", "80", EquityBrief.Web.Marks.Headings.Page, "Headings.Page"),
            new("A table's repeated rows", "5", EquityBrief.Web.Marks.RepeatedRows.Rows, "RepeatedRows.Rows"),
            new("A table's repeated rows", "3", EquityBrief.Web.Marks.RepeatedRows.Words, "RepeatedRows.Words"),
            new("A page's repeated sentences", "25", EquityBrief.Web.Marks.RepeatedSentences.Length, "RepeatedSentences.Length"),
            new("A page's repeated sentences", "3", EquityBrief.Web.Marks.RepeatedSentences.Times, "RepeatedSentences.Times"),
            new("A page as it opens", "600", EquityBrief.Web.Marks.OpenedParts.Kilobytes, "OpenedParts.Kilobytes"),
            new("A page as it opens", "20,000", EquityBrief.Web.Marks.OpenedParts.Words, "OpenedParts.Words"),
            new("A page as it opens", "20", EquityBrief.Web.Marks.MarkRenderer.NewsShown, "MarkRenderer.NewsShown"),
            new("A page as it opens", "25", SinglePageApp.MarksAPage, "SinglePageApp.MarksAPage"),
            new("A page as it opens", "50", EquityBrief.Web.Marks.MarkRenderer.UniverseRowsAtOnce, "MarkRenderer.UniverseRowsAtOnce"),
            new("A trade's per cent of cost", "0.05", Api.Reading.SiteSweep.OfCostWithin, "SiteSweep.OfCostWithin"),
            new("A figure with no dollar sign", "10", EquityBrief.Web.Marks.MoneyWords.LeastUnsigned, "MoneyWords.LeastUnsigned"),
        ];
    }

    [Fact]
    public void EveryRestatementOfAFigureTheCodeHoldsAgreesWithItInEveryDocumentThatStatesIt()
    {
        var documents = StatedFigures.Documents.ToDictionary(
            path => path,
            path => StatedFigures.Prose(path, Corpus.Read(path)),
            StringComparer.Ordinal);

        var restatements = Restatements();
        var counted = restatements.Sum(restatement => restatement.Statements.Values.Sum());

        Assert.True(counted >= 70, $"Counted {counted} restatements in advance, expected at least 70.");
        Assert.Empty(StatedFigures.Disagreeing(documents, restatements));
    }

    static IReadOnlyList<Restatement> Restatements()
    {
        // The bound's arithmetic, from the figures section 17's row states.
        var bound = string.Join(" ", ArchitectureTables.In(File.ReadAllText(Repository.Architecture))
            .Single(table => table.Heading == Scope.LimitsTable)
            .Body.Single(cells => cells.Count > 2 && cells[0] == "Rule versions scored at once"));

        decimal Read(string pattern) =>
            decimal.Parse(Regex.Match(bound, pattern).Groups[1].Value, CultureInfo.InvariantCulture);

        var night = Read(@"(\d+) seconds over the steps before the close");
        var levels = Read(@"a level stage of (\d+) seconds");
        var ladders = Read(@"a ladder stage of (\d+) at");
        var names = Read(@"a ladder stage of \d+ at (\d+) names");
        var worst = (decimal)RuleVersions.WorstCaseSeconds((double)levels, (double)ladders);

        const string Architecture = "docs/ARCHITECTURE.html";
        const string Schema = "docs/SCHEMA.md";
        const string Plan = "docs/BUILD_PLAN.md";
        const string Runbook = "docs/RUNBOOK.md";
        const string Decisions = "docs/DECISIONS.md";

        static Dictionary<string, int> In(params (string Path, int Count)[] counts) =>
            counts.ToDictionary(count => count.Path, count => count.Count, StringComparer.Ordinal);

        return
        [
            new("the merge distance's cap", RuleVersions.MostOfTheMergeDistance,
                [@"{N}\s+(?:windows|rows)\s+of\s+the\s+merge\s+distance(?!\s+would\b)"],
                In((Architecture, 1), (Schema, 1), (Plan, 2), (Runbook, 1), (Decisions, 2))),
            new("each other rule's cap", RuleVersions.MostPerRule,
                [@"{N}\s+of\s+each\s+(?:of\s+the\s+)?other\b"],
                In((Architecture, 1), (Schema, 1), (Plan, 2), (Runbook, 1), (Decisions, 1))),
            new("the windows open at once", RuleVersions.MostAtOnce,
                [@"among\s+them,\s+(?:which\s+is\s+)?{N}\s+at\s+once", @"{N}\s+is\s+the\s+sum\s+of\s+the\s+caps"],
                In((Architecture, 2), (Plan, 2))),
            new("the ladder rules", LadderRules.All.Count,
                [@"{N}\s+ladder\s+rules\s+the\s+build\s+carries", @"\bthe\s+{N}\s+rules\s+and\s+the\s+names"],
                In((Schema, 1), (Runbook, 1))),
            new("the ladder rules other than the merge distance", LadderRules.All.Count - 1,
                [@"the\s+other\s+{N}\s+ladder\s+rules"],
                In((Architecture, 1))),
            new("the night the bound is measured on, in seconds", night,
                [@"{N}\s+seconds\s+over\s+(?:the\s+steps\s+before\s+the\s+close|steps\s+\d+\s+to\s+\d+)", @"on\s+a\s+{N}\s+second\s+night"],
                In((Architecture, 1), (Plan, 2), (Decisions, 1))),
            new("that night's level stage, in seconds", levels,
                [@"level\s+stage\s+(?:of\s+)?{N}\s+seconds"],
                In((Architecture, 1), (Plan, 2))),
            new("that night's ladder stage, in seconds", ladders,
                [@"ladder\s+stage\s+(?:of\s+)?{N}\s+at\b", @"every\s+other\s+version\s+{N}\b", @"replay\s+the\s+ladder\s+stage\s+at\s+{N}\b"],
                In((Architecture, 2), (Plan, 2), (Decisions, 1))),
            new("the names that night ran over", names,
                [@"ladder\s+stage\s+(?:of\s+)?\d+\s+at\s+{N}\s+names"],
                In((Architecture, 1), (Plan, 2))),
            new("a merge distance version's replay, in seconds", levels + ladders,
                [@"merge\s+distance\s+version\s+costs\s+{N}\s+seconds", @"replay\s+the\s+level\s+stage\s+at\s+{N}\s+seconds"],
                In((Architecture, 1), (Decisions, 1))),
            new("the fullest register's replays, in seconds", worst,
                [@"(?:others|ladder\s+replays),\s+{N}\s+seconds", @"adds\s+{N}\s+seconds"],
                In((Architecture, 1), (Plan, 1), (Decisions, 1))),
            new("the night at the fullest register, in seconds", night + worst,
                [@"(?:puts\s+the\s+night\s+at|sits\s+at)\s+{N}\b"],
                In((Architecture, 1), (Plan, 2))),
            new("the night's deadline, in seconds", (decimal)RetryPolicy.Standard.Deadline.TotalSeconds,
                [@"(?:against|inside)\s+(?:a|the)\s+deadline\s+of\s+{N}\b"],
                In((Architecture, 1), (Plan, 2), (Decisions, 1))),
            new("the merge distance versions the fullest register replays", RuleVersions.MostOfTheMergeDistance - 1,
                [@"replays\s+{N}\s+merge\s+distance\s+versions?\b", @"replays\s+{N}\s+of\s+the\s+first\b", @"\bat\s+{N}\s+level\s+replays?\s+and\b"],
                In((Architecture, 1), (Plan, 1), (Decisions, 1))),
            new("the other versions the fullest register replays", (LadderRules.All.Count - 1) * (RuleVersions.MostPerRule - 1),
                [@"and\s+{N}\s+others,", @"and\s+{N}\s+of\s+the\s+second\b", @"and\s+{N}\s+ladder\s+replays,\s+\d+\s+seconds"],
                In((Architecture, 1), (Plan, 1), (Decisions, 1))),
            new("the candidate family's maximum", CandidateFamily.Maximum,
                [@"maximum\s+family\s+size\s+of\s+{N}\b", @"the\s+other,\s+at\s+most\s+{N}\b", @"family\s+of\s+{N},\s+needs", @"family\s+is\s+at\s+most\s+{N}\b", @"{N}\s+is\s+the\s+size\s+at\s+which"],
                In((Architecture, 3), (Plan, 2))),
            new("the registration past the family's maximum", CandidateFamily.Maximum + 1,
                [@"\ba\s+{O}\s+candidate\b"],
                In((Runbook, 1))),
            new("a setup's session cap", ForwardReturnSeries.SetupSessionCap,
                [@"(?:\bor|cap\s+of|Neither,)\s+{N}\s+sessions\b"],
                In((Architecture, 2), (Plan, 1), (Decisions, 1))),
            new("the resolved setups a verdict waits on", ReasonVerdict.MinimumResolved,
                [@"minimum\s+(?:is|of)\s+(?<n>\d+)\b", @"(?<n>\d+)\s+because\s+it\s+is\s+the\s+minimum", @"(?<n>\d+)\s+resolved\s+setups,\s+which\s+is\s+the\s+minimum", @"rather\s+than\s+(?<n>\d+)\s+rows\s+however"],
                In((Plan, 4), (Decisions, 2))),
            new("the listing sessions a verdict waits on", ReasonVerdict.MinimumSessions,
                [@"at\s+least\s+{N}\s+distinct\s+listing\s+sessions"],
                In((Architecture, 1), (Plan, 1), (Decisions, 1))),
            new("the live reasons' family", ReasonVerdict.LiveFamily,
                [@"live\s+reasons\s+are\s+(?:one\s+|a\s+)?family\s+of\s+{N}\b"],
                In((Architecture, 1), (Plan, 1))),
            new("the merge distance, in typical moves", (decimal)RuleVersionScorer.LiveParameters(LadderRules.MergeDistance)["typicalMoveMultiple"],
                [@"closer\s+than\s+{N}\s+a\s+typical\s+day's\s+move", @"{N}\s+a\s+typical\s+day's\s+move\s+is\s+the\s+merge\s+distance", @"merge\s+distance\s+{N}\s+a\s+typical\s+day's\s+move", @"merged\s+into\s+bands\s+within\s+{N}\s+a\s+typical", @"anchors\s+sit\s+more\s+than\s+{N}\s+a\s+typical", @"narrower\s+than\s+{N}\s+a\s+typical"],
                In((Architecture, 4), (Plan, 2), (Decisions, 1))),
        ];
    }

    [Fact]
    public void ACensusOrARestatementThatNoLongerMatchesTheDocumentIsReported()
    {
        var limits = new ArchitectureTable(
            Scope.LimitsTable,
            [
                ["Limit", "Value", "Reason", "Asserted by"],
                ["A limit", $"at most 3 things and 40 others ({Corpus.Decision}: A decision 9)", "because 7", "a check"],
            ]);

        var stated = StatedFigures.InValues(limits);

        Assert.Equal([("A limit", "3"), ("A limit", "40")], stated);

        HeldFigure three = new("A limit", "3", 3, "a constant");
        HeldFigure forty = new("A limit", "40", 40, "another");

        Assert.Empty(StatedFigures.Unheld(stated, [three, forty]));
        Assert.Contains("holds 4", Assert.Single(StatedFigures.Unheld(stated, [three with { Holds = 4 }, forty])), StringComparison.Ordinal);
        Assert.Contains("which no census entry holds", Assert.Single(StatedFigures.Unheld(stated, [three])), StringComparison.Ordinal);
        Assert.Contains("does not state", Assert.Single(StatedFigures.Unheld(stated, [three, forty, new("A limit", "7", 7, "a third")])), StringComparison.Ordinal);
        Assert.Contains("does not stand", Assert.Single(StatedFigures.Unheld(stated, [three, forty with { Holds = null, Stands = () => false }])), StringComparison.Ordinal);
        Assert.Contains("nothing checked", Assert.Single(StatedFigures.Unheld(stated, [three, forty with { Holds = null }])), StringComparison.Ordinal);

        var cap = new Restatement(
            "a cap",
            2,
            [@"{N}\s+windows\s+of\s+the\s+merge\s+distance"],
            new Dictionary<string, int>(StringComparer.Ordinal) { ["a.md"] = 1 });

        Dictionary<string, string> Saying(string text) => new(StringComparer.Ordinal) { ["a.md"] = text };

        Assert.Empty(StatedFigures.Disagreeing(Saying("at most two windows of the merge distance"), [cap]));
        Assert.Contains("and the code holds 2", Assert.Single(StatedFigures.Disagreeing(Saying("at most three windows of the merge distance"), [cap])), StringComparison.Ordinal);
        Assert.Contains("0 time(s), and 1 are counted", Assert.Single(StatedFigures.Disagreeing(Saying("at most a pair of windows of the merge distance"), [cap])), StringComparison.Ordinal);
        Assert.Contains("not a document this reads", Assert.Single(StatedFigures.Disagreeing(new Dictionary<string, string>(StringComparer.Ordinal), [cap])), StringComparison.Ordinal);

        // A superseded decision is what was held, so its figure is not read.
        var decisions = StatedFigures.Prose(
            "docs/DECISIONS.md",
            "**A decision** at most two windows of the merge distance.\n\n## Previously decided\n\n**An old one** at most three windows of the merge distance.");

        Assert.Empty(StatedFigures.Disagreeing(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["docs/DECISIONS.md"] = decisions },
            [cap with { Statements = new Dictionary<string, int>(StringComparer.Ordinal) { ["docs/DECISIONS.md"] = 1 } }]));

        Assert.Equal(9m, StatedFigures.ValueOf("ninth"));
        Assert.Equal(1137m, StatedFigures.ValueOf("1,137"));
        Assert.Equal(0.5m, StatedFigures.ValueOf("half"));
        Assert.Throws<FormatException>(() => StatedFigures.ValueOf("a pair"));
    }

    [Fact]
    public void TheFrameworkTheSpecsStateIsTheOneTheBuildUses()
    {
        var built = Versions.FrameworkIn(File.ReadAllText(Repository.DirectoryBuildProps));
        var specs = Specs();
        var stated = Versions.MentionsIn(specs, Framework);

        // Two scopes, and only the second carries the property. The documents
        // opened is a fact about the corpus, so it is context and carries no
        // floor: a floor on it is satisfied by opening a document, and a run
        // finding no mention in any of them would pass having compared nothing.
        //
        // The comparisons are what this check is about. That number cannot be
        // moved by adding a document or by adding a sentence, only by a mention
        // that agrees with the build file, which is the thing being pinned.
        Assert.True(
            stated.Count >= 2,
            $"Compared {stated.Count} framework mentions against {Repository.DirectoryBuildProps}, " +
            $"expected at least 2, over {specs.Count} specs read.");

        Assert.Empty(Versions.Disagreeing(stated, built, "framework mention"));
    }

    [Fact]
    public void TheFeatureBandTheSpecsStateIsTheOneGlobalJsonPins()
    {
        var pinned = Versions.FeatureBand(Versions.SdkVersionIn(File.ReadAllText(Repository.SdkPin)));
        var specs = Specs();
        var stated = Versions.MentionsIn(specs, Band);

        Assert.True(
            stated.Count >= 2,
            $"Compared {stated.Count} band mentions against {Repository.SdkPin}, " +
            $"expected at least 2, over {specs.Count} specs read.");

        Assert.Empty(Versions.Disagreeing(stated, pinned, "band mention"));
    }

    [Fact]
    public void TheWorkflowInstallsAnSdkThePinWillAccept()
    {
        var sdk = Versions.SdkVersionIn(File.ReadAllText(Repository.SdkPin));
        var framework = Versions.FrameworkIn(File.ReadAllText(Repository.DirectoryBuildProps));
        var installs = Versions.Occurrences(File.ReadAllText(Repository.Workflow), "dotnet-version: '[^']+'");

        Assert.True(installs.Count >= 2, $"Found {installs.Count} install steps, expected at least 2.");
        Assert.All(installs, step => Assert.Equal(Versions.MajorMinor(sdk), Versions.MajorMinor(step)));
        Assert.Equal(Versions.MajorMinor(sdk), Versions.MajorMinor(framework));
    }

    [Fact]
    public void TheCheckReportsVersionsThatDisagree()
    {
        // The permanent proof that the assertions above can fail: every
        // extractor returns a different value for different input.
        Assert.Equal("net9.0", Versions.Occurrences("targeting `net9.0`", @"net[0-9]+\.[0-9]+").Single());
        Assert.Equal("9.0", Versions.MajorMinor("net9.0"));
        Assert.Equal("10.0.4xx", Versions.FeatureBand("10.0.400"));
    }

    [Fact]
    public void AVersionThatCannotBeReadFailsRatherThanDefaulting()
    {
        Assert.Throws<FormatException>(() => Versions.MajorMinor("no version here"));
        Assert.Throws<FormatException>(() => Versions.FeatureBand("10.0"));
    }

    [Fact]
    public void ADocumentStatingAVersionTheBuildDoesNotIsReported()
    {
        // The permanent proof over a constructed corpus, naming the document
        // rather than only the value, which is what a person needs to open.
        var documents = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["agrees.md"] = "the projects target `net10.0`",
            ["disagrees.md"] = "the projects target `net9.0`",
        };

        var disagreeing = Versions.Disagreeing(
            Versions.MentionsIn(documents, Framework), "net10.0", "framework mention");

        Assert.Equal("disagrees.md", Assert.Single(disagreeing).Document);
    }

    [Fact]
    public void AScanThatComparedNothingFailsRatherThanPassingOverAnEmptyResult()
    {
        // The other half, and the one a floor on documents opened would miss.
        // Both documents are read and neither states a framework, so there is
        // nothing to disagree and "none of them disagreed" is vacuously true.
        // Assert.Empty over an empty list passes, so the refusal has to happen
        // before the assertion is reached rather than inside it.
        var documents = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["silent.md"] = "this document states no framework at all",
            ["also-silent.md"] = "and neither does this one",
        };

        var mentions = Versions.MentionsIn(documents, Framework);

        Assert.Empty(mentions);

        var refusal = Assert.Throws<InvalidOperationException>(
            () => Versions.Disagreeing(mentions, "net10.0", "framework mention"));

        Assert.Contains("must fail rather than pass over an empty scan", refusal.Message, StringComparison.Ordinal);
    }
}
