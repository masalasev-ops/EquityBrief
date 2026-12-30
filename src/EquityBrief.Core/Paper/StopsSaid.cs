using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// Each way of selling at a stop tested beside today's, in the sentences the standing entry and the monthly run's report both
// state, so the two read alike.
// see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027
public static class StopsSaid
{
    public const string Title = "Stops and stops that follow the price up, tested beside this decision. Nothing here changes how an account sells before the run of 6 Feb 2027";

    public const string NotChosen = NoneChosen + ": the long test has not been walked.";

    // The same where a long test was walked and is left out as old.
    public const string NoneChosen = "No way of selling is chosen yet";

    // What the AI stock picker's cell opens with, its picks having no long history.
    public const string PickersOwn = "No long history: these are its own ended trades since its first night, and they choose nothing.";

    // A half's years, or for the AI stock picker its first night on.
    static string Years(StopAccount account, bool early) => account.IsPicker ? "Since its first night" : early ? TakeProfitSaid.Early : TakeProfitSaid.Late;

    static bool IsBook(StopAccount account) => !account.IsPicker && BookSetups.IsBook(account.Account);

    // The setting a kind of version sells by: the stop during the day alone, or the one its earlier half, or its index's together,
    // chose, read off its paper version once that is entered.
    public static StopSetting? SettingOf(StopAccount account, string kind, IReadOnlyList<StopAccount> accounts) =>
        account.PaperOf(kind)?.Setting ?? (kind == StopVariants.Stop ? StopSetting.StopAlone : StopVariants.ChosenFor(accounts, account.Index, account.Account));

    // What a version does, in one sentence.
    public static string Does(StopAccount account, StopSetting setting) => Capital(StopSettings.Said(setting, IsBook(account))) + ".";

    // How a chosen setting was chosen, read as the choice itself reads it: by the years alone where the test that chose it is left
    // out as old.
    public static string ChosenBy(StopAccount account) =>
        account.Long is null && OldResults.Waits() ? "Chosen over 2005 to 2018."
        : StopVariants.OwnChoice(account) is null ? "Chosen by its index's rules together over 2005 to 2018." : "Chosen by its own years 2005 to 2018.";

    // How the account sold in its long test: as it does today, or at that close for one that has sold at the next open since.
    // see: Fundamentals sells at the next open after the close that decides it
    static string AsTested(StopAccount account) =>
        SoldAtTheCloseUntil(account) is { } until ? "as it sold before " + until : "as it sells today";

    // The day a book's account began to sell at the next open, none for one that sells as its long test did.
    static string? SoldAtTheCloseUntil(StopAccount account) =>
        IsBook(account) && !HowItSells.AtThatClose(account.Account) ? NextOpenSales.From.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : null;

    // A setting's lead in each half against selling as the account did in its long test over the same trades.
    public static IReadOnlyList<string> Long(StopAccount account, StopSetting setting)
    {
        var book = IsBook(account);
        var said = new List<string>();

        foreach (var (early, half) in new[] { (true, account.Long), (false, account.Recent) })
        {
            if (account.IsPicker && early)
            {
                continue;
            }

            if (half?.At(setting) is not { } own || half.At(StopSetting.AsToday) is not { } today)
            {
                said.Add($"{Years(account, early)}: {OldResults.NoneYetOr("not tested yet")}.");

                continue;
            }

            said.Add(string.Create(CultureInfo.InvariantCulture, $"{Years(account, early)}, against {LeadWords.Stocks(account.Account)}: {LeadWords.Said(book, own.Edge)}, and {LeadWords.Beside(book, today.Edge)} {AsTested(account)}, over {own.Counted:#,0} {(book ? "months" : account.IsPicker ? "trades" : "picks")}."));
        }

        return said;
    }

    public static StopSetting NextOpen { get; } = new(null, StopSelling.NextOpen, false);

    // What selling a book's stop at the same close is worth against selling it at the next open, since that close is known only
    // once the market has shut; none for a rule.
    public static string? BothWays(StopAccount account)
    {
        if (!IsBook(account))
        {
            return null;
        }

        var said = new[] { (Early: true, Half: account.Long), (Early: false, Half: account.Recent) }
            .Where(one => one.Half?.At(StopSetting.AsToday)?.Edge is not null && one.Half.At(NextOpen)?.Edge is not null)
            .Select(one => $"{Years(account, one.Early)}, against {LeadWords.Stocks(account.Account)}: {LeadWords.Said(true, one.Half!.At(StopSetting.AsToday)!.Edge)} sold at the close under its stop, {LeadWords.Beside(true, one.Half.At(NextOpen)!.Edge)} sold at the next open")
            .ToArray();

        return said.Length == 0 ? null
            : (SoldAtTheCloseUntil(account) is { } until
                ? $"Since {until} its stop sells at the next open; before, it sold at the close that closed under it, a price known only once the market has shut. "
                : "Its stop today sells at the close that closed under it, a price known only once the market has shut. ") + string.Join("; ", said) + ".";
    }

    // What the long test counted beside a setting's figures, one line a half it walked.
    public static IReadOnlyList<string> Counts(StopAccount account, StopSetting setting) =>
    [
        .. new[] { (Early: true, Half: account.Long), (Early: false, Half: account.Recent) }
            .Where(one => one.Half?.At(setting) is not null)
            .Select(one =>
            {
                var own = one.Half!.At(setting)!;
                var left = one.Half.LeftOut is { } refused ? string.Create(CultureInfo.InvariantCulture, $"; {refused:#,0} left out, since the accounts would refuse them") : string.Empty;
                var unread = one.Half.Unread > 0 ? string.Create(CultureInfo.InvariantCulture, $"; {one.Half.Unread:#,0} not walked again, in neither figure") : string.Empty;
                var calm = own.ReadAsCalm > 0 ? string.Create(CultureInfo.InvariantCulture, $"; {own.ReadAsCalm:#,0} held a day read as calm because no VIX close is stored for the day before") : string.Empty;

                return string.Create(CultureInfo.InvariantCulture, $"{Years(account, one.Early)}: {own.InTheDay:#,0} sold during a day, {own.HeldBoth:#,0} met the stop and the take-profit on one day and count as stopped{left}{unread}{calm}.");
            }),
    ];

    // A paper version's record against its account's over the nights from the day it was entered.
    public static string Paper(StopAccount account, string kind, DateOnly night)
    {
        if (account.PaperOf(kind) is not { } paper)
        {
            return TakeProfitDue.NotTrading;
        }

        var book = IsBook(account);
        var own = PromotionRule.Record(book, paper.Own, paper.Starts, night);
        var today = PromotionRule.Record(book, paper.Account, paper.Starts, night);
        var since = "since " + paper.Starts.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        return own.Closed + today.Closed == 0
            ? $"Trading {since}; no trade has ended yet."
            : $"{TakeProfitSaid.Record(book, own)}, against {TakeProfitSaid.Record(book, today)} as it sells today, {since}.";
    }

    // What the report of the monthly run that decides the take-profit opens with beneath it: each account's two versions.
    public static IReadOnlyList<string> Report(IReadOnlyList<StopAccount> accounts, DateOnly night) =>
    [
        Title + ".",
        .. accounts.SelectMany(account => new[]
            {
                $"  {OwnStepCandidate.NameOf(account.Index)}, {(account.IsPicker ? "the AI stock picker" : SetupNames.ShortOf(account.Account))}:",
            }
            .Concat(StopVariants.Kinds.SelectMany(kind => SettingOf(account, kind, accounts) is not { } setting
                ? [$"    {NotChosen}"]
                : (string[])
                [
                    $"    {Does(account, setting)}{(kind == StopVariants.Chosen ? " " + ChosenBy(account) : string.Empty)}",
                    "      " + (account.IsPicker ? PickersOwn + " " : "Long test. ") + string.Join(" ", Long(account, setting)),
                    "      On paper. " + Paper(account, kind, night),
                ]))
            .Concat(BothWays(account) is { } both ? ["    " + both] : [])),
        string.Empty,
    ];

    static string Capital(string words) => char.ToUpperInvariant(words[0]) + words[1..];
}
