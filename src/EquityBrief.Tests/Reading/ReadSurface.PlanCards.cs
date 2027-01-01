using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Cards;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Every plan card the frozen stores draw, on Home's idea and waiting cards, Tonight's plan view and the AI stock picker's plan,
// read back whole: the probable price row, the two bars, the line saying what the random bar is and the stop's and the
// take-profit's distances in percent and typical days' moves; half the cards with their past cases stored and half without, the
// latter drawing the too-few form and the past bar's waiting words.
// see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
// see: A plan card draws its distances and random bar from the night's own rows before its past setups are worked
public partial class ReadSurface
{
    [Fact]
    public async Task EveryPlanCardDrawsTheProbablePriceTheTwoBarsTheRandomLineAndBothDistances()
    {
        using var plans = await FamilyPagesStore();

        await new DecisionCards(new WaitedClock(new DateTimeOffset(2026, 10, 2, 23, 50, 0, TimeSpan.Zero)), plans.DatabaseFile).RunAsync("cards");

        // The entry check's typical move on every card's night, and the past cases stored for every other card.
        plans.Execute("INSERT OR IGNORE INTO entry_reading (ticker, session_date, close, typical_day, run_id) SELECT DISTINCT ticker, session_date, entry, 2.0, 'cards' FROM decision_card WHERE entry IS NOT NULL;");
        plans.Execute("UPDATE entry_reading SET typical_day = 2.0 WHERE typical_day IS NULL;");
        plans.Execute("INSERT INTO plan_odds (session_date, index_code, family, ticker, typical_move, stop_moves, take_moves, sessions, cases, took, timed, stopped, mean, end_median, end_low, end_high, run_id, written_at) SELECT session_date, index_code, family, ticker, 2.0, 2.0, 4.0, 20, 250, 100, 90, 60, 0.31, -0.5, -1.75, 0.75, 'cards', '2026-10-03T00:00:00.000Z' FROM decision_card WHERE rowid % 2 = 0;");

        // M2's order of 30 Sep on the S&P 400's breakout, waiting on the night of 2 Oct, and the card that night stored for it.
        using var waiting = PlanTradesStore();

        waiting.Execute(
            "INSERT OR REPLACE INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, cap, trail, plan, held_again) VALUES " +
            "('MID', '2026-09-30', 'breakout', 'M2', 0, '50', '47', '56', 'The breakout on the S&P 400', '{}', '[]', NULL, 63, NULL, NULL, NULL);");
        waiting.Execute("INSERT OR IGNORE INTO entry_reading (ticker, session_date, close, typical_day, run_id) SELECT DISTINCT ticker, session_date, entry, 2.0, 'cards' FROM decision_card WHERE entry IS NOT NULL;");
        waiting.Execute("UPDATE entry_reading SET typical_day = 2.0 WHERE typical_day IS NULL;");

        using var waitingHost = new Host(waiting.Root);
        using var waitingClient = waitingHost.CreateClient();
        using var picker = PickerLearnsStore();

        // Each first pick's past cases stored again with their last closes at the time limit, under the pick's own plan, which the
        // page reads first; the second picks' left as worked before.
        picker.Execute(
            "INSERT INTO picker_past_case (session_date, index_code, plan, ticker, cases, reached, mean, matched_on, took, timed, stopped, end_median, end_low, end_high, run_id) " +
            $"SELECT session_date, index_code, '{Core.Loop.PickerCases.PlanWords("1 week", Core.Judge.JudgeMenu.Whole)}', ticker, 250, 100, 0.31, 'rsi', 100, 90, 60, 0.5, -0.25, 1.25, 'cards' FROM judge_pick WHERE rank = 1;");

        using var plansHost = new Host(plans.Root);
        using var plansClient = plansHost.CreateClient();
        using var pickerHost = new Host(picker.Root);
        using var pickerClient = pickerHost.CreateClient();

        var home = WebUtility.HtmlDecode(await plansClient.GetStringAsync("/screens/home"));
        var tonight = WebUtility.HtmlDecode(await plansClient.GetStringAsync($"/screens/tonight/{TheSwitch}?name=F3"));
        var judge = WebUtility.HtmlDecode(await pickerClient.GetStringAsync("/screens/judge"));

        var cards = new List<(string Where, string Card)>();

        cards.AddRange(Blocks(home, "<article class=\"home-idea fam-edge\".*?</article>").Select(card => ("Home's idea card", card)));
        cards.AddRange(Blocks(home, "<article class=\"wo-card.*?</article>").Select(card => ("Home's waiting card", card)));
        cards.AddRange(Blocks(WebUtility.HtmlDecode(await waitingClient.GetStringAsync("/screens/home?universe=400")), "<article class=\"wo-card.*?</article>").Select(card => ("Home's waiting card", card)));
        cards.AddRange(Blocks(tonight, "<article class=\"pl-plan.*?</article>").Select(card => ("Tonight's plan view", card)));

        // A stock met again with no order placed on it and no trade behind it draws no plan, and so none of a plan's odds.
        // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
        var unplaced = Assert.Single(cards, one => one.Card.Contains(MarkRenderer.NoOrderMark, StringComparison.Ordinal)).Card;

        Assert.Contains("data-plan=\"HELD\"", unplaced, StringComparison.Ordinal);
        Assert.Contains("No order was placed for it tonight, so no plan is drawn.", unplaced, StringComparison.Ordinal);
        Assert.DoesNotContain("data-bar=", unplaced, StringComparison.Ordinal);
        cards.RemoveAll(one => one.Card == unplaced);
        cards.AddRange(Blocks(judge,"<article class=\"home-idea judge-card\".*?</article>").Select(card => ("The picker's plan", card)));

        var faults = new List<string>();

        foreach (var (where, card) in cards)
        {
            var ticker = Regex.Match(card, "data-(?:ticker|plan)=\"([^\"]+)\"").Groups[1].Value;
            var missing = new List<string>();

            void Needs(string part, bool drawn)
            {
                if (!drawn)
                {
                    missing.Add(part);
                }
            }

            Needs("the probable price row", Regex.IsMatch(card, "data-probable=\"(past|too-few)\""));
            Needs("the past bar", card.Contains("data-bar=\"past\"", StringComparison.Ordinal));
            Needs("the random bar", card.Contains("data-bar=\"random\"", StringComparison.Ordinal));
            Needs("the random line", card.Contains("data-random-note>" + Core.Loop.PlanOdds.RandomNote, StringComparison.Ordinal));
            Needs("the stop's distance", Regex.IsMatch(card, "% down, [0-9.]+ typical (days' moves|day's move)"));
            // A plan selling on a rising give-up price or its time limit alone draws no take-profit price and no distance for one.
            Needs("the take-profit's distance", !Regex.IsMatch(card, "Take profit[^<]*</(span|dt)><(b|dd) class=\"(aim|target)\">\\$") || Regex.IsMatch(card, "% up, [0-9.]+ typical (days' moves|day's move)"));

            // Each bar says what it is made of: its pieces as so many in 10, the past bar naming how many setups it is drawn
            // from, and the line saying what running out of time means.
            Needs("the pieces in 10", Regex.IsMatch(card, "<span class=\"b[wtl]\">[0-9]+ in 10 (took profit|ran out of time|stopped|sold by its own exit)</span>"));
            Needs("the past bar's count", !card.Contains("data-bar=\"past\"><span data-past-label>Past setups like this one</span><span class=\"mbar-wrap", StringComparison.Ordinal));
            Needs("the time line", Regex.IsMatch(card, "data-timed-note>Ran out of time means still open after [0-9]+ days, above the stop( and below the take-profit)?\\.</p>"));
            Needs("no old piece words", !Regex.IsMatch(card, ">[0-9]+ (take profit|out of time)<"));

            if (missing.Count > 0)
            {
                faults.Add($"{where} {ticker}: no {string.Join(", no ", missing)}");
            }
        }

        Assert.True(cards.Count > 0, "no plan card was drawn");
        Assert.Contains(cards, one => one.Where == "Home's waiting card");
        Assert.Contains(cards, one => one.Where == "The picker's plan");
        Assert.True(faults.Count == 0, $"{cards.Count} card(s) read; " + string.Join(Environment.NewLine, faults));

        // Both forms read back: a card with its past cases stored draws its probable price in red under the buy, and one without
        // draws the too-few form and the past bar's waiting words.
        Assert.Contains(cards, one => one.Card.Contains("data-probable=\"past\"", StringComparison.Ordinal) && one.Card.Contains("% down · most setups like it ended between", StringComparison.Ordinal));
        Assert.Contains(cards, one => one.Card.Contains("too few past setups like this one", StringComparison.Ordinal) && one.Card.Contains("at random it would usually end between", StringComparison.Ordinal) && one.Card.Contains("data-waiting>", StringComparison.Ordinal));
        Assert.Contains(cards, one => one.Card.Contains("Past setups like this one (the 250 most like it, shown per 10)", StringComparison.Ordinal));

        // The picker's plan draws the past form where its cases' last closes are stored, 0.5 moves over the buy, and the random
        // form where they are not.
        var pickers = string.Join(" | ", cards.Where(one => one.Where == "The picker's plan").Select(one => Regex.Match(one.Card, "data-probable=\"[^\"]+\".{0,300}").Value));

        Assert.True(cards.Any(one => one.Where == "The picker's plan" && one.Card.Contains("data-probable=\"past\"", StringComparison.Ordinal) && one.Card.Contains("% up · most setups like it ended between", StringComparison.Ordinal)), pickers);
        Assert.True(cards.Any(one => one.Where == "The picker's plan" && one.Card.Contains("data-probable=\"too-few\"", StringComparison.Ordinal)), pickers);

        // Each is the pick's own plan's, so none names another over its bars.
        Assert.All(cards, one => Assert.DoesNotContain("data-another-plan", one.Card, StringComparison.Ordinal));
    }

    // Each distance and the probable price's line stand beneath their price as the approved mockup draws them: on a list of a
    // card's prices a whole line at the right, and on the picker's ladder under the row from its label on, never in the dot's
    // column, where a distance pushed its row's label out of line.
    [Fact]
    public void EachDistanceStandsBeneathItsPriceOnAPriceListAndUnderItsRowOnThePickersLadder()
    {
        var css = EquityBrief.Web.App.Stylesheet.Css;

        Assert.Contains(".home-prices div:has(>small.dist){flex-wrap:wrap;row-gap:0}.home-prices div>small.dist{flex-basis:100%;text-align:right}", css, StringComparison.Ordinal);

        // A price with a whole sentence beside it gives the sentence the line beneath, so its label stays on one line.
        Assert.Contains(".home-prices div:has(>.aim-from){flex-wrap:wrap;row-gap:0}.home-prices div>.aim-from{flex-basis:100%}", css, StringComparison.Ordinal);
        Assert.Contains(".lad-row small.dist{grid-column:2 / -1}", css, StringComparison.Ordinal);

        // On the ladder the too-few words stand on a line of their own under the label, which at 390 they squeezed until
        // "Probable price" broke inside its word.
        Assert.Contains(".lad-row b.probable-none{grid-column:2 / -1;justify-self:start;", css, StringComparison.Ordinal);
    }
}
