using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Each date, time, price and amount reads in one form on every page: each form worked by hand from what the store and its
// sentences hold, the places that say a figure is a price worked by hand over one page, and the sweep's two checks shown to find a
// stored date, a time in UTC, a price with no sign and a unit written out. The pages of a constructed night hold none of them, which
// the test of the names asserts over the same pages.
// see: Every date and price on a page reads in one form, put there as the page is sent
public partial class ReadSurface
{
    // A date the store holds in the form a page draws it in, for a test reading one off the store.
    static string DayDrawn(string stored) =>
        DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    // New York leaves daylight time on 1 Nov 2026 and returns to it on 14 Mar 2027, so the same UTC time is an hour apart there
    // either side of each, and an evening's instant falls on the day before its own in UTC.
    [Theory]
    [InlineData("Settled on 2026-12-11.", "Settled on 11 Dec 2026.")]
    [InlineData("From 2026-12-01 to 2026-12-11", "From 1 Dec 2026 to 11 Dec 2026")]
    [InlineData("The run for 2026-12", "The run for Dec 2026")]
    [InlineData("asked at 2026-10-30T21:05:00Z", "asked at 30 Oct 2026, 5:05 pm ET")]
    [InlineData("asked at 2026-11-02T21:05:00Z", "asked at 2 Nov 2026, 4:05 pm ET")]
    [InlineData("asked at 2027-03-12 14:30 UTC", "asked at 12 Mar 2027, 9:30 am ET")]
    [InlineData("asked at 2027-03-15 14:30 UTC", "asked at 15 Mar 2027, 10:30 am ET")]
    [InlineData("at 00:05 UTC on 2026-10-31", "at 8:05 pm ET on 30 Oct 2026")]
    [InlineData("at 00:05 UTC on 2026-11-03", "at 7:05 pm ET on 2 Nov 2026")]
    [InlineData("the check at 2026-12-11 15:00 ET", "the check at 11 Dec 2026, 3:00 pm ET")]
    [InlineData("the 16:30 ET check and the 10:00 ET one", "the 4:30 pm ET check and the 10:00 am ET one")]
    [InlineData("EFFECT S-4,2010-02-19 11:00:00 2010-02-19", "EFFECT S-4,19 Feb 2010, 11:00 am 19 Feb 2010")]
    [InlineData("filed as 0001104659-21-016533", "filed as 0001104659-21-016533")]
    [InlineData("kept as paper-2026-12-11.json and run/2026-12", "kept as paper-2026-12-11.json and run/2026-12")]
    [InlineData("The market to 2026-2033 and 2026-13-40", "The market to 2026-2033 and 2026-13-40")]
    public void ADateAndATimeReadInOneFormInNewYorksTimeOnBothSidesOfEachChange(string stored, string reads)
    {
        Assert.Equal(reads, PageWords.Said(stored));
        Assert.Equal(reads, PageWords.Said(reads));
    }

    // What a run wrote of itself with no day beside its times, read on the day it wrote them.
    [Fact]
    public void ARunsOwnTimeWithNoDayIsReadOnTheDayItWasWritten()
    {
        Assert.Equal("the run was due at 6:00 am ET, and 5:05 pm ET on 30 Oct 2026", DateWords.Read(DateWords.Clocks("the run was due at 10:00 UTC, and 21:05 UTC on 2026-10-30", UtcAt("2026-10-30T12:00:00Z"))));
        Assert.Equal("stopped at 8:05 pm ET on 28 Oct 2026", DateWords.Read(DateWords.Clocks("stopped at 00:05 UTC on 2026-10-29", UtcAt("2026-10-30T12:00:00Z"))));
        Assert.Equal("the run was due at 5:00 am ET", DateWords.Clocks("the run was due at 10:00 UTC", UtcAt("2026-11-02T12:00:00Z")));
        Assert.Equal("the off-peak run labels tonight's list at 12:30 pm ET.", DateWords.Clocks("the off-peak run labels tonight's list at 16:30Z.", UtcAt("2026-10-13T23:32:54Z")));
        Assert.Equal("12:00 am ET", DateWords.Clock(UtcAt("2026-10-26T04:00:00Z")));
        Assert.Equal("12:00 pm ET", DateWords.Clock(UtcAt("2026-10-26T16:00:00Z")));
        Assert.Equal(new DateOnly(2026, 11, 1), DateWords.Day(UtcAt("2026-11-02T04:00:00Z")));
    }

    // A price, a loss, a gain and a percentage, each from the words a stored sentence says it in, and the readings that are no price.
    [Theory]
    [InlineData("It closed at 629.38 with its stop at 601.10.", "It closed at $629.38 with its stop at $601.10.")]
    [InlineData("Sells at 1,001.74 to 1,099.49 by 18 Dec", "Sells at $1,001.74 to $1,099.49 by 18 Dec")]
    [InlineData("a loss of -0.25 per $1 risked against +0.10 per $1 risked", "a loss of -$0.25 per $1 risked against +$0.10 per $1 risked")]
    [InlineData("volume 9,460,162, -5.19 (-3.25%)", "volume 9,460,162, -$5.19 (-3.25%)")]
    [InlineData("100,000 dollars, 1 per cent and 12.5 percent", "$100,000, 1% and 12.5%")]
    [InlineData("about 20 million dollars a day", "about $20 million a day")]
    [InlineData("the stop at the report day's low, 96, and the target at 108.67", "the stop at the report day's low, $96.00, and the target at $108.67")]
    [InlineData("detail 5 analysts, a mean target of 118.33333, 4 months", "detail 5 analysts, a mean target of $118.33, 4 months")]
    [InlineData("the stop under the report day's low of 96, and no more", "the stop under the report day's low of $96.00, and no more")]
    [InlineData("the close of 325.6 is 4% above it", "the close of $325.60 is 4% above it")]
    [InlineData("read at the close of 12 sessions", "read at the close of 12 sessions")]
    [InlineData("1,000.00 at risk to the stop", "$1,000.00 at risk to the stop")]
    [InlineData("the zone at 95.00", "the zone at $95.00")]
    [InlineData("closed 53.5 against its 200-day average of 59.65", "closed $53.50 against its 200-day average of $59.65")]
    [InlineData("13.61% below 178.76, the high of 252 bars", "13.61% below $178.76, the high of 252 bars")]
    [InlineData("strength 0.73 at or above its floor of 0.70", "strength 0.73 at or above its floor of 0.70")]
    [InlineData("the stop 1.13 typical days' moves below the close", "the stop 1.13 typical days' moves below the close")]
    [InlineData("a target 2.50 times the risk", "a target 2.50 times the risk")]
    [InlineData("a beta of 1.17 and a reward of 2.00", "a beta of 1.17 and a reward of 2.00")]
    [InlineData("The swing trade clear of the noise: in at 166.96, stop 162.53, target 281.11", "The swing trade clear of the noise: in at $166.96, stop $162.53, target $281.11")]
    [InlineData("The trade its plan states: entry 47.60, stop 45.49, target 52.39.", "The trade its plan states: entry $47.60, stop $45.49, target $52.39.")]
    [InlineData("to the first band above it that has, 1236.93, its reward to risk is 1.22 to 1", "to the first band above it that has, $1,236.93, its reward to risk is 1.22 to 1")]
    [InlineData("its 50-day average of 100.51 is not above the 200-day's 112.19", "its 50-day average of $100.51 is not above the 200-day's $112.19")]
    [InlineData("the newest swing low, 77.45 on 5 Nov 2026, is not above the one before it, 86.08 on 20 Oct 2026", "the newest swing low, $77.45 on 5 Nov 2026, is not above the one before it, $86.08 on 20 Oct 2026")]
    [InlineData("the close of 475.64 is not above the highest high of the 126 sessions before it, 658.52", "the close of $475.64 is not above the highest high of the 126 sessions before it, $658.52")]
    [InlineData("the close of 475.64 is not above the highest high of the 126 trading days before it, 658.52", "the close of $475.64 is not above the highest high of the 126 trading days before it, $658.52")]
    [InlineData("Filled at the open of 27 Oct 2026, 440.00, against the 441.65 the plan was worked at; at the fill the reward against the risk is 2.67, the target of 529.64 over the stop of 406.46.", "Filled at the open of 27 Oct 2026, $440.00, against the $441.65 the plan was worked at; at the fill the reward against the risk is 2.67, the target of $529.64 over the stop of $406.46.")]
    [InlineData("the close of 238.29 is not above the highest high of the 126 trading days before it, 202.5", "the close of $238.29 is not above the highest high of the 126 trading days before it, $202.50")]
    [InlineData("the close of 1,041.10 is not above the highest high of the 126 trading days before it, 1068", "the close of $1,041.10 is not above the highest high of the 126 trading days before it, $1,068.00")]
    [InlineData("closed 63.79 against its 200-day average of 69.2", "closed $63.79 against its 200-day average of $69.20")]
    [InlineData("closed 53.5 against its 200-day average of 57", "closed $53.50 against its 200-day average of $57.00")]
    [InlineData("the answer's close for 2026-11-16, 0.4, stands over a quarter from the stored 1.5, so it is not this stock's series as stored", "the answer's close for 16 Nov 2026, $0.40, stands over a quarter from the stored $1.50, so it is not this stock's series as stored")]
    [InlineData("the prices before it are adjusted for it, the raw close going from 77.65 to 12.57.", "the prices before it are adjusted for it, the raw close going from $77.65 to $12.57.")]
    [InlineData("no pullback: depth 12.80 outside 1 to 5 typical moves", "no pullback: depth 12.80 outside 1 to 5 typical moves")]
    [InlineData("Subscriptions 39.00 % of its sales", "Subscriptions 39.00% of its sales")]
    [InlineData("it stands under the highest high of the 126 trading days before it, 1068", "it stands under the highest high of the 126 trading days before it, $1,068.00")]
    [InlineData("read against its 200-day average of 69.2", "read against its 200-day average of $69.20")]
    [InlineData("beside the answer's close for 2026-11-16, 0.4", "beside the answer's close for 16 Nov 2026, $0.40")]
    [InlineData("it stands a quarter from the stored 1.5", "it stands a quarter from the stored $1.50")]
    [InlineData("Hardware 39 % of its sales", "Hardware 39% of its sales")]
    [InlineData("detail: 166.72 as of 10 Nov 2026, 12:04 pm ET, 17 minutes before it was asked", "detail: $166.72 as of 10 Nov 2026, 12:04 pm ET, 17 minutes before it was asked")]
    [InlineData("detail: 74.2 as of 21 Oct 2026, 12:29 pm ET, 16 minutes before it was asked", "detail: $74.20 as of 21 Oct 2026, 12:29 pm ET, 16 minutes before it was asked")]
    [InlineData("its strength read 45.5 as of 21 Oct 2026, 12:29 pm ET, the stop at $48.00", "its strength read 45.5 as of 21 Oct 2026, 12:29 pm ET, the stop at $48.00")]
    [InlineData("the VIX closed 15.27 under its close 10 sessions before, 16.04", "the VIX closed 15.27 under its close 10 sessions before, 16.04")]
    [InlineData("bought 2 Oct 2026 and sold 5 Oct 2026, at 149.15 and now at 147.99", "bought 2 Oct 2026 and sold 5 Oct 2026, at $149.15 and now at $147.99")]
    [InlineData("raised after each close to that close less 7.17 and never lowered", "raised after each close to that close less $7.17 and never lowered")]
    [InlineData("the stop at 346.17, 1.5 typical days' moves of 9.39 beneath", "the stop at $346.17, 1.5 typical days' moves of $9.39 beneath")]
    [InlineData("closes down more than 2 typical days and inside 251.20 to 267, and the next holds its low", "closes down more than 2 typical days and inside $251.20 to $267.00, and the next holds its low")]
    [InlineData("closes down more than 2 typical days and inside 251 to 267, and the next holds its low", "closes down more than 2 typical days and inside $251.00 to $267.00, and the next holds its low")]
    [InlineData("a daily close above 114.3 on volume above its average", "a daily close above $114.30 on volume above its average")]
    [InlineData("the print opens above 267 and closes above its own open", "the print opens above $267.00 and closes above its own open")]
    [InlineData("the stop at the report day's low, 523.64, and the target at 559.9, 2.5 times the risk above the close", "the stop at the report day's low, $523.64, and the target at $559.90, 2.5 times the risk above the close")]
    [InlineData("bought with the stop at 368.6 and the target at 2.5 times the risk", "bought with the stop at $368.60 and the target at 2.5 times the risk")]
    [InlineData("bought with the stop at 368.6 and held for 20 days", "bought with the stop at $368.60 and held for 20 days")]
    [InlineData("the stop under the report day's low and the target at 559.9, 2.5 times the risk above the close", "the stop under the report day's low and the target at $559.90, 2.5 times the risk above the close")]
    [InlineData("and the target at 2.5 typical days' moves above the close", "and the target at 2.5 typical days' moves above the close")]
    [InlineData("736 trades, +0.206 per $1 risked each after costs", "736 trades, +$0.206 per $1 risked each after costs")]
    [InlineData("the top fifth's 600 at +0.090 per $1 risked against the bottom fifth's 599 at -0.1216 per $1 risked", "the top fifth's 600 at +$0.090 per $1 risked against the bottom fifth's 599 at -$0.1216 per $1 risked")]
    [InlineData("a target at 3 times the risk read +0.263 per $1 risked a trade on the years it learned on against the rule's own -0.475", "a target at 3 times the risk read +$0.263 per $1 risked a trade on the years it learned on against the rule's own -$0.475")]
    [InlineData("kept 41 of the 433 at +8.733 per $1 risked a pick against the rule's +0.924, above what shuffling the same nights' picks reached 1 time in 20, +1.377 over 199 arrangements", "kept 41 of the 433 at +$8.733 per $1 risked a pick against the rule's +$0.924, above what shuffling the same nights' picks reached 1 time in 20, +$1.377 over 199 arrangements")]
    [InlineData("at +12.831 points a case against the rule's -0.522, above what shuffling the same nights' picks reached 1 time in 20, +3.114 over 199 arrangements", "at +12.831 points a case against the rule's -0.522, above what shuffling the same nights' picks reached 1 time in 20, +3.114 over 199 arrangements")]
    [InlineData("read +0.263 per $1 risked a trade; its beta is low against the rule's 1.25", "read +$0.263 per $1 risked a trade; its beta is low against the rule's 1.25")]
    [InlineData("read +0.263 per $1 risked a trade. Its beta is low against the rule's 1.25", "read +$0.263 per $1 risked a trade. Its beta is low against the rule's 1.25")]
    [InlineData("kept off by a score under -6.3594, its median beta 1.4412", "kept off by a score under -6.3594, its median beta 1.4412")]
    [InlineData("Its reward to risk to its target is 0.22 to 1, under one to one", "Its reward to risk to its target is 0.22 to 1, under one to one")]
    [InlineData("Buys at 98.10 to 150.25 by 18 Dec", "Buys at $98.10 to $150.25 by 18 Dec")]
    [InlineData("market setting the S&P 500's share above the 200-day average at 0.31", "market setting the S&P 500's share above the 200-day average at 31%")]
    [InlineData("the index's own share above the 200-day average at 0.3 is under its 35%", "the index's own share above the 200-day average at 30% is under its 35%")]
    [InlineData("the index's own share above the 200-day average at 0.3125", "the index's own share above the 200-day average at 31.25%")]
    [InlineData("also requires the close against its 20-day average at or above 1.07", "also requires the close against its 20-day average at or above 1.07")]
    [InlineData("The close against its 252-day high at or above 0.93 kept 41 of the 433", "The close against its 252-day high at or above 0.93 kept 41 of the 433")]
    [InlineData("also requires share of stocks above their 200-day average at or above 0.45", "also requires share of stocks above their 200-day average at or above 0.45")]
    [InlineData("also requires the strength of the band holding the close at or under 4.05", "also requires the strength of the band holding the close at or under 4.05")]
    [InlineData("its 20-day average at 0.7278 typical days under it", "its 20-day average at 0.7278 typical days under it")]
    [InlineData("the close against its 20-day average at 1.0712", "the close against its 20-day average at 1.0712")]
    [InlineData("A result of +2.00 made twice that risk and one of -1.00 lost it", "A result of +2.00 made twice that risk and one of -1.00 lost it")]
    public void APriceALossAndAGainReadInOneFormAndAReadingThatIsNoPriceStands(string stored, string reads)
    {
        Assert.Equal(reads, PageWords.Said(stored));
        Assert.Equal(reads, PageWords.Said(reads));
    }

    // The level a rule asks of a reading is a ratio, a share or a count, whatever word the reading's name ends on: every reading a
    // rule can ask one of, as it is stored, through the words the Improvement loop's pages put it into and then as a page is sent.
    [Fact]
    public void ALevelARuleAsksOfAReadingIsNoPriceWhateverTheReadingIsCalled()
    {
        string[] columns = [.. EquityBrief.Core.Ledger.LedgerReadings.All.Select(reading => reading.Column), .. EquityBrief.Core.Loop.Recipes.Stored, EquityBrief.Core.Loop.IdeaGrammar.Crowding];

        Assert.True(columns.Length > 100, $"{columns.Length} readings were read");
        Assert.All(
            columns.SelectMany(column => new[] { $"also requires {column} at or above 1.07", $"also requires {column} at or under 1.07" }),
            asked => Assert.DoesNotContain("$", PageWords.Said(ReaderText.Words(asked))));

        // A price said the same way about anything else keeps its sign.
        Assert.Equal("sells at the next open after a close at or above $127.23", PageWords.Said("sells at the next open after a close at or above 127.23"));
    }

    [Fact]
    public void AFigureDrawnOnItsOwnTakesItsSign()
    {
        Assert.Equal("$629.38", Figures.Dollars(629.38m));
        Assert.Equal("$1,001.74", Figures.Dollars(1001.7351m));
        Assert.Equal("-$0.25", Figures.Dollars(-0.25m));
        Assert.Equal("$0.00", Figures.Dollars(-0.004m));
        Assert.Equal("-$0.01", Figures.Dollars(-0.005m));
        Assert.Equal("+$0.38", Figures.Signed(0.38m, Figures.PerShare(0.38m)));
        Assert.Equal(("+$10.00", "-$5.19", "$0.00", "$0.00"), (Figures.SignedDollars(10m), Figures.SignedDollars(-5.19m), Figures.SignedDollars(0.004m), Figures.SignedDollars(0m)));
    }

    // A figure is a price by its column, by the same column on one table alone, by its row, by the fact it stands under or by the
    // words before and after it across the marks of its own sentence; and a script, a copied field and what another wrote stand.
    [Fact]
    public void AFigureTakesItsSignFromItsColumnItsRowItsFactAndTheWordsAboutItAcrossTheirMarks()
    {
        const string Composed =
            "<table class=\"list\"><thead><tr><th>Stock</th><th>Close</th><th colspan=\"2\">Strength</th><th>Risk</th></tr></thead>"
            + "<tbody><tr><td>AAPL</td><td class=\"num\">231.40</td><td>0.73</td><td>0.80</td><td>2.48</td></tr></tbody></table>"
            + "<table class=\"arithmetic-table\"><tr><th>Tranche</th><th>Risk</th></tr><tr><td>1</td><td>2.48</td></tr></table>"
            + "<table><tr><th>Reading</th><th>Now</th></tr><tr><td>Highest high of 252 bars</td><td>178.76</td></tr><tr><td>Tightness</td><td>0.75</td></tr></table>"
            + "<dl><dt>Typical daily move</dt><dd>4.37</dd><dt>Trend momentum</dt><dd>-2.37</dd></dl>"
            + "<p>The stop is at <b>48.00</b> <i>2026-12-11</i>; beta <b>1.17</b>.</p><p><b>0.10</b> per $1 risked</p>"
            + "<p>at <b>+8.733</b> per $1 risked a pick against the rule's <b>+0.924</b>, above what shuffling the same nights' picks reached 1 time in 20, <b>+1.377</b> over 199</p>"
            + "<script>var at='stop at 48.00 on 2026-12-11';</script><textarea>stop at 48.00 on 2026-12-11</textarea>"
            + "<button data-copy=\"stop at 48.00 on 2026-12-11\" title=\"stop at 48.00 on 2026-12-11\">Copy</button><p data-as-filed>closed at 48.00 on 2026-12-11</p>";
        const string Sent =
            "<table class=\"list\"><thead><tr><th>Stock</th><th>Close</th><th colspan=\"2\">Strength</th><th>Risk</th></tr></thead>"
            + "<tbody><tr><td>AAPL</td><td class=\"num\">$231.40</td><td>0.73</td><td>0.80</td><td>2.48</td></tr></tbody></table>"
            + "<table class=\"arithmetic-table\"><tr><th>Tranche</th><th>Risk</th></tr><tr><td>1</td><td>$2.48</td></tr></table>"
            + "<table><tr><th>Reading</th><th>Now</th></tr><tr><td>Highest high of 252 bars</td><td>$178.76</td></tr><tr><td>Tightness</td><td>0.75</td></tr></table>"
            + "<dl><dt>Typical daily move</dt><dd>$4.37</dd><dt>Trend momentum</dt><dd>-2.37</dd></dl>"
            + "<p>The stop is at <b>$48.00</b> <i>11 Dec 2026</i>; beta <b>1.17</b>.</p><p><b>$0.10</b> per $1 risked</p>"
            + "<p>at <b>+$8.733</b> per $1 risked a pick against the rule's <b>+$0.924</b>, above what shuffling the same nights' picks reached 1 time in 20, <b>+$1.377</b> over 199</p>"
            + "<script>var at='stop at 48.00 on 2026-12-11';</script><textarea>stop at 48.00 on 2026-12-11</textarea>"
            + "<button data-copy=\"stop at 48.00 on 2026-12-11\" title=\"stop at $48.00 on 11 Dec 2026\">Copy</button><p data-as-filed>closed at 48.00 on 2026-12-11</p>";

        Assert.Equal(Sent, PageWords.Sent(Composed));
        Assert.Equal(Sent, PageWords.Sent(Sent));
        Assert.Empty(PageWords.ReadOf(Sent).Apart);
        Assert.Equal(2, PageWords.ReadOf(Composed).Apart.Count(one => one.Of == PageWords.Of.Date));
        Assert.Equal(10, PageWords.ReadOf(Composed).Apart.Count(one => one.Of == PageWords.Of.Price));
    }

    // Each form planted in what the surface answers, and each found where it was planted under its own kind and nowhere else.
    [Fact]
    public async Task TheSweepFindsAStoredDateATimeInUtcAPriceWithNoSignAndAUnitWrittenOut()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            "/screens/paper/orders?universe=400" => body + "<p>Placed on 2026-12-04</p>",
            "/screens/paper/accounts?universe=400" => body + "<p>The check at 21:30 UTC</p><p>The check at 16:30</p><p>The check at 4:30 PM ET</p>",
            "/screens/paper/orders?universe=600" => body + "<p>It closed at 48.25</p><p>100,000 dollars</p><p>The best of the day was 48.25, seen twice</p><p>The best of the day was 48.25, seen twice</p><p>The worst of the day was 47.10</p>",
            "/screens/paper/accounts?universe=600" => body + "<p>So far <span data-price=\"48.25\">48.25</span></p>",
            _ => body,
        })));

        var found = sweep.Findings
            .Where(finding => finding.Kind is SiteSweepResult.Dates or SiteSweepResult.Prices or SiteSweepResult.Names)
            .Select(finding => (finding.Kind, finding.Page, finding.Words))
            .ToArray();

        Assert.Equal(
            [
                (SiteSweepResult.Dates, "Paper trading's accounts (#/paper/accounts?universe=400)", "it draws \"The check at 16:30\", a date as the store holds it or a time that is not New York's"),
                (SiteSweepResult.Dates, "Paper trading's accounts (#/paper/accounts?universe=400)", "it draws \"The check at 21:30 UTC\", a date as the store holds it or a time that is not New York's"),
                (SiteSweepResult.Dates, "Paper trading's accounts (#/paper/accounts?universe=400)", "it draws \"The check at 4:30 PM ET\", a date as the store holds it or a time that is not New York's"),
                (SiteSweepResult.Dates, "Paper trading's orders (#/paper/orders?universe=400)", "it draws \"Placed on 2026-12-04\", which every other page says as \"Placed on 4 Dec 2026\""),
                (SiteSweepResult.Prices, "Paper trading's accounts (#/paper/accounts?universe=600)", "it draws the price of 48.25 with no dollar sign"),
                (SiteSweepResult.Prices, "Paper trading's orders (#/paper/orders?universe=600)", "it draws \"100,000 dollars\", which every other page says as \"$100,000\""),
                (SiteSweepResult.Prices, "Paper trading's orders (#/paper/orders?universe=600)", "it draws \"It closed at 48.25\", which every other page says as \"It closed at $48.25\""),
                (SiteSweepResult.Prices, "Paper trading's orders (#/paper/orders?universe=600)", "it draws \"The best of the day was 48.25, seen twice\", and the same figure elsewhere as $48.25"),
            ],
            found.OrderBy(one => one.Kind, StringComparer.Ordinal).ThenBy(one => one.Page, StringComparer.Ordinal).ThenBy(one => one.Words, StringComparer.Ordinal).ToArray());
    }

    // Run groups what a sweep found by its kind, so a kind with no heading would be found and drawn nowhere: each has its words but
    // what was not checked, which is one line of its own.
    [Fact]
    public void EveryKindASweepFindsIsDrawnUnderAHeadingOnRun()
    {
        string[] drawn = [.. SiteSweepResult.GroupWords.Select(group => group.Kind).Where(kind => kind != SiteSweepResult.Stopped)];

        Assert.Equal(SiteSweepResult.Kinds.Where(kind => kind != SiteSweepResult.NotChecked).Order(StringComparer.Ordinal), drawn.Order(StringComparer.Ordinal));
        Assert.All(SiteSweepResult.GroupWords, group => Assert.Equal((group.Heading, group.Means), (PageWords.Said(group.Heading), PageWords.Said(group.Means))));

        // A date and a price a finding quotes stand as the page drew them.
        SiteSweepFinding Of(string kind) => new("Paper trading's orders (#/paper/orders)", "S&P 400", string.Empty, kind, "it draws \"It closed at 48.25 on 2026-12-04\"");

        var card = WebUtility.HtmlDecode(PageWords.Sent(MarkRenderer.SweepCard([new SiteSweepResult(new DateOnly(2026, 12, 4), new DateTimeOffset(2026, 12, 5, 5, 0, 0, TimeSpan.Zero), SiteSweepResult.Found, 1204, 31877, [Of(SiteSweepResult.Dates), Of(SiteSweepResult.Prices), Of(SiteSweepResult.States)])])));

        Assert.Equal(2, Regex.Count(card, "it draws \"It closed at 48\\.25 on 2026-12-04\""));
        Assert.Equal(1, Regex.Count(card, "it draws \"It closed at \\$48\\.25 on 4 Dec 2026\""));
    }
}
