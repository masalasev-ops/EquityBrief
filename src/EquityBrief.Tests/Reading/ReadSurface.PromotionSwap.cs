using EquityBrief.Core.Candidates;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Tests.Reading;

// From 24.23 the swap a promotion makes, over the S&P 500's breakout with one variant and its trades: before the hold on rule
// changes began the variant's case, worked through the case code from its own records with only its figures set to stand, is
// pressed, waits with the night it runs from and can be undone; the next night's own build retires the variant's row and the
// running revision's and registers the variant's settings as revision 2 and revision 1's as a variant, the variant's trades
// counted to revision 2 and revision 1's to the variant it became, worked by hand; and an Undo swaps them back the next night,
// each record back where it was. From the hold's first day on, whatever the date, a press is refused with nothing written and a
// press the night finds is answered refused.
// see: A promotion swaps a running revision and its variant at the start of the next night that runs, each carrying its own record
// see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
public partial class ReadSurface
{
    static readonly DateOnly CaseNight = new(2026, 10, 2);

    static readonly DateOnly SwapNight = new(2026, 11, 9);

    static readonly DateOnly UndoNight = new(2026, 11, 10);

    // The variant's case on the S&P 500 worked by the case code from its own records on the store, with only its three
    // conditions set to stand, and stored at the monthly run of 2026-11.
    static async Task<PromotionCaseView> StandingCaseAsync(TemporaryStore store)
    {
        var reads = new PaperReads(store.DatabaseFile);
        var worked = await PaperWork.WorkAsync(reads, "GSPC", "S&P 500", true, CaseNight, null);
        var rows = PromotionCases.Rows("GSPC", "S&P 500", worked.Sources, worked.Views, worked.Sessions, [], CaseNight);
        var one = rows.SelectMany(row => row.Variants).Single(view => view.Variant == RuleRegister.Slug(ProvisionalBreakout));
        var standing = one with { Conditions = new PromotionConditions(true, true, true), LeftOut = new LeftOutCounts(14, 9) };
        var figures = PromotionCases.Figures(standing);

        store.Execute(
            "INSERT INTO promotion_case (month, index_code, family, variant, night, figures, figures_key, stored_at, run_id) VALUES " +
            $"('2026-11', 'GSPC', 'breakout', '{standing.Variant}', '2026-10-02', '{figures.Replace("'", "''", StringComparison.Ordinal)}', '{PromotionCases.FiguresKey(figures)}', '2026-11-07T13:00:00Z', 'loop-month-2026-11');");

        return standing;
    }

    static IReadOnlyList<(string Candidate, string Parameters)> StandingBreakouts(TemporaryStore store, DateTimeOffset at) =>
        [
            .. CandidateFamily.Standing(new CandidateRegistrar(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile).RowsAsync().GetAwaiter().GetResult(), at)
                .Where(row => row.Candidate == LiveBreakout || row.Candidate == ProvisionalBreakout || row.Candidate == PromotionSwaps.ReplacedName(LiveBreakout, 1))
                .OrderBy(row => FamilyRecords.IsLive(row.Candidate) ? 0 : 1)
                .ThenBy(row => row.Candidate, StringComparer.Ordinal)
                .Select(row => (row.Candidate, row.Parameters)),
        ];

    static long SwapCount(TemporaryStore store, string sql)
    {
        using var connection = store.Open();
        using var command = connection.CreateCommand();

        command.CommandText = sql;

        return Convert.ToInt64(command.ExecuteScalar() ?? 0L, System.Globalization.CultureInfo.InvariantCulture);
    }

    // An account by the name its trades are kept under, a head by its live rule's name in its words.
    static bool KeptUnder(PaperAccountSource account, string name) =>
        account.Listed == name || (account.Standing == PaperAccountView.Live && account.Words == name);

    static async Task<PaperAccountSource[]> AccountsOn(TemporaryStore store, DateOnly night) =>
        [.. (await PaperWork.SourcesAsync(new PaperReads(store.DatabaseFile), "GSPC", "S&P 500", true, night, yours: false)).Accounts];

    [Fact]
    public async Task APromotionSwapsTheRunningRevisionAndItsVariantAtTheNextNightEachCarryingItsOwnRecordAndAnUndoSwapsThemBack()
    {
        using var store = await PaperVariantsStore();
        var standing = await StandingCaseAsync(store);
        var liveParameters = CandidateEvaluator.Write(TheSetupFamilies.Breakouts[0].Parameters);
        var variantParameters = CandidateEvaluator.Write(TheSetupFamilies.Breakouts[^2].Parameters);
        var variantTrades = (await AccountsOn(store, CaseNight)).Single(account => KeptUnder(account, ProvisionalBreakout)).Trades.Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).ToHashSet();
        var liveTrades = (await AccountsOn(store, CaseNight)).Single(account => KeptUnder(account, LiveBreakout));
        long Presses() => SwapCount(store, "SELECT COUNT(*) FROM promotion_press;");

        // The press waits for the next night, which the page names, and can be undone there.
        using (var host = new Host(store.Root, FixedClock.At(new DateTimeOffset(2026, 11, 7, 14, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates)))
        using (var client = host.CreateClient())
        {
            var said = (await CardPress(client, SinglePageApp.CasePostRoute + "GSPC/breakout", [("variant", standing.Variant), ("press", "promote")])).Said;

            Assert.Contains(">Waiting: becomes revision 2 from the night of 5 Oct 2026.<", said, StringComparison.Ordinal);
            Assert.Contains($"Nothing was promoted: {EquityBrief.Api.Reading.ReadApi.AlreadyWaiting}.", (await CardPress(client, SinglePageApp.CasePostRoute + "GSPC/breakout", [("variant", standing.Variant), ("press", "promote")])).Said, StringComparison.Ordinal);

            var page = await client.GetStringAsync("/screens/loop/case");

            Assert.Contains("data-card=\"case-presses\"", page, StringComparison.Ordinal);
            Assert.Contains("<h2>Your presses</h2>", page, StringComparison.Ordinal);
            Assert.Contains("Waiting: becomes revision 2 from the night of ", page, StringComparison.Ordinal);
            Assert.Contains("<input type=\"hidden\" name=\"press\" value=\"undo\">", page, StringComparison.Ordinal);
        }

        // The next night swaps them at its start: the variant's settings under the running revision's name as revision 2, and
        // revision 1's as the variant it became.
        var swap = await new PromotionSwap(FixedClock.At(new DateTimeOffset(2026, 11, 9, 23, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile).NightAsync("night-swap", SwapNight);
        var applied = Assert.Single(swap.Answers);

        Assert.True(applied.Applied);
        Assert.Equal(2, applied.Revision);
        Assert.Equal("Promoted: revision 2 from the night of 9 Nov 2026, revision 1 running on as a variant, each carrying its own record.", applied.Words);
        Assert.NotNull(swap.WroteFrom);
        Assert.Equal([(LiveBreakout, variantParameters), (PromotionSwaps.ReplacedName(LiveBreakout, 1), liveParameters)], StandingBreakouts(store, new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero)));

        // The variant's trades count to revision 2 and revision 1's to the variant it became, worked by hand from the trades
        // each listed before the swap.
        var after = await AccountsOn(store, SwapNight);
        var revision = after.Single(account => KeptUnder(account, LiveBreakout));
        var replaced = after.Single(account => KeptUnder(account, PromotionSwaps.ReplacedName(LiveBreakout, 1)));

        Assert.Equal(variantTrades, revision.Same.Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).ToHashSet());
        Assert.Equal(2, revision.Revisions[^1].Number);
        Assert.Equal(SwapNight, revision.Revisions[^1].From);
        Assert.Equal(
            liveTrades.Trades.Concat(liveTrades.Earlier?.Select(one => (one.Trade, one.Result)) ?? []).Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).ToHashSet(),
            replaced.Same.Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).ToHashSet());
        Assert.DoesNotContain(after, account => KeptUnder(account, ProvisionalBreakout));

        // An Undo swaps them back from the next night, each record back under the name it was kept under.
        using (var host = new Host(store.Root, FixedClock.At(new DateTimeOffset(2026, 11, 10, 14, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates)))
        using (var client = host.CreateClient())
        {
            var press = SwapCount(store, "SELECT MAX(id) FROM promotion_press WHERE press = 'promote';");

            Assert.Contains(">Waiting: the promotion is undone from the night of ", (await CardPress(client, SinglePageApp.CasePostRoute + "GSPC/breakout", [("variant", standing.Variant), ("press", "undo"), ("undoes", press.ToString(System.Globalization.CultureInfo.InvariantCulture))])).Said, StringComparison.Ordinal);
        }

        var undo = await new PromotionSwap(FixedClock.At(new DateTimeOffset(2026, 11, 10, 23, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile).NightAsync("night-undo", UndoNight);

        Assert.True(Assert.Single(undo.Answers).Applied);
        Assert.Equal([(LiveBreakout, liveParameters), (ProvisionalBreakout, variantParameters)], StandingBreakouts(store, new DateTimeOffset(2026, 11, 11, 0, 0, 0, TimeSpan.Zero)));

        var back = await AccountsOn(store, UndoNight);

        Assert.Equal(variantTrades, back.Single(account => KeptUnder(account, ProvisionalBreakout)).Same.Select(one => (one.Trade.Ticker, one.Trade.ListedOn)).ToHashSet());
        Assert.DoesNotContain(back, account => KeptUnder(account, PromotionSwaps.ReplacedName(LiveBreakout, 1)));
        Assert.DoesNotContain(back.Single(account => KeptUnder(account, LiveBreakout)).Same, one => variantTrades.Contains((one.Trade.Ticker, one.Trade.ListedOn)) && !liveTrades.Trades.Any(live => live.Trade.Ticker == one.Trade.Ticker && live.Trade.ListedOn == one.Trade.ListedOn));

        // From the hold's first day on, whatever the date, a press is refused and writes nothing, and a press a night finds is
        // answered refused, both rules standing as they stood.
        var written = Presses();

        foreach (var day in new[] { new DateOnly(2026, 11, 16), new DateOnly(2027, 2, 5), new DateOnly(2027, 2, 8) })
        {
            using (var host = new Host(store.Root, FixedClock.At(new DateTimeOffset(day, new TimeOnly(14, 0), TimeSpan.Zero), SessionZones.UnitedStates)))
            using (var client = host.CreateClient())
            {
                foreach (var (press, said) in new[] { ("promote", "promoted"), ("undo", "undone") })
                {
                    Assert.Contains($"Nothing was {said}: a strategy changes only from the page", (await CardPress(client, SinglePageApp.CasePostRoute + "GSPC/breakout", [("variant", standing.Variant), ("press", press), ("undoes", "1")])).Said, StringComparison.Ordinal);
                }

                Assert.Equal(written, Presses());
            }

            store.Execute(FormattableString.Invariant($"INSERT INTO promotion_press (index_code, family, variant, press, month, pressed_at) VALUES ('GSPC', 'breakout', '{standing.Variant}', 'promote', '2026-11', '{day:yyyy-MM-dd}T22:00:00Z');"));
            written++;

            var refused = await new PromotionSwap(FixedClock.At(new DateTimeOffset(day, new TimeOnly(23, 0), TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile).NightAsync(FormattableString.Invariant($"night-refused-{day:yyyyMMdd}"), day);

            Assert.StartsWith("refused: a strategy changes only from the page", Assert.Single(refused.Answers).Words, StringComparison.Ordinal);
            Assert.Null(refused.WroteFrom);
            Assert.Equal([(LiveBreakout, liveParameters), (ProvisionalBreakout, variantParameters)], StandingBreakouts(store, new DateTimeOffset(day.AddDays(1), TimeOnly.MinValue, TimeSpan.Zero)));
        }
    }

    [Fact]
    public void APromotionsCarriesReadBackAsWrittenAndAnUndoneSwapsCarriesStopAtTheUndo()
    {
        PromotionCarry[] carries = [new("the live a", "the a, b", new DateOnly(2026, 11, 2), SwapNight), new("the a, as revision 1 ran", "the live a", new DateOnly(2026, 11, 2), SwapNight)];

        Assert.Equal(carries, PromotionSwaps.ReadCarries(PromotionSwaps.WriteCarries(carries)));

        PromotionPressRow[] presses = [new(1, "GSPC", "breakout", "v", "promote", null, "2026-11", DateTimeOffset.UnixEpoch), new(2, "GSPC", "breakout", "v", "undo", 1, "2026-11", DateTimeOffset.UnixEpoch)];
        PromotionSwapRow[] answers = [new(1, "GSPC", "breakout", true, "w", 2, "the a, b", "the live a", "the a, as revision 1 ran", carries, SwapNight, DateTimeOffset.UnixEpoch), new(2, "GSPC", "breakout", true, "w", 3, null, null, null, [], UndoNight, DateTimeOffset.UnixEpoch.AddSeconds(1))];

        Assert.Equal(carries, PromotionSwaps.CarriesOf(presses, answers, "GSPC", SwapNight));
        Assert.Empty(PromotionSwaps.CarriesOf(presses, answers, "GSPC", UndoNight));
        Assert.Empty(PromotionSwaps.CarriesOf(presses, answers, "MID", SwapNight));
        Assert.Equal("the breakout, as revision 7 ran", PromotionSwaps.ReplacedName("the live breakout", 7));
        Assert.Equal(new DateOnly(2027, 2, 8), PromotionSwaps.NextNight(new DateOnly(2027, 2, 5)));
    }
}
