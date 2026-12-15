using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Worker.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// The version striking out its account's stocks: after its index's running version has ranked tonight, it takes that
// version's marks less every stock its own account holds or has an order waiting for, as the night's order states left them
// under the operator's account settings, and walks the running version's second round again, asking only the questions such
// a stock won a place in and those its changed winners pass into, every other question's answer reused as asked.
// see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through
public sealed partial class JudgePicker
{
    // The newest run at or before the night that stored the index's order states under the settings.
    const string NewestStates = @"
        SELECT run_id FROM plan_state
        WHERE session_date = (SELECT MAX(session_date) FROM plan_state
                              WHERE session_date <= $day AND index_code = $index
                                AND account_size = $size AND risk_percent = $risk AND position_cap = $cap)
          AND index_code = $index AND account_size = $size AND risk_percent = $risk AND position_cap = $cap
        ORDER BY written_at DESC, run_id DESC LIMIT 1;";

    // Every stock the account holds or has an order waiting for in that run.
    const string HeldOrWaiting = @"
        SELECT DISTINCT ticker FROM plan_state
        WHERE run_id = $run AND index_code = $index AND account_size = $size AND risk_percent = $risk AND position_cap = $cap
          AND who = $who AND kind IN ('waiting', 'bought')
        ORDER BY ticker;";

    Task<IReadOnlySet<string>?> HeldOrWaitingAsync(SqliteConnection connection, JudgeSlot slot, string day, CancellationToken cancellation) =>
        HeldOrWaitingAsync(connection, slot.Index, OrderChanges.VersionWho(slot.Made, NameOf(slot)), PaperFiguresRun.SettingsOf(dataRoot), day, cancellation);

    // The stocks an account holds or has an order waiting for, as the newest run at or before the night stored the index's order
    // states under the settings given; none where no run did.
    public static async Task<IReadOnlySet<string>?> HeldOrWaitingAsync(SqliteConnection connection, string index, string who, AccountSettings account, string day, CancellationToken cancellation = default)
    {
        List<(string Name, object? Value)> keys =
        [
            ("$day", day), ("$index", index), ("$size", PlanStateSettings.Text(account.Size)),
            ("$risk", PlanStateSettings.Text(account.RiskPercent)), ("$cap", PlanStateSettings.Text(account.PositionCap)),
        ];

        if (await ScalarAsync(connection, NewestStates, keys, cancellation) is not string run)
        {
            return null;
        }

        var held = new HashSet<string>(StringComparer.Ordinal);

        await using var command = connection.CreateCommand();

        command.CommandText = HeldOrWaiting;

        foreach (var (name, value) in keys.Where(one => one.Name != "$day").Append(("$run", run)).Append(("$who", who)))
        {
            command.Parameters.AddWithValue(name, value);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            held.Add(reader.GetString(0));
        }

        return held;
    }

    async Task<JudgeRunOutcome> HeldDroppedAsync(SqliteConnection connection, string run, JudgeSlot slot, IReadOnlyList<Member> members, string day, int seed, DateTimeOffset deadline, PinRead pin, CancellationToken cancellation)
    {
        var started = clock.UtcNow;
        var name = NameOf(slot);

        if (!ran.TryGetValue(slot.Index, out var running))
        {
            return await EndAsync(connection, run, slot, day, seed, started, NotRun, $"the running version on the {name} did not finish its second round tonight, so there was nothing to reuse", pin, members.Count, 0, [], 0, [], cancellation);
        }

        if (await HeldOrWaitingAsync(connection, slot, day, cancellation) is not { } struck)
        {
            return await EndAsync(connection, run, slot, day, seed, started, NotRun, $"no night of {day} or before stored its account's orders, so it could not tell what to strike out", pin, members.Count, 0, [], 0, [], cancellation);
        }

        Member[] marked = [.. running.Marked.Where(member => !struck.Contains(member.Ticker))];
        var asked = new List<Asked>();
        var failed = 0;
        string? stopped = null;

        async Task<IReadOnlyList<(Member Member, JudgeChoice Choice)>?> Ask(IReadOnlyList<Member> group, int count, int ask, bool final)
        {
            var labels = JudgePrompt.Labels(seed - 1 - ask, group.Count);
            var shown = group.Select((member, at) => (labels[at], member.Sheet)).ToArray();
            var prompt = running.Lessons is { Count: > 0 } lessons ? PickerLessons.OnTheSheet(lessons) + "\n" + JudgePrompt.PickPrompt(name, count, shown) : JudgePrompt.PickPrompt(name, count, shown);
            var request = new ReadingRequest(settings.Model, JudgePrompt.PickSystem, prompt, seed, JudgePrompt.PickTokens, JudgePrompt.PickSchema(labels, count));

            for (var attempt = 1; attempt <= Attempts; attempt++)
            {
                if (clock.UtcNow >= deadline)
                {
                    stopped = "the next open came while it picked";

                    return null;
                }

                var (answer, model, cause) = await AskAsync(request, cancellation);
                IReadOnlyList<(Member, JudgeChoice)>? won = null;

                if (cause is null)
                {
                    var (picks, unread) = JudgePrompt.ReadPick(answer, labels, count);

                    cause = unread ?? (final && picks.Any(pick => JudgePrompt.NamesTheMember(pick.Reason, group[labels.ToList().IndexOf(pick.Label)].Ticker, group[labels.ToList().IndexOf(pick.Label)].Name)) ? NotNamed : null);

                    if (cause is null)
                    {
                        won = [.. picks.Select(pick => (group[labels.ToList().IndexOf(pick.Label)], pick))];
                    }
                }

                asked.Add(new Asked(Pick, ask, attempt, won is not null ? "answered" : model is null && answer is null ? "refused" : "unreadable", cause, answer, model, clock.UtcNow));

                if (won is not null)
                {
                    return won;
                }
            }

            failed++;
            stopped = "a question of round two could not be read twice";

            return null;
        }

        var round = await PickerHeldDropped.RankAsync(running.Rounds, member => member.Ticker, struck, JudgePrompt.Ranked(marked.Length), Ask);

        if (round.Stopped is not null)
        {
            return await EndAsync(connection, run, slot, day, seed, started, clock.UtcNow >= deadline ? Missed : Failed, stopped ?? round.Stopped, pin, members.Count, marked.Length, asked, failed, [], cancellation);
        }

        string[] struckOut = [.. running.Marked.Select(member => member.Ticker).Where(struck.Contains).Order(StringComparer.Ordinal)];
        var note = FormattableString.Invariant($"reused {round.Reused} of the running version's second-round questions and asked {round.Asked} again; ")
            + (struckOut.Length == 0 ? "none of the stocks its account holds or waits on was among the running version's marks" : "struck out " + string.Join(", ", struckOut));

        return await FinishAsync(connection, run, slot, day, seed, started, pin, members.Count, marked.Length, asked, failed, round.Ranked, note, deadline, cancellation);
    }
}
