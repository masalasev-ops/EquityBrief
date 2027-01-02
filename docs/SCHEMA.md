# SCHEMA.md

The store, and the only place data ownership is declared. `writer-ownership` reads this file and reconciles it against the code in both directions: every writer declared here exists, and every writer in the code is declared here.

One SQLite file under the configured data root. One year of bars for five hundred names plus everything else is comfortably under a gigabyte, so the store is copied, diffed and backed up by hand.

---

## Conventions

**Prices and money are TEXT in storage and `decimal` in code. Statistics are `REAL` in storage and `double` in code.** Never `REAL` for a price. A helper that crosses the boundary does so explicitly and is named for it. `price-storage-form` asserts the storage half, which code review cannot see.

**Every table is `STRICT`, and that is not the money rule.** A `STRICT` table refuses a value it cannot losslessly convert, which is what stops text reaching an INTEGER column. It does not stop a double reaching a money column: SQLite renders the double as text and stores that, because the conversion is lossless. So the money rule rests on `price-storage-form` reading the migration text and on prices being `decimal` in code, and the suite pins the coercion with a test so the limit is read rather than rediscovered.

**Every instant is UTC.** A session date is a date, not an instant, and is stored as `TEXT` in `YYYY-MM-DD`. Where both a date and the instant that produced it matter, both are stored; the date carries the as-of semantics and the instant carries distinctness.

**No column holds an absolute path.** `store-portability` asserts it over a populated store.

**Grain is stated for every table.** A table with no stated grain is a table nobody can reason about.

**The applied schema version is SQLite's `user_version` pragma, not a table.** A version a table holds is a table this file would have to declare, with a grain, columns and an owner, to record what the file format already records. `schema-columns` asserts that every table in the store is one this file describes, and a migrations table nobody declared would fail it.

---

## Ownership summary

Operations are Insert, Update and Delete. A table may have different owners for different operations; it may never have two owners for one operation.

**Creating or altering a table is not one of the three.** The migration runner writes the schema and inserts nothing, so it owns no row in the table below, but for migration 169's removal of five `long_held_none` rows and migration 171's of four, which the table names as SchemaMigrations' delete, and migration 172's eight `mark_ruling` rows written on the operator's word, which it names as SchemaMigrations' insert. What a migration may do to a bar table is `bar-append-only`'s business, and that check reads every migration.

**The suite is exempt.** It writes to throwaway stores in temporary directories, because a check that reads the live store is a check whose result depends on last night. `writer-ownership` reads the shipped source, and nothing in the suite reaches the configured data root.

**A replay's copy is not the store.** From 23.10's replay fix the replay writes two copies of the store in a folder outside the data root, each marked by a file beside it, and on those copies alone it renames the 28 tables the deciding steps read and never write behind views capped at the night replayed, stands the deciding steps' own tables as on the evening before the first night by the steps' own undo of a night, registers each moved rule again at its own instant on the new build's copy, through the register's own writer, and hashes the open ladder windows there as the new build applies them; then each build's night writes its copy as a night writes the store (see: The replay compares the old build and the new over two copies of the store capped night by night, and a moved live rule keeps its record only where every trade is the same). None of it is an operation on the store this file declares owners for: every write it makes refuses a store carrying no copy's mark beside it, the copying reads the store through SQLite's own backup alone, and the copies are removed whole once compared.

| Table | Insert | Update | Delete |
|---|---|---|---|
| `membership` | MembershipLoader | MembershipLoader | none |
| `bar` | Backfill, BarFetcher, CorporateActionChecker, LateBarAsker | none | BarFetcher, CorporateActionChecker |
| `late_bar_ask` | LateBarAsker | LateBarAsker, LateBarReadings | none |
| `entry_reading` | EntryReader, LateBarReadings | none | EntryReader |
| `split_name` | SplitNameReader | none | none |
| `kept_bar` | BarFetcher | none | none |
| `market_bar` | MarketSeriesFetcher | MarketSeriesFetcher | none |
| `live_quote` | QuoteJob | none | none |
| `analyst_view` | AnalystJob | none | none |
| `analyst_rating` | RatingsJob | none | none |
| `treasury_yield` | TreasuryReader | none | none |
| `short_interest` | ShortInterestReader | ShortInterestReader | none |
| `listed_name` | NamesRefresh | NamesRefresh | none |
| `calendar` | CalendarFetcher | CalendarFetcher | CalendarFetcher |
| `pulled_bar` | HistoryPull | none | HistoryPull |
| `pulled_earnings` | HistoryPull | none | HistoryPull |
| `pulled_surprise` | HistoryPull | none | HistoryPull |
| `pulled_market_bar` | HistoryPull | none | HistoryPull |
| `pulled_company` | HistoryPull | none | HistoryPull |
| `pulled_shares` | HistoryPull | none | HistoryPull |
| `pulled_split` | HistoryPull | none | HistoryPull |
| `pulled_revenue` | HistoryPull | none | HistoryPull |
| `pulled_member` | HistoryPull | none | HistoryPull |
| `pulled_income` | HistoryPull | none | HistoryPull |
| `pulled_snapshot` | HistoryPull | none | HistoryPull |
| `pulled_holding` | HistoryPull | HistoryPull | HistoryPull |
| `indicator` | IndicatorEngine, LateBarReadings | IndicatorEngine | IndicatorEngine |
| `chart_average` | ChartAverager | none | ChartAverager |
| `earnings_move` | PageHistoryReader | none | PageHistoryReader |
| `long_view` | PageHistoryReader | none | PageHistoryReader |
| `swing` | SwingFinder, LateBarReadings | SwingFinder | SwingFinder |
| `volume_profile` | VolumeProfileBuilder, LateBarReadings | VolumeProfileBuilder | VolumeProfileBuilder |
| `level` | LevelBuilder, LateBarReadings | LevelBuilder | LevelBuilder |
| `ladder` | LadderBuilder, LateBarReadings | LadderBuilder | LadderBuilder, LateBarReadings |
| `move` | MoveAnnotator | MoveAnnotator | MoveAnnotator |
| `peer_reading` | MoveAnnotator | MoveAnnotator | MoveAnnotator |
| `earnings_reaction` | MoveAnnotator | MoveAnnotator | MoveAnnotator |
| `swing_reading` | SwingReader, LateBarReadings | none | SwingReader, LateBarReadings |
| `market_reading` | SwingReader | SwingReader | SwingReader |
| `gate_result` | SwingFilter, FilterHistory | none | SwingFilter, FilterHistory |
| `filter_version` | ShapeCommand | ShapeCommand | none |
| `shape_proposal` | ShapeProposer | ShapeCommand | none |
| `listing` | ShortlistBuilder | ShortlistBuilder | none |
| `list_rule` | NightClose | NightClose | none |
| `family_result` | FamilyEvaluator | none | FamilyEvaluator |
| `family_night` | FamilyLister | none | FamilyLister |
| `family_pick` | FamilyLister | none | FamilyLister |
| `family_trade` | FamilyRecorder | FamilyRecorder, ReplacedClosing | FamilyRecorder |
| `heavyweight_night` | HeavyweightBook | none | HeavyweightBook |
| `heavyweight_holding` | HeavyweightBook | HeavyweightBook, ReplacedClosing | HeavyweightBook |
| `heavyweight_rule_night` | HeavyweightBook | none | HeavyweightBook |
| `heavyweight_rule_holding` | HeavyweightBook | HeavyweightBook, ReplacedClosing | HeavyweightBook |
| `index_family_night` | IndexFamilies | none | IndexFamilies |
| `index_family_result` | IndexFamilies | none | IndexFamilies |
| `index_family_pick` | IndexFamilies | none | IndexFamilies |
| `index_family_trade` | IndexFamilies | IndexFamilies, ReplacedClosing | IndexFamilies |
| `index_heavyweight_holding` | IndexFamilies | IndexFamilies, ReplacedClosing | IndexFamilies |
| `index_rule_trade` | IndexFamilies | IndexFamilies, ReplacedClosing | IndexFamilies |
| `index_heavyweight_rule_night` | IndexFamilies | none | IndexFamilies |
| `index_heavyweight_rule_holding` | IndexFamilies | IndexFamilies, ReplacedClosing | IndexFamilies |
| `dip_night` | DipFamily | none | DipFamily |
| `dip_result` | DipFamily | none | DipFamily |
| `dip_pick` | DipFamily | none | DipFamily |
| `dip_trade` | DipFamily | DipFamily, DipClosing | DipFamily |
| `decision_card` | DecisionCards | DecisionCards | DecisionCards |
| `rule_record` | RuleRecorder | RuleRecorder | none |
| `rule_night` | RuleCards, CandidateRegistrar | none | RuleCards |
| `rule_pick` | RuleCards | RuleCards, ReplacedClosing | RuleCards |
| `trade_fill` | TradeFiller, ReplacedClosing | TradeFiller, ReplacedClosing | none |
| `account_fill` | AccountFiller | none | none |
| `range_fill` | AccountFiller | none | none |
| `forming_row` | RuleCards | none | RuleCards |
| `setup` | SetupLedger | SetupLedger | SetupLedger |
| `setup_night` | SetupLedger | none | SetupLedger |
| `ledger_summary` | SetupLedger | none | SetupLedger |
| `ledger_reading` | SetupLedger | SetupLedger | SetupLedger |
| `session_reading` | SetupLedger | SetupLedger | SetupLedger |
| `session_reading_year` | SetupLedger | none | SetupLedger |
| `promotion_case` | PromotionCaseStore | none | none |
| `promotion_case_words` | CaseWords | none | none |
| `trade_story` | TradeStoryWriter | none | none |
| `order_news_pin` | OrderNewsReader | none | none |
| `order_news_read` | OrderNewsReader | none | none |
| `order_story` | OrderNewsReader | none | none |
| `order_story_answer` | OrderNewsReader | none | none |
| `order_story_whose` | OrderNewsReader | none | none |
| `order_news` | OrderNewsReader | none | none |
| `order_agreement` | OrderNewsReader | none | none |
| `stock_deal` | OrderNewsReader | none | none |
| `industry_story` | OrderNewsReader | none | none |
| `industry_story_answer` | OrderNewsReader | none | none |
| `promotion_press` | ReadApi | none | none |
| `promotion_swap` | PromotionSwap | none | none |
| `notebook` | IdeaTestRun, NotebookFill, BookTestRun | none | none |
| `survivor` | SurvivorDesk | none | none |
| `survivor_state` | SurvivorDesk | none | none |
| `survivor_pick` | SurvivorDesk | none | none |
| `survivor_book_night` | SurvivorDesk | none | none |
| `waiting_variant` | CandidateRegistrar | none | none |
| `waiting_variant_stop` | CandidateRegistrar | none | none |
| `waiting_variant_trade` | WaitingVariants | none | none |
| `test_past` | TestPast | none | none |
| `recipe` | RecipeDesk | none | none |
| `recipe_run` | RecipeDesk | none | none |
| `recipe_reading` | RecipeDesk | none | none |
| `data_request` | RecipeDesk | none | none |
| `partner_run` | PartnerDesk | none | none |
| `partner_cell` | PartnerDesk | none | none |
| `review` | ReviewerDesk | none | none |
| `research_ask` | Researcher | none | none |
| `research_failure` | Researcher | none | none |
| `research_idea` | Researcher | none | none |
| `picker_rule_ask` | PickerRuleDesk | none | none |
| `picker_rule` | PickerRuleDesk | none | none |
| `judge_review` | JudgeReviewDesk | none | none |
| `judge_review_ask` | JudgeReviewDesk | none | none |
| `picker_lesson` | PickerLessonDesk | none | none |
| `picker_draw` | ReviewerDesk | none | none |
| `picker_version` | JudgeVersionDesk | none | none |
| `picker_version_event` | JudgePicker | none | none |
| `picker_version_press` | ReadApi | none | none |
| `picker_past_case` | JudgePicker | none | none |
| `partner_pick` | PartnerAccount | none | none |
| `plan_odds` | PlanOddsDesk | none | none |
| `buy_range_width` | RangeWidthTest | none | none |
| `idea_box` | ReadApi | none | none |
| `idea_box_answer` | IdeaBoxReader | none | none |
| `idea_box_confirm` | ReadApi | none | none |
| `loop_run` | WalkForwardTester | none | none |
| `loop_proposal` | WalkForwardTester | none | none |
| `loop_test` | WalkForwardTester | none | none |
| `loop_finding` | WalkForwardTester | none | none |
| `loop_reading` | WalkForwardTester | none | none |
| `loop_model` | WalkForwardTester | none | none |
| `loop_reference` | WalkForwardTester | none | none |
| `loop_rule` | WalkForwardTester | none | none |
| `loop_rule_year` | WalkForwardTester | none | none |
| `loop_rule_unit` | WalkForwardTester | none | none |
| `book_record` | WalkForwardTester | none | none |
| `loop_pooled` | PooledTest | none | none |
| `loop_link` | WalkForwardTester | none | none |
| `release_answer_edge` | WalkForwardTester | none | none |
| `loop_decision` | ReadApi | none | none |
| `loop_applied` | LoopApply | none | none |
| `provisional_setting` | LoopApply | none | none |
| `loop_alarm` | LiveAlarmReader | none | none |
| `filed_fact` | FilingsRefresher | FilingsRefresher | FilingsRefresher |
| `fallback_fact` | FilingsRefresher, FallbackFactFill | none | none |
| `filed_fact_pull` | FilingsRefresher | none | none |
| `filing_day` | FilingsRefresher | none | none |
| `insider_trade` | InsiderTrades | none | none |
| `insider_read` | InsiderTrades | none | none |
| `sec_ticker` | SecTickers | none | none |
| `reading_pin` | LocalRun | LocalRun | none |
| `release_document` | ReleaseFetch | ReleaseFetch | none |
| `release_check` | ReleaseFetch | none | none |
| `release_day` | ReleaseFetch | ReleaseFetch | none |
| `release_filer` | ReleaseFetch | ReleaseFetch | none |
| `release_reading` | LocalRun | none | none |
| `release_probe` | LocalRun | none | none |
| `loop_idea` | IdeaGenerator | none | none |
| `taken_trade` | ReadApi | ReadApi, TakenFollower | ReadApi |
| `taken_record` | TakenFollower | none | TakenFollower |
| `dividend_reading` | QuarterFetcher | none | none |
| `dividend_event` | DividendKeeper | none | none |
| `estimate_trend` | QuarterFetcher | none | none |
| `estimate_trend_night` | TrendsFetcher | none | none |
| `sweep_answer` | SweepAnswers | SweepAnswers | none |
| `forward_return` | ForwardReturnFiller | ForwardReturnFiller | ForwardReturnFiller |
| `facts` | FactsAssembler | ChangeDetector | FactsAssembler |
| `fundamentals` | FundamentalsFetcher | none | none |
| `fundamentals_snapshot` | FundamentalsFetcher | none | none |
| `reported_quarter` | QuarterFetcher | none | none |
| `quarter_ask` | QuarterFetcher | none | none |
| `company` | QuarterFetcher | none | none |
| `fundamental_reading` | FundamentalReader | none | FundamentalReader |
| `member_reading` | MemberReader | LateBarReadings | MemberReader |
| `fundamental_score` | FundamentalScorer | none | FundamentalScorer |
| `quality_night` | QualityFamily | none | QualityFamily |
| `quality_result` | QualityFamily | none | QualityFamily |
| `quality_holding` | QualityFamily | QualityFamily, ReplacedClosing | QualityFamily |
| `improving_night` | ImprovingFamily | none | ImprovingFamily |
| `improving_result` | ImprovingFamily | none | ImprovingFamily |
| `improving_trade` | ImprovingFamily | ImprovingFamily, ReplacedClosing | ImprovingFamily |
| `switch_reading` | MemberReader | none | MemberReader |
| `estimate_reading` | EstimatesFetcher | none | none |
| `news_pulse` | NewsPulseCounter | none | NewsPulseCounter |
| `news_article` | NewsPulseCounter | none | none |
| `news_label` | NewsLabeller | none | NewsLabeller |
| `label_pin` | NewsLabeller | none | none |
| `news_press` | ReadApi | none | none |
| `news_test_story` | NewsQuestionTest | none | none |
| `news_test_run` | NewsQuestionTest | none | none |
| `news_study_trade` | TradeNewsStudy | none | none |
| `news_study_stock` | TradeNewsStudy | none | none |
| `news_study_call` | TradeNewsStudy | none | none |
| `news_study_story` | TradeNewsStudy | none | none |
| `news_study_answer` | TradeNewsStudy | none | none |
| `news_study_ticker` | TradeNewsStudy | none | none |
| `news_study_market` | TradeNewsStudy | none | none |
| `news_study_trade_story` | TradeNewsStudy | none | none |
| `news_study_trade_figure` | TradeNewsStudy | none | none |
| `news_study_trade_answer` | TradeNewsStudy | none | none |
| `research_section` | ResearchRunner, ProseWriter | ClaimChecker | none |
| `theme_section` | ThemeResearchRunner | ClaimChecker | none |
| `source_document` | ResearchRunner, ThemeResearchRunner | none | none |
| `candidate_register` | CandidateRegistrar | none | none |
| `rule_version` | RuleVersionScorer | RuleVersionScorer | none |
| `version_score` | RuleVersionScorer | RuleVersionScorer | RuleVersionScorer |
| `version_block` | RuleVersionScorer | none | none |
| `series_state` | CorporateActionChecker | CorporateActionChecker, LateBarAsker | none |
| `ticker_join` | TickerJoins | none | none |
| `session_mark` | SessionMarks, ReadApi | none | none |
| `mark_ruling` | ReadApi, SchemaMigrations | none | none |
| `data_check` | DataChecker | none | DataChecker |
| `long_snapshot` | LongMembers | none | LongMembers |
| `long_holding` | LongMembers | none | LongMembers |
| `long_span` | LongMembers | none | LongMembers |
| `long_bar` | LongPricePull | none | LongPricePull |
| `long_market_bar` | LongPricePull | none | LongPricePull |
| `long_print` | LongPricePull | none | LongPricePull |
| `long_split` | LongPricePull | none | LongPricePull |
| `long_dividend` | LongPricePull | none | LongPricePull |
| `long_filing` | LongPricePull | none | LongPricePull |
| `long_held_none` | LongPricePull | none | SchemaMigrations |
| `long_fill_bar` | SecondSourceFill | none | none |
| `long_fill_hole` | SecondSourceFill | none | none |
| `source_ask` | SecondSourceFill | none | none |
| `order_change` | OrderChangesRun | none | none |
| `plan_state` | OrderChangesRun | none | none |
| `fill_check` | FillCheck | none | none |
| `reach_check` | FillCheck | none | none |
| `fill_odds` | FillOddsTest | none | none |
| `trail_stop` | OrderChangesRun | none | none |
| `picks_proof` | PicksProofKeeper | none | none |
| `site_sweep` | SiteSweepKeeper | none | none |
| `unreliable_mark` | SecondSourceFill | none | none |
| `price_check` | SecondSourceFill | none | none |
| `check_settled` | SecondSourceFill | none | none |
| `long_fact` | LongFactPull | none | LongFactPull |
| `filing_text` | FilingTextPull | none | FilingTextPull |
| `long_setup` | SetupLedger | none | SetupLedger |
| `long_reading` | SetupLedger | none | SetupLedger |
| `long_outlier` | SetupLedger | none | SetupLedger |
| `departed_setup` | SetupLedger | none | SetupLedger |
| `long_search` | LongSearch | none | none |
| `plan_point` | PlanPointTest | none | none |
| `dividend_wait` | CorporateActionChecker | CorporateActionChecker | CorporateActionChecker |
| `chart_check` | ChartChecker | none | ChartChecker |
| `split_event` | CorporateActionChecker | none | none |
| `research_request` | ReadApi, RequestDrain | ReadApi, RequestDrain | none |
| `watch_list` | ReadApi | none | ReadApi |
| `quote_request` | ReadApi | none | none |
| `analyst_request` | ReadApi | none | none |
| `judge_fact` | JudgeFactWriter | none | JudgeFactWriter |
| `judge_naming` | JudgeNamingTest | none | none |
| `judge_pin` | JudgePicker | none | none |
| `judge_run` | JudgePicker | none | none |
| `judge_ask` | JudgePicker | none | none |
| `judge_pick` | JudgePicker | none | none |
| `treasury_bill` | VerdictSums | none | none |
| `verdict_account` | VerdictSums | none | none |
| `verdict_trade` | VerdictSums | none | none |
| `verdict_week` | VerdictSums | none | none |
| `verdict_year` | VerdictSums | none | none |
| `verdict_market` | VerdictSums | none | none |
| `verdict_revision` | VerdictSums | none | none |
| `take_profit_day` | VerdictSums | none | none |
| `take_profit_variant` | TakeProfitPaper | none | none |
| `take_profit_trade` | TakeProfitPaper | none | none |
| `take_profit_decision` | ReadApi | none | none |
| `stop_day` | VerdictSums | none | none |
| `verdict_basis` | VerdictSums | none | none |
| `month_winner` | WinnersKeeper | none | none |
| `stop_variant` | TakeProfitPaper | none | none |
| `stop_trade` | TakeProfitPaper | none | none |
| `run_log` | every component that writes appends | RunLog | none |

**`bar` has four inserters and two deleters, and that is the one exception this file argues for.** Backfill inserts a name's first year, once, on the run that finds it holding none. BarFetcher inserts the day's bars and drops the sessions that fall out of the retention window on the night they fall out of it. CorporateActionChecker deletes and reinserts a name's whole year when an action changes its adjusted prices. LateBarAsker appends a member's one bar of the night, which the day file did not carry, and moves no stored bar (see: A member missing from the night's day file is asked for with its own request at the end of the fetch and once more in the off-peak run, at most 20 asks a night).

**Two removals are sanctioned, and neither takes a bar out of a series it leaves standing.** Retention removes every session below a date boundary, for every name at once, and what remains is still a contiguous series ending tonight. A refetch removes one name's whole year and writes it back inside the same transaction, so the series is replaced rather than shortened. The hard rule that bars are append-only is about the third thing, a bar inside a stored series being deleted or edited while the rest stands, and that is what stays forbidden: no update to a bar by anything, and no delete by any component this table does not name. `bar-append-only` asserts it over the shipped source and over every migration, permitting a delete only in the file of a component declared here as a deleter of `bar`, and its negative proof plants one in a file that is not.

This was a three-way contradiction until 1.4 and not a two-way one. The `bar` note said the fetcher drops old sessions, this row gave Delete to the corporate action checker alone, and the paragraph above said twice that a refetch was the only sanctioned removal. Any two of the three could be read as agreeing, which is why it survived a review.

**The six computed tables have no deleter, and 4.0 ruled that each will be deleted by its own writer** (see: Every computed table's writer is its own deleter). Section 16 states one year, recomputed nightly and kept for the harness, over indicators, swings, volume profile, levels, ladders and moves, and this table gives Delete to nobody for any of the six. It is the same defect as `bar`'s before 1.4 and `news_pulse`'s before 1.4, in a third place: a retention window nobody owns is a table that grows forever while the document says it does not.

The grain is what makes it urgent rather than tidy. `indicator` and `swing` key on a session, so both replace with the series and grow only as it does. `volume_profile`, `level` and `ladder` key on an as-of date, so each writes a new set every night and replaces nothing. At the band counts the fixture averages, five hundred names put something of the order of three and a half million rows a year into a store nothing can reduce.

**Five of the six were declared at 4.2 and `move` waited for 5.2**, because `MoveAnnotator` did not exist until then and a deleter declared before its component deletes is a declaration with nothing behind it, which `writer-ownership` refuses in that direction too. It refused exactly that when the rows were changed at 4.0 ahead of the code, and again at 5.0 when the sector column was declared ahead of its migration. All six are declared now.

Each writer drops the rows that fall out of the window on the night they fall out, which is what `BarFetcher` does for `bar` and `NewsPulseCounter` for `news_pulse`. The boundary is one year back from the newest stored session, read from the store so a component run on its own drops what a night would. A drop removes whole sessions or whole as-of sets below that date and never a row from inside a set that stands, which is the distinction the `bar` note draws. The writers keyed on an as-of date, `level` and `volume_profile`, also replace the name's set for the as-of they are writing whole, inside the transaction that writes it, because their rows are keyed on a band's edge and a second run for one night after a refetch moved the prices would otherwise leave both sets standing.

The `DELETE` lives in each component's own file rather than in a shared helper, because a write is attributed to the file it appears in: a helper holding the statement would be a file that deletes and is declared nowhere.

**`facts` is inserted by one component and updated by another, and no column is written by both in one operation.** FactsAssembler inserts the facts file and its hash. ChangeDetector writes the material-change list on a row that already exists, and empties `payload` on that same row under the retention. A split is permitted where two components own disjoint declared column sets per operation on the same grain, and the declared sets are below. The delete is the assembler's, and it removes one row only: tonight's file for a name, where it differs from the one the store now computes, so the insert writes the new one in its place (see: A re-run replaces a night's facts file where the store now computes a different one).

**`research_request`, `watch_list`, `taken_trade`, `loop_decision`, `quote_request` and `analyst_request` are the six tables the read surface writes, and the split on the first is by operation.** ReadApi does two things: it inserts a request when a press asks for one, from tonight's list or from a name's page, and it updates a request nobody has claimed to `withdrawn` when a press on the queue screen takes it out. RequestDrain belongs to the worker and moves the same row through `writing` and then `written` or `refused`, puts a row a drain left `writing` when it ended back to `outstanding` (see: A request a drain left being written is put back as outstanding by the next drain, and a pass that fails settles its request as refused), and after the night's close it inserts the night's own requests, six taken in turn from the three indices' pages: the insert is split between the two by what asks, a press on a screen or the night (see: The six reports a night are taken in turn across the three indices, one at a time in the page's order). No column is written by both in one operation and the declared sets are below, which is the permission `facts` is already declared under. The read surface still writes nothing a pass writes: a request is an ask, and the research it leads to is the worker's (see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now). The watch list is the operator's own: ReadApi inserts a name on one press and deletes it on another, and nothing but the pages reads it (see: The watch list is the operator's own, up to twenty names of the index, on a page of its own). The taken trades are the operator's own too: ReadApi inserts one on a card's Taken press, deletes one on its Not taken press before a night has followed it, and records an exit on a third, and no component that picks a stock, orders a list or keeps a record reads them. The decisions are the operator's word on the loop's proposals: ReadApi inserts one on a Loop page press and never edits it, and the worker's apply step reads it and writes what it did in tables of its own (see: An approved change is applied by the night's own build on the index it was approved on alone). A quote request is a name page's ask for its delayed quote: ReadApi inserts one when the page's script asks inside the regular session and the name's newest is not inside the interval, and the quote job the ask starts answers it in `live_quote`, which it alone writes (see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap). From 20.13 an analyst request is a chart page's ask for its stock's analysts, Yahoo's as the page opens and TipRanks' on its press: ReadApi inserts one where the ask passes the read surface's checks, and the analyst job and the ratings job it starts answer it in `analyst_view` and `analyst_rating`, which each alone writes (see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it) (see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer).

**`research_section` and `theme_section` are inserted by the writers and updated only by the checker.** A pending section is written by whichever model wrote it and is then accepted or rejected by ClaimChecker. Nothing else touches the status.

**`rule_version` has one updater and no deleter, and the update is the close.** A window is opened by an insert and closed by writing its `closed_at`, `evidence` and, for a replacement, `replaced_by`, which is the one change a version row ever takes: a closed window keeps every other column it was opened with, because the scores written under it are of the rule as it stood then and a row edited afterwards would make them scores of something else. Nothing deletes a version, for the reason nothing deletes a registration.

**`version_score` has a deleter and it is the retention, not a correction.** The scorer drops the scores that fall out of the one-year window on the night they fall out of it, as every computed table's writer does (see: Every computed table's writer is its own deleter). A score inside the window is replaced rather than corrected: a re-run of a night writes that night's set again, inside the transaction that writes it, which is the update this table declares. A backfill writes only the scores not stored yet and keeps the rest (see: A backfill scores only a night the store computed, at that night's own price scale, and never rewrites a score already stored). It is the same shape the two as-of-keyed computed tables have, where a second run for one night after a refetch moved the prices would otherwise leave both sets standing.

**`version_block` has no updater and no deleter, and the absence is the whole point of the table.** The retention does not reach it and nothing else removes a row from it. A block's two excesses and two counts are computed on the night the block completes and written once; a block already held is not recomputed, and the write that reaches one anyway keeps the row it conflicts with rather than replacing it. A sum that moved after the look that read it would make that look's boundary one found over an arrangement the record no longer has, which is the same reason a look reads whole blocks rather than the closed setups inside an unfinished one (see: A version's record is read from the blocks frozen as each completed). A window holds at most 16 blocks, the last look never being extended, so the windows open at once hold at most 288 rows between them. A closed window keeps its blocks, and the runbook's remedy for a moved pin closes every open window and opens its replacement, so the table holds at most 16 rows for each window ever opened and has no bound over the windows open at once.

**`candidate_register` has no updater and no deleter, and that is load bearing.** Pre-registration only works if a registered candidate cannot be changed after results arrive. A retirement is a new dated row naming what it retires, and a name retired may be registered again, standing once by its last row (see: A candidate stands by the last row naming it, and a name retired and registered again stands once). `register-append-only` asserts the absence in both the source and a live attempt, a replace included.

---

## Tables

### membership
Grain: one row per index, ticker and membership span.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index this membership is in: `GSPC`, the S&P 500, whose spans the provider answers, and from 15.1 `MID` and `SML`, the S&P 400 and 600, read from their funds' holdings files |
| `ticker` | TEXT | |
| `joined` | TEXT | date, null when the provider carries none; a 400 or 600 span's is the session of the night its fund first listed the name |
| `left` | TEXT | the date the name stops being a member, null until a leave is announced or the feed stops listing the span. The provider carries a leave before it takes effect, so a name with a date here is still a member on every session before it. A span the feed no longer lists carries the session of the night that found it unlisted |
| `observed_at` | TEXT | UTC instant of the fetch that recorded this |
| `sector` | TEXT | the sector the provider last named for this ticker, null where it has named none, and null on every 400 and 600 row, whose fund's file names GICS's sectors where the provider names its own. After `observed_at` because it was added by an `ALTER TABLE` at 5.1 and SQLite appends, and this file states the order the store has rather than the order that reads best |
| `industry` | TEXT | the industry the provider last named for this ticker, null where it has named none. After `sector` because it was added by an `ALTER TABLE` at 6.9 |
| `name` | TEXT | the company's name as the provider's span for this ticker states it, null where the span states none. Last because it was added by an `ALTER TABLE` at the 5.1 correction of 2026-09-18 |

Unique on `index_code`, `ticker` and `joined` with the unknown folded to a value, which is an expression index rather than a primary key.

Kept forever. Without the spans, a name added last month would appear in a sixty-evening window it was never part of.

**A span the feed no longer lists leaves on the session of the night that finds it unlisted, and a screen draws one span a ticker.** The upsert is keyed on the join date, so a span whose start the provider corrects is written as a second row, and the night that writes it closes the first on its session, as it closes the span of a ticker the provider renamed and lists no longer. A span the feed lists again is reopened by the upsert, which writes the feed's leave date over the one the night wrote. A night whose feed stops listing more tickers than the loader closes in one night closes none (see: A ticker the index feed stops listing leaves the index on the night it goes unlisted). The sessions before a re-dated span was closed are covered by both of its rows, so the read surface draws each ticker once, from its current span with the newest `observed_at`, and the nightly stages read every current span and write one row a ticker.

**The S&P 400's and 600's rows are read from their funds' holdings files, which carry today's holdings and no dates** (see: The S&P 400's and 600's members are read each night from their funds' own holdings files). The loader writes them in the same run and under the same instant as the S&P 500's, one request a fund: a stock a file lists for the first time opens a span on the night's session, a stock it lists again keeps the span it opened on, and a span it stops listing closes on the night's session, unless more than 8 of the 400's or 12 of the 600's went unlisted at once, which closes none. A name the S&P 500 holds on the session is not written under a fund's index, since the three indices hold no company in common, so its span there closes as if the file had dropped it. A file that cannot be read changes no row of its index. Each row carries the file's name for the company and no sector (see: The universe is the S&P 1500's three indices with each member tagged by its index, and membership is fetched).

**`joined` admits an unknown, and that was forced by the provider rather than chosen.** The live payload carries 822 spans and 145 have no start date, two of them current members: IR and WAB are in tonight's snapshot of 503 and the provider will not say since when. Dropping such a name takes a real member out of the index and out of everything computed from it, and writing a date nobody has is the guess this file refuses elsewhere. The unknown cannot sit in a primary key, because SQLite treats nulls as distinct and a second night would insert a second row rather than conflicting with the first, so the uniqueness moved to an index that folds it. That is the one place a sentinel belongs: inside the index that enforces uniqueness, never in the column a query reads.

**`sector` comes from the response the loader already fetches, at no extra request, and a departed name keeps the last one it was seen with.** Ruled at 5.0 and declared here at 5.1, which is the checkpoint that migrates it and writes it, because a column declared before the migration creates it is a declaration with nothing behind it and `schema-columns` refuses it in that direction. The constituents payload carries a `Components` object with a sector and an industry per current member, beside the `HistoricalTickerComponents` object the membership spans are read from. The two are read for different things and only the second is the index: a permanent test refuses the snapshot object as the membership, and that stands. The sector is written when a name is seen in `Components` and is never cleared, so a name that has left keeps the sector it carried when it was last observed, dated by the `observed_at` already on the row. A name that left before this column existed carries null, and null is drawn as not on file and excluded by name from every sector bucket rather than falling into one, because a filter that reads an absent value as a category is the defect this file has already paid for twice.

**`industry` comes from the same snapshot object as `sector`, at no extra request, and it is what a theme is.** Added at 6.9, which is the checkpoint that writes the first theme record. One theme pass serves every member the index names in one industry, so the industry has to be on file for every member rather than for the names someone has opened, and the snapshot already carries it beside the sector. It is coalesced as the sector is, so a departed name keeps the industry it was last seen with (see: A theme is the industry the index names for a member, and one theme pass serves every member it names).

**`name` comes from the span the loader already reads, at no extra request, and is coalesced as the sector is.** The spans carry a name for every ticker they list, current and departed, where the snapshot object carries current members alone, so the name is read from the span and a departed name has one. A night whose span states none keeps the name the row holds. The name page states it beside the ticker, and a research pass reads it to tell an article about the company from one that only mentions it (see: The membership row carries the company's name the index feed states).

**A row whose join date is unknown answers no to a past-date query and yes to members now.** A comparison against null is null, so such a name is absent from the set for any past date, which is the truthful answer: nothing here can say whether it was a member in June. Whether it is a member tonight is a question about tonight's session, answered by a join date on or before it or unknown and a leave date after it or absent, and a row with no join date is a constituent the provider lists today. `left IS NULL` was that answer until the phase 5 sign-off and is not one, because the provider carries a rebalance before it takes effect: a name with a leave date a week out is a member for the week, and a name with a join date a week out is not yet one (see: An announced index change takes effect on its effective date, and a joining name is stored from the announcement).

### bar
Grain: one row per ticker per session.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | date |
| `open`, `high`, `low`, `close` | TEXT | decimal in code, and one adjusted price set |
| `volume` | INTEGER | |
| `source` | TEXT | which endpoint delivered it, and `substitute` where the bar is Yahoo's, checked against Nasdaq, in place of a row the provider's day file refused (see: A member's day bar the provider sends impossible is skipped and asked of Yahoo with Nasdaq's check once every file is read) |
| `observed_at` | TEXT | UTC instant |
| `raw_close` | TEXT | decimal in code, the provider's unadjusted close |

Primary key: `ticker`, `session_date`.

**The four prices are one set and it is the adjusted one** (see: The stored series is adjusted). The provider adjusts the close alone, so the other three are scaled by the same factor before they are stored. A bar holding three raw prices beside one adjusted price is a bar that could not have traded, and 1.2 stored 96 of 756 fixture bars whose close fell outside their own low and high.

**`raw_close` is the input to that factor, which is why it is kept.** The factor is the adjusted close over the raw one, and a store holding only the adjusted set cannot recompute or audit it after a later restatement moves it. The corporate action checker's refetch is what moves it, so the component that rewrites a year needs the input to the arithmetic and not only its output. It is written by whichever component writes the bar. The arithmetic that draws or computes reads the adjusted set, and among the readers of this column are the forward return filler, for the listing session's factor a stored plan is scaled by, because a plan keeps the scale the series had on its night and a later restatement moves the series and not the plan (see: An outcome once decided is never rewritten, and a setup still in play is scored with its plan scaled by its listing session's adjustment factor); and the decision cards, for the steps the factor takes on each ex-dividend date, from which a card reads how many dividends a year a company pays where the quarters fetch has kept none of its dividend (see: A pick's next ex-dividend date is the calendar's where it declares one, and otherwise estimated from the dividend the quarters fetch kept or else from the newest fundamentals fetch and the steps its dividends leave in the bars); and from 18.3 the read surface, for the same steps, which the name page's chart marks as ex-dividend dates before the first dividend the keeper kept (see: The chart marks each report and each ex-dividend date over its sessions, the ex-dates a kept dividend's and before the first kept one the steps the dividends leave in the bars), and for an earlier night's pages, which draw each stored price at the one the stock traded at that night (see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps).

It sits last because migration 4 adds it to a table migration 3 created, and `bar-append-only` forbids a migration dropping a bar table to reorder its columns.

One year retained. The fetcher drops sessions older than the retention window on the night they fall out of it, and is declared above as a deleter of this table because it does.

### chart_check
Grain: one row per night, stock, flag, kind and session.

| Column | Type | Notes |
|---|---|---|
| `night` | TEXT | the newest stored session the check read over |
| `ticker` | TEXT | |
| `flag` | TEXT | a, b, c or e, the audit's flags, or note, a real event the chart page says in words |
| `kind` | TEXT | what the flag found, as "copied candle", or what the note says, as "move" |
| `session_date` | TEXT | the session it stands on |
| `says` | TEXT | the words a person reads |
| `run_id` | TEXT | the night that wrote it |

Primary key: `night`, `ticker`, `flag`, `kind`, `session_date`.

**What the chart check found, read by the chart page and the proof page and by no rule** (see: The chart check reads every member's chart after the bars land and asks nothing of the network, and lists what it finds the morning it appears) (see: A real event the chart check confirms is a line beneath the chart saying what happened on that date). The night writes its rows whole and keeps the night before's, which it reads for what is new, removing anything older in the same transaction.

### split_event
Grain: one row per stock per split the night's day files carried for a member.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `ex_date` | TEXT | the first session trading on the new basis |
| `new_shares` | TEXT | decimal in code, the shares one block of old shares became |
| `old_shares` | TEXT | decimal in code, the old shares in that block |
| `run_id` | TEXT | the night that kept it, or the remedy's pull |

Primary key: `ticker`, `ex_date`.

**A split the day files carried, kept for the chart check to read that the stored bars carry it.** The first answer stands, nothing updates or deletes a row, and a ratio that is not two numbers is left out. From the operator's answer of 2026-11-17 the share check reads its days, and the pulled splits', for the only steps in a stock's closes it takes for a split, on the night, in the ledgers and in the Run page's list of the steps it reads as none (see: A split is read only where a split table holds it and the closes step by it, and a step no table holds is listed and never read); no other rule reads it. From 27.3a the long history's reader reads its splits, and `long_split`'s, for the share count a past company's size rests on, and the quarters `reported_quarter` has stored since the pull for the count itself (see: A past company's size reads every split and every count filed since the pull, and its own filing's count where the provider's is missing or its fund bears out the other).

### ticker_join
Grain: one row per stock whose earlier sessions the provider keeps under another ticker.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock's code now |
| `earlier` | TEXT | the code the provider keeps its earlier sessions under |
| `joined` | TEXT | UTC instant the operator's word was recorded |
| `run_id` | TEXT | the run that recorded it |

Primary key: `ticker`.

**Written once by `ticker-join` on the operator's word, a second word changing nothing, and read wherever the provider's series is asked for** (see: A ticker change the provider keeps under two tickers is joined once on the operator's word, and every read of the provider's series reads the join).

### session_mark
Grain: one row per stock and session of its pulled history the operator gave their word on.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the session |
| `kind` | TEXT | starts here, bad print, checked and kept, or from migration 129 history ends |
| `says` | TEXT | the words a person reads beneath the chart |
| `ruled` | TEXT | UTC instant the operator's word was recorded |
| `run_id` | TEXT | the run that recorded it |

Primary key: `ticker`, `session_date`.

**Written once by `session-mark` on the operator's word, a second word changing nothing, and no pulled row moves** (see: From phase 23's restart the sweep's history and every rule's read of the pull read the marks, each stock from its start and past each bad print). A session a history starts on leaves the sessions before it out of the chart's and the name page's reads of the pull, the chart's averages and the page history reader; a bad print is read past by the chart check's moves and draws a small mark; a move checked and kept is a line and no flag. No rule reads it until phase 23's restart. From migration 129, which builds the table again with its rows copied across since SQLite can add to the kinds a table was created with only that way, a mark may be the session a company's history ends on, set by rule from its filings and on the operator's word only where no such filing is found (see: A stock's history ends by rule on its company's last regular session read from its Form 25 or the 8-K completing its merger). From 23.4 `long-prices --write` writes those ends by rule through SessionMarks' own writer inside its run's transaction, a session already marked changing nothing, and only where the provider's answer runs on past the session the filing gives (see: A departed company's end no filing settles reads its last session with volume and goes to the operator on one list). From the 23.4 correction the read surface writes the marks the operator confirms on the marking page, each an unexplained jump or an end no filing settles the page lists, a kind the table holds, its words the proposal's where the mark is the one proposed and naming both where the operator chose another, the run named `marking-page-` and its instant, a session already marked changing nothing (see: The marking page proposes a mark for each unexplained jump and unsettled end from its evidence, and writes none without the operator's confirm).

### mark_ruling
Grain: one row per stock and session of a history-ends mark the evidence leaves to the operator and they ruled on, from migration 167.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the mark's session |
| `ruling` | TEXT | `read through`, the mark misdated and the history read past it, or `kept`, another company having taken the code |
| `filer` | TEXT | what the filer's reports said when it was ruled |
| `price` | TEXT | what the price said when it was ruled |
| `ruled_at` | TEXT | UTC instant the ruling was recorded |

Primary key: `ticker`, `session_date`.

**Written once by the read surface's confirm on the marking page, and by migration 172 for the eight marks the operator ruled by their word on 2026-11-23, a second ruling changing nothing, and never updated or deleted, its triggers refusing both** (see: A history-ends mark ends only the member span it falls in, and a mark inside a span the stock trades on past is settled by its filer and its prices). A mark is listed for a ruling only where a stock trades on past it inside a member span, or one index holds spans on both sides of it, and its filer's reports and its prices do not agree or its filer is not on file; the confirm writes it only for a mark the page lists and a ruling of the two. The long history's reader reads a ruled mark as ruled in place of keeping it; nothing else reads it.

### data_check
Grain: one row per stock, session, class and kind the data check found in the stock's pulled sessions.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the session it stands on |
| `class` | TEXT | missing session, no volume, jump, action not carried, ticker change, when-issued start or bankruptcy emergence |
| `kind` | TEXT | what the class found, as thin, copied or liquid, a stored action, the operator's word, on volume, market or sector wide, spike back or unexplained, split or dividend, or to read against the filings |
| `era` | TEXT | the session's era as the History page draws it: 2005 to 2009, 2010 to 2014, 2015 to 2019 or 2020 on |
| `says` | TEXT | the words a person reads |
| `run_id` | TEXT | the run that wrote it |

Primary key: `ticker`, `session_date`, `class`, `kind`.

**What the data check found, read by the History page and by no rule** (see: The data check classifies every stock's pulled sessions by stated rules into a table of its own, and moves no price row). From 23.1 `data-check` writes a run's rows whole and removes the run before's in the same transaction, so the table holds one run; `--print` writes nothing. From 23.4 `data-check --long` writes its run the same way over the long history's prices from 2005, under the stage `data-check-long` on `run_log`, replacing the run over the pull. No pulled row, bar or mark moves.

### long_snapshot
Grain: one row per index and quarter end of a fund's complete schedule the trust filed from 2004-12-31 to 2018-09-30.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC` for IVV's schedule, `MID` for IJH's or `SML` for IJR's |
| `period` | TEXT | the quarter end the schedule is as of |
| `accession` | TEXT | the trust's filing that carries it |
| `form` | TEXT | the filing's form, N-Q, N-CSR or N-CSRS |
| `holdings` | INTEGER | the schedule's holdings of common stock |
| `value_usd` | TEXT | decimal in code, their value as filed |
| `run_id` | TEXT | the run that wrote it |

Primary key: `index_code`, `period`.

### long_holding
Grain: one row per index, quarter end and place in the schedule of a holding the trust filed.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | as in `long_snapshot` |
| `period` | TEXT | the quarter end |
| `holding` | INTEGER | the holding's place in the schedule, from 0 |
| `name` | TEXT | the company's name as filed |
| `industry` | TEXT | the industry heading it was filed under, null where none stood above it |
| `shares` | TEXT | decimal in code, the shares as filed, null where the row carries none |
| `value_usd` | TEXT | decimal in code, the value as filed, null where the row carries none |
| `ticker` | TEXT | the provider's code it was matched to, null where none was |
| `matched_by` | TEXT | the key: name, price, carried, filing or hand, null where none matched |
| `stood_between` | TEXT | the codes it stood between, as a JSON list, null where none matched |
| `checked` | TEXT | what its match was checked against: the hand check's verdict and the report it read, or a hand match's reading, null where it was not checked |
| `left_as` | TEXT | where no code matched, why its company left: bought out, failed, dropped or unknown |
| `left_read` | TEXT | where no code matched, the filing that says why, or what was read |
| `run_id` | TEXT | the run that wrote it |

Primary key: `index_code`, `period`, `holding`.

### long_span
Grain: one row per index, code and start of a span of membership in the long history.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | as in `long_snapshot` |
| `ticker` | TEXT | the provider's code |
| `joined` | TEXT | the first snapshot holding it, or the provider's start, a span with none taking the first of IVV's snapshots holding its company, or on the S&P 400 and 600 the night's own join from each index's first night |
| `left` | TEXT | the first later snapshot that does not hold it, or the provider's leave, or on the S&P 400 and 600 the index's first night or the night's own leave from it, null where it is a member still |
| `read_from` | TEXT | `fund` where the snapshots gave it, `provider` where the provider's S&P 500 dates did, `night` where the nights' own membership did |
| `run_id` | TEXT | the run that wrote it |

Primary key: `index_code`, `ticker`, `joined`.

**The long history's membership off the funds' older filings, read by the History page and by no night** (see: The funds' older schedules are read from the trust's N-Q and N-CSR filings at each quarter end from 2004-12-31 to 2018-09-30). From 24.37 one night reads `long_holding`: one whose standing rules name a recipe reading each stock's industry as it stood, for the funds' headings (see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings). From 23.3 `long-members --write` writes a run's snapshots, holdings and spans whole and removes the run before's in the same transaction with its row on `run_log`, and writes nothing where a quarter end falls under the stop or a fall by half is left out by no name (see: Each quarter end of the long history stands at the coverage it reached and stops under 90 in every 100 of its holdings or their value). A member runs from a snapshot holding it to the first later snapshot that does not, one away at a single snapshot read as held there and one away at two or more as two spans, a code two funds hold at one quarter end in the larger index; the S&P 500 reads IVV's snapshots before 2012 and the provider's dates from 2012 (see: The S&P 500 before 2012 is read from IVV's filed holdings and from 2012 from the provider's dates) (see: A provider's span with no start date takes the first of IVV's snapshots holding its company by code or by name). It reads `pulled_holding` and `membership` and moves no row of either. From 23.4 the long price pull's write reads the spans again from `long_holding`, `pulled_holding` and `membership` through LongMembers' own reader, and where its count moves the S&P 500's cutover has LongMembers' writer write them whole again inside its own transaction, the run before's removed with them (see: The S&P 500's provider dates from 2012 are held against IVV's holdings and read from IVV's last schedule where they stand more than 5 apart). From the 24.19 correction's second part the S&P 400's and 600's spans are the nights' own `membership` rows from each index's first night, a code's own provider rows that overlap or meet are one span, and `long-prices --spans` has LongMembers' writer write them whole again from the store alone with its row on `run_log`, stage `long-spans`; `long-prices --behind` reads `long_span`, `membership` and `bar` and writes nothing (see: The long history's spans of the S&P 400 and 600 are the nights' own from the first night that read each index). From 25.5 the verdict sums read `long_holding` with `company` and `pulled_company` outside the night, for each pick's sector as it stood (see: The same-sector comparison buys the same plan on the index's other stocks of the pick's sector that night).

### long_bar
Grain: one row per code and session of the long history's prices.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the provider's code, an older one carrying `_old` |
| `session_date` | TEXT | the session, from 2004-01-02 |
| `open` | TEXT | money, at the scale the provider adjusted to on the day it was asked |
| `high` | TEXT | money, at that scale |
| `low` | TEXT | money, at that scale |
| `close` | TEXT | money, the adjusted close |
| `raw_close` | TEXT | money, the close as traded |
| `volume` | INTEGER | shares traded |
| `run_id` | TEXT | the run that wrote it |

Primary key: `ticker`, `session_date`.

### long_market_bar
Grain: one row per series and session of the long history's market series.

| Column | Type | Notes |
|---|---|---|
| `series` | TEXT | the index, the VIX or a fund, as the pull names it |
| `session_date` | TEXT | the session, from 2004-01-02 |
| `open` | TEXT | money |
| `high` | TEXT | money |
| `low` | TEXT | money |
| `close` | TEXT | money, the adjusted close |
| `run_id` | TEXT | the run that wrote it |

Primary key: `series`, `session_date`.

### long_print
Grain: one row per code, report day and source of the long history's prints.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the provider's code |
| `event_date` | TEXT | the day the report lands |
| `timing` | TEXT | before the open, after the close or unstated, as the provider files it |
| `eps_actual` | TEXT | the figure as filed, null where none |
| `eps_estimate` | TEXT | the estimate as filed, null where none |
| `surprise_percent` | REAL | a statistic, the provider's surprise, null where none |
| `read_from` | TEXT | `provider` for the earnings calendar |
| `run_id` | TEXT | the run that wrote it |

Primary key: `ticker`, `event_date`, `read_from`.

### long_split
Grain: one row per code and ex-date of a split the provider records.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the provider's code |
| `ex_date` | TEXT | the split's day |
| `new_shares` | TEXT | as sent |
| `old_shares` | TEXT | as sent |
| `run_id` | TEXT | the run that wrote it |

Primary key: `ticker`, `ex_date`.

### long_dividend
Grain: one row per code and ex-date of a dividend the provider records.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the provider's code |
| `ex_date` | TEXT | the ex-dividend day |
| `amount` | TEXT | money, as restated for splits on the day it was asked |
| `raw_amount` | TEXT | money, as paid, null where the provider files none |
| `run_id` | TEXT | the run that wrote it |

Primary key: `ticker`, `ex_date`.

### long_filing
Grain: one row per code and filing of its company's filer.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the provider's code |
| `cik` | TEXT | the filer's number, its leading zeros taken off |
| `accession` | TEXT | the filing's accession |
| `form` | TEXT | its form as the filer's list states it |
| `items` | TEXT | an 8-K's items joined by commas, null where none |
| `reported` | TEXT | its report date, null where none |
| `filed` | TEXT | the day it was filed |
| `run_id` | TEXT | the run that wrote it |

Primary key: `ticker`, `accession`.

**The long history's prices, read by the long data check and by no night, card, hook or standing test** (see: The long history's prices are asked once a code from 2004-01-02 and kept apart from the bars, the pull's tables and every night). From 24.37 one night reads `long_filing`: one whose standing rules name a recipe reading the reports' words, for each report's stock (see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings). From 23.4 `long-prices --write` reads a capture folder the long price pull kept, asking nothing of anyone, and writes the six tables whole, the run before's rows removed in the same transaction, with its row on `run_log`, which the History page reads, and the ends it reads by rule as `session_mark` rows through SessionMarks' own writer where the provider's answer runs on past them (see: A stock's history ends by rule on its company's last regular session read from its Form 25 or the 8-K completing its merger); it writes nothing where a quarter end of the long history falls under the floor over its holdings' spans. A filing is kept only where its filer's names are the code's company's, and a code the provider prices by nothing is written nowhere and named on the run's row. It reads `long_snapshot`, `long_holding`, `long_span`, `membership`, `pulled_bar`, `pulled_company` and `bar` and moves no row of them. From 23.4 `data-check --long` reads `long_bar`, `long_split` and `long_dividend` in place of the pull. From 23.5 the same write, and `long-prices --report-days` alone, writes again whole the `long_print` rows whose `read_from` is `8-K item 2.02`: one for each 8-K of `long_filing` carrying item 2.02, on the day it was filed, its timing unstated and no figure, for a gate reading a date alone (see: A report day the provider's calendar does not hold is read off the filer's 8-K carrying item 2.02, for a gate reading a date alone). From 23.6 the long reader reads `long_bar` and `long_print`, the ledger's long build `long_market_bar` and `long_filing`, and the long ledger's measure `long_bar`, `long_market_bar` and `long_filing`, each by hand and none a night's (see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price). From the operator's answer of 2026-11-17 the long reader reads `long_split` as well, by hand, for the only steps in a code's closes the long ledger's share check and its dollar volume floor take for a split (see: A split is read only where a split table holds it and the closes step by it, and a step no table holds is listed and never read). From the operator's answers of 2026-11-23 at 16:50 the long price pull's spans read `long_bar` for each code the provider files under two names on the S&P 500 and `long_market_bar`'s S&P 500 sessions, by hand, for the evidence that parts the code's rows (see: A code's provider spans under two names part into two companies only on a different filer or the marks' price test, never on the names alone).

### long_held_none
Grain: one row per code and run of its member sessions the provider was asked for again and holds no price of, from migration 168.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the code whose member sessions they are |
| `first_session` | TEXT | the run's first session |
| `last_session` | TEXT | its last |
| `sessions` | INTEGER | the sessions in the run, the calendar holding them back to back |
| `asked_at` | TEXT | UTC instant the capture asked the provider again |
| `run_id` | TEXT | the run that marked it |

Primary key: `ticker`, `first_session`.

**Written once by the long price pull's `--held-none` after the write that read the answers asked again, a run already held changing nothing, and never updated or deleted, its triggers refusing both, but for migration 169's five rows and migration 171's four; the long price pull's write removes none of it** (see: A code's member sessions still without a price after the provider was asked again are marked held none and never asked again). `long-prices --capture --into <folder> --again <codes>` asks each code named again, whether or not the folder keeps its answer, each for its own member sessions or for those of the code named after it, and keeps the asks and their instant in the folder; it refuses, before asking anything, a code an ask is for that holds a row here. After `--write`, `--held-none <folder>` reads each such code's member sessions on every index through the newest session `bar` holds that still hold no price, as the long history's lists read them, and writes them here, so a session an answer asked in the day carries before the night stores it is never marked. Migration 169 removes the five rows the first marking wrote for 2026-11-23 past that session, HOS, LUMN, PRG, WEN and WWW, on the operator's answer of 2026-11-23 at 16:50, its removal trigger set aside for that one statement and put back as it stood. Migration 171 removes, the same way, the rows of LPI, PVAC, WTW_old and SIX that marking wrote, on the operator's answers of 2026-11-23 at about 10:40 pm: the first three read their later codes' prices by hand from then, and SIX's old company is asked of the provider once more under its delisted spelling (see: Three more codes read their later codes' prices by hand where the later close continues the earlier, each listed as made by hand). The long history's lists name these sessions as the provider holding no price for them, apart from those still without one; nothing else reads it.

### long_fill_bar
Grain: one row per code, session and run of the second sources' fill, a session a second source holds that the code's own prices lacked, from migration 177.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the code the session is kept for |
| `session_date` | TEXT | the session |
| `open` | TEXT | decimal in code, the source's open times the ratio, at the store's scale |
| `high` | TEXT | decimal in code, its high the same way |
| `low` | TEXT | decimal in code, its low the same way |
| `close` | TEXT | decimal in code, its close adjusted for later splits and dividends where it states one, times the ratio |
| `raw_close` | TEXT | decimal in code, the close as traded: the source's own times the ratio its closes hold to the store's traded closes, or the close with the store's adjustment on the first session after the hole taken off |
| `volume` | INTEGER | the source's volume times the proportion its volumes hold to the store's |
| `source` | TEXT | `yahoo`, `stooq` or `tiingo`, constrained in the table |
| `ratio` | TEXT | decimal in code, the one ratio of the store's closes over the source's on the sessions around the hole |
| `volume_proportion` | TEXT | decimal in code, the one proportion of the store's volumes over the source's |
| `kind` | TEXT | `hole` where the code held no price for the session, `correction` where a source corrects a stored one, constrained in the table |
| `run_id` | TEXT | the fill's run that kept it |

Primary key: `ticker`, `session_date`, `run_id`.

**Inserted by the second source fill alone, and never updated or deleted, its triggers refusing both** (see: A hole inside a code's own prices is filled from a second source's traded prices where they hold one ratio to the store's on each side, never interpolated). The long history's reader reads a row of a hole only where the code holds no price for its session, and from the check's settling a row of a correction in place of the stored price, the newest run standing where a session is kept twice; no bar table and no provider table moves. No night reads it.

### long_fill_hole
Grain: one row per run of the second sources' fill, code and hole asked, from migration 177.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the fill's run |
| `ticker` | TEXT | the code |
| `first_session` | TEXT | the hole's first session |
| `last_session` | TEXT | its last |
| `sessions` | INTEGER | the sessions in it, back to back on the calendar |
| `source` | TEXT | the source that filled it, `yahoo`, `stooq` or `tiingo`, null where none did |
| `why` | TEXT | what the judge said of the source that filled it, or each source's reason none did |

Primary key: `run_id`, `ticker`, `first_session`.

**Inserted by the second source fill alone, and never updated or deleted, its triggers refusing both.** A later run of the fill reads its rows that no source filled and asks those holes no more.

### source_ask
Grain: one row per request the second sources' fill made, from migration 177.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the fill's run |
| `asked_at` | TEXT | UTC instant to the millisecond it was made |
| `source` | TEXT | `yahoo`, `stooq` or `tiingo`, constrained in the table |
| `kind` | TEXT | `prices`, or `meta` for Tiingo's meta, constrained in the table |
| `ticker` | TEXT | the code asked for |
| `symbol` | TEXT | the symbol the source was asked under |
| `from_session` | TEXT | the first day asked, null on a meta |
| `to_session` | TEXT | the last day asked, null on a meta |
| `sessions` | INTEGER | the sessions it sent |
| `outcome` | TEXT | what it said, a refusal's words with any key and address taken out |

Primary key: `run_id`, `asked_at`, `source`, `kind`, `ticker`.

**Inserted by the second source fill alone as each request is made, and never updated or deleted, its triggers refusing both.** The fill counts Tiingo's rows against its 50 requests an hour, 1,000 a day and 500 codes a month before each request to it. No key is ever written here.

### order_change
Grain: one row per run of the order changes, list and place, one line of a night's order changes, from migration 178 at 24.47 (see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message).

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `session_date` | TEXT | the night |
| `list` | TEXT | `new`, `filled`, `sold`, `ended`, `could-fill` or `differs`, or from migration 216 `rose-over`, a trade that rose past its take-profit during the day, constrained in the table (see: Every list a night's order changes name is one the store takes, and a night whose order changes fail says so on Home and the Run page) |
| `place` | INTEGER | its place in its list, from 0; -1 on the one row a night with no change writes |
| `index_code` | TEXT | the index, empty on that row |
| `who` | TEXT | who placed the order, its setup and index, or the AI stock picker and its index |
| `ticker` | TEXT | the stock |
| `words` | TEXT | the line as the section and the message draw it, its prices read from the paper account's rows |
| `checked` | INTEGER | 1 where the 4:30 pm check ran on the session, 0 otherwise |
| `written_at` | TEXT | UTC instant it was written |
| `row` | TEXT | from migration 193 at the 24.53 correction of 2026-12-01, the line's figures as its table draws them, as JSON: its rule, its order in a broker's words with its price and small line, its shares, cost, money at risk or what it sells by and last day, or for a fill its price, shares, stop and take-profit or its own exit's words; null on a row written before and on the row a night with no change writes |

Primary key: `run_id`, `list`, `place`. Indexed on `session_date`, `written_at`.

**Inserted by the order changes alone, and never updated or deleted, its triggers refusing both.** The read surface reads the newest run of the night Paper trading draws; no rule reads it (see: The order changes are drawn a tab an account with each order in a broker's words, and copied as a list for a broker).

### plan_state
Grain: one row per run, account settings, index and place, one plan's or trade's state on a night as the one function answers it, from migration 209 at 24.59 (see: Every plan's state is stored by the night, and every page reads it from that record alone).

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run: the night's order changes, the run after the picks writing them again, or a run writing a night's states alone |
| `session_date` | TEXT | the night |
| `account_size` | TEXT | the account size the states were sized on, the invariant digits with no trailing zero |
| `risk_percent` | TEXT | the per cent of the account a trade risks, the same |
| `position_cap` | TEXT | the share of the account one stock may take, the same |
| `index_code` | TEXT | the index |
| `place` | INTEGER | its place in the one function's answer, from 0 |
| `who` | TEXT | the account: a rule's or a book's by its setup and index, or one of the AI stock picker's |
| `ticker` | TEXT | the stock |
| `listed` | TEXT | the night that placed it |
| `kind` | TEXT | `waiting`, `bought`, `not-bought`, `sold`, `expired` or `cancelled`, constrained in the table |
| `family` | TEXT | the live rule's family, null for a picker account's |
| `price` | TEXT | a waiting order's buy price, a ranged order's top; null where it buys at the next open |
| `ranged` | INTEGER | 1 where it buys in a range |
| `last_day` | TEXT | a waiting order's last session |
| `on_day` | TEXT | the day it was bought, sold or ended unbought |
| `bought_on` | TEXT | the session it was bought |
| `paid` | TEXT | the price paid |
| `shares` | INTEGER | the shares its account bought, or would buy where it waits |
| `sold_at` | TEXT | the sale price |
| `reason` | TEXT | why it sold, or why nothing was bought, in the words every page draws |
| `raw_reason` | TEXT | that reason as the account's walk names it |
| `untaken` | TEXT | why the account bought none of a trade its plan filled |
| `bought_again` | INTEGER | 1 where it was bought while the account held the stock |
| `revision` | TEXT | the revision of its rule that placed it, "Revision 7" |
| `replaced` | INTEGER | 1 where a later revision replaced that one |
| `close_stop` | TEXT | how far its stop sat under its buy where the gate would have refused it |
| `stop` | TEXT | its stop: a plan's from its fill, a trailing trade's as its nights raised it |
| `take_profit` | TEXT | the price it first takes profit at |
| `money` | TEXT | its shares and money in its account's words |
| `words` | TEXT | its state in the words every page draws |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `run_id`, `account_size`, `risk_percent`, `position_cap`, `index_code`, `place`. Indexed on `session_date`, `index_code`, `run_id`.

**Inserted by the order changes alone, and never updated or deleted, its triggers refusing both.** The night writes it under the operator's account settings, and under the example account's the read-only copy draws where the two differ. The read surface's one read of every order's state reads the newest run of the newest night at or before its day under the settings it is asked for: the day's own night as stored, or while that night has not finished writing the newest night's with each order still waiting read as not recorded yet; a night before the record began, or settings no night stored, is worked by the one function as before. No rule reads it. From 24.65 the AI stock picker reads the newest run at or before its night under the operator's account settings for the stocks a version striking out its account's stocks holds or has an order waiting for, waiting and bought alone (see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through).

### fill_check
Grain: one row per run of the 4:30 pm check and waiting order it read, from migration 178 at 24.47 (see: The fill check asks EODHD's live quotes after the close on its own run, one request a page of symbols).

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `session_date` | TEXT | the trading day it read |
| `index_code` | TEXT | the index |
| `who` | TEXT | who placed the order |
| `ticker` | TEXT | the stock |
| `listed` | TEXT | the night that placed the order |
| `price` | TEXT | decimal in code, the order's buy price |
| `low` | TEXT | decimal in code, the day's low the live quote stated, null where it stated none |
| `quoted_at` | TEXT | UTC instant the quote was as of, null where it stated none |

Primary key: `run_id`, `index_code`, `who`, `ticker`, `listed`.

**Inserted by the fill check alone, and never updated or deleted, its triggers refusing both.** The order changes read the newest run of the session, an order counted as read filled where its low stands at or under its price; no rule reads it, and no fill is written from it. From migration 189 the 4:30 pm check writes the live rules' orders here as before, and every check of the session writes every order and trade it read to `reach_check`.

### reach_check
Grain: one row per run of the session's checks, index, what it watched, who placed it, stock and night, from migration 189 (see: The fill check reads every waiting order and open trade three times a trading day on its own run, a page of symbols a request under the day's cap).

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `session_date` | TEXT | the trading day it read |
| `slot` | TEXT | the check, `10:00`, `15:00` or `16:30` in New York, constrained in the table |
| `index_code` | TEXT | the index |
| `kind` | TEXT | what it watched: `buy` for an order's buy price, `take-profit` or `stop` for an open trade's, constrained in the table |
| `who` | TEXT | who placed it, its setup and index, or the AI stock picker or the trained partner and its index |
| `ticker` | TEXT | the stock |
| `listed` | TEXT | the night that picked it |
| `held_since` | TEXT | the session a trade was bought on, null for an order |
| `price` | TEXT | decimal in code, the buy price, the take-profit or the stop |
| `floor_price` | TEXT | decimal in code, a ranged buy's floor on its first session, under which its open buys nothing; null otherwise |
| `open` | TEXT | decimal in code, the day's open the live quote stated, null where it stated none |
| `low` | TEXT | decimal in code, the day's low so far, null where no quote was read |
| `high` | TEXT | decimal in code, the day's high so far, null where it stated none |
| `last` | TEXT | decimal in code, the last delayed price, null where it stated none |
| `quoted_at` | TEXT | UTC instant the quote was as of, null where none was read |
| `state` | TEXT | `reached` where the low came down to a buy price or the high up to a take-profit, `below` where the last price stands under a stop, `not-yet`, or `no-quote` where none was read, constrained in the table |
| `asked` | INTEGER | 1 where the run asked the live quote for the stock, 0 where the day's cap left it unasked |
| `checked_at` | TEXT | UTC instant the run wrote it |

Primary key: `run_id`, `index_code`, `kind`, `who`, `ticker`, `listed`. Indexed on `session_date`, `index_code`.

**Inserted by the fill check alone, and never updated or deleted, its triggers refusing both.** Reached today and Home's line read the day's rows, the first check to read a buy price or a take-profit reached and the newest to read a stop below; the night's order changes name a take-profit read reached that the night's bars did not sell; the check counts the day's asks off its own rows; no rule reads it, and no fill or sale is written from it.

**Every check's rows are kept for good.** From the 24.53 correction of 2026-11-30 Reached today opens any earlier day as its checks saw it, so no clean-up, rework, remedy or migration deletes, rewrites, replaces or drops a row of `reach_check`, its table or the triggers refusing both, and a page reads a day's rows as they were written (see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day).

### fill_odds
Grain: one row per run of the fill odds test, rule, band of distances and trading days left, on one index, from migration 178 at 24.47 (see: A waiting order's fill odds are how often the ledger's past orders of its rule this far away with as long left filled before their last day).

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `index_code` | TEXT | the index |
| `family` | TEXT | the rule's family |
| `band` | INTEGER | the band of how far the close stood above the order's level, in half typical daily moves from 0 |
| `days_left` | INTEGER | the trading days the order had left |
| `orders` | INTEGER | the nights the past orders waited in the cell |
| `filled` | INTEGER | those of them that filled before their last day |

Primary key: `run_id`, `index_code`, `family`, `band`, `days_left`.

**Inserted by the fill odds test alone, and never updated or deleted, its triggers refusing both.** The read surface reads the newest run of an index for the waiting cards; no rule reads it.

### trail_stop
Grain: one row per run of the order changes, index, live rule's family, stock and the night that listed its trade, for each trailing trade open on the night, its running revision's and each earlier revision's still open alike, each listed on its own night (see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it), a trade under a plan trailing only where its plan's own sale does and a row the nights before 17 Dec 2026 stored for one that does not standing unread (see: A trade under a plan trails its stop only where the plan's own sale does, and a stored raised stop is read for no other), from migration 180 at the 24.47 correction of 2026-11-28 (see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop).

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the order changes' run |
| `session_date` | TEXT | the night |
| `index_code` | TEXT | the index |
| `family` | TEXT | the live rule's family whose account holds the trade, under its running revision or an earlier one |
| `ticker` | TEXT | the stock |
| `listed_on` | TEXT | the night that listed the trade |
| `first_stop` | TEXT | decimal, the stop its plan placed |
| `stop` | TEXT | decimal, the stop as the night raised it under the closes since its listing night, never lowered |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `run_id`, `index_code`, `family`, `ticker`, `listed_on`. Indexed on `index_code`, `family`, `ticker`, `listed_on`, `session_date`.

**Inserted by the order changes alone with the word, and never updated or deleted, its triggers refusing both.** The order changes read the stops the nights before stored to say a sale's trailing stop, and the read surface reads them for Paper trading's closed trades; no rule reads it.

### picks_proof
Grain: one row per night and each time its picks proof was kept, from migration 190 at the 24.53 correction of 2026-11-30 (see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner).

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the night the proof read |
| `worked_at` | TEXT | UTC instant the read surface worked it, or the step kept it where it left no result |
| `outcome` | TEXT | `passed`, `failed` or `not run`, constrained in the table |
| `mismatches` | INTEGER | the count of its mismatches over the three indices |
| `stocks` | INTEGER | the stocks it named, each counted once |
| `lines` | TEXT | JSON array, each stock it found and each count that disagreed: its index, its stock, none for a count, and its words |
| `kept_at` | TEXT | UTC instant the step wrote it |

Primary key: `session_date`, `worked_at`.

**Inserted by the picks proof's step alone, and never updated or deleted, its triggers refusing both: every night's proof is kept for good.** A night holds one row; the step run again over the same result writes nothing. The Run page reads each night's newest row for its list and its own row of the proof, the bar's light counts that row while the newest has not passed, and a page the newest names draws one line saying so; no rule reads it (see: A status light in the bar stands for the machine's warnings, and no reading page draws one).

### site_sweep
Grain: one row per night and each time its site sweep was kept, from migration 195 at 24.56 (see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules). Two sweeps of different reach may name one night, each a row of its own by the instant it started.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the night the sweep read |
| `worked_at` | TEXT | UTC instant the read surface started the sweep, or the step kept it where it left no result |
| `outcome` | TEXT | `clean`, `found` or `not run`, constrained in the table |
| `screens` | INTEGER | the pages it drew |
| `assertions` | INTEGER | the assertions it made over them |
| `found` | INTEGER | the count of its findings, Run's and each Home's drawing time left out |
| `findings` | TEXT | JSON array, each finding: its page, its index, its filter, its kind and its words; the kind `drawn` is Run's or a Home's drawing time after the night, kept as information (see: The sweep holds Run and the three Homes to 3 seconds by the page opened, and fails a page drawn before the last job ended), and for the earlier nights' Homes, Plans and Runs one line a kind of page and an index, how many nights and the slowest one's drawing time (see: An earlier night's Home, Plans and Run are held to 3 seconds by the page opened as Run and the Homes are), and from the 24.63 correction of 2026-12-15 also, on the page `the pages you open`, whether the operator's surface was drawing its pages again as the sweep began and when that ended (see: The sweep times no page until every redraw of the operator's surface has ended, and states when that redraw ended), and a main screen drawn past 3 seconds after the night and within them drawn again, with both times; the kind `later` a page whose first drawing after the night took past 10 seconds, kept as information (see: A main screen is held to 3 seconds as drawn again with nothing else running, and a page first drawn past 10 seconds is kept for later); the kind `not checked` how many counts and links of a sweep of the main pages led to a page it does not draw, kept as information; and from 26.1 the kind `bar` a page whose bar lacks its index menu, its search or its light, or whose light or menu says otherwise than the Run page's list or the page itself (see: The index menu and the search stand in the bar on every page, a stock's page showing its own index), and the kind `warning` a warning of the machine's drawn on a page other than the Run page (see: A status light in the bar stands for the machine's warnings, and no reading page draws one); and from 26.2 the kind `name` a page drawing a strategy or a page by an old name, or a page the menu opens under no heading carrying its entry's words (see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds); and from 26.3 the kind `date` a page drawing a date as the store holds it or a time that is not New York's, and the kind `price` a page drawing a price with no dollar sign or a figure with its unit written out, or from the 26.21 correction a figure with no dollar sign that it draws elsewhere with one (see: Every date and price on a page reads in one form, put there as the page is sent); and from 26.4 the kind `chance` a page drawing a chance of luck as a decimal or by the tester's own name for it (see: Every chance is drawn as about 1 in N beside the odds it needs); and from 26.5 the kind `heading` a table's column heading or a page's heading past its limit (see: The sweep holds every page to readable wording, each check with a stated limit); and from 26.6 the kind `word` a page drawing a word the build uses of its own parts (see: The build's own words are put into the reader's words from one list as a page is sent); and from 26.7 the kind `status` a page drawing more than one status line or a part of one outside it, or a list of the strategies leaving one out or drawing one empty with no word on why (see: A loop page stands under one status line, and a list of strategies says why one holds nothing); and from 26.8 the kind `repeat` a table drawing more rows reading alike than its limit (see: A repeated explanation is said once and a grouped row opens to every row it holds), and the kind `colour` a chart's mark no colour of a palette fills (see: Every mark of a chart is filled by a rule its palette reaches, and the sweep fails a mark the browser fills black); and from 26.9 the kind `said` a page saying one sentence more often than its limit (see: A fact many cards state alike stays on each card as a label without its full stop) |
| `kept_at` | TEXT | UTC instant the step wrote it |
| `reach` | TEXT | `main pages` or `every page`, constrained in the table, what the sweep reached, from migration 210; a row stored before it reads `every page` (see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own) |

Primary key: `session_date`, `worked_at`.

**Inserted by the site sweep's step alone, and never updated or deleted, its triggers refusing both: every night's sweep is kept for good.** A night holds one row a sweep; the step run again over the same result writes nothing. The Run page reads the newest 20 rows of each reach for its lists and its two rows of the sweeps, the bar's light counts each of those rows while its findings stand, and a page a standing finding names as holding a wrong figure draws one line saying so; no rule reads it (see: A status light in the bar stands for the machine's warnings, and no reading page draws one).

### unreliable_mark
Grain: one row per run of the check's settling, stock, first session, reading and kind, from migration 179.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the settling's run |
| `ticker` | TEXT | the stock |
| `first_session` | TEXT | the first session the mark covers |
| `last_session` | TEXT | its last, the first again for one stock-session |
| `reading` | TEXT | the reading named, `close` for a wild close, `stretch` for a stretch excluded as a block |
| `kind` | TEXT | `unreliable`, `excluded` or `lifted`, constrained in the table |
| `why` | TEXT | what settled it so |
| `marked_at` | TEXT | UTC instant to the millisecond it was written |

Primary key: `run_id`, `ticker`, `first_session`, `reading`, `kind`.

**Inserted by the second source fill alone, and never updated or deleted, its triggers refusing both** (see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table). A mark stands until a later row of the same stock, sessions and reading lifts it. Every reader of `session_reading`, the partner desk, the recipe desk, the reviewer desk and the widths test, skips each stock-session a standing mark covers on any reading.

### price_check
Grain: one row per run, purpose, index, stock, session and source of a close held to a second source, from migration 179.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `purpose` | TEXT | `settle`, `wild`, `stretch`, `sample` or `proof`, constrained in the table |
| `index_code` | TEXT | the index, `all` where it is a code's across the three |
| `ticker` | TEXT | the stock |
| `session_date` | TEXT | the session |
| `stored_close` | TEXT | decimal in code, the store's close, the provider's as traded on a proof |
| `source` | TEXT | `yahoo`, `stooq` or `tiingo`, constrained in the table |
| `source_close` | TEXT | decimal in code, the source's close as it sent it, null where it sent none |
| `scaled_close` | TEXT | decimal in code, the source's adjusted close at the store's scale, null where none was worked |
| `agrees` | INTEGER | 1 where the two stand within 1%, 0 where apart, null where nothing was held |

Primary key: `run_id`, `purpose`, `index_code`, `ticker`, `session_date`, `source`.

**Inserted by the second source fill alone, and never updated or deleted, its triggers refusing both.** No rule reads it.

### check_settled
Grain: one row per run of the check's settling and each difference, wild close or stretch it settled, from migration 179.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `index_code` | TEXT | the index, `all` for a wild close or a stretch |
| `kind` | TEXT | what the check held the table's row to, `night`, `rebuilt` or `setup`, or `wild`, `stretch` or `proof` |
| `family` | TEXT | the setup's family, empty where none |
| `ticker` | TEXT | the stock |
| `session_date` | TEXT | the session, a stretch's first |
| `reading` | TEXT | the reading |
| `table_value` | REAL | the table's figure, null where none |
| `other_value` | REAL | the other side's figure, null where none |
| `grouped` | TEXT | `a` accepted under 1%, `b` a built fix covers it, `c` off its own prices, or not from its prices, `d` a wild close, `e` a stretch |
| `outcome` | TEXT | how it was settled |
| `source` | TEXT | the source that settled it, null where none did |

Primary key: `run_id`, `index_code`, `kind`, `family`, `ticker`, `session_date`, `reading`.

**Inserted by the second source fill alone, and never updated or deleted, its triggers refusing both.** Its recheck reads the stock-sessions the newest settling corrected from it; no rule reads it.

### long_fact
Grain: one row per filer, concept and period of the long history's facts, as first filed.

| Column | Type | Notes |
|---|---|---|
| `cik` | TEXT | the filer's CIK padded to ten digits |
| `concept` | TEXT | the archive's concept, one of the standing facts' |
| `period_start` | TEXT | the first day of the period, and for a share count or a balance sheet line the day it stands for |
| `period_end` | TEXT | the last day of the period, before 2015-01-01, and for a share count or a balance sheet line the day it stands for |
| `dollars` | TEXT | decimal in code, the figure as the first filing stating the period states it, and for a share count the shares |
| `filed` | TEXT | the day that filing was made |
| `form` | TEXT | its form, as the archive names it |
| `accession` | TEXT | its accession number, a predecessor's own where its figure was copied under its company's new filer |
| `run_id` | TEXT | the run that wrote it |

Primary key: `cik`, `concept`, `period_start`, `period_end`.

**The long history's facts, read by no night, card, hook or family** (see: The long history's facts are the SEC's figures before the standing table's first, kept as first filed apart from it). From 23.5 `long-facts --write` reads a capture folder the long fact pull kept, asking nothing of anyone, and writes the table whole, the run before's rows removed in the same transaction, with its row on `run_log`. It reads `long_filing`, `company` and `pulled_company` for the filers to read and `filed_fact` for the figures a predecessor and its company's new filer state in common, and moves no row of either (see: A company that re-filed under a new SEC number carries its predecessor's facts up to the day its new filer's first report starts). `long-facts --measure` reads it with `long_span`, `long_filing`, `long_print`, `pulled_surprise`, `long_bar`, `long_market_bar`, `long_holding`, `filed_fact`, `membership`, `company`, `pulled_company` and `bar`, and writes nothing.

### filing_text
Grain: one row per quarterly or annual report filed from 2018-01-01 of a stock an index held, whose words and those of the same quarter's report a year before are kept, from 24.38.

| Column | Type | Notes |
|---|---|---|
| `cik` | TEXT | the filer's number, as `long_filing` carries it |
| `accession` | TEXT | the report's accession |
| `form` | TEXT | `10-Q` or `10-K` |
| `reported` | TEXT | the day its period ended |
| `filed` | TEXT | the day it was filed |
| `against` | TEXT | the accession of the report it is read against, the same filer's of the same form whose period ended within 20 days of a year before |
| `moved` | REAL | one minus the cosine similarity of the two reports' word counts, 0 where the words stand exactly as often and 1 where they share none |
| `run_id` | TEXT | the run that wrote it |

Primary key: `cik`, `accession`.

**Written whole by the filing text pull off its capture folder, the run before's rows removed in the same transaction, asking nothing of anyone** (see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before). `filing-text --capture` reads `long_filing` and `long_span` for the reports to ask the SEC for. A recipe reads it on test as `filing_text_change`, a member's figure on a session its newest report's filed before that session, and the History page counts it; from 24.37 a night whose standing rules name a recipe reading it reads it with `long_filing` for each report's stock, and no other rule or night reads it (see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings).

### long_setup
Grain: one row per index, family, stock and session of 2005 to 2018 a family's loose gates passed the stock on over the long history.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | as `setup` carries it |
| `ticker` | TEXT | as `setup` carries it |
| `session_date` | TEXT | the session of 2005 to 2018 the setup was read on |
| `rule` | TEXT | as `setup` carries it |
| `live_pass` | INTEGER | as `setup` carries it |
| `picked` | INTEGER | as `setup` carries it |
| `entry` | TEXT | decimal in code, as `setup` carries it |
| `stop` | TEXT | decimal in code, as `setup` carries it |
| `target` | TEXT | decimal in code, as `setup` carries it |
| `trail` | TEXT | decimal in code, as `setup` carries it |
| `cap` | INTEGER | as `setup` carries it |
| `risk_moves` | REAL | as `setup` carries it |
| `close_over_twenty` | REAL | the first of the catalogue's readings, each as `setup` carries it, read over the long history as it stood on the session |
| `close_over_fifty` | REAL | as `setup` carries it |
| `close_over_long` | REAL | as `setup` carries it |
| `fifty_over_long` | REAL | as `setup` carries it |
| `move_share` | REAL | as `setup` carries it |
| `rsi` | REAL | as `setup` carries it |
| `rsi_up` | REAL | as `setup` carries it |
| `volume_ratio` | REAL | as `setup` carries it |
| `return_quarter` | REAL | as `setup` carries it |
| `return_half_year` | REAL | as `setup` carries it |
| `return_twelve_less_one` | REAL | as `setup` carries it |
| `strength` | REAL | as `setup` carries it |
| `strength_twelve_less_one` | REAL | as `setup` carries it |
| `high_ratio` | REAL | as `setup` carries it |
| `since_high` | REAL | as `setup` carries it |
| `depth` | REAL | as `setup` carries it |
| `dry_up` | REAL | as `setup` carries it |
| `gap_down` | REAL | as `setup` carries it |
| `rsi_low` | REAL | as `setup` carries it |
| `tightness` | REAL | as `setup` carries it |
| `liquidity` | REAL | as `setup` carries it |
| `earnings_sessions` | REAL | as `setup` carries it |
| `surprise_sessions` | REAL | as `setup` carries it |
| `surprise_percent` | REAL | as `setup` carries it |
| `reward_to_risk` | REAL | as `setup` carries it |
| `freshness` | REAL | as `setup` carries it |
| `band_strength` | REAL | as `setup` carries it |
| `volume_multiple` | REAL | as `setup` carries it |
| `range_ratio` | REAL | as `setup` carries it |
| `reaction_moves` | REAL | as `setup` carries it |
| `breadth` | REAL | as `setup` carries it |
| `highs_less_lows` | REAL | as `setup` carries it |
| `index_over_long` | REAL | as `setup` carries it |
| `vix` | REAL | as `setup` carries it |
| `vix_change` | REAL | as `setup` carries it |
| `mid_over_large` | REAL | as `setup` carries it |
| `small_over_large` | REAL | as `setup` carries it |
| `credit_over_fifty` | REAL | as `setup` carries it |
| `profit` | REAL | as `setup` carries it |
| `coverage` | REAL | as `setup` carries it |
| `result` | REAL | the result as ruled: none where the stock's prices stop with the path open |
| `benchmark` | REAL | the benchmark as ruled, a member whose prices stop with its path open left out |
| `cost` | REAL | as `setup` carries it |
| `edge` | REAL | as `setup` carries it |
| `edge_after_cost` | REAL | as `setup` carries it |
| `sessions` | INTEGER | as `setup` carries it |
| `end` | TEXT | as `setup` carries it |
| `ended_on` | TEXT | as `setup` carries it |
| `settled` | INTEGER | as `setup` carries it |
| `source` | TEXT | `history`, the long build being a history build |
| `pin` | TEXT | as `setup` carries it |
| `revenue_growth` | REAL | as `setup` carries it |
| `growth_change` | REAL | as `setup` carries it |
| `gross_margin_change` | REAL | as `setup` carries it |
| `operating_margin_change` | REAL | as `setup` carries it |
| `cash_over_income` | REAL | as `setup` carries it |
| `value_place` | REAL | as `setup` carries it |
| `fill` | TEXT | decimal in code, as `setup` carries it |
| `past` | TEXT | as `setup` carries it |
| `return_week` | REAL | as `setup` carries it |
| `return_month` | REAL | as `setup` carries it |
| `largest_return` | REAL | as `setup` carries it |
| `volatility_month` | REAL | as `setup` carries it |
| `residual_volatility` | REAL | as `setup` carries it |
| `beta` | REAL | as `setup` carries it |
| `skewness` | REAL | as `setup` carries it |
| `close_place` | REAL | as `setup` carries it |
| `up_volume_share` | REAL | as `setup` carries it |
| `price_volume_correlation` | REAL | as `setup` carries it |
| `illiquidity` | REAL | as `setup` carries it |
| `overnight_less_intraday` | REAL | as `setup` carries it |
| `sector_month` | REAL | as `setup` carries it |
| `sector_quarter` | REAL | as `setup` carries it |
| `low_ratio` | REAL | as `setup` carries it |
| `streak` | REAL | as `setup` carries it |
| `volume_slope` | REAL | as `setup` carries it |
| `alpha_one` | REAL | as `setup` carries it |
| `alpha_two` | REAL | as `setup` carries it |
| `alpha_three` | REAL | as `setup` carries it |
| `alpha_four` | REAL | as `setup` carries it |
| `alpha_six` | REAL | as `setup` carries it |
| `insider_net_buy` | REAL | as `setup` carries it |
| `insider_buyers` | REAL | as `setup` carries it |
| `insider_officer_buy` | REAL | as `setup` carries it |
| `insider_unplanned_sale` | REAL | as `setup` carries it |
| `release_results` | REAL | as `setup` carries it |
| `release_outlook` | REAL | as `setup` carries it |
| `release_tone` | REAL | as `setup` carries it |
| `release_demand` | REAL | as `setup` carries it |
| `rsi_two` | REAL | as `setup` carries it |
| `drop_fall` | REAL | as `setup` carries it |
| `drop_largest` | REAL | as `setup` carries it |
| `drop_volume` | REAL | as `setup` carries it |
| `drop_against_sector` | REAL | as `setup` carries it |
| `large_breadth` | REAL | as `setup` carries it |
| `fund_over_long` | REAL | as `setup` carries it |
| `vix_over_median` | REAL | as `setup` carries it |
| `fundamentals_score` | REAL | as `setup` carries it |
| `gross_profitability` | REAL | as `setup` carries it |
| `return_on_assets` | REAL | as `setup` carries it |
| `return_on_assets_change` | REAL | as `setup` carries it |
| `leverage_fall` | REAL | as `setup` carries it |
| `current_ratio_change` | REAL | as `setup` carries it |
| `share_fall` | REAL | as `setup` carries it |
| `turnover_change` | REAL | as `setup` carries it |
| `gross_margin_year_change` | REAL | as `setup` carries it |
| `relative_strength_high` | REAL | as `setup` carries it |
| `insider_cluster_buyers` | REAL | as `setup` carries it |
| `rating_actions_net` | REAL | as `setup` carries it |
| `estimate_revision_month` | REAL | as `setup` carries it |
| `short_interest_share` | REAL | as `setup` carries it |
| `business_state_filed` | REAL | as `setup` carries it |
| `last_result` | REAL | the result with each stock whose prices stop held at its last price, the trade ending there |
| `last_benchmark` | REAL | the benchmark with each member whose prices stop ended at its last price, none left out for stopping |
| `last_edge` | REAL | the edge at the last price |
| `last_edge_after_cost` | REAL | as `edge_after_cost`, at the last price |
| `last_sessions` | INTEGER | the sessions held at the last price |
| `last_end` | TEXT | how the trade ended at the last price |
| `last_ended_on` | TEXT | the session it ended on at the last price |
| `last_settled` | INTEGER | 1 where the trade and its benchmark both ended at the last price |
| `run_id` | TEXT | the run that wrote it |
| `company_value` | REAL | the base-10 logarithm of the company's value on the session as the valuation reading works it, a statistic and never money, added last by the migration as `setup`'s was |
| `stretch_days` | REAL | from migration 146, as `setup` carries it, after every column before it |
| `stretch_share` | REAL | as `setup` carries it |
| `gain_twenty` | REAL | as `setup` carries it |
| `largest_gain` | REAL | as `setup` carries it |
| `night_volume_ratio` | REAL | as `setup` carries it |
| `gap_days` | REAL | as `setup` carries it |
| `highest_since_years` | REAL | as `setup` carries it |
| `older_days` | REAL | as `setup` carries it |
| `one_off_share` | REAL | as `setup` carries it, null in the long years, which hold no results release |
| `other_pass` | INTEGER | from migration 170, as `setup` carries it |

Primary key: `index_code`, `family`, `ticker`, `session_date`.

**The long ledger, read by no card, hook or night** (see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price). From 23.6 `ledger-build --long` writes it a chunk of sessions at a time under the night's wait and the drain's lock, each setup read by the standing ledger's own build over the long reader's history and written under both readings in one row; a session it holds a setup of is frozen, and a build writes only the sessions it holds none of; from 23.10's second part `ledger-build --long --again` writes once more every session whose rows were not written under the catalogue's version now, clearing each one's rows and writing them again in the chunk's own transaction, so the table has no updater and that build is its one deleter (see: The long ledger is written once more at the second restart, each session replaced whole and resumed by its pin). It reads `long_market_bar`, `long_filing`, `long_fact` and through the long reader `long_span`, `long_bar`, `bar`, `session_mark`, `long_print`, `pulled_earnings`, `calendar`, `pulled_surprise`, `membership`, `company` and `pulled_company`, and moves no row of `setup`. `ledger-check --long` and `long-ledger --measure` read it and write nothing but the check's row on `run_log`.

### long_reading
Grain: one row per index, family, year and reading of the long ledger's and the standing ledger's setups.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | as `setup` carries it |
| `year` | INTEGER | the year of the setups' sessions, 2005 to 2018 off `long_setup` and from 2019 off `setup` |
| `reading` | TEXT | `as ruled` or `last price` |
| `setups` | INTEGER | the setups of the year |
| `settled` | INTEGER | those whose trade and benchmark both ended |
| `targets` | INTEGER | those settled that reached their target |
| `edge_mean` | REAL | the mean edge over the settled, null where none |
| `edge_after_cost_mean` | REAL | the mean edge after the round trip the published table charges, null where none |
| `crossing` | INTEGER | the settled setups whose hold crosses an unexplained jump of the stock's or of a member's of the index, whose benchmark holds it |
| `edge_after_cost_without` | REAL | the mean edge after costs over the settled setups crossing none, null where none |
| `read_through` | TEXT | the session the long history was read through |
| `run_id` | TEXT | the run that wrote it |
| `outlying` | INTEGER | from migration 139, the settled setups whose edge lies past 20 risks either way, counted as no result, none of them in `settled` or any figure above |

Primary key: `index_code`, `family`, `year`, `reading`.

**Each family's years under the two readings, which the History page draws** (see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price). From 23.6 `ledger-build --long` writes an index's rows whole at its end, the build before's removed in the same transaction: the long years off `long_setup` under both readings, and the standing years off `setup` as ruled and with each of its rows `departed_setup` holds read at the last price. It reads `data_check` for each stock's unexplained jumps and `long_span` for the members of the index on each jump's day. Read by the History page and the long ledger's measure, and by no card, hook or night. From the 23.6 correction a settled setup whose edge lies past 20 risks either way is counted as no result: counted in `outlying`, read in no other column, and listed in `long_outlier` (see: A long setup whose edge lies past 20 risks either way is counted as no result and listed beside the unexplained jumps).

### long_outlier
Grain: one row per index, family, stock and session of a settled setup the long years count as no result.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | as `setup` carries it |
| `ticker` | TEXT | the stock |
| `session_date` | TEXT | the setup's session |
| `edge` | REAL | its edge as ruled, past 20 risks either way |
| `run_id` | TEXT | the long build that wrote it |

Primary key: `index_code`, `family`, `ticker`, `session_date`.

**Written whole for an index by `ledger-build --long` with its years, in the same transaction, the build before's rows removed** (see: A long setup whose edge lies past 20 risks either way is counted as no result and listed beside the unexplained jumps). From migration 139: each settled setup of the long ledger as ruled, and of the standing ledger from 2019, whose edge lies past 20 risks either way. The marking page lists every row beside the unexplained jumps; no card, hook, rule or night reads it.

### departed_setup
Grain: one row per index, family, stock and session of a standing setup left open with no result whose stock's prices stop after it was bought.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | as `setup` carries it |
| `ticker` | TEXT | as `setup` carries it |
| `session_date` | TEXT | the setup's session |
| `source` | TEXT | the `setup` row's source |
| `bought_at` | TEXT | decimal in code, the price it was bought at, its fill where `setup` holds one and its entry otherwise |
| `last_session` | TEXT | the stock's last session in the long reader's series |
| `last_close` | TEXT | decimal in code, its close there |
| `last_result` | REAL | the result at that close in the family's form, a swing trade's in its risk and a book's in its buy |
| `benchmark` | REAL | the benchmark as the `setup` row holds it, null where none |
| `last_edge` | REAL | the result less the benchmark, null where either is |
| `run_id` | TEXT | the run that wrote it |

Primary key: `index_code`, `family`, `ticker`, `session_date`.

**The standing years' setups at their last price, apart from `setup` so no row of it moves** (see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price). From 23.6 `ledger-build --long` writes an index's rows whole at its end, the build before's removed in the same transaction, off the `setup` rows of the index with no result and not settled whose stock's series in the long reader stops after the setup's session. Read by the long build's years and the long ledger's measure, and by no card, hook or night.

### long_search
Grain: one row per run, index and family a search over the long history read.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run, naming the verb, the index, the family and its start |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | `breakout`, `drift` or, from the 23.8 correction, `dip` |
| `through` | TEXT | the newest session the run read |
| `first_test_year` | INTEGER | the family's first test year on the index |
| `words` | TEXT | the setting the search run on all finished data would run, in words; null where none met the floors |
| `current_words` | TEXT | the rule's provisional setting, in words |
| `units` | INTEGER | the trades the setting chosen or carried entered over the test years |
| `blocks` | INTEGER | the blocks of 63 sessions the gate read |
| `adjusted` | REAL | the adjusted p-value; null where the blocks are under the floor |
| `gate` | INTEGER | 1 where the adjusted p-value is at or under the bar |
| `stable` | INTEGER | 1 where the stability screen held |
| `counted` | INTEGER | the complete test years the screen counted |
| `better` | INTEGER | of those, the years the setting's total stood above the rule's |
| `trimmed` | REAL | the setting's total less the rule's with the five largest results left out of each side; null where neither side holds one |
| `counts` | INTEGER | 1 where the trades reach the count the family is judged on |
| `stable_folds` | INTEGER | the test years whose setting stood within a grid step of the proposal |
| `searches` | INTEGER | the test years the search ran at, the rest carrying its setting |
| `passed` | INTEGER | 1 where all four parts held and the proposal names a setting |
| `years` | TEXT | JSON: each test year, whether the search ran at it, the setting chosen or carried, whether it is complete, and each side's trades and total edge after costs |
| `fund_units` | INTEGER | from migration 137, the trades of each test year's chosen setting the fund line reads, ended and with the fund held over their sessions |
| `fund_edge` | REAL | from migration 137, their mean result less the index's own fund held over each trade's sessions in its risk; null where none is read |
| `current_fund_edge` | REAL | from migration 137, the same over the rule's provisional setting's trades in the test years |
| `rule_left_out` | INTEGER | from migration 211, how many of the rule's trades in the test years its walk left out because the paper accounts would refuse them; null on a search stored before, which counts such trades |
| `change_left_out` | INTEGER | from migration 211, the same of the setting chosen or carried; null where `rule_left_out` is |

Primary key: `run_id`, `index_code`, `family`.

**Written once a family by the long search as it finishes, and never updated** (see: A search over the long history re-runs every third test year with its setting carried between). A run stopped before the night's window writes the families it finished and goes on from the next when run again. Every figure is a statistic and stored as the double it is. The Loop page reads each family's newest; no rule, night or card reads it, and nothing is registered on it (see: History reaches a list only through a test on years a proposal never saw and the operator's approval).

### plan_point
Grain: one row per run, index and price family the test of the buy and sell points read.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run, naming the verb, the index and its start |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | `pullback`, `breakout`, `drift` or `dip` |
| `through` | TEXT | the newest session the run read |
| `setups` | INTEGER | the family's flagged setups the run walked |
| `combination` | TEXT | the recommended entry, window, stop and sale, in words; null where no combination rests on enough fills |
| `picks` | INTEGER | the picks it was offered over the years no setting was chosen on |
| `fills` | INTEGER | those it filled |
| `fill_rate` | REAL | fills over picks |
| `hit_rate` | REAL | the fills reaching their sale |
| `break_even` | REAL | the mean rate a fill had to reach its sale at to break even, where its sale names one price |
| `result_per_pick` | REAL | the mean result after costs a pick offered, in the risk the rule's plan set |
| `edge_per_pick` | REAL | the mean edge a pick offered |
| `edge_per_fill` | REAL | the mean edge a fill |
| `days_held` | REAL | the mean sessions a fill was held |
| `worst_drawdown` | REAL | the worst fall of the fills' results summed in the order they ended |
| `traded_fills` | INTEGER | the traded plan's fills, the next open at the rule's stop and sale, over the same years |
| `traded_edge_per_pick` | REAL | the traded plan's mean edge a pick offered |
| `later_fills` | INTEGER | the recommended combination's fills from 2019, years its combination was not chosen on, though from 2026-11-10 its stop's width and its entry's distance are kept where they do better there |
| `later_edge_per_pick` | REAL | its mean edge a pick offered from 2019 |
| `traded_later_edge_per_pick` | REAL | the traded plan's mean edge a pick offered from 2019 |
| `fund_edge_per_pick` | REAL | from migration 137, the recommendation's mean result a pick offered less the index's own fund held over each fill's sessions in the rule's risk |
| `traded_fund_edge_per_pick` | REAL | from migration 137, the traded plan's over the same years |
| `later_fund_edge_per_pick` | REAL | from migration 137, the recommendation's from 2019 |
| `traded_later_fund_edge_per_pick` | REAL | from migration 137, the traded plan's from 2019 |
| `traded_later_picks` | INTEGER | from migration 140, the picks the traded plan was offered from 2019; null in a run written before it |
| `live_later_move` | REAL | from migration 144, the mean move of the live rule's plan's fills from 2019 whose sale placed no price above them, from each fill to its sale, as a fraction of the fill, before costs: every fill of a plan selling on its time limit alone, and from the second 23.10 correction of 2026-11-13 those of the staged sales or the first band above with no level above the fill; null where the family's live rule on the index states no plan, no such fill from 2019 has ended, or the run was written before it |
| `live_later_up` | REAL | from migration 144, the share of those fills whose sale stood above their fill; null where `live_later_move` is |
| `live_later_fills` | INTEGER | from migration 144, how many fills those two figures are over; null where `live_later_move` is |

Primary key: `run_id`, `index_code`, `family`.

**Written once by the test of the buy and sell points with its run, and never updated** (see: Every price family's traded plan's buy and sell points are tested over the long history and one combination is recommended a family an index). Every combination's figures by year, era and market regime stand in its report under the data root's loop folder; the store keeps the recommendation the Loop page draws. A recommendation is the best of every combination over 2005 to 2018, so its edge there reads high for having been chosen there, and its edge from 2019 stands beside it; from 2026-11-10 its stop's width and its entry's distance are kept where they do better from 2019, so that edge reads high too, and each plan's record from its registration is its test. From the 23.8 correction every edge is over the benchmark of its combination, the rule's own plan entered on every member at its own next open and walked under the combination's stop and sale, and each fund column is the second line beside it (see: Every result over the long history is judged against the benchmark as ruled, with its index's own fund held over the same sessions as a second line). Every figure is a statistic and stored as the double it is. No rule or plan reads it, and nothing is registered on it; from the 22.16 correction of 2026-11-10 the night's decision cards read each price family's newest recommendation on the index to price a pick's card at it, which changes no pick, plan or rule (see: A watched pick on Home draws the plan the long test recommends for its kind of pick, priced on its own levels and not traded). From the 22.6 correction of 2026-11-09 the pages drawing a setup's record over the long history read the traded plan's mean edge and picks from 2019 off each family's newest row on the index, and draw no record from a row holding no count (see: A book's record box reads its months at the exit it trades in points a month from the year after its exit was chosen).

From the 23.10 correction of 2026-11-13 a run writes beside each family's recommendation the plan its live rule on the index states, walked over the family's setups from 2019: the mean move of its fills whose sale placed no price above them, from the fill to the sale as a fraction of the fill, before costs, and the share of them that sold above their fill, over how many fills, none where the live rule states no plan. For a plan selling on its time limit alone that is every fill; from the second 23.10 correction of 2026-11-13, for the staged sales and the first band above it is the fills their levels placed no price above, held to the stop or the time limit. A run given one family writes that family's row alone, the others' newest rows standing. The pages draw the two figures on a pick's card whose plan names no price above its buy, as that rule's record over every pick like it and never as the stock's own (see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at) (see: A plan whose levels place no price above its buy says so in one line and draws the record of picks like it beneath).

### dividend_wait
Grain: one row per stock and ex-date whose dividend the provider's answer did not carry.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `ex_date` | TEXT | the dividend's ex-date |
| `amount` | TEXT | decimal in code, the amount a share as it was paid |
| `asked_on` | TEXT | the session it was last asked for |
| `retries` | INTEGER | the nights after the first that have asked |
| `run_id` | TEXT | the run that last asked |

Primary key: `ticker`, `ex_date`.

**A dividend the answer did not carry, asked for again on the five nights after and weekly, and removed when an answer carries it or the stock leaves the index** (see: A dividend the provider's answer does not yet carry is asked for again on the five nights after and weekly, and the stock's pages and the run page say so while it waits). Its stock's state stays ok, so no rule stops; the stock's pages and the run page read it, and from 27.3k the order news reader, which adds it to the latest close where it reads whether the stock has held its price since bad news (see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own).

### entry_reading
Grain: one row per member and session holding a bar on it.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the night |
| `close` | TEXT | decimal in code, the night's close |
| `typical_day` | REAL | the night's 14-session average true range |
| `stretch_percent` | REAL | the close over its 20-session average, in per cent |
| `stretch_days` | REAL | the same distance in typical days |
| `stretch_share` | REAL | the share of the stock's stored days holding the average that stood this far above it or more, in per cent |
| `gain_twenty` | REAL | the gain over 20 sessions, in per cent |
| `rsi` | REAL | the night's 14-session RSI |
| `largest_gain` | INTEGER | 1 where the night's one-day gain is the largest of 250 sessions, null where fewer are held |
| `volume_ratio` | REAL | the night's volume over its 50-session mean |
| `gap_high` | TEXT | decimal in code, the prior session's high where the night's low stands above it |
| `gap_low` | TEXT | decimal in code, the night's low where it does |
| `highest_since` | TEXT | the most recent earlier session closing at or above the night's close, over the stored and pulled history |
| `history_start` | TEXT | the first session the stored and pulled history holds |
| `older_low` | TEXT | decimal in code, the nearest band above the close from the pulled history |
| `older_high` | TEXT | decimal in code, its top |
| `older_on` | TEXT | the session the pulled prices turned at |
| `older_days` | REAL | its distance above the close in typical days |
| `run_id` | TEXT | the run that wrote it |
| `release_on` | TEXT | from 22.42 the day the SEC accepted the member's newest results release on or before the night, null where none is stored |
| `one_off_sentence` | TEXT | the sentence of that release naming the largest one-off item the fixed phrases find, null where none |
| `one_off_amount` | TEXT | decimal in code, that item's amount a share |
| `one_off_tied` | INTEGER | 1 where the sentence ties it to earnings per share, 0 where it does not |
| `one_off_direction` | INTEGER | 1 where the sentence says it raised earnings, -1 where it lowered them, null where it does not say |
| `beat` | TEXT | decimal in code, the actual less the estimate the calendar stores for the report within 7 days of the release, null where it holds neither |
| `wait_low` | TEXT | from 22.43 decimal in code, the bottom of the provisional wait plan's zone, null where it draws none |
| `wait_high` | TEXT | decimal in code, the zone's top |
| `wait_stop` | TEXT | decimal in code, the ladder's stop for the band under the zone, null where it places none |
| `wait_exit` | TEXT | decimal in code, the first resistance at twice the risk from the zone's middle, null where none stands in the year |
| `wait_reward` | REAL | that exit's reward to risk from the zone's middle |
| `zone_days` | REAL | the zone's top under the close, in typical days |
| `wait_why` | TEXT | why the ladder draws no plan, null where it draws one |

Primary key: `ticker`, `session_date`.

**Read by the pages alone** (see: The entry check reads a member's bars every night into a table of its own, and no rule reads it). A night run again replaces its own rows, and no rule, plan, list or gate reads the table until the test through the loop earns one and the operator approves it. A bar that arrives in the off-peak run has its row written then by the late bar readings.

### split_name
Grain: one row per name a page splits at its capitals, from 22.42.

| Column | Type | Notes |
|---|---|---|
| `name` | TEXT | the name as filed |
| `spaced` | TEXT | as a page draws it |
| `ticker` | TEXT | the first member it was read of |
| `source` | TEXT | `filing`, a segment in a stored filing, or `insider`, an insider's title |
| `first_night` | TEXT | the night it was first read |
| `baseline` | INTEGER | 1 where the reader's first read kept it as standing already, which no run page lists |
| `read_at` | TEXT | UTC instant of the read, from which the next read takes the filings fetched since |
| `run_id` | TEXT | the run that wrote it |

Primary key: `name`. Index `split_name_by_night` on (`first_night`). Insert by the split name reader in the night and never updated (see: A name split for the first time is listed on the run page the night it first appears).

### late_bar_ask
Grain: one row per member, session and stage asked for a bar the night's day file did not carry.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the night's session |
| `stage` | TEXT | `fetch` or `off-peak` |
| `asked_at` | TEXT | UTC instant of the ask, null for a member past the limit, asked nothing |
| `outcome` | TEXT | `arrived`, `still missing`, `refused`, `failed` or `past the limit` |
| `detail` | TEXT | why, in words |
| `qualified` | TEXT | JSON, the rules a bar that arrived in the off-peak run would have passed, null where they were not read or the bar did not arrive there |
| `run_id` | TEXT | the run that asked |

Primary key: `ticker`, `session_date`, `stage`.

**Each ask stated, at most 20 a night across the two stages** (see: A member missing from the night's day file is asked for with its own request at the end of the fetch and once more in the off-peak run, at most 20 asks a night). A row is written for a member past the limit too, so a member the night left unasked reads on the run page as that. A bar it wrote carries the source `late` on `bar`. The `qualified` names no pick and no trade, and nothing a rule reads reads this table (see: A late bar's readings are worked over a scratch store by the night's own components, and no pick or ledger row moves).

### kept_bar
Grain: one row per ticker and session the fetcher dropped as it fell out of the year it keeps.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | date |
| `open`, `high`, `low`, `close` | TEXT | decimal in code, the bar's adjusted set as it stood when dropped |
| `volume` | INTEGER | |
| `source` | TEXT | which endpoint delivered the bar |
| `observed_at` | TEXT | UTC instant the bar was stored |
| `raw_close` | TEXT | decimal in code, the provider's unadjusted close, null where the bar carried none |
| `kept_on` | TEXT | the night whose drop kept it |

Primary key: `ticker`, `session_date`.

**The fetcher writes it in the transaction that drops the bars, and nothing updates or deletes it.** A session already kept is left as it was. No night reads it: it is a setup's path, replayed from the anchor the setup stores (see: The bars the fetcher drops are kept in a table of their own that no night reads, and a setup is stored as its anchor). From 19.3 the read surface reads a heavyweight holding's close a look-back before the night from it where the store's year holds one session fewer, only where no refetch has written the stock's year again since the session was kept (see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read). From 21.21 the family replay, which is no night's, reads a member's dropped sessions from it, to read a long high over the year the night read (see: A family rule registered again keeps its record from its first registration where a replay of its stored nights reproduces every trade, and restarts at the change otherwise).

### market_bar
Grain: one row per series per session a night stored.

| Column | Type | Notes |
|---|---|---|
| `series` | TEXT | `GSPC`, the index itself, `VIX`, one of the eleven sector funds, `XLB` to `XLY`, or from 15.1 one of the index and credit funds, `SPY`, `IJH`, `IJR` and `HYG`, or from 21.13 one the market strip alone reads, `QQQ`, `DIA`, `DXY`, the dollar index, and `WTI`, crude |
| `session_date` | TEXT | date |
| `open`, `high`, `low`, `close` | TEXT | decimal in code, as the provider sent them on the night that wrote the row, and WTI crude's as Yahoo's chart sent them |
| `run_id` | TEXT | the run id of the night that wrote the row |

Primary key: `series`, `session_date`.

**The index's, the VIX's and the sector funds' daily series as the night fetches them, read by the family evaluator and the heavyweight book** (see: The night asks for the market series' daily closes once a series, and keeps them apart from the members' bars). The fetch step asks the provider once a series over the 400 days before the night's session, the index and the VIX under its index exchange and each fund as a listing, and inserts each session no night has stored. A session held keeps its first row, but a fund's: the provider adjusts a fund's closes for each dividend it pays, so the fetcher writes a fund's held session again from an answer stating it at another close, the one update this table takes, and a fund's return over a year is read over closes on one basis. The table is kept whole, seventeen rows a session from 15.1, when the index and credit funds joined, each a fund whose held session is written again the same way. A series the provider refuses or sends nothing for stores nothing that night and stops nothing. The family evaluator reads the index's and the VIX's closes on the store's own sessions to the night for the registered rules whose market switch reads them, and the heavyweight book reads the index's closes for each stock's beta and each fund's for its sector's return; from 19.3 the read surface reads each sector fund's closes for a heavyweights card's sectors and tiles when the page is read (see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read), and from 19.5 for the Universe page's sector tiles (see: Every page names a member's sector by the GICS sector its company fetch files); the market strip, the paper accounts' pages and the verdict sums read its closes too, and from 27.3a the long history's reader, which puts them on the long pull's scale at the newest session both hold. It is apart from `bar` because no series is a member's, and apart from `pulled_market_bar` because a night reads it.

### live_quote
Grain: one row per name and ask the quote job answered with a price.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the name the page asked for |
| `asked_at` | TEXT | the UTC instant of the page's ask the job answered, the one its quote request carries |
| `answered_at` | TEXT | the UTC instant the job stored the answer |
| `quoted_at` | TEXT | the quote's own time as the provider states it, in UTC |
| `price` | TEXT | decimal in code, the delayed price as the provider sent it |
| `previous_close` | TEXT | decimal in code, as the provider sent it, null where it sent none |
| `change` | TEXT | decimal in code, the change on the previous close as the provider sent it, null where it sent none |
| `change_pct` | REAL | that change in per cent as the provider sent it, null where it sent none |
| `night` | TEXT | date of the stored night whose bands the distances were read from, null where the name holds none |
| `distances` | TEXT | JSON: each band of that night with its low and high edges, its role and its distance from the price in typical days' moves, 0 where the price sits inside the band and null where no typical move is stored |

Primary key: `ticker`, `asked_at`.

**The delayed quote a name's page asked for in the regular session, written by the quote job alone** (see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap). The job inserts one row for each ask it answers with a price and never updates or deletes one; an ask outside the session, at the day's cap or answered with no price stores nothing and says why on its run log row. The cap is read as the rows asked inside the session. A name's page draws the newest row stored inside the session it is open in, and the Run page counts a session's rows against the cap; no night, rule or list reads the table.

### analyst_view
Grain: one row per stock and ask the analyst job answered from Yahoo.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock the page asked for |
| `asked_at` | TEXT | the UTC instant of the page's ask the job answered, the one its analyst request carries |
| `answered_at` | TEXT | the UTC instant the job stored the answer |
| `currency` | TEXT | the currency Yahoo prices the stock in, null where it sent none |
| `target_low` | TEXT | decimal in code, the lowest target as Yahoo sent it, null where it sent none |
| `target_mean` | TEXT | decimal in code, the mean target as Yahoo sent it, null where it sent none |
| `target_median` | TEXT | decimal in code, the median target as Yahoo sent it, null where it sent none |
| `target_high` | TEXT | decimal in code, the highest target as Yahoo sent it, null where it sent none |
| `analysts` | INTEGER | how many analysts set the targets, null where Yahoo sent none |
| `recommendation` | TEXT | Yahoo's word for their view, `strong_buy` to `sell`, null where it sent none |
| `months` | TEXT | JSON: each month Yahoo files under its own label, `0m` the month asked and `-1m` the one before, with its strong buy, buy, hold, sell and strong sell counts |
| `actions` | TEXT | JSON: every firm's rating action Yahoo files, newest first: its UTC instant, the firm, Yahoo's word for the action, the grade before and after, the target before and after as text in the store's form of money and Yahoo's word for the target's move, each null where Yahoo stated none |

Primary key: `ticker`, `asked_at`.

**What Yahoo sent about a stock's analysts when its chart page asked, written by the analyst job alone** from 20.13 (see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it). The job inserts one row for each ask it answers and never updates or deletes one; an ask at the New York day's cap, one Yahoo answers with no analysts and one that fails store nothing and say why on the run log row, the cap read as the job's runs of the day that asked. The chart page draws the newest row and asks again on a New York day holding none; no night, rule or list reads the table.

### analyst_rating
Grain: one row per stock and press the ratings job answered from TipRanks.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock the press asked for |
| `asked_at` | TEXT | the UTC instant of the press the job answered, the one its analyst request carries |
| `answered_at` | TEXT | the UTC instant the job stored the answer |
| `as_of` | TEXT | the date TipRanks states its answer as of, null where it stated none |
| `total` | INTEGER | how many ratings TipRanks counts for the stock, null where it stated none |
| `counts` | TEXT | JSON: each span TipRanks names, `last30Days`, `last90Days` and `last12Months`, with how many analysts rated the stock over it and their buys, holds and sells |
| `ratings` | TEXT | JSON: each analyst's newest rating, newest first: the analyst, the firm, the rating, TipRanks' word for the action, the day, the target as text in the store's form of money and its currency, the analyst's stars out of five, the share of their ratings that made money, their average return over the market in per cent, their rank and how many ratings their record counts, and the title of the article it was reported in, each null where TipRanks stated none |

Primary key: `ticker`, `asked_at`.

**What TipRanks sent about a stock's ratings on the chart page's press, written by the ratings job alone** from 20.13 (see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer). The job inserts one row for each press it answers and never updates or deletes one; a press inside the 15 days after TipRanks last answered for the stock, one at the month's limit, one TipRanks answers with no ratings and one that fails store nothing and say why on the run log row. Every run's row carries in its detail the month's calls as the job last read them off TipRanks' own count, used, the limit, when the count starts again and when it was read, which the chart page draws as the calls used and left and the read surface refuses a press by. The chart page draws the newest row; no night, rule or list reads the table.

### treasury_yield
Grain: one row per session the Treasury published a 10-year par yield for.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the session, as the Treasury's table dates it |
| `ten_year` | REAL | the 10-year par yield in per cent, a statistic, as the Treasury published it |
| `run_id` | TEXT | the run of the night that kept it |
| `three_month` | REAL | from 21.13 the 3-month par yield in per cent from the same answer, a statistic, null on a session kept before it and where the Treasury left the cell empty |

Primary key: `session_date`.

**The Treasury's own 10-year par yield, kept a session a row by the Treasury reader alone** (see: The Treasury's 10-year par yield is read once a night after the close and kept a session a row). The night's step asks for the session's calendar year once and inserts each session to the night's that the table does not hold, a session held keeping its first row; nothing updates or deletes a row. A session whose 10-year cell the Treasury left empty is not stored, and an empty answer stores nothing. The name page reads the newest row on or before its night and the year's rows for a payer's dividend; no rule, list or gate reads the table, and it is apart from `market_bar` because the Treasury is not the provider and a yield is no close.

### treasury_bill
Grain: one row per session from 2005 the Treasury published a 3-month par yield for, from 25.1.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the session, as the Treasury's table dates it |
| `three_month` | REAL | the 3-month par yield in per cent, a statistic, as the Treasury published it |
| `run_id` | TEXT | the sums run that kept it |

Primary key: `session_date`.

**The Treasury's 3-month bill a session, kept by the verdict sums alone and read by no night** (see: Treasury bills are the three-month par yield the Treasury publishes, read a year a request into a table of their own). A sums run asks the Treasury for each calendar year from 2005 to the year of the newest session `bar` holds, one request a year, but a year the table holds a session of before the year of its newest row, and inserts each session of those years to that newest session whose 3-month cell is not empty and which the table does not hold, a session held keeping its first row; triggers refuse an update and a delete. A week, Monday to Sunday, takes as its bill the 3-month yield of its newest session to its last one walked that holds a row, over 100 and over 52, and none where no session of the week holds one. It is apart from `treasury_yield`, whose rows the night writes from 21.13 and updates none of, so the years before hold no 3-month figure there and filling them would give its rows a second writer.

### verdict_account
Grain: one row per sums run, index, family and half of a rule's record walked as one account: `long` for the long test's years to 2018, `recent` for its years from 2019 and `live` for the rule's account as Accounts walks it, from 25.1; and from 25.8 one per AI stock picker account on the index, its half `live`; and from 25.9 one per change the monthly run passed on the index and one for today's rule beside it, each its half `recent` over the per-rule test's test years.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the sums run that worked it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the rule's family, or from 25.8 the picker account and from 25.9 the change or today's rule beside it, keyed as in `verdict_trade` |
| `half` | TEXT | `long`, `recent` or `live` |
| `state` | TEXT | `walked`; `rebuilding`, a long half whose index's long ledger has not been rebuilt and followed by a long test since the long history's reader was corrected; or `not walked`, with why |
| `why` | TEXT | why the half was not walked, null where it was |
| `first_session` | TEXT | the first session walked, null where none was |
| `last_session` | TEXT | the last session walked |
| `picks` | INTEGER | the picks the half lists, every one the account was offered |
| `counted` | INTEGER | the picks its record box's figure is over, and for a book the months |
| `record_edge` | REAL | the record box's figure for the half, a pick's result less its benchmark per $1 risked over the picks counted, and for a book its points a month over its months as its record box reads them, a statistic, null where none is counted; kept on a long half not walked whose walk keeps no session a trade sold on; for a picker account from 25.8 its closed picks' mean result less every other member's under the same plan, each measured on its own |
| `taken` | INTEGER | the picks the account bought |
| `no_cash` | INTEGER | the picks it skipped because the free cash was under the cost |
| `skipped` | INTEGER | the picks it skipped for another reason, a stock it held already among them |
| `no_trade` | INTEGER | the picks that made no trade to buy, as their walk has them |
| `weeks` | INTEGER | the weeks of results the account holds |
| `start_value` | TEXT | the money it started with, a price |
| `end_value` | TEXT | its value at the last session's close, a price |
| `sharpe` | REAL | its mean weekly result above the week's bill over their standard deviation, times the square root of 52, a statistic; null under two weeks, where a week holds no bill or where the results never differ, and on the live line until its weeks reach section 17's "The live line's wait" |
| `fall` | REAL | its worst fall from a high, read on each session's close, as a fraction of the high, a statistic, null where the value never fell below a high and on the live line until its weeks reach the same row |
| `fall_high` | TEXT | the session of that high |
| `fall_low` | TEXT | the session of the low after it |
| `fall_back` | TEXT | the first session the value stood at the high again, null where it has not |
| `fall_weeks` | INTEGER | the weeks from the low back to the high, or from the low to the last session where it is not back yet |
| `fund` | TEXT | the index's fund held over the same sessions, `SPY`, `IJH` or `IJR` |
| `fund_end_value` | TEXT | the fund's value at the last session's close, bought with the same money at its close before the first session, or at the first session's where none is held before it, a price |
| `fund_sharpe` | REAL | the fund's Sharpe ratio over the same weeks, a statistic |
| `fund_fall` | REAL | the fund's worst fall from a high, a statistic |
| `fund_fall_high` | TEXT | the session of the fund's high |
| `fund_fall_low` | TEXT | the session of its low |
| `fund_fall_back` | TEXT | the first session it stood at the high again |
| `fund_fall_weeks` | INTEGER | the weeks from its low back to the high, or to the last session |
| `worked_at` | TEXT | the instant the run stored it |
| `beta` | REAL | from 25.4 the mean beta of the half's closed picks holding a reading on their nights, a statistic; null for the live line, a half with no pick holding one, and a row written before |
| `beta_picks` | INTEGER | from 25.4 the closed picks holding a beta reading; null for the live line and a row written before |
| `no_beta` | INTEGER | from 25.4 the closed picks holding none, left out of both beta lines; null as `beta_picks` |
| `after_beta` | REAL | from 25.4 the mean result after beta over the picks holding a reading and their fund's move, per $1 risked or a book's per $1 bought, a statistic; null as `beta` |
| `after_beta_picks` | INTEGER | from 25.4 the picks that mean is over; null as `beta_picks` |
| `sector_picks` | INTEGER | from 25.5 the closed picks held against their sector's other members that night; null for the live line, a line with `sector_why`, and a row written before |
| `sector_lone` | INTEGER | from 25.5 the closed picks whose sector held no other member with a result that night, left out of the line; null as `sector_picks` |
| `no_sector` | INTEGER | from 25.5 the closed picks with no sector read on their night, left out of the line; null as `sector_picks` |
| `sector_edge` | REAL | from 25.5 the mean result less the sector's mean over `sector_picks`, per $1 risked or a book's per $1 bought, a statistic; null where none is held or as `sector_picks` |
| `every_edge` | REAL | from 25.5 the mean result less every member's mean under the same walk over the same picks, a book's less its benchmark, a statistic; null as `sector_edge` |
| `sector_why` | TEXT | from 25.5 why the line holds no same-sector figure, the sector heavyweights' already being held against their own sector's largest stocks; null otherwise |
| `picking_picks` | INTEGER | from 25.6 the closed picks read against the index's middle member over the days they were held; null for the live line and a row written before |
| `picking_beat` | INTEGER | from 25.6 those that rose more than it, a pick level with it not; null as `picking_picks` |
| `picking_share` | REAL | from 25.6 `picking_beat` over `picking_picks`, a statistic; null where none is read or as `picking_picks` |
| `first_bought` | TEXT | from migration 229 the session the first of the half's counted trades was bought on, by which every page heads the half's years; null where it counts none, on a line built another way than a half's walk, the AI stock picker's accounts and a change's among them, and on a row written before |
| `held_trades` | INTEGER | from migration 229 the counted trades the four figures below are over, a book's its holdings; null as `first_bought` but nought where the half counts none |
| `median_sessions` | INTEGER | from migration 229 the median of the sessions each was held, from its buy to its sale and never under one; null where none is counted |
| `ended_within` | INTEGER | from migration 229 the sessions by which three in four had ended; null as `median_sessions` |
| `worst_close` | REAL | from migration 229 the median of the lowest close each was held through before the session it sold on, against its buy: a share of the way to its stop, a book's a per cent of its buy, nothing for one that never closed under its buy, a statistic; null as `median_sessions` |
| `reached_target` | REAL | from migration 229 the share of them that sold at their take-profit, whole or in part, a statistic; null where none of them named one and as `median_sessions` |

Primary key: `run_id`, `index_code`, `family`, `half`.

**Each rule's half as a sums run walked it, inserted by the verdict sums alone with its row on the run log, and never updated or deleted** (see: Each live rule's history is walked as one account at one per cent a trade and a tenth in one stock) (see: Sharpe is read off an account's weekly results above the week's Treasury bill) (see: A half of the long history reads being rebuilt until a sums run follows its index's long ledger rebuild). Every row of a run is written in one transaction with the run's row on `run_log`, so a run that stops part way leaves the last whole run standing, and a page reads the newest run whose row on the run log has ended; triggers refuse an update and a delete.

### verdict_trade
Grain: one row per sums run, index, family, half and pick the half lists, from 25.1, and from 25.8 one per pick of each of the AI stock picker's accounts, its half `live`.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the sums run that listed it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the rule's family, or from 25.8 the AI stock picker's account: `picker` for its running version's, `picker paper` and its number for a paper version's, `picker partner` for the trained partner's, `picker earlier` and its prompt for an earlier prompt version's, its prompt from 25.11 and its number before, and `picker fixed 5` on the lines of its account written before it was stopped; or from 25.9 a change the monthly run passed, `change` with its family, its run and its proposal, and today's rule beside it, the same with `today` after it |
| `half` | TEXT | `long` or `recent`, and from 25.8 `live` for a picker account's picks; a change and today's rule beside it `recent`, over the per-rule test's test years |
| `ordinal` | INTEGER | its place in the half's list, from 0, as its walk lists the picks |
| `ticker` | TEXT | the stock |
| `listed` | TEXT | the night that listed it |
| `bought` | TEXT | the session it was bought, null where it made no trade |
| `sold` | TEXT | the session it was sold, null where it is open or made no trade |
| `result` | REAL | its result per $1 risked after costs, and a book's holding's per $1 bought, a statistic, as its walk gives it |
| `benchmark` | REAL | its benchmark per $1 risked, the index's other stocks bought the same way on the same days, and a book's holding's its book's own benchmark per $1 bought, a statistic |
| `edge` | REAL | its result less its benchmark, a statistic; null where it holds no result, and where it lies past 20 risks either way, which no average counts and its account holds |
| `buy` | TEXT | the price the account bought it at, a price |
| `stop` | TEXT | the stop its risk is counted to, a price; null for a book's holding, which the account sizes as an equal share of its book |
| `sale` | TEXT | the price the account sold it at, its buy moved by its result in that risk, or a book's holding's by its result, a price; null where it is still held |
| `share_count` | INTEGER | the shares the account bought, 0 where it bought none |
| `taken` | TEXT | `taken`, `no cash`, `skipped` or `no trade` |
| `why` | TEXT | why it was skipped or made no trade, null where it was taken |
| `beta` | REAL | from 25.4 its beta, the ledger reading `session_reading` holds for its stock on the night that listed it under the catalogue's version now, or on a `build` row under a version before it whose history beta reads the same (see: A pick's beta is read off a history row of the readings version before, its beta within a thousandth of today's), and from 24.64 where the night holds neither the same slope worked from its stored prices to it (see: A pick whose night holds no usable beta reading has it worked by the ledger's own function from the stored prices), a statistic; null where it is not closed, its year is short or holds a gap, or the row was written before |
| `after_beta` | REAL | from 25.4 its result less its beta times its index's fund's move from that night's close to the close of the session it sold on, in its risk as its result is, a statistic; null where `beta` is or the fund holds no close by either session |
| `sector` | TEXT | from 25.5 its stock's sector on the night that listed it, as the sector splits read it; null where it is not closed, none is read, or the row was written before |
| `sector_others` | INTEGER | from 25.5 the other members of its sector that held a result under the same plan that night; null where it is not closed or the row was written before |
| `sector_mean` | REAL | from 25.5 their mean result, a result past 20 risks either way left out, or a book's holding their mean change in equal amounts over the same sessions, a statistic; null where none held one |
| `every_mean` | REAL | from 25.5 every member's mean under the same walk, its own among them, which is its benchmark, or a book's holding its benchmark, a statistic; null as `sector_others` |
| `move` | REAL | from 25.6 its stock's close on the session it ended over its close on the night that listed it, less one, a statistic; null where it is not closed, its stock holds no close on either, or the row was written before |
| `middle_move` | REAL | from 25.6 the median of every other member's same move over the same two closes, the mean of the two middle where they are even in number, a member holding no close on either left out, a statistic; null where `move` is or no other member holds one |
| `beat` | INTEGER | from 25.6 1 where `move` is greater than `middle_move` and 0 where it is not, a pick level with it not beating it; null where `middle_move` is |

Primary key: `run_id`, `index_code`, `family`, `half`, `ordinal`.

**Each pick a sums run walked, inserted by the verdict sums alone in its run's one transaction, and never updated or deleted** (see: Each live rule's history is walked as one account at one per cent a trade and a tenth in one stock). The picks come from the one walk a rule's long test makes of it, the per-rule walk over the long history under the plan its live registration states, its years to 2018 one half and its years from 2019 the other (see: A long test and its account from 2019 trade as the live orders do); a trade still held where the history ends, one whose stock's prices stopped while it was held and one past 20 times its risk stand here as the account held them and in no average (see: A past trade still held or cut short or past 20 times its risk stands in its account, and none of the three is in an average); a live book's holdings come from its own walk at the exit it trades over the long history, as the books' long test walks it, each bought in the range its live orders state over their two sessions; triggers refuse an update and a delete. A run worked before 27 December 2026 took a price family's picks from 2019 from the test of its buy and sell points, every pick of a night among them, and bought a book's holding at its first session's close. From 25.8 a picker account's picks stand here too, each walked as the night's order work walks the account from its first pick, a closed one's benchmark and `every_mean` the same plan bought on every other member of the index that night and `sector_mean` on its sector's other members, each risking its own typical move times the hold's stop (see: The AI stock picker's accounts are summed as their page walks them, each pick against the same plan on every member and its sector). Migration 208 rebuilt the table to take a live half, every row copied across before the old table was dropped, and made its two triggers again. From 25.9 each change the monthly run passed that runs on paper as a variant stands here with today's rule of its family beside it, each pick a trade of the variant or of today's rule in the per-rule test's test years as the per-rule test walks it, so the change's count is its per-rule test row's units (see: Each change the monthly run passed is walked as the per-rule test walks its variant, beside today's rule over the same test years).

### verdict_week
Grain: one row per sums run, index, family, half, line and week of an account a sums run walked, from 25.1.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the sums run that walked it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the rule's family, or from 25.8 the picker account and from 25.9 the change or today's rule beside it, keyed as in `verdict_trade` |
| `half` | TEXT | `long`, `recent` or `live` |
| `line` | TEXT | `account` for the rule's account, `fund` for its index's fund held over the same sessions |
| `session_date` | TEXT | the week's last session walked |
| `value` | TEXT | the value at that session's close, a price |
| `result` | REAL | the week's result, the value against the week before's, a statistic |
| `bill` | REAL | the week's bill, as `treasury_bill` states it, a statistic, null where no session of the week holds one |

Primary key: `run_id`, `index_code`, `family`, `half`, `line`, `session_date`.

**Each week a sums run walked, inserted by the verdict sums alone in its run's one transaction, and never updated or deleted** (see: Sharpe is read off an account's weekly results above the week's Treasury bill). A week runs Monday to Sunday and stands at its last session walked; its result is its value against the week before's, the first week's against the money the line started with. Triggers refuse an update and a delete.

### verdict_year
Grain: one row per sums run, index, family, half and year a half's record holds a pick in, from 25.3.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the sums run that worked it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the rule's family |
| `half` | TEXT | `long` or `recent` |
| `year` | INTEGER | the year of the nights that listed its picks, a book's of the sessions its months opened on |
| `picks` | INTEGER | the picks the half's mean is over that the year holds, a book's months |
| `edge` | REAL | their mean result less the benchmark, worked as the half's own mean is, a statistic; null where none holds one |
| `call` | TEXT | `better`, `worse` or `even`, by the mean above, below or at nothing; null where the mean is |
| `complete` | INTEGER | 1 where the half holds the year whole: every year of the long test's, and each year before the newest of a half from 2019 |

Primary key: `run_id`, `index_code`, `family`, `half`, `year`.

**Each year of a half's record a sums run worked, inserted by the verdict sums alone in its run's one transaction, and never updated or deleted** (see: Each rule's record is drawn a year at a time and split by its index against its 200-day average on the night). The years are over what the half's mean is over, so their picks sum to the half's count and their picks times their means to its count times its figure: the trades with a result, and in a run worked before 27 December 2026 every pick from 2019, one with no result as nothing made. Triggers refuse an update and a delete.

### verdict_market
Grain: one row per sums run, index, family, half and side of its index's 200-day average, from 25.3.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the sums run that worked it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the rule's family |
| `half` | TEXT | `long` or `recent` |
| `side` | TEXT | `above` where the series closed above the mean of its own 200 closes ending on the pick's night, `below` where it did not, and `no average` where it held no close that night or fewer than 200 ending on it |
| `series` | TEXT | the series read: `GSPC` for the S&P 500, and for the S&P 400 and 600, whose own closes the store does not hold, their funds `IJH` and `IJR` |
| `picks` | INTEGER | the picks on the side, a book's months |
| `edge` | REAL | their mean result less the benchmark, worked as the half's own mean is, a statistic; null where none holds one |

Primary key: `run_id`, `index_code`, `family`, `half`, `side`.

**Each side of a half's record a sums run worked, inserted by the verdict sums alone in its run's one transaction, and never updated or deleted** (see: Each rule's record is drawn a year at a time and split by its index against its 200-day average on the night). The average is summed back from the night over the series' own closes, the stored daily closes first and their long history for a session they do not hold, as the breakout's market switch sums it; the three sides are each written, one holding no pick with no figure, and sum to the half's count and its figure. Triggers refuse an update and a delete.

### verdict_revision
Grain: one row per sums run, index, family and revision of the family's live rule on the index, from 25.7.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the sums run that worked it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the rule's family |
| `number` | INTEGER | the revision's number, counted from 1 in the order the revisions ran |
| `first_session` | TEXT | the first session it ran |
| `last_session` | TEXT | the session before the next revision's first; null for the revision running now |
| `changed` | TEXT | what changed going into it: `Its first settings` for the first, the code change's sentence after `A change in how it trades: `, and otherwise the settings in the words the rule page's list of revisions draws them in |
| `why` | TEXT | its line in the committed reasons list, keyed by the rule's evaluator and the revision's first session, or `No reason recorded` where the list holds none |
| `why_from` | TEXT | where the line came from: a decision by its name, a PROGRESS entry by its heading or a loop approval by its change, index and month; null where no line stands |
| `next_changed` | TEXT | what the next revision changed, as the rule page draws it; null for the revision running now |
| `trades` | INTEGER | the trades it bought as the rule page counts them, its own account's, the running revision's those its walk took |
| `closed` | INTEGER | those of them that closed by the run's newest session |
| `result` | REAL | the mean result per $1 risked of its closed trades holding a stop, a statistic; null where none closed. The rule's page draws the running revision's alone |
| `edge` | REAL | the mean result less the benchmark of its closed trades holding one, a statistic; null where none |
| `altered` | TEXT | `first`, `code`, `same`, `differs` or `not walked` |
| `walked` | INTEGER | for a walked change, how many of its `trades` could be walked again; null otherwise. A run before 27.0a counted here every setup of the revision's nights its own plan's walk bought |
| `differing` | INTEGER | for a walked change, how many of those the plan of the revision before would not have bought on the same day; null otherwise |
| `altered_words` | TEXT | whether the change altered a trade, in the words a page draws |
| `compared` | INTEGER | from migration 215, how many of the `closed` trades `edge` is the mean of; null on a row a run wrote before it |
| `never_compared` | TEXT | from migration 215, JSON: how many of the `closed` trades never will be compared under each reason, `no plan` bought before the rule stated a plan to buy and sell by, `no stock` where no other stock of the index could be bought and sold the same way, `no trade` where the rule kept no trade of its own on the pick; `{}` where none; null on a row before it. Those closed and in neither count wait on the other stocks' sessions (see: A closed trade holds its comparison or the reason it never will and no page says yet of one that never will) |

Primary key: `run_id`, `index_code`, `family`, `number`.

**Each revision of each live rule a sums run lined, inserted by the verdict sums alone in its run's one transaction, and never updated or deleted** (see: A revision changed no trade where the revision before it lists the same trades over its sessions) (see: A revision's reason is a committed line citing the decision, entry or approval it came from). A change to the plan alone is walked: each of the revision's own trades and each pick its plan bought none of is worked from its setup under the plan the revision before stated and under its own, through the plan test's walker unchanged, and the change altered no trade where the plan before bought each of those trades on the same day and none of those picks (see: Whether a change altered a trade is counted over the trades its revision's account bought and the picks its plan bought none of). A book, a change in which stocks the rule lists and a rule no walk of its plan reads are not walked, and say so (see: Only a change to a rule's plan alone is walked against the revision before it, and any other revision says it was not walked). Triggers refuse an update and a delete.

### verdict_basis
Grain: one row per sums run and line, from 26.14a: each half and live account, each rule's revisions, each of the AI stock picker's accounts, and the changes the monthly run passed on an index; and from the 26.21 correction one row more for each session an index's lines were worked to, holding the opens, highs and lows they read.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the sums run the line stands under |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the rule's family, the picker's account, `changes`, or `prices` for a session's opens, highs and lows |
| `half` | TEXT | `long`, `recent` or `live`, or `revisions` for a rule's revisions; a `prices` row's session |
| `through` | TEXT | the last session the line was worked over; null where what it stands on names the newest session itself; a `prices` row's session |
| `basis` | TEXT | what it was worked from, part by part, each a name and what it read: the sums' own sources, the rule's registration with its code version, its plan or exit, the account, the stocks' closes as they traded, their volumes where it reads them, the members, the rule's setups, on a `revisions` row each revision's own trades with the picks its plan bought none of and the setups both were walked from, the fund, the market series, the bills, the betas stored for its picks, the typical daily moves the picker's accounts read, the runs that built and pulled the long history and, where it reads them, the filings' facts with the releases' readings and the sector funds; on a `prices` row four characters for each stock's month, three for where the sum of its opens, highs and lows as they traded stands and one for the size of the rounding that sum was read through (see: A sums line's opens, highs and lows are compared a month at a time to within the rounding a dividend leaves) |
| `worked_run` | TEXT | the run that worked the line's figures, this one's own or an earlier one's they were kept from; on a `prices` row the run that read the prices |

Primary key: `run_id`, `index_code`, `family`, `half`.

**What each line of a sums run was worked from, inserted by the verdict sums alone in its run's one transaction, and never updated or deleted** (see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand). A run says each line's basis over the store as it stands, through the session the newest finished run worked the line to; where it reads the same, and the session's opens, highs and lows lie within their rounding of its `prices` row, the line's rows are written again under the run as they were, and otherwise the line is worked. Where every line a run holds on an index was worked by one earlier run, its `prices` rows left aside, the pages name that run and its day, so they read as they did. A price restated for a dividend or a split paid since is the same price as it traded and moves nothing. Triggers refuse an update and a delete.

### month_winner
Grain: one row per run, index, month and place, from migration 238: the ten stocks of an index that rose most in a month, fewer where fewer rose.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run that worked the month, `month-winners-<instant>` |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `month` | TEXT | the month, as its first day |
| `place` | INTEGER | 1 for the one that rose most, to 10 |
| `ticker` | TEXT | a stock the index held as the month began |
| `from_session` | TEXT | its last session before the month |
| `from_close` | TEXT | its close then, the one its rise is counted from |
| `to_session` | TEXT | its last session of the month |
| `to_close` | TEXT | its close then |
| `rose` | REAL | how far it rose as a share of the first close, a statistic |
| `reason` | TEXT | `caught`, `not-picked`, `held-back`, `not-reached`, `no-cash`, `too-late` or `too-early` |
| `family` | TEXT | the strategy that got furthest with it; null where none did anything |
| `picked_on` | TEXT | the night that strategy picked it; null where none did |
| `price` | TEXT | what its order waited for, or the most it would pay; null for a trade, and where no order could be placed |
| `up_to` | INTEGER | 1 where that price is the most it would pay at an open |
| `floor` | TEXT | the least it would pay at an open, for an order that has one |
| `nearest` | TEXT | the nearest the price came while the order waited: the lowest it traded, or the open under the least it would pay |
| `nearest_on` | TEXT | the day it did |
| `opened_under` | INTEGER | 1 where an open under the least it would pay ended the order |
| `stopped_on` | TEXT | the day the 8:30 check held the order back or the cash fell short |
| `held_why` | TEXT | the reasons that morning's read stored, joined by commas |
| `cash_left` | TEXT | what the account had left that day; null where it was enough and one share still cost more than the account puts in a stock |
| `bought_on` | TEXT | the day it was bought; null where it was not |
| `paid` | TEXT | the price paid |
| `part_on` | TEXT | the day part of it was sold in the month while the rest was held |
| `part_at` | TEXT | the price of that part |
| `sold_on` | TEXT | the day what was left was sold, in the month |
| `sold_at` | TEXT | the price of that sale |
| `made` | TEXT | what every trade of that strategy in the stock had made by the month's end in dollars, after trading costs |
| `trades` | INTEGER | how many trades of it that strategy had in the month |
| `picker_bought_on` | TEXT | the day the AI stock picker's running account bought it, where it held it in the month |
| `started` | TEXT | JSON on a month read off the paper accounts: each strategy whose settings began inside it, with the day |
| `read_from` | TEXT | `past` for a month to December 2026, read from past prices, or `paper` for one read off the paper accounts |
| `worked_at` | TEXT | UTC instant the run began |

Primary key: `run_id`, `index_code`, `month`, `place`; a stock stands once in a run's month.

**Each month's ten and the one reason for each, inserted by the winners keeper alone in its run's one transaction, and never updated or deleted** (see: A month's winner that was missed has one reason of six and the months run from January 2019). Every price stands as the stock's prices stood when the month was worked, after every split and dividend to then, and a split since moves none of them (see: A month to December 2026 shows what today's settings would have done and a later one what the paper accounts did). A month worked again is a later run's rows beside the earlier ones, and every reader takes the newest run's. Read by the read surface and by no rule. Triggers refuse an update and a delete.

### take_profit_day
Grain: one row per sums run, index, family, half and take-profit level, from 24.61.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the sums run that walked it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the rule's family |
| `half` | TEXT | `long` for the years to 2018 or `recent` from 2019 |
| `level` | INTEGER | the level's place, 0 the one the rule trades |
| `multiple` | REAL | the multiple of the risk the level takes profit at; null where the plan names none or sells in three fixed parts |
| `counted` | INTEGER | the picks the figures are over, a book's months |
| `close_edge` | REAL | the mean result less the benchmark selling after a close at or above the take-profit as its account sells, a book at that close and every other at the next open, a statistic; null at every level but the rule's own, and where nothing is counted |
| `day_edge` | REAL | the same selling at the take-profit during the day, a statistic; null where nothing is counted |
| `in_the_day` | INTEGER | the trades that sold any part during a day |
| `held_both` | INTEGER | the trades that ended on a day whose range held both the stop and the take-profit, counted as stopped |
| `left_out` | INTEGER | the trades the walk left out because the paper accounts would refuse them; null for a book, which buys on no stop it is refused by |
| `unread` | INTEGER | the picks whose plan did not walk again as its test walked it, in neither figure |

Primary key: `run_id`, `index_code`, `family`, `half`, `level`.

**Each half of each live rule's long test walked again selling at the take-profit during the day, inserted by the verdict sums alone in its run's one transaction, and never updated or deleted** (see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop). Each pick is bought where its test bought it, at the same stop and with the same round trip and benchmark, so a half's two figures at its own level differ by the exits alone. A half the run did not walk stores none. Triggers refuse an update and a delete.

### take_profit_variant
Grain: one row per index and account, from 24.61.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the variant's slot |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `account` | TEXT | the live rule's family, or `picker` for the AI stock picker |
| `starts` | TEXT | the night it was entered, whose trades are its first |
| `run_id` | TEXT | the run that entered it |

Primary key: `id`. Unique: `index_code`, `account`.

**Each live account's paper variant selling at the take-profit during the day, inserted once by the take-profit paper step and never updated or deleted** (see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once). It is no row of the candidate register, so it takes no slot of a family's window and retires no variant. Triggers refuse an update and a delete.

### take_profit_trade
Grain: one row per variant, stock, night it was listed and way of selling, from 24.61.

| Column | Type | Notes |
|---|---|---|
| `variant_id` | INTEGER | the variant whose account bought it |
| `ticker` | TEXT | the stock |
| `listed` | TEXT | the night that listed it |
| `side` | TEXT | `day` for the variant's trade selling during the day, `close` for its live account's selling after a close |
| `bought` | TEXT | the session it was bought |
| `buy` | TEXT | the price it was bought at, the same on both sides |
| `ended_on` | TEXT | the session that ended it |
| `sold_on` | TEXT | the session its last part sold on |
| `sale` | TEXT | the price its shares sold at, weighted by their share |
| `result` | REAL | its result in the measure its live account keeps, per $1 risked or a book's share of its buy, a statistic |
| `ended_by` | TEXT | how it ended |
| `in_the_day` | INTEGER | 1 where any part sold during a day |
| `held_both` | INTEGER | 1 where it ended on a day whose range held both its stop and its take-profit |
| `run_id` | TEXT | the run that stored it |

Primary key: `variant_id`, `ticker`, `listed`, `side`.

**Each trade of a variant and of its live account, stored once it has ended by the take-profit paper step and never updated or deleted** (see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once). A trade still held is no row, and one whose order is not stored is named on the run's row. Triggers refuse an update and a delete.

### take_profit_decision
Grain: one row per press of the decision on selling at the take-profit during the day, from 24.61.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the press's place |
| `press` | TEXT | `day` to sell at the take-profit during the day, `close` to keep selling after a close |
| `pressed_at` | TEXT | UTC instant it was pressed |

Primary key: `id`.

**The operator's word, inserted by the read surface alone from the day of the monthly run that decides it, and never updated or deleted** (see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator). The newest press is the one that stands. Triggers refuse an update and a delete.

### stop_day
Grain: one row per sums run, index, family, half and way of selling, from 24.66.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the sums run that walked it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the rule's family, or `picker` for the AI stock picker's running account |
| `half` | TEXT | `long` for the years to 2018 or `recent` from 2019, the AI stock picker's own trades since its first night under `recent` |
| `setting` | INTEGER | the setting's place, 0 today's own exits |
| `trail` | TEXT | how far the trailing price stands behind: `today's` where the setting adds none, `one risk`, a share of the highest price as `3%`, typical daily moves as `1.5 moves`, or `widened` |
| `begins` | TEXT | when an added trailing price starts: `the buy`, or `one risk up` once a close has stood one risk-width above the buy |
| `sells` | TEXT | when the stop and the trailing price sell: `today` as the account does, `next open` after a book's close under it, or `day` at the level |
| `takes` | TEXT | when the take-profit sells: `close` as the account does, or `day` during the day |
| `counted` | INTEGER | the picks the figure is over, a book's months |
| `edge` | REAL | the mean result less the benchmark, a statistic, a book's in points a month; null where nothing is counted |
| `in_the_day` | INTEGER | the trades that sold any part during a day |
| `held_both` | INTEGER | the trades that ended on a day whose range held both what sells at a loss and the take-profit, counted as stopped |
| `read_as_calm` | INTEGER | the trades of a high-beta stock holding a session read as calm because no VIX close is stored for the session before it |
| `left_out` | INTEGER | the trades left out because the paper accounts would refuse them; null for a book |
| `unread` | INTEGER | the picks that did not walk again as their test walked them, in no figure |
| `calm_sessions` | INTEGER | the half's sessions following one the store holds no VIX close for |
| `no_beta` | INTEGER | the picks with no beta read on their night, walked as no high-beta stock |

Primary key: `run_id`, `index_code`, `family`, `half`, `setting`.

**Each half of each live rule's long test and the AI stock picker's own ended trades walked at every way a stop and a trailing price sell, inserted by the verdict sums alone in its run's one transaction, and never updated or deleted** (see: A stop sold at during the day fills at its level or at an open under it, and a trailing price rises only from the sessions before the day). Each pick is bought where its test bought it, at the same stop and with the same costs and benchmark, so two settings' figures differ by the exits alone. A rule has 76 settings and a book 114, whose stop is walked selling at the next open after its close under it as well. Triggers refuse an update and a delete.

### stop_variant
Grain: one row per index, account and kind, from 24.66.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the version's slot |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `account` | TEXT | the live rule's family, or `picker` for the AI stock picker |
| `kind` | TEXT | `stop` for the stop sold at during the day with nothing else changed, `chosen` for the setting the earlier half chose |
| `trail` | TEXT | the setting's trailing price, in the words `stop_day` stores |
| `begins` | TEXT | when it starts, in the same words |
| `sells` | TEXT | when its stop and trailing price sell, in the same words |
| `takes` | TEXT | when its take-profit sells, in the same words |
| `starts` | TEXT | the night it was entered, whose trades are its first |
| `run_id` | TEXT | the run that entered it |

Primary key: `id`. Unique: `index_code`, `account`, `kind`.

**Each live account's two paper versions selling at their stop another way, each inserted once by the take-profit paper step and never updated or deleted** (see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027) (see: A rule's earlier half chooses its stop among the settings other than today's, and one with no earlier half takes its index's rules' best together). The one at a chosen setting is entered on the first night a setting can be chosen for its account. Neither is a row of the candidate register. Triggers refuse an update and a delete.

### stop_trade
Grain: one row per version, stock, night it was listed and side, from 24.66.

| Column | Type | Notes |
|---|---|---|
| `variant_id` | INTEGER | the version whose account bought it |
| `ticker` | TEXT | the stock |
| `listed` | TEXT | the night that listed it |
| `side` | TEXT | `version` for the trade as the version sold it, `account` as its live account did |
| `bought` | TEXT | the session it was bought |
| `buy` | TEXT | the price it was bought at, the same on both sides |
| `ended_on` | TEXT | the session that ended it |
| `sold_on` | TEXT | the session its last part sold on |
| `sale` | TEXT | the price its shares sold at, weighted by their share |
| `result` | REAL | its result in the measure its live account keeps, per $1 risked or a book's share of its buy, a statistic |
| `ended_by` | TEXT | how it ended |
| `in_the_day` | INTEGER | 1 where any part sold during a day |
| `held_both` | INTEGER | 1 where it ended on a day whose range held both what sells it at a loss and its take-profit |
| `run_id` | TEXT | the run that stored it |

Primary key: `variant_id`, `ticker`, `listed`, `side`.

**Each trade of a version and of its live account, stored once it has ended by the take-profit paper step and never updated or deleted** (see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027). A trade still held is no row, and one whose order is not stored is named on the run's row. Triggers refuse an update and a delete.

### short_interest
Grain: one row per stock per settlement FINRA reported its consolidated short interest at.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock as the three indices hold it, FINRA's symbol being the ticker with a share class's separator taken out |
| `settlement_date` | TEXT | the settlement the report is for, the 15th or the month's last settlement day |
| `published_on` | TEXT | the day FINRA publishes the settlement, the seventh business day after it, a weekday the exchange's closure table does not hold where it covers the day, and one business day later where the count starts before the table's reach |
| `shares_short` | INTEGER | the shares short at the settlement, as FINRA states them |
| `average_volume` | INTEGER | FINRA's average daily volume over the settlement's period, null where it states none |
| `days_to_cover` | REAL | FINRA's days to cover, a statistic, null where it states none |
| `revision` | TEXT | FINRA's revision flag as sent, null where it sends none |
| `observed_at` | TEXT | UTC instant the reader stored it |
| `run_id` | TEXT | the run of the short interest reader that read it |

Primary key: `ticker`, `settlement_date`.

**FINRA's consolidated short interest, kept a stock and settlement a row by the short interest reader alone** (see: FINRA's short interest is read once a settlement after the labeller, and its history once by hand). The off-peak run's step asks FINRA for the settlements from the newest the table holds and the records of every stock the three indices held on or after each, and the history by hand from FINRA's first settlement, 2017-12-29; a report held is kept as first read, so a settlement asked again stores only what it lacked and nothing deletes a row. From the 21.6 correction of 2026-10-30 each run first moves every stored settlement's `published_on` to the day the rule gives where it stands at another, the one update the table takes, a settlement whose count starts before the exchange's closure table reaches counted on weekdays alone and moved one business day later (see: A FINRA publication day counted before the closure table's reach is moved later by the largest miss counting weekdays alone makes where the table reaches). A stock FINRA answers nothing for at a settlement stores nothing. The setup ledger reads the newest report a session finds published before it, over the share count the filings state before the session, for its short interest reading, none for a session before the first; no rule, list or gate reads the table (see: A new reading joins the ledger with its history where its source keeps one, and from the night it is first stored where it keeps none).

### listed_name
Grain: one row per stock, its company name as the provider's symbol list spells it.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock as the three indices hold it, the provider's code |
| `name` | TEXT | the company's name as the symbol list spells it, in full, the common stock's where the list files the code more than once |
| `read_on` | TEXT | the session day the names refresh read the list, which the week before the next ask is counted from |
| `run_id` | TEXT | the run of the names refresh that read it |

Primary key: `ticker`.

**Each member's company name, kept by the names refresh alone** (see: A member's company is named as the provider's symbol list spells it, read once a week outside the night). From migration 152, on the operator's answer of 2026-11-17, the off-peak run's step asks the provider's list of the US exchanges' symbols once a week, one request at a weight of one, and keeps a row for every stock the three indices hold that day the list names, inserting or replacing it, the newest read standing; a member the list names none of keeps what it held, and nothing deletes a row. The read API names a member's company by it on every page and card, and by the name its membership row holds in title case where it holds none; no rule, list or gate reads the table, and a story is matched to a member by the name its membership row holds.

### judge_fact
Grain: one row per index, night and member the night's ledger read, from 24.3, and from 24.24 per field list's version.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the night's session |
| `ticker` | TEXT | the member, which the judge is never shown |
| `version` | TEXT | the field list's version the row was written under, a hash of every field and bound |
| `fields` | TEXT | JSON: each approved field's key and its shown text, `not on file` where the member holds none, and from 24.24 under `tenths` each figure's tenth of 10 among its index's members that night |
| `row_text` | TEXT | the short row, every member's, its fields in the approved order, from 24.24 each figure followed by its tenth |
| `sheet_text` | TEXT | the full sheet, the short row's fields and the sheet's, a field a line |
| `written_at` | TEXT | UTC instant |
| `run_id` | TEXT | the fact writer's run that wrote it |

Primary key: `index_code`, `session_date`, `ticker`, `version`, from migration 160; `index_code`, `session_date`, `ticker` before it.

**The AI stock picker's facts of each night, written by the picker's fact writer alone and its own deleter: a night written again replaces its own rows** (see: The AI stock picker sees the fields the operator approved and nothing that names a company, a date or a price). From migration 153 each row holds the fields the operator approved at 24.1 and no other, read from the night's stored rows: the readings from `ledger_reading`, the sector from the newest `company` row filed by 13:00 UTC the next morning, the size as a band of the night's `member_reading` company value, the business score from `fundamental_score`, the stories published in the 30 days to that morning from `news_article` as `news_label` read them by then, and three fields the ledger's night step leaves empty worked from the stored year of `bar` rows and the night's `ladder` plan. From migration 160 each figure is placed among its own index's members that night, and a night written again replaces its rows under its field list's version alone, so an earlier version's rows stand for the picks made under it (see: The AI stock picker picks within each index, the best quarter of the stocks it marks and at most 5). No name, ticker, industry, date or price is in a row's texts. No rule, list, gate or record reads the table.

### judge_naming
Grain: one row per naming test, round and member asked, from 24.3.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the test's run |
| `session_date` | TEXT | the night whose facts were drawn |
| `version` | TEXT | the field list's version of those facts |
| `round` | TEXT | `row` or `sheet`, the text the member was asked by |
| `index_code` | TEXT | |
| `ticker` | TEXT | the member asked about, which the model was not shown |
| `seed` | INTEGER | the seed the sample was drawn by and the model asked with |
| `outcome` | TEXT | `answered` or `refused` |
| `answer` | TEXT | the answer as the runtime sent it, or the cause where refused |
| `named` | INTEGER | 1 where the answer named the member's company by its ticker or its name, 0 otherwise |
| `model` | TEXT | the model the runtime said answered, null where refused |
| `asked_at` | TEXT | UTC instant |

Primary key: `run_id`, `round`, `index_code`, `ticker`.

**The naming test's answers, append-only, written by the naming test alone** (see: The AI stock picker starts only where the local model names no more than 2 in 100 of the companies behind a sample of its facts). From migration 153 a test run by hand draws 100 members of a night's `judge_fact` rows by its seed and asks the local model each one's short row and then its full sheet alone, under the local model's lock; a member's name is read from `listed_name`, and from its `membership` row where none is listed. The picker starts under a field list's version only where the newest test under it passed both rounds, and from 24.24 a test draws one index's members and the picker picks in an index only under a passed test of that index's. Nothing updates or deletes a row, and no rule reads the table.

### judge_pin
Grain: one row per version of the AI stock picker, from 24.4.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the pin, rising |
| `reading_pin_id` | INTEGER | the reading pin it was written from |
| `model` | TEXT | the model the local profile names |
| `file` | TEXT | the model's file by its path under LM Studio's models folder |
| `sha256` | TEXT | the file's hash as the reading pin holds it |
| `size` | INTEGER | the file's size in bytes |
| `modified` | TEXT | the file's last-modified UTC instant |
| `context` | INTEGER | the window the model is loaded at |
| `prompt_version` | TEXT | the picker's prompts' version, a hash over both instructions, the labels, the menu and the bounds |
| `written_at` | TEXT | UTC instant |

Primary key: `id`.

### judge_run
Grain: one row per run of the AI stock picker, from 24.4, and from 24.24 one per index and version a night.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run, from 24.24 the night's run with its index's word |
| `session_date` | TEXT | the night picked for |
| `fact_version` | TEXT | the field list's version of the facts read |
| `pin_id` | INTEGER | the judge pin asked under, null where refused before one was read |
| `seed` | INTEGER | the night's seed, its date as a number |
| `outcome` | TEXT | `picked`, `none`, `missed`, `refused`, `failed`, or from migration 160 `not run` |
| `started_at` | TEXT | UTC instant |
| `ended_at` | TEXT | UTC instant |
| `screened` | INTEGER | members whose short rows were read |
| `kept` | INTEGER | members kept in round one, from 24.24 those marked worth buying |
| `asks` | INTEGER | questions asked, each time counted |
| `asks_failed` | INTEGER | questions whose answer could not be read twice |
| `detail` | TEXT | why, where it picked nothing or dropped a pick |
| `index_code` | TEXT | from migration 160 the index it ran for, null on a run across the three indices before 24.24 |
| `standing` | TEXT | from migration 160 `running`, `replaced` or `paper`, where its version stood in its index, null before 24.24 |

Primary key: `run_id`.

### judge_ask
Grain: one row per question the AI stock picker asked and each time it asked it, from 24.4.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `round` | TEXT | `screen` or `pick` |
| `batch` | INTEGER | round one's batch, 0 in round two, and from 24.24 round two's question in the order asked |
| `attempt` | INTEGER | 1, or 2 where the first answer could not be read |
| `outcome` | TEXT | `answered`, `unreadable` or `refused` |
| `cause` | TEXT | why it could not be read, null where answered |
| `answer` | TEXT | the answer as the runtime sent it, null where refused |
| `model` | TEXT | the model the runtime said answered |
| `asked_at` | TEXT | UTC instant |

Primary key: `run_id`, `round`, `batch`, `attempt`.

### judge_pick
Grain: one row per pick of a night, up to five, from 24.4, and from 24.24 up to five an index's run.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the night picked for |
| `rank` | INTEGER | 1 to 5, as the model ranked them |
| `run_id` | TEXT | the run that picked it |
| `index_code` | TEXT | |
| `ticker` | TEXT | the member, which the model was not shown |
| `hold` | TEXT | the hold chosen from the menu |
| `take_profit` | TEXT | the take-profit chosen from the menu |
| `reason` | TEXT | the model's reason, holding no digit and no name |
| `last_close` | TEXT | the night's close, a price |
| `typical_move` | REAL | the night's average true range, a statistic |
| `stop` | TEXT | the stop worked from the last close, a price |
| `target` | TEXT | the take-profit worked from the last close, a price |
| `give_up_distance` | TEXT | how far the give-up price keeps behind the highest close, a price, null for the whole at the target |
| `fields` | TEXT | from migration 156 the keys of the three to five facts of its sheet it named as deciding it, comma-separated in the order named, null on a pick made before the judge named its facts |
| `in_quarter` | INTEGER | from migration 160 1 where the pick is in the best quarter of the marked its version takes, 0 where it is one of the first 5 past that quarter, which "a fixed 5" alone took until its account was stopped and no account takes since; 1 on every pick before 24.24 |

Primary key: `run_id`, `rank`, from migration 160; `session_date`, `rank` before it.

**The AI stock picker's pin, runs, questions and picks, each written by the judge picker alone** (see: The AI stock picker picks straight after the night under the local model's lock, its picks stored before the next open or shown as missed). From migration 154 the picker the night starts after its last step reads the night's `judge_fact` rows under the field list's version, starts only under a passed `judge_naming` test of that version, and asks the local model under its lock and under the newest `judge_pin`, its first written from the newest `reading_pin`. A run's pin where it is the first, its questions, its picks and its row are one write under the drain's lock; a night not stored before the next open is written as `missed` with no pick, and a night holding a run `picked`, `none` or `missed` is never run again. From migration 156 a pick naming no fact of its sheet, or one its sheet lacks, is refused and named on its run's `detail` and stores no row, and a pin under an earlier prompt version the code names is followed by a pin of its own under the new version (see: Each of the picker's picks names the three to five facts that decided it, and a pick naming none or one its sheet lacks is refused). From migration 160, which rebuilds `judge_fact`, `judge_run` and `judge_pick` with their rows copied across first, the picker runs once for each index: each index's run is its own row and its own write, its round two ranking up to 5 picks with the best quarter its version takes marked, and a night holding a run `picked`, `none` or `missed` on an index, or one across the three indices before 24.24, is never run again there (see: The AI stock picker picks within each index, the best quarter of the stocks it marks and at most 5). Nothing updates or deletes a row, and no rule reads any of the four tables.

### calendar
Grain: one row per ticker, event date and kind.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `event_date` | TEXT | date the event falls on |
| `kind` | TEXT | a provider event kind, `earnings` or, from 16.3, `ex-dividend` for a date the dividend calendar declares, its `timing` `unstated` and its `detail` empty |
| `timing` | TEXT | `before`, `after`, or `unstated`, which is when in the session the provider says it falls |
| `detail` | TEXT | JSON: what the provider carries about the event beyond its date, being the period it covers and the estimate, the actual and the surprise as the provider sent them |
| `observed_at` | TEXT | UTC instant of the fetch that recorded this |

Primary key: `ticker`, `event_date`, `kind`.

**This table holds what the provider files and nothing else** (see: A calendar event is fetched once for the whole index, and the calendar holds provider events only). `kind` carries provider event kinds only. A dated item a research pass found is a claim resting on a source document, so it lives in `research_section` and reaches the report's Dates section from there. Writing one here would put a claim where the claim checker cannot reach it and would give this table a second inserter.

**`timing` is what the provider actually files, and `status` was not.** 4.0 gave this table a `status` column carrying `confirmed` or `estimated`, on the reasoning that a booked print and an unconfirmed one are different things. They are, and the provider does not say which: its payload carries no such field. What it does carry is whether the report falls before the session, after it, or at a time it does not state, which decides whether the print lands on the date itself or on the session after it, and that is worth a column of its own for the same reason. Found at 4.3 by capturing the endpoint before writing the parser, which is why that rule exists: 1.2 stored a membership parser reading a field the provider does not send, and the fixture agreed with it for two checkpoints because the same session wrote both.

The failure table's explicit blank is a name with no row at all. That is legible without a status column: the row exists or it does not.

One writer for all three operations. The fetcher inserts tonight's events and updates the ones it holds, removes a row inside the window that tonight's answer no longer carries, and drops rows for events that have fallen out of the window it fetches, which is the same shape `BarFetcher` and `NewsPulseCounter` carry for their own tables. A date the provider has moved is a new row, because the date is part of the key, and its old one goes as a row the answer no longer carries; an answer that stores no member's print removes nothing, since a provider answering nothing for the index is not one saying nothing is scheduled. The rows are the index's own listing's: the endpoint answers for every market in one payload, a ticker the index holds can be listed elsewhere as another company or as the member's own shares on dates of their own, and only the index's exchange is read.

**The window is a quarter ahead and a year behind.** Ahead, because every name reports once a quarter, so ninety days holds every member's next print, and a window equal to the twenty-session horizon would mean a date arrives already inside it: the earnings-soon condition would fire on the day the provider published the date rather than on the name approaching it. Measured on the fixture's own capture, the two names with a print ahead report six and seven weeks out, which is outside a horizon-sized window and inside this one.

Behind, because the earnings rule states the last two prints' one-day moves and needs the dates those moves happened on. The endpoint answers with historical and upcoming events over whatever range it is asked for, so one request carries both. A year and no further: the moves are read off the bars, which are kept for a year, so a calendar reaching further back would name a print whose session the store does not hold.

### pulled_bar
Grain: one row per ticker per session per pull that reached it.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | date |
| `open`, `high`, `low`, `close` | TEXT | decimal in code, and one adjusted price set, as the provider sent it on the pull's day |
| `raw_close` | TEXT | decimal in code, the provider's unadjusted close |
| `volume` | INTEGER | |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `ticker`, `session_date`, `pull`, from migration 111.

**This is not the bar table, and no night reads it but the chart averages step, the setup ledger's step and, on a night whose store's year holds too few sessions, the index families, the rule cards, the heavyweights' book and the member readings step, and from 23.10's second part every step placing a take-profit**, the first for the chart's averages, each stock's typical earnings move and its long view (see: The history pulled before the store's year sits apart from its bars under the pull that wrote it, read for the name and chart pages' figures alone and removed whole by that pull), and from 17.12 the second for the closes before each member's first stored session that its valuation reading reaches, from the newest pull holding that session and at the store's scale, the one reading of the ledger's that reads them (see: The valuation reading reads the prices before the store's year at the store's scale from the history pulled for those years). From the operator's ruling of 2026-10-20, on a night whose store's year holds fewer sessions than they read, the index families read the sessions the year falls short by before its first session, for each S&P 400 and 600 member the store holds from that session, for the breakout's year's high and the sector heavyweights' closes, the rule cards for the forming list's high and the setup ledger's step for its live passes as the night's own inputs read them, and the heavyweights' book the same for each S&P 500 member for its closes, from the newest pull holding the member's first stored session and at the store's scale, a day the exchange's table holds no session on passed over and, from the operator's ruling of 2026-10-21, a session the pull is missing ending the read, a member whose bars start after the year's first session or miss a session inside it reading no more than its own (see: A night's reading needing more closes than the store's year holds reads the sessions before it from the pulled history at the store's scale). From the operator's ruling of 2026-10-21 the member readings step reads them the same way for the year's high of each member of the three indices holding a bar on the night, and the index families for a breakout rule's nearness to its year's high and recency of it, a member the pull holds too few for reading no year's high (see: The member readings' year's high and a breakout rule's checks on it read the sessions before a short year as the breakout's own high does). From 19.11 the read API reads one stock's rows by the table's key, the newest pull holding its first stored session and its sessions before it, when the chart page draws a weekly or monthly chart, never on a night, and brings them to the store's scale by the two closes of that session; and from the ruling of 2026-10-20 whether the table holds a session before the store's year to the night, for the heavyweights cards' next rebalance, reading no price. From the operator's order of 2026-11-14 every step placing a take-profit, the family recorder, the rule cards, the index families, the dip's step, the decision cards, the heavyweights' book, Quality at a fair price's step, the Fundamentals family's step and the match check, reads one stock's highs and lows from the newest pull holding its first stored session over the twenty years before the night, at the store's scale, for the prices it turned down at, and hands them to no rule's choice of a stock (see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at). The operator's history pull asks every name the index held on any session from a date to tonight for its daily bars over that whole span, in the adjusted form `bar` holds, and stores them here. It reaches tonight rather than stopping where `bar` begins, because the fetcher drops `bar`'s oldest session every night, so a pull that stopped there would leave a hole between the two within a week; a reader holding both reads `bar` where `bar` holds the session.

**`pull` is what removes a pull whole.** The pull's purge deletes every row one pull wrote and nothing else. No stored bar may be removed that way, and these rows may because no listing, score, rule or gate reads one but a rule an approval sets to read the ledger's valuation reading, and what a night reads of them, for the name page and for that reading, is read again from the newest pull still holding them. From migration 111, on the operator's ruling of 2026-10-25, a second pull keeps every session it is sent beside an earlier pull's rows, its whole span at its own scale, each row belonging to the pull that wrote it; every reader above reads the newest pull holding a stock's first stored session and its sessions before it, and the sweeps' history each session from the newest pull holding it, so the two pulls' shared sessions are compared before the older is removed (see: A pull keeps its whole span beside an earlier pull's rows, and every reader reads the newest pull holding what it reads).

**A session missing from one name's pulled series is kept as a hole rather than refused.** The pull names it on its run log row, read against the days at least half the pulled names whose series span each day hold, and the reader of the series decides what a hole stops, because nothing is computed from this table on its own. A day fewer than half of them hold is named apart on the same row and is no name's hole: the exchange's closure table covers the store's own years alone, so what places an older session is the names that traded it, and a bar the provider sent for one name on a day the exchange was closed is stored as sent.

### pulled_earnings
Grain: one row per ticker per earnings report date per pull that reached it.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `event_date` | TEXT | the report date the provider files |
| `timing` | TEXT | `before`, `after`, or `unstated`, as `calendar` holds it |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `ticker`, `event_date`, `pull`, from migration 111. The page history reader reads each print once, as the newest pull holding it files it.

The earnings prints of the names a pull asked for, over the same span, from the earnings calendar asked once a calendar month and read for the index's own listing as `calendar` is. Kept apart from `calendar` for the reason `pulled_bar` is kept apart from `bar`, and removed with it by the same pull. No night reads it but the chart averages step, whose page history reader reads each name's prints beside the calendar's for its typical earnings move (see: A stock's typical earnings move is the median size of its reaction over every print the store holds, read through the history pulled before its year).

### pulled_surprise
Grain: one row per ticker per earnings report date a surprise pull reached.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `event_date` | TEXT | the report date the provider files |
| `timing` | TEXT | `before`, `after`, or `unstated`, as `calendar` holds it |
| `eps_actual` | TEXT | the earnings per share reported, as the provider sent it, and null where the print has not happened; text because nothing computes with it |
| `eps_estimate` | TEXT | the estimate the provider carries, as sent, and null where it carries none |
| `surprise_percent` | REAL | the provider's surprise in per cent, a statistic; null where the print carries no estimate, no actual or no surprise, since a surprise against nothing is not one |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `ticker`, `event_date`.

**The surprises of the names a surprise pull asked for over its span, read by no night** (see: The surprises pulled before the store's year sit beside the pulled prints and are read by no night). The operator's `history-pull --surprises` asks the earnings calendar once a calendar month of the span, as the bars' pull asks it, and stores each print of a name the index held over the span with the figures as filed and the provider's surprise, which is the one figure the sweep's fifth condition reads. Kept apart from `calendar` and from `pulled_earnings` because it carries figures those do not and is removed whole with its pull, and a second pull inserts only the prints no earlier pull holds. The sweep reads it by hand where a pull stored any print carrying a surprise, and the calendar's own year otherwise.

### pulled_market_bar
Grain: one row per series per session a market pull or a sector funds pull reached.

| Column | Type | Notes |
|---|---|---|
| `series` | TEXT | `GSPC`, the index itself, `VIX`, the ticker of one of the eleven sector funds, or from 15.1 of one of the index and credit funds |
| `session_date` | TEXT | date |
| `open`, `high`, `low`, `close` | TEXT | decimal in code, as the provider sent them on the pull's day |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `series`, `session_date`.

**The index's and the VIX's daily series, read by no night** (see: The index's and the VIX's daily series are pulled beside the pulled bars, marked by their pull and read by no night). The operator's `history-pull --market` asks the provider once a series for the whole span, under its index exchange rather than a listing, and stores every session it sends. Kept apart from `bar` and `pulled_bar` because neither series is a member's, and removed whole with its pull as they are; a second pull inserts only the sessions no earlier pull holds. A series the provider refuses stores nothing and the pull fails, so nothing reads a series that is not there. The ideas' run reads both series through the sweep history, by hand and never on a night.

**The eleven sector funds' series sit in the same table, from `history-pull --sector-etfs`** (see: The pulls behind the heavyweights and the context checks store into tables of their own, and no night reads them but the share check's splits). The pull asks the historical endpoint once a fund, under the stock exchange the funds list on, and stores every session sent in the adjusted form a member's bars take, so a fund's return over a span is read as a member's is; a fund refused stores nothing, the others are stored and the pull fails. A fund's series is read by measurements alone, as the index's and the VIX's are. From 15.1 `history-pull --index-funds` pulls SPY's, IJH's, IJR's and HYG's series the same way under a stage of its own, for the readings and the sweeps of each index.

### pulled_company
Grain: one row per ticker a companies pull answered.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the ticker the index holds the name under, which the pull asked for |
| `cik` | TEXT | the filer's CIK padded to ten digits, null where the provider files none |
| `sector` | TEXT | the GICS sector the provider files as of its last update, null where it files none |
| `industry_group` | TEXT | the GICS industry group, null where none is filed |
| `industry` | TEXT | the GICS industry, null where none is filed |
| `sub_industry` | TEXT | the GICS sub-industry, null where none is filed |
| `delisted_on` | TEXT | the day a delisted company left its exchange, null for a company still listed |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `ticker`.

**Each company the history holds, as the provider files it today, read by no night** (see: The pulls behind the heavyweights and the context checks store into tables of their own, and no night reads them but the share check's splits). The operator's `history-pull --companies --from <date>` asks the fundamentals endpoint once for every name the index held on any session of the span, departed members among them, with a filter naming these fields, and stores one row a name it answered; a name not served stores nothing and is named on the pull's row. The sector is GICS's, which no other table holds: `membership.sector` is the index snapshot's scheme. It has no date, so a session reads it through the fourteen moves of 2023-03-17 (see: A company's sector on a session is the GICS sector the provider files, with the fourteen moves of 2023-03-17 read by date), and two listings carrying one CIK are one company (see: Companies are ranked by CIK with one listing held, the class that traded the more dollars over fifty sessions). Removed whole with its pull, and a second pull adds only the tickers no earlier pull holds.

### pulled_shares
Grain: one row per ticker per quarter a companies pull answered with a count and the day its balance sheet was filed.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `period_end` | TEXT | the last day of the quarter the balance sheet closes |
| `filing_date` | TEXT | the day the balance sheet was filed |
| `shares` | TEXT | decimal in code, the shares outstanding as the provider files them, restated to the split basis of `basis_session` |
| `basis_session` | TEXT | the session the pull ran on, whose split basis the provider restates every count to |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `ticker`, `period_end`.

**The counts a company's value on a session is read from, read by no night** (see: A company's value on a session is the newest share count filed before it times the session's close, the two on one basis by every plain split between the count's day and the session). A session reads the count of the latest quarter among the sheets filed before it, times the session's unadjusted close divided by every split in `pulled_split` after the session and on or before `basis_session`. A balance sheet carrying no count or no filing date cannot be read as it stood and stores no row; the pull counts them on its row. Removed whole with its pull, and a second pull adds only the quarters no earlier pull holds.

### pulled_split
Grain: one row per ticker per split a splits pull answered over its span.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `ex_date` | TEXT | the first session trading on the new basis |
| `new_shares` | TEXT | decimal in code, the shares one block of old shares became |
| `old_shares` | TEXT | decimal in code, the old shares in that block |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `ticker`, `ex_date`.

**The splits a session's close is put on a count's basis by, read by no night but for the share check's split days.** From the operator's answer of 2026-11-17 the night's share check and the Run page read each split's day beside the split events', the only steps in a stock's closes the check takes for a split (see: A split is read only where a split table holds it and the closes step by it, and a step no table holds is listed and never read). The operator's `history-pull --splits --from <date>` asks the per-name splits endpoint once for every name the index held over the span and stores each split from the date to the night it ran, a ratio kept as its two numbers rather than as their quotient, which a split of one for three would round. The provider files a spin-off's and a merger's price adjustment as a split too, 1,281 for 1,000 at GE HealthCare's spin-off, and they are stored as sent: a value reads a plain split as a change of shares and the rest as none, told apart by the ratio (see: A company's value on a session is the newest share count filed before it times the session's close, the two on one basis by every plain split between the count's day and the session). Removed whole with its pull, and a second pull adds only the splits no earlier pull holds.

### pulled_revenue
Grain: one row per filer per revenue concept per period per filing stating it.

| Column | Type | Notes |
|---|---|---|
| `cik` | TEXT | the filer's CIK padded to ten digits, as `pulled_company` carries it |
| `concept` | TEXT | the archive's concept the figure was filed under |
| `period_start` | TEXT | the first day of the period the figure covers |
| `period_end` | TEXT | the last day of the period |
| `accession` | TEXT | the accession number of the filing that stated it |
| `dollars` | TEXT | decimal in code, the revenue stated |
| `filed` | TEXT | the day the filing was made |
| `form` | TEXT | the filing's form, as the archive names it |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `cik`, `concept`, `period_start`, `period_end`, `accession`.

**Every revenue figure each pulled company's filer stated, with the day it was filed, read by no night** (see: A quarter's revenue is read as first filed, a fiscal fourth quarter being the year less its first nine months). The operator's `history-pull --revenue` asks the archive once a filer for its whole facts, for the filers `pulled_company` carries, and stores every figure stated for a period under each revenue concept, a figure stated for an instant being no revenue. Keyed on the filer rather than the ticker, since two listings of one company share a filer, and on the filing, since a quarter a later filing states again as its year-earlier column or restates is a row of its own beside the one that first stated it, which is what lets a quarter be read as first filed. A concept a filer never filed under stores nothing and fails nothing. Removed whole with its pull, and a second pull adds only the figures no earlier pull holds.

### pulled_member
Grain: one row per wider index per member its answer listed today.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `MID` for the S&P 400 or `SML` for the S&P 600 |
| `ticker` | TEXT | the listing's code as the answer files it |
| `exchange` | TEXT | the listing's exchange as the answer files it |
| `name` | TEXT | the company's name as filed, null where none is |
| `sector` | TEXT | the sector as filed, null where none is |
| `industry` | TEXT | the industry as filed, null where none is |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `index_code`, `ticker`.

**Today's members of the S&P 400 and 600, survivors alone, read by no night** (see: A wider universe is tested first on today's members, and widened only where a family's edge improves even so and holds on membership as it stood). The operator's `history-pull --members --index <MID or SML>` asks that index's fundamentals once and stores each member its answer lists today. The answer carries no span of membership, so a row says only that the name is a member today, and a company that left either index before today is in neither. Every other pull given that index reads its names from these rows. The sweep history reads them as members on every session when the wider universe is asked for. Removed whole with its pull, and a second pull adds only the members no earlier pull holds.

### pulled_income
Grain: one row per ticker per quarter a companies pull answered with an income statement and the day it was filed.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `period_end` | TEXT | the last day of the quarter the income statement closes |
| `filing_date` | TEXT | the day the statement was filed |
| `net_income` | TEXT | decimal in code, the quarter's net income as filed, null where the statement states none |
| `operating_income` | TEXT | decimal in code, the quarter's operating income as filed, null where the statement states none |
| `interest_expense` | TEXT | decimal in code, the quarter's interest expense as filed, with the sign the provider files it under, null where the statement states none |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `ticker`, `period_end`.

**Each company's quarterly income as its filer filed it, read by no night** (see: The 400 and 600 rules start provisional with liquidity floors and a profit gate before any testing). From 15.2 the companies pull stores each quarter of the income statements the same answer carries beside its balance sheets, at no request of its own. The S&P 400's and 600's profit gate sums the net income of the four newest quarters filed before a session, and their coverage reads the operating income against the interest expense of the same four, so a sweep reads each as it stood. A statement carrying no filing date cannot be read as it stood and stores no row; the pull counts them on its row. Removed whole with its pull, and a second pull adds only the quarters no earlier pull holds.

### pulled_snapshot
Grain: one row per wider index per quarter end its fund filed its holdings for.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `MID` for the S&P 400's fund, IJH, and `SML` for the S&P 600's, IJR |
| `period` | TEXT | the quarter end the filing's holdings are as of |
| `accession` | TEXT | the filing's accession number at the SEC, an N-PORT or, for the quarter ends 2018-12-31 and 2019-03-31, the N-Q and the annual report carrying the fund's schedule |
| `filed` | TEXT | the day the filing was filed |
| `holdings` | INTEGER | every holding the filing lists |
| `equity` | INTEGER | the holdings of common stock among them, each a row of `pulled_holding` |
| `pull` | TEXT | the run id of the pull that wrote the row |

Primary key: `index_code`, `period`.

### pulled_holding
Grain: one row per wider index per quarter end per holding of common stock its fund filed, keyed by the holding's ISIN, its CUSIP where it carries no ISIN, or its name where it carries neither.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | as `pulled_snapshot` |
| `period` | TEXT | as `pulled_snapshot` |
| `holding` | TEXT | the key the holding is stored under |
| `name` | TEXT | the holding's name as the fund filed it |
| `cusip` | TEXT | null where the fund filed none, as a schedule before the first N-PORT files none |
| `isin` | TEXT | the ISIN filed, or the one the CUSIP makes, null where neither is filed |
| `ticker` | TEXT | the provider's code the holding matched, null where it matched none; matched again by a later pull reading the quarter |
| `matched_by` | TEXT | `isin`, `name`, `held`, `carried` or `figi`, `held` for a code its fund held by ISIN within a year and, from 17.1, `carried` for a schedule's holding carrying the next coded quarter's code and `figi` for a ticker OpenFIGI mapped its identifier to, null where it matched none; matched again with `ticker` |
| `pull` | TEXT | the run id of the pull that wrote the row, kept when a later pull matches it again |
| `shares` | TEXT | from 17.1, the shares the fund filed, as filed; null on a row stored before and not yet matched again, or where the filing states none |
| `value_usd` | TEXT | decimal in code, from 17.1, the holding's value in dollars as filed, named for the N-PORT's own element; the value a share is this over `shares`; null as `shares` |

Primary key: `index_code`, `period`, `holding`.

**The S&P 400's and 600's funds' quarter-end holdings, read by no night** (see: Membership as it stood is rebuilt from the funds' quarterly holdings filed with the SEC, matched by ISIN and then by name). From 15.3 the holdings pull reads each fund's public quarter-end filings at the SEC, the 28 from the quarter to 2019-09-30, the N-Q for the quarter to 2018-12-31 and the annual report for the year to 2019-03-31, whose schedules name each holding with no identifier (see: The funds' holdings before their first public N-PORT are read from their N-Q of 2018-12-31 and their annual report of 2019-03-31), and the provider's listed and delisted US symbols, and stores every holding of common stock with the code it matched: by its ISIN first, which names one security however its ticker was later reused, then by its name with the corporate suffixes taken out, the provider's names first and then the names the funds' own filings carry beside an ISIN, both funds' alike, a name match kept only where its code traded in the six days to the quarter's end at a close the fund's value a share stands within 5 per cent of, read off a pulled bar or, where none is pulled, off the provider's own daily prices for those days, and a name nothing matched read again against the symbols sharing its first word and half its words (see: A holding matched by name is kept only where its code traded at the quarter's end); every code a holding matched kept only where its closes move in step with the fund's values a share over the quarters it matched, the holding's codes by name read in place of one that does not and each held to the level at every quarter end it is read at or to one ratio across them (see: A holding's code is kept only where its closes move in step with the fund's values a share, and a match by name is held to the level at each quarter end as well), from 17.1 a holding still matched to none whose identifier the symbol lists carry under no code mapped through OpenFIGI to the tickers it traded under, each read under the same checks and stored under `figi` where it holds (see: A holding the symbol lists carry under no code is mapped to the tickers it traded under through OpenFIGI, each held to the checks a name's code is), a holding still matched to none at two quarters or more read against the codes its fund held by ISIN within a year, a code it held by ISIN as another holding at one of this holding's quarter ends left out (see: A renamed company is matched to a code its fund held by ISIN within a year where its close equals the value a share to the cent at two quarter ends) (see: A code the fund held by ISIN beside a holding at one quarter end is another holding and never that holding renamed), and from 17.1 a holding of the N-Q or the annual report still matched to none carrying the code the next coded quarter's holding of the identical name matched under the key `carried` (see: A holding of a schedule filed with no identifier carries the code the next coded quarter's holding of the identical name matched, where the closes move in step across them); and a holding matched by none stored with no code and named on the pull's row. From 17.1 each holding carries its shares and its value as the filing states them, as text, from which the fund's value a share is read; a row stored before 17.1 holds none until a pull matches its quarter again. The sweeps read membership as it stood off these rows, a name a member from the first snapshot holding it to the last, and every other pull of a wider index asks for each code a snapshot matched beside the members today. Removed whole with its pull. A second pull adds the quarters no earlier pull holds and matches the holdings of the others again, updating a row's code and key where the rule as it stands reads another and its shares and value where none were stored, so a pull is never removed to be matched again.

### indicator
Grain: one row per ticker, session and indicator name.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | |
| `name` | TEXT | `sma20`, `sma50`, `sma200`, `rsi14`, `macd`, `macd_signal`, `macd_hist`, `atr14`, `vol_avg20`, `vol_avg50` |
| `value` | REAL | null when not available |
| `bar_count` | INTEGER | how many bars the value was computed from; the reason a null is legible |

Primary key: `ticker`, `session_date`, `name`.

`bar_count` is a column rather than a note because an average of sixty bars labelled two hundred day is a lie, and the only way to see it later is to have stored what it was computed over.

### chart_average
Grain: one row per ticker and average the chart draws.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `name` | TEXT | `sma20`, `sma50` or `sma200`, held by a check |
| `night` | TEXT | the session date of the night that wrote the row |
| `sessions` | TEXT | a JSON list of pairs, each a stored session and the average's value on it, for the sessions the `indicator` rows leave null and the warm-up fills; empty where there is no warm-up |
| `pull` | TEXT | the pull the warm-up was read from, null where none was |
| `reason` | TEXT | why no warm-up was read, null where one was |

Primary key: `ticker`, `name`.

The chart's averages over the sessions the `indicator` rows leave empty, computed by the chart averages step over each name's sessions before its first stored bar from `pulled_bar`, at the bar store's scale, and the stored year (see: The chart's averages are read over the sessions before the store's year from the pulled history at the store's scale, by a step whose figures only the name and chart pages draw). Each night replaces a name's rows whole, and a name the bar store no longer holds keeps none. The values sit in one list a row because the chart is their one reader and draws them a name at a time; no rule, level, listing, gate or card reads this table.

### earnings_move
Grain: one row per ticker.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `night` | TEXT | the newest session the name's stored year holds, which the row was read through and the name's plan is dated by |
| `prints` | INTEGER | the prints the move was read over |
| `unread` | INTEGER | the prints left out: a session the prices did not reach, or one the pull read across a hole or a stray |
| `first_print` | TEXT | the oldest print read, null where none was |
| `median_move` | REAL | a statistic and never a price: the median size of the reactions in per cent, null where no print was read |
| `pull` | TEXT | the pull the older prints were read off, null where none was |
| `reason` | TEXT | why no pull was read, null where one was |

Primary key: `ticker`.

Each name's typical earnings move, read by the chart averages step's page history reader after the chart's averages over every print the calendar and `pulled_earnings` file, each read off `bar` where the stored year reaches it and off `pulled_bar` otherwise, from the newest pull holding the name's first stored session (see: A stock's typical earnings move is the median size of its reaction over every print the store holds, read through the history pulled before its year). It is stated on the page over four prints or more, and the row is written whatever the count, so a name holding fewer says how many. Each night replaces every name's row in one write after every name is read, so a reader that cannot finish leaves the rows an earlier night wrote; a name whose stored year holds a gap and a name the bar store no longer holds keep none. The name page reads it on its newest night alone; no rule, level, listing, gate or card reads this table.

### long_view
Grain: one row per ticker.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `night` | TEXT | the newest session the name's stored year holds, which the row was read through and the name's plan is dated by |
| `closes` | TEXT | a JSON list of pairs, each a calendar month's last session held and its close at the bar store's scale, a price written as text, oldest first |
| `pull` | TEXT | the pull the months before the stored year were read from, null where none was |
| `ratio` | TEXT | decimal in code: the stored close over the pulled close on the name's first stored session, which brought the pulled months to the bar store's scale; null where no pull was read |
| `reason` | TEXT | why no pull was read, null where one was |

Primary key: `ticker`.

Each name's month-end closes over the history pulled before the store's year and the stored year, read by the page history reader beside the typical earnings move from the same pull, the pulled months multiplied by `ratio` and given the shape every price this system writes has (see: The long view draws the month-end closes over the pulled history at the bar store's scale with the plan's levels on the same prices). It is written and kept as `earnings_move` is, a name's row replaced in the same write, and read by the name page on its newest night alone, where the plan's levels are drawn across it only when the plan's night is the row's; no rule, level, listing, gate or card reads this table.

### swing
Grain: one row per ticker, session and direction.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the session that is the peak or trough |
| `direction` | TEXT | `high` or `low` |
| `price` | TEXT | decimal |
| `confirmed_on` | TEXT | date the lookback completed |

Primary key: `ticker`, `session_date`, `direction`.

`confirmed_on` exists because a swing is not knowable on its own day. A component reading swings as of a date must not see one confirmed later.

### volume_profile
Grain: one row per ticker, as-of date and price band.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `as_of` | TEXT | date |
| `band_low`, `band_high` | TEXT | decimal |
| `share_count` | INTEGER | shares traded in this band over the window |
| `share_of_period` | REAL | fraction of the window's total volume |

Primary key: `ticker`, `as_of`, `band_low`.

### level
Grain: one row per ticker, as-of date and band.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `as_of` | TEXT | date |
| `low_edge`, `high_edge` | TEXT | decimal |
| `role` | TEXT | `support` or `resistance` |
| `immediate` | INTEGER | 1 for the nearest band on its side |
| `strength` | INTEGER | |
| `has_non_average_anchor` | INTEGER | 1 when a member is something other than a moving average |
| `members` | TEXT | JSON: each member's source, kind, price and date |

Primary key: `ticker`, `as_of`, `low_edge`.

`has_non_average_anchor` is a stored column rather than a derived one because the ladder builder reads it on every band and a short moving average follows the price, so a band anchored only on one sits at the price about half the time.

A band set stored before member sources were written carries none, and it is kept as written. The rule version scorer does not read a source off a kind, since two sources can write the same word, so a version that reads members is skipped over such a set and counted on the step's run log row.

### ladder
Grain: one row per ticker per as-of date, **for every index member and not only the names carrying a plan**.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `as_of` | TEXT | date |
| `trend_state` | TEXT | `uptrend`, `downtrend`, `range`, or `not_classified` |
| `plan` | TEXT | JSON: tranches, stops, invalidation, exits, event setups, arithmetic, and where there are none, the reason there are none |

Primary key: `ticker`, `as_of`.

**A row is written for every member every night** (see: A ladder row is written for every index member every night). A name in a downtrend, a name whose only support band is anchored on a moving average, and a name whose trend could not be classified all get a row whose `plan` states why it is empty. An absent row says nothing, and the trend-changed condition compares tonight's label against last night's, so a name with no row on the night its band went ineligible has no yesterday for the transition that changes the whole plan.

**`trend_state` carries a fourth value** (see: The trend state is read from the averages and the last two swings, and a name that cannot be classified says so). `not_classified` is a name with fewer than 200 bars, so no long average, or with fewer than two swings of the kind the rule reads. It is a stored value rather than a default to `range` for the reason `indicator.bar_count` exists: a label decides whether a plan exists, and a label over inputs nobody had is a figure over a population that was not measured. The reason sits in `plan` beside the reason a plan is empty, because both answer the same question a reader asks of an empty plan section.

### move
Grain: one row per ticker and session selected as a large move.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | |
| `sessions` | INTEGER | how many sessions the move spans, 1 for a single day |
| `change_pct` | REAL | |
| `rank` | INTEGER | position within the window by absolute size |
| `group_kind` | TEXT | `industry` or `sector`, the group the move is read against; null on a row written before 11.5 |
| `group_name` | TEXT | the GICS industry or sector the name's newest company fetch made before the night files; null where it files neither |
| `group_members` | INTEGER | how many other members the group holds on the session, the name never among them |
| `group_counted` | INTEGER | how many of them held a close on both of the move's sessions |
| `group_median` | REAL | the median of those members' moves over the same sessions, in per cent; null where none held both closes |

Primary key: `ticker`, `session_date`.

**The group columns are the annotator's, written with the move they sit beside.** The group is the industry where at least five other members share it on the night's session and the sector otherwise, read among the members the membership holds on the session by the GICS industry and sector each one's newest `company` row fetched before the night started files, both from that one row, so the annotator reads the membership, the companies and the bars (see: A name's group is its industry where at least five other members share it on the session, and its sector otherwise, and every surface that uses it says which and how many) (see: A large move is shown beside its group's median move over the same sessions). From the second 15.1 correction of 2026-10-21 every member of every index is read so, whatever its membership row names (see: Every member is named and grouped by the GICS industry and sector its company fetch files).

**`sessions` is what makes the catalogue row true, and it was added at 5.0.** The annotator selects the largest single-day and multi-day moves of the stored year, and a table keyed on one session with no span could carry only the first of those. `session_date` is the session the move ended on, so a five-day run and a one-day gap on the same date are one row and the longer span wins, which is the reading that keeps the primary key.

The cause of each move is not stored here. Research's is a researched claim and lives in `research_section` with its source; where none is written, the name page takes it from the labelled stories in `news_label`, the reactions in `earnings_reaction` and the filings in `filed_fact` inside the move, by one function in the core (see: A move's cause is research's where written, then the labelled news inside it and then the filings dated inside it).

### peer_reading
Grain: one row per ticker, the newest night's.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the name's newest stored session, which the readings are taken at |
| `group_kind` | TEXT | `industry` or `sector`, the group the name's moves are read against |
| `group_name` | TEXT | the GICS industry or sector the name's newest company fetch made before the night files; null where it files neither |
| `year_high` | TEXT | decimal in code: the highest high among the bars the store holds for the name |
| `below_high_pct` | REAL | how far the newest close sits below `year_high`, in per cent of it |
| `return_pct` | REAL | the newest close against the close sixty sessions before it, in per cent; null where the name holds fewer bars than that and the one it is measured from |
| `bars` | INTEGER | how many bars both readings were read over |
| `peers` | TEXT | JSON: the members of the group the name's peers table draws, in the order it draws them, ten at most, each with `ticker`, `sameIndustry`, `likeness`, the correlation of the two names' daily returns over the sessions both hold, null where they share fewer than sixty, and `sessions`, how many they share; null on a row written before migration 49 |

Primary key: `ticker`.

**The move annotator writes it over the bars it already reads for the moves, and is its own deleter** (see: Every computed table's writer is its own deleter) (see: Peers are shown by price alone, ten at most with the name's industry first and then the members whose daily moves followed it most closely). A row is replaced every night rather than kept by night, so a name's page for an earlier night says the readings are the newest night's and draws none. The annotator deletes the row of a name the gap stop withheld that night and of a name holding no bars, since a row left standing would be read beside a close it was not taken at. Nothing reads it but the peers table: no reason, gate, plan or candidate evaluator.

### earnings_reaction
Grain: one row per ticker and print over the calendar's year behind.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `report_date` | TEXT | the day the print was reported |
| `timing` | TEXT | `before`, `after` or `unstated`, as the calendar holds it |
| `reaction_session` | TEXT | the session the earnings rule takes for the print |
| `estimate` | TEXT | the estimate as the provider sent it; null where it filed none |
| `actual` | TEXT | the actual as the provider sent it; null where it filed none |
| `surprise_pct` | REAL | the provider's surprise, in per cent; null beside no estimate |
| `move_pct` | REAL | the reaction session's close against the close before it, in per cent |

Primary key: `ticker`, `report_date`.

**The move annotator writes it from the calendar and the stored bars, and is its own deleter** (see: Every computed table's writer is its own deleter) (see: Each print's reaction is read from the nightly calendar and the stored bars, and the earnings drift is the one rule that reads it). A print's session is the one the earnings rule takes for it, read by calling the rule's own function one print at a time, so no source a rule version pins is edited to share the reading. A print whose session the stored bars do not reach, or whose session has no stored close before it, is left out and counted on the run log rather than read off a session the store does not hold, which is how the retention drops a print with its bars. The annotator writes the whole set again every night and deletes the prints a name no longer holds, and the rows of a name the gap stop withheld or that holds no bars. A print with no filed estimate keeps its actual and carries no surprise, so it is never read as having met an estimate. The name page draws it, the facts assembler quotes it, and the family evaluator reads each name's newest print for the earnings drift; no reason, no gate of the swing filter, no plan and no candidate evaluator reads it.

### swing_reading
Grain: one row per ticker and night, **for every index member on the night and not only the names it could read**.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the night, being the newest session any name holds |
| `bars` | INTEGER | how many bars the readings were read over |
| `return_short` | REAL | tonight's close against the close 63 sessions before it, in per cent; null where the name holds too few bars |
| `return_long` | REAL | the same over 126 sessions |
| `place_short` | REAL | the share of the other members read tonight whose 63-session return is strictly lower, one sharing it counting half; null where the name has no such return or no other member has one |
| `place_long` | REAL | the same over 126 sessions |
| `strength` | REAL | the mean of the two places, and null where either is |
| `recent_high` | TEXT | decimal in code: the highest high of the 20 sessions ending tonight; null where the name holds fewer |
| `high_session` | TEXT | the newest of those sessions making that high |
| `pullback_sessions` | INTEGER | how many sessions have traded since the high's session, 0 where it was made tonight |
| `depth` | REAL | how far tonight's close sits below `recent_high`, in tonight's typical daily moves; null where the night holds no typical move |
| `dry_up` | REAL | the median volume of the sessions since the high's session against the fifty-day average; null where the high was made tonight or the night holds no average |
| `tightness` | REAL | the mean true range of the last 10 sessions against the mean of the last 50; null where the name holds too few sessions |
| `note` | TEXT | why a member was read over nothing: no bar stored, no bar for the night with the last session it holds, or a gap in its stored series with the gap's date; null where it was read |

Primary key: `ticker`, `session_date`.

**The swing reader writes it for every member every night and is its own deleter** (see: Every computed table's writer is its own deleter). A night run again replaces its own set whole, and the rows fall out one year back from the newest stored session as every computed table's do. A member the night reads nothing for keeps its row with the reason, for the reason the listing row does: a gate whose reading is absent says why rather than finding no row. The places are read among the members read that night, so a name with no return and a name the night could not read are in no one's population.

### market_reading
Grain: one row per night.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the night |
| `members` | INTEGER | the index's members on the night |
| `counted` | INTEGER | the members read that night holding a 200-day average |
| `above` | INTEGER | how many of them close above it |
| `breadth` | REAL | `above` over `counted`; null where `counted` is under half of `members` |
| `counted_context` | INTEGER | the same over the 50-day average |
| `above_context` | INTEGER | |
| `breadth_context` | REAL | context only, and nothing reads it for a decision |
| `volume_counted` | INTEGER | the members read that night trading some volume and holding a fifty-day average above nought |
| `median_volume_ratio` | REAL | the median of their volume against that average, and null over none |

Primary key: `session_date`.

**The swing reader writes it and is its own deleter** (see: Every computed table's writer is its own deleter), dropping a night one year back from the newest stored session as it drops the name rows. What a night's breadth decided is kept on the gate rows the filter writes from 12.2, which are kept forever.

### gate_result
Grain: one row per index member per night.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the night |
| `version` | TEXT | the open filter version the night ran under, or `none` where none was open and it ran on section 17's proposed values, or `replayed` on a session before the filter's first stored night whose results `FilterHistory` replayed under the open version's settings, which the trigger's arrival reads and nothing else does, and which `FilterHistory` removes on the operator's command once no night can read them |
| `code` | TEXT | the pin of the filter's code the row was written by |
| `market` | INTEGER | 1 where the market gate passed |
| `trend` | INTEGER | 1 where the trend and strength gate passed |
| `setup` | INTEGER | 1 where a setup passed |
| `family` | TEXT | `pullback` or `breakout`, null where no setup passed |
| `trigger_pass` | INTEGER | 1 where the trigger passed, which for a pullback is its event arriving inside the window the settings name: tonight or a session before whose own stored result shows the event, with none on the session before that one |
| `trigger_event` | INTEGER | 1 where the pullback's trigger event happened tonight, 0 where it did not, null where the night's bars cannot say |
| `trade` | INTEGER | 1 where the trade gate passed on the plan the settings name |
| `ladder_reward_to_risk` | REAL | the ladder's first tranche's reward to risk as the listing kept it, null where it computes none |
| `ladder_stop_moves` | REAL | how far that tranche's stop sits below its entry in typical moves |
| `swing_entry` | TEXT | the swing trade's entry, the night's close, which both swing plans enter at |
| `swing_stop` | TEXT | the swing trade at the nearest bands: its stop, the setup band's low edge |
| `swing_target` | TEXT | its target, the lowest low edge of a band above the close |
| `swing_reward_to_risk` | REAL | |
| `swing_stop_moves` | REAL | |
| `exclusions` | TEXT | JSON: the exclusions that apply, empty where none does |
| `passed` | INTEGER | 1 where every gate passed and no exclusion applies |
| `rank` | INTEGER | the place among the names passing, null for every other |
| `strength` | REAL | the mean of the two places the ranking reads |
| `band_strength` | INTEGER | the setup band's strength, the ranking's third key |
| `gates` | TEXT | JSON: the five gates' answers, each with its reason and values, and the notes on what could not be counted |
| `shadow` | TEXT | JSON: from 12.5, each swing family candidate standing when the night started, whether it fired with each gate's answer, the market read or not, the exclusions and the session it arrived on, from 21.4 the business state the candidate read and, where it read it off the SEC's facts, the source it read it from, and the candidates the night could not evaluate with why; null on a row written before it or with no family standing |
| `clear_stop` | TEXT | from migration 47, section 10's plan for the swing trade, entered at `swing_entry`: its stop, the setup band's low edge, or the next support band's beneath it where that is less than a typical move below the close; null where no stop is placed and on a row written before the column (see: A swing filter row carries both swing plans, each scored from the night's close, and a candidate's setups are scored on the plan its own trade gate reads) |
| `clear_target` | TEXT | its target, the lowest low edge of a band two typical moves or more above the close, null where none sits there |
| `clear_reward_to_risk` | REAL | null where either is |
| `clear_stop_moves` | REAL | how far its stop sits below the close in typical moves, wherever a stop is placed |

Primary key: `(ticker, session_date)`.

**The swing filter writes it and is its own deleter** (see: Every computed table's writer is its own deleter), and its only delete is a night run again replacing its own rows. `FilterHistory` deletes only the replayed rows it wrote, on the operator's command, for sessions no night can read any longer, and never a night's own row (see: The swing filter's results are replayed for the sessions before its first stored night for the trigger's arrival alone, and removed once no night can read them). Nothing is dropped by age: a gate's near misses are read over the years the edge clock needs, and the readings behind a row are dropped after one.

### filter_version
Grain: one row per version of the swing filter's settings.

| Column | Type | Notes |
|---|---|---|
| `version` | TEXT | the version's name, its place in the order the versions were opened, 1 for the first |
| `settings` | TEXT | JSON: every threshold the gates read and the trade gate's input, each named |
| `opened_at` | TEXT | UTC instant |
| `closed_at` | TEXT | UTC instant, null while the version is open |
| `evidence` | TEXT | the figures it was opened on |

Primary key: `version`.

**The shape command writes it and is its only writer** (see: The shape clock proposes moves tested like any proposal, and an approved move opens the next filter version restarting the live filter's record): an acceptance, of settings the operator rules or, before 17.14, of a proposal, and from 17.14 a shape move approved on the Loop page that the apply step opens through the command at the start of the night's swing filter step, closes the open row and inserts the next at one instant, and nothing deletes a version. The swing filter reads the open row and, where none is open, runs on section 17's proposed values and says so on every row.

### shape_proposal
Grain: one row per proposal the shape proposer writes.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the proposal's number, which the command takes |
| `proposed_at` | TEXT | UTC instant |
| `session_date` | TEXT | the night whose run crossed the trigger |
| `version` | TEXT | the filter version whose ordinary nights it read |
| `ordinary` | INTEGER | how many ordinary nights it read |
| `current_settings` | TEXT | JSON: the settings the version held, each named |
| `settings` | TEXT | JSON: the settings proposed, each named |
| `levers` | TEXT | JSON: each gate's setting, the value held and the one proposed, none where no value in the range reaches the band or the gate has no threshold, its median count under each, and its band |
| `list_now` | REAL | the list's median over the ordinary nights under the settings held, null over none |
| `list_proposed` | REAL | the same under the settings proposed |
| `findings` | TEXT | JSON: each gate no value in its range brings inside its band, in words |
| `decision` | TEXT | `accepted` or `rejected`, null until the command takes one |
| `decided_at` | TEXT | UTC instant, null until then |
| `reason` | TEXT | a rejection's reason, null otherwise |
| `opened` | TEXT | the version an acceptance opened, null otherwise |

Primary key: `id`.

**The shape proposer inserts it and the shape command writes its decision** (see: The shape clock proposes moves tested like any proposal, and an approved move opens the next filter version restarting the live filter's record). The proposer writes one row a version once sixty ordinary nights are stored under it, and after a rejection the next once sixty more are; the command writes `decision`, `decided_at`, `reason` and `opened` on a row with no decision and nothing else on it, from 17.14 a rejection alone, since a proposal's moves are approved on the Loop page and the tester tests the newest undecided row for the open version, and nothing deletes one.

### listing
Grain: one row per ticker per night, **for every index member and not only the listed ones**.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | |
| `reasons` | TEXT | JSON: each of the six reasons with fired true or false and the values that made it so. From the 5.4 correction earnings soon's values carry `next dated event` and breakout on volume's carry `previous close`, and a row without them was written before it (see: Sessions to a dated event are counted on the exchange calendar and never on stored bars). A member the night evaluates over nothing, having no bar for the session, a gap in its stored series or no bar stored at all, fires nothing, and its earnings soon carries the date the calendar holds on or after the row's session with `not counted` and the reason in place of the count (see: A member the night evaluates over nothing keeps the dated event the calendar holds and says no count was made) |
| `fired_count` | INTEGER | how many of the six reasons fired on the row, counted from `reasons` |
| `plan_at_listing` | TEXT | JSON: the entry zone, stop and first traded target as they stood that night |
| `shadow_reasons` | TEXT | JSON: `candidates`, each registered candidate the night evaluated with whether it fired and the values that made it so, and `skipped`, each registered candidate the night could not evaluate with the reason. Written for every member on every night exactly as `reasons` is, and drawn on no screen (see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look). A row written before 8.4 carries an empty `candidates` and a `note` naming the checkpoint the register was then due at, in place of `skipped` |
| `band_strength` | INTEGER | the highest strength of any band the night stored for the name on the row's session, and 0 where it stored none, which a stale or gapped member's session never holds; null on a row written before 10.1. What the order tonight's list is compared against reads, kept here because the bands are dropped a year back and the listing is kept (see: A listing records the band strength the old order read, and the three orders are compared over the nights that recorded it) |

Primary key: `ticker`, `session_date`.

**`shadow_reasons` carries two lists and not one, from 8.4.** A candidate that did not fire and a candidate nothing evaluated are opposite statements: the first is a measurement and the second is a hole in one. Folding the second into the first is how a record of having skipped a name-night stops existing, and the correction later divides by a family whose members are assumed to have been scored throughout. So a candidate the night could not evaluate is written into `skipped` with its reason rather than being absent. Only a candidate whose evaluator the code does not carry, or whose evaluator's version has moved, is named as a failure on the listings stage's run log row, once; a name with no bar for the session, a name whose stored series has a gap, and a reading not available are skips of that name-night alone, counted by cause on the same row and failing nothing (see: Only a missing or moved evaluator fails the shadow column, and a name-night without the readings is a counted skip).

**`plan_at_listing` is the column the improvement loop rests on.** Bars can be replayed and the plan cannot, because by the time a verdict is possible the rules may have changed and recomputing would score old listings under new ones. It is written by a component that is already running and it is the difference between the loop being a feature and being a wait.

About 125,000 rows a year at index size. Kept forever.

### list_rule
Grain: one row per session a night's swing filter drew the list for.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the session the list was drawn for, the newest any name holds on the night that drew it |
| `rule` | TEXT | `filter`, the swing filter; `reasons` is the rule an evening holding no row was drawn by, and the column allows it so the rule is one word wherever it is read |

Primary key: `session_date`.

**The night close writes it and is its only writer, from the swing filter's step** (see: Tonight's list is the swing filter's with improving businesses drawn first, and an evening is listed and ordered by the rule that listed it). Once the swing filter has stored its rows for the night's session, the night records that session as listed by the filter, before any later step can stop the night, and only where the filter stored rows for it. A night run again over a session records it again, and the session is then listed by the rule of the night that drew it last. An evening holding no row was listed by any of the six reasons firing, which is every evening before the switch, so every surface reading a listing reads this table beside it and names the rule. Nothing deletes a row.

### family_result
Grain: one row per session, member and setup family but the pullback.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the session the member was evaluated for, the newest any name holds on the night |
| `ticker` | TEXT | |
| `family` | TEXT | the family, by the word it is stored under |
| `passed` | INTEGER | 1 where every gate passed and no exclusion applies, 0 otherwise |
| `missed` | INTEGER | how many of the family's gates the member did not pass, which a name close to a buy point is counted by |
| `place` | INTEGER | the place among the names the family passed that night, in the family's own order, null for every other |
| `entry` | TEXT | the price the trade is bought at, the night's close, null where the member holds no bar for the night |
| `stop` | TEXT | the trade's stop as the night placed it, the first level of a stop that trails; null where none could be placed |
| `target` | TEXT | the trade's target, null for a family that trails its stop and names none |
| `order_by` | REAL | the figure the family's order reads, largest first: a breakout's volume against its average, an earnings drift's surprise, a sector leader's sector rank, negated so the first sector sorts first, its own return then deciding among the leaders of one sector; null where the family reads none for the member |
| `exclusions` | TEXT | JSON: the exclusions the member's series carries, a gap or a suspect series as the swing filter stored them, and from 17.13 the words that the family's approved setting adds a condition or a score floor it fails, empty where none does |
| `gates` | TEXT | JSON: the family's gates in order, each with whether it passed, its reason and the values that decided it, the first of them the market gate the swing filter stored that night |
| `shadow` | TEXT | JSON: each candidate registered under the row's family and standing when the night started, with whether it fired at its own settings and the values that decided it, among them the buy, the stop, the target, the figures the family's order reads and the night's typical move; and each one skipped with why; null where none of the family stands registered (see: A registered family rule is evaluated every night at its own settings and keeps its own list, its trades stored with their benchmark when they end) |

| `exit` | INTEGER | from 17.13, the exit of the menu an approved setting names for the family, on a passed row alone, which the filler walks the pick's trade under; null under the family's own exit and on a row written before it (see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine) |
| `risk_moves` | REAL | from 17.13, the stop's distance under the buy in the night's typical moves, beside an exit alone, which a trail of the menu is counted in; null otherwise |

Primary key: `session_date`, `ticker`, `family`.

**The family evaluator writes it in the swing filter's step and is its own deleter** (see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night) (see: Every computed table's writer is its own deleter). After the swing filter has stored its rows, it evaluates every member the filter evaluated under each family but the pullback, whose answers are the filter's own `gate_result` rows, and stores every answer, the ones that did not pass included, since a card that lists nothing says how far the members got and a name one gate short is drawn as close to a buy point. The market gate on each row is the one answer the filter stored for the night, so no family passes a member on a night it closed (see: The market check closes every swing family's list together but the short-term dip's, and the sector heavyweights read none). A night run again replaces its own rows whole. A row that passed is a trade its family's record counts and is kept; a row that did not is deleted once its session is older than the oldest bar the store holds, since nothing reads a near miss whose bars are gone.

**A passed row's trade is scored on `forward_return` under its family's horizon,** from the night's close: a breakout's under `breakout`, sold on its trailing stop (see: A breakout is a close above the year's high on heavy volume after its ranges narrowed, sold on a trailing stop with no target), and an earnings drift's under `drift`, to its target, its stop or its cap as a setup is (see: The earnings drift buys a beat with a strong reaction within five sessions, stopped under the reaction session's low). A sector leader's row, stored on a night before the sector leaders became a variant of the pullback, holds the pullback's plan as the swing filter's row stored it, and its trade is scored on that `gate_result` row, under the horizon of the plan its night's filter version read, so no outcome row is written for it here (see: The sector leaders are a variant of the pullback's starting point and not a family of their own). The prices here keep the scale the series had on the night, as a setup's plan does. From 17.13 a row carrying an `exit` is walked under that exit of the menu instead, from the night's close with its stop and its target or trail, a win at its target, a loss or trailed at a close under its stop and unresolved at the exit's time or its cap; and a member the family's own rule passed that the stored setting's hooks leave off carries their words among its `exclusions` and is no pick (see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine).

### family_night
Grain: one row per session the setup families drew the page's list for.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the session the list was drawn for, the newest any name holds on the night that drew it |
| `families` | TEXT | JSON: the families on the page that night, by the word each is stored under, in the page's order |

Primary key: `session_date`.

**The family lister writes it in the swing filter's step and is its own deleter** (see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night) (see: Every computed table's writer is its own deleter). It records each session it draws whether or not any family passed a stock on it, so a session the families drew and listed nothing on is told from one drawn before them: a reader of the list asks this table which rule drew a session's list, and where it holds no row reads the list as it did before the families, by the swing filter's passing names on a night `list_rule` names the filter for and by the reasons before that. The families are kept by the night, so an earlier night's page is drawn with the families that night's page held whatever families have joined since. A night run again replaces its own row, and a night the swing filter stored no result for writes none.

### family_pick
Grain: one row per session, stock and family that passed it.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the session the list was drawn for |
| `ticker` | TEXT | |
| `family` | TEXT | the family that passed the stock, by the word it is stored under |
| `state` | TEXT | `listed`, the page lists the stock under this family; `under another`, it is listed tonight under a family earlier in the page's order; `open trade`, a trade a list made for it on an earlier night is still open; `past five`, the family's five places were taken |
| `place` | INTEGER | a listed row's place down the page, counted from one across every family; null on a row held back |
| `also` | TEXT | JSON: on a listed row, the other families the stock qualified under that night, in the page's order; an empty list on every other row |
| `held_family` | TEXT | on an `open trade` row, the family that listed the trade still open; null otherwise |
| `held_night` | TEXT | on an `open trade` row, the session that trade was listed on; null otherwise |
| `held_index` | TEXT | on an `open trade` row whose trade an S&P 400 or 600 list made, that index, `MID` or `SML`; null otherwise, the trade an S&P 500 card's, and on every row written before 15.1's second half |
| `exit` | INTEGER | from 17.14, on a pullback row, the exit of the menu the pick is walked under where an approval stored one for the S&P 500's pullback; null on every other row, on a row listed before the change and on one under the plan's own exit |

Primary key: `session_date`, `ticker`, `family`.

**The family lister writes the page's list here and is its own deleter** (see: A stock holds one trade across every swing family, and one qualifying under two is listed once under the first in the page's order). After the swing filter has stored its rows it reads the names each family passed, in that family's own order, and every trade a list made on an earlier night with what became of it, and draws the list by one rule: the families in the page's order; a stock whose trade is still open is listed by none and its row names the family and the night that listed that trade; a stock already listed tonight is not listed again; and a family lists at most five, a name past its five still listed by a later family it qualified under. So a stock holds at most one `listed` row a session, and that row's `also` carries the labels the page draws beside it. The pullback family's names are the ones `gate_result` holds as passed, improving businesses first and then the filter's own order, and its trade is the plan its night's trade gate read; another family's names are the ones `family_result` holds as passed, in the places its evaluator stored, and its trade is that row's; nothing here restates a plan. From 17.14 the pullback's names are kept and ordered by the hooks the newest `provisional_setting` row of the S&P 500's pullback states, over the night's readings, a member a condition refuses no row, and a listed row carries the exit they name (see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources). A trade's outcome is the `forward_return` row of its stock and session under its family's horizon, and a pullback row carrying an exit's under `exit`. A night run again replaces its own rows whole and touches no other night's.

### family_trade
Grain: one row per registered family rule, stock and session the rule's own list kept a trade on.

| Column | Type | Notes |
|---|---|---|
| `candidate` | TEXT | the registered rule's name, as the register holds it |
| `ticker` | TEXT | |
| `session_date` | TEXT | the session the rule listed the stock on, the trade's plan set at that close and from 19.10 bought at the next session's open, its fill in `trade_fill` |
| `family` | TEXT | the family the rule belongs to, by the word it is stored under |
| `place` | INTEGER | the trade's place on the rule's own list that night, counted from one, at most five |
| `entry` | TEXT | the price the trade is bought at, the night's close |
| `stop` | TEXT | the trade's stop as the night placed it, the first level of a stop that trails |
| `target` | TEXT | the trade's target, null for a plan that trails its stop and names none |
| `risk_moves` | REAL | the stop's distance below the buy in the night's typical moves, which the benchmark's plan is placed by; null where the night stored no typical move |
| `reward_to_risk` | REAL | the target's distance above the buy over the stop's below it, null for a trailing plan |
| `cap` | INTEGER | the sessions the trade is given, its family's |
| `ended_on` | TEXT | the session the trade ended on, a close through its stop, at its target or at its cap, or its cap's session where the stock's closes ran out before; from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day; null while it is open |
| `result` | REAL | what the trade came to in multiples of its risk; null while it is open, where the stock's closes ran out before it ended, and for one closed because its version was replaced, whose sale and result stand in its row of `trade_fill` |
| `benchmark` | REAL | the average result of the same plan entered at the close on every member the index held that night with a bar and a typical move, the stop the trade's distance in each member's own typical moves and the target its reward to risk above, or the stop trailing at that distance; null until every such trade has had its cap, and where none could be entered |
| `members` | INTEGER | how many members the benchmark averaged, null until it is written |
| `cost` | REAL | from 15.2, the round trip the trade paid in multiples of its risk at the published table, its company valued as the night's member readings read it on the listing session and read in the $1 to 2 billion band where they hold none, the sale where its result puts it; null while the trade is open or ended with no result. The result is the one the record stored and is never read after it |
| `exit` | INTEGER | from 17.5, the exit of the menu the trade and its benchmark are walked under, by its number, where the rule's registration names one; null for the rule's own exit |
| `plan` | TEXT | from 23.10, JSON: the order the plan its rule's registration states placed at the night's close, its words, its level, its window, its stop's parts and its sale, prices at the night's scale, which the trade and its benchmark are walked under; null for a rule stating no plan |

Primary key: `candidate`, `ticker`, `session_date`.

**The family recorder writes it in the swing filter's step, after the family lister, and is its own deleter** (see: A registered family rule is evaluated every night at its own settings and keeps its own list, its trades stored with their benchmark when they end). For each family candidate standing when the night started it reads the verdicts the family evaluator stored on that family's rows, the members it fired on in the family's own order, and keeps at most five, none whose trade on its own list is still open, a trade freeing its stock the night after it ends, so each rule's record counts the trades it alone would have made and is never held by another rule's (see: A stock holds one open trade on each rule's list, and it is free the night after its trade ends). From 17.5 a rule whose registration states the engines' hooks keeps the members meeting its conditions, ordered by its score, over the night's readings of the ledger's catalogue, and walks each trade and its benchmark under the exit it names, stored on the trade; a rule stating none keeps and walks as before (see: The engines' hooks are eight forms a registration states and all default off, and every source a rule pins moves only in a checkpoint that registers every rule reading it again). Each night it first walks every trade not yet ended over the closes since, at the scale the series has now, and writes where it ended and its result; and once a trade's cap has passed it writes the benchmark and how many members it averaged. Each is written once and never recomputed, because the bars and the typical moves they are read from are kept a year and a record is read over many. A night run again replaces the trades of each rule it lists that night and touches no other night's; from the 13.9 correction of 2026-10-18 it leaves as a run of the night stored them the trades of a rule it lists nothing for: one the night's rows hold no verdict of, as the shadow step gives none to a rule registered at a version the code no longer carries, one whose hooks read readings the night did not supply, and one no longer standing, each its run log row naming. The rows are never deleted otherwise: they are the record each rule's checkpoints read.

### heavyweight_night
Grain: one row per rebalance session, sector and place among the sector's largest companies.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the rebalance session |
| `sector` | TEXT | the GICS sector, as read on the session |
| `place` | INTEGER | the company's place by value in its sector, counted from one, at most ten at the setting the freeze registered |
| `ticker` | TEXT | the listing held for the company, the class that traded the more dollars over the fifty sessions to the session |
| `company` | TEXT | the company the listing belongs to: `CIK` and its filer where the provider files one, and `ticker` and the stock where not |
| `company_value` | TEXT | decimal in code, the company's value on the session, the newest count filed before it times the session's close on the count's split basis |
| `look_back` | REAL | the stock's return over the look-back to the session, null where it holds too few closes |
| `sector_return` | REAL | the sector's return over the look-back, its fund's at the setting the freeze registered and its members' mean where a setting reads that, null where none is read |
| `lead` | REAL | the stock's return less the sector's, null where either is |
| `trend` | INTEGER | 1 where the session's close is above its 50-day average and that above its 200-day, 0 otherwise |
| `leader` | INTEGER | 1 where the rule bought the stock as its sector's leader on the session, 0 otherwise |
| `beta` | REAL | the stock's beta over 251 daily returns against the index to the session, null where it or the index holds too few closes; null on a row written before 14.6 |

Primary key: `session_date`, `sector`, `place`.

**The heavyweight book writes it in the swing filter's step on each rebalance and is its own deleter** (see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need) (see: A heavyweight is bought where it leads its sector above nothing and passes the trend gate, and sold where the rule would not buy it). The page's book, at the setting the family's freeze registered (see: The sector heavyweights freeze at their sweep's proposal, the proposal's three passing neighbours registered beside them as variants). On the first night of a month it runs, and on its first night, it reads every member's company and its newest count, values each, ranks each sector's companies once a company and stores the largest with their returns, leads, trend gate and beta and which it bought; a member with no sector filed stands in no sector and one with no value in no rank, its return still in its sector's mean where the setting reads that (see: A sector's return is the mean of its members' own returns over the look-back). A rebalance reading the funds or the betas waits for the first night the store holds the night's close of every fund and of the index, and writes nothing until then; so does one on a night the store's year and the pulled history before it hold fewer closes than its readings need, and one reading no lead, or no beta where it reads one. A month counts as read where a row of it read a lead, so a month whose rows read none is read again. A night run again replaces its own session's rows and touches no other. Kept forever otherwise, the record of what each rebalance read, which the family's sweep is read against on sampled sessions.

### heavyweight_holding
Grain: one row per stock and the session the sector heavyweights bought it on.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `entered_on` | TEXT | the rebalance session it was bought on, at that close |
| `sector` | TEXT | the sector it was bought as the leader of |
| `company` | TEXT | the company the listing belongs to, as `heavyweight_night` names it |
| `entry_close` | TEXT | decimal in code, the close it was bought at |
| `growth` | REAL | its close carried over its buy's, the product of each night's close over the close of the session it was last carried to |
| `cut` | TEXT | JSON: each of the size cut it was chosen from, its ticker, its growth carried the same way and the session it was carried to |
| `through` | TEXT | the session the holding's own growth was last carried to |
| `ended_on` | TEXT | the session it was sold on, from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day, null while it is held |
| `exit_close` | TEXT | decimal in code, the close it was sold at, null while held and for one closed because its version was replaced |
| `reason` | TEXT | `no longer the leader`, `a close under its 200-day average` or `left the index`, and from 23.10's second part `a close under its stop` and `took profit`, and from 27.3h `closed because its version was replaced`, whose sale and result stand in its row of `trade_fill`, null while held |
| `result` | REAL | its growth less one at the sale, its return in percent of the buy as a fraction, null while held |
| `cut_return` | REAL | the mean of the size cut's growths less one at the sale, null while held |
| `stop` | TEXT | decimal in code, from 23.10's second part the stop under the close it was bought at, the typical daily moves its book's exit states that night; null for a holding bought before |
| `take_profit` | TEXT | decimal in code, the price it takes profit at from that close, a close at or above it selling it at that close, or half of it on a take-profit on half; null as `stop` is |
| `take_profit_from` | TEXT | where that price came from: `turned down` and the session of the swing high, `risk` and the multiple, `half` and the multiple for a take-profit on half, or `own`; null as `stop` is |
| `half_sold_on` | TEXT | from migration 148, the night its first half sold at its take-profit, its stop then standing at its buy and its result the mean of the two halves; null for a holding selling no half or none yet |
| `exit_added_on` | TEXT | from migration 148, the night a holding bought before the rules restart was given its stop and take-profit from its own buy, its card saying so; null for one bought with them |

Primary key: `ticker`, `entered_on`.

**The heavyweight book writes it in the swing filter's step, after the family recorder, and is its own deleter** (see: A heavyweight's result is the product of its daily close ratios since its buy, carried each night) (see: A heavyweight leaving the index is sold at its last session's close as a member). Every night it carries each holding's growth, and its size cut's, by tonight's closes over the closes of the session each was last carried to, both read as the store holds them tonight, ends one whose stock is no longer a member at the session it was last carried to and, where the setting reads it, one closing under its 200-day average tonight, and on a rebalance ends each the rule would not buy where the setting sells on that and buys each leader it does not hold, with the sector's largest as its size cut. It reads no market check and holds no stock back for a trade a swing family holds, nor any swing family's for it (see: The market check closes every swing family's list together but the short-term dip's, and the sector heavyweights read none) (see: A stock holds one trade across every swing family, and one qualifying under two is listed once under the first in the page's order). A night run again deletes what it bought that night, opens again what it ended that night, and writes the night again; a night for a session earlier than one it has read is read for nothing. The rows are never deleted otherwise: tonight's card draws each in percent beside its size cut's return and Paper trading's Accounts each sold one in percent with its edge after costs over its size cut (see: A sector heavyweight's trade is scored by its percent return less the equal-weighted return of the size cut it was chosen from), and each registered rule's record is read off its own book.

### heavyweight_rule_night
Grain: one row per registered heavyweights rule, rebalance session, sector and place among the sector's largest companies.

| Column | Type | Notes |
|---|---|---|
| `candidate` | TEXT | the registered rule whose book read the rebalance, by its name in the register |
| `session_date` | TEXT | the rebalance session |
| `sector` | TEXT | the GICS sector, as read on the session |
| `place` | INTEGER | the company's place by value in its sector, counted from one, at most the rule's size cut |
| `ticker` | TEXT | the listing held for the company |
| `company` | TEXT | the company the listing belongs to, as `heavyweight_night` names it |
| `company_value` | TEXT | decimal in code, the company's value on the session |
| `look_back` | REAL | the stock's return over the rule's look-back to the session, null where it holds too few closes |
| `sector_return` | REAL | the sector's return over the rule's look-back, its fund's or its members' mean as the rule reads it, null where none is read |
| `lead` | REAL | the stock's return less the sector's, null where either is |
| `trend` | INTEGER | 1 where the session's close is above its 50-day average and that above its 200-day, 0 otherwise |
| `leader` | INTEGER | 1 where the rule bought the stock as one of its sector's leaders on the session, 0 otherwise |
| `beta` | REAL | the stock's beta over 251 daily returns against the index to the session, null where it or the index holds too few closes |

Primary key: `candidate`, `session_date`, `sector`, `place`.

**The heavyweight book writes it for each registered rule's own book, in the swing filter's step on each of the rule's rebalances, and is its own deleter** (see: Each registered sector heavyweights rule keeps a book of its own beside the page's, its holdings scored in percent against their size cut). Each heavyweights rule standing registered when the night started is read as the page's book is, at its own registration's settings: its first night and each first night of its period it reads every sector's largest companies and stores them with which it bought, and a rebalance reading the funds or the betas waits for a night the store holds their closes, as one waits on a night the store's year and the pulled history before it hold fewer closes than its readings need or it reads no lead, or no beta where it reads one; a period counts as read where a row of it read a lead. A night run again replaces its own session's rows for every rule whose book it keeps that night and touches no other, from the 14.6 correction of 2026-10-18 a rule it keeps none for, registered at a version the code no longer carries, keeping its rows of the night. Kept forever otherwise, the record of what each rule's rebalances read.

### heavyweight_rule_holding
Grain: one row per registered heavyweights rule, stock and the session the rule bought it on.

| Column | Type | Notes |
|---|---|---|
| `candidate` | TEXT | the registered rule whose book holds it, by its name in the register |
| `ticker` | TEXT | |
| `entered_on` | TEXT | the rebalance session it was bought on, at that close |
| `sector` | TEXT | the sector it was bought as a leader of |
| `company` | TEXT | the company the listing belongs to, as `heavyweight_night` names it |
| `entry_close` | TEXT | decimal in code, the close it was bought at |
| `growth` | REAL | its close carried over its buy's, the product of each night's close over the close of the session it was last carried to |
| `cut` | TEXT | JSON: each of the size cut it was chosen from, its ticker, its growth carried the same way and the session it was carried to |
| `through` | TEXT | the session the holding's own growth was last carried to |
| `ended_on` | TEXT | the session it was sold on, from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day, null while it is held |
| `exit_close` | TEXT | decimal in code, the close it was sold at, null while held and for one closed because its version was replaced |
| `reason` | TEXT | `no longer the leader`, `a close under its 200-day average` or `left the index`, and from the 20.11 correction of 2026-10-20 `its rule retired`, and from 23.10's second part `a close under its stop` and `took profit`, and from 27.3h `closed because its version was replaced`, whose sale and result stand in its row of `trade_fill`, null while held |
| `result` | REAL | its growth less one at the sale, its return in percent of the buy as a fraction, null while held |
| `cut_return` | REAL | the mean of the size cut's growths less one at the sale, null while held |
| `stop` | TEXT | decimal in code, from 23.10's second part the stop under the close it was bought at, the typical daily moves its book's exit states that night; null for a holding bought before |
| `take_profit` | TEXT | decimal in code, the price it takes profit at from that close, a close at or above it selling it at that close, or half of it on a take-profit on half; null as `stop` is |
| `take_profit_from` | TEXT | where that price came from: `turned down` and the session of the swing high, `risk` and the multiple, `half` and the multiple for a take-profit on half, or `own`; null as `stop` is |
| `half_sold_on` | TEXT | from migration 148, the night its first half sold at its take-profit, its stop then standing at its buy and its result the mean of the two halves; null for a holding selling no half or none yet |

Primary key: `candidate`, `ticker`, `entered_on`.

**The heavyweight book writes it for each registered rule's own book, in the swing filter's step, and is its own deleter** (see: Each registered sector heavyweights rule keeps a book of its own beside the page's, its holdings scored in percent against their size cut). Each night it carries each of a rule's holdings and its size cut, ends the holdings the rule's exits end and buys the rule's leaders it does not hold, as `heavyweight_holding` is kept for the page's book, one holding a stock in each rule's book and none held back for another's. A night run again deletes what each rule bought that night, opens again what each ended that night, and writes the night again, from the 14.6 correction of 2026-10-18 for each rule whose book it keeps that night alone: a rule it keeps none for, registered at a version the code no longer carries, keeps its buys of the night and its sales unopened as a run of the night stored them. From the 20.11 correction of 2026-10-20 a retired rule's book sells every holding at its stock's close on the session it was retired on, its reason `its rule retired`, one whose stock holds no close that session at the close it was last carried to, and a night run again writes the sale again (see: A retired rule's open positions are ended on every index, a book's holdings sold at the close of the session it was retired on and a swing rule's trades walked to their own exits). The rows are never deleted otherwise: they are each rule's record, its holdings' edge, the result less the size cut's return, read over blocks of 63 sessions by the session each ended on, which the run page draws beside the swing families' rules'.

### index_family_night
Grain: one row per session and index the S&P 400's and 600's provisional rules were read for, from 17.8 to 21.4 the S&P 500's fundamentals-first family, and from 21.4 the S&P 500 only while a page trade of that family's stands open on it.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `MID` for the S&P 400 or `SML` for the S&P 600; `GSPC` for the S&P 500, read for the fundamentals-first family alone from 17.8 to 21.4 and from 21.4 only while a page trade of that family's stands open on it |
| `session_date` | TEXT | the session read, the newest any name holds on the night |
| `members` | INTEGER | the index's members the night read, each holding a bar on the session |
| `breadth` | REAL | the share of those members holding a close and a 200-day average whose close stood above it, null where fewer than half hold both |
| `market_open` | INTEGER | 1 where the breadth stood at or above the floor the S&P 500's filter reads, 0 otherwise, which closes the list of every swing family of the index with no freeze standing that night; from 20.11 a registered rule closes its own list on the breadth and at the floor it states (see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose) |
| `settings` | TEXT | JSON: each family's rule as the night read it, its settings, its floors and its gate, the words each card's description is written from, from 17.8 to 21.4 the fundamentals-first family's setting with its words and its cap among them, and from 20.11 `registerAt`, the UTC instant the night read the register as of, which the pages read the rules standing at (see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read) |
| `rebalanced` | INTEGER | 1 where the index's sector heavyweights read a rebalance that night, the first night of a month the book reads, 0 otherwise and always on a `GSPC` row, whose book is the S&P 500's own |
| `fault` | TEXT | null where the index's night was computed; otherwise the failure that stopped it, its type and message, the row then holding no breadth, 0 members and 0 in `market_open` and `rebalanced` |

Primary key: `index_code`, `session_date`.

**The index families write it in their step, after the S&P 500's families, and are its own deleter** (see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own). A night run again replaces its own rows. An index whose part of the night failed has its writes of the night undone and a row naming the failure written in their place, where no earlier try of the night computed one (see: A failure in the S&P 400's or 600's part of the night is caught and named, and the S&P 500's night is built regardless).

### index_family_result
Grain: one row per session, index, member and family.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index the member was read in |
| `session_date` | TEXT | the session read |
| `ticker` | TEXT | |
| `family` | TEXT | the family, by the word it is stored under |
| `passed` | INTEGER | 1 where the family's provisional rule passed the member, its floors and its gate included, 0 otherwise |
| `place` | INTEGER | the place among the members the family passed that night, in the family's own order, null for every other |
| `entry` | TEXT | the price the trade is bought at, the night's close, null on a row that did not pass |
| `stop` | TEXT | the trade's stop as the night placed it, the first level of a stop that trails, null on a row that did not pass |
| `target` | TEXT | the trade's target, null for a family that trails its stop and names none |
| `trail` | TEXT | the distance a trailing stop is held under the highest close since the buy, null for a family that names a target |
| `cap` | INTEGER | the sessions the trade is given, its family's, null on a row that did not pass |
| `order_by` | REAL | the figure the family's order reads, largest first, null where it reads none |
| `reason` | TEXT | on a row that did not pass, the first part of the rule it failed in the rule's order: the market check, no setup, the price under $5, the dollar volume under the floor or the profit check, and for the fundamentals-first family after the floors no readings read tonight or its profit check in the index's form, its revenue, margin, cash or trend check; null on a row that passed |
| `gates` | TEXT | from migration 102, JSON in the form `family_result.gates` takes: every part of the rule the member was answered on, in the rule's order, each with whether it passed, what it had where it failed and the values that decided it, the market check first with the breadth it read and its floor, then the setup read with the check open, then each part past the setup named as the rule's funnel names it; null on a row stored before the column (see: The S&P 400's and 600's nights store every part's answer for every member, the market check its own) |

Primary key: `index_code`, `session_date`, `ticker`, `family`.

**The index families write it in their step and are its own deleter** (see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own). Every member the night read gets a row under each family whether it passed or not, so a card says how far the members got and a count of members passing is read off the rows. A night run again replaces its own rows; a row that did not pass is deleted once its session is older than the oldest bar the store holds.

### index_family_pick
Grain: one row per session, index, stock and family that passed it.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index whose list the row is on |
| `session_date` | TEXT | the session the list was drawn for |
| `ticker` | TEXT | |
| `family` | TEXT | the family that passed the stock |
| `state` | TEXT | `listed`, the index's page lists the stock under this family; `under another`, it is listed tonight under a family earlier in the page's order; `open trade`, a trade a list of any index made for it on an earlier night is still open; `past five`, the family's five places were taken |
| `place` | INTEGER | a listed row's place down the index's page, counted from one across its families; null on a row held back |
| `also` | TEXT | JSON: on a listed row, the other families the stock qualified under that night in the page's order; an empty list otherwise |
| `held_index` | TEXT | on an `open trade` row, the index whose list made the trade still open, `GSPC` for the S&P 500's, a `GSPC` row's stock the S&P 500's own families listed that night among them; null otherwise |
| `held_family` | TEXT | on an `open trade` row, the family that listed the trade; null otherwise |
| `held_night` | TEXT | on an `open trade` row, the session that trade was listed on; null otherwise |

Primary key: `index_code`, `session_date`, `ticker`, `family`.

**The index families write each index's list here and are its own deleter** (see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own). The list is drawn by the S&P 500's rule within each index: the families in the page's order, a family listing at most five, a stock listed once under the first family it qualified under, and a stock whose trade on any card of any index is still open listed by none. From 17.8 a `GSPC` row is the S&P 500's fundamentals-first family's, a stock the S&P 500's own families listed that night held back as an `open trade` naming that family and that night (see: The fundamentals-first family buys an improving business in an uptrend at the pullback's buy point). A night run again replaces its own rows.

### index_family_trade
Grain: one row per index, family, stock and session the index's list kept a trade on.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index whose list kept the trade |
| `family` | TEXT | the family that listed it |
| `ticker` | TEXT | |
| `session_date` | TEXT | the session it was listed on, its plan set at that close and from 19.10 bought at the next session's open, its fill in `trade_fill` |
| `place` | INTEGER | its place down the index's page that night |
| `entry` | TEXT | the night's close it was bought at |
| `stop` | TEXT | its stop as the night placed it, the first level of a stop that trails |
| `target` | TEXT | its target, null for a trade whose stop trails |
| `trail` | TEXT | the distance its stop trails under the highest close since the buy, null for a trade with a target |
| `cap` | INTEGER | the sessions it is given |
| `ended_on` | TEXT | the session it ended on, from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day, null while it is open |
| `result` | REAL | what it came to in multiples of its risk before its cost, null while open and for one closed because its version was replaced, whose sale and result stand in its row of `trade_fill` |
| `cost` | REAL | its round trip in multiples of its risk at the published table, its company valued as the member readings read it under its index on its night and one they read none for in the $1 to 2 billion band, which the result after costs subtracts, null while open |
| `benchmark` | REAL | the average result of the same plan entered at the close on every member of the index that night, null until every such trade has had its cap |
| `members` | INTEGER | how many members the benchmark averaged, null until it is written |
| `exit` | INTEGER | from 17.9, the exit of the menu the trade and its benchmark are walked under where the setting an approval stored for its family names one; null for the family's own exit |
| `risk_moves` | REAL | from 17.9, the stop's distance under the buy in the night's typical moves, which the benchmark's plan is placed by; null on a trade kept before it, whose distance is read off its stock's bars on its night |

Primary key: `index_code`, `family`, `ticker`, `session_date`.

**The index families write it and are its own deleter** (see: A 400 or 600 trade pays the published effective spread for its size and price, and its pass tests read the edge after it). Each night they first walk every trade not yet ended over the closes since and write where it ended, its result and its cost, and once a trade's cap has passed its benchmark, the same plan entered at the close on every member of the index that night through the sweeps' own benchmark, as a registered rule's trade is given its; then they keep each listed row of tonight's lists. Until the 15.1 correction of 2026-10-09 nothing wrote the benchmark, and the trades kept before it are given theirs on the first night after it whose cap has passed. A night run again replaces the trades it kept for that night. The rows are never deleted otherwise: each index's paper accounts and its forward-return scoring read them, and from 17.9 the live alarm reads each one's edge.

### index_heavyweight_holding
Grain: one row per index, stock and the session the index's sector heavyweights bought it on.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index whose book holds it |
| `ticker` | TEXT | |
| `entered_on` | TEXT | the rebalance session it was bought on, at that close |
| `sector` | TEXT | the sector it was bought as a leader of |
| `entry_close` | TEXT | the close it was bought at |
| `growth` | REAL | its close carried over its buy's, the product of each night's close over the close of the session it was last carried to |
| `cut` | TEXT | JSON: each of the size cut it was chosen from, its ticker, its growth carried the same way and the session it was carried to |
| `through` | TEXT | the session its growth was last carried to |
| `ended_on` | TEXT | the session it was sold on, from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day, null while held |
| `exit_close` | TEXT | the close it was sold at, for a holding whose stock left the index its stock's close on the session it was last carried to as the bar table holds it, null while held and for one closed because its version was replaced |
| `reason` | TEXT | `no longer the leader`, `a close under its 200-day average` or `left the index`, and from 27.3h `closed because its version was replaced`, whose sale and result stand in its row of `trade_fill`, null while held |
| `result` | REAL | its growth less one at the sale, null while held |
| `cut_return` | REAL | the mean of the size cut's growths less one at the sale, null while held |
| `cost` | REAL | its round trip as a fraction of the buy at the published table, its company valued as the member readings read it under its index on its buy and one they read none for in the $1 to 2 billion band, null while held |
| `lead` | REAL | its return over the look-back less its sector's members' mean in the index at the rebalance that bought it, null on a holding bought before the book stored one |
| `stop` | TEXT | decimal in code, from 23.10's second part the stop under the close it was bought at, the typical daily moves its book's exit states that night, a close under it selling it at that close; null for a holding bought before |
| `take_profit` | TEXT | decimal in code, the price it takes profit at from that close, a close at or above it selling it at that close; null as `stop` is |
| `take_profit_from` | TEXT | where that price came from: `turned down` and the session of the swing high, `risk` and the multiple, or `own`; null as `stop` is |
| `exit_added_on` | TEXT | from migration 148, the night a holding bought before the rules restart was given its stop and take-profit from its own buy; null for one bought with them |

Primary key: `index_code`, `ticker`, `entered_on`.

**The index families write it for each index's book and are its own deleter** (see: The 400 and 600 each sweep two heavyweight designs and keep the stronger after costs). Each night they carry each holding and its size cut by tonight's closes, end a holding whose stock left the index at its last close as a member and one the rule's exit ends, and on the first night of a month buy each sector's leaders within the index the rule buys and do not hold, each with its lead, as the S&P 500's book is kept (see: A heavyweight leaving the index is sold at its last session's close as a member) (see: An S&P 400 or 600 heavyweights holding keeps the lead it was bought on). A night run again deletes what it bought that night, opens again what it ended that night, and writes the night again. By hand, `index-families --leavers` writes again the close and the round trip of a holding sold on leaving the index at a close other than its stock's on the session it was sold. The rows are never deleted otherwise.

### index_rule_trade
Grain: one row per registered rule of an S&P 400's or 600's swing family, stock and session the rule's own list kept a trade on.

| Column | Type | Notes |
|---|---|---|
| `candidate` | TEXT | the registered rule, by the name its registration carries |
| `index_code` | TEXT | the index the rule reads |
| `family` | TEXT | the swing family it is a rule of |
| `ticker` | TEXT | |
| `session_date` | TEXT | the session it was kept on, its plan set at that close and from 19.10 bought at the next session's open, its fill in `trade_fill` |
| `place` | INTEGER | its place on the rule's own list that night, counted from one |
| `entry` | TEXT | the night's close it was bought at |
| `stop` | TEXT | its stop as the night placed it, the first level of a stop that trails |
| `target` | TEXT | its target, null for a trade whose stop trails |
| `trail` | TEXT | the distance its stop trails under the highest close since the buy, null for a trade with a target |
| `cap` | INTEGER | the sessions it is given, the rule's hold where it states one and its family's own cap otherwise |
| `risk_moves` | REAL | the stop's distance under the buy in the night's typical moves, which its benchmark's plan is placed at |
| `reward_to_risk` | REAL | its target's distance over its stop's, null for a trade whose stop trails |
| `ended_on` | TEXT | the session it ended on, from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day, null while it is open |
| `result` | REAL | what it came to in multiples of its risk before its cost, null while open and for one closed because its version was replaced, whose sale and result stand in its row of `trade_fill` |
| `cost` | REAL | its round trip in multiples of its risk at the published table, its company valued as the member readings read it on its night, which the result after costs subtracts, null while open |
| `benchmark` | REAL | the average result of the same plan entered at the close on every member of the index that night, null until the trade's cap has passed |
| `members` | INTEGER | how many members the benchmark averaged, null until it is written |
| `exit` | INTEGER | from 17.5, the exit of the menu the trade and its benchmark are walked under, by its number, where the rule's registration names one; null for the rule's own exit |
| `plan` | TEXT | from 23.10, JSON: the order the plan its rule's registration states placed at the night's close, as `family_trade` stores it; null for a rule stating no plan |

Primary key: `candidate`, `ticker`, `session_date`.

**The index families write it for each registered rule and are its own deleter** (see: A rule of the S&P 400's or 600's swing families is registered as the family on its index and evaluated by their step alone). Each night, for each index, they first walk every trade not yet ended over its stock's closes since and write where it ended, its result and its cost, and once its cap's sessions have passed its benchmark; then each rule standing registered when the night started keeps its members passing tonight in its family's order, five at most, none whose stock it holds a trade on. From 17.5 a rule whose registration states the engines' hooks keeps those meeting its conditions, ordered by its score, over the night's readings of the ledger's catalogue, none on a night handed none, and walks its trades under the exit it names (see: The engines' hooks are eight forms a registration states and all default off, and every source a rule pins moves only in a checkpoint that registers every rule reading it again). A night run again replaces the trades of each rule it keeps a list for that night and no other night's; from the 15.5 correction of 2026-10-18 it leaves as a run of the night stored them the trades of a rule it keeps none for: one the night does not read, registered at a version the code no longer carries or at a setting its grid refuses, one whose hooks read readings the night did not supply, and every rule's on a night the index's inputs could not be read. The rows are never deleted otherwise: a rule's record on the index's Run page is its trades. **From 27.3f to 27.3k the candidate registrar wrote rows here in one case alone,** where the operator's word put another plan on a price strategy's live rule or took one back: every row the replaced version's own revision had listed was written once more, as it stood, under a paper name that version ran on under. The rows it wrote stand. From 27.3k a replaced version runs no more, so it copies none, and what the version still held is ended where it stands (see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled).

### index_heavyweight_rule_night
Grain: one row per registered sector heavyweights rule of the S&P 400 or 600 and each session its own book rebalanced on.

| Column | Type | Notes |
|---|---|---|
| `candidate` | TEXT | the registered rule, by the name its registration carries |
| `index_code` | TEXT | the index the rule reads |
| `session_date` | TEXT | the session the book rebalanced on |
| `bought` | INTEGER | the stocks it bought at the session's close |
| `sold` | INTEGER | the holdings it sold at the rebalance for no longer being bought |

Primary key: `candidate`, `session_date`.

**The index families write it for each registered heavyweights rule and are its own deleter** (see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step). A rule's last row is its last rebalance, and a rule holding none rebalances on its first night; a rebalance waiting for what its design reads writes none. A night run again deletes its own row and writes it again.

### index_heavyweight_rule_holding
Grain: one row per registered sector heavyweights rule of the S&P 400 or 600, stock and the session its own book bought it on.

| Column | Type | Notes |
|---|---|---|
| `candidate` | TEXT | the registered rule, by the name its registration carries |
| `index_code` | TEXT | the index the rule reads |
| `ticker` | TEXT | |
| `entered_on` | TEXT | the rebalance session it was bought on, at that close |
| `sector` | TEXT | the sector it was bought in, `none` for a design (b) follower filing none |
| `entry_close` | TEXT | the close it was bought at |
| `growth` | REAL | its close carried over its buy's, the product of each night's close over the close of the session it was last carried to |
| `cut` | TEXT | JSON: each of the size cut it was chosen from, design (a)'s sector's largest companies and design (b)'s sector's members in the index, its ticker, its growth carried the same way and the session it was carried to |
| `through` | TEXT | the session its growth was last carried to |
| `ended_on` | TEXT | the session it was sold on, from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day, null while held |
| `exit_close` | TEXT | the close it was sold at, for a holding whose stock left the index its stock's close on the session it was last carried to as the bar table holds it, null while held and for one closed because its version was replaced |
| `reason` | TEXT | `no longer the leader`, `no longer among those it buys`, `a close under its 200-day average` or `left the index`, and from 27.3h `closed because its version was replaced`, whose sale and result stand in its row of `trade_fill`, null while held |
| `result` | REAL | its growth less one at the sale, null while held |
| `cut_return` | REAL | the mean of the size cut's growths less one at the sale, null while held |
| `cost` | REAL | its round trip as a fraction of the buy at the published table, its company valued as the member readings read it on its buy, null while held |
| `lead` | REAL | for a design (a) rule, its return over the rule's look-back less its sector's members' mean in the index at the rebalance that bought it; null for a design (b) rule, which reads no lead over a sector |
| `stop` | TEXT | decimal in code, from 23.10's second part the stop under the close it was bought at, the typical daily moves its book's exit states that night, a close under it selling it at that close; null for a holding bought before |
| `take_profit` | TEXT | decimal in code, the price it takes profit at from that close, a close at or above it selling it at that close; null as `stop` is |
| `take_profit_from` | TEXT | where that price came from: `turned down` and the session of the swing high, `risk` and the multiple, or `own`; null as `stop` is |
| `exit_added_on` | TEXT | from migration 151, on the operator's answer of 2026-11-17, the night a holding of the index's live rule bought before the rule was registered at the rules restart was given its stop and take-profit from its own buy; null for one bought with them and for a background version's |

Primary key: `candidate`, `ticker`, `entered_on`.

**The index families write it for each registered heavyweights rule and are its own deleter** (see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step). Each night they carry each rule's holdings and their size cuts by tonight's closes, sell one whose stock left the index at its last close as a member and one closing under its 200-day average where the rule reads that exit, and on the rule's rebalance sell each holding it no longer buys where it sells on that and buy each stock it buys and does not hold, a design (a) rule's each with its lead (see: An S&P 400 or 600 heavyweights holding keeps the lead it was bought on). A night run again deletes what each rule bought that night and opens again what each sold that night. The rows are never deleted otherwise: a rule's record on the index's Run page is its holdings. From the 15.5 correction of 2026-10-20, on a night that read the family by a frozen live rule, the night's cards, its report requests and the taken trades' follower read that rule's buys and sales here, as its page draws them, in the index's own book's place, and from the 17.9 correction of 2026-10-20 the live alarm reads the sales of the family's frozen live rule here in the index's own book's place.

### dip_night
Grain: one row per index and session the short-term dip's step read, from 22.1.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the session read, the newest any name holds on the night |
| `members` | INTEGER | the index's members the step read, each holding a bar on the session |
| `market` | TEXT | the dip's own market setting as the night read it, `off` while it reads none; from 22.3 the key of the level the card's rule reads, as the sweep's market dial names it |
| `market_open` | INTEGER | 1 where that setting left the dip's list open, which `off` always does, 0 otherwise |
| `settings` | TEXT | JSON: the rule the night read the dip by, `provisional` until a freeze registers one and the live rule's name after it, its setting in short and in words, and its floors, the words its card's description is written from |
| `passed` | INTEGER | how many members passed every gate |
| `listed` | INTEGER | how many of those the dip's list listed |
| `fault` | TEXT | null where the index's part was computed; otherwise the failure that stopped it, the row then holding 0 members, passes and listings and 0 in `market_open` |

Primary key: `index_code`, `session_date`.

**The dip's step writes it, after the index families' step, and is its own deleter** (see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades). A night run again replaces its own rows. An index whose part failed has its writes of the night undone and a row naming the failure written where no earlier try of the night wrote one.

### dip_result
Grain: one row per index, session and member the dip's step read, from 22.1.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index the member was read in |
| `session_date` | TEXT | the session read |
| `ticker` | TEXT | |
| `passed` | INTEGER | 1 where the member passed every gate, 0 otherwise |
| `place` | INTEGER | its place among the members passing in the family's order, the lowest 2-session RSI first and then by ticker, null on a row that did not pass |
| `entry` | TEXT | decimal in code, the listing close its plan is set at, null on a row that did not pass |
| `stop` | TEXT | decimal in code, the stop the setting's typical moves under that close, null on a row that did not pass |
| `time_limit` | INTEGER | the sessions the trade is held at most, null on a row that did not pass |
| `rsi` | REAL | Wilder's 2-session relative strength index on the session, null where too few closes stand behind it |
| `reason` | TEXT | on a row that did not pass, the first gate it failed in the rule's order: the market setting, the floors, fewer than 200 sessions stored, not above its 200-session average, the 2-session RSI not under its floor, a report in the drop or before the time limit, or no typical move; null on a row that passed |
| `gates` | TEXT | JSON in the form `family_result.gates` takes: every gate in the rule's order with whether it passed, what it had where it failed and the values that decided it, the close and its averages, the RSI and its floor, each report on file by the sessions it falls from the night and the next one ahead, and the typical move |

Primary key: `index_code`, `session_date`, `ticker`.

**The dip's step writes it and is its own deleter** (see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades). Every member the step read gets a row whether it passed or not, so the card's funnel and the stocks one gate short are read off the rows. A night run again replaces its own rows.

### dip_pick
Grain: one row per index, session and stock the dip passed, from 22.1.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index whose page the row is on |
| `session_date` | TEXT | the session the list was drawn for |
| `ticker` | TEXT | |
| `state` | TEXT | `listed`, the dip lists the stock; `under another`, another family listed it that night on the index; `open trade`, a trade any family's list on any index made for it is still open; `past five`, the dip's five places were taken |
| `place` | INTEGER | a listed row's place on the dip's list, counted from one; null on a row held back |
| `listed_under` | TEXT | on an `under another` row, the family that listed the stock that night, whose row on the page draws the dip's label; null otherwise |
| `held_index` | TEXT | on an `open trade` row, the index whose list made the trade still open; null otherwise |
| `held_family` | TEXT | on an `open trade` row, the family that listed the trade, `dip` for the dip's own; null otherwise |
| `held_night` | TEXT | on an `open trade` row, the session that trade was listed on; null otherwise |

Primary key: `index_code`, `session_date`, `ticker`.

**The dip's step writes each index's list here and is its own deleter** (see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades). The list is drawn last among the swing families: a stock with a trade still open on any card of any index, the dip's own among them, is held back, one another family listed that night on the index is held back naming that family, and the first five of the rest are listed. No other family's list reads these rows, so a stock the dip holds may be listed by an older family on a later night. A night run again replaces its own rows.

### dip_trade
Grain: one row per rule, index, stock and session a dip list kept a trade on, from 22.1.

| Column | Type | Notes |
|---|---|---|
| `rule` | TEXT | the rule whose list kept the trade, `provisional` for the page's list until a freeze registers one, and from 22.3 each registered rule's name, the live rule's the page's list and each version's its own |
| `index_code` | TEXT | the index whose list kept it |
| `ticker` | TEXT | |
| `session_date` | TEXT | the session it was listed on, its plan set at that close and bought at the next session's open |
| `place` | INTEGER | its place on the list that night |
| `entry` | TEXT | decimal in code, the listing close its plan and its risk are set at |
| `stop` | TEXT | decimal in code, its stop as the night placed it |
| `time_limit` | INTEGER | the sessions it is held at most, the last sold at its own close |
| `exit_average` | INTEGER | the sessions of the average of closes a close above sells on; from 22.3 the exit dial's level as the sweep's keys state it, 65 for the 2-session RSI closing back above 65 and 1 for the first close above the close before, which no average reads |
| `risk_moves` | REAL | the stop's distance under the listing close in the night's typical moves |
| `bought_on` | TEXT | the session it was bought on, the one after its listing, null until that session is stored |
| `fill` | TEXT | decimal in code, the open it was bought at, at the trade's own scale, null until its session is stored |
| `past` | TEXT | `stop` where that open sat at or under the stop, null otherwise |
| `ended_on` | TEXT | the session it was sold on, null while it is held |
| `sale` | TEXT | decimal in code, the price it was sold at, the next session's open after its trigger's close or its last session's close, at the trade's own scale, null while held |
| `end_reason` | TEXT | `open` while held, `exit` sold after a close above its average, `stop` after a close under its stop, `limit` at its last session's close, and from 27.2b also a trade sold at the first open after the operator stopped the strategy, and an order that stop cancelled, its session in `ended_on` with no buy, sale, result or cost |
| `sessions` | INTEGER | the sessions held to its sale, or held so far while open |
| `result` | REAL | what it came to bought at the open in multiples of the risk its listing close set, before its cost, null while held |
| `cost` | REAL | its round trip in multiples of that risk at the published table, its company valued as the member readings read it on its night, null while held |
| `exit` | INTEGER | from 21.16, the exit of the menu its rule's approved change names in its sell dial's place, which the trade is walked under, sold at the next open after the menu's trigger and at its own close where the menu's time or the time limit ends it; null under the rule's own sell dial (see: Every change the engines propose is one its family's night reads, so each is put to the operator) |
| `plan` | TEXT | from 23.10, JSON: the order the plan its rule's registration states placed at the night's close, as `family_trade` stores it, the trade bought at its plan's fill and sold at its plan's sale, and one never filled stored ended at its limit with no fill and no result; from 23.10's second part its fill and `bought_on` stored from the night after the session it filled, the trade open until it ends; null for a rule stating no plan |

Primary key: `rule`, `index_code`, `ticker`, `session_date`.

**The dip's step writes it and is its own deleter** (see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades). Each night it first walks every trade not yet ended over its stock's bars since its listing at the scale the series has now, buying it at the next session's open through the core's one pricing function and selling it at the next open after a close above its average or under its stop, or at its last session's close, a sale whose next session is not stored left held; then it keeps each listed row of tonight's list, and from 22.3 each standing rule's under that rule's name, its exit read by the level it stored (see: A dip rule is registered as the family on its index and kept by the dip's own step alone). A night run again replaces the trades it kept for that night under every rule it keeps. The rows are never deleted otherwise: the dip's paper account and its record read them.

**From 27.2b the dip's closing writes it in the step's place once the operator has stopped the strategy** (see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on). On the first night holding the session the exchange opened after the stop, every trade still open under every rule is ended in one transaction: one its own plan ended before that session as its plan ended it, one bought at that session's open, with the part its plan had sold before counted at its own price, and one still waiting with nothing bought. A trade whose stock has no open stored from that session on is left open for a later night, and a failure leaves every trade as it stood. Nothing writes the table after the last one is ended, and no row of it is removed.

### decision_card
Grain: one row per index, night, family and stock the family listed or the index's sector heavyweights' book bought, and from the operator's ruling of 2026-11-15 on the review of PR 699 Quality at a fair price or the Fundamentals family chose.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index the pick was listed on, `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the night |
| `family` | TEXT | the family that listed it, by the word it is stored under, `heavyweight` for a book's buy, and `quality` or `improving` for Quality at a fair price's or the Fundamentals family's |
| `ticker` | TEXT | |
| `place` | INTEGER | its place down the family's list, or among the book's buys of the night in the order of their sectors, or of their tickers for Quality at a fair price and the Fundamentals family |
| `entry` | TEXT | decimal in code, the plan's buy, null where the row the card reads stores none |
| `stop` | TEXT | decimal in code, the plan's stop, null for a rule setting none |
| `target` | TEXT | decimal in code, the plan's target, null for a rule that trails or sets none |
| `rule` | TEXT | the rule the card names, its family and its index in words |
| `settings` | TEXT | JSON: the card's values the night read it with |
| `lines` | TEXT | JSON: the checklist's lines in order, each its place, its name, its verdict, `tick`, `note` or `warning`, and its words |
| `record` | TEXT | JSON: the rule's record as the card read it, which from 28.2b no page draws (see: A card draws its rule's record through the one piece its rule's page reads), its rule in words, trades, share won, mean result and its unit, median sessions held, the sessions by which the card's share of the trades had ended and that share, the median worst close, the history's first and last session and its membership; null where the rule has not been replayed, and on an S&P 400 or 600 card whose family the night read by its frozen live rule where the stored record replays another rule, and from the 20.11 correction of 2026-10-20 on one whose family the night read by its provisional rule where the stored record replays another rule, a frozen rule's among them |
| `sector` | TEXT | the stock's sector as its company's newest fetch filed it, which the card's sixth line counts the operator's open trades in; null where none is filed |
| `trail` | TEXT | decimal in code, the distance a trailing rule raises its stop by, the plan's buy less its first stop; null for a rule that does not trail |
| `cap` | INTEGER | the most sessions the rule holds the trade, null for a rule that caps none |
| `round_trip` | TEXT | decimal in code, the round trip a share at the published table, bought and sold at the buy; null where the plan states no buy |
| `book_holdings` | INTEGER | for a book's buy, the most holdings the book can hold, its leaders in each of the eleven sectors, over which a holding with no stop is sized; null for a family's pick |
| `hits` | TEXT | JSON: what could hit the trade, the hold's last session, the stock's stored reactions in typical moves and in the plan's risks with how many passed the stop's distance, the next ex-dividend date inside the hold, declared or estimated, with its payment, and the market events inside the hold with each kind whose table ends first; null on a card written before 16.3 |
| `score_rank` | INTEGER | from migration 82, the pick's place in hundredths among the setups its index's newest learned score learned on there, null until one of that score's proposals passed the tester on the index, and for a family no score reaches |
| `similar` | TEXT | JSON: the setups like the pick under its rule on its index, the readings matched on, how many were matched of how many and their median distance, their mean edge with its interval's two ends and the rule's own mean, or why none were matched, on an S&P 400 or 600 card read by its frozen live rule the wait for the ledger's history built under that rule among the reasons; null for a family no learned score reaches and on a card written before 17.7 |
| `approved` | TEXT | from 17.9, the words of the change an approval set on an S&P 400 or 600 family the card's rule stands at, in whose place the card reads no record, since the record stored for the family replays its setting before the change; null otherwise |
| `alternative` | TEXT | from migration 141, JSON: a price family's pick priced at the plan its index's newest test of the buy and sell points recommends for the family, on the stock's own levels on the night: the combination in words, the close, the price it waits to dip to and the trading days it waits, its stop, its target, staged sales or trail where it sets one, whether it sells on the dip's bounce, its cap, prices as text, and the run's years, fills and mean edge from 2019 beside the traded plan's; where the levels place none of it, the combination, why and the same figures; null for a card of no price family, where no recommendation stands or it is the traded plan, and on a card written before migration 141 the command has not priced |
| `plan` | TEXT | from 23.10, JSON: the order the plan its family's live rule states placed on the pick's trade that night, as `family_trade` stores it, which the card draws as the zone it buys at, how long it waits, its stop and its target, or as no buy where the stock's levels set no price that night; null where the live rule states no plan or kept no trade on the stock, and from the 23.10 correction of 2026-11-10 set on a price card holding none by the cards' pricing, the order its family's live rule's plan places on the card's night from the stock's own bars; from 23.10's second part an order taking profit carries its multiple of the risk and the prices the stock turned down at before the night above the lowest its stop could stand, the take-profit read from them at the buy |
| `take_profit_from` | TEXT | from 23.10's second part, for a sector heavyweights' card, and from the review of PR 699 Quality at a fair price's and the Fundamentals family's, where the price it takes profit at, its `target`, came from: `turned down` and the session of the swing high, `risk` and the multiple, `half` and the multiple for a take-profit on half, or `own`, its `stop` the one the book adds under its buy; null for a card of any other setup, whose `plan` carries its take-profit, and on a card written before |
| `held_again` | TEXT | from 23.10's second part, JSON: on the card of a stock a setup's rules met again tonight while a trade an earlier night's list made still holds it, written at place nought, the setup holding it, the night its list made the trade and that list's index; from 27.3h the same on the card of a stock the night's own list draws under an earlier setup, naming that setup and the card's own night; null on every other card |

Primary key: `index_code`, `session_date`, `family`, `ticker`.

**The decision cards write it in the night after every index's families and books, and are its own deleter** (see: A pick's card advises on the trade and removes no pick, and code computes every figure on it). From the operator's ruling of 2026-11-15 on the review of PR 699 they write Quality at a fair price's and the Fundamentals family's cards on a row of their own after the Fundamentals family's step, since those books choose after the cards are written, and `card-plans` writes them again for the night it prices; each part deletes and writes its own families' rows of the night alone (see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at). A night run again deletes its own night's rows and writes them again, and no other night's; nothing else deletes a row, so an earlier night's cards stand as they were read, with the values they were read with. From the 22.16 correction of 2026-11-10 the cards are its only updater as well: after writing a night's cards they set each price card's `alternative`, and `card-plans` sets it again on a night named, touching no other column but, from the 23.10 correction of 2026-11-10, a price card's `plan` where it holds none and its family's live rule states one (see: A watched pick on Home draws the plan the long test recommends for its kind of pick, priced on its own levels and not traded).

### rule_record
Grain: one row per index and family a card names on it.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the family, by the word it is stored under |
| `rule` | TEXT | the rule replayed, in words |
| `settings` | TEXT | the one setting replayed, as its sweep keys it |
| `recorded_at` | TEXT | UTC instant of the command that wrote it |
| `first_session` | TEXT | the history's first scored session |
| `last_session` | TEXT | the history's last session |
| `membership` | TEXT | `as it stood` or `survivors only` |
| `unit` | TEXT | `risks` for a rule with a stop, `percent` for one with none |
| `trades` | INTEGER | the trades the replay kept that ended inside the history |
| `won` | REAL | the share that ended at its target, null for a rule that sets no target |
| `average` | REAL | the mean result after each trade's cost, in its unit |
| `median_sessions` | INTEGER | the median sessions held |
| `ended_by` | TEXT | JSON: how many trades ended at each session held, from one, which any share's holding time is read from |
| `worst_close` | REAL | the median of the lowest close each trade was held through against its buy, in its unit, nothing for one that never closed under its buy |

Primary key: `index_code`, `family`.

**The rule recorder writes it by hand, one row an index and family over what an earlier run wrote** (see: A rule's record is replayed at its one setting by the sweep's own code over the pulled history, after costs on every index). It replays each family's live rule on the S&P 500 at its one setting, and on the S&P 400 and 600 each family's frozen live rule at its own settings by its sweep's own reading, its `rule` the registration's words and its `settings` the sweep's key, or the family's provisional rule where no live rule stands; a live rule stating a part its sweep read at no level writes no row, says why on its run log row and leaves the row before it, which the card then does not draw (see: A frozen rule on the S&P 400 or 600 is replayed at its own settings by its sweep's own code, and its card draws that record alone). A freeze's remedy runs it again so the row follows the rule a card names. No row is deleted.

### rule_night
Grain: one row per index, night, family and rule standing when the night started, live or variant, or replayed from the pulled history by the record command.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the night, or the replayed session |
| `family` | TEXT | the family, by the word it is stored under |
| `rule` | TEXT | the rule's name as the register holds it, or `provisional` for the rule drawing a family's list on an index no freeze has registered one on |
| `evaluated` | INTEGER | 1 where the night evaluated the rule, 0 where its index's part failed |
| `listed` | INTEGER | how many the rule listed on the night, zeros included |
| `gates` | TEXT | JSON: each gate or part of the rule in its order with how many members passed it and every one before, a gate a swing filter rule does not read passed by every member it read, and from the 19.3 correction of 2026-10-21 the first with how many members the night read for the rule, which reached it; null where the night did not evaluate the rule, for a sector heavyweights rule, for an S&P 400 or 600 variant naming no reading version, whose funnel the night does not keep, and on a replayed row |
| `stretch` | INTEGER | the nights the rule has listed nothing for, counting this one where it listed nothing; null where it was not evaluated and for a sector heavyweights rule |
| `mark` | INTEGER | the stretch the share of its past empty nights had not gone past; null under the floors |
| `flagged` | INTEGER | 1 where the stretch is past the mark |
| `completed` | INTEGER | the stretches completed to the night, a stretch completing on the night a pick ends it |
| `sessions` | INTEGER | the nights evaluated to and including this one, which the mark was counted over |
| `source` | TEXT | `night` for a row the night wrote, `history` for one the record command's replay wrote |

Primary key: `index_code`, `session_date`, `family`, `rule`.

**The rule cards stage writes the night's rows in the swing filter's step after the decision cards, and the record command's `--nights` form writes the history's through the same component, which is its own deleter: a night run again replaces its own rows, and a replay writes over the rule's history** (see: A card's stretch line counts its mark over past empty nights and draws none under thirty completed stretches). From the 17.2 correction of 2026-10-20 a night's own row stands in place of a replay's on its session, the night deleting the replay's row of the rule on it, and a replay leaves standing every row a night wrote the rule on, writing its history around them. From 27.3f the candidate registrar writes every night of a live rule once more under the name its next version takes, where the operator's word puts another plan on it, since the change is to how its picks are bought and none to what it picks, so a card goes on counting how long the rule has picked nothing (see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use).

### rule_pick
Grain: one row per index, rule, stock and night a rule whose list no other table keeps kept a pick on, the swing filter's variants and from 23.10's second part its live rule stating a plan, which keeps the page list's pullbacks of the night at their places as its own trades under it, and from 27.3h, after them and within the five a night, each pullback that list held back for a trade that is none of this rule's own (see: The S&P 500's Bounce orders a stock whatever another strategy's trade or an older setting's holds, and its three price accounts buy every order their rule places).

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC` |
| `rule` | TEXT | the rule's name as the register holds it |
| `ticker` | TEXT | |
| `session_date` | TEXT | the night the pick was kept on, its plan set at that close and from 19.10 bought at the next session's open, its fill in `trade_fill` |
| `family` | TEXT | `pullback` |
| `place` | INTEGER | the pick's place on the variant's own list, counted from one, at most five, and the live rule's its place on the page's list |
| `entry` | TEXT | decimal in code, the night's close |
| `stop` | TEXT | decimal in code, the stop of the plan the variant reads, the plan clear of the noise or the swing plan at the nearest bands |
| `target` | TEXT | decimal in code, that plan's target, null where it names none |
| `reward_to_risk` | REAL | that plan's, null where it has no target |
| `cap` | INTEGER | the sessions the pick is given, the pullback family's |
| `why` | TEXT | JSON: the figures the swing filter stored for the member on the night, each gate's values by name |
| `ended_on` | TEXT | the session the walk ended it on, at a close through its stop, at its target or at its cap; from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day; null while it is open |
| `result` | REAL | what it came to in multiples of its risk; null while open, where the closes ran out before its cap, and for one closed because its version was replaced, whose sale and result stand in its row of `trade_fill` |
| `plan` | TEXT | from 23.10, JSON: the order the plan its rule's registration states placed at the night's close, as `family_trade` stores it, the pick walked under it from 23.10's second part; null for a rule stating no plan |
| `benchmark` | REAL | from 23.10's second part, for a pick kept under a plan: the same plan on every member the index held that night, each bought at its own next open at the pick's distance in its own typical moves, the mean of their results in the risk the plan sets on each, written once the pick's window and its cap have passed; null for a pick stating no plan, before then, and where no member's result was read |
| `members` | INTEGER | how many members that benchmark is the mean of, nought where none was read; null until it is written |

Primary key: `index_code`, `rule`, `ticker`, `session_date`.

**The rule cards stage writes and ends them, and is its own deleter: a night run again removes its own picks and clears the ends it wrote at its close, which the walk writes again** (see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight).

### trade_fill
Grain: one row per stored trade the fill step has priced at the next session's open, keyed by the table the trade is stored in and that table's own key, from 19.10.

| Column | Type | Notes |
|---|---|---|
| `source` | TEXT | the table the trade is stored in: `family_trade`, `index_family_trade`, `index_rule_trade`, `rule_pick`, `heavyweight_holding`, `heavyweight_rule_holding`, `index_heavyweight_holding`, `index_heavyweight_rule_holding` or `forward_return`, and from migration 214 `dip_trade`, constrained in the table |
| `index_code` | TEXT | the trade's index, `GSPC` for a table that keeps none |
| `owner` | TEXT | the trade's rule, family or horizon as its table keys it: a registered rule's name, an index list's family, a variant's name or a scored plan's horizon, and empty for a page's book |
| `ticker` | TEXT | |
| `session_date` | TEXT | the night that listed it, or the rebalance that bought a holding |
| `filled_on` | TEXT | the session its order filled on as its plan places it: for a plan buying at a level the first session within its window whose prices as they traded reached it, for a plan buying at the next open the session after that night, null where it holds no fill; for a live book's buy from its first ranged night the session its range filled on, the first or the second after its night (see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone), and for the S&P 500's sector heavyweights' own book, `heavyweight_holding`, from the picks of 2027-01-04 on, a buy of an earlier night keeping its open (see: The S&P 500's Sector heavyweights account buys in the range its orders state from the reshuffle of January 2027) |
| `fill` | TEXT | decimal in code, the price it filled at as the pages show it: its order's level, or that session's open where it opened past the level, or the open itself for a plan buying at the next open, each read against the session's prices as they traded on the trade's own night's shares, a split alone moving it; null where it holds no fill (see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it) |
| `past` | TEXT | `stop` where that open sat at or under the plan's stop, `target` where at or over its target, null inside its range, where a book's holding places neither and for a scored plan still open, whose risk the forward return filler writes once it resolves |
| `result` | REAL | the trade's result bought at that open, in multiples of the risk its close set for a swing trade and as a fraction of that close for a holding; null while its trade is open and where it holds no fill |
| `benchmark` | REAL | the same plan bought at each member's own next open on the night, its stored benchmark less the members' mean gap over their own risk, a holding's size cut's the same over each member's close; null while its trade's benchmark is not written and for a table that keeps none |
| `members` | INTEGER | how many members that move was averaged over; 0 where the trade's comparison was worked and no member could be bought and sold the same way, so it never holds one; null where none was worked |
| `edge` | REAL | the result less the benchmark, null until both are read |
| `reason` | TEXT | why the trade holds no fill: its stock holds no bar on its listing night or the session after, no open on that session, or its plan put up no risk at its close; from 23.10 its plan's price was not reached within its window; from the operator's correction of 2026-11-24 `cancelled: its revision was replaced on <d Mon>` for a live rule's plan order still unfilled when the revision that placed it was replaced, which no later night fills; from the operator's ruling of 2026-11-30 `not bought: opened above its range` or `not bought: opened below its range` for a live book's buy from its first ranged night that its range did not fill, and from 27.3f for a price strategy's order at the next open in a range, written on the evening it opened below that range or once its second session has passed above it; and from 27.3h, beside its fill, `closed because its version was replaced` for a replaced setting's trade sold at that closing, and the words of an order whose revision was replaced for every order of one still waiting on that day, its ideas' and the page's own among them; null where it holds a fill for any other trade |
| `filled_at` | TEXT | UTC instant the row was written |
| `sold_on` | TEXT | from 21.14, a swing trade's sale: the session after the close that signalled its stop, its target or its trail, whose open it is sold at, or its own last session for the cap's close or a time exit's; from 27.3h, for a trade closed because its version was replaced, a sector heavyweights holding's among them, the session it was closed at the open of; null while it is open or its sale waits on that open, for any other holding of a book, and on a row not priced again since |
| `sale` | TEXT | from 21.14, decimal in code, the price it was sold at on that session at the trade's own scale, that open or that close; null where `sold_on` is |

Primary key: `source`, `index_code`, `owner`, `ticker`, `session_date`.

**The fill step writes it and is its own updater, and nothing deletes from it** (see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it). Each night, after the forward returns, and by hand with `fill`, it reads each stored trade whose next session's bar is stored and writes its row, and writes a row again only while the trade's own figures it was priced from are still arriving, its result or its benchmark, so a scored plan bought at its open while it is still open is priced again with where its open sat and its result once its risk is written; `fill --again` writes every row again. A trade waiting on its next session has no row. The writers of the nine tables keep their trades' close-priced figures as they wrote them, and every page and figure that reports a trade's result reads this table's in their place. From 21.14 a swing trade that ended on a close's signal, its stop, its target or its trail, is sold at the open of the session after that close, its result and edge moved by that gap over the same risk and the session and price it was sold at written beside them; a trade whose sale's open is not stored yet holds no result until it is, and is priced again once it is (see: A swing trade sold on a close's signal is sold at the next session's open by the fill step, and no rule's version moves because of it). From 21.17 a swing trade's benchmark has each member sold as the trade is, at its own open after the close that ended it or its close for the cap or a time exit, and holds none while any member's sale's open is not stored yet, so the row is priced again once it is (see: Every swing trade is judged against a benchmark whose members are sold as the trade is, and no rule's version moves because of it). A short-term dip's trade is bought, sold and priced by the dip's own step, so its row here holds the fill, the sale and the result that step stored and the comparison this step works for it, written once its trade has ended and the sessions every member's trade of the same plan can take have passed, and nothing of `dip_trade` is written (see: A short-term dip's trade is compared by the fill step and no rule, pick or trade moves because of it). A book's size cut is read as its own index stores it, its stocks named `ticker` on the S&P 500 and `Ticker` on the S&P 400 and 600 (see: Every book's size cut is read in the spelling its own index stores it in). The fill and the sale are the money columns, TEXT as every price is; the figures beside them are statistics. From 27.3f to 27.3k the candidate registrar wrote a replaced version's fills once more under its paper name with the trades they are of, changing none it read; from 27.3k it writes none (see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled).

**From 27.3h the closing of what replaced settings still held writes it too** (see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced). From the first night holding the session of 28 December 2026 it reads every row with no end in the tables of the strategies still running, `quality_holding` and `improving_trade` among them, and ends each one a setting had listed that the register held replaced as that day's night began. From 27.3k every version replaced since is ended the same way, those of Strong earnings that ran on beside their successors on the S&P 400 and 600 among them (see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled). A trade is sold at its stock's first open after its version stopped, never before that day's: its row here keeps its buy and gains the session, the price as it traded, the part its plan had sold before counted at its own, its result at that price, no comparison and the reason. An order still waiting is cancelled with nothing bought, and one that already says why it bought nothing keeps its words and only lets its stock go. A trade whose own plan sells it at that same open is left to that plan, and one whose stock has no open stored since to a later night. The ends and these rows are written in one transaction or not at all, no row is removed, and a later night finds none left until another version is replaced. The fill step prices none of these rows again.

### account_fill
Grain: one row per order a morning's news held on the day its strategy's own record bought it, and per pick such an order cost its account, a row each time it moved on, from 27.2.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run that wrote it |
| `night` | TEXT | the night whose stored bars it was worked over |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `owner` | TEXT | the account's rule as its own trades are stored under it, and `list heavyweight` for the S&P 500's sector heavyweights, whose book keeps no rule's name and whose `trade_fill` row has an empty owner |
| `family` | TEXT | the strategy |
| `ticker` | TEXT | the stock |
| `session_date` | TEXT | the night that picked it |
| `state` | TEXT | `waiting`, `bought`, `sold`, or `ended` with nothing bought, constrained in the table |
| `first_held` | TEXT | the first trading day the news held the order |
| `last_held` | TEXT | the last it had held it by that night |
| `placed_on` | TEXT | the reshuffle a monthly book placed the order again on, null while it is the one its own night placed |
| `placed_close` | TEXT | decimal in code, the stock's close on that reshuffle; null with it |
| `filled_on` | TEXT | the first later day it was clear to buy and its price came, null while it has bought nothing |
| `fill` | TEXT | decimal in code, the price it paid; null with it |
| `stop` | TEXT | decimal in code, the stop a book's own buy placed, or the one a lost pick's plan placed at its buy; null for an order under a plan, which places its own from its fill |
| `take_profit` | TEXT | decimal in code, the take-profit a book's own buy placed, null where it placed none |
| `takes_half` | INTEGER | 1 where that take-profit sells half and 0 where it sells the whole |
| `half_sold_on` | TEXT | the session half was sold at it, null until then |
| `ended_on` | TEXT | the session it was sold on, or the one its order ended on with nothing bought; null until then |
| `sale` | TEXT | decimal in code, the price it was sold at; null until then and where nothing was bought |
| `result` | REAL | its result once sold, in multiples of its risk for a swing trade and as a fraction of the close it was placed at for a holding, before trading costs |
| `reason` | TEXT | why it was sold, for a holding, or is to be sold at an open that has not come, or why its order ended with nothing bought; null otherwise |
| `written_at` | TEXT | UTC instant the row was written |
| `take_profit_from` | TEXT | where that take-profit came from, in the form the books' own tables keep it, from migration 224 |
| `lost_to` | TEXT | on a pick a stopped buy cost its account, the night of the buy that was stopped, null on an order of the account's own; from migration 224 |
| `parts` | TEXT | JSON: on such a pick the parts of it its plan sold while it held the rest, each with its session, its price and its share; null where it sold none; from migration 224 |
| `fired_on` | TEXT | of a trade of Fundamentals sold at the next open, the session whose close decided the sale; null until one has and on every other trade; from migration 230 |
| `half_fired_on` | TEXT | the same of the half its take-profit sells; null where it sells none; from migration 230 |
| `half_sale` | TEXT | decimal in code, the open that half sold at; null until it has, and where a half is counted at its take-profit; from migration 230 |

Primary key: `index_code`, `owner`, `ticker`, `session_date`, `night`, `run_id`.

**What each strategy's account did where the news check kept it from a buy its strategy made, inserted by the account filler alone and never updated or deleted, the table's triggers refusing both** (see: Each strategy runs on paper without the news check beside its account). The rules' own tables and `trade_fill` stay as their writers left them and are the account without the check, so a row stands here only for an order that record bought on a morning whose read did not answer clear, a morning with no answer counting as held, and the account reads as the strategy's own record everywhere else. Each night, after every strategy's own step, the account filler works each such order again from its own night over the stored bars, no morning's hold bought through, until it has sold or ended, and writes a row only where the newest says otherwise. An account buys nothing its strategy's record did not buy, and nothing the strategy has sold already. An order whose stock traded at or under its stop on a day it was held has ended, its plan broken. A monthly book's order held on both its mornings has ended until the next reshuffle its strategy's own copy stands through, which places it again in that night's range (see: A book buys at its next reshuffle a stock the news kept out on both its mornings). A row naming `lost_to` is no order of any account: it is a pick its strategy's rule met on a later night while the stopped trade was still open in its own record, laid as an order of that night with no news read for it, one at a time for a stock, and only where its strategy's list had room for it (see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended). It is read by Paper reads, which lays each order's newest row over the strategy's own trade for the accounts, and by the account filler itself. A trade of Fundamentals listed on 31 December 2026 or later is sold at the next open, its row holding the close that decided it (see: Fundamentals sells at the next open after the close that decides it). The fill, the sale, the half's sale, the stop, the take-profit and the close it was placed again at are the money columns, TEXT as every price is, each read against the prices as they traded on the shares of the night that placed the order, a split alone moving it.

### range_fill
Grain: one row per order of Quality at a fair price or Fundamentals whose stock opened outside the price range the order states, and per trade of Fundamentals a close sold in its rule's own record, a row each time it moved on, from 27.2c.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run that wrote it |
| `night` | TEXT | the night whose stored bars it was worked over |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `owner` | TEXT | the rule as its own trades are stored under it, a running one or one of its paper versions |
| `family` | TEXT | `quality` or `improving`, constrained in the table |
| `ticker` | TEXT | the stock |
| `session_date` | TEXT | the night that chose it |
| `state` | TEXT | `waiting` on its second morning, `bought`, `sold`, or `ended` with nothing bought, constrained in the table |
| `filled_on` | TEXT | the day it was bought in the range, null while it has bought nothing |
| `fill` | TEXT | decimal in code, the price it paid; null with it |
| `stop` | TEXT | decimal in code, the stop that price placed; null with it |
| `take_profit` | TEXT | decimal in code, the take-profit that price placed; null with it |
| `take_profit_from` | TEXT | where that take-profit came from, in the form the strategies' own tables keep it |
| `takes_half` | INTEGER | 1 where that take-profit sells half and 0 where it sells the whole |
| `half_sold_on` | TEXT | the session half was sold at it, null until then |
| `ended_on` | TEXT | the session it was sold on, or the one its order ended on with nothing bought; null until then |
| `sale` | TEXT | decimal in code, the price it was sold at; null until then and where nothing was bought |
| `result` | REAL | its result once sold, as a fraction of the close it was chosen at, before trading costs |
| `reason` | TEXT | why it was sold, or is to be sold at an open that has not come, or why its order ended with nothing bought; null otherwise |
| `written_at` | TEXT | UTC instant the row was written |
| `fired_on` | TEXT | of a trade of Fundamentals sold at the next open, the session whose close decided the sale; null until one has and on every other trade; from migration 230 |
| `half_fired_on` | TEXT | the same of the half its take-profit sells; null where it sells none; from migration 230 |
| `half_sale` | TEXT | decimal in code, the open that half sold at; null until it has, and where a half is counted at its take-profit; from migration 230 |
| `edge` | REAL | what such a trade made beside the index's other stocks bought and sold at the same opens, as a fraction; null where its rule's own record compared it with none and on every other row; from migration 230 |

Primary key: `index_code`, `owner`, `ticker`, `session_date`, `night`, `run_id`.

**What an order of the two strategies did in the range it states where its rule's own record bought at an open outside it, and what a trade of Fundamentals sold for at the open after the close that decided it, inserted by the account filler alone and never updated or deleted, the table's triggers refusing both** (see: What a price range moves of a buy of Quality or Fundamentals is worked by the accounts' own step and kept beside the rule's record). Each strategy's own step buys at the first open after its night whatever it is and `quality_holding` and `improving_trade` stay as it wrote them, so of a buy a row stands here only for an order whose stock opened above the range's top or under its floor, from the orders of 2026-12-01 on (see: Quality at a fair price and Fundamentals buy only in the range their pages state). Each night, after every strategy's own step and before the news' own rows are worked, the account filler walks each such order over its two mornings, sells what it bought by the prices its own buy placed or on the night its rule sold the stock for a reason that is no price, and writes a row only where the newest says otherwise. Every rule of the two strategies is worked, the running ones and their versions alike. From 28.2c a trade of Fundamentals listed on 31 December 2026 or later is worked too once its rule's own record has sold it or half of it at a close, wherever it was bought: a row holds the close that decided the sale while the next open has not come, and the open it sold at once it has (see: Fundamentals sells at the next open after the close that decides it). It is read by Paper reads, which lays each order's newest row over its rule's own trade for every account, the one without the news check included, and by the account filler and the take-profit versions' own step. The fill, the sale, the half's sale, the stop and the take-profit are the money columns, TEXT as every price is.

### forming_row
Grain: one row per index, night, breakout rule and place a member forming a breakout under the rule stands at.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the night |
| `rule` | TEXT | the breakout rule's name as the register holds it, or `provisional` |
| `place` | INTEGER | the member's place in the list, the nearest misses first, counted from one, at most the stated rows |
| `ticker` | TEXT | |
| `close` | TEXT | decimal in code, the night's close |
| `high` | TEXT | decimal in code, the highest high of the rule's look-back, the price it would have to close above |
| `moves_under` | REAL | how far the close sits under the high in the member's typical moves |
| `volume_needed` | REAL | the shares the rule would need, its multiple of the 50-session average |
| `volume` | REAL | the night's shares |
| `range_ratio` | REAL | the newer ranges over the older, as the rule's tightening gate reads them |
| `missing` | TEXT | JSON: the gates the member still fails in the rule's order, the new high always among them |
| `next_earnings` | TEXT | the member's next report date where one falls within the stated sessions after the night, null otherwise |
| `forming` | INTEGER | how many members were forming under the rule that night, the rows drawn or more |

Primary key: `index_code`, `session_date`, `rule`, `place`.

**The rule cards stage writes them and is its own deleter: a night run again replaces its own rows** (see: The forming list advises and never lists a stock).

### setup
Grain: one row per index, family, stock and session a family's loose gates passed the stock on.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | `pullback`, `breakout`, `drift`, from 19.9 `fundamentals`, from 22.2 `dip`, from 21.4 `quality` and `improving`, or, on the S&P 500, `heavyweight`; a `fundamentals` row is a `pullback` row of the same stock and session whose revenue and cash clear the family's loose gates, at that row's own plan |
| `ticker` | TEXT | |
| `session_date` | TEXT | the session the setup was read on, its plan set at its close and from 19.10 bought at the open of the session after |
| `rule` | TEXT | the words of the family's setting in code the pass beside it was read at, from 21.4 on a book family's row the words of the setting its live rule stood at on the index as the register stood, the starting setting where none is registered: the index's live pullback setting on the extended grid, the breakout's or the drift's frozen setting, or the fundamentals-first family's provisional setting at the pullback's base, which from 17.9 a change approved on the Loop page does not move, so the ledger keeps one measure across every session it holds; from 20.11 on the S&P 400 and 600 the words of the family's frozen live rule where one stands as the night read the register, and as the register stood when the history build ran on a history row, the rule's own words as its registration carries them less "the live" and its index (see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule) |
| `live_pass` | INTEGER | 1 where that setting passes the member-session as the sweep replays it, the market check included, 0 where it does not; from 21.4 on a book family's row 1 where the live rule passes the member as its own step reads it, the quality rule with its valuation's place and its trend and the Fundamentals rule with its rise, its growth's change and its flag; from 20.11 under a frozen live rule 1 where the rule passes it as the night reads it, its market check at its own level, its floors, its quality and its levels included, and on a drift's row, anchored on its reaction's session, 1 where the rule buys that reaction on a session within its reach, set by the night that buys it |
| `picked` | INTEGER | 1 where the night's own list held the stock under the family, 0 where the night listed and did not, null on a row the history build wrote; from 21.4 a book family's row is null on its own night and marked on the night after from the family's own holdings, since the two families' steps run after the ledger's, 1 where the live rule's book holds the stock after a quality setup's reshuffle or bought a Fundamentals setup's stock that night, 0 otherwise |
| `entry` | TEXT | decimal in code, the close the setup's plan is set at, which its risk is read from; from 19.10 it is bought at `fill` |
| `stop` | TEXT | decimal in code, the plan's stop |
| `target` | TEXT | decimal in code, the plan's target, null where the stop trails |
| `trail` | TEXT | decimal in code, the distance the stop follows the highest close by, null where it does not |
| `cap` | INTEGER | the sessions the trade is given before its last close ends it |
| `risk_moves` | REAL | the stop's distance under the buy in the member's typical moves |
| `close_over_twenty` | REAL | the first of the forty readings, each as the catalogue in the core defines it and as it stood on the session, null where the inputs do not reach it and never nought: the close over its 20-session average |
| `close_over_fifty` | REAL | the close over its 50-session average |
| `close_over_long` | REAL | the close over its 200-session average |
| `fifty_over_long` | REAL | the 50-session average over the 200-session average |
| `move_share` | REAL | the typical move over the close |
| `rsi` | REAL | the relative strength index on the session |
| `rsi_up` | REAL | 1 where the relative strength index rose on the session, 0 where it did not |
| `volume_ratio` | REAL | the session's volume over the mean of the 50 sessions before it |
| `return_quarter` | REAL | the return over 63 sessions |
| `return_half_year` | REAL | the return over 126 sessions |
| `return_twelve_less_one` | REAL | the return over the 231 sessions ending 21 sessions before |
| `strength` | REAL | the mean of the member's places among the members' returns over 63 and 126 sessions |
| `strength_twelve_less_one` | REAL | the member's place among the members' returns over the 231 sessions ending 21 sessions before |
| `high_ratio` | REAL | the close over the highest high of the 252 sessions ending on the session |
| `since_high` | REAL | the sessions since the highest high of the 20 sessions before |
| `depth` | REAL | the pullback from that high in typical moves |
| `dry_up` | REAL | the volume while it came down over the 50-session average |
| `gap_down` | REAL | the largest gap down inside that pullback in typical moves |
| `rsi_low` | REAL | the lowest relative strength index since that high |
| `tightness` | REAL | the mean daily range of the 20 sessions before over that of the 20 before them |
| `liquidity` | REAL | the base-10 logarithm of the mean of close times volume over the 50 sessions to the session |
| `earnings_sessions` | REAL | the weekdays to the next report on file, the report's day counted |
| `surprise_sessions` | REAL | the sessions since the newest surprise's reaction session |
| `surprise_percent` | REAL | that surprise in per cent |
| `reward_to_risk` | REAL | the plan's target distance over its stop distance |
| `freshness` | REAL | for a pullback the sessions since its trigger first fired, for a drift the sessions since its reaction |
| `band_strength` | REAL | for a pullback the strength of the band holding the close |
| `volume_multiple` | REAL | for a breakout the session's volume over its 50-session average, for a drift the reaction session's |
| `range_ratio` | REAL | for a breakout the mean range of the 20 sessions before over that of the 20 before them |
| `reaction_moves` | REAL | for a drift the reaction session's rise in typical moves |
| `breadth` | REAL | the share of the index's members closing above their 200-session average |
| `highs_less_lows` | REAL | the members at a 252-session high less those at a 252-session low, over the members held |
| `index_over_long` | REAL | the index's own series' close over its 200-session average, the S&P 500 by its index and the 400 and 600 by their funds |
| `vix` | REAL | the VIX's close |
| `vix_change` | REAL | the VIX's close over its close 10 sessions before |
| `mid_over_large` | REAL | IJH's return over SPY's across 63 sessions |
| `small_over_large` | REAL | IJR's return over SPY's across 63 sessions |
| `credit_over_fifty` | REAL | HYG's close over its 50-session average |
| `profit` | REAL | 1 where the four newest quarters filed before the session sum their net income above nothing, 0 otherwise |
| `coverage` | REAL | 1 where those quarters' operating income is at least twice their interest expense or the company is a financial one, 0 otherwise; the last of the forty readings migration 77 created |
| `result` | REAL | what the path came to in multiples of the risk under the plan's exit, null while open; a heavyweights' setup, which holds no stop and whose `stop` is nothing, its close at the end over the buy less one, a fraction of the buy; from 19.10 bought at `fill` and stated in the risk its close set, or as a fraction of that close, null where no open is held after its session |
| `benchmark` | REAL | the mean of the same plan entered on every member of the index that session, in risks, null until every member's path has ended, a member whose prices stopped before its path ended left out and a session with none ended holding none; a heavyweights' setup's, its sector's size cut's mean return over the same sessions, as a fraction; from 19.10 each member bought at its own next open |
| `cost` | REAL | the round trip in risks at the member's own cost on the night, null where the night stored none and on a history row |
| `edge` | REAL | the result less the benchmark, null until both are read |
| `edge_after_cost` | REAL | the edge less the cost, null where either is |
| `sessions` | INTEGER | the sessions held, to the close that ended it or the last held while open |
| `end` | TEXT | `open`, `stop`, `target`, `trail`, `cap`, `rebalance`, from 21.4 `filing`, or `none`, `rebalance` a heavyweights' setup sold at a later rebalance the rule did not buy it at or from 21.4 a quality setup sold at a later reshuffle its scorecard failed the ledger's floor at, `filing` a Fundamentals setup sold at the close of the session a filing read on it left its scorecard under the ledger's hold, `none` an anchor placing no trade |
| `ended_on` | TEXT | the session the path ended on, null while open |
| `settled` | INTEGER | 1 once the result and the benchmark are both final, 0 before |
| `source` | TEXT | `night` for a row the night's step wrote, `history` for one the build wrote |
| `pin` | TEXT | the readings' version, the pin of their catalogue, the facts' and the valuation reading's definitions and the source that fills them |
| `revenue_growth` | REAL | from migration 78, the first of the five business readings, all from the facts filed before the session: the newest quarter's revenue as first filed over the same quarter's a year before, less one |
| `growth_change` | REAL | that growth less the quarter before's growth on its own year before |
| `gross_margin_change` | REAL | the newest quarter's gross profit over its revenue less the same quarter's a year before |
| `operating_margin_change` | REAL | the newest quarter's operating income over its revenue less the same quarter's a year before |
| `cash_over_income` | REAL | the newest fiscal year's cash from operations over its net income, null where that income is not above nothing |
| `value_place` | REAL | from migration 88, the valuation reading: the four newest quarters' net income as first filed before the session over the company's value, the share count its filings' covers state times the close, as the share of the same figure at the ends of its own twelve quarters before the session that it stands above, a tie counting half, null where a part of it is missing; a row written before the migration holds none, and the history's rows read it once the history is built again |
| `fill` | TEXT | from migration 94, decimal in code, the open of the session after the setup's own that it is bought at, at the setup's own scale; null while that session is not stored and where its open is not held |
| `past` | TEXT | from migration 94, `stop` where that open sat at or under the plan's stop, `target` where at or over its target, null inside its range and on a heavyweights' setup |
| `return_week` | REAL | from migration 95, the first of the published price and volume factors, each as the catalogue in the core defines it, as it stood on the session over the member's own bars and null where they do not reach, a row written before them null until the history is built again: the return over 5 sessions |
| `return_month` | REAL | the return over 21 sessions |
| `largest_return` | REAL | the largest daily return of the 21 sessions to the session |
| `volatility_month` | REAL | the sample standard deviation of the daily returns of the 21 sessions to the session |
| `residual_volatility` | REAL | the sample standard deviation of the residuals of the daily returns of the 63 sessions to the session on the index's own series' over the same days |
| `beta` | REAL | the slope of the daily returns of the 251 sessions to the session on the index's own series' over the same days |
| `skewness` | REAL | the skewness of the daily returns of the 63 sessions to the session |
| `close_place` | REAL | the mean over the 10 sessions to the session of the close's place in the session's range, a session whose high is its low left out |
| `up_volume_share` | REAL | the share of the 20 sessions' volume traded on sessions closing above the close before |
| `price_volume_correlation` | REAL | the correlation of the daily close change with the daily volume over the 20 sessions to the session |
| `illiquidity` | REAL | the base-10 logarithm of the mean over the 21 sessions to the session of the absolute daily return over the close times the volume |
| `overnight_less_intraday` | REAL | the sum over the 21 sessions to the session of the overnight returns less the sum of the intraday returns |
| `sector_month` | REAL | the return over 21 sessions less its GICS sector fund's between the same two days |
| `sector_quarter` | REAL | the return over 63 sessions less its GICS sector fund's between the same two days |
| `low_ratio` | REAL | the close over the lowest low of the 252 sessions ending on the session |
| `streak` | REAL | the signed count of the consecutive sessions to the session closing the same way on the close before, nought where the session closed level |
| `volume_slope` | REAL | the slope of on-balance volume over the 20 sessions to the session over the mean volume of those sessions |
| `alpha_one` | REAL | Kakushadze's Alpha#1, its rank a member's place among the index's members on the session |
| `alpha_two` | REAL | Kakushadze's Alpha#2 |
| `alpha_three` | REAL | Kakushadze's Alpha#3 |
| `alpha_four` | REAL | Kakushadze's Alpha#4 |
| `alpha_six` | REAL | Kakushadze's Alpha#6, the last of the published factors |
| `insider_net_buy` | REAL | from 19.13, the dollars of the insiders' open-market purchases less their sales filed in the 90 days before the session, over the company's value as the valuation reading works it |
| `insider_buyers` | REAL | the insiders with an open-market purchase filed in those 90 days, counted once each |
| `insider_officer_buy` | REAL | 1 where an officer bought in the open market in those 90 days, 0 where none did |
| `insider_unplanned_sale` | REAL | the dollars of the open-market sales filed in those 90 days whose filing does not tick the Rule 10b5-1 box, over the company's value, null where the days reach before 2023-04-01 |
| `release_results` | REAL | from 20.8 the results answer of the newest results release the night of the session may read that the SEC accepted within the 95 days before it, read by the local model with its names and dates removed under the newest reading version whose history read is complete: 1 better, 0 in line, -1 worse, null not stated, and null where no release is readable or its reading was refused or is not held |
| `release_outlook` | REAL | that release's outlook: 1 raised, 0 kept, -1 lowered or withdrawn, null where none is given |
| `release_tone` | REAL | the tone of management's own words in that release: 1 confident, 0 neutral, -1 cautious |
| `release_demand` | REAL | demand or orders in that release: 1 stronger, 0 steady, -1 weaker, null not stated |
| `rsi_two` | REAL | from 22.2 the 2-session relative strength index on the session, Wilder's, the short-term dip's drop |
| `drop_fall` | REAL | the fall over the 3 sessions to the session, the close 3 sessions before less the session's, in the session's typical moves |
| `drop_largest` | REAL | the largest fall of a single one of those 3 sessions in the typical move standing before it |
| `drop_volume` | REAL | the mean volume of those 3 sessions over the mean of the 50 sessions before them |
| `drop_against_sector` | REAL | the fall over those 3 sessions less the median of the same fall of the members of its GICS sector the index held that session, each in its own typical moves, null where fewer than two of them read one |
| `large_breadth` | REAL | on an S&P 400 or 600 row the S&P 500's breadth on the session, null on an S&P 500 row |
| `fund_over_long` | REAL | the index's own fund's close over its 200-session average, SPY's on an S&P 500 row and IJH's and IJR's on the S&P 400's and 600's |
| `vix_over_median` | REAL | the VIX's close over the median of its closes on the 252 sessions of the exchange before the session |
| `company_value` | REAL | the base-10 logarithm of the company's value on the session as the valuation reading works it, a statistic and never money |
| `fundamentals_score` | REAL | from 22.8 the fundamentals scorecard's checks passed over the checks that applied and were read, null where fewer than five were read |
| `gross_profitability` | REAL | the four newest quarters' gross profit as first filed before the session over the total assets at the newest quarter's end |
| `return_on_assets` | REAL | the four newest quarters' net income over the total assets at the start of the four quarters |
| `return_on_assets_change` | REAL | that return less the same a year before |
| `leverage_fall` | REAL | the long-term debt over the year's average total assets a year before less the same at the newest quarter's end, higher where the debt fell |
| `current_ratio_change` | REAL | the current assets over the current liabilities at the newest quarter's end less the same a year before |
| `share_fall` | REAL | one less the newest share count the covers state over the one standing a year before it, brought across each split between them, higher where the shares fell |
| `turnover_change` | REAL | the four newest quarters' sales over the total assets at their start less the same a year before |
| `gross_margin_year_change` | REAL | the four newest quarters' gross profit over their sales less the same a year before |
| `relative_strength_high` | REAL | from 21.4 the close over the index's own series' close on the session, over the highest such ratio of the 252 sessions to it, 1 at a new high; null under 252 sessions or where the series holds no close by one of their days |
| `insider_cluster_buyers` | REAL | the distinct insiders buying in the open market over the 21 sessions to the session, from the Form 4 filings filed before it; null where the store's insider history does not hold those days |
| `rating_actions_net` | REAL | Yahoo's rating upgrades less downgrades dated over the 21 sessions before the session, from the stock's newest stored answer; null where the store holds no answer or the session is after the answer's ask |
| `estimate_revision_month` | REAL | the current fiscal year's consensus earnings a share over its figure 30 days before, less 1, as the newest quarters fetch on or before the session states them; null before the first fetch or where either is missing |
| `short_interest_share` | REAL | the shares short FINRA last reported before the session over the newest share count the filings' covers state; null while no store holds the reports |
| `business_state_filed` | REAL | from 21.4 the business's state off the SEC's facts as first filed before the session, as the night's place for a state: 0 improving, where both of the two newest filed quarters grew their sales on the same quarter a year earlier and widened their operating margin, 3 deteriorating, where both shrank and narrowed, 1 steady otherwise; null where fewer than two quarters hold the four figures. The swing filter's version leaving off a deteriorating business reads it through the catalogue |
| `stretch_days` | REAL | from migration 146 the entry check's readings, each through its own function over the member's bars to the session: the close over its 20-session average in typical days; null where fewer than 20 sessions or no typical move |
| `stretch_share` | REAL | the share of the stored year's sessions holding the average that stood as far above it or further, in per cent |
| `gain_twenty` | REAL | the gain over the 20 sessions to the session, in per cent |
| `largest_gain` | REAL | 1 where the session's one-day gain is a rise larger than each of the 249 before it, 0 where not; null where fewer than 250 are held |
| `night_volume_ratio` | REAL | the session's volume over the mean of the 50 sessions to it, the session's own among them |
| `gap_days` | REAL | the gap up to the session, its low over the session before's high, in typical days; 0 where none; null where no typical move |
| `highest_since_years` | REAL | the years since an earlier session last closed at or above the session's close, or since the history's first session where none did |
| `older_days` | REAL | the nearest band above the close from the sessions before the stored year, its low over the close in typical days; null where none stands above |
| `one_off_share` | REAL | the largest one-off item the newest results release accepted by the session names, its amount a share over the beat, where tied to earnings a share and a beat above nought is stored; 0 where the release names none; null where no release is stored or the share is not read |
| `other_pass` | INTEGER | from migration 170, on an S&P 400 or 600 pullback row read under its frozen live rule, 1 where the rule's other gates pass the setup on its session as the night read them, its market check at its own level and every part but its own listing, and 0 where they do not, whether or not the rule lists it; null on every other row and on one written before it (see: Each S&P 400 and 600 pullback setup stores whether its live rule's other gates pass it, as the night read them) |

Primary key: `index_code`, `family`, `ticker`, `session_date`. Indexed on `index_code`, `settled` and `session_date`, which the step closing the windows reads by, and from migration 143 on `session_date` and `ticker`, which the filings refresh's second read of the night's rows updates and lists them by.

**The five business readings sit after the readings before them because migration 78 adds them to the table migration 77 created, and from 21.4 the five readings the operator chose at 21.2 sit last, which migration 115 adds, each null until a build or a night writes it.** The night's step writes them from the facts the store held when it ran, and the filings refresh, after the close, has the ledger read them again for the members it refreshed, so a night's row reads every filing the archive posted before its session (see: The SEC's facts are stored as first filed in a table the night reads, and a setup's business readings read those filed before its session).

**The setup ledger writes it in the night after the families, and by hand over the history, and is its own updater and deleter: a night run again replaces its own rows, the build replaces the span's, and the step closes a window of a row the night wrote by updating it once its path ended or its benchmark settled, and from 20.11 sets a drift's row an earlier night wrote under a frozen live rule to passed on the night that rule buys its reaction, never setting one back and never touching a history row, a history row settled by the build alone** (see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood) (see: The history's setups are settled by the build alone, which replays them over the store's own prices after its span) (see: A setup's benchmark leaves out a member whose prices stop before its trade ends, as the sweeps do). Every price is TEXT and every reading REAL, because a reading is a statistic and a plan is money.

**From 27.2b the ledger adds, settles and removes no row of a strategy the operator stopped, here or in `setup_night`, `ledger_summary`, `long_setup`, `long_reading`, `long_outlier` or `departed_setup`,** in the night, the monthly run and a build by hand alike: each row stands as it stood when the strategy was stopped, and every page reads each table without it (see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on).

### setup_night
Grain: one row per index, family and session the ledger read.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | `pullback`, `breakout`, `drift` or, from 19.9, `fundamentals` |
| `session_date` | TEXT | the session |
| `members` | INTEGER | the members the gates were read over, those holding a bar on the session with no gap |
| `setups` | INTEGER | how many of them the family's loose gates passed |
| `live_passes` | INTEGER | how many of those the live rule's own setting passes |
| `source` | TEXT | `night` or `history`, as `setup` carries it |

Primary key: `index_code`, `family`, `session_date`.

**The setup ledger writes it beside the setups and is its own deleter** (see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood). An index the night held no member of on the session has no row. From 20.11 an earlier session's row is written again, by deleting it and inserting it, with its live passes counted on the night a frozen drift buys one of its setups.

### ledger_summary
Grain: one row per index, family and year of the setups' sessions.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | as `setup` carries it |
| `year` | INTEGER | the calendar year of the setups' sessions |
| `setups` | INTEGER | the setups of that year |
| `live_passes` | INTEGER | how many of them the live rule passes |
| `night_rows` | INTEGER | how many a night wrote, which carry a pick |
| `picked` | INTEGER | how many of those the night's list picked |
| `settled` | INTEGER | how many are settled |
| `result_mean` | REAL | the settled setups' mean result, null where none is settled |
| `edge_mean` | REAL | their mean edge, null where none is settled |
| `result_deciles` | TEXT | the nine cut points between the deciles of their results by the nearest rank, comma-separated in the invariant form, null where none is settled |
| `edge_deciles` | TEXT | the same for their edges |
| `refreshed_at` | TEXT | UTC instant of the refresh that wrote it |

Primary key: `index_code`, `family`, `year`.

**The Ledger page's counts, rewritten whole for an index by the setup ledger after each night and each build**, so the page draws them and computes none (see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood). The cut points are statistics and are stored as text only because nine of them sit in one cell; each reads back as the double it was.

### ledger_reading
Grain: one row per index, member and night the ledger read, from 19.2.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the night's session |
| `ticker` | TEXT | the member |
| `readings` | TEXT | the ledger's readings in the catalogue's order as a list in the invariant form, `null` where the night read none |
| `pin` | TEXT | the catalogue's version the readings were read under, as `setup` carries it |

Primary key: `index_code`, `session_date`, `ticker`.

**Every member's readings on a night, written by the setup ledger's night step beside its setups and its own deleter: a night run again replaces its own rows** (see: A pick's card and a stock's page draw what is behind it by heading, its percentiles always and its push where the score passed). A member the night holds no bar for has no row, and the history's build writes none. The readings are statistics, stored as text only because the catalogue's readings sit in one cell; each reads back as the double it was. The read surface reads them for the chart of what is behind a stock, its percentiles among the members and its push on the learned score. From 19.12 the list holds the published factors after every reading before them, with no column added, and a row written before them holds the readings before them alone, which the read surface reads with the ones it lacks as none. From 19.13 it holds the four insider readings after them, and the setup ledger is its updater too: once the night's filings refresh has stored the session before's filings, it writes the night's rows' four insider readings again in place, every other reading left as the step wrote it (see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted). From 27.2c the same pass writes every member's sales growth and how far it moved from the quarter before's again too, from the filings stored by then, so the Fundamentals rules, whose step runs after it, judge a filing on the night it is first read by that filing's own growth (see: The buy range of Quality and Fundamentals and the sales growth Fundamentals reads are corrected before the reshuffle of January 2027). From 20.8 it holds the four release readings after them, and each night's step writes the release readings of the rows of the seven days before the night again in place where they differ from what it reads now, a slot having since read a release those nights could read, every other reading left as written (see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff).

### session_reading
Grain: one row per index, member and session from 2005, the members as they stood with a bar and no gap, from 24.19.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the session |
| `ticker` | TEXT | the member |
| `readings` | TEXT | the ledger's readings in the catalogue's order as a list in the invariant form, `null` where none was read, as `ledger_reading` holds them |
| `pin` | TEXT | the catalogue's version the readings were read under |
| `source` | TEXT | `build` where the build worked them from the long history, `night` where a night stored the session and its own row was copied |

Primary key: `index_code`, `session_date`, `ticker`.

**Every member's readings on every session, written by the setup ledger alone, its insert, its updater and its one deleter** (see: The readings for every stock on every session are built once before the reviewer, the picker's comparison reading the same plan on every stock until then). From the 24.19 correction `ledger-build --every-session --index --again --word` writes every session the build worked once more, from the session `--from` names or the first, each cleared of its `build` rows and written whole in its chunk's own transaction, so a member the corrected reader no longer counts on a session leaves no row there; a session the nights stored keeps its `night` rows as they stand, and nothing else deletes a row (see: The every-session table reads four readings at the traded price and three over a fixed length of history, the night's own). `ledger-build --every-session --index` works each session the table holds no row of under the catalogue's version now over the long history reader's history, each member's readings as the night works them, and where `ledger_reading` holds the session copies the night's own rows instead; each night's step copies its own rows and those of the 14 days before it again in its own transaction, their insider, business and release readings having been rewritten in place since, and copies the night's rows once more in the transaction that reads their insider readings again, so a copied row is the night's as it stands. A row is replaced only by a later copy of the night's own row or by a build under another version. The readings are statistics, stored as text only because the catalogue's readings sit in one cell. Read by the build to go on from where it stopped and by its check, and by no card or page, and by no night or rule but a night whose standing rules name a recipe in what they also require, which reads the sessions before it that the recipe's line reads back (see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings); and from 25.4 by the verdict sums outside the night, for each closed pick's beta on the night that listed it (see: A pick's beta is its ledger reading on its night, and its result after beta takes its fund's move times that beta).

### session_reading_year
Grain: one row per index and year of `session_reading`, from 24.19.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `year` | INTEGER | the sessions' year |
| `rows` | INTEGER | the year's rows on the index |
| `sessions` | INTEGER | the year's sessions holding a row |
| `night_sessions` | INTEGER | the year's sessions `ledger_reading` holds, whose rows are the night's own |
| `first_session` | TEXT | the year's first session holding a row |
| `last_session` | TEXT | the year's last session holding a row |
| `counted_at` | TEXT | UTC instant of the count |

Primary key: `index_code`, `year`.

**Each index's years of every member's readings on every session, counted by the setup ledger, its own deleter: a count replaces the years it counts** (see: The readings for every stock on every session are built once before the reviewer, the picker's comparison reading the same plan on every stock until then). A build counts every year of its index at its end, and each night's step the years its copy reaches into. Read by the History page alone, so it draws the coverage without counting the rows.

### promotion_case
Grain: one row per monthly run's month, index, setup and variant meeting the rule, from 24.22.

| Column | Type | Notes |
|---|---|---|
| `month` | TEXT | the monthly run's month, `yyyy-MM` |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setup the variant runs beside |
| `variant` | TEXT | the variant's account key |
| `night` | TEXT | the newest night the case's figures were worked as of |
| `figures` | TEXT | the case as the case for promotion reads it, its records over the same nights and over the long history, its three conditions and its picks, as one JSON object |
| `figures_key` | TEXT | the first 32 hex characters of the SHA-256 of `figures`, which a case's words are kept under |
| `stored_at` | TEXT | UTC instant of the store |
| `run_id` | TEXT | the monthly run that stored it |

Primary key: `month`, `index_code`, `family`, `variant`.

**Each case standing at a monthly run, inserted by the monthly run's cases step alone and never updated or deleted** (see: The monthly run stores each case standing from Paper trading's accounts in Core, and the local run writes its words). The step works Paper trading's accounts on each index as of the newest night through the core's one function and stores each variant meeting the rule with its figures, whether or not the page is read, the long history's figures as the newest long test stored them; a month's case is stored once. Read by the local run's case words alone.

### promotion_case_words
Grain: one row per index, setup, variant and stored case's figures asked of the local model, from 24.22.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setup |
| `variant` | TEXT | the variant's account key |
| `figures_key` | TEXT | the stored case's figures the words were asked over |
| `pin` | INTEGER | the reading pin the model was checked against |
| `version` | TEXT | the instruction's version |
| `outcome` | TEXT | `answered` or `refused` |
| `cause` | TEXT | why the answer was refused, null when answered |
| `for_words` | TEXT | the case for, null when refused |
| `against_words` | TEXT | the case against, null when refused |
| `answer` | TEXT | the answer as the model sent it, null where none came |
| `model` | TEXT | the pin's model that wrote it |
| `seconds` | REAL | the answer's seconds, a statistic |
| `asked_at` | TEXT | UTC instant of the ask |
| `run_id` | TEXT | the run that asked |

Primary key: `index_code`, `family`, `variant`, `figures_key`.

**The local model's case for and case against over each stored case's figures, inserted by the local run's case words alone and never updated or deleted** (see: The monthly run stores each case standing from Paper trading's accounts in Core, and the local run writes its words). Asked once for each figures a monthly run stores, so words are asked again only where a later run stored a case's figures changed, and the earlier rows stay as the case's history; an answer holding a number, a ticker or a company's name is asked once more and then kept refused with its cause. Read by the case for promotion, which draws the newest answered words with their day and model and code's own sentences where none is answered.

### trade_story
Grain: one row per index, account, ticker, listing night and telling of a finished trade an account in words was asked for, from 26.20.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `who` | TEXT | the account that held it, as `plan_state` names it |
| `ticker` | TEXT | the stock |
| `listed` | TEXT | the session of the night that picked it |
| `telling` | INTEGER | 1 for a trade's first account and 2 for the one written again, no other value taken |
| `bought_on` | TEXT | the session it was bought |
| `sold_on` | TEXT | the session it sold |
| `facts` | TEXT | the numbered facts code handed the model, a JSON list of sentences in their order |
| `outcome` | TEXT | `written` or `not-written` |
| `cause` | TEXT | why the last answer was refused, null when written |
| `words` | TEXT | what happened and why, each a JSON list of sentences with the numbers of the facts each rests on, null when not written |
| `answer` | TEXT | the last answer as the model sent it, null where none came |
| `tries` | INTEGER | how many times it was asked, at most 4 |
| `pin` | INTEGER | the reading pin the model was checked against |
| `version` | TEXT | the account's own instruction's version |
| `model` | TEXT | the pin's model that wrote it |
| `seconds` | REAL | the seconds its answers took together, a statistic |
| `written_at` | TEXT | UTC instant the row was written |
| `run_id` | TEXT | the run that asked |

Primary key: `index_code`, `who`, `ticker`, `listed`, `telling`.

**The local model's account of each finished trade, inserted by the story writer alone and never updated or deleted, the table's triggers refusing both** (see: A finished trade's account is written by the local model from figures code supplies). A trade is asked once: an answer stating what its facts do not hold is asked again up to three times naming each thing refused, and after the last the trade is stored as not written with its cause. A trade whose first row's facts name the day of the buy as its largest day is asked once more from corrected facts, its answer a second row beside the first (see: An account whose facts named the day of the buy as the largest day is written once more and stands beside the first), and from 27.1a so are the two trades the operator named, one whose account named another stock and one whose account rested on a false reason for its sale (see: An account naming another stock or giving another reason than its page is refused); every row the table held before `telling` stands as 1. Read by the replay of the trade, which draws the newest row's sentences, for those two the first's until the second is written, why none could be written, or that none is written yet, and by the story writer's check, which prints each account those two refusals would have refused and writes nothing.

### order_news_pin
Grain: one row per version of the question asked about a story before a buy, from 27.1.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the version, 1 the first |
| `model` | TEXT | the model that answered the probe |
| `model_file` | TEXT | its file, by its path inside the runtime's own folder of models |
| `sha256` | TEXT | the file's SHA-256, hashed whole as the version was written |
| `size` | INTEGER | the file's bytes |
| `modified` | TEXT | UTC instant the file was last changed |
| `runtime_name` | TEXT | the runtime that served it |
| `runtime_version` | TEXT | its version |
| `question_version` | INTEGER | the question's own version |
| `question_sha256` | TEXT | the SHA-256 of everything that decides what the model is sent and how its answer is read: every look's words and shapes, the third's for each kind it is put to, how a text is numbered and cut, and what takes the names out of it |
| `temperature` | REAL | the asks' temperature |
| `seed` | INTEGER | the asks' seed |
| `answer_tokens` | INTEGER | the most tokens an answer may run to |
| `context` | INTEGER | the window the model was loaded with |
| `written_at` | TEXT | UTC instant the row was written |
| `run_id` | TEXT | the run that wrote it |
| `base_sha256` | TEXT | from migration 223, the SHA-256 of the same for the first two looks alone, null on a row written before it, whose whole question is those two |

Primary key: `id`.

**The model and the question a morning's answers were given under, inserted by the order news reader alone, by hand with `order-news --pin`, and never updated or deleted, the table's triggers refusing both** (see: A pinned local model answers one fixed question about each story before a buy, and code decides the order). A row is written only where a part other than the runtime differs from the newest. Two versions whose first two looks were sent the same way hold one `base_sha256`, and an answer to those looks given under one stands under the other. The reader asks under the newest row alone: where the model's file, its window or the question stands other than the row says, it asks nothing and every order it would have asked for reads as not read. The file is hashed whole on a week's first run and compared by its size and its modified time on the others.

### order_news_read
Grain: one row per run, stock and first day its news was asked from, from 27.1.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run that fetched it |
| `ticker` | TEXT | the stock |
| `from_day` | TEXT | the first day asked for |
| `through` | TEXT | the last day asked for |
| `stories` | INTEGER | how many stories the provider returned, copies and other companies' among them |
| `news_cause` | TEXT | why its news could not be read, null where it was |
| `cik` | TEXT | the number the SEC holds it under, null where none is on file |
| `filings` | INTEGER | how many of its filings of the days the order needs were new and kept |
| `filings_cause` | TEXT | why its filings could not be read, null where they were or none is on file |
| `read_at` | TEXT | UTC instant the fetch ended |

Primary key: `run_id`, `ticker`, `from_day`.

**Each fetch of a stock's news and filings, inserted by the order news reader alone and never updated or deleted, the table's triggers refusing both** (see: Every story and filing read before a buy is kept for good). A later read asks only from the last day already covered less three days, since a story can reach the provider late. A fetch with a cause covers nothing, and neither does a run in which the provider returned no story for any stock at all.

### order_story
Grain: one row per stock and story or filing fetched, from 27.1.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock it was fetched for |
| `story_id` | TEXT | the first 32 hex characters of the SHA-256 of a story's address, instant and title; a filing's accession number |
| `source` | TEXT | `news` or `filing`, constrained in the table |
| `published_at` | TEXT | UTC instant the story came out, or the SEC accepted the filing |
| `title` | TEXT | a story's title as sent; a filing's form with what its items are about |
| `link` | TEXT | the story's address, or the filing's index page at the SEC, null where a story carries none |
| `site` | TEXT | the site it came from, `SEC filing` for a filing |
| `form` | TEXT | a filing's form, null for a story |
| `items` | TEXT | a filing's item numbers joined by commas, null where it carries none |
| `state` | TEXT | what the read that fetched it did with it: `asked`, `listed` where only its form and day are kept, `dropped` where code kept it from the model, or `copy` |
| `why` | TEXT | why code dropped it, null otherwise |
| `copy_of` | TEXT | the copy of the same story the model is asked, null otherwise |
| `text_gzip` | BLOB | the whole text as sent, compressed, null where it is only listed |
| `text_sha256` | TEXT | the text's SHA-256, null with it |
| `characters` | INTEGER | the text's length, null with it |
| `fetched_at` | TEXT | UTC instant it was fetched |
| `run_id` | TEXT | the run that fetched it |

Primary key: `ticker`, `story_id`.

**Every story and filing the reader was sent, kept whole, inserted by the order news reader alone and never updated or deleted, the table's triggers refusing both** (see: Every story and filing read before a buy is kept for good). A story is another company's, or nobody's, by its title and opening, and what the tool's test of a source refuses is dropped after that. `state` is what the first read made of it: a later read judges the kept words again by the tests as they then stand. Read by the order news reader alone.

### order_story_answer
Grain: one row per stock, story, version of the question and run that asked, from 27.1.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock |
| `story_id` | TEXT | the story or filing, as `order_story` numbers it |
| `pin` | INTEGER | the version of the question, as `order_news_pin` numbers it |
| `run_id` | TEXT | the run that asked |
| `answer` | TEXT | `yes`, `no` or `cannot tell`, null where code could not read one |
| `kind` | TEXT | the kind of news it named, `none` for none of the list |
| `sentence` | INTEGER | the number of the sentence it rests on, 0 the title |
| `words` | TEXT | that sentence as it was written, null where the answer is no yes |
| `cause` | TEXT | why no answer was read, or why a yes was taken as one it could not tell, null otherwise |
| `second` | TEXT | the second look's answer to the title and that sentence alone, null where none was read or none was owed |
| `second_cause` | TEXT | why no second answer was read, null otherwise |
| `sentences` | INTEGER | how many sentences of the text were sent, the title among them |
| `whole` | INTEGER | 1 where the whole text was sent and 0 where it was cut |
| `prompt_tokens` | INTEGER | the first look's prompt in tokens, null where the runtime gave none |
| `seconds` | REAL | the seconds its asks took together, a statistic |
| `asked_at` | TEXT | UTC instant of the first ask |
| `third` | TEXT | from migration 223, JSON: the third look's answer, whom the sentence is about as the text writes it and each fact it was asked for in one word of its list; null where none was read or none was owed |
| `third_cause` | TEXT | from migration 223, why no third answer was read, null otherwise |
| `carried_from` | INTEGER | from migration 223, the version its first two answers were given under, where this row takes them from one whose first two looks were sent the same way; null where they were asked for it |

Primary key: `ticker`, `story_id`, `pin`, `run_id`.

**The model's answers to one story, inserted by the order news reader alone as each arrives and never updated or deleted, the table's triggers refusing both** (see: A pinned local model answers one fixed question about each story before a buy, and code decides the order). A story is asked once under a version, and again only where no answer could be read. A yes its second look also answered yes, of any kind but an analyst's cut, is put to the third look, which says what the text states and never whether it is bad; code decides that from what it states, the story's own day, the company's results, its filings and what the shares did, each time an order is read, so no verdict is stored here (see: A lowered forecast stops a buy whatever the shares did, and a small miss only where they fell on it). An answer given by any model but the version's own is not kept. Read by the order news reader alone, and by no rule, account or page.

### order_story_whose
Grain: one row per stock, story, question, version of the morning's settings and run that asked, from migration 237.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock |
| `story_id` | TEXT | the story, as `order_story` numbers it |
| `question_sha256` | TEXT | the SHA-256 of the question the labels ask, its words, its shape and the lengths a story is cut at, with the second question an analyst's story is asked |
| `pin` | INTEGER | the version of the morning's settings and its model, as `order_news_pin` numbers it |
| `run_id` | TEXT | the run that asked |
| `about` | TEXT | whose news it is: `its news`, `only named` or `another company of the same name or ticker`, null where no answer could be read |
| `says` | TEXT | what the story says of the company, null where it holds a figure or where the question was not put because the words settle whose it is |
| `kind` | TEXT | the kind of story, one of the nine keys, null where that question was not put or gave no answer |
| `direction` | TEXT | `positive`, `negative` or `neutral`, null with the kind |
| `change` | TEXT | what an analyst changed: `rating cut`, `price target cut`, `rating raised`, `price target raised` or `none of these`, null where he was not asked of |
| `cause` | TEXT | why no answer could be read, null where one was |
| `seconds` | REAL | the seconds its asks took together, a statistic |
| `asked_at` | TEXT | UTC instant |

Primary key: `ticker`, `story_id`, `question_sha256`, `pin`, `run_id`.

**Whose news a story read before a buy is, inserted by the order news reader alone as each answer arrives and never updated or deleted, the table's triggers refusing both** (see: Every news line is about the right company and says what its story says, whether or not it stops a buy). It is asked only where the answer decides something: of a story whose title and opening name the company nowhere, before any look at it; and after the looks of one they both held, of an analyst's or a writer's view, and of one the shares fell far on. A filing is never asked of. An answer stands for its story while the question and the model stand, and nothing is asked before the marked stories were read under both (see: A change of the news question or its model goes live only after the marked stories are read again). Read by the order news reader alone, and by no rule, account or page.

### order_news
Grain: one row per day, time of the read, index, account, stock, night it was picked and run, from 27.1.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the trading day the order could buy on |
| `slot` | TEXT | which read it was: `08:30`, `10:00`, `15:00` or `16:30` by the New York clock, `hand` for one by hand, or `trade` for a paper trade or a waiting order read in the trial of the question |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `who` | TEXT | the account the order belongs to, as `plan_state` names it |
| `ticker` | TEXT | the stock |
| `listed` | TEXT | the session of the night that picked it |
| `run_id` | TEXT | the run that read it |
| `family` | TEXT | the strategy, null for the AI stock picker's and its trained partner's |
| `last_day` | TEXT | the last trading day the order may buy on |
| `price` | TEXT | its buy price, the most a book's order pays, null where it buys at the next open |
| `stops` | INTEGER | 1 where a reason found keeps the order from buying, 0 for an order of the picker's or of an account it is compared with, which a buyout alone stops, and 1 there too on a day one does |
| `binds` | INTEGER | 1 for the read before the open, whose answer the account follows on each order it stops; 0 for a check's, one by hand and one of the trial |
| `state` | TEXT | `clear`, `held` where a reason stops it, or `shown` where one was found on an order it does not stop |
| `reasons` | TEXT | every reason that applies, `your-word` from 27.3i where the operator held it that day, `not-read`, `bought-out` from 27.2d where its company has agreed to be bought out and the deal stands, `bad-news`, `not-settled` where a story waits for its shares' next whole session or its filing, `bad-industry-news` from 27.3j where news of its industry holds it, and `results`, joined by commas, empty where none does |
| `detail` | TEXT | JSON: the days read, what could not be read and why, the results date, each bad story within its 10 trading days and past them, one that stops a buy by its shares' fall with how far they fell, each that waits and for what, each both looks held and code let go with why, the analysts' cuts, how many stories were unclear and the fund it fell with; from 27.2d the filing its company agreed to be bought out in with the sentence that says so, and how its index's fund moved over the last trading day and the last 5, null where its closes are not stored; from 27.3i the operator's reason where they held it that day; from 27.3j its industry's news where an event holds it or held it, the story and its sentence, whether it stops the day, the day it may buy again from, why the industry's news could not be read where it could not, and how far the stock stood from its last close before the open; from 27.3k beside each bad story what happened in plain words where a filing tells it, how far the stock had moved from its last close before the story by its latest, whether it had traded a whole session since and held its price, and what keeps its ten days whatever the price does; from 28.7a beside an analyst's story what he changed; the last instant the stories let go are told through and the day the order could buy again from; and whether an event the industry's news tells of had been settled from by the morning that found it |
| `pin` | INTEGER | the version of the question, null where none was written |
| `read_at` | TEXT | UTC instant it was answered |

Primary key: `session_date`, `slot`, `index_code`, `who`, `ticker`, `listed`, `run_id`.

**Each order's answer each time its stock's news was read, inserted by the order news reader alone and never updated or deleted, the table's triggers refusing both** (see: An order buys only on a morning its news and filings and next results were read and nothing stops it). Code writes it from the stored stories and answers: an order is held where its news, its filings or its results date could not be read, from 27.2d where its company has agreed to be bought out and the deal stands (see: A company that has agreed to be bought out is bought by no order while the deal stands), where a bad story or filing, by its words or by a fall of three typical days on it, is within 10 trading days of its own date and from 27.3k has not been let go by a stock that held its price (see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own), where a story would stop it by what is still to come, from 27.3j where news of its industry holds it (see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled), or where its results are due within 5 trading days, and every reason that applies is kept. An industry's event is taken up each day from the newest earlier day's answers for the stock, whichever read of that day gave them, and so from 27.3k is how far its bad stories were let go. How its index's fund moved is told beside them and is a reason for nothing (see: Each order's check before the open tells how its index's fund moved, and holds no order for it). An order the morning's read never reached is written as not read. From 27.3i an order the operator holds for the day gets one more row beside the morning's, that answer with their reason added and a run of its own, and the newest row that binds is the one read (see: The operator's word holds a strategy's order from buying for one day, written beside the morning's answer and never over it). From 28.7a so does an order whose stock had a story marked as the wrong one, or taken back, since its morning was read: the 10 am or the 3 pm check writes that morning's answer once more without the story, under a run of its own (see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question). From 27.2 the read before the open binds: the first trading day holding a row that binds is the first the check stops a buy on, and from it a morning with no clear answer keeps the account from buying that day, whether its answer was held or none stands. A check reads again the news of each stock an order reached its price in, and its answer binds nothing: it adds to the order's line what came out since. From 27.2a the trial's newest answers on the paper trades, read over a copy of the store, are added here by the same writer under slot `trade`, each with the run that gave it and this store's own version in `pin`, which asked the same question of the same model; their stories and the model's answers stay in the copy (see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page). Read by Paper reads, which gives the accounts' step the mornings each order was clear, the pages each order's line and the report what was known of each trade before its buy, and by the order news reader; no rule reads it (see: Each strategy runs on paper without the news check beside its account).

### order_agreement
Grain: one row per stock and 8-K read for whether its company has agreed to be bought out, from 27.2d.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock it was fetched for |
| `accession` | TEXT | the filing's accession number |
| `form` | TEXT | its form, `8-K` or `8-K/A` |
| `items` | TEXT | its item numbers joined by commas, null where it carries none |
| `published_at` | TEXT | UTC instant the SEC accepted it |
| `title` | TEXT | its form with what its items are about |
| `link` | TEXT | its index page at the SEC |
| `text_gzip` | BLOB | its own words with its press release's, compressed, no other paper filed on it among them |
| `text_sha256` | TEXT | the words' SHA-256 |
| `characters` | INTEGER | the words' length |
| `fetched_at` | TEXT | UTC instant it was fetched |
| `run_id` | TEXT | the run that fetched it |

Primary key: `ticker`, `accession`.

**Each report a company's own sale can be told from, inserted by the order news reader alone and never updated or deleted, the table's triggers refusing both** (see: A company that has agreed to be bought out is bought by no order while the deal stands). It holds every 8-K of the three years before the day that reports an agreement, one ended or a change of control, by its items 1.01, 1.02 and 5.01, and every 8-K of the days the stock's news is read whatever it reports. A report is fetched once and kept, and each morning code reads the kept words again by the rule as it stands, so no verdict is stored here. It stands apart from `order_story`, which holds what the model is asked about, since no model reads a report for this. Every member of the three indexes has its reports kept here and not only a stock with an order, since the accounts the AI stock picker is compared with may buy any member (see: A buyout stops the AI stock picker's buys and those of every account it is compared with). Read by the order news reader alone.

### stock_deal
Grain: one row per stock and day on which a read before a buy found its company newly being bought out or no longer so, from migration 231.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock |
| `from_day` | TEXT | the trading day the read was for, from whose open the row holds |
| `stands` | INTEGER | 1 where the company is being bought out from that day, 0 where it is no longer |
| `accession` | TEXT | the filing that told of the deal, null where it no longer stands |
| `published_at` | TEXT | UTC instant the SEC accepted that filing, null where it no longer stands |
| `title` | TEXT | that filing's title, null where it no longer stands |
| `link` | TEXT | its index page at the SEC, null where it no longer stands |
| `sentence` | TEXT | its sentence that says so, as it was filed, null where it no longer stands |
| `read_at` | TEXT | UTC instant it was read |
| `run_id` | TEXT | the run that read it |

Primary key: `ticker`, `from_day`, `run_id`.

**The days each stock's company began being bought out and stopped being so, inserted by the order news reader alone and never updated or deleted, the table's triggers refusing both** (see: A buyout stops the AI stock picker's buys and those of every account it is compared with). A row is written only where a read finds something other than the newest row of its stock holds, so what stands on a day is the newest row from that day or before it, and a stock with no row has had no deal found. A row is never dated before the day it was read for, so nothing bought before the check was live is unmade by it. A read that could not reach a company's reports writes nothing and leaves what stood standing. Paper reads hands the rows to every account of the AI stock picker's and to every account it is compared with, which is how a page, the night's order changes and the verdict sums each leave such a stock unbought on the same days. No account of the 18 strategies reads it: theirs are held by `order_news`.

### industry_story
Grain: one row per story of the market's that is tagged with a stock an order could buy or with one of the four largest companies of its industry, from 27.3j of the stories since the last close and from 27.3k of those since half past eight in New York on the trading day before (see: The industry's news is read from the previous morning's check on, and an event the stock has settled from holds nothing).

| Column | Type | Notes |
|---|---|---|
| `story_id` | TEXT | the story, by a hash of its link, its instant and its title, as `order_story` numbers one |
| `published_at` | TEXT | UTC instant it came out |
| `title` | TEXT | its title |
| `link` | TEXT | its address, null where the provider gave none |
| `site` | TEXT | the site that published it |
| `tickers` | TEXT | JSON: the American listings the provider tagged it with |
| `state` | TEXT | `asked` where it is put to the model, `dropped` where the test of a source refuses it, `copy` where another story of the same words is asked in its place |
| `why` | TEXT | why it was dropped, null otherwise |
| `copy_of` | TEXT | the story asked in its place, null unless it is a copy |
| `text_gzip` | BLOB | its text, compressed |
| `text_sha256` | TEXT | the text's SHA-256 |
| `characters` | INTEGER | the text's length |
| `fetched_at` | TEXT | UTC instant it was fetched |
| `run_id` | TEXT | the run that fetched it |

Primary key: `story_id`.

**Each story an industry is read by before a buy, inserted by the order news reader alone and never updated or deleted, the table's triggers refusing both** (see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled). It stands apart from `order_story`, which holds a stock's own stories a row a stock: a story here belongs to no one stock and stands once whichever orders it reached. Read by the order news reader alone.

### industry_story_answer
Grain: one row per story, look, what the look was about, wording, version of the question and run that asked, from 27.3j.

| Column | Type | Notes |
|---|---|---|
| `story_id` | TEXT | the story, as `industry_story` numbers it |
| `look` | TEXT | `event`, whether it tells of something that has just happened and harms an industry, a place or a supply; `states`, what the sentence a yes rests on states read by itself; `company`, whether that harms one company; or `since`, what it tells beside an event known for the stock already |
| `about` | TEXT | the stock for `company`, the story of the event known for it for `since`, and empty for `event` and `states` |
| `question_sha256` | TEXT | the hash of the look's words, its shape and how the story is cut, and from 27.3k for `event` when the news was last read, since what is new on one morning is old on the next |
| `pin` | INTEGER | the version of the question of a company's own news whose model and settings answered, as `order_news_pin` numbers it |
| `run_id` | TEXT | the run that asked |
| `answer` | TEXT | `yes`, `no` or `cannot tell`; for `states` `an event`, `a plan, a threat or a proposal`, `a trend or a lasting state`, `a move in shares or prices alone` or `an opinion, a forecast or a count`; for `since` `same`, `worse` or `another`; null where code could not read one |
| `detail` | TEXT | for `event` its kind and whom it harms, for `company` what of the company it harms, null otherwise |
| `sentence` | INTEGER | for `event` the number of the sentence that states it, 0 the title, null otherwise |
| `words` | TEXT | that sentence as it was written, null otherwise |
| `cause` | TEXT | why no answer was read, null where one was |
| `prompt_tokens` | INTEGER | the prompt in tokens, null where the runtime gave none |
| `seconds` | REAL | the seconds its asks took together, a statistic |
| `asked_at` | TEXT | UTC instant it was asked |

Primary key: `story_id`, `look`, `about`, `question_sha256`, `pin`, `run_id`.

**The model's answers of an industry's news, inserted by the order news reader alone as each arrives and never updated or deleted, the table's triggers refusing both** (see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled). An answer stands for every later read that would put the same words to the same model at the same settings, so a check of the day asks only what is new. What an order's day comes to is no answer of the model's and stands in `order_news`: the event that holds the stock, the day it may buy again from, why its industry's news could not be read and how far the stock stood from its last close before the open. Read by the order news reader alone, and by no rule, account or page.

### promotion_press
Grain: one row per press on the case for promotion, from 24.23.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the press, in the order pressed |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setup |
| `variant` | TEXT | the variant's account key |
| `press` | TEXT | `promote`, `keep` or `undo`, constrained in the table |
| `undoes` | INTEGER | for an Undo, the press it undoes; null otherwise |
| `month` | TEXT | the newest monthly run's month the press was made at, null where none stored a case |
| `pressed_at` | TEXT | UTC instant of the press |

Primary key: `id`.

**The operator's word on a case, inserted by the read surface alone and never updated or deleted** (see: A promotion swaps a running revision and its variant at the start of the next night that runs, each carrying its own record). No press is written from 2026-11-15 on, whatever the date, while no page of a proposed revision offers its approval, so the table holds none (see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker). A Promote is written only for a variant whose case stands at the newest monthly run, one waiting a setup an index; an Undo only naming a promotion of the setup. Read by Paper reads, which the case page and the promotion swap read the presses through.

### promotion_swap
Grain: one row per press the night answered, from 24.23.

| Column | Type | Notes |
|---|---|---|
| `press_id` | INTEGER | the press answered |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setup |
| `applied` | INTEGER | 1 where the night swapped, 0 where it answered without a swap |
| `words` | TEXT | what the night did, or why it did nothing |
| `revision` | INTEGER | the revision the swap made, null where none |
| `promoted` | TEXT | the name whose settings became the running revision's, null where none |
| `running` | TEXT | the running revision's name |
| `replaced` | TEXT | the name the settings it replaced run on under |
| `carries` | TEXT | JSON, each record carried: the name it counts to, the name it was kept under and its sessions |
| `night` | TEXT | the session the swap runs from |
| `swapped_at` | TEXT | UTC instant of the answer |
| `run_id` | TEXT | the night that answered |

Primary key: `press_id`.

**The night's answer to each press, inserted by the promotion swap alone at the start of the swing filter's step and never updated or deleted** (see: A promotion swaps a running revision and its variant at the start of the next night that runs, each carrying its own record). Its register writes go through the candidate registrar in one transaction, and the answer is written after them. Read by Paper reads, whose accounts read the carries of every swap applied by the night they show and not undone by then.

### notebook
Grain: one row per idea and test, from 24.26.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the row, in the order written |
| `entered_at` | TEXT | UTC instant it was written |
| `source` | TEXT | `the researcher`, `the monthly run`, `a search over the long history`, `a plan test`, `the operator`, `the idea box` or `the picker`, constrained in the table |
| `source_key` | TEXT | the source row a fill read it from, unique; null for a line the tester wrote |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`; null for an idea naming no index |
| `family` | TEXT | the setup its event names; null for an idea naming none |
| `words` | TEXT | the idea in plain words |
| `line` | TEXT | its canonical grammar line; null where the grammar does not write it |
| `built_on` | TEXT | what it was built on |
| `early_picks` | INTEGER | its picks with a result over 2005 to 2018; null where its source read none |
| `early_edge` | REAL | their mean edge after costs per $1 risked against the benchmark |
| `late_picks` | INTEGER | its picks with a result from 2019 |
| `late_edge` | REAL | their mean edge |
| `blocks` | INTEGER | the blocks of 63 sessions its gate read |
| `adjusted` | REAL | its adjusted p-value in its run's step-down; null under the floor of blocks |
| `bar` | REAL | the bar its run was held to |
| `verdict` | TEXT | `passed`, `near miss`, `failed` or `waiting`, constrained in the table |
| `why` | TEXT | why, in words |
| `tested_on` | TEXT | the newest session its test read; null for an idea waiting to be tested |
| `run_id` | TEXT | the run that wrote it |

Primary key: `id`.

**Inserted by the one tester and by the notebook's fill alone, and never updated or deleted** (see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from). Its triggers refuse an update, a delete and an insert naming a row or a source row it holds, so an idea tested again is a row of its own. Read by the read surface for the Improvement loop page and by the tester, which refuses a line it holds. From migration 162, the 24.26 correction, the table is strict, so a value of the wrong type is refused as the tables written beside it refuse one, rebuilt with its rows copied across first and its triggers made again.

### survivor
Grain: one row per idea the one tester passed, from 24.27.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the survivor, in the order written |
| `notebook_id` | INTEGER | the notebook's row of the test it passed, unique |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setup its event names |
| `line` | TEXT | its canonical grammar line |
| `cuts` | TEXT | JSON: each reading its line reads and the nine cut points between its tenths over 2005 to 2018 |
| `passed_on` | TEXT | the newest session the test that passed it read |
| `entered_at` | TEXT | UTC instant it was written |
| `run_id` | TEXT | the test's run |

Primary key: `id`.

### survivor_state
Grain: one row per state a survivor reached, from 24.27.

| Column | Type | Notes |
|---|---|---|
| `survivor_id` | INTEGER | the survivor |
| `at` | TEXT | UTC instant |
| `state` | TEXT | `queued`, `registered` or `retired`, constrained in the table |
| `candidate` | TEXT | the name it registered under; null while queued and for one retired from the queue |
| `why` | TEXT | why, in words |
| `run_id` | TEXT | the run that wrote it |

Primary key: `survivor_id`, `at`, `state`.

### survivor_pick
Grain: one row per survivor, session and stock it was walked to while it queued, from 24.27.

| Column | Type | Notes |
|---|---|---|
| `survivor_id` | INTEGER | the survivor |
| `session_date` | TEXT | the night |
| `ticker` | TEXT | the stock |
| `last_close` | TEXT | decimal in code: the night's close |
| `typical_move` | REAL | the stock's typical daily move that night |
| `run_id` | TEXT | the night that stored it |

Primary key: `survivor_id`, `session_date`, `ticker`.

**Inserted by the survivors' desk alone, and never updated or deleted** (see: A survivor that has to queue is walked each night as a record drawn among no buys and carries it when a slot opens). A survivor is written when the tester passes it and queued at once with what it waits for, from 28.5c registering by hand alone on the operator's word through `survivor-start`, where until then it registered at once in its setup's room (see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices); a state is written where it differs from the survivor's last, so a survivor queued for one reason night after night holds one row for it; and a queued survivor's picks are stored each night it queues, a night the step was stopped on by the next one that finishes (see: No step after the night's close carries the night's deadline, and a queued survivor is walked to every night its step missed), its record walked from them when the page is read. From the 24.35 correction of 2026-12-06 the worker's `survivor-retire` writes a queued survivor's `retired` state by hand on the operator's word, its `candidate` null, its `why` the operator's words and its `run_id` under `survivor-retire-` and its instant; nothing else is written, its picks stay and no night walks it again (see: A queued survivor is retired by hand on the operator's word with why, its picks kept and no night walking it again). Read by the read surface for the Improvement loop page, and from 24.38 for Tonight's card of the stocks about to report, which says none of them is a buy, and drawn among no buys anywhere (see: The earnings announcement premium buys at most 5 new stocks a night on an index, ordered by how its past reports crowded its trading).

### survivor_book_night
Grain: one row per night a passed book idea ran on paper, from 24.37b.

| Column | Type | Notes |
|---|---|---|
| `survivor_id` | INTEGER | the survivor, whose family is `book` |
| `session_date` | TEXT | the night |
| `worth` | REAL | the book's account at the close, 1 at its first night |
| `benchmark` | REAL | the index's members held equally over the same nights, 1 at its first night |
| `invested` | REAL | the share of the account in stocks at the close |
| `reshuffled` | INTEGER | 1 on a night the book reshuffles at the next open |
| `leaders` | TEXT | JSON: the members leading it at the close, highest first |
| `run_id` | TEXT | the night that stored it |

Primary key: `survivor_id`, `session_date`.

**Inserted by the survivors' desk alone, and never updated or deleted** (see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues). A book's nights are written while it queues and none after it registers. Each night not yet stored is written by the night's step, so a night the step missed is written by the next. Read by the read surface for the Improvement loop page alone, and drawn among no buys anywhere.

### waiting_variant
Grain: one row per background variant entered to wait for a slot in a family holding nine, from the 24.19 correction of 2026-11-27.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the variant's number, the first entered the lowest |
| `candidate` | TEXT | the name it registers under where the operator starts it, the live rule's with its moves in words |
| `live` | TEXT | the live rule it moves from, as the register holds it |
| `evaluator` | TEXT | the live rule's evaluator |
| `moves` | TEXT | JSON: the settings it moves and their values, the floor under an order at a level with the ceiling off |
| `walked_from` | TEXT | the newest session the bar store held when it was entered; its live rule's orders placed after it are walked |
| `entered_at` | TEXT | UTC instant it was entered |
| `evidence` | TEXT | the ruling it was entered on |
| `run_id` | TEXT | the register command that entered it |

Primary key: `id`. `candidate` is unique.

**Inserted by the candidate registrar alone, and never updated or deleted** (see: A background variant a full family has no room for is walked each night from its live rule's own orders and registers in the first slot that frees). `register --background` enters a variant moving the floor alone where its family holds nine; one moving anything else into a full family is refused. Until 28.5c the night registered it once a slot freed; from then on it is walked and waits for the operator's yes (see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices). A variant registered since stands in `candidate_register` under the same name, and its row here stays as the record of its wait.

### waiting_variant_stop
Grain: one row per waiting variant stopped before it had a place, from migration 232.

| Column | Type | Notes |
|---|---|---|
| `waiting_id` | INTEGER | the waiting variant |
| `stopped_at` | TEXT | UTC instant it was stopped |
| `by_itself` | INTEGER | 1 where a stated rule stopped it, 0 where the operator did |
| `why` | TEXT | why, in the plain words the older versions page says |
| `run_id` | TEXT | the command that stopped it |

Primary key: `waiting_id`.

**Inserted by the candidate registrar alone, and never updated or deleted** (see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept). A variant stopped once is never stopped again. The waiting variants step walks none that holds a row here, no list of waiting tests draws it, and its row in `waiting_variant` and its orders in `waiting_variant_trade` stay. Read by the read surface for the older versions page alone.

### test_past
Grain: one row per new test, span of years and working of its result on past prices beside the rule it is a test of, from migration 240.

| Column | Type | Notes |
|---|---|---|
| `evaluator` | TEXT | the evaluator the rule is registered under, which the test would be too |
| `index_code` | TEXT | the index both run on, `GSPC`, `MID` or `SML` |
| `family` | TEXT | the strategy |
| `settings` | TEXT | the test's settings, as the register writes them |
| `rule_settings` | TEXT | the rule's settings it was worked beside, written the same way |
| `half` | TEXT | `long` for the years to 2018 or `recent` for those from 2019, constrained in the table |
| `worked_at` | TEXT | UTC instant the working began |
| `from_session` | TEXT | the first session walked |
| `to_session` | TEXT | the last |
| `runs` | INTEGER | how many runs each account was walked over, never fewer than 100 |
| `rule_middle` | TEXT | what the rule's account ended with in the middle run, a price |
| `rule_low` | TEXT | in the lowest, a price |
| `rule_high` | TEXT | in the highest, a price |
| `rule_trades` | INTEGER | the trades it bought, the middle of the runs' own counts |
| `test_middle` | TEXT | what the test's account ended with in the middle run, a price |
| `test_low` | TEXT | in the lowest, a price |
| `test_high` | TEXT | in the highest, a price |
| `test_trades` | INTEGER | the trades it bought, the middle of the runs' own counts |
| `ahead` | INTEGER | the runs the test ended with more than its rule |
| `fund_end` | TEXT | what the index's fund became over the same sessions, a price |
| `run_id` | TEXT | the command's run on the run log |

Primary key: `evaluator`, `index_code`, `family`, `settings`, `rule_settings`, `half`, `worked_at`.

**Inserted by the test's past alone, and never updated or deleted** (see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices) (see: A test of an account is judged by the middle of at least 100 runs and never by one). A result counts for a test only where both settings are the ones asked about, so one worked beside settings the rule no longer runs at stays and is read for nothing. Read by the registrar before a new test starts, and by the read surface for the page of everything running.

### waiting_variant_trade
Grain: one row per waiting variant and order of its live rule placed after its `walked_from`, once the order has ended under the variant's floor.

| Column | Type | Notes |
|---|---|---|
| `waiting_id` | INTEGER | the waiting variant |
| `session_date` | TEXT | the night the live rule placed the order |
| `ticker` | TEXT | the stock |
| `ended_on` | TEXT | the session it ended on under the floor, its window's last where it never filled |
| `filled_on` | TEXT | the session it filled, null where it never filled |
| `fill` | TEXT | decimal in code: the price it filled at, at its night's scale, null where it never filled |
| `result` | REAL | what it came to in multiples of the live rule's risk, null where it never filled |
| `live_result` | REAL | what the live rule's own order came to, null while the live rule's still waits or is held |
| `under_floor` | INTEGER | 1 where the floor alone kept it from a fill the live rule took, 0 otherwise |
| `run_id` | TEXT | the night that wrote it |

Primary key: `waiting_id`, `session_date`, `ticker`.

**Inserted by the waiting variants step alone, and never updated or deleted** (see: A background variant a full family has no room for is walked each night from its live rule's own orders and registers in the first slot that frees). Each night the step reads the live rule's orders from `rule_pick`, `family_trade`, `index_rule_trade` or `dip_trade` by its name, walks each with the floor under its level through the plan walk the families use and writes it once it has ended; an order still waiting or held is written on a later night. Read by the read surface for the Run page alone, and drawn among no buys anywhere.

### recipe
Grain: one row per reading recipe entered, from 24.30.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the recipe's number |
| `line` | TEXT | its canonical line, unique |
| `words` | TEXT | its plain words |
| `source` | TEXT | who entered it: `the operator`, `the researcher` or `The AI stock picker` |
| `entered_at` | TEXT | UTC instant it was entered |
| `run_id` | TEXT | the entry that wrote it |

Primary key: `id`.

**Inserted by the recipe desk alone, a line once, and never updated or deleted** (see: A reading recipe is a closed set of operations over stored fields and is kept apart from the pinned catalogue). Read by the recipe desk and by the read surface for the Improvement loop page, and by no rule until 24.37, from which the setup ledger's night reads the line of a recipe a rule names in what it also requires (see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings).

### recipe_run
Grain: one row per recipe and index a run has worked, from 24.30.

| Column | Type | Notes |
|---|---|---|
| `recipe_id` | INTEGER | the recipe |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `figures` | INTEGER | the figures the run wrote |
| `members` | INTEGER | the members holding one |
| `first_session` | TEXT | the first session holding one, null where none does |
| `last_session` | TEXT | the last session holding one, null where none does |
| `checked` | INTEGER | the sessions the run worked again with every later session removed |
| `ran_at` | TEXT | UTC instant of the run's last write for the recipe |
| `run_id` | TEXT | the run |

Primary key: `recipe_id`, `index_code`.

**Inserted by the recipe desk alone as a run's last write for the recipe, and never updated or deleted** (see: A reading recipe is a closed set of operations over stored fields and is kept apart from the pinned catalogue). A recipe holding a row on an index is not run there again.

### recipe_reading
Grain: one row per recipe, index, session and member holding a figure of it, from 24.30.

| Column | Type | Notes |
|---|---|---|
| `recipe_id` | INTEGER | the recipe |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the session |
| `ticker` | TEXT | the member |
| `value` | REAL | the figure, worked from the session and those before it alone |
| `run_id` | TEXT | the run that wrote it |

Primary key: `recipe_id`, `index_code`, `session_date`, `ticker`. A table without a row id.

**Inserted by the recipe desk alone, and never updated or deleted** (see: A reading recipe is a closed set of operations over stored fields and is kept apart from the pinned catalogue). Worked over `session_reading`'s lists alone, a session and the sessions before it; written only where the figures of the sessions a run checks, spread evenly over the index's span, worked again with every later session removed, are the same. From 24.38 a recipe reading a stock's industry as it stood reads it off `long_holding`, `pulled_company` and `member_reading`, and one reading the reports' words off `filing_text` and `long_filing` (see: A stock's industry as it stood is the funds' schedules' heading to 2018-09-30 and the provider's GICS industry after it). Read by no rule until 24.37: its figures are a reading on test, which from 24.38 the idea test run and the survivors' desk read for an idea naming the recipe by its number (see: An idea may read a recipe by its number and waits to run until its setup reads recipes), and from 24.37 the walk-forward tester for a rule naming it in what it also requires, a night working such a recipe itself and reading no figure here (see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings).

### data_request
Grain: one row per piece of data a recipe asked for that the store lacks, from 24.30.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the request's number |
| `need` | TEXT | what it needs, unique: `the field <name>` or `each member's industry as it stood on each session` |
| `line` | TEXT | the line that asked |
| `words` | TEXT | that line's plain words |
| `source` | TEXT | who asked |
| `entered_at` | TEXT | UTC instant it was listed |
| `run_id` | TEXT | the entry that listed it |

Primary key: `id`.

**Inserted by the recipe desk alone, each need once, and never updated or deleted** (see: A reading recipe is a closed set of operations over stored fields and is kept apart from the pinned catalogue). It blocks nothing: a recipe naming a field the store lacks is not entered, and one ranking within the industry is entered and waits. Read by the read surface for the Improvement loop page.

### partner_run
Grain: one row per fit of the trained partner on an index, from 24.31.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the fit, naming the verb `partner`, the index and its start |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `trained_rows` | INTEGER | the rows of 2005 to 2014 it learned on |
| `checked_rows` | INTEGER | the rows of 2015 to 2018 it was checked on |
| `spread` | REAL | the mean return over the month after of the check rows it scored in its highest fifth less those in its lowest, null where too few hold a score |
| `model_hash` | TEXT | its trees' hash, null where too few rows learned for the trees to fit |
| `model` | TEXT | its trees whole in the learned score's canonical form, null where none fitted |
| `ran_at` | TEXT | UTC instant it was written |
| `horizon` | INTEGER | from 24.51, migration 184, the sessions each row's return was read over, 10; null on a fit read over the month after, whose `spread` and cells are over the 21 sessions after |
| `top_less_rest` | REAL | the mean 2-week move of the check rows it scored in its best fifth less the mean of the other four fifths, null where too few hold a score or on a fit read over the month after |
| `shuffles` | INTEGER | the scorings of the check rows with the scores shuffled it was judged against, 1,000, null where `top_less_rest` is |
| `beaten` | INTEGER | of them, those doing as well as it or better, null where `top_less_rest` is |

Primary key: `run_id`.

**Inserted by the partner desk alone, and never updated or deleted** (see: The trained partner learns each index's members over 2005 to 2014 and is checked on 2015 to 2018, and its tables name no stock and read nothing from 2019) (see: The trained partner learns the 2 weeks after each session and is judged against a thousand shuffled scorings of the years it never saw). Read by no rule.

### partner_cell
Grain: one row per cell of a table a fit of the trained partner wrote, from 24.31.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the cell's number |
| `run_id` | TEXT | the fit |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `kind` | TEXT | `importance`, `table` or `grid`, constrained in the table |
| `reading` | TEXT | a reading's column in the ledger's catalogue, never a stock |
| `fifth` | INTEGER | on an importance its rank, on a table or grid row the fifth of `reading` |
| `second` | TEXT | on a grid the second reading's column, null otherwise |
| `second_fifth` | INTEGER | on a grid the fifth of `second`, null otherwise |
| `cases` | INTEGER | on an importance the check rows it was read over, otherwise the rows of 2005 to 2018 in the cell |
| `figure` | REAL | on an importance how far the score moves when the reading alone is set to its median, otherwise the cell's mean return over the sessions its fit's `horizon` names, the month after where it names none, null where it holds none |

Primary key: `id`.

**Inserted by the partner desk alone, and never updated or deleted** (see: The trained partner learns each index's members over 2005 to 2014 and is checked on 2015 to 2018, and its tables name no stock and read nothing from 2019). It names readings and fifths alone: no stock, ticker or date, and no row of 2019 or after reaches a figure.

### review
Grain: one row per night, index, family and pick it listed or member the night's random draw took for it, from 24.36.

| Column | Type | Notes |
|---|---|---|
| `night` | TEXT | the night the pick was listed on |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the family that listed the pick, or whose plan the drawn member is matched under; from the 24.36 correction `quality` or `improving` for a book's holding, and a queued survivor's own name, `the <family> survivor <id>`, for its pick |
| `kind` | TEXT | `pick` or `random`, constrained in the table |
| `ticker` | TEXT | the pick or the drawn member |
| `pass` | INTEGER | from migration 188, 1 for the night's first review and 2 for a night reviewed again because its stored readings were shorter than the list, constrained to the two; every row before it copied as 1 |
| `cases` | INTEGER | the cases like it matched that closed before the night, null where fewer than the fewest did or the night holds none of its readings |
| `reached` | INTEGER | of them, those that reached the take-profit before the stop, for a setup whose settings name no take-profit those that ended above their buy, and for a book's holding those that beat the index's stocks over the hold, null where `cases` is |
| `mean` | REAL | their mean result per $1 risked after costs, and for a book's holding their mean edge over the index's stocks in percentage points a month, null where `cases` is |
| `matched_on` | TEXT | the readings matched on, comma-separated, empty where the family stores no learned score on the index |
| `run_id` | TEXT | the review that wrote it |

Primary key: `night`, `index_code`, `family`, `kind`, `ticker`, `pass`.

**Inserted by the reviewer desk alone, a family, book or survivor on a night on an index once a pass, and never updated or deleted** (see: The reviewer matches each pick among the past cases like it that closed before its night, and a seeded draw of the night's members the same way) (see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first). Every reader takes a pick's newest pass. Each pick is matched among the family's settled setups on the index from `long_setup` to 2018 and `setup` from 2019 whose `ended_on` falls before the night. From the 24.36 correction a holding of `quality_holding` or `improving_trade` chosen on the night is matched among its book's past holdings the same way, each judged on its `edge` in points a month of the days it was held (see: A book's holdings are matched among its past holdings like a pick and judged in points a month against the index's stocks), and a pick of `survivor_pick` among the setups its survivor's line keeps, each walked under its own plan (see: A queued survivor's picks are matched among the setups its own line keeps, walked under its own plan). Read by no rule; the read surface reads a survivor's rows for the Improvement loop page.

### research_ask
Grain: one row per ask of the researcher's week, from 24.28.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the week's run |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setup its prompt is for |
| `round` | INTEGER | 1, or 2 where the week answered nowhere was asked once more whole |
| `ask` | INTEGER | the setup's ask, 1 to 3 |
| `prompt_key` | TEXT | the instruction's version and the prompt, hashed |
| `pin` | INTEGER | the local run's pin it was asked under |
| `version` | TEXT | the instruction's version |
| `prompt` | TEXT | the prompt as sent |
| `outcome` | TEXT | `answered` or `refused` |
| `cause` | TEXT | why it was refused, null where answered |
| `answer` | TEXT | the answer as sent, null where the runtime gave none |
| `seconds` | REAL | the model's time for the answer kept |
| `asked_at` | TEXT | UTC instant it was written |

Primary key: `run_id`, `index_code`, `family`, `round`, `ask`.

### research_failure
Grain: one row per row of a setup's failure list a week read, from 24.28.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the week's run |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setup |
| `population` | TEXT | `early`, its closed picks of 2005 to 2018, or `live`, those since the rules restarted |
| `reading` | TEXT | the catalogue reading |
| `highest` | INTEGER | 1 for its highest three tenths, 0 for its lowest |
| `picks` | INTEGER | the closed picks holding the reading |
| `losers` | INTEGER | those of them a loser |
| `in_band` | INTEGER | the picks standing in the band |
| `losers_in_band` | INTEGER | the losers standing in the band |

Primary key: `run_id`, `index_code`, `family`, `population`, `reading`, `highest`.

### research_idea
Grain: one row per idea a week placed, from 24.28.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the week's run |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setup |
| `rank` | INTEGER | its place among the setup's ideas that week |
| `line` | TEXT | its canonical grammar line |
| `reason` | TEXT | the model's one sentence, holding no digit |
| `outcome` | TEXT | `tested`, `held` where the notebook held its line already, or `waiting` for next week's tests |
| `notebook_id` | INTEGER | the notebook's row of its test, null where it was not tested |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `run_id`, `index_code`, `family`, `rank`.

**Inserted by the researcher alone, and never updated or deleted** (see: The researcher reads each rule's failure list over the early years and the nights since the restart, and the later years as one word). A week's asks are written as each round ends, its failure lists and ideas with its row once its tests have run, an idea left waiting read again by the next week before any new one. Read by the read surface for the Improvement loop page and by the researcher.

### picker_rule
Grain: one row per rule the AI stock picker gave an index in a run, from 24.32.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the rule's row, in the order written |
| `run_id` | TEXT | the Sunday run's part that asked |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `ask` | INTEGER | the ask that gave it |
| `line` | TEXT | its canonical line, every member of its index each night, its bands, its ranking and its plan of the picker's menu |
| `words` | TEXT | the line in plain words |
| `reason` | TEXT | the model's one sentence naming the readings it rests on, holding no digit |
| `wants` | TEXT | the recipe's line of a reading it asked to be built from stored data, null where it asked for none |
| `outcome` | TEXT | `tested`, `refused` or `held` where the notebook held its line already, constrained in the table |
| `why` | TEXT | why it was refused or held, null where it was tested |
| `notebook_id` | INTEGER | the notebook's row of its test, null where it was not tested |
| `written_at` | TEXT | UTC instant it was written |
| `findings` | TEXT | from 24.51, migration 184, the newest partner fit's findings its line reads, each `ranked:reading:rank` or `grid:reading:reading` in the partner's order joined by a semicolon, empty where it reads none and null where the index had no fit or the rule was written before (see: Each of the picker's own rules records the partner findings its line reads, worked by code from the line) |
| `review_ask_id` | INTEGER | from 24.34, migration 191, the row of the AI judge's review ask this rule answers, its first rule the review's first ask; null where it answers none (see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks) |
| `cuts` | TEXT | from migration 233, the cut points its test read over 2005 to 2018, as JSON, which a version started from it runs on; null where it was not tested or was written before (see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices) |
| `tested` | TEXT | from migration 233, each closed trade's result per $1 risked over its tested years in the order it closed, as JSON; null where `cuts` is |

Primary key: `id`.

### picker_rule_ask
Grain: one row per ask of an index for one of the AI stock picker's own rules, from 24.32.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the Sunday run's part that asked |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `round` | INTEGER | the asking, 1 |
| `ask` | INTEGER | its place among the index's asks of the run, 1 to 3 |
| `prompt_key` | TEXT | the instruction's version and the prompt, hashed |
| `pin` | INTEGER | the reading pin it was asked under |
| `version` | TEXT | the instruction's version |
| `prompt` | TEXT | the prompt as sent, holding no name, ticker, date or figure of the later years |
| `outcome` | TEXT | `answered` or `refused`, constrained in the table |
| `cause` | TEXT | why an answer was refused, null where it was answered |
| `answer` | TEXT | the answer as the model sent it, null where none came |
| `seconds` | REAL | the model's time, null where none came |
| `asked_at` | TEXT | UTC instant it was written |

Primary key: `run_id`, `index_code`, `round`, `ask`.

**Inserted by the picker rule desk alone, and never updated or deleted** (see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019). A run's asks, its rules and its row on the run log are written in one transaction once its tests have ended; each table's triggers refuse an update and a delete.

### judge_review
Grain: one row per index per week, the AI judge's review of the AI stock picker after the Sunday run, from 24.34.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the review's row, in the order written |
| `run_id` | TEXT | the Sunday run's part that wrote it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `week` | TEXT | the day the Sunday run wrote it |
| `closed` | INTEGER | the running record's closed picks it read, a pick its account had no cash for among them |
| `figures` | TEXT | code's figures as JSON: the closed picks, those that made money and their mean per $1 risked; the readings its losers leaned on; each named fact's picks, closed picks and mean; each rule version's early-years and live results |
| `leanings` | TEXT | each leaning as JSON, its reading and which way its losers sat, which the next weeks count against |
| `counted` | TEXT | each leaning as JSON with the weeks in a row it has held and whether it counts |
| `failing` | TEXT | the running version's failing line, null where it is not failing |
| `outcome` | TEXT | `written`, `refused` or `not asked`, constrained in the table |
| `cause` | TEXT | why the answer was refused, null otherwise |
| `sentence` | TEXT | the judge's one sentence, holding no digit, null where none was accepted |
| `prompt` | TEXT | the prompt as sent, holding no name, ticker or date, null where the judge was not asked |
| `prompt_key` | TEXT | the instruction's version and the prompt, hashed |
| `pin` | INTEGER | the reading pin it was asked under |
| `answer` | TEXT | the last answer as the model sent it |
| `seconds` | REAL | the model's time on the last answer |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `id`. Unique: `index_code`, `week`.

### judge_review_ask
Grain: one row per ask a review makes of the next Sunday run's picker, from 24.34.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the ask's row, which the rule answering it names |
| `review_id` | INTEGER | the review that made it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `place` | INTEGER | its place among the review's asks, from 1 |
| `kind` | TEXT | `a replacement rule`, `a new rule` or `a change to a rule`, constrained in the table |
| `made` | INTEGER | the version it replaces or changes, null for a new rule |
| `reading` | TEXT | the reading a new rule or a change rests on, null for a replacement |
| `words` | TEXT | code's words for the ask |
| `reason` | TEXT | `failing live` or `The AI judge's review`, constrained in the table |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `id`.

**Inserted by the judge review desk alone, and never updated or deleted** (see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks). A run's reviews, their asks and its row on the run log are written in one transaction; each table's triggers refuse an update and a delete. The read surface reads both, and the picker rule desk reads the newest review's asks no rule answers yet.

### picker_version
Grain: one row per picker version an index's rule made, from 24.33.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the version's row, in the order written |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `made` | INTEGER | its number on its index, the first picker being 0 and holding no row |
| `rule_line` | TEXT | the line of the rule it picks from, null on a version made from lessons |
| `cuts` | TEXT | the cut points between each of its rule's readings' tenths its test read over 2005 to 2018, as JSON |
| `tested` | TEXT | each closed trade's result per $1 risked over its tested years in the order it closed, as JSON |
| `parent_id` | INTEGER | the row of the index's newest rule version before it, null on the first |
| `made_from` | TEXT | `rule`, `lessons`, from migration 183 `past cases`, or from migration 213 `held dropped`, the running version with the stocks its account holds or waits on struck out, constrained in the table (see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through) |
| `notebook_id` | INTEGER | the notebook's row of its rule's test |
| `made_on` | TEXT | the day it was made, from which it stands on paper |
| `run_id` | TEXT | the Sunday run that made it |
| `written_at` | TEXT | UTC instant it was written |
| `lesson_id` | INTEGER | from 24.42, migration 192, the row of the month's lessons a version made from lessons carries, null on any other (see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper) |

Primary key: `id`. Unique: `index_code`, `made`.

### picker_lesson
Grain: one row per index per month, the AI stock picker's lessons from its closed picks, from 24.42.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the month's row, which a version made from it names |
| `run_id` | TEXT | the monthly run's part that wrote it |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `month` | TEXT | the month, `yyyy-MM` |
| `closed` | INTEGER | the running record's closed picks read |
| `outcome` | TEXT | `written`, `refused` or `too few closed picks`, constrained in the table |
| `cause` | TEXT | why the answer was refused, null otherwise |
| `lessons` | TEXT | the lessons as JSON, each a sentence holding no digit and naming no stock, null where none was written |
| `prompt` | TEXT | the prompt as sent, holding no name, ticker or date, null where the model was not asked |
| `prompt_key` | TEXT | the instruction's version and the prompt, hashed |
| `pin` | INTEGER | the reading pin it was asked under |
| `answer` | TEXT | the last answer as the model sent it |
| `seconds` | REAL | the model's time on the last answer |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `id`. Unique: `index_code`, `month`.

**Inserted by the picker lesson desk alone, and never updated or deleted** (see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper). A run's months and its row on the run log are written in one transaction; its triggers refuse an update and a delete. The judge picker reads the lessons of each version made from them.

### picker_draw
Grain: one row per index-night the reviewer covered the AI stock picker's picks on, its random draw, from migration 194 at the 24.41 correction of 2026-12-01.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `session_date` | TEXT | the night |
| `seed` | TEXT | the seed each member is ordered by, the index, the night and the picker's family, hashed with its ticker |
| `members` | TEXT | the members drawn as JSON, 100 or as many as the table held |
| `drawn_from` | INTEGER | how many members the every-session table held that night |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `index_code`, `session_date`.

**Inserted by the reviewer desk alone, once a night under the drain's lock, and never updated or deleted, its triggers refusing both** (see: The picker's random draw of a night is stored with its seed and every comparison of that night reads it). The judge review desk and the read surface read it, so every comparison of a night reads the same members; no rule reads it.

### picker_version_event
Grain: one row per change in where a picker version stands, from 24.33.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the order written |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `made` | INTEGER | the version's number on its index |
| `standing` | TEXT | `running`, `replaced`, `paper` or `stopped`, constrained in the table |
| `from_session` | TEXT | the night it stands so from |
| `why` | TEXT | the press it was switched on, `switched on press <id>` |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `id`.

### picker_version_press
Grain: one row per press of Promote or Stop on a picker version, from 24.33.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the order pressed |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `made` | INTEGER | the version pressed on |
| `kind` | TEXT | `promote` or `stop`, constrained in the table |
| `monthly_run` | TEXT | the newest monthly run when it was pressed |
| `first_night` | TEXT | the night it switches from: the first after that run for a promotion, the next night for a stop |
| `stands` | INTEGER | 1 where the version's case stood at that run, or a stop was allowed |
| `counted` | INTEGER | 1 where the press counted and the night switches on it |
| `said` | TEXT | what the page said of it |
| `pressed_at` | TEXT | UTC instant it was written |

Primary key: `id`.

**Each written by one component alone, and never updated or deleted** (see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night) (see: A running picker version trailing its index's fund and random picks is marked failing, and its index's paper versions are bounded by the survivors' rules). The version desk inserts a version from the rule that passed best in a Sunday run, and a version no event names stands on paper from the day it was made. The read surface inserts every press, counted or not. The night's picker inserts each switch a counted press makes at the start of its first night, once. Each table's triggers refuse an update and a delete.

### picker_past_case
Grain: one row per stock the picker's process worked a past-case line for on a night under a plan, from 24.36b, migration 183.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the night |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `plan` | TEXT | the plan its cases were walked under, in the line's words |
| `ticker` | TEXT | the stock, which its line does not name |
| `cases` | INTEGER | the cases like it kept nearest first that held a result, at most 250, null where fewer than 30 did or the night holds none of its readings |
| `reached` | INTEGER | of them, those that reached the take-profit before the stop, and under a plan selling half there and trailing the rest those sold at its risen stop too, whether or not the half had sold; null where `cases` is |
| `mean` | REAL | their mean result per $1 risked after costs, null where `cases` is |
| `matched_on` | TEXT | the readings matched on, comma-separated, the trained partner's most important for the index or the sheet's |
| `run_id` | TEXT | the picker's run that worked it |
| `took` | INTEGER | from 24.52, migration 185, of the cases kept, those that reached the plan's first take-profit price before its stop walked under the plan's card, null on a line worked before or where `cases` is |
| `timed` | INTEGER | from 24.52, those out of time, null as `took` is |
| `stopped` | INTEGER | from 24.52, those stopped, null as `took` is |
| `end_median` | REAL | from migration 187, the median last close of the cases kept walked over the plan's time limit with no stop and no take-profit, from the price each paid in its own typical daily move; null where none was walked, where `cases` is and on a line worked before |
| `end_low` | REAL | from migration 187, their last closes' 25th percentile, in the same moves; null as `end_median` is |
| `end_high` | REAL | from migration 187, their last closes' 75th percentile, in the same moves; null as `end_median` is |

Primary key: `session_date`, `index_code`, `plan`, `ticker`.

**Inserted by the judge picker alone, a stock on a night under a plan once, and never updated or deleted, its triggers refusing both** (see: The picker's round-two sheet carries one past-case line a stock, worked by code under its version's own plan) (see: The picker's past-case line walks a 2-week plan at 2 times the risk until its index has a version of its own, matched on the partner's ten most important readings). A line already written for a stock on a night under its plan is read back, never worked again. The picker's cards read it; no rule, list, gate or record does.

### partner_pick
Grain: one row per pick of the trained partner's account on an index on a night, from 24.51, migration 184.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the night |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `rank` | INTEGER | its place among the index's members by the partner's score, 1 to 5 |
| `ticker` | TEXT | the stock |
| `score` | REAL | the partner's score of its readings that night |
| `last_close` | TEXT | the night's close, at the store's scale |
| `typical_move` | REAL | the night's typical daily move, null where none was read |
| `fit_run` | TEXT | the partner fit that scored it, a `partner_run` row |
| `run_id` | TEXT | the partner account's run that stored it |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `session_date`, `index_code`, `rank`.

**Inserted by the partner account alone, an index's night once before the next open and never updated or deleted, its triggers refusing both** (see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade). The AI stock picker's trades page walks it in an account of its own; no rule, list, gate or record reads it.

### plan_odds
Grain: one row per card a night stored with a plan, by its index, family and stock, from 24.52, migration 185.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the card's night |
| `index_code` | TEXT | `GSPC`, `MID` or `SML`, constrained in the table |
| `family` | TEXT | the family that listed it, by the word it is stored under |
| `ticker` | TEXT | the stock |
| `pass` | INTEGER | from migration 188, 1 for the card's first odds and 2 for a card worked again because its night's stored readings were shorter than the list, constrained to the two; every row before it copied as 1 |
| `typical_move` | REAL | the typical daily move its plan was placed by that night |
| `stop_moves` | REAL | the stop's distance under the buy, in that typical move |
| `take_moves` | REAL | the first take-profit price's distance above the buy, in that move; null for a plan setting no take-profit price |
| `sessions` | INTEGER | the plan's time limit in trading days |
| `cases` | INTEGER | the past cases most like the pick walked under the plan, at most 250 |
| `took` | INTEGER | of them, those that reached the first take-profit price before the stop, or for a plan with none sold by its own exit |
| `timed` | INTEGER | those out of time |
| `stopped` | INTEGER | those stopped |
| `mean` | REAL | their mean result per $1 risked after costs, null where none was walked |
| `run_id` | TEXT | the plan odds step's run that wrote it |
| `written_at` | TEXT | UTC instant it was written |
| `end_median` | REAL | from migration 186, the median last close of the past cases walked over the time limit with no stop and no take-profit, from the price each paid in its own typical daily move; null where none was walked and on a row written before |
| `end_low` | REAL | from migration 186, their last closes' 25th percentile, in the same moves; null as `end_median` is |
| `end_high` | REAL | from migration 186, their last closes' 75th percentile, in the same moves; null as `end_median` is |

Primary key: `session_date`, `index_code`, `family`, `ticker`, `pass`.

**Inserted by the plan odds desk alone, an index's night once a pass and never updated or deleted, its triggers refusing both** (see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random) (see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random) (see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first). The cards draw a card's newest pass; no rule, list, gate or record reads it.

### buy_range_width
Grain: one row per index, setup, width and years of a widths test run, from 24.29.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the test's run |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setup walked, or `all` for every setup of the index together |
| `width` | TEXT | the width as the table names it, as `1 / 2` or `1 / none`, or `the open` for the buy at the open with no range |
| `ceiling` | REAL | the ceiling in typical daily moves above the last close, null for the open |
| `floor` | REAL | the floor in typical daily moves under it, null for no floor and for the open |
| `years` | TEXT | `early`, the setups of 2005 to 2018, or `late`, those from 2019 |
| `offered` | INTEGER | the picks the open bought and walked to an end |
| `bought` | INTEGER | those the range bought and walked to an end |
| `above` | INTEGER | those not bought, opened above the range |
| `below` | INTEGER | those not bought, opened under its floor |
| `edge` | REAL | the edge after costs over the benchmark a pick offered, a pick not bought counting nought |
| `missed` | REAL | the edges above nought the open made on the picks not bought, a pick offered |
| `saved` | REAL | the edges under nought the open made on the picks not bought, as a positive figure, a pick offered |
| `chosen` | INTEGER | 1 on the rows of the width the index's setups together chose on their early years, 0 on every other |
| `written_at` | TEXT | UTC instant it was written |

Primary key: `run_id`, `index_code`, `family`, `width`, `years`.

**Inserted by the widths test alone, and never updated or deleted** (see: Every buy at the next open carries a range from its last close, its widths chosen by test on the early years for each index). A run is written whole once its walks end, by hand and never by a night. Read by the read surface for the Improvement loop page alone; no plan, rule, pick or version reads it, and no width is used before the operator approves one.

### idea_box
Grain: one row per idea the operator typed in the idea box, from 24.39.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the press, which the box's worker is started with |
| `words` | TEXT | the words as typed, trimmed and cut at the longest the box takes |
| `pressed_at` | TEXT | UTC instant it was written |

Primary key: `id`.

### idea_box_answer
Grain: one row per answer the local model gave a press, from 24.39.

| Column | Type | Notes |
|---|---|---|
| `press_id` | INTEGER | the press |
| `attempt` | INTEGER | the answer's place, 1 and on, an answer that could not be read followed by the one asked once more |
| `outcome` | TEXT | `understood`, `none` where the words hold no idea the grammar can say, or `refused` |
| `cause` | TEXT | why it was refused, null otherwise |
| `line` | TEXT | the canonical grammar line code wrote from the answer's choices, null unless understood |
| `reason` | TEXT | the model's one sentence of what it understood, holding no digit, null unless understood |
| `prompt_key` | TEXT | the instruction's version and the prompt, hashed |
| `pin` | INTEGER | the local run's pin it was asked under |
| `version` | TEXT | the instruction's version |
| `answer` | TEXT | the answer as sent, null where the runtime gave none |
| `seconds` | REAL | the model's time for the answer |
| `asked_at` | TEXT | UTC instant it was written |

Primary key: `press_id`, `attempt`.

### idea_box_confirm
Grain: one row per press the operator confirmed, from 24.39.

| Column | Type | Notes |
|---|---|---|
| `press_id` | INTEGER | the press |
| `line` | TEXT | the line its newest answer was read into, as confirmed |
| `confirmed_at` | TEXT | UTC instant it was written |

Primary key: `press_id`.

**`idea_box` and `idea_box_confirm` are inserted by the read surface's two presses alone, and `idea_box_answer` by the idea box's worker alone, and none is ever updated or deleted** (see: An idea typed in the box is read into one grammar line by the local model and joins the week's tests only on the operator's confirm). A press carrying the page's own header writes the words; a confirm carrying it writes the newest answer's line only where that answer understood an idea and the press holds no confirm. Read by the read surface for the Improvement loop page, by the box's worker for the words and the attempts before, and by the researcher for the confirmed lines, which its next run tests first.

### loop_run
Grain: one row per tester run on an index.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run, naming the verb, the index and its start |
| `month` | TEXT | the month the run is for, as `yyyy-MM` |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `through` | TEXT | the newest session the run read, as `yyyy-MM-dd` |
| `started_at` | TEXT | UTC instant |
| `ended_at` | TEXT | UTC instant |
| `folds` | INTEGER | how many test years the run read |

Primary key: `run_id`.

**Written once by the walk-forward tester in the transaction that writes its proposals and test years**, and never updated, so a later run for the same month stands beside it and the Loop page reads the newest (see: A change is adopted only on test years the proposal never saw, and a search is judged as a procedure run year by year).

### loop_proposal
Grain: one row per run, family and proposal tested.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `index_code` | TEXT | as `loop_run` carries it |
| `family` | TEXT | `pullback`, `breakout`, `drift` or `heavyweight` |
| `proposal` | TEXT | the procedure, in words |
| `words` | TEXT | the change the procedure makes run on all finished data, in words; null where it chose no setting |
| `current_words` | TEXT | the rule today, in words |
| `unit` | TEXT | `risks` for a swing family, `points` for a book |
| `units` | INTEGER | the proposal's trades, or the book's months either side held, over the test years |
| `blocks` | INTEGER | the blocks of 63 sessions the gate read |
| `adjusted` | REAL | the step-down's adjusted p-value; null where the blocks are under the floor |
| `gate` | INTEGER | 1 where the adjusted p-value is at or under the bar |
| `stable` | INTEGER | 1 where the stability screen held |
| `counted` | INTEGER | the complete test years the screen counted |
| `better` | INTEGER | of those, the years the proposal's total stood above the rule's |
| `trimmed` | REAL | the proposal's total less the rule's with the five largest results left out of each side; null where neither side holds one |
| `counts` | INTEGER | 1 where the units reach the count the family is judged on |
| `detectable` | REAL | the difference a unit the gate detects four times in five at the bar; null under two blocks |
| `stable_folds` | INTEGER | the folds choosing within a grid step of the proposal |
| `passed` | INTEGER | 1 where all four parts held and the proposal names a change |
| `finding` | TEXT | from 17.5, an exit proposal's finding in words: the autopsy's figures where it read the rule's trades, and the exit's edge on the years it learned on against the rule's; null for any other proposal and one naming no change |
| `change` | TEXT | from 17.9, JSON: the change in the form an approval applies it, a swing family's setting by its places on its sweep's grid with the grid's key and the stop floor a drift reads beside it, or the hooks a registration states; null where the procedure chose no setting and on a run written before 17.9 (see: An approved change is applied by the night's own build on the index it was approved on alone) |
| `rule_left_out` | INTEGER | from migration 211, how many of the rule's trades in the years judged its walk left out because the paper accounts would refuse them; null on a test stored before, which counts such trades and whose change is not approved (see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike) |
| `change_left_out` | INTEGER | from migration 211, the same of the change's walk; null where `rule_left_out` is |

Primary key: `run_id`, `index_code`, `family`, `proposal`.

**Written once by the walk-forward tester with its run.** Every figure is a statistic and stored as the double it is (see: A proposal passes the tester on a block sign-flip test of its total edge after costs against the current rule, corrected within a run and held to a fixed bar across runs).

### loop_test
Grain: one row per run, proposal and test year.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `index_code` | TEXT | as `loop_run` carries it |
| `family` | TEXT | as `loop_proposal` carries it |
| `proposal` | TEXT | as `loop_proposal` carries it |
| `year` | INTEGER | the test year |
| `complete` | INTEGER | 1 where a later year holds the newest session |
| `chosen` | TEXT | the setting the fold chose on what ended before the year began, in words; null where none met the floors |
| `current_units` | INTEGER | the rule's trades, or the book's months, entered in the year with a result |
| `proposed_units` | INTEGER | the same for the setting chosen, or the rule's where none was |
| `current_total` | REAL | the rule's total edge after costs over them |
| `proposed_total` | REAL | the setting chosen's |

Primary key: `run_id`, `index_code`, `family`, `proposal`, `year`.

**Written once by the walk-forward tester with its run**, so the Loop page's test years read a fold's choice as it was made (see: A change is adopted only on test years the proposal never saw, and a search is judged as a procedure run year by year).

### loop_finding
Grain: one row per run, family and figure of the trade autopsy.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `index_code` | TEXT | as `loop_run` carries it |
| `family` | TEXT | `pullback`, `breakout` or `drift` |
| `figure` | TEXT | `best`, `worst`, `sessions to best`, `stopped once a risk up` or `target hits' worst` |
| `value` | REAL | the median in risks or sessions, or the share of the stop's trades; null where no trade is read |
| `trades` | INTEGER | the finished trades the figure was read over |
| `words` | TEXT | the figure in words, as the Loop page draws it |

Primary key: `run_id`, `index_code`, `family`, `figure`.

**Written once by the walk-forward tester with its run**, from 17.5, read off the rule's own finished trades over the whole history; context for the exits the autopsy proposes and never a test of them (see: The trade autopsy proposes exits of a fixed menu that only a checkpoint widens, each tested as the procedure that chose it).

### loop_reading
Grain: one row per run, family and reading of the ledger's catalogue.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `index_code` | TEXT | as `loop_run` carries it |
| `family` | TEXT | `pullback`, `breakout` or `drift` |
| `reading` | TEXT | the reading's column in the catalogue |
| `units` | INTEGER | the finished listings holding the reading |
| `winners` | INTEGER | of those, the listings whose edge after their round trip stood above nothing |
| `losers` | INTEGER | the others |
| `winners_median` | REAL | the reading's median among the winners; null where none holds it |
| `losers_median` | REAL | the reading's median among the losers; null where none holds it |
| `deciles` | TEXT | a JSON array of ten: the mean edge of each tenth of the listings in the reading's order, lowest first, null for a tenth holding none |

Primary key: `run_id`, `index_code`, `family`, `reading`.

**Written once by the walk-forward tester with its run**, from 17.6, over every listing the rule made that had finished by the history's end; context for the conditions winners against losers proposes and never a test of them (see: Winners against losers proposes a condition only where it beats a within-night shuffle of its own search).

### loop_model
Grain: one row per run, family, kind and fold of the learned score, the score fitted on all finished data among them.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `index_code` | TEXT | as `loop_run` carries it |
| `family` | TEXT | `pullback`, `breakout` or `drift` |
| `kind` | TEXT | `ridge`, the ridge score, every row stored before 17.15 among them, or from 17.15 `trees`, its challenger's tree ensemble fitted on the same rows |
| `year` | INTEGER | the year the fold tests, or for the score fitted on all finished data the year after the history's last session |
| `learned_from` | TEXT | the first session of the setups it learned on |
| `learned_before` | TEXT | the session it was cut at: it learned on the setups whose paths ended before it, the fold's first session or the day after the history's last |
| `setups` | INTEGER | the finished setups it was fitted over, those holding every reading it weighs |
| `readings` | TEXT | the readings it weighs, their columns in the catalogue's order joined by commas |
| `parameters` | TEXT | the parameters whole as their canonical text: each reading's mean, spread and weight, each index's shift, the intercept, the label's clip, the penalty and each index's scores at each hundredth, every figure at its round trip; for the trees, the bias, the rows, the clip, the settings it was fitted at, each tree's weight, splits, thresholds, children and leaves, and each index's scores at each hundredth |
| `hash` | TEXT | the first sixteen hexadecimal characters of the SHA-256 of that text |
| `pin` | TEXT | the version of the code that fitted it, the pin of its source |
| `words` | TEXT | its weight in words: the readings weighing most, the business readings' share and the setups; for the trees, the readings split on most |

Primary key: `run_id`, `family`, `kind`, `year`.

**Written once by the walk-forward tester with its run**, from 17.7, a row a fold and one for all finished data, each fitted on the ledger's finished setups of the family on all three indices whose paths ended before its cut. The decision cards read the newest run's ridge score fitted on all finished data, the one cut after the run's last session, for the part a pick's card draws and its rank, and the Loop page draws it (see: A fitted statistical model is a rule). From 17.15 the challenger's trees are written beside the ridge score, a row a fold and one for all finished data, migration 91 rebuilding the table with its kind in its primary key and copying every earlier row across as the ridge score's; a rule whose hooks name trees by their key is ordered by the trees stored here, read back from their text and walked by code, by the family evaluator, the family lister, the family recorder, the index families and the tester (see: The learned score's challenger is a tree ensemble fitted by FastTree and scored by code from its stored trees, put only where it passes and earns more than the ridge score).

### loop_reference
Grain: one row per run, family and trade of the rule today over the run's test years.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `index_code` | TEXT | as `loop_run` carries it |
| `family` | TEXT | `pullback`, `breakout`, `drift` or `heavyweight` |
| `place` | INTEGER | the trade's place among the family's in the order they were entered, counted from one |
| `entered` | TEXT | the session the trade was entered on, or a book's holding bought on |
| `edge` | REAL | its edge after costs: a swing trade's result less its round trip and the same plan on every member that session, in risks; a holding's against its size cut, a fraction of the buy |

Primary key: `run_id`, `index_code`, `family`, `place`.

**Written once by the walk-forward tester with its run**, from 17.9, a family's trades read from the first of its proposals carrying them, since every proposal of a family is tested against the same rule. The live alarm reads the newest run's on each index as the family's reference (see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running).

### loop_rule
Grain: one row per per-rule test run, index, family and rule.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run, naming the verb `loop-rules`, the index and its start |
| `month` | TEXT | the month the run is for, as `yyyy-MM` |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | `pullback`, `breakout`, `drift`, `fundamentals` or `heavyweight` |
| `rule` | TEXT | the register's name for a registered rule, or `provisional` for a family's provisional rule on an index |
| `standing` | TEXT | `live`, `provisional` or `variant`, constrained in the table |
| `words` | TEXT | the rule in words, as its registration or its provisional setting states it |
| `against` | TEXT | what it was read against: `its benchmark` for a live or provisional rule, the live or provisional rule's name for a variant |
| `unit` | TEXT | `risks` for a swing family, `points` for a book |
| `units` | INTEGER | its trades, or its book's months, over the test years; null where it is not testable |
| `blocks` | INTEGER | the blocks of 63 sessions the gate read; null where it is not testable |
| `adjusted` | REAL | its adjusted p-value, a variant's step-down corrected across its family's variants on the index; null under the block floor and where it is not testable |
| `gate` | INTEGER | 1 where the adjusted p-value is at or under the bar; null where it is not testable |
| `stable` | INTEGER | 1 where the stability screen held; null where it is not testable |
| `counted` | INTEGER | the complete test years the screen counted; null where it is not testable |
| `better` | INTEGER | of those, the years its total stood above what it was read against; null where it is not testable |
| `trimmed` | REAL | its total less what it was read against's with the five largest results left out of each side; null where neither side holds one or it is not testable |
| `counts` | INTEGER | 1 where its units reach the count its family is judged on; null where it is not testable |
| `passed` | INTEGER | 1 where all four parts held |
| `why` | TEXT | why the history cannot walk it, naming the reading it lacks, and from the 24.19 correction of 2026-11-27 on a long row the words beginning `not reached` where the long test reached its cap before its family, which the next month's long test walks first; null where it was walked |
| `cap` | INTEGER | from 23.2, from migration 130, the sessions a block of its waits after its last before it is read; null on a row written before |
| `span` | INTEGER | from 23.2, the sessions from the test span's first to the history's newest; null on a row written before |
| `through` | TEXT | from 23.2, the history's newest session, as `yyyy-MM-dd`; null on a row written before |
| `judged_from` | INTEGER | from 23.2, the year its verdict was judged from where it reads a release reading; null where every test year counted and on a row written before |
| `history` | TEXT | from 23.7, from migration 135, `standing` for the month's test over the standing history, every row before it among them, or `long` for the monthly run's last step over the long history |
| `fund_units` | INTEGER | from migration 138, on a long row the trades from its family's first test year the fund line reads; null on a standing row, a book's months and a walk handing no trade's last session |
| `fund_edge` | REAL | from migration 138, their mean result less the index's own fund held over each trade's sessions in its risk, the second line beside the verdict against the benchmark; null where `fund_units` is |
| `rule_left_out` | INTEGER | from migration 211, how many trades in the years judged the walk of what it was read against left out because the paper accounts would refuse them, nought for a benchmark; null on a test stored before, which counts such trades, and where the rule is not testable (see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike) |
| `change_left_out` | INTEGER | from migration 211, the same of the rule's own walk; null where `rule_left_out` is |

Primary key: `run_id`, `index_code`, `family`, `rule`.

**Written once by the walk-forward tester's per-rule test with its run log row**, from 19.4, in one transaction under the drain's lock, and never updated, so a later run for the same month stands beside it and paper trading reads the newest on each index. Every figure is a statistic and stored as the double it is. It adopts and retires nothing (see: Every registered rule is tested each month on the test years, each variant against its live rule and each live rule against its benchmark). From 23.7 the monthly run's last step and `loop-rules --long` write a run over the long history, each family's units and years from its own first test year, its run named `loop-rules-long`; the month's report, the pooled test over the standing history and paper trading's verdict read the standing rows alone, and the long step reads the long rows of the month for the indices it holds (see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours).

### loop_rule_year
Grain: one row per per-rule test run, index, family, rule and test year.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run |
| `index_code` | TEXT | as `loop_rule` carries it |
| `family` | TEXT | as `loop_rule` carries it |
| `rule` | TEXT | as `loop_rule` carries it |
| `year` | INTEGER | the test year |
| `complete` | INTEGER | 1 where a later year holds the newest session |
| `units` | INTEGER | the rule's trades, or its book's months, entered in the year with a result |
| `total` | REAL | its total edge after costs over them |
| `compared_units` | INTEGER | the same for what it was read against: a variant's live or provisional rule's, and for a live or provisional rule its own units read against its benchmark, each at an edge of nothing |
| `compared_total` | REAL | that side's total edge after costs |

Primary key: `run_id`, `index_code`, `family`, `rule`, `year`.

**Written once by the walk-forward tester's per-rule test with its run**, a row a test year for each rule it walked and none for a rule it could not, so paper trading's test years read each year as the run read it (see: Every registered rule is tested each month on the test years, each variant against its live rule and each live rule against its benchmark).

### loop_rule_unit
Grain: one row per per-rule test run, index, family, rule and unit of its evidence over the test years, from migration 130.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run, as `loop_rule` carries it |
| `index_code` | TEXT | as `loop_rule` carries it |
| `family` | TEXT | as `loop_rule` carries it |
| `rule` | TEXT | as `loop_rule` carries it |
| `unit` | INTEGER | the unit's place in the rule's evidence, from 0 |
| `session_date` | TEXT | the session the trade was entered on, or a book's month opened on, as `yyyy-MM-dd` |
| `place` | INTEGER | that session's count from the test span's first session, which the blocks of 63 are keyed on |
| `figure` | REAL | the rule's edge after costs on the unit; null where it held nothing there |
| `compared` | REAL | the edge after costs of what it was read against on the unit, its benchmark's an edge of nothing; null where that side held nothing there |

Primary key: `run_id`, `index_code`, `family`, `rule`, `unit`.

**Written once by the walk-forward tester's per-rule test with its run**, from 23.2 in the same transaction as the run's `loop_rule` rows, every unit of each walked rule's evidence over the test years and none for a rule it could not walk, and read by the pooled test alone, which sums each family's units across the three indices (see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule). Every figure is a statistic and stored as the double it is.

### book_record
Grain: one row per books' test run, index, book family and live rule, from migration 149.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run, `loop-books-` the index and its start |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | `heavyweight`, `quality` or `improving` |
| `rule` | TEXT | the live rule, by the name its registration carries |
| `exit_words` | TEXT | the exit the book trades, in words |
| `from_year` | INTEGER | the year after its exit was chosen, 2019, and 2023 for a heavyweights book |
| `through` | TEXT | the newest session the run read, as `yyyy-MM-dd` |
| `months` | INTEGER | the months from `from_year` the book held something in at that exit |
| `points` | REAL | their mean edge in percentage points a month, the book's holdings over what each was held against; null where it held nothing |

Primary key: `run_id`, `index_code`, `family`, `rule`.

**Written once by the walk-forward tester's books' test, `loop-rules --long --books` without `--print`, in one transaction**, on the operator's ruling of 2026-11-15 on the shapes, each live book walked at the exit it trades over the long history and no other exit, and kept as that run's record; from 28.2b no page reads it, a book's record box drawing the per-rule test over the long history as its rule's own page does (see: A card draws its rule's record through the one piece its rule's page reads) (see: A book's record box reads its months at the exit it trades in points a month from the year after its exit was chosen). Every figure is a statistic and stored as the double it is.

### loop_pooled
Grain: one row per pooled run, family and kind, from migration 130.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run, naming the verb `loop-pooled` and its start |
| `month` | TEXT | the month the per-rule tests it summed are for, as `yyyy-MM` |
| `family` | TEXT | as `loop_rule` carries it |
| `kind` | TEXT | `its rules` for the family's live or provisional rules on the indices, or a kind of change: each setting a variant moves from its family's live rule on its index with `raised`, `lowered`, `off` or `on`, in the settings' order |
| `indices` | TEXT | the indices it summed, their codes separated by a space |
| `rules` | TEXT | JSON: the rules it summed, as `loop_rule` names them, in the indices' order |
| `unit` | TEXT | `risks` for a swing family, `points` for a book |
| `units` | INTEGER | its trades over the test years, or a book's months counted once a calendar month |
| `blocks` | INTEGER | the blocks of 63 sessions the gate read |
| `adjusted` | REAL | its adjusted p-value, a kind's step-down corrected across its family's kinds; null under the block floor |
| `gate` | INTEGER | 1 where the adjusted p-value is at or under the bar |
| `stable` | INTEGER | 1 where the stability screen held |
| `counted` | INTEGER | the complete years the screen counted, every one its units cover; on a `long` row written before 27.0a, those from 2022 on alone (see: The three-index history counts every year its trades cover) |
| `better` | INTEGER | of those, the years its total stood above what it was read against |
| `trimmed` | REAL | its total less what it was read against's with the five largest results left out of each side; null where neither side holds one |
| `counts` | INTEGER | 1 where its units reach the count its family is judged on |
| `passed` | INTEGER | 1 where all four parts held |
| `judged_from` | INTEGER | the year it was judged from where a rule it summed reads a release reading; null where every test year counted |
| `carried_by` | TEXT | for a pass, the index whose units hold the largest paired total where the other indices' together stand at or under nothing; null otherwise |
| `history` | TEXT | from 23.7, from migration 135, `standing` for a run over the standing history, every row before it among them, or `long` for one over the long history's per-rule runs |
| `left_out` | TEXT | from migration 211, JSON: each index it summed with the `rule_left_out` and the `change_left_out` its rule's own test stored; null where any rule summed stored none and on a row before it |

Primary key: `run_id`, `family`, `kind`.

**Written once by the pooled test with its run log row**, from 23.2, in one transaction under the drain's lock, and never updated, so a later run for the same month stands beside it and the pages read the newest. It reads each index's newest per-rule test of the month, changes no rule, and is read by the Loop page's summary and paper trading's scorecard beside each index's own verdict (see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule). Every figure is a statistic and stored as the double it is. From 23.7 a run reads the per-rule tests over one history, the standing one unless `loop-pooled --long` or the monthly run's last step asks for the long, and writes its rows marked with it; the Loop page reads the standing runs and paper trading's scorecard both (see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours).

### loop_link
Grain: one row per run, index, family and reading of which readings go with winners, from migration 95.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run, named `loop-links` with its index and the instant it began |
| `month` | TEXT | the month the run is for, as `yyyy-MM` |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the ledger's family, as `setup` carries it |
| `reading` | TEXT | the reading's column in the catalogue |
| `setups` | INTEGER | the settled setups of the family on the index holding the reading in the test years |
| `years` | INTEGER | the test years holding at least the floor of them, with a reading and a result that vary |
| `correlation` | REAL | the mean over those years of the reading's Spearman correlation at entry with the setup's result, null where no year counts |
| `same_way` | REAL | the share of those years whose correlation points the mean's way, null where no year counts |
| `shuffled` | REAL | the 95th percentile of the mean's size with the results shuffled among each night's setups holding the reading, null where no year counts |
| `words` | TEXT | `goes with winners`, `goes with losers`, `no link beyond the shuffle` or `too few settled setups in a test year to read` |

Primary key: `run_id`, `index_code`, `family`, `reading`.

**Written once by the walk-forward tester's monthly step with its run log row**, a row for every reading of the catalogue for each family the index's ledger holds settled setups of, so the Ledger page draws the newest run's rows and works none of them; no engine reads it, and its words move no rule (see: Which readings go with winners is worked by the monthly run and stored, and the words move no rule).

### release_answer_edge
Grain: one row per readings' run, index, family, question, answer and side of the local model's cutoff, from 20.8.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the readings' step's run, the one it writes `loop_link` under |
| `month` | TEXT | the month the run is for, as `yyyy-MM` |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | the setups' family |
| `question` | TEXT | `results`, `outlook`, `tone` or `demand` |
| `answer` | TEXT | the word the question lists that the release answered, or `not read` where the release's reading was refused or is not held |
| `side` | TEXT | `before` where the SEC accepted the release on or before the cutoff's day, `after` where after it |
| `cutoff` | TEXT | the cutoff the reading version states, as `yyyy-MM-dd` |
| `setups` | INTEGER | the family's settled setups on the index whose release read on their session holds the answer on that side |
| `winners` | INTEGER | of those, the ones whose edge stood above nothing |
| `mean_result` | REAL | their mean result, in risks or for the sector heavyweights as a share of the buy, as the setups store it |
| `mean_edge` | REAL | their mean edge over their benchmark, in the same unit |

Primary key: `run_id`, `index_code`, `family`, `question`, `answer`, `side`.

**Written once by the walk-forward tester's readings step beside `loop_link`, in the same transaction**, a row for every answer a side holds, from the settled setups whose release the ledger reads on their session under the newest reading version whose history read is complete, and none where no version's history read is complete; the Ledger page draws the newest run's rows and works none of them, and no engine reads it (see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff).

### loop_decision
Grain: one row per word the operator gave on a proposal of a run, or on a restore.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | the run whose proposal it is, or `restore` for a restore the live alarm put |
| `index_code` | TEXT | the index the proposal was tested on |
| `family` | TEXT | the family it changes |
| `proposal` | TEXT | the proposal's name in its run, or a restore's, naming the change it undoes |
| `decision` | TEXT | `approved` or `declined`, constrained in the table |
| `reason` | TEXT | the reason a decline gave; null on an approval |
| `decided_at` | TEXT | UTC instant the press wrote it |

Primary key: `run_id`, `index_code`, `family`, `proposal`.

**The operator's word, written by the read surface on the Loop page's presses alone**, from 17.9, under the page's own header as every press is, one a proposal and never edited. A press is refused, with nothing written, for a run that is not its index's newest, a proposal the run does not hold, a second word on one proposal, an approval of a proposal that did not pass or states no change, a change no apply could apply, a second approval in a family in one run, a change declined before and not yet put again, a decline giving no reason, and a restore of a change that is not its family's newest or of a family the live alarm has not flagged (see: An approved change is applied by the night's own build on the index it was approved on alone) (see: A declined proposal is put again once a new complete block has been added since the decline and it passes with that block). The apply step and the Loop page read it.

### loop_applied
Grain: one row per word the apply step answered, a proposal a row.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | as `loop_decision` carries it |
| `index_code` | TEXT | |
| `family` | TEXT | |
| `proposal` | TEXT | |
| `applied_at` | TEXT | UTC instant the step answered it |
| `outcome` | TEXT | `applied` or `refused`, constrained in the table |
| `words` | TEXT | what was applied, the setting the family stands at in words, or why it was refused |

Primary key: `run_id`, `index_code`, `family`, `proposal`.

**Written once by the apply step**, from 17.9, a row for each approval and, where the adopt setting reads automatic, each proposal it applied with no word; none is answered twice. The Loop page reads it beside each decision.

### provisional_setting
Grain: one row per change an approval made to a family of the S&P 400 or 600, from 17.13 to the S&P 500's breakout or drift, from 17.14 to the S&P 500's pullback's hooks, and from 19.9 to the fundamentals-first family on any index.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the change's number, counted from one across every index and family |
| `index_code` | TEXT | `MID` or `SML`, and from 17.13 `GSPC` |
| `family` | TEXT | `pullback`, `breakout` or `drift`, a `GSPC` row's `pullback` from 17.14, and from 19.9 `fundamentals` on any index |
| `change` | TEXT | JSON: the setting the family stands at from then, in the form an approval applies, its places on its sweep's grid with the grid's key and the stop floor a drift reads beside it where it states a setting, a `fundamentals` row's its places on the growth floor, the margins and the cash floor with the setting's short words as its key, and the hooks a registration states |
| `words` | TEXT | that setting in words |
| `set_at` | TEXT | UTC instant the apply step wrote it |
| `run_id` | TEXT | the run whose proposal it came from, or `restore` |
| `proposal` | TEXT | the proposal it came from, or the restore |

**Written by the apply step alone and never edited**, from 17.9, each change written on top of the setting the family stood at, a restore writing the setting before the change it undoes. A family's newest row is the setting it stands at: the index families read it for the family's list and trades and name it in the night's settings, the rule cards read it for the breakouts forming, the tester tests the family against it, and the Loop page draws every row (see: An approved change is applied by the night's own build on the index it was approved on alone). From 17.13 an S&P 500 row states hooks alone, the breakout and the drift standing at their own settings, and is written in the transaction that registers the change as the family's live rule; the family evaluator reads it for the family's list and each pick's exit, and the decision cards to name the change in the record's place (see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine). From 17.14 an S&P 500 pullback row states hooks alone and is written with no registration, the family lister reading it for the pullback's list and each pick's exit; a shape move the operator approved writes no row here, opening the swing filter's next version in `filter_version` instead (see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources). From 19.9 to 21.4 a `fundamentals` row on any index states the family's setting, its hooks or both, written with no registration and read by the index families, the per-rule test and the tester; from 21.5 none is written, an approval of the family being refused, and the rows written before stand as written. From 21.5 a change to any other family whose live rule stands registered on its index, a frozen S&P 400 or 600 family, the short-term dip or a book family, writes no row here, its registration carrying it (see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night).

### loop_alarm
Grain: one row per index, family and closed period the live alarm read.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | |
| `family` | TEXT | `breakout`, `drift`, `pullback` or `heavyweight` |
| `period` | TEXT | the period's first day, a month's or for a book a quarter's |
| `trades` | INTEGER | the live rule's units that ended in it holding an edge |
| `edge` | REAL | their mean edge after costs, in risks or for a book a fraction of the buy; null where none ended |
| `edge_floor` | REAL | the floor it was read against, the 0.05 quantile of the means of as many of the reference's units; null where it did not count |
| `counted` | INTEGER | 1 where the period held at least five units and its reference gave a floor, 0 otherwise |
| `under` | INTEGER | 1 where it counted and its mean stood under the floor |
| `streak` | INTEGER | the counted periods running under the floor to this one, carried over a period that did not count |
| `flagged` | INTEGER | 1 where the run reached two, the rule flagged on it |
| `reference` | TEXT | the tester run whose reference it was read against |
| `run_id` | TEXT | the night that read it |

Primary key: `index_code`, `family`, `period`.

**Written once by the live alarm**, from 17.9, a period read once it has closed and every unit that ended in it holds its edge, in order, so no period is written before one ahead of it, and never read again. Tonight reads each family's newest row for its line and the Loop page draws every row (see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running).

### filed_fact
Grain: one row per filer, concept and period, as first filed.

| Column | Type | Notes |
|---|---|---|
| `cik` | TEXT | the filer's CIK padded to ten digits |
| `concept` | TEXT | the archive's concept the figure was filed under, one of the six measures' or from 17.12 the cover's share count, and from 22.8 the cost of sales's or one of the four balance sheet lines' |
| `period_start` | TEXT | the first day of the period, a quarter, nine months or a year and from 22.8 six months, and for a share count or a balance sheet line the day it stands for |
| `period_end` | TEXT | the last day of the period, on or after 2015-01-01, and for a share count or a balance sheet line the day it stands for |
| `dollars` | TEXT | decimal in code, the figure as the first filing stating the period states it, and for a share count the shares |
| `filed` | TEXT | the day that filing was made |
| `form` | TEXT | its form, as the archive names it |
| `accession` | TEXT | its accession number |
| `run_id` | TEXT | the refresh that stored the row |

Primary key: `cik`, `concept`, `period_start`, `period_end`.

**A row is updated or deleted only where a company re-filed under a new number** (see: A company that re-filed under a new SEC number carries its predecessor's facts up to the day its new filer's first report starts). A row the by-hand join copies under the new filer carries its predecessor's accession, which is how it is told from the new filer's own. The refresh updates such a row where the new filer states that period at another figure, and the join's own run deletes such a row of a stock left off. Every other row stands as first filed.

**The SEC's facts as first filed, written by the filings refresh and read by the night's ledger** (see: The SEC's facts are stored as first filed in a table the night reads, and a setup's business readings read those filed before its session). From 17.8 the index families read them as well, through the ledger's catalogue, for the fundamentals-first family on every index (see: The fundamentals-first family buys an improving business in an uptrend at the pullback's buy point), and from 20.11 each quarter's revenue among them as first filed before the session before the night for a drift rule stating the revenue level, through its filer's newest company row (see: A drift's revenue level on the S&P 400 and 600 reads a quarter only once its filing is stored, on the night and in its sweep alike). From 18.3 the name page reads each filing of the company's filer once, its form, its day and its accession, for the filings inside a move (see: A move's cause is research's where written, then the labelled news inside it and then the filings dated inside it). From 18.4 it reads the filer's figures for the periods ending in the 400 days before the night, filed on or before it, to check the latest quarter's lines against the provider's fetch (see: A figure the filing and the provider's fetch state differently beyond rounding is listed under the sources with the filing first, and the page draws the filing's), and from 22.46 the name page, the chart page and the export read the filer's figures for the periods ending from 400 days before the fetch's oldest quarter, filed on or before the night, for every quarter's lines (see: A quarter's lines are drawn from its filing where stored and then from its results release's own tables, and are not on file until the filing otherwise). From 17.12 the share count a filing's cover states under the archive's entity taxonomy is stored beside the six measures, a row a day it stands for, which the ledger's valuation reading reads; the archive's facts carry only figures filed with no dimension, so a filer stating its count a class at a time holds none (see: The valuation reading reads the prices before the store's year at the store's scale from the history pulled for those years). From 22.8 the refresh keeps beside them the cost of sales, every measure's six months, which a second quarter's cash flow statement alone states, and four lines of the balance sheet, total assets, current assets, current liabilities and long-term debt, each a row a day it stands for, which the fundamentals scorecard reads on the night, the setup ledger reads for its scorecard readings and the history test reads over the history; the revenue rule reads no six-month span and no balance sheet line, so every reading made before reads as it did (see: The fundamentals scorecard scores every member on nine checks of its filings as first filed, and only the quality family's rule reads it). The night's refresh and the whole refresh by hand insert a period's figure only where none is stored, so a later filing stating it again changes nothing, and nothing updates or deletes a row. From the 17.3 correction of 2026-10-27 a report the archive's facts answer carries no figure of is read from its own XBRL instance, by the night's refresh where the report sets its ask off and by hand for each member's report filed since a day that the store holds none of, each figure with no dimension stored the same way under the report's accession, filing day and form (see: A report the archive's facts answer carries no figure of is read from the report's own XBRL instance).

### fallback_fact
Grain: one row per filer, concept and period, as first filed.

| Column | Type | Notes |
|---|---|---|
| `cik` | TEXT | the filer's CIK padded to ten digits |
| `concept` | TEXT | the archive's concept the figure was filed under: one of the two income before taxes concepts, from the 24.12 correction its domestic or its foreign part, costs and expenses, from the correction of the eleven income tax expense, or from the correction of the trusts one of the two lease income concepts |
| `period_start` | TEXT | the first day of the period, a quarter, six or nine months or a year |
| `period_end` | TEXT | the last day of the period, from the first period `filed_fact` keeps |
| `dollars` | TEXT | decimal in code, the figure as the first filing stating the period states it |
| `filed` | TEXT | the day that filing was made |
| `form` | TEXT | its form, as the archive names it |
| `accession` | TEXT | its accession number |
| `run_id` | TEXT | the refresh or the fill that stored the row |

Primary key: `cik`, `concept`, `period_start`, `period_end`.

**The two lines a filer's operating income falls back to, kept apart from the filed facts so that no rule reads them** (see: Where operating income is not filed a reading takes income before taxes plus interest expense, else revenue less costs and expenses). From migration 155 the filings refresh stores them from each answer it asks, beside the filed facts and under the same rule, a period's figure inserted only where none is stored; `fallback-facts --kept` fills them once by hand for every member's filer from the SEC's answers the long facts pull kept, asking the archive again for a filer that filed since, and from the correction of the trusts for a filer whose kept answer holds no filing as new as the newest the store holds of it, read off the answer itself and never off its file's date. Nothing updates or deletes a row. Only the cards' business word, the entry check's cover line and the report's quarters read them, through the core's one choice of the line a filer's quarters are read on; no rule, ledger reading, gate, sweep or record reads them, and no source a rule's version pins names the table.

### filed_fact_pull
Grain: one row per filer each time the refresh asked for its facts.

| Column | Type | Notes |
|---|---|---|
| `cik` | TEXT | the filer's CIK padded to ten digits |
| `pulled_at` | TEXT | UTC instant of the ask |
| `run_id` | TEXT | the refresh that asked |
| `accession` | TEXT | the filing that set the night's ask off, null for the whole refresh; from the 17.3 correction of 2026-10-27 also the report whose own instance was read |
| `stored` | INTEGER | the facts the answer added that were not stored before |

Primary key: `cik`, `pulled_at`.

**What each refresh asked the archive for and what it added**, append-only, which is how a member's facts are known to have been asked after a filing.

### filing_day
Grain: one row per day of the archive's daily index the refresh read.

| Column | Type | Notes |
|---|---|---|
| `day` | TEXT | the day the index covers |
| `run_id` | TEXT | the refresh that read it |
| `read_at` | TEXT | UTC instant of the read |
| `posted` | INTEGER | 1 where the archive posted an index for the day, 0 where it holds none, a weekday it was closed |
| `filings` | INTEGER | the filings the index lists |
| `members` | INTEGER | the member filers whose filing set a refresh off |
| `refreshed` | INTEGER | how many of them were refreshed |

Primary key: `day`.

**The days the refresh has read, the newest of which it starts the next night's read after** (see: The night refreshes the facts and the insiders' trades of the members that filed since its last read of the archive's daily index, after the close under its own limit). A day is written only once every member it set off was refreshed, and from 19.13 once its members' Form 4 and 4/A filings were read too, so a refusal or the step's limit leaves the day to be read again; the night's own session, not yet posted when the night runs, is never written by that night.

### insider_trade
Grain: one row per transaction of a Form 4 or 4/A's table of shares, by the filing's accession and the transaction's place in it, from 19.13.

| Column | Type | Notes |
|---|---|---|
| `cik` | TEXT | the issuer's CIK padded to ten digits, as the filing names it |
| `ticker` | TEXT | the issuer's trading symbol as the filing states it, null where it states none; a reader matches a stock by its filer and never by this |
| `accession` | TEXT | the filing's accession number |
| `filed` | TEXT | the day the filing was filed, from the archive's header or the data set's filing date |
| `form` | TEXT | `4` or `4/A` |
| `amends` | TEXT | for an amendment, the accession of the one Form 4 its issuer's same owners filed on the day it states its original was filed; null where none or two match, and for an original |
| `original_filed` | TEXT | the day an amendment states its original was filed, null for an original |
| `owners` | TEXT | the reporting owners' names in the order the reader that stored the row lists them, joined by a semicolon and a space |
| `owner_ciks` | TEXT | their CIKs padded to ten digits in the same order, joined by commas, which every reading, the region's totals and an amendment's match take in ordinal order: the insider a reading counts once, a filing made jointly one insider, since the data sets list a joint filing's owners in an order of their own |
| `director` | INTEGER | 1 where an owner is a director |
| `officer` | INTEGER | 1 where an owner is an officer |
| `title` | TEXT | the first officer's title as stated, null where none is |
| `ten_percent` | INTEGER | 1 where an owner holds ten per cent |
| `sequence` | INTEGER | the transaction's place in the filing's table of shares, from 1: the document's order, and the data set's key's order |
| `security` | TEXT | the security's title as stated |
| `traded` | TEXT | the day the transaction was made |
| `code` | TEXT | the transaction code as stated, P an open-market purchase and S an open-market sale, empty where the filing states none |
| `shares` | TEXT | decimal in code, the shares the transaction moved, as the filing states them or as the data set holds them to two places |
| `price` | TEXT | decimal in code, the price a share, null where none is stated |
| `acquired` | INTEGER | 1 where the shares were acquired, 0 where disposed of |
| `held_after` | TEXT | decimal in code, the shares held after it, null where the filing states a value instead |
| `planned` | INTEGER | 1 where the filing ticks the Rule 10b5-1 box, 0 where it does not, null where it carries no box, as every filing before 2023-04-01 does |
| `direct` | INTEGER | 1 where the holding is direct, 0 where indirect |
| `nature` | TEXT | the nature of an indirect holding as stated, null for a direct one |
| `source` | TEXT | `filing` where the nightly reader read the filing itself, `data-set` where a quarter of the SEC's data sets held it |
| `run_id` | TEXT | the read that stored it |

Primary key: `accession`, `sequence`. Indexed on `cik` and `filed`, which every reader reads by.

**The insiders' trades the four insider readings, the report's Insiders region and the chart page's Insiders group read** (see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted). Append-only: a filing stored once is not asked or stored again, whichever reader read it first, and an amendment is stored as rows of its own naming the filing it amends, which readers read in that filing's place where the amendment carries a row. Written by the filings refresh after the close, the night's and by hand, and by the history read of the SEC's quarterly data sets, the Forms 4 and 4/A of every company the store knows; a filing's table of derivatives is not stored, since its exercises and vestings reach the shares as rows of this table, and a filing whose table of shares holds no transaction stores nothing.

### insider_read
Grain: one row per span the insiders' readers read whole: a quarter of the SEC's data sets, or a day of the archive's daily index, from 19.13.

| Column | Type | Notes |
|---|---|---|
| `first_day` | TEXT | the span's first day: a quarter's first, or the day read |
| `last_day` | TEXT | the span's last day: a quarter's last, or the day read |
| `source` | TEXT | `data-set` for a quarter, `filing` for a day |
| `run_id` | TEXT | the read that recorded it |
| `read_at` | TEXT | UTC instant it was recorded |
| `filings` | INTEGER | the Form 4 and 4/A filings it held of the companies read |
| `stored` | INTEGER | the transactions it stored that were not stored before |

Primary key: `first_day`, `source`.

**What the insiders' history holds, so a reading tells a quiet company's nought from days no reader read** (see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted). Append-only, a span written once every filing of it was read: a day the refresh's limit stopped is not written and is read again on the next night from the filings not yet stored, and a weekday the archive posted no index for, a day it was closed, is written with no filing. A reading is none where these spans do not hold every weekday of its days.

### sec_ticker
Grain: one row per ticker per read of the SEC's own ticker file, from the 17.3 correction of 2026-10-16.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | a listed ticker as the file states it, a ticker the file lists twice kept once by its first line |
| `cik` | TEXT | the filer the file names for it, ten digits with the leading zeros |
| `title` | TEXT | the filer's name as the file states it |
| `run_id` | TEXT | the read that stored it |
| `read_at` | TEXT | UTC instant of the read |

Primary key: `ticker`, `run_id`.

Append-only, a read's rows written in one write, by the SEC tickers step by hand and in the monthly run's facts step and never by the night; the quarters fetch reads the newest read's filer for every member, taking it wherever the read lists the member's ticker (see: A member's filer is the one the SEC's own ticker file names for it, and the provider's only where the file names none).

### reading_pin
Grain: one row per reading version the local run reads under, from 20.1, written by hand.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the version, in the order written |
| `model` | TEXT | the model's identifier as LM Studio lists it |
| `model_file` | TEXT | the model's file by its path under LM Studio's models folder, forward-slashed, never a path a machine roots |
| `sha256` | TEXT | the file's SHA-256 over every byte, hashed whole when the version was written |
| `size` | INTEGER | the file's size in bytes |
| `modified` | TEXT | the file's last-modified instant, UTC, to its tick |
| `runtime_name` | TEXT | the runtime's name as the probe's answer stated it, kept as a record and compared with nothing |
| `runtime_version` | TEXT | the runtime's version as that answer stated it, kept as a record and compared with nothing |
| `prompt_version` | TEXT | the instruction's version, the first twelve hex characters of its SHA-256 |
| `temperature` | REAL | nought |
| `seed` | INTEGER | the seed every reading under the version is asked with |
| `answer_tokens` | INTEGER | the answer's budget |
| `context` | INTEGER | the context the model is loaded at, from its profile |
| `cutoff` | TEXT | the model's knowledge cutoff, a date, from its profile |
| `written_at` | TEXT | UTC instant |
| `history_completed_at` | TEXT | UTC instant the history read under the version completed, null until it has |
| `run_id` | TEXT | the run that wrote it |

Primary key: `id`.

Insert by the local run's pin by hand and never by the night or a slot; the newest row is the pin every run compares before it reads, and a run whose model, file or instruction differs from it refuses, as does an answer from a model it does not name, the runtime that served it compared with nothing (see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers). From 20.3 update by the local run's history read alone, which writes `history_completed_at` once, where it is null, as it finds no stored release left unread under the version.

### release_document
Grain: one row per exhibit stored as a member's results release, from 20.2, the EX-99 exhibit of an 8-K or 8-K/A carrying item 2.02; from the 20.3 correction of 2026-10-22 a filing holds a second where a check of its page put the exhibit it names as the release in the place of the one stored first.

| Column | Type | Notes |
|---|---|---|
| `accession` | TEXT | the filing's accession number |
| `cik` | TEXT | the filer's CIK padded to ten digits |
| `form` | TEXT | `8-K` or `8-K/A` |
| `filed` | TEXT | the day the SEC dated the filing, `YYYY-MM-DD` |
| `accepted_at` | TEXT | UTC instant the SEC accepted the filing, to the second |
| `exhibit` | TEXT | the exhibit's file name on the filing's index page |
| `url` | TEXT | the exhibit's own address on the archive |
| `text_gzip` | BLOB | the exhibit's text as the archive's reader makes it, gzip-compressed |
| `text_sha256` | TEXT | the SHA-256 of the text's UTF-8 bytes, lower-case hex |
| `text_length` | INTEGER | the text's length in characters |
| `run_id` | TEXT | the run that stored it, a slot's, the history's or a check's of the exhibits |
| `release` | INTEGER | 1 where the exhibit is the filing's release, 0 where a check stored another in its place; every row stored before the correction 1 |

Primary key: `accession`, `exhibit`. Index `release_document_by_cik` on (`cik`, `accepted_at`), the order a reader takes a filer's releases in.

Insert by the release fetch in the local run's slots, its history and its check of the exhibits by hand, and never by the night; an exhibit is stored once and never asked for again, and a reading reads its text back to the hash it was stored with (see: A member's results release is the EX-99 exhibit of its 8-K carrying item 2.02, stored compressed with the instant the SEC accepted it). From the 20.3 correction of 2026-10-22 update of `release` alone, by the check of the exhibits, to 0 on the exhibit stored first where the filing's page names another the release, in the write that stores that one; every reader of a release reads the rows holding 1, one a filing (see: A results release is the exhibit its filing's index page names as the release, and the lowest exhibit only where none is named so).

### release_check
Grain: one row per stored filing whose index page the release fetch has read for the exhibit it names as the release, from the 20.3 correction of 2026-10-22.

| Column | Type | Notes |
|---|---|---|
| `accession` | TEXT | the filing's accession number |
| `exhibit` | TEXT | the exhibit the page gave as the release, its file name, null where the page lists no EX-99 exhibit |
| `named` | INTEGER | 1 where the page names that exhibit a press, earnings or news release in its description or its file name, 0 where it was taken as the lowest |
| `replaced` | INTEGER | 1 where it was stored in the place of the exhibit stored before, 0 where that one stands |
| `checked_at` | TEXT | UTC instant of the check |
| `run_id` | TEXT | the run that checked it, a slot's, the history's or a check's of the exhibits |

Primary key: `accession`.

Insert only, by the release fetch, in the write that stores what it found: a slot and the history keep the check of each filing they store a release of, and `releases --exhibits` the check of every stored filing no check holds, oldest first, a page or an exhibit the archive does not answer left for the next run; a filing is checked once (see: A results release is the exhibit its filing's index page names as the release, and the lowest exhibit only where none is named so). The accuracy report reads it for the reference labels given on an exhibit a check has since replaced.

### release_day
Grain: one row per day and source the release fetch read, from 20.2.

| Column | Type | Notes |
|---|---|---|
| `day` | TEXT | the day read, `YYYY-MM-DD`: a day of the archive's daily index, or the New York day of a late slot's read of the current filings feed |
| `source` | TEXT | `daily index` or `current filings` |
| `posted` | INTEGER | 1 where the archive posted the day's index or the feed answered, 0 where it did not |
| `requests` | INTEGER | the SEC's documents asked for the day |
| `announcements` | INTEGER | the members' 8-Ks and 8-K/As it listed |
| `results` | INTEGER | those carrying item 2.02 |
| `stored` | INTEGER | the releases it stored |
| `read_at` | TEXT | UTC instant: the day read, or for the current feed the instant its late slot started |
| `run_id` | TEXT | the run that read it |

Primary key: `day`, `source`.

Insert and update by the release fetch alone, a day's row written again where it is read again; the early slot reads on from the newest day of the index it read, and the late slot reads the current feed back to the newest instant a late slot started (see: A member's results release is the EX-99 exhibit of its 8-K carrying item 2.02, stored compressed with the instant the SEC accepted it).

### release_filer
Grain: one row per filer of a stored results release, from 20.3.

| Column | Type | Notes |
|---|---|---|
| `cik` | TEXT | the filer's CIK padded to ten digits |
| `names` | TEXT | a JSON list of the names the filer files under, its name now first and then each it filed under before, as its submissions state them |
| `tickers` | TEXT | a JSON list of the tickers its submissions state for it |
| `read_at` | TEXT | UTC instant of the read |
| `run_id` | TEXT | the run that read it |

Primary key: `cik`.

Insert and update by the release fetch alone: a slot names a filer once as it stores the filer's first release, the history as it reads the filer's submissions, and `releases --names` every filer of a stored release no read has named, or every filer with `--again`, a filer's row written again where its names are read again; the local run reads it for the names the anonymiser replaces (see: A release is read with every name and date in it replaced by a neutral word wherever it stands, and product names kept).

### release_reading
Grain: one row per results release and reading version, from 20.3; from the 20.3 correction of 2026-10-22 one per exhibit and reading version, a filing's release read again where a check put another exhibit in its place.

| Column | Type | Notes |
|---|---|---|
| `accession` | TEXT | the release's accession, as `release_document` holds it |
| `exhibit` | TEXT | the exhibit it read, as `release_document` holds it; a reading stored before the correction the one exhibit its filing then held |
| `pin` | INTEGER | the reading version it was read under, `reading_pin`'s `id` |
| `outcome` | TEXT | `read` or `refused` |
| `cause` | TEXT | why it was refused, one of the causes an answer is refused for or that its stored text is not its hash, null where read |
| `results` | TEXT | the word the model answered, null where refused |
| `outlook` | TEXT | the word the model answered, null where refused |
| `tone` | TEXT | the word the model answered, null where refused |
| `demand` | TEXT | the word the model answered, null where refused |
| `seconds` | REAL | the time the reading took, its second ask included, null where nothing was asked |
| `prompt_tokens` | INTEGER | the prompt's tokens as the runtime counted them, null where it stated none |
| `cut_at` | INTEGER | from the 20.3 correction of 2026-10-22, the characters of the release kept where it was cut to the model's window, the last cut where it still stood refused; null where it was sent whole |
| `request_sha256` | TEXT | from the 20.3 correction of 2026-10-22, the SHA-256 of the last request's body as it was sent, lower-case hex, and for a carried reading the request it would send; null on every row stored before |
| `carried_from` | INTEGER | from the 20.3 correction of 2026-10-22, the reading version it was carried from where no request was sent under its own, null where it was read |
| `read_at` | TEXT | UTC instant, for a carried reading the instant the version it came from read it |
| `run_id` | TEXT | the run that read it, a slot's or the history read's, or that carried it, the new version's |

Primary key: `accession`, `exhibit`, `pin`.

Insert only, by the local run's slots, its history read and its pin by hand and never by the night; a release is read once under a version, a refused one kept refused with its cause and read again only under a new version, and code turns each word into a reading where a reader reads it (see: The release reading asks four closed questions written before any release is read, and code turns each answer into a reading). From the 20.3 correction of 2026-10-22 a reading answers for its filing only where it read the exhibit the filing holds as its release, a release past the model's window is read from its opening that fits (see: A release longer than the model's window is read from its opening that fits, with a marker where it was cut), and a new version's pin carries the version before's reading of each release whose request it would send unchanged in the write that writes the version, from the operator's rulings of 2026-10-23 whatever runtime and window each was written under where the model's file hashes the same, a release cut to fit or with less than its answer's room at either window read again (see: A new reading version carries each reading whose request and model file are unchanged at any window under any runtime, and reads the rest). The name page reads a stock's newest release a night may read under the newest version (see: A release reading is readable from the first night whose late slot starts after the release was accepted), and the accuracy report reads every row under it.

### release_probe
Grain: one row per probe, release and reading version, from 20.3.

| Column | Type | Notes |
|---|---|---|
| `kind` | TEXT | `twice`, `reidentify` or `distract` |
| `accession` | TEXT | the release probed |
| `pin` | INTEGER | the reading version it was probed under |
| `outcome` | TEXT | `read`, or `refused` where the runtime refused to name a company for `reidentify` |
| `cause` | TEXT | why an answer was refused, the second reading's cause before the first's, null where none was |
| `answer` | TEXT | the probe's answer: the second reading's four words for `twice`, the reading with the names in for `distract`, each null where it was refused, and the company the model named, at most 200 characters, for `reidentify` |
| `against` | TEXT | what the answer is set against: the first reading's four words, the reading with the names removed, or the filer's name now |
| `matched` | INTEGER | 1 where the two agree, two readings agreeing where their four words do or both were refused for one cause, and for `reidentify` where the answer names the filer; 0 where they do not; null where no company was named |
| `seconds` | REAL | the time the probe's asks took |
| `read_at` | TEXT | UTC instant |
| `run_id` | TEXT | the probe's run |

Primary key: `kind`, `accession`, `pin`.

Insert only, by the local run's probes by hand and never by the night or a slot, each over the sample drawn at the seed from the releases accepted before the samples' day, a probe going on from the releases it has not probed; the accuracy report reads it (see: A release is read with every name and date in it replaced by a neutral word wherever it stands, and product names kept).

### loop_idea
Grain: one row per prompt the idea generator put and reading version it was answered under, from 20.9.

| Column | Type | Notes |
|---|---|---|
| `prompt_key` | TEXT | the first 32 hex characters of the SHA-256 of the instruction's version and the prompt |
| `pin` | INTEGER | the reading version it was asked under, `reading_pin`'s `id` |
| `version` | TEXT | the generator's instruction's version |
| `index_code` | TEXT | the index the prompt was put for, `GSPC`, `MID` or `SML` |
| `family` | TEXT | the family whose rule's tables made the prompt |
| `year` | INTEGER | the fold's test year, the year after the newest session's for the prompt over all finished data |
| `prompt` | TEXT | the prompt as it was put, the fold's tables with no ticker and no date |
| `outcome` | TEXT | `answered` or `refused` |
| `cause` | TEXT | why it was refused, one of the causes an idea's answer is refused for, null where answered |
| `answer` | TEXT | the answer's text as the runtime sent it, null where the runtime refused it |
| `seconds` | REAL | the time the answer took, null where the runtime refused it |
| `prompt_tokens` | INTEGER | the prompt's tokens as the runtime counted them, null where it stated none |
| `asked_at` | TEXT | UTC instant |
| `run_id` | TEXT | the generator's run |

Primary key: `prompt_key`, `pin`.

Insert only, by the idea generator, a step of the monthly run and a verb by hand, and never by the night; a prompt is asked once under a version, a refused one kept refused with its cause, and asked again only under a new version or where its tables made another prompt. The walk-forward tester reads each prompt's newest answer through the one reader of the stored answers, and code turns each label it holds into a condition (see: The idea generator proposes conditions in the winners' grammar by closed labels code turns into levels, judged as a procedure inside each fold).

### taken_trade
Grain: one row per trade the operator took from a pick's card.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `taken_at` | TEXT | UTC instant of the Taken press |
| `index_code` | TEXT | the index of the card it was taken from, `GSPC`, `MID` or `SML` |
| `family` | TEXT | the family of that card, by the word it is stored under |
| `night` | TEXT | the night of that card |
| `sector` | TEXT | the stock's sector as the card stored it, which a card's sixth line counts open trades in; null where none was filed |
| `fill` | TEXT | decimal in code, the price the operator entered, or the plan's buy until the next session's open replaces it |
| `fill_date` | TEXT | the session the fill is for, the session after the card's night unless the operator entered another |
| `provisional` | INTEGER | 1 while the fill is the plan's buy awaiting the next session's open, 0 once it is an entered price or the open |
| `entered` | INTEGER | 1 where the operator entered the price, which is never replaced |
| `stop` | TEXT | decimal in code, the card's stop, null for a rule setting none |
| `target` | TEXT | decimal in code, the card's target, null for a rule that trails or sets none |
| `trail` | TEXT | decimal in code, the card's trail, null for a rule that does not trail |
| `cap` | INTEGER | the card's cap in sessions, null for a rule that caps none |
| `exit_price` | TEXT | decimal in code, the price of an exit the operator recorded, null while none is |
| `exit_date` | TEXT | the session of that exit |
| `followed_through` | TEXT | the newest night that followed the trade, null until one has |
| `ended_on` | TEXT | the session the night's follower found the trade ended on, null while it stands |
| `end_price` | TEXT | decimal in code, the price it ended at as the stock traded that day: the close its rule sold at, the book's sale, the operator's exit or its last close as a member |
| `end_reason` | TEXT | `stop`, `target`, `cap`, `sold`, `exit` or `left` |
| `result` | REAL | its result from the fill, in multiples of its risk, or in per cent of the fill for a holding with no stop; null while it stands |
| `shares` | TEXT | decimal in code, how many shares the operator says they bought, parts of a share allowed; null for a trade recorded without them, as every trade recorded before the column was |

Primary key: `ticker`, `taken_at`.

**The read surface writes it on the card's presses, and the night's follower follows it** (see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then). A Taken press inserts a row from the card the store holds, refused for a stock already holding an open trade, a fill at or under the stop, a fill dated before the session after the pick's night or on a day that is no session on the exchange's calendar, and a card stating no buy; a Not taken press deletes a row only while no night has followed it and no exit is recorded; and an exit press records the exit on a row holding no exit and not ended by the follower, dated on or after its fill. The shares are typed with the trade or added or put right later by a press of their own, on a trade held or ended, and are refused as a number of nothing or less (see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total). The follower writes each open row's follow each night, the provisional fill replaced by its session's stored open, and where the trade ended. No row holds the account's size, its risk or its cap (see: The account settings live in a file of their own under the data root and in nothing the store or the logs hold).

Declared column sets, stated per operation because that is the grain the rule is written at: ReadApi updates `exit_price` and `exit_date` when the operator records an exit, and `shares` when they record how many they bought; TakenFollower updates `fill`, `provisional`, `followed_through`, `ended_on`, `end_price`, `end_reason` and `result` when it follows a trade. No column is written by both in one operation, which is what permits the split.

### taken_record
Grain: one row per index and family the operator has taken a trade under.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `family` | TEXT | by the word it is stored under |
| `unit` | TEXT | `risks`, or `percent` for the sector heavyweights |
| `won` | INTEGER | the trades ended at their target, none for a rule setting no target |
| `lost` | INTEGER | the trades ended at their stop, none for a rule setting no target |
| `ended` | INTEGER | every trade ended, however |
| `open_trades` | INTEGER | the trades still open |
| `average` | REAL | the mean result over the ended, in the unit, once twenty have ended; null before |
| `same_nights` | INTEGER | the nights the operator took a trade of the family on the index |
| `rule_listed` | INTEGER | the rule's own picks listed on those nights, each a card the night stored |
| `rule_won` | INTEGER | those picks ended at their target, each bought at the next session's open; none for a rule setting no target |
| `rule_lost` | INTEGER | those picks ended at their stop; none for a rule setting no target |
| `rule_ended` | INTEGER | those picks ended, however |
| `rule_average` | REAL | the mean result over those ended, in the unit, once twenty have ended; null before |
| `night` | TEXT | the night the follower wrote it |

Primary key: `index_code`, `family`.

**The night's follower writes it whole each night over every trade the operator took, and nothing that makes a pick reads it** (see: The operator's own record states its average result once twenty of its trades in a family and index have ended). Beside the operator's counts it writes the same counts over the rule's own picks listed on the nights the operator took one, each bought at the next session's open as a taken trade's fill is and followed under the same management, so the two rows differ by the operator's choices and fills and not by the market of those weeks.

### dividend_reading
Grain: one row per member and fetch the quarters fetch stored, where the answer files a dividend part.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `fetched_at` | TEXT | UTC instant of the fetch, the same as its quarters' |
| `forward_rate` | TEXT | decimal in code, the forward annual rate a share as the provider files it |
| `last_ex_date` | TEXT | the last declared ex-dividend date the answer files, null where none |
| `by_year` | TEXT | JSON: each year's count of dividends, oldest first, empty for a company paying none |

Primary key: `ticker`, `fetched_at`.

**The quarters fetch keeps the dividend part of the answer it already asks for, at no further request** (see: A pick's next ex-dividend date is the calendar's where it declares one, and otherwise estimated from the dividend the quarters fetch kept or else from the newest fundamentals fetch and the steps its dividends leave in the bars). No row is deleted or updated.

### dividend_event
Grain: one row per ticker per ex-dividend date.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | a name the night stores, or a member the history run asked for |
| `ex_date` | TEXT | the ex-dividend date |
| `amount` | TEXT | decimal in code, the dividend a share as the provider restated it for splits on the day it was read |
| `unadjusted` | TEXT | decimal in code, the dividend a share as paid, null where the answer states none |
| `declared_on`, `record_on`, `paid_on` | TEXT | the declaration, record and payment dates, each null where the answer states none |
| `period` | TEXT | how often the provider says the company pays, as it states it, null where it states none |
| `currency` | TEXT | the currency the provider states, null where it states none |
| `source` | TEXT | `night` where the night's bulk answer carried it and `history` where the history run asked for it |
| `run_id` | TEXT | the run that kept it |

Primary key: `ticker`, `ex_date`.

**Each dividend a member paid, kept by the dividend keeper alone** (see: Each dividend a member paid is kept from the night's bulk answer and from one history run, and read as the provider restated it on the day it was read). The night's corporate action step hands it every dividend the bulk answer it already asked for carries for a name the night stores, and the history run on the operator's command asks each member an index holds today for its dividends from a date. A date held keeps its first row, so a dividend the night and the history both name is written once, and nothing updates or deletes a row. A split after a dividend was read leaves its amount on the basis of the day it was read. The name page reads a payer's rows for the years it raised and its trailing yield, and from 18.3 for the ex-dividend dates its chart marks (see: The chart marks each report and each ex-dividend date over its sessions, the ex-dates a kept dividend's and before the first kept one the steps the dividends leave in the bars). From 28.2 Paper reads hands the paper accounts the rows of the stocks they held, each dividend at what a share was paid on its date, so that a trade's money counts what it was paid while it was held (see: Paper trades count their dividends as the funds do); no rule, list or gate reads the table.

### sweep_answer
Grain: one row per sweep run recorded.

| Column | Type | Notes |
|---|---|---|
| `run` | TEXT | the run's folder name under the sweep's folder, the instant it started |
| `index_code` | TEXT | the index the run read, `GSPC`, `MID` or `SML` |
| `family` | TEXT | the family as the cards name it, by the word it is stored under |
| `design` | TEXT | the design where the family sweeps more than one, `a` or `b` for an index's sector heavyweights; null otherwise |
| `answer` | TEXT | `passed` where a setting the run read met the floors, its proposal or a setting its second stage crossed, and `none passed` otherwise |
| `recorded_at` | TEXT | UTC instant of the command that recorded it |
| `setting` | TEXT | from migration 102, the setting the run states its family would run, in the run's own words, the best edge after costs among the settings that passed or the strongest read where none did; null on a row recorded before the column and for a run stating none |
| `trades` | INTEGER | from migration 102, that setting's trades after costs, the holdings of a sector heavyweights design; null where `setting` is |
| `edge` | REAL | from migration 102, that setting's edge after costs, in risks for a swing family and as a fraction of the buy against its size cut for the sector heavyweights; null where `setting` is |
| `year_edges` | TEXT | from migration 102, JSON: each calendar year's edge after costs from 2019, the year to the edge, a year holding none null; null where `setting` is |
| `without_largest` | REAL | from migration 102, that setting's edge without its five largest results; null where the run states none |
| `settings_read` | INTEGER | from migration 102, how many settings the run's search read where it counts them, null for the pullback's search |
| `meeting` | INTEGER | from migration 102, how many of those settings met the floors after costs, null where `settings_read` is |
| `luck` | REAL | from migration 102, how many of that many settings luck alone would pass, null where `settings_read` is |
| `tester_run` | TEXT | from migration 102, the tester's run on the index's own history the command was given, its folder name; null where none was |
| `adjusted` | REAL | from migration 102, that run's adjusted p for the family, and for the sector heavyweights for the answer's design; null where `tester_run` is |
| `tester_passed` | INTEGER | from migration 102, 1 where that run passed the family and 0 where it did not; null where `tester_run` is |
| `ruled_on` | TEXT | from migration 103, the day the operator ruled the row's setting from among the strongest the run's search read, in place of the one the run states, its figures then that setting's; null on a row of the run's own setting and on one recorded before the column |
| `entry_kept` | INTEGER | from migration 103, for a ruled setting bought on an entry level, 1 where the run's second stage kept that level and 0 where it did not; null otherwise |

Primary key: `run`.

**The sweep answers command writes it, by hand after a sweep run, and nothing deletes it** (see: No family on any index is set aside or hidden by a test result without the operator's word). The command reads the answer the run states in its own folder, written by the sweep's own code where its report says whether a setting passed, and decides nothing itself: a run stating no answer, being one made before runs stated one or the pullback's base, which searches nothing, is refused with nothing written. From 20.11 it reads beside the answer the figures the run states for the setting its family would run and, given a tester's run on the index's own history, that run's verdict on the family, refusing with nothing written a tester's run over another index, one holding no verdict or two for the family, and a tester named beside a run stating no setting (see: A frozen card on the S&P 400 or 600 states its sweep's figures and that no setting beat luck or the tester's bar). From migration 103, on the operator's ruling of the evening of 2026-10-20, given the day of a ruling, a setting among the strongest the run's search read and the entry its second stage read it at, it records that setting's figures as the stage states them in place of the run's own, with the day and whether the stage kept the entry, refusing with nothing written a setting not among the strongest and an entry the stage did not read on it, and a frozen card drawing such a row names the setting as the operator's and, where the entry was not kept, says it depends on its exact setting (see: The S&P 400's and 600's families freeze at the settings their own sweeps would run, the S&P 400 drift at the setting the operator ruled and business first on the pullback's base). Recording a run again writes its row again, which is the update. A family's card draws its one line, "Its sweep found no setting that passed the floors", where the newest answer recorded for each of the family's designs on its index says none passed and, from 20.11, no live rule of the family was registered after the freeze made on the newest of them, and a frozen card on the S&P 400 or 600 draws the figures of the answer its live rule's freeze followed, the newest recorded at or before it. The rows are kept: each is what the operator was told of a sweep, and a row recorded for a run whose folder was later removed still says what that run found.

### forward_return
Grain: one row per listing per horizon, one per swing filter row carrying a plan per swing horizon, and from 17.14 one per S&P 500 pullback pick walked under an exit of the menu.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the listing's date, which a swing filter row shares |
| `horizon` | TEXT | `5`, `21` or `setup` for a listing; `swing` or `swing-20` for a swing filter row's plan at the nearest bands and `clear` or `clear-20` for its section 10 plan, each over the setup's cap and over twenty sessions as context (see: A swing filter row carries both swing plans, each scored from the night's close, and a candidate's setups are scored on the plan its own trade gate reads); `breakout` for a trade the breakout family passed, over its own cap (see: A breakout is a close above the year's high on heavy volume after its ranges narrowed, sold on a trailing stop with no target); `drift` for one the earnings drift family passed, over its own (see: The earnings drift buys a beat with a strong reaction within five sessions, stopped under the reaction session's low); and from 17.14 `exit` for an S&P 500 pullback pick walked under the exit of the menu its list carried, on the plan its night's filter version's trade gate read, so the swing filter row's own horizons keep their plan's outcome (see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources) |
| `outcome` | TEXT | `win`, `loss`, `unresolved`, `never entered`, `trailed`, or null while immature. `trailed` is a trailing trade's alone, sold at a close under its stop, and such a trade ended by its cap is `unresolved`; it is never `win` or `loss`, having no target. From 17.13 a pick walked under an exit of the menu its family's approved setting names is `trailed` where a close under a stop the exit raised to trail sold it, and `unresolved` where the exit's time sold it. `never entered` is the setup horizon's alone: the price never closed at or below the entry zone's top edge, so there was no purchase to score (see: A setup is scored from its entry, and a target reached before the entry is never a win) |
| `resolved_on` | TEXT | date: the session a horizon matured or a setup resolved on, the cap's own session for a setup timed out, and null while immature |
| `return_pct` | REAL | for the two session horizons, the move from the listing's close; for the `setup` horizon, the move from the close the setup was entered at, and null where nothing was entered or the entry and the stop fell on one session (see: A setup is scored from its entry, and a target reached before the entry is never a win) |
| `base_rate` | REAL | the universe figure for this horizon, over every name-night in the window rather than over the listed ones, and null for the `setup` horizon |
| `break_even` | REAL | the share of the time this plan had to be right to come out even, as a percentage, computed from the close the setup was entered at, its stop and its first traded target. The `setup` horizon's alone, and null on the two session horizons, which ask what the market did rather than what a plan demanded (see: A stored break-even is measured from the close the setup was entered at, as a percentage beside the figures it is compared with) |
| `null_win` | REAL | the share of the time a plan with no edge would have reached this one's target before its stop, simulated from the fill it was scored from under the name's trailing volatility with the session cap and the round trip the calibration carries. The `setup` horizon's alone, on a resolved row alone, and null on a row decided before the column existed (see: A setup's null win probability is calibrated from its own plan, and its planned break-even is shown beside it) |
| `null_win_at_sensitivity` | REAL | the same bar at the round trip shown as a sensitivity beside the one the calibration carries (see: The calibrated null carries a round trip of ten basis points, and thirty is shown as a sensitivity) |
| `planned_risk` | REAL | what the plan put at risk from the fill, as a percentage of it, which is what a realized loss is stated in multiples of, and what a trailing trade's result is divided by to be read in multiples of its risk |
| `on_earnings` | INTEGER | 1 where the session the setup resolved on was one the name reported on, 0 where it was not, and null where nothing resolved. Stored rather than asked for when a record is read, because the calendar holds a year and a candidate's record is read over four |

Primary key: `ticker`, `session_date`, `horizon`.

**`break_even` and `return_pct` are present together on the `setup` horizon and absent together.** Both are measured from the close the setup was entered at, so a setup nobody entered has neither and a setup that entered and stopped on one session has neither, the store not saying where in the zone that fill sat. Five of the 93 setups the operator's store had resolved on 2026-09-16 were that shape, which is why the figures computed over these rows state the population they were computed over rather than counting every resolved row. An entry is admitted only inside the plan's own range, from its stop to the lower of its entry zone's top edge and its target, so no entry sits where the share is undefined (see: An entry is admitted only inside the plan's own range, and a plan with no entry zone takes its whole range as its zone).

**The four columns beside the two figures are written on the night a setup resolves and are not recomputed.** The bar a setup with no edge would have cleared is simulated under the name's trailing volatility, and whether the session it resolved on was one the name reported on is read off the calendar. Bars are kept for a year and the calendar dates a print for a year, while a candidate's record is read over about four years of nights, so a figure recomputed when the record is read would be a figure that stopped being computable. A row decided before these columns existed carries none of them, and a record counts no setup without a bar rather than counting it against the bar its plan stated.

**A row is written until its outcome is decided and never after** (see: An outcome once decided is never rewritten, and a setup still in play is scored with its plan scaled by its listing session's adjustment factor). The filler writes a row while its `outcome` is null and leaves it once it is not, so a corporate action refetch restating the bars a decided row was scored on, and the year's retention dropping them, change nothing stored. `base_rate` is the one column written over a decided row, being the universe's figure as the window fills. A setup still in play is scored with its plan's stop, first traded target and entry zone's top edge each multiplied by the listing session's `close` over its `raw_close`, a factor of one on the night the listing is written.

**The base rate's population is every name-night** (see: The base rate is over every name-night, and never over the listed ones). A `listing` row exists for every index member every night, and the figure is computed over all of them for the horizon it is stated at. It is null for `setup`, because target before stop is a question about a plan and a name with no plan has no answer to it (see: The `setup` horizon has no universe base rate, and the column is null for it). It repeats down the table by design: the row is what the run page reads, and a figure that has to be joined for is a figure that can be shown without it (see: `base_rate` is stored per row on purpose, and the reason is that the row is what gets read).

The `setup` horizon is the one that matters: it records whether the plan's target was reached before its stop, within the time cap. `unresolved` is a value rather than a null, so it is counted in its own column and never in a rate.

### facts
Grain: one row per ticker per night.

| Column | Type | Written by |
|---|---|---|
| `ticker` | TEXT | FactsAssembler |
| `session_date` | TEXT | FactsAssembler |
| `payload` | TEXT | FactsAssembler on insert, ChangeDetector on the retention update that empties it. JSON: every number the computed sections may use, each with its source |
| `payload_hash` | TEXT | FactsAssembler |
| `material_changes` | TEXT | ChangeDetector. JSON list, empty where there was nothing to compare against, and null where the comparison could not be made, being a facts file that is empty or names a fact twice |

Primary key: `ticker`, `session_date`.

Declared column sets, stated per operation because that is the grain the rule is written at: FactsAssembler inserts `payload` and `payload_hash`, and deletes the row it is about to insert again where the stored hash differs from tonight's; ChangeDetector updates `material_changes`, and updates `payload` to empty under the retention below. No column is written by two components in one operation, which is what permits the split. A replaced row starts with no change list, and the detector, which runs next, writes it again; a list stands on a row whose file is unchanged, and one the detector made is kept where the file it was made against has since been emptied by the retention.

The column sets were declared disjoint until the phase 5 sign-off, and the retention 5.4 added made that false in the sentence a reader is most likely to trust: `ChangeDetector` runs `UPDATE facts SET payload = ''`, so `payload` is the assembler's on insert and the detector's on update. The retention paragraph below described exactly that and the declaration thirteen lines above went on saying the sets do not overlap, which is one section holding two statements of one fact.

**Retention, settled at 5.0 and implemented at 5.3.** Section 16 states that a facts row is kept for every night a name was on the list or was opened, and that other nights keep the hash only. Nobody owned it, and the behaviour it describes is not a delete: the row stays and `payload` is emptied, so the hash still answers whether a later night's facts differ without holding the facts they differ from. That is an update, and `ChangeDetector` already owns Update on this table, so the retention is its work rather than a second updater. A table may have different owners for different operations and never two for one, and giving the assembler an update here would break that for a rule that fits the component which already reads last night's row against tonight's.

The retention is implemented at 5.4 rather than at 5.3, because the listings read it needs is a read of a store 5.4 creates, and a component declaring a read of a table nothing has created is a declaration with nothing behind it.

**"or was opened" is dropped, because nothing records an open.** No table in this file holds that a name was read, so half the stated rule could not be implemented and the cell would have promised a behaviour no test could induce. What stands is the half the store can answer: a night the name fired is kept whole, and every other night keeps the hash. That gives `ChangeDetector` a listings read, which its matrix row carries, and the ordering is already right, since the night writes the shortlist before the facts file.

The cost is what the rule is for. One row per name per night at index size is about 125,000 rows a year, and a payload holding every number the computed sections may use is the largest of them by an order of magnitude; keeping every payload forever is hundreds of megabytes a year against the twelve the listings cost.

### fundamentals
Grain: one row per ticker per filing date.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `filing_date` | TEXT | date the figures were reported |
| `fetched_at` | TEXT | UTC instant |
| `payload` | TEXT | JSON: quarters, balance sheet, segments, guidance, ratings |
| `source` | TEXT | which provider or filing each part came from |

Primary key: `ticker`, `filing_date`.

Kept forever, never updated. Providers restate, and keeping the filing date is what makes it possible to know later what was known at the time.

**One fetch writes the twelve most recent filings the provider returns, which is a write window and not a retention one** (see: Twelve filings are stored and five are shown). Nothing deletes from this table and no row has a deleter, so a name's count grows past twelve as later filings arrive one at a time. The endpoint returns years of quarters in one call, so the window costs nothing beyond what is written, and it is counted in filings rather than over a date range so a company that missed a filing does not get a shorter window than one that did not. The numbers section shows five of them, which is a display decision.

`payload` holds the quarter's figures, the balance sheet, the margin computed from that filing's own revenue and gross profit, and the quarter's growth on the same quarter a year before and on the quarter before it, computed from the earlier filings returned with it (see: A quarter's growth is computed on its own row from the filings the provider returned), and on the newest filing's row the company's identifier at the filings archive, from 6.8, which a research pass reads the company's own release by. The earnings bases, the valuation on each of them, and the next print's consensus estimate sit on the newest filing's row alone, because a ratio has a price in it and a price moves every session, and every fetch stores them again as its own copy in `fundamentals_snapshot`, which readers take over the row's.

**Two providers fill one row and `source` says which filled what, part by part.** The company financials endpoint supplies eleven parts, the analysts' `ratings` and the `dividend` among them, and the filings archive five: `segments`, `revenueTables`, `tableGrowth`, `guidance` and `facts`, which that endpoint files for no name at all. The archive's five sit on the newest filing's row alone for the reason the ratios do and one of its own: a segment table is read from one filing's report page and the guidance from one announcement's exhibit, so writing either onto a historical row would state that an older quarter's segments were this quarter's, and deriving them per filing would cost a request per row for figures nothing reads. A seventeenth part, `periodEnd`, is the quarter's end and comes from either provider on any row: the company financials endpoint labels a quarter with the last day of its month, and the archive's index states the period each 10-Q and 10-K covers, so a row takes the period of the periodic report ending within a week of that label and keeps the label only where the archive was not read or indexes no such report, and `source` names whose date it is (see: A quarter ends on the date the company's own filing states).

`source` distinguishes three reasons a part can be empty and they are not the same morning: the provider files it for nobody, the archive answered and served none, and the archive was not read. A column that could not tell the third from the first would report a company with no segments after a failed fetch. `segments` holds the report the figures were read from, the scale the table stated, its period columns and its groups in the order the table states them; `revenueTables` holds the filing's other tables of revenue by a grouping, by market, product or region, each in that shape (see: The filing's other tables of revenue by a grouping are kept beside its segment table); `tableGrowth` holds each of those tables' groups' change on the same months a year before, computed from the columns the table states (see: A group's growth in a filing's own tables is computed from the columns the table states); `guidance` holds management's own passage with the exhibit and the date it was filed on, and never a figure struck from it (see: Guidance is stored as management's own prose, and the facts file carries each figure the passage states as the claim checker reads it); `ratings` holds the analysts' mean rating on a scale of one to five, their mean target price and how many rate the name at each of five grades from a strong buy to a strong sell, as the provider files them (see: The name page draws the analysts' figures each labelled as theirs and dated by its fetch, and no written sentence states one); `dividend` holds, on the newest filing's row alone for the reason the ratios do, the forward annual rate a share, the forward yield and the payout ratio as the provider states them, and the ex-dividend and pay dates, as the provider files them and a company paying none filing a rate of zero and no dates (see: The numbers section draws the dividend the provider files from the newest filing alone, and nothing for a company paying none); `facts` holds the archive's own filed figures under the concept each was filed against, over the same twelve quarters the filings are stored over, for a named set of concepts rather than every concept the archive holds.

### fundamentals_snapshot
Grain: one row per ticker per fetch.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `fetched_at` | TEXT | UTC instant of the fetch |
| `payload` | TEXT | JSON: the earnings bases, the valuation, the market value, the ratings, the dividend and the next report as that fetch stated them |

Primary key: `ticker`, `fetched_at`.

Kept forever, never updated. Every fetch the fundamentals fetcher makes writes one, whether or not it found a filing the store did not hold, in the same transaction as the filings it wrote. The six parts are the ones a `fundamentals` row carries on the newest filing alone because they are as of the fetch rather than as of a filing, and they are built by the same code for both, so a copy and the newest row written by one fetch hold the same values. A `fundamentals` row is never updated, so without this table a later fetch finding no new filing would have nowhere to put a price that has moved. The facts assembler reads the newest copy over the newest filing's own parts, and the read surface does the same for the newest copy fetched on or before the night a page is about, so an earlier night's page draws what the store held that night (see: A regenerated report is written whole by the paid model from the company's figures as they stand on the day it runs, and not on a day a pass wrote the name's own sections). The decision cards read the newest copy's dividend over the newest filing's for a company whose dividend the quarters fetch has not kept (see: A pick's next ex-dividend date is the calendar's where it declares one, and otherwise estimated from the dividend the quarters fetch kept or else from the newest fundamentals fetch and the steps its dividends leave in the bars).

### reported_quarter
Grain: one row per ticker per fetch per quarter.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `fetched_at` | TEXT | UTC instant of the fetch |
| `session_date` | TEXT | the night's session the fetch was made on |
| `period_end` | TEXT | date the quarter ends, as the provider labels it |
| `filing_date` | TEXT | date the figures were filed, null where the provider files none |
| `report_date` | TEXT | date the quarter was reported, from the provider's earnings history |
| `revenue`, `operating_income`, `net_income`, `operating_cash_flow` | TEXT | decimal in code, as the provider files them |
| `eps_actual`, `eps_estimate` | TEXT | decimal in code, earnings a share and the analysts' estimate, on this fetch's per-share basis |
| `eps_trailing` | TEXT | decimal in code, the actual earnings a share of this quarter and the three before it summed, worked out at the fetch |
| `sales_growth` | TEXT | decimal in code, revenue against the same quarter a year earlier, worked out at the fetch |
| `sales_growth_before` | TEXT | decimal in code, the year-earlier quarter's own growth on the year before it |
| `operating_margin` | TEXT | decimal in code, operating income over revenue |
| `margin_year_earlier` | TEXT | decimal in code, the year-earlier quarter's operating margin |
| `close_after` | TEXT | decimal in code, the close on the first session after the report, from the closes this fetch asked for |
| `close_after_session` | TEXT | the session that close is on |
| `basis_session` | TEXT | the newest session of the closes this fetch asked for |
| `basis_close` | TEXT | decimal in code, that session's close, which tonight's close is brought to this fetch's basis by |
| `shares` | TEXT | decimal in code, the shares outstanding the quarter's balance sheet files, on this fetch's split basis, null where it files none and on every row a fetch stored before the column existed |
| `interest_expense` | TEXT | from 15.2, decimal in code, the quarter's interest expense as the income statement files it, with the sign the provider files it under, null where it files none |
| `interest_read` | INTEGER | from 15.2, 1 where the fetch that stored the row read the income statement's interest expense, filed or not, and 0 on every row stored before, whose null says nothing about what was filed; from 23.10's second part no rule reads it, the cover reading the interest each quarter's filing states |
| `gross_profit` | TEXT | from 18.2, decimal in code, the quarter's gross profit as the income statement files it, null where it files none |
| `capital_spending`, `free_cash_flow`, `dividends_paid` | TEXT | from 18.2, decimal in code, the quarter's capital spending, free cash flow and dividends paid as the cash flow statement files them, with the sign the provider files each under, null where it files none |
| `lines_read` | INTEGER | from 18.2, 1 where the fetch that stored the row read the gross profit and the three cash flow lines, filed or not, and 0 on every row stored before, whose nulls say nothing about what was filed |

Primary key: `ticker`, `fetched_at`, `period_end`.

Kept forever, never updated and never deleted. One fetch writes the twelve newest quarters it returns, whether or not an earlier fetch stored some of them, so a reading reads one fetch's rows and never mixes two (see: Reported quarters are stored per fetch, so every quarter a reading reads shares one fetch's per-share basis). The provider restates earnings a share after a split and adjusts its closes as of the day it is asked, so a quarter's earnings and the close after its report are on one basis only beside the other quarters the same fetch returned. The growths, the margins, the trailing earnings and the close after each report are worked out at the fetch because they read quarters and closes older than the twelve kept: the twelfth quarter's trailing earnings need three quarters before it, and a close three years back is held by no bar the store keeps. About four fetches a member a year write about 25,000 rows a year.

This table is apart from `fundamentals` and the report pass's own fetch, which are unchanged. The rows `fundamentals` holds carry no operating income and no operating cash flow and are never updated, so they could never gain the two, and writing that table nightly would read the filings archive on the night after a release, often before the quarterly report exists, and change every member's facts file.

From 14.3 each row carries the shares its quarter's balance sheet files, read from the answer the fetch already asked for, and the sector heavyweights value a member from the newest fetch carrying any: the newest count filed before the session times tonight's close brought to the count's basis by `basis_close` over the store's close on `basis_session` tonight (see: The night values a member from its newest fetch, tonight's close brought to the count's basis by the fetch's own close). The provider restates its counts to its split basis as of the day it is asked, which is the fetch's, so the counts a fetch stored share that basis with its closes.

### quarter_ask
Grain: one row per ticker per night asked.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the night's session the ask was made on |
| `asked_at` | TEXT | UTC instant |
| `reason` | TEXT | `fill`, `joined`, `report` or `waiting`: the start's fill, a member's first night in the index, the first night after a report, or an ask again for a quarter not yet in the answer |
| `awaited` | TEXT | the period end of the quarter asked for, null where any quarter would do |
| `outcome` | TEXT | `stored`, `not yet posted`, `nothing returned` or `refused` |
| `quarters` | INTEGER | the quarter rows the ask stored |
| `weighted` | INTEGER | the weighted calls the ask spent: 10 for the fundamentals, and 1 for the closes where the answer was stored |
| `nights` | INTEGER | the nights the member has been asked on for this quarter, this one included |
| `next_ask` | TEXT | where the ask stored nothing, the session the member is next asked on once its asks after the first pass the retries, and null where that is the next night |
| `detail` | TEXT | what the provider said where the ask stored nothing |

Primary key: `ticker`, `session_date`.

Kept forever, never updated and never deleted. It is the record the schedule reads: a member is asked on the first night after its report and, where the answer does not yet carry the quarter, on each of the five nights after and weekly after that, until the quarter appears or the next report date passes (see: A member's reported quarters are fetched on the night after it reports, and asked for again on the five nights after and weekly after that until the quarter is posted). A night run again for its session keeps the ask it made, so the insert ignores the conflict rather than asking twice. The run page reads it for who was asked tonight and why, who is still waiting and when each is asked next, and how far the fill has come.

### company
Grain: one row per ticker per storing fetch.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `fetched_at` | TEXT | UTC instant of the fetch, the one its `reported_quarter` rows carry |
| `cik` | TEXT | the company's filer at the filings archive, ten digits with the leading zeros: the filer the SEC's own ticker file names for the ticker at its newest read in `sec_ticker` listing it, or where no read lists it the provider's, null where neither does |
| `sector` | TEXT | the GICS sector the provider files, null where it files none |
| `industry_group` | TEXT | the GICS industry group, null where none is filed |
| `industry` | TEXT | the GICS industry, null where none is filed |
| `sub_industry` | TEXT | the GICS sub-industry, null where none is filed |
| `strong_buy`, `buy`, `hold`, `sell`, `strong_sell` | INTEGER | from 15.2, the analysts' five rating counts the same answer files, null where it files none and on every row stored before |
| `rating_mean` | REAL | from 18.2, the analysts' mean rating on the provider's scale from one, a strong sell, to five, a strong buy, a statistic, null where the answer files none and on every row stored before |
| `target_price` | TEXT | from 18.2, decimal in code, the analysts' mean target price as the answer files it, null where it files none and on every row stored before |
| `cik_source` | TEXT | from the 17.3 correction of 2026-10-16, where `cik` came from: `provider` for the provider's answer, `sec` for the SEC's own ticker file, null where `cik` is and on every row stored before; from its correction of 2026-10-26 `sec` wherever the file lists the ticker and `provider` only where it does not (see: A member's filer is the one the SEC's own ticker file names for it, and the provider's only where the file names none) |

Primary key: `ticker`, `fetched_at`.

Kept forever, never updated and never deleted. Each fetch the quarters step stores writes one row in the same write as its quarters, from the answer it already asked for and with no request of its own, and `quarters --companies` asks every member no fetch has stored one for, once, so the sector heavyweights read every member from their first night. The heavyweights read each member's newest row: the CIK ranks a company once whatever classes it lists (see: Companies are ranked by CIK with one listing held, the class that traded the more dollars over fifty sessions), and the sector places it, with the fourteen moves of 2023-03-17 read by date (see: A company's sector on a session is the GICS sector the provider files, with the fourteen moves of 2023-03-17 read by date). The provider files the classification as of its last update with no dated history, which is why the moves are a committed table, and `membership.sector` is the index snapshot's own scheme and is not read for it. From the second 15.1 correction of 2026-10-21 the move annotator reads every member's newest row fetched before the night started for the industry and sector its group is read by, and every page names a member's industry by its newest row's (see: Every member is named and grouped by the GICS industry and sector its company fetch files).

### fundamental_reading
Grain: one row per ticker per night.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the night's session |
| `state` | TEXT | `improving`, `steady`, `deteriorating`, `not enough quarters` or `no fundamentals yet` |
| `read_from` | TEXT | the period end of the newest quarter the readings were read from, null where none is stored |
| `fetched_at` | TEXT | the fetch the quarters were read from |
| `awaited` | TEXT | the period end of a newer quarter the calendar says has been reported and the store does not yet hold |
| `readings` | TEXT | JSON: the four readings, each with the quarters it was read over, its figures as text and what was absent where it could not be read |

Primary key: `ticker`, `session_date`.

Kept forever: the order a night's list was drawn in is read from that night's rows. From 23.10's second part a night reads the quarters fetched by it, each quarter's lines for the trajectory and the earnings quality read from its filing as first filed before the session and otherwise from its results release readable on the night, and the record and the valuation from the fetches; a quarter filed or released after the session is never read, so a night run again later reads no quarter from its future (see: The rules read each quarter from its filing and then its release from the moment the SEC made it public, and the cover from the four newest quarters stating interest). The reader's delete removes one night's set, the night it is writing, so a night run again replaces its own rows whole and a member no longer in the index keeps none on it (see: Four readings of a member's reported quarters are worked out every night by rules the measured split settled, and its state is read from sales and operating margin alone).

### member_reading
Grain: one row per index, session and member of the S&P 500, 400 and 600 on the night.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index the member was read in, `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the night's session |
| `ticker` | TEXT | |
| `close` | TEXT | decimal in code, the session's close as it traded, null where the member holds no bar on it |
| `dollar_volume` | TEXT | decimal in code, the mean of close times volume over the 50 sessions to it, null under 50 |
| `company_value` | TEXT | decimal in code, the company's value on the session from the count filed before it, null where none was filed |
| `cost` | REAL | the round trip a trade bought and sold at the close pays, in per cent of it, at the published table's value |
| `cost_double` | REAL | the same at double the table |
| `profit` | INTEGER | 1 where the four newest quarters read before the session, each from its filing and otherwise its results release, sum their net income above nothing, 0 otherwise |
| `coverage` | INTEGER | 1 where the four newest quarters read before the session whose filing states interest hold operating income at least twice their interest expense, or none states interest and the four newest hold operating income, or the company is a financial one, 0 otherwise; null only on rows written before 23.10's second part |
| `state` | TEXT | the state the night's fundamental reading gave the member, null where it read none |
| `year_high` | TEXT | decimal in code, the highest high of the 251 sessions before the session, read on a night whose store's year holds fewer over the ones before it from `pulled_bar` at the store's scale; null on a member's first bar and, on such a night, for a member the pull holds too few for |
| `nearness` | REAL | the close over that high, as stored |
| `since_high` | INTEGER | the sessions since that high was made |
| `volume_ratio` | REAL | the session's volume over its 50-session average as the indicators store it |
| `industry` | TEXT | the GICS industry the member's newest company fetch files, null where none is filed |
| `industry_month` | REAL | the industry's S&P 500 members' return over the 21 sessions to the session, each weighted by its value at the window's start, null where the industry holds no S&P 500 member read |
| `industry_quarter` | REAL | the same over 63 sessions |
| `peer_surprise` | REAL | the mean surprise in per cent of the industry's S&P 500 members reporting in the 20 sessions before the session, each weighted by its value on the session before it, null where none reported |

Primary key: `index_code`, `session_date`, `ticker`.

**The member reader writes it in the night after the fundamental readings, and is its own deleter** (see: A 400 or 600 trade pays the published effective spread for its size and price, and its pass tests read the edge after it). A night run again for a session replaces that session's rows and no other's. From 23.10's second part the profit and the coverage read the member's quarters through the core's one reader of them, the quarters the fetches stored naming them and each read from its filer's `filed_fact` rows and otherwise its `release_document` (see: The rules read each quarter from its filing and then its release from the moment the SEC made it public, and the cover from the four newest quarters stating interest). Every reading is the one function the sweeps read it with, so a figure the page shows on a night is the one a sweep would have read there. Kept forever.

### fundamental_score
Grain: one row per index, session and member of the S&P 500, 400 and 600 holding a bar on the night, from 22.8.

| Column | Type | Notes |
|---|---|---|
| `index_code` | TEXT | the index the member was scored in, `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the night's session |
| `ticker` | TEXT | |
| `quarter` | TEXT | the end of the newest quarter whose filings the checks read, null where its filer's facts hold none filed before the session |
| `year_before` | TEXT | the end of the quarter a year before it, null where none is filed |
| `awaited` | TEXT | the end of a newer quarter the calendar says was reported on or before the session that no filing stored yet states, one ending more than 45 days after `quarter`, null where none is awaited |
| `financial` | INTEGER | 1 where GICS files the company in its Financials sector on the session, scored on the seven checks that apply to it |
| `passed` | INTEGER | the checks passed |
| `applied` | INTEGER | the checks that applied and were read |
| `word` | TEXT | `strong`, `mixed` or `weak`, read as a share of the checks that applied; null where fewer than five were read |
| `checks` | TEXT | JSON: the nine checks in order, each its number, its answer, `passed`, `failed`, `not filed` or `not applying`, the amounts it weighed as decimal text, the two ratios it weighed in the invariant form and the line not filed |
| `gross_profitability` | REAL | the four newest quarters' gross profit over the total assets at the newest quarter's end, a statistic |
| `gross_rank` | INTEGER | its place on that figure among the index's members holding it, the highest first |
| `gross_ranked` | INTEGER | the index's members holding it |
| `multiple` | REAL | the price over the four newest quarters' earnings as the valuation reading works the company's value, null where those earnings are nothing or less or no count is filed |
| `industry` | TEXT | the GICS industry the member's newest company fetch files, null where none is filed |
| `industry_multiple` | REAL | the median multiple of the industry's members on the index holding one, null where fewer than three do |

Primary key: `index_code`, `session_date`, `ticker`.

**The fundamental scorer writes it in the night after the member readings and again after the filings refresh, and is its own deleter** (see: The fundamentals scorecard scores every member on nine checks of its filings as first filed, and only the quality family's rule reads it). Each row is the core's one scorecard over the member's filer's facts as first filed before the session and the store's own closes, which the share check reads for the splits between its two counts, so a split before the store's first session is not seen. Each run, the night's second after its filings refresh among them and `scores` by hand, replaces its session's rows and no other's. The chart page and the full page read a stock's newest row on or before the night they draw. Kept forever.

### quality_night
Grain: one row per rule, index and session Quality at a fair price's step read, from 22.9.

| Column | Type | Notes |
|---|---|---|
| `rule` | TEXT | the rule the night was read under, `provisional` until a freeze registers one |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the night's session |
| `members` | INTEGER | the index's members on the night |
| `scored` | INTEGER | the members holding a bar on the night whose scorecard read any check |
| `qualified` | INTEGER | the members that qualified |
| `held` | INTEGER | the holdings open after the night |
| `reshuffle` | INTEGER | 1 where the night reshuffled, the family's first night or the first it read in a month |
| `settings` | TEXT | JSON: the rule, its floor in nine, how it reads the valuation, the trend, the holdings, whether it sells on a filing, and the words the card states the rule in |
| `fault` | TEXT | the failure that stopped the index's part, null where none did |

Primary key: `rule`, `index_code`, `session_date`.

### quality_result
Grain: one row per rule, index, session and member holding a bar on the night, from 22.9.

| Column | Type | Notes |
|---|---|---|
| `rule` | TEXT | as `quality_night` |
| `index_code` | TEXT | |
| `session_date` | TEXT | |
| `ticker` | TEXT | |
| `passed` | INTEGER | 1 where the member qualified |
| `place` | INTEGER | its place in the family's order among those that qualified, null where it did not |
| `passed_checks` | INTEGER | its scorecard's checks passed on the night, as `fundamental_score` stored them |
| `applied` | INTEGER | the checks that applied and were read |
| `value_place` | REAL | the ledger's valuation reading of the member on the night, null where it read none |
| `reason` | TEXT | why it did not qualify, null where it did |
| `carried` | REAL | its growth carried from its first answer by the night's close over the close of its answer before, both as the store holds them on the night, 1 on its first; a statistic |

Primary key: `rule`, `index_code`, `session_date`, `ticker`. A second index on `rule`, `index_code`, `ticker` and `session_date` serves a member's newest answer before a night.

### quality_holding
Grain: one row per rule, index, stock and night it was chosen, from 22.9.

| Column | Type | Notes |
|---|---|---|
| `rule` | TEXT | as `quality_night` |
| `index_code` | TEXT | |
| `ticker` | TEXT | |
| `chosen_on` | TEXT | the reshuffle's session it was chosen at |
| `buy_close` | TEXT | decimal in code, its close that night at the store's scale |
| `bought_on` | TEXT | the first session after it the store holds, null until it is stored |
| `fill` | TEXT | decimal in code, its open on that session at the store's scale |
| `gap` | REAL | the open over the choice's close less one, through the core's one pricing function |
| `bench_gap` | REAL | the mean of the same over the members answered on the night it was chosen holding an open |
| `members` | INTEGER | the members that mean read |
| `growth` | REAL | its close over its choice's close, carried night by night |
| `through` | TEXT | the session its growth was carried to |
| `ended_on` | TEXT | the session it was sold at, from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day, null while held |
| `sale` | TEXT | decimal in code, its close on that session, or the open of `sold_on` where that holds one |
| `end_reason` | TEXT | `open`, `no longer qualifies` or `left the index`, and from 21.16 `under its 200-day average` for a rule selling a holding bought before the night at a close under it, and from 23.10's second part `a close under its stop` and `took profit`, and from migration 227 `closed because its version was replaced`, which an order of a replaced setting never bought says too |
| `result` | REAL | its growth less one less its gap, that growth carried on to the open of `sold_on` where that holds one, null while held or where it was sold before its buy |
| `benchmark` | REAL | the members' mean carried growth from its choice to its sale less one less `bench_gap` |
| `cost` | REAL | its round trip in per cent of its buy at the published table, its company valued as the member readings read it on the night it was chosen |
| `edge` | REAL | its result less its benchmark in percentage points, less its round trip |
| `stop` | TEXT | decimal in code, from 23.10's second part the stop under its fill, the typical daily moves its book's exit states on the night it was chosen; null for a holding bought before and until it is bought |
| `take_profit` | TEXT | decimal in code, the price it takes profit at from its fill, a close at or above it selling it at that close, or half of it on a take-profit on half; null as `stop` is |
| `take_profit_from` | TEXT | where that price came from: `turned down` and the session of the swing high, `risk` and the multiple, `half` and the multiple for a take-profit on half, or `own`; null as `stop` is |
| `half_sold_on` | TEXT | from migration 148, the night its first half sold at its take-profit, its stop then standing at its fill and its result the mean of the two halves; null for a holding selling no half or none yet |
| `exit_added_on` | TEXT | from migration 148, the night a live holding bought before the rules restart was given its stop and take-profit from its own fill, its card saying so; null for one bought with them |
| `sold_on` | TEXT | from migration 227, the session a holding closed because its version was replaced was sold at the open of; null for every other and for an order never bought |

Primary key: `rule`, `index_code`, `ticker`, `chosen_on`.

**Quality at a fair price's step writes all three in the night after the filings refresh, and is their own deleter** (see: Quality at a fair price holds the companies the scorecard rates strongest that are not dear against their own history, reshuffled on each month's first session). It reads the night's members, the store's bars to the night, the night's `fundamental_score` rows and the `value_place` reading of its `ledger_reading` rows, and a member's company value from its `member_reading` row of the night a holding was chosen. A night run again deletes its own night and answers and the holdings it chose, and reopens those it sold, before writing them again (see: A quality holding is sold at a reshuffle where it no longer qualifies and at its last close as a member, and is bought at the next open) (see: A quality holding's edge is its return less an equal-weighted hold of its index's members over the same sessions, after its round trip). Kept forever.

### improving_night
Grain: one row per rule, index and session the Fundamentals family's step read, from 22.13.

| Column | Type | Notes |
|---|---|---|
| `rule` | TEXT | the rule the night was read under, `provisional` until a freeze registers one |
| `index_code` | TEXT | `GSPC`, `MID` or `SML` |
| `session_date` | TEXT | the night's session |
| `members` | INTEGER | the index's members on the night |
| `scored` | INTEGER | the members holding a bar on the night whose scorecard read any check |
| `first_read` | INTEGER | the members whose newest filing the night read for the first time |
| `improved` | INTEGER | the members among them whose filing lifted the score above the one before |
| `bought` | INTEGER | the trades chosen at the night's close |
| `flagged` | INTEGER | the members flagged from their results release |
| `held` | INTEGER | the trades open after the night |
| `settings` | TEXT | JSON: the rule, the score a filing must lift a stock to and the one it is held at, each in nine, the sessions it is held at most, and the words the card states the rule in |
| `fault` | TEXT | the failure that stopped the index's part, null where none did |

Primary key: `rule`, `index_code`, `session_date`.

### improving_result
Grain: one row per rule, index, session and member holding a bar on the night, from 22.13.

| Column | Type | Notes |
|---|---|---|
| `rule` | TEXT | as `improving_night` |
| `index_code` | TEXT | |
| `session_date` | TEXT | |
| `ticker` | TEXT | |
| `passed_checks` | INTEGER | its scorecard's checks passed on the night, as `fundamental_score` stored them |
| `applied` | INTEGER | the checks that applied and were read |
| `filed` | TEXT | the day the newest filing the scorecard reads was first filed, null where it reads none |
| `first_read` | INTEGER | 1 where the night read that filing for the first time |
| `before_passed` | INTEGER | the checks the filing before it passed, through the core's one scorecard over the filings as first filed before it, null where the filing was not first read on the night |
| `before_applied` | INTEGER | the checks that applied to it |
| `before_checks` | TEXT | JSON: its nine checks as `fundamental_score` stores a scorecard's |
| `growth` | REAL | the ledger's reading of its sales over a year on the night, a statistic |
| `growth_change` | REAL | the ledger's reading of how much faster its sales grew than in the quarter before, a statistic |
| `released` | TEXT | the day in New York the SEC accepted its newest results release the night may read, null where none is read |
| `outlook` | TEXT | that release's outlook, `raised` or `kept`, where it was flagged, null otherwise |
| `flagged` | INTEGER | 1 where that release was accepted after its newest filing and reads results better with its outlook raised or kept; from the 22.13 correction of 2026-10-27 only where it also reports a quarter newer than the newest filing stored and was accepted within the last 63 sessions, and never where the scorecard read no check |
| `status` | TEXT | `bought`, `improved`, `flagged` or `held`, null where none applies |
| `reason` | TEXT | why a member whose filing raised its score was not bought, null otherwise |
| `carried` | REAL | its growth carried from its first answer by the night's close over the close of its answer before, both as the store holds them on the night, 1 on its first; a statistic |

Primary key: `rule`, `index_code`, `session_date`, `ticker`. A second index on `rule`, `index_code`, `ticker` and `session_date` serves a member's newest answer before a night.

### improving_trade
Grain: one row per rule, index, stock and night it was chosen, from 22.13.

| Column | Type | Notes |
|---|---|---|
| `rule` | TEXT | as `improving_night` |
| `index_code` | TEXT | |
| `ticker` | TEXT | |
| `chosen_on` | TEXT | the night its filing was read and it was chosen |
| `filed` | TEXT | the day that filing was first filed |
| `released` | TEXT | the day of the results release the filing confirmed, one accepted after its quarter ended and on or before the filing, null where none was |
| `passed_checks` | INTEGER | its score when chosen |
| `applied` | INTEGER | the checks that applied then |
| `before_passed` | INTEGER | the score its filing before held |
| `before_applied` | INTEGER | the checks that applied to it |
| `buy_close` | TEXT | decimal in code, its close that night at the store's scale |
| `bought_on` | TEXT | the first session after it the store holds, null until it is stored |
| `fill` | TEXT | decimal in code, its open on that session at the store's scale |
| `gap` | REAL | the open over the choice's close less one, through the core's one pricing function |
| `bench_gap` | REAL | the mean of the same over the members answered on the night it was chosen holding an open |
| `members` | INTEGER | the members that mean read |
| `growth` | REAL | its close over its choice's close, carried night by night |
| `through` | TEXT | the session its growth was carried to |
| `sessions` | INTEGER | the sessions it was held to that session, its buy's counted first, each a session the store holds a bar of the stock for |
| `ended_on` | TEXT | the session it was sold at, from 27.3h, for one closed because its version was replaced, its stock's last session before that closing's day, null while held |
| `sale` | TEXT | decimal in code, its close on that session, or the open of `sold_on` where that holds one |
| `end_reason` | TEXT | `open`, `score fell`, `time limit` or `left the index`, and from 21.16 `under its 200-day average` for a rule selling a trade bought before the night at a close under it, and from 23.10's second part `a close under its stop` and `took profit`, and from migration 227 `closed because its version was replaced`, which an order of a replaced setting never bought says too |
| `result` | REAL | its growth less one less its gap, that growth carried on to the open of `sold_on` where that holds one, null while held or where it was sold before its buy |
| `benchmark` | REAL | the members' mean carried growth from its choice to its sale less one less `bench_gap` |
| `cost` | REAL | its round trip in per cent of its buy at the published table, its company valued as the member readings read it on the night it was chosen |
| `edge` | REAL | its result less its benchmark in percentage points, less its round trip |
| `stop` | TEXT | decimal in code, from 23.10's second part the stop under its fill, the typical daily moves its book's exit states on the night it was chosen; null for a trade bought before and until it is bought |
| `take_profit` | TEXT | decimal in code, the price it takes profit at from its fill, a close at or above it selling it at that close, or half of it on a take-profit on half; null as `stop` is |
| `take_profit_from` | TEXT | where that price came from: `turned down` and the session of the swing high, `risk` and the multiple, `half` and the multiple for a take-profit on half, or `own`; null as `stop` is |
| `half_sold_on` | TEXT | from migration 148, the night its first half sold at its take-profit, its stop then standing at its fill and its result the mean of the two halves; null for a trade selling no half or none yet |
| `exit_added_on` | TEXT | from migration 148, the night a live trade bought before the rules restart was given its stop and take-profit from its own fill, its card saying so; null for one bought with them |
| `sold_on` | TEXT | from migration 227, the session a trade closed because its version was replaced was sold at the open of; null for every other and for an order never bought |

Primary key: `rule`, `index_code`, `ticker`, `chosen_on`.

**The Fundamentals family's step writes all three in the night after Quality at a fair price's, and is their own deleter** (see: The Fundamentals family buys a company whose newly read filing lifts its scorecard to eight in nine, and flags one whose release reads better). It reads the night's members, the store's bars to the night, the night's `fundamental_score` rows, the `revenue_growth` and `growth_change` readings of its `ledger_reading` rows, each member's filer's `filed_fact` rows by its newest `company` row, its newest results release through the one reader of the release readings, and a member's company value from its `member_reading` row of the night a trade was chosen. A night run again deletes its own night and answers and the trades it chose, and reopens those it sold, before writing them again (see: A Fundamentals trade is held while its score stays at seven in nine, and judged against an equal-weighted hold of its index's members after its round trip). Kept forever.

### switch_reading
Grain: one row per session the night read.

| Column | Type | Notes |
|---|---|---|
| `session_date` | TEXT | the night's session |
| `ijh_half_year` | REAL | IJH's adjusted close over SPY's on the session, over the same 126 sessions before, null where a close is missing |
| `ijh_year` | REAL | the same over 252 sessions |
| `ijr_half_year` | REAL | IJR's, over 126 sessions |
| `ijr_year` | REAL | IJR's, over 252 sessions |
| `hyg_average` | REAL | HYG's adjusted close over its mean over the 50 sessions to it |
| `hyg_change` | REAL | HYG's adjusted close over its close 63 sessions before |

Primary key: `session_date`.

**The member reader writes it with the members' readings and is its own deleter.** A switch reads open where its reading is above one, as the sweeps read it. The closes are aligned on the funds' own sessions in `market_bar` and not the members' bars, so a year's window is read once the funds hold 253 sessions (see: The night's switches are aligned on the funds' own sessions, so a year's window is read from closes the members' year of bars never reaches). Kept forever.

### estimate_reading
Grain: one row per ticker per night the night asked for its estimates.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | a member a standing rule reading analysts' estimates passed on everything else |
| `session_date` | TEXT | the night's session |
| `year_end` | TEXT | the end of the current fiscal year the answer files the estimate for, null where it files none |
| `current_estimate` | TEXT | decimal in code, the consensus estimate of the year's earnings a share as the answer files it, null where it files none |
| `days_ago_estimate` | TEXT | decimal in code, the same estimate 30 days before, null where the answer files none |
| `not_read` | TEXT | why the answer reads no estimate, null where it reads both |
| `run_id` | TEXT | the run id of the night that asked |

Primary key: `ticker`, `session_date`.

Kept forever, never updated and never deleted, the only history of the estimates the revisions variant read, since the provider keeps none (see: The night asks for the estimates of each member a rule reading them passes on everything else, once a member a night). The estimates fetcher writes a row for each member it asks the provider for, in the swing filter's step before any verdict is written, and a night run again reads its row back and asks nothing; a member the provider does not serve stores nothing, so a run of the rest of the night asks for it again. The swing filter hands each reading to the verdicts of the rules reading it, which read it as raised where the current estimate stands above the one 30 days before (see: A member's estimates are raised where its current fiscal year's consensus earnings estimate stands above its level 30 days before).

### estimate_trend
Grain: one row per ticker per quarters fetch per forward period.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `fetched_at` | TEXT | UTC instant of the quarters fetch, the one its `reported_quarter` rows carry |
| `period` | TEXT | `0q`, `+1q`, `0y` or `+1y`: the current and the next quarter and fiscal year, as the answer names them |
| `period_end` | TEXT | the end of that period, the newest the answer files under its word; a quarter ending its company's fiscal year is filed under the year alone, the answer keeping one entry an end |
| `eps_average`, `eps_low`, `eps_high`, `eps_year_ago` | TEXT | decimal in code, the consensus earnings a share, its range and the year-earlier figure, each null where the answer files none |
| `eps_analysts` | INTEGER | how many analysts make the earnings estimate, null where none is filed |
| `revenue_average`, `revenue_low`, `revenue_high`, `revenue_year_ago` | TEXT | decimal in code, the consensus revenue, its range and the year-earlier figure, each null where none is filed |
| `revenue_analysts` | INTEGER | how many analysts make the revenue estimate, null where none is filed |
| `eps_now`, `eps_seven_days_ago`, `eps_thirty_days_ago`, `eps_sixty_days_ago`, `eps_ninety_days_ago` | TEXT | decimal in code, the consensus as the answer states it now and 7, 30, 60 and 90 days before, each null where none is filed |
| `up_last_seven_days`, `up_last_thirty_days`, `down_last_seven_days`, `down_last_thirty_days` | INTEGER | how many analysts raised and cut the estimate over the last 7 and 30 days, each null where none is filed |

Primary key: `ticker`, `fetched_at`, `period`.

**The analysts' earnings trend each quarters fetch carries, kept by the quarter fetcher in the write that stores its quarters** (see: The quarters fetch keeps the gross profit and cash flow lines, the estimate trend and the analysts' mean and target its answer carries). A period the answer files no entry for is not stored, and nothing updates or deletes a row. The name page reads the newest fetch on or before its night for the analysts' region and the growth tile, and the newest fetch made before a quarter's report for that quarter's revenue estimate; from the 18.2 correction of 2026-10-21 that is the newest fetch made before the instant the calendar's timing on the report date places the release in New York, the quarter's own revenue estimate, filed under the current quarter's word or the next's, or, for a quarter ending its fiscal year, the year's, and the stock's first fetch on or before the page's night gives the day its estimates are kept from (see: The latest quarter is read line by line against the estimates kept before its release and the quarter a year earlier, a financial company's revenue against none and a fiscal fourth quarter's against its year's estimate less three quarters); no rule, list or gate reads the table, and no figure in it reaches a facts file (see: The name page draws the analysts' figures each labelled as theirs and dated by its fetch, and no written sentence states one).

### estimate_trend_night
Grain: one row per member per night the night asked its trend.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the night's session, the day the trend was asked for |
| `period_end` | TEXT | the end of the member's current fiscal year, the newest the answer files under `0y` |
| `eps_now`, `eps_seven_days_ago`, `eps_thirty_days_ago`, `eps_sixty_days_ago`, `eps_ninety_days_ago` | TEXT | decimal in code, the year's consensus earnings a share as the answer states it now and 7, 30, 60 and 90 days before, each null where none is filed |
| `up_last_seven_days`, `up_last_thirty_days`, `down_last_seven_days`, `down_last_thirty_days` | INTEGER | how many analysts raised and cut the estimate over the last 7 and 30 days, each null where none is filed |
| `run_id` | TEXT | the night's run that asked |

Primary key: `ticker`, `session_date`.

**The night's own ask of every member's estimate trend, kept a member and night a row by the trends fetcher alone** (see: The night asks every member's estimate trend once a night in requests of a page of symbols). The swing filter's step asks the provider's trends for every member of the three indices holding no row for the night, a page of symbols a request, and inserts each member's current fiscal year; a row held is kept as first read and nothing updates or deletes one. A member whose answer files no current year stores nothing, and a night run again for an earlier session asks for none. The setup ledger reads the newest row on or before a setup's session, the night's above a quarters fetch's on the same session, for its estimate revision; a session before a member's first row and first fetch reads none, since the provider keeps no history of what it stated on a day, and no rule, list or gate reads the table (see: A new reading joins the ledger with its history where its source keeps one, and from the night it is first stored where it keeps none). From the 18.2 correction of 2026-11-07 the name page reads the newest row on or before its night for this fiscal year's revisions where it is newer than the quarters fetch, dated by its session (see: An analyst figure is dated by the New York day it was fetched on, and its revisions by that day against the newest report).

### news_pulse
Grain: one row per ticker per date.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | |
| `article_count` | INTEGER | |

Primary key: `ticker`, `session_date`.

One year retained, which is enough to hold a ninety-day baseline. This table exists so the staleness judge can work without spending anything.

**A night run twice writes the same count rather than a second row or a changed one.** Update is none and the primary key is `ticker` and `session_date`, so a second run of the same night conflicts on every row it already wrote. The insert ignores the conflict rather than replacing the row, which keeps the table insert-only as the ownership row declares and keeps the night idempotent in what it records about the market. Replacing would be an update by another name and would need declaring as one; failing would make a night that ran twice an error rather than a repeat.

The counter drops rows older than the window on the night they fall out of it, and is declared above as this table's deleter. It was declared retained with no deleter at all until 1.4, which is the same defect as `bar`'s in a second table: a retention window nobody owns is a table that grows forever while this file says it does not.

### news_article
Grain: one row per ticker per article, the article being one the night's one news query brought back naming the member.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `article_id` | TEXT | the first sixteen hex characters of a hash of the link |
| `link` | TEXT | |
| `title` | TEXT | |
| `source` | TEXT | the channel that delivered it, as the feed names it |
| `published_at` | TEXT | UTC instant, as the provider stamped it |
| `text` | TEXT | cut at the instruction's length |
| `length` | INTEGER | the text's length as delivered, before the cut |
| `admissibility` | TEXT | the verdict the admissibility test gave the article as it was stored |
| `session_date` | TEXT | the session it was first stored on |

Primary key: `ticker`, `article_id`.

Retained forever from the night of 30 November 2026, the oldest the store held when migration 234 came, and the trigger `news_article_is_kept` refuses the delete of any row. Insert only, with a conflict ignored, so a night run twice and a second night that brings the same article back leave the row as it was. Every reader reads the rows whose `session_date` is within 31 days of the newest one's, a day past the thirty the labeller reads, through one piece of text in `StoriesRead`, and the index `news_article_by_night` over `session_date`, `ticker` and `article_id` finds them without reading the older ones (see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them).

### news_label
Grain: one row per ticker per article per profile per instruction version.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `article_id` | TEXT | |
| `profile` | TEXT | the profile that labelled it: the news job's paid profile under instruction version 1, the local profile under the labeller's pin from version 2 |
| `instruction_version` | INTEGER | the instruction's version it was labelled under |
| `model` | TEXT | the model as the provider or the runtime answered, with the options it was asked with |
| `outcome` | TEXT | `labelled`, `unreadable`, or from version 3 `not its news` where the story is not the stock's own |
| `cause` | TEXT | why an answer was unreadable, one of the eight causes; from version 3, on a story not the stock's own, whose it is or what its words showed; null on a label |
| `kind` | TEXT | one of the nine kinds, by its readable name under version 1 and by its one-word key from version 2, null on every row but a label |
| `direction` | TEXT | `positive`, `negative` or `neutral`, null on every row but a label |
| `reason` | TEXT | through version 2 one sentence holding no digit; from version 3 what the story says of the company, in at most fifteen words, null where those hold a figure; null on every row but a label |
| `labelled_at` | TEXT | UTC instant |
| `run_id` | TEXT | the labeller's run that wrote it |

Primary key: `ticker`, `article_id`, `profile`, `instruction_version`.

From version 3 a row says whose news its story is before it says what kind: the labels are asked under the question that asks both, a story with no row of that version is drawn as not checked yet with no label and counts for nothing, and one that is not the stock's own stays here with why and is drawn nowhere (see: Every news line is about the right company and says what its story says, whether or not it stops a buy). Insert only, with a conflict ignored, so a label is never overwritten and after a switch the new profile writes rows of its own, the paid profile's labels standing beside the local ones; an unreadable answer keeps its row so the article is not asked again under that profile and version, and a story the runtime did not answer is given no row, so the next run asks it again. Retained forever, with its article: the trigger `news_label_is_kept`, from migration 234, refuses the delete of any row whose `outcome` is not `unreadable`, and the labeller, declared above as this table's deleter, removes an unreadable one alone, by hand, so its story is asked again (see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them) (see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own).

### label_pin
Grain: one row per version the news labeller labels under on the local model, from the 18.4 correction of 2026-10-28, written by hand.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the version, in the order written |
| `model` | TEXT | the model's identifier as LM Studio lists it |
| `model_file` | TEXT | the model's file by its path under LM Studio's models folder, forward-slashed, never a path a machine roots |
| `sha256` | TEXT | the file's SHA-256 over every byte, hashed whole when the version was written |
| `size` | INTEGER | the file's size in bytes |
| `modified` | TEXT | the file's last-modified instant, UTC, to its tick |
| `runtime_name` | TEXT | the runtime's name as the probe's answer stated it, kept as a record and compared with nothing |
| `runtime_version` | TEXT | the runtime's version as that answer stated it, kept as a record and compared with nothing |
| `instruction_version` | INTEGER | the news instruction's version |
| `temperature` | REAL | nought |
| `seed` | INTEGER | the seed every label under the version is asked with |
| `answer_tokens` | INTEGER | the answer's budget |
| `context` | INTEGER | the window the model is loaded at, from its profile |
| `written_at` | TEXT | UTC instant |
| `run_id` | TEXT | the run that wrote it |

Primary key: `id`.

Insert by the labeller's pin by hand, `label-news --pin`, and never by a run that labels; the newest row is the pin every run compares before it asks, and a run whose model, file, instruction's version or window differs from it labels nothing and names the part, the file read by its size and modified instant and by its hash where either differs (see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own). From 28.7a no version is written for a question and a model file no row of `news_test_run` stands under (see: A change of the news question or its model goes live only after the marked stories are read again).

### news_press
Grain: one row per press of the Wrong story button on a stock's story, and one per press that takes it back, from migration 235.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the press, in the order made |
| `ticker` | TEXT | the stock whose page or line it was pressed on |
| `company` | TEXT | its company's name as held then |
| `story_key` | TEXT | the story: the first sixteen hex characters of a hash of its link, or of its title and instant where it has no link, which is `news_label`'s own number for it |
| `wrong` | INTEGER | 1 where it was marked as the wrong story, 0 where that was taken back |
| `title` | TEXT | its title |
| `link` | TEXT | its address, null where it has none |
| `source` | TEXT | the site that published it |
| `published_at` | TEXT | UTC instant it came out |
| `text` | TEXT | its text as the store held it |
| `kind` | TEXT | the kind its label gave it then, null where it had none |
| `direction` | TEXT | the direction its label gave it then, null with the kind |
| `pressed_at` | TEXT | UTC instant |

Primary key: `id`.

**What the operator said of a story, inserted by the read surface alone on their press and never updated or deleted, the table's triggers refusing both** (see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question). The newest row of a stock and a story is what stands. A marked story counts for nothing on that stock's page, which says it was marked, is left out of the AI stock picker's sheet from the next night, and keeps no order from buying from the next check that reads the news. Another stock the same story is about keeps it. Read by the read surface, the order news reader, the picker's fact writer and the test of the news question, and by no rule.

### news_test_story
Grain: one row per story marked by hand before any answer about it was seen, from migration 236.

| Column | Type | Notes |
|---|---|---|
| `story` | INTEGER | the story, in the order loaded |
| `ticker` | TEXT | the stock it was shown on |
| `company` | TEXT | its company's name |
| `story_key` | TEXT | the story, numbered as `news_press` numbers one |
| `title` | TEXT | its title |
| `link` | TEXT | its address, null where it has none |
| `source` | TEXT | the site that published it |
| `published_at` | TEXT | UTC instant it came out |
| `text` | TEXT | its text |
| `drawn` | TEXT | how it was drawn: `random` from every stored story of the three indexes, `analyst` at random from the analysts' stories, or `held` where it had held a buy |
| `its` | TEXT | whether it is the company's news by the mark: `yes`, `no`, or `either` where both readings are right |
| `kinds` | TEXT | every kind that would be right, by its key, parted by spaces |
| `directions` | TEXT | every direction that would be right, parted by spaces |
| `bad_news` | INTEGER | 1 where it is real bad news for the company |
| `bad_words` | TEXT | the sentence a hold rested on, null where it held none |
| `before_kind` | TEXT | the kind the label before the question gave it, null where it had none |
| `before_direction` | TEXT | the direction that label gave it, null with the kind |
| `loaded_at` | TEXT | UTC instant it was loaded |
| `run_id` | TEXT | the run that loaded it |

Primary key: `story`. Unique: `drawn`, `ticker`, `story_key`.

**The stories the news question is tested on, inserted by the test alone from a file and never updated or deleted, the table's triggers refusing both** (see: A change of the news question or its model goes live only after the marked stories are read again). They are kept whole as they were marked, apart from `news_article`. Read by the test alone.

### news_test_run
Grain: one row per whole reading of the marked stories, from migration 236.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the reading, in the order made |
| `run_id` | TEXT | the run |
| `question_version` | INTEGER | the question's version |
| `question_sha256` | TEXT | the SHA-256 of everything that decides what the model is sent |
| `model` | TEXT | the model as the runtime answered |
| `model_sha256` | TEXT | its file's SHA-256, hashed whole |
| `drawn_at_random` | INTEGER | how many stories drawn at random it read |
| `marked_wrong` | INTEGER | how many the operator had marked as the wrong story |
| `shown_before` | INTEGER | of those drawn at random, how many a page showed before |
| `shown_now` | INTEGER | how many it would show now |
| `company_before` | INTEGER | lines about the wrong company before |
| `company_now` | INTEGER | lines about the wrong company now |
| `label_before` | INTEGER | lines about the right company saying what the story does not, before |
| `label_now` | INTEGER | the same now |
| `left_out` | INTEGER | the company's own stories left out now |
| `bad_news` | INTEGER | how many of every story read are real bad news |
| `bad_missed_before` | INTEGER | how many of those were missed before |
| `bad_missed_now` | INTEGER | how many are missed now |
| `newly_missed` | INTEGER | how many are missed now that were caught before |
| `not_answered` | INTEGER | answers code could not read |
| `wrong` | TEXT | JSON: each story still read wrongly, its stock, its title, what is wrong and what it was read as |
| `seconds` | REAL | the seconds the reading took, a statistic |
| `read_at` | TEXT | UTC instant it ended |

Primary key: `id`.

**What the news question came to over the marked stories, inserted by the test alone and never updated or deleted, the table's triggers refusing both** (see: A change of the news question or its model goes live only after the marked stories are read again). A reading cut short stores nothing. The labeller writes no version for a question and a model file no row here stands under, and a morning before such a row asks whose news no story is. Read by the labeller, the order news reader and the Run page, which draws the newest.

### news_study_trade
Grain: one row per finished trade the news is studied on, from migration 241.

| Column | Type | Notes |
|---|---|---|
| `number` | INTEGER | the trade, in the order of the days they were bought on |
| `index_code` | TEXT | the index whose strategy bought it, `GSPC`, `MID` or `SML` |
| `family` | TEXT | that strategy |
| `ticker` | TEXT | the stock |
| `company` | TEXT | its company's name on the day |
| `industry` | TEXT | its industry as it stood, null where none is known |
| `industry_read_by` | TEXT | the largest other company of its industry, whose stories its industry's news is read from, null where there is none |
| `listed` | TEXT | the night that listed it |
| `bought` | TEXT | the day it was bought |
| `buy` | TEXT | decimal in code, what was paid a share |
| `ended` | TEXT | the day it ended |
| `sale` | TEXT | decimal in code, what the whole trade sold at a share, its costs off and each part sold counted by its share |
| `half` | TEXT | `earlier` or `later`, the half of the sample it stands in by its day |
| `shown_first` | INTEGER | 1 where it is one of those read and shown before any other |
| `knowledge_ends` | TEXT | the day the local model's own knowledge ended when it was drawn, which every trade was bought after |
| `drawn_at` | TEXT | UTC instant it was drawn |
| `run_id` | TEXT | the run that drew it |

Primary key: `number`. Unique: `index_code`, `family`, `ticker`, `listed`.

**The trades of the past walks the news is studied on, drawn once by the study alone and never updated or deleted, the table's triggers refusing both** (see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls). They are the walks' trades and no account's. Read by the study alone.

### news_study_stock
Grain: one row per stock and month of the winners' sample, from migration 241.

| Column | Type | Notes |
|---|---|---|
| `number` | INTEGER | the stock, each winner before the one drawn beside it |
| `index_code` | TEXT | the index that held it as the month began, `GSPC`, `MID` or `SML` |
| `month` | TEXT | the first day of the month of the rise |
| `ticker` | TEXT | the stock |
| `company` | TEXT | its company's name then |
| `industry` | TEXT | its industry as filed, null where none is known |
| `winner` | INTEGER | 1 where it was one of the ten that rose most, 0 where it is the other stock of a winner's month |
| `rose` | REAL | how far it rose or fell, from its last close before the month to its last close of it |
| `from_close` | TEXT | decimal in code, that last close before the month |
| `to_session` | TEXT | the month's last session, whose close nothing read for it reaches |
| `members` | INTEGER | how many stocks the index held as the month began |
| `sessions` | TEXT | JSON, a row a session from the month's first to 21 past its last: the day, the open and the close as decimal text, and what the index's stocks made on average that day from their opens to their closes and from the closes before |
| `drawn_at` | TEXT | UTC instant it was drawn |
| `run_id` | TEXT | the run that drew it |

Primary key: `number`. Unique: `ticker`.

**The big winners the news is studied on and the stocks beside them, drawn once by the study alone after every one of our own trades is read, and never updated or deleted, the table's triggers refusing both** (see: The big winners' news is read beside one other stock of the same month, and the model is never told which is which). Each keeps its own prices, so what buying after a story came to is worked from the row alone. Read by the study alone.

### news_study_call
Grain: one row per request to the news provider for the study, and one more where a request had to be asked again, from migration 241.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the request, in the order made |
| `study` | TEXT | `trades`, our own, or `winners`, the big ones |
| `ticker` | TEXT | the stock asked for |
| `from_date` | TEXT | the first day asked for |
| `to_date` | TEXT | the last |
| `calls` | INTEGER | what it costs in the provider's calls |
| `asked_at` | TEXT | UTC instant it was written down |
| `run_id` | TEXT | the run |

Primary key: `id`.

**What the study has spent, each request written down before it is asked, inserted by the study alone and never updated or deleted, the table's triggers refusing both** (see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls). Its sum over both studies is what no request goes past. Read by the study alone.

### news_study_story
Grain: one row per story handed to the local model for one stock of the winners' sample, and for each of the first 20 trades as they were read to be shown, from migration 241.

| Column | Type | Notes |
|---|---|---|
| `study` | TEXT | `trades` or `winners` |
| `number` | INTEGER | the trade, or the stock of the winners' sample |
| `place` | INTEGER | the story's place among those handed over, the company's own first |
| `of_industry` | INTEGER | 1 where it is its industry's, 0 where it is the company's own |
| `story_key` | TEXT | the story, numbered as `news_press` numbers one |
| `title` | TEXT | its title |
| `link` | TEXT | its address, null where it has none |
| `source` | TEXT | the site that published it |
| `published_at` | TEXT | UTC instant it came out, always before `before_at` |
| `before_at` | TEXT | UTC instant of the open of the day the trade was bought, or of the last close of a winner's month, which nothing read for it reaches |
| `text` | TEXT | as much of its text as the model was handed |
| `held` | INTEGER | 1 where the store held it already, 0 where the provider was asked |
| `read_at` | TEXT | UTC instant it was read |
| `run_id` | TEXT | the run |

Primary key: `study`, `number`, `place`.

**The news a trade was studied by, inserted by the study alone and never updated or deleted, the table's triggers refusing both** (see: The news study reads a trade's news up to the open of the day it was bought, and its industry's through the largest other company of it). The table refuses a story that came out at or after the trade's open, and one of a trade of the later half before the suggestions are written. Its rows of our own trades are of their first reading alone, and every trade is read into `news_study_trade_story`. Read by the study alone.

### news_study_answer
Grain: one row per question put to the local model of one stock of the winners' sample, and of each of the first 20 trades as they were read to be shown, from migration 241.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the answer, in the order stored |
| `study` | TEXT | `trades` or `winners` |
| `asked` | TEXT | `news`, the six questions of one trade, or the one story of a winner's sample that mattered most; `suggest`, what separates the winners from the losers of the earlier half; or `suggestions`, each suggestion's own question of one trade of the later half |
| `number` | INTEGER | the trade, null for the suggestions, which are asked of the earlier half at once |
| `outcome` | TEXT | `answered`, `no news` where the trade had none and nothing was asked, or `unreadable` |
| `stories` | INTEGER | how many of the company's own stories were handed over |
| `industry` | INTEGER | how many of its industry's |
| `found` | INTEGER | how many stories were found in all, and for the suggestions how many trades were shown |
| `answer` | TEXT | JSON: the answer as code read it, null where there is none |
| `cause` | TEXT | why it could not be read, null where it was |
| `prompt_sha256` | TEXT | the SHA-256 of everything the model was sent |
| `model` | TEXT | the model asked |
| `model_sha256` | TEXT | its file's SHA-256, hashed whole |
| `seconds` | REAL | the seconds the answer took, a statistic |
| `read_at` | TEXT | UTC instant it was stored |
| `run_id` | TEXT | the run |

Primary key: `id`. Unique: `study`, `asked`, `number`.

**What the model said, inserted by the study alone and never updated or deleted, the table's triggers refusing both** (see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls). The table refuses an answer about a trade of the later half before the suggestions stand, so what was suggested and when cannot follow what the later half showed. Its rows of our own trades are of their first reading alone, and every trade is answered in `news_study_trade_answer`. Read by the study alone.

### news_study_ticker
Grain: one row per earlier ticker of a stock of the study, or one saying a stock has none, from migration 242.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock, by the ticker it trades under now |
| `earlier` | TEXT | the ticker it traded under before, null where it was looked up and has none |
| `since` | TEXT | the first day it traded under that one, null where that was not read |
| `until` | TEXT | the last, null where it has none |
| `name` | TEXT | its company's name then, null where that did not change |
| `read_from` | TEXT | where it was read |
| `looked_at` | TEXT | UTC instant it was stored |
| `run_id` | TEXT | the run |

Unique: `ticker`, `earlier`.

**The tickers a stock's older news is asked for under, looked up by hand, inserted by the study alone and never updated or deleted, the table's triggers refusing both** (see: A company that changed its ticker is read under its earlier one as well in the news study). Read by the study alone.

### news_study_market
Grain: one row per story of the whole market's news in a month of the study, from migration 242.

| Column | Type | Notes |
|---|---|---|
| `month` | TEXT | the first day of the month it was asked for |
| `story_key` | TEXT | the story, numbered as `news_press` numbers one |
| `title` | TEXT | its title, which names one of the market's subjects |
| `link` | TEXT | its address, null where it has none |
| `source` | TEXT | the site that published it |
| `published_at` | TEXT | UTC instant it came out |
| `text` | TEXT | as much of its text as a trade is handed |
| `read_at` | TEXT | UTC instant it was read |
| `run_id` | TEXT | the run |

Primary key: `month`, `story_key`.

**The market's news the trades of the study share, each month asked for once, inserted by the study alone and never updated or deleted, the table's triggers refusing both** (see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it). Read by the study alone.

### news_study_trade_story
Grain: one row per story handed to the local model for one of our own trades, from migration 242.

| Column | Type | Notes |
|---|---|---|
| `number` | INTEGER | the trade |
| `place` | INTEGER | the story's place among those handed over: the company's own first, then its industry's, then the market's |
| `of_whom` | TEXT | `company`, `industry` or `market` |
| `story_key` | TEXT | the story, numbered as `news_press` numbers one |
| `title` | TEXT | its title |
| `link` | TEXT | its address, null where it has none |
| `source` | TEXT | the site that published it |
| `published_at` | TEXT | UTC instant it came out, always before `before_at` |
| `before_at` | TEXT | UTC instant of the open of the day the trade was bought, which nothing read for it reaches |
| `text` | TEXT | as much of its text as the model was handed |
| `held` | INTEGER | 1 where the store held it already, 0 where the provider was asked |
| `read_at` | TEXT | UTC instant it was read |
| `run_id` | TEXT | the run |

Primary key: `number`, `place`.

**The news a trade was studied by, inserted by the study alone and never updated or deleted, the table's triggers refusing both** (see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it). The table refuses a story that came out at or after the trade's open, and one of a trade of the later half before the suggestions are written. Read by the study alone.

### news_study_trade_figure
Grain: one row per trade read, from migration 242.

| Column | Type | Notes |
|---|---|---|
| `number` | INTEGER | the trade |
| `fund` | TEXT | its index's fund |
| `fund_made` | REAL | what the fund made from its last close before the buy to its close of the day the trade ended, or the close before where the strategy sells at the open, null where the store lacks one of them |
| `story` | INTEGER | the place of the main story the model named, null where it named none |
| `story_days` | INTEGER | how many days old that story was at the buy, by the New York date |
| `since_story` | REAL | how far the stock had moved from its last close at or before the story to its last close before the buy, null where no session has closed between |
| `stock_before` | REAL | how far the stock had moved over the thirty days before the buy |
| `fund_before` | REAL | how far its fund had |
| `worked_at` | TEXT | UTC instant it was stored |
| `run_id` | TEXT | the run |

Primary key: `number`.

**What code adds to a trade, inserted by the study alone and never updated or deleted, the table's triggers refusing both** (see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it). Each figure is worked from stored closes, none of them later than the close before the buy but what the fund made, which the model is shown of the earlier half alone. The table refuses one of the later half before the suggestions are written. Read by the study alone.

### news_study_trade_answer
Grain: one row per question put to the local model of our own trades, from migration 242.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | the answer, in the order stored |
| `asked` | TEXT | `news`, the seven questions of one trade; `suggest`, what separates the winners from the losers of the earlier half; or `suggestions`, each suggestion's own question of one trade of the later half |
| `number` | INTEGER | the trade, null for the suggestions, which are asked of the earlier half at once |
| `outcome` | TEXT | `answered`, `no news` where there was none of any kind and nothing was asked, or `unreadable` |
| `stories` | INTEGER | how many of the company's own stories were handed over |
| `industry` | INTEGER | how many of its industry's |
| `market` | INTEGER | how many of the market's |
| `found` | INTEGER | how many stories were found of the company and its industry in all, and for the suggestions how many trades were shown |
| `answer` | TEXT | JSON: the answer as code read it, a suggestion resting on a figure answered by code, null where there is none |
| `cause` | TEXT | why it could not be read, null where it was |
| `prompt_sha256` | TEXT | the SHA-256 of everything the model was sent |
| `model` | TEXT | the model asked |
| `model_sha256` | TEXT | its file's SHA-256, hashed whole |
| `seconds` | REAL | the seconds the answer took, a statistic |
| `read_at` | TEXT | UTC instant it was stored |
| `run_id` | TEXT | the run |

Primary key: `id`. Unique: `asked`, `number`.

**What the model said of our own trades, inserted by the study alone and never updated or deleted, the table's triggers refusing both** (see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls). The table refuses an answer about a trade of the later half before the suggestions stand, so what was suggested and when cannot follow what the later half showed. No figure is asked of the model: what each suggestion came to is counted by code from these rows, the trades' own and their figures. Read by the study alone.

### research_section
Grain: one row per ticker, section and version.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `section` | TEXT | which of the report's sections this is, named as figure 12.2's lane table names it |
| `version` | INTEGER | increments; earlier versions are kept |
| `as_of` | TEXT | date this section was written, and for a key under each figure, which no pass writes any more, the night of the facts file it was written from (see: The key under each figure is retired with the overnight queue that wrote it, and its stored rows are drawn nowhere) |
| `model` | TEXT | which model wrote it |
| `status` | TEXT | `pending`, `accepted`, `rejected`, `fallback` |
| `prose` | TEXT | empty where the section had no admissible source to be written from |
| `source_ids` | TEXT | JSON list of `source_document` ids, in the order the prose cites them; from 18.4 empty for the short version and the headline, which cite the claims `parts` holds and no document |
| `reject_reason` | TEXT | null unless rejected or fallback |
| `parts` | TEXT | JSON: from migration 50, the fields the risks section is answered as, `risks`, each with `risk`, `riskDocument`, `confirm` holding a listed `fact`, from the 12.6 correction of 2026-10-11 with the `words` a reader reads it by, or an `event` with its `kind`, `direction` and `level` where it names a fact, `why` and `whyDocument`, which its prose was composed from and the checker reads, and from 18.4 beside them `turnsUp` and `makesWorse`, each line with `what` and `document`, where the answer gave either (see: The risks close on what would turn the stock up and what would make it worse, each column opening on a line the plan computes); from 18.4 for the short version and the headline, `claims`, each with its `text` and the `region` of the page its mark links to, in the order the draft numbers them, which the draft was written from and the checker holds it to (see: The short version and the headline are written last from the accepted claims alone, and code writes each where none is accepted); null for every other section, for a risks answer that was not those fields, and on a row written before migration 50 (see: Each risk is returned as fields and confirmed by a listed fact or an event of one kind, and no two risks share either) |

Primary key: `ticker`, `section`, `version`.

**A record is written and dated per section, not as a whole.** Some sections are drafted overnight by the local model and others written days later by the paid model, so a single as-of date and a single model name for a whole record would be false.

**The four statuses are two outcomes and two waypoints.** A writer inserts a version as `pending`, and only the checker moves it. `accepted` is a section a reader is shown. `rejected` is a first attempt the checker refused, which the writer may try once more as the next version. `fallback` is a section left out: a second consecutive refusal on the same as-of date, or a first check of a section whose source list holds no admitted document, which is sent there directly because rewriting cannot create a source. A version whose previous one is `fallback` is a fresh first attempt, so the retry is bounded per pass rather than per section for all time. The store refuses any other status, because a status nobody declared is a section no surface knows how to draw. Settled at 6.4, where the checker that moves them is built.

**The checker writes two columns and no more.** Its update names `status` and `reject_reason`, so the prose, the model, the date and the source list a writer inserted are the ones a reader is shown, and a checker that rewrote any of them would be a second writer of the section. `claim-admissibility` asserts the statement's column set.

### theme_section
Grain: one row per theme, section and version.

| Column | Type | Notes |
|---|---|---|
| `theme` | TEXT | |
| `section` | TEXT | which of the report's sections this is, named as figure 12.2's lane table names it |
| `version` | INTEGER | increments; earlier versions are kept |
| `as_of` | TEXT | date this section was written |
| `model` | TEXT | which model wrote it |
| `status` | TEXT | `pending`, `accepted`, `rejected`, `fallback` |
| `prose` | TEXT | empty where the section had no admissible source to be written from |
| `source_ids` | TEXT | JSON list of `source_document` ids, in the order the prose cites them |
| `reject_reason` | TEXT | null unless rejected or fallback |
| `industries` | TEXT | JSON list of the industries that map to this theme |

Primary key: `theme`, `section`, `version`.

Its columns were described until 6.4 as `research_section`'s with `theme` in place of `ticker` and `industries` added, and 6.4 wrote them out because a table in the store has to be comparable against this file column by column, and a description by difference cannot be compared against anything. The statuses mean what they mean on `research_section` and the checker writes the same two columns.

### source_document
Grain: one row per fetched document.

| Column | Type | Notes |
|---|---|---|
| `id` | TEXT | the document's own url, hashed, so a second fetch of the same address conflicts with the row it already has rather than writing a second one |
| `url` | TEXT | the document's own address, never a provider request url |
| `title` | TEXT | |
| `published_on` | TEXT | date, null where the document carries none. A row with none is a refusal carrying that reason |
| `fetched_at` | TEXT | UTC instant |
| `body` | TEXT | the full text, not a snippet, null on a refusal |
| `admissibility` | TEXT | `accepted`, or the denied category that refused it |

Primary key: `id`.

A document that fails admissibility is not stored with a body. The row is kept with its refusal reason so a later reader can see what was rejected and why, which is the only way a refusal is visible at all.

**Two columns admit null and neither is an absence of data.** `published_on` is null where the document carried no publish date, which is one of the things admissibility refuses a document for, so the row that records that refusal is a row with no date in it. `body` is null on every refusal, which is what keeping the refusal without storing the document means. Both were declared not null in this file's own notes until 6.3, and the two notes contradicted the paragraph above them: a document with no date was said not to be stored at all, while the refusal it fails is one the file requires be kept as a row. An admitted row carries both, which is a property of the test rather than of the column, and `claim-admissibility` asserts it as one in both directions.

**The url stored is the document's, and no request url reaches this table.** A provider request carries its key in the query string, so the hard rule that no request url reaches a log line or a store row holds here as it does everywhere: what is stored is the address the document is published at, which a reader can open. The intake refuses a url carrying a credential marker rather than storing it, because such a url could only have come from a fetcher handing over its own request, and that is a defect in the fetcher rather than a property of the document.

**The test is applied by whichever runner fetched the document, and never by the checker.** Ruled at 6.0. The catalogue said the claim checker refuses to store a document that fails the test while the matrix gave the checker a read of this table and no write, so the component that decided could not store the verdict and the component that stored was not the one deciding. The test runs on a document as it is fetched, which is where the runners are, so each runner applies it and writes the verdict into `admissibility`, and the checker reads that column to decide whether a claim resting on the document may be written. The ownership row above already said this and the architecture did not: Insert here is the two runners and nobody else, which is what forced the question.

### candidate_register
Grain: one row per registration event. Append only.

| Column | Type | Notes |
|---|---|---|
| `id` | INTEGER | |
| `candidate` | TEXT | the candidate condition's name |
| `rule` | TEXT | its stated rule |
| `test` | TEXT | the test it will be judged by |
| `evaluator` | TEXT | the name of an evaluator the Core code carries, refused at the write where it carries none |
| `parameters` | TEXT | JSON, the values that evaluator is run with |
| `evaluator_version` | TEXT | that evaluator's version as the code carried it when the row was written, which is the pin of every source its evaluation runs through |
| `event` | TEXT | `registered` or `retired`, constrained in the table |
| `retires` | TEXT | for a retirement, the candidate it retires |
| `registered_at` | TEXT | UTC instant, held to the second, and a row in the same second as a night's start or a window's opening is read as after it |
| `evidence` | TEXT | for a retirement, the figures that produced it; from 27.2b opening `stopped: ` on every row of a strategy the operator stopped, which is what the night, the runs and the pages tell a stopped strategy by |

Primary key: `id`.

No update, no delete and no replace, each refused by the table. A correction is a new row.

**The three evaluator columns are what make the row a registration rather than a description.** A candidate naming its rule in prose alone is a row a later session has to re-implement from words, and what it implements is then whatever it read the words to mean, which is the thing pre-registration exists to stop. `evaluator` names code that exists, `parameters` carries the values it is run with, and `evaluator_version` is the pin of that evaluator's source and every source its evaluation runs through but the catalogue listing every evaluator, with line endings normalised to LF and any leading byte order mark removed, so the same code pins the same on both platforms and on a runner that checked the tree out with either ending (see: A registration names an evaluator the code carries, and its version is the pin of every source its evaluation runs through but the catalogue). A changed evaluation is a new registration retiring the old one, never an edited row, and `register-append-only` fails a standing candidate whose evaluation's sources have moved away from the version its row names.

### rule_version
Grain: one row per rule per version. Append only but for the close.

| Column | Type | Notes |
|---|---|---|
| `rule` | TEXT | one of the five ladder rules the build carries, refused at the write where it carries none |
| `version` | TEXT | the version's name, `live` for the rule the night itself applies |
| `parameters` | TEXT | JSON, the values this version is replayed with, each one the replay applies as given |
| `parameters_hash` | TEXT | a hash of those parameters with the code version, which is what the night compares the live rule against |
| `code_version` | TEXT | the build's version of the rule's own code, hashed into `parameters_hash` |
| `opened_at` | TEXT | UTC instant the window opened |
| `closed_at` | TEXT | UTC instant it closed, null while open |
| `replaced_by` | TEXT | for a window closed by a replacement, the version the same write opened |
| `evidence` | TEXT | for a closed window, the figures or the reason that closed it, written by the close and required by it; last because SQLite appends |

Primary key: `rule`, `version`, `opened_at`.

**The instant is in the key, so a version closed and opened again is two windows and not one.** Scores belong to a window rather than to a version name, and a key without the instant would merge two measurements of the same name taken either side of a change, which is the thing frozen windows exist to prevent.

**A version row stands beside an open `live` row of its rule, and every open row counts against the bound.** The scorer writes every row when a person runs the worker's `version` verb and never during a night: a `live` row carries the build's own parameters and nothing else, a version row is refused where its rule has no open `live` row or where its `parameters` name anything other than what the rule is replayed from, and a `live` row is not closed while a version of its rule is open. At most two rows of the merge distance and four of each other rule are open at once, `live` rows included (see: A ladder rule's version is measured beside that rule's live window, and both count against a bound of eighteen). A version row is refused where a value is one the replay would not apply as given or where every value is its rule's live one (see: A version of a ladder rule is refused at values its replay would not apply as given, or at its rule's live values). A window is closed only with its evidence, and a version is changed by one write that closes the old window naming the version replacing it and opens that version, the rule's cap counted once the old one is closed (see: A rule version change closes the window with the evidence that produced it and opens its replacement in the same write).

### version_score
Grain: one row per name per night per rule per version.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `session_date` | TEXT | the listing night scored |
| `rule` | TEXT | |
| `version` | TEXT | |
| `opened_at` | TEXT | the window the score belongs to, which is what makes it a score of a rule as it stood |
| `plan` | TEXT | JSON, the plan this version produced for that name-night |
| `sample` | TEXT | `scored` or `in_sample`; a score for a session on or before the New York date its window opened on is `in_sample` and counts toward no record and no verdict |

Primary key: `ticker`, `session_date`, `rule`, `version`, `opened_at`.

**`sample` is the column that keeps a backfill from becoming evidence.** A version added later may be scored over the nights before it, because seeing what it would have done is the point of scoring counterfactually at all. What it may not do is count: a rule written after those nights were seen and then scored on them is measured in sample, and a record holding such a score is a record of having fitted the rule to what already happened. The scorer writes the flag from the date in New York the window's own `opened_at` falls on, read through the clock, against the session being scored, so the classification is arithmetic rather than a caller's claim about itself, and a window opened on a session's own evening, after that night was read, counts from the session after it (see: A version's score counts only for a session after the New York date its window opened on).

One year retained, counted back from the newest stored session as the bars are, whatever night the scorer is scoring, and dropped by the scorer on the night the rows fall out of the window, at the order of the index times the versions open.

### version_block
Grain: one row per rule, version, window and completed block.

| Column | Type | Notes |
|---|---|---|
| `rule` | TEXT | |
| `version` | TEXT | |
| `opened_at` | TEXT | the window the block belongs to, as `version_score` keys a score to one |
| `block` | INTEGER | the block's number, counted in blocks of 63 exchange sessions from `origin` |
| `origin` | TEXT | the session block 0 is counted from, being the first session this window's score counted for, written with the window's first block and never recomputed |
| `version_excess` | REAL | the version's excess over this block: its wins less the bars those setups were judged against |
| `version_setups` | INTEGER | how many setups that excess is over |
| `live_excess` | REAL | the live rule's excess over the same block |
| `live_setups` | INTEGER | how many setups that excess is over |
| `version_null_sum` | REAL | the sum of the bars the version's setups were judged against |
| `version_null_spread` | REAL | the sum of `p(1 - p)` over those bars, which is the scatter independent setups would give |
| `live_null_sum` | REAL | the same sum over the live rule's setups |
| `live_null_spread` | REAL | the same scatter over the live rule's setups |
| `frozen_at` | TEXT | UTC instant of the write that froze the block; last because SQLite appends |

Primary key: `rule`, `version`, `opened_at`, `block`.

**Nothing here is dropped and nothing here is edited.** `version_score` and `ladder` are kept one year, counted back from the newest stored session, and a version's record is read at 8 blocks and again at 16, which is 1,008 sessions and about four years. A record computed from those two tables when it is read could hold 3 whole blocks at most against a floor of 8, so this table holds the one number per block the record reads and the per-night detail goes on being dropped (see: A version's record is read from the blocks frozen as each completed). The two excesses and the two counts are what a difference, a setup count and an excess in points are read from, and the two pairs of sums are what a design effect and a smallest excess are read from, so every field a record exposes is derivable from these rows alone.

**A block is frozen 63 sessions after its last session, which is 125 behind the night it completes.** The one-year window is about 252 sessions, so the rows a block is computed from are still there on the night it is frozen, with 127 sessions of margin.

**`origin` is on every row of a window and carries one value.** It is a fact about the window rather than about the block, and it is stored because retention moves the earliest scored session forward: an origin read from the store each night would re-cut the blocks under a record already being read, and a look's boundary was found over the arrangement its blocks had. It is written with the window's first block, which completes 125 sessions in, and every later block of that window takes it from the row already held.

**Only a rule whose versions can only take a setup away carries rows here**, which is the trend rule. A version of any other rule produces plans whose outcomes nothing computed, so there is no live side to difference it against, and the table is keyed on the rule so a later one can join it.

### series_state
Grain: one row per ticker.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | |
| `state` | TEXT | `ok` or `suspect` |
| `reason` | TEXT | why, in words, when the state is not ok |
| `checked_at` | TEXT | UTC instant of the check that set this, which times a spent name's weekly retry from its session |
| `retries` | INTEGER | how many nights after the one that marked it the name has been asked for again and failed, 0 when the state is ok; last because SQLite appends |

Primary key: `ticker`.

**Contradiction C, resolved at 1.6 with a table rather than a column.** The failure table says that when the corporate action check itself fails the name is marked suspect, and nothing held that. It could not be a column on `bar`, whose grain is a session, and it is not what `membership` records: whether a name's stored series can be trusted is not a fact about whether the name is in the index. So it is a table of its own, at the grain the statement is actually about, which is the name.

One row per ticker rather than one per check, because the question asked of it is whether this name's series can be trusted now. When it happened is in the run log, which is the record of what each night did, and a second history here would be the same fact in two places.

No deleter. A name that becomes trustworthy again is set back to `ok` by the check that established it, which is an update on the row that already exists.

**`retries` is a count and not a history, added at the 6.0 ruling.** The check reads it to decide whether tonight asks for a suspect name again, which is a question about now, and each attempt's night is still the run log's. A night an action lands on the name sets it back to 0 however the refetch goes, because the action is a new reason to ask, and a name at the limit is asked for again on the first night whose session is 7 or more days after the session of its `checked_at`, with the count going on past the limit, until a refetch succeeds (see: A suspect name is asked for again on the five nights after it is marked and weekly after that, and its own page, its row on tonight's list and the run page say so until a refetch succeeds). The read API reads the row as stored from the 7.0 ruling, for the line the name page opens with and the one tonight's list draws beside the name. It is not null with a default of 0, where `bar.raw_close` is nullable, because here the default holds: nothing counted a row that exists when the column is added, and the rule counts from the night it lands.

### research_request
Grain: one row per request.

| Column | Type | Written by |
|---|---|---|
| `ticker` | TEXT | ReadApi on a press and RequestDrain on the night's own request, each on the insert |
| `asked_at` | TEXT | UTC instant of the press or of the night's request, and the order the drain works in; on the insert |
| `asked_from` | TEXT | `list` or `name`, the screen a press came from, written by ReadApi, or `night`, the night's own request, written by RequestDrain; on the insert |
| `lane` | TEXT | `local` or `paid`, carried from the press so a queue drained later writes under the lane it meant, and `paid` on the night's own request; on the insert |
| `state` | TEXT | `outstanding`, `writing`, `written`, `refused` or `withdrawn` |
| `settled_at` | TEXT | UTC instant the request settled or was withdrawn, written by RequestDrain when it moves the request to `written` or `refused` and by ReadApi when it moves it to `withdrawn`; null while it is `outstanding` or `writing`, because a claim writes `state` alone |
| `run_id` | TEXT | the pass's run, written by RequestDrain when it settles the request, null before; last but three because SQLite appends |
| `reason` | TEXT | why, in words, for `refused` and `withdrawn` and null otherwise; last but two because SQLite appends |
| `refresh` | INTEGER | 1 where the press asked for every section to be written again, which the drain hands the pass as the operator's own ask, and 0 otherwise, constrained in the table; 0 on every row written before the column and on the night's own request; written by ReadApi on the insert; last but one because SQLite appends |
| `section` | TEXT | the one section a press on the name page asked to have written again alone on the local model, which the drain takes at once and hands the pass; null on a request for a report, on every row written before the column and on the night's own request; constrained in the table to a request on the local lane asking for no rewrite; written by ReadApi on the insert; last because SQLite appends (see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it) |

Primary key: `ticker`, `asked_at`.

At most one row per ticker in state `outstanding`, which is what a second press is refused against. SQLite cannot state a partial uniqueness in a table constraint, so it is a unique index over `ticker` filtered to that state.

Declared column sets, stated per operation because that is the grain the rule is written at: ReadApi inserts `ticker`, `asked_at`, `asked_from`, `lane`, `state`, `refresh` and `section` for a press, RequestDrain inserts the first five for the night's own request, which asks for no rewrite and takes the column's 0, and ReadApi updates `state`, `settled_at` and `reason` when it withdraws one. RequestDrain updates `state` when it claims a request, and `state`, `settled_at`, `reason` and `run_id` when it finishes with one. Both write `state` and never in one operation: a claim moves it off `outstanding`, and a withdrawal names `outstanding` in its own statement and moves nothing once a claim has.

**A withdrawal races a claim, and the store settles it rather than the reader.** The queue screen is read before a press and the drain may claim the request between the two, so the withdrawal states the state it expects and moves nothing where the row has left it. The reader is told which state refused them, which is the answer to what was asked: a report already being written is not one that has not been generated.

**The run is written at the settle and not at the claim.** A pass names its own run from the instant it starts, which the claim cannot know before it runs, so the request carries the run of the pass that answered it rather than one invented beside it.

**There is no deleter.** A withdrawn request stays a row, because what is asked of this table is what was asked for and what came of it, and removing the row would answer the second question by erasing the first. Nothing falls out of a window either: the table grows by presses rather than by names or nights.

### run_log
Grain: one row per run per stage.

| Column | Type | Notes |
|---|---|---|
| `run_id` | TEXT | |
| `stage` | TEXT | |
| `started_at`, `ended_at` | TEXT | UTC instants |
| `outcome` | TEXT | |
| `rows_written` | INTEGER | measured from the store, not self-reported |
| `model_calls` | INTEGER | |
| `network_requests` | INTEGER | |
| `spend` | TEXT | decimal |
| `detail` | TEXT | JSON |

Primary key: `run_id`, `stage`.

`rows_written` is measured rather than self-reported, because a stage's own count of what it wrote is the stage's opinion and the halt condition keys on that number.

**A paid call is a row of its own, and the rows are the ledger.** The spend cap writes one row for every call it judges, under the pass's run, with the stage `research call:` followed by the section asked for, and from 6.8 the round where a pass asks for a section again inside the same run, as `research call: The two cases, round 2`, so one section's call in one round of one pass is one row. `ok` carries what the call cost in `spend`, one model call and one network request; `paused` is a call a cap refused before it was made, counting nothing and spending nothing; `unavailable` is a call the provider did not answer, counting the attempt and spending nothing; `refused` is a call the provider declined, which spends nothing, or answered with nothing a section could store, which the provider counted and billed and which carries that price in `spend`. `spend` is TEXT holding a decimal, written invariant and never rounded, and what the cap judges a call by is these rows summed by the UTC day and the UTC month each started in, so the ledger is measured off this table rather than kept by anything that spends, whichever job's model the call was made to (see: Every paid call is made through the spend cap, which holds each paid job's model).

**A trial's calls stand in the ledger under a round of their own, and its section rows spend nothing.** From the 12.6 correction giving each section a profile, a trial's call is written by the spend cap under the pass's run as `research call: The two cases, trial`, and its retry as `research call: The two cases, trial, round 2`, so the caps count it as they count every call and the run page leaves it out of a pass's count and a report's cost by the round's word. Beside them the trial writes one row a section with the stage `section trial:` followed by the section, its outcome `first time`, `on retry`, `left out` or `not answered`, no calls and a `spend` of `0`, since the calls are already in the ledger, and a `detail` holding the ticker, the section, the trial's profile and model, the pass's version it was asked beside with that version's model, status and prose, each round's draft, verdict and price, the outcome, the calls and the cost. The trial counts the reports it has run over by the distinct runs holding such rows for its profile from its first day, which is what stops it (see: A trial asks a second profile for named sections beside a report, and ships naming none).

**A review's rows are a trial's under words of their own.** From the 12.6 correction refining the research prompt, a review's calls are written as `research call: The two cases, review` and `research call: The two cases, review, round 2`, and its section rows with the stage `section review:` followed by the section, spending nothing, their `detail` shaped as a trial's with a `mode` of `review` beside it, the draft it was handed being the version under `compared`. A review counts its own reports by its own stage, apart from a trial's (see: A review asks a section's model to check its own draft against the section's rules, beside a stated number of reports).

**A command a person runs through the `version` or `register` verb writes under a run id of the verb's name and its instant to the ten-millionth of a second.** Every open, replacement, close and backfill, refused or not, is one row under `rule-versions`, a listing writes none, every registration and retirement, refused or not, is one row under `candidate-register`, and the run page draws the rows as run by hand rather than as stages of the night.

**A replay of a family rule is one row a rule under a run of its own.** The family replay a registration of a family rule runs before it writes is a run named `replay-` and its instant to the ten-millionth of a second, apart from the registration's own run, one row a rule with the stage `family-replay:` followed by the rule's name, the outcome `reproduced` where every trade it kept is the one the rule's record stored and `differs` where one is not, and a `detail` of JSON carrying the rule, the code version it was replayed under, the session it replayed from, the nights it read, the trades the record stored and the replay kept, and in words what it found, the first trade that differed among them. The run page reads where each rule's record counts from off the newest such row under the version the rule stands at (see: A family rule registered again keeps its record from its first registration where a replay of its stored nights reproduces every trade, and restarts at the change otherwise).

**The backfill's row names what it asked for and every member still holding no year, and its schedule reads those rows back.** Its `detail` is JSON carrying the session, the names it asked for, each refused year's missing session, and each member still holding no year with how many nights it has been asked for, the session it was last asked for on, and the session it is next asked for on, null where that is the next night. A night that asks for nothing and leaves no member without a year writes none. The count of nights a name was asked for is read off these rows rather than kept a second time, because the run log is the record of what each night did, and the name page reads the newest row naming a name for the line it opens with (see: A name the backfill stored nothing for is asked for again on the five nights after and weekly after that, and its page and the run page say so until one stores its year).

**The overnight queue wrote one row under the night's run, and no night writes one now.** From 6.10 to the 6.10 correction of 2026-10-10 the queue's row carried the stage `overnight queue`: `ok` where it ran through every name it queued, `limit` where it started no pass once its hours had passed and left names for the next night, and `unavailable` or `failed` where it could not run. The queue is retired with the key it wrote, and the rows it wrote stand: the run page reads one as that night ran, its time no part of the night's duration and a row at `limit` no stage that failed (see: The key under each figure is retired with the overnight queue that wrote it, and its stored rows are drawn nowhere).

**A night's try again is a run of its own, and the stop it follows says when it starts.** A try the night makes again after a stop before the close, and a run of the rest of a night by the press or `--resume`, writes under the id of the night's first try with `-try-` and its number, and writes only the stages it runs. Beside the stop, the try that stopped writes one row under its own run with the stage `try again` and the outcome `waiting`, with `started_at` and `ended_at` the instant it wrote it and `detail` naming the next try's number, the step it starts from and the instant it starts at; a try with no try left writes none. Written by `Nightly` alone, and read by `RunScreen.Night` alone, which reads a night's first try and every try carrying its id as one night (see: A night that stops before its close is tried again from the step that stopped, three more times fifteen minutes apart, each try under a deadline of its own).

**A line the operator asks for under a night is one row of its own.** From the 24.56 correction of 2026-12-05 the worker's `night-note` verb writes one row under `note-` and its instant to the ten-millionth of a second, with the stage `night-note`, its start at both ends, the outcome `ok`, `rows_written` 1, no call, no request and a `spend` of `0`, and `detail` JSON carrying the `session` the line stands under and the `note`, its words. Written by `NightNote` alone, refused for a session the run log holds no night of; read by the Run page alone, beneath that session's headline, and drawn among the night's rows as run by hand (see: A line the operator asks for under a night is one row on the run log, drawn beneath that night's headline on the Run page).

**The store's copy writes two rows of its own, one as it starts and one as it ends, and names its folder relative to the data root.** From the operator's ruling of 2026-10-02 the copy writes under `backup-` and its instant, from their word of 2026-11-20 as a run of its own that `tools/backup` starts and the night does not. As it starts, before it waits for anything, it writes a row with the stage `store-backup-started`, its start at both ends and the outcome `started`, its `detail` JSON saying whether it waits for the labeller; a start with no ending row of its run is a copy ended before it finished. As it ends it writes a row with the stage `store-backup`: `ok` where a copy was made, opened and read, its `detail` JSON carrying the copy's name, the folder relative to the data root with forward separators, or its name alone where it lies on a volume no relative path reaches, its bytes, the newest session and the bars it read back, the copies kept, those removed, the copies the newest ending row before it kept that were gone from the folder when it began, removed by no copy, and what it waited for; `failed` where it made none or the new copy did not open and read, with why. The copies the ending rows name, made or refused, are the store's own, and the only ones a copy counts or removes (see: A store's copy counts and removes only the copies its own rows name, and a test or a rehearsal names a copies' folder of its own). An ending row written before 2026-11-20 may carry `unread` as well, the kept copies that did not open and read when it read them again, which no copy reads now. The night's own step writes one row under the night's run with the stage `backup`, saying its own run copies the store (see: The store is copied by a scheduled run of its own holding the drain's lock for the copy alone, and the oldest beyond two is removed once the new copy is opened and read).

**The local run writes one row a run under a run of its own.** From 20.1 each run of the local run, a slot, a pin written by hand or the stored releases read twice, writes one row under `local-run-` with its start, its kind and a short tag, with the stage `local-run`, once any lock it waits on is let go: `model_calls` the local model's calls the run made, `network_requests` the SEC's documents a slot's release fetch asked for, from 20.2, and none for a run that fetches nothing, `rows_written` the releases the fetch stored with the rows the run wrote, and a `spend` of `0`, and `detail` JSON naming its kind, its outcome and why, the releases it fetched and the SEC's requests for them, the documents it read, its refused answers by cause, its median and slowest seconds a call, the pin it read by its id, model, the start of its file's hash, its runtime and its prompt's version, how it checked the model's file and in how many seconds where it hashed it whole, and for the twice-read how many releases it compared and how many were answered alike; and from the 20.1 correction of 2026-10-19, on a run whose profile states the structured output the history read started under, `structuredOutput`, what the guard read of LM Studio's saved setting for the model or that it could not read it with the setting the read started under. A slot whose fetch the SEC refused comes to `fetch refused` with the refusal as why, and from that correction a run the guard refused comes to `setting differs` naming both settings (see: The local run refuses to start where LM Studio's saved structured output for the model differs from the one its history read started under). It carries no path of any file, and the Run page draws the newest ten (see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers). From 20.3 a slot's row counts the releases it read and refused among the documents read, its `rows_written` the readings it kept beside the releases stored; the history read writes one under the kind `history read`, coming to `limit reached` where it stopped at the instant it was given and naming as why that every stored release is read or refused where it marked its pin's history complete; and each probe writes one under the kind `probe` and its name, how many of the sample's releases it compared and how many agreed in place of the twice-read's (see: A release is read with every name and date in it replaced by a neutral word wherever it stands, and product names kept).

**The release names write one row a run.** From 20.3 each run of `releases --names`, writing a filer's names and tickers off its submissions, writes one row under `release-names-` with its start, with the stage `release-names`: `rows_written` the filers it named, `network_requests` the SEC's documents it asked for, no model call and a `spend` of `0`; its `outcome` `ok`, or `refused` where the SEC refused it; and `detail` JSON naming the filers it was to name, those it named, its requests and the refusal where there was one (see: A release is read with every name and date in it replaced by a neutral word wherever it stands, and product names kept).

**The release history writes one row a run.** From 20.2 each run of `releases --history` writes one row under `release-history-` with its start, with the stage `release-history`, once any lock it waits on is let go: `rows_written` the releases it stored, `network_requests` the SEC's documents it asked for, no model call and a `spend` of `0`; its `outcome` `ok`, `stopped` where it stopped at the instant it was given, or `refused` where the SEC refused it; and `detail` JSON naming the ledger filers its span holds and those it read whole, the releases inside their spans and those it stored, the requests, why it stopped and the filers the archive holds no submissions for (see: A member's results release is the EX-99 exhibit of its 8-K carrying item 2.02, stored compressed with the instant the SEC accepted it).

**A drain that stops on an error writes one row of its own.** From the 9.2 correction of 2026-10-03 an error escaping the drain's put-back or its queue is written by `RequestDrain` under `drain-` and the instant the drain started, with the stage `drain` and the outcome `failed`, `started_at` the drain's start and `ended_at` the instant it stopped, nothing counted, nothing spent and `detail` the error's type and words with no path a machine roots. The queue page reads the newest such row while no row of a pass's run starts after it, and the run page's checklist names each such row on the night it fell on (see: A drain that stops on an error writes a row of its own, and the queue page states it until a pass starts after it).

### watch_list
Grain: one row per name the operator watches.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the name, a member of the index when it was added; the key |
| `added_at` | TEXT | the UTC instant of the press that added it |

At most twenty rows, which ReadApi holds to on the press that would add a twenty-first. Written on the operator's press alone, from the watch list page or a name's own page, and read by the pages alone.

### quote_request
Grain: one row per name page's ask for its delayed quote that ReadApi wrote.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the name the page asked for |
| `asked_at` | TEXT | the UTC instant of the ask |

Primary key: `ticker`, `asked_at`.

Written by ReadApi on a name page's ask inside the regular session and on nothing else, and never updated or deleted. An ask inside the interval of the name's newest row writes none, so two pages open on one name ask once between them, and an ask in the same second as one held writes none. The quote job the ask starts answers it in `live_quote` (see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap).

### analyst_request
Grain: one row per chart page's ask for its stock's analysts that ReadApi wrote, a source an ask.

| Column | Type | Notes |
|---|---|---|
| `ticker` | TEXT | the stock the page asked for |
| `asked_at` | TEXT | the UTC instant of the ask |
| `source` | TEXT | `yahoo` for the ask a chart page makes as it opens, `tipranks` for its press asking TipRanks' ratings |

Primary key: `ticker`, `asked_at`, `source`.

Written by ReadApi from 20.13 on a chart page's ask under the page's own header and on nothing else, and never updated or deleted. Yahoo's ask writes none where an answer of the stock's New York day is stored in `analyst_view` or the stock's newest Yahoo row is inside the 10 minutes between two asks, and TipRanks' none where `analyst_rating` holds an answer to a press made in the 15 days before or the ratings job's newest run says the month's calls are spent until the count starts again; an ask in the same second as one held writes none. The analyst job and the ratings job the asks start answer them in `analyst_view` and `analyst_rating` (see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it) (see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer).
