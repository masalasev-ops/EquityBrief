# RUNBOOK.md

How the thing is operated. Written for the operator on the morning something looks wrong.

---

## What runs, and when

Four steps a night, from one scheduled invocation. None is part of the application, because scheduling lives outside it and the code has to run unmodified on Windows and macOS.

| Job | When | What it does | Costs |
|---|---|---|---|
| `tools/nightly` | after the US close | the arithmetic: membership of the S&P 500, 400 and 600, bars, corporate actions, indicators, swings, volume profile, levels, trend, ladder, moves, swing readings and the night's breadth, the readings of each member's reported quarters and the state they give it, listings, the swing filter, the shape proposal, facts, forward returns, news pulse, every member of the three indices computed and the S&P 500's alone listed | one bulk bar request, one news feed request, one request each for the index's, the VIX's, the eleven sector funds' and the four index and credit funds' daily series, one request each for the S&P 400's and 600's funds' holdings files on iShares' own site, which weigh nothing on the allowance, one fundamentals request for each member a rule reading analysts' estimates passes on everything else, one to three a night at 10 weighted calls each, from 21.6 every member's estimate trend, fifty symbols a request at one weighted call a symbol, about 1,505 weighted calls in 31 requests, a handful of calendar and membership calls. No model call |
| the quarters step | in the swing filter's step, after the S&P 500's sector heavyweights' book and before the S&P 400's and 600's families, same invocation | asks the provider for the reported quarters of the members that reported since the last night, of those whose new quarter was not yet posted, of a member joining the index, and of every member once at the start, at most 260 a night, starting no ask once its own limit of 15 minutes has passed or an ask would take the night past the day's allowance | 11 weighted calls a member whose answer stores a quarter and 10 where it does not; no model call |
| the news labeller | after the close, started by the night as a process of its own, as the report request's drain is | labels the stored news of the names on tonight's list and of every name a report is written for through the news job's paid model, one call an article: each name's own admitted articles of the thirty days before the night, newest first and every one of them, the ones that profile has not labelled, under a run of its own | one paid call an article on the news job's profile, bounded by its own month limit and time limit and by the day and month caps; nothing on the night's own rows |
| the store's copy | after the labeller is started, started by the night as a process of its own | waits until the night, its drain and its labeller have finished, copies the store into the copies' folder, opens and reads the copy and keeps the newest two, under a run of its own | no call and no request; about five and a half gigabytes a copy on the copies' disk |

**Every schedule is expressed in UTC.** The research provider's peak and off-peak windows are fixed in UTC, and a schedule written in local time moves into peak when daylight saving changes with nothing to announce it. Convert for display only.

**No step writes a key under each figure or runs an overnight queue.** Both were retired at the 6.10 correction of 2026-10-10: the key was the queue's only work, and each figure carries its own key in code. A key stored before then stays in the store and no page draws it, and a queue row an earlier night wrote is read on the run page as that night ran (see: The key under each figure is retired with the overnight queue that wrote it, and its stored rows are drawn nowhere).

**All four are idempotent.** A night started on the clock where its session's night has finished already says so and writes nothing (see: A night started on the clock writes nothing where its session's night has finished already). One run again on purpose with `--session` leaves every table as it stood but the run log, which holds a line a step a run, makes no additional model call and asks for no member's quarters twice, a labeller run twice asks for no article twice under one profile, and a copy run twice makes a second copy, keeps the newest two and changes nothing in the store beyond its own row. A night run again for an earlier session with `--session` asks for no quarters at all, since what it would store is today's answer and not that night's, and starts no labeller, since the labels it would write are tonight's.

**Each night is built from a clean copy of the committed code, never from the main checkout's working tree.** `tools/nightly` reads the main checkout's own commit with no fetch and refuses a checkout off main or holding a commit origin/main does not have, before any worker exists, writing why to `night.refused` under the data root, which tonight's page and the run page read as the night's state for that evening, and exiting non-zero so the scheduler records the failure. Otherwise it exports that commit whole with `git archive` into `data/nights/<commit>/`, builds it once in Release and runs the night from it, with `EquityBrief__DataRoot` at the checkout's `data` and `EquityBrief__SecretsFile` at the checkout's `src/EquityBrief.Worker/appsettings.Secrets.json`, so the copy holds no secret and no store; a drain or the rest of a night a press starts from that build is handed the same secrets file by path. A copy already built is run as it is. The finished build is moved to its own name in one step, and where Windows refuses that move, as it does while any process holds a file inside the build, the script asks again a second apart for up to two minutes; a move refused every time ends the run with the system's words in its log, and the next run builds the copy again. Once its copy is built or reused and touched, and before its worker starts, the script keeps three folders under `data/nights/`, its own copy, the one `night.build` names and the most recently touched besides those, and removes the rest with any partial build, each moved aside before it is removed so a copy a run of days still goes from is left whole, naming on stderr in one line a copy it cannot remove and running on; nothing outside that folder is touched, and a copy removed is built again from git by the next run that needs it, `--resume` included. `tools/localrun`, `tools/monthly`, `tools/offpeak`, `tools/ledger-build`, `tools/verdict-sums` and `tools/site-sweep` keep the folder the same way. The night records the commit on the run log under the stage `build`, which the run page shows, and `night.build` names it for `--resume`, the resume press and the report's drain, which run that build and never a newer one. A checkout behind origin/main runs and the line says by how many commits; an uncommitted edit or an untracked file is never built and costs no night. `tools/nightly --check` prints what a run would build and run, and runs nothing (see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main). From the operator's correction of 2026-11-24 the copy builds the read surface beside the worker, from 24.56 into a copy already built that holds none as well, since the local run, the off-peak run and the monthly run build the worker alone, and the script ends with the night; `tools/site-sweep` builds it into its own copy the same way. The work after the night, `after-night`, which the night starts as its last step, writes the night's order changes, waits for the operator's surface to draw Home, Plans and Run, and then runs the worker's `picks-proof` and then its `site-sweep` of the main pages, each on that copy's surface (see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them), which it finds by the commit `night.build` names, since it runs from a copy of the worker alone (see: The picks proof and the site sweep run from the picker's process once the order changes are written, on the read surface of the newest night's copy). The proof prints each index's count of live orders and trades and each mismatch between the store and Home, Plans or Paper trading; by hand the surface's verb alone is `dotnet run --project src/EquityBrief.Api -c Release -- picks-proof`, or the page at `/proof/picks` (see: The reconciliation holds every live rule's order and trade to what Home, Tonight and Paper trading draw, and fails on any mismatch). From the operator's order of 2026-11-25 the verb keeps its page as `picks-proof.html` under the data root, about 40 minutes' work on the spinning disk, and `/proof/picks` reads that file; `/proof/picks?fresh=1` works it again on the spot (see: The picks proof is worked after the night and kept, and its page reads it as stored). From the 24.53 correction of 2026-11-30 the verb keeps its result beside the page as `picks-proof.json`, and the worker's `picks-proof` has the surface work it and then, whatever it found, stores the result as the night's row of `picks_proof`, a night whose proof left no result for it as not run, and sends one phone message where the proof did not pass and a topic is saved. While the newest night's proof has not passed its row of the Run page's list needs a look, which the light in the bar of every page counts, and each page it names draws one line saying so (see: A status light in the bar stands for the machine's warnings, and no reading page draws one); the Run page lists the last 20 nights'. By hand, while no writer runs and once the night's order changes are written, the surface built first and both in Release as the site sweep's by hand below: `dotnet build src/EquityBrief.Api -c Release` and then `dotnet run --project src/EquityBrief.Worker -c Release -- picks-proof`, or with `--keep` to store what the surface last kept and work nothing (see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner).

**The quarters step fills every member once, over its first two nights.** On the first night it asks for 260 members in ticker order after any member that reported, and on the second the rest, so the index holds quarters by the third night's readings: a night reads only the quarters fetched on the nights before it, so the first night's list reads every member as no fundamentals yet and is drawn in the swing filter's own order, the second night's reads the first 260, and the third's reads every member the provider answered for. The quarters step's line in the run page's operational header counts each night's asks by why each was made and what came of it, and the members of the fill still owed. When the fill first owed none, on 2026-09-27, the measured split of the states, of beats, meets and misses and of the earnings quality bands was read off the store and put to you, and you ruled it: both signals for the state, a cent or 1% for a met estimate, and 1.0 and 2.0 for the quality's cut points, which the candidate that skips a deteriorating business freezes when it is registered (see: Four readings of a member's reported quarters are worked out every night by rules the measured split settled, and its state is read from sales and operating margin alone). After the fill a member is asked on the night after it reports, which the calendar says is about four times a year, so an ordinary night asks for a handful and a peak reporting night for up to a hundred or so (owes: The quarters fetch measured on a peak reporting night).

**The quarters step can be run by hand, to take the fill in one sitting rather than over two nights.**

```
dotnet run --project src/EquityBrief.Worker -- quarters --live
```

It is the night's own step, outside the night: the members due, asked for as the night asks for them, each ask dated by the session the clock falls on, bounded by the step's own limit and by the day's allowance. Run again the same day it asks no member that day already asked and takes the next 260 of the fill, so two runs fill the whole index, each ask costing what the night's does. Its rows on the run log are drawn on the run page as run by hand, apart from any night's stages. Run it when no night is running, and the next night's readings read what it stored.

**Each member's company and share counts are filled once by hand, for the sector heavyweights.**

```
dotnet run --project src/EquityBrief.Worker -- quarters --companies --live
```

From 14.3 every fetch the quarters step stores keeps the member's company, its filer and GICS classification, and each quarter's share count, from the answer it already asks for; but a member is asked only after it reports, so until each has reported once the sector heavyweights would value only some. This asks instead every member no fetch has stored a company for, about five hundred asks at eleven weighted calls each, so about 5,500 of the day's allowance, storing whatever quarters each answer carries beside its company. It keeps the step's own limit, so where the limit stops it a second run asks the members still owed and none it asked. Run it once after migration 59 and before the next night, when no night is running; the night's book reads every member from its first night, and rebalances on it (see: The night values a member from its newest fetch, tonight's close brought to the count's basis by the fetch's own close).

**A member whose newest fetch read no interest expense is asked again by hand, under a cap set from the provider's counter.**

```
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-unread --most 454 --live
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-unread --index MID --most 454 --live
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-unread --index SML --most 454 --live
```

The fills of 2026-10-04 and 2026-10-05 ran before the quarters' interest expense and the analysts' rating counts were stored, so on the night of 2026-10-08 the coverage was not read for 502, 399 and 598 members of the S&P 500, 400 and 600 and the rating counts for 501, 399 and 597, each waiting for its member's next report. This asks instead each member of the index whose newest fetch read no interest expense, once a session and in ticker order, as a fill storing whatever quarters the answer carries with the member's company and its dividend, and before its first request prints how many it will ask and the weighted calls they may spend, eleven an ask. `--most` caps the asks a run makes. Read the provider's counter first and set the cap to what the day has left under the operator's 5,000 weighted calls, the night's own spend of about 460 included on a weekday, divided by eleven: 454 on a day with nothing else asked. A night reads the newest fetch made on a session before its own, so a run on the New York date of a night's session is read from the night after, and that night's quarters step asks no member the run asked on its session. Run it when no night is running; its rows are drawn on the run page as run by hand (see: A fetch made before the interest expense and the rating counts were stored is asked again by hand under a stated cap and its counts read as not read).

**A member whose newest fetch read none of the gross profit and the cash flow lines is asked again by hand, under a cap set from the provider's counter.**

```
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-lines --most 220 --live
```

The S&P 500's first refetch of 2026-10-10 ran at 01:00Z, before 18.2 kept each quarter's gross profit and cash flow lines and the analysts' estimate trend, so 440 members' newest fetches read none of them and their analysts, their gross profit and their payout on free cash flow wait for each member's next report. This asks instead each member of the index whose newest fetch read none of those lines, once a session and in ticker order, as `--refetch-unread` does, and prints how many it will ask and the weighted calls they may spend, eleven an ask, before its first request. The operator's ruling of 2026-10-11 runs it on Tuesday 2026-10-13 and Wednesday 2026-10-14 at 220 asks a day, about 2,420 weighted calls, which keeps each day under 5,000 beside the night and Tuesday's A7 run. Read the provider's counter first, and run it when no night is running (see: A fetch made before the gross profit and the cash flow lines were kept is asked again by hand under a stated cap).

**A member's filer is the one the SEC's own ticker file names for it, and a member whose company row carries none or another is asked again by hand once the file is read.**

```
dotnet run --project src/EquityBrief.Worker -- sec-tickers
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-unfiled --live
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-unfiled --index MID --live
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-unfiled --index SML --live
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-misfiled --live
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-misfiled --index MID --live
dotnet run --project src/EquityBrief.Worker -- quarters --refetch-misfiled --index SML --live
```

The provider files no CIK for a ticker changed since it last read the company, as for BNY, once BK: on 2026-10-16, 36 members of the three indices, 11 of the S&P 500, 3 of the 400 and 22 of the 600, held no filer, so their pages drew no share count of the filer's and no insider row and the ledger read none of their filings. And where it files one, it can file the company that used the ticker before or the company's own number from before it re-formed under a new one: on 2026-10-26, 40 members' company rows carried a filer the SEC's file does not give them, IR's Trane Technologies' and RBC's Regal Rexnord's among them. `sec-tickers` reads the SEC's own file of every listed ticker and the filer it names, one request to the archive, free and keyless, under the archive's contact in `appsettings.Secrets.json`, keeps every line in `sec_ticker` under a run of its own and prints how many of the members the provider files no CIK for it names and which it does not, a member being a ticker one of the three indices holds on the session it runs on, so a former member's company row is counted among none; it is refused while a night holds the store, and the monthly run's facts step reads it first (see: A member's filer is the one the SEC's own ticker file names for it, and the provider's only where the file names none). The quarters fetch, by night and by hand, then takes the newest read's filer wherever the read lists the member's ticker and the provider's CIK only where it does not, and the company row's `cik_source` says which it took. `--refetch-unfiled` asks each member of the index whose newest company row carries no filer, once a session and in ticker order, as `--refetch-lines` does, and prints its asks and their weighted calls, eleven an ask, before its first request, and `--refetch-misfiled` asks in the same way each member whose newest company row carries a filer other than the newest read's; left to the night, each is matched at its next report. A member the provider answers nothing for, as VYLR and HOS on 2026-10-16, holds no company row and stays unmatched. Run them when no night is running, and then the whole facts refresh and the insiders' history read again, below, so the filers newly matched have their facts and their Forms 4.

The remedy of 17.3's correction of 2026-10-26, from main after the merge, runs the file, which reads the SEC's ticker file again, asks again on each index each member whose newest company row carries a filer other than the file's, about 440 weighted calls of the provider, runs the whole facts refresh, reads the insiders' history again whole and the days from 2026-10-01, fetches the ledger filers' results releases again from 2019-01-02 with the new filers' names, reads every release no reading under the newest pin holds with the local model, as the history read below, and runs the ledger's night step; then builds each index's history again, checks it and works which readings go with winners again:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-26-17.3-correction-the-filer-the-sec-names.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
dotnet run --project src/EquityBrief.Worker -- loop-links --index GSPC
```

each check and each `loop-links` run for MID and SML as for GSPC. A filer that re-formed under a new number, as XOM, BLK and PNFP did, is read under the new one for every year once a member's row carries it, so its filings from before it re-formed are read under no member (see: A member's filer is the one the SEC's own ticker file names for it, and the provider's only where the file names none). No source a rule's version pins moves, so nothing is registered again and no record or paper account restarts.

**The S&P 400's and 600's members are loaded by hand before their first night, with their year of bars, their quarters and the four funds' history.** From 15.1 the night reads the S&P 400's and 600's members from their funds' holdings files beside the S&P 500's (see: The S&P 400's and 600's members are read each night from their funds' own holdings files). Left to the night, its first run would ask about a thousand new members for their year and fill their quarters 260 a night over four nights, so the remedy of 15.1 takes them by hand first, after the merge and when no night is running:

```
dotnet run --project src/EquityBrief.Worker -- members --session 2026-10-02 --live
dotnet run --project src/EquityBrief.Worker -- quarters --companies --index MID --live
dotnet run --project src/EquityBrief.Worker -- quarters --companies --index SML --live
dotnet run --project src/EquityBrief.Worker -- history-pull --index-funds --from 2018-01-01 --live
```

`members` runs the night's membership and backfill steps alone, on the session it names, so a file's new members join on that session and their year ends there rather than on a session still trading; it writes no evaluation, no list and no book, under a run id the run page does not read as a night, and refuses a session the night would refuse. `quarters --companies --index` asks each member of that index no fetch has stored a company for, as 14.3's fill did for the S&P 500, about 1,000 asks at eleven weighted calls each; a run its quarter of an hour stops leaves the rest to the same line run again, which asks none it asked. `history-pull --index-funds` pulls SPY's, IJH's, IJR's and HYG's series from 2018, four requests, into the pulled history no night reads; the night stores their recent sessions itself.

**The S&P 400's and 600's picks are read by hand where a night has not read them yet.** From 15.1's second half the night reads each index's provisional rules by the sweep's own code in the swing filter's step and stores every member's answer, each index's list, its trades and its sector heavyweights' book in tables of their own (see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own). The same step runs alone, over the newest session the store holds and asking the provider for nothing, after the merge and when no night is running:

```
dotnet run --project src/EquityBrief.Worker -- index-families
```

`index-families` writes under a run id the run page reads as run by hand, and a night run after it over the same session writes that session again. From 22.1 it runs the short-term dip's step after them over the same session, so the dip's list gives way to the lists they drew again (see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades). Each page then reads one index at a time chosen under Universe at its top, the S&P 500 where its link names none, and a link carries the choice, as `#/?universe=400` opens tonight's page for the S&P 400 (see: Every page reads one index at a time chosen under Universe, and every figure names its index).

**A holding the S&P 400's or 600's book sold on leaving the index at another close is sold again by hand.** A holding whose stock left the index is sold at its stock's close on the session it was last carried to, read from the bar table whatever the night's members (see: A heavyweight leaving the index is sold at its last session's close as a member). The line below writes again the close and the round trip of each holding sold on leaving the index at a close other than its stock's on the session it was sold, and nothing else, asking the provider for nothing and naming each on its row under a run id the run page reads as run by hand; run again, it writes nothing:

```
dotnet run --project src/EquityBrief.Worker -- index-families --leavers
```

**An index whose part of the night failed says "Not computed tonight".** The night goes on past it, and its stage, `index-families`, is drawn on the run page among the stages to look at, under the outcome "not computed" with the failure's type and message (see: A failure in the S&P 400's or 600's part of the night is caught and named, and the S&P 500's night is built regardless). Once the cause is repaired, the line above reads that index's night again over the same session, replacing the row that named the failure.

### Registering the schedule

Until 5.7 this section said to register the schedule with the platform's scheduler, which is an instruction and not a command, and nothing was ever registered. A night that nobody scheduled produces no evening of observation however long anyone waits for one, so the two figures that were waiting on a week of nights waited on this instead.

**The instant is 23:00 UTC.** The close is 20:00 UTC in summer and 21:00 in winter, and the bulk file posts after it, so this leaves the provider a margin at both ends of the year (see: The night runs at a fixed UTC instant, moved only when a night finds the day's file not yet posted) (see: The night stays at 23:00 UTC on the operator's word, and a night finding the day's file not yet posted still moves it later). It stands while nights succeed. A night that runs before the file is posted refuses at the fetch, because the file carries none of the index, and that refusal is on the run page's stale-and-failed region the next morning. The session is not lost: the next night fetches it as a missed session before its own. That refusal is the only evidence that moves the instant, and it moves it later (owes: The night's instant moved later when a night finds the day's file not yet posted). Nights that found the file already there do not move it earlier, because they say only that it was there by then.

**Windows.** Task Scheduler triggers fire in local time unless the trigger's own start boundary carries a zone, which is the trap this repository's UTC rule exists for: a task registered at a local hour walks an hour relative to the provider when daylight saving changes, and it walks into the wrong side of the close twice a year. Setting `StartBoundary` to an instant with a `Z` is what pins it, and it is the same setting the interface calls synchronizing across time zones. Task Scheduler rewrites the `Z` into the machine's own offset when it stores the task, so reading it back shows `2026-09-10T19:00:00-04:00` rather than the instant that was handed in. That is the same instant and still the pinned form: what matters is that the boundary carries an offset at all, since a boundary with none is a local wall-clock time and is the one that walks.

**Every EquityBrief task sits in Task Scheduler's own folder for it, `\EquityBrief\`,** apart from the other projects' tasks on the machine, so each registration below names it with `-TaskPath '\EquityBrief\'`, and a command reading or removing one names it too. A task registered at the root before is moved without its schedule changing: export its definition, register that in the folder, compare the two, and only then remove the root's, as was done for the five on 2026-10-28:

```powershell
$name = 'EquityBrief nightly'
$xml  = Export-ScheduledTask -TaskPath '\' -TaskName $name
Register-ScheduledTask -Xml $xml -TaskPath '\EquityBrief\' -TaskName $name
(Get-ScheduledTaskInfo -TaskPath '\EquityBrief\' -TaskName $name).NextRunTime   # the same as the root's
Unregister-ScheduledTask -TaskPath '\' -TaskName $name -Confirm:$false
```

```powershell
$root    = 'E:\Stock Analysis  Tool Ideas\EquityBrief'
$action  = New-ScheduledTaskAction -Execute 'powershell.exe' `
             -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$root\tools\nightly.ps1`"" `
             -WorkingDirectory $root
$trigger = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Monday,Tuesday,Wednesday,Thursday,Friday -At 6pm
$trigger.StartBoundary = '2026-09-11T23:00:00Z'
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable `
             -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
             -ExecutionTimeLimit (New-TimeSpan -Hours 12)
Register-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief nightly' -Action $action `
             -Trigger $trigger -Settings $settings
```

Twelve hours because a night that stops is tried again from the step that stopped, three more times fifteen minutes apart, each try under a deadline of its own of two hours from 15.1, and the quarters step, the filings refresh and the report follow the close, so a shorter limit would stop the process in the middle of a try (see: A night that stops before its close is tried again from the step that stopped, three more times fifteen minutes apart, each try under a deadline of its own) (see: A feed is tried three times with a doubling backoff and the night's news query waits ninety seconds a try, and the night has a two-hour deadline it cannot move). A task registered with an earlier limit of two or eight hours takes the new one from an elevated PowerShell:

```powershell
$t = Get-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief nightly'
$t.Settings.ExecutionTimeLimit = 'PT12H'
Set-ScheduledTask -InputObject $t
```

Reading it back with `(Get-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief nightly').Settings.ExecutionTimeLimit` shows `PT12H`.

`-WakeToRun` because a laptop left to itself sleeps and a nightly job that silently did not run is worse than no nightly job. `-StartWhenAvailable` because a machine that was off at the instant should run the night when it comes back rather than skip it, and the night is idempotent.

**Weekdays only, because the exchange trades on weekdays.** 23:00 UTC is 19:00 or 18:00 in New York, so the UTC weekday and the session's weekday are the same day at both ends of the year. A night that does run on a day with no session, being a holiday or a night started by hand, asks the closure table first, writes one run log row naming the day, fetches nothing and exits 0 (see: A night on a day the exchange did not trade fetches nothing and exits clean). So the weekday trigger saves the weekend's rows and the night does not depend on it. A task registered daily before the phase 5 sign-off is moved to weekdays in place, keeping its action, settings and principal:

```powershell
$trigger = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Monday,Tuesday,Wednesday,Thursday,Friday -At 6pm
$trigger.StartBoundary = '2026-09-11T23:00:00Z'
Set-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief nightly' -Trigger $trigger
```

Reading it back shows `DaysOfWeek` as 62, being Monday to Friday as bits.

**Registered from an ordinary shell that task runs only while the account is logged on,** which is the one thing about it that is invisible. With no principal given, Task Scheduler stores `InteractiveToken`, and a locked screen still counts as logged on while a sign-out or a restart that nobody signed back into does not. So the machine that has been running nights for a month stops on the morning after an update reboot, and the run page shows the night before.

The durable form names a principal, and it needs an elevated shell because logging a task on without a session is a batch logon and granting one is an administrator's to grant. From an elevated PowerShell, add to the registration above:

```powershell
-Principal (New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType S4U -RunLevel Limited)
```

Confirm which one is registered, because `Get-ScheduledTask` shows both as `Ready` and the difference does not appear in the task list:

```powershell
([xml](Export-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief nightly')).Task.Principals.Principal.LogonType
```

`S4U` runs whether or not anyone is logged on and stores no password. `InteractiveToken` is worth keeping only on a machine that is never signed out of, and on that machine it is worth knowing it is what you have. Remove either with `Unregister-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief nightly'`.

**macOS.** `launchd` has no UTC option at all: `StartCalendarInterval` is local time and there is no zone field. So the job is registered to run every hour and the script itself decides, which is the only form that holds the UTC rule across a daylight saving change without anyone editing a plist twice a year.

```xml
<!-- ~/Library/LaunchAgents/dev.equitybrief.nightly.plist -->
<plist version="1.0"><dict>
  <key>Label</key><string>dev.equitybrief.nightly</string>
  <key>ProgramArguments</key>
  <array>
    <string>/bin/bash</string>
    <string>-lc</string>
    <string>[ "$(date -u +%u)" -le 5 ] &amp;&amp; [ "$(date -u +%H%M)" = "2330" ] &amp;&amp; exec "$HOME/EquityBrief/tools/nightly"</string>
  </array>
  <key>StartCalendarInterval</key><dict><key>Minute</key><integer>30</integer></dict>
  <key>RunAtLoad</key><false/>
</dict></plist>
```

Load with `launchctl load ~/Library/LaunchAgents/dev.equitybrief.nightly.plist`, and confirm with `launchctl list | grep equitybrief`.

**The source defaults to live, so neither needs setting for a live night.** `EquityBrief:Providers:Source` is worth reading before registering anything only because a machine that has been replaying a capture carries it as `fixture`, and a scheduled night would go on replaying that capture every evening, storing the same session forever while the run page shows a night that worked. What a live night does need is the key: with no `EquityBrief:Providers:Eodhd:ApiKey` beside the worker it refuses by name rather than reaching the provider anonymously.

---

### What each job prints, and how long it is kept

The night keeps its own words on the run log. Every other job the scheduler starts goes through `tools/scheduled`, which keeps what the job prints in a file of its own run, `data/logs/<job>/<UTC start>.log`, and ends with what the job ended with. A run that ends at nought has its file renamed to `<UTC start>.clean.log`, and the job's next run removes it as it starts, so the newest is always there to read. A run that ends otherwise, or that is stopped before it ends, keeps its file for 30 days (see: A scheduled job's log is removed as its next run starts, and one that ended in an error is kept 30 days). The job is a script under `tools/` or, where there is none of the name, a verb of the worker run from the checkout's own Release build, which is how `fill-check` is started, and which `tools/merge` builds after each merge. Nothing else under the data root is removed by it.

### The scheduled tasks, and whether each is on

`tools/schedule` reads the machine's own scheduler and keeps what it says under `data/schedule/`. Every job reads it as it starts, so it is read a dozen times on a weekday. A reading made as a job starts says of that job only that it is running, so the job adds a line to `data/schedule/ends` as it ends, when and with what, and the Run page's row says both. It can be run by hand at any time, which prints the reading:

```
tools/schedule.ps1
```

On Windows a task's line ends on the starts switched off inside it, or `-` where every one is on, so a notice that a report is late names the start that is off, as "its 11:10 pm start is switched off" (see: A warning that a report is late names the start that is switched off). A Mac's agents have no start to switch off by itself, and their lines hold none.

The Run page draws the ten tasks the system needs from it, each with whether it is on, its last run and what that came to, and its next. A task's row there needs a look from the first reading that finds it switched off or gone from the scheduler, or that finds it did not start within two hours of its time, and so does the scheduler's own row where nothing scheduled has started for more than a day; the light in the bar of every page counts each (see: Every scheduled task the system needs is listed on the Run page, and Home says the first morning one is off or missed its run) (see: A status light in the bar stands for the machine's warnings, and no reading page draws one). The tasks, all in the `\EquityBrief\` folder:

| Task | What it starts |
|---|---|
| `EquityBrief nightly` | the night |
| `EquityBrief offpeak` | the off-peak run, at its two starts |
| `EquityBrief publish` | the public copy's upload |
| `EquityBrief backup` | the store's copy |
| `EquityBrief picker` | the AI stock picker, at 2:05 am Tuesday to Saturday, starting as the store's copy ends |
| `EquityBrief fill check` | the news read before the open, at 8:30 am New York time, and the fill checks, at 10 am, 3 pm and 4:30 pm, one trigger each |
| `EquityBrief localrun` | the local model's run, at 21:40 UTC Monday to Saturday |
| `EquityBrief research` | the Sunday research |
| `EquityBrief monthly` | the monthly run, which works on a month's first Saturday alone, the verdict sums its script starts once it has ended, and the month's winners those start as they end |
| `EquityBrief site sweep` | the Sunday sweep of every page, the newest night's and the twenty nights' before it |

The Run page draws fifteen rows from these ten (see: Ten scheduled tasks do the system's work, the fill checks one task of three times and the local run one of its late slot). The news read before the open and each of the day's fill checks are a row of their own, told apart by the time the run started in New York, before 9 am the news read's, from 9 am to noon the morning check's, from noon to 4 pm the afternoon's and from 4 pm the one after the close, each with the newest run started in its hours and the next time its own trigger is due (see: The morning read runs at 8:30 am New York time as a fourth start of the price check task); the verdict sums are a row beside the monthly run's, and the month's winners one beneath them. Until the correction of 2026-12-20 the scheduler held fourteen tasks: the morning's and the afternoon's fill checks each a task of its own, the local run's early and late slots each a task, and the verdict sums a weekly task. Bring a machine registered before then to the ten once, with nothing running, from the main checkout:

```powershell
tools/register-tasks.ps1 --check
tools/register-tasks.ps1
```

`--check` says what it would register, remove and change and changes nothing. The run makes `EquityBrief localrun` from the late slot's task, so it keeps its action, settings, priority and user; gives `EquityBrief fill check` the morning's and the afternoon's triggers from their own tasks, and, from 27.2, a start at 8:30 beside its start at 10:00 where it holds none, on the same days and counting from the day after, saying `gave EquityBrief fill check a start at 8:30 for the news read, beside its start at 10:00`; removes those two, the early slot's task and the sums' task once what replaces each stands; sets the limit of `EquityBrief monthly` to 6 days where it is any other, saying `set the limit of EquityBrief monthly to 6 days, before 18 hours` (see: The monthly run and its sums may be given hours to work in, and the scheduler lets its task run for 6 days); and prints every task in the folder with whether it is on, its priority, how long it may run and each time it starts. It starts no task, and a task switched off stays switched off. It ends at 1 where one of the ten is missing, a task outside the ten is left or the limit did not take.

**To find when a task was switched off** read `data/schedule/changes`, a line each time a reading found a task on, off or gone where the reading before found it otherwise, so it names the hour and not the hand that did it. Windows keeps that only where its scheduler's history is turned on, once, from a PowerShell opened as an administrator:

```powershell
wevtutil sl Microsoft-Windows-TaskScheduler/Operational /e:true
```

To switch one on again: `Enable-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief backup'`. Windows keeps a task started on named days at its wall clock through a change of daylight saving and one started every day at its UTC time, and the page's next runs are worked that way. On macOS `launchctl` says whether a job is loaded and how it last ended, so the table states that alone, and the light counts a job there only where its last run ended in an error.

**To pause a task on purpose** switch it off in the scheduler and then press "I paused this" in its row on the Run page. The press switches nothing. It adds a line, the instant and the task's name, to `data/schedule/paused`, and from then the row reads "Paused by you since" the day a reading first found the task off, or the day of the press where that came first, and needs no look; a report the paused off-peak run left waiting and the copy of the store a paused `EquityBrief backup` did not make read the same. The mark goes by itself once a reading finds the task on again, so nothing is pressed to end it (see: A task the operator paused reads so on the Run page and leaves the light until it is switched on).

**Every long job runs below your own work, from 26.14a.** The verdict sums, the AI stock picker, the off-peak run, the local run with its research run, the monthly run and the site sweep each put their own process at below-normal priority on at most half the machine's processors as they start, and print what they run at, as `verdict-sums: runs at below-normal priority on 8 of 16 processors` (see: Every long job runs below the operator's own work, at below-normal priority on at most half the machine's cores). Task Scheduler starts each at its own priority 7, which is below normal already; read it with `(Get-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief monthly').Settings.Priority`. macOS lets no process be held to some of its processors, so a job there runs on its priority alone. The night is not among them.

**So does every worker run started by hand, from 27.0a.** A verb typed at a command, a line of a remedy and a run a page's press starts each hold themselves the same way over the live store or a copy, and print the same line on the error stream, so what a run writes to its output reads as it did (see: Every worker run started by hand keeps to half the cores below the operator's own work). The night and a merge's migrations keep their pace whoever starts them, as does what a page asks for by itself. A run by hand that took every processor before then can take up to twice as long.

### What waits for the night, the picker, the sweep and the fill checks

Nothing started by hand runs while the night, the AI stock picker, its picks proof, the site sweep or a fill check runs (see: Nothing started by hand runs while the night or the picker or the proof or the sweep or a fill check runs), nor while the work after the night, `after-night`, writes the night's order changes or runs the proof and the sweep (see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them). A worker verb typed at a command or started by a page's press says what it waits for and begins once that has finished. One still going when one of the five begins stops at its next safe point and goes on after it: the drain between two reports, the ledger's build between two nights and the monthly run between two steps; the labeller ends between two articles and the next off-peak run labels the rest. The store's copy gives way whoever started it, removing what it had written and writing it again. A verb of one short step waits only before it begins. The scheduler's own runs are told apart by `EquityBrief__StartedBy`, which `tools/scheduled` and `tools/nightly` set for everything they start. A fill check counts from ten minutes before it reads, and the twenty nights' sweep once its wait for the night and the others has ended; while either waits, and while a verb by hand waits here, it says so under `data/waiting/` and holds nothing back (see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins). The night never waits. Builds, tests, the gates and readings of the store are no worker verb and nothing holds them, so they are not started by hand in those hours either.

### What each script under tools/ does

CLAUDE.md's repository layout gives each script under `tools/` one line. Where it gave a longer description, the description stands here whole, as the layout gave it.

```
                  merge  merge.ps1   merge a pull request, fast-forward main and apply the migrations it
                                 carries in the same step, then build the worker in Release
                  ledger-build  ledger-build.ps1   build the setup ledger's history by hand from a
                                 clean copy of the main checkout's commit, as a night is built
                  localrun  localrun.ps1   the local run, what the scheduler calls at its late slot,
                                 21:40 UTC Monday to Saturday, and what writes a reading version or reads
                                 the stored releases twice by hand, from a clean copy of the main
                                 checkout's commit
                  register-tasks  register-tasks.ps1   brings Windows' scheduler to the ten tasks the
                                 system needs from the fourteen registered before 2026-12-20, each made from
                                 the task it replaces, sets the monthly task's limit to 6 days, gives the
                                 fill checks' task its start at 8:30 for the news read, then reads
                                 every task back with its limit; --check changes nothing
                  monthly  monthly.ps1   the monthly run, what the scheduler calls on the first Saturday
                                 of the month, from a clean copy of the main checkout's commit; --hours
                                 nights gives it and its sums the nights alone, --hours all takes them back
                  offpeak  offpeak.ps1   the off-peak run, what the scheduler calls five minutes after each
                                 peak window ends, every day:
                                 the labeller, the ratings refresh, the short interest reader, the names
                                 refresh once a week and then the drain over the reports the night queued,
                                 from a clean copy of the main checkout's commit
                  publish-site  publish-site.ps1   the read-only copy on Cloudflare Pages, run by hand and by the
                                 scheduler once the off-peak run has finished: the site's screens written under
                                 the data root from a clean copy of the main checkout's commit, read for anything
                                 that must not leave the machine, and uploaded only with --upload
                  backup  backup.ps1   the store's copy, what the scheduler calls at 07:00 UTC on the mornings
                                 after the weekday nights and what copies it by hand, run from the build the
                                 newest night made
                  remedy  remedy.ps1   run a remedy file, the worker commands a change owes the
                                 operator's store, one a line in order, stopping at the first failure
                  remedies/      one file per remedy, named by date, checkpoint and what it does,
                                 committed with the change that owes it
                  scheduled  scheduled.ps1   what the scheduler calls for every job but the night: runs
                                 the job and keeps what it prints in a file of its own run, a clean run's
                                 until the job's next starts and a failed one's 30 days
                  schedule  schedule.ps1   reads the machine's own scheduler as each job starts and keeps under the
                                 data root what it says of every task, which the Run page and Home draw
                  verdict-sums  verdict-sums.ps1   the verdict sums, what tools/monthly starts once the
                                 monthly run has ended, with no task of their own, and what writes the proof
                                 page by hand with --proof, from a clean copy of the main checkout's commit;
                                 as they end it starts the month's winners
                  site-sweep  site-sweep.ps1   the sweep of every page, what the scheduler calls on Sundays
                                 at 23:00 UTC and the one command that runs it by hand, from a clean copy
                                 of the main checkout's commit with the read surface built in it
                  nights-keep    sourced by the seven scripts that build a copy of main's commit, before
                                 the worker starts: moves a built copy into place, asked again where
                                 Windows refuses the move, then keeps three copies under the data root's
                                 nights/ and removes the rest, each moved aside before it is removed, which
                                 Windows refuses while a run goes from it, so a copy in use is left whole
                  wrapper-probe  wrapper-probe.ps1   a script that prints on both streams
                                 and fails, so the suite can prove a wrapper returns both
                  records-rebuild  records-rebuild.ps1   rebuilds each document the records archive
                                 moved text out of, from its live file and its archive, and prints
                                 the SHA-256 of each original and each rebuild; writes nothing
                  docs-reader-apply  docs-reader-apply.ps1   writes the documents' reader, the style sheet
                                 and script kept once under tools/docs-reader/, into ARCHITECTURE.html and
                                 HOW_IT_WORKS.html as one style block and one script block before </body>,
                                 replacing the copy already there and changing nothing else; run it by hand
                                 after any edit to tools/docs-reader/, since the check that each document's
                                 blocks equal those files byte for byte fails until it has run
```

## Opening the screens

The screens are one page the read surface serves from the store the night writes. From the repository root, in a terminal left open:

```
dotnet run --project src/EquityBrief.Api -c Release -- --EquityBrief:Pages:WarmOnStart=true
```

then open `http://localhost:5152/` in a browser, the address `src/EquityBrief.Api/Properties/launchSettings.json` gives it. The page's own links reach every screen: tonight's list at `#/`, the index at `#/universe`, one name's page and report at `#/name/<TICKER>`, and one night's run page at `#/run/<YYYY-MM-DD>`. Ctrl+C in the terminal stops it. With `WarmOnStart` the surface draws its main screens as it starts, each index's and the last 20 nights', which takes it some minutes on the spinning disk, and draws them again once the night's order changes are written, as the night ends and again after the picker's picks, and after each fill check, once the store has been left alone for two minutes. It draws none, the first as it starts among them, while any run but the drain and the labeller is going, which it reads off the files each run holds under `data/running/` (see: The main screens are drawn again only once the night's last writer has finished and never while a night or the picker or a fill check or a sweep runs). A screen nothing has been written since answers with that drawing at once, under a line saying when it was drawn; one written over since is drawn anew, and where that takes more than 2.5 seconds the newest earlier drawing answers, its line saying a newer page is being drawn. While the exchange's session is open every screen is drawn as it is opened, and a press on a page drops every drawing. Started without `WarmOnStart` every screen is drawn as it is opened (see: A screen answers with its newest drawing and says when it was drawn, and the main screens are drawn again after each night and fill check). A screen whose drawing names an earlier night than the newest is drawn as it is opened, its line saying "Drawn just now." (see: A page is never answered from a drawing of an earlier night than the newest, and the sweep fails one that is). With `WarmOnStart` the surface holds a file under `data/surface/` for as long as it serves; the work after the night, its order changes written, waits under `data/waiting/` until the surface has drawn Home and Plans on each index and the Run page, for at most 15 minutes, before the proof and the sweep, and with no surface serving it does not wait. An `after-night` line saying the read surface had not drawn them means the proof and the sweep went on without them; the pages are then drawn as they are opened (see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them). The AI stock picker's order changes, written again after its picks in the morning, are drawn as any run's are once the store has settled.

**It runs from a Release build of `main`.** A branch is worked on in this same checkout, and its gates and tests build Debug, so a build for a branch never rewrites the files the page runs from. After a merge the checkout is back on `main`, and the page is stopped and started again the same way to serve what merged. Where the merge carries a migration, the page is started again only once the store holds it: `tools/migrate` applies it while nothing writes, the history read stopped for it and started again after, since a page whose checkout reads a newer schema than the store's draws nothing.

**A branch's build is read back over a copy of the store, never the live one.** A Debug build, or a build in this checkout while it is on a branch other than `main`, refuses to start where its store is the checkout's `data/equitybrief.db`: it says why and exits with code 3 before it writes its start row or serves a page. Copy the store into a folder of its own made for the read-back and name that folder for the one start, in the same PowerShell call, on a port of its own:

```
$r = "<a folder of its own>"; New-Item -ItemType Directory -Force $r | Out-Null
Copy-Item data/equitybrief.db "$r/equitybrief.db"
$env:EquityBrief__DataRoot = $r; $env:ASPNETCORE_URLS = 'http://localhost:5299'; dotnet run --project src/EquityBrief.Api --no-launch-profile
```

The copy is made, and a read-back or a sweep is run, only while nothing writes the store: not while the night, the off-peak run, the local run, a ledger build or the monthly run is going, read off the machine's processes and those runs' own logs under the data root rather than the store, since a read of the store while a writer runs holds the lock the writer waits on (see: A branch build is served over a copy of the store, and its server refuses to start on the live store). A read-back reads pages and sends nothing that writes: from the second 23.10 correction of 2026-11-13 the read surface refuses any request that is not a read where it names no person's browser, a script's, a command line's, a windowless browser's or none, with "Nothing was written" and why, so a press wanted on the operator's word is theirs to make in their own browser (see: A write reaches the store only from a person's press on a page, and the read surface refuses one from a script or a headless browser).

**It reads the store the worker writes.** Its settings name the data root the worker's do, `data`, and it reads them from the settings file beside its own build, as the worker does. A relative root is read against the checkout the build sits in rather than the directory it was started from, because started this way it runs in its project directory, so the store it opens is the checkout's `data/equitybrief.db` however it is started, and so is the phase report the run page reads. `EquityBrief__DataRoot` in the environment overrides the setting, as it does for the worker, so a store kept elsewhere is named the same way for both.

**It can stay open while the night runs.** It writes one run log row when it starts and a research pass only when the name page's control is pressed, and otherwise reads. A page loaded while a night is running shows that night as far as it has got, and a reload once the run page shows the night closed shows all of it. After updating the checkout, run `tools/migrate` before starting it, as "Store maintenance" below says; until then every screen names the store's schema and the checkout's rather than drawing.

---

## Providers, and what each is for

| Provider | Used for | Notes |
|---|---|---|
| EODHD | bulk end-of-day bars, index constituents, company fundamentals, the earnings calendar, ticker-tagged news, from 18.1 a name page's delayed quote in the regular session, from 18.2 each member's dividends history, asked once by hand, and from the operator's answer of 2026-11-17 the US exchanges' symbol list for the members' company names, one request at a weight of one in the off-peak run once a week | the daily allowance is 100,000 weighted calls; a normal night spends a few hundred, and the day's quotes are capped at 500 |
| SEC EDGAR | filings, segment tables, the earnings press release that carries guidance, a call transcript where a company files one, and from 18.2 the results release before the newest, which what management said is read against | free, no key, and the primary document rather than someone's summary of it |
| the US Treasury | from 18.2 the daily par yield curve, whose 10-year a payer's dividend is read against | free, no key and the Treasury's own table, one request a night for the session's calendar year, counting against no allowance |
| Tavily | open web search, for theme material only | free tier is a thousand credits a month; a theme pass makes twelve searches, one a site of the industry list, at one credit each at the basic depth, so a few hundred passes a year come to a few thousand searches |
| the research model's provider, DeepSeek as shipped | the research model | named in configuration and nowhere in the code, so another provider is a change of settings; the shipped one's peak rates are double and its peak falls late at night in Eastern time, so reading after the close is never billed at peak |
| a local model | prose, the local lane's sections of a report | on the operator's own machine, no marginal cost |

**Per-name material never uses search.** A ticker-tagged feed is exhaustive over a date range and cannot return the wrong company. Search is for industry material, where the query names the industry rather than a ticker.

### Call weights worth knowing

Bulk end-of-day for an entire exchange costs 100. A single-ticker historical request costs 1, which is why the backfill runs per ticker rather than replaying past sessions through the bulk endpoint: 500 calls against 25,000 for the same data. Fundamentals cost 10 per ticker, and the quarters step's ask costs 11 where it stores a quarter, the fundamentals and one request for three years of the member's closes, and 10 where the answer does not yet carry the quarter awaited. News costs 5 per page, and one dated query for a whole session takes more than one page: 2.5 measured a single request coming back at the provider's cap of 1,000 articles, so the day is paged and every page is counted. The page count follows how much news the market made that day and not how many names the universe holds. The index constituents come through the fundamentals endpoint and cost 10. The earnings calendar costs 1 for a whole window, measured at 4.3 against the account's own request counter rather than read from documentation: one request over ninety days returned 22,526 rows worldwide and moved the counter by one. The dividend calendar costs 1 a session, measured at 16.0 the same way: 21 requests, one for each of the 21 sessions after a night, moved the counter from 2,723 to 2,744, so the night's ask for the next 21 sessions costs 21. A delayed quote costs 1 a listing, by the provider's own page, and the quote job counts each at that weight on its run log row. A member's dividends history costs 1 a member, the historical weight, and the history run states each at that weight before its first request. The calendar trends endpoint costs 1 a symbol, measured at 21.2 on 2026-10-29 against the counter: five symbols in one request moved it from 8,203 to 8,208 and one symbol from 8,208 to 8,209, and one fundamentals request for a member's share statistics moved it from 8,209 to 8,219; the counter reads cost nothing. From 21.6 the night asks it for every member of the three indices once, fifty symbols a request, about 1,505 weighted calls in 31 requests a night, and asks none past the day's allowance (see: The night asks every member's estimate trend once a night in requests of a page of symbols). FINRA's short interest and Yahoo's analysts are free and keyless and weigh nothing on the allowance.

---

## Secrets

`appsettings.Secrets.json` sits beside `appsettings.json` in each project that needs one. Gitignored, plaintext, never committed. Registered **before** environment variables so an environment variable still wins, which is the ordering that lets a runner override a local file rather than the reverse.

Moving to a new machine: copy the checkout, copy the store file, write the secrets file by hand. The secrets file is the one part of the move that is a human act and cannot be scripted.

**The key names, because a file written by hand needs them written down.** This section said to write the file and never said what to put in it, so the first one written by hand used a name of its own and the code did not find it. The name is the configuration path, colon separated, and it nests in the file:

```json
{
  "EquityBrief": { "Providers": { "Eodhd": { "ApiKey": "..." } } }
}
```

| Provider | Key | Which projects need it |
|---|---|---|
| EODHD | `EquityBrief:Providers:Eodhd:ApiKey` | `EquityBrief.Worker` |
| SEC EDGAR | `EquityBrief:Providers:SecEdgar:Contact` | `EquityBrief.Worker` |
| DeepSeek, the `deepseek` profile's key | `EquityBrief:Models:Research:ApiKey` | `EquityBrief.Worker` |
| Claude, the key every Claude profile names | `EquityBrief:Models:Claude:ApiKey` | `EquityBrief.Worker` |
| Claude's workspace, where the key is not scoped to one | `EquityBrief:Models:Claude:WorkspaceId` | `EquityBrief.Worker` |
| Tavily, the search tool | `EquityBrief:Providers:Tavily:ApiKey` | `EquityBrief.Worker` |
| TipRanks, the chart page's press for each analyst's rating, from 20.13 | `EquityBrief:Providers:TipRanks:ApiKey` | `EquityBrief.Worker` |
| TipRanks' month's calls, the number the line opens with | `EquityBrief:Providers:TipRanks:Limit` | `EquityBrief.Worker` |

**The archive's row is a contact and not a key, and it is written here for the same reason the key is.** The archive needs no key and refuses a request that names no user agent, and its fair-access policy asks that the agent carry contact details, so the setting is what a request declares about this installation rather than what authorises it. A blank one refuses at startup for the reason a blank key does. Put a dedicated address there, an alias or a plus-addressed variant rather than a personal mailbox: the value goes out in the header of every archive request for the life of the installation, and it sits in this file beside the keys, where anything identifying a person is one more thing that must never reach a captured fixture (see: The archive declares a contact in its user agent, and a blank one refuses at startup).

The same path works as an environment variable, with a double underscore for each colon, and an environment variable wins. A blank or missing key is refused by name at startup rather than reaching the provider as an anonymous request, because a rejection from the provider names nothing.

### The local model's settings

The local model takes settings and never a key. Each model you run is a profile of its own under `EquityBrief:Models:Local:Profiles`, named by a word, and the lane calls the one profile flagged `IsDefault` true. No value has a default in the code, so a file naming no profile, flagging none or flagging two calls no model, and neither does a flagged profile missing a value; the lane is then the local model unavailable, in a line naming the profiles (see: The local lane calls the one model its settings flag as the default, and a profile it cannot read is the local model unavailable). They are configuration rather than secrets and may sit in either file. The shipped settings carry two profiles, each value as follows:

| Setting | Key under the profile | `gemma-4` | `qwen-3.5` |
|---|---|---|---|
| where the runtime answers | `BaseAddress` | `http://127.0.0.1:1234/v1/` | `http://127.0.0.1:1234/v1/` |
| which model answers | `Model` | `google/gemma-4-26b-a4b-qat` | `qwen/qwen3.5-9b` |
| how long one section call may take, in seconds | `TimeoutSeconds` | `300` | `300` |
| the context the lane loads the model with, in tokens | `ContextTokens` | `60160` | `50176` |
| how long the model may take to load, in seconds | `LoadSeconds` | `600` | `600` |
| whether the lane calls this profile | `IsDefault` | `true` | `false` |

**To switch models, move the flag in `src/EquityBrief.Worker/appsettings.Secrets.json`**, which the night reads from the checkout; an edit to the shipped `appsettings.json` reaches the night only once it is committed and merged. Paste one of these two blocks under `EquityBrief` in the secrets file, merged into any `Models` section it already holds, and the next pass calls that model:

```
"Models": { "Local": { "Profiles": { "gemma-4": { "IsDefault": "true" }, "qwen-3.5": { "IsDefault": "false" } } } }
"Models": { "Local": { "Profiles": { "gemma-4": { "IsDefault": "false" }, "qwen-3.5": { "IsDefault": "true" } } } }
```

Set both flags each time. Two profiles flagged true, or none, leave the lane calling no model: a report written meanwhile has its paid sections and leaves the local ones absent with the line naming the profiles. Fix the flags and the next report writes them. Every section a model writes stores its identifier, so comparing two models a day at a time is a reading of the sections they wrote. Add a profile for another model the same way, with all five values and its flag.

**The lane waits for its model to load.** Before the first call of a pass it reads the runtime's list of its models; a model listed and not loaded is loaded at the profile's context, any other model loaded first unloaded, an embedding model among them, so the runtime holds one model at a time, and the lane waits until the runtime says the load is done, for at most `LoadSeconds` (see: The local lane loads its model at its profile's context before its first call of a night or a pass, and loads again a model held at a smaller one). A model already loaded or loading at the profile's context or more is not loaded again; its first call is given its load time on top of its own. One loaded at a smaller context, a load by hand in LM Studio at its default among them, is unloaded and loaded again at the profile's, so loading Gemma 4 by hand before a pass does not leave the pass calling it at 32,000 tokens. A model the runtime does not hold, a load it refuses and one still going after `LoadSeconds` leave the lane's sections unwritten with the reason, as the local model unavailable does, for the rest of the pass. An address that is not one over HTTP, and a `TimeoutSeconds` or `LoadSeconds` past a day, leave the lane calling no model as a missing value does. Gemma 4 loaded on this machine in 15.3 seconds. A run over the fixture calls the profile its recordings were made under, from the fixture's own `models.json`, whichever profile is flagged here.

| Setting | Key | Default |
|---|---|---|
| the sections the local lane holds | `EquityBrief:Models:LocalLane`, one entry per section in figure 12.2's own names | what the company sells, the segment commentary |

**Set the context to what the machine can hold for the model**, not to what the model could hold. The lane loads the model at it; a section whose prompt and answer would not fit is refused before any call and left for the paid path, and the run log names it with the estimate it was refused on. A model you loaded yourself at a smaller context lets the call go out, and the runtime refuses it with a 400 naming its own count instead. A value that is not a whole number is refused rather than read as another.

**A key at `EquityBrief:Models:Local:ApiKey` is refused, in either file and on a fixture run as well as a live one, and so is one in a profile.** A local model that asks for a key is a model on somebody else's machine, and this lane is called because it costs nothing. The keys the lane read before the profiles, `EquityBrief:Models:Local:Model` and its three neighbours, leave the lane calling no model where set, in a line saying where each now goes.

A lane naming a section figure 12.2 does not name is refused when the lane is read, and so is one naming a section twice.


### The paid models, the one word each job names, and the spend caps

The paid models are the one part of the system that costs money, and nothing in the code says which model any of them is. The shipped `appsettings.json` beside the worker holds one profile per model under `EquityBrief:Models:Profiles`, each naming its wire format, where its provider answers, the model, the section of the secrets file its key sits under, any options, the rates its provider charges and the earliest date its provider publishes for retiring it. Each job that calls a paid model names the profile it uses by one word, its `Use`, under a section of its own beside how long one call may take and the most one answer may run to. Values set in `appsettings.Secrets.json` or the environment win over the shipped file.

| Setting | Key | As shipped |
|---|---|---|
| the profile the research job uses | `EquityBrief:Models:Research:Use` | `deepseek` |
| how long one research call may take, in seconds | `EquityBrief:Models:Research:TimeoutSeconds` | `600` |
| the most one research answer may run to, in tokens | `EquityBrief:Models:Research:AnswerTokens` | `32768` |
| the profile each section of a report is written by, one entry per section in figure 12.2's own names | `EquityBrief:Models:Research:Sections:<section>` | `deepseek` |
| the profile a trial asks beside a report, none being off | `EquityBrief:Models:Research:Trial:Use` | none |
| the sections a trial asks it for, one entry per section | `EquityBrief:Models:Research:Trial:Sections` | `The short version, The two cases` |
| the reports a trial runs over before it stops | `EquityBrief:Models:Research:Trial:Reports` | `3` |
| the day a trial counts its reports from, as `yyyy-MM-dd` | `EquityBrief:Models:Research:Trial:From` | `2026-09-30` |
| the profile a review asks to check a section's own draft, none being off | `EquityBrief:Models:Research:Review:Use` | `deepseek` |
| the sections a review asks it for, one entry per section | `EquityBrief:Models:Research:Review:Sections` | `The two cases, The risks, each with what would confirm it` |
| the reports a review runs over before it stops | `EquityBrief:Models:Research:Review:Reports` | `3` |
| the day a review counts its reports from, as `yyyy-MM-dd` | `EquityBrief:Models:Research:Review:From` | `2026-09-30` |
| the profile the news job uses | `EquityBrief:Models:News:Use` | `deepseek` |
| how long one label call may take, in seconds | `EquityBrief:Models:News:TimeoutSeconds` | `60` |
| the most one label answer may run to, in tokens | `EquityBrief:Models:News:AnswerTokens` | `2000` |
| the most the news labeller's own calls may cost in a UTC month, in dollars | `EquityBrief:Models:News:MonthLimit` | `5` |
| how long the news labeller may label, in minutes, the time it waits out a peak window not counted | `EquityBrief:Models:News:TimeLimitMinutes` | `20` |
| the most every paid job together may spend in a UTC day, in dollars | `EquityBrief:Spend:DayCap` | `10` |
| the most every paid job together may spend in a UTC month, in dollars | `EquityBrief:Spend:MonthCap` | `50` |

Each profile's fields, under `EquityBrief:Models:Profiles:<profile>`:

| Field | What it holds | `deepseek` | `claude-haiku` | `claude-sonnet` | `claude-sonnet-no-thinking` |
|---|---|---|---|---|---|
| `Format` | the wire format the provider serves | `openai` | `anthropic` | `anthropic` | `anthropic` |
| `BaseAddress` | where the provider answers | `https://api.deepseek.com/` | `https://api.anthropic.com/` | `https://api.anthropic.com/` | `https://api.anthropic.com/` |
| `Model` | which model answers | `deepseek-flash` | `claude-haiku-4-5-20251001` | `claude-sonnet-5-5` | `claude-sonnet-5-5` |
| `Key` | the section of the secrets file holding its `ApiKey` | `Research` | `Claude` | `Claude` | `Claude` |
| `Options` | the provider's own request fields, written as the JSON object it takes | none | none | none | none |
| `Thinking` | for the `anthropic` format, `off` or an effort level, `low`, `medium`, `high`, `xhigh` or `max`; none is the provider's default | none | none | none | `off` |
| `Retires` | the earliest date the provider publishes for retiring the model | none | `2026-10-15` | `2027-09-28` | `2027-09-28` |
| `RetiresReadOn` | the day that date was read | `2026-09-29` | `2026-09-29` | `2026-09-29` | `2026-09-29` |
| `Prices:CacheHit` | dollars per million prompt tokens the provider serves from its cache | `0.003` | `0.10` | `0.20` | `0.20` |
| `Prices:CacheWrite` | dollars per million prompt tokens written to its cache | none | `1.25` | `2.50` | `2.50` |
| `Prices:CacheMiss` | dollars per million prompt tokens it does neither with | `0.15` | `1.00` | `2.00` | `2.00` |
| `Prices:Output` | dollars per million output tokens, reasoning included | `0.60` | `5.00` | `10.00` | `10.00` |
| `Prices:PeakHours` | the UTC hours the rates are multiplied in, one entry per window written as a start and an end hour | `01-04, 06-10` | none | none | none |
| `Prices:PeakDays` | the days those hours fall on, one entry per day | `Monday, Tuesday, Wednesday, Thursday, Friday` | none | none | none |
| `Prices:PeakMultiple` | what the rates are multiplied by in those hours | `2` | none | none | none |

**Switching a job's model is changing its one word.** Set `EquityBrief:Models:Research:Use` to a profile, and the next pass the drain starts is written by that profile's model; a pass already running finishes on the model it started with. Report generation asks DeepSeek alone, on the operator's ruling of 2026-09-30, so no research setting names `claude-haiku`, `claude-sonnet` or `claude-sonnet-no-thinking` and the suite refuses a shipped file that does, until a decision replaces that one (see: Report generation asks DeepSeek alone, and no research setting names a Claude profile). Nothing else changes: the other profiles stay as they are, a section records the model that wrote it, and a call already made keeps the price its run log row recorded (see: A paid job names its model profile in one word the operator switches, and a profile is priced at its configured rates at its call's own timestamp). The answer budget is the job's and not the profile's, so a switch to a model that counts its reasoning inside its answer wants a budget that holds both: DeepSeek ran on `32768` from 6.7, and Claude Sonnet 5.5 on `16000` for the day it wrote research.

**Switching one section's model is changing its word in the map.** `EquityBrief:Models:Research:Sections` holds one entry per section in figure 12.2's own names, each naming a profile, and that section is written by it while the others stay on theirs; a section the map does not hold is written by the job's `Use`. It ships naming `deepseek` for all nine, so nothing moves until a word is changed. A map naming a section figure 12.2 does not name, or a profile the profiles do not hold, stops the research job at startup with a line naming it. A pass asks each profile its sections name whether it answers before it starts, each profile's calls go through a spend cap of its own against the same day and month caps, since the caps sum every call on the run log, and a section records the model that wrote it. The drain waits out the peak windows of the job's `Use` and of every profile the map names together, and the queue page states the start it will take from the same windows (see: Research names a profile per section as well as per job, and a Claude profile states its thinking).

**A Claude profile states its thinking.** `Thinking` is `off`, or an effort level from `low` to `max`, or none for the provider's default. Off is sent as `"thinking":{"type":"between_tools"}`, which the model reads as no thinking before the answer; Sonnet 5.5 refused `{"type":"disabled"}` with a 400 naming that form, and refused a thinking token budget with a 400 naming the effort level in its place, both captured in the fixture on 2026-09-30, so a budget is not a setting. An effort level is sent as `output_config.effort`, beside the answer's format where the request asks for one. A `Thinking` on an `openai` profile, or beside options setting `thinking` or `output_config` themselves, is refused at startup, and a model asked with a thinking setting is recorded as a different writer from the same model asked without one, as `claude-sonnet-5-5 thinking off`.

**A trial asks a second profile beside a report, and never writes into it.** Where `EquityBrief:Models:Research:Trial:Use` names a profile, a pass that wrote any of the trial's sections in its paid lane, first time, is followed by the trial: each of those sections asked of the trial's profile with the request the pass built for its first draft, the same facts file and documents, and for the short version the sections the pass had accepted. The answer is checked in memory by the claim checker's rules and told once what was refused, as a pass's retry is. It writes no research section, so the page draws the pass's report whatever the trial wrote; it writes one run log row a section under the pass's run, with the stage `section trial: <section>`, holding each round's draft, verdict and price, the outcome and the cost, and each of its calls is written as `research call: <section>, trial`, which the run page leaves out of the pass count and the report costs. It stops by itself once it has run over `Reports` reports since `From` for its profile. It ships naming no profile, so no report is tried: it first shipped asking Claude Sonnet 5.5 for the short version and the two cases, and the operator ruled before any report was tried that report generation asks DeepSeek alone (see: A trial asks a second profile for named sections beside a report, and ships naming none). To end one early, blank its `Use`; to choose its model for a section, change that section's word in the map.

**A review asks a section's model to check its own draft, over the next three reports.** Where `EquityBrief:Models:Research:Review:Use` names a profile, a pass that wrote the two cases or the risks at the first draft is followed by a review: the same request with the pass's draft handed back and the checks each sentence is read against, a reason rather than a restated figure, the size of a change weighed, specific to the company, and for a risk a confirmation that is what the risk coming true would look like, and the whole section asked for again revised. Its answer is checked in memory as a trial's is, written as `section review: <section>` beside the pass's rows with its calls as `research call: <section>, review`, never into the report, and it stops after `Reports` reports. Its drafts are written to the report's comparison file, named as the model reviewing its draft, beside the pass's own drafts and the trial's. It ships naming `deepseek`, the model that writes those sections, on the operator's word of 2026-09-30, so the three reports from that day that write either section are reviewed and it then stops, at most four DeepSeek calls a report; to end it early, blank its `Use` (see: A review asks a section's model to check its own draft against the section's rules, beside a stated number of reports).

**Reading how each report did.** The run page's detail folds a section, How each report did, drawing each report of the seven nights with a cell for each section: first where it passed the claim check at its first draft, retry where it passed on its retry, out where it was left out, with why numbered beneath, and earlier where it stood from an earlier day, each with what its own calls cost and none of a trial's. Beneath are how many of the newest twenty reports' two cases carried a figure on both sides and each section's share passed first time and left out over the newest twenty reports that warranted it. The drafts a trial or a review wrote are drawn on no page (see: The run page draws how each report's sections came out and each section's rates over the newest twenty reports, and no trial's drafts).

**Writing the comparisons to files.** From the repository root, after a report a trial or a review ran beside, or whenever the counts below are wanted:

```
dotnet run --project src/EquityBrief.Api -- comparisons
```

It reads the store through the read API, writes nothing to it and starts no page, and writes into the checkout's `sampleReports` folder, which the repository ignores, a file of the same name written again over the one before:

- `<TICKER>_comparison_<day>.html` for each report a trial or a review asked beside, each section with the pass's drafts, the review's and the trial's side by side, their outcomes, rounds and costs, a second report of the same stock on the same day ending `_2`;
- `section_rates_before_and_after_the_addendum.html`, each section's share passed first time and share left out over the ten reports whose passes started before the research prompt's addendum merged at 2026-09-30 11:40:11 UTC and the ten that started after, once the tenth after has been written;
- `two_cases_both_sides.html`, of the reports whose passes started after the two cases' ask merged at 2026-09-30 04:54:22 UTC, the first twenty that drafted the two cases and how many carried a figure on both sides, beside the 5 of 8 accepted drafts measured before the ask changed, once the twentieth has been written.

For each count whose window is not yet full it prints how far it has come, as `comparisons: section rates: 3 of 10 reports written since the addendum merged and 10 of 10 before it, so no file yet`, and writes no file for it (see: The drafts compared beside a report and the research template's before and after counts are written to files by a command, and drawn on no page).

**Adding a key.** A profile's `Key` names the section of the secrets file holding its key, as `EquityBrief:Models:<Key>:ApiKey` in the worker's `appsettings.Secrets.json`: `Research` for DeepSeek, as it has been since 6.7, and `Claude` for every Claude profile. A Claude key that is not scoped to a workspace is refused by the provider on every request until the workspace it bills to is named beside it, as `EquityBrief:Models:Claude:WorkspaceId`, the `wrkspc_` identifier the provider's console shows for the workspace; a key made inside a workspace needs none. A job whose profile names a key the secrets file does not hold stops with a plain line saying which profile and which key, on the pass's own run log row, which the drain settles the request under and the run page draws; no other profile answers for it (see: A paid model is one interface with an implementation per wire format, and a job never falls back from the profile it names).

**Adding a profile** is one more entry under `EquityBrief:Models:Profiles` with the fields above. A provider serving the OpenAI chat completions format takes `openai`, and Claude's own messages interface takes `anthropic`; another format is refused at startup rather than answered by one of these. A provider with no peak pricing names no peak hours, and its multiple is then read as one; a provider charging nothing apart for a cache write names no write rate. Options are the provider's own fields sent beside the request, as DeepSeek takes `{"thinking":{"type":"disabled"}}` to answer without reasoning first. A model asked with options is recorded as a different writer from the same model asked without them.

**A model with no prices is refused at startup**, rather than called and recorded as costing nothing, and so is a rate at or below zero for the uncached prompt or the output, a write rate below zero, a peak window whose start is not before its end, a multiple below one, a day that is not a day of the week, a retirement date not written as `yyyy-MM-dd`, and options that set the model, the messages, the system prompt, the answer's budget or the stream, which the feed writes itself. DeepSeek's rates are what its page gave on 2026-09-13; Claude's are what https://platform.claude.com/docs/en/about-claude/pricing gave on 2026-09-29, and the model identifiers and retirement dates what the models overview page gave the same day. When a provider changes a price or a date, these values are what change.

**A profile nearing its retirement date is named on the run page.** From 30 days before a profile's `Retires`, the run page's list of anything to worry about carries one line naming the profile, each job using it and the date, so a switch is made before the day the model stops answering; on that day the job's own check that the model answers stops it with its line, and no other profile answers for it (see: A profile carries its provider's earliest retirement date, and the run page names it from thirty days before). As shipped, `claude-haiku`'s date of 2026-10-15 is inside that reach, and it draws the line once a job uses it.

**A report costing more than $2 is named on the run page** the morning after it was written, with its cost, in the same list, so an expensive report is seen before the month's spend shows it.

**Both caps are proposals**, marked so in section 17, and the obligation that settles them fires on the run page once twenty research passes carry a recorded cost. A cap stops research rather than warning about it: a call is refused before it is made where the most it could cost would take the day or the month past its cap, research resumes when that UTC day or month ends, and the name page says research is paused and when it resumes (see: The spend cap is a stop, not an allowance).

### Writing one name's research

A pass writes one name's research: the sections not yet written, the ones gone stale, and the ones left out on an earlier day. The queue's drain runs it, and so does this, from the repository root:

```
dotnet run --project src/EquityBrief.Worker -- research --ticker KEYS
```

`--refresh` is a regenerate: it fetches the company's figures again whatever the store holds, assembles the night's facts file again from them and writes every section again, and it starts nothing and fetches nothing on a day a pass for the name already ran. `--paid-for-local` has the research model write the local lane's sections as well, which is the page's option where the local model is unavailable or cannot hold one, and which the drain adds to every regenerate a press asks for. `--section <section>` writes one of the name's own sections again alone on the local model, the one a press beneath a section left out asks for: it makes no paid call, runs no trial or review, moves nothing to the paid path and runs whatever the day, and the drain hands it to the pass with nothing else and takes such a request at once, inside a peak window too (see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it). `--live` and `--fixture <folder>` choose the source for one run, as they do for the night.

**What it does, in order.** It fetches the name's fundamentals where the store holds none, and where that stores a filing the night had not seen it assembles the night's facts file again, so the pass writes from the quarter it just fetched (see: A name's facts file is assembled again for its night when an open fetches its fundamentals). It asks the staleness judge which sections stand. Where the paid lane has work it asks the research model whether it answers, and does not start where it does not (see: A research pass does not start where the research model does not answer). It fetches its latest results release from the filings archive, then the name's news inside each stored move and from the release's filing date to the night, overlapping spans once and none older than three months before the night, tests each document for admissibility as it arrives and stores it with the verdict. It hands each section the documents code picks for it: two a move for the cause of each move's episode, and six since the release beside the release itself for the sections built across the evidence, one from each stretch of the days since it (see: A research pass reads a name's news from the last three months alone, inside each stored move and since the company's own filing, and hands each section the documents code picks from it). A window the provider has more of than a query reads is named as unread on the pass's row, and the sections are written from the windows that were read. The local lane writes its sections, the spend cap makes every paid call, and the claim checker reads each section; a section refused is written again in the same pass, up to three times, each retry told what the draft before it was refused for, and one refused at the third retry is left out (see: A retry names each thing the check refused, and a section refused on its third retry is left out). The short version is written last, from the sections already accepted.

**What a pass costs.** Over the fixture's KEYS a pass wrote seven of the nine sections it could write, one on the local model and six through the spend cap for $0.0452, a sum that includes the cause of each large move asked twice and answered twice with reasoning and no text, what management said written at its first draft from the newest release and the one before it, and the short version and the headline written last from the accepted claims, the short version asked again after the checker refused its first draft, since every draft and every empty answer is billed, and is at the off-peak rate, since the pass's paid calls were recorded on a weekday outside the provider's peak windows; recorded inside a peak window, the same calls cost twice as much. The local model's segment commentary was refused at each of its three retries, for growth rates the release states and the facts file does not hold and for figures another region of the page draws, and is left out, and the short version, told its first draft wrote the latest quarter's earnings a share, which the tiles show, wrote a second draft without it and passed. The name page states what the passes before it cost beside its control, because a pass's price is known only once it has been made. A second press on the same day starts nothing, because a pass for the name already ran that day, and a press while a pass for the name is running is refused by name; the page's rewrite and its option to have the paid model write the local lane's sections still start one (see: A name opened again on the day its research pass ran starts no second pass unless the page asks for one). Once the day a report was written has passed, the page offers Regenerate Report, which fetches the company's figures again, a filing made since and the day's market value, multiples, dividend, ratings and next report among them, and has the paid model write every section again from them whether or not a trigger has fired. Over the fixture's KEYS a pass with every section paid cost $0.0500, and the fetch weighs ten of the provider's daily 100,000 calls. It runs once a name a day: a request the drain reaches for a name a pass already wrote its own sections for that day starts nothing and fetches nothing, and its run log row says why. A pass that ran to the end writing none of the name's own sections, as a night's pass refreshing only its industry's cycle does, holds no regenerate to the day, and the report's standing on the chart page and under the name page's masthead says when a pass checked it today and wrote none, and why Regenerate is not offered where it is not (see: A regenerated report is written whole by the paid model from the company's figures as they stand on the day it runs, and not on a day a pass wrote the name's own sections) (see: A report's standing names its own sections' day and a later industry section's day apart, and says why Regenerate is not offered).

**A report the connection cut is not the day's report, and a regenerate the same day fills what a report left out.** Where a pass's run log holds a call of the report's own with the outcome `unavailable`, the model could not be reached for that section, and the pass is not the day's report: a regenerate or a second press the same day runs. A trial's or a review's call that could not be reached leaves the pass the day's report. On the day a report was written, a regenerate writes the sections it left out, whether the checker refused them at the last retry or the connection lost them, and none it accepted; where it left nothing out, a regenerate that day starts nothing. The name page reads the pass as written and does not offer the control that day, so the request is written by a press to `/passes/<TICKER>` carrying the page's header and `refresh=true` (see: A regenerate on the day a report was written writes only the sections that report left out, and a report the connection cut is not the day's).

**What the control does.** It sends the press with a header of the page's own, and the read surface refuses a request without one, so another site's page open in a browser on this machine cannot ask for a pass (see: A pass is started only by a request carrying the name page's own header). The surface refuses a name the index does not hold, then writes a request, starts the worker's drain from a copy of the worker's build and returns at once. The drain runs the pass at the off-peak rate, and the page shows what it wrote as it lands and when it is opened again (see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now).

### Measuring a sector's sites

A name's page says where its industry's cycle was declined for lack of industry sources, with the pages the searches found and the sector the source list carries no site of its own for (see: An industry cycle the model declined is named as declined for lack of industry sources). Sites proposed for that sector are measured before any joins the list, from the repository root:

```
dotnet run --project src/EquityBrief.Worker -- measure-sources --sector "Healthcare" --sites cms.gov,fda.gov --industries "Medical Devices,Healthcare Plans"
```

It searches each site for each industry as a theme pass does, one search a site and an industry over the quarter to the day, judges each page by admissibility and the density rule, and says which sites join: a site joins where, for at least one of the industries, it returned at least one page admissibility admitted and the density rule reads as about that industry. It writes nothing to the store; the report is `artifacts/measure-sources-<sector>-<date>.json`, one search per site and industry against the search tool's free allowance. A site that joins is added under its sector in `source-lists.json`'s `industry.sectors`, with the measured result in `sectorsNote` and the file's review date moved to the day, and a site that does not stays out with its result noted (see: A theme search adds its sector's sites, and a site joins the list only where a measurement found industry material on it).

### Measuring the theme search's tool

The theme search reads Tavily's search tool. DeepSeek's search tool is built as a feed beside it and measured against it, on the operator's ruling of 2026-11-01, from the repository root:

```
dotnet run --project src/EquityBrief.Worker -- measure-search
```

It searches the five industries the measurement was ruled over, Consumer Electronics, Scientific & Technical Instruments, Software - Infrastructure, Entertainment and Semiconductors, over the quarter to the day: each site of the industry list alone on Tavily as a theme pass searches it and on DeepSeek with the site and the window in the query and the page's text asked for, then the whole list together on DeepSeek, once in one query, which the tool refuses past 128 characters, and once in the fewest queries it takes. For each tool and form it counts the searches refused and returning nothing, the pages from the site asked and from other sites, those with text and with a publish date, and the distinct pages a pass would admit and those about the industry, a line each on the output and the whole in `artifacts/measure-search-<instant>.json`. It writes nothing to the store. DeepSeek's key is the one the secrets file holds for the `deepseek` model profile, read by the feed and sent in its header alone. A run makes 60 Tavily searches against that tool's free allowance and 89 DeepSeek searches at most, $0.00075 each where the tool answers with a result, and refuses to start where they could cost more than $0.50. `--industries "<x,y>"` measures others, and `--capture` keeps each DeepSeek request and answer in a folder of the run's own under `artifacts/`.

### Draining the queue

A press asks for a report and starts the drain, which writes it. The drain is also run by hand, which is how a request is taken where no press started one, as one left outstanding because the drain could not be started:

```
dotnet run --project src/EquityBrief.Worker -- drain
```

It takes the oldest request nobody has started, runs the pass for that name, and settles the request under what that pass's own run says it came to: `written` where the run came to `ok`, and `refused` otherwise, carrying the run's own words for why. A verb that exits without failing has run, and a pass that ran is not a pass that wrote. It then takes the next, until no request is outstanding, and prints how many it took and how many of those wrote.

**Every pass waits for the off-peak rate.** A drain started inside one of the research model's peak windows, which the configured prices state in UTC, waits with its requests still outstanding until the window ends, and one that reaches a window between passes waits there before the next (see: Queued work runs off-peak, and every schedule is written in UTC). The windows are 01:00 to 04:00 and 06:00 to 10:00 UTC on weekdays, 21:00 to 24:00 and 02:00 to 06:00 in New York until 2026-11-01 and an hour earlier after it. A drain with nothing outstanding ends without waiting.

**One drain at a time.** A drain holds `data/drains/drain.lock` open for as long as it runs, and a drain started while another holds it waits for it to end and then takes whatever it left, so the queue page's times, which assume one pass after another, are the order passes run in. A drain run by hand waits the same way. A drain that finds no request outstanding or being written prints `drain: no request is outstanding or being written, so this drain ends without waiting for the queue` and ends before it waits, so the off-peak run's drain does not sit behind a monthly step or a ledger build holding the lock with nothing to write (see: A drain finding no request outstanding or being written ends without waiting for the lock).

**Where a press's drain runs from.** A press copies the worker's build output to `data/drains/`, under the data root, into a folder named for that build, and starts `dotnet EquityBrief.Worker.dll drain` from the copy with the checkout as its working directory and the surface's data root in `EquityBrief__DataRoot`. A copy and never the build itself, because the night builds the worker again from the checkout and a drain still writing then would hold its files open, which stops the night's build on Windows. Every press over the same build starts from the same copy, a new build is copied again, and a copy nothing has been started from for seven days is removed at the next press. Where no worker is built beside the surface, or the surface is running from anywhere but its own build, the press writes its request, starts nothing and says so, and the request waits for the drain run by hand.

**A press's drain outlives the surface.** It is a process of its own with no window, so stopping the surface does not stop it and an interrupt sent to the surface's console does not reach it. To stop a drain, stop its process: on Windows `Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object CommandLine -Match 'EquityBrief.Worker.dll drain'` names it. A drain stopped partway leaves its request `writing`, which the queue screen shows as being written until the next drain starts, puts it back as outstanding and takes it in its turn; a pass that ends on an error settles its request as refused with the error, and the drain goes on to the next (see: A request a drain left being written is put back as outstanding by the next drain, and a pass that fails settles its request as refused). On macOS a terminal's interrupt reaches every process started from it, the drain among them, so a surface started in a terminal there is stopped once its drain has ended.

A request the drain has claimed is `writing` and cannot be taken out, because what the queue screen offers to remove is a report that has not been generated. One name holds one outstanding request at a time, which the store enforces rather than the screen: a second press for a name already waiting adds nothing and says so.

**The industry cycle is the theme's.** A theme is the industry the index names for a member, and one theme pass writes the cycle every member of that industry reads (see: A theme is the industry the index names for a member, and one theme pass serves every member it names). A name's pass refreshes its theme before anything of its own where the cycle is missing, left out on an earlier day, or older than a trigger the judge fired for the name. The theme pass searches each site on the industry list for the industry, one search a site over the quarter to the day, asking each for its first three results and each page's text (see: A theme pass searches each site on the industry list alone, and hands the model a bounded set of the pages they return); it drops a result from a site the list does not carry and a result whose text is missing or no longer than its snippet, names both on its row, tests every page it keeps for admissibility and stores it whole, and has the spend cap make one call over at most ten of the pages it admitted, each carried as its first 30,000 characters, which states no figure. It does not start inside the research model's peak windows, which the configured prices state in UTC: its row says when the window closes, the name's own sections are written without it, and the next open of any member after that refreshes it (see: A theme refresh runs off-peak, and a name opened at peak is written without one). A theme is researched once a day at most, so a second member opened the same evening reads what the first one's pass came to, and a search that found nothing is not run again that day. A theme pass costs twelve searches against the tool's monthly allowance and one paid call, or two where the checker refuses the first draft: over the ten Semiconductors pages the fixture's searches kept, the two calls cost $0.0119. Where the list's sites carry nothing about an industry's prices the model writes nothing and the cycle is left out with that line: over the eleven pages the searches kept for Scientific & Technical Instruments, being job postings, labour and price releases, statistics pages and trade news, its one call came back empty.

**Where to look.** Every stage of a pass is a row on the run log under one run, `research-<instant>-<TICKER>`: `fundamentals`, `staleness`, `theme research` where the pass refreshed its theme, whose detail names the sites it dropped and the addresses short of a document, and `theme claims` ahead of it where the theme wrote a cycle to check, `prose`, one `research call:` row per paid call, `claims`, the second and third rounds' rows named for their round, and `research` last, whose detail says what was written, what was not and why, and what the documents came to.

### Labelling the news

The off-peak run starts the labeller before the drain, five minutes after each peak window ends, over the newest night's list, the names a report is written for and then every other member holding a story it has not labelled, as a process of its own on main's clean build, so every call it makes sits on its own run and never the night's, every one of them on the local model and none paid (see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own); the night starts none. It is also run by hand, which is how a night whose labeller stopped at a limit is finished early:

```
dotnet run --project src/EquityBrief.Worker -- label-news
```

It takes the newest stored night, or the one `--session yyyy-MM-dd` names, reads its list in the order it is drawn, then each name a report is written for, a request asked since that night's session began and written or still to be written, on any of the three indices, and then every other member of the three indices on that night holding an admitted article of the window it has not labelled, the S&P 500's first, and for each name takes each of its stored admitted articles of the thirty days before the night, newest first and every one of them, leaving out the articles that profile has already answered for under the instruction's version (see: The news labeller labels the S&P 500's list, every name a report is written for and then every other member holding a story it has not labelled). From 28.7a it first settles whose news each story is (see: Every news line is about the right company and says what its story says, whether or not it stops a buy): a story its own words show to be another company's or a fund's is written as not the stock's own and asked of no model; every other is asked of the local model, the local profile the settings flag as the default, which answers what it says of the company, whose news it is, its kind and the way it cuts; and an analyst's story is asked a second question, what he changed. A story that is not the stock's own news is on no page and in no count, and its row says why. Before it asks anything it holds the run to the newest label pin, labelling nothing where none is written or where the model, its file, the instruction's version or the window differs from it, its row saying which; then it takes the local model's lock, waiting for the local run, its history read or a comparison to end rather than overlapping them, to its time limit and no further, so the drain after it is never held up past it, and loads the model where it is not loaded (see: The news labeller waits for the local model's lock and stops before the local run's next slot, its time limit counted from its start). Each answer is held by the runtime's structured output to the instruction's keys and directions; an empty answer or one cut off at its budget is asked once more, a story the runtime does not answer is left for the next run, and a runtime that is gone stops the run with its line. It stops at its own time limit, counted from its start with the wait for the lock inside it, before the local run's next slot at 12:05 or 21:40 UTC, and at its month limit, which on the local model reads nothing spent, and what is left waits for the next run. It prints how many names it reached, the labels written, the stories not the stock's own, the unreadable answers, the stories the runtime did not answer, the articles refused by admissibility and the ones answered for before, and what stopped it.

The label pin is written by hand, once, and again whenever the model, its file, the instruction or the window moves: `label-news --pin` hashes the model's file whole, asks the runtime one probe and keeps its name and version as a record, and writes the version with the seed, the answer's budget and the window, refusing where the newest pin already holds them all:

```
dotnet run --project src/EquityBrief.Worker -- label-news --pin
```

**Testing the news question before it goes live.** From 28.7a no version is written for a question and a model file the marked stories were not read by (see: A change of the news question or its model goes live only after the marked stories are read again). The stories marked by hand are loaded from their file, which is done once, a story held already being left as it is; then every one of them and every story marked with the "Wrong story" button is read as the labeller reads one, and each answer is held against its mark:

```
dotnet run --project src/EquityBrief.Worker -- news-test --load <file>
dotnet run --project src/EquityBrief.Worker -- news-test
```

A story takes the local model about 0.6 seconds, so the 556 marked by 2026-12-31 take 5 to 6 minutes, and the reading waits for the model's lock. It prints how many lines are wrong now and were before, how much real bad news is missed, how many of a company's own stories are left out, and then each story it still reads wrongly; the Run page's row "The test of the news lines" draws the same. A reading that gives way to a scheduled run or whose model stops answering stores nothing and says so, and is run again.

**A new question goes live in this order:** `news-test --load` where the file holds stories not loaded yet, `news-test`, `label-news --pin`, then `label-news --all` over every stored story, and the read surface is started again last, so no page shows a story as not checked yet for longer than the labelling takes. All of it stands between one scheduled run and the next. The read before a buy asks whose news a story is from the first morning after `news-test` has run, and the first of those mornings reads again the stories of its days that were left out before for naming the company nowhere, so `order-news --now` is run by hand once after the merge.

**The study of the news before our own trades.** From 28.9 it is run by hand, one step a start, and changes nothing that trades (see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls). `--draw` takes the folder the shared account test keeps its orders in, one folder an index; `--tickers` keeps the earlier tickers of a file; `--read --word` reads every trade on the operator's word, the earlier half, then what the model suggests, then the later half; `--write` puts all it holds into one file:

```
dotnet run --project src/EquityBrief.Worker -- news-study --draw <folder>
dotnet run --project src/EquityBrief.Worker -- news-study --tickers <file>
dotnet run --project src/EquityBrief.Worker -- news-study --read --word
dotnet run --project src/EquityBrief.Worker -- news-study --write <file>
dotnet run --project src/EquityBrief.Worker -- news-study --winners
dotnet run --project src/EquityBrief.Worker -- news-study --write-winners <file>
```

**A stock that changed its ticker** is asked for under its earlier one as well (see: A company that changed its ticker is read under its earlier one as well in the news study). The file `--tickers` takes is a list of `{"ticker", "earlier", "since", "until", "name", "readFrom"}`: the ticker now, the one before with its first and last day, the company's name then where that changed too, and where it was read. A stock looked up and found to have none has `ticker` and `readFrom` alone. A trade no story of its own company is found for is left unread while its stock has no row here, and the run ends naming each. Look those up, keep them, and start the same step again.

`--winners` studies the big winners with the calls that are left, a tenth of them kept for earlier tickers, and refuses while one of our own trades is unread. Its first start works each month's ten on each index from the stored prices, which takes some minutes an index, draws its sample once and names every stock of it, so their earlier tickers can be looked up; started again it reads them (see: The big winners' news is read beside one other stock of the same month, and the model is never told which is which).

It asks the news provider, five calls a request: two requests a trade or a winner, one more for each earlier ticker, and one a month for the market's news. It asks the local model too, whose lock it waits for. It ends for a scheduled run, for a model that stops answering and for a provider that does, says which, and goes on where it stopped when it is started again. Its rows on the run log, `news-study-draw`, `news-study-tickers` and `news-study` for our own trades and `news-study-draw-winners` and `news-study-winners` for the winners, say how many it read and how many calls are spent.

Every story still read, which is those of the newest 31 days, is labelled once on the local model by hand, in batches: `label-news --all --until yyyy-MM-ddTHH:mmZ` labels every admitted article of those days that the local profile has not labelled, newest first, whatever labelled it before, and stops at the instant `--until` names, set before the next writer's slot: the off-peak runs at 04:05 and 10:05, the local run at 12:05 and 21:40 and the night at 22:45 UTC. It refuses to start while a night or a drain holds the store, and the next batch carries on where the last stopped, labelling no story twice:

```
dotnet run --project src/EquityBrief.Worker -- label-news --all --until yyyy-MM-ddTHH:mmZ
```

**A story and its label are kept for good, and a label is never overwritten** (see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them). The store refuses to delete either for its age; an answer that could not be read is the one thing removed, by `label-news --ask-again-sentences` alone, so its story is asked again. Pages, the labeller and the AI stock picker read the newest 31 days of them. The Run page says beneath its board since when news is kept, how many stories there are and how much room they take, as the newest night stated it on its `news-pulse` row. A label is kept by the profile that wrote it and the instruction's version, so the local profile's labels stand beside the paid profile's written before the labeller moved to the local model, and nothing is labelled again under the old one; a page draws the label written under the newest instruction, the local model's where one stands. The labeller asks no paid profile and none answers in the local model's place: `EquityBrief:Models:News:Use` names the paid profile whose stored labels `compare-labels` reads, and the labeller reads it for nothing.

**Filling the window at once.** Articles reach the store from the night's one news query, so the labeller's thirty-day window fills over thirty nights. To fill it now, on the operator's word, since it costs about ten weighted calls a day against the day's allowance:

```
dotnet run --project src/EquityBrief.Worker -- news-fill --days 30 --live
```

It makes the same dated query for each of the last days, stores every article naming a member that is not stored already, judged for admissibility as the night judges it, and prints the count a day and the total. `--fixture <folder>` reads a fixture's capture instead, and with neither the source the settings name is used.

**Where to look.** The labeller's rows on the run log sit under one run, `label-news-<instant>`: one `research call: news label, <TICKER> <article>` row per paid call, a retry's named for its round, and `news-labels` last, whose detail names the profile and the model, the names and how many it reached, the labels, from 28.7a the stories not the stock's own, the unreadable answers by cause, the articles refused by admissibility and the ones answered for before, the cost and the month's, and the stop. Each story found not to be the stock's own stands in `news_label` with why, and the marked stories and what each reading of them came to in `news_test_story` and `news_test_run`. The night's own row for the step, `label-news`, says the off-peak run labels its list and nothing else; a labeller that could not start, its key missing or its model not answering, writes a `news-labels` row of its own with `refused` and the reason. The labels are drawn under News on the stock's page, the positive and negative counts beside each row of tonight's list, and the labeller's own line sits in the run page's research and spend region, with its nights counted toward twenty under what else is waiting on a count.

### The read before a buy

The news, the SEC filings and the next results date of every stock an order could buy on a day, read before it buys on the pinned local model and with no paid call (see: An order buys only on a morning its news and filings and next results were read and nothing stops it).

**From 27.2 it stops a buy.** The price checks' own task starts it at 8:30 am in New York on trading days, by the command its three checks run by, `fill-check --word`, which reads the news where it starts before the day's first check (see: The morning read runs at 8:30 am New York time as a fourth start of the price check task). Every order is answered by 9:25 am. Six kinds buy nothing that day and are read again the next morning, until their last day: one whose news, filings or results date could not be read; one whose company has agreed to be bought out, for as long as the deal stands (see: A company that has agreed to be bought out is bought by no order while the deal stands); one whose results are due within 5 trading days; one with bad company news, or a fall of three typical days' moves or more on its own news, still within its 10 trading days, unless from 27.3k its stock has held its price since, closing no more than half a typical day's move under its last close before the news after trading a whole session, which lifts no hold of an investigation, of accounts to be corrected, of a cut or withdrawn forecast or of such a fall (see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own); one whose news is not settled yet, waiting for the shares to trade a whole session since it or for a share sale's SEC filing; and from 27.3j one whose whole industry, or a place or a supply its company depends on, something has hurt since the last close, and from 27.3k since half past eight on the trading day before, until the news has got no worse and its shares have settled, which holds nothing at all where they had settled by the morning that finds it (see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled) (see: The industry's news is read from the previous morning's check on, and an event the stock has settled from holds nothing). One phone message, `News before the open`, names the orders held, those clear again and how many could not be read, and the read's row on the run log says the same. The AI stock picker's orders and its trained partner's are read after the others and held by nothing but a buyout, which ends the order that morning rather than holding it until the next (see: A buyout stops the AI stock picker's buys and those of every account it is compared with). Each of the day's three price checks reads the news again of every stock an order reached its buy price in, for 10 minutes at most, before its row or its message goes out. Every order's line ends on how its index's fund moved over the last trading day and over the last 5, which holds nothing (see: Each order's check before the open tells how its index's fund moved, and holds no order for it).

The first trading day whose 8:30 read is stored is the first it holds a buy on. From then a morning no read answered counts as not read, so the orders of a day the machine was off or asleep through, or whose task was switched off, buy nothing that day.

**Once, after 27.2 merges,** write the question's version with `--pin` and then give the task its 8:30 start with `tools/register-tasks.ps1`, in that order: a read with no version written holds every order as not read. Until the scheduler holds the start, the Run page draws `The news read before the open` as `Not in the scheduler`.

With no option it prints the orders it would read, the last day each may buy on and the day its news is read from, and asks nothing:

```
dotnet run --project src/EquityBrief.Worker -- order-news
```

The question has a version of its own, written by hand once, and again whenever the model, its file, the question or the window moves. With none written, or where one of the four differs from it, the model is asked nothing and every order reads as not read, which at 8:30 am holds each for the day:

```
dotnet run --project src/EquityBrief.Worker -- order-news --pin
```

`--now` reads the day's orders until the close and the next trading day's after it, and its answers hold no buy. `--word` is the morning's own read, whose answers do: it refuses before 8:30 am in New York, reads until 9:25 and answers every order it has not reached by then as not read, and on a day the exchange is closed it asks nothing. Where the task's own start did not come, or left orders unread, run it by hand before 9:25: an order an earlier read of the morning read whole keeps that answer where this one cannot read it, and one started past 9:25 leaves every other order held:

```
dotnet run --project src/EquityBrief.Worker -- order-news --now
dotnet run --project src/EquityBrief.Worker -- order-news --word
```

A read asks the provider 5 weighted calls for each month of news of a stock and one request for the calendar of results, and the SEC what it needs against no allowance. From 27.3j it also asks for the market's stories of each day since the last close, and from 27.3k since half past eight on the trading day before, 5 weighted calls for each thousand of them, and at 8:30 am for the delayed quotes of the stocks its industry's news holds, one weighted call a stock. A later read asks only for what is new. A stock read for the first time has its company's 8-Ks of the last three years that report a deal fetched as well, each once and kept, so the first morning of it takes up to 4 minutes more. Started by hand it waits for the night and the runs that come first, and lets the model and its lock go while it stands aside.

**Every member's company reports,** read for a buyout, since the AI stock picker's paper versions and the random picks it is compared with buy stocks no order names (see: A buyout stops the AI stock picker's buys and those of every account it is compared with). It asks the SEC alone, free, and no model, and holds no strategy's order:

```
dotnet run --project src/EquityBrief.Worker -- order-news --members
dotnet run --project src/EquityBrief.Worker -- order-news --members --word
```

The first prints how many stocks of the three indexes have a number at the SEC to be read by and whether a read has been through them all before, and asks nothing. The second reads them, writes each company found being bought out, or no longer so, to `stock_deal` from the next session that opens, and one row on the run log under the stage `member-deals`. It is run by hand once, on the operator's word, by `tools/remedy.ps1` with `tools/remedies/2026-12-31-every-members-company-reports-read.txt`: that first read takes the reports of three years, about 38 minutes. A run cut short keeps what it read, and the next asks for the rest alone. Once a read has been through every member, each trading morning reads what is new after its orders' own read, in the same start and until 9:50 am at the latest, and until then no morning does. A company whose reports could not be read is named on the row and stands as it was kept.

**Holding one order for the day,** on the operator's word, where the check cleared it and they would not buy (see: The operator's word holds a strategy's order from buying for one day, written beside the morning's answer and never over it). `<stock>` is its ticker, `<index>` `GSPC`, `MID` or `SML`, and `<family>` the strategy as the store names it: `pullback`, `breakout`, `drift`, `improving`, `heavyweight` or `quality`:

```
dotnet run --project src/EquityBrief.Worker -- order-news --hold <stock> --index <index> --strategy <family> --why "<reason>"
dotnet run --project src/EquityBrief.Worker -- order-news --hold <stock> --index <index> --strategy <family> --why "<reason>" --word
```

The first prints the order it found and what its line will say, and writes nothing. The second adds one row to `order_news` beside the morning's answer and one to the run log, changes none that stands and asks nothing of a model or a provider. It is given on a trading day once the read of 8:30 am has answered the order and before that day's night has stored its bars, and refuses otherwise, saying why. It holds that day alone: the next morning reads the order again, and an order still not wanted is held again after that read. On the day the pages that draw the order say "Held back today on your word: " and the reason; the read surface keeps an answer for up to ten minutes.

**A story marked with "Wrong story",** from 28.7a, stops counting for that stock at once on its page, and an order it held is answered again at that day's 10 am or 3 pm check, or by the next morning's read where both have passed (see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question). Nothing is run by hand for it. Each press stands in `news_press`, and the one that takes it back beside it.

**Trying the question,** on the operator's word, before it stops a buy (see: The news question is tried on every paper trade before it stops a buy). It is run over a copy of the store, so a trial writes nothing to the live one: `EquityBrief__DataRoot` names the copy's folder, `EquityBrief__BesideDataRoot` the live one, whose jobs it then waits for and whose lock on the model it shares, and the account's settings file is copied beside the store, since the accounts are worked at its sizes. Its steps, in order, each going on from what the ones before kept:

```
dotnet run --project src/EquityBrief.Worker -- order-news --paper-trades
dotnet run --project src/EquityBrief.Worker -- order-news --paper-trades --fetch --word
dotnet run --project src/EquityBrief.Worker -- order-news --paper-trades --draw
dotnet run --project src/EquityBrief.Worker -- order-news --paper-trades --text <number> --ticker <stock>
dotnet run --project src/EquityBrief.Worker -- order-news --paper-trades --word
dotnet run --project src/EquityBrief.Worker -- order-news --paper-trades --tally --marks <file>
```

The first prints the trades and the waiting orders it would read and what the fetch would still ask, asking nothing. The fetch keeps each stock's stories and filings and asks the model nothing; cut short, it goes on from where it stopped. The draw prints the stories of the hundred trades to be marked, each under its number with its opening, and nothing of the model's; `--text` prints one whole. The marks are a file kept outside the store, a line a story: the stock, the start of the story's number, `bad` or `not`, and why, a tab between each. `--word` then puts every story to the model and answers for every trade as on the morning of its buy. The tally sets the newest version's reading against the marks, or the version `--version <number>` names, and prints both counts by strategy and index and by how many stories a stock had, then every story that stopped a buy and every trade missed, each by its number; `--since yyyy-MM-dd` counts the trades listed from that day, and the orders waiting, apart.

**Bringing its answers to the live store,** on the operator's word, once the question has settled. The report under Paper trading says what was known of each paper trade before its buy, and for the trades bought before the first morning's read that is what the trial read, so its answers are brought over and no trade is read again (see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page). `<folder>` is the copy's own data folder:

```
dotnet run --project src/EquityBrief.Worker -- order-news --answers-from <folder>
dotnet run --project src/EquityBrief.Worker -- order-news --answers-from <folder> --word
```

The first says how many of the copy's newest answers it would add and how many stand here already, and adds nothing. The second adds them, asks the model and the provider nothing, writes no row on the run log and changes no row that stands. It adds none of them, and says why, where the folder holds no store or this one, where the copy holds no reading of the paper trades, where this store has no version of the question or one that asks another question or another model than the copy's did, where any run is writing the store, or where a row already stands for the same trade and reading that says anything else.

**Where to look.** Each run writes one row under the stage `order-news` and its own run, `order-news-<instant>`: which read it was, the orders and stocks, how many could buy, would be held and were the AI stock picker's, how many of the picker's a buyout stopped, how many were not read, stood in a company being bought out, had bad company news, bad news of their industry, news not settled yet or results due, the stories kept and asked and how many were looked at a second and a third time, the version it asked under, how the model's file was checked, and what stopped it. The stories, the model's answers, from 28.7a whose news it said a story was, each company's reports of a deal and each order's answer stand in `order_story`, `order_story_answer`, `order_story_whose`, `order_agreement` and `order_news`, the days each stock's company began being bought out and stopped being so in `stock_deal`, and from 27.3j the market's stories an industry is read by and the model's answers about them in `industry_story` and `industry_story_answer`, all of which nothing is ever deleted from.

### The delayed quote on a name's page

A name's page for tonight, open in the regular session, from 09:30 to 16:00 in New York or to 13:00 on the exchange's early closes, asks for the provider's delayed quote from its own script at most every 5 minutes while it is shown, and draws the newest one stored inside the session in its masthead, its tiles and each band's distance (see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap). The read surface writes the ask to `quote_request` and starts the worker's `quote` verb as a process of its own, from a copy of the worker's build as it starts the drain; an ask inside the interval of the name's newest writes nothing and starts nothing, so two pages open on one name ask once between them. Outside the session, on a page for an earlier night and in the exported file nothing is asked. Once the session has closed, tonight's page draws the session's last quote marked CLOSED with its own time until the night stores the session's close, and the last stored close marked CLOSED after it (see: The masthead marks its price LIVE while the session is open and CLOSED outside it, the session's last quote standing until the bars hold its close). The verb runs by hand the same way, with the name and the instant to answer for:

```
dotnet run --project src/EquityBrief.Worker -- quote --ticker CVX --asked 2026-10-12T14:30:00Z
```

It checks the session and the day's cap of 500 quotes, read as the quotes stored inside the session, asks the provider once, at one weighted call a listing, and stores the price, its own time, the previous close, the change and each band of the name's newest night with its distance at the price in `live_quote`. It prints what it came to: quoted, session closed, cap reached, no price, or failed with why; only quoted stores a row. The quote is delayed 15 to 20 minutes, and the masthead says so with the quote's own time in New York.

**Where to look.** Each run writes one row under the stage `quote` and its own run, `quote-<instant>-<TICKER>`, with its request and its weighted calls. The Run page's research and spend region draws the night's session's quotes against the cap, how long after its own time each was asked by the median and the longest, and the runs by what each came to; the cap is settled there over the first five sessions after the quote job merges (owes: The day's live quotes stay under their cap on the first five sessions).

### The analysts on a stock's chart page

From 20.13 a stock's chart page draws the analysts as Yahoo answers for them: the targets from low to high against the price the page draws, the strong buy to strong sell counts of the months Yahoo files, and each firm's rating action, newest first (see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it). The page's script asks once as the page opens where no answer of the stock's New York day is stored, and the read surface writes the ask to `analyst_request` and starts the worker's `analysts` verb as a process of its own, as it starts the quote job; an ask inside the 10 minutes of the stock's last writes nothing and starts nothing. Until Yahoo answers, the page draws the provider's mean target and the report's rating bars, and once it has, the script draws the answer in their place. The verb runs by hand the same way, with the stock and the instant to answer for:

```
dotnet run --project src/EquityBrief.Worker -- analysts --ticker HPQ --asked 2026-10-23T15:00:00Z
```

It checks the cap of 100 asks of Yahoo a New York day, read as its runs of the day that asked, asks Yahoo's quote summary once, free and keyless, under the cookie and the crumb Yahoo answers first, three requests in all, and stores what Yahoo sent in `analyst_view`. It prints what it came to: answered, cap reached, no analysts, or failed with why; only answered stores a row.

Beside them the page carries a press, *Get analyst ratings*, which asks TipRanks for each analyst's newest rating of the stock with the analyst's record, the calls used and left this month drawn beside it (see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer). Once TipRanks has answered for a stock the press is drawn closed for 15 days with the day it opens again. The read surface refuses the press inside those 15 days, and while the newest count the ratings job read says the month's calls are spent until the count starts again; otherwise it writes the ask and starts the worker's `analyst-ratings` verb, which runs by hand the same way:

```
dotnet run --project src/EquityBrief.Worker -- analyst-ratings --ticker HPQ --asked 2026-10-23T15:00:00Z
```

It asks nothing for a stock TipRanks answered for in the 15 days before; otherwise it asks TipRanks' own count of the month's calls, which spends none, asks nothing more where the calls used reach the limit, and otherwise asks once for the ratings, the one call a press spends, and never asks that call again on a failure. A press that reached no answer starts no wait. It stores the answer in `analyst_rating` and prints answered, waiting, limit reached, no ratings, or failed with why.

**The key and the limit.** The ratings job reads the operator's TipRanks key and the month's calls their subscription allows from the worker's `appsettings.Secrets.json`, under `EquityBrief:Providers:TipRanks:ApiKey` and `EquityBrief:Providers:TipRanks:Limit`; the limit is read from the whole number it opens with, so `100 Calls/Month` reads as 100, and the job holds to the lesser of it and the limit TipRanks' own count states. The key is the one TipRanks' server at `mcp.tipranks.com` answers to, and goes to it alone in each request's header and in no address; every word a failure carries is redacted of it before it reaches a row, the console or the page. A missing key ends the verb with a line naming the setting and asks nothing.

**Where to look.** Each run writes one row under the stage `analysts` or `analyst-ratings` and its own run, `analysts-<instant>-<TICKER>` or `analyst-ratings-<instant>-<TICKER>`, with its requests; a ratings run's detail carries the month's calls as it last read them, used, the limit, when the count starts again and when it was read, which the chart page draws beside the press. Where a run after an ask stores nothing, the chart page says so with the run's own words.

### The entry check's readings

The night reads them after the moves. By hand, it reads the newest night again and replaces that night's rows:

```
dotnet run --project src/EquityBrief.Worker -- entry-readings
dotnet run --project src/EquityBrief.Worker -- split-names
dotnet run --project src/EquityBrief.Worker -- label-news --ask-again-sentences
```

### The late bars' ask

A member the night's day file carried nothing for is asked for at the end of the fetch with a request of its own and once more first in the off-peak run, at most 20 asks a night across the two, so nothing needs doing by hand; by hand it asks what the first off-peak run after the night would, and nothing where that run has asked or the night has not finished:

```
dotnet run --project src/EquityBrief.Worker -- late-bars --live
```

**Where to look.** The run page lists each ask of the night with its time and answer, and each stock's page says when its bar arrived and, where it arrived in the off-peak run, what it would have qualified under. The step's row sits under the night's run at the fetch and under `late-bars-<instant>` in the off-peak run, named by each stock. Over a week the count is `SELECT session_date, ticker, stage, outcome FROM late_bar_ask` read from the store (see: A member missing from the night's day file is asked for with its own request at the end of the fetch and once more in the off-peak run, at most 20 asks a night).

### The ratings refresh

From 21.6 the off-peak run asks Yahoo for the analysts of the members the analyst job has never asked about, and then of those it asked longest ago, after the labeller and never in the night, so the ledger's rating actions hold every member's history from about nineteen days after the first run and refresh in turn after (see: The ratings refresh asks Yahoo for the members whose stored answer is oldest or none after the labeller, under the chart page's daily cap less the page's reserve). It runs by hand the same way, with nothing more to say:

```
dotnet run --project src/EquityBrief.Worker -- analysts-refresh
```

It reads the members of the three indices on the newest stored session, each by its newest ask that reached Yahoo whatever it came to, and hands each in turn to the analyst job, which asks and stores as a chart page's ask does, two seconds between asks. It asks only while the New York day's asks of Yahoo, the chart page's among them, stand under 80, the job's cap of 100 less 20 left for chart pages opened later that day, and stops there, once every member is asked, or after three failed asks in a row, which reads as Yahoo refusing the run. It prints the members, the asks and what they came to and why it stopped, and exits non-zero only where Yahoo refused.

**Where to look.** Each run writes one row under the stage `analysts-refresh` and its own run, `analysts-refresh-<instant>`, its detail naming each stock asked and what it came to, beside the analyst job's own row for each ask. The Run page counts the refresh's runs against the five its cap was read on, with the asks they made, the failed among them and the stocks holding an answer (see: The ratings refresh's cap is settled at 100 asks a New York day on the operator's word, 80 for the refresh and 20 for the chart page).

### FINRA's short interest

From 21.6 the off-peak run reads FINRA's consolidated short interest after the ratings refresh: the settlements since the newest the store holds, each asked for every stock the three indices held on or after it, 500 symbols a request, free and keyless, each report kept with the day FINRA published it, the seventh business day after the settlement (see: FINRA's short interest is read once a settlement after the labeller, and its history once by hand). Its history is read once by hand, from FINRA's first settlement of 2017-12-29, about 5 requests a settlement over about 215 settlements, in about twenty minutes, after the migration that creates its store and when no night is running:

```
dotnet run --project src/EquityBrief.Worker -- short-interest --history
```

Without `--history` it reads the newest settlements as the off-peak run does, and with no settlement stored the last 45 days. It prints a line a settlement with the stocks asked and answered, and a last line with the settlements read, the asks, the reports stored, the stocks FINRA answered nothing for and the requests; a refusal ends it with what it stored kept, naming FINRA's words, and the next run asks again from the newest settlement held.

**Where to look.** Each run writes one row under the stage `short-interest` and its own run, `short-interest-<instant>` or `short-interest-history-<instant>`. The Ledger page says beneath which readings go with winners the first settlement the store holds.

### The members' company names

On the operator's answer of 2026-11-17 the off-peak run asks the provider's list of the US exchanges' symbols after the short interest, one request at a weight of one inside the subscription, once a week: a run within seven days of the list's last read asks nothing. It keeps each company name the list spells for every stock the three indices hold that day, the newest read standing, and every page and card names a member's company by it (see: A member's company is named as the provider's symbol list spells it, read once a week outside the night). To read it by hand, when no night is running:

```
dotnet run --project src/EquityBrief.Worker -- names
```

It prints one line: the members named, those the list names none of with their codes, and the requests; inside the week it says when it last read the list and asks nothing. A refusal keeps every name the store held.

**Where to look.** Each run writes one row under the stage `names` and its own run, `names-<instant>`. The Run page lists the members the list names none of, each drawn by the name its index's file holds in title case, and says so where the list has never been read.

### Exporting one name's report

The name page carries a link, *Export this report as a file*, and the browser saves what it answers wherever the operator chooses. The read surface answers the same file at `/exports/name/<TICKER>`, which is the address the link asks for.

The file is the name page's own region, drawn by the same code from the same store, in a document that needs nothing else to be read: its styles are inline, it fetches nothing, every disclosure is open, and a link to another of the application's pages is kept as its words. It opens in the light palette whatever the machine prefers, and its one script switches it to the dark palette and back at the press beside its opening line; every figure draws with scripts off (see: A single report is exported as one self-contained file in the page's design, opening light with a dark toggle and stamped with the price it was exported at). Its masthead's price is the one the page drew at the export, the delayed quote stored inside the session where one is, marked "at export" rather than live, and the last close outside it, and its opening line states the instant it was exported at in New York's time. It leaves out the research controls and the pause, which are the application asking the operator something rather than part of the report. It is named for the name and the newest session its figures are from, `EquityBrief-KEYS-2026-09-08.html`, so two exports on different nights are two files, and its opening line states that session. Nothing is written to the store by an export.

### The read-only copy on Cloudflare Pages

The copy is the site's own screens saved as files and drawn plain, for friends to browse and read the written reports without reaching this machine, its store, any action or the method (see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one). It holds the newest night's Home, Tonight, Paper trading, the reports index and the universe list on each index; a chart page for every stock Home, Tonight or Paper trading links; and a stock page for each of those and for every stock with a written report, with each earlier dated version of a report listed on its page. From the correction of 2026-11-26 it also holds each of tonight's plans Home or Tonight links and Paper trading's "Last 5 trading days" tab. It holds no Loop page, Ledger, Run page, queue, watch list or account page, every control is taken out, and a link to anything it does not hold keeps its words and its look with its link taken away (see: The read-only copy draws each page as the app draws it, and a link it does not hold keeps its element). Its bar holds the index menu and the search, over the stocks whose pages the copy holds and read from no server, and no status light (see: The index menu and the search stand in the bar on every page, a stock's page showing its own index). Before the report's check the read surface lays Home and Tonight out in Chrome or Edge, whichever the machine has, beside the app's own pages at 1440 and a true 390, and names each page that stands apart from the app's as a reason the upload is refused. From 22.17 no page draws a version, a variant or a setting: a pick's card is its sentence and its prices, paper trading each family's live account alone, the universe list each stock's name, sector, price, move on the day and whether it is a pick tonight, and a stock's page carries no part of how the rules read it. Every page names itself a read-only copy, carries the banner *A read-only copy as of the night of dd mmm yyyy. Paper trading only; nothing here is advice.* and the robots meta refusing search, and the copy carries a `robots.txt` refusing every crawler. It is written to `data/site`, and its report to `data/site-report.txt` beside it, never inside it.

```powershell
tools/publish-site.ps1 --check     # what a run would build and run; runs nothing
tools/publish-site.ps1             # write the copy and its report, and upload nothing
tools/publish-site.ps1 --upload    # write it, and upload it once its report refuses nothing
```

On macOS the same is `tools/publish-site`. It builds main's own commit as the off-peak run does, reusing the copy a night built and building the read surface into it beside the worker, and runs the worker's `publish-site` verb, which starts that read surface with the same verb to write every screen. The worker's `publish-site` run by hand from a build is the same verb with the same flag. It asks no provider and calls no model, reads the store and writes nothing to it, and is no step of the night; it can run while the night or a drain writes, though the copy then holds what the store held as it was read, which is why the scheduled run waits for the off-peak run to finish.

**The settings.** The upload reads `EquityBrief:Providers:CloudFlare:API_TOKEN` and `EquityBrief:Providers:CloudFlare:ACCOUNT_ID` from the worker's `appsettings.Secrets.json`. The token needs the account's Cloudflare Pages edit permission and nothing else. It goes to Cloudflare's API in a request header alone, and no line the verb prints, no log and no file of the copy carries it or the account; the report searches every file for both, as it searches for every other value the secrets file holds. Without either, `--upload` says which is not set and uploads nothing. The copy goes to the Pages project `equitybrief`, made on the first upload where it does not exist, with `main` its production branch; no upload names `premarketdesk`, the operator's other site, and one that did would be refused before any request.

**The first run is by hand and uploads nothing.** Run `tools/publish-site.ps1` and read `data/site-report.txt`: the read surface's own lines with each index's reports and their versions, the file count and size and each page's size against the host's 25 MB a file and 20,000 files, every form, address of the surface, data attribute and script left in any file, the other sites linked by host, and every refusal, each naming its file. It refuses the upload for any form, any address a press or a fetch is sent to, the page's press header, a script loaded from anywhere or one asking another site, any value of the secrets file, any absolute path of this machine, and the account's settings by their names and, where `account.json` holds settings other than the example every page draws without them, their size. From 22.17 it refuses it too where the read surface's lines name a leak of the method, each by its file and its text: a route to the Loop or the Ledger, the name of a rule, version or variant the register holds, a live rule's setting in its registration's words, a version's label, a settings line, or "floor of" or "at or above" outside a report's written prose. Read it, open `data/site/index.html` through a local server if you want to see it, and only then run `tools/publish-site.ps1 --upload`, which prints the deployment's address.

**Scheduling it.** Once the first report has been read, at 1:50 am in New York from Monday to Saturday, so Friday's night is uploaded on Saturday, waiting while the off-peak run is still running so the copy carries the reports its drain wrote, its output kept as every job's is, and stopped at five hours so it never runs into the off-peak run at 10:05. It is registered disabled, and enabled once the operator has read the first hand run's report:

```powershell
$root    = 'E:\Stock Analysis  Tool Ideas\EquityBrief'
$action  = New-ScheduledTaskAction -Execute 'powershell.exe' `
             -Argument "-NoProfile -ExecutionPolicy Bypass -Command `"while ((Get-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief offpeak').State -eq 'Running') { Start-Sleep -Seconds 60 }; & '$root\tools\scheduled.ps1' publish-site --upload`"" `
             -WorkingDirectory $root
$at      = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Monday, Tuesday, Wednesday, Thursday, Friday, Saturday -At 12:50am
$at.StartBoundary = '2026-10-29T05:50:00Z'
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable `
             -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
             -ExecutionTimeLimit (New-TimeSpan -Hours 5)
Register-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief publish' -Action $action -Trigger $at -Settings $settings
Disable-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief publish'
# once the first report has been read:
Enable-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief publish'
```

On macOS a job at ten to every hour runs at 06 UTC alone and waits while the off-peak worker runs: `h="$(date -u +%H)"; [ "$h" = 06 ] || exit 0; while pgrep -f 'EquityBrief.Worker.dll (label-news|drain)' >/dev/null; do sleep 60; done; exec "$HOME/EquityBrief/tools/scheduled" publish-site --upload`, in a plist laid out as the off-peak run's is.

**Letting friends in with Cloudflare Access.** The first upload makes the site public at the address it prints, `equitybrief.pages.dev` or one Cloudflare chose near it. Access puts an email check in front of every file, free for up to 50 people, and nothing in the copy changes for it:

1. In the Cloudflare dashboard open **Zero Trust**. The first time, choose a team name and the Free plan.
2. Go to **Access**, then **Applications**, then **Add an application**, and choose **Self-hosted**.
3. Name it *EquityBrief copy*, choose a session length, a week for instance, and add two application domains: the address the upload printed, as `equitybrief.pages.dev`, and the same with `*.` before it, as `*.equitybrief.pages.dev`, which covers each deployment's own address.
4. Add a policy named *Friends*: action **Allow**, include **Emails**, and type each friend's email and your own.
5. Under the login methods leave **One-time PIN** on, so a friend opening the site types their email and is sent a code; nothing else is needed on their side.
6. Save, then open the address in a private window: it asks for an email, a listed email receives a code and gets in, and an email not listed receives nothing.
7. To let a friend in or take one out later, edit the *Friends* policy's emails; the copy itself is untouched.

**Stopping it.** `Disable-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief publish'` stops the nightly upload, and the site keeps its last copy. Deleting the `equitybrief` project in the dashboard's **Workers & Pages** takes the site down; it is never `premarketdesk`.

### Reading the report page's rules over every name

The read surface draws every member's page of an index as tonight's page draws it and reads each report page rule back off each one, at `/proof/report-pages` for the S&P 500, `/proof/report-pages?index=MID` and `?index=SML` for the S&P 400 and 600, and with `&format=json` the same answers as JSON. Each rule is counted passed, failed, open and unexamined over the pages, with the pages it failed on and the pages it is open on; a rule a page cannot meet yet for want of a figure the store does not hold, a results release whose segment table no reading has read, stands open, and a rule that cannot be read on a page, its region not drawn there or nothing on it the rule reads, is unexamined there; neither is ever counted as a pass (see: Every report page rule is held over every name's drawn page and each page's answer reported with the pages each rule failed or left open on). Beneath the rules it lists every page waiting on its newest quarter with the night the provider is next asked, the day the filing is expected and due and the day the page is expected to draw it; every held trade with the reward to risk its plan was struck at beside the one at its fill and how many filled under 1; and every peer group proposed for your approval. It writes nothing and asks no provider and no model, and it draws every page of the index in turn, so it takes as long as opening each one would: run it from a browser or keep its two answers beside each other:

```
curl -s http://localhost:5152/proof/report-pages > artifacts/report-proof.html
curl -s "http://localhost:5152/proof/report-pages?format=json" > artifacts/report-proof.json
```

### Reading every count of trades against the one function

The read surface draws Home, Tonight and paper trading for each index, and the Run page for the S&P 500, and reads each count of trades back off the words at `/proof/counts`, holding it to the one function for the group it names. Each rule answers pass, fail with the two figures, or unexamined where the page draws no such count, which is never a pass. It writes nothing and asks no provider and no model, and takes under a minute (see: Every count of trades names its group and one function works the four groups):

```
curl -s http://localhost:5152/proof/counts > artifacts/counts-proof.html
```

### Reading the pages against each other

The picks proof also reads each strategy's figures off Accounts, its own page, Home, "Is each strategy worth running?", Orders, Plans, Closed trades and the Run page as they are drawn, and holds each to the others: its trades, open, closed and waiting; the day it counts from; its money, its free cash and what its waiting orders would cost; its return; its fund; and both comparisons with that fund. It reads the shares of every order the same way. Two pages that differ are named with what each says, as in "Bounce in an uptrend on the S&P 400, trades in all: Accounts, its own page, Home and "Is each strategy worth running?" say 22; the Run page says 23.", and so is a page that leaves out a figure it draws every night. From 27.3h it also adds up every total Accounts, "Is each strategy worth running?" and the other pages draw of the strategies together: a count and the whole account against the fund to the unit, any other money within the rounding of its rows, a total its rows do not come to named as in "The strategies together on the S&P 400, its whole account against the fund: the total on Accounts says -$1,096, and its rows come to +$1,265." (see: The total of what the accounts made over their fund is the sum of the rows above it, on every page). Each counts as a mismatch, so the night's proof fails, its phone message says "After last night's run, the pages did not count the same:" and Home and the Run page draw the banner (see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference). It runs with the picks proof each night and needs no command. To read the pages of all three indexes against each other as they stand now, ask for the proof fresh, which draws every page it reads and writes nothing:

```
curl -s "http://localhost:5152/proof/picks?fresh=1" > artifacts/picks-proof.html
```

### Auditing every account

The worker's `account-audit` replays every account on the three indices from its first day, each rule's and book's account, each variant, each earlier revision and each of the AI stock picker's accounts, and holds every order and buy to each sizing and gate rule from the day it began. It prints one line a breach, the account, the stock, the day, the rule with the day it began and the amount, then the count, and exits 1 where it found any. It reads the store, writes nothing to it or to the data root, and asks no provider and no model. Run it from main's Release build while no writer runs, as of the newest night or of a night named (see: Every account is audited from its first day against each sizing and gate rule from the day it began, and a new breach fails the night's proof):

```
dotnet run --project src/EquityBrief.Worker -c Release -- account-audit
dotnet run --project src/EquityBrief.Worker -c Release -- account-audit --night 2026-12-04
```

Each night the picks proof runs the same audit once the order changes are written, keeps the night's list as `account-audit.txt` under the data root, and fails on each breach the list it kept the night before did not hold. The file is read by the next night's proof alone, and removing it makes that night fail on every breach dated on it, never on an older one.

The audit also walks each plan trade and each AI stock picker trade over its stock's stored prices as traded and names a breach where the first session crossing its price is not the one the account acted on, a buy on the session's low and a stop or take-profit on the close sold at the next open; and it holds each line of the night's order changes saying the bars did not act where a check read the price reached to one of the walk's four reasons, a breach where it names none. After the breaches it prints one `explained` line for each such line it found a reason for, naming the account, the stock, the night and the reason (see: The account audit holds each order and trade to the first session its prices as traded cross its price, and each line saying the bars did not act names one of the walk's four reasons).

### Reading the chart check

The night reads every member's chart in its chart averages step and writes what it finds. The Run page's chart-check row is partial where a flag is new since the night before and names up to 20 of them; the read surface lists every finding of the newest night at `/proof/charts`, those new since the night before first, each stock linking to its chart. It writes nothing and asks no provider and no model. A flag is a question rather than a stop: no rule reads it, and a stock whose year the provider answers differently is refetched by a remedy on the operator's word (see: The chart check reads every member's chart after the bars land and asks nothing of the network, and lists what it finds the morning it appears).

```
curl -s http://localhost:5152/proof/charts > artifacts/chart-proof.html
```

### Measuring what reading the quarters from their filings moves

From 23.10's second part the rules read each quarter from its filing as first filed and otherwise from its results release, from the moment the SEC made it public, and no longer the provider's own figures, so a pick may move where a quarter's filing or release says other than the provider did. The `quarters-moved` verb reads the store read-only, writes nothing and asks no provider and no model. For each night of the S&P 400 and 600 from the date given it redraws each index's lists from the parts the night stored, with the profit and the cover read again as the rules now read them, and for the S&P 500 it reads each night's pullback order and families with the states read again; it prints for each night whose picks move the picks removed and added and how many members' parts changed, a total for each index, and the profit, the cover and the state of EW, OHI, SBRA and LTC on 2026-11-05 as stored and as read now (see: The rules read each quarter from its filing and then its release from the moment the SEC made it public, and the cover from the four newest quarters stating interest):

```
dotnet run --project src/EquityBrief.Worker -- quarters-moved --from 2026-11-01
```

### Setting a stock's industry in place of the provider's

The valuation's peers and the page's group read the industry the provider files for a stock, labelled as the provider's classification. An industry set for a stock in the read surface's own settings stands in its place, one entry a ticker under `EquityBrief:IndustryOverrides`, in `src/EquityBrief.Api/appsettings.json` or as an environment variable, `EquityBrief__IndustryOverrides__ROP=Software`; the page then labels its group as set for the stock in place of the provider's. ROP's is set to Software in that file, on your approval. A page whose company's own clean segment table, its release's revenue lines or its filing's segments summing to its revenue, puts more than half the quarter's revenue in a business its group names nothing of says so beside the group either way (see: A stock's industry group is checked against the company's own segments and revenue lines and not its description), and the page's sources and each written section's are held to the company and the industry the page reads it under, an override's where one is set (see: Every written section's sources and the page's are held to documents naming the company or its industry in their whole text). The report page proof, `/proof/report-pages`, lists every such page under "Peer groups to approve" with the group proposed from those lines; it sets nothing, and an override goes in only once you approve one. The setting is read as the read surface starts, so restart it after changing one; no rule, pick or scorecard reads it.

### Counting the swing filter's shape

```
dotnet run --project src/EquityBrief.Worker -- filter-counts
dotnet run --project src/EquityBrief.Worker -- filter-counts --year
```

`filter-counts` prints, for every night the store keeps bands, trends and plans for, how many members pass each of the swing filter's five gates in order with what each removed, each gate alone, each gate relaxed with every other held, and the pullbacks among them, under six settings: the market gate at 45% and at 50%, each with the trade gate read from the ladder's first tranche, from the swing trade at the nearest bands and from the swing trade clear of the noise. `--year` adds every session of the stored year on which breadth can be read, replaying the bands, the trend and the plan as of each session through the same functions the night calls, and says how many sessions it left out and how closely the replay reproduces what the store kept. It opens the store read-only and writes nothing, reads no outcome, and runs in under a minute; it is safe beside a night but reads the store as it stands, so a count taken while a night writes may land on half a night. It is what the operator rules the filter's starting settings from (see: The swing filter's starting settings are ruled from shape counts before tonight's list switches to it).

### Opening the swing filter's version, and a shape proposal's moves approved or the proposal rejected

The filter's settings move through this command, run by the operator from the repository root, and from 17.14 through a shape move approved on the Loop page, which the night opens as the next version (see: The shape clock proposes moves tested like any proposal, and an approved move opens the next filter version restarting the live filter's record). Until a version is open the filter runs on section 17's proposed values and no night counts toward the shape clock's sixty.

**The first version** is opened on the settings the operator rules from the counts, naming each setting that differs from section 17's proposed value, the trade gate's reading, and the evidence:

```
dotnet run --project src/EquityBrief.Worker -- shape --settings strengthFloor=0.6,rewardToRiskFloor=1.5 --trade swing --evidence "the ruling of the day, from filter-counts over the stored year"
```

The operator's ruling of 2026-09-25 opened version 1 with:

```
dotnet run --project src/EquityBrief.Worker -- shape --settings strengthFloor=0.5,depthLow=1,depthHigh=5,dryUpCeiling=1.5,stopLow=0.5,stopHigh=4,rewardToRiskFloor=1.5,arrivalSessions=3 --trade swing --evidence "the operator's ruling of 2026-09-25 on 12.2's counts and the re-measure under the three-session arrival window"
```

The operator's second ruling of 2026-09-25 opened version 2 at a 45% market floor, every other setting version 1's, run at 14:04:07Z (see: Version 2 of the swing filter lowers the market floor to 45% before the list's first live night, and nothing else moves):

```
dotnet run --project src/EquityBrief.Worker -- shape --settings breadthFloor=0.45 --evidence "the operator's ruling of 2026-09-25: the market floor at 45%, from version 1 replayed over the 53 stored sessions, which listed a median of 3 names a night and none on 5 at 45%, and none on 7 at 50%, the two differing only on 2026-09-23 and 2026-09-24, the only sessions breadth fell below 50%"
```

**A rule correction** taken before the family's first scored night moves the plan the trade gate reads without counting as an acceptance (see: A rule correction taken before the family's first scored night opens a filter version and registers the family again at one instant, and is no shape acceptance). The operator's ruling of 2026-09-26 moves it to section 10's plan for the swing trade, opening version 3 with every other setting version 2's, run before the night of 2026-09-28 (see: The swing filter's trade gate reads section 10's plan for the swing trade, and the plan at the nearest bands is the variant in the reward to risk variant's place):

```
dotnet run --project src/EquityBrief.Worker -- shape --rule-correction --trade clear --restarts 0 --evidence "the operator's ruling of 2026-09-26: the live trade gate reads section 10's plan for the swing trade, and the plan at the nearest bands is the variant in the reward to risk variant's place, a rule correction taken before the family's first scored night"
```

It closes the open version and opens the next with the plan named and every other setting as it stood, retires every standing swing family candidate and registers the family the code writes for the new version at the same instant, and states the non-empty blocks the live filter's clock has run, which it restarts. It is refused with nothing changed where no version is open, where the version already reads the plan named, where no live filter candidate stands, and without `--restarts` or at any other count. A merge that moves the evaluators' pins leaves the six standing candidates on a version the code no longer carries, so a night run after it and before this command marks the swing filter's step failed naming them, evaluates none of them, and still draws its list on the open version's plan; run it after the merge, when no night is running.

A rule correction that names no plan moves no setting and opens the next version with every setting as the open one held it, written as the code now writes a version's settings. The operator's ruling of 2026-09-26 removes breakouts, so the base's tightness and the breakout's volume drop out of the settings, and it moves a stop inside a support band to that band's low edge; both change the gates' code and move the evaluators' pins, and they land in one change with the night's deadline at an hour and the pin that reads past comments (see: The swing filter reads pullbacks alone, and a breakout returns only as a registered candidate built from its measured record). Run after that merge, stating the blocks the live filter has run, with the ladder windows closed and opened again beside it as the section on ladder rule versions says:

```
dotnet run --project src/EquityBrief.Worker -- shape --rule-correction --restarts 0 --evidence "the operator's ruling of 2026-09-26: the filter reads pullbacks alone and a stop inside a support band moves to that band's low edge, landing with the night's deadline at an hour and the pin that reads past comments in one change and one remedy"
```

It is refused where the open version's settings are already written as the code writes them, since it would then change nothing.

**The pullback's freeze** opens its base as the next version: the open version's settings with the reward-to-risk floor at 2, retiring every standing swing family candidate and registering the family's eight for the new version at the same instant, among them the pullback in the top 3 sectors, top quarter of each, stating the non-empty blocks the live filter's clock has run and counting as no acceptance (see: The pullback's freeze opens its base as the next filter version and registers the swing family again at one instant). The operator's rulings of 2026-10-02 freeze it with 13.9, which moves every swing family evaluator's version, so run it after that merge and before the night, when no night is running, first of 13.9's commands; it is the remedy's first step:

```
dotnet run --project src/EquityBrief.Worker -- shape --freeze --restarts 0 --evidence "the operator's rulings of 2026-10-02: the pullback freezes at its base with the reward-to-risk floor raised to 2, the sector leaders registered beside it as its eighth rule"
```

It is taken once: a version the freeze opened refuses a second, as it refuses with nothing changed where no version is open, where no live filter candidate stands, and without `--restarts` or at any other count.

The settings are `breadthFloor`, `strengthFloor`, `depthLow`, `depthHigh`, `dryUpCeiling`, `rewardToRiskFloor`, `stopLow`, `stopHigh`, `earningsWindowSessions` and `arrivalSessions`, and `--trade` takes `ladder`, `swing` or `clear`; every setting not named keeps the open version's value, or section 17's where none is open. It closes the open version and opens the next, named 1, 2 and so on in the order opened. A setting the filter does not hold, a value that is not a finite number, a range whose low end sits above its high and settings the open version already holds are each refused with nothing changed.

**A shape proposal** is written by the night once sixty ordinary nights are stored under the open version, and the run page's Calibration region draws it with each gate's setting held and proposed and, beside it, the non-empty blocks approving one of its moves restarts. From 17.14 the command accepts no proposal: each of its moves is a proposal of the next tester run on the S&P 500, tested on years it never saw against the filter as it stands, and put to you on the Loop page beside the filter's own test years (see: The shape clock proposes moves tested like any proposal, and an approved move opens the next filter version restarting the live filter's record). Approve a move there, and the next night, at the start of the swing filter's step, opens the next version with the move made and, once the live filter's candidate stands registered, retires it and registers the family under the new version in the same write, stating the blocks the page drew. `shape --accept` is refused, saying so. A proposal is still rejected here with its reason:

```
dotnet run --project src/EquityBrief.Worker -- shape --reject 1 --reason "the window held the index's quarterly rebalance"
```

A rejection writes the reason on the proposal's row and changes nothing else, so its moves are tested no more, and the next proposal for the version waits on sixty more ordinary nights. Settings you rule with `--settings` still open a version as a ruling: once the live filter's candidate stands registered it retires it and registers the settings in the same write, the first such acceptance stating nothing more, and every later one must state the blocks the run page draws, and is refused with nothing changed without them or at any other count:

```
dotnet run --project src/EquityBrief.Worker -- shape --settings dryUpCeiling=1.25 --restarts 3 --evidence "the ruling of the day"
```

Each attempt, refused or not, is one row on the run log under `shape` and a run id beginning `shape-`, and an acceptance that retires and registers adds the registrar's own row under the same run id.

### Replaying the swing filter's results for the sessions before its first stored night

A pullback's trigger arrives where it first fired within the arrival window, read off the stored results of the sessions before the night. The sessions before the filter's first stored night hold none, so on its first nights every pullback fails its trigger for want of them. Replay them, then run the newest night again so it reads them:

```
dotnet run --project src/EquityBrief.Worker -- filter-history --from 2026-09-21 --through 2026-09-23
tools/nightly.ps1 --session 2026-09-24
```

Each session is replayed under the open version's settings and stored under the version `replayed`, which the trigger's arrival reads and no clock, page or scored setup does (see: The swing filter's results are replayed for the sessions before its first stored night for the trigger's arrival alone, and removed once no night can read them). A session already holding results, the night's own session and a range holding no session are each refused with nothing written. Each run is one row on the run log under `filter history` and a run id beginning `filter-history-`, which the run page draws as run by hand. Run it when no night is running.

Once no night can read them, take the replayed results out. On the operator's store that is any time after the night of 2026-09-29 has finished:

```
dotnet run --project src/EquityBrief.Worker -- filter-history --remove --from 2026-09-21 --through 2026-09-23
```

It removes the replayed results of the sessions named and nothing else, a night's own results staying, and prints and writes on the run log each session it removed with its count and the names among them that passed, under `filter history removal` and a run id beginning `filter-history-`. A session a night can still read is refused whole, naming it: the trigger's arrival reads each member's sessions before the night as far back as the open version's window or a standing candidate's reaches, three on version 2, so each member's newest four bars are kept, which covers both the night after the newest session the store holds and the newest night run again. A range holding no replayed result is refused too, and a refusal writes nothing. Run it when no night is running.

### Pulling history before the store's year

The store keeps a year of bars, and a session can be read only once two hundred sessions stand before it, so a replay over the store alone reaches about fifty sessions. The history pull stores older history apart from the store's own bars, for a measurement to read, and nothing a night runs reads it but the chart averages step, for the chart's averages, each stock's typical earnings move and its long view before the store's year (see: The history pulled before the store's year sits apart from its bars under the pull that wrote it, read for the name and chart pages' figures alone and removed whole by that pull):

```
dotnet run --project src/EquityBrief.Worker -- history-pull --from 2018-01-01 --live
```

It asks every name the index held on any session from that date to tonight, the members that have left since among them, for its daily bars over the whole span, one request a name, and the earnings calendar once for each calendar month of the span, and stores what comes back in `pulled_bar` and `pulled_earnings`, every row carrying the pull's run id, which begins `history-pull-` and is printed first. A pull from 2018 asks about seven hundred names and about a hundred months, so it costs about eight hundred weighted calls. A name the provider does not answer, and a session one name misses where at least half the names spanning it hold it, are each named on its run log row and printed, and a day fewer than half hold is counted apart as no one's missing session and named on the row. Run it when no night is running.

The earnings surprises the sweep's earnings beat condition reads are pulled apart, over the same span, by the same verb (see: The surprises pulled before the store's year sit beside the pulled prints and are read by no night):

```
dotnet run --project src/EquityBrief.Worker -- history-pull --surprises --from 2018-01-01 --live
```

It asks the earnings calendar once a calendar month of the span, about a hundred requests at a weight of one from 2018, and stores each print of a name the index held over the span in `pulled_surprise` with the figures as filed and the provider's surprise where the print carries one, every row carrying the pull's run id. Run it before a sweep whose report should read the surprises back to 2018; a sweep run without it reads the calendar's own year and says so.

The index's and the VIX's daily series, which the ideas' run's market switches read, are pulled apart by the same verb (see: The index's and the VIX's daily series are pulled beside the pulled bars, marked by their pull and read by no night):

```
dotnet run --project src/EquityBrief.Worker -- history-pull --market --from 2018-01-01 --live
```

It asks the provider's historical endpoint once for each, `GSPC` and `VIX` under its index exchange, two requests at a weight of one whatever the span, and stores every session sent in `pulled_market_bar`, every row carrying the pull's run id. It prints each series' sessions with the first and the last. A series the provider refuses stores nothing, is named, and the command exits with a failure. Run it when no night is running.

Each company of the history, its splits, the sector funds and each filer's revenue as first filed, which the sector heavyweights and the context checks are measured over, are pulled apart by the same verb, in this order (see: The pulls behind the heavyweights and the context checks store into tables of their own, and no night reads them but the share check's splits):

```
dotnet run --project src/EquityBrief.Worker -- history-pull --companies --from 2018-01-01 --live
dotnet run --project src/EquityBrief.Worker -- history-pull --splits --from 2018-01-01 --live
dotnet run --project src/EquityBrief.Worker -- history-pull --sector-etfs --from 2018-01-01 --live
dotnet run --project src/EquityBrief.Worker -- history-pull --revenue --live
```

The companies pull asks the fundamentals endpoint once for every name the index held over the span, about seven hundred names at its weight of ten, so about seven thousand weighted calls, and stores each answered name's filer, GICS sector and delisting in `pulled_company`, its quarterly share counts with the days their balance sheets were filed in `pulled_shares`, and from 15.2 each quarter's net income, operating income and interest expense with the day its income statement was filed in `pulled_income`, from the same answer at no request of its own. It prints the names it could not get with why, the companies filing no sector, no count with its date, no CIK or no dated income statement, the statements carrying no filing date, and how many of the fourteen members GICS moved after the close of 2023-03-17 the provider files in the sector they moved to, naming any it does not. The splits pull asks each of the same names for its splits, about seven hundred requests at a weight of one, into `pulled_split`, and prints how many of the splits are plain and how many a spin-off's or a merger's adjustment the provider files as a split. The sector funds pull asks for the eleven funds' daily series, eleven requests, into `pulled_market_bar` beside the index's and the VIX's, and exits with a failure where a fund is refused, as the market pull does. The revenue pull reads the filers the companies pull stored, so it is run after it and takes no date, and asks the SEC's archive once a filer for its whole facts, about seven hundred requests that cost nothing against the allowance, a tenth of a second apart, which took six and a half minutes for 670 filers on 2026-10-04; it prints each concept's filers and figures and names the filers stating under none of them. The archive asks for a contact in the request, which the worker reads from `EquityBrief:Providers:SecEdgar:Contact` as a research pass does. A name, fund or filer not served is named and the rest stored. Run them when no night is running.

**The S&P 400's and 600's companies are pulled again for their income, from 15.2.** The profit gate and the coverage their rules and sweeps read sum each company's quarters as filed, which the companies pull stores from 15.2 on. Pulled before it, those companies hold no income, so the remedy of 15.2 runs the companies pull again for each index, about a thousand names at a weight of ten, about ten thousand weighted calls of the day's hundred thousand, after `tools/migrate.ps1` creates migration 62's table; a second pull keeps every row an earlier pull holds and adds the quarters of income:

```
dotnet run --project src/EquityBrief.Worker -- history-pull --companies --from 2018-01-01 --index MID --live
dotnet run --project src/EquityBrief.Worker -- history-pull --companies --from 2018-01-01 --index SML --live
```

Today's members of the S&P 400 and the S&P 600, which the wider universe's first test reads, are pulled by the same verb, one index a command, and every other pull given that index asks for those members' names (see: A wider universe is tested first on today's members, and widened only where a family's edge improves even so and holds on membership as it stood):

```
dotnet run --project src/EquityBrief.Worker -- history-pull --members --index MID --live
dotnet run --project src/EquityBrief.Worker -- history-pull --members --index SML --live
dotnet run --project src/EquityBrief.Worker -- history-pull --from 2018-01-01 --index MID --live
dotnet run --project src/EquityBrief.Worker -- history-pull --from 2018-01-01 --index SML --live
dotnet run --project src/EquityBrief.Worker -- history-pull --surprises --from 2018-01-01 --index MID --live
dotnet run --project src/EquityBrief.Worker -- history-pull --surprises --from 2018-01-01 --index SML --live
dotnet run --project src/EquityBrief.Worker -- history-pull --splits --from 2018-01-01 --index MID --live
dotnet run --project src/EquityBrief.Worker -- history-pull --splits --from 2018-01-01 --index SML --live
```

A members pull asks the index's fundamentals once, at a weight of ten, and stores each member its answer lists today in `pulled_member`; the answer carries no span of membership, so these are survivors alone, and an answer it cannot read stores nothing and fails the command with its row saying why. The bars pull then asks each member once at a weight of one, about a thousand requests for the two, and the calendar once a calendar month of the span, as it does for the S&P 500's names, the surprises pull asks the calendar the same way and the splits pull each member once, so the eight lines cost about two thousand five hundred weighted calls of the day's hundred thousand. A name already pulled for the S&P 500's history keeps the rows that pull wrote, and from migration 111 a bars pull stores its own beside them, every reader reading the newest pull. A name not served is named and the rest stored. Run them when no night is running.

**Membership as it stood, from 15.3.** The holdings pull reads each fund's public quarter-end filings at the SEC, the 28 IJH and the 28 IJR filed from the quarter to 2019-09-30, the N-Q for the quarter to 2018-12-31 and the annual report for the year to 2019-03-31, each one document of the trust's schedules of 29 and 48 megabytes read for the fund's complete schedule, and the provider's listed and delisted US symbols, and stores every holding of common stock with the code it matched by its ISIN, by its name or by neither, into `pulled_snapshot` and `pulled_holding` (see: Membership as it stood is rebuilt from the funds' quarterly holdings filed with the SEC, matched by ISIN and then by name) (see: The funds' holdings before their first public N-PORT are read from their N-Q of 2018-12-31 and their annual report of 2019-03-31). A name match is kept only where its code traded in the six days to the quarter's end at a close the fund's value a share stands within 5 per cent of, as the provider sends the close or with the splits it files after undone, read off a pulled bar or, where none is pulled, off the provider's daily prices for those days, one weighted call a code a quarter, and a name nothing matched is read again against the listed and delisted symbols sharing its first word and half its words (see: A holding matched by name is kept only where its code traded at the quarter's end). Every code a holding matched is then kept only where its closes move in step with the fund's values a share over the quarters it matched, the holding's codes by name read in its place where they do not, each held to the level at every quarter end it is read at, or to one ratio within half a per cent at every one of them, as well as in step, a delisted listing the pulled history holds no close of asked of the provider once a quarter (see: A holding's code is kept only where its closes move in step with the fund's values a share, and a match by name is held to the level at each quarter end as well); from 17.1 a holding still matched to none whose key carries an ISIN is mapped through OpenFIGI, free and keyless, ten identifiers a request at twenty-five requests a minute, to the tickers it traded under on the US venues, each asked of the provider and read under the same checks, and stored under `figi` where it holds, a request refused named on the pull's row with its identifiers while the pull goes on (see: A holding the symbol lists carry under no code is mapped to the tickers it traded under through OpenFIGI, each held to the checks a name's code is); a holding still matched to none at two quarters or more is read against the codes its fund held by ISIN within a year, off the pulled history alone, a code the fund held by ISIN as another holding at one of this holding's quarter ends left out (see: A code the fund held by ISIN beside a holding at one quarter end is another holding and never that holding renamed); and a holding of the N-Q or the annual report still matched to none carries the code the next coded quarter's holding of the identical name matched, where that code holds a close on the schedule's quarter end and the values a share move in step over the joined quarters (see: A holding of a schedule filed with no identifier carries the code the next coded quarter's holding of the identical name matched, where the closes move in step across them) (see: A renamed company is matched to a code its fund held by ISIN within a year where its close equals the value a share to the cent at two quarter ends). The archive's requests cost nothing against the allowance, a tenth of a second apart, and the two symbol lists one weighted call each; a trial over a migrated store holding nothing else read the 56 filings in twenty seconds on 2026-10-05. Its line counts the holdings matched by each key, by the wider reading, by a code the fund held, by a carry, by a mapped ticker with the identifiers mapped and the requests that took, and at another price, and the codes asked of the provider, and names those matched by neither, those at another price, every ask not answered and every filing it could not read. A pull given an index whose quarters an earlier pull stored matches their holdings again under the rule as it stands, keeping each holding as first stored and changing its code and key alone, and filling its shares and value where none were stored, so a pull is never removed to be matched again; the remedy of the 15.3 correction, `tools/remedies/2026-10-05-15.3-the-names-matched-again.txt`, runs the two holdings pulls that way and then the other pulls for each index again, so the names the schedules and the codes matched since hold their history. Every other pull given that index then asks for each code a snapshot matched beside the members today, so the remedy of 15.3, `tools/remedies/2026-10-05-15.3-the-holdings.txt`, runs the two holdings pulls and then the bars, surprises, companies and splits pulls for each index again, about eighteen hundred names, a second pull keeping every row an earlier one holds:

```
dotnet run --project src/EquityBrief.Worker -- history-pull --holdings --index MID --live
dotnet run --project src/EquityBrief.Worker -- history-pull --holdings --index SML --live
```

The sweeps read a name as a member from the first snapshot holding it to the last, the first being the N-Q's of 2018-12-31, so a name it holds is read from the history's start; the quarter to 2019-06-30 holds no snapshot, so a name held on 2019-03-31 and 2019-09-30 is read as a member between them.

**A pull narrowed to named codes.** The bars, surprises, companies and splits pulls ask every name of the index again, whatever an earlier pull holds, and the companies pull costs ten weighted calls a name: about 19,700 over the S&P 400's and 600's names, which on 2026-10-05 was the day's whole allowance. Given `--names` with codes between commas, each asks only those of the index's names, a code the index does not hold asked for by none, so the few codes a match added cost their own asks alone; the surprises pull still reads every calendar month, one weighted call a month:

```
dotnet run --project src/EquityBrief.Worker -- history-pull --companies --from 2018-01-01 --index SML --names ARCH,OPITQ --live
```

Before any pull, the provider's own count of the day's calls is read off its user endpoint, and a pull is run on a day's allowance no night is drawing on. From 17.1 the bars, surprises, companies and splits pulls each state, as their first line and before their first request, what they are about to ask in weighted calls, from their names and the calendar's months at each endpoint's weight, so the bars pull of two codes says it asks 108 and not 2; a statement past 25,000, a quarter of the day's allowance, is refused before any request with nothing written, and goes only with `--past-the-stop` on the operator's word (see: Every pull states its provider calls before it runs and stops for the operator at the day's cap). The operator holds every planned run under 5,000 a day, read against the statement.

Remove a pull whole by its run id:

```
dotnet run --project src/EquityBrief.Worker -- history-pull --purge <the pull's run id>
```

**A pull reaching further back, from the 22.11 ruling.** From migration 111 a bars pull keeps every session it is sent beside an earlier pull's rows, its whole span at its own scale, and every reader reads the newest pull holding what it reads (see: A pull keeps its whole span beside an earlier pull's rows, and every reader reads the newest pull holding what it reads). So a pull from an earlier date is made for each index, and before the older pulls are removed the two are compared:

```
dotnet run --project src/EquityBrief.Worker -- history-pull --compare --since <the day the newer pulls were made>
```

It reads every stock the pulls made from that day on and those made before it both hold, each session both hold at the store's scale, each side brought to it by its own close on the stock's first stored session and, for a stock the store holds no session of, the newer brought to the older by the median of their closes' ratios, and prints the stocks the older hold that no newer pull does, the sessions more than a cent apart and more than one per cent apart with the largest named, the closes as traded that differ, the sessions the older hold inside a newer series' span that it does not, and the prints no newer pull holds. It writes nothing. Each older pull is then removed by its purge once those lines are stated, and a stock the older hold that no newer pull does keeps the older pull standing until it is answered where an index holds it today, its membership, its fund's holdings or its members today naming it; a stock no index holds is read by no reader, so it goes with its pull, since an older pull kept standing hands the sweeps' history its sessions a newer series lacks at the older pull's scale. The remedy of the ruling, `tools/remedies/2026-10-25-22.10-prices-from-2015.txt`, runs the migration, the three bars pulls from 2015-10-01 and the comparison, and `tools/remedies/2026-10-25-22.10-the-older-pulls-removed.txt` the ten older bars pulls' purges after it, each from main when no other writer runs.

A purge removes every row that pull wrote from the twelve tables and nothing else, and a run id no row carries is refused with nothing written. Each pull and each purge is one row on the run log, under `history-pull`, `history-pull-surprises`, `history-pull-market`, `history-pull-sector-funds`, `history-pull-companies`, `history-pull-splits`, `history-pull-revenue`, `history-pull-members`, `history-pull-holdings` and `history-purge`, and the run page draws each as run by hand.

### Sweeping the swing filter over the stored history

The sweep replays the swing filter over the history the store and the pulled tables hold, across its designs, its settings and seven conditions, and writes a report proposing a starting point and the variants that run beside it. It registers nothing (see: A starting point is proposed from the deepest setting of a plateau on the edge and never its best variation, and nothing is registered before the operator approves it):

```
dotnet run --project src/EquityBrief.Worker -c Release -- sweep
```

It reads the live store directly over a read-only connection, one short read a name, and writes nothing to it: its saved chunks, its state and its report are files in a run folder of its own, named by the instant it started, under the folder `sweep` beside the store, or the folder the setting `EquityBrief:Sweep:Folder` names; nothing sits at that folder's root, a run's report lives in its folder as the full account, the figures a freeze cites are recorded in `PROGRESS.md` by a pull request of documents, and the runs before it are the operator's to remove (see: The sweep reads the live store read-only in short reads and writes nothing to it, pausing for every night). It prints its run's name first. It runs for days: the candidates and their benchmarks, then the point-in-time check, which rebuilds a sample of name-sessions with the night's own components over scratch stores under the machine's temporary folder and stops the run before stage 1 on any difference, then stage 1, the conditions' two steps and stage 2, each timed on its first chunk with the projection written to the log and the state file before it runs on, and stage 2 sampling each design for up to 4 hours. It looks after itself: on a weekday it pauses before 23:00 UTC for the night and goes on once the night has let its lock go, it waits whenever a drain holds its lock, a chunk that fails twice stops it with the report saying which and why, and started again with `--run <name>` it goes on from the first chunk it lacks, under the build that started it alone; a finished run is never written again, so a sweep over newer sessions is a new run. Its progress is the file `sweep.log` in the run's folder, and the newest report is served at `http://localhost:5152/sweep` with the earlier runs linked above it, each at `/sweep/<run>`. Start it on `main` from this checkout's Release build, so the Debug builds a branch's gates and tests make never stop it, and the night it pauses for is the one the scheduler runs.

### Sweeping a setup family

Each setup family's rule is replayed over the stored history across its own grid, one family a run (see: A setup family's sweep replays its own rule over the stored history and proposes the best edge among the settings meeting its floors, or brings the strongest where none does):

```
dotnet run --project src/EquityBrief.Worker -c Release -- sweep-family --family breakout
dotnet run --project src/EquityBrief.Worker -c Release -- sweep-family --family drift
dotnet run --project src/EquityBrief.Worker -c Release -- sweep-family --family leader
dotnet run --project src/EquityBrief.Worker -c Release -- sweep-family --family heavyweight
```

It reads the live store read-only and writes nothing to it, and writes its report and its figures into a run folder of its own under the sweep's folder, served at `http://localhost:5152/sweep` as the newest run with the earlier runs linked. It takes minutes: the breakouts' and the drift's well under one, the sector leaders' a few, since each leader's bands and plan are computed for its session. The leaders' report states how many of the history's names carry a sector, which the membership files as it stands today. The sector heavyweights' sweep reads the companies, share counts, splits and sector funds the history pull stored besides, walks its 432 settings in under a minute, and holds its replay to every rebalance the night's book stored, naming each sector it reads differently (see: The heavyweights' sweep replays the book over the pulled history across its settings and proposes the best edge among those meeting the family sweeps' floors). It does not start while the night holds the store or when the night's window would come before an hour has passed, saying when to run it instead. Named with no family, it says which families it is built for. Start it on `main` from this checkout's Release build. It registers nothing; each family's freeze is the operator's.

### The ideas on the base

Each new idea is added to the base, today's rule with its reward-to-risk floor at 2, one at a time, over the stored history and the index's and the VIX's series the market pull stored (see: A new idea is added to the base one at a time and kept only where it is better in six of eight years):

```
dotnet run --project src/EquityBrief.Worker -c Release -- sweep-ideas
```

It reads the live store read-only and writes nothing to it, and writes its report and its figures into a run folder of its own under the sweep's folder, served at `http://localhost:5152/sweep` as the newest run with the earlier runs linked. It computes the sweep's candidates and their benchmark first, which takes minutes, and does not start while a night holds the store or inside the night's window. A switch reading a series the store holds none of is left out and the report names it. Start it on `main` from this checkout's Release build, as the sweep is started. Nothing is registered: a starting point it proposes is frozen only on the operator's go.

### The ideas on a frozen family

The same ideas are read on the breakouts and the earnings drift as frozen, one family a run, each idea added alone to the family's live rule and judged by the same test (see: The frozen families are read with the pullback's ideas one at a time, and nothing they show is frozen or registered):

```
dotnet run --project src/EquityBrief.Worker -c Release -- sweep-family-ideas --family breakout
dotnet run --project src/EquityBrief.Worker -c Release -- sweep-family-ideas --family drift
```

It reads the live store read-only and writes nothing to it, and writes its report and its figures into a run folder of its own under the sweep's folder, served at `http://localhost:5152/sweep` as the newest run with the earlier runs linked. It takes minutes. It reads the breakout with eleven ideas and the drift with thirteen, the two trailing stops among the drift's, and its report states the tries, the passes and what luck alone passes of that many. It does not start while the night holds the store or when the night's window would come before an hour has passed, and a switch reading a series the store holds none of is left out and named. Named with no family, it says which it reads. Start it on `main` from this checkout's Release build, so the Debug builds a branch's gates make never stop it, or from a Release build written to a folder of its own while the sweep runs from the checkout's. Nothing it shows is frozen or registered.

The context checks of phase 14 are read in one run, the earnings drift's revenue growth as a filter and as an order and the pullback's order by its RSI's fall, each added alone to its family as frozen (see: The context checks are read on the frozen families one at a time, and nothing they show is frozen or registered):

```
dotnet run --project src/EquityBrief.Worker -c Release -- sweep-context
```

It reads the live store read-only, the revenue the revenue pull stored among it, writes nothing to it, and writes its report and its figures into a run folder of its own under the sweep's folder, served at `http://localhost:5152/sweep` as the newest run. Its report states each family's tries, two on the drift and one on the pullback, against what luck alone passes, how many of the drift's listings read a revenue growth, and how many of each revenue idea's trades read a quarter first filed after their buy. It waits for the night as the ideas' run does and is started the same way, from `main`'s Release build. Nothing it shows is frozen or registered; a check joins a family only as a variant registered on your go.

### The S&P 1500 on today's members

Once today's members of the S&P 400 and 600 and their history are pulled, each swing family's rule as frozen is replayed over the 1,500 and over the 500 alone in one run (see: A wider universe is tested first on today's members, and widened only where a family's edge improves even so and holds on membership as it stood):

```
dotnet run --project src/EquityBrief.Worker -c Release -- sweep-wider
```

It reads the history twice from the live store, read-only, the S&P 500's alone and the 1,500 with the pulled members read as members on every session, writes nothing to the store, and writes its report and its figures into a run folder of its own under the sweep's folder, served at `http://localhost:5152/sweep` as the newest run. It replays the pullback's base, the breakout and the earnings drift over each and judges the 1,500 against the 500 by the ideas' run's test on the edge, stating what luck alone passes over the three tries. Every figure it states for the 1,500 says it holds survivors only, since a history of today's members misses every company that left either index or failed. Its answer is the operator's rule: where no family improves, the widening is dropped and recorded as not adopted; where one does, nothing is adopted until the result holds on membership as it stood. It refuses to start before a members pull has stored either index, and waits for the night as the ideas' run does, allowing itself two hours before the night's window. Start it from `main`'s Release build. Nothing it shows is adopted, frozen or registered.

### Sweeping a setup family on the S&P 400 or 600

From 15.4 each setup family is swept on one index at a time, its strength, market check and benchmark read on that index's own members and every result after the published spread's cost, on membership as it stood where the store holds the index's fund's snapshots and on survivors only with `--survivors`, each figure saying which (see: Membership as it stood is rebuilt from the funds' quarterly holdings filed with the SEC, matched by ISIN and then by name). The families are `pullback-search`, `breakout`, `drift` and the sector heavyweights' two designs, `heavyweights` and `heavyweights-b`; the drift takes `--stop-floor <typical moves>`:

```
dotnet run --project src/EquityBrief.Worker -- sweep-index --index SML --family pullback-search
dotnet run --project src/EquityBrief.Worker -- sweep-index --index MID --family drift --stop-floor 1
```

Each run reads the live store read-only, writes nothing to it, and writes its report and its figures into a run folder of its own under the sweep folder, claimed by a file only one run can create, so runs started in the same second do not share one. A run where no setting meets the floors says so and its report states the five strongest settings with the floor each misses and what could be tried next, and nothing is set aside (see: No family on any index is set aside or hidden by a test result without the operator's word).

From 17.1 four more families run the searches the operator's brief of 2026-10-08 named, each read-only and after costs. `heavyweights-six` and `heavyweights-b-six` read the sector heavyweights' six settings a design registered in the ruling entry before the run, and only those (see: The S&P 400's and 600's sector heavyweights are searched over six settings a design registered before the run); `pullback-neighbours` reads the S&P 400's pullback with profit and cover at half steps about the setting the brief names and replays its trades under three exits (see: The S&P 400 pullback with profit and cover is read at half steps about the setting the brief names and its trades under three exits); and `pullback-joint`, given either index, searches the S&P 400's and 600's candidates together and confirms each setting on each alone (see: The S&P 400's and 600's pullbacks are searched together for a shared setting and confirmed on each alone). The `breakout` and `drift` searches' second stages carry the brief's levels, the breakout day's close in the top quarter of its range and an entry on the first pullback within ten sessions, and the drift's hold of 10, surprise of 5 or 10 per cent, revenue growth as first filed and the other index's fund (see: The S&P 400's and 600's breakouts and drift read an entry on the first pullback within ten sessions as a level of their second stage); the S&P 400's drift passes only where its edge over the last two years together stands above nothing (see: The S&P 400's drift passes a search only where its edge over 2025 and 2026 together stands above nothing), and `pullback-search` on either index looks a second time beyond a grid end and prints each setting's depth with the dial binding it (see: An index's pullback search looks a second time beyond a grid end and names the dial that binds its depth). Every report states what luck alone would pass of its tries.

```
dotnet run --project src/EquityBrief.Worker -- sweep-index --index MID --family heavyweights-six
dotnet run --project src/EquityBrief.Worker -- sweep-index --index SML --family heavyweights-b-six
dotnet run --project src/EquityBrief.Worker -- sweep-index --index MID --family pullback-neighbours
dotnet run --project src/EquityBrief.Worker -- sweep-index --index MID --family pullback-joint
```

Every search, on any index, also states its answer in `answer.json` beside its report: passed where its proposal or a setting its second stage crossed meets the floors, and none passed otherwise; the pullback's base reads one setting, searches nothing and states none. Once the operator has the report, record the answer by the run's folder name:

```
dotnet run --project src/EquityBrief.Worker -- sweep-answer --run 20261006T004046Z
```

The family's card then reads "Its sweep found no setting that passed the floors" while the newest answer recorded for each of its designs on that index says none passed, and the line goes with the family's next sweep that passes, recorded the same way, or, from 20.11, the family's next freeze after the one made on that answer, so a family frozen at the strongest setting of a search that passed none keeps the line (see: A frozen card on the S&P 400 or 600 states its sweep's figures and that no setting beat luck or the tester's bar). The command writes the answer's row and a run log row and asks for nothing; a run stating no answer, one made before runs stated one among them, is refused with nothing written, and is run again from this build to be recorded.

From 20.11 the command also records the figures the run states for the setting its family would run, the setting, its trades, its edge after costs, each year's edge, its edge without its five largest results and, where the search counts them, the settings it read, how many met the floors and how many luck alone passes, and given `--tester` with a tester's run on the same index's own history, that run's adjusted p and whether the family passed, read off its verdict for the answer's family and, for the sector heavyweights, for the answer's design:

```
dotnet run --project src/EquityBrief.Worker -- sweep-answer --run 20261020T053729Z --tester 20261020T062626Z
```

A tester's run over another index, one holding no verdict for the family or two, a run that is no tester's on an index's own history, and a tester named beside a run stating no setting it would run are each refused with nothing written. A frozen family's card on the S&P 400 or 600 draws the figures of the answer its live rule's freeze followed, the newest recorded at or before the freeze, so a freeze's remedy records the answers before it freezes.

Where the operator rules a setting the run read in place of the one it states, from migration 103, `--ruled` names the day of the ruling, `--setting` the setting by the key the run names it by among the strongest its search read, and `--entry` the entry its second stage read it at, in the stage's own words; the command records that setting's figures as the stage states them, with the day and whether the stage kept the entry, and the card names the setting as the operator's and, where the entry was not kept, says it depends on its exact setting (see: The S&P 400's and 600's families freeze at the settings their own sweeps would run, the S&P 400 drift at the setting the operator ruled and business first on the pullback's base):

```
dotnet run --project src/EquityBrief.Worker -- sweep-answer --run 20261020T140546Z --tester 20261020T141632Z --ruled 2026-10-20 --setting "window=10|reaction=0.5|volume=1.25|target=3|market=3" --entry "the first pullback after the reaction within 10 sessions"
```

A setting not among the strongest the search read and an entry the stage did not read on it are each refused with nothing written. From the operator's answers of 2026-10-25 a quality history test's run takes `--ruled` and `--setting` with no `--entry`, the setting by the key its grid names it by among the settings the test walked, and records that setting's figures in place of the proposal the run states, beside the run's own tester's verdict, so a family frozen at its starting setting where a setting met the floors draws the starting setting's figures; a setting the grid did not walk and an entry are each refused with nothing written (see: The S&P 400's and 600's quality rules are frozen at their starting settings on the operator's answer, as the S&P 500's was).

From 20.11 every family is swept again on its index's own history, every trade bought at the open after its listing through the core's one pricing function and after its round trip, on membership as it stood (see: Each family on the S&P 400 and 600 is swept again on its own history at the next open, the market check a dial of each swing grid). `market-check` reads the pullback, the breakout and the drift at the settings the index's night reads at seven levels of the market check, off, the index's own breadth at 0.35, 0.40, 0.45 and 0.50, the S&P 500's at 0.45 and the index's fund above its 200-session average, stating each level's trades, edge, years above nothing, 2025's and 2026's edge, the edge without the five largest and the sessions it would have closed the lists, and proposes nothing. `breakout-own` and `drift-own`, the drift taking `--stop-floor`, read each family's grid with the market check's seven levels as its last dial and a second stage of the index sweep's levels and the research's dials; `pullback-own` searches the pullback's nine dials with the index's own breadth a dial and a second stage crossed with and without the profit and interest-cover check; and `heavyweights-own` and `heavyweights-b-own` read the sector heavyweights' two designs over their full grids at the next open. `tester-own` judges the breakout's, the drift's and the heavyweights' searches as the tester judges a search, each run inside every fold on the years before its test year with its floors and its second stage's rule in proportion, and states each family's adjusted p and its screens; `tester-pullback-own` judges the pullback's search the same way apart, since its search reads its whole grid inside each fold (see: A family's search on the S&P 400 or 600 is judged by the tester year by year with its second stage run inside each fold).

```
dotnet run --project src/EquityBrief.Worker -- sweep-index --index MID --family market-check
dotnet run --project src/EquityBrief.Worker -- sweep-index --index SML --family drift-own --stop-floor 1
dotnet run --project src/EquityBrief.Worker -- sweep-index --index MID --family tester-own
dotnet run --project src/EquityBrief.Worker -- sweep-index --index SML --family tester-pullback-own
```

Each reads the live store read-only, writes nothing to it, and writes its report and its figures into a run folder of its own; the searches state their answer as every search does and, on their last line and in their report, the setting their family would run, the best edge after costs among the settings that pass or, where none passes, the highest edge among the settings holding the trade floor (see: The setting a family on the S&P 400 or 600 would run is the best edge among its passing settings, or the strongest read where none passes), and the market check and the tester's runs state none. On this machine the market check takes about fifteen minutes an index, each swing search a few, the pullback's search about half an hour and the tester's pullback run about an hour an index. Nothing any of them shows is adopted, frozen or registered; the night reads an index's own rules only on the operator's word.

From 22.2 the short-term dip is swept on each of the three indices, the S&P 500's among them, by naming its family, and judged year by year by naming its tester (see: The short-term dip buys a stock in an uptrend after a sharp drop no report caused and sells the bounce within days). `dip` reads the family's first stage over its grid with the market setting its last dial and a second stage of the order and the research's three filters read alone on the ten strongest settings, every trade bought at the next open and sold as the rule states, and states the setting it would run with its trades, its edge after costs, each year's edge, the edge without its five largest results and what luck alone passes over the whole grid, and beside it, changing nothing, the same setting read with the report gate removed and with its exits sold at the triggering close; `dip-tester` judges the search as the tester judges a search, inside every fold on the years before its test year, and states its adjusted p and its screens.

```
dotnet run --project src/EquityBrief.Worker -- sweep-index --index GSPC --family dip
dotnet run --project src/EquityBrief.Worker -- sweep-index --index MID --family dip-tester
```

Each reads the live store read-only, writes nothing to it, and writes its report and its figures into a run folder of its own. On this machine the search took about two minutes an index and the tester about four. Nothing either shows is adopted, frozen or registered; each index's answer goes to the operator, and a freeze is a remedy of its own on their word.

From 22.10 Quality at a fair price's history is tested on each of the three indices by naming its family (see: Quality at a fair price's history test walks the book over the pulled history on 72 settings an index and registers nothing). `quality` scores and values every member as first filed at each month's first session and after each of its filings, walks the book under each of the 72 settings section 17 states, and states the starting setting's holdings and edge, each year's edge, the edge without its five largest results, the proposal among the settings meeting the family's floors, from the operator's ruling of 2026-10-25 read in its book's months, the months held and the years their mean edge stands above nothing (see: A quality book meets its floors in months held, and a fold reads them in proportion to the years it learns on), what luck alone passes over the 72, and the tester's verdict of the grid run year by year:

```
dotnet run --project src/EquityBrief.Worker -- sweep-index --index MID --family quality
```

It reads the live store read-only, the filed facts among what it reads, and writes its report and its figures into a run folder of its own and nothing else. Its coverage table states, at each year's first reshuffle, the members answered, scored, whose filings as first filed reach every quarter the valuation reads, valued against their own twelve quarters and qualifying at the starting setting, so a year the pulled prices do not reach shows as members whose filings reach and who are not valued. Nothing it shows is adopted, frozen or registered; each index's answer goes to the operator, and a freeze is 22.11's remedy on their word.

From 22.14 the Fundamentals family's history is tested on each of the three indices by naming its family (see: The Fundamentals family's history test walks its trades over the pulled history on 144 settings an index and registers nothing). `improving` replays every night from the first scored session, scoring each member's newly read filings as first filed with the score its filing before held, its sales growth's change and the flag its release raised the night before, walks the trades of each of the 144 settings section 17 states, and states the first year the release readings reach, the starting setting's trades and edge, each year's edge, the edge without its five largest results, the proposal among the settings meeting the quality family's floors in months, what luck alone passes over the 144 and the tester's verdict of the grid run year by year:

```
dotnet run --project src/EquityBrief.Worker -- sweep-index --index GSPC --family improving
```

It reads the live store read-only, the filed facts and the release readings among what it reads, and writes its report and its figures into a run folder of its own and nothing else. Its coverage table states each year's filings first read, scored, rising, at the starting bar, speeding up and flagged the night before, and the releases read, so a year the readings do not reach shows filings no flag stood for. Nothing it shows is adopted, frozen or registered; each index's answer goes to the operator, and a freeze is 22.15's remedy on their word.

### The rule's record on each pick's card

Each pick's card draws the record of the rule that picked it, replayed at its one setting over the pulled history with the sweep's own walk, each trade after its cost at the published table (see: A rule's record is replayed at its one setting by the sweep's own code over the pulled history, after costs on every index). The replay is run by hand, every index or one, and a freeze's remedy runs it again so the record follows the rule a card names:

```
dotnet run --project src/EquityBrief.Worker -- rule-record
dotnet run --project src/EquityBrief.Worker -- rule-record --index MID
```

It reads the store's pulled history read-only, writes one row an index and family over what an earlier run wrote and a run log row, asks for nothing and calls no model. From 20.11 each S&P 400 and 600 family whose frozen live rule stands is replayed at that rule's own settings by its sweep's own reading, the pullback's candidates read over the index's whole history, which took about twenty minutes for the S&P 400 and thirty for the S&P 600 on a constructed store of their size; a live rule stating a part its sweep read at no level writes no row and says why, and its card draws no record until one is written under its words (see: A frozen rule on the S&P 400 or 600 is replayed at its own settings by its sweep's own code, and its card draws that record alone). It refuses while the night holds the store or where a run started now would reach the night's window. A card drawn before its rule's record is stored shows a dashed outline saying so, and its earnings line reads the rule's cap alone. From 21.14 `rule-record --print` replays and prints each record and writes nothing, not even a run log row, so a change's records can be read before its remedy writes them.

### The drift's open floor beside its record

The S&P 500's drift card draws, beneath its rule's record, the same rule replayed with one change: a listing whose next open leaves a reward to risk under 1, the target's distance above the open over the stop's below, is not bought, its stock free for the rule's later listings and the night's other listings unmoved. It is registered as no rule, on your choice of 2026-10-28, so no rule, list, level of the correction for luck or paper account moves (see: The drift's open floor is replayed beside its live rule unregistered, skipping a fill whose reward to risk at the open is under 1). The record command's own form walks the live drift rule and the variant over the pulled history through the newest session the store holds, as the card's record is walked, and writes both, the listings the variant skipped and the trades listed after the first such run's last session, counted as the record followed forward, on a run log row of its own; `--print` prints the same and writes nothing:

```
dotnet run --project src/EquityBrief.Worker -- rule-record --open-floor --print
dotnet run --project src/EquityBrief.Worker -- rule-record --open-floor
```

It reads the store's pulled history read-only, asks for nothing and calls no model, and refuses while the night holds the store or where a run started now would reach the night's window. Each run carries the record forward to the newest session; run it after the night when you want the card's figures brought up to date.

### The cards' selector, stretch line and forming list

From 17.2 every setup card on every index draws a selector beside its state line: the live rule, or the provisional rule on an index no freeze has registered one on, and then each registered variant by the number of its first registration. Choosing a variant redraws the card from the rows the night stored for that rule, under a band saying it is scored in the background and not the live rule and that its picks are not tonight's list, with the clauses of its words the live rule's lack marked (see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight). The choice is kept in the link under the family's own key, `#/?breakout=<slug>`, beside the index chosen under Universe, and a link naming none returns to the live rule. Beneath each card's picks stand the chosen rule's funnel, how many members passed each gate and every gate before, and its stretch line, how many nights the rule has listed nothing for against the mark its own past empty nights set, flagged past it; under a breakout card the breakouts forming, with the price each would have to close above, the volume the rule would need against tonight's, the gates each still fails and its next report where one falls within the window (see: The forming list advises and never lists a stock). The forming list's thresholds sit in one settings block, `EquityBrief:Forming`, with `WithinMoves`, `RangeCeiling`, `Rows` and `EarningsWithinSessions`, each at section 17's value where the block names none.

The stretch mark needs each rule's listed count on every session of the pulled history, which the store does not hold until the record command's `--nights` form writes it (see: A card's stretch line counts its mark over past empty nights and draws none under thirty completed stretches):

```
dotnet run --project src/EquityBrief.Worker -- rule-record --nights
dotnet run --project src/EquityBrief.Worker -- rule-record --nights --index GSPC
```

It replays each index's live or provisional pullback, breakout and drift rule, and on the S&P 500 the breakout's and the drift's registered variants whose settings sit on their family's grid and read no market switch, with the sweep's own walk over the pulled history, about two hours for the three indices, writing one row a rule and session over what an earlier replay wrote, a session a night already wrote the rule's own row on keeping that row, and a run log row, and a night run again afterwards for a session the replay reached writing its own row in the replay's place; the swing filter's variants and a variant off the grid or reading a switch start their history at their registration. From 20.11 an S&P 400 or 600 family's frozen live rule is replayed at its own settings by its sweep's own reading and written under its name, every other rule on those indices starting its history at its registration. It reads the store read-only but for those rows, asks for nothing and calls no model, and refuses while the night holds the store or where a run started now would reach the night's window, which opens at 23:00 UTC on a weekday, a run of its two hours ending past midnight UTC among them. 17.2's remedy runs it once after the merge, and a freeze's remedy runs it again for the index frozen; 20.11's second remedy runs it for the S&P 400 and 600 after the newest night is run again, so that run ends before the open. The night then carries each rule's row on, so the mark is drawn once thirty stretches have completed over 504 sessions and the line says how far the floors are until then.

### The setup ledger's history

From 17.3 the night appends every member-session a family's loose gates pass on each index to the setup ledger, with the live rule's own pass and the night's pick beside it, and closes the windows of the setups stored before as their paths end. The history before the store's own nights is built by hand, one index over a span of sessions, over the long history reader's members and prices where the store holds the index's long spans, the list the every-session table and the long ledger read, and over the pulled bars merged with the store's on membership as it stood where it holds none, each setup replayed to its end where the history reaches it and written a quarter of sessions at a time (see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood) (see: The standing ledger reads the long history's members and prices from 2019, the list the every-session table reads):

```
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05
tools/ledger-build --index MID --from 2019-01-02 --through 2026-10-05
```

The script builds the main checkout's own commit from a clean copy under the data root's folder of nights, as `tools/nightly` builds a night, reusing the copy where a night built that commit already and keeping three copies in that folder as the night does, and refuses a checkout off main or holding a commit origin/main lacks; `--check` prints what it would build and run and runs nothing. From 24.9 each chunk's sessions are computed across the machine's cores before the chunk is written, every row the same as reading them one at a time, which `--one-at-a-time` does (see: The ledger's builds compute a chunk's sessions across the machine's cores, every row the same as one at a time on each index). The worker then waits while a night holds its lock or a weekday's night window is near, holds the drain's lock, which the store's copy holds too, while it writes each chunk and for no longer, and goes on from the sessions of the span it has not written, so a build stopped part way is run again with the same span; `--again` writes the span again in place of what an earlier build wrote. It writes the ledger's two tables alone and records one run log row under `ledger-build` with the setups and the sessions written and the names whose paths it replayed past the span's end. Each setup and its benchmark are replayed over the history and then over the bar store's own closes after the span's end, so a build run again later gives the span's last sessions their benchmarks; a member whose prices stopped before its path ended is left out of the benchmark, and the night settles none of the history's rows. A row the build writes carries no pick and no cost, which the night alone stores. The build ends by rewriting the index's summary, which the Ledger page under Universe draws: each family's setups a year, the share the live rule passes and the night's list picked, and the deciles of result and edge, with a chosen setup's path drawn from the bar store and the kept bars. From 20.11 a build on the S&P 400 or 600 reads each family's frozen live rule standing when it runs, writing every session of its span under that rule's words and passes, and prints the rules it read; the S&P 400's, its breakout reading the S&P 500's breadth, reads the S&P 500's history once for it, which takes longer. A frozen card draws the setups like its pick only once its index's history is built under its rule, and says it waits for that build until then (see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule). The night sets a frozen drift's reaction passed on the night its rule buys it.

Once an index's history is built, check it point in time:

```
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
```

It takes 25 of each year's history setups by a fixed seed, rebuilds each one's readings from the history cut at its own session, holding only what stood then, and names every reading that differs from the one stored, exiting non-zero where any does. It reads the history through the session the build read it through, which its row names, and rebuilds a swing setup's own readings by its family's gates, naming a setup those gates do not pass at its session. It reads the store and writes one run log row under `ledger-check`.

From 19.10, check the ledger's results at the next session's open against the close of the night that listed it, which the night computes after that close:

```
dotnet run --project src/EquityBrief.Worker -- ledger-next-open --index GSPC
```

It reads the history the build reads, through the bar store's newest session, and prices every settled setup on the index both ways with the same stop, target, trail and cap, the path read over the same closes from the session after the listing, so only the buy moves. A setup's result at the open is stated in the risk its plan put up at the listing's close, since a position is sized the night before from that close and its stop, and a heavyweights' as a fraction of the sum that close put to it; the benchmark is the same plan bought at every member's own next open. A family's plan carries no entry zone of its own, so its zone is the plan's whole range, and an open at or under the stop or at or over the target is still bought there and walked under the same exits, and counted by where it opened (see: An entry is admitted only inside the plan's own range, and a plan with no entry zone takes its whole range as its zone) (see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it). It prints a line for each family over every year and then year by year: the setups settled and priced both ways, the mean result and the mean edge at the close and at the open with the difference, each over the setups priced both ways, and how often the next open fell at or under the stop, at or over the target or was not held; then how many results and edges at the open it worked again as the ledger stored them, to a millionth and to a thousandth, since from 19.10 the ledger stores each setup's figures at the open. It takes under half a minute an index, asks for nothing, calls no model and writes nothing, not even a run log row, so it can run at any hour outside the night.

From 21.3, three read-only checks by hand, each writing an HTML page with its figures as JSON beside it under `data/loop/checks/` and no store row:

```
dotnet run --project src/EquityBrief.Worker -- ledger-exits --index GSPC
dotnet run --project src/EquityBrief.Worker -- ledger-score-audit --index GSPC
dotnet run --project src/EquityBrief.Worker -- loop-open-floor --index GSPC
```

`ledger-exits` prices each settled swing setup of the index three ways from the history's bars with its stored stop, target, trail and cap, bought at the open after its session as the ledger buys it: sold at the close that triggered its exit as the ledger sells it, sold at the open of the session after that close, and with the target as a resting order filled on the first session whose high reaches it, the stop still a close and sold at the next open, the time limit at its own close either way; it prints and writes the results and the edges after costs under each pricing by family and year, the dip as it already prices. `ledger-score-audit` scores each settled swing setup entered in a test year by that year's stored model, places it among the model's own hundredths in five groups and states each group's setups, winning share, mean edge after costs and the rule's own picks, the setups since the first monthly run by the newest model fitted before their night; from 21.8 it scores the dip's as well, and ends on a line a family, the pullback, the breakout, the drift and the dip, naming the order its ranking variant takes, the learned score or the expected value of the setups like each, or that none is built, with the learned score's top and bottom fifths and the expected value's of the same setups (see: A family's ranking variant orders by the learned score where its audit's top fifth stands above the bottom and otherwise by the expected value, and is built nowhere neither orders). `loop-open-floor` walks the drift's rules standing on the index as `loop-rules` walks them, the live or provisional rule carrying the open floor beside it, a fill whose reward to risk at the open is under 1 skipped and its place on the night spent, and judges the open floor against that rule in the drift's own correction over the test years, printing each rule's line as `loop-rules` prints it; it is refused while a night holds the store or where a run would reach the night's window, as `loop-rules` is. None registers a rule, moves a version or restarts a record; a change any of them suggests waits for 21.14 and the operator's word (see: A read-only check changes no rule, and an exit's pricing changes only by a fill step on the operator's word). From 21.14 `ledger-exits` reproduces the stored result by the next open's pricing, which the ledger then stores, and reads the benchmark beside the stored one with each member sold as the trade is, the edge at the next open against each.

From 22.44 the entry check's read-only measurement by hand on an index, writing a page with its figures as JSON beside it under `data/loop/checks/` and no store row, refused while a night holds the store or where a run would reach the night's window:

```
dotnet run --project src/EquityBrief.Worker -- loop-entry-check --index GSPC
```

It reads each live pass's entry check readings as of its session in bands, walks each live pullback, drift and breakout at the wait plan's zone and the 20-session average beside the next-open buy, and counts each night's picks each flag fires on over the newest 20 stored nights. It registers nothing (see: The entry check's measurement is read-only over the stored years and registers nothing).

From 21.14, on the operator's ruling of 2026-10-30, one more read-only check by hand, printing and writing nothing, not even a run log row:

```
dotnet run --project src/EquityBrief.Worker -- drift-surprises
```

It reads every S&P 500 drift row a night stored a surprise on, from the first such night, against the calendar's figure today for the newest print the stock reacted to by that night, read through the night's own inputs, and prints the rows, stocks and nights read, how many rows differ to two decimals with the median and the largest difference in points, how many turn from a miss to a beat or back, the stocks among the differing rows the drift passed on, and the pulled surprises the drift's sweeps and the walk-forward tester read, which take each surprise as pulled and so revised. `loop-rules` prints, beside each graded exposure, a rule's own or the one walked beside a live rule, the same walk with the VIX's direction reversed, a VIX over its median counting for the night, over the test years; and beside each Fundamentals rule requiring a flag first, its months on each side of the local model's cutoff's year with the same settings without the flag; each walked unregistered and written nowhere.

Each entry is priced by a fill step of its own (see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it), and each buys where its plan places its order: at a level within its window, in a range from its night's close, or at the next session's open, each read against the session's prices as they traded (see: An open trade is marked from its own buy at the prices it traded, a split alone moving the mark). The night's forward returns step then prices every stored trade of the lists and books whose order its stored bars have decided, through the core's one pricing function, into a table of its own: its fill, whether the session it filled on opened past its stop or its target, and its result, benchmark and edge there in the risk its close set. Every page and figure that reports a trade's result reads the fill, and a trade still waiting says the price it buys at. The ledger stores each setup's fill beside its plan, its figures read at the open, and the rule records and the monthly tests price their trades the same way. To price every stored trade again by hand:

```
dotnet run --project src/EquityBrief.Worker -- fill --again
```

It prints each table's trades priced at the next open, those with no next session or no open on it, those whose plan put up no risk at its close, those waiting and those standing as priced before, asks for nothing, calls no model and writes the fill table and its run log row alone; without `--again` it prices only the trades that hold no fill or whose figures have arrived since. `--trade "<source>|<index>|<owner>|<ticker>|<yyyy-MM-dd>"` prices that one stored trade again and no other, printing its row before and after, and refuses a name no stored trade holds, writing nothing; a remedy booking a listed correction runs it once a trade so nothing beside the list is priced again.

From 27.2 `fill` ends with the accounts' own step, as each night runs it after the monthly strategies' cards: what an account did where the news kept it from a buy its strategy made, worked from the stored bars alone and kept in `account_fill`, a row a change (see: Each strategy runs on paper without the news check beside its account). It prints `fill: the accounts:` with how many such orders stand and the rows it wrote by their state, or that no morning's read stops a buy yet. An order sold since or ended is not worked again; `--again` and `--trade` work every one again and write a row only where the newest says otherwise. No row of a strategy's own trades is touched by it. From 27.2c the same step first works each order of Quality at a fair price and Fundamentals whose stock opened outside the price range the order states, kept in `range_fill`, and where any stands its line ends with how many and the rows it wrote for them (see: What a price range moves of a buy of Quality or Fundamentals is worked by the accounts' own step and kept beside the rule's record).

19.10's remedy, from main after the merge and before the night, runs the file, then builds each index's ledger history again and checks it:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-16-19.10-entries-at-the-next-open.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
dotnet run --project src/EquityBrief.Worker -- ledger-next-open --index GSPC
```

The file migrates to 94, prices every stored trade and replays the rule records at the open. No rule's version moves, so nothing is registered again and no record or paper account restarts. The next monthly run's tester, per-rule test and live alarm reference read the repriced results; the frozen settings are not frozen again.

On the operator's ruling of 2026-10-30 every swing trade a close's signal ends, a close through its stop, at its target or under its trail, is sold at the open of the session after that close; the cap's close and a time exit's sell at that close (see: A swing trade sold on a close's signal is sold at the next session's open by the fill step, and no rule's version moves because of it). The fill step writes the session and the price each was sold at beside its fill, and a trade whose sale's open is not stored yet holds no result until the next night prices it; `fill` prints those as selling at the next open. The ledger, the rule records, the monthly tests and the follower of the operator's trades sell the same way, and the benchmark stays as the entry's fill priced it. 21.14's remedy, from main after the merge while no other writer runs, runs the file, then builds each index's ledger history again and checks it:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-31-21.14-exits-at-the-next-open.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through <the night before> --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through <the night before> --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through <the night before> --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
```

The file migrates to 119, prices every stored trade again and replays the rule records. No rule's version moves, so nothing is registered again and no record or paper account restarts; the records' figures move, the entry stating each before and after.

On the operator's ruling of 2026-10-31 every swing trade is judged against a benchmark whose members are sold as the trade is, each at its own open after the close its stop, its target or its trail ended it on and at its close for the cap or a time exit (see: Every swing trade is judged against a benchmark whose members are sold as the trade is, and no rule's version moves because of it). The fill step prices each swing trade's benchmark so as it arrives, the ledger and its history and the monthly tests the same way, and `ledger-exits` then reads the stored benchmark and the one it works from nothing alike over a history built since. The same ruling registers the Fundamentals family's live rule on the S&P 400 and 600 again without its flag, and judges every rule and proposal reading a release reading on the test years from the local model's cutoff's year alone. Its remedy, from main after the merge while nothing else writes, then each index's history again with its check:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-11-01-21.17-the-three-findings.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through <the night before> --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through <the night before> --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through <the night before> --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
```

The file records each index's answer at its live setting without the flag and registers the two live rules again; no migration runs and no source a rule pins moved, so no other rule is registered again. The two rules on each index whose names change restart their records at that instant.

From 19.9 the night and the build write the fundamentals-first family's setups beside the others (see: The fundamentals-first family's setups are the pullback's whose revenue and cash clear a grid step past the widest level its search tried). A setup of the family is a pullback setup whose newest quarter's revenue grew by more than -0.05 on the year before and whose cash from operations is at least 0.6 of its net income, at the pullback row's own plan, with the provisional rule's pass beside it; it needs the SEC's facts, so on a store whose facts were never pulled whole the family holds no setup. A history built before 19.9 holds none of the family's setups until it is built again with `--again`, which 19.9's remedy does for each index before its file registers the S&P 400's and 600's moved rules again, since the index families' step moved their versions in reading the family's approved setting, and checks each index's history:

```
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
powershell -File tools/remedy.ps1 tools/remedies/2026-10-15-19.9-the-business-first-setups.txt
```

The span each build is given is the one its standing history was written over, which `SELECT index_code, MIN(session_date), MAX(session_date) FROM setup WHERE source = 'history' GROUP BY index_code` reads. The monthly run builds the history again each month in any case, so the family's history is written by the first monthly run after 19.9 if the remedy is not run.

From 19.12 every setup and every member's readings carry twenty-two published price and volume factors beside the readings before them, five of them Kakushadze's formulas ranking each member among the index's members on each session; they are places for the engines to look, and no gate, list, order or card reads one (see: The published price and volume factors are ledger readings for the engines to search, and no factor chooses a stock). A row written before 19.12 holds none of them until the history is built again with `--again`, and the nights between the history's end and the remedy keep none. To run the ledger's night step by hand over the newest night the store holds, writing that night's setups and every member's readings again and printing its time:

```
dotnet run --project src/EquityBrief.Worker -- ledger-night
```

It is refused while a night holds the store, asks for nothing and calls no model, and writes the ledger's rows for that night and its run log row under `ledger`, a night run again replacing its own rows. 19.12's remedy, from main after the merge and before the night, runs the file, which migrates to 95 and runs the ledger's night step by hand over the newest night so its time can be read against the night's own on the same store, then builds each index's history again, checks it and works which readings go with winners once on each index:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-16-19.12-the-published-factors.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
dotnet run --project src/EquityBrief.Worker -- loop-links --index GSPC
```

each check and each `loop-links` run for MID and SML as for GSPC. No source a rule's version pins moves, so nothing is registered again and no record or paper account restarts.

From 22.2 the night and the build write the short-term dip's setups beside the others on every index, a member-session clearing the index's floors whose 2-session RSI stands under 20 or whose fall over the drop's three sessions is at least one typical move, whatever its trend, at the provisional plan with its stop four typical moves under the close and no target, and every setup and every member's readings carry the nine readings the dip's grid reads (see: The short-term dip's setups clear its drop a grid step past the widest its sweep reads with no trend condition, and the ledger's history budget is raised to hold them). The history's budget is 1.5 gigabytes, over which the pullback's strength floor rises a grid step until it fits. A row written before 22.2 holds none of the nine until the history is built again with `--again`. 22.2's remedy, from main after the merge and before the night, runs the file, which migrates to 108 and runs the ledger's night step by hand over the newest night, then builds each index's history again and checks it:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-24-22.2-the-dip-in-the-ledger.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
```

each check run for MID and SML as for GSPC. No source a rule's version pins moves, so nothing is registered again and no record or paper account restarts.

### The SEC's facts and the filings refresh

From 17.3 the night refreshes the SEC's facts of the members that filed, after the close and before the night's report requests: it reads the archive's daily index for each weekday since it last read one, and asks the archive for the facts of each member whose filer filed a 10-Q, a 10-K or an amendment to either, or an 8-K or its amendment whose own page carries item 2.02, storing each fact not yet stored as first filed in `filed_fact` (see: The night refreshes the facts and the insiders' trades of the members that filed since its last read of the archive's daily index, after the close under its own limit). The archive posts a day's index at about 22:00 New York time, so a filing is refreshed on the next session's night. The refresh uses the archive's contact in `appsettings.Secrets.json`, the one the history pull uses; a night without it refreshes nothing and its row says so. Its row on the run page states the days read, the members refreshed, the facts stored and the documents asked of the archive, and its time is the row's own start and end; a refusal leaves the facts as they were and the days for the next night.

Before the first nightly refresh, and as the monthly run's catch-all, ask every filer the store knows once, the night's and the pulled companies', about 2,200 at the archive's ten requests a second, free and keyless:

```
dotnet run --project src/EquityBrief.Worker -- filings --whole
```

It records one run log row under `filings-whole`. Run without `--whole`, `filings` runs the night's refresh by hand over the three indices' members. The ledger's business readings read the facts filed before each setup's session (see: The SEC's facts are stored as first filed in a table the night reads, and a setup's business readings read those filed before its session), so build the ledger's history after the whole refresh.

From the 17.3 correction of 2026-10-27 a report the archive's facts answer carries no figure of is read from its own XBRL instance: the archive builds the facts answer from the filings after it disseminates them, and on 2026-10-27 it held none of 120 members' newest reports, 108 of them second-quarter 10-Qs filed from 2026-07-28 to 2026-08-06, though the archive lists every one (see: A report the archive's facts answer carries no figure of is read from the report's own XBRL instance). The night's refresh asks for the listing of such a report's documents and the instance it names, two requests at the archive's pace, and stores each figure filed with no dimension as first filed under the report. By hand, each member's report filed since a day that the store holds no fact of is read the same way, every weekday's index from that day through the newest the refresh has read asked again, refused while a night holds the store:

```
dotnet run --project src/EquityBrief.Worker -- filings --join-predecessors
```

It copies under each company that re-filed under a new SEC number its predecessor's facts the store already holds, for periods ending before the day its new filer's first report starts, where the two filers state at least 5 figures in common and each is within 5%, and prints each stock with the facts stored, the years gained, the figures in common and the widest gap, or why it was refused, and each stock left off with its reason and the joined facts taken out of it. It asks the archive for nothing, is refused while a night holds the store, and a second run stores and takes out nothing. It records one run log row under `filings-join` (see: A company that re-filed under a new SEC number carries its predecessor's facts up to the day its new filer's first report starts). A rule's history reads the joined facts once the ledger's history is built again.

```
dotnet run --project src/EquityBrief.Worker -- filings --instances --from 2026-01-02
```

It records one run log row under `filings-instances` naming the reports read, the facts stored and any it could not read.

From 17.12 the refresh stores beside the six measures the share count each filing's cover states, a row a day it stands for, which the ledger's valuation reading reads with each quarter's net income (see: The valuation reading reads the prices before the store's year at the store's scale from the history pulled for those years). A filer stating its count a class at a time holds none in the archive's facts, and its reading is none. 17.12's remedy runs the whole refresh once after its migration and then builds each index's history again with `--again` from 2019-01-02 to 2026-10-05, since a row the build wrote before holds no such reading; the night's rows written before the migration keep none. The reading reaches twelve quarters back, about three years, where the bar store holds one: the build reads the closes before the store's year off the pulled bars merged with the store's, and the night off the newest pull holding each member's first stored session, brought to the store's scale, so a purge of that pull leaves the night's reading none for the members it held until a pull holds those years again.

From 22.8 the refresh keeps beside them the four balance sheet lines, total assets, current assets, current liabilities and long-term debt, each for the day it stands for, the cost of sales beside gross profit, and every flow's six months, which a second quarter's cash flow statement alone states (see: The fundamentals scorecard scores every member on nine checks of its filings as first filed, and only the quality family's rule reads it). The night's fundamental readings step then writes every member's scorecard to `fundamental_score`, its nine checks of its filer's facts as first filed before the session, and the ledger reads nine readings of it on every setup. `scores` runs that step by hand over the newest night the store holds, refused while a night holds the store:

```
dotnet run --project src/EquityBrief.Worker -- scores
```

22.8's remedy, from main after the merge and before the night, runs the file, which migrates to 109, runs the whole refresh, about 2,121 requests of the archive in about 28 minutes, writes the newest night's scorecards and runs the ledger's night step by hand, then builds each index's history again and checks it:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-25-22.8-the-fundamentals-scorecard.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
```

each check run for MID and SML as for GSPC. A row written before 22.8 holds none of the nine readings until the history is built again with `--again`. No source a rule's version pins moves, so nothing is registered again and no record or paper account restarts.

From 22.9 the night reads Quality at a fair price on each of the three indices after the filings refresh scores every member again, writing `quality_night`, `quality_result` and `quality_holding` and making no request (see: Quality at a fair price holds the companies the scorecard rates strongest that are not dear against their own history, reshuffled on each month's first session). Its first night chooses each index's first holdings at that night's close, and a night run again for a session replaces what that session wrote. 22.9's remedy, from main after the merge and before the night, migrates to 110 and runs nothing else, so the first holdings are chosen by the night itself; restart the read surface after it, since Tonight reads the three stores:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-25-22.9-quality-at-a-fair-price.txt
```

From 22.13 the night reads the Fundamentals family on each of the three indices after Quality at a fair price's step, writing `improving_night`, `improving_result` and `improving_trade` and making no request (see: The Fundamentals family buys a company whose newly read filing lifts its scorecard to eight in nine, and flags one whose release reads better). Its first night reads the filings filed since the session before it, and a night run again for a session replaces what that session wrote. The fundamentals-first family's card, tile and trades leave Tonight, paper trading and Past picks with it, its rule running unchanged (see: Business first leaves Tonight, paper trading and Past picks while its rule keeps running out of sight). From the 22.14 correction of 2026-10-29 to 21.4 the Run page under every index stated, one line a night, how many picks business first's open trades held back on each of the three indices; 21.4, the next change that moved the S&P 400's and 600's pins, took the family out of the night and the line with it, its one open trade run out under its own plan (see: Business first leaves the night at the one move of the pins, its rows and record kept and its one open trade run out under its own plan). 22.13's remedy, from main after the merge and before the night, migrates to 112 and runs nothing else; restart the read surface after it, since Tonight reads the three stores:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-26-22.13-the-fundamentals-family.txt
```

From 22.11 a quality family is frozen on an index by the index family form, naming the family, the index and its live setting's five dials, `floor` in nine, `valuation` 0 off, 1 at or below its own median or 2 in its cheapest third, `trend` 1 on, `book` and `sale` 1 also on a filing; the form registers the live rule and every setting of the history test's grid one dial from it as a version at one instant, eight rules from the starting setting, and takes neither `--variants` nor `--replacing` (see: Each index's quality rule is frozen at its starting setting on the operator's word, with its one-step neighbours as versions). The night keeps each rule standing on the index under its own name from its next night, the provisional rule no longer kept there (see: A quality rule is registered as the family on its index and kept by the family's own step alone). Before the freeze the index's history test is run again from main and its answer recorded, so the card draws the answer its freeze followed. 22.11's remedy, on the operator's ruling of 2026-10-25, does this for the S&P 500 alone, the S&P 400's and 600's answers going to the operator first; run it from main after the merge and before the night, read the output for "remedy done", and restart the read surface after it:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-25-22.11-the-s-and-p-500-quality-freeze.txt
```

The S&P 400's and 600's remedy, on the operator's answers of the same day, freezes each at the starting setting with its seven one-step neighbours where a setting met the floors there, recording each index's answer at the starting setting as ruled in place of the proposal its run states, so the card draws the figures of the setting its freeze fixes (see: The S&P 400's and 600's quality rules are frozen at their starting settings on the operator's answer, as the S&P 500's was); run it as the first:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-25-22.11-the-s-and-p-400-and-600-quality-freezes.txt
```

From 22.3 the short-term dip is frozen on an index by the index family form, naming the family `dip`, the index, its live setting's seven dials as its sweep's keys state them and each version with `--variants`, the versions apart by `;`: `drop` the 2-session RSI's floor or a fall in typical moves written less than nothing, `trend` 200 or 50, `sell` 5 for the 5-session average, 65 for the RSI back above 65 or 1 for the first up close, named `exit` before 21.4 and read under either name so the dip's rules can state the hooks' exit beside their dials, `limit`, `stop`, `market` the level's place among the index's levels as the sweep's market dial orders them, nought for none, and `volume` the drop's volume level, nought where it is not read; each version is one of the live rule's one-step neighbours on the sweep's grid or its market variant, the live rule with its market setting off, and the form takes no `--replacing` (see: A dip rule is registered as the family on its index and kept by the dip's own step alone). The night keeps each rule standing on the index under its own name from its next night, the provisional rule no longer kept there. Before the freeze the answer of the run the freeze follows is recorded with its tester's verdict, so the card draws the figures of the setting it fixes. 22.3's remedy, on the operator's rulings of 2026-10-25, freezes each index at the setting its 22.2 run would run with every neighbour meeting the floors over the prices pulled from 2015-10-01 and the market variant (see: Each index's dip is frozen at the setting its sweep would run with the neighbours meeting the floors and the market variant as versions); run it from main after the merge and before the night, read the output for "remedy done", and restart the read surface after it:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-25-22.3-the-dip-freezes.txt
```

From 22.15 the Fundamentals family is frozen on an index by the index family form, naming the family `improving`, the index and its live setting's six dials, `buy` and `hold` in nine, `flag` 1 where a flag must have stood the night before, `rise` 1 where the score must stand above the filing before's, `faster` 1 where the sales growth must be faster than the quarter before's, and `limit` the most sessions a trade is held; the form registers the live rule and every setting of the history test's grid one dial from it as a version at one instant, refuses a setting off the grid, an index the family carries no rule for, other parameters, variants and a rule kept in the background, and writes nothing where it refuses (see: Each index's Fundamentals rule is frozen on the operator's answers of 2026-10-28 with its one-step neighbours as versions). The remedy records each index's answer from its history test of 2026-10-27 first, the S&P 500's at the starting setting as ruled and the S&P 400's and 600's at the proposals their runs stated, so each frozen card draws the figures of the setting its freeze fixes, and then freezes the three, nine rules on each index, every other level of each of the six dials being one dial from the live setting. Run from main after the merge while no writer runs, and restart the read surface after it.

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-29-22.15-the-fundamentals-freezes.txt
```

From 19.13 the same refresh reads the Form 4 and 4/A lines of each day's index it reads and asks the archive for each such filing whose line names a member's filer, one request a filing under the refresh's own limit, storing its table of shares a row a transaction in `insider_trade` under the issuer it names (see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted). A filing stored already is not asked again, so a day the limit stopped is read again the next night from the filings it had not reached, and each day read whole is recorded in `insider_read`; a filing the reader cannot read is named on the step's row with why and stores nothing. Once the refresh has stored its days, the ledger reads the four insider readings again for every setup of the night and every member's readings, and from 27.2c every member's sales growth and how far it moved from the quarter before's, so the Fundamentals rules judge a filing by its own growth on the night they first read it (see: The buy range of Quality and Fundamentals and the sales growth Fundamentals reads are corrected before the reshuffle of January 2027). The step's row counts the Form 4 filings asked beside the indexes, the 8-K pages and the facts, and the members whose sales growth was read from a newer filing.

The history before the nightly reader is read by hand from the SEC's quarterly insider transactions data sets, one request a quarter and one for the page that lists them, from 2018q1 through the newest quarter posted, each quarter's Forms 4 and 4/A of every company the store knows, the night's and the pulled companies', stored and the quarter recorded once all of it is:

```
dotnet run --project src/EquityBrief.Worker -- insiders-history
```

A quarter read once is not read again, so a run stopped on a refusal goes on from the first quarter it had not finished; `--from` and `--through` take a quarter, as 2026q3. With `--again` it reads every quarter its bounds take, those read already among them, and stores only the filings not stored, so a company the store has come to know since, as a member matched to its filer by the SEC's ticker file, gets its history, each quarter keeping its first record. The data sets hold shares, prices and the shares held after to two places where a filing states more. The days after the newest quarter posted, up to the newest day the refresh has read, are read by hand for every company the store knows, as the history reads them, at the archive's pace and under no limit, each day recorded once it is read whole and its asks and time printed:

```
dotnet run --project src/EquityBrief.Worker -- insiders --from 2026-10-01
```

`--through <yyyy-MM-dd>` stops at that day. With `--compare` the same read sets each filing the store holds already against its stored rows field by field and writes nothing, printing every field that differed with how many filings it differed on and the first 40 differences; a figure the data set holds to two places and the filing to more is named apart as past two places. Each asks nothing of the provider and calls no model, and each is refused while a night holds the store.

19.13's remedy, from main after the merge and before the night, runs the file, which migrates to 96, reads the history and the days since by hand, compares 2026q3, which both read, and runs the ledger's night step over the newest night; then builds each index's history again so every setup carries the four insider readings, checks it and works which readings go with winners again on each index:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-16-19.13-insider-trades.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
dotnet run --project src/EquityBrief.Worker -- loop-links --index GSPC
```

each check and each `loop-links` run for MID and SML as for GSPC. No source a rule's version pins moves, so nothing is registered again and no record or paper account restarts.

19.13's correction of 2026-10-16, from main after its merge and before the night, runs its file, which reads 19.13's days again for every company the store knows, asking only for the filings not stored, and runs the ledger's night step over the newest night; then builds each index's history again, since the readings' version moves:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-16-19.13-correction-every-company-read.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
```

The chart page correction of 2026-10-16, from main after its merge and with no night or off-peak run writing, runs its file, which migrates to 97, reads the SEC's ticker file, asks again on each index the members whose newest company row carries no filer, asks every filer's facts whole, reads the insiders' history again and the days since 2026-10-01 for every company the store knows, keeps each index's dividends from 2018 and runs the ledger's night step over the newest night; then builds each index's history again, since the filers newly matched bring their facts and their Forms 4, and checks it:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-16-19.11-correction-chart-page-figures.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
```

each check run for MID and SML as for GSPC. It asks the provider about 1,901 weighted calls, 396 for the 36 members' quarters at eleven an ask and about 1,505 for the dividends at one a member, and the SEC's archive the rest, free and keyless; no model call. No source a rule's version or the readings' version pins moves, so nothing is registered again.

### The walk-forward tester and the Loop page

From 17.4 the tester judges Part 0's procedures on the S&P 400 or 600 on years they never saw, and from 17.5 the trade autopsy's exits on every index, one index a run:

```
dotnet run --project src/EquityBrief.Worker -- loop-test --index GSPC
dotnet run --project src/EquityBrief.Worker -- loop-test --index MID
dotnet run --project src/EquityBrief.Worker -- loop-test --index SML --month 2026-10
```

Each test year from 2022 is a fold: the procedure, the breakout's or the drift's grid, the sector heavyweights' six settings in either design or from 19.9 the fundamentals-first family's 27 settings on every index, chooses a setting from the trades that ended before the year began, with the family floors in proportion to those years, and the choice is scored on the year against the index's rule today (see: A change is adopted only on test years the proposal never saw, and a search is judged as a procedure run year by year). The proposals for one rule are judged together by the gate's step-down, and each by its three screens (see: A proposal passes the tester on a block sign-flip test of its total edge after costs against the current rule, corrected within a run and held to a fixed bar across runs). The pullback's searches run for a time rather than over a set of tries, so they are not run inside a fold. Both sides of every comparison leave out the trades the paper accounts would refuse, and each stored test says how many (see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike): the rule's line on the console ends with its own count, `loop_proposal`, `loop_rule` and `long_search` hold the two counts in `rule_left_out` and `change_left_out`, and a test holding neither was run before the tester read those refusals, so its change takes a decline and no approval until the next run.

The trade autopsy runs in the same run (see: The trade autopsy proposes exits of a fixed menu that only a checkpoint widens, each tested as the procedure that chose it). It walks the breakout and the drift on every index, the S&P 400's and 600's provisional pullback, and the sector heavyweights' book on every index, each once under its own exit and once under each exit of the menu section 17 states, each fold ranking the exits above the rule's own on what ended before its year; the k-th proposal is the k-th exit each fold ranks, at most five a family, each with a finding in words. It reads the rule's own finished trades for its figures, how far they went for and against, when their best close came and how the stop's and the target's trades behaved first, and writes them to `loop_finding`. From 17.14 the S&P 500's pullback is walked as the swing filter at its open version's settings, read by value, and proposed exits as every family is, and each move of the newest shape proposal written for that version is tested in the same run (see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources). From 19.9 to 21.4 the fundamentals-first family was walked on every index over the pullback's base listings its rule kept at the setting it stood at, its 27 settings a procedure of the same run. From 21.5 the run reads it no more, the night computing it no longer, and reads the short-term dip's live rule under the swing families' menu through the dip's own walk and the two book families' live rules under their book menus through each book's own walk, on every index where a rule of each stands; from 21.16 every exit of the menu for the dip and the sale under the 200-day average for the two books is a change the family's night reads, put to you on the Loop page with its press as any change is (see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night) (see: Every change the engines propose is one its family's night reads, so each is put to the operator).

From 17.6 winners against losers runs over the same families in the same run (see: Winners against losers proposes a condition only where it beats a within-night shuffle of its own search). It reads every listing each rule makes over the history with its edge had it been taken and the ledger's readings of it, read through the catalogue as the night reads them, so the run reads the companies' sectors and the filed facts besides the history. Each fold searches its learning listings, each reading cut at its deciles either side and the pair beneath the best, and keeps only conditions above a within-night shuffle of its own search; the k-th proposal is the k-th condition each fold keeps, at most five a family, stated as the hooks a registration would carry. Each reading's spread over the finished listings is written to `loop_reading`. On a store whose facts table is not yet created, before 17.3's migration, the run stops on it: migrate first.

From 17.7 the learned score runs over the same families in the same run (see: A fitted statistical model is a rule). Each fold fits it on the ledger's finished setups of the family on all three indices whose paths ended before its year, so the ledger's history must be built first: on a store whose ledger holds too few finished setups no score is fitted, its proposals name no change, and on a store before 17.3's migration the run stops on the missing table. Its three proposals are the rule's list ordered by the score and the same with the lowest fifth or the lowest two fifths of the scores the fold learned on left off. Every score it fits is written to `loop_model` with its parameters whole and their hash, and `--print` prints each one's weight in words. From 17.15 the challenger's trees are fitted beside it on the same rows of each fold by FastTree, on one thread at a fixed seed, and bring the same three proposals named for the learned trees, each passing only where its total edge after costs over the test years is above the ridge score's proposal of its kind; their trees are written to `loop_model` under the kind `trees` with their text and hash, and a rule approved at them is ordered on the night by the trees read back from that row and walked by code (see: The learned score's challenger is a tree ensemble fitted by FastTree and scored by code from its stored trees, put only where it passes and earns more than the ridge score). The fit asks nothing of any provider and calls no model.

A run reads the pulled history as the sweeps read it, makes no request, and writes `loop_run`, `loop_proposal`, `loop_test`, `loop_finding`, `loop_reading` and `loop_model` in one transaction under the drain's lock; it refuses to start inside the night's window or while a night holds the store. On this machine a run on the S&P 500 took under a minute and one on the S&P 400 about twelve, most of it reading the pullback's candidates. `--month` names the month the run is for, the run's own month where it is left out, and `--print` prints each proposal's verdict, its test years and the autopsy's figures and writes nothing.

The Loop page under Universe draws the newest run for the index and month chosen: each family's rule today in the words its run stored, the autopsy's figures beneath it, and each proposal with its change or that it proposes none, its finding where an engine made it, its four parts each with its figure, its test years with the setting each fold chose, the difference the gate detects four times in five, and how many folds chose within a grid step of it; and beneath them each reading's spread, folded shut, and the learned score with its weight in words and its hash. From 17.9 the page takes your word on each passing proposal, as the section on approving a change below says.

From 19.4 the tester also tests every rule standing on an index, so each paper account carries a verdict (see: Every registered rule is tested each month on the test years, each variant against its live rule and each live rule against its benchmark):

```
dotnet run --project src/EquityBrief.Worker -- loop-rules --index GSPC
dotnet run --project src/EquityBrief.Worker -- loop-rules --index MID
dotnet run --project src/EquityBrief.Worker -- loop-rules --index SML --month 2026-10
```

It reads the register's rules standing on the index as the run begins and walks each over the test years at its own settings and hooks: the S&P 500's pullback as the swing filter at the open version's settings, the breakout and the drift at their places on their sweeps' grids, the sector heavyweights as books, the S&P 400's and 600's provisional and registered rules, the market-off variants among them, and the fundamentals-first family's provisional rule, from 19.9 at the setting and hooks an approval stored for it on the index. Each live or provisional rule is judged against its own benchmark and each variant against its live or provisional rule, a family's variants on the index read together by the step-down, at the proposals' bar and screens. From 21.1 a registered S&P 400 or 600 rule stating a level the extended grid's walk does not read is walked by its sweep's own reading at the setting and every level it states, as the record command replays a frozen rule, the run reading each such family once and printing that it does, a heavyweights book at a setting off its design's six at its own setting from the lay's full grid, and an S&P 500 pullback version's trade gate at the plan of its kind. A rule the history still cannot walk, one reading the analysts' estimates or a business's reported quarters among them, is written as not testable with the reading it lacks and the words naming what judges it instead, its record from its registration on paper trading and the Run page. It writes `loop_rule` and `loop_rule_year` and its run log row in one transaction under the drain's lock, adopts and retires nothing, makes no request and calls no model; it refuses to start inside the night's window or while a night holds the store, and `--print` prints each rule's verdict and writes nothing. From 21.1 it prints, whether or not it writes, for each rule reading a release reading its tone condition's trades and mean edge after costs before the local model's cutoff's year and from it, beside its opposite's, a release read whose results are not better or whose outlook was lowered or withdrawn, walked unregistered and written nowhere. Paper trading and each account's trade log read the newest run on the index. From 20.8 the drift's tone variant is walked as the drift is, each listing kept where the release the night of its session reads for its print reads better with its outlook not cut, under the reading version its registration names; a version whose history read is not complete keeps it not testable. The month's report states, for each rule reading a release reading, its total less the rule's in the test years before the local model's cutoff's year and from it, and the same for a proposal put whose change reads one, which the Loop page draws beneath it. From 23.2 it also writes `loop_rule`'s cap, span, newest session and judged year, and every unit of each walked rule's evidence to `loop_rule_unit`, in the same transaction.

From 23.2 the three indices' per-rule tests of a month are summed into one verdict a family beside each index's own (see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule):

```
dotnet run --project src/EquityBrief.Worker -- loop-pooled --month 2026-11
dotnet run --project src/EquityBrief.Worker -- loop-pooled --month 2026-11 --print
```

It reads each index's newest per-rule test of the month with the units it kept and sums each family's live or provisional rules on the three indices, each at its own settings, into blocks of 63 sessions counted from the test span's first session, read at the tester's bar and screens, the years it must be better in being every one those trades cover (see: The three-index history counts every year its trades cover); each kind of change registered on two or more indices, the settings a variant moves from its family's live rule on its index and which way, is summed beside them, a family's kinds read together by the step-down. A book's months count once a calendar month, a rule reading a release reading is judged from its cutoff's year, and a pass the other indices together gain nothing on names the index that carried it. An index whose test of the month was written before 23.2, and so kept no units, adds nothing and is named; tests whose sessions do not line up write nothing and say which. It writes `loop_pooled` and its run log row in one transaction under the drain's lock, changes no rule, makes no request and calls no model, and `--print` prints each verdict and writes nothing. The Loop page's summary draws each family's verdict under All three indexes together, and the scorecard beneath its two halves, each with the passes luck alone would bring a year. The monthly run runs it after the three per-rule tests.

From 23.7 the same per-rule test and verdict across the three run over the long history, the monthly run's last step after its report (see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours):

```
dotnet run --project src/EquityBrief.Worker -- loop-rules --long --index GSPC --print
dotnet run --project src/EquityBrief.Worker -- loop-pooled --long --month 2026-11
dotnet run --project src/EquityBrief.Worker -- loop-long --month 2026-11
```

`--long` reads the long history's reader scored from 2005 and judges each family on its own folds, the price families from 2008 and the drift and the filing-based families from 23.5's measured years; the families its walk reads off the standing history alone, the ranking, are written with the reason that they are read on the standing years alone; from the 24.19 correction of 2026-11-27 a rule ordered by the expected value of the setups like each listing is matched over the long ledger's settled setups to 2018 and the standing ledger's from 2019, a ridge score fitted for each long fold on its family's finished setups of all three indices ended before the fold's year, the pool read only for the families a rule on the index orders by it (see: The long test orders a rule by the expected value over the long ledger, a score fitted for each long fold); from the 24.19 correction of 2026-11-27 the books are laid over the long history with each filer's long facts beside its standing ones, as `loop-test --books` lays them (see: The monthly run's long test lays the books over the long history with the long facts, as the books' own long test lays them); from the 23.7 correction the dip and the S&P 400's and 600's rules needing the sweeps' own reads are laid out over the long history, the market series from the long pull with the standing pull's closes after it and the S&P 500 over the long history for the breadth the 400 and 600 read (see: The long test lays out the dip's and the S&P 400's and 600's own sweep readings over the long history). From the 23.7 correction each verdict prints and stores beside it the rule's trades against the index's own fund held over the same sessions, or says its walk hands no trade's last session (see: Every result over the long history is judged against the benchmark as ruled, with its index's own fund held over the same sessions as a second line). From 27.3a the test, on the standing history and with `--long`, trades as the live orders do: a rule whose registration states a plan walked under it on every index, a book's holdings bought in the range its live orders state, and a price strategy's trade set beside the same waiting order on every other stock of its index (see: A long test and its account from 2019 trade as the live orders do) (see: A price strategy's picks over past years are judged beside the same waiting order placed on every other stock of its index). Its rows sit beside the standing test's, marked as the long history's, and the month's report, the standing verdict across the three and paper trading's verdict read the standing rows alone. `loop-long` is the step by hand: it runs the long test on each index the month holds none for, cutting its sign vectors to the fewest once it has used half its three hours, then the verdict across the three over the long rows. From the 24.19 correction of 2026-11-27 it takes the indices smallest first, the S&P 600, the 400 and the 500, and each index's families the two books first, then those holding a registered variant, then the rest; it reads its cap before each family, writes every verdict judged before it, and writes each line of a family after it by name with the reason `not reached`, its words listing each; the next month's step takes the indices and families holding a line not reached first, so nothing is run by hand for them, and the verdict across the three waits for a month that reaches every line (see: The long test reads its cap before each family and keeps every verdict judged before it, each line it did not reach named and walked first the month after). From the 2026-12-07 correction the step run again for its month, by `loop-long --month` or the monthly run started again, holds an index only where its newest long run of the month reached every line; for one whose newest run holds a line not reached it walks only the families not reached, under a cap read from its own start, and writes a new run holding every line the earlier run judged, copied with its units and years, beside the lines it walks, the earlier rows left as written; the lines not reached and the next month's families taken first are read off each index's newest run alone, and once every index's newest run reaches every line the verdict across the three is summed (see: A long test run again for its month goes on from the families its index's newest run did not reach and carries every verdict that run judged). The step's time stands on its row on the run log.

On the operator's answer of 2026-11-14 to item 15, `--books` walks the index's live books alone, the heavyweights, Quality and Fundamentals, the last two over the long history with each filer's long facts beside its standing ones, each at the nine stops and take-profits. Each pick is read per dollar its stop risked from the buy's close, bought at the next open and charged its round trip, against the index's other members on the buy's session bought at the same open with their own stop and take-profit at the same moves and multiple, each sold at the first close past either or on the session the pick sold. It prints each choice from the family's first test year to 2018, from 2019 and over both, the one chosen on the years before 2019, the record box's sentence at it, and the points a month beside, and writes nothing:

```
dotnet run --project src/EquityBrief.Worker -- loop-rules --long --books --index GSPC --print
```

On the operator's ruling of 2026-11-14 on the books, each book is walked under the nine half exits as well, half sold at the take-profit and the stop on the other half then moved up to the buy, the other half sold by the book's own exit; the eighteen are chosen in points a month on the years from the family's first test year to 2018, the book's own exit printed beside them as the reference and never chosen, with how far the choice falls short of it from 2019 where it does; each is read per dollar risked beside, its benchmark's members walked the same way, and the record box's sentence counts the picks from 2019 alone, the years after the choice.

On the operator's answer of 2026-11-14 on the tables each book is walked under two more full exits beside today's, the take-profit at the multiple of the risk alone and at the first price the stock turned down at that far above the buy or more, and the heavyweights choose on 2019 to 2022 and are judged from 2023, from 24.8 on the operator's word of 2026-11-20 choosing over the long history on the S&P 500 from October 2018 and on the S&P 400 and 600 from their family's first test years, each to 2022, the funds' closes read from the long pull and each member's sector as it stood, the judged years unchanged; on their ruling of 2026-11-15 on the shapes today's full exit is printed as a reference and never chosen (see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at). Without `--print` the run walks each live book at the exit it trades alone and writes its record box, its points a month from the year after its exit was chosen, to `book_record`, which every book's card reads (see: A book's record box reads its months at the exit it trades in points a month from the year after its exit was chosen):

```
dotnet run --project src/EquityBrief.Worker -- loop-rules --long --books --index GSPC
```

From 19.12 the tester also works which readings go with winners on an index, which the Ledger page draws (see: Which readings go with winners is worked by the monthly run and stored, and the words move no rule):

```
dotnet run --project src/EquityBrief.Worker -- loop-links --index GSPC
dotnet run --project src/EquityBrief.Worker -- loop-links --index MID --month 2026-10
```

For each family the index's ledger holds settled setups of, and each reading of the catalogue, it works the reading's Spearman correlation at entry with the setup's result within each test year from 2022 holding at least 30 setups with the reading, the mean of those years and how many point its way, and the 95th percentile of the same mean's size with the results shuffled within each night, and says whether the reading goes with winners, with losers or with neither beyond the shuffle. It reads the ledger alone, writes `loop_link` and its run log row in one transaction under the drain's lock, changes no rule, makes no request and calls no model, refuses to start inside the night's window or while a night holds the store, and `--print` prints the readings beyond the shuffle and writes nothing. The monthly run works it on each index after its point-in-time checks.

From 20.8 the same run works what each release answer came to: each answer of each of the four questions over every family's settled setups on the index whose release the ledger read, a release whose reading was refused or is not held counted under not read, with the setups, the winners and their mean result and edge, split at the local model's cutoff by the day the SEC accepted the release, and writes them to `release_answer_edge` with the readings' rows. The years after the cutoff are the ones relied on, and the Ledger page draws both beside each other. Where no reading version's history read is complete it works none and its row says so; `--print` prints each answer's figures after the cutoff.

From 20.9 the tester also reads the idea generator's stored answers in the same run (see: The idea generator proposes conditions in the winners' grammar by closed labels code turns into levels, judged as a procedure inside each fold). The generator puts to the local model, for each family rule on the index, the tables each fold learned on, the autopsy's figures and each reading's spread with no ticker and no date, and over all finished data the same, about 24 prompts an index the first month and fewer after it, since a complete year's fold makes the same prompt each month and reads the answer stored. The model answers at most three ideas, each a reading of the catalogue, above or below, and a tenth from one to nine, and code turns each into a condition at that tenth's upper edge over the fold's own listings; the k-th proposal, "the idea generator, ranked k", is the k-th idea each fold's answer holds, judged with the family's other proposals and drawn on the Loop page with its finding naming the idea. The monthly run asks it on each index before the tester runs; by hand, while the history read is stopped, since it holds the local lock and the generator waits for it:

```
dotnet run --project src/EquityBrief.Worker -- loop-ideas --index GSPC
dotnet run --project src/EquityBrief.Worker -- loop-ideas --index MID
```

It reads the index as the tester does and runs no procedure, checks the newest reading pin as the local run does, asks each prompt its pin has not answered one at a time, asks an answer it cannot read once more, and stores each answer or its cause in `loop_idea` with one run log row under the local run's stage, kind `ideas` and the index, which the Run page's local model region draws. A run again over the same tables asks nothing. It refuses to start inside the night's window or while a night holds the store, and where LM Studio is not running, does not hold the model or the pin does not match, it asks nothing, says so on its row and the tester reads the answers stored before.

From 17.7 a pick's card on a family a score reaches draws, beneath the rule's record, the setups like the pick under its rule on its index, matched each night from the ledger on the readings weighing most in the newest run's score, with their mean edge, its interval and the rule's own mean beside it. Where the interval holds the rule's mean the card says "Not distinguishable from the rule's record", which will be the usual reading. The pick's rank under the score is drawn on the card, the Loop page and the stock's page only once one of the score's proposals has passed the tester on that index; until then each reads "Score not yet validated on this index". Before the first tester run fits a score the part says none has been fitted, and a part the night cannot read names why on the card while the card is written regardless.

### The engines' hooks

From 17.5 a registered family rule may state beside its own parameters the hooks every engine's proposals turn, each off where it is not stated (see: The engines' hooks are eight forms a registration states and all default off, and every source a rule pins moves only in a checkpoint that registers every rule reading it again): `exit`, an exit of the menu by its number, 0 or none for the rule's own; `also_<reading>_above` or `also_<reading>_below`, a reading of the ledger's catalogue by its column and the level a member passing the rule's own gates must also meet; `score_<reading>`, a weight on a reading, the rule's list ordered by the sum; and `score_floor`, the least score kept. The registrar refuses an exit the menu does not hold, and a hook beside a heavyweights rule's parameters, as a parameter its book does not read. No registered rule stands with a hook today; from 17.9 an approval stores hooks for an S&P 400 or 600 family's provisional rule, as the next section says. A rule whose hooks read readings is handed the night's from the ledger's catalogue, on the S&P 500 and on the S&P 400 and 600, and lists nothing on a night that supplies none; each trade it keeps stores the exit it was walked under in `family_trade.exit` or `index_rule_trade.exit`.

The hooks moved the S&P 500's breakout and drift evaluators' versions and every S&P 400 and 600 rule's, so 17.5's remedy registers the S&P 500's sixteen rules again, each replayed first over the nights since its record began and carrying its record on where every trade is reproduced; no S&P 400 or 600 rule stood registered.

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-09-17.5-the-hooks-registered-again.txt
```

From the operator's order of 2026-12-05 three hooks more, each off where it is not stated. `also_recipe_<n>_above` or `_below` names recipe n, worked on the night from the every-session table's sessions before it and the night's own readings (see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings). A book's rule may state a book's line: `book_rank_<reading>` with its weight, over nought for the highest first, and its nine cut points `book_cut_<reading>_1` to `_9`; `book_holds`; `book_stop` and `book_take_profit` together, nought for none, and `book_take_profit_half`; and `book_reshuffle` in sessions. A ranked line is registered on the Quality step alone, the Fundamentals step taking a line's stop and take-profit and the heavyweights' step those and its reshuffle, on the S&P 400 and 600 as on the S&P 500 but without `book_take_profit_half`, and the registrar refuses any other part on either (see: A book rule's registration states the parts of a book's line it trades by, each part it leaves out kept as the book trades today). And a plan's take-profit shape may be 4, in three parts at 1.5, 2 and 3 times the risk with the multiple 3, or 5, half at the multiple then the staged sales keeping the last part (see: The two take-profit shapes the operator added sell in three parts where no turned-down price stands above the buy, or keep the last part on the close reaching the half's price and the last staged level together). The three moved every rule's version, so the remedy registers every standing rule again under the replay over two copies that shows its trades unchanged, run as the replay over two copies below says, in one sitting with the merge and before the night, when nothing is writing.

```
powershell -File tools/remedy.ps1 tools/remedies/2026-12-05-24.37-the-rules-parts-registered-again.txt
```

### Approving a change, and the live alarm

From 17.9 a proposal that passed the tester in an index's newest run and states a change carries two presses on the Loop page: Approve, and Decline with a reason you type. A press writes your word as one row of `loop_decision` and nothing else (see: An approved change is applied by the night's own build on the index it was approved on alone). One approval a family a run is taken, a second word on a proposal is refused, and a proposal you declined is put to you again only once a later run reads a new complete block and it passes with that block (see: A declined proposal is put again once a new complete block has been added since the decline and it passes with that block). Approve is not offered on a sector heavyweights book, which changes by a freeze alone; the page says why beside it. From 17.14 the S&P 500's pullback takes a change of its hooks, which the night stores for the swing filter's page, its list kept and ordered by them and each pick walked under the exit it names, and a shape move, which the night opens as the filter's next version (see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources).

The night applies each approval at the start of the swing filter's step, before anything in it reads the register, from its own clean build. An S&P 400 or 600 swing family's change is written on top of the setting the family stands at, as a new row of `provisional_setting`, and the family lists at it from that night on, on that index alone; its cards name the change, and the record replayed at the setting before it is drawn as no record of the rule as it stands. From 17.13 a change to the S&P 500's breakout or drift is written the same way under `GSPC` and registered as the family's live rule in the same write: the family lists at it from that night, each pick walked under the exit it names, its card names the change, and the live rule keeps a record of its own from that night. The rule it replaced stays among the card's variants with its record kept, and the night that reaches the block of 63 sessions after the change retires it, unless you approved a restore first, which registers it again as the live rule. From 21.5 a family holding nine rules takes the change: the rule it replaces is retired and registered again unchanged under the background's name, runs on out of sight, counted outside the nine and by the family's luck correction, and retires on the night that reaches the block after the change. From 21.5 a change to every other family whose live rule stands registered on its index, a frozen S&P 400 or 600 swing or heavyweights family and the short-term dip, Quality at a fair price and the Fundamentals family on any index, is registered the same way, as the family's live rule again at the change, a frozen swing rule's change stating hooks alone and a frozen heavyweights book's the sale under the 200-day average. The night registers a change whatever the hour: started before midnight UTC its registration counts from the night's session and the night reads it, and from the 21.5 correction of 2026-11-11 started after midnight UTC, as every night is while the clocks stand at Eastern Standard Time, it counts from the session after the night's and the night reads the register as it stood when it started, so the change is first run the next night. A night run again for an earlier session answers no approval and retires nothing (see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine) (see: An approved change answered after midnight UTC registers that night and is first read the night after, and a night run again for an earlier session answers none). Every answer is a row of `loop_applied`, which the Loop page draws beside your word: applied with the setting the family now stands at, or refused with why. To apply your provisional S&P 400 and 600 approvals before the night, run the same step by hand; it leaves the S&P 500's and every registration for the night:

```
dotnet run --project src/EquityBrief.Worker -- loop-apply
```

It prints each answer, makes no request and writes nothing but `provisional_setting`, `loop_applied` and its run log row, under a run named `loop-apply-by-hand-` and its instant. From 19.9 to 21.4 the fundamentals-first family took a change of its setting, one of its 27, and of its hooks on every index, applied by hand as by the night; from 21.5, the night computing the family no longer, a change to it is refused with why (see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night). The setting `EquityBrief:Loop:Adopt` in the worker's `appsettings.json` ships as `on approval`, and the step then applies nothing you have not approved; set to `automatic` it also applies, with no word, the strongest proposal that passed in a family of an index's newest run, one a family a run. Any other word stops the step and is named on the night's row (see: Every change to a rule waits for the operator's approval on the Loop page, and the automatic mode ships off).

From 24.2 on every day from 15 Nov 2026 on, from 27.2 with no last day, the Improvement loop, the Monthly check-up until 24.16, offers no Approve and no restore and says why in their place: a strategy changes only on your own word for that one change, and the page to give it from is not built yet (see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker). Until that page stands, a change the operator gave their word for is made by the `register --replace-live` command below, through a remedy (see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use). A press of either is refused with nothing written; Decline is still written. The step, by the night or by hand, answers every approval and restore waiting refused with the same words, and registers nothing and stores no setting (see: An approval inside the rule freeze is refused and replaces no live rule).

The live alarm reads each live rule's trades by the month they ended in, a sector heavyweights book's holdings by quarter, once the month has closed and every trade in it holds its edge, against the reference of the newest tester run on its index: the rule today's trades over that run's test years (see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running). Two counted months running under the floor flag the rule above its index's Tonight and on the Loop page, where each month stands against its floor. The flag changes nothing by itself. Where an approval changed the flagged rule, the Loop page offers to restore the setting before the newest change, and your approval of the restore is applied as a change is. A family no tester run has stored a reference for is read by no alarm, so the alarm starts on each index after its first run of 17.9's tester.

### The monthly run

From 17.10 the loop runs once a month: the SEC's facts asked whole, from the 17.3 correction of 2026-10-16 after the SEC's own ticker file is read, from 21.12 with the quarters of each member whose filer is none or not the file's asked again between the two and each member's report the store holds no fact of since the first of the month before read from its own instance after them, from 21.12 the dividends of each member no run has kept one for, every index's history written again beside the standing one, each index's point-in-time check, from 19.12 which readings go with winners on each index, from 20.9 the idea generator on each index, each index's tester run, from 19.4 each index's per-rule test, from 23.2 the one verdict across the three indices, and the month's report, a step at a time (see: The monthly run refreshes the SEC's facts and writes each index's history again before its point-in-time check, and puts at most one proposal a family an index to the operator). Run it from the repository root on main, as the night is run, and it builds and runs a clean copy of main's commit:

```powershell
tools/monthly.ps1
```

```bash
tools/monthly
```

`--month <yyyy-MM>` names the month, and with none it is the month of today's session; `--check` prints what it would build and run, and whether hours are given, and runs nothing. A checkout off main, or holding a commit origin/main does not have, is refused before any worker exists. Each step writes one run log row under a stage of its own, `loop-month-` and the step's name, beneath a run named `loop-month-`, the month and the instant it started: `facts`, from 21.12 `dividends`, `history`, `check-GSPC`, `check-MID` and `check-SML`, from 19.12 `links-GSPC`, `links-MID` and `links-SML`, from 20.9 `ideas-GSPC`, `ideas-MID` and `ideas-SML`, `test-GSPC`, `test-MID` and `test-SML`, from 19.4 `rules-GSPC`, `rules-MID` and `rules-SML`, and `report`. A generator's step holds whatever the local model came to, its words saying how many prompts were answered and refused or why none was asked, so LM Studio not running stops no test; start it and run `loop-ideas` and the tester again by hand where a month's ideas matter. The history step computes every index's history again over the span the standing build wrote before writing any of it, and writes it only where no family on any index holds fewer setups with a benchmark than the standing build less the larger of 0.5 per cent of them and 10 (see: The monthly run writes the history again only where no family on any index loses more than half a per cent of its benchmarks or ten setups); otherwise it writes nothing, keeps the standing history and names each family short with both counts. A step that does not hold stops the run and says why on its row, on the run's output and on the Run page's checklist: the archive refusing the facts, a history kept unwritten, a point-in-time check naming a difference or a tester run or a per-rule test that does not finish. Running it again for the month goes on from the first step no try held and runs every step from it, so a check an earlier try held runs again on a history written after it (see: A monthly run started again runs every step from the first one no try of the month held); after a kept history, find what moved before running it again, and write the history by hand with `--again` only once the cause is known. It waits while a night holds its lock or a step would run into the night's window, and holds the drain's lock while a step runs, so a press on a page waits for the step to end; the history's, the readings', the generator's, the testers' and the per-rule tests' steps take that lock themselves for each chunk they write. The generator's steps hold the local lock while they ask, so a history read running then makes them wait; the run starts at 12:00 UTC, after a read stopped at 07:00 in New York. The facts need the archive's contact in `appsettings.Secrets.json`, as the filings refresh does, and without it the run stops at that step and says so. November's run of 2026-11-07 took the facts 22 minutes, the history 2 hours 32 minutes for the three indices, the three checks 2 hours 38 minutes together, the readings 32 minutes, the generator 1 hour 16 minutes, the three tester runs 3 hours 37 minutes and the per-rule tests about 40 minutes an index, about 13 hours in all.

From the 17.10 correction of 2026-11-08 the worker keeps its own log, `data/loop/<month>/run.log` beside the month's report: every line the run and its steps print, stamped with the UTC instant it ends, the console given the same line (see: The monthly run writes its own stamped log and says every ten minutes that a step still runs). Each step says when it starts, says every ten minutes while it runs `still running, <n> min in`, and says how long it took when it ends. Read the run's progress there, never from the store while it writes: a step with a line in the last fifteen minutes is running, and one with none for longer has stopped. The ten minutes are a wait, and under a step's load its lines came 10 to 13.5 minutes apart in November's run.

From 21.12 the two steps that ask the provider print their asks before the first request: the facts step `quarters: <n> ask(s) of the <m> member(s) whose newest company row carries no filer or another than the SEC's own ticker file's, at most <w> weighted call(s)`, at most 220 asks a run with the rest left to the next run, and the dividends step `dividends: asks about <w> weighted call(s) of the provider's 100,000 a day: ...`, one a member no run has kept a dividend for, from 2018-01-01. These replace running `quarters --refetch-unfiled`, `quarters --refetch-misfiled`, `filings --instances` and `dividends --history` by hand after a month's changes, which still work as before (see: The monthly run asks the quarters of each member whose filer is none or not the SEC's own and the dividends of each member none were kept for, each ask stated before the first).

The report is `data/loop/<month>/report.txt`: for each family on each index the one proposal put to you, the strongest that passed by its adjusted p-value with its change in words and beneath it how many trades its test left out of each side because the paper accounts would refuse them, or that none passed, and an index with no tester run for the month named as such. The Loop page draws the same runs, with the presses on the proposals put to you. Nothing is merged to main while the monthly run is writing, as for a night.

**Splitting it over nights, from 27.0a.** Held to half the cores, a whole run is put at 21 to 36 hours and its sums at 9 to 18. To give both only the nights, and to take that back:

```powershell
tools/monthly.ps1 --hours nights
tools/monthly.ps1 --hours all
```

Each writes one word to `data/monthly-hours`, starts nothing, and is read by the run and its sums before each step, so it may be given before a run or while one goes, and `--check` says which stands (see: The monthly run and its sums may be given hours to work in, and the scheduler lets its task run for 6 days). The nights are 10 pm to 8 am Eastern on Saturday and Sunday, and after a night of the week from the end of the picks proof, 08:15 UTC, to 8 am, so a run the scheduler starts at 7 am on its Saturday begins inside Saturday morning's. Given them:

- a step starts only where it should end by 8 am, put at what its newest run that held took, twice that for one from before 21 Dec 2026, when the long jobs took every core. Otherwise it waits and says so, `loop-month: history, put at 334 min, waits until its hours open at 10:00 pm ET on Sat 2 Jan`, looking again each minute;
- a step longer than a whole night's hours starts in the first of them and runs past 8 am, because a step cannot stop half way;
- a step that asks the local model ends by 10:00 UTC on a weekday, before the off-peak run starts its labelling at 10:05;
- no step starts while the work after the night or the AI stock picker goes or waits to begin, and between its steps the run holds nothing, so both start on time.

A step still going at 10:05 UTC on a weekday keeps that morning's drain of reports waiting until it ends, where it is one the run holds the drain's lock for. A merge carrying a migration waits until the run and its sums have ended, and any other merge until the step going has. If the machine restarts, run `tools/monthly.ps1` again: the run goes on from the first step no try held, and its sums start from the beginning.

**Scheduling it.** The first Saturday of every month at 12:00 UTC, after Friday's night, its labeller and its copy have finished. On Windows the trigger is weekly on Saturday with its start boundary pinned in UTC, as the night's is, and the action runs the script only on the month's first seven days, its output kept as every job's is as well as in the month's own log. The task's limit is 6 days, so a run split over a week's nights ends inside it and starts its sums; at its limit the scheduler ends the shell and its redirect and not the worker, so the job's own file stops while the month's log goes on, and no sums start:

```powershell
$root    = 'E:\Stock Analysis  Tool Ideas\EquityBrief'
$action  = New-ScheduledTaskAction -Execute 'powershell.exe' `
             -Argument "-NoProfile -ExecutionPolicy Bypass -Command `"if ((Get-Date).ToUniversalTime().Day -le 7) { & '$root\tools\scheduled.ps1' monthly }`"" `
             -WorkingDirectory $root
$trigger = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Saturday -At 8am
$trigger.StartBoundary = '2026-11-07T12:00:00Z'
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable `
             -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
             -ExecutionTimeLimit (New-TimeSpan -Days 6)
Register-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief monthly' -Action $action `
             -Trigger $trigger -Settings $settings
```

A task registered with the 18 hours it carried before 27.0a takes the 6 days from `tools/register-tasks.ps1`, which sets that limit, starts nothing and takes seconds. Run it before the first Saturday the longer run is due.

Name the principal as the night's registration does where the machine may be signed out on a Saturday. On macOS the job runs every hour and the script decides, as the night's does:

```xml
<!-- ~/Library/LaunchAgents/dev.equitybrief.monthly.plist -->
<plist version="1.0"><dict>
  <key>Label</key><string>dev.equitybrief.monthly</string>
  <key>ProgramArguments</key>
  <array>
    <string>/bin/bash</string>
    <string>-lc</string>
    <string>[ "$(date -u +%u)" = 6 ] &amp;&amp; [ "$(date -u +%d)" -le 7 ] &amp;&amp; [ "$(date -u +%H)" = 12 ] &amp;&amp; exec "$HOME/EquityBrief/tools/scheduled" monthly</string>
  </array>
  <key>StartCalendarInterval</key><dict><key>Minute</key><integer>0</integer></dict>
  <key>RunAtLoad</key><false/>
</dict></plist>
```

Load it with `launchctl load ~/Library/LaunchAgents/dev.equitybrief.monthly.plist`. The scheduler's first run is read on the Loop page when it comes.

### The off-peak run

The night queues its six report requests and stops: it starts no drain and no labeller (see: The night queues its report requests and starts neither the drain nor the labeller, and the off-peak run starts both five minutes after each peak window ends). The off-peak run does both five minutes after each of the research model's peak windows ends, every day of the week, at 04:05 and 10:05 UTC under the shipped windows of 01:00 to 04:00 and 06:00 to 10:00, from a clean copy of main's own commit as the night is built. A weekday night's reports are written from 04:05, and a Friday night's on the Saturday:

```
tools/offpeak.ps1
```

It runs the worker's `off-peak` verb from that copy, whose steps are, in order: the newest night's order changes where no run wrote them or the last one failed, `order-changes --missing`; the stocks the night had no price for, `late-bars --live`; from 28.5c the tests that only repeat their rule or can't get enough trades, `tests-end --word`; the news labels, `label-news`; the analysts' ratings of the members asked longest ago, `analysts-refresh`; FINRA's newest short interest, `short-interest`; the companies' names once a week, `names`; the queued reports, `drain`; and the review of the nights with none and their cards' past setups, `review --pending --word` (see: The off-peak run writes the queued reports before it reviews the nights, and reviews every night holding a listed pick and no review). Each does what it does run by hand, as a run of its own with its calls and spend on its own rows; a step that stops leaves the steps after it to run, and the drain waits out any peak window it starts in. `--check` prints what it would build and run and runs nothing. It builds main's own commit whatever branch the checkout is on, its line naming the branch where the checkout is on one, so a session at work on a branch when it starts neither stops it nor has its branch built; a main holding a commit origin/main does not have is refused before any worker exists. Nothing is merged to main while it is going, as for a night.

**Starting it from the queue page, and seeing it run.** The queue page opens on the off-peak run: the step it is on and how long that has taken, each step before it, whether it is waiting for the cheap price and until when, and the lines it has printed with their times, read again every 5 seconds. Run it now starts one at once from the worker built beside the read surface. It is refused, with why, while one is going, while a night or the AI stock picker after it runs and inside a peak window (see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes). By hand, from a build of `main`, where a second started while one is going answers 3 and starts nothing:

```
dotnet run --project src/EquityBrief.Worker -c Release -- off-peak
```

Each run keeps its own log, whichever way it was started, as `data/offpeak/<UTC start>.log`: an instant, whether the line is a step starting, a step ending with what it exited with, a line a step printed or the run's end, and the text, apart by tabs. The newest is the one the page draws. `data/offpeak/offpeak.lock` is held while a run goes and names nothing once it has ended. As a run starts it removes the runs before it whose steps all ended at nought, and one a step of which stopped, or that never ended, once it is 30 days old (see: A scheduled job's log is removed as its next run starts, and one that ended in an error is kept 30 days).

**Scheduling it.** Every day at 04:05 and 10:05 UTC, each start boundary pinned in UTC as the night's is, its output kept as every job's is. Its limit is 12 hours, since a run started before a peak window waits the window out, five hours on a weekday night, and goes on with the reports that waited; the next slot starts nothing while it goes. A change to the research model's peak windows in the settings moves these times, and the task is registered again with the new ones:

```powershell
$root    = 'E:\Stock Analysis  Tool Ideas\EquityBrief'
$action  = New-ScheduledTaskAction -Execute 'powershell.exe' `
             -Argument "-NoProfile -ExecutionPolicy Bypass -Command `"& '$root\tools\scheduled.ps1' offpeak`"" `
             -WorkingDirectory $root
$early   = New-ScheduledTaskTrigger -Daily -At 12:05am
$early.StartBoundary = '2026-10-14T04:05:00Z'
$late    = New-ScheduledTaskTrigger -Daily -At 6:05am
$late.StartBoundary = '2026-10-14T10:05:00Z'
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable `
             -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
             -ExecutionTimeLimit (New-TimeSpan -Hours 12)
Register-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief offpeak' -Action $action `
             -Trigger $early, $late -Settings $settings
```

A task registered with the six hours it carried before takes the 12 without registering it again:

```powershell
$task = Get-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief offpeak'
$task.Settings.ExecutionTimeLimit = 'PT12H'
Set-ScheduledTask -InputObject $task
```

On macOS the job runs every hour at five past and the script runs at 04 and 10 UTC alone:

```xml
<!-- ~/Library/LaunchAgents/dev.equitybrief.offpeak.plist -->
<plist version="1.0"><dict>
  <key>Label</key><string>dev.equitybrief.offpeak</string>
  <key>ProgramArguments</key>
  <array>
    <string>/bin/bash</string>
    <string>-lc</string>
    <string>case "$(date -u +%H)" in 04|10) exec "$HOME/EquityBrief/tools/scheduled" offpeak ;; esac</string>
  </array>
  <key>StartCalendarInterval</key><dict><key>Minute</key><integer>5</integer></dict>
  <key>RunAtLoad</key><false/>
</dict></plist>
```

Load it with `launchctl load ~/Library/LaunchAgents/dev.equitybrief.offpeak.plist`. The queue page states a queue of the night's requests alone as starting at the next run, and the run page the labeller's line once it has run.

**Writing one report now.** Each outstanding row on the queue page carries Write now, which starts the drain on that one request at once, ahead of the rest, as `drain --now <TICKER>` run by hand does. Inside a peak window the page first says when the window ends and how many times the off-peak price the report costs, and the press goes only once that is confirmed; the drain then writes it at the peak price, as `drain --now <TICKER> --at-peak` does by hand, and each call's price on the run page shows what was paid (see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now). A drain waiting out a peak window lets its lock go while it waits, so a Write now press is never held behind it.

### The verdict sums

The verdict sums work beside a rule's record how bumpy following it would have been, as section 13.17 of the architecture describes: the Treasury's 3-month bills, one request a year; each live rule walked as one account over its long test's years to 2018 and over its years from 2019, both read off the one walk the long test makes of it, and its live account as Accounts walks it; each with its value at each week's last close, its Sharpe ratio against the bills, its worst fall from a high with the weeks back, and its index's fund held over the same sessions worked the same way (see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw). Run it from the repository root, as the night is run, and it builds and runs a clean copy of main's commit:

```powershell
tools/verdict-sums.ps1
```

```bash
tools/verdict-sums
```

`--proof` reads the store and the Treasury, writes no row, and writes the proof page `data/verdict-sums/<run>.html`, a new file each run and none removed, to open in a browser. `--check` prints what it would build and run and runs nothing. It builds main's own commit whatever branch the checkout is on, its line naming the branch, and a main holding a commit origin/main does not have is refused before any worker exists; it reads no secrets file, since nothing it asks needs a key.

The worker's `verdict-sums` verb waits by itself, before it begins and at each safe point between two lines, for the night, the work after it, the AI stock picker, the picks proof, the site sweep, a fill check and the monthly run, whoever started them, printing `verdict-sums: waits until <run> has finished` and, where one appears while it works, `verdict-sums: stops at a safe point until <run> has finished`. The picker, the work after the night and a monthly run between its hours count while they only say they wait, since the first two begin once no run is writing and would otherwise wait for the sums' own end (see: A sums run also waits for the work after the night, and for a picker or a monthly run that only says it waits). Where the monthly run was given the nights, the sums keep them too and say `until its hours open at` the time. While it waits it holds `data/waiting/verdict-sums-<process>.lock` and names nothing under `data/running/`, so it holds back no other run and no merge, and it names itself under `running/` only as its wait ends (see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins). A second sums run started while one waits or runs prints `verdict-sums: another sums run, process <n>, is waiting or running, so this one ends` and ends at nought. A stored run writes one run log row under the stage `verdict-sums`, `partial` where the Treasury refused a year, naming the first year refused, and `ok` otherwise. The long half reads being rebuilt, and none of its trades is walked, until a build of the S&P 500's long ledger on or after 24 Nov 2026 has been followed by a long per-rule test of the pullback (see: A half of the long history reads being rebuilt until a sums run follows its index's long ledger rebuild). `--treasury <folder>` on the worker's verb reads the Treasury's yearly files captured there as `treasury-<year>.csv` in place of asking the Treasury.

From 26.14a a run works only what moved since the newest finished run and keeps every other figure as it was, storing beside each line what it was worked from (see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand). Its last line and its run log row say how many lines it kept, how many it worked, its time, and what moved. A change to the sums' own sources moves every line, so the first run after one takes as long as a full run did. What a line was worked from, the newest run's first, less the rows of the family `prices`, each of which holds every stock's opens, highs and lows and is far too long to print:

```sql
SELECT run_id, index_code, family, half, through, worked_run, basis FROM verdict_basis
WHERE family <> 'prices'
ORDER BY run_id DESC, index_code, family, half;
```

**Scheduling it.** It has no task of its own. `tools/monthly` and `tools/monthly.ps1`, which hands its work to it, start the sums as a process of their own once the monthly run has ended, through `tools/scheduled verdict-sums` so that run's output is kept as a scheduled job's is, and the monthly task ends without waiting for them. So a figure the pages draw from the sums stands as the newest monthly run's sums worked it until the next. The Run page draws the sums' row beside the monthly run's: on or off as the monthly task is, its last run the newest the monthly script started and what that came to, and its next time "After the monthly run at" the monthly task's next. It needs no look of its own, the monthly run's row saying whatever its task needs; a sums run that ended in an error still says so on its row. Until the correction of 2026-12-20 a task of its own, `EquityBrief verdict sums`, also started them on Saturdays at 14:00 UTC; `tools/register-tasks` removes it, as the scheduled tasks' part above says, and on macOS its agent is removed with `launchctl unload ~/Library/LaunchAgents/dev.equitybrief.verdict-sums.plist` and the file deleted.

### The month's winners

From 28.6 the page under Records draws the ten stocks of each index that rose most in each month from January 2019, with one reason a stock (see: A month's winner that was missed has one reason of six and the months run from January 2019). Nothing is run by hand for a new month: `tools/verdict-sums` starts `tools/scheduled month-winners` as the sums end, and it works each month that has ended and is not kept yet. Its row on the Run page stands beneath the sums' own, and its output is kept under `data/logs/month-winners/`. It waits for the night, the picker, the picks proof, the sweep and a fill check as a run started by hand does, whoever starts it, so a sums run that ends near one of them holds nothing up.

The months to December 2026 are worked once, by hand, and only then does the job above add to them:

```
dotnet run --project src/EquityBrief.Worker -- month-winners --past --index SML --print
dotnet run --project src/EquityBrief.Worker -- month-winners --past
```

`--print` writes each month's ten with their reasons to the output and stores nothing. `--index` works one index, and `--past --again` works every month to December 2026 again, beside the first working and read in its place. Each of these months is read off the newest verdict sums: every order each strategy would have placed since January 2019 at the settings it ran the day the sums worked it, with what its account did with it (see: A month to December 2026 shows what today's settings would have done and a later one what the paper accounts did). An index whose accounts do not come out at what the sums stored keeps nothing, and the line says which strategy's and by how much. A month the newest sums do not reach says so, and is worked at the first run after the sums that do. A month from January 2027 is read off the paper accounts themselves and needs no sums.

Each month's ten, the newest working of each:

```sql
SELECT w.index_code, w.month, w.place, w.ticker, ROUND(w.rose * 100, 1) AS rose, w.reason, w.family
FROM month_winner AS w
WHERE w.run_id = (SELECT n.run_id FROM month_winner AS n WHERE n.index_code = w.index_code AND n.month = w.month ORDER BY n.worked_at DESC, n.run_id DESC LIMIT 1)
ORDER BY w.index_code, w.month DESC, w.place;
```

### The local run

From 20.1 the local model reads documents for the rules in a process of its own, never inside the night (see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers). From the correction of 2026-12-20 it runs at its late slot alone, Monday to Saturday at 21:40 UTC, asking nothing after 22:50 and writing its row by 22:55, before the night's window; the early slot, Monday to Friday at 12:05 UTC, is started by no task, and `--slot early` is refused (see: The local run runs at its late slot alone, and no task or script starts its early slot). It is built from a clean copy of main's own commit as the off-peak run is, and each form runs the worker's `local-run` verb:

```
tools/localrun.ps1 --slot late
tools/localrun.ps1 --pin
tools/localrun.ps1 --twice
```

`--pin` writes a reading version. It hashes the model's file whole under LM Studio's models folder, which took 211 seconds for Gemma 4's 14 GB file, asks the model one probe and reads the runtime's name and version off its answer, kept on the row as a record, and writes a row to `reading_pin` where the model, its file, the instruction or the window differs from the newest pin, and none where nothing does: an update of LM Studio or its engine alone writes none, since from the operator's ruling of 2026-10-23 the runtime is compared with nothing (see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers). Run it once after 20.1 merges, with LM Studio running and holding the model the local profile names, and again after the model or its window is changed on purpose. A run that finds the model not loaded loads it at its profile's context, unloading any other model first, and unloads it at its end only where it loaded it, so the runtime is left as the run found it. `--twice` reads every stored results release twice under the pin and states how many were answered alike, writing a run row and no reading.

A slot checks the newest pin before it reads anything: the model the profile names, the model's file by its size and modified instant, hashed whole where either differs from the pin's and on the first run of each ISO week in UTC, and the instruction's version. Any difference refuses the run and its row names the part; an answer whose model is not the pin's ends the run the same way, and one under another runtime is read as the pin's. A refusal after a deliberate change is answered by `--pin`. From the second 20.3 correction of 2026-10-22 the window the profile loads the model at is compared too, the run reads LM Studio's list before each release and loads the model again at the pin's window wherever LM Studio holds it at another, which it does itself at its own saved window after an update or on a request with nothing loaded, and a refusal past another window ends the run naming both windows, its release left unread for the next run (see: A reading is taken only at the window its pin names, and the model is loaded again at it wherever it is held at another). From 20.2 a slot first fetches the members' results releases the SEC accepted since the slot before, below, and 20.3 adds their reading.

Each run writes one row on the run log under `local-run`, which the Run page's Local model region draws: its kind, start and end, what it fetched and read, its refused answers by cause, its median and slowest seconds a call, the pin it read, how it checked the model's file and what it came to. LM Studio not running, or not holding the model, ends the run and its row says so, and the night is not touched. The local run takes none of the night's, the drain's or the monthly run's locks: it waits to write while one is held, and one local process calls the model at a time by `data/drains/local.lock`. Nothing is merged to main while it is writing, as for a night.

**The members' results releases.** From 20.2 each slot fetches, before it checks the pin, the results releases of the three indices' members (see: A member's results release is the EX-99 exhibit of its 8-K carrying item 2.02, stored compressed with the instant the SEC accepted it). The early slot reads the archive's daily index for each weekday from the day after the newest it read through the day before its own, at most ten, and asks each member's 8-K or 8-K/A on it for its own page, and where the page's items carry 2.02, for its exhibit; the late slot reads the current 8-K feed back to the start of the late slot before it, at most ten pages of a hundred filings, and asks a page only for a member's results. From the correction of 2026-12-20, with no task starting the early slot, the late slot then reads the daily index of each weekday as the early slot would have, so a release the feed's ten pages did not reach back to is still kept. Each release is stored once in `release_document` by its accession, its text compressed beside its hash, under the instant the SEC accepted it, and each day read in `release_day`. The requests are the SEC's, free and keyless, at ten a second under the archive's contact the worker's secrets file names, which the script hands the copy; a slot without the contact is refused before it asks anything. A slot's row counts the releases it stored and the SEC's documents it asked for. A day the archive has not posted yet ends the early slot's fetch there and is read by the next; a refusal ends the fetch, the row saying `fetch refused` with why, and the next slot reads the day again.

The history back over the ledger's years is fetched by hand from main, outside the night, since no slot reaches back past the week before its own:

```
dotnet run --project src/EquityBrief.Worker -- releases --history --from 2019-01-02 --until 07:00
```

It reads each ledger filer's submissions from the day `--from` names, with a further page where its filings reach the twelve months before the filer's first session in the ledger, and stores every release from the newest before that session through its last session, at ten a second under the archive's contact. The fetch of 2026-10-18 stored 45,282 releases of 1,977 filers over 93,463 requests in ten and a half hours, about 2.5 requests a second, the exhibits' own size slowing it under that pace, and 0.46 GB of compressed text; 20.0's sample had estimated about 38,400 releases, 79,000 requests, 2.2 hours and 0.39 GB. `--until` takes your own time in New York as `HH:mm` and stops cleanly at the first instant it comes round, printing that instant in UTC; a run stopped there, or on a refusal, goes on from where it stopped when it is run again, since a release stored once is never asked for again and a filer's submissions are read again whole. It pauses while the night holds its lock or would reach its window, and while a slot holds the local model's lock, and writes one row on the run log under `release-history` with the releases it stored, its requests and why it stopped. It calls no model and asks nothing of the provider, so it needs neither LM Studio nor the GPU, and it is refused without the archive's contact.

**Reading the releases.** From 20.3 a slot, after its fetch and its pin's check, reads the releases the SEC accepted in the seven days before its day that no reading under the newest pin holds, newest first, each with its names and dates removed, and keeps each one's four words, or the cause it was refused for, in `release_reading` (see: A release is read with every name and date in it replaced by a neutral word wherever it stands, and product names kept). The anonymiser's version is part of the instruction's, so once 20.3 merges the newest pin no longer matches and every slot refuses naming the prompt until a new pin is written; the slots go on fetching meanwhile. So it is again once the 20.3 correction of 2026-10-19 merges: its remedy writes pin 3 and reads the history again from its first release under it, pin 2's readings kept and read by nothing once pin 3's read is complete. After the merge, each from main's clean copy outside the night, in this order:

```
tools/migrate.ps1
dotnet run --project src/EquityBrief.Worker -- releases --names
dotnet run --project src/EquityBrief.Worker -- releases --reference --out data/release-reference
tools/localrun.ps1 --pin
dotnet run --project src/EquityBrief.Worker -- releases --read --history
```

`--names` reads each stored release's filer's names, now and before, and its tickers off its submissions, one request a filer at the archive's pace, writing `release_filer` and one row under `release-names`; `--again` reads every filer again. `--reference` writes the reference set's 100 releases into the folder named, each as `<accession>.txt` in the text the model reads, with `sample.txt` listing them, calling no model and writing no row; the build session labels them from those files and commits the labels as `fixtures/release-reference-2026/labels.json` with their manifest before `--pin` is run, so no reading of a reference release can come before its label. The history read takes every stored release no reading under the newest pin holds, oldest first; it keeps clear of each slot from three minutes before it until the slot's row is written or half an hour has passed, and of the night's window, stops cleanly at `--until`, your own time in New York, goes on from where it stopped when run again, and marks the pin's history complete once no stored release is left unread, which 20.4's variant waits for. It needs LM Studio running and holding the model, and loads it where it is not loaded. It runs around the clock with the card's power held at 250 W (see: Phase 20 is built whole in the order its dependencies set with the sign-offs of phases 18 and 19 after it, spending no money and retiring nothing on a result): set the limit first from a prompt run as administrator with `nvidia-smi -pl 250`, which the machine forgets when it restarts, read it back with `nvidia-smi --query-gpu=power.limit,temperature.gpu --format=csv`, and stop the read where the card's core reaches 72 degrees. It is started with no `--until` and reads through the day and the night, keeping clear of the slots and the night by itself; for a merge, or where another run needs the machine's memory, it is stopped by hand, the model unloaded, and started again afterwards from a clean copy of `main`'s commit with the card's limit read back first, going on from the release it stopped at. Pin 2's read took 4.63 seconds a release over its first 1,181 with the card at its limit of 390 W, and about 5.2 held at 250 W, about 13 per cent slower a token, so the history's 45,328 releases take about 65 hours of the GPU, about three days.

Then the three probes, each over 200 releases drawn at the seed, and the accuracy report, which writes nothing:

```
dotnet run --project src/EquityBrief.Worker -- releases --probe twice
dotnet run --project src/EquityBrief.Worker -- releases --probe reidentify
dotnet run --project src/EquityBrief.Worker -- releases --probe distract
dotnet run --project src/EquityBrief.Worker -- releases --accuracy --labels fixtures/release-reference-2026/labels.json
```

`twice` reads each release twice and `distract` once with its names removed and once with them in, about 25 minutes each, and `reidentify` asks which company issued each text, about ten; each keeps its answers in `release_probe` and goes on from the releases it has not probed. `--accuracy` prints each answer's agreement with every reference before the model's cutoff and after it, the probes' shares and each index's tone variant shares, and is what the record entry after the history read states.

**The exhibit a filing names, a release past the window, and pin 4.** From the 20.3 correction of 2026-10-22 a filing's release is the EX-99 exhibit its index page names a press, earnings or news release, in its description or its file name, and the lowest only where none is (see: A results release is the exhibit its filing's index page names as the release, and the lowest exhibit only where none is named so); a release the runtime refuses as longer than the model's window is read from its opening that fits (see: A release longer than the model's window is read from its opening that fits, with a marker where it was cut); and the fit's rule is part of the prompt's version, so once the correction merges every slot refuses naming the prompt until pin 4 is written, fetching as before. After the merge, with the history read stopped, each from main's clean copy outside the night, in this order:

```
tools/migrate.ps1
dotnet run --project src/EquityBrief.Worker -- releases --exhibits --until 07:00
tools/localrun.ps1 --pin
dotnet run --project src/EquityBrief.Worker -- releases --read --history
```

The migration rebuilds `release_document` and `release_reading` with the exhibit in their keys, copying every row across first, and creates `release_check`. `--exhibits` reads the page of every stored filing no check holds, oldest first and once, at ten a second under the archive's contact, about 45,500 pages, at least an hour and a quarter at that pace and longer as the archive's answers slow it, as they slowed the history fetch to about 2.5 a second, and where the page names another exhibit the release it fetches that one and stores it as the filing's release beside the one stored first, which is kept and marked no release; it writes each filing's check in `release_check`, pauses as the history fetch pauses, stops cleanly at `--until`, goes on from the filings it has not checked when run again, a page or an exhibit the archive does not answer left for the next run, and writes one row under `release-exhibits` with the filings it checked, those whose page named an exhibit, those it replaced, those not answered and its requests. A slot stores each new filing's release with its check, so the check runs once over the history. `--pin` then writes pin 4, and where pin 3 differs from it in the fit's rule alone, at whatever version of the same runtime, it carries, in the same write, pin 3's reading of every release whose request it would send unchanged, about ten minutes over the stored releases' texts, and prints how many it carried and how many it left to read again: for a changed document, the exhibit a check put in place of the one pin 3 read, or the runtime's refusal of its length; and for a name stored after the reading, a name, ticker or insider the anonymiser removes that changes the text, or a filer whose row of names was written again since, which the store keeps no earlier copy of (see: A new reading version carries each reading whose request and model file are unchanged at any window under any runtime, and reads the rest). Its row on the run log under `local-run` carries the same counts. On the operator's ruling of 2026-10-22 pin 4 is written under LM Studio's newest runtime, the CUDA 12 runtime 2.62.1 selected in the place of pin 3's 2.56.0 with `lms runtime select` and the model unloaded before `--pin`, and on their ruling of 2026-10-23 it still carries pin 3's readings, since an update of the runtime leaves the model's file as it was: `--pin` hashes the file whole, and where the hash in `reading_pin` is not pin 3's the update changed the file, pin 4 carries nothing and prints no counts, and the history read reads every release under it, about three days at 250 W. The history read then reads the rest under pin 4, at 250 W as above, and marks pin 4's history complete. A release a later `--exhibits` run replaces, one whose page was not answered before, is read by the history read run again, since no slot reaches back past its week.

The correction's remedy, `tools/remedy.ps1 tools/remedies/2026-10-22-20.3-correction-the-exhibits-and-pin-4.txt`, runs the four in this order, the check of the exhibits and the history read with no `--until`, the card's limit set and read back first; a step stopped by hand goes on from where it stopped when its own command is run again.

**Pin 5 at the window of 60,160 tokens.** On the operator's ruling of 2026-10-23 the `gemma-4` profile loads the model at 60,160 tokens, where pins 1 to 4 named 50,176, and a version carries across a window and a runtime by each reading's own request (see: A new reading version carries each reading whose request and model file are unchanged at any window under any runtime, and reads the rest). The second 20.3 correction of 2026-10-23 owes the store pin 5. Stop pin 4's history read by hand, then `tools/remedy.ps1 tools/remedies/2026-10-23-20.3-correction-pin-5-at-the-wider-window.txt` runs `local-run --pin`, which loads the model at 60,160, hashes its file whole and carries pin 4's reading of every release pin 4 read whole whose request hashes the same, printing how many it carried and how many it left to read again: for a changed document or the runtime's refusal, cut to fit or with less than its answer's room at either window, for a request changed since the reading, and the filings pin 4 had not read yet. Its history read then reads the rest under pin 5 at 250 W, the releases pin 4 had not reached among them, and marks pin 5's history complete. LM Studio's runtime needs no selecting for it, since the runtime is no part of the pin.

**Comparing the local model's report sections.** From 20.6 the comparison is a test of the suite, which reads the local model's answers recorded in the fixture's folder `local-comparison` beside the paid answers the fixture already holds, and runs on every CI run. To record the local side again, with LM Studio holding the model, the card held at 250 W and the history read stopped:

```
EQUITYBRIEF_RECORD_LOCAL_COMPARISON=1 dotnet test src/EquityBrief.Tests --filter "FullyQualifiedName~TheReportSectionsAreComparedOnTheLocalModelOverTheFixturesEvidenceSet"
```

PowerShell sets the variable with `$env:EQUITYBRIEF_RECORD_LOCAL_COMPARISON = '1'` first. The test then asks the model live, through LM Studio's native chat endpoint from the operator's ruling of 2026-10-19, for every section of the fixture's pass in the local lane, about a minute, writes each answer into the folder under its request's key, answers a request asked again from its first answer, and writes what each section came to, with the checker's reason for each it left out, into `equitybrief-local-comparison.txt` in the machine's temporary folder, from which the expectation `local-comparison.json` and the manifest's entries are written. Remove from the folder any answer the new recording did not write before the test is run without the variable, which holds the folder to the answers it reads.

**Comparing the local model with the paid labels.** From 20.5, while the history read is stopped, since it holds the local lock and the comparison waits for it:

```
dotnet run --project src/EquityBrief.Worker -- compare-labels
```

It labels again on the local model, under the labeller's own instruction and at the news job's answer budget, every article of the newest 31 days that the news job's paid profile labelled, about 270 at three seconds each, asks an answer it cannot read once more as the labeller does, and prints one line: how many it labelled and could not, with each cause, how many of its labels agree with the paid one on the kind, on the direction and on both, and how many of its reasons held no digit. It writes the same figures, with each article's two labels and every answer, to `comparisons/labels-<instant>.json` under the data root, opens the store read-only and writes no row of it, and switches nothing: moving the labeller to the local model, or widening it to the S&P 400's and 600's lists, waits for your word (see: A comparison of the local model against stored paid work writes no store row and switches nothing).

**Comparing the local model with the stored reviews.** From 20.7, while the history read is stopped:

```
dotnet run --project src/EquityBrief.Worker -- compare-reviews
```

It asks the local model again every review the run log holds, nine from 2026-09-30, as the review asked it: over the pass's version, the facts file of its night and the documents the version cites, its first round handed the draft and the section's checks, a refused answer told what was refused once, each round checked by the claim checker's own rules in memory. A review whose version is not stored, or whose night's facts file the store's retention has emptied since, is named and not asked, since asked over another night's facts it would be another review. It prints one line: how many it asked and did not, with why, how many outcomes agreed, and how many of the sentences each draft handed held both reviews kept, both changed or treated apart. It writes the same, with each review's rounds, to `comparisons/reviews-<instant>.json` under the data root and no row of the store. Switching the review job to the local model waits for your word.

**The release readings in the ledger.** From 20.8 the ledger's catalogue holds four readings more, `release_results`, `release_outlook`, `release_tone` and `release_demand`: on a setup's session and on a member's night, the four answers of the newest results release the night of the session may read that the SEC accepted within the 95 days before it, under the newest reading version whose history read is complete (see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff). Until a version's history read is complete every one of them is none, on the night and over the history alike, and so is a session whose newest readable release's reading was refused or is not held. Each night reads them again in its own rows of the seven days before it, so a release a slot read after an earlier night stored its rows stands in them as a history built now reads it. Its remedy is run once the history read has completed and marked its version's history complete, from main after the merge and before the night, with no night, local run, drain, labeller or monthly run writing:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-10-19-20.8-the-release-readings-in-the-ledger.txt
tools/ledger-build.ps1 --index GSPC --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index MID --from 2019-01-02 --through 2026-10-05 --again
tools/ledger-build.ps1 --index SML --from 2019-01-02 --through 2026-10-05 --again
dotnet run --project src/EquityBrief.Worker -- ledger-check --index GSPC
dotnet run --project src/EquityBrief.Worker -- loop-links --index GSPC
```

each check and each `loop-links` run for MID and SML as for GSPC. The file migrates to 106, which adds the four readings' columns to `setup` with every row in place and creates `release_answer_edge`, and runs the ledger's night step over the newest night; a night that runs first migrates the store to 106 itself, and the file's migration then finds nothing pending. The builds write every setup again with the four readings; the checks rebuild 200 sampled setups an index from the history cut at each session, the release readings among them; and `loop-links` works what each answer came to, which the Ledger page draws. No source a rule's version pins moves, so nothing is registered again and no record or paper account restarts. It asks nothing of the provider or the SEC and calls no model.

The local profile carries three settings for it, under the worker's `LocalModel` profiles: `ModelFile`, the model's file by its path under LM Studio's models folder; `ModelsFolder`, empty for `.lmstudio/models` under the machine's own home folder; and `KnowledgeCutoff`, the model's cutoff from its maker's card as a date, 2025-01-31 for Gemma 4, which every figure split before and after the cutoff reads. From the 20.1 correction of 2026-10-19 it carries a fourth, `StructuredOutput`, `json`: the structured output LM Studio's saved settings for the model held when pin 3's history read started, which LM Studio applies to every request for the model whatever the request asks (see: The local run refuses to start where LM Studio's saved structured output for the model differs from the one its history read started under). Before it reads anything every run reads the setting off the file LM Studio keeps for the model under `.internal` in its home beside the models folder, and comes to `setting differs`, asking nothing, where LM Studio's model settings now hold another: set it back in LM Studio's settings for the model, or write a new pin with this setting changed beside it, before the next run. A run that cannot read the file says so on its row with the setting the read started under and goes on.

**Scheduling it.** From Monday to Saturday at 21:40 UTC, its start boundary pinned in UTC as the night's is, its output kept as every job's is, one task with one trigger (see: The local run runs at its late slot alone, and no task or script starts its early slot). It does not run on a Sunday, on the operator's word of 2026-12-13: no night runs to read what it would, the SEC takes in no filing at the weekend, Saturday's slot reads what was filed late on Friday, and Sunday is the research run's. Until the correction of 2026-12-20 an early slot ran as well, from Monday to Friday at 12:05 UTC, as `EquityBrief localrun early`, and the late slot's task was `EquityBrief localrun late`; `tools/register-tasks` makes `EquityBrief localrun` from the late slot's task and removes both, as the scheduled tasks' part above says. On a machine with neither, register it once:

```powershell
$root     = 'E:\Stock Analysis  Tool Ideas\EquityBrief'
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable `
              -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
              -ExecutionTimeLimit (New-TimeSpan -Hours 10)
$late     = New-ScheduledTaskAction -Execute 'powershell.exe' `
              -Argument "-NoProfile -ExecutionPolicy Bypass -Command `"& '$root\tools\scheduled.ps1' localrun --slot late`"" `
              -WorkingDirectory $root
$at       = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Monday,Tuesday,Wednesday,Thursday,Friday,Saturday -At 5:40pm
$at.StartBoundary = '2026-10-19T21:40:00Z'
Register-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief localrun' -Action $late -Trigger $at -Settings $settings
```

On macOS the job runs every hour at twenty to, and the script runs the slot at 21 UTC alone, Monday to Saturday:

```xml
<!-- ~/Library/LaunchAgents/dev.equitybrief.localrun.plist -->
<plist version="1.0"><dict>
  <key>Label</key><string>dev.equitybrief.localrun</string>
  <key>ProgramArguments</key>
  <array>
    <string>/bin/bash</string>
    <string>-lc</string>
    <string>[ "$(date -u +%H)" = 21 ] &amp;&amp; [ "$(date -u +%u)" -le 6 ] &amp;&amp; exec "$HOME/EquityBrief/tools/scheduled" localrun --slot late</string>
  </array>
  <key>StartCalendarInterval</key>
  <array>
    <dict><key>Minute</key><integer>40</integer></dict>
  </array>
  <key>RunAtLoad</key><false/>
</dict></plist>
```

Load it with `launchctl load ~/Library/LaunchAgents/dev.equitybrief.localrun.plist`. The Run page's Local model region names each run once it has run.

**The researcher's week, from 24.28.** Each Sunday at 13:00 UTC, 8 am Eastern in winter, the local run's weekly form builds each setup's failure list on each index, asks the local model for up to three ideas a setup under the local run's pin and lock, and sends at most 10 of the week's lines to the one tester as one run, the rest waiting a week (see: The researcher reads each rule's failure list over the early years and the nights since the restart, and the later years as one word). No night runs on a Sunday, so it has the store to itself; it waits for the local model's lock where another local run still holds it, and starts no test once 8 hours have passed since it started. Before its first week, and after any change to its instruction, measure the model's time over constructed inputs, which asks each setup once and writes nothing:

```
tools/localrun.ps1 --research --measure
tools/localrun.ps1 --research
```

A week the model answers nowhere is asked once more whole and then written failed on its row; the next Sunday runs regardless. The Improvement loop page's research card draws the newest week. From 24.37b each index is also asked once for a book idea after the setups, and the week's books are walked before its rule ideas and read with them, each index's members read once for its books; `--measure` asks each index's books once over constructed lists (see: The researcher asks for one book idea an index a week from the books' failure lists, tested beside the ten rule ideas). From 24.32 the same run then asks the AI stock picker for up to 3 rules of its own for each index the trained partner has fitted, refuses a copy of a rule that passed, a variant of one with one setting changed and a line past the cap with why, and sends the rest to the one tester as that index's run, each written to the notebook under the picker; `--measure` asks each index once over constructed inputs for these too and writes nothing (see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019). From 24.34 the same run then writes the AI judge's review of the picker for each index, read on the Improvement loop's "The AI judge's review": code's figures over its closed picks, a leaning counting only at 4 weeks in a row and 30 closed picks, a version failing live asked to be replaced, and where one counts or one fails the local model's one sentence and up to 2 asks, which the next Sunday's picker answers in their places; an index reviewed already that week is passed over, so the run started again the same day reviews nothing twice; `--measure` asks the judge once for each index over constructed reviews and writes nothing (see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks). Its task:

```powershell
$root     = 'E:\Stock Analysis  Tool Ideas\EquityBrief'
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable `
              -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
              -ExecutionTimeLimit (New-TimeSpan -Hours 10)
$research = New-ScheduledTaskAction -Execute 'powershell.exe' `
              -Argument "-NoProfile -ExecutionPolicy Bypass -Command `"& '$root\tools\scheduled.ps1' localrun --research`"" `
              -WorkingDirectory $root
$at       = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Sunday -At 8:00am
$at.StartBoundary = '2026-11-29T13:00:00Z'
Register-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief research' -Action $research -Trigger $at -Settings $settings
```

### The AI stock picker's facts and its naming test

From 24.3 the picker's fact writer writes, for a stored night, every member's short row and full sheet as the AI stock picker is shown them, under the field list's version (see: The AI stock picker sees the fields the operator approved and nothing that names a company, a date or a price). To see one member's row and sheet, writing nothing:

```
dotnet run --project src/EquityBrief.Worker -- judge-facts --session 2026-11-19 --ticker ABNB
```

Without `--ticker` it prints each field's count held on each index. With `--write` it stores the night's rows, a night written again replacing its own; from 24.4 the picker writes them itself straight after the night.

The naming test runs by hand on your word, while no night, drain, local run or labeller holds the store or the local model, and stops at the instant `--until` names, before the next local writer's slot:

```
dotnet run --project src/EquityBrief.Worker -- judge-naming --session 2026-11-19 --seed 7 --until 2026-11-20T11:55Z
```

It draws 100 members of that night's stored facts by the seed and asks the local model, under its lock, to name the company behind each one's short row and then its full sheet, 200 asks. It prints each round's named, answered and asked and exits non-zero where it did not pass; every answer is kept in `judge_naming`. The picker starts under a field list's version only where the newest test under it passed both rounds (see: The AI stock picker starts only where the local model names no more than 2 in 100 of the companies behind a sample of its facts). From 24.24 the test runs once for each index, drawing that index's members alone, the S&P 500's, the 400's and the 600's in turn, about 600 asks, or for one index where `--index 500`, `--index 400` or `--index 600` names it; the picker picks in an index only under a passed test of that index's members, and an index whose test has not passed is refused alone (see: The AI stock picker picks within each index, the best quarter of the stocks it marks and at most 5). Where a round fails, the answers show which members were named; the field giving them away is made coarser on your ruling and the test runs again.

### The AI stock picker's nightly picks

From 24.4 the picker runs as a process of its own, `judge-pick` (see: The AI stock picker picks straight after the night under the local model's lock, its picks stored before the next open or shown as missed). From the 24.59 correction of 2026-12-10 the night no longer starts it: its own task, `EquityBrief picker`, starts it at 2:05 am in New York, Tuesday to Saturday, the morning after each weekday's night, five minutes after the store's copy starts, so the night's order changes, Home, Plans and Run, the proof and the sweep, the first off-peak run, the public copy and the store's copy all come before it and none waits for it (see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes). It calls the local model alone, so its hour costs nothing. It says it waits under `data/waiting/` while a night holds its lock, any other run holds a file under `data/running/` or the store's copy says it waits under `data/waiting/`, with no end to its wait. The AI stock picker starts as the store's copy ends, about 3:35 am ET, once every other run writing has ended, and runs to its end, never stopped or skipped; a night's picks are for that morning's open where it finishes before 9:30 am ET on a market day, and otherwise for the next market day's. The Run page's card of the scheduled tasks states this in the same words. Each index's running version picks first and every paper version after it, each to its end, and the trained partner after them; each run's picks are for the first open after that run stored them, so a paper version ending after 9:30 am moves no other run's buys. Once the newest night's running version has stored its picks, Plans, the picker's picks and its trades say "The AI stock picker's picks of Mon 7 Dec are for the open of Tue 8 Dec." with the night and the open, and the Run page says when the night's last paper version ended. If the 5:05 am off-peak run starts while the picker still goes, its paid calls keep their time and its local-model labeller waits for the model's lock the picker holds; the fill checks never wait for it. A morning it fails, it writes one row on the run log, stage `judge-pick`, outcome `failed` or `refused`, with the night and why, and the picker's row of the Run page's list needs a look and says "The AI stock picker did not run this morning: " and why, which the bar's light counts, while Plans says in place of its count that it has no picks of that night and links to the row. Registered from a PowerShell opened as you, on named days as the store's copy is, so Windows keeps it five minutes after the copy across a change of daylight saving, its trigger written in UTC as every schedule is:

```powershell
$root    = 'E:\Stock Analysis  Tool Ideas\EquityBrief'
$action  = New-ScheduledTaskAction -Execute 'powershell.exe' `
             -Argument "-NoProfile -ExecutionPolicy Bypass -Command `"& '$root\tools\scheduled.ps1' judge-pick`"" `
             -WorkingDirectory $root
$at      = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Tuesday, Wednesday, Thursday, Friday, Saturday -At 2:05am
$at.StartBoundary = '2026-12-12T07:05:00Z'
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable `
             -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
             -ExecutionTimeLimit ([TimeSpan]::Zero)
Register-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief picker' -Action $action -Trigger $at -Settings $settings
```

Its task has no limit on how long it runs, written as zero, which Windows' scheduler reads as none and shows as `PT0S`, since the picker is never stopped; a limit would stop it at that hour whatever it had left to write.

Once its wait has ended it writes the night's facts, and then waits for the local model's lock, which the labeller and the local run's two slots take too, with no end to its wait. It starts only under a passed naming test of the field list's version, so a night after the field list changes picks nothing until the test is run again and passes.

Its first run writes its pin from the newest reading pin with the picker's prompt version; every later run is refused where the model, its file, the window or the prompt differs, its row naming the part. A change to the picker's prompts is a new version that every run refuses until its own pin is written, and that pin comes to you with the change.

From 24.24 it runs once for each index on that index's members alone, the S&P 500's first, each figure of a member's facts placed in the tenth it stands in among that index's stocks. It asks about 32 questions of round one a night across the three, the short rows 50 at a time, marking every member it rates worth buying, and then shows the marked members' full sheets at most 16 a question, ranking the best quarter of the marked, rounded up and at most 5 an index; an index where it marks none picks none. The first 5 of the ranking are stored, though no account takes those past the best quarter since the fixed-5 account was stopped (see: The AI stock picker's fixed-5 account is stopped, its trades sold at the next open and its orders cancelled). Each index's picks are written as soon as its run ends, and the night's run log row names every index. Each pick's stop and take-profit are code's, worked from the last close and the typical daily move by the hold it chose, and moved to the price it pays once bought. Its picks set none of Tonight's buys and no rule reads them (see: The AI stock picker's picks set none of Tonight's buys before the monthly run of 2027-02-06, and nothing else of the picker waits for that run).

To run it by hand for a night named, while no other local process holds the model:

```
dotnet run --project src/EquityBrief.Worker -- judge-pick --session 2026-11-20
```

Whatever its picks and the trained partner's meet, unless it was stopped, it then writes the night's order changes again, so its new orders are among them: quietly where the evening wrote them, with no message and no trailing stop stored again, and in full where it did not. No proof and no sweep follow it; the read surface draws the main screens again once the store has settled, so its picks appear. A night holding a run that picked, picked none or was missed is never run again. A run refused, for no facts, no passed naming test or a pin differing, writes its row and may be run again once the cause is put right. Its questions and answers stand in `judge_ask`, its picks in `judge_pick` and its outcome in `judge_run`.

### The AI stock picker's replayed nights

From 24.7 the picker can be replayed over the nights after the local model's cutoff whose facts the store can build as they stood, which today are the nights the ledger's readings stand for, from 13 Oct 2026, and none the picker has a run of already (see: The AI stock picker's replays print their hours before they start on the operator's word, a new version's over the same 60 nights). To see what a replay would run, writing nothing:

```
dotnet run --project src/EquityBrief.Worker -- judge-replay
```

It prints the nights, the minutes a night as the picker's live runs measured them and the hours of the local model in all, and starts nothing; until a live night is measured it states no hours. On your word, while no other local process holds the model, and stopping before the next local writer's slot:

```
dotnet run --project src/EquityBrief.Worker -- judge-replay --go --until 2026-11-22T11:55Z
```

Before each night it yields the model to the night, the drain, the monthly run, the labeller or a local run, and stops; run it again and it carries on from the nights not yet run. A night whose facts built again differ from those stored is named and left out. Every replayed run carries the `judge-replay-` prefix, and the picker's page draws its record apart from the live one and never adds them together.

**The picker's lessons, from 24.42.** The monthly run's `picker-lessons` step, before its report, reads each index's closed picks of the running record and, where it holds at least 30, asks the local model for up to five lessons, each a sentence holding no digit and naming no stock; a written month waits for your yes, from 28.5c, which makes the index's new version from it, standing on paper, and a refused or too-short month makes none (see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper) (see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices). By hand, and to measure the model's time over constructed months before the first run:

```
dotnet run --project src/EquityBrief.Worker -- picker-lessons
dotnet run --project src/EquityBrief.Worker -- picker-lessons --measure
```

**A test of the AI stock picker's, started on your yes, from 28.5c.** The step's own line gives the number of each month's lessons waiting, and a Sunday run's gives the row of each of the picker's own rules that passed; the page of everything running lists both under Waiting for your yes. Name one, read what it would start, and give `--word` to start it:

```
dotnet run --project src/EquityBrief.Worker -c Release -- picker-start --lesson <the lessons' number>
dotnet run --project src/EquityBrief.Worker -c Release -- picker-start --rule <the rule's row>
dotnet run --project src/EquityBrief.Worker -c Release -- picker-start --rule <the rule's row> --word
```

It writes one version, on paper from that day, and changes nothing the running version picks by. It is refused, with why and nothing written, for one no row holds, a month with no lessons, a rule that did not pass, one a version runs on already, and a rule tested before the values its version needs were kept, which has to be tested again first.

A new version is replayed alone over the same 60 seeded nights as every version: name its index and number, read the hours it prints, and start it only on the operator's word:

```
dotnet run --project src/EquityBrief.Worker -- judge-replay --index SML --made 3
dotnet run --project src/EquityBrief.Worker -- judge-replay --index SML --made 3 --go --until 2026-12-12T11:55Z
```

### The splits set aside, by cause

From 24.11 the Run page's list of the splits the share check does not read gives each step and each entry its cause, with a count by cause above each list, over the store's own year for the stocks holding a bar on the night (see: A split table's entry is read only where the closes step by its own ratio, and an entry of another size is set aside and listed). To read the same over the long history and the store's year together, writing nothing:

```
dotnet run --project src/EquityBrief.Worker -- split-causes
dotnet run --project src/EquityBrief.Worker -- split-causes --list
```

The first prints each span's count by cause; `--list` prints each one first, with its stock, its day, its step or its entry and its cause. A step reads, in order, the first cause that holds: beside a table's entry of another size within five days; the provider's step undone by another within 20 days; a dividend within five days whose amount over the close as traded before it makes the step within a tenth, a special dividend; within 2 in 100 of a split's ratio, 3 for 2 or so many for one either way, that no table holds; or no cause found. An entry reads: under the split step and in whole numbers to ten, a small split; under it otherwise, a stock dividend's or a spin-off's adjustment; beside a step of another size within five days; or no step in the closes. It reads the long prices for a few minutes on this machine's disk and holds the store for reading while it does, so run it while no night, off-peak run or build is writing. Nothing it finds changes what the split rule reads.

### Every reading built on operating income, and the fallbacks the pages read

From 24.12 a filer that files no operating income for a member's four newest quarters has the cards' business word, the entry check's cover line and the report's quarters read on a fallback line, the same for every quarter: income before taxes plus the same period's interest expense, else revenue less costs and expenses, each card and report naming the line used (see: Where operating income is not filed a reading takes income before taxes plus interest expense, else revenue less costs and expenses). From the 24.12 correction income before taxes filed in its domestic and foreign parts is read where no total is filed for the period, and a card whose cover still cannot be read names a real estate trust, a bank or an insurer as the reason, read from the company's filed industry. From the correction of the eleven the last fallback is net income plus income tax expense plus interest, the card saying "Operating income read as net income plus tax plus interest; the company tags no pretax line that quarter." From the correction of the trusts a real estate trust's lease income plus its revenue from contracts stands for its revenue where the revenue it files is none or below its net income, the report's revenue line saying "read as lease income plus revenue from contracts, the filing stating no revenue of the whole company", and the fill asks the SEC again for every filer whose kept answer holds no filing as new as the store's newest of it, whatever the file's date. The new concepts reach the store by running the fill below again once the change is merged. The two lines sit in `fallback_fact`, which the filings refresh keeps from each answer it asks and no rule reads. The rules' cover and the ledger's operating margin change still read operating income as filed; their fallback lands only with the change of the monthly run of 2027-02-06, on your word, with its replay.

To fill the two lines once for every member's filer, on your word, from the SEC's answers the long facts pull kept and asking the SEC again for a filer that filed since:

```
dotnet run --project src/EquityBrief.Worker -- fallback-facts --kept data/long-facts
```

With `--kept-only` nothing is asked and every filer is read from its kept answer, the count of those kept before the filer's newest filing printed. To read, writing nothing, each reading built on operating income on each index for the newest stored night, the members it reads, those each fallback line would add and those still unread with why:

```
dotnet run --project src/EquityBrief.Worker -- income-readings --facts data/long-facts
dotnet run --project src/EquityBrief.Worker -- income-readings --facts data/long-facts --list
```

### The fundamentals-first family

From 17.8 a fifth family lists on every index from its first night, on its provisional setting: a company whose four newest quarters and newest quarter are profitable, whose revenue grew on the year-earlier quarter faster than the quarter before grew, whose gross or operating margin widened on the year and whose cash from operations is at least its net income, closing above its 200-day average with the 50-day above it, bought at the pullback's buy point (see: The fundamentals-first family buys an improving business in an uptrend at the pullback's buy point). Its business is read from the SEC's facts as the night's filings refresh leaves them, a filing read from the session after the day it was filed. The index families' step reads it on the S&P 400 and 600 beside their own families and on the S&P 500 alone for this family, after the S&P 500's own families, whose picks it holds back. Its card stands after each index's own families' on Tonight; on the S&P 500 the card says the S&P 400's and 600's step read it. From 21.4 the night computes it no longer on any index: the one move of the pins took it out, its rows and record kept and readable, its one open trade run out under its own plan with the index's other page trades, and the S&P 500 read by the step only while such a trade stands open on it (see: Business first leaves the night at the one move of the pins, its rows and record kept and its one open trade run out under its own plan).

Its search reads 27 settings written in the code before it runs, three levels of each of its three dials, over the pullback's base listings on one index at a time, each trade after its round trip, and states each setting's trades, edge and years, how many passed the family floors and what luck alone passes of 27:

```
dotnet run --project src/EquityBrief.Worker -- sweep-fundamentals --index GSPC
dotnet run --project src/EquityBrief.Worker -- sweep-fundamentals --index MID
```

It reads the store and the pulled history, writes nothing, asks for nothing and calls no model; it refuses while the night holds the store or where a run started now would reach the night's window. It needs the facts pulled whole first, `filings --whole`, or every listing fails the revenue check. What it finds goes to the operator, and nothing is frozen or registered from it. From 19.9 the walk-forward tester runs the same 27 settings as a procedure on every index each month and the Loop page puts its proposal to you as every family's; an approval of it moves the family's setting on that index, and the search by hand stays a reading that writes nothing.

### The account and the trades taken from a card

The Account page, reached from the masthead, keeps three settings: the account's size, the risk a trade in per cent and the position cap as a share of the account, a fifth where none is entered. The first two size every strategy's own account, and a pick's card draws the shares that account buys (see: Every page gives an order the shares its strategy's own account buys). The third limits the trades you record yourself and the plan a stock's own page draws from its levels, whose card is sized from all three (see: A pick's card sizes its plan from the operator's own settings, and the report's plan still sizes none). The page writes them whole to `account.json` under the data root, beside the store and as untracked as it, by writing a file beside it and moving it into place, so a save that fails leaves the settings as they were (see: The account settings live in a file of their own under the data root and in nothing the store or the logs hold). Nothing else holds them: no store row, log line, run log row or exported report. Deleting the file unsets them, and every account is then walked on the example, $100,000 at 1% a trade and a fifth in one stock, with a line on each page that draws one linking the page that sets them; a file that cannot be read is read the same way.

Each card on Plans carries the I bought this press with an optional fill price and date and number of shares. The shares may be left empty and added or put right later by the press beside the trade, on the card or on Your trades; a trade with none shows no dollars and is in no total (see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total). With no price the trade is stored at the plan's buy, marked provisional, for the session after the pick's night; an entered price is never replaced (see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then). A fill at or under the stop, a fill dated before the session after the pick's night or on a day that is no session on the exchange's calendar, and a second open trade in one stock are refused. Not taken removes a trade only before a night has followed it and while it holds no exit; after that, record its exit with its price and date, which is refused where it is dated before the fill or the night has already ended the trade. The trades are in `taken_trade`, written by the read surface's presses and followed by the night, and nothing that picks a stock reads them.

From 19.4 the same three settings walk every paper account on Paper trading, the menu's link in the Account page's place, which `#/account` still opens; the line at its top names them, and Change the account, or Account size and risk in Paper trading's menu, opens their form. Each family's live or provisional list, each registered variant's own list or book and your own taken trades are an account each, sized as a card sizes its plan and walked a session at a time when the page is read, and nothing stores a figure of one. From the 19.4 correction of 2026-10-22 the page reads from the top: a tile a family's live or provisional rule with its return beside the index's fund, and the chart beneath; what those rules bought, open and closed, with where each open trade stands and the listed stocks not bought; what one family's variants did differently, the family chosen by its select; a rule's scorecard, one rule at a time, its test years and its record since it went live drawn as two halves and never added together (see: A rule's scorecard draws its test years and its record since it went live as two halves, and never adds them together); and your own trades. Each choice is kept in the link, so a view is a link. From 24.59 Accounts draws each rule's account as a statement that adds up, its open trades beneath and, from 26.14, its closed trades on a page of their own, Closed trades, at `#/paper/closed`; a rule's or a variant's own page draws its account's trades; `#/picks` opens Accounts. With no settings kept every account is walked on the example account the page names at its top, and saving your own replaces it.

From 24.21 the accounts are worked by one function in the core over one reader in the data project, and the worker reads and works them the same way. To print every account's figures on each index for a stored night as Paper trading draws them, its trades and those ended, its walk's return, its open and closed trades, the day it counts from, its verdict and its record's count, writing nothing:

```
dotnet run --project src/EquityBrief.Worker -- paper-figures --session 2026-11-20
dotnet run --project src/EquityBrief.Worker -- paper-figures --session 2026-11-20 --index MID
```

From 24.22 the monthly run's cases step, after the report and before the long test, works those accounts on each index as of the newest night and stores each case standing, a variant meeting the rule, with its figures in `promotion_case`, whether or not the case page is read; its words say how many stood on each index. Each local run slot then asks the local model for the case for and the case against of each stored case whose figures hold no words, under the pin, and writes them to `promotion_case_words`; an answer holding a number, a ticker or a company's name is asked once more and then kept refused with its cause, and the page draws code's sentences in its place. A case's figures are asked once, so its words are asked again only after a later monthly run stores them changed, and the earlier words stay under the case on the page. To ask by hand, the model loaded and no other local process holding the lock:

```
dotnet run --project src/EquityBrief.Worker -- case-words
```

From 26.20 the late slot then writes the finished trades' accounts in words until its last instant: each trade a rule's account or one of the AI stock picker's has sold and no account was asked for, the newest sale first, from numbered facts code worked, under the pin and the account's own instruction, into `trade_story`. An answer stating what its facts do not hold is asked again up to three times and then kept as not written with its cause. A trade is asked once, so the first evenings work through every trade already finished and later ones write the day's sales; one whose first account's facts named the day of the buy as its largest day is asked once more, its second account a row of its own with `telling` 2 beside the first (see: An account whose facts named the day of the buy as the largest day is written once more and stands beside the first), and so are two the operator named, NTNX's picked on 2 Nov 2026 and AES's picked on 4 Nov 2026, each first account drawn until its second is written; an account holding a word in capitals that is neither the trade's own symbol nor in its facts, or giving another reason for the sale than its page gives, is refused as a false figure is (see: An account naming another stock or giving another reason than its page is refused); the trade's replay, opened by Day by day beside it, draws the account, why none could be written, or that none is written yet. To ask by hand, the model loaded and no other local process holding the lock, stopping ten minutes before the night's window:

```
dotnet run --project src/EquityBrief.Worker -- trade-stories
```

With its check option it asks the model nothing and writes nothing: it reads every stored account against those last two checks and prints each it refuses, numbered, with its stock, its account, the day it was picked, whether its page draws it and what was refused, ending on how many it read and refused. It takes no account off a page:

```
dotnet run --project src/EquityBrief.Worker -- trade-stories --check
```

On every day from 15 Nov 2026 on, from 27.2 with no last day, every press on the case page is refused and nothing is written (see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker). Built at 24.23 for when changes are taken: a press of Promote on a standing case is written as your word and waits: the case page's Your presses says "Waiting: becomes revision N from the night of x", x the session after the newest night, and Undo beside it takes it back before it runs. The next night that runs writes the swap at its start, before anything reads the register: the variant's settings become the setup's next revision from that night, the running revision's settings run on as a variant named "as revision N ran", and each record is carried, the variant's trades counted to the revision it became and the revision's to the variant it became, shown on Paper trading under "The trades carried to this account at a promotion" and in each trade log. Its answer stands on the run log under `promotion-swap`. An Undo pressed after the swap ran swaps it back from the next night, each record carried back. The rehearsal runs in code, over a constructed store whose nights come before 15 Nov 2026, where a real variant is promoted and undone, and Paper trading's Accounts and the rule's own page are written after each in both palettes for screenshots; over a copy of the store and never over `data/`, whose newest night falls where every change is refused, it reads that refusal alone:

```
$env:EquityBrief__Rehearsal__Store = "<copy's folder>"; $env:EquityBrief__Rehearsal__Shots = "<shots folder>"; dotnet test src/EquityBrief.Tests --filter "FullyQualifiedName~ReadSurface.APromotionIsRehearsed"
```

Each night, after the cards, the follower follows every open taken trade over the stored closes under its rule's own management, replaces a provisional fill with its session's stored open, ends a trade at its stop, target, cap, its book's sale, your recorded exit or its last close as a member, and writes your record of each family on each index to `taken_record`; its row on the run page says how many it followed and ended. Paper trading's Your trades lists your trades for the chosen index, each open one with its Record exit press. A trade whose fill's session or card's night has no stored bar stays open until the bars arrive.

### What could hit a pick

The calendar step asks the provider's dividend calendar for each of the 21 sessions after the night, one request a session, 21 weighted calls a night, and stores each member's declared ex-dividend date under the kind `ex-dividend` (see: The night asks the dividend calendar for each of the next 21 sessions, one request a session). Where it declares none inside a hold, the card estimates the next date from the dividend part the quarters fetch keeps in `dividend_reading`, or where none is kept from the newest fundamentals fetch's ex-date and forward rate, reading how many dividends a year from the steps they leave in the ratio of the stored bars' `close` to their `raw_close` (see: A pick's next ex-dividend date is the calendar's where it declares one, and otherwise estimated from the dividend the quarters fetch kept or else from the newest fundamentals fetch and the steps its dividends leave in the bars). A card saying a later date is not ruled out is one whose company neither source can estimate from yet. A calendar that refuses is named on the calendar's row and stores nothing.

The FOMC decisions and CPI releases a card reads are in `market-events.json` at the repository's root, carried in the build, each kind naming the page it was read from and each row the day it was read (see: Market events inside a hold are read from a committed table of the Fed's and the BLS's own dates, and asked of no provider). It holds 2026's and 2027's FOMC decisions with the one of 2028-01-26, read on 2026-10-10, and 2026's and 2027's CPI releases, 2027's read on 2026-10-10; a hold running past a kind's last date says so on the card. When the BLS publishes a year's CPI release dates, or the Fed a year's meetings, add them to the table by hand from the page it names, each row with the day it was read, through a pull request like any other change, since a night reads the table its commit carries.

### The report's quarter, analysts, dividends and valuation

A name's page draws the latest quarter line by line, what management said, the segments, the margins, the analysts, a payer's dividend safety and the valuation, each from what the store already holds. The quarters fetch keeps each quarter's gross profit and cash flow lines, the analysts' estimate trend and their mean rating and target from the answer it already asks for, at no further request, so a member fetched before 18.2 has them from the fetch after its next report (see: The quarters fetch keeps the gross profit and cash flow lines, the estimate trend and the analysts' mean and target its answer carries). The night's corporate action step keeps each dividend the bulk answer it already asks for carries in `dividend_event`, under the stage `dividends` (see: Each dividend a member paid is kept from the night's bulk answer and from one history run, and read as the provider restated it on the day it was read). A step after the filings refresh asks the Treasury, not the provider, for the session's calendar year of daily par yields, one keyless request a night, and keeps each session's 10-year in `treasury_yield` under the stage `treasury`; a refusal keeps nothing, says why on that row and stops no step, and the next night reads the year again (see: The Treasury's 10-year par yield is read once a night after the close and kept a session a row). What management said reads the company's newest results release and the one before it, which a pass reads from the SEC archive's index of the company's announcements at no cost (see: What management said is written from the newest and the previous results releases, and a quotation in any section appears word for word in a document it cites).

The years of dividends before the first night that kept one come from one history run, by hand, an index at a time:

```
dotnet run --project src/EquityBrief.Worker -- dividends --history --from 2018-01-01 --index GSPC
```

It asks the provider's dividends of each member the index holds today once, from the date given, at one weighted call a member, about 503 for the S&P 500, 400 for the S&P 400 under `--index MID` and 603 for the S&P 600 under `--index SML`, prints its asks and their weighted calls before the first request, and is refused before it asks anything past the stop a pull is held at unless the stop's word is given (see: Every pull states its provider calls before it runs and stops for the operator at the day's cap). `--names` with codes between commas asks only those members. Read the provider's own counter before the run and keep the day under the operator's 5,000 weighted calls with the night's own spend. It keeps each dividend under the stage `dividends-history` and a run of its own, `dividends-history-<instant>`, a date already kept left standing, and names each member the provider did not serve.

### The reactions, the long view, the moves' causes, the ladder and the plan's shares

The chart averages step reads two more figures for the name page after the chart's averages, under the stage `page-history`: each name's typical earnings move over every print the calendar and the history pull file, and its long view of month-end closes over the pulled years and the stored one, both from the newest pull holding the name's first stored session, at no request (see: A stock's typical earnings move is the median size of its reaction over every print the store holds, read through the history pulled before its year) (see: The long view draws the month-end closes over the pulled history at the bar store's scale with the plan's levels on the same prices). Its row on the Run page says how many names were read from a pull, how many with none and how many moves were stated over four prints or more. A name the pulls never held reads its stored year alone and its page says why. Where the reader cannot finish, its row reads `partial` with why, every name keeps what an earlier night wrote and the night goes on; read it the next morning, and a second night in a row says the same thing is a finding. A pull removed by its purge moves these figures with it, and the next night reads them again from the newest pull still holding each name's first session.

A move's cause is research's where research wrote one, then the stories the news labeller labelled inside it, then the results and filings dated inside it, and otherwise the row says none was found (see: A move's cause is research's where written, then the labelled news inside it and then the filings dated inside it). The labeller reads only the names on a night's list over the thirty days before it, so most of a year's moves hold no label; the line beneath the table says when the labelled stories were published. Nothing is asked for to fill a cause.

### Registering a candidate and versioning a ladder rule

Both are decisions a person takes, from the repository root, and a night never takes either. Nothing is registered and no window is open until someone runs one of these.

**A candidate condition** is registered before anything scores it, naming an evaluator the code carries and the values it runs with (see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look):

```
dotnet run --project src/EquityBrief.Worker -- register --candidate "momentum index at thirty" --rule "the relative strength index at or below thirty" --test "the share of its setups that beat their own break-even" --evaluator momentum-index-reading --parameters level=30
```

**Phase 10's three candidates** are registered by one command, which writes all three rows at one instant and none of them if any is refused (see: The three candidates are registered at one instant). Run it once, after the crossing margin is settled and once the phase's code is in the checkout, and never a second time:

```
dotnet run --project src/EquityBrief.Worker -- register --the-three
```

It writes arrived and narrow at a zone no wider than 1 typical daily move, volume against the night at 2 times both the night's median ratio and the name's own fifty-day average, and crossed by a margin at 0.5 of a typical move past the edge the close went through, each with the rule and the test the code carries. At one instant because each candidate's level is divided across the candidates the first night evaluated it also evaluated, so registering them a day apart would test the first at the whole level and the others at a share of it. From the night after, all three stand at 0.05 over 3 and every window opens with three standing. A second run is refused whole, naming the first candidate that already stands, and writes nothing.

The evaluators carried are `momentum-index-reading`, which reads `level`, `momentum-histogram-turn`, which reads `margin`, `arrived-and-narrow`, which reads `width`, `volume-against-the-night`, which reads `multiple`, and `crossed-by-a-margin`, which reads `margin`, beside the swing family's `swing-filter` and the new setup families' `breakout`, which reads `highSessions`, `volumeMultiple`, `rangeCeiling` and `stopMoves`, and `drift`, which reads `windowSessions`, `reactionMoves`, `volumeMultiple`, `targetRiskMultiple` and `stopFloorMoves`, and the sector heavyweights' `heavyweight`, which reads `largest`, `lookBack`, `leaders`, `fundReturn`, `highBeta`, `weekly`, `soldOnLeading` and `soldUnderAverage`. The registrar refuses an evaluator the code does not carry, a parameter the evaluator does not read, a value that is not a finite number, a tenth candidate of one setup family, a registration stating no rule or no test, a retirement stating no evidence, a live reason's name, and any change to a candidate that stands registered. A live reason is retired, and a candidate promoted, only by changing section 11 and the code together (see: A live reason is added or retired only by a change to section 11 and the code together, and the register holds candidates alone). A live reason is retired once its record holds 400 resolved setups, read against the resolved count the run page draws beside it, since no page computes that floor. A candidate standing registered under a name section 11 has come to carry is retired like any other, which is how a promoted candidate leaves the family, and the two procedures below say when either is due. A change is a retirement and a new registration, under the same name or another, and a name registered again stands once:

```
dotnet run --project src/EquityBrief.Worker -- register --retire "momentum index at thirty" --evidence "the figures that produced the retirement"
```

From the next night every standing candidate is evaluated on every name into the shadow column, its picks drawn on the Run page's comparison of tonight's picks alone and its results nowhere until a look reads them, and a registration made while a night runs is evaluated from the night after, since a night reads the register as it stood when the night started; the run page states how many are registered, the family's divisor, and beside it the count of distinct trials and the level each starts at, as the register stands when the page is read. A registration whose rule is one already counted, with only the version it reads moved, adds no trial; one with any threshold or condition moved adds one and lowers the level of every look not yet read; and a retirement taken before any look was read takes its trial out of the count (see: Holm's level passes between the candidates by a graph fixed when they are registered, and its first step is 0.05 over the distinct trials read at a look or still running). A change to any source an evaluation runs through, which `CandidateEvaluator` lists, moves every evaluator's version, and from the next night each standing candidate is skipped and named as a failure on the listings stage's run log row until it is retired and registered again. A name the night holds no readings for is skipped on its row and counted on the listings stage's line. The listings stage appears under the run page's failures only where a registered candidate's evaluator is one the code no longer carries or has moved, and the remedy is a retirement and a new registration (see: Only a missing or moved evaluator fails the shadow column, and a name-night without the readings is a counted skip). Each attempt, refused or not, is one row on the run log under `candidate-register` and a run id beginning `register-`, which the run page draws as run by hand; a command giving both `--candidate` and `--retire`, a flag where a value goes, or a store behind the checkout is refused, the last writing nothing.

**The swing family** is registered by one command, which retires phase 10's three, each on the words saying no result of it was read before it, and registers the live filter at the open filter version's settings with its eight variants, all twelve rows at one instant and none of them if any is refused (see: The three phase 10 candidates are retired when the swing family registers, and each retirement says no result of theirs was read). Run it once, after the merge that carries it and after filter version 1 is open, and before the night, since from that merge the three's evaluator versions have moved and the listings stage names them as failures until they are retired:

```
dotnet run --project src/EquityBrief.Worker -- register --the-family
```

It is refused whole where no filter version is open, where any of the three does not stand registered, and on a second run. From the night after, the nine are evaluated in the swing filter's own stage over every member's gate inputs, the seventh reading each member's business state and leaving off a deteriorating one, until 21.4 the state the night's fundamental readings stored from the provider's quarters and from 21.4 the state off the SEC's facts as first filed, which the night reads once through the ledger's catalogue and hands the stage (see: The seventh swing family candidate leaves off a member whose business the SEC's facts as first filed read deteriorating through the ledger's catalogue, and the nine are registered again at 21.4 with the eight unchanged versions keeping their records), the eighth reading each member's standing in its sector in place of the trend and strength gate, the ninth firing as the live filter does with its record keeping the night's first three in the list's own order, and the run page's shadow region counts nine registered and a divisor of 9.

**The swing family registered again** is how a rule joins it, as the night's best three did on the operator's ruling of 2026-10-02 and the analysts' revisions in the sector leaders' place on the operator's ruling of 2026-10-04 (see: The pullback's ninth rule keeps the night's best three in the list's own order, and the family is registered again whole to add it) (see: The pullback's sector leaders' rule is retired and the analysts' revisions variant registered in its place). One command retires every standing swing family rule on the evidence given and registers the family the code writes for the filter version already open, all at one instant and none of them if any is refused; no version opens, so the shape clock's count goes on. Run it after the merge that carries the new rule and before the night, since that merge moves the swing filter rule's evaluator version and the night names the family as failures until it is registered again:

```
dotnet run --project src/EquityBrief.Worker -- register --the-family-again --evidence "the figures or the ruling the family is registered again on"
```

It is refused whole where no filter version is open and where no swing family rule stands. A rule registered again under its own name keeps its record, which is read by name from its first night, the rule joining it starts its own on the first night after, and a rule the family the code writes no longer holds is retired and stays retired.

**A new setup family's freeze** registers its live rule at the starting point its sweep proposed and the operator approved, with its variants, at one instant and none of them if any is refused, the family's rules counted apart from every other family's (see: The new families freeze at their sweeps' proposals, the breakout's provisional setting and the drift's wider stop registered beside them as variants) (see: Each setup family's correction for luck counts its own rules alone, at most nine a family). The breakouts' writes the live rule and its six variants, the five settings one step from it on the sweep's grid and the provisional setting; the earnings drift's writes the live rule, its five neighbours and the proposal with its stop no closer than one typical move under the buy. Run each after 13.9's merge and before the night, after the pullback's freeze:

```
dotnet run --project src/EquityBrief.Worker -- register --family breakout
dotnet run --project src/EquityBrief.Worker -- register --family drift
```

A second run is refused whole, its names standing, and a family no freeze is written for is refused by name. The commands write the family the code writes now, the live rule switched on the market among its variants since the operator's ruling of 2026-10-03.

The sector heavyweights' freeze writes the live rule at its sweep's proposal and its three variants, the proposal's neighbours that met the family sweeps' floors, at one instant and none of them if any is refused (see: The sector heavyweights freeze at their sweep's proposal, the proposal's three passing neighbours registered beside them as variants). Run it after 14.6's merge and before the night, through the remedy that change commits, after the families' rules are registered again:

```
dotnet run --project src/EquityBrief.Worker -- register --family heavyweight
```

From the night after, each of the four keeps a book of its own in the heavyweight book's stage, beside the page's, which holds at the live setting: it rebalances on its first night and on the first night of each month, a rule reading the funds or the betas waiting for a night the store holds the night's close of every fund and of the index, and its holdings are scored in percent against their size cut; the run page reads each rule's record over blocks of 63 sessions by the session each holding ended on (see: Each registered sector heavyweights rule keeps a book of its own beside the page's, its holdings scored in percent against their size cut). A heavyweights rule a later registration registers again is not replayed, and its record restarts there; its evaluator's version pins only the files its book runs through, so a change to the swing filter, the levels or any other source the listings' candidates share moves every other evaluator and leaves the heavyweights' registrations standing. From the night after, each rule is evaluated over every member at its own settings in the family evaluator's stage, keeps its own list of at most five a night with one open trade a stock, and its trades, results and benchmarks are stored by the family recorder; the run page draws each rule's record beneath the setup families' table (see: A registered family rule is evaluated every night at its own settings and keeps its own list, its trades stored with their benchmark when they end).

**The sector heavyweights' rules registered again, from the 14.6 correction of 2026-10-07.** A book's rebalance waits for a night the store's year holds the closes its readings need, and one reading no lead or no beta waits the same way, which moves the heavyweights' evaluator's version (see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need). Until the four standing rules are registered again a night runs every step, but its heavyweights row names each of them as a failure, kept by no book. Run the remedy after the merge and before the night, when no night, queue, report pass or labeller is running; it makes no provider request and calls no model:

```
tools/remedy.ps1 tools/remedies/2026-10-07-14.6-the-heavyweights-registered-again.txt
```

It registers again every standing rule whose evaluator moved, the four heavyweights rules among them, each named as not replayed with its record restarting at the registration. A month whose stored rows read no lead counts as unread, so the four books' rebalance of 2026-10-05, which read nothing, is read again on the next night whose stored year holds 252 closes.

**A new setup family registered again** is how a rule joins it once its freeze stands, as each family's market switch did on the operator's ruling of 2026-10-03 (see: The breakout and the earnings drift each register a variant listing only on nights its market switch is open, each family registered again whole and its records replayed). One command a family retires every standing rule of that family on the evidence given and registers the family the code writes, all at one instant and none of them if any is refused. Run it after the merge that carries the new rule and before the night, through the remedy that change commits:

```
dotnet run --project src/EquityBrief.Worker -- register --family-again breakout --evidence "the figures or the ruling the family is registered again on"
```

It is refused where no rule of the family stands, since its freeze registers it, and for a family no freeze is written for. Before it writes, it replays each standing rule of the family at its settings under the code as it stands, over every night the store holds since the rule's record began, and prints a line a rule: `replay: '<rule>' carries its record on: reproduced its N trade(s) over M night(s) from <session>` where every trade the replay keeps is the one the record stored, and `replay: '<rule>' restarts its record at this registration: <the first trade that differed>` where one is not (see: A family rule registered again keeps its record from its first registration where a replay of its stored nights reproduces every trade, and restarts at the change otherwise). A rule that carries on counts its record from where it began; one that restarts counts from the first session on or after the day of this registration, its earlier trades staying stored. Each replay writes one row a rule on the run log under a run of its own named `replay-` and its instant, and the PROGRESS entry that owes the command copies the lines it printed. From 20.4 the drift registered again adds its tone variant, the live setting with its condition reading the newest reading version whose history read is complete, the family's ninth rule, and is written as its freeze wrote it where no version's history read is complete (see: The drift's tone variant lists only where its print's release reads better than expected and its outlook was not lowered or withdrawn); the remedy `tools/remedies/2026-10-18-20.4-the-tone-variants.txt` registers it once the history read has completed. From 21.7 the breakout registered again adds its ninth, the live setting with its list ordered by the expected value of the setups like each member, which no replay reads, so its record starts at the registration (see: An order by the expected value of the setups like each pick is registered where its family has room and its step can hand the figure, and walked unregistered elsewhere); the remedy `tools/remedies/2026-10-30-21.7-the-setups-like-each-pick.txt` registers it, printing `registered 9`.

**A family's ranking variant** is registered beside its live rule on one index by one command, its live rule's setting with its list ranked over the family's setups at the ledger's loose gates by the order given, `score` for the index's newest learned score or `expected` for the expected value of the setups like each, named as the live rule without the word live and the ranking's words after it, its record starting at the registration (see: A family's ranking variant orders by the learned score where its audit's top fifth stands above the bottom and otherwise by the expected value, and is built nowhere neither orders). The order is the one `ledger-score-audit` names for the family on the index; run it from main through the remedy that change commits, `tools/remedies/2026-10-30-21.8-the-ranking-variants.txt` the first:

```
dotnet run --project src/EquityBrief.Worker -- register --ranked drift --index MID --by score
```

It is refused where the family holds nine rules, where no live rule of the family stands on the index, for an order other than the two, and where the night's step on the index lists no rule by that order: the S&P 500's pullback by either, and the expected value on any family but the S&P 500's breakout and drift. The monthly run's `loop-rules` walks a rule registered ranked by the same ranking over the ledger's setups, and prints beside each live rule whose family on the index registers none a line naming the order its fifths choose with the variant's trades against the rule's own over the test years, or that none is built.

**A breakout's or a drift's graded exposure** is registered beside its live rule on one index by one command, its live rule's setting with the exposure in its market check's place at the floor that check reads, five picks a night where the index's breadth stands at or above it and the VIX at or under its median, two where one holds and none where neither, named as the live rule without the word live and the exposure's words after it, its record starting at the registration (see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half). Run it from main through the remedy that change commits, `tools/remedies/2026-10-30-21.9-the-graded-exposures.txt` the first:

```
dotnet run --project src/EquityBrief.Worker -- register --exposed breakout --index MID
```

It is refused for a family whose walk reads no exposure, from 21.16 any but the pullback, the breakout, the drift and the dip (see: The pullback's and the dip's graded exposure stand in their market check's place as a variant, walked as the breakout's and the drift's are), where no live rule of the family stands on the index, where the live rule reads no market check, a dip's reading its fund's trend or the VIX among them, and where the family holds nine rules. Paper trading sizes the variant's trade at half the risk setting on a night its exposure held one switch and marks it half size in its log, and the monthly run's `loop-rules` walks it with the market check open and prints beside each live breakout and drift whose family on the index registers none a line with its exposure's trades against the rule's own over the test years.

**An S&P 400 or 600 swing family's order by the expected value** is registered beside its live rule on one index by one command, from 21.16, its live rule's setting with its own list ordered by the expected value of the setups like each candidate, highest first, named as the live rule without the word live and the order's words after it, its record starting at the registration (see: An order by the expected value of the setups like each pick is registered where its family has room and its step can hand the figure, and walked unregistered elsewhere). Run it from main through the remedy that change commits, `tools/remedies/2026-10-31-21.16-the-second-move-of-the-pins.txt` the first:

```
dotnet run --project src/EquityBrief.Worker -- register --ordered drift --index MID
```

**A pullback's or a drift's variant at the target standing as a sell order** is registered beside its live rule on the S&P 400 or 600 by one command, from 21.18: its live rule's setting with the menu's standing exit, which sells at the target the moment a session's high reaches it or at a later session's open above it, its stop still sold at the next open after a close below it (see: The target as a sell order standing from the buy is an exit of the menu, and its variant registers where its family has room).

```
dotnet run --project src/EquityBrief.Worker -- register --standing drift --index MID
```

It is refused on the S&P 500, whose pullback and drift hold nine and whose breakout trails, the per-rule test walking it beside the S&P 500's drift unregistered; for a family setting no target, the breakout, the dip and the books; where no live rule of the family stands; and where the live rule stands at an exit of the menu already. Before it, `ledger-exits --index <GSPC, MID or SML> --standing` prints each family's edge with the target standing beside the edge as now, each against the benchmark sold the same way, before 2025 and from it, and writes nothing. 21.18's remedy, from main after the merge while nothing else writes:

```
powershell -File tools/remedy.ps1 tools/remedies/2026-11-01-21.18-the-standing-target.txt
```

It registers again every rule reading the hooks, the S&P 500's breakout and drift replayed first, and then the four variants.

**A family's live rule given the plan its long test recommends** is registered by one command a family and index, from 23.10: the live rule retired and registered again under its own name at its own parameters with the plan's, and today's plan beside it as a variant where the family keeps fewer than nine, walked unregistered where it keeps nine. With `--variant-only` the plan is registered beside the live rule as a variant, where the family has room, and nothing is retired (see: At phase 23's restart each price family's live rule takes the plan its long test recommends where it beats today's plan from 2019 above the ruled benchmark, today's plan kept beside it as a variant).

```
dotnet run --project src/EquityBrief.Worker -- register --plan "<the live rule's name>" --combination "<the plan's words, as plan-points prints them>" --evidence "the table it is given on"
```

It is refused for a rule that is not a family's live rule, for one whose trades its step does not keep one at a time, for words the test of the buy and sell points does not walk, and for the rule's own plan, writing nothing. A rule given a plan restarts its record at the registration, since the replay cannot place its plan's prices from its verdicts.

**An approval the operator withdrew** is undone by one command from 23.10's second part, run in the next restart's remedy: the live rule the approved change registered and the rule it replaced, standing in the background, retired on the evidence given, and the earlier rule registered live again under its own name at its own parameters, at one instant or not at all (see: An approval the operator withdraws is drawn as withdrawn on their word and undone by the next restart's remedy):

```
dotnet run --project src/EquityBrief.Worker -- register --withdraw "<the live rule's name the change registered>" --evidence "the operator's word it is withdrawn on"
```

It is refused for a name that is no live rule standing and for a family keeping no rule in the background, writing nothing. The earlier rule's record restarts at the registration.

**A strategy the operator stops** is stopped by one command, which retires every rule of it on the three indexes at one instant, its live rules and its versions alike, on their word (see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on):

```
dotnet run --project src/EquityBrief.Worker -- register --stop dip --evidence "the Short-term dip, on the operator's word it is stopped on"
```

It is refused for any strategy but the short-term dip, whose open trades alone a step of the night closes, for no evidence, and where no rule of the strategy stands, writing nothing. Name the strategy in the evidence and put no semicolon in it, since the run page leaves out each part of a stored line that names a stopped strategy and a semicolon parts one. Run it while no night, fill check or other run writes the store, and start the read surface again after it, since an answer it kept from before is drawn once more otherwise. The next night sells each trade the strategy still held at the first open after the command and cancels each order it still had waiting, on a row of its own on the run log which the pages do not draw: read it there under the stage `dip-family`, which counts the trades sold, the orders cancelled, those their own plans had ended before that open and those still held. A trade whose stock has no stored bar of that session yet is held and closed by the night that stores one. There is no command that starts a stopped strategy again: its rules are registered anew as a family's freeze registers them, on the operator's word.

**Tests the operator stops,** from 28.5c, are stopped together by one command from a list, a test a line: its index, its strategy, the test by the name the page of everything running gives it, and why it stops, split by an upright bar, a line opening with a hash saying nothing (see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept):

```
dotnet run --project src/EquityBrief.Worker -c Release -- stop-tests --list tools/remedies/2026-12-31-the-tests-stopped.list
dotnet run --project src/EquityBrief.Worker -c Release -- stop-tests --list tools/remedies/2026-12-31-the-tests-stopped.list --word
```

The first prints each test and why it would stop and stops none. The second stops every one at one instant, or none where a line is wrong, naming each line that is. The words after the last bar are the ones the page of older versions says, so write them for a reader. The night after it sells what each held at the first open after the command and cancels its waiting orders, counted on the run log under the stage that closes replaced versions. A rule itself is not a test and is refused. A stopped test starts again only as a new one, on your yes, with an account from its first day.

**Tests that stop by themselves,** from 28.5c, are read each night by the off-peak run's `tests-end --word` (see: A test stops by itself once it has made its rule's own trades for three months or cannot reach enough trades within a year). By hand, printing which would stop and writing nothing:

```
dotnet run --project src/EquityBrief.Worker -c Release -- tests-end
```

One that stops is named in one phone message with why, and stands on the page of older versions from then on.

**A new test's result on past prices,** from 28.5c, is worked before the test may start (see: A new test is worked on past prices in the same 200 runs as its rule, and starts only where that result stands beside the rule's settings now):

```
dotnet run --project src/EquityBrief.Worker -c Release -- test-past
dotnet run --project src/EquityBrief.Worker -c Release -- test-past --idea <the survivor's number>
dotnet run --project src/EquityBrief.Worker -c Release -- test-past --rule "<the running rule's name>" --move <setting>=<number> --move <setting>=<number>
```

The first works every idea that waits for your yes and has no result beside its rule's settings as they are now. The second works one. The third works a running rule with settings moved, which is what `register --background` needs before it starts a test typed by hand. Each walks an index's whole long history once for the rule and once for each test of it, so it is a long read: it prints what the rule, the test and the fund became over each span of years and the minutes it took, and it gives way before each walk to any job the scheduler starts. Started while a scheduled job runs it waits. It starts no test. Where the rule moves to other settings afterwards, its ideas' results no longer count and each has to be worked again. `survivor-start` and `register --background` refuse a test with no such result, naming this command; the AI stock picker's `picker-start` does not ask for one, since its model has read about the past years.

**A background variant of a live rule** is registered by one command, on the operator's answers of 2026-11-27: the live rule's own settings with the moves given, beside it where its family holds fewer than nine and retiring nothing. The moves it takes are the floor under an order at a level (`plan_range_floor`, with `plan_range_ceiling=0`), the reward check on the traded plan (`reward_traded`) and the setup's own reward floor (`rewardToRisk` on an S&P 400's or 600's pullback, `rewardToRiskFloor` on the S&P 500's swing filter). Where the family holds nine, a variant moving the floor alone is entered to wait for a slot instead, and the night's waiting variants step walks it from its live rule's own orders placed after the newest session the bar store held; from 28.5c no night registers it, and it runs only where the operator says yes and a place is free (see: A background variant a full family has no room for is walked each night from its live rule's own orders and registers in the first slot that frees) (see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices):

```
dotnet run --project src/EquityBrief.Worker -- register --background "<the live rule's name>" --moves "plan_range_floor=2,plan_range_ceiling=0" --evidence "the ruling it is registered on"
dotnet run --project src/EquityBrief.Worker -- register --background "<the S&P 600 pullback's live rule>" --moves "reward_traded=1.5,rewardToRisk=0.5" --evidence "the ruling it is registered on"
```

From 24.52 the plan sized to the stock is a background variant of each index's live pullback rule and each price family's live rule setting a stop and a take-profit, its moves the set below and nothing else: its stop at the nearer of the band's and 2 typical days under the buy, its sale at its time limit alone, its whole taken at 2 times the risk, and 20 sessions in place of its rule's own. Where the family holds nine it is entered to wait as the floor is, the night's waiting variants step walking each of its live rule's orders again under it from the same buy, the band read from the stock's stored bars on the order's night. Its test over the long history runs first, printing each family's live plan beside it before 2019 and from 2019 and writing nothing (see: The plan sized to the stock stops at the nearer of the support band and 2 typical days under the buy, and takes profit on the whole at 2 times that risk within 20 sessions):

```
dotnet run --project src/EquityBrief.Worker -- plan-points --index GSPC --sized --print
dotnet run --project src/EquityBrief.Worker -- register --background "<the live rule's name>" --moves "plan_stop=-2,plan_sale=3,plan_take_profit=2,plan_take_profit_shape=1,plan_sessions=20" --evidence "the operator's order of 2026-11-29, item 5c"
```

It is refused for a name that is no live rule standing, a move outside those, moves leaving the rule at its own settings, a variant standing or waiting already, and any move but the floor alone into a full family, writing nothing; the registration's own checks run as any registration's. The variants of 2026-11-27 are registered and entered by the remedy `tools/remedies/2026-11-27-24.19-the-background-variants.txt`, run from `main` after the merge while no writer runs. The Run page lists every variant entered to wait, with its record so far beside its live rule's over the same orders.

**Every variant on its running revision's plan**, from the 24.35 correction of 2026-12-06 on the operator's order of that day: each variant of a running revision stating a plan, whose one change is not the plan, is retired and registered again at one instant under its own name with the revision's plan in place of its own, its other settings as they were, so its record restarts at the plan from the next night (see: Every variant runs on its running revision's plan with its one change, unless its one change is the plan):

```
dotnet run --project src/EquityBrief.Worker -- register --on-the-plan --evidence "the operator's order it is registered on"
```

A variant whose one change is the plan, one on the plan already, a rule kept in the background and every running revision are left, so no live rule's row is written and no live trade moves. It is refused with nothing written where no variant needs moving or any one registration is refused. It runs once, through the remedy `tools/remedies/2026-12-06-24.35-variants-on-the-plan.txt`, from `main` after the merge and after the monthly run of 2026-12-05 has ended, while no night is running.

**Another plan put live for a price strategy on the S&P 400 or 600, and taken back,** each by one command, on the operator's word for that one change (see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use):

```
dotnet run --project src/EquityBrief.Worker -- register --replace-live "<the live rule's name>" --combination "<the plan's words, as plan-points prints them>" --evidence "the operator's word it is changed on"
dotnet run --project src/EquityBrief.Worker -- register --go-back "<the new version's live name>" --evidence "the operator's word it is taken back on"
```

The first starts a new version with the next night. It is registered live under the rule's own words with ", from" and its first session after them, at the plan given and with every other setting as it was, and its account opens with $100,000 and no trade. From 27.3k the version it replaces runs no more: it lists, orders and buys nothing from that night on, its open trades are sold at the next open and marked as closed because its version was replaced, and no page draws it (see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled). Nothing it holds or waits on stands against an order of the new version. That night cancels each order the rule still had waiting under its earlier words, and Orders and the night's message name each one, to be cancelled at the broker where it was placed there. The rule's variants take the new plan too, but for those whose one change is the plan. The run log's row names what was registered and how many nights the new version reads as its own.

The second takes the change back. Before the new version's first night has run, the rule stands again under its earlier words as it stood, and the new version never was. After it, the settings that were replaced start again with the next night as a version of their own from $100,000, read off the register's own rows, and the version taken back is closed in its turn.

Either is refused with nothing written but its row on the run log: for a name that is no live rule standing, for a strategy that is no price strategy on the S&P 400 or 600, for words the test of the buy and sell points does not walk, for the rule's own plan, for a plan the rule trades already, for a change to a version whose first night has not run, and for a way back where the rule took the place of no other version. Run either from `main` while no night, fill check or other run writes the store, and start the read surface again after it. The change the operator gave their word for on 2026-12-26 is the remedy `tools/remedies/2026-12-28-strong-earnings-buys-in-full.txt`, one command an index, and its way back is `tools/remedies/2026-12-28-strong-earnings-waits-for-a-dip-again.txt`. That change left its two replaced versions running on paper beside the new ones, as every change did before 27.3k. The remedy `tools/remedies/2026-12-29-the-old-strong-earnings-version-closed.txt` retires both, a line an index, run once from `main` right after 27.3k's merge while nothing writes the store, and the night after closes what they hold.

**What a replaced setting still holds is closed by the night itself,** and no command is run for it: from 27.3h on the night of 28 December 2026 for all that had been replaced by then, and from 27.3k on the first night after any change replaces a version (see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced) (see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled). Every open paper trade a replaced setting still holds is sold at its stock's first open after its version stopped and every order it still has waiting is cancelled, on the three indexes, before the night works any list or trade. A version replaced before 9:30 am in New York on a trading day is closed at that day's open, and one replaced later at the next trading day's. The step's own row on the run log, `replaced-closing`, counts by strategy and index the trades sold and the orders cancelled, then those of their ideas and of the pages' lists, those left to a sale their own plan had already reached and those still held because their stock has no open stored since. A row no trade needed is not written. Run and the other pages draw it only where it failed, when nothing is closed and the next night closes them at that same open. A trade recorded with "I bought this" is left as it is.

**The Fundamentals family's live rule without its flag** is registered on one index by one command, from 21.17 on the operator's ruling of 2026-10-31: the live rule and the version standing at its setting without the flag are retired and registered again as each other at one instant, the unflagged setting the live rule and the flagged one a version, the family keeping its nine rules (see: The Fundamentals family's live rule on the S&P 400 and 600 asks no flag, the flagged rule standing beside it as a version).

```
dotnet run --project src/EquityBrief.Worker -- register --without-flag MID --evidence "the ruling it is registered on"
```

It is refused for an index the family carries no rule for, where no live rule of the family stands, where the live rule asks no flag, as the S&P 500's does, and where no version stands at the live rule's setting without the flag, writing nothing. The two rules' records restart at the registration. Record the index's answer at the unflagged setting with `sweep-answer --run <its history test's run> --ruled <the ruling's day> --setting <the setting's key>` first, so the card draws that setting's figures.

It is refused on the S&P 500, whose breakout registers the order with its family and whose pullback and drift hold nine rules, where no live rule of the family stands on the index, for a family the index families' step lists by no hook, the heavyweights' book and the dip among them, and where the family holds nine rules. The monthly run's `loop-rules` walks it over the rule's own listings, each night's put in that order.

**A family's freeze on the S&P 400 or 600** registers its live rule at the parameters given and up to eight variants, each the live rule with the parameters it names moved, at one instant and none of them if any is refused, the family on its index counted apart from every other family and index (see: A rule of the S&P 400's or 600's swing families is registered as the family on its index and evaluated by their step alone). Every value is one its index's sweep read, or the breadth's third value below: the family's dials on its sweep's grid and the levels its second stage read, `--parameters` naming every one as `name=value` separated by commas and `--variants` naming what each variant moves, the variants separated by semicolons. Run it on the operator's go, after the sweep's report and before the night, through the remedy that go owes:

```
dotnet run --project src/EquityBrief.Worker -- register --index-family breakout --index MID --parameters highSessions=126,volumeMultiple=1.5,rangeCeiling=0.85,stopMoves=1.5,floors=1,lowestClose=5,quality=1,hold=0,industryFall=0,fundOverSpy=0,creditAverage=0,creditChange=0,largeBreadth=0,nearness=0,recency=0,highVolume=0 --variants "quality=2;highVolume=3"
```

It is refused whole where a value is one its sweep did not read, naming it, where more than eight variants are given, where a variant states a rule given before it or a rule already standing, where the family's live rule stands on the index, naming it, and for a family or an index no rule is carried for; from 20.11 variants standing before the freeze stand on beside its rules, counted with them (see: A freeze on the S&P 400 or 600 is refused only where the family's live rule stands, the variants standing before it kept beside it). From 20.11 a swing rule states `breadthFloor` beside `largeBreadth`: 0.35, 0.40, 0.45 or 0.50 on the index's own breadth, 0.45 on the S&P 500's and 0 with no check, a pullback's own `market` dial off or at that floor (see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose); a drift states `entry`, 1 where it is bought on its first close under the close before it within ten sessions of its reaction, and `revenueGrew`, 1 where its print's revenue must have grown on the same quarter a year before as first filed. The form registers with them the rule the family's page read the day before, the index's provisional setting, under a name opening "the background", unless a rule given or standing states that setting; it draws on no page and the night's apply step retires it once 63 sessions have passed (see: A freeze on the S&P 400 or 600 registers a market variant beside each swing rule and keeps the rule it replaces in the background for 63 sessions). From the night after, the index families' step reads each rule at its settings, keeps its own list and trades, and draws the family's list and card by its live rule, and the index's Run page draws each rule's record. A rule whose evaluator a later change moves is read by none, the stage's row naming it, until the command below registers it again; the register's replay does not read an index rule, so its record counts from that registration, and the card's record is replayed by `rule-record`.

The sector heavyweights' freeze on either index is the same command with the family `heavyweight`, each rule in either design its index's sweeps read (see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step): design (a) as `design=0` with the size cut `largest`, 0 for every company, `lookBack`, `leaders`, `highBeta`, the two exits `soldOnLeading` and `soldUnderAverage`, and from 17.11 `twelveOne`, 1 where it leads on twelve months' strength skipping the latest month in the look-back's place, and design (b) as `design=1` with `window`, `industries`, 0 for every leading one, and `members`, each with `quality` and `floors`, a design's own dials stated as 0 on the other's rule:

```
dotnet run --project src/EquityBrief.Worker -- register --index-family heavyweight --index SML --parameters design=0,largest=10,lookBack=251,leaders=2,highBeta=1,soldOnLeading=1,soldUnderAverage=0,twelveOne=0,window=0,industries=0,members=0,quality=1,floors=1 --variants "leaders=1;design=1,largest=0,lookBack=0,leaders=0,highBeta=0,soldOnLeading=0,soldUnderAverage=0,window=21,industries=5,members=1"
```

From the night after, each rule keeps a book of its own, rebalancing on its own first night and the first night of each month and waiting where the night lacks what its design reads, and the index's heavyweights' card draws the live rule's book.

**A family frozen again on the S&P 400 or 600** follows its live rule's retirement: retire the live rule with `--retire`, and its market variant where the new freeze registers its own, then freeze the family again with `--replacing` naming the retired live rule, which the form keeps in the background for 63 sessions in the provisional rule's place, the page having drawn it the day before (see: A freeze on the S&P 400 or 600 registers a market variant beside each swing rule and keeps the rule it replaces in the background for 63 sessions). The form refuses a rule named that is no live rule of the family, and one that still stands.

**A family's variants before its freeze on the S&P 400 or 600** are registered beside its provisional rule, which stays the live one, by the form `--index-variants`: up to eight, each the provisional setting with the parameters it names moved, separated by semicolons, at one instant and none of them if any is refused (see: An index family's variants may stand registered before its freeze, its provisional rule staying the live one). It is refused where a value is one the index's sweep did not read, where a variant states the provisional setting or one given before it, where more than eight are given and where any rule of the family stands on the index, a freeze then being the form, which keeps them standing beside its own rules. The S&P 600's sector heavyweights' two books of 17.11, the profit gate with the interest cover and twelve months' strength skipping the latest month, are registered from main after the merge through the remedy `tools/remedies/2026-10-12-17.11-the-sp600-heavyweights-two-books.txt`:

```
dotnet run --project src/EquityBrief.Worker -- register --index-variants heavyweight --index SML --variants "quality=2;twelveOne=1"
```

From the night after, each keeps a book of its own as a frozen rule's is kept, the index's own book still drawing the card, and the card's picker lists each after the provisional rule, a chosen book drawn with the line saying how the index's newest tester run judged its design.

**A swing rule reading no market check** states the breadth's third value, `largeBreadth=2`, beside the index's own breadth at 0 and the S&P 500's at 1, from 20.11 with `breadthFloor=0`, the level each index's own search reads as its check off; a pullback stating it states its own market dial off as `market=0` as well, and the form refuses one that does not, and any fourth value (see: A freeze on the S&P 400 or 600 registers a market variant beside each swing rule and keeps the rule it replaces in the background for 63 sessions). The six variants of 19.1, the pullback, the breakout and the drift on each index, were registered from main after the merge through the remedy `tools/remedies/2026-10-12-19.1-the-market-off-variants.txt`, after the rules standing on the two indices were registered again since the change moved their versions, and 20.11's remedy retires them as it freezes the families:

```
dotnet run --project src/EquityBrief.Worker -- register --index-variants pullback --index MID --variants "largeBreadth=2,market=0"
dotnet run --project src/EquityBrief.Worker -- register --index-variants breakout --index MID --variants "largeBreadth=2"
dotnet run --project src/EquityBrief.Worker -- register --index-variants drift --index MID --variants "largeBreadth=2"
```

and the same three with `--index SML`. From the night after, each keeps its own list and trades whatever the index's breadth reads, while the provisional rule still draws the index's page with its check.

**A family's variants registered again on the S&P 400 or 600**, from 20.4, is how a variant joins those standing beside the provisional rule, and from 20.11 beside a frozen family's live rule: the form `--index-variants` with `--again` retires every variant of the family standing on the index on the evidence `--evidence` gives and registers the variants `--variants` names at one instant, none of them if any is refused (see: An S&P 400 or 600 family's variants are registered again whole beside its provisional rule or its frozen live rule). `--variants` states every variant standing again among those it names, with at least one that does not stand, each the live rule's setting with its moves where the live rule stands and the provisional setting with them where none does; the live rule and the rule kept in the background stand on. It is refused where a standing variant is left out, where none is added, where `--evidence` is missing or given without `--again`, where no rule of the family stands, and wherever the form without `--again` refuses. Before it writes it prints a line for each variant standing, `replay: '<rule>' restarts its record at this registration: an S&P 400's or 600's rule is not replayed, so its record restarts at this registration`, since the register's replay reads no index rule. The drift's tone variant of 20.4, with its condition reading a reading version, is registered on each index through the remedy `tools/remedies/2026-10-18-20.4-the-tone-variants.txt`, once that version's history read has completed, since a version still being read is refused; from 20.11 it stands beside each frozen drift with the drift's market variant:

```
dotnet run --project src/EquityBrief.Worker -- register --index-variants drift --index MID --again --evidence "the drift's tone variant of 20.4" --variants "largeBreadth=2,breadthFloor=0;readingVersion=5"
```

and on the S&P 600 with `--index SML --variants "largeBreadth=0,breadthFloor=0.4;readingVersion=5"`, version 5 being the newest whose history read is complete, marked so on 2026-10-23. From the night after, the variant lists a drift setup only where its print's release, read under that version, reads results better with an outlook not lowered or withdrawn (see: The drift's tone variant lists only where its print's release reads better than expected and its outlook was not lowered or withdrawn), and the index families' row states what the night's releases held under each version a standing rule names.

**The S&P 400's and 600's freezes of 20.11** are written by two remedies, the first run from main after the merge and before the newest night is run again, when no night, local run, drain, labeller or monthly run is writing (see: The S&P 400's and 600's families freeze at the settings their own sweeps would run, the S&P 400 drift at the setting the operator ruled and business first on the pullback's base):

```
tools/remedy.ps1 tools/remedies/2026-10-20-20.11-the-index-freezes.txt
```

It applies the migration, records each family's answer with its figures and the tester's verdict, retires the six variants of 19.1, registers the S&P 600 heavyweights' two books of 17.11 again since every index rule's version moved, freezes the eight families each with its variants and its rule of the day before, and replays the frozen rules' records for their cards, about an hour in all; it asks the provider for nothing and calls no model. Read its output for `remedy done`. Then run the newest night again so its lists are drawn by the frozen rules, only where it will finish before the open at 09:30 in New York, and otherwise leave the lists to the next night:

```
tools/nightly.ps1 --session 2026-10-20 --register-now
```

`--register-now` reads the register as it stands when the night runs, and is refused for any session but the newest the store holds, with `--resume` and without `--session` (see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read). As any night run again for a named session, it asks for no report, no quarters and no filings and calls no model. Last, the second remedy writes the frozen rules' stretch lines, about an hour, started more than two hours before the night's window:

```
tools/remedy.ps1 tools/remedies/2026-10-20-20.11-the-frozen-rules-stretch-lines.txt
```

**Candidates whose evaluator moved** are registered again by one command, after the merge that moved them and before the night, since from that merge the listings stage names each as a failure until it is registered again (see: A candidate whose evaluator a code change moved is registered again unchanged, every one at one instant):

```
dotnet run --project src/EquityBrief.Worker -- register --moved --evidence "the level builder's touches and band width corrected, which moved every evaluator's version"
```

It retires every standing candidate whose evaluator the code no longer carries at the version it was registered with, on the evidence given, and registers each again with its name, rule, test, evaluator and parameters as they stood and the version the code now carries, all at one instant or none. A setup family rule among them is replayed first, as the family registered again replays each of its rules, and prints the same line a rule, its record carrying on where the replay reproduces every trade and restarting otherwise; every other candidate registered again this way starts its record again, as any new registration does. It is refused where no standing candidate's evaluator has moved, and whole where one's evaluator is no longer carried at all, which is a retirement to write first.

**The replay over two copies**, from the replay fix of 23.10, answers whether a change that moved a pin changes any rule's trades, for every kind of rule, by running the build of the commit the standing versions were registered under and the build of main's own HEAD night by night over two copies of the store and comparing their trades rule by rule (see: The replay compares the old build and the new over two copies of the store capped night by night, and a moved live rule keeps its record only where every trade is the same). Run it before the merge that moves the pin, with `--new` naming the pull request's head, a commit carrying main's HEAD, so the report on every live trade comes before the move lands and the merge's tree is the tree replayed; or from main after that merge with `--new` left out, main's own HEAD then the new build. Run it when no night, off-peak run, local run, ledger build or monthly run is writing, into a folder outside the data root on the faster disk, with `EquityBrief__DataRoot` naming the operator's data root where it runs from a worktree; the first night is the session after the earliest registration among the standing rules whose version moved:

```
tools/replay.ps1 --old <the commit the versions were registered under> --new <the pull request's head> --from <yyyy-MM-dd> --into C:\EquityBrief-replay
```

A replay run before the merge stands only while nothing writes between it and the registration: the merge and `register --moved` follow it in one sitting before a night (see: The replay may build a pull request's head carrying main's HEAD so its report comes before the merge).

The worker copies the store twice through SQLite's own backup while it holds the night's lock, about 11 GB each and a minute and a half from the store's disk; prepares each copy for the first night, the 28 tables the deciding steps read and never write read through views capped at the night replayed and their own tables stood as on the evening before, the new build's copy with each moved rule registered again at its own instant and each open ladder window hashed as it applies it; runs each night's deciding steps under both builds at once, asking nothing of a feed and calling no model, about two minutes a night on C:; compares the two copies' trades, holdings, waiting orders, fills and version scores; keeps the comparison under the data root's `replays` folder; and removes both copies, saying the space freed. An old build that cannot prepare or run its copy stops the replay, the copies removed and nothing compared. The kept record is then what the registration reads, refused where the store has a session or a registration the copies were not made through:

```
dotnet run --project src/EquityBrief.Worker -- register --moved --evidence "<what moved the pin>" --replayed <the record under data/replays>
```

Inside the rule freeze a moved live rule the record does not reproduce refuses the command whole, unless the operator accepted that rule's change in writing: `--accepting <name>` names an acceptance written into the code, the rules it accepts and the tables their difference may lie in, and the command then registers only where each accepted rule differs in those tables alone and every other moved rule reproduces exactly (see: A live rule's record never restarts inside the rule freeze, so register refuses a moved live rule its replay does not reproduce unless the operator accepted its change in writing). The commit the second restart registered under, cb28080f, carries no replay verb, so the first replay is the next change that moves a pin, against the build that carries it.

**21.4's one move of the pins** is written by one remedy, run from main after the merge, when no night, local run, drain, labeller, history read, ledger build or monthly run is writing (see: The engines' hooks are eight forms a registration states and all default off, and every source a rule pins moves only in a checkpoint that registers every rule reading it again):

```
tools/remedy.ps1 tools/remedies/2026-10-30-21.4-the-one-move-of-the-pins.txt
```

It applies migration 115, which adds the setup table's five readings and the business's state off the SEC's facts; registers the swing family again whole, the nine S&P 500 pullback versions retired and registered at one instant under the open filter version, the eight unchanged versions under the names they carry, so each keeps its nights and picks under its name, and the version leaving off a deteriorating business under its new name, reading the SEC's facts as first filed, its record starting at the registration and the old name's nights and picks kept and readable (see: The seventh swing family candidate leaves off a member whose business the SEC's facts as first filed read deteriorating through the ledger's catalogue, and the nine are registered again at 21.4 with the eight unchanged versions keeping their records); and then registers again every other standing candidate whose evaluator moved, the S&P 500's breakout and drift rules replayed first and every other rule's record and paper account restarting at that instant with its count printed, a dip rule's stored setting read with its sell dial under the dial's new name; the S&P 500's four heavyweights rules pin none of the sources that moved and are not among them. Each index's ledger history is then built again by hand with `tools/ledger-build.ps1 --index <GSPC, MID or SML> --from 2019-01-02 --through <the night before> --again` and checked with `ledger-check --index <GSPC, MID or SML>`, so every history setup carries the five readings and the two book families' setups, about two hours in all; and the read surface is restarted after it.

**Promoting a candidate.** The run page's candidates' record region states, for each registered candidate, what its last look read. A promotion is due where that field says the boundary was crossed, and never on the running figure beside it, which is monitoring and moves every night (see: The nightly running figure is monitoring and never the verdict). A look is read at 8, 12 and 16 non-empty blocks of 63 sessions and at no other count, so the field changes only on the night a block completes and only then (see: A registered rule's looks and its futility are monitoring, and a change is adopted only by the operator's approval of a tested proposal). The first look cannot promote: the level it releases is below the smallest p-value eight blocks can produce, so it can only retire. From 17.14 what a look reads is monitoring and changes nothing by itself: the steps below are yours to take on its evidence, and a change to how a swing family picks reaches its list only as a proposal the tester passed and you approved on the Loop page.

Where the field says a promotion is due, the promotion itself is a change to section 11 and the code together, as a live reason's addition always is (see: A live reason is added or retired only by a change to section 11 and the code together, and the register holds candidates alone). First read the region and write down what it states: the look, the blocks, the setups, the share against the calibrated bar, the sign-flip p-value, the level the look spent and the step of the graph that level came from. Those figures are the evidence, and the register row below is where they are kept. Then add the condition to section 11 and to the shortlist builder's reasons in one change, with its own checkpoint's entry, as a live reason; the six live reasons become seven, and the family the live threshold is divided by becomes seven with them. Last, retire the candidate from the register, so a promoted candidate leaves the family and its level passes to the candidates still standing, with the evidence opening with the word `promoted` and then the figures read off the region:

```
dotnet run --project src/EquityBrief.Worker -- register --retire "momentum index at thirty" --evidence "promoted at the look of 12 blocks: 214 setups over 12 blocks, 41.2% against a calibrated 37.0%, sign-flip 0.0041 at a level of 0.025 spent 0.0057"
```

The word at the front is what tells a candidate that left the family having been shown from one that left having not, and the graph reads it: a promoted candidate's level passes in equal shares to those still standing, and a retired one's passes to no one.

**Retiring a candidate.** A retirement is due where the region's verdict field says the futility guideline is met, which is read at the first two looks and means the candidate's setups won less often than the bar their own plans and the calibration set, or where it says the last look passed without crossing (see: A registered rule's looks and its futility are monitoring, and a change is adopted only by the operator's approval of a tested proposal). The guideline binds nothing: it is a reason to stop spending nights on a candidate, and a candidate left standing through it is tested at the same boundary as before. Run the same command with the evidence the region states and no `promoted` at the front of it. A retired candidate is evaluated on no further night, its level reaches nobody, and its record stays on the page as the record of what was tried.

**A version of a ladder rule** is scored beside the rule the night applies, so the rule's live window is opened first, carrying the build's own values, and the version beside it under the same parameter names (see: A ladder rule's version is measured beside that rule's live window, and both count against a bound of eighteen):

```
dotnet run --project src/EquityBrief.Worker -- version --rule "the near-exit skip" --live-window
dotnet run --project src/EquityBrief.Worker -- version --rule "the near-exit skip" --version "three typical days" --parameters nearExitInTypicalDays=3
dotnet run --project src/EquityBrief.Worker -- version --list
dotnet run --project src/EquityBrief.Worker -- version --rule "the near-exit skip" --replace "three typical days" --with "four typical days" --parameters nearExitInTypicalDays=4 --evidence "the figures that produced the change"
dotnet run --project src/EquityBrief.Worker -- version --rule "the near-exit skip" --close "four typical days" --evidence "the figures that produced the close"
dotnet run --project src/EquityBrief.Worker -- version --backfill 2026-09-14
```

The five rules and the names each is replayed from are `merge distance` from `typicalMoveMultiple`, `where the stop sits` from `stopTrailsTheLastHigherLow`, `the near-exit skip` from `nearExitInTypicalDays`, `zone edges from non-average anchors only` from `zoneEdgesFromNonAverageAnchorsOnly`, and `the trend rule` from `downtrendFromAverages` and `nightsTheNewLabelHolds`. A multiple is above 0 and written to at most four places, a count of typical days is a whole number from 0, and a flag is 1 or 0; a version at its rule's live values is refused, and so is a parameter named twice (see: A version of a ladder rule is refused at values its replay would not apply as given, or at its rule's live values). At most two windows of the merge distance and four of each other rule are open at once, live windows included, because a merge distance version replays the level stage as well as the ladder stage, where every other version replays the ladder stage alone. A live window is closed only after the versions beside it. `--list` names the open windows with each rule's count against its cap. A change of version is one command, `--replace`, which closes the old window with the evidence that produced the change and the name of the version replacing it and opens that version in the same write, so a rule at its cap can still be changed; `--close` ends a window with nothing replacing it and takes its evidence too (see: A rule version change closes the window with the evidence that produced it and opens its replacement in the same write). A command takes one form: a second form, a flag its form does not take, or a flag where a value goes is refused rather than read as what was probably meant.

**Phase 10's three trend versions** are opened by name, one command each, at the numbers the code carries rather than at numbers typed at the prompt (see: The trend rule is a fifth ladder rule a version replays, and none of its three versions is live). The rule's live window is opened first, as every version's is:

```
dotnet run --project src/EquityBrief.Worker -- version --rule "the trend rule" --live-window
dotnet run --project src/EquityBrief.Worker -- version --trend-version "below both averages"
dotnet run --project src/EquityBrief.Worker -- version --trend-version "below both under a cross"
dotnet run --project src/EquityBrief.Worker -- version --trend-version "the new label holds two nights"
```

The first reads a close below both the 50-day and the 200-day average as a downtrend whatever the swings say; the second reads the same only where the 50-day sits below the 200-day; the third leaves the label alone and holds a name in downtrend until the label that replaced it has stood two nights, the night being scored among them. Each is opened on its own, and a version's scores count from the night after its own window opened, so three opened a day apart measure three stretches of nights and nothing about them needs one instant: a version's level is not divided across the others, which is what the candidates' one instant exists for. A name the code does not offer is refused, naming the three it does. None of the three is live and none becomes live by crossing: a promotion is a ruling, and the ruling closes the live window and opens the version as the rule the night runs.

The run page's versions region states what each open version labelled the night's names, how many names it moves off the night's own label, and how often a stored label went away and came back over the nights the store holds, which is the reading the third version's two nights is settled from and never an outcome (owes: The trend confirmation's nights settled from flip-backs). A version of this rule takes setups away and never adds one, because the label it writes is the one that carries no tranche at all, so its own record is the live rule's setups less the ones its label removes and the difference between them is what a look reads (see: A trend version is judged by the candidates' test on its difference from the live rule). Where both averages versions cross, the narrower is kept unless the wider is ahead by 5 points of win share, and the choice between them is read at the check over both of them rather than at either one's own p-value.

`version --backfill 2026-09-14` scores a past night under the windows open now, from that night's own bars, bands and trend at that night's own price scale, and keeps every score already stored (see: A backfill scores only a night the store computed, at that night's own price scale, and never rewrites a score already stored). It is refused for a day the exchange did not trade, for a session the store holds no bar for, which is every date after the newest session it holds, and for a session no night computed, which is one fetched by a backfill or as a missed session; a name that night computed no bands or plan for is left out and counted. A score counts only for a session after the date in New York its window opened on, and every other score is flagged in sample and counts toward no record (see: A version's score counts only for a session after the New York date its window opened on). A version of the merge distance or of the zone edges is skipped over a band set stored before member sources were written. Its line says what it wrote, kept, left out, skipped and dropped.

Every open, replacement, close and backfill, refused or not, is one row on the run log under `rule-versions`, a refusal under the outcome `refused`, and `--list` writes none. The rows are under a run id beginning `version-`, and the run page draws them as run by hand, apart from the night's own stages. A command against a store behind this checkout is refused and writes nothing, the run log included: run `tools/migrate` first.

**Where a night stops at the rule versions step** naming a rule that moved, the code or the build's values changed while a window measuring that rule was open, and the scores already written say nothing about the rule as it now stands. Close the rule's versions and then its live window, each with `--close` and evidence naming the hash the night's row gives, open them again, and re-run the night, with `--session` once it is past midnight in New York: a night, a replayed one included, scores under the windows the store holds open when its step runs. The closed rows are kept with what they were opened with. A night that stops at the step naming a version whose merge distance no price can hold stops for that version alone: close it.

**Before merging an edit to a pinned source**, close every open window with its evidence and open them again after the merge. The ladder rules' code version is the pin of every file `RuleVersionScorer.CodeVersionSources` lists, so any edit to a line of code in one of them is a new code version, and the next night with a live window open stops at the rule versions step; a comment, a decision citation among them, and a blank line move no pin, so an edit to those alone needs nothing closed. `version --list` names each live window the build no longer hashes to before a night stops on it (see: The ladder rules' code version pins every source a live ladder rule or its replay runs through, its comments and blank lines aside).

**Closing and opening a window again after midnight in New York costs the coming session.** A score counts only for a session after the New York date its window opened on, so a window reopened at, say, twenty past midnight Eastern opens on that day's own date and the night that runs that evening is flagged in sample and counts toward no record. Run the remedy before midnight Eastern where the choice is there, and where it is not, read the first counted session as the one after (see: A version's score counts only for a session after the New York date its window opened on).

### Merging a pull request

A pull request whose gates are green is merged from the main checkout with one command, which merges it with its branch deleted, puts the checkout on `main`, fast-forwards it and applies the migrations the merged `main` carries, in that order:

```
tools/merge.ps1 <number>
```

It reads the pull request's head from the remote first and refuses one that is not the commit both gates ran over, naming the two commits, so a push that failed merges nothing (see: The merge step refuses a pull request whose head on the remote is not the commit its gates ran over, and names both). `tools/ci.*` and `tools/verify-phase` each add the commit and the branch they passed over, where the tree stood clean, to `gates/ci` and `gates/report` inside the repository's own `.git` folder, which every checkout of it on the machine shares; nothing reads them but the merge and nothing removes a line. A pull request of documents alone is held to the checkpoint script alone, green over its head on the remote, and a refusal names that head and the commit the script last ran green over on its branch (see: A pull request of documents alone merges only where the checkpoint script ran green over its head on the remote). Once refused, push the branch and read its head back with `git ls-remote origin <branch>`, or run the gates over the commit the message names.

It is refused while the night's lock file stands under the data root, and from the 24.47 correction of 2026-11-28 while any writer runs: before it merges it runs the worker's `writers` verb, which names every worker process running, the night, the off-peak run, the local run, the monthly run, a ledger or folded build or the store's copy, by the night copy it runs from, each run its file under `data/running/` names, which is how the picker, started through `dotnet`, is read, and the night's lock where it is held, with the run log's newest rows beside them, and refuses the merge where any runs (see: The merge script refuses while any writer runs and names it, read off the machine's processes and the run log). A run that says it waits under `data/waiting/`, a fill check before its time, the twenty nights' sweep, the work after the night waiting for the night or for the surface's drawing of the night's first pages, the AI stock picker waiting for the runs writing, a verb by hand giving way, or a drain waiting out a peak window with the off-peak run whose step it is, is named as waiting and not counted, unless the pull request's files include `src/EquityBrief.Data/Migrations/` or could not be read, where `tools/merge` passes `writers --migrating` and every one is counted (see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins). `writers` run by hand says the same and writes nothing. Until the migrations run, every page over the store says "The store needs migrating." with both schema numbers and draws nothing from it; a merge carrying none applies none. A remedy the change owes is run after it, and the read surface is started again from the merged `main` (see: A merge carrying a migration applies it in the merge step, and every page over a store behind says it needs migrating). Once it has migrated it builds the worker in Release from the merged `main`, the build every worker verb `tools/scheduled` starts runs with no build of its own, so a fill check never runs code from before the merge; a build that fails ends it with an error naming the command to run before the next scheduled job (see: The merge step builds the worker in Release, so every scheduled worker verb runs the merged code).

### Running a remedy

A remedy is the worker commands a change owes the operator's store: the windows closed and opened again where a pin moved, and the filter's rule correction where the family is registered again. It is committed as a file under `tools/remedies/`, named by date, checkpoint and what it does, one step a line written exactly as the change's PROGRESS entry prints the arguments after `--`, with a comment at the top saying what it is for; the entry's `Remedy:` field names the file. It is run once, from the main checkout after its fast-forward to the merge, with no night, drain or queue running, and before midnight in New York where the choice is there:

```
tools/remedy.ps1 tools/remedies/2026-09-29-12.2-pullbacks-alone.txt
```

The script builds the worker once, runs each step in order printing its number before it, and stops at the first step that fails with that step's exit code, naming the step to start from again once the cause is fixed: `--from N` starts at step N and `--list` prints the steps numbered and runs nothing. It is refused while the night's lock file stands under the data root, `EquityBrief__DataRoot` where that is set and `data/` otherwise, because a remedy closes the windows a running night scores under. The first file committed is the remedy of the 12.2 correction of 2026-09-29, which the operator ran on 2026-09-30, and every remedy after it is issued the same way: a session that writes a remedy into a scratch folder of its own has left the record.

---

## Moving the installation

The whole system is a checkout and one database file.

1. Clone the repository on the new machine.
2. Install a .NET SDK in the `10.0.3xx` band, which is what `global.json` pins and what the six projects need to build against `net10.0`. Without one, `tools/migrate` below fails with a restore error that names neither.
3. On Windows, install Git for Windows, which is where `bash` comes from. Every bash entry point in `/tools` ships with a `.ps1` beside it and that wrapper hands the work to the one script, so a machine with no usable bash cannot run `tools/ci` or `tools/verify-phase`. It does not need to be on `PATH`: the wrapper looks beside `git` as well, because a default install puts `git.exe` in `cmd\` and `bash.exe` in `bin\` and only the first goes on `PATH`. What it must not be is the WSL launcher, which is on `PATH` as `bash` on any machine with the feature enabled and cannot open a Windows path; the wrapper passes over it by asking each candidate whether it can read the script.
4. Copy `data/equitybrief.db` into the configured data root.
5. Write `appsettings.Secrets.json` in each project that needs one.
6. Run `tools/migrate` and confirm it reports no pending migrations.
7. Run `tools/ci` and confirm green.
8. Register the schedule, by running the command for the platform under "Registering the schedule" above rather than by finding one. Confirm the task exists before moving on.
9. Run `tools/nightly` by hand once and read the run page before trusting the schedule.

**Re-measure the local and paid boundary after a hardware change** rather than carrying the previous setting over. How much of a research pass runs locally is set by how much context the local model can hold, which is a property of the machine.

---

## When something looks wrong in the morning

Read the run page first. It states what ran, how long, what was spent, how many names were stale, and what failed in which component.

**A night that stops tries again by itself.** A step before the close that fails or passes the night's deadline stops that try, and the night runs again from that step fifteen minutes later, up to three more times, each try under a deadline of its own. While it waits, tonight's page and the Run page say it is waiting to try again, when the next try starts and every try so far with the step it stopped at and its reason. A night refused before its first step, one whose day's allowance is spent and a step after the close are not tried again (see: A night that stops before its close is tried again from the step that stopped, three more times fifteen minutes apart, each try under a deadline of its own).

**Running the rest of a night left unfinished.** Where both pages say the night was left unfinished, read each try's reason first: a fault that stopped four tries the same way will stop a fifth, and wants a fix before anything else. Then press "Run the rest of the night" on either page, or from the checkout:

```
tools/nightly.ps1 --resume
```

It runs the newest night on the run log from the first step its tries have not finished, as one more try under that night's id and on that night's session, and says so and does nothing where the night finished. Run the next morning for the evening before, it asks for no quarters and no report, as a night run for a named session does. A night holds a lock file under the data root while it runs, so the press and the command are refused while a night runs, and the pages say which run holds it (see: A night left unfinished is run to its end from the step it stopped at by a press or a command, and one night runs at a time under a lock file). A night run again whole, for an earlier session or for one that has finished, is run with `--session`; without it a night that has finished is not run again.

| Symptom | Likely cause | What to do |
|---|---|---|
| Tonight's list is absent and a banner gives an old data date | the bulk price feed did not answer | nothing; the design keeps last night's bars and refuses to compute a list from them. Check the provider's status, then re-run `tools/nightly` |
| One name's chart shows a gap and its plan says not computed | a gap in that name's series | expected behaviour, not a fault. An interpolated bar would produce averages and swings that never happened. It clears when the provider fills the session |
| A name is marked suspect | the corporate action check itself failed | nothing at first: the check asks for the name's year again on each of the next 5 nights and then weekly, and the name's page opens with a line saying its prices may not reflect a recent dividend or split, its row on tonight's list says so, and the run page's failed region names the name, on every night it stays suspect. A night re-run by hand counts as one of the 5, except a re-run of the night the action landed, which finds the action again and starts the count at none. Where the run page's line says its retries are spent, the refetch has failed on 6 nights running, counting a night re-run by hand as one, and the line gives when it was last asked for and why, so read the reason: the name's levels are computed over its stored series, which does not carry the action's adjustment, and the check asks for it again 7 days after the session it was last asked for, and every 7 days after that, until a refetch succeeds or the name leaves the index. When it leaves, the run page's region stops naming it, because that region is about tonight; its name page and its exported report keep their line, because they are about a name whose stored prices are still the ones that may not reflect the action. No verb asks for one name's year, and the store is never edited by hand |
| A name back in an index after sessions in none shows a gap at the session it left on | the provider served no bars for the sessions it was away when the corporate action check asked for its year on its first night back | nothing; the check asks once and replaces the year whole, and what the provider did not serve stands as any gap does |
| A member shows a gap at a session the price file did not carry, after the night that asked for its year | the provider served no bar for that session either when the corporate action check asked for the year on the first night after the session went missing | nothing; the check asks once for the newest session missing, what the provider did not serve stands as any gap does, and a session going missing later asks once more |
| A name's page opens with a line saying no year of prices came back, and the run page's failed region names the backfill | the provider returned nothing when the backfill asked for the name's year | nothing at first: the backfill asks again on each of the next 5 nights and then on the first night 7 or more days after the session it was last asked for, until one stores its year or the name leaves the index, and the page's line says how many nights it has been asked for and when it is asked next. A ticker the membership feed lists and the price file carries under another ticker never gets a year, because the feed's listing is the index (see: A ticker the index feed stops listing leaves the index on the night it goes unlisted), so it stays without prices until the provider's two files agree |
| The listings stage's run log names a name with a dated event beyond the exchange calendar | the calendar holds a print dated past the last date the exchange closure table covers | nothing for that name tonight: its earnings soon is not counted and does not fire, and its row says beyond the exchange calendar. If the closing line also names the table's end, extend the table from the exchange's published closures, which is the operating obligation about the closure table, and the count returns the next night |
| A past night's list, run page, the universe screen, a name page or its exported report carries a line saying its listings were written before a correction | the rows are from before the 5.4 correction, when earnings soon counted stored bars after the night and breakout on volume could not fire | nothing; the rows are kept as written, because a listing records what its night listed, and the run page's record for those two reasons already leaves them out, with the line above the records saying how many nights those two stand on. A name page and its report read the newest night, so their line shows only while the newest night's rows were written before the correction |
| Tonight's notice and the run page say the night was refused before its first step | the main checkout was off main, or held a commit origin/main does not have, when the scheduler ran `tools/nightly` | put the checkout back on main at or behind origin/main, which is what a merge's fast-forward leaves, and run `tools/nightly.ps1 --session <yyyy-MM-dd>` for the evening; the refusal clears when a night next passes the check. An uncommitted edit or a stray file is never the cause, since neither is built |
| A night is missing from the run page altogether | the night was refused before it knew where the store is | the store is the only record this system keeps, so a refusal that happens before the data root resolves cannot be written to it. Read the scheduler's own history: Task Scheduler's `Last Run Result` on Windows, `launchctl list` on macOS. Every refusal after that point does write a row, under the first step with an outcome of `refused` rather than `failed`, so a refused night and a failed migration are different lines on the page |
| A screen says the store is at one schema and the checkout reads another | the checkout was updated with a migration that neither `tools/migrate` nor a night has applied | run `tools/migrate`. The night applies it at its first step as well; until one has, the screens name both schema numbers and the run page draws only its run log, and the `version` verb refuses and writes nothing |
| A report's local sections are absent with the local model unavailable | the runtime not answering, a load refused or past `LoadSeconds`, a model it does not hold, or settings flagging no model or two | the line beside each absent section says why: for the runtime not answering, start it, and the lane loads the flagged model itself next time; for a load refused or past `LoadSeconds`, read the runtime's own log; for a model it does not hold, download it or flag another profile; for settings flagging no model or two, set the flags as "To switch models" shows. Loading the model by hand at a smaller context than its profile's makes the runtime refuse a long section |
| A night's step or a research pass failed with `database is locked` | another writer held the store for more than ten minutes, which no stage the night has measured does | find what else was writing, and once it has finished run the night again for its session with `tools/nightly --session <yyyy-MM-dd>`: the arithmetic comes to the same stored state and the queue drafts the names it did not reach. A pass is started again from its page (see: A writer waits up to ten minutes for another, and a pass stores what it fetched in one write) |
| A research section is absent with a line saying no admissible source was found | every candidate document failed admissibility | not a fault. Writing the section from a price forecast or a year-old article would be worse than the gap |
| A section says fallback | the model was unreachable, or the claim checker rejected the section at its first draft and every retry | the computed report is complete and useful on its own. The run log names the offending text, and a regenerate the same day writes the section again |
| Research is paused | the spend cap was reached | it resumes at the start of the next period. The cap is a hard stop by design |
| The labeller's `news-labels` row on the run log says its model did not answer, or names the month limit, the cap, the time limit or a peak window as its stop | the news job's model is down or retired, or a limit the labeller runs under was reached; a peak window stops it only where its wait for the window's end did not see the end | nothing for a limit: what was left waits for the next off-peak run. For a model that does not answer, read the provider's status, and where the model is retired switch the one word `EquityBrief:Models:News:Use` to another profile; nothing falls back by itself |
| The phase report is green but the lab did something wrong last night | a green report is a statement about the build and never about the running system | the two are different subjects. Nothing in the harness reaches `data/`, and a property about the running system is asserted by a guard the code carries or read on the morning it happens |

---

## Replacing a stock's stored bars by hand

From 22.33, for a stock a remedy names. Each command names its stocks and is run from main with no night, off-peak run, local run, ledger build or monthly run writing; state its calls first. The worker's own night reads the same answers afterwards, and the figures stored over a stock's bars are worked again on the next night.

```
dotnet run --project src/EquityBrief.Worker -- refetch --names CTVA,HOS --live
dotnet run --project src/EquityBrief.Worker -- ticker-join --ticker VSXY --earlier VSCO
dotnet run --project src/EquityBrief.Worker -- history-pull --carry-splits --names PECO,TALO,WOR --live
dotnet run --project src/EquityBrief.Worker -- outcomes-again --names CTVA --from 2026-10-01
```

`refetch` replaces each stock's year through the corporate action check's own path, one request a stock; a stock it cannot serve keeps its year and reads suspect. `ticker-join` costs nothing and asks nothing, and the next refetch or pull of the stock reads the older ticker's sessions. `history-pull --carry-splits` asks one request a stock and writes a new pull only for a stock with a split its own closes still carry.

The operator's word on a session of a stock's pulled history, after the check against its filings, is recorded by a verb, with no request and no pulled row moved:

```
dotnet run --project src/EquityBrief.Worker -- session-mark --ticker CHRD --session 2020-11-20 --kind "starts here" --says "Its history starts here."
```

`--kind` is `starts here`, `bad print`, `checked and kept` or, from 23.1, `history ends` for a company whose filings give no end, and `--says` is the line a person reads beneath the chart. A second word on the same session changes nothing. A refetch answer with a day's move over 25% that the stored closes miss by over 25 points is refused and the stock keeps its year and reads suspect: read the provider's answer and the filings before anything else moves it. A dividend the provider's answer does not carry is asked for again on its own on the five nights after and weekly, and reads on the stock's pages and the actions row of the Run page while it waits.
 `outcomes-again` removes the named stocks' outcomes decided on or after the day and scores them again, the one way a decided outcome moves, for a remedy that names the stock (see: An outcome decided over bars a ruled correction replaced is scored again by a remedy that names the stock, and no other outcome is rewritten).

From 23.1 the data check classifies every stock's pulled sessions by the rules section 17 states, with no request and no pulled row, bar or mark moved, and the History page under Records draws what it wrote (see: The data check classifies every stock's pulled sessions by stated rules into a table of its own, and moves no price row):

```
dotnet run --project src/EquityBrief.Worker -- data-check
dotnet run --project src/EquityBrief.Worker -- data-check --print --each
dotnet run --project src/EquityBrief.Worker -- data-check --end 65100 --into <folder>
```

`data-check` writes the run's findings whole and removes the run before's in one transaction, about three minutes over the pull of 2026-10-25 on the store's disk. `--print` opens the store read-only, writes nothing and prints the counts, and `--each` prints every finding a line beside them. `--end` reads one filer's filings from the SEC under the archive's fair access, a request a file, keeps them in the folder as sent and prints where its common stock's history ends, or that the operator rules on it; nothing in the store is read or written (see: A stock's history ends by rule on its company's last regular session read from its Form 25 or the 8-K completing its merger). Run none of it while a night, the off-peak run, the local run, a ledger build or the monthly run is writing.

From 23.3 the long history's membership is read off the trust's older filings of IVV's, IJH's and IJR's schedules, kept in a folder under the data root before anything reads them, matched to the provider's codes and written to tables of their own that no night reads, the History page under Records drawing each index's members by year (see: The funds' older schedules are read from the trust's N-Q and N-CSR filings at each quarter end from 2004-12-31 to 2018-09-30). The folder is built in order, each step keeping every answer as sent and asking nothing a kept answer already holds:

```
dotnet run --project src/EquityBrief.Worker -- long-members --capture --into data/long-members --documents
dotnet run --project src/EquityBrief.Worker -- long-members --days --into data/long-members
dotnet run --project src/EquityBrief.Worker -- long-members --ask --into data/long-members --print
dotnet run --project src/EquityBrief.Worker -- long-members --ask --into data/long-members
dotnet run --project src/EquityBrief.Worker -- long-members --filers --into data/long-members
dotnet run --project src/EquityBrief.Worker -- long-members --checks --into data/long-members
dotnet run --project src/EquityBrief.Worker -- long-members --named --into data/long-members
dotnet run --project src/EquityBrief.Worker -- long-members --write data/long-members
```

`--capture` reads the trust's 56 filings from the SEC under the archive's fair access, a request a file, and asks again when the archive answers busy. `--days` keeps the provider's day file at each quarter end, 100 weighted calls a file, and its two symbol lists. `--ask` asks the provider for each code a holding left out could be read as that no day file carries, 1 weighted call a code, and `--print` states the count before the first request. `--filers` looks for each left-out name's company among the SEC's filers and reads the code its annual report names; `--checks` reads the hand check's sample, every match made at one quarter end and 30 a key a fund, against the companies' own reports and prints each key's agreeing and differing counts, a difference being a wrong match or a rename that a person reads; `--named` prints each company the plan names with its code, its last session and its close. `--write` prints every quarter end's coverage, each fall by half and whether the operator left it out by name, and each index's left-out value a year by why its companies left; it writes nothing and exits 2 where a quarter end falls under 90 in every 100 of its holdings or their value or a fall is left out by no name, which goes to the operator (see: Each quarter end of the long history stands at the coverage it reached and stops under 90 in every 100 of its holdings or their value) (see: The failed companies the long history cannot price are left out by name and the run goes on). Otherwise it writes the snapshots, holdings and spans whole in one transaction, the run before's removed, and moves no row of the pulled holdings or the membership. `--match <folder> --each` and `--read <folder>` print the matching and the schedules read with nothing written, and `--check-name <words> --held <date> --into <folder>` reads one company's annual report for a match by hand. A match made or refused by hand is written in the long history's code with what was read (see: A holding is matched or refused by hand from the SEC's filings and names what was read). Run none of it while a night, the off-peak run, the local run, a ledger build or the monthly run is writing.

From 23.4 the long history's prices are asked once a code, kept in a folder under the data root before anything reads them and written to six tables of their own that no night reads, the History page drawing what they read (see: The long history's prices are asked once a code from 2004-01-02 and kept apart from the bars, the pull's tables and every night):

```
dotnet run --project src/EquityBrief.Worker -- long-prices --capture --into data/long-prices
dotnet run --project src/EquityBrief.Worker -- long-prices --print data/long-prices --each
dotnet run --project src/EquityBrief.Worker -- long-prices --write data/long-prices
dotnet run --project src/EquityBrief.Worker -- data-check --long
dotnet run --project src/EquityBrief.Worker -- long-prices --counts-read
```

`--capture` reads its codes from the store, every code the long history's membership matched and every code the pull holds, and states the codes, the company records, the calendar's months and the market series it will ask with their weighted calls and hours before its first request, refusing past the day's stop of 25,000 unless `--past-the-stop` is given on the operator's word; then it asks the provider for each and reads each code's filer's filings from the SEC under the archive's fair access, keeping every answer as sent. A capture stopped part way asks nothing again for what it kept, and an answer the provider refused is named in the folder's `refused.txt` and asked again by the next capture. `--print` reads the folder and writes nothing. `--write` prints the S&P 500's count at each of IVV's quarter ends from 2012 against the fund's holdings and the day it reads the provider's dates from, the lowest coverage over the spans, the codes the provider priced by nothing, the rows the bar reader refused, each skipped and named by its code and session (see: A row of the long prices the bar reader refuses is skipped and listed, and stops no write), the filers refused and the departed codes' ends, `--each` naming each; it writes nothing and exits 2 where a quarter end falls under 90 in every 100 of its holdings or their value over their spans, which goes to the operator. Otherwise it writes the six tables whole, the ends' marks where the provider's answer runs on past them and its row on the run log in one transaction, and the long spans again where the count moves the cutover (see: The S&P 500's provider dates from 2012 are held against IVV's holdings and read from IVV's last schedule where they stand more than 5 apart). Each end no filing settles reads its last session with volume and goes to the operator on the History page's list (see: A departed company's end no filing settles reads its last session with volume and goes to the operator on one list). `data-check --long` runs the data check over the long prices from 2005, replacing the run over the pull, and `--counts-read` records the operator's word that its counts have been read. Run none of it while a night, the off-peak run, the local run, a ledger build or the monthly run is writing.

**The marks owed, from the 23.4 correction.** The History page's folds link to the marking page, `#/marking`, which lists every unexplained jump of the newest data check and every end the newest long price pull settled by no filing, each with the five sessions either side, its volume against its median over the 50 before, its filer's filings within three days of it and a proposed mark. Confirm every row as chosen with the press above or below the tables, or one row with its own press; change a row's mark first, or choose leave unmarked to leave it. The read surface writes only what is confirmed, into the session marks, and says what it wrote, what was marked already and what it refused; nothing is marked otherwise (see: The marking page proposes a mark for each unexplained jump and unsettled end from its evidence, and writes none without the operator's confirm). The long ledger reads the marks when 23.10 writes it again.

**The long history's facts, from 23.5.** Every filer the store knows, those the long price pull matched to their companies and every company row's, is asked the SEC once for its facts, free, the whole answer kept in a folder before anything reads it:

```bash
dotnet run --project src/EquityBrief.Worker -- long-facts --capture --into data/long-facts
dotnet run --project src/EquityBrief.Worker -- long-facts --write data/long-facts
dotnet run --project src/EquityBrief.Worker -- long-facts --measure
dotnet run --project src/EquityBrief.Worker -- long-prices --report-days
```

`--capture` reads the filers off `long_filing`, `company` and `pulled_company`, states how many it asks and about how long before its first request, about 0.7 seconds a filer, and keeps each answer compressed as `facts/<cik>.json.gz`; a capture stopped part way asks nothing again for what it kept, and an answer refused is named in the folder's `refused.txt` and asked again by the next capture. `--write` reads the folder alone and writes `long_fact` whole, each figure of the standing facts' concepts for a period ending before 2015-01-01 as first filed, a predecessor's copied under its company's new filer where the two agree as the standing join asks, and prints each join or why none (see: The long history's facts are the SEC's figures before the standing table's first, kept as first filed apart from it); `--print` writes nothing. `--measure` writes nothing and prints each filing-based family's first test year on each index beside the plan's estimate, each year's share, the drift's first year with its coverage of since-gone members by year, those no surprise covers by why they left, and the heavyweights' agreement by index and year (see: Each filing-based family's first test year is three learning years after the first year 90 in every 100 members read its score). `long-prices --report-days` writes again the report days read off 8-K filings carrying item 2.02, which the long write also writes (see: A report day the provider's calendar does not hold is read off the filer's 8-K carrying item 2.02, for a gate reading a date alone). Run none of it while a writer runs.

**The reports' words, from 24.38.** Each quarterly and annual report of a stock an index held is asked of the SEC once, free, from 2017, and how often each of its words stands in it kept in a folder before anything reads it; the operator's word starts it:

```bash
dotnet run --project src/EquityBrief.Worker -- filing-text --count --into data/filing-text
dotnet run --project src/EquityBrief.Worker -- filing-text --capture --into data/filing-text
dotnet run --project src/EquityBrief.Worker -- filing-text --print data/filing-text
dotnet run --project src/EquityBrief.Worker -- filing-text --write data/filing-text
```

`--count` states how many reports a capture would ask for and about how long, and asks nothing; `--capture` states the same before its first request, about a fifth of a second a report, asks four at once with their starts paced, and keeps each report's words as `<cik>/<accession>.gz`. A capture stopped part way asks nothing again for what it kept, and a report refused is named in the folder's `refused.txt` and asked again by the next capture. It touches no row, so it may run while a night does; `--filer <cik>` asks for one filer's alone. `--write` reads the folder alone and writes `filing_text` whole, each report filed from 2018 against the same quarter's a year before, while no night is writing; `--print` says what it would write and writes nothing (see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before). The History page counts them by year, and a recipe reads them as `filing_text_change`.

**The long ledger, from 23.6.** Each index's long ledger of 2005 to 2018 is built by hand from a clean copy of main's commit, one index at a time, asking nothing of anyone and calling no model:

```bash
tools/ledger-build --long --index GSPC
tools/ledger-build --long --index MID
tools/ledger-build --long --index SML
dotnet run --project src/EquityBrief.Worker -- ledger-check --long --index GSPC
dotnet run --project src/EquityBrief.Worker -- long-ledger --measure
```

From 23.10's second part, once the catalogue's readings move, each index's long ledger is written once more with `--again`, which clears and writes again every session whose rows were not written under the catalogue's version now and passes over those that were, so a build stopped part way is run again with the same line (see: The long ledger is written once more at the second restart, each session replaced whole and resumed by its pin):

```bash
tools/ledger-build --long --index GSPC --again
tools/ledger-build --long --index MID --again
tools/ledger-build --long --index SML --again
```

The build reads the index's long history through the newest session the long prices or the bar store hold, says how many sessions it reads, the store's size before it, and the growth and the time it expects at the long ledger's setups a session and the newest earlier build's bytes a setup and seconds a session, and writes a chunk of a quarter's sessions at a time under the night's wait and the drain's lock, each setup as ruled and with every stock whose prices stop held at its last price in one row of `long_setup`. A session it holds a setup of is never written again until the restart, so a build stopped part way, or one stopped before a chunk whose sessions it cannot read, goes on from where it stopped when it is run again, and its row on the run log names why it stopped. On the operator's word of 2026-11-10, "dont worry about DB size", no size stops a build: each chunk's line states the store's size as it started and says where it stands past the long tables' old budget, and the run log's row states the store's size before and after with the bytes a setup and the seconds a session the next build estimates from (see: A long build states the store's size before and after it with its expected growth and time, and stops on no size). It ends by writing the standing setups left open whose prices stop at their last price into `departed_setup` and each family's years under both readings into `long_reading`, which the History page draws. The S&P 400's took about 85 minutes over a copy on the SSD in the rehearsal of 2026-11-08 and the store on the spinning disk reads slower, so no build is started within its length of a night. `ledger-check --long` rebuilds 25 sampled setups a year from the long history and names every reading that differs, but for the analysts' rating actions where the long row holds none, which the long build holds none of by design, and its line says on how many setups it left them unread (see: The long ledger's point-in-time check leaves unread a reading the long build holds none of by design, and says so), and `long-ledger --measure` prints the measure the entry states and writes nothing (see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price). From the 23.6 correction a settled setup whose edge lies past 20 risks either way is counted as no result, in its own column of `long_reading` and listed in `long_outlier`, which the marking page draws; `ledger-build --long` run again over an index whose long ledger stands writes no setup and writes its years and that list again (see: A long setup whose edge lies past 20 risks either way is counted as no result and listed beside the unexplained jumps).

**Every member's readings on every session, from 24.19.** Built by hand from a clean copy of main's commit, one index at a time, asking nothing of anyone and calling no model, on a copy of the store first and then on the store, in a window no night, local run, Sunday run or replay of the picker overlaps (see: The readings for every stock on every session are built once before the reviewer, the picker's comparison reading the same plan on every stock until then):

```bash
tools/ledger-build --every-session --index GSPC
tools/ledger-build --every-session --index GSPC --word
tools/ledger-build --every-session --index MID --word
tools/ledger-build --every-session --index SML --word
dotnet run --project src/EquityBrief.Worker -- ledger-check --every-session --index GSPC
```

Without `--word` the build reads the index's long history, says how many sessions it would write, how many it works and how many it copies from the nights' own rows, works the first year it would work and states that year's rows, its time across the machine's cores and the rows, minutes and growth it expects, and writes nothing. With it, it writes the measured year first and then a chunk of a quarter's sessions at a time under the night's wait and the drain's lock, each row a member as it stood on the session with a bar and no gap and its readings in `ledger_reading`'s form, a session `ledger_reading` holds copied from the night's own rows; it goes on from the sessions it holds under the catalogue's version now, so a build stopped part way is run again with the same line; and it ends counting each year of the index into `session_reading_year`, which the History page draws, and its run log row states the rows, the sessions worked and copied and the store's size before and after. Each night copies its own rows and those of the 14 days before it, whose insider, business and release readings the later steps rewrite in place. The readings take minutes to work and the writes are the build's length: on a copy on the SSD the S&P 400's first year read 93,085 rows in 6.7 s across 16 cores and its writes ran at about 24,000 rows every 6 to 8 s, and a row takes about 1,400 bytes, so the three indices add about 11 GB to the store and to each morning's copy of it (see: A long build states the store's size before and after it with its expected growth and time, and stops on no size). `ledger-check --every-session` samples five sessions a year by seed, rebuilds one row the build worked on each from the long history cut at its session, holds every setup the long ledger to 2018 and the standing ledger after it stored of the session to its stock's row on every reading but its family's own, and holds a session a night stored to the night's own rows, every difference named on its output and its run log row stating the counts. Run none of it while a writer runs.

```bash
tools/ledger-build --every-session --index GSPC --word --again
tools/ledger-build --every-session --index MID --word --again --from 2019-04-22
```

`--again` writes every session of the index again, or from the session `--from` gives, each cleared whole and written in its chunk's transaction, a session a night stored copied again from the night's own rows; it first removes every row the table holds over that span on a day outside the long history's calendar. From the 24.19 correction of 2026-11-24 every build then holds the rows the table holds on each session it wrote to the rows it wrote there, and a day outside the calendar to none, so the table holds what one build writes: its run log row says the table holds the rows written, or names the sessions that differ, records the run as not computed and exits 3. Each night likewise writes the sessions it copies again whole, so a session a night stored holds the night's rows and no other. From the same correction `ledger-check --every-session` holds each sampled session after 2018 that no night stored to the members the standing ledger's build reads on it, and a session a night stored to the night's own rows, both ways, each member one side holds and the other lacks named and its run log row counting the sessions held so (see: The readings for every stock on every session are built once before the reviewer, the picker's comparison reading the same plan on every stock until then). From the operator's order of 2026-11-25 its output names first the differences still to trace, then those between the member lists, then apart and marked expected those on the seven readings the table works its own way, each part with its count and the seven each with theirs, and its run log row counts each part; a difference in any part still fails the check. From the operator's answers of 2026-11-28 on the S&P 500 it also lists, on `session-readings-heavyweights` lines of their own with their count, each rebalance's size cut member whose heavyweights' setup the readings' source leaves out, a code read in parts whose first part holds no bar of the rebalance, each as skipped by the heavyweights' read; none is a difference and none is marked, until the first pin move after the run of 2027-02-06 moves that lookup (see: The heavyweights' setups keep their first part read until the first pin move after the 2027-02-06 run, and the 24.19 check lists what it leaves out).

From the 24.19 correction the long history's reader reads a code's history-ends mark span by span, settles a mark the code trades on past inside a span by its filer and its prices, joins another code of its company only where the two are never priced on the same day or trade in one ratio and counts a company once on a session, and from the operator's ruling of 2026-11-25 counts a company the provider prices under two member codes once, under the code it traded under until that code stops (see: A history-ends mark ends only the member span it falls in, and a mark inside a span the stock trades on past is settled by its filer and its prices) (see: Two codes of one filer join as one history where they are never priced on the same day or trade in one ratio on the days they share) (see: Two member codes carrying one price series are one company counted once, under the code that stops trading until it stops), and a row the table's build works reads its seven readings of its own (see: The every-session table reads four readings at the traded price and three over a fixed length of history, the night's own). What the reader now reads against what it read before is listed by hand, one index at a time, writing nothing:

```bash
dotnet run --project src/EquityBrief.Worker -- long-history-lists --index GSPC
```

It prints each odd mark with what its filer and its prices say and whether it is read through, kept or put to the operator; each pair of one company's codes joined, with the test it passed and the member sessions it priced, and each left apart for being priced together; each code whose member sessions hold a price they held none of, with its spans and the years; each code ended at its last traded price on the operator's word, with that price and its spans (see: The spans of AM_old, BEL and PSD past their last traded price end there on the operator's word); each code's member sessions past its last traded price, a session whose close moved with no volume traded (see: A bar whose close moved with no volume traded with its volume missing), where its span ended there; each code's member sessions counted under another code of its company; and each code's member sessions still holding no price, by how many fall after its last price; then the index's counts. These are the lists the operator has before the table's store run. On the copy of 2026-11-23 the S&P 500's took 137 s.

From the 24.19 correction's second part the S&P 400's and 600's spans are the nights' own from each index's first night, and a code the provider dates twice reads as one span (see: The long history's spans of the S&P 400 and 600 are the nights' own from the first night that read each index), a row of it no snapshot and no name dates continuing its latest dated span (see: A provider span no snapshot and no name dates continues its code's latest dated span ending by its own end). Whether every current member's long history reaches its newest bar is read, and the spans written again from the store alone, asking the provider nothing:

```bash
dotnet run --project src/EquityBrief.Worker -- long-prices --behind
dotnet run --project src/EquityBrief.Worker -- long-prices --spans
```

`--behind` names each current member whose spans end more than 2 sessions before its newest bar, by index, and exits 1 where any does; it writes nothing. `--spans` writes the spans again whole in one transaction and states the spans before and after on its run log row, with each code whose S&P 500 rows under two names it parted, where and on what evidence, and whether the earlier was left out. `ledger-build --every-session --word` refuses while `--behind` names any member, so the spans are written again before each store run of the table. Run `--spans` while no writer runs.

From the 24.19 correction of 2026-11-25 the spans are written without BBT's S&P 500 span from 2018-10-01, BB&T read as TFC throughout, and with IR's starting at 2020-03-03 (see: BB&T is read as TFC throughout, BBT's S&P 500 span to Truist's rename dropped by hand and IR's span started by hand at its entry); the reader holds each code's prices against the newest pull holding it and reads them as the class the two fall in (see: A code whose long prices part from the newest pull's is read at the pull's adjustment where both are one instrument, and from the pull where the long side is another and thin); and every ledger build by hand reads the long history's members wherever the store holds an index's spans, its short interest from the two newest settlements (see: A build reads a stock's short interest only from the two newest settlements FINRA published before the session). So a store run carrying them goes in this order, each step while no writer runs and on the operator's word: `long-prices --spans`; `ledger-build --long --index <index> --again --from 2005-01-03` on each index, which writes every session from that day once more whatever its rows' pin, the readings' version not moving, a build stopped part way given the session it stopped before; `ledger-build --index <index> --from 2019-01-02 --through <newest session> --again` on each index; `ledger-build --every-session --index <index> --again --from 2005-01-03 --word` on each; then `ledger-check --every-session` on each, whose short interest is listed expected until the pin move carries the cap into the nights.

From the 24.19 correction of 2026-11-28 every `ledger-build`, the long, the standing and the monthly rebuild, runs a smoke month before it writes anything: it checks that no code the long history reads in parts has two parts holding one session, and works every session of January 2019 over every code, writing nothing, which takes about a minute. A refusal prints `ledger-build: refused before writing:` with the codes or the session and the fault, and the build answers 4 having written nothing; the store is as it was, and the fault is a code defect to fix before the build runs again (see: A ledger build finds a setup's history by its code and its session, and runs one month over every code before it rebuilds). Its line `the smoke run worked ... writing nothing` reads that it passed.

The codes the operator names are asked of the provider again, each once, off-peak and while no writer runs, the asks written as `ASKED` for a code's own member sessions or `ASKED:FOR` where a company traded under another code before (see: A code's member sessions still without a price after the provider was asked again are marked held none and never asked again):

```bash
dotnet run --project src/EquityBrief.Worker -- long-prices --capture --into data/long-prices --again WOLF_old2:CREE,VTLE:LPI,ADCT_old
dotnet run --project src/EquityBrief.Worker -- long-prices --write data/long-prices
dotnet run --project src/EquityBrief.Worker -- long-prices --held-none data/long-prices
dotnet run --project src/EquityBrief.Worker -- long-prices --spans
```

`--again` states its requests and weighted calls before the first, refuses an ask for a code holding sessions marked held none before asking anything, asks each code's prices, splits and dividends whether or not the folder keeps them, adds a code the pull does not hold and reads its filer, and keeps the asks and their instant in the folder's `again.json`. From the 24.19 correction of 2026-11-24 the folder keeps every ask made, a code asked again taking its newest, and every capture, with `--again` or without it, carries each code asked before into the codes it writes, so a later ask never leaves a code asked for another out of the next write. `--write` writes the six tables whole as always. `--held-none` then marks each code an ask was for with its member sessions on every index through the store's newest stored session still without a price, a run of back-to-back sessions a row, and names each code with its sessions; the long history's lists name them as the provider holding no price for them from then on. `--spans` follows, since the write reads the spans again.

**The holes filled from second sources, from the 24.19 correction.** Run by hand, on the operator's word, while no night, off-peak run, local run, build or monthly run is writing, from a clean copy of main's commit or the checkout on main, before the store run of the every-session table that reads them (see: A hole inside a code's own prices is filled from a second source's traded prices where they hold one ratio to the store's on each side, never interpolated):

```bash
dotnet run --project src/EquityBrief.Worker -- long-fill
dotnet run --project src/EquityBrief.Worker -- long-fill --word
dotnet run --project src/EquityBrief.Worker -- long-fill --again BGG,JDSU,MNKKQ,NEBLQ,PKY,TNGO --word
```

Without `--word` it reads each index's long history as the lists do, which takes minutes an index, and prints each code holding sessions with no price inside its own prices, its runs back to back on the calendar, the counts by index and the most requests it could make; it asks nothing and writes nothing. With it, it asks Yahoo's chart, then Tiingo's meta and prices over each code's holes and 45 days on each side, the code holding most such sessions first, writing each request to `source_ask` as it is made; keeps a run from the first source whose answer the judge passes into `long_fill_bar` with the source and the ratio; and writes every run asked to `long_fill_hole`, a run none filled with each source's reason, which no later run asks again unless `--again` names its code. Stooq is not asked: it sends its daily file only on a key got through a captcha and carried in the web address (see: Stooq is left out of the fill, its match widened to 0.25% for closes and 0.5% for volumes and the close calls asked again by name). `--again` reads the codes it names alone and asks each of their holes once more, the six close calls of the first run under the bands widened on the operator's answers of 2026-11-28; a code it fills has its rows written again by `ledger-build --codes` on each index it was a member of. Its last lines give the sessions filled from each source and those still open, and its run log row the same. Tiingo is asked only where the worker's secrets file sets `EquityBrief:Providers:Tiingo:ApiKey`; the run's first line says whether it is set and never prints the key. A run stopped part way is run again with the same line: what it kept stands, and Tiingo's asks so far count against its 50 an hour, 1,000 a day and 500 codes a month, the run waiting out the hour or the day where one is spent and leaving a code past the month's open.

**The check settled, the corrected codes written again and the draws, from the 24.19 closing plan.** Run by hand in this order, each on the operator's word and while no night, off-peak run, local run, build or monthly run is writing, after the folded build (see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table) (see: The rows of the codes a correction moved are written again code by code, as a full rebuild writes them for those codes):

```bash
dotnet run --project src/EquityBrief.Worker -- long-fill --settle
dotnet run --project src/EquityBrief.Worker -- long-fill --settle --word
dotnet run --project src/EquityBrief.Worker -- long-fill --settle --store --word
dotnet run --project src/EquityBrief.Worker -- long-fill --proof --store
dotnet run --project src/EquityBrief.Worker -- ledger-build --codes <code,code> --index <code> --word
dotnet run --project src/EquityBrief.Worker -- long-fill --recheck --word
dotnet run --project src/EquityBrief.Worker -- long-fill --sample --word
dotnet run --project src/EquityBrief.Worker -- long-fill --proof --word
dotnet run --project src/EquityBrief.Worker -- long-fill --members --draws <file>
dotnet run --project src/EquityBrief.Worker -- long-fill --settle --unasked --word
dotnet run --project src/EquityBrief.Worker -- long-fill --mark-codes BLFS,CBKCQ,GLAE,KIDBQ,TAT --word
```

`--settle --unasked`, on the operator's answer of 2026-11-29, runs the check on the three indices as `--settle` does and asks no source: it lists each difference of 1% or more off a stock's own prices with the table's figure and the other side's, and with `--word` marks each stock-session unreliable with its reading named, one a standing mark already skips left as it stands, and writes a settled row for each it marks.

`--mark-codes`, on the operator's later answer of 2026-11-29, stands in for `ledger-build --codes` for the five codes the closing corrected: it lists each named code with its corrected sessions and the span it would mark, and with `--word` marks each code unreliable from its first corrected session through the newest stored session, one mark and one settled row a code, a named code holding no correction left as it stands; it asks nothing and takes seconds (see: A corrected code whose rows are not written again is marked unreliable from its first corrected session on).

`--settle` runs `ledger-check --every-session` on the three indices, then prints the differences by index, group and reading, the codes with differences off their own prices, wild closes and stretches of another instrument's prices, and asks nothing; with `--word` it asks Yahoo and Tiingo in the order of the stock-sessions each affects, writes each correction, mark and close held, and prints each code's outcomes and the counts. `--settle --store` asks no source: it leaves each wild close a source confirmed or replaced as it stands, keeps every other whose close lies within its session's high and low on at least half its 50-session average volume, lifting its mark where one stands, and marks the rest unreliable, printing the counts; without `--word` it writes nothing; and `--proof --store` draws the 20 corrected stock-sessions `--proof` draws, each with the provider's close and each source's close its settling recorded, asking nothing and writing nothing (see: Every wild close is settled from the store alone, kept within its session's range on half its 50-day volume and marked otherwise). `ledger-build --codes` writes the named codes' rows on one index again, as `--every-session --again` and the long and standing builds would write them, and states what it would write without `--word`; on a copy of the store, its rows for those codes are held to a full rebuild's before it runs on the store. `--recheck` runs the check over the corrected stock-sessions alone and marks each it still finds apart. `--sample` draws 1,000 stock-sessions from at most 250 codes by its seed, `--count`, `--codes` and `--seed` setting them, and holds each to Tiingo's close, printing the share agreeing by index and period and each disagreeing stock; `--proof` draws 20 corrected stock-sessions with the provider's, Tiingo's and Yahoo's closes. `--members` holds the S&P 500's drawn membership differences, a line of a code, its session and `table` or `ledger` each in the file `--draws` names, to IVV's N-PORT filings on each side of each session under the archive's agent, one request a filing, prints each with what each filing holds and the count disagreeing with every side read, and writes nothing (see: The S&P 500's membership proof holds each drawn difference to IVV's N-PORT filings on each side of its session).

**Order changes, fill odds and the 4:30 pm check, from 24.47.** Each night's order changes are written by the work after the night as the night ends, every fill and sale the night's prices make among them, and again by the AI stock picker's process once its picks are stored the next morning, so nothing is run by hand for them; a night named is worked again by hand with the first line, which prints the lists and, with `--word`, writes them and sends the message (see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message):

```bash
dotnet run --project src/EquityBrief.Worker -- order-changes --night <yyyy-MM-dd> --word
dotnet run --project src/EquityBrief.Worker -- fill-check --word
dotnet run --project src/EquityBrief.Worker -- fill-odds --index GSPC --word
```

`fill-check` is the 4:30 pm check, a process of its own outside the night (see: The fill check asks EODHD's live quotes after the close on its own run, one request a page of symbols). Register it with the scheduler at half past four in New York on weekdays, its trigger set in New York time so daylight saving cannot move it, after the close all year: it reads at once as the 4:30 pm check, and on a day the exchange is closed it asks nothing (see: The fill check is scheduled at 21:30 UTC on trading days, after the close all year) (see: A fill check reads at once when it starts as the newest check its start has passed, and no run waits for a later one). Without `--word` it prints the waiting orders it would read and the requests it would make; `--now`, the same, is still taken. It writes no fill: the night's fill step stays the record, and the night's order changes name each order the two read otherwise.

**The session's checks, from the operator's ruling of 2026-11-30.** `fill-check --word` also runs at 10 am and 3 pm in New York, the 4:30 pm run staying the day's confirmation (see: The fill check reads every waiting order and open trade three times a trading day on its own run, a page of symbols a request under the day's cap). From 27.2 the same task starts a fourth time, at 8:30 am, which reads the news of every order that could buy that day and no price, as The read before a buy above says. Register three weekday triggers on the one task `EquityBrief fill check`, from the correction of 2026-12-20 where each had been a task of its own, and then the 8:30 one with `tools/register-tasks.ps1`, each the same command from the main checkout's Release build, handed to the script that keeps its output, `& '$root\tools\scheduled.ps1' fill-check --word`, their triggers at 10:00, 15:00 and 16:30 New York time, set in New York time so daylight saving cannot move them, on the operator's answer of 2026-12-11 to the sign-off review (see: A fill check reads at once when it starts as the newest check its start has passed, and no run waits for a later one). A run reads at once when it starts, whatever second, as the newest of the day's three checks its start has passed, or the first where none has, and never waits for a later check, so the scheduler's start a second or two past its minute reads as its own check; on a day the exchange is closed it asks nothing. It names itself under `running/` from its start until it has published, and its run id is its own start's. Each run reads every waiting order and open trade, asks at most what the day's 1,500 asks leave, says on its log row and on the Run page how many it asked about where that is fewer than it watches (see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so), writes what it read, sends one message for each stock the first check of the day to see it reach its price saw, and draws the read-only copy's Reached today again and uploads it where a whole copy is held (see: The read-only copy holds Reached today and is published again after each check, the one page of it drawing a live quote). `publish-site --reached --upload` does the copy's part alone, by hand.

The off-peak run writes the newest night's order changes where no run wrote any or the last one of that night failed, `order-changes --missing`, as its first step and before the next open (see: The night's order changes are written whatever the picker's process meets, and the off-peak run writes a night no run wrote); by hand it writes nothing where the last run wrote them. A night written before its last run failed is written again with no second phone message.

**Selling at the take-profit during the day, from 24.61.** Nothing is run by hand for it. The work after the night runs the `take-profit-paper` stage straight after the order changes: it enters each live account's variant once, stores each trade of the variants and of their accounts once ended, and writes one row on the run log naming how many of each (see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once). The long test selling during the day is walked by `verdict-sums` beside each rule's own halves, so it is refreshed after each monthly run. Each rule's two figures on every index, as the case for promotion's entry draws them, are read with:

```sql
SELECT index_code, family, half, multiple, counted, close_edge, day_edge, left_out
FROM take_profit_day
WHERE level = 0 AND run_id = (
    SELECT run_id FROM run_log
    WHERE stage = 'verdict-sums' AND outcome IN ('ok', 'partial')
      AND EXISTS (SELECT 1 FROM take_profit_day AS held WHERE held.run_id = run_log.run_id)
    ORDER BY rowid DESC LIMIT 1)
ORDER BY index_code, family, half;
```

The operator's press on the case for promotion is refused until 6 Feb 2027 and stored from then; the accounts change with the build made on it (see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator).

**Selling at a stop during the day, from 24.66.** Nothing is run by hand for it either. The same `take-profit-paper` stage enters two more paper versions of each live account, one selling at its stop during the day with nothing else changed, entered on the stage's first night, and one at the way of selling its own earlier years rank best, entered on the first night after a sums run has walked them, and stores each of their trades beside its account's once ended; its run log row names how many of each (see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027). `verdict-sums` walks each rule's two halves at 76 ways of selling and each book's at 114, beside its other walks, so the figures are refreshed after each monthly run, and its row names the first session the store holds a VIX close for. Each account's figure in each half as it sells today, at its stop during the day alone and at the way its earlier half ranks best, with what each is over and how many were read as calm for want of a VIX close, are read with:

```sql
WITH newest AS (
    SELECT run_id FROM run_log
    WHERE stage = 'verdict-sums' AND outcome IN ('ok', 'partial')
      AND EXISTS (SELECT 1 FROM stop_day AS held WHERE held.run_id = run_log.run_id)
    ORDER BY rowid DESC LIMIT 1),
ranked AS (
    SELECT index_code, family, setting,
           ROW_NUMBER() OVER (PARTITION BY index_code, family ORDER BY edge DESC, setting) AS place
    FROM stop_day
    WHERE run_id = (SELECT run_id FROM newest) AND half = 'long' AND setting > 0 AND edge IS NOT NULL
      AND sells <> 'next open' AND NOT (trail = 'widened' AND read_as_calm > 0))
SELECT s.index_code, s.family, s.half, s.trail, s.begins, s.sells, s.takes, s.counted, s.edge,
       s.in_the_day, s.held_both, s.read_as_calm, s.calm_sessions, s.left_out, s.unread, s.no_beta
FROM stop_day AS s
LEFT JOIN ranked AS r ON r.index_code = s.index_code AND r.family = s.family AND r.place = 1
WHERE s.run_id = (SELECT run_id FROM newest)
  AND (s.trail = 'today''s' AND s.takes = 'close' OR s.setting = r.setting)
ORDER BY s.index_code, s.family, s.half, s.setting;
```

The rows whose `sells` is `next open` are a book's stop sold at the next open after its close, so the row above each says what that same close is worth to it. The paper versions stand in `stop_variant` with the way each sells and the night it began, and their trades in `stop_trade`. No press decides anything here: the run of 6 Feb 2027 reports both versions beneath the take-profit's and the operator's word after it moves an account.

**The site sweep, from 24.56.** Once the work after the night has kept the night's picks proof it runs the worker's `site-sweep`, which starts the read surface built in the night's copy with the same verb: the surface draws the main pages inside its own process and no other, each index's twenty screens as first opened, the ten all three share and each running rule's own page, following no link and making no press, holds each to the sweep's rules, says how many of their counts and links lead to a page it does not draw and so were not checked, and keeps its result under the data root as `site-sweep.json`, and the worker stores it as the night's row of `site_sweep`, a night whose sweep left no result for it as not run, and sends one phone message where it was not clean and a topic is saved; past 4 hours the sweep's process is stopped and the night kept as not run (see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules) (see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own). The Run page's board keeps it a row of its own beside the sweep of every page's, and each row needs a look while its findings stand, which the bar's light counts: the sweep of every page's stay until a newer one has finished clean. From 26.1 both also hold the bar on every page, its index menu, its search and its light, the light to the count of the Run page's list, and no page but the Run page to a warning of the machine's (see: A status light in the bar stands for the machine's warnings, and no reading page draws one). From 28.5b both hold Everything running to the register and the stored picks: how many accounts and tests run and how many tests wait, each test once, and each line of what a rule and a test do to the settings they are registered with (see: Everything running lists each test as what its rule does and what the test does instead). By hand the sweep is the one of every page, the newest night's and the twenty before it, as after a merge that changes pages, from `main` and while nothing else runs:

```
tools/site-sweep.ps1
```

It builds a clean copy of `main`'s own commit with the read surface in it, as the night builds its own, so it sweeps the merged pages whatever build the checkout holds and writes over no surface serving from it, then waits as Sunday's job does and stores its row; `tools/site-sweep.ps1 --check` prints what it would build and run and runs nothing. The worker's `site-sweep --keep` stores what the surface last kept and runs no sweep, and its `site-sweep --main-pages` sweeps the main pages alone. The surface's verb alone, `dotnet run --project src/EquityBrief.Api -c Release -- site-sweep`, sweeps every page and keeps its file and stores nothing; a branch's build refuses the operator's store, as its server does. `tools/ci.*` runs the sweep of every page over the suite's constructed night as its own step, where a finding fails the gate.

From the operator's order of 2026-12-05 a sweep reads before each page whether a night holds its lock or a weekday's night is due within 10 minutes or started within the last 15; where one is, it stops there and keeps its result as found, with one finding naming how many pages it drew and why it stopped. Every page of the newest night and of the twenty before it is drawn by `site-sweep --nights`, a job of its own each Sunday at 23:00 UTC, 6 pm Eastern in winter, after the research run: it waits up to 4 hours, asking each minute, while a night, a drain, a step of the monthly run or the AI stock picker holds its lock or the research run holds `research.lock` in the copies' folder, which it holds from its start to its end, sweeps nothing and says so where one still holds, and otherwise sweeps the newest night and each of the twenty before it, stopping between two pages as the night's sweep does (see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday). Its task:

```powershell
$root     = 'E:\Stock Analysis  Tool Ideas\EquityBrief'
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable `
              -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
              -ExecutionTimeLimit (New-TimeSpan -Hours 9)
$sweep    = New-ScheduledTaskAction -Execute 'powershell.exe' `
              -Argument "-NoProfile -ExecutionPolicy Bypass -Command `"& '$root\tools\scheduled.ps1' site-sweep --nights`"" `
              -WorkingDirectory $root
$at       = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Sunday -At 6:00pm
$at.StartBoundary = '2026-12-06T23:00:00Z'
Register-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief site sweep' -Action $sweep -Trigger $at -Settings $settings
```

**A line under a night on the Run page.** Where the operator asks for a line to stand under a night, it is written once from `main` with the night's session and the operator's words, and the Run page draws it beneath that night's headline:

```
dotnet run --project src/EquityBrief.Worker -- night-note --session 2026-12-04 --words "The night ran a second time at 8:04 pm by mistake."
```

It writes one row on the run log and is refused for a session the run log holds no night of. It is run through a remedy file when a change owes it, as `tools/remedies/2026-12-05-24.56-the-line-under-the-night-of-4-december.txt` does.

**A queued survivor taken out of the queue, from the 24.35 correction of 2026-12-06.** Where the operator says a queued survivor is to leave the queue, it is retired once from `main` with its number on the Improvement loop page and the operator's words, while no night is running:

```
dotnet run --project src/EquityBrief.Worker -- survivor-retire --id 15 --why "It buys the same trades as survivor 14."
```

It writes the survivor's retired state alone: its picks and its row in the notebook stay, no night walks it again, and the Improvement loop page draws it among the retired with the words. It is refused for a survivor not queued and for no words, a registered one being retired as its variant through the registrar. It is run through a remedy file when a change owes it, as `tools/remedies/2026-12-06-24.35-survivor-15-retired.txt` does.

**A night's order changes written again, from the correction of 2026-12-01.** `order-changes --night <yyyy-MM-dd> --word --quiet` writes a night's lists again under the code as it stands, each line with the figures its table draws, sending no message and storing no trailing stop again; the pages and Reached today's Recorded column read the newest run of the night. After the correction's merge, while no writer runs, the remedy `tools/remedies/2026-12-01-24.53-the-order-changes-of-30-nov-again.txt` writes the night of 30 Nov again so its Reached today reads each account's own lines (see: The order changes are drawn a tab an account with each order in a broker's words, and copied as a list for a broker). A run that could not write them leaves a failed row on the run log with why, its process ends in an error, and until a run of that night writes them a row of the Run page's list says so, the bar's light counts it and each page drawing an order's state draws one line saying it may be an earlier one (see: Every list a night's order changes name is one the store takes, and a night whose order changes fail says so on Home and the Run page) (see: A status light in the bar stands for the machine's warnings, and no reading page draws one). After the 24.63 correction of 2026-12-16 merges, `tools/remedies/2026-12-16-24.63-order-changes-of-15-dec-again.txt` writes the night of 15 Dec again, which its AI stock picker's process could not.

`fill-odds` walks one index's live rules' past orders over the long history and writes how often each band and days left filled, which every waiting card reads; without `--word` it prints the live plans buying at a level and the past orders it would walk. It reads the store as the buy and sell points' test does, for as long, so run it on the operator's word while no night, off-peak run, build or monthly run is writing; until it has run on an index, that index's waiting cards say too few past orders say how often they filled.

**The phone messages.** The order changes and the 4:30 pm check send one message each through ntfy where a topic is saved, holding tickers, prices and dates and never an account's size (see: Phone messages go through ntfy on a topic only the secrets file holds and carry tickers, prices and dates alone). The topic is the one setting `EquityBrief:Notify:NtfyTopic`, saved in the worker's `appsettings.Secrets.json` by the operator alone, and no command prints it. To set it up:

1. Install the ntfy app on the phone, from the App Store or Google Play.
2. Choose a topic name no one would guess, long and random, since whoever knows it can read the messages.
3. In the app, subscribe to that topic on the default server, ntfy.sh.
4. Save the same name under `Notify` → `NtfyTopic` inside the `EquityBrief` section of the worker's secrets file.
5. Run `order-changes --night <the newest night> --word` once: its first line says the topic is saved, without printing it, and the phone shows the night's order changes.

With no topic saved nothing is sent and no run says anything of messages (see: A command says nothing of phone messages while no topic is saved), and Paper trading's Order changes section and the waiting cards draw as they do with one.

**The sector splits, from 23.9.** Read by hand once the long ledger stands, writing no store row, asking nothing of anyone and calling no model:

```bash
dotnet run --project src/EquityBrief.Worker -- sector-splits --measure
```

It prints first the sector map's agreement with today's GICS sector on the names both read and the industry headings it names no sector for, then on each index and the three together each family's settled setups, the long ledger's as ruled before 2019 and the standing ledger's from it, split three ways on its sector as it stood: by the sector fund's 5-day change, by the fund against its 20-day average and by the sector's third among the sectors by its members' 63-day mean return, each split by era with its trades, its share reaching target and its mean edge after costs, and the setups no split could read. It ends by saying whether the pullback with its sector below its 20-day average holds in every era over the three together at 50 trades a side, which is what goes to the operator as a variant; nothing is registered on it (see: The sector splits read a sector as it stood off the funds' industry headings through a stated map, and the filed GICS sector after the schedules end). The read holds the store for as long as it reads, so run it while no night, off-peak run or build is writing. The History page's labels row shows, on each index, whether every member's stories stand labelled and the sessions since, which the industry news mood split waits on (owes: The industry news mood split read once every member holds its labels).

**The long search and the buy and sell points, from 23.8.** Each runs by hand on one index at a time once the long ledger stands, asking nothing of anyone and calling no model:

```bash
dotnet run --project src/EquityBrief.Worker -- loop-search --long --index GSPC
dotnet run --project src/EquityBrief.Worker -- plan-points --index GSPC
```

`loop-search --long` walks the breakout's and the drift's grids over the long history once a setting, the listings held to the index's floors alone as the long ledger holds them, and from the 23.8 correction on the S&P 400 and 600 to the profit check too, read off the SEC's facts from the first year they cover 90 in every 100 members and said beside the run, the years before it on the floors alone (see: The profit check over the long history reads the long facts from the first year they cover 90 in every 100 members, the years before it unchecked), and searches each family from its first test year and every third test year after with the setting carried between, judging it against the rule's provisional setting as the tester judges a proposal (see: A search over the long history re-runs every third test year with its setting carried between). It writes `long_search` and its run log row a family at a time, so a run stopped before the night's window, which it refuses to start inside, goes on from the next family when run again; a family whose search reads the standing history alone is named with that reason. From the 23.8 correction it searches the dip's own sweep's grid the same way at its first stage against its live rule, where one stands at no hook, and names what blocks each pullback's search: the S&P 500's is the swing filter, searched over no grid, and the S&P 400's and 600's design search keeps eight scored years a stock's year each (see: The long search walks the dip's own sweep's grid at its first stage and names what blocks each pullback's search). `plan-points` walks every setup the pullback, the breakout, the drift and the dip passed under its live rule under each of the 296 combinations of an entry, a stop and a sale, writes every combination's figures by year, era and market regime to `loop/checks/plan-points-<index>.html` with its figures beside it under the data root, works CTSH of 2026-11-06 through every combination on the S&P 500, and writes each family's recommended combination over the years no setting was chosen on beside the traded plan's, and each one's edge from 2019, to `plan_point`; since the refinements below keep a wider stop or a level's distance where it does better from 2019, that edge was read in choosing the recommendation and reads high, and each plan's record from its registration is its test (see: Every price family's traded plan's buy and sell points are tested over the long history and one combination is recommended a family an index). From the 23.8 correction each edge is over the rule's plan on every member of the index that session, bought at its own next open and walked under the combination's stop and sale, and beside it stands the edge over the index's own fund held the same sessions; `loop-search --long` prints and stores the same fund line beside its verdict (see: Every result over the long history is judged against the benchmark as ruled, with its index's own fund held over the same sessions as a second line), and with `--again` searches afresh a family already written through the same session, as a correction's remedy does. Each with `--print` writes nothing. Neither registers or changes anything; the Loop page's card of the long history draws each family's newest, and a recommendation reaches the restart only on the operator's word. From the operator's order of 2026-11-10 each run then walks a recommendation stopping 2 typical days under its buy again at 2.5, 3 and 4, and one buying at a zone or the average beside the median distance under the close, and prints each refinement's figure from 2019 beside the one it would replace before writing the recommendation that stands (see: A recommendation stopping 2 typical days under its buy is walked again wider and buying at a level beside the same distance under the close, each kept where it does better from 2019). `plan-points --index GSPC --drift-checks` reads the same history and prints the drift as traded beside its first-pullback entry and its sales check alone and together, and on `MID` the sales check, writing nothing (see: The S&P 500 drift's first-pullback entry and the drift's sales check are measured read-only over the long history). Each holds the store while it reads, so run it while no night, off-peak run or build is writing.

**One family's buy and sell points, and the live plan's record from 2019, from the 23.10 correction of 2026-11-13.** `plan-points --index MID --family dip` walks and writes the dip's setups alone, its report at `loop/checks/plan-points-<index>-<family>.html`, the other families' newest rows standing. Every run writes beside a family's recommendation the plan its live rule states, walked over the family's setups from 2019: the mean move of its fills from the fill to the sale and the share that sold above the fill, which a pick's card selling on its time limit alone draws as that rule's record, and until a run writes them the card says the record is being worked out (see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at).

**The notebook and the one tester, from 24.26.**

```
dotnet run --project src/EquityBrief.Worker -- notebook-fill
dotnet run --project src/EquityBrief.Worker -- idea-test --file <path> --source "the operator"
dotnet run --project src/EquityBrief.Worker -- book-test --line "<book line>"
```

`notebook-fill` writes to the notebook every proposal the monthly runs tested, every search over the long history and every test of the buy and sell points the store holds, and the operator's two ideas waiting for their shapes, each once; run again it writes only what it has not, and prints each source's rows, those the notebook held before and those written. `idea-test --line "<line>"`, given once a line, or `--file <path>` holding one a line with `#` opening a comment, tests each line of the grammar, as `event pullback(600) · if sector_month above tenth 5 · buy next open · stop 1.5 typical days · take profit whole at 2 risks · sell after 20 sessions`; a line outside the grammar is refused naming the part it could not read, and one whose canonical line the notebook holds is refused with the day it was tested. Every line of one run is judged together from 2019 at the weekly bar, so give a run's lines in one command, and `--source` names who wrote them, the operator by default. It reads each index's long history as the plan point test does, minutes an index, refuses to start while the night holds the store, and writes each line's figures, verdict and why to the notebook, which the Improvement loop's page draws (see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from). From 24.27 each line it passes is written as a survivor, and from 28.5c queued with why it waits, its words printed as `idea-test: survivor <state>: <why> <line>`; each night after the store copy's row walks the queued survivors and starts none (see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices). On your yes, `survivor-start --id <survivor> --word` starts one as a test of its strategy's rule, its number the row the survivors' table holds it in; it is refused, and stays queued, where its strategy runs all the tests it has room for or can't yet run a part of its line, and where it has no result on past prices beside its rule as it runs now, which `test-past --idea <survivor>` works, and nothing it writes changes a running revision. Given `--picks <file>` it walks each line, one the notebook holds among them, writes each pick it walked to the file a row, `line,ticker,session,filled,result,edge,fund_edge,sessions,end`, the result and the edges in the pick's own risk, and writes nothing to the store: the trade-by-trade read of a line's figures, on the operator's order of 2026-12-05. Name a file outside the checkout, under a scratch folder.

**A book idea by hand, from 24.37b.** `book-test --line "<line>"`, given once a book, or `--file <path>`, tests each line of the books' grammar, as `book 600 · rank by return_quarter 2 highest, beta 1 lowest · hold 10 · stop none · take profit none · reshuffle monthly`: one to three readings each weighted 1, 2 or 3 and ranked highest or lowest first, 5, 10 or 20 held, a stop or none, a take-profit or none and a reshuffle weekly, every two weeks, monthly or quarterly. It reads every member of the line's index on every session from 2005, a year a statement so no writer waits long, and its prices as `idea-test` does; refuses to start while the night holds the store; judges every book of one run together in points a month against the index's members held equally; and writes each to the notebook, `--source` naming who wrote it. A line the notebook holds is passed over with the day it was tested; `--measure` walks and times the lines and writes nothing. One that passes runs on paper by itself each night from that night and is drawn in the Improvement loop page's queue, and from 28.5c it becomes a paper version on its index's Quality step only when you start it, by `survivor-start` as any idea is; it goes live only on your approval (see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues). Each Sunday's research asks for one book an index and tests it the same way, so it needs no command.

**The pullbacks' search, from 24.35.** Run by hand over the long ledger once it has been rebuilt through the 24.19 correction, outside the nights, the local runs and the Sunday run, and only on the operator's word (see: The pullbacks' search walks the swing filter's dials as grammar lines, chosen on 2005 to 2018 and judged together from 2019):

```bash
dotnet run --project src/EquityBrief.Worker -- pullback-search --index GSPC
dotnet run --project src/EquityBrief.Worker -- pullback-search --index GSPC --word
```

`--index MID` and `--index SML` search the S&P 400's and 600's pullbacks the same way, each from its own live rule's dials and plan and over the setups that rule's other gates pass.

Without `--word` it reads the live swing filter's registration, prints the live setting as a line, each of the first stage's 81 lines, their count with the second stage's 14, and the time measured on the live setting's line, then walks and writes nothing; that output is what goes to the operator. With it, the one tester walks the first stage, the setting best on 2005 to 2018 is chosen, the second stage's lines are walked from it, and all of them are judged together and written to the notebook as a search over the long history, which the Improvement loop page's search card draws. The grammar's lines the search writes can be tested by hand as any line: a buy as `buy 1.13 typical days under the close within 20 sessions`, a sale as `take profit first band else 2 risks`, and the dials as `filter strength 0.5, breadth 0.45, depth 1 to 5, dry-up 1.5, arrival 3, reward 2, stop 0.5 to 4, band 0` after `event pullback(500) loose`.
**The idea box, from 24.39.** Type an idea in plain words into the box on the Improvement loop page and press Ask the model. The press writes the words and starts the box's worker, which waits for the local model's lock, asks the pinned model and writes what it understood; the card shows it above the line within a minute once the model is free, and later where the night, a local run, the labeller or the picker holds the model. Press Confirm only where the line says what you meant: the confirmed line is tested first in the next Sunday run, and nothing unconfirmed is ever tested. Where the read surface cannot start the worker, or a press was left unread, read it by hand while no night is writing:

```
dotnet run --project src/EquityBrief.Worker -- idea-box --press <id>
```

A press read already is not asked again. An idea not read says why; type it again in other words (see: An idea typed in the box is read into one grammar line by the local model and joins the week's tests only on the operator's confirm).

**The reading recipes, from 24.30.** A recipe is one line over the catalogue's fields: `change(x, n)`, `ratio(x, y)`, `average(x, n)`, `rank(x, index)` or `rank(x, industry)`, and `history(x, n)`, at most two deep, each span one of 5, 10, 21, 63, 126 and 252 sessions. Enter one, and list what a run would work on an index, while no night is writing:

```
dotnet run --project src/EquityBrief.Worker -- recipe --add "rank(change(rsi, 21), index)" --words "rsi's month change against the index"
dotnet run --project src/EquityBrief.Worker -- recipe --run --index SML
dotnet run --project src/EquityBrief.Worker -- recipe --run --index SML --word
```

A line outside the grammar is refused with why and writes nothing; a line entered before says so. A field the catalogue does not hold is listed under the Improvement loop page's Data the store lacks and the recipe is not entered; a recipe reading the stock's industry or the reports' words is entered and waits where the store holds none, listed the same way; neither blocks anything. From 24.38 three operations more read: `industryrank(x)`, where the stock's industry's members' mean of x stands among the index's industries; `lead(x)`, the S&P 500's members of the stock's industry less the stock; and `season(x, 3)` or `season(x, 5)`, x over the coming month in each of the last 3 or 5 years; and `filing_text_change`, how much the stock's newest report's words moved in a year. The four the phase tests are entered by the remedy `tools/remedies/2026-12-04-24.38-the-new-readings-recipes.txt`. An idea reads a recipe by its number, as `if recipe_2 above tenth 7`, and an idea of the stocks about to report names its event as `event premium(600) 5 days before`, 5, 7 or 10, buying at the next open and at most 5 a night by `report_crowding highest` (see: An idea may read a recipe by its number and waits to run until its setup reads recipes). Without `--word` the run prints each recipe not yet run on the index, the fields it reads and the every-session table's sessions, and works nothing: that is what goes to the operator. With it, each recipe is worked over the table and written only where its figures on 20 sessions spread evenly over the index's span, worked again with every later session removed, are the same; a recipe that differs is refused with nothing of it written. No rule reads a recipe (see: A reading recipe is a closed set of operations over stored fields and is kept apart from the pinned catalogue).

**The trained partner, from 24.31.** On one index at a time, while no night is writing:

```
dotnet run --project src/EquityBrief.Worker -- partner --index SML
dotnet run --project src/EquityBrief.Worker -- partner --index SML --word
```

Without `--word` it reads the index's own rows off the every-session table and the long history's closes, from 24.51 a member each 10 sessions from 2005 to 2018 with its return over the 2 weeks after, and prints how many learn on 2005 to 2014 and how many check on 2015 to 2018, fitting nothing: that is what goes to the operator with the time it takes. With it, the learned score's trees are fitted on the learning rows alone, checked on the others, the best-scored fifth's 2-week move less the other fifths' judged against 1,000 scorings of the same rows with the scores shuffled, and their tables written for the AI stock picker's summaries: which readings mattered most, each one's fifths and the grids of the best three two by two, each cell with its cases; its line printed says how many shuffled scorings did as well and the verdict. A fit read over the month after stays as it was written. Nothing after 2018 is read and no table names a stock or a date; no rule reads the partner (see: The trained partner learns each index's members over 2005 to 2014 and is checked on 2015 to 2018, and its tables name no stock and read nothing from 2019) (see: The trained partner learns the 2 weeks after each session and is judged against a thousand shuffled scorings of the years it never saw). After 24.51's merge it is run on each index in turn by the remedy `tools/remedies/2026-11-29-24.51-the-partner-over-two-weeks.txt`, while no writer runs and before the picker's first rules over the store.

**The trained partner's account, from 24.51.** It runs in the AI stock picker's own process, `judge-pick`, straight after the picker, each morning the picker runs, with no command of its own, and stores each index's top 5 by the partner's newest fit whenever it ends, never stopped, its picks for the first open after it stores them (see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes); its run log row names each index's picks and the fit, or why an index stored none. Its account is drawn on the picker's trades page as the trained partner (see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade).

**The reviewer, from 24.36.** For one index and one night, once the night has finished:

```
dotnet run --project src/EquityBrief.Worker -- review --index SML --night 2026-11-20
dotnet run --project src/EquityBrief.Worker -- review --index SML --night 2026-11-20 --word
```

Without `--word` it prints the night's picks by family and the members holding the night's readings, and writes nothing. With it, each pick is matched among its family's settled setups on the index from both ledgers that closed before the night, on the readings the family's newest learned score weighs most, at most 250 and no figure under 30, and 100 of the night's members drawn by a hash of the index, the night, the family and the stock are matched the same way; each is written once, and a night reviewed already writes nothing again. From 24.36b the off-peak run, as its last step from 24.56's correction, reviews every index-night holding a listed pick that no review holds, an index at a time and each index's oldest first, since one night's review measured 135 seconds an index on the operator's store; a night holding the AI stock picker's picks takes longer, its index's stocks on every session read first, once for all that index's nights and three months a read so a writer waits for no more than that (see: The reviewer matches each pick among the past cases like it that closed before its night, and a seeded draw of the night's members the same way) (see: The off-peak run writes the queued reports before it reviews the nights, and reviews every night holding a listed pick and no review). The same command reviews the nights before the step existed, by hand on the operator's word and while no writer runs, about two minutes an index-night:

```
dotnet run --project src/EquityBrief.Worker -- review --pending
dotnet run --project src/EquityBrief.Worker -- review --pending --word
```

**The books' holdings and the survivors' picks, from the 24.36 correction.** The same step reviews each holding Quality at a fair price or the Fundamentals family chose on a night among its book's past holdings, judged in points a month against the index's stocks, and each pick a queued survivor took among the setups its own line keeps, walked under its own plan; a night is pending while a family, book or survivor holding a pick on it has none, and the books' and the survivors' from the night of 2026-12-01 (see: A book's holdings are matched among its past holdings like a pick and judged in points a month against the index's stocks) (see: A queued survivor's picks are matched among the setups its own line keeps, walked under its own plan). An earlier night's books and survivors are reviewed by hand, on the operator's word and while no writer runs, from the first night named; without `--word` it prints the index-nights and writes nothing:

```
dotnet run --project src/EquityBrief.Worker -c Release -- review --pending --from 2026-10-01
dotnet run --project src/EquityBrief.Worker -c Release -- review --pending --from 2026-10-01 --word
```

**A night stored before readings joined the list, from the 24.52 correction of 2026-11-30.** A night's stored readings shorter than the list are read as its first readings with the rest unknown (see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first). `--rework` reviews again every index-night reviewed once from such rows, and works again the odds of every card of the newest 21 nights worked from them, each as a second pass beside the first that the page reads in its place; nothing stored is changed. Without `--word` it prints the index-nights and writes nothing. Run it by hand when no other writer runs.

```
dotnet run --project src/EquityBrief.Worker -c Release -- review --rework
dotnet run --project src/EquityBrief.Worker -c Release -- review --rework --word
```

**How a plan tends to end, from 24.52.** The same step, once the reviews are written, works the plan odds of each card of the newest 21 nights that states a plan and holds none: the reviewer's past cases most like the pick, at most 250, each walked under the card's plan in its own typical daily moves, counted as took profit or sold by the plan's own exit, out of time and stopped, with their mean result per $1 risked after costs, and from migration 186 each case walked again over the time limit with no stop and no take-profit, the median last close and the 25th and 75th percentiles stored in typical daily moves for the card's probable price row, an index's night written once. A card that can hold no odds is named once with its reason on the night's own `plan-odds` row of the run log, under the words "hold no odds": a book's, which sells at its reshuffle and sets no time limit, counted; and any other with no time limit stored or no distance to its stop by its setup and ticker, that row reading `partial`, since such a card was made wrong. A night whose row names one is not taken up again (see: A card whose book sells at its reshuffle holds no odds and says so, and a card missing its time limit is reported). Until a card's row is stored the read surface works its plan from the night's own rows, the plan its rule stored or the card's prices with the stock's typical daily move the entry check stored that night: its distances, its random bar, its weeks line and the probable price row's range at random need no run, and its past bar reads "worked after tonight's off-peak run". To fill the cards without waiting for the next off-peak run, once no other writer runs: `dotnet run --project src/EquityBrief.Worker -c Release -- review --pending --word`, which reviews any night holding none and then works the plan odds of the newest 21 nights. Without `--word` nothing is written (see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random) (see: A plan card draws its distances and random bar from the night's own rows before its past setups are worked) (see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random).

**The picker's past-case line, from 24.36b.** Each index's version made from the past cases is made once, on the operator's word, from its running version, and stands on paper from the day it is made, the picker's process adding each stock's past-case line to its round-two sheet from that night (see: The picker's round-two sheet carries one past-case line a stock, worked by code under its version's own plan):

```
dotnet run --project src/EquityBrief.Worker -- picker-past-cases
dotnet run --project src/EquityBrief.Worker -- picker-past-cases --word
```

Without `--word` it prints each index's version it would make. The line's cases are the index's members on every session whose walk ends before the night, matched on the trained partner's ten most important readings for the index, each walked under a 2-week plan taking profit at 2 times the risk until the index's version trades a rule of its own, and each line is written to `picker_past_case` with every pick's (see: The picker's past-case line walks a 2-week plan at 2 times the risk until its index has a version of its own, matched on the partner's ten most important readings). The search builds each index's pool and walker once a night inside the picker's own process under the local model's lock; the version with the line is a second local model run each night on each index.

**The picker's version striking out its account's stocks, from 24.65.** Every page and message names it "Skips stocks it holds, a test on paper" and never by a number (see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper). Each index's version made from its running version with its account's stocks struck out is made once, on the operator's word, and stands on paper from the day it is made, after migration 213 rebuilt `picker_version` to admit it with every row copied across (see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through):

```
dotnet run --project src/EquityBrief.Worker -c Release -- picker-held-dropped
dotnet run --project src/EquityBrief.Worker -c Release -- picker-held-dropped --word
```

Without `--word` it prints each index's version it would make and writes nothing. Run it by hand when no other writer runs. From the next picker run each such version runs after its index's running version, strikes out of that version's marks every stock its own account holds or has an order waiting for as the night's order states left them, and asks again only the second-round questions a struck stock won a place in and the later ones a changed winner passes into, reusing every other stored answer; its run's detail says how many it reused and asked and which stocks it struck out. On the night of 11 Dec the running versions asked about half of their 64 questions in the second round, so this adds a few questions a night where asking the whole second round again would add about 32, at about 2.5 minutes a question. Where the running version did not finish its second round, or no night stored its account's orders, the version is written as not run with why.

**The buy range's widths, from 24.29.**

```
dotnet run --project src/EquityBrief.Worker -- buy-range-widths
dotnet run --project src/EquityBrief.Worker -- buy-range-widths --index SML
```

Run it by hand once the long ledger has been rebuilt through the fixed reader of the 24.19 correction, never over the ledger before it, which leaves members out, and while no night, off-peak run, local run or build is writing. On each index, or the one `--index` names, it walks each of the pullback, the breakout, the drift and the dip whose live rule buys at the next open over its setups from 2005 under that rule's own plan, once at the open and once in a range of each candidate width, through the plan point test's own walk, minutes an index as the one tester does; a setup whose live rule buys at a level is named and skipped. It prints for every setup of each index together each width's picks offered and bought, those not bought above and below the range, its edge a pick, the winners it missed and the losses it kept out of, over the early years and from 2019, and marks the width the early years chose; it writes every row to `buy_range_width` and its run log row, and the Improvement loop page's buy ranges card draws the newest run. It registers nothing, refuses to start while the night holds the store, and no plan uses a width until the operator approves the table: the rules' ranged variants register in the one pin move before the run of 2027-02-06, and the picker's versions take the width as a version judged against the one buying at the open (see: Every buy at the next open carries a range from its last close, its widths chosen by test on the early years for each index).

```
dotnet run --project src/EquityBrief.Worker -c Release -- buy-range-widths --picker
```

With `--picker` it walks the AI stock picker's menu instead, since no live rule has bought at the next open since the restart: every stock and session the four families flagged on each index, once whichever flagged it, under each of the menu's eight plans as the picker's accounts trade them, at the open and in each width, each pick against the same plan bought on every member that session. It prints and writes the same table, the plans in place of the setups, and its run log row and the Loop page's card say the width is provisional. It reads the long ledger as it stands, on the operator's word of 2026-11-23, from `main`'s Release build while no night, off-peak run, local run or build is writing. Once the every-session table is rebuilt on the store it runs again over every member on every session, and that width replaces the provisional one from the next night with the change listed (see: The picker's buy range width is chosen first over the price families' setups under its menu and then over every member on every session).

```
dotnet run --project src/EquityBrief.Worker -c Release -- buy-range-widths --every-member
```

With `--every-member`, from the 24.29 correction of 2026-11-24, it walks the picker's menu over every member of each index on every session `session_reading` holds, each stock session with the company value the table read for it, which its costs are read by, and writes the same table; its run log row opens with the run's kind, and the Loop page's card says its width replaces the provisional one from the next night where it differs. It reads the table in one query an index and then walks in memory, adding each stock session to its thread's tallies as it goes. Run it from `main`'s Release build once the every-session table is written again, while no night, off-peak run, local run or build is writing; its time is read off its first index before the other two.

**The shared account's test, from 28.1a.** On the operator's word, it works what one account taking the orders of all of an index's running strategies would have made over the past years (see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper). It is run over a copy of the store on another drive, so the live one is not read while the jobs of the day need it: `EquityBrief__DataRoot` names the copy's folder and `EquityBrief__BesideDataRoot` the live one, whose night, picker, proof, sweep and fill checks it then waits for between two strategies. An index at a time, small caps first:

```powershell
$env:EquityBrief__DataRoot = "<the copy's folder>"
$env:EquityBrief__BesideDataRoot = "<the checkout's data folder>"
dotnet run --project src/EquityBrief.Worker -c Release -- shared-account --index SML
dotnet run --project src/EquityBrief.Worker -c Release -- shared-account --index SML --again
```

The first walks each strategy over the long history, which is the long part, and keeps every order in `shared-account/<index>/picks.json` under the data root it was given; then it walks the accounts. The second walks the accounts again from that file in a minute or so and reads no store. Beside the picks each run writes `results.json`, the figures to the cent, `results.md`, the page of tables, and `trades.csv`, every order the account was offered with what it made or why it was passed over. It writes no row and changes no account. It answers 0 where every check agreed and 3 where one did not: a strategy walked alone the way its own account trades must end with that account's dollars, and an account's trades must add up to its gain. A page whose checks do not agree opens by saying not to use it, with what does not agree. `--checks` beside either also walks the account under the four trade checks and writes `checks.md`, a table for each, and `checks.json`, its figures (see: Each of the four trade checks is read at the price paid and lets through a trade it cannot read).

**The take-profit's multiple, from 23.10's second part.** Every run walks each family's plan as it trades today beside it taking profit at 1.5, 2 and 3 times the risk, and prints for each the edge a pick offered per $1 risked against the benchmark before 2019 and from it, the multiple chosen on the years before 2019 and judged from 2019, and, where every multiple does worse than today's plan from 2019, by how much. Its last lines name the plan each family is given, `plan-points: take-profit chosen: <family>: <the plan's words>`, which a live rule takes at the restart through `register --plan` with those words as its combination; a run with `--print` writes nothing and asks nothing, so it may run on the live store outside the night's hours. The per-rule test prints the same for each live book, the Fundamentals family, the sector heavyweights and Quality at a fair price, walked at each of the nine stops and take-profits, 2, 3 and 4 typical days under the buy at 1.5, 2 and 3 times the risk, beside its own book over the test years (see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at):

```
dotnet run --project src/EquityBrief.Worker -- plan-points --index GSPC --print
dotnet run --project src/EquityBrief.Worker -- register --plan "<the live rule's name>" --combination "<the plan's words>, taking profit at 2 times the risk" --evidence "the plan-points run of <date>"
```

A family whose plan as it trades already holds a take-profit is passed over by that walk. On the operator's decision of 2026-11-18, C, `--every-take-profit` also walks the shapes on each family's live plan and on its recommended plan, each without its take-profit, and prints `plan-points: take-profit chosen: <family> (the live plan): <the plan's words>` and `(the recommended plan)` beside the run's own, without writing either or changing what the run writes. A different take-profit that wins on a live plan is registered beside the live rule with `--variant-only`, where its family keeps fewer than nine:

```
dotnet run --project src/EquityBrief.Worker -- plan-points --index GSPC --every-take-profit --print
```

**The match check, from 23.10's second part.** On each of the first five sessions after a live rule's registration the night's `match-check` row on the Run page says how many of each rule's picks matched the plan it was registered with, placed again from the stored bars, and names every pick that did not; a mismatch means the live rule is not the rule that was tested, and is the operator's to rule on (see: The first five sessions after a restart hold each live rule's picks to its registered plan placed again, and change nothing).

**A pick's recommended plan on its card, from the 22.16 correction of 2026-11-10.** The night's decision cards price each price family's pick at the plan its index's newest `plan-points` run recommends for its family, on the stock's own levels on the night, and store it on the card for Home to draw on a watched pick (see: A watched pick on Home draws the plan the long test recommends for its kind of pick, priced on its own levels and not traded). To price a night's cards again, after a new `plan-points` run or a migration adding the column:

```bash
dotnet run --project src/EquityBrief.Worker -- card-plans
dotnet run --project src/EquityBrief.Worker -- card-plans --session 2026-11-09
```

It prints how many cards it priced, asks nothing of anyone, calls no model, changes no pick, plan or rule, and is refused while a night holds the store. From the 23.10 correction of 2026-11-10 it reads the plan each family's live rule trades: a recommendation that is that plan is stored as none, since it is no alternative to it, and a card stored before its rule stated the plan is handed the order the plan places on the card's night from the stock's own bars, so it draws the plan its rule trades and not the next open's prices. From the operator's ruling of 2026-11-15 on the review of PR 699 it writes that night's cards of Quality at a fair price's and the Fundamentals family's buys again as well, each with the stop and take-profit its book's exit places from the close it was chosen at, printing how many on each index, and exits 1 where an index's part failed (see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at).

## Store maintenance

**Never edit the store by hand.** Every table has one declared writer per operation and `writer-ownership` asserts it in both directions; a hand edit is a write nobody declared.

**A run of its own copies it, and keeps the newest two copies** (see: The store is copied by a scheduled run of its own holding the drain's lock for the copy alone, and the oldest beyond two is removed once the new copy is opened and read). On the operator's word of 2026-11-20 the night starts no copy, its row after the labeller's saying so: `tools/backup` copies the store at 07:00 UTC on the mornings after the weekday nights, Tuesday to Saturday, from the build the newest night made, the copy `data/night.build` names, so it builds nothing and runs the code the night ran. Before, the night started the copy as its last step but one and the copy held the drain's lock through its whole run, 27 to 106 minutes on the E: disk in November, so the AI stock picker, which takes that lock for its one write, waited behind it. The copy waits while a night holds its lock, and for the drain, whose lock it then holds while it writes the copy alone, so a press that asks for a report meanwhile waits for the copy and not for its reading back; a drain waiting out a peak window lets the lock go for the wait. A copy started by hand with `--after-labeller` still waits for a labeller until its last row or the latest instant a labeller started with it could end, its time limit counted over the hours outside the news profile's peak windows, and ten minutes more. It copies through SQLite's own backup into the copies' folder, lets the drain's lock go, names the copy by its instant, `equitybrief-yyyyMMddTHHmmssZ.db`, opens it and reads its bars back against the store's, and where it reads keeps it and the newest copy before it that the run log names as opened and read, removing only the copies older than both; it reads no kept copy again, a copy being trusted to the reading made the night it was written, and a copy refused as it was made counts as none of the two. A copy another store made in the folder it neither counts nor removes (see: A store's copy counts and removes only the copies its own rows name, and a test or a rehearsal names a copies' folder of its own). It gives up after twenty hours. Its rows are under `backup-` and its instant: one as it starts with the stage `store-backup-started`, and one as it ends with the stage `store-backup`, which also names the copies the row before it kept that are gone from the folder, removed by no copy. The run page draws the newest copy's time and folder beneath anything to worry about, a copy started since that has written no end, and the copies gone, and its checklist carries two items on the copies: the store copied after the night began, held until the copy's own run after the night is due and failed once it has passed with no copy started, and every copy gone from the folder having a newer copy standing, which names a copy gone only where no copy newer than it stands, with the line "The store's last copy is from `<day> <month>`; no copy since." naming the newest that does. A copy ended from outside, by a hand or by a machine stopping its process, leaves its start with no end, and the line says so once a copy's longest wait and an hour have passed from its start; a copy that stands in no row of the store's is one another store or another hand made, and a copy gone that no row names as removed went by another hand, which the next copy's row and the checklist name so it is seen the morning after.

**The copies' folder is a setting of the worker's,** `EquityBrief:Backup:Folder`, absolute or under the data root, and `backups` under the data root where it is not set. It is set on a machine's own and never in `appsettings.json`, since a folder is a path of that machine: on the operator's Windows machine, on the operator's ruling of 2026-10-02, it is `E:\EquityBrief-backups`, set in the worker's `appsettings.Secrets.json`, which the night and every process it starts read. The copy's row names the folder relative to the data root, and the read surface reads it back against its own, so the surface needs no setting of its own. A folder on the store's own disk guards against a damaged file and not against the disk failing. Every worker run on the machine reads the same setting, so a night rehearsed over a copy of the store names a folder of its own under its own root beside its data root, `$env:EquityBrief__Backup__Folder = "$r/backups"` with `$env:EquityBrief__DataRoot = $r`; otherwise its copy lands in the operator's folder, where the operator's own copies never count it.

**Scheduling it.** At 07:00 UTC on Tuesday to Saturday, between the off-peak run's two slots, its start boundary pinned in UTC as the night's is, its output kept as every job's is:

```powershell
$root    = 'E:\Stock Analysis  Tool Ideas\EquityBrief'
$action  = New-ScheduledTaskAction -Execute 'powershell.exe' `
             -Argument "-NoProfile -ExecutionPolicy Bypass -Command `"& '$root\tools\scheduled.ps1' backup`"" `
             -WorkingDirectory $root
$at      = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Tuesday, Wednesday, Thursday, Friday, Saturday -At 2:00am
$at.StartBoundary = '2026-11-24T07:00:00Z'
$settings = New-ScheduledTaskSettingsSet -WakeToRun -StartWhenAvailable `
             -DontStopIfGoingOnBatteries -AllowStartIfOnBatteries `
             -ExecutionTimeLimit (New-TimeSpan -Hours 21)
Register-ScheduledTask -TaskPath '\EquityBrief\' -TaskName 'EquityBrief backup' -Action $action -Trigger $at -Settings $settings
```

The days are the task's own, read in the machine's zone from the UTC boundary, which in New York falls on the same five days at 2 am in winter and 3 am in summer. `tools/backup --check` prints what it would run and runs nothing. Nothing is merged to main while it copies, since a merge applies migrations to the store it reads.

**A copy can be made by hand,** waiting for no labeller:

```
tools/backup
```

**To restore from a copy,** which is the operator's decision alone (see: The operator's store is never deleted, and every site that removes a file is stated where a check holds it), stop the read surface and make sure no night, drain or labeller is running, move the damaged store aside rather than deleting it, copy the copy the run page's line names into the data root as `equitybrief.db`, run `tools/migrate`, and start the read surface again. The run page's line names the newest copy that opened and read. No row holds an absolute path, so a copy works on either machine.

**A migration is applied by `tools/migrate` and never by an application start-up path.** A store that migrates itself when the app runs will migrate on a machine the operator did not intend, and a stage failing on a missing column is how that is discovered. After updating the checkout, run `tools/migrate` before starting the read surface or running a verb; the screens and the loop's verbs name a store behind the checkout rather than migrate it.

---

## What this system does not do

It does not trade, hold a position, or size one. It does not rank names against each other. It does not tell you a stock will go up. The list says a name is sitting at a price its own chart has made significant, and the levels and the plan are both arithmetic recomputed from that chart the same evening.
