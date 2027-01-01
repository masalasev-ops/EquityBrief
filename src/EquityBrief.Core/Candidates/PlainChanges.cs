using System.Globalization;

namespace EquityBrief.Core.Candidates;

// What a strategy did before one of its versions started, what it did from then on, and why it changed, for a reader who knows
// nothing of how the tool was built: the strategy's evaluator, the first session the version ran, and the three as sentences.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public sealed record PlainChange(string Evaluator, DateOnly From, string Before, string After, string Why);

public static class PlainChanges
{
    // What two words of these sentences and of a version's settings mean, said once beneath them.
    public const string TypicalMove = "A typical daily move is how far that stock moves on an ordinary day.";

    public const string TheRisk = "The risk is what a trade loses if it sells at its stop.";

    const string BoughtAtTheOpen = "It bought at the next open. ";

    const string SetWhenPicked = BoughtAtTheOpen + "It sold after a close under the stop set when it was picked, and took profit at the price level set then.";

    const string ReportDaysLow = "Its stop was the lowest price of the day the stock jumped on its report";

    const string TakesProfitAsBefore = " It takes profit where it did before.";

    const string FirstLevel = "the first level over that price where the stock turned down before";

    const string Tested = "Many ways of buying and selling were tried on past prices. From 2019 on, this one did better than the old one.";

    const string TestedFirst = "Many ways of buying and selling were tried on past prices, and this one did best on the years to 2018.";

    const string TooNear = "That first level was often only a per cent or two over the price paid, so a good trade could win very little. Several ways of taking profit were tried on the years to 2018, and this one did best.";

    const string TriedAgain = "Several ways of buying and taking profit were tried again on the years to 2018, and this one did best.";

    const string EveryTrade = "You asked for every trade to have a price to take profit at. Several ways of setting it were tried on the years to 2018, and this one did best.";

    const string EveryStop = "You asked for every trade to have a stop and a price to take profit at. Several of each were tried on past years, and these did best for this strategy.";

    const string OneList = "Every version is written from one list of settings, so the running one had to name it too.";

    const string TwoMarketChecks = "Its settings did not mention two checks on the whole market: whether the index was over its own average, and whether the VIX, a measure of how nervous investors are, was falling.";

    const string BothOff = "They mention both, switched off. It buys and sells exactly as before.";

    const string TestedTheCheck = "A second version was started on paper to test one of those checks. " + OneList;

    const string OldName = "The setting for when to sell was stored under one name.";

    const string NewName = "It is stored under another. It buys and sells exactly as before.";

    const string NameTaken = "Another part of the tool began to use the old name, so the two could have been mixed up.";

    const string AnyPrice = "It bought at the next open, at whatever price the stock opened.";

    const string InARange = "It buys at the next open only if the stock opens no more than 0.5 typical daily moves over the last close. If it opens higher, an order waits at that price for 2 days. If it opens more than 2 typical daily moves under the close, it buys nothing.";

    const string NoBuyAtAnyPrice = "You did not want an order that buys at any price.";

    const string AtOnce = "It buys at the next open, if the stock opens no more than 0.5 typical daily moves over the last close and no more than 2 under it. If it opens higher, an order waits at the top of that range for 2 days. Its stop, its take-profit and its time limit did not change.";

    const string AtOnceWhy = "In a test over past years, buying straight away ended with more money than waiting. The gain was small enough to be luck. You asked for the change.";

    // What two versions looked for beside what their strategy looks for now, which their settings say too.
    public const string LearnedOrder = "It bought in the order of a score the tool had learned from past results.";

    public const string NeededASign = "It bought only a company with a good sign first: a results release, read by an AI model, that beat what was expected and did not lower the outlook.";

    const string NoSign = "It buys without that sign. The sign still shows on each pick, for information.";

    const string SignFromMemory = "The AI model was trained after many of those releases came out, so its good record on past years could be memory and not skill. You asked for the strategy to buy without it.";

    const string SoldAtThatClose = "It sold at the close of the same day a close, a filing or its time limit decided the sale.";

    const string SellsNextOpen = "It sells at the next open.";

    const string NoOneCould = "That close is known only once the market has shut, so no one could really sell at it. On past years, selling at the next open also left the account with more.";

    static DateOnly On(int year, int month, int day) => new(year, month, day);

    static string Trailed(double moves) =>
        BoughtAtTheOpen + Said($"It sold after a close {moves} typical daily moves under the highest close since it bought, and had no price to take profit at.");

    static string ReportStop(bool least, double times) =>
        ReportDaysLow + (least ? ", at least 1 typical daily move away" : string.Empty) + Said($", and it took profit at the next level up or at {times} times the risk, whichever came first.");

    static string WaitsForAFall(int days, double moves, double stop) =>
        Said($"It waits up to {days} trading days for the price to fall {moves} typical daily moves. It sells after a close {stop} typical daily moves under the price it paid");

    static string WaitsForAZone(int days, string zone, double stop) =>
        Said($"It waits up to {days} trading days for the price to fall back to the {zone} zone under it where it bounced before. It sells after a close {stop} typical daily moves under the price it paid");

    static string Half(double times) =>
        Said($"It sells half after a close up {times} times the risk, and then moves the stop up to the price it paid.");

    static string Beyond(double times) =>
        Said($"the first price where the stock turned down before that is at least {times} times the risk over the price it paid, or at {times} times the risk where there is none.");

    // A monthly strategy's own stop and take-profit beside how it sold before, measured from the price it paid or, for Sector
    // heavyweights, from the close a stock was chosen at.
    static string OwnStop(double stop, string from) => Said($"It also sells at a close {stop} typical daily moves under {from}. ");

    static string OwnHalf(double stop, double times, string from) =>
        OwnStop(stop, from) + Said($"It sells half at a close up {times} times the risk, and moves the stop of the rest up to {from}.");

    static string OwnBeyond(double stop, double times, string from) =>
        OwnStop(stop, from) + Said($"It takes profit at the first price where the stock turned down before that is at least {times} times the risk over {from}, or at {times} times the risk where there is none.");

    const string Paid = "the price it paid";

    const string ChosenAt = "the close it was chosen at";

    const string UntilNoLeader = "It had no stop and no price to take profit at. It sold a stock at a monthly review once it no longer led its sector.";

    const string UntilUnderItsAverage = "It had no stop and no price to take profit at. It sold a stock at a close under its average of the last 200 days.";

    const string UntilNotQualified = "It had no stop and no price to take profit at. It sold a stock at a monthly review once it no longer qualified.";

    static string UntilAFiling(int days) => Said($"It had no stop and no price to take profit at. It sold a stock when a filing dropped its score, or after {days} trading days.");

    static string Said(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    // Every version but each strategy's first, by evaluator and first session, in the order the reasons stand in.
    public static IReadOnlyList<PlainChange> All { get; } =
    [
        new("swing-filter", On(2026, 9, 28),
            "It put its stop and its take-profit at the nearest price levels under and over the stock, however close those were.",
            "It passes over a level that is too close, so an ordinary day does not carry the price past either one.",
            "At the nearest levels, half the stops stood less than one ordinary day's move under the price. A trade could end before the stock had gone anywhere."),
        new("swing-filter", On(2026, 9, 30),
            "It bought two kinds of stock: one that dipped and turned back up, and one that broke out over its recent prices.",
            "It buys only a stock that dips and turns back up.",
            "Breakouts came up only about five times a year, too few to ever tell whether buying them worked. Breakout later became a strategy of its own."),
        new("swing-filter", On(2026, 10, 2),
            "It bought a stock with room to rise at least 1.5 times the risk.",
            "It needs room to rise at least 2 times the risk.",
            "In a test on past years, asking for more room made more for every dollar at risk."),
        new("swing-filter", On(2026, 10, 5),
            "Its settings did not mention whether analysts had raised their profit forecasts for a company.",
            "They mention it, switched off. It buys and sells exactly as before.",
            "A second version was started on paper to test that check. " + OneList),
        new("swing-filter", On(2026, 10, 30),
            "Its settings did not say which copy of a company's filings to read in the check for a weakening business.",
            "They say it, and the check itself stays switched off. It buys and sells exactly as before.",
            "The paper version that tests the check began to read each filing as it was first sent in, so a test of past years never uses a figure no one had yet. " + OneList),
        new("swing-filter", On(2026, 11, 16),
            SetWhenPicked,
            WaitsForAFall(20, 1.13, 4) + ". It takes profit at " + FirstLevel + ", or at 2 times the risk where there is none.",
            TestedFirst),

        new("breakout", On(2026, 10, 5), TwoMarketChecks, BothOff, TestedTheCheck),
        new("breakout", On(2026, 11, 10), Trailed(1.5), WaitsForAFall(20, 2.87, 4) + ", and takes profit at " + FirstLevel + ".", Tested),
        new("breakout", On(2026, 11, 16),
            "It sold the whole trade at the first level over the price it paid where the stock turned down before.",
            Half(3) + " The rest sells at that first level, as before.",
            TooNear),
        new("drift", On(2026, 10, 5), TwoMarketChecks, BothOff, TestedTheCheck),
        new("drift", On(2026, 11, 10), BoughtAtTheOpen + ReportStop(least: false, 2.5), WaitsForAFall(20, 2.22, 4) + "." + TakesProfitAsBefore, Tested),
        new("drift", On(2026, 11, 16),
            "A trade whose price to take profit at was not over the price it paid had none, and waited for its stop or its time limit.",
            "Such a trade takes profit at " + Beyond(2),
            EveryTrade),
        new("dip-500", On(2026, 10, 30), OldName, NewName, NameTaken),
        new("dip-500", On(2026, 11, 10), DipBefore, WaitsForAZone(10, "second", 4) + ", or at its time limit.", Tested),
        new("dip-500", On(2026, 11, 16), DipNoPrice, "It also takes profit after a close up 2 times the risk.", EveryTrade),
        new("heavyweight", On(2026, 11, 16), UntilNoLeader, OwnHalf(2, 3, ChosenAt), EveryStop),
        new("heavyweight", On(2026, 12, 1), AnyPrice, InARange, NoBuyAtAnyPrice),
        new("quality-500", On(2026, 11, 10),
            "It bought the companies with the strongest business first, and of two alike the cheaper one.",
            LearnedOrder,
            "The monthly test put the score forward, and it was switched on by an approval you later said you had not given."),
        new("quality-500", On(2026, 11, 16),
            LearnedOrder + " It had no stop and no price to take profit at.",
            "It buys the companies with the strongest business first again. " + OwnHalf(4, 3, Paid),
            "You took back the approval of that score. " + EveryStop),
        new("quality-500", On(2026, 12, 1), AnyPrice, InARange, NoBuyAtAnyPrice),
        new("improving-500", On(2026, 11, 16), UntilAFiling(126), OwnHalf(2, 1.5, Paid), EveryStop),
        new("improving-500", On(2026, 12, 1), AnyPrice, InARange, NoBuyAtAnyPrice),
        new("improving-500", Paper.NextOpenSales.From, SoldAtThatClose, SellsNextOpen, NoOneCould),

        new("pullback-400", On(2026, 11, 10), SetWhenPicked, WaitsForAZone(20, "third", 4) + "." + TakesProfitAsBefore, Tested),
        new("pullback-400", On(2026, 11, 16),
            "It waited for the price to fall back to the third zone under it where it bounced before, sold after a close 4 typical daily moves under the price it paid, and took profit at the price level set when it was picked.",
            WaitsForAFall(20, 2.16, 3) + ". " + Half(1.5) + " The rest sells at " + FirstLevel + ".",
            TriedAgain),
        new("breakout-400", On(2026, 11, 10), Trailed(3), WaitsForAFall(20, 1.6, 2) + ", and takes profit at " + FirstLevel + ".", Tested),
        new("breakout-400", On(2026, 11, 16),
            "A trade with no level over the price it paid where the stock turned down before had no price to take profit at.",
            "Such a trade takes profit at " + Beyond(3),
            EveryTrade),
        new("drift-400", On(2026, 10, 21),
            "It bought within 3 trading days of a report that sent the stock up at least 1.5 typical daily moves on 2 times its usual volume, while at least 50% of the index's stocks were over their average of the last 200 days. It took profit at no more than 2 times the risk.",
            "It looks for 10 trading days after the report, asks for a rise of 0.5 typical daily moves on 1.25 times the usual volume, and buys after the stock's first lower close. It needs 45% of the index's stocks over that average, and takes profit at no more than 3 times the risk.",
            "The tool had started with the strongest setting of its own search. You chose this one from the same search instead."),
        new("drift-400", On(2026, 11, 10),
            "It bought at the open after the stock's first lower close. " + ReportStop(least: true, 3),
            WaitsForAFall(20, 2.11, 2) + ", and takes profit a part at a time, at each level over that price.",
            Tested),
        new("drift-400", On(2026, 11, 16),
            "It waited for the price to fall 2.11 typical daily moves, and took profit a part at a time, at each level over the price it paid.",
            "It waits for the price to fall 2.23 typical daily moves. " + Half(3) + " The rest sells a part at a time, as before.",
            TriedAgain),
        new("drift-400", On(2026, 12, 28), "It waited up to 20 trading days for the price to fall 2.23 typical daily moves before it bought.", AtOnce, AtOnceWhy),
        new("dip-400", On(2026, 10, 30), OldName, NewName, NameTaken),
        new("dip-400", On(2026, 11, 10), DipBefore,
            "It waits up to 20 trading days for the price to fall back to the second zone under it where it bounced before. It sells after a close under the same stop, or at its time limit.",
            Tested),
        new("dip-400", On(2026, 11, 16), DipNoPrice, Half(3) + " The rest sells at its time limit.", EveryTrade),
        new("heavyweight-400", On(2026, 11, 16), UntilUnderItsAverage, OwnBeyond(4, 3, ChosenAt), EveryStop),
        new("heavyweight-400", On(2026, 12, 1), AnyPrice, InARange, NoBuyAtAnyPrice),
        new("quality-400", On(2026, 11, 16), UntilNotQualified, OwnBeyond(3, 2, Paid), EveryStop),
        new("quality-400", On(2026, 12, 1), AnyPrice, InARange, NoBuyAtAnyPrice),
        new("improving-400", On(2026, 11, 2), NeededASign, NoSign, SignFromMemory),
        new("improving-400", On(2026, 11, 16), UntilAFiling(63), OwnBeyond(4, 3, Paid), EveryStop),
        new("improving-400", On(2026, 12, 1), AnyPrice, InARange, NoBuyAtAnyPrice),
        new("improving-400", Paper.NextOpenSales.From, SoldAtThatClose, SellsNextOpen, NoOneCould),

        new("pullback-600", On(2026, 11, 10), SetWhenPicked, WaitsForAFall(5, 0.84, 4) + "." + TakesProfitAsBefore, Tested),
        new("pullback-600", On(2026, 11, 16),
            "It waited up to 5 trading days for the price to fall 0.84 typical daily moves, and took profit on the whole trade at the price level set when it was picked.",
            "It waits up to 10 trading days for the price to fall 0.98 typical daily moves. " + Half(1.5) + " The rest sells at that price level, as before.",
            TriedAgain),
        new("breakout-600", On(2026, 11, 10), Trailed(3),
            "It waits up to 20 trading days for the price to fall to its average of the last 20 days. It sells after a close 2.5 typical daily moves under the price it paid, and takes profit a part at a time, at each level over that price.",
            Tested),
        new("breakout-600", On(2026, 11, 16),
            "It took profit a part at a time, at each level over the price it paid.",
            Half(3) + " The rest sells a part at a time, as before.",
            "Several ways of taking profit were tried on the years to 2018, and this one did best."),
        new("drift-600", On(2026, 11, 16),
            BoughtAtTheOpen + ReportStop(least: true, 2.5),
            WaitsForAZone(20, "second", 2) + ". " + Half(2) + " The rest sells where it took profit before.",
            TestedFirst),
        new("drift-600", On(2026, 12, 28), "It waited up to 20 trading days for the price to fall back to the second zone under it where it bounced before.", AtOnce, AtOnceWhy),
        new("dip-600", On(2026, 10, 30), OldName, NewName, NameTaken),
        new("dip-600", On(2026, 11, 10), DipBefore, WaitsForAFall(10, 1.51, 4) + ", or at its time limit.", Tested),
        new("dip-600", On(2026, 11, 16), DipNoPrice, "It also takes profit at " + Beyond(1.5), EveryTrade),
        new("heavyweight-600", On(2026, 11, 16), UntilUnderItsAverage, OwnBeyond(2, 1.5, ChosenAt), EveryStop),
        new("heavyweight-600", On(2026, 12, 1), AnyPrice, InARange, NoBuyAtAnyPrice),
        new("quality-600", On(2026, 11, 16), UntilNotQualified, OwnBeyond(4, 2, Paid), EveryStop),
        new("quality-600", On(2026, 12, 1), AnyPrice, InARange, NoBuyAtAnyPrice),
        new("improving-600", On(2026, 11, 2), NeededASign, NoSign, SignFromMemory),
        new("improving-600", On(2026, 11, 16), UntilAFiling(252), OwnHalf(2, 1.5, Paid), EveryStop),
        new("improving-600", On(2026, 12, 1), AnyPrice, InARange, NoBuyAtAnyPrice),
        new("improving-600", Paper.NextOpenSales.From, SoldAtThatClose, SellsNextOpen, NoOneCould),
    ];

    const string DipBefore = BoughtAtTheOpen + "It sold after a close 3 typical daily moves under the one it was picked at, or once the bounce had run: when its 2-day RSI, a measure of how fast a price is rising, closed over 65.";

    const string DipNoPrice = "It had no price to take profit at. A trade ended at its stop or at its time limit.";

    // What changed going into a version: its line, or for one stating the settings an earlier one ran that it went back to them, which
    // is done on the operator's word at any time and so has no line written ahead of it. None for a strategy's first.
    public static PlainChange? Of(string evaluator, RuleRevision revision, IReadOnlyList<RuleRevision> revisions) =>
        All.FirstOrDefault(line => line.Evaluator == evaluator && line.From == revision.From)
        ?? (BackTo(revision, revisions) is { } earlier
            ? new PlainChange(evaluator, revision.From, Said($"It ran the settings of revision {revision.Number - 1}."), Said($"It runs the settings of revision {earlier.Number} again."), "You asked to go back to them.")
            : null);

    // The earlier version whose settings a later one runs again, none where it runs its own or its code alone changed.
    public static RuleRevision? BackTo(RuleRevision revision, IReadOnlyList<RuleRevision> revisions) =>
        revision.Code is null ? revisions.LastOrDefault(one => one.Number < revision.Number && RuleRevisions.Changed(one.Settings, revision.Settings).Count == 0) : null;
}
