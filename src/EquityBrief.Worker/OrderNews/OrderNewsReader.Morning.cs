using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Releases;
using EquityBrief.Data;

namespace EquityBrief.Worker.OrderNews;

// A trading morning's own read and its one message: every order that could buy that day read and answered by 9:25 am, then what the
// news changes at a broker said on the phone and on the read's own row, off the list the order changes draw.
// see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
// see: A phone message may carry an order's news line with its story's title and source, and still no share count or sum of money
public sealed partial class OrderNewsReader
{
    // What the phone is told where the read itself broke off, whose log holds why.
    public const string BrokeOff = "The read broke off before it finished, and its log on the machine says why. Orders says which orders are held.";

    // The morning's read, begun by its schedule or by hand: 0 where every order was reached, 1 where the read was cut short or broke.
    // The read of the other members' company reports follows it, and answers for nothing of it.
    public async Task<int> MorningAsync(DateOnly day, TextWriter output, TextWriter error, CancellationToken cancellation = default)
    {
        var (left, told) = (1, (IReadOnlySet<string>)new HashSet<string>());

        try
        {
            var run = await ReadAsync(
                day, Morning, OrderNewsDays.At(day, OrderNewsDays.ReadsUntil, clock.SessionZone), output, cancellation, told: (read, stop) => TellAsync(read, output, stop));

            (left, told) = (run.Stop is null ? 0 : 1, run.DealsTold);
        }
        catch (Exception broke) when (broke is not OperationCanceledException)
        {
            await error.WriteLineAsync($"{Stage}: the morning's read broke off: {broke.Message}");
            await output.WriteLineAsync($"{Stage}: broken off{PhoneMessages.After(phone is null ? null : await BrokenOffAsync(phone, day, cancellation))}");
        }

        await MembersAfterAsync(day, told, output, error, cancellation);

        return left;
    }

    // The phone told that a day's read broke off or could not begin.
    public static Task<string?> BrokenOffAsync(IPhoneMessageFeed phone, DateOnly day, CancellationToken cancellation = default) =>
        PhoneMessages.SendAsync(phone, MorningWords.Title, $"{MorningWords.Title}, {OrderChanges.Day(day)}\n{BrokeOff}\n", cancellation);

    // What a finished morning's read is said to have come to, sent to the phone, and its row's words.
    async Task<string?> TellAsync(OrderNewsRun run, TextWriter output, CancellationToken cancellation)
    {
        var reads = new PaperReads(databaseFile);
        var orders = await MorningOrders.OfAsync(
            reads,
            [.. run.Accounts.SelectMany(index => OrderStatuses.Of(index, run.Night, recorded: true))],
            await reads.OrderNewsOnAsync(run.Day, clock.UtcNow, startSet: true),
            await reads.OrderNewsOnAsync(ReleaseCalendar.Exchange.SessionBefore(run.Day)!.Value, clock.UtcNow, startSet: true),
            run.Night);
        var message = MorningWords.Message(orders);

        await output.WriteAsync(message);

        return MorningWords.Row(orders) + PhoneMessages.After(phone is null ? null : await PhoneMessages.SendAsync(phone, MorningWords.Title, message, cancellation));
    }
}
