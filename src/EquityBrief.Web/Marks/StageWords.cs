namespace EquityBrief.Web.Marks;

// Every step of the run log in words, and how each ended. A row keeps the name the log wrote in its data,
// and the page draws what the step does.
// see: The Run page draws the machine's health once, with the chosen index's night beneath it
public static class StageWords
{
    public static IReadOnlyDictionary<string, string> Words { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // The night, in the order it runs.
        ["build"] = "The night's own build of the app",
        ["migrate"] = "The store's tables brought up to date",
        ["membership"] = "Each index's members",
        ["fetch"] = "The day's prices",
        ["backfill"] = "A year of prices for each new member",
        ["late-bars"] = "Prices posted late",
        ["late-bar-readings"] = "Readings again for prices posted late",
        ["market-series"] = "The indexes, the VIX and the sector funds",
        ["actions"] = "Splits and dividends",
        ["dividends"] = "Dividends kept",
        ["calendar"] = "Earnings and ex-dividend dates",
        ["indicators"] = "Averages and typical moves",
        ["chart-averages"] = "The charts' long averages",
        ["page-history"] = "Typical earnings moves",
        ["chart-check"] = "The check of every chart's prices",
        ["swings"] = "Highs and lows in each chart",
        ["volume-profile"] = "Where each stock's volume traded",
        ["levels"] = "Support and resistance",
        ["ladders"] = "The plans drawn from the levels",
        ["moves"] = "Large moves and earnings reactions",
        ["entry-readings"] = "What each stock's chart reads",
        ["split-names"] = "Names the split check reads",
        ["swing-readings"] = "What the price checks read",
        ["fundamental-readings"] = "Whether each business is improving",
        ["member-readings"] = "What the strategies read of each member",
        ["fundamental-scores"] = "Each business's score",
        ["fundamental-scores-again"] = "Each business's score, again after the night's filings",
        ["listings"] = "The old list's reasons",
        ["swing-filter"] = "The price checks",
        ["estimates"] = "Analysts' estimates for the stocks that need them",
        ["trends"] = "Analysts' estimates over time",
        ["family-rules"] = "The S&P 500's Breakout and Strong earnings",
        ["families"] = "The S&P 500's picks",
        ["family-records"] = "The S&P 500's trades",
        ["heavyweights"] = "The S&P 500's Sector heavyweights",
        ["loop-apply"] = "Changes you approved",
        ["replaced-closing"] = "The closing of what replaced settings still held",
        ["index-families"] = "The S&P 400's and 600's strategies",
        ["dip-family"] = "Short-term dip on the three indexes",
        ["decision-cards"] = "The plans' cards",
        ["rule-cards"] = "The strategies' cards",
        ["match-check"] = "The check of a new rule against its test",
        ["live-alarm"] = "The safety alarm",
        ["taken-follower"] = "The trades you marked as bought",
        ["ledger"] = "Past cases settled",
        ["shape-proposal"] = "The price checks' own settings",
        ["facts"] = "The figures each report may use",
        ["changes"] = "What changed in each stock's figures",
        ["forward-returns"] = "How past picks turned out",
        ["fills"] = "Trades priced at the next open",
        ["news-pulse"] = "The day's news",
        ["rule-versions"] = "The plans' rules under other settings",
        ["close"] = "The night's close",
        ["try again"] = "The wait before the night's next try",
        ["night-note"] = "A line added under the night",
        ["nightly"] = "The night",

        // After the close.
        ["quarters"] = "Quarterly results",
        ["filings"] = "The day's company filings",
        ["insiders"] = "Insiders' trades",
        ["insiders-history"] = "Insiders' past trades",
        ["quality"] = "Quality at a fair price",
        ["improving"] = "Getting stronger as a business",
        ["book-cards"] = "The cards of the strategies that hold",
        ["treasury"] = "The Treasury's 10-year yield",
        ["overnight queue"] = "Reports waiting to be written",
        ["report"] = "Reports asked for",
        ["label-news"] = "The news labels asked for",
        ["news-test"] = "The news check tested on the stories marked by hand",
        ["news-test-load"] = "Stories marked by hand kept for the news check's test",
        ["news-study"] = "The news before our own trades studied",
        ["news-study-draw"] = "Our own trades drawn for the news study",
        ["news-study-tickers"] = "Earlier tickers kept for the news study",
        ["news-study-winners"] = "The news of the big winners studied",
        ["news-study-draw-winners"] = "The big winners drawn for the news study",
        ["backup"] = "The store's copy asked for",
        ["survivors"] = "Changes that passed, followed each night",
        ["waiting-variants"] = "Tests waiting for your yes, followed each night",
        ["tests-end"] = "Each test read against its rule, and stopped once it is done",
        ["after-night"] = "The AI stock picker asked for",

        // The AI stock picker.
        ["judge-facts"] = "What the AI stock picker reads",
        ["judge-pick"] = "The AI stock picker's picks",
        ["judge-naming"] = "The check that the picker knows no company by name",
        ["judge-review"] = "The AI stock picker's review",
        ["partner-account"] = "The picks made by statistics alone",
        ["picker-lessons"] = "What the AI stock picker learns",
        ["picker-rules"] = "The AI stock picker's own rules",
        ["picker-versions"] = "The AI stock picker's versions",
        ["picks-proof"] = "The check of the night's picks on every page",
        ["order-changes"] = "What changed in the orders and trades",
        ["plan-states"] = "Each order and trade as it stands",
        ["plan-odds"] = "How past cases like each plan ended",

        // Reports.
        ["research call"] = "A paid call for a report",
        ["research"] = "A report's documents",
        ["claims"] = "A report's claims checked",
        ["theme research"] = "An industry's documents",
        ["theme claims"] = "An industry section's claims checked",
        ["prose"] = "A report's sections stored",
        ["fundamentals"] = "A company's filed figures",
        ["staleness"] = "Whether a report is out of date",
        ["review"] = "The week's review",
        ["section review"] = "A section's drafts compared",
        ["section trial"] = "A section's trial draft",
        ["drain"] = "The run that writes reports",
        ["sec-tickers"] = "The SEC's list of companies",

        // The local model and the jobs of the day.
        ["news-labels"] = "The news labelled by the local model",
        ["local-run"] = "The local model's run",
        ["release-names"] = "Names taken out of results releases",
        ["release-history"] = "Past results releases",
        ["release-exhibits"] = "Results releases fetched",
        ["analysts"] = "A stock's analysts read",
        ["analyst-ratings"] = "A stock's analysts' ratings read",
        ["analysts-refresh"] = "Analysts' ratings refreshed",
        ["short-interest"] = "Shares sold short",
        ["names"] = "The list of symbols and company names",
        ["fill-check"] = "The session's check of orders and trades",
        ["order-news"] = "News read before a buy",
        ["member-deals"] = "Which companies are being bought out",
        ["account-fill"] = "What the accounts bought after the news",
        ["quote"] = "A delayed price",
        ["read-api"] = "The app",
        ["session-mark"] = "A session marked",
        ["site-sweep"] = "The check of every page",
        ["store-backup"] = "The store's copy",
        ["store-backup-started"] = "The store's copy started",

        // Commands run by hand and the monthly run.
        ["candidate-register"] = "A rule registered",
        ["shape"] = "The price checks' settings changed",
        ["filter history"] = "The price checks over past nights",
        ["filter history removal"] = "The price checks' past nights removed",
        ["family-replay"] = "A strategy replayed over past nights",
        ["rule-record"] = "A rule's record over past years",
        ["rule-record-open-floor"] = "A rule's record with no floor on the market",
        ["promotion-cases"] = "A change's past cases",
        ["promotion-swap"] = "A change put in place",
        ["take-profit-paper"] = "Other take-profits on paper",
        ["loop-entry-check"] = "The other ways of buying checked",
        ["loop-month-report"] = "The monthly run's report",
        ["verdict-sums"] = "The sums behind each verdict",
        ["month-winners"] = "The month's winners",
        ["sweep-answer"] = "A search's answer recorded",
        ["ledger-build"] = "Past cases built",
        ["ledger-build-long"] = "Past cases built over the long history",
        ["ledger-check"] = "Past cases checked",
        ["ledger-check-long"] = "Past cases checked over the long history",
        ["ledger-codes-again"] = "Past cases read again for some stocks",
        ["ledger-exits"] = "How past cases would have sold",
        ["ledger-next-open"] = "Past cases priced at the next open",
        ["session-readings"] = "What each past night read",
        ["session-readings-check"] = "What each past night read, checked",
        ["second-source-fill"] = "Past prices from a second source",
        ["check-settle"] = "Past prices settled against other sources",
        ["check-settle-store"] = "The store's prices settled against other sources",
        ["data-check"] = "Past prices checked",
        ["data-check-long"] = "The long history's prices checked",
        ["fallback-facts"] = "Filed figures read from a second line",
        ["filing-text"] = "The text of company filings",
        ["filings-instances"] = "The figures in company filings",
        ["filings-join"] = "Filings matched to their companies",
        ["filings-whole"] = "Whole company filings",
        ["ticker-join"] = "A stock's two symbols joined",
        ["news-fill"] = "Past news",
        ["dividends-history"] = "Past dividends",
        ["history-pull"] = "The long history collected",
        ["history-pull-companies"] = "The long history's companies",
        ["history-pull-holdings"] = "The long history's fund holdings",
        ["history-pull-index-funds"] = "The long history's index funds",
        ["history-pull-market"] = "The long history's indexes",
        ["history-pull-members"] = "The long history's members",
        ["history-pull-revenue"] = "The long history's revenue",
        ["history-pull-sector-funds"] = "The long history's sector funds",
        ["history-pull-splits"] = "The long history's splits",
        ["history-pull-carry-splits"] = "The long history's splits carried over",
        ["history-pull-surprises"] = "The long history's earnings surprises",
        ["history-purge"] = "Collected history removed",
        ["long-counts-read"] = "The long history's counts",
        ["long-facts"] = "The long history's filed figures",
        ["long-held-none"] = "The long history's stocks with no prices",
        ["long-members"] = "The long history's index members",
        ["long-prices"] = "The long history's prices",
        ["long-report-days"] = "The long history's report days",
        ["long-spans"] = "How long each stock was a member",
    };

    // The steps of the monthly run, each under its own name after these words.
    const string MonthlySteps = "loop-month-";

    static readonly IReadOnlyDictionary<string, string> Ended = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["ok"] = "Done",
        ["partial"] = "Partly done",
    };

    // The part of a step's name the list above names, and what follows it: a section, a round or a rule.
    static (string Kind, string After) Split(string stage)
    {
        var at = new[] { stage.IndexOf(": ", StringComparison.Ordinal), stage.IndexOf(", ", StringComparison.Ordinal) }.Where(place => place > 0).DefaultIfEmpty(stage.Length).Min();

        return (stage[..at], stage[at..]);
    }

    // A step in words, with what follows its name as the log wrote it; one the list does not name by its own name, its hyphens
    // spaces.
    public static string Of(string stage)
    {
        var (kind, rest) = Split(stage);

        return (Words.TryGetValue(kind, out var words) ? words
            : kind.StartsWith(MonthlySteps, StringComparison.Ordinal) ? "The monthly run: " + kind[MonthlySteps.Length..].Replace('-', ' ')
            : Capitalised(kind.Replace('-', ' '))) + rest;
    }

    // The same inside a sentence, a strategy's own name kept as it is written.
    public static string Within(string stage)
    {
        var words = Of(stage);

        return Split(stage).Kind is "quality" or "improving" or "dip-family" || words.Length == 0 ? words : char.ToLowerInvariant(words[0]) + words[1..];
    }

    // What the log writes after a step its deadline stopped. A night left unfinished at that step says it; a step after the close
    // stopped with the night's bars already stored, so beside one it is not so.
    public const string OldBars = " Last night's bars are kept and every name is stale.";

    // A reason the log wrote that names its step by the log's own name, with the step in words, and one full stop where the log put
    // its own after the reason's.
    public static string InReason(string reason) =>
        System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace(reason.Replace(OldBars, string.Empty, StringComparison.Ordinal), "\\bstep '([^']+)'", step => "the step '" + Of(step.Groups[1].Value) + "'"),
            "(?<!\\.)\\.\\.(?!\\.)",
            ".");

    public static string Outcome(string outcome) => Ended.TryGetValue(outcome, out var words) ? words : Capitalised(outcome.Replace('-', ' '));

    static string Capitalised(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];
}
