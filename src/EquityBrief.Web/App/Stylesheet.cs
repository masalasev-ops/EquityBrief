namespace EquityBrief.Web.App;

// The one stylesheet, which the app's shell and the exported report both carry, so a
// report handed to someone reads as the page it came from.
// see: A single report is exported as one self-contained file in the page's design, opening light with a dark toggle and stamped with the price it was exported at
//
// Every colour is a token, and the comment at its head is the rule each token is held to.
// The marks draw with the tokens' names rather than with values, so both palettes restyle
// every picture without a mark knowing which one is showing.
// see: Green means support or a gain and red a stop or a loss, with orange for resistance
// see: Each setup family has a hue of its own drawn as a mark and a tint beside its word, the Fundamentals family's among them
// see: Not yet measured is drawn as a dashed outline, never as a pale value
public static class Stylesheet
{
    public const string Css = """
/* COLOUR RULES. Every token is one of these kinds; none of them carries a meaning not written here.
   --sup, --sup-fill, --sup-ink   The GREEN: a level BELOW the price, the part of a page that buys, and every figure
                 that rose. As text it is --sup-ink, at 4.5 to 1 or more on every ground.
   --res, --res-fill, --res-ink   The ORANGE: a level ABOVE the price and the part of a page that sells. As text it
                 is --res-ink.
   --up, --up-fill      A figure that ROSE, in the green, its sign always written beside it, on every page.
   --down, --down-fill  A figure that FELL and a stop, in the red, its sign or its word always written beside it.
   --warn, --warn-fill  The AMBER: caution, a pick's card's warning and waiting, the word always written beside it.
   --dash-ink    The stroke of a dashed outline, which always means not yet measured or not stored.
                 A neutral grey: it is never a fill, and it is never used without the dash.
   --accent      Neutral slate. The top rule of a section computed tonight, the computed badge, controls, and the
                 pill of a live rule, ink on solid slate.
   --research    Neutral plum-grey. The top rule and dateline of a section written by research or taken
                 from a filing, which may be weeks old.
   --s1 to --s4  Four steps of one neutral hue, for more or less.
   --stat, --stat-2, --stat-fill   Status: a night that finished or is running, and the Run page's pictures
                 of counts. Two steps of one blue. Never a level and never a pill.
   --wait, --wait-fill   Waiting: a night not run yet and a provisional rule's pill, in the amber.
   --fail, --fail-fill   The RED: a night that stopped, was left unfinished or never ran, a loss and a stop. The night's
                 state is always in words beside it. The pill of a report gone stale or a monthly run that stopped is
                 the accent's ink on solid red, its word inside it. The bar's light is this red while anything on the
                 Run page's list needs a look and --up while nothing does, its count or its words always beside it.
   --fam-<family>, --fam-<family>-tint   A setup family's own hue, drawn as a MARK alone, a card's or a tile's edge, a
                 tag's swatch or an account's line, at 3 to 1 or more on every ground and 15 or more in OKLab times a
                 hundred from the green, the orange, the red and each other; and its tint behind ink text on its tags,
                 tiles and card headers. Never the colour of text, and always beside the family's word.
   The rest are paper and ink: grounds, text, hairlines, shadow. */
:root{
 --page:#f1efe9; --surface:#fbfaf6; --plot:#f6f4ee; --ink:#1d1f22; --ink-2:#43464b; --soft:#5f6369; --hair:#dcd8ce; --hair-2:#c9c4b7;
 --accent:#4d5869; --accent-ink:#f7f6f2; --research:#6e5d72; --research-ink:#5a4a5e;
 --s1:#e4e1d9; --s2:#bab5a9; --s3:#7f7a6f; --s4:#2f2f2d;
 --sup:#2e7a53; --sup-fill:rgba(46,122,83,.12); --sup-ink:#1f5b3c;
 --res:#bd631d; --res-fill:rgba(189,99,29,.12); --res-ink:#8a4511;
 --up:#1f5b3c; --up-fill:rgba(46,122,83,.12); --down:#9e2f2a; --down-fill:rgba(178,58,52,.1); --warn:#6e5a00; --warn-fill:rgba(110,90,0,.12);
 --dash-ink:#6a6d71; --shadow:0 1px 2px rgba(40,34,20,.06),0 2px 8px rgba(40,34,20,.04);
 --stat:#2f6db0; --stat-2:#8db4de; --stat-fill:rgba(47,109,176,.12);
 --wait:#6e5a00; --wait-fill:rgba(110,90,0,.12); --fail:#b23a34; --fail-fill:rgba(178,58,52,.1);
 --fam-pullback:#084e6c; --fam-pullback-tint:rgba(8,78,108,.16); --fam-breakout:#70639e; --fam-breakout-tint:rgba(112,99,158,.16);
 --fam-drift:#663d05; --fam-drift-tint:rgba(102,61,5,.16); --fam-fundamentals:#274fe7; --fam-fundamentals-tint:rgba(39,79,231,.16);
 --fam-heavyweight:#851473; --fam-heavyweight-tint:rgba(133,20,115,.16); --fam-dip:#e000e8; --fam-dip-tint:rgba(224,0,232,.16);
 --fam-quality:#0c8ee8; --fam-quality-tint:rgba(12,142,232,.16); --fam-improving:#fc3484; --fam-improving-tint:rgba(252,52,132,.16);
 --serif:Charter,"Iowan Old Style",Georgia,"Times New Roman",serif;
 --sans:system-ui,-apple-system,"Segoe UI",Roboto,"Helvetica Neue",sans-serif;
 /* The column, at its widest: the widest picture a screen draws, with the card's side padding
    and the page's gutter around it. Wider than that and a line of prose runs past what an eye
    follows; narrower and the chart and the profile beside it are read through a scroll box. */
 --column:1680px; --gutter:20px;
 color-scheme:light;
}
@media (prefers-color-scheme: dark){ :root:not([data-theme='light']):not([data-eb-theme='light']){
 --page:#121416; --surface:#1a1d20; --plot:#16191b; --ink:#e8e5dd; --ink-2:#c3c0b8; --soft:#9ea3a9; --hair:#2d3237; --hair-2:#3d434a;
 --accent:#8c98aa; --accent-ink:#121416; --research:#a795ab; --research-ink:#c4b3c8;
 --s1:#262a2e; --s2:#4b5157; --s3:#868c92; --s4:#dcd8cf;
 --sup:#6fc08f; --sup-fill:rgba(111,192,143,.13); --sup-ink:#93d4ab;
 --res:#eba062; --res-fill:rgba(235,160,98,.13); --res-ink:#f2bb8c;
 --up:#93d4ab; --up-fill:rgba(111,192,143,.13); --down:#f49089; --down-fill:rgba(229,83,75,.14); --warn:#efe08a; --warn-fill:rgba(239,224,138,.13);
 --dash-ink:#a3a8ad; --shadow:0 1px 2px rgba(0,0,0,.35); color-scheme:dark;
 --stat:#6aa9e8; --stat-2:#3f7fc0; --stat-fill:rgba(106,169,232,.14);
 --wait:#efe08a; --wait-fill:rgba(239,224,138,.13); --fail:#e5534b; --fail-fill:rgba(229,83,75,.14);
 --fam-pullback:#4097bd; --fam-pullback-tint:rgba(64,151,189,.18); --fam-breakout:#9d58e9; --fam-breakout-tint:rgba(157,88,233,.18);
 --fam-drift:#90693e; --fam-drift-tint:rgba(144,105,62,.18); --fam-fundamentals:#8ec4fc; --fam-fundamentals-tint:rgba(142,196,252,.18);
 --fam-heavyweight:#f478dc; --fam-heavyweight-tint:rgba(244,120,220,.18); --fam-dip:#d8009c; --fam-dip-tint:rgba(216,0,156,.18);
 --fam-quality:#0058f8; --fam-quality-tint:rgba(0,88,248,.18); --fam-improving:#10fc78; --fam-improving-tint:rgba(16,252,120,.18);
}}
:root[data-theme='dark']:not([data-eb-theme='light']),:root[data-eb-theme='dark']{
 --page:#121416; --surface:#1a1d20; --plot:#16191b; --ink:#e8e5dd; --ink-2:#c3c0b8; --soft:#9ea3a9; --hair:#2d3237; --hair-2:#3d434a;
 --accent:#8c98aa; --accent-ink:#121416; --research:#a795ab; --research-ink:#c4b3c8;
 --s1:#262a2e; --s2:#4b5157; --s3:#868c92; --s4:#dcd8cf;
 --sup:#6fc08f; --sup-fill:rgba(111,192,143,.13); --sup-ink:#93d4ab;
 --res:#eba062; --res-fill:rgba(235,160,98,.13); --res-ink:#f2bb8c;
 --up:#93d4ab; --up-fill:rgba(111,192,143,.13); --down:#f49089; --down-fill:rgba(229,83,75,.14); --warn:#efe08a; --warn-fill:rgba(239,224,138,.13);
 --dash-ink:#a3a8ad; --shadow:0 1px 2px rgba(0,0,0,.35); color-scheme:dark;
 --stat:#6aa9e8; --stat-2:#3f7fc0; --stat-fill:rgba(106,169,232,.14);
 --wait:#efe08a; --wait-fill:rgba(239,224,138,.13); --fail:#e5534b; --fail-fill:rgba(229,83,75,.14);
 --fam-pullback:#4097bd; --fam-pullback-tint:rgba(64,151,189,.18); --fam-breakout:#9d58e9; --fam-breakout-tint:rgba(157,88,233,.18);
 --fam-drift:#90693e; --fam-drift-tint:rgba(144,105,62,.18); --fam-fundamentals:#8ec4fc; --fam-fundamentals-tint:rgba(142,196,252,.18);
 --fam-heavyweight:#f478dc; --fam-heavyweight-tint:rgba(244,120,220,.18); --fam-dip:#d8009c; --fam-dip-tint:rgba(216,0,156,.18);
 --fam-quality:#0058f8; --fam-quality-tint:rgba(0,88,248,.18); --fam-improving:#10fc78; --fam-improving-tint:rgba(16,252,120,.18);
}
/* The names the marks draw with, each the token of the same kind, so every mark follows the palette. */
:root{ --muted:var(--soft); --rule:var(--hair); --panel:var(--plot); --support:var(--sup); --resistance:var(--res); }
*{box-sizing:border-box}
html,body{margin:0}
/* The bar stays at the top of the window, so whatever a page opens at is brought in below it. */
html{scroll-padding-top:calc(68px + env(safe-area-inset-top,0px))}
body{background:var(--page);color:var(--ink);font:15px/1.6 var(--sans);-webkit-font-smoothing:antialiased;overflow-wrap:break-word}
a{color:var(--ink);text-decoration:underline;text-decoration-thickness:1px;text-underline-offset:3px}
a:hover{text-decoration-thickness:2px}
:focus-visible{outline:2px solid var(--accent);outline-offset:2px}
/* A select is as wide as its longest choice unless held to what holds it, and a rule's words run past a phone's screen. */
select{max-width:100%}
.num,td.num,.tnum{font-variant-numeric:tabular-nums}
h1,h2,h3{font-family:var(--serif);font-weight:600;text-wrap:balance;margin:0}
.wrap{width:100%;max-width:var(--column);margin:0 auto;padding-inline:var(--gutter)}
code{font-size:.92em}

/* masthead */
.mast{position:sticky;top:env(safe-area-inset-top,0px);z-index:20;background:var(--page);border-bottom:1px solid var(--hair)}
/* one bar at every width: the brand, the screens read most and the menus, the index menu, the search, the light standing
   for the machine's warnings and the palette's toggle, the screen drawn marked as a pill; on a narrower screen the links
   and the toggle drop into a panel beneath a Menu button while the index menu, the search and the light stay in the bar.
   The screen's title and date line stand beneath the bar. */
.mast .wrap{position:relative;display:flex;flex-wrap:wrap;align-items:center;gap:8px 12px;padding-block:8px}
.m-brand{order:0;flex:none}
.m-panel{display:contents}
.m-nav{order:1;display:flex;align-items:center;gap:2px}
.m-nav>a,.m-group-btn{display:inline-flex;align-items:center;min-height:34px;padding:0 9px;border:0;border-radius:8px;background:none;font:500 13.5px var(--sans);color:var(--ink-2);text-decoration:none;white-space:nowrap;cursor:pointer}
.m-nav>a:hover,.m-group-btn:hover{background:var(--hair);color:var(--ink)}
.m-nav>a[aria-current='page'],.m-group.current .m-group-btn{background:var(--hair);color:var(--ink);font-weight:600}
.m-group{position:relative}
.m-group-btn::after{content:"";width:6px;height:6px;margin:-3px 0 0 8px;border-right:1.5px solid currentColor;border-bottom:1.5px solid currentColor;transform:rotate(45deg)}
.m-drop{display:none;position:absolute;top:calc(100% + 6px);left:0;z-index:30;min-width:210px;flex-direction:column;padding:6px;background:var(--surface);border:1px solid var(--hair-2);border-radius:8px;box-shadow:var(--shadow)}
.m-group.open .m-drop{display:flex}
.m-drop a{padding:8px 10px;border-radius:6px;font:500 13.5px var(--sans);color:var(--ink-2);text-decoration:none;white-space:nowrap}
.m-drop a:hover{background:var(--hair);color:var(--ink)}
.m-drop a[aria-current='page']{color:var(--ink);font-weight:600}
.m-drop .lane{flex-wrap:wrap;margin-top:6px;padding:10px 6px 4px;border-top:1px solid var(--hair)}
/* closed the index menu names the index alone, its words drawn beneath the select that opens on each choice in full */
.m-index{order:2;position:relative;flex:none;margin-left:auto}
.m-index-now{display:inline-flex;align-items:center;min-height:36px;padding:0 10px;border:1px solid var(--hair-2);border-radius:6px;background:var(--surface);color:var(--ink);font:500 13px var(--sans);white-space:nowrap}
.m-index-now::after{content:"";width:6px;height:6px;margin:-3px 2px 0 9px;border-right:1.5px solid currentColor;border-bottom:1.5px solid currentColor;transform:rotate(45deg)}
.m-index select{position:absolute;inset:0;width:100%;height:100%;margin:0;opacity:0;font:14px var(--sans);cursor:pointer}
.m-index:hover .m-index-now{border-color:var(--ink-2)}
.m-index:focus-within .m-index-now{outline:2px solid var(--accent);outline-offset:2px}
/* where the bar is too full the search gives way down to what its words need, and past that the palette's toggle drops to a row
   beneath, so a machine drawing a wider font keeps every part whole and inside the window */
.m-search{order:3;position:relative;min-width:100px;max-width:220px;flex:1 1 100px;margin:0}
.m-found{position:absolute;top:calc(100% + 6px);right:0;z-index:30;width:min(420px,calc(100vw - 2*var(--gutter)));box-sizing:border-box;padding:6px;background:var(--surface);border:1px solid var(--hair-2);border-radius:8px;box-shadow:var(--shadow)}
.m-found[hidden]{display:none}
.m-found a{display:grid;grid-template-columns:62px minmax(0,1fr) auto;gap:0 10px;align-items:baseline;padding:8px 10px;border-radius:6px;font:14px/1.4 var(--sans);color:var(--ink);text-decoration:none}
.m-found a[aria-selected='true']{background:var(--hair)}
.m-found .f-tk{grid-column:1;font-weight:700}
.m-found .f-nm{grid-column:2;overflow-wrap:anywhere}
.m-found .f-ix{grid-column:3;font-size:12.5px;color:var(--ink-2);white-space:nowrap}
.m-found .f-rp{grid-column:2 / -1;font-size:12.5px;color:var(--ink-2)}
.m-found p{margin:0;padding:8px 10px;font:14px/1.4 var(--sans);color:var(--ink-2)}
/* the light: green where nothing needs a look, red where something does and grey until the surface has said, its words
   always beside it */
.m-light{order:4;flex:none;display:inline-flex;align-items:center;gap:7px;min-height:34px;padding:0 11px;border:1px solid var(--hair-2);border-radius:999px;background:var(--surface);font:600 12.5px var(--sans);color:var(--ink);text-decoration:none;white-space:nowrap}
.m-light:hover{border-color:var(--ink-2)}
.m-light .m-dot{flex:none;width:9px;height:9px;border-radius:50%;background:var(--soft)}
.m-light[data-needs='0'] .m-dot{background:var(--up)}
.m-light:not([data-needs='0'],[data-needs='']) .m-dot{background:var(--fail)}
/* the one line saying the surface runs a newer build than the tab was drawn from, across the bar's whole width beneath it */
.m-newer{padding:6px var(--gutter);border-top:1px solid var(--hair);background:var(--surface);font:500 13px var(--sans);color:var(--ink);text-align:center}
.m-newer button{font:600 13px var(--sans);color:var(--ink);background:none;border:0;padding:0;text-decoration:underline;cursor:pointer}
.mast .theme{order:5;flex:none;margin-left:auto}
.m-menu{order:6;display:none;flex:none;align-items:center;font:600 12.5px var(--sans);color:var(--ink);background:var(--surface);border:1px solid var(--hair-2);border-radius:6px;padding:0 12px;min-height:36px;cursor:pointer}
.m-badge{display:inline-block;margin-left:4px;min-width:16px;padding:0 5px;border-radius:999px;background:var(--accent);color:var(--accent-ink);font:600 10.5px/16px var(--sans);text-align:center}
.m-badge[hidden]{display:none}
.page-head{display:flex;align-items:baseline;gap:6px 12px;flex-wrap:wrap;padding-top:14px}
/* on a phone the title is drawn whole, a long one over two lines, and the date line is the night's date between its
   arrows; a date line drawing no arrows, a screen's sentence ending on its date and a stock's masthead line with its
   quote and its links among them, wraps whole */
@media (max-width:560px){
 .page-head .m-screen{max-width:100%;line-height:1.25}
 .page-head .asof-words{display:none}
 .page-head .night-picker{margin-left:0}
}
@media (max-width:1399px){
 .m-menu{display:inline-flex}
 .m-panel{display:none;position:absolute;top:100%;right:var(--gutter);z-index:30;flex-direction:column;align-items:stretch;gap:12px;padding:14px;background:var(--surface);border:1px solid var(--hair-2);border-radius:8px;box-shadow:var(--shadow);width:min(340px,calc(100vw - 2*var(--gutter)))}
 .m-panel.open{display:flex}
 .m-panel .m-nav{flex-direction:column;align-items:stretch;gap:0}
 .m-panel .m-group-btn{min-height:0;padding:12px 9px 4px;font:600 11.5px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--soft);background:none;cursor:default}
 .m-panel .m-group-btn::after{display:none}
 .m-panel .m-drop{display:flex;position:static;min-width:0;padding:0 0 0 8px;border:0;box-shadow:none;background:none}
}
/* on a phone the bar holds two rows, the brand with the light and the Menu button, then the index menu and the search, whose
   results stand across the whole width */
@media (max-width:560px){
 html{scroll-padding-top:calc(112px + env(safe-area-inset-top,0px))}
 .mast .wrap{display:grid;grid-template-columns:auto minmax(0,1fr) auto}
 .m-brand{grid-area:1 / 1}
 .m-light{grid-area:1 / 2;justify-self:end}
 .m-menu{grid-area:1 / 3}
 .m-index{grid-area:2 / 1;margin-left:0}
 .m-search{grid-area:2 / 2 / auto / span 2;position:static;max-width:none}
 .m-found{left:var(--gutter);right:var(--gutter);top:100%;width:auto}
}
.m-brand{font:600 12px var(--sans);letter-spacing:.14em;text-transform:uppercase;text-decoration:none;color:var(--soft)}
.m-tk{font:700 20px var(--sans);letter-spacing:.02em}
.m-co{font:600 18px var(--serif)}
.m-screen{font:600 18px var(--serif)}
.m-px{font:600 17px var(--sans);font-variant-numeric:tabular-nums}
.m-chg{font:500 14px var(--sans);font-variant-numeric:tabular-nums;color:var(--ink-2)}
.m-asof{font-size:12.5px;color:var(--soft);flex-basis:100%;margin-top:-4px}
.m-asof a{color:var(--soft)}
.m-links{display:flex;flex-wrap:wrap;align-items:baseline;gap:2px 16px;font-size:13px;color:var(--soft)} .m-links a{color:var(--ink)}
.m-links .page-earlier{margin:0;padding:0;border:0;background:none;font-size:13px;color:inherit}
.page-head:has(.m-links) .m-screen{flex-basis:100%} .page-head:has(.m-links) .m-asof{flex:1 1 auto}
.night-picker{display:inline-flex;align-items:center;gap:4px;margin-left:10px;vertical-align:middle}
.night-picker .np-move{display:inline-block;min-width:22px;text-align:center;line-height:20px;border:1px solid var(--hair);border-radius:4px;color:var(--ink);text-decoration:none}
.night-picker a.np-move:hover{border-color:var(--ink)}
.night-picker span.np-move{opacity:.35}
.night-picker .np-cal{position:relative;display:inline-block}
.night-picker .np-date{list-style:none;cursor:pointer;font-size:12.5px;line-height:18px;padding:0 6px;border:1px solid var(--hair);border-radius:4px;background:var(--surface);color:var(--ink);font-variant-numeric:tabular-nums}
.night-picker .np-date::-webkit-details-marker{display:none}
.night-picker .np-months{position:absolute;z-index:30;top:24px;left:0;display:flex;gap:14px;padding:10px;background:var(--surface);border:1px solid var(--hair);border-radius:6px;box-shadow:var(--shadow);max-width:80vw;overflow-x:auto}
@media (max-width:560px){.night-picker .np-cal{position:static}.night-picker .np-months{top:auto;left:0;right:0;max-width:none}}
.np-month{font-size:12px;font-variant-numeric:tabular-nums}
.np-caption{font-weight:600;padding:0 0 4px;color:var(--ink);white-space:nowrap}
.np-grid{display:grid;grid-template-columns:repeat(7,24px);gap:3px 2px;text-align:center;line-height:18px}
.np-wd{font-weight:500;color:var(--soft)}
.np-grid .np-day{color:var(--ink);font-weight:600;text-decoration:underline;text-underline-offset:3px}
.np-grid .np-day[aria-current]{background:var(--ink);color:var(--surface);border-radius:3px;text-decoration:none}
.np-grid .np-off{color:var(--soft);opacity:.45}
/* The name page's watch press outranks the rules every posted form and its button take, and states every property they state, so it sits on the masthead's line at the small controls' size. */
form.name-watch[method='post']{display:inline-flex;align-items:center;gap:8px;margin:0;align-self:center}
form.name-watch[method='post'] button{font:600 12px var(--sans);color:var(--ink-2);background:transparent;border:1px solid var(--hair-2);border-radius:999px;padding:2px 10px;min-height:0;cursor:pointer}
form.name-watch[method='post'] button:hover{color:var(--ink);border-color:var(--ink)}
.name-watch .watching{font:600 12.5px var(--sans);color:var(--ink)}
.watch-add{display:flex;gap:8px;align-items:center;margin:0 0 14px}
.watch-add input{font:inherit;font-size:14px;padding:6px 10px;min-width:240px;border:1px solid var(--hair);border-radius:6px;background:var(--surface);color:var(--ink)}
.watch-said:empty{display:none}
.watch-said{margin:0 0 10px}
.watch-table .co{display:block;color:var(--soft);font-size:12px}
.watch-table td.listed{color:var(--ink);font-weight:700}
.watch-table td.stopped{color:var(--soft)}
.watch-table .btn-2{padding:0 8px;line-height:20px}
/* a date in these tables' cells is never broken at its hyphens, and on a phone the two tables scroll sideways in their
   box rather than squeeze their words into columns a few letters wide */
.picks-table td.num:first-child,.watch-table td.num,.researched-table td.num{white-space:nowrap}
.watch-table{min-width:1240px}
.watch-table td{vertical-align:top;height:auto;padding-top:10px;padding-bottom:10px}
/* the cells that hold sentences keep a line's length, and each missed check stands on a line of its own beneath its strategy */
.watch-table .w-says{min-width:190px;line-height:1.45} .watch-table .w-reward{min-width:110px;line-height:1.45}
.watch-table .w-says p{margin:0} .watch-table .w-says svg+p{margin-top:4px}
.watch-table .w-misses{margin:4px 0 0;padding-left:16px} .watch-table .w-misses li{margin:2px 0}
@media (max-width:640px){.watch-table.stack tbody tr td.w-says,.watch-table.stack tbody tr td.w-named{display:block;text-align:left;min-width:0} .watch-table.stack td.w-says::before{display:block}
 .watch-table.stack tbody tr td.w-at{display:none}}
.researched-table{min-width:900px}
.level-summary td.strength{white-space:nowrap}
.level-summary .str-bar{display:inline-block;height:8px;margin-right:6px;vertical-align:middle;border-radius:2px;background:var(--ink-2);opacity:.45}
.level-summary tr.close-row td{border-top:2px solid var(--ink);border-bottom:2px solid var(--ink);font-weight:600;color:var(--ink)}
.level-key{font-size:12.5px;color:var(--soft);margin:6px 0 0;max-width:72ch}
.night-picker .np-newest{margin-left:4px;color:var(--ink)}
.lane{display:flex;align-items:center;gap:8px;font:600 12px var(--sans);color:var(--soft)}
.lane-opts{display:inline-flex;border:1px solid var(--hair-2);border-radius:6px;overflow:hidden}
.lane-opt{padding:0 10px;min-height:36px;display:inline-flex;align-items:center;color:var(--soft);background:var(--surface)}
.lane-opt[data-offered='false']{opacity:.5;cursor:not-allowed;text-decoration:line-through}
.lane-opt.on{color:var(--ink);background:var(--hair);font-weight:700}
.lane-waits{font:12.5px var(--sans);color:var(--soft);margin:0 0 14px}
.queue-part{margin-block:22px}
.queue-table td,.queue-table th{padding:6px 10px;text-align:left;white-space:nowrap}
.queue-table th.num,.queue-table td.num{text-align:right}
/* The off-peak run on the queue page: its step marked, and its log's lines wrapped beside their times. */
.op-now{margin:0;font-size:15px}
.op-now .status-pill{margin-right:6px}
.op-now .status-pill.idle{border-color:var(--hair-2);color:var(--soft)}
.op-wait,.op-count{margin:8px 0 0;font:13px var(--sans);color:var(--soft)}
.off-peak h3{margin-top:18px}
.off-peak details{margin-top:12px}
.off-peak summary{font:600 13px var(--sans);cursor:pointer}
.op-steps{margin:14px 0 0;padding:0;list-style:none;counter-reset:op}
.op-steps li{counter-increment:op;display:grid;grid-template-columns:18px minmax(0,1fr) auto;gap:0 10px;padding:6px 0;border-top:1px solid var(--hair);font-size:14px}
.op-steps li::before{content:counter(op) '.';color:var(--soft)}
.op-steps .op-says{color:var(--soft);font-size:13px}
@media (max-width:600px){
 .op-steps li{grid-template-columns:18px minmax(0,1fr)}
 .op-steps .op-says{grid-column:2}
}
.op-steps li[data-state='now'] .op-words{font-weight:700;color:var(--ink)}
.op-steps li[data-state='now'] .op-says{color:var(--ink);font-weight:600}
.op-steps li[data-state='failed'] .op-says{color:var(--fail)}
.op-steps li[data-state='waiting'] .op-words{color:var(--soft)}
.op-log{margin:8px 0 0;padding:0;list-style:none;font:12.5px/1.5 var(--sans)}
.op-log li{display:grid;grid-template-columns:68px minmax(0,1fr);gap:8px;padding:4px 0;border-top:1px solid var(--hair);overflow-wrap:anywhere}
.op-log .op-at{color:var(--soft);font-variant-numeric:tabular-nums}
.queue-older{font:13px var(--sans);margin:-8px 0 22px}
form.ask[method='post']{display:inline-block;margin:0 0 0 8px}
/* The two small controls outrank the rule every posted form's button takes, and state every property that rule states, so neither is drawn at that button's size. */
form.ask[method='post'] button,form.withdraw-control[method='post'] button{font:600 11.5px var(--sans);color:var(--soft);background:var(--surface);border:1px solid var(--hair-2);border-radius:5px;padding:2px 8px;min-height:0;cursor:pointer}
.theme{font:600 12.5px var(--sans);color:var(--ink);background:var(--surface);border:1px solid var(--hair-2);border-radius:6px;padding:0 12px;min-height:36px;cursor:pointer}
.m-search input{font:14px var(--sans);color:var(--ink);background:var(--surface);border:1px solid var(--hair-2);border-radius:6px;padding:0 10px;min-height:36px;width:100%;box-sizing:border-box}
.m-search input::placeholder{color:var(--soft)}
.c-nm .researched-on{display:block;font-size:12px;color:var(--soft)}
.notice{margin:18px 0 0;padding:12px 14px;border:1px solid var(--hair-2);border-top:3px solid var(--accent);border-radius:8px;background:var(--surface);font-size:14px}
main .screen-mast{display:none}
.exported .screen-mast{display:flex;align-items:baseline;gap:12px;flex-wrap:wrap;padding:14px 0 10px;border-bottom:1px solid var(--hair)}

/* cards */
main{padding-block:8px 64px}
/* every top-level box one style, the five tiles' 14 px inset and 3 px top line, on the operator's order of 2026-11-28 */
.card{background:var(--surface);border:1px solid var(--hair);border-top:3px solid var(--accent);border-radius:8px;box-shadow:var(--shadow);padding:12px 14px;margin-top:20px}
.card.spined{display:grid;grid-template-columns:132px minmax(0,1fr);gap:0 24px;border-top-color:var(--research)}
.card.spined.fund{border-top-color:var(--s3)}
.spine{border-right:1px solid var(--hair);padding-right:16px}
.spine .lbl{color:var(--research-ink)}
.card.spined.fund .spine .lbl{color:var(--soft)}
.dl{display:flex;flex-direction:column;gap:1px;margin-top:10px;font:italic 13px/1.45 var(--serif);color:var(--soft)}
.dl-k{font:600 10px var(--sans);font-style:normal;letter-spacing:.12em;text-transform:uppercase;color:var(--soft)}
.dl b{font:600 15px var(--sans);font-style:normal;font-variant-numeric:tabular-nums;color:var(--ink)}
.main{min-width:0}
.main .card-b{margin-top:12px}
.main>h2{margin-top:0}
.card-h{display:flex;justify-content:space-between;align-items:flex-start;gap:16px;flex-wrap:wrap}
.lbl{font:600 11px var(--sans);letter-spacing:.14em;text-transform:uppercase;color:var(--soft)}
.card h2{font-size:23px;line-height:1.25;margin-top:3px}
.lede{color:var(--soft);margin:4px 0 0;max-width:62ch;font-size:14.5px}
/* what a heading goes on to say, on the line beneath it */
.head-more{display:block;color:var(--ink-2);margin:4px 0 8px;max-width:72ch;font:400 14.5px/1.5 var(--sans)}
.stamp{display:inline-flex;align-items:center;gap:6px;font:600 11.5px var(--sans);border-radius:999px;padding:3px 10px;white-space:nowrap;font-variant-numeric:tabular-nums}
.stamp.computed{background:var(--accent);color:var(--accent-ink)}
.stamp.fund{border:1px solid var(--s3);color:var(--ink-2)}
.stamp.research{border:3px double var(--accent);color:var(--ink);padding:2px 10px}
.stamp .age{font-weight:400;color:var(--soft)}
.card-b{margin-top:16px}
.card-b>:first-child{margin-top:0}
.pill{display:inline-block;font:600 11.5px var(--sans);border:1px solid var(--hair-2);border-radius:999px;padding:1px 9px;color:var(--ink-2);white-space:nowrap}
/* a rule's state: a live rule ink on solid slate, a provisional one in the amber with its word, and a variant a dashed slate outline */
.status-pill{display:inline-block;font:600 11px var(--sans);letter-spacing:.04em;border:1px solid transparent;border-radius:999px;padding:1px 9px;white-space:nowrap}
.status-pill.live{background:var(--accent);color:var(--accent-ink)}
.status-pill.provisional{background:var(--wait-fill);border-color:var(--wait);color:var(--wait)}
.status-pill.variant{border:1.3px dashed var(--accent);color:var(--ink-2)}
.status-pill.failed{background:var(--fail);color:var(--accent-ink)}
/* a setup family: its word in ink on its tint, beside a swatch of its hue; and its hue as the edge of its tile or card */
.fam-tag{display:inline-flex;align-items:center;gap:6px;font:600 12px var(--sans);color:var(--ink);border-radius:5px;padding:1px 8px 1px 6px;white-space:nowrap}
.fam-swatch{display:inline-block;width:10px;height:10px;border-radius:2px;flex:none}
.fam-tag[data-family='pullback']{background:var(--fam-pullback-tint)} .fam-swatch[data-family='pullback']{background:var(--fam-pullback)} .fam-edge[data-family='pullback']{border-left-color:var(--fam-pullback)}
.fam-tag[data-family='breakout']{background:var(--fam-breakout-tint)} .fam-swatch[data-family='breakout']{background:var(--fam-breakout)} .fam-edge[data-family='breakout']{border-left-color:var(--fam-breakout)}
.fam-tag[data-family='drift']{background:var(--fam-drift-tint)} .fam-swatch[data-family='drift']{background:var(--fam-drift)} .fam-edge[data-family='drift']{border-left-color:var(--fam-drift)}
.fam-tag[data-family='fundamentals']{background:var(--fam-fundamentals-tint)} .fam-swatch[data-family='fundamentals']{background:var(--fam-fundamentals)} .fam-edge[data-family='fundamentals']{border-left-color:var(--fam-fundamentals)}
.fam-tag[data-family='heavyweight']{background:var(--fam-heavyweight-tint)} .fam-swatch[data-family='heavyweight']{background:var(--fam-heavyweight)} .fam-edge[data-family='heavyweight']{border-left-color:var(--fam-heavyweight)}
.fam-tag[data-family='dip']{background:var(--fam-dip-tint)} .fam-swatch[data-family='dip']{background:var(--fam-dip)} .fam-edge[data-family='dip']{border-left-color:var(--fam-dip)}
.fam-tag[data-family='quality']{background:var(--fam-quality-tint)} .fam-swatch[data-family='quality']{background:var(--fam-quality)} .fam-edge[data-family='quality']{border-left-color:var(--fam-quality)}
.fam-tag[data-family='improving']{background:var(--fam-improving-tint)} .fam-swatch[data-family='improving']{background:var(--fam-improving)} .fam-edge[data-family='improving']{border-left-color:var(--fam-improving)}
/* The Fundamentals card, as the operator's mockup draws it: its sentence set large, the bought count and word in the
   buying green and the flagged in the caution amber, the word always beside each, two radio inputs choosing which of its two lists shows with their labels drawn as a
   tab bar, the chosen tab on the family's tint with its hue for an edge, and each list a table, stacked a row at a time on
   a phone. */
.improving-card>.card-summary{font-size:18px;font-weight:600;line-height:1.4;color:var(--ink)}
.improving-tiles b[data-state=bought]{color:var(--sup-ink)} .improving-tiles b[data-state=flagged]{color:var(--warn)}
.improving-card>.improving-tab{position:absolute;opacity:0;width:0;height:0;pointer-events:none}
.improving-tabs{display:flex;flex-wrap:wrap;gap:4px;margin:18px 0 0;border-bottom:1px solid var(--hair)}
.improving-tabname{cursor:pointer;padding:9px 16px;margin-bottom:-1px;border:1px solid transparent;border-bottom:0;border-radius:8px 8px 0 0;font:600 15px var(--sans);color:var(--ink-2)}
.improving-tab[value="fastest"]:checked~.improving-tabs .improving-tabname[for="improving-tab-fastest"],.improving-tab[value="strongest"]:checked~.improving-tabs .improving-tabname[for="improving-tab-strongest"]{background:var(--fam-improving-tint);border-color:var(--fam-improving);color:var(--ink);font-weight:700}
.improving-tab[value="fastest"]:checked~.improving-panel[data-tab=strongest],.improving-tab[value="strongest"]:checked~.improving-panel[data-tab=fastest]{display:none}
.improving-lead{color:var(--ink-2);margin:12px 0}
.list-table.improving-table{min-width:0}
.improving-table td{vertical-align:top;padding-top:10px;padding-bottom:10px;white-space:normal}
.improving-table td.c-nm{width:14%} .improving-table td.improving-score{width:14%;font-variant-numeric:tabular-nums} .improving-table td.improving-status{width:30%}
.improving-table td.improving-score b,.improving-table td.improving-status b{display:block;font-weight:600;color:var(--ink)}
.improving-from{display:block;font-size:12.5px;color:var(--up)}
.improving-status span,.improving-quality{display:block;font-size:12.5px;color:var(--ink-2)}
/* a book's stop and take-profit cell: each price on a line of its own with its note beneath it, on every book's card */
.book-exit .exit-line{display:block} .book-exit .exit-note{display:block;font-size:12.5px;color:var(--ink-2)}
.improving-table td.improving-status[data-state=bought] b{color:var(--sup-ink)} .improving-table td.improving-status[data-state=flagged] b{color:var(--warn)}
/* a Fundamentals buy marked on its row and named in the list its card opens with; a buy no plan sells, in tomorrow's buys,
   saying how it sells across the stop's and the target's columns */
.improving-table tr.improving-buy{background:var(--fam-improving-tint)}
.buy-mark{display:inline-block;margin-left:6px;font:700 11px var(--sans);color:var(--sup-ink);border:1px solid var(--sup-ink);border-radius:999px;padding:0 7px;white-space:nowrap}
.improving-bought{margin:12px 0 0} .improving-bought-h{margin:0 0 4px} .improving-bought-list{margin:0;padding-left:22px}
.list-table td.c-nm a.open{display:inline-block;margin-left:8px;font:600 11.5px var(--sans);color:var(--ink-2);border:1px solid var(--hair-2);border-radius:5px;padding:1px 8px;white-space:nowrap}
.list-table a.how-sells{display:inline-block;margin-left:6px;font:600 11.5px var(--sans);color:var(--ink-2);border:1px solid var(--hair-2);border-radius:5px;padding:1px 8px;white-space:nowrap}
.buy-points td.plan-sells{color:var(--ink-2);white-space:normal}
@media (max-width:560px){
 .improving-tabname{padding:8px 10px;font-size:14px}
 .list-table.improving-table{display:block} .list-table.improving-table thead{display:none} .list-table.improving-table tbody{display:block}
 .list-table.improving-table tr{display:grid;grid-template-areas:'nm score' 'changed changed' 'tonight tonight';grid-template-columns:minmax(0,1fr) auto;column-gap:12px;padding:8px 0;border-bottom:1px solid var(--hair)}
 .list-table.improving-table td{display:block;width:auto;height:auto;border:0;padding:2px 0;white-space:normal}
 .list-table.improving-table td.c-nm{grid-area:nm} .list-table.improving-table td.improving-score{grid-area:score;text-align:right}
 .list-table.improving-table td.improving-changed{grid-area:changed;color:var(--ink-2)} .list-table.improving-table td.improving-status{grid-area:tonight}
}
@media (max-width:560px){
 .list-table.quality-table{min-width:0;display:block} .list-table.quality-table thead{display:none} .list-table.quality-table tbody{display:block}
 .list-table.quality-table tr{display:grid;grid-template-areas:'nm score since' 'place place place' 'tonight tonight tonight';grid-template-columns:minmax(0,1fr) auto auto;column-gap:12px;padding:8px 0;border-bottom:1px solid var(--hair)}
 .list-table.quality-table td{display:block;height:auto;border:0;padding:1px 0;white-space:normal}
 .list-table.quality-table td.c-nm{grid-area:nm} .list-table.quality-table td.quality-score{grid-area:score} .list-table.quality-table td.quality-since{grid-area:since}
 .list-table.quality-table td.quality-place{grid-area:place;color:var(--ink-2)} .list-table.quality-table td.quality-tonight{grid-area:tonight}
 .list-table.quality-table td.quality-score::before{content:'score ';color:var(--soft);font-size:12px}
 .list-table.quality-table td.quality-since::before{content:'since bought ';color:var(--soft);font-size:12px}
}
.fam-edge{border-left:4px solid var(--s3)}
/* a signed figure: a rise in the green and a fall in the red, on every page, its sign always written beside it */
.gain{color:var(--up)} .loss{color:var(--down)}
svg .gain{fill:var(--up)} svg .loss{fill:var(--down)}
.key{margin-top:12px;background:var(--page);border:1px solid var(--hair);border-radius:6px;padding:10px 14px;font-size:13px;line-height:1.55;color:var(--soft)}
.key b{color:var(--ink);font-weight:600}
.key p{margin:0}
.key .take{margin-top:6px;padding-top:6px;border-top:1px solid var(--hair)}
.key .k2{margin-top:4px}
.dg{display:grid;grid-template-columns:max-content 1fr;gap:4px 16px;margin:8px 0 0}
.dg dt{font-weight:600;color:var(--ink)} .dg dd{margin:0}
.fig{overflow-x:auto}
/* A picture keeps its own ratio as the column narrows, and the row anchors its pictures at the
   top, which is what keeps a price at one height in the chart and in the profile beside it. */
.fig svg{display:block;max-width:100%;height:auto}
.row-fig{display:flex;align-items:flex-start;gap:0}
.sub{font:600 11px var(--sans);letter-spacing:.12em;text-transform:uppercase;color:var(--ink);margin:22px 0 8px}
.soft{color:var(--soft)}
.nw{white-space:nowrap}
.dash{display:inline-block;border:1.3px dashed var(--dash-ink);border-radius:4px;padding:1px 8px;font-size:12.5px;color:var(--ink-2)}
.btn,form[method='post'] button{font:600 14px var(--sans);color:var(--accent-ink);background:var(--accent);border:0;border-radius:6px;padding:0 16px;min-height:44px;cursor:pointer}
.btn-2,.export-report{font:600 13px var(--sans);color:var(--ink);background:transparent;border:1px solid var(--hair-2);border-radius:6px;padding:0 12px;min-height:36px;cursor:pointer;text-decoration:none;display:inline-flex;align-items:center}
form[method='post']{display:inline-block;margin:8px 10px 0 0}
form[method='post'] button:disabled{opacity:.6;cursor:progress}
form.marking-press{display:block;margin:8px 0 0}
.export{margin:18px 0 0;display:flex;justify-content:flex-end}

/* tables: every table a region draws reads the same way */
.tbl-wrap{overflow-x:auto}
main table,.exported table{border-collapse:collapse;width:100%;font-size:13.5px}
main th,.exported th{font:600 10.5px/1.3 var(--sans);letter-spacing:.07em;text-transform:uppercase;color:var(--soft);text-align:left;padding:0 10px 7px 0;border-bottom:1px solid var(--ink);vertical-align:bottom}
main td,.exported td{padding:7px 10px 7px 0;border-bottom:1px solid var(--hair);vertical-align:middle;font-variant-numeric:tabular-nums}
main tbody tr:nth-child(5n) td{border-bottom-color:var(--hair-2)}
main caption{caption-side:top;text-align:left;font:600 11px var(--sans);letter-spacing:.12em;text-transform:uppercase;color:var(--ink);padding:0 0 8px}
td ul{margin:0;padding-left:16px}
.tk{font:700 13px var(--sans);letter-spacing:.03em}
.co{color:var(--ink-2);font-size:13px}

/* the words a region states in place of a figure it does not have */
.degraded{color:var(--soft);font-style:italic}
p.banner{margin:20px 0 0;border:1.5px solid var(--accent);border-radius:8px;background:var(--surface);padding:14px 18px;font-size:15px;color:var(--ink)}
/* the one line of a page whose own figures may be wrong, which leads to its row of the Run page's list */
.own-figures{margin:14px 0 0;padding:12px 14px;border:1px solid var(--warn);border-top-width:3px;border-radius:8px;background:var(--warn-fill);font-size:13.5px;line-height:1.45;color:var(--ink)}
.own-figures a{font-weight:600}
.proof-card .proof-list{margin:10px 0 0;padding-left:22px;font-size:14px}
.proof-card .proof-list li{margin:3px 0;overflow-wrap:anywhere}
.proof-card .proof-list-h{margin:16px 0 0;font-size:14px}
.proof-card .sweep-since{margin:6px 0 0;font-size:13.5px;color:var(--ink-2)}
.proof-card .sweep-group{border-top:1px solid var(--hair);padding:6px 0}
.proof-card .sweep-group>summary{cursor:pointer;font-size:14px;line-height:1.45}
.proof-card .sweep-group>p{margin:6px 0 0;font-size:13.5px;color:var(--ink-2)}
.status-board .sb-table{font-size:14px;border-top:1px solid var(--hair)}
.status-board .sb-head,.status-board .sb-row>summary{display:grid;grid-template-columns:minmax(0,1.6fr) minmax(0,.9fr) minmax(0,1.6fr) minmax(0,1fr)}
.status-board .sb-head span{padding:8px 10px;font-size:12px;font-weight:600;color:var(--soft);text-transform:uppercase;letter-spacing:.04em;border-bottom:1px solid var(--hair)}
.status-board .sb-row>summary{cursor:pointer;list-style:none}
.status-board .sb-row>summary::-webkit-details-marker{display:none}
.status-board .sb-row>summary>span{padding:9px 10px;border-bottom:1px solid var(--hair);line-height:1.4;overflow-wrap:anywhere}
.status-board .sb-row.sb-warns>summary>span{background:var(--warn-fill)}
.status-board .sb-row>summary:hover>span{background:var(--plot)}
.status-board .sb-row>summary:focus-visible>span{outline:2px solid var(--ink-2);outline-offset:-2px}
.status-board .sb-detail{padding:4px 10px 14px;border-bottom:1px solid var(--hair)}
.status-board .sb-detail>.card{margin:6px 0 0;box-shadow:none}
.status-board .sb-dot{display:inline-block;width:9px;height:9px;border-radius:50%;margin-right:8px;vertical-align:1px;background:var(--up)}
.status-board .sb-dot.warn{background:var(--warn)}
.status-board .sb-dot.paused{background:none;box-shadow:inset 0 0 0 1.5px var(--soft)}
/* the press saying the operator paused a task outranks the rule every posted form's button takes */
.pause-press{display:flex;flex-wrap:wrap;align-items:center;gap:8px 12px;margin:12px 0 0;font-size:13.5px}
form.pause-press[method='post'] button{font:600 13px var(--sans);color:var(--ink);background:transparent;border:1px solid var(--hair-2);border-radius:6px;padding:0 12px;min-height:36px;cursor:pointer}
.pause-press .muted{flex:1 1 320px;max-width:78ch}
.pause-said:empty{display:none}
.pause-said{flex-basis:100%;font-size:13.5px}
.pause-marked{margin:12px 0 0;font-size:13.5px;color:var(--ink-2)}
/* on a phone a row reads what it is, what it found, then when it last ran beside when it runs next, shaded whole */
@media (max-width:640px){.status-board .sb-head{display:none}.status-board .sb-row>summary{grid-template-columns:1fr 1fr;border-bottom:1px solid var(--hair);padding:7px 0}.status-board .sb-row>summary>span{border-bottom:0;padding:3px 10px}.status-board .sb-row.sb-warns>summary{background:var(--warn-fill)}.status-board .sb-row.sb-warns>summary>span,.status-board .sb-row>summary:hover>span{background:none}.status-board .sb-row>summary:hover{background:var(--plot)}.status-board .sb-row>summary>span:nth-child(1){order:1;grid-column:1/-1}.status-board .sb-row>summary>span:nth-child(3){order:2;grid-column:1/-1}.status-board .sb-row>summary>span:nth-child(2){order:3}.status-board .sb-row>summary>span:nth-child(4){order:4}.status-board .sb-row>summary>span[data-cell]::before{content:attr(data-cell);display:block;font-size:12px;color:var(--soft)}}
.schedule-tasks .schedule-warns{color:var(--warn)}
.schedule-tasks td{vertical-align:top}
p.degraded,nav.walk .degraded{font-size:14px}
p.degraded[data-sessions],p.degraded[data-bands='0'],p.degraded[data-readings='0'],p.degraded[data-rows='0'],p.degraded[data-moves='none']{border:1.3px dashed var(--dash-ink);border-radius:8px;padding:18px 20px;font-style:normal;color:var(--ink-2);background:var(--surface)}
p[data-last-asked-at],.no-year,p[data-sessions]:not(.degraded){margin:20px 0 0;border:1px solid var(--hair-2);border-top:3px solid var(--accent);border-radius:8px;background:var(--surface);padding:12px 14px;font-size:14px}
p[data-last-asked-at]::before{content:"Prices may be out of date. ";font-weight:700}
span[data-last-asked-at]{display:block;margin:2px 0 0;border:0;padding:0;background:none;font-size:11.5px;line-height:1.35;font-style:italic;color:var(--ink-2)}
span[data-last-asked-at]::before{content:none}

/* tonight */
.night{display:grid;grid-template-columns:auto 1fr;gap:28px;align-items:start}
.headline{display:flex;align-items:flex-end;gap:14px;margin:0}
.headline .big{font:600 76px/.85 var(--serif);letter-spacing:-.02em;font-variant-numeric:tabular-nums}
.headline .cap{font:18px/1.3 var(--serif)} .headline .cap span{display:block;font:14px var(--sans);color:var(--soft)}
.ops{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px 22px;margin:0}
.ops>p{margin:0;border-left:1px solid var(--hair-2);padding-left:12px;font-size:13.5px;color:var(--ink-2)}
.ops>p.fired{font-weight:600;color:var(--ink)}
.list-table td{height:44px;padding-block:3px}
.list-table tr[data-ticker]{cursor:pointer}
.list-table tr[data-ticker]:hover td{background:var(--page)}
.list-table tr.sel td{background:var(--page);box-shadow:inset 0 2px 0 var(--ink),inset 0 -2px 0 var(--ink)}
.list-table a.name-link{font:700 13px var(--sans);letter-spacing:.03em}
.list-table td.day-change{white-space:nowrap}
.list-table{table-layout:auto;min-width:820px}
.list-table th.rz,.list-table td.rz{width:64px;padding:0 3px;border-left:1px solid var(--hair);text-align:center}
.list-table th.rz{text-transform:none;letter-spacing:0;font-size:11px;color:var(--ink)}
.list-table td.c-nm .co{display:block;font-size:12.5px;line-height:1.25;max-width:150px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.list-table a.open{font-size:11px;color:var(--soft);margin-left:4px}
.list-table td.trend-state{font-size:12.5px;color:var(--ink-2)}
/* the gate a stock close to a buy point missed, with the trade its plan states on a line of its own beneath */
.list-table td.missed{font-size:12.5px;line-height:1.35;max-width:320px}
.list-table td.missed .missed-trade{display:block;color:var(--soft);font-size:12px;margin-top:2px}
/* Tonight's card of the stocks one gate short: its one line the press that opens it, what each had in words on the row */
details.close-to-buy>summary{cursor:pointer;font-weight:600}
.close-to-buy-table td.close-had{font-size:12.5px;line-height:1.35;min-width:180px;max-width:340px}
.close-to-buy .close-universe{margin:8px 0 0}
/* the state a member's reported quarters give it, beside the trend word, with what the numbers say while the word is under the pointer or has focus.
   The sentences are fixed to the window rather than to the table, whose box scrolls sideways and would grow a scrollbar
   around them and cut them off, and the shell's script places them beside the word. */
.business{position:relative;display:inline-block;margin-left:6px;font-size:11.5px;border:1px solid var(--hair-2);border-radius:999px;padding:0 7px;color:var(--ink-2);cursor:help}
.news-why .says,.business .says{display:none;position:fixed;z-index:40;width:340px;max-width:80vw;padding:8px 10px;background:var(--panel);border:1px solid var(--hair-2);border-radius:6px;font-size:12.5px;line-height:1.45;color:var(--ink);white-space:normal}
.business:hover .says,.business:focus .says,.business:focus-within .says{display:block}
.news-why:hover .says,.news-why:focus .says,.news-why:focus-within .says{display:block}
.numbers-say{margin:0 0 12px}
.numbers-say .says-heading{margin:0 0 4px;font:600 15px var(--serif)}
.numbers-say .read-from{margin:0 0 6px;font-size:12.5px;color:var(--soft)}
.numbers-say ul.says{margin:0 0 10px;padding-left:18px;font-size:14px;line-height:1.5}
.numbers-behind summary{cursor:pointer;font-size:13px;color:var(--ink-2)}
.list-table th.place,.list-table td.place{width:1%;padding-right:12px;text-align:right;color:var(--soft);white-space:nowrap}
.list-table td.place{font-size:12.5px}
.list-count{margin:0 0 10px;font-size:13.5px;color:var(--ink-2)}
/* a reason on tonight's list: the word, and a panel saying what the night measured it over.
   It is shown while the reason is under the pointer and goes as the pointer leaves, and it is
   shown to a keyboard on focus, which is `focus-visible` rather than `focus` so that a click
   does not pin it open. The values are drawn in the panel rather than put in a title
   attribute, which is a native tooltip a touch screen cannot reach at all. The panel is fixed
   to the window rather than to the table, whose box scrolls sideways and would grow a scrollbar
   around it and cut it off, and the shell's script places it beside the reason. */
.list-table .reason{position:relative}
.list-table .reason>.r-head{display:flex;align-items:center;justify-content:center;height:28px;padding:0 3px;background:var(--s4);color:var(--surface);font:600 10.5px/1 var(--sans);cursor:help}
.list-table .reason .why{display:none;position:fixed;z-index:40;width:280px;background:var(--ink);color:var(--surface);padding:9px 11px;border-radius:6px;font:400 12px/1.45 var(--sans);text-align:left;white-space:normal}
.list-table .reason:hover .why,.list-table .reason:focus-visible .why{display:block}
.list-table .why-fired{margin:0 0 6px;font-weight:600}
.list-table .why-fired::first-letter{text-transform:uppercase}
.list-table .reason-values{display:grid;grid-template-columns:auto minmax(0,1fr);gap:2px 10px;margin:0}
.list-table .reason .why .reason-values dt{color:var(--s2)}
.list-table .reason-values dd{margin:0;font-variant-numeric:tabular-nums;text-align:right}
.list-table .reason .why .no-values{margin:0;color:var(--s2)}
.list-table .reason .record{display:block;margin-top:8px;padding-top:8px;border-top:1px solid var(--s3)}
.list-table tfoot td{border-bottom:0;border-top:1px solid var(--ink);vertical-align:top;padding-top:6px;height:auto}
.list-table tfoot .reason{background:none;color:var(--ink-2);height:auto;display:block;cursor:default}
.record-foot{display:flex;flex-direction:column;font:10.5px/1.3 var(--sans);color:var(--ink-2);text-align:left}
.record-foot b{font-size:12px;color:var(--ink)}
.record-foot.not-measured{border:1.3px dashed var(--dash-ink);padding:3px 4px}
.rec-lab{font-size:12px;line-height:1.45;color:var(--soft);padding-right:16px}
.why-it-is-here .reason{display:block;background:none;color:var(--ink);font:15px/1.55 var(--sans);max-width:none;padding:0;margin:0 0 12px}
.why-it-is-here .reason::first-letter{text-transform:uppercase}
.why-it-is-here .values{display:block;font-size:12.5px;color:var(--soft);margin-top:2px}
.why-it-is-here .reason .reason-name{font-weight:700}
.oneline{margin:14px 0 0;font-size:13.5px;color:var(--ink-2);max-width:70ch}
.watch-list .watched{display:inline-block;margin:4px 8px 0 0}
/* tonight's top: a tile a setup in its tint and edge with tonight's count and its state, then one table of tonight's buy
   points, each row tagged with its setup and the row selected drawing its plan and its card in a row beneath it */
.setup-tiles{display:grid;grid-template-columns:repeat(auto-fill,minmax(170px,1fr));gap:10px;margin:16px 0 0}
.setup-tile{display:flex;flex-direction:column;align-items:flex-start;gap:4px;text-align:left;font:inherit;color:var(--ink);background:var(--surface);border:1px solid var(--hair);border-left-width:4px;border-radius:8px;padding:10px 12px;cursor:pointer}
.setup-tile .tile-count{font:600 26px/1.1 var(--sans);font-variant-numeric:tabular-nums}
.setup-tile .tile-counted{font-size:12.5px;color:var(--ink-2)}
.setup-tile .tile-state{font-size:12.5px;color:var(--ink-2)}
.buy-points td.setup{white-space:nowrap}
.buy-points tr.fold-row>td{white-space:normal;background:var(--plot);padding:12px}
.selwrap{display:grid;grid-template-columns:minmax(0,390px) minmax(0,1fr);gap:24px;align-items:start}
.sel-links{display:flex;flex-wrap:wrap;gap:10px;margin-top:14px}
.sel-unwritten{margin:14px 0 0;font-size:13.5px;color:var(--ink-2)}

/* paper trading: each account's line in its family's mark, a variant's dashed and the operator's in ink */
.paper-families{display:flex;flex-wrap:wrap;gap:8px;margin:4px 0 12px;font-size:13px}
.paper-span{display:flex;flex-wrap:wrap;gap:6px;margin:0 0 8px}
.paper-families a{padding:3px 10px;border:1px solid var(--hair);border-radius:999px;text-decoration:none;color:var(--ink);display:inline-flex;align-items:center;gap:6px}
.paper-families a[aria-current='true']{border-color:var(--ink);font-weight:600}
.paper-chart{margin:0;position:relative}
.paper-hit{fill:transparent}
.paper-hit:hover{fill:var(--plot);opacity:.6}
.paper-tip{position:absolute;top:6px;left:0;z-index:2;min-width:150px;max-width:240px;display:flex;flex-direction:column;gap:2px;padding:6px 9px;background:var(--surface);border:1px solid var(--hair-2);border-radius:6px;box-shadow:var(--shadow);font-size:12px;color:var(--ink-2);pointer-events:none;font-variant-numeric:tabular-nums}
.paper-tip[hidden]{display:none}
.paper-tip b{color:var(--ink);font-weight:600}
.paper-tip-row::before{content:'';display:inline-block;width:12px;height:3px;margin-right:6px;vertical-align:middle;background:var(--soft)}
.paper-tip-row[data-family='pullback']::before{background:var(--fam-pullback)} .paper-tip-row[data-family='breakout']::before{background:var(--fam-breakout)} .paper-tip-row[data-family='drift']::before{background:var(--fam-drift)} .paper-tip-row[data-family='fundamentals']::before{background:var(--fam-fundamentals)}
.paper-tip-row[data-family='improving']::before{background:var(--fam-improving)} .paper-tip-row[data-family='dip']::before{background:var(--fam-dip)} .paper-tip-row[data-family='heavyweight']::before{background:var(--fam-heavyweight)} .paper-tip-row[data-family='quality']::before{background:var(--fam-quality)}
.paper-tip-row[data-standing='combined']::before{background:var(--ink)} .paper-tip-row[data-standing='you']::before{background:var(--accent)} .paper-tip-row[data-standing='fund']::before{background:var(--muted)}
.paper-chart svg{width:100%;height:auto;display:block}
@media (max-width:760px){.paper-chart{overflow-x:auto}.paper-chart svg{width:720px;max-width:none}}
@media (max-width:760px){.paper-chart figcaption{position:sticky;left:0}}
.paper-zero{stroke:var(--soft);stroke-width:1.2}
.paper-grid{stroke:var(--hair);stroke-width:1}
.paper-axis{font-size:11px;fill:var(--soft);font-variant-numeric:tabular-nums}
.paper-axis.paper-zero-label{fill:var(--ink-2);font-weight:600}
.paper-end{font-size:11px;font-weight:600;fill:var(--ink-2);font-variant-numeric:tabular-nums}
.paper-end[data-standing='combined']{fill:var(--ink)}
.paper-dot{fill:var(--soft)}
.paper-dot[data-family='pullback']{fill:var(--fam-pullback)} .paper-dot[data-family='breakout']{fill:var(--fam-breakout)} .paper-dot[data-family='drift']{fill:var(--fam-drift)} .paper-dot[data-family='fundamentals']{fill:var(--fam-fundamentals)}
.paper-dot[data-family='improving']{fill:var(--fam-improving)} .paper-dot[data-family='dip']{fill:var(--fam-dip)} .paper-dot[data-family='heavyweight']{fill:var(--fam-heavyweight)} .paper-dot[data-family='quality']{fill:var(--fam-quality)}
.paper-dot[data-standing='combined']{fill:var(--ink)} .paper-dot[data-standing='you']{fill:var(--accent)} .paper-dot[data-standing='fund']{fill:var(--muted)}
.paper-line{fill:none;stroke:var(--soft);stroke-width:1.8;stroke-linejoin:round}
.paper-line.dashed{stroke-dasharray:5 4;stroke-width:1.4}
.paper-line[data-family='pullback']{stroke:var(--fam-pullback)} .paper-line[data-family='breakout']{stroke:var(--fam-breakout)} .paper-line[data-family='drift']{stroke:var(--fam-drift)}
.paper-line[data-family='fundamentals']{stroke:var(--fam-fundamentals)} .paper-line[data-family='heavyweight']{stroke:var(--fam-heavyweight)} .paper-line[data-family='dip']{stroke:var(--fam-dip)}
.paper-line[data-family='quality']{stroke:var(--fam-quality)} .paper-line[data-family='improving']{stroke:var(--fam-improving)}
.paper-line[data-standing='you']{stroke:var(--accent)}
.paper-line.paper-fund{stroke:var(--muted);stroke-dasharray:6 4;stroke-width:1.6}
.paper-key-mark[data-standing='fund']{border-top-color:var(--muted);border-top-style:dashed}
.paper-keys{display:flex;flex-wrap:wrap;gap:6px;margin-top:8px}
.paper-key{display:inline-flex;align-items:center;gap:6px;font:12px var(--sans);color:var(--ink);background:var(--surface);border:1px solid var(--hair);border-radius:999px;padding:2px 10px;cursor:pointer;max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.paper-key[aria-pressed='false']{opacity:.45;text-decoration:line-through}
.paper-key.paper-key-none{cursor:default;color:var(--soft);border-style:dashed}
.paper-key-mark{display:inline-block;width:16px;height:0;border-top:2.5px solid var(--soft);flex:none}
.paper-key-mark[data-standing='variant']{border-top-style:dashed}
.paper-key-mark[data-family='pullback']{border-top-color:var(--fam-pullback)} .paper-key-mark[data-family='breakout']{border-top-color:var(--fam-breakout)} .paper-key-mark[data-family='drift']{border-top-color:var(--fam-drift)}
.paper-key-mark[data-family='fundamentals']{border-top-color:var(--fam-fundamentals)} .paper-key-mark[data-family='heavyweight']{border-top-color:var(--fam-heavyweight)} .paper-key-mark[data-family='dip']{border-top-color:var(--fam-dip)}
.paper-key-mark[data-family='quality']{border-top-color:var(--fam-quality)} .paper-key-mark[data-family='improving']{border-top-color:var(--fam-improving)}
.paper-key-mark[data-standing='you']{border-top-color:var(--accent)}
/* paper trading's parts: what the page is and the account's line with the form behind its press; a tile a family's live
   or provisional account beside the fund's, stacking on a phone; the open and closed tabs and the family chips, wrapping;
   the trades, the variants and the scorecard's variants each in a table its box scrolls; a rule's scorecard in two halves,
   side by side and one beneath the other on a phone, its test years as boxes, its scale of luck in three zones and its
   progress as a bar */
.paper-what{font-size:14.5px;color:var(--ink-2);margin:0 0 10px;max-width:78ch}
.paper-line{display:flex;flex-wrap:wrap;gap:4px 18px;align-items:baseline;margin:0 0 8px;font-size:14px;color:var(--ink-2)}
.paper-line b{color:var(--ink);font-variant-numeric:tabular-nums}
.paper-change a{display:inline-flex;align-items:center;min-height:32px;font:600 13.5px var(--sans);color:var(--ink);text-decoration:underline;text-underline-offset:3px}
.paper-change>summary{display:inline-block;cursor:pointer;font:600 13.5px var(--sans);color:var(--ink);text-decoration:underline;text-underline-offset:3px;padding:6px 0;min-height:32px}
.paper-change[open]>summary{margin-bottom:8px}
.paper-tiles{display:grid;grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:10px;margin:0 0 14px}
.paper-tile{display:flex;flex-direction:column;gap:4px;padding:10px 12px;border:1px solid var(--hair-2);border-radius:8px;background:var(--surface);min-width:0}
.paper-tile.combined{border-color:var(--ink)}
.paper-line[data-standing='combined']{stroke:var(--ink);stroke-width:3}
.paper-key-mark[data-standing='combined']{border-top-color:var(--ink);border-top-width:4px}
.paper-combined-skips{font-size:14px;color:var(--ink-2);margin:0 0 10px;max-width:78ch}
.paper-walks,.paper-combined-books{font-size:13px;color:var(--soft);margin:0 0 8px;max-width:78ch}
.paper-bought td.pb-sells{font-size:13px;color:var(--ink-2);max-width:32ch}
.paper-combined-table{min-width:640px}
.strip-line{color:var(--soft);margin-left:6px}
.strip-tiles{display:grid;grid-template-columns:repeat(11,minmax(0,1fr));gap:8px 12px;margin-top:6px}
.strip-tile{display:flex;flex-direction:column;min-width:0;font-size:13.5px;line-height:1.4;font-variant-numeric:tabular-nums}
.strip-tile .st-label{font:inherit;font-size:12px;color:var(--soft);white-space:nowrap}
.st-label{font:600 12px var(--sans);color:var(--ink-2)}
.st-level{color:var(--ink)}
.st-change{font-size:12.5px}
.st-prior{font-size:11.5px;color:var(--ink-2)}
@media (max-width:1240px){.strip-tiles{grid-template-columns:repeat(6,minmax(0,1fr))}}
@media (max-width:800px){.strip-tiles{grid-template-columns:repeat(3,minmax(0,1fr))}}
.paper-tile .pt-name{display:flex;flex-wrap:wrap;align-items:center;gap:6px;font:600 13px var(--sans);color:var(--ink)}
.paper-tile .pt-figure{font:600 22px var(--sans);font-variant-numeric:tabular-nums}
.paper-tile .pt-sub{font-size:12.5px;color:var(--ink-2);font-variant-numeric:tabular-nums}
.paper-tile .pt-fund{font-size:12px;color:var(--soft);font-variant-numeric:tabular-nums;border-top:1px solid var(--hair);padding-top:4px;margin-top:2px}
.paper .day,.paper-variants .too-few{white-space:nowrap}
.paper-tabs,.paper-chips{display:flex;flex-wrap:wrap;align-items:center;gap:6px;margin:0 0 10px}
.paper-bought,.paper-variants,.paper-only,.score-table{min-width:720px}
.paper-bought td,.paper-variants td,.paper-only td,.score-table td{vertical-align:top}
.pb-stock a{font-weight:600}
.pb-co,.pb-day{display:block;font-size:12px;color:var(--soft);font-weight:400}
.pv-note{display:block;font-size:12px;color:var(--warn);font-weight:400;max-width:42ch}
.pb-also{display:block;font-size:12px;color:var(--ink-2)}
.pb-day{white-space:nowrap}
.pb-standing{font-weight:600}
.pb-standing.near-target,.pb-standing.leading{color:var(--up)}
.pb-standing.near-stop,.pb-standing.opened-under,.pb-standing.below-average{color:var(--down)}
.pb-standing.opened-over,.pb-standing.lost-lead{color:var(--warn)}
.paper-unbought,.paper-tobuy,.paper-adopted,.paper-entry{font-size:13px;color:var(--ink-2);margin:10px 0 0}
.paper-unbought .pu-reason{margin-right:6px}
.paper-pick{display:flex;flex-wrap:wrap;align-items:center;gap:6px;margin:0 0 12px;max-width:min(100%,560px)}
.paper-pick select{min-height:36px;padding:0 8px;border-radius:6px;font:500 13.5px var(--sans)}
.pv-rule .paper-log{font-weight:600}
.pv-verdict{display:block;font-size:12px;color:var(--soft)}
.pv-since,.pv-reach{display:block;font-size:12px;color:var(--soft);white-space:nowrap}
.pv-reach[data-reach='widens']{color:var(--warn)}
.pv-only-h{font-size:15px;margin:16px 0 6px}
.too-few{display:block;font-size:12px;color:var(--soft)}
.score{border:1px solid var(--hair-2);border-radius:8px;background:var(--surface)}
.score-h{display:flex;flex-wrap:wrap;align-items:center;gap:6px 10px;padding:12px 14px;border-bottom:1px solid var(--hair)}
.score-h h3{font-size:17px}
.score-rule{font-size:13px;color:var(--ink-2);flex:1 1 240px;min-width:0}
.score-halves{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,380px),1fr));gap:1px;background:var(--hair)}
.score-half{padding:12px 14px;min-width:0;background:var(--surface)}
.sh-h{display:flex;flex-wrap:wrap;align-items:center;gap:6px 10px;margin-bottom:4px}
.sh-h .pill.verdict{white-space:normal;max-width:100%;border-radius:10px}
.sh-lbl{font:600 11.5px var(--sans);letter-spacing:.1em;text-transform:uppercase;color:var(--soft)}
.score-half h4{font:600 14.5px var(--sans);margin:12px 0 4px}
.sh-line{font-size:13.5px;color:var(--ink-2);margin:6px 0}
.sh-count{font-size:14px;color:var(--ink);font-weight:600;margin:6px 0}
.sh-years{display:flex;flex-wrap:wrap;gap:6px;margin:6px 0}
.sy{display:flex;flex-direction:column;align-items:center;gap:1px;min-width:68px;padding:5px 8px;border:1px solid var(--hair-2);border-radius:8px;font-variant-numeric:tabular-nums}
.sy.better{background:var(--up-fill);border-color:var(--up)}
.sy.worse{background:var(--down-fill);border-color:var(--down)}
.sy .sy-y{font-size:11.5px;color:var(--soft)}
.sy b{font-size:13px}
.sy .sy-e{font-size:12px}
table.year-bars{width:auto;min-width:min(100%,560px)}
.year-bars .yb-cell{width:240px;padding-left:12px;padding-right:12px}
.yb{display:block;width:100%;min-width:90px;height:12px}
.yb-up{fill:var(--up)}
.yb-down{fill:var(--down)}
.yb-mid{stroke:var(--soft);stroke-width:1;vector-effect:non-scaling-stroke}
.yt{display:grid;gap:6px;margin:10px 0 12px}
.score>.yt{padding:2px 14px 0}
.score>.score-long{padding:6px 14px 12px;border-top:1px solid var(--hair)}
.score>.score-long h4{margin:6px 0 4px}
.score>.score-long p{font-size:13.5px;color:var(--ink-2);margin:6px 0}
nav.rule-links{margin-top:14px}
.ct-list td>.fam-swatch{margin-right:6px}
.ct-list td[data-why-sold]{min-width:260px}
.yt-row{display:grid;grid-template-columns:190px 1fr 110px;gap:12px;align-items:center;font-size:13px}
.yt-name{color:var(--ink-2)}
.yt-track{position:relative;height:10px;border-radius:5px;background:var(--plot);border:1px solid var(--hair)}
.yt-track i{position:absolute;top:0;bottom:0;min-width:3px;border-radius:5px;background:var(--ink-2)}
.yt-years{color:var(--soft);font-variant-numeric:tabular-nums;white-space:nowrap}
@media (max-width:640px){.yt-row{grid-template-columns:1fr auto;row-gap:4px}.yt-track{grid-column:1/-1;grid-row:2}.year-bars .yb-cell{width:110px;padding-left:8px;padding-right:8px}.yb{min-width:80px}}
.ct-tabs{margin-bottom:10px}
.nc-day{display:flex;flex-wrap:wrap;gap:4px 18px;margin:0 0 12px;padding:9px 12px;background:var(--plot);border:1px solid var(--hair);border-radius:6px;font-size:14px;color:var(--ink-2);font-variant-numeric:tabular-nums}
.nc-kinds{margin-bottom:6px}
.nc-group{padding:0}
.nc-group[hidden]{display:none}
.nc-group h3{font-size:16px;margin:16px 0 4px}
.nc-count{color:var(--soft);font-weight:400}
.nc-line{display:grid;grid-template-columns:minmax(120px,1fr) minmax(130px,1fr) minmax(0,3fr) 210px;gap:2px 16px;padding:9px 0;border-top:1px solid var(--hair);font-size:14.5px;align-items:baseline}
.nc-line small{display:block;font-size:12.5px;color:var(--soft);font-weight:400}
.nc-stock>a{font-weight:700}
.nc-tally{font:400 13px var(--sans);color:var(--soft);margin-left:6px}
.nc-figure{text-align:right;font-weight:600;font-variant-numeric:tabular-nums}
.nc-more>summary{padding:9px 0;border-top:1px solid var(--hair);cursor:pointer;font-weight:600}
.nc-empty{margin:4px 0 0;font-size:15px;color:var(--ink-2)}
@media (max-width:760px){.nc-line{grid-template-columns:minmax(0,1fr) fit-content(60%)}.nc-figure{grid-column:2;grid-row:1}.nc-account,.nc-what{grid-column:1/-1}}
/* a finished trade replayed: its four figures, why it sold, its days drawn and stepped, the day beside them and its account */
.rpl-crumb{font-size:13px;color:var(--soft);margin:10px 0 0}
.rpl-link{white-space:nowrap}
.rpl-link.not-held{display:none}
td .rpl-link{display:block;font-size:12.5px}
.rpl-tiles{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:10px;margin-top:14px}
.rpl-tiles div{background:var(--plot);border-radius:8px;padding:10px 14px}
.rpl-tiles b{display:block;font:600 24px/1.15 var(--serif);font-variant-numeric:tabular-nums}
.rpl-tiles span{font-size:12.5px;color:var(--soft)}
.rpl-note{font-size:12.5px;color:var(--soft);margin:8px 0 0}
.rpl-tiles b span{font-size:inherit;color:inherit}
.rpl-why{margin:12px 0 0;border-left:3px solid var(--up);background:var(--up-fill);border-radius:4px;padding:8px 12px;font-size:14px}
.rpl-why.lost{border-left-color:var(--down);background:var(--down-fill)}
.rpl{display:grid;grid-template-columns:minmax(0,1fr) 300px;gap:18px;margin-top:14px}
.rpl-chart{background:var(--plot);border-radius:8px;padding:8px}
.rpl-chart svg{display:block;width:100%;height:auto}
.rpl-grid{stroke:var(--hair)}
.rpl-axis{font:11px var(--sans);fill:var(--soft)}
.rpl-candle line,.rpl-candle rect{stroke:var(--ink-2)}
.rpl-candle rect{fill:var(--surface)}
.rpl-candle.fell rect{fill:var(--ink-2)}
.rpl-stop{stroke:var(--down);stroke-width:2}
.rpl-take{stroke:var(--up);stroke-width:2;stroke-dasharray:5 4}
.rpl-plot{position:relative}
.rpl-said{position:absolute;font:11px/1.2 var(--sans);white-space:nowrap;pointer-events:none}
.rpl-stop-said{color:var(--down)}
.rpl-take-said{color:var(--up)}
.rpl-bought{fill:var(--stat)}
.rpl-sold{fill:var(--down)}
.rpl-decided{fill:none;stroke:var(--down);stroke-width:2}
.rpl-cursor{stroke:var(--stat);stroke-width:1.5;stroke-dasharray:3 3}
.rpl-legend{display:flex;flex-wrap:wrap;gap:6px 18px;font-size:12.5px;color:var(--soft);margin-top:8px}
.rpl-legend svg{vertical-align:middle;margin-right:5px}
.rpl-steps{display:flex;align-items:center;gap:10px;margin-top:10px;flex-wrap:wrap;font-size:13px}
.rpl-steps input{flex:1 1 220px;accent-color:var(--accent)}
.rpl-box{background:var(--surface);border:1px solid var(--hair);border-radius:8px;padding:12px 14px;font-size:14px;align-self:start}
.rpl-box h3{font:600 15px var(--sans);margin:0 0 6px}
.rpl-box dl{display:grid;grid-template-columns:auto 1fr;gap:3px 12px;margin:0}
.rpl-box dt{color:var(--soft)}
.rpl-box dt small{display:block;font-size:11.5px}
.rpl-box dd{margin:0;text-align:right;font-variant-numeric:tabular-nums}
.rpl-box [hidden]{display:none}
.rpl-box p{margin:8px 0 0;font-size:13.5px;font-weight:600;color:var(--ink-2)}
.rpl-log tr.cur td{background:var(--stat-fill)}
.rpl-log td:first-child{white-space:nowrap}
.rpl-log{min-width:720px}
.rpl-story p{max-width:75ch}
.rpl-story sup{font-size:11px;color:var(--stat)}
.rpl-facts{font-size:13px;color:var(--ink-2);padding-left:20px}
.rpl-empty{background:var(--plot);border-radius:8px;padding:12px 14px;color:var(--ink-2);font-size:14px;margin:12px 0 0}
@media (max-width:900px){.rpl{grid-template-columns:minmax(0,1fr)}.rpl-tiles{grid-template-columns:repeat(2,minmax(0,1fr))}.rpl-tiles b{font-size:20px}.rpl-chart{overflow-x:auto}.rpl-plot{min-width:620px}}
.ot-three{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px;margin:14px 0 0}
.ot-three>div{background:var(--plot);border-radius:8px;padding:12px 14px}
.ot-three span{display:block;font-size:13px;color:var(--ink-2)}
.ot-three b{display:block;font:600 26px/1.2 var(--serif);font-variant-numeric:tabular-nums}
.ot-three b span{display:inline;font:inherit;color:var(--ink)}
.ot-three b .gain{color:var(--up)}.ot-three b .loss{color:var(--down)}
.ot-three small{display:block;font-size:12.5px;color:var(--soft);margin-top:4px}
.ot-counts,.ot-legend{display:flex;flex-wrap:wrap;gap:6px 18px;align-items:center;margin:12px 0;font-size:13.5px}
.ot-legend{font-size:12.5px;color:var(--soft);margin-bottom:0}
.ot-counts i,.ot-legend .ot-now{display:inline-block;width:10px;height:10px;border-radius:50%;margin-right:6px;background:var(--stat)}
.ot-counts .ot-near-target{background:var(--up)}.ot-counts .ot-near-stop{background:var(--down)}
.ot-legend .ot-buy{display:inline-block;width:2px;height:12px;margin-right:6px;vertical-align:middle;background:var(--ink-2)}
.ot-group[hidden]{display:none}
.ot-head{display:flex;flex-wrap:wrap;gap:4px 16px;align-items:baseline;margin:20px 0 0;padding-bottom:6px;border-bottom:1px solid var(--ink);font:inherit}
.ot-head h3{margin:0;font-size:inherit}
.ot-why{margin:6px 0 0;font-size:13px;color:var(--soft)}
.ot-head small{font-size:13px;color:var(--soft);font-variant-numeric:tabular-nums}
.ot-line{display:grid;grid-template-columns:270px minmax(220px,1fr) 180px;gap:4px 18px;align-items:center;padding:9px 0;border-bottom:1px solid var(--hair);font-size:14px}
.ot-line small{display:block;font-size:12.5px;color:var(--soft);font-weight:400}
.ot-line .pb-standing{font-size:12.5px;margin-left:4px}
.ot-figure{text-align:right;font-weight:600;font-variant-numeric:tabular-nums}
.ot-track{position:relative;display:block;height:46px}
.ot-track>*{position:absolute;white-space:nowrap}
.ot-end{top:0;left:0;font-size:12px;color:var(--soft)}.ot-end.far{left:auto;right:0}
.ot-end b{font-weight:600;font-variant-numeric:tabular-nums}.ot-end .loss{color:var(--down)}.ot-end .gain{color:var(--up)}
.ot-rail{left:0;right:0;top:21px;height:4px;border-radius:2px;background:linear-gradient(90deg,var(--down),var(--hair-2) 35%,var(--hair-2) 65%,var(--up));opacity:.55}
.ot-track .ot-buy{top:17px;width:2px;height:12px;background:var(--ink-2)}
.ot-track .ot-now{top:18px;width:10px;height:10px;margin-left:-5px;border-radius:50%;background:var(--stat);box-shadow:0 0 0 2px var(--surface)}
.ot-bought{top:30px;font-size:12px;color:var(--soft);transform:translateX(-50%)}
.ot-bought.at-left{transform:none}.ot-bought.at-right{transform:translateX(-100%)}
.cg-strip{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:8px;margin:14px 0 8px}
.cg-cell{display:block;text-align:left;border:1px solid var(--hair);border-radius:8px;background:var(--surface);padding:9px 10px;min-height:66px;color:var(--ink);font:inherit;font-size:13.5px;cursor:pointer}
.cg-cell:hover{border-color:var(--ink-2)}
.cg-cell.closed{background:var(--plot);color:var(--soft)}
.cg-cell b{display:block}
.cg-cell span{display:block;font-size:12.5px;color:var(--soft)}
.cg-cell .cg-dots{display:flex;gap:4px;margin-top:6px;min-height:8px}
.cg-cell span[hidden],.cg-cell .cg-dots[hidden]{display:none}
.cg-whose{margin:14px 0 0}
.cg-dots i,.cg-keys i,.cg-line>i,.cg-own i{display:inline-block;width:8px;height:8px;border-radius:50%;background:var(--stat)}
.cg-keys{display:flex;flex-wrap:wrap;gap:4px 16px;font-size:12.5px;color:var(--soft);margin:0 0 10px}
.cg-keys i{margin-right:5px}
i.cg-earnings{background:var(--stat)}i.cg-dividend{background:var(--sup)}i.cg-limit{background:var(--warn)}i.cg-last-day{background:var(--accent)}i.cg-reshuffle{background:var(--fam-heavyweight)}
.cg-day h3{margin:20px 0 0;padding-bottom:6px;border-bottom:1px solid var(--ink);font-size:16px}
.cg-day h3 small{font:400 13px var(--sans);color:var(--soft);margin-left:8px}
.cg-day:not(:has([data-nc-of]:not([hidden]))){display:none}
.cg-line{display:grid;grid-template-columns:12px minmax(120px,1fr) minmax(140px,1fr) minmax(0,3fr);gap:2px 14px;padding:10px 0;border-bottom:1px solid var(--hair);font-size:14.5px;align-items:baseline}
.cg-line[hidden],.cg-nothing[hidden]{display:none}
.cg-line small,.cg-own small{display:block;font-size:12.5px;color:var(--soft);font-weight:400}
.cg-nothing{margin:0;padding:10px 0;color:var(--soft);font-size:14px;border-bottom:1px solid var(--hair)}
.cg-more>summary{padding:11px 0;cursor:pointer;font-weight:600}
.cg-own{list-style:none;margin:8px 0 0;padding:0;font-size:14.5px}
.cg-own li{display:grid;grid-template-columns:12px 110px minmax(0,1fr);gap:2px 10px;padding:8px 0;border-top:1px solid var(--hair);align-items:baseline}
@media (max-width:760px){.cg-strip{gap:6px}.cg-cell{padding:7px 6px;min-height:0;font-size:12.5px;text-align:center}.cg-cell span{display:none}.cg-cell .cg-dots{justify-content:center;gap:2px}.cg-line{grid-template-columns:12px minmax(0,1fr)}.cg-account,.cg-said{grid-column:2}.cg-own li{grid-template-columns:12px minmax(0,1fr)}.cg-own li>span{grid-column:2}}
@media (max-width:760px){.ot-three{grid-template-columns:1fr}.ot-line{grid-template-columns:minmax(0,1fr) auto}.ot-track{grid-column:1/-1;grid-row:2}}
.ct-sum{display:flex;flex-wrap:wrap;gap:4px 16px;margin:0 0 8px;font-size:14px;color:var(--ink-2);font-variant-numeric:tabular-nums}
.ct-sum[hidden],[data-ct-of][hidden],[data-ct-pager][hidden],[data-ct-table][hidden],[data-ct-total][hidden]{display:none}
/* a list of closed trades on a phone: each trade a block of its own, every figure on a line after its column's heading, nothing behind a sideways scroll */
@media (max-width:640px){
 .ct-list [data-ct-table] table{min-width:0} .ct-list [data-ct-table] thead{display:none} [data-ct-table] tbody,[data-ct-table] tr,.ct-list [data-ct-table] tbody td{display:block}
 [data-ct-table] tr{padding:10px 0;border-bottom:1px solid var(--hair)} .ct-list [data-ct-table] tbody td{max-width:none;height:auto;border:0;padding:1px 0;text-align:left;white-space:normal}
 .ct-list [data-ct-table] td .pb-day,.ct-list [data-ct-table] td .row-note{display:inline;margin-left:6px}
 [data-ct-table] td::before{color:var(--soft);font-weight:400}
 [data-ct-table] td:nth-child(1)::before{content:var(--h1)} [data-ct-table] td:nth-child(2)::before{content:var(--h2)} [data-ct-table] td:nth-child(3)::before{content:var(--h3)}
 [data-ct-table] td:nth-child(4)::before{content:var(--h4)} [data-ct-table] td:nth-child(5)::before{content:var(--h5)} [data-ct-table] td:nth-child(6)::before{content:var(--h6)}
 [data-ct-table] td:nth-child(7)::before{content:var(--h7)} [data-ct-table] td:nth-child(8)::before{content:var(--h8)} [data-ct-table] td:nth-child(9)::before{content:var(--h9)}
 [data-ct-table] tr[data-total] td::before{content:none} [data-ct-table] tr[data-total] td:nth-child(2)::before{content:var(--h6)}
 [data-ct-table] tr[data-total] td:nth-child(3)::before{content:var(--h7)} [data-ct-table] tr[data-total] td:nth-child(4)::before{content:var(--h8)}
}
button.ap-arrow{cursor:pointer;padding:0}
button.ap-arrow:disabled{opacity:.35;cursor:default}
.luck{margin:6px 0 0;max-width:420px}
.luck-scale{width:100%;height:auto;display:block}
.luck-scale .ls-easily{fill:var(--down-fill);stroke:var(--down);stroke-width:1}
.luck-scale .ls-maybe{fill:var(--warn-fill);stroke:var(--warn);stroke-width:1}
.luck-scale .ls-real{fill:var(--up-fill);stroke:var(--up);stroke-width:1}
.luck-scale .ls-mark{fill:var(--ink);stroke:var(--surface);stroke-width:2.5}
.luck-scale .ls-word{font:11px var(--sans);fill:var(--soft)}
.sh-warn{font-size:13px;color:var(--warn);background:var(--warn-fill);border-radius:6px;padding:6px 9px;margin:8px 0 0}
.sh-progress{width:100%;max-width:420px;height:10px;display:block;margin:6px 0 4px}
.sh-progress .sp-track{fill:var(--s1)}
.sh-progress .sp-fill{fill:var(--ink-2)}
.sh-ends{display:flex;flex-wrap:wrap;justify-content:space-between;gap:4px 10px;max-width:420px;font-size:12px;color:var(--soft)}
.score-variants{padding:6px 14px 12px;border-top:1px solid var(--hair)}
.score-variants>summary{cursor:pointer;font:600 13.5px var(--sans);padding:8px 0;min-height:32px}
.score-none{padding:8px 14px;margin:0}
.score-pooled{padding:6px 14px 12px;border-top:1px solid var(--hair)}
.score-pooled h4{margin:6px 0 4px}
.pooled-luck{font-size:13px;color:var(--ink-2);margin:6px 0 0}
.paper-yours p{margin:4px 0;font-size:14px}
.paper-yours h3{margin:14px 0 2px;font-size:14px}
.paper-yours .paper-count{font-variant-numeric:tabular-nums;font-weight:600}
.yours-money{margin:8px 0 12px} .yours-money p{margin:4px 0;font-size:14px;line-height:1.5}
.yours-tbl td{height:auto;padding-block:8px;vertical-align:top}
.yours-tbl .yours-total td{border-top:1px solid var(--ink);font-weight:600} .yours-tbl .yours-total .row-note{font-weight:400}
.yours-tbl .yours-fix{margin-top:3px} .yours-tbl .yours-fix summary{font-size:12px;color:var(--ink-2);cursor:pointer}
.yours-tbl .card-press{display:flex;flex-wrap:wrap;gap:6px;justify-content:flex-end;align-items:center;margin-top:4px} .yours-tbl .card-press input{width:112px}
@media (max-width:640px){.yours-tbl.stack tbody tr td.c-nm,.yours-tbl.stack .yours-total td:first-child{display:block;text-align:left} .yours-tbl.stack tbody tr td.yours-rest{display:none}
 .yours-tbl.stack .yours-total td{border-top:0} .yours-tbl.stack .yours-total{border-top:1px solid var(--ink)} .yours-tbl.stack tbody tr td{gap:8px} .yours-tbl.stack td::before{margin-right:auto}}
@media (max-width:560px){
 .paper-tiles{grid-template-columns:1fr}
}
/* from 19.7 the remaining screens: the Run page's two headings, its trades line and the monthly run; the Loop page's
   summary, its chances of luck and its proposal rows with their paired year bars; the Ledger's edge bars, decile strip and tabs;
   the Researched page's two orders */
.run-heading{font:600 13px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--ink-2);margin:18px 0 6px}
.run-trades{font-size:14px;color:var(--ink-2);margin:10px 0}
.monthly-run .mr-state,.monthly-run .mr-shape,.monthly-run .mr-links{font-size:14px;margin:6px 0}
.monthly-run .mr-links a{margin-right:14px}
.monthly-table td{vertical-align:top}
.family-records .family-head th{text-align:left;font-weight:600;padding-top:10px}
.family-records .family-head td{padding-top:10px;color:var(--ink-2)}
/* the one piece every chance of luck is drawn through: its small scale, the odds it needs marked across it and its dot, the
   words beside it or, where a cell is narrow, beneath it */
.chance{display:inline-flex;flex-wrap:wrap;align-items:center;gap:1px 8px;font-size:13px;font-variant-numeric:tabular-nums;vertical-align:middle}
.chance-scale{flex:none;display:block}
.chance-scale .ch-track{fill:var(--hair-2)}
.chance-scale .ch-needs{stroke:var(--ink);stroke-width:2}
.chance-scale .ch-dot.met{fill:var(--up)} .chance-scale .ch-dot.unmet{fill:var(--down)}
.loop-summary td{vertical-align:middle}
.loop-better{font-size:12px;color:var(--ink-2);font-variant-numeric:tabular-nums}
.cu-back{margin:0 0 10px;font-size:14px}
.cu-hint{font-size:14px;color:var(--ink-2);margin:6px 0}
.cu-open{margin:4px 0 14px}
.cu-head{font-size:24px;margin:0}
.cu-beneath{margin:4px 0 0;color:var(--ink-2)}
.cu-tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:10px}
.cu-tile{background:var(--plot);border-radius:8px;padding:12px 14px;display:flex;flex-direction:column}
.cu-figure{font:600 28px/1.15 var(--serif)}
.cu-label{font-size:13px;color:var(--soft)}
.cu-change,.cu-tested{display:flex;flex-direction:column;gap:14px}
.cu-change+.cu-change{border-top:1px solid var(--hair);margin-top:18px;padding-top:18px}
.cu-change-head{display:flex;flex-wrap:wrap;gap:8px 12px;align-items:center;justify-content:space-between}
.cu-state[data-state='waiting']{background:var(--warn-fill);color:var(--warn)}
.cu-state[data-state='approved'],.cu-state[data-state='applied']{background:var(--up-fill);color:var(--up)}
.cu-what{font-size:18px;margin:0;max-width:64ch}
.cu-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:24px}
.cu-grid h4,.cu-today h4{font:600 15px var(--sans);margin:0 0 8px}
.cu-legend{font-size:13px;color:var(--ink-2);margin:0 0 6px}
.cu-key{display:inline-block;width:12px;height:12px;border-radius:3px;margin:0 6px 0 10px;vertical-align:-1px}
.cu-key:first-child{margin-left:0}
.cu-key-rule,.cu-bars .cu-rule{background:var(--s3);fill:var(--s3)}
.cu-key-change,.cu-bars .cu-new{background:var(--up);fill:var(--up)}
.cu-bars{display:block;width:100%;max-width:480px;height:auto}
@media (max-width:700px){
 .lp-strategies thead{display:none}
 .lp-strategies tr{display:block;padding:12px 0;border-bottom:1px solid var(--ink)}
 .lp-strategies td{display:block;border:0;padding:4px 0;text-align:left}
 .lp-strategies td[data-h]:not(:first-child)::before{content:attr(data-h);display:block;font:600 11px var(--sans);letter-spacing:.06em;text-transform:uppercase;color:var(--soft)}
}
.cu-axis{stroke:var(--hair-2);stroke-width:1}
.cu-year{font:13px var(--sans);fill:var(--ink-2)}
.cu-fig{font:12px var(--sans);fill:var(--soft);font-variant-numeric:tabular-nums}
.cu-fig-new{fill:var(--up)}
.cu-note{font-size:13px;color:var(--soft);margin:6px 0 0}
.cu-check-list{list-style:none;margin:0;padding:0;display:flex;flex-direction:column;gap:10px}
.cu-check-list li{display:flex;gap:10px;align-items:flex-start}
.cu-check-list p{margin:2px 0 0;font-size:14px;color:var(--ink-2)}
.cu-tick{color:var(--up);font-weight:700;flex:none;margin-top:1px}
li[data-met='false'] .cu-tick{color:var(--down)}
.cu-met{font-size:12px;color:var(--soft);margin-left:4px}
.cu-weigh{background:var(--warn-fill);border-radius:8px;padding:12px 14px;margin:0;font-size:14px}
.cu-beside{font-size:14px;color:var(--soft);margin:0}
.cu-result[data-result='changed'],.cu-result[data-result='Passed, approved']{color:var(--up);font-weight:600}
.cu-result[data-result='waiting'],.cu-result[data-result='Passed, waiting for you']{color:var(--warn);font-weight:600}
.cu-open-link{text-decoration:none}
.cu-does{font-size:17px;margin:0 0 12px}
.cu-today{margin:0 0 14px} .cu-today[data-take-profit]{margin-top:16px} .tp-counts{display:block;margin-top:4px;color:var(--soft);font-size:12.5px} .tp-stops-of .lm-small{margin-bottom:12px}
.cu-waiting{font-size:14px;color:var(--ink-2);margin:0 0 12px}
.cu-group{border:1px solid var(--hair);border-radius:8px;padding:0 14px;margin:8px 0}
.cu-group summary{padding:12px 0;cursor:pointer}
.cu-count{font-size:13px;color:var(--soft);margin-left:6px}
.cu-tried td{vertical-align:top}
.cu-quiet{font-size:14px;color:var(--soft);margin:0 0 12px}
.cu-workings{border-top:1px solid var(--hair);margin-top:14px;padding-top:10px}
.cu-workings>summary{cursor:pointer;font-size:15px;color:var(--ink-2)}
.cu-strongest{margin:10px 0}
.loop-proposal h5{font:600 14px var(--sans);margin:18px 0 8px} .loop-proposal .loop-verdict{max-width:760px} .loop-row .lr-verdict[data-passed='1']{background:var(--up-fill);color:var(--up)}
.cu-need{margin:0;font:600 15px/1.45 var(--sans)} .cu-need[data-need='word']{background:var(--warn-fill);border-radius:8px;padding:10px 14px} .cu-test{margin:0;font:600 17px/1.3 var(--serif)} .cu-between{margin:0;font-size:14px;color:var(--ink-2);border-left:3px solid var(--hair-2);padding-left:12px} .cu-money{font:600 12px var(--sans);fill:var(--soft);font-variant-numeric:tabular-nums} .cu-money.gain{fill:var(--up)} .cu-money.loss{fill:var(--down)}
.cu-stills{list-style:none;margin:16px 0 0;padding:0} .cu-still+.cu-still{border-top:1px solid var(--hair);margin-top:18px;padding-top:18px}
.readings-list{margin:8px 0 0;padding-left:18px;columns:220px 4;column-gap:24px;font-size:13.5px;color:var(--ink-2)} .readings-list li{break-inside:avoid;margin:0 0 3px}
.loop-decisions{list-style:none;margin:12px 0 0;padding:0} .loop-decisions>li{border-top:1px solid var(--hair);padding:12px 0} .ld-head{display:flex;flex-wrap:wrap;gap:6px 12px;align-items:center;margin:0 0 8px}
.loop-decisions dl,.lp-parts{margin:0;font-size:14px} .loop-decisions dt,.lp-parts dt{font-size:12.5px;color:var(--soft);margin:8px 0 2px} .loop-decisions dd,.lp-parts dd{margin:0;overflow-wrap:anywhere}
.cu-state[data-state='declined'],.cu-state[data-state='withdrawn']{background:var(--plot);color:var(--ink-2)}
.cu-more{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:10px;margin:14px 0 0}
.cu-more-link{display:flex;flex-direction:column;gap:4px;border:1px solid var(--hair);border-radius:8px;background:var(--surface);padding:14px 16px;text-decoration:none;color:var(--ink)}
.cu-more-link span{font-size:14px;color:var(--ink-2)}
/* The Improvement loop: its tabs, its strip, its strategy pills, the month's funnel, the odds each change is placed by and
   the scatter of every one. Each bar and dot stands on one scale, from even odds to 1 in 1,000. */
.loop-tabs{display:flex;flex-wrap:wrap;gap:6px;margin:10px 0 4px;padding-bottom:10px;border-bottom:1px solid var(--hair)}
.loop-tabs a{font:500 13.5px var(--sans);color:var(--ink-2);text-decoration:none;border-radius:999px;padding:6px 13px}
.loop-tabs a:hover{background:var(--hair)} .loop-tabs a[aria-current]{background:var(--ink);color:var(--page);font-weight:600}
.lt-count{font-size:11.5px;margin-left:4px;opacity:.8}
.loop-strip{display:flex;flex-wrap:wrap;gap:8px 18px;align-items:center;margin:10px 0 4px;font-size:13px;color:var(--ink-2)}
.loop-strip p{margin:0;font-size:13px} .loop-strip .page-earlier{margin:0} .loop-strip .loop-due{background:var(--warn-fill);color:var(--ink);border-radius:999px;padding:3px 10px;font-size:12px}
.loop-strip .loop-monthly{margin:0;color:var(--ink-2)} .loop-strip .loop-monthly.lp-differs{color:var(--down);font-weight:600} .loop-runs .lr-words{color:var(--soft)}
.loop-runs{display:inline-flex;align-items:center;gap:6px;max-width:100%;min-width:0} .loop-runs select{min-width:0;max-width:min(100%,460px);text-overflow:ellipsis}
.still-buys{margin:8px 0 0;font-size:13px;color:var(--ink-2);background:var(--surface-2,var(--surface));border-left:3px solid var(--warn-fill);padding:6px 10px}
.strategy-key .sk-one{display:inline-block;margin:2px 10px 2px 0} .strategy-key .sk-one[data-empty]{color:var(--soft)}
.loop-runs select,.nb-choices select,.nb-choices input,.nb-choices button{font:500 13px var(--sans);color:var(--ink);background:var(--surface);border:1px solid var(--hair-2);border-radius:6px;min-height:34px;padding:0 10px}
.loop-monthly{margin:4px 0 0;font-size:13px;color:var(--soft)}
.strategy-pills{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin:14px 0 0}
.strategy-pills .fam-swatch{margin-right:6px}
.strategy-pills a{display:inline-flex;align-items:center;font:500 13px var(--sans);color:var(--ink);text-decoration:none;border:1px solid var(--hair-2);border-radius:999px;padding:5px 12px;background:var(--surface)}
.strategy-pills a[aria-current]{border-color:var(--ink);box-shadow:inset 0 0 0 1px var(--ink);font-weight:600}
.loop-strategy-head{margin:14px 0 4px} .loop-strategy-head h3{font-size:24px;margin:0 0 4px} .loop-strategy-head .fam-tag{font-size:16px;vertical-align:2px} .loop-strategy-head p{margin:2px 0}
.lp-funnel{display:flex;flex-wrap:wrap;margin:14px 0 0}
.lp-step{flex:1 1 150px;background:var(--plot);padding:10px 14px;border-right:2px solid var(--surface)}
.lp-step b{display:block;font:600 26px/1.1 var(--serif)} .lp-step span{font-size:12.5px;color:var(--ink-2)}
.lp-step[data-step='passed']{background:var(--up-fill)} .lp-step[data-step='passed'] b{color:var(--up)}
.lp-strategies td{vertical-align:top;font-size:13.5px} .lp-strategies th{white-space:normal}
.lp-weeks{display:inline-flex;gap:3px;margin-right:4px} .lp-weeks i{width:18px;height:8px;border-radius:2px;background:var(--hair-2)} .lp-weeks i[data-held]{background:var(--stat)}
.lp-checks{display:inline-flex;gap:3px} .lp-checks i{width:18px;height:18px;border-radius:3px;font:700 11px/18px var(--sans);text-align:center;font-style:normal}
.lp-checks i[data-met='true']{background:var(--up-fill);color:var(--up)} .lp-checks i[data-met='false']{background:var(--down-fill);color:var(--down)}
.lp-verdict{font-size:12.5px;color:var(--ink-2);margin-top:3px}
.lp-runs{display:block} .lp-runs polyline{fill:none;stroke:var(--stat);stroke-width:2} .lp-runs circle{fill:var(--stat)} .lp-runs-bar{stroke:var(--s3);stroke-dasharray:2 3}
.lp-differs{color:var(--down);font-size:13px;font-weight:600;margin:6px 0 0}
.lp-plots{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(420px,100%),1fr));gap:18px} .lp-plots figure{margin:0;min-width:0} .lp-plots figcaption{font:600 13px var(--sans);margin:0 0 6px}
.lp-scatter{display:block;width:100%;height:auto} .lp-scatter text{font:11px var(--sans);fill:var(--soft)} .lp-scatter .lp-bar-said{fill:var(--ink)}
.lp-plot{fill:var(--plot)} .lp-passes{fill:var(--up-fill)} .lp-zero{stroke:var(--s3)} .lp-line{stroke:var(--ink);stroke-width:2}
.lp-mark{stroke:var(--surface);stroke-width:1;cursor:pointer} .lp-mark:hover{stroke:var(--ink);stroke-width:2}
.lp-mark[data-family='pullback'],.strategy-pills a[data-family='pullback'] .fam-swatch{fill:var(--fam-pullback)} .lp-mark[data-family='breakout'],.strategy-pills a[data-family='breakout'] .fam-swatch{fill:var(--fam-breakout)} .lp-mark[data-family='drift'],.strategy-pills a[data-family='drift'] .fam-swatch{fill:var(--fam-drift)} .lp-mark[data-family='fundamentals'],.strategy-pills a[data-family='fundamentals'] .fam-swatch{fill:var(--fam-fundamentals)} .lp-mark[data-family='heavyweight'],.strategy-pills a[data-family='heavyweight'] .fam-swatch{fill:var(--fam-heavyweight)} .lp-mark[data-family='dip'],.strategy-pills a[data-family='dip'] .fam-swatch{fill:var(--fam-dip)} .lp-mark[data-family='quality'],.strategy-pills a[data-family='quality'] .fam-swatch{fill:var(--fam-quality)} .lp-mark[data-family='improving'],.strategy-pills a[data-family='improving'] .fam-swatch{fill:var(--fam-improving)}
.lp-pair{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(420px,100%),1fr));gap:18px;align-items:start} .lp-pair>*{min-width:0}
.month-pills{margin:4px 0 6px}
.month-group{margin:20px 0 0;padding:12px 0 0;border-top:2px solid var(--hair-2)}
/* A group of a table's rows sharing a key: its head, the key and its count, above every row it holds, from 26.8 */
tbody.row-group > tr.group-head > td{font-weight:600;color:var(--ink);border-top:2px solid var(--hair-2);padding-top:12px} .group-count{font-weight:400;color:var(--ink-2);white-space:nowrap} .group-count::before{content:"\00b7\00a0"}
.month-group-head{display:flex;flex-wrap:wrap;gap:4px 12px;align-items:center;margin:0 0 6px;font-size:14px;color:var(--ink-2)} .month-group-head .fam-tag{font-size:14px;padding:3px 10px 3px 8px}
.month-group .loop-month{table-layout:fixed;min-width:760px} .loop-month th:nth-child(1){width:42%} .loop-month th:nth-child(2){width:13%} .loop-month th:nth-child(3){width:12%} .loop-month th:nth-child(4){width:11%}
.month-quiet{margin:8px 0 0;font-size:13.5px;line-height:1.5;color:var(--ink-2);max-width:900px}
.lp-tenths{display:block} .lp-tenths line{stroke:var(--hair-2)} .lp-tenths rect.gain{fill:var(--up)} .lp-tenths rect.loss{fill:var(--down)} .lp-tenths text{font:10px var(--sans);fill:var(--soft);font-variant-numeric:tabular-nums} .lp-tenths text.gain{fill:var(--up)} .lp-tenths text.loss{fill:var(--down)}
.cu-workings>summary .muted{font-size:13px;margin-left:6px}
.stuck-misses{list-style:none;padding:0;margin:0} .lp-chain{display:grid;grid-template-columns:minmax(0,5fr) auto minmax(0,5fr) auto minmax(0,2fr);gap:10px;align-items:center;margin:0 0 18px}
.lp-link{align-self:stretch;background:var(--plot);border-radius:6px;padding:10px 12px;min-width:0} .lp-link p{margin:4px 0} .lp-link .lp-label{font:600 14px var(--sans);margin:0 0 4px} .lp-arrow{color:var(--soft);font-size:18px}
.lp-opening p{margin:8px 0;max-width:none}
.lp-hbar{display:block;height:7px;margin:2px 0;background:var(--stat)} .lp-hbar[data-today]{background:var(--s3)} .lp-hbar[data-loss]{background:var(--down)} .lp-hbar[data-today][data-loss]{background:var(--down-fill);box-shadow:inset 0 0 0 1px var(--down)} .lp-pairsaid{font-size:12.5px;white-space:nowrap}
.range-table tr[data-in-use] td{background:var(--up-fill)}
.lp-losers{border-top:1px solid var(--hair-2);padding:10px 0} .lp-losers h4{margin:0 0 4px;font-size:15px}
@media (max-width:900px){.lp-chain{grid-template-columns:minmax(0,1fr)} .lp-arrow{justify-self:center;transform:rotate(90deg)}}
.nb-asks{margin:0 0 12px} .nb-ask{text-decoration:none;color:var(--ink);gap:4px} .nb-ask:hover{box-shadow:inset 0 0 0 1px var(--hair-2)} .nb-ask span{font-size:13px;color:var(--ink-2)}
.nb-choices{display:flex;flex-wrap:wrap;gap:8px 12px;align-items:center;margin:0 0 10px;font-size:13px;color:var(--ink-2)} .nb-choices form{display:flex;gap:6px;flex:1 1 280px} .nb-choices input{flex:1 1 auto;min-width:0}
@media (max-width:640px){.loop-tabs{flex-wrap:nowrap;overflow-x:auto} .loop-tabs a{white-space:nowrap} .loop-strategy-head h3{font-size:20px} .loop-runs select,.nb-choices select{max-width:100%}}
.loop-must{font-size:13px;color:var(--ink-2);margin:10px 0 0}
.loop-row{border-top:1px solid var(--hair);padding:6px 0}
.loop-row summary{display:flex;flex-wrap:wrap;align-items:center;gap:6px 12px;cursor:pointer;font-size:14px}
.loop-row .lr-name{font-weight:600}
.loop-row .lr-change{flex:1 1 220px;min-width:0;overflow-wrap:anywhere;color:var(--ink-2)}
.loop-row .lr-figures{flex:1 1 100%;min-width:0;font-size:13px;line-height:1.5;color:var(--ink-2);font-variant-numeric:tabular-nums}
.loop-row .lr-sep{color:var(--soft)}
.loop-yearbars,.ledger-edge-bars,.ledger-decile-strip{display:block;margin:6px 0 2px;max-width:100%}
.loop-proposal .loop-yearbars{margin-bottom:12px}
@media (max-width:600px){
 .loop-reading-table thead,.loop-years thead{display:none}
 .loop-reading-table,.loop-reading-table tbody,.loop-reading-table tr,.loop-reading-table td,.loop-years,.loop-years tbody,.loop-years tr,.loop-years td{display:block;width:auto;min-width:0}
 .loop-reading-table tr,.loop-years tr{border-top:1px solid var(--hair-2);padding:8px 0}
 .loop-reading-table td,.loop-years td{border:0;padding:3px 0;text-align:left;white-space:normal}
 .loop-reading-table td[data-h]::before,.loop-years td[data-h]::before{content:attr(data-h);display:block;font:600 11px var(--sans);letter-spacing:.06em;text-transform:uppercase;color:var(--soft)}
 .loop-reading-table .lp-tenths{max-width:100%;height:auto}
}
.loop-yearbars .yb-axis,.ledger-edge-bars .yb-axis{stroke:var(--hair-2);stroke-width:1}
.loop-yearbars .yb-this{fill:var(--s3)}
.loop-yearbars .yb-that{fill:var(--up)}
.loop-yearbars .yb-year,.ledger-edge-bars .yb-year{font:10px var(--sans);fill:var(--soft)}
.ledger-decile-strip .ds-line{stroke:var(--hair-2);stroke-width:2}
.ledger-decile-strip .ds-zero{stroke:var(--ink-2);stroke-width:1;stroke-dasharray:2 2}
.ls-table{display:flex;flex-direction:column;border-top:1px solid var(--hair-2)}
.ls-row{display:grid;grid-template-columns:minmax(150px,1.6fr) repeat(4,minmax(76px,1fr)) minmax(150px,1.4fr);gap:10px;align-items:baseline;padding:8px 4px;border-bottom:1px solid var(--hair-2);font-size:14px}
.ls-row .r{text-align:right}
.ls-head{font-size:12px;color:var(--soft);letter-spacing:.02em}
.ls-family>summary{cursor:pointer;list-style:none}
.ls-family>summary::-webkit-details-marker{display:none}
.ls-family>summary:hover,.ls-family[open]>summary{background:var(--s1)}
.ls-family>summary:focus-visible{outline:2px solid var(--ink-2);outline-offset:-2px}
.ls-verdict{font-weight:600}
.ls-detail{padding:6px 4px 16px;border-bottom:1px solid var(--hair-2)}
.ls-detail h4{margin:14px 0 4px;font-size:14px}
.ls-said{font-size:13px;color:var(--ink-2);margin:4px 0}
.ls-columns{margin:10px 0 0;font-size:13px;color:var(--ink-2)}
.ls-columns>summary{cursor:pointer}
.ls-columns p{max-width:80ch}
@media (max-width:640px){.ls-row{grid-template-columns:1fr 1fr;row-gap:2px}.ls-head{display:none}.ls-row .r{text-align:left}}
.ledger-unwritten,.ledger-deciles-said,.watch-add-line{font-size:13px;color:var(--ink-2);margin:6px 0}
.researched-sort{font-size:13px;margin:4px 0 8px}
.researched-sort a[aria-current='true']{font-weight:600}
/* on a phone the account form stands each setting's words whole above its box, one setting beneath another */
@media (max-width:560px){
 form.account-control{display:block;margin-right:0}
 .account-control label{display:block;margin:0 0 10px}
 .account-control input{display:block;width:100%;margin-top:4px}
}

/* universe */
.sector-tiles{display:grid;grid-template-columns:repeat(auto-fill,minmax(168px,1fr));gap:8px;margin:0}
.sector-tile{display:flex;flex-direction:column;gap:3px;padding:9px 11px;border:1px solid var(--hair-2);border-radius:8px;text-decoration:none;color:var(--ink-2);font-size:12.5px;font-variant-numeric:tabular-nums;background:var(--surface);min-width:0}
.sector-tile .tile-name{font:600 13px var(--sans);color:var(--ink)}
.sector-tile[aria-pressed='true']{border-color:var(--ink);box-shadow:inset 0 0 0 1px var(--ink)}
.sector-tile .cell-bar{margin-left:0;margin-top:3px;display:block;width:100%}
.cell-bar{position:relative;display:inline-block;vertical-align:middle;width:44px;height:6px;margin-left:6px;border-radius:3px;background:var(--hair)}
.cell-fill{position:absolute;left:0;top:0;bottom:0;border-radius:3px;background:var(--ink-2)}
.cell-tick{position:absolute;top:-2px;bottom:-2px;width:2px;margin-left:-1px;background:var(--ink)}
.short-tag{margin-top:3px;font-size:11.5px}
td.c-nm .short-tag{display:inline-flex}
.universe-search{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin:4px 0 10px}
.universe-search label{display:flex;align-items:center;gap:8px;flex:1 1 220px;max-width:420px}
.universe-search input{flex:1;min-width:0;font:inherit;min-height:40px;padding:6px 10px;border-radius:8px;border:1px solid var(--rule);background:var(--surface);color:var(--ink)}
a.sort{margin-left:4px;text-decoration:none;color:var(--soft);font-size:11px}
a.sort[aria-pressed='true']{color:var(--ink)}
.universe-filters{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin-top:4px}
.chips-label{font:600 11px var(--sans);letter-spacing:.12em;text-transform:uppercase;color:var(--soft);margin-right:4px;min-width:60px}
.chip{font:600 12.5px var(--sans);text-decoration:none;color:var(--ink-2);border:1px solid var(--hair-2);border-radius:999px;padding:5px 12px;min-height:32px;display:inline-flex;align-items:center}
.chip[aria-pressed='true']{background:var(--ink);color:var(--surface);border-color:var(--ink)}
.chip-break{flex-basis:100%;height:0}
.chip .n{font-weight:400;color:var(--soft);margin-left:6px;font-variant-numeric:tabular-nums}
.chip:has(> .tipped){white-space:pre-wrap}
.chip[aria-pressed='true'] .n{color:var(--surface);opacity:.75}
.picks-filters{margin-bottom:12px}
.counts{display:grid;grid-template-columns:repeat(6,minmax(0,1fr));gap:0;margin:4px 0 0;border:1px solid var(--hair);border-radius:8px;overflow:hidden}
.counts div{padding:10px 14px;border-right:1px solid var(--hair);background:var(--surface)}
.counts div:last-child{border-right:0}
.counts dt{font:600 10.5px/1.3 var(--sans);letter-spacing:.07em;text-transform:uppercase;color:var(--soft)}
.counts dd{margin:4px 0 0;font:600 22px/1.1 var(--serif);font-variant-numeric:tabular-nums}
.counts .grp{color:var(--soft);font-weight:400;font-size:12px;display:block;margin-top:2px;font-family:var(--sans)}
@media (max-width:760px){.counts{grid-template-columns:repeat(3,minmax(0,1fr))}.counts div:nth-child(3){border-right:0}.counts div:nth-child(-n+3){border-bottom:1px solid var(--hair)}}
.not-yet-rate{margin:14px 0 0;padding:12px 14px;border:1.3px dashed var(--dash-ink);border-radius:8px;font-size:14px;color:var(--ink-2);max-width:78ch}
.not-yet-rate b{color:var(--ink);font-variant-numeric:tabular-nums}
.rate{margin-top:14px}
.rate-bar{width:100%;max-width:620px;height:auto;display:block}
.rb-t{fill:var(--s4)} .rb-s{fill:var(--s2)} .rb-o{fill:var(--s3)}
.rb-even{stroke:var(--ink);stroke-width:1.5}
.rb-lab{font:11px var(--sans);fill:var(--ink-2)}
.rb-legend{display:flex;flex-wrap:wrap;gap:6px 18px;font-size:12.5px;color:var(--ink-2);margin:6px 0 0}
.rb-legend i{display:inline-block;width:12px;height:10px;margin-right:6px;vertical-align:-1px;border-radius:2px}
.rb-key-t{background:var(--s4)} .rb-key-s{background:var(--s2)} .rb-key-o{background:var(--s3)}
.three{display:flex;flex-wrap:wrap;gap:10px 28px;margin:12px 0 0}
.three div{min-width:150px}
.three dt{font:600 10.5px/1.3 var(--sans);letter-spacing:.07em;text-transform:uppercase;color:var(--soft)}
.three dd{margin:3px 0 0;font:600 20px/1.1 var(--serif);font-variant-numeric:tabular-nums}
.three small{display:block;font:400 12px var(--sans);color:var(--soft);margin-top:3px}
.picks-table td.r,.picks-table th.r{text-align:right}
.picks-table td.status{white-space:nowrap}
.picks-table td.res{font-weight:600;white-space:nowrap}
.picks-table td.res.open{font-weight:400;color:var(--soft)}
.picks-table a.nm{color:var(--ink);text-decoration:none}
.picks-table a.nm:hover .tk{text-decoration:underline}
.picks-table .tk{display:block;font-weight:600}
.picks-table .co{display:block;color:var(--soft);font-size:12px}
.listed-again{display:block;font:400 12px var(--sans);color:var(--soft);white-space:normal}
.family-records .record-from,.family-records .record-restarted{display:block;font:400 12px var(--sans);color:var(--soft);white-space:normal}
.still-open-table td.stands{font-size:13px}
.still-open-table .co{display:block;color:var(--soft);font-size:12px}
.picked{margin:0 0 10px;font-size:14.5px}
.news-region{position:relative}
.news-bar{display:block;width:100%;max-width:520px;height:14px;margin:4px 0 8px}
.nb-track{fill:var(--s2)}
.name .nb-positive,.stock-page .nb-positive{fill:var(--up)}
.name .nb-negative,.stock-page .nb-negative{fill:var(--down)}
.news-counts-line{margin:0 0 8px;font-size:13.5px}
.news-unlabelled,.news-none{margin:0 0 8px;font-size:13.5px;color:var(--soft)}
.news-region>.news-tab{position:absolute;opacity:0;width:0;height:0;pointer-events:none}
.news-tabs{display:flex;flex-wrap:wrap;gap:6px;margin-bottom:10px}
.news-tabs .chip{cursor:pointer}
.news-tab[value="all"]:checked~.news-tabs .chip[for="news-tab-all"],.news-tab[value="positive"]:checked~.news-tabs .chip[for="news-tab-positive"],.news-tab[value="negative"]:checked~.news-tabs .chip[for="news-tab-negative"],.news-tab[value="neutral"]:checked~.news-tabs .chip[for="news-tab-neutral"],.news-tab[value="opinion"]:checked~.news-tabs .chip[for="news-tab-opinion"],.news-tab[value="unlabelled"]:checked~.news-tabs .chip[for="news-tab-unlabelled"]{background:var(--ink);color:var(--surface);border-color:var(--ink)}
.news-tab[value="all"]:checked~.news-tabs .chip[for="news-tab-all"] .n,.news-tab[value="positive"]:checked~.news-tabs .chip[for="news-tab-positive"] .n,.news-tab[value="negative"]:checked~.news-tabs .chip[for="news-tab-negative"] .n,.news-tab[value="neutral"]:checked~.news-tabs .chip[for="news-tab-neutral"] .n,.news-tab[value="opinion"]:checked~.news-tabs .chip[for="news-tab-opinion"] .n,.news-tab[value="unlabelled"]:checked~.news-tabs .chip[for="news-tab-unlabelled"] .n{color:var(--surface);opacity:.75}
.news-rows{list-style:none;margin:0;padding:0}
.news-row{padding:6px 0;border-top:1px solid var(--hair-2);font-size:13.5px}
.news-row .news-title{font-weight:600;color:var(--ink);text-decoration:none}
.news-row .news-title:hover,.news-row .news-title:focus{text-decoration:underline}
.news-row .tag{display:inline-block;font:600 11px var(--sans);border:1px solid var(--hair-2);border-radius:999px;padding:1px 8px;margin-left:6px;color:var(--ink-2);vertical-align:middle}
.news-row .news-meta{display:block;color:var(--soft);font-size:12px}
.news-row .news-why{display:inline-block;margin-left:6px;font:600 11px var(--sans);color:var(--soft);border-bottom:1px dotted var(--soft);cursor:help}
.news-tab[value="all"]:checked~:is(.news-rows,.news-older) .news-row:not([data-tabs~="all"]),.news-tab[value="positive"]:checked~:is(.news-rows,.news-older) .news-row:not([data-tabs~="positive"]),.news-tab[value="negative"]:checked~:is(.news-rows,.news-older) .news-row:not([data-tabs~="negative"]),.news-tab[value="neutral"]:checked~:is(.news-rows,.news-older) .news-row:not([data-tabs~="neutral"]),.news-tab[value="opinion"]:checked~:is(.news-rows,.news-older) .news-row:not([data-tabs~="opinion"]),.news-tab[value="unlabelled"]:checked~:is(.news-rows,.news-older) .news-row:not([data-tabs~="unlabelled"]){display:none}
.news-older>summary{cursor:pointer;font-size:13px;margin:8px 0}
.ws{font:600 12px/1.3 var(--sans);color:var(--ink-2);background:var(--surface);border:1px solid var(--hair-2);border-radius:999px;padding:3px 10px;margin-left:6px;cursor:pointer;white-space:nowrap;vertical-align:baseline}
.ws:hover,.ws:focus-visible{border-color:var(--ink);color:var(--ink)}
.ws:disabled{opacity:.6;cursor:default}
.news-row .tag.ws-wait{border-style:dashed}
.news-row .ws{margin-left:8px}
.news-row .news-title.ws-out{color:var(--soft);font-weight:400;text-decoration:line-through}
.ws-said{display:block;font-size:12.5px;color:var(--ink-2)}
.ws-h{font:700 15.5px/1.35 var(--sans);margin:18px 0 6px}
.ws-h:first-child{margin-top:4px}
.ws-p{margin:0 0 8px;font-size:14px;line-height:1.55;color:var(--ink-2);max-width:85ch}
.ws-tbl{width:100%}
.ws-tbl td,.ws-tbl th[scope=row]{height:auto;padding:9px 14px 9px 0;font-size:14px;line-height:1.45;vertical-align:top}
.ws-tbl .r{text-align:right}
.ws-tbl th[scope=row]{font:600 14px/1.45 var(--sans);text-transform:none;letter-spacing:0;color:var(--ink);text-align:left;border-bottom:1px solid var(--hair)}
.ws-test{max-width:860px}
.ws-test td:last-child,.ws-test th:last-child{padding-left:34px}
.ws-sum th[scope=row],.ws-sum td{font-weight:700;color:var(--ink)}
.ws-marked .ws{margin:0}
@media (max-width:760px){.ws{min-height:36px;padding:7px 14px;margin:6px 0 2px}.news-row .ws{margin:6px 0 2px;display:block}.ws-tbl thead{display:none}.ws-tbl,.ws-tbl tbody{display:block}.ws-tbl tr{display:grid;grid-template-columns:1fr 1fr;gap:3px 12px;padding:11px 0;border-bottom:1px solid var(--hair)}.ws-tbl td,.ws-tbl th[scope=row],.ws-test td:last-child{border:0;padding:0;text-align:left}.ws-tbl th[scope=row],.ws-test td:last-child,.ws-marked td{grid-column:1/-1}.ws-tbl td[data-l]::before{content:attr(data-l) ": ";color:var(--soft);font-weight:400}.ws-test td:last-child:empty{display:none}}
.mk-pager{display:flex;gap:10px;align-items:center;margin:6px 0;font-size:13.5px;color:var(--ink-2)}
.part-waits{margin:10px 0;color:var(--soft);font-size:13.5px}
.news-model{margin:8px 0 0;font-size:11.5px;color:var(--soft)}
.list-table td.news-counts{white-space:nowrap;font-variant-numeric:tabular-nums}
.list-table .np,.list-table .nn{font-weight:600}
.family-state{margin:0 0 10px;font-size:13.5px;color:var(--ink-2)}
.family-state .provisional{font-weight:600;color:var(--ink)}
.family-sweep{margin:-6px 0 10px;font-size:13.5px;color:var(--ink)}
.family-frozen{margin:0 0 10px;font-size:13px;color:var(--ink-2)}
.family-empty{margin:0 0 8px}
.fam-head{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin:0 0 10px}
.fam-head .fam-tag{font-size:14px;padding:3px 10px 3px 8px}
.fam-head .fam-count{font-size:13px;color:var(--ink-2)}
.guide>summary{list-style:none;cursor:pointer;display:inline-block;font:500 13px var(--sans);color:var(--ink-2);text-decoration:underline;text-decoration-color:var(--hair-2);text-underline-offset:3px}
.guide>summary::-webkit-details-marker{display:none}
.guide-b{margin:8px 0 0;padding:10px 12px;border:1px solid var(--hair);border-radius:6px;font-size:13px;line-height:1.5;color:var(--ink-2)}
.fam-head .guide{margin-left:auto}
.fam-head .guide[open]{flex-basis:100%;margin-left:0}
.fam-head .guide-b{background:var(--surface)}
p.no-variant{margin:0 0 8px;font-size:12.5px;color:var(--soft)}
.rule-chips{display:flex;flex-wrap:wrap;gap:6px;list-style:none;margin:0 0 6px;padding:0}
.rule-chip{font:500 12px var(--sans);color:var(--ink-2);border:1px solid var(--hair);border-radius:999px;padding:2px 9px;background:var(--plot)}
.rule-chip.differs{border-color:var(--warn);color:var(--ink);background:var(--warn-fill);font-weight:600}
.rule-sentence{margin:0 0 10px}
.rule-sentence>summary{cursor:pointer;font-size:12.5px;color:var(--ink-2)}
.rule-share,.family-empty-line{margin:6px 0;font-size:13.5px;color:var(--ink-2)}
.family-empty-line.flagged{color:var(--ink);font-weight:600}
/* a card listing nothing folds to one line, its rule, funnel and rows behind it; a card of one line holds its guide */
.card.folded{padding:12px 14px;margin-top:12px}
.card.folded .card-b{margin-top:0}
.fam-fold>summary{position:relative;list-style:none;cursor:pointer;display:flex;flex-wrap:wrap;align-items:center;gap:6px 8px;padding-right:22px}
.fam-fold>summary::-webkit-details-marker{display:none}
.fam-fold>summary::after{content:"";position:absolute;right:4px;top:9px;width:7px;height:7px;border-right:1.5px solid var(--ink-2);border-bottom:1.5px solid var(--ink-2);transform:rotate(45deg)}
.fam-fold[open]>summary::after{transform:rotate(225deg)}
.fam-fold>summary .family-empty-line{margin:0}
.fam-fold-b{margin-top:12px}
.fam-fold-b>.guide{margin:0 0 10px}
.card-one-line{display:flex;flex-wrap:wrap;align-items:center;gap:8px 10px}
.card-one-line>p{flex:1 1 auto;margin:0;font-size:13.5px;color:var(--ink-2)}
.card-one-line .guide{margin-left:auto}
.card-one-line .guide[open]{flex-basis:100%;margin-left:0}
.market-links{margin:4px 0 0;font-size:13px;color:var(--ink-2)}
.hw-empties{margin:12px 0 0}
.hw-empties>summary{cursor:pointer;font:600 13px var(--sans);color:var(--ink-2)}
.hw-empty-list{list-style:none;margin:8px 0 0;padding:0;display:flex;flex-direction:column;gap:6px;font-size:13px;color:var(--ink-2)}
.hw-empty-list .hw-why{color:var(--soft)}
.funnel-bar{margin:10px 0}
.funnel-bar .rule-funnel{list-style:none;margin:0;padding:0;display:grid;gap:3px}
.funnel-bar li{display:grid;grid-template-columns:minmax(90px,150px) 1fr 76px;align-items:center;gap:8px;font-size:12px;color:var(--ink-2)}
.funnel-bar .fb-bar{height:8px;background:var(--hair);border-radius:2px;overflow:hidden}
.funnel-bar .fb-fill{display:block;height:100%;background:var(--s3)}
.funnel-bar li.largest-drop .fb-name{font-weight:600;color:var(--ink)}
.funnel-bar li.largest-drop .fb-fill{background:var(--warn)}
.funnel-bar .fb-count{text-align:right;font-variant-numeric:tabular-nums;color:var(--ink)}
.funnel-drop{margin:4px 0 0;font-size:12.5px;color:var(--ink-2)}
details.expander{margin:10px 0 0;border:1px solid var(--hair);border-radius:6px;background:var(--surface)}
details.expander>summary{cursor:pointer;padding:8px 12px;font:600 13px var(--sans);color:var(--ink)}
details.expander[open]>summary{border-bottom:1px solid var(--hair)}
details.expander>*:not(summary){margin:10px 12px}
.hw-tiles{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:10px;margin:8px 0 12px}
.hw-tile{background:var(--surface);border:1px solid var(--hair);border-radius:8px;padding:10px 12px;display:flex;flex-direction:column;gap:3px;min-width:0}
.hw-tile b{font:600 20px/1.2 var(--sans);font-variant-numeric:tabular-nums;color:var(--ink)}
.hw-tile span{font-size:12px;color:var(--ink-2)}
.heavyweight-table tr.hw-sector th{text-align:left;font:600 12.5px var(--sans);letter-spacing:0;text-transform:none;background:var(--plot);color:var(--ink);padding:6px 8px}
.heavyweight-table tr.hw-sector td{background:var(--plot);padding:6px 8px;font-size:12.5px;height:auto}
.hw-fund{font-weight:400;color:var(--ink-2);margin-left:8px}
.hw-bar{display:inline-block;width:60px;height:7px;background:var(--hair);border-radius:2px;vertical-align:middle;overflow:hidden}
.hw-fill{display:block;height:100%}
.hw-fill.gain{background:var(--up)} .hw-fill.loss{background:var(--down)}
.hw-pill{display:inline-block;font:600 11px var(--sans);border:1px solid var(--hair-2);border-radius:999px;padding:1px 8px;color:var(--ink-2);white-space:nowrap}
@media (max-width:700px){ .hw-tiles{grid-template-columns:repeat(2,minmax(0,1fr))} .funnel-bar li{grid-template-columns:minmax(70px,100px) 1fr 66px} }
.family-note{margin:8px 0 0;padding-top:8px;border-top:1px solid var(--hair-2);font-size:13px;color:var(--soft)}
.family-table td.why-tonight{font-size:13px;max-width:340px;white-space:normal}
.family-table td.plan-stop{color:var(--down)}
.family-table td.plan-target{color:var(--res-ink)}
.also-family{display:inline-block;margin-left:6px;font:400 11px var(--sans);border:1px solid var(--hair-2);border-radius:999px;padding:0 7px;color:var(--soft);vertical-align:middle}
.card-toggle{display:inline-block;margin-left:6px;font:600 11.5px var(--sans);color:var(--ink-2);background:var(--surface);border:1px solid var(--hair-2);border-radius:5px;padding:1px 8px;min-height:0;cursor:pointer;vertical-align:middle}
.card-toggle[aria-expanded='true']{background:var(--plot);color:var(--ink)}
.list-table tr.card-row>td{white-space:normal;background:var(--plot);padding:12px}
.decision-card{position:sticky;left:0;max-width:min(860px,calc(100vw - 2*var(--gutter) - 24px));font-size:13.5px;color:var(--ink)}
/* a row a table opens beneath one of its rows, a pick's plan and card, held inside the box the table scrolls in however
   wide the table is, so a phone reads it without scrolling sideways */
.tbl-wrap.opens-rows{container-type:inline-size}
.opens-rows .row-open{position:sticky;left:12px;max-width:calc(100cqw - 24px)}
.list-table .report-state{display:block;font-size:12px;color:var(--soft)}
.card-head{margin:0 0 8px;color:var(--ink-2)}
.card-lines{list-style:none;margin:0 0 12px;padding:0;display:grid;gap:6px}
.card-line{display:grid;grid-template-columns:24px 150px minmax(0,1fr);gap:8px;align-items:start}
.card-mark{display:inline-flex;align-items:center;justify-content:center;box-sizing:border-box;width:24px;height:24px;border-radius:6px;font:600 11px var(--sans)}
.card-mark svg{width:16px;height:16px;fill:none;stroke:currentColor;stroke-width:1.9;stroke-linecap:round;stroke-linejoin:round}
.card-mark svg .dot{fill:currentColor;stroke:none}
.card-mark[data-verdict='tick']{color:var(--up);background:var(--up-fill);border:1px solid var(--up)}
.card-mark[data-verdict='note']{color:var(--ink-2);background:var(--plot);border:1px solid var(--hair-2)}
.card-mark[data-verdict='warning']{color:var(--warn);background:var(--warn-fill);border:1px solid var(--warn)}
.card-record{border:1px solid var(--hair-2);border-radius:6px;padding:10px 12px}
.card-record.outline{border-style:dashed}
.card-record h5{margin:0 0 6px;font:600 13px var(--sans)}
.card-figures{display:grid;grid-template-columns:130px minmax(0,1fr);gap:4px 10px;margin:8px 0}
.card-figures dt{color:var(--soft)}
.card-figures dd{margin:0;font-variant-numeric:tabular-nums}
.card-caution{margin:6px 0 0;font-size:12.5px;color:var(--ink-2)}
.card-rule{margin:6px 0 0;font-size:12px;color:var(--soft)}
.behind-it{margin:12px 0 0;border:1px solid var(--hair-2);border-radius:6px;padding:10px 12px;max-width:560px}
.behind-it h5{margin:0 0 6px;font:600 13px var(--sans)}
.behind-lede{margin:0 0 8px;font-size:12.5px;color:var(--ink-2)}
.behind-readings,.behind-push{list-style:none;margin:0 0 10px;padding:0;display:grid;gap:4px}
.behind-readings li,.behind-push li{display:grid;grid-template-columns:minmax(0,170px) 100px 48px;gap:10px;align-items:center;font-size:13px}
.bh-bar{display:block}
.bh-track{fill:var(--s1)}
.bh-fill{fill:var(--s3)}
.bh-gain{fill:var(--up)} .bh-loss{fill:var(--down)}
.bh-zero{stroke:var(--ink-2);stroke-width:1}
.bh-figure{text-align:right;font-variant-numeric:tabular-nums}
.behind-total{margin:0;font-size:13px}
/* Tonight in the reader's words: the six setups, each setup's card and the opened pick */
.card-summary{margin:0 0 10px;font-size:15px;color:var(--ink)}
.minute-line p{margin:0}
.minute-line .minute-said{font-size:13.5px;color:var(--ink-2)}
.market-bar{margin:10px 0 0}
.market-bar svg{display:block;width:100%;height:10px}
.market-bar .bar-track{fill:var(--s1)}
.market-bar .bar-fill.open{fill:var(--up)}
.market-bar .bar-fill.closed{fill:var(--down)}
.market-bar .bar-floor{fill:var(--ink)}
.bar-labels{display:flex;justify-content:space-between;gap:8px;margin:4px 0 0;font-size:12px;color:var(--soft)}
.setup-tile .tile-top{display:flex;flex-wrap:wrap;align-items:center;gap:6px}
.setup-tile .tile-plain{font-size:13px;color:var(--ink-2)}
.setup-tile .tile-version{font-size:12px;color:var(--soft)}
.setup-tile .tile-tonight{font-size:13px;font-weight:600;color:var(--ink)}
.setup-tile .tile-record{display:block;margin-top:6px;padding-top:6px;border-top:1px solid var(--hair-2);font-size:12.5px;line-height:1.4;color:var(--ink-2);text-align:left}
.tile-record b.made{color:var(--up)} .tile-record b.lost{color:var(--down)} .tile-record b.none{color:var(--soft)}
.setup-about{flex-basis:100%;margin:2px 0 0;font-size:13.5px;color:var(--ink-2)}
.rule-view{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin:0 0 10px;font-size:13px;color:var(--ink-2)}
.rule-view>*{min-width:0}
.card-h>div{min-width:0}
.rule-select{max-width:100%;min-height:34px;padding:0 8px;border-radius:6px;font:500 13px var(--sans)}
details.fold{margin:10px 0 0;border-top:1px solid var(--hair)}
details.fold>summary{cursor:pointer;padding:8px 0;font:600 13.5px var(--sans);color:var(--ink)}
details.fold>.fold-b{padding:0 0 8px}
.gloss.tonight-words{display:grid;grid-template-columns:minmax(0,180px) minmax(0,1fr);gap:6px 16px;margin:0;padding:12px 14px;font-size:13.5px}
.gloss.tonight-words .gloss-row{display:contents}
.gloss.tonight-words dt{font-weight:600}
.gloss.tonight-words dd{margin:0;color:var(--ink-2)}
.buys-read,.close-said,.versions-said,.record-said{font-size:13.5px;color:var(--ink-2)}
.decision-card h5{margin:14px 0 6px;font:600 11.5px var(--sans);letter-spacing:.1em;text-transform:uppercase;color:var(--soft)}
.decision-card .card-summary{font-size:14.5px}
.card-ticks{list-style:none;margin:0;padding:0;display:grid;gap:6px}
.card-tick{display:grid;grid-template-columns:24px minmax(0,1fr);gap:8px;align-items:start}
.plan-tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:8px;margin:0 0 8px}
.plan-tile{background:var(--surface);border:1px solid var(--hair);border-radius:8px;padding:8px 10px;display:flex;flex-direction:column;gap:2px;min-width:0}
.plan-tile .tile-label,.plan-tile .tile-under{font-size:12px;color:var(--ink-2)}
.plan-tile b{font:600 17px/1.25 var(--sans);font-variant-numeric:tabular-nums}
.plan-tile b.loss{color:var(--down)} .plan-tile b.gain{color:var(--up)}
.card-reward{margin:0 0 6px;font-weight:600}
.card-noloss{margin:0 0 6px;font-weight:600} .card-winners{margin:0 0 6px;color:var(--ink-2)}
.card-management{margin:6px 0;padding-left:18px;font-size:13px;color:var(--ink-2)}
.card-note{margin:6px 0 0;font-size:12.5px;color:var(--soft)}
.card-hits ul{list-style:none;margin:0;padding:0;display:grid;gap:6px}
.card-hits li{display:flex;align-items:flex-start;gap:10px;padding:0 0 6px;border-bottom:1px solid var(--hair)}
.card-hits .card-mark{flex:none}
.hit-when{flex:0 0 92px;font-weight:600;font-variant-numeric:tabular-nums}
.hit-what{flex:1 1 auto;min-width:0}
.hit-why{display:block;font-size:12.5px;color:var(--ink-2)}
.card-score p,.card-record p{margin:0 0 6px}
.card-compares .behind-readings li{grid-template-columns:minmax(0,150px) 100px minmax(0,1fr)}
.card-compares .bh-words{font-size:12.5px;color:var(--ink-2)}
.card-full{margin:12px 0 0;font-size:13.5px}
@media (max-width:560px){
 .card-compares .behind-readings li{grid-template-columns:minmax(0,1fr) 100px} .card-compares .bh-words{grid-column:1/-1}
 .gloss.tonight-words{grid-template-columns:1fr} .hit-when{flex-basis:70px}
}
.stt{position:relative;display:inline-block;width:120px;height:6px;border-radius:3px;background:linear-gradient(90deg,var(--fail) 0,var(--fail) 3px,var(--s2) 3px,var(--s2) calc(100% - 3px),var(--res) calc(100% - 3px))}
.stt .stt-mark{position:absolute;top:-4px;width:3px;height:14px;margin-left:-1px;border-radius:2px;background:var(--ink)}
.stt.trailing{width:auto;height:auto;background:none;font-size:12px;color:var(--soft);white-space:nowrap}
.stt.trailing .stt-stop{display:inline-block;width:3px;height:10px;margin-right:6px;border-radius:2px;background:var(--fail);vertical-align:middle}
.rp-labeller{margin:10px 0 0;font-size:13.5px}
.trade-line{display:block;overflow:visible}
.tl-track{stroke:var(--s2);stroke-width:1.5}
.tl-stop{stroke:var(--fail);stroke-width:2.5}
.tl-target{stroke:var(--res);stroke-width:2.5}
.tl-buy{stroke:var(--ink-2);stroke-width:1.5}
.tl-open{fill:var(--surface);stroke:var(--ink);stroke-width:1.6}
.tl-done{fill:var(--ink);stroke:var(--ink);stroke-width:1.6}
.tl-say{font:10.5px var(--sans);fill:var(--soft)}
.universe-table td{height:40px;padding-block:3px}
td.c-nm .co{display:block;font-size:12.5px;line-height:1.25;max-width:190px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.universe-table td[data-last-listed],.universe-table td.to-earnings{white-space:nowrap}
td details summary{cursor:pointer;color:var(--ink-2)}
.sizing{margin-bottom:12px}
.universe-paging{display:flex;justify-content:space-between;align-items:center;gap:12px;margin-top:14px;font-size:13.5px}

/* name */
.intro{margin-top:22px;padding-bottom:4px}
.intro-p{font:18px/1.55 var(--serif);max-width:64ch;margin:0}
.refuse{list-style:none;margin:12px 0 0;padding:0;display:flex;flex-direction:column;gap:2px;font-size:14px;color:var(--ink-2)}
.refuse li{padding-left:14px;position:relative}
.refuse li::before{content:"";position:absolute;left:0;top:.72em;width:7px;height:1.5px;background:var(--ink-2)}
.gloss{margin-top:14px;border:1px solid var(--hair);border-radius:6px;background:var(--surface)}
.gloss summary{cursor:pointer;padding:9px 14px;font:600 13px var(--sans);min-height:40px;display:flex;align-items:center}
.gloss[open] summary{border-bottom:1px solid var(--hair)}
.gloss .dg{margin:0;padding:12px 14px;font-size:13.5px;line-height:1.5;gap:6px 18px}
p.trend-state{display:inline-block;margin:0 0 4px;font:600 11.5px var(--sans);border:1px solid var(--hair-2);border-radius:999px;padding:1px 9px;color:var(--ink-2)}
.facts{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:0;border-top:1px solid var(--hair);margin:0}
.facts div{padding:9px 12px 9px 0;border-bottom:1px solid var(--hair)}
.facts dt{font-size:11.5px;color:var(--soft)}
.facts dd{margin:1px 0 0;font:600 15px var(--sans);font-variant-numeric:tabular-nums}
.facts dd small{font-weight:400;color:var(--soft);font-size:12px}
.fact-strip{margin:14px 0 0;font-size:13px;color:var(--soft)}
.written-section{margin:0}
.written-section>h3{display:none}
.written-section .prose{max-width:66ch;margin:0 0 10px}
.written-by{margin-top:10px;font-size:12.5px;color:var(--soft)}
.section-sources,.sources{margin:10px 0 0;padding-left:20px;font-size:13px;color:var(--ink-2)}
.section-sources li,.sources li{margin:3px 0}
.research p{margin:0 0 8px}
.research .research-state{font-weight:600}
p[data-most],.cost{font-size:13px;color:var(--soft);margin-top:8px}
.absent{border:1.3px dashed var(--dash-ink);border-radius:8px;padding:18px 20px;margin-top:20px;background:var(--surface)}
.absent h2{font-size:20px}
.cases{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:24px}
.plan-grid{display:grid;grid-template-columns:auto minmax(0,1fr);gap:24px;align-items:start}
/* the numbers' snapshot: a figure to a row in two columns, what it is on the left and the figure on
   the right with what it is measured against beneath, the rows ruled as a table's are */
dl.snapshot{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));column-gap:36px;margin:0 0 4px;border-top:1px solid var(--ink)}
dl.snapshot>div{display:flex;justify-content:space-between;align-items:baseline;gap:16px;padding:9px 0;border-bottom:1px solid var(--hair)}
dl.snapshot dt{color:var(--ink-2);font-size:13.5px}
dl.snapshot dd{margin:0;text-align:right;font-variant-numeric:tabular-nums}
dl.snapshot dd b{font-weight:600;font-size:15px}
dl.snapshot dd small{display:block;font-size:12.5px;color:var(--soft)}
/* the short card of a trade a family holds the stock on: a line to a row, what it is on the left and its figure on the
   right, ruled as the snapshot's rows are */
.held-card{max-width:620px;margin:18px 0 0;padding:12px 16px;border:1px solid var(--hair-2);border-radius:8px;background:var(--surface)}
.held-card h4{margin:0 0 8px;font:600 11.5px var(--sans);letter-spacing:.1em;text-transform:uppercase;color:var(--soft)}
.held-lines{margin:0;border-top:1px solid var(--ink)}
.held-lines>div{display:flex;justify-content:space-between;align-items:baseline;gap:16px;padding:7px 0;border-bottom:1px solid var(--hair)}
.held-lines dt{color:var(--ink-2);font-size:13.5px}
.held-lines dd{margin:0;text-align:right;font-variant-numeric:tabular-nums}
/* what management said and every other filed figure, closed until opened */
details.guidance-fold,details.numbers-detail{margin:14px 0 0;border:1px solid var(--hair);border-radius:6px;background:var(--surface)}
details.guidance-fold>summary,details.numbers-detail>summary{cursor:pointer;padding:9px 14px;font:600 13px var(--sans);min-height:40px;display:flex;align-items:center}
details.guidance-fold[open]>summary,details.numbers-detail[open]>summary{border-bottom:1px solid var(--hair)}
details.guidance-fold>blockquote,details.numbers-detail>*:not(summary){margin:12px 14px}
details.guidance-fold>summary::after,details.numbers-detail>summary::after{content:"Show";margin-left:auto;padding-left:16px;font-weight:400;color:var(--soft)}
details.guidance-fold[open]>summary::after,details.numbers-detail[open]>summary::after{content:"Hide"}
.fold-hide{display:block;margin:6px 14px 12px auto;font:600 13px var(--sans);color:var(--ink);background:transparent;border:1px solid var(--hair-2);border-radius:6px;padding:0 14px;min-height:34px;cursor:pointer}
details.guidance-fold>.fold-hide,details.numbers-detail>.fold-hide{margin:6px 14px 12px auto}
ul.guidance-passage{margin:0 0 10px;padding-left:20px}
ul.guidance-passage>li{margin:0 0 6px}
ul.guidance-passage>li.beneath{margin-left:18px;list-style-type:circle}
/* the segment table, each group's label once as a heading over its lines, the lines set in beneath
   it and their figures to the right */
.numbers-segments tr.segment-group th{padding:16px 10px 6px 0;font:600 13.5px var(--sans);letter-spacing:0;text-transform:none;color:var(--ink);border-bottom:1px solid var(--hair-2)}
.numbers-segments tr:not(.segment-group) td:first-child{padding-left:14px}
.numbers-segments tr.segment-heading td{color:var(--soft);font-style:italic}
.numbers-segments td.num,.numbers-segments tr:first-child th:last-child{text-align:right}
/* the entries and the exits, each under its own heading, the zone column one width in both so
   the two tables read as one */
.plan-sub:first-child{margin-top:0}
.tranche-table th:first-child,.exit-table th:first-child{width:11em}
.tranche-table td.num,.exit-table td.num{white-space:nowrap}
.break-even,.sizing{margin:12px 0 0;max-width:70ch}
.proposal-note{font-size:13px;color:var(--soft);margin:0 0 8px}
.moves-table td[data-cause='none'],td.cause[data-cause='none']{color:var(--soft);font-style:italic}
.moves-table td:nth-child(-n+3){white-space:nowrap}
/* the contents, at the head of a name's page: two columns of links, one on a narrow screen */
nav.contents{margin:0 0 24px;padding:16px 20px;border:1px solid var(--hair);border-radius:8px;background:var(--surface)}
nav.contents ol{list-style:none;margin:0;padding:0;columns:2;column-gap:28px;font-size:14px}
nav.contents li{margin:0 0 7px;break-inside:avoid}
nav.contents a{text-decoration:none;color:var(--soft);display:flex;gap:10px;align-items:baseline;min-height:22px}
nav.contents a:hover{color:var(--ink)}
nav.contents .c-n{color:var(--soft);font-variant-numeric:tabular-nums;min-width:1.4em;text-align:right;flex:0 0 auto}
@media (max-width:700px){nav.contents ol{columns:1}}
/* the two cases and the risks, a row to a claim or to a risk, the rows ruled apart as a table's
   are: the cases under each case's label, and what would confirm a risk set in beneath it.
   Neutral ink: the two hues are a level's and nothing else may use them. */
.case{margin:0 0 22px;max-width:78ch}
.case h4{margin:0;padding:0 0 7px;border-bottom:1px solid var(--hair-2);font:600 13px var(--sans);letter-spacing:.06em;color:var(--soft);text-transform:uppercase}
ul.claim-rows,ul.risks{list-style:none;margin:0 0 10px;padding:0;max-width:78ch}
.written-section>ul.claim-rows,.written-section>ul.risks{border-top:1px solid var(--hair-2)}
ul.claim-rows>li,ul.risks>li{padding:10px 0;border-bottom:1px solid var(--hair)}
ul.claim-rows>li:last-child,ul.risks>li:last-child{border-bottom:0}
.written-section ul.claim-rows .prose,.written-section ul.risks .prose{margin:0;max-width:none}
.written-section ul.risks .confirms{margin:6px 0 0;padding-left:12px;border-left:2px solid var(--hair);color:var(--soft);font-size:14px}
/* the risks as a table where every risk states what would confirm it: the risk and its confirmation
   side by side, a risk to a row */
table.risks-table{max-width:120ch}
table.risks-table th:first-child{width:50%}
/* the name page and its file: a reading column a thousand pixels wide, the lead under the masthead, and each region
   ruled down its left by its role, a buy in the support hue, a sale in the resistance hue, caution in amber with the
   word written, and everything else in slate, a written region in plum-grey. A figure that rose or fell is drawn in
   its own hue here and nowhere else, its sign always beside it. */
main .name,.exported .name{max-width:1000px;margin-inline:auto}
/* The stock's one page runs the report's region and the pick's card the page column's width, as every tab does. */
main .stock-page .name{max-width:none}
/* Every chart of the stock's page drawn no wider than its own drawing, so its legend and axes read at the size every other
   chart's do, however wide its card runs. */
.stock-page .fig>svg[data-mark]{max-width:min(100%,640px)}
.stock-page .decision-card{max-width:calc(100vw - 2*var(--gutter) - 24px)}
.exported>h1,.exported>p.exported{max-width:1000px;margin-inline:auto}
.m-ix{font:500 13px var(--sans);color:var(--ink-2)}
.m-price{display:inline-flex;align-items:baseline;gap:8px}
.pill.live{border-color:var(--ink);color:var(--ink);font-weight:700;letter-spacing:.06em}
.pill.closed{color:var(--ink-2);font-weight:700;letter-spacing:.06em}
.pill.new{margin-left:8px;border-color:var(--accent);color:var(--ink);font-size:10.5px;padding:0 6px}
.lead{margin:22px 0 4px}
.lead-line{font:600 24px/1.3 var(--serif);margin:0 0 14px;max-width:62ch}
.lead-tiles{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:12px;margin:0 0 6px}
.lead-tile{background:var(--surface);border:1px solid var(--hair);border-radius:8px;padding:12px 14px;display:flex;flex-direction:column;gap:3px;min-width:0}
.lead-tile .k{font:600 10.5px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--soft)}
.lead-tile .v{font:600 26px/1.15 var(--sans);font-variant-numeric:tabular-nums;color:var(--ink)}
.lead-tile .v.none{font-size:16px;font-weight:500;color:var(--soft)}
.lead-tile .s{font-size:12.5px;line-height:1.4;color:var(--ink-2)}
.range-bar{display:block;margin:4px 0 2px}
.range-bar .rb-track{stroke:var(--s2);stroke-width:4;stroke-linecap:round}
.range-bar .rb-dot{fill:var(--ink);stroke:var(--surface);stroke-width:2}
.lead-tile .v.gain{color:var(--up)} .lead-tile .v.loss{color:var(--down)}
.name .card,.stock-page .card{border-top-width:1px;border-top-color:var(--hair);border-left:4px solid var(--accent)}
.name .card.spined,.stock-page .card.spined{border-left-color:var(--research)}
.name .card.spined.fund,.stock-page .card.spined.fund{border-left-color:var(--s3)}
.name .card[data-role='buy'],.stock-page .card[data-role='buy']{border-left-color:var(--sup)}
.name .card[data-role='caution'],.stock-page .card[data-role='caution']{border-left-color:var(--warn)}
.name .role-word,.stock-page .role-word{display:block;margin:0 0 4px;font:700 10.5px var(--sans);letter-spacing:.12em;text-transform:uppercase;color:var(--warn)}
.name .exit-table td:first-child,.stock-page .exit-table td:first-child{box-shadow:inset 3px 0 0 var(--res);padding-left:10px}
.name .tranche-table td:first-child,.stock-page .tranche-table td:first-child{box-shadow:inset 3px 0 0 var(--sup);padding-left:10px}
.read-fold>summary,.rule-part>summary{cursor:pointer;font:600 14px var(--sans);color:var(--ink);padding:6px 0}
.rule-part{border-top:1px solid var(--hair);padding:4px 0}
.rule-part[open]>summary{margin-bottom:8px}
.technicals{margin-top:6px}
/* tables on the name page: numbers right-aligned in tabular figures, the key row marked, group rows, and bands as pills */
.name td.num,.name th.num,.stock-page td.num,.stock-page th.num{text-align:right;font-variant-numeric:tabular-nums}
.stock-page th.r,.stock-page .exit-table th:first-child,.stock-page .tranche-table th:first-child{text-align:right}
.name tr.key-row td,.stock-page tr.key-row td{background:var(--plot);font-weight:600}
.name tr.group-row td,.stock-page tr.group-row td{font:600 11px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--soft);background:var(--page)}
.band-pill{border-width:1.5px}
.band-pill.sup{background:var(--sup-fill);border-color:var(--sup);color:var(--sup-ink)}
.band-pill.res{background:var(--res-fill);border-color:var(--res);color:var(--res-ink)}
/* two columns read side by side: what is working beside what is not, and what would turn it up beside what would make it worse */
.two-col{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:14px}
.two-col>div{border:1px solid var(--hair);border-radius:8px;padding:12px 14px;background:var(--surface)}
.name .two-col>.col-up,.stock-page .two-col>.col-up{border-top:3px solid var(--up)}
.name .two-col>.col-down,.stock-page .two-col>.col-down{border-top:3px solid var(--down)}
.two-col h4{margin:0 0 6px;font:600 12px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--soft)}
/* the quarter's, the margins', the analysts', the dividend's and the valuation's pictures: one axis each, a row above
   naming each series, a change by its sign in the rise or the fall hue, and every other series a step of one neutral */
.m-gridline{stroke:var(--hair);stroke-width:.6}
.mark-short{font-size:13px;color:var(--ink-2);margin:6px 0}
.written-part{margin-top:14px;padding-top:6px;border-top:1px solid var(--hair)}
.segments-raw>summary,.margins-table>summary{cursor:pointer;font:600 13.5px var(--sans);color:var(--ink);padding:6px 0}
.analyst-target,.valuation-line{font-size:14px;color:var(--ink-2);margin:10px 0}
.name .gb-rev-up,.stock-page .gb-rev-up{fill:var(--up)} .name .gb-rev-down,.stock-page .gb-rev-down{fill:var(--down)}
.name .gb-eps-up,.stock-page .gb-eps-up{fill:var(--up-fill);stroke:var(--up);stroke-width:1.5} .name .gb-eps-down,.stock-page .gb-eps-down{fill:var(--down-fill);stroke:var(--down);stroke-width:1.5}
.gb-rev.lg-swatch{fill:var(--ink-2)} .gb-eps.lg-swatch{fill:none;stroke:var(--ink-2);stroke-width:1.5}
.ml-gross,.ml-operating,.ml-net,.et-0,.et-1,.yl-yield,.yl-ten,.mb-line{fill:none;stroke-linejoin:round;stroke-width:2}
.ml-gross{stroke:var(--s3)} .ml-operating{stroke:var(--ink-2)} .ml-net{stroke:var(--ink)}
.ml-gross-dot,.lg-swatch.ml-gross{fill:var(--s3);stroke:none} .ml-operating-dot,.lg-swatch.ml-operating{fill:var(--ink-2);stroke:none} .ml-net-dot,.lg-swatch.ml-net{fill:var(--ink);stroke:none}
.sb-bar{fill:var(--s3)} .sb-change{font-size:11px;font-weight:600}
.et-0{stroke:var(--ink)} .et-1{stroke:var(--s3)} .et-0-dot,.lg-swatch.et-0{fill:var(--ink);stroke:none} .et-1-dot,.lg-swatch.et-1{fill:var(--s3);stroke:none}
.name .rt-strong-buy,.stock-page .rt-strong-buy{fill:var(--up)} .name .rt-buy,.stock-page .rt-buy{fill:var(--up);fill-opacity:.5} .rt-hold{fill:var(--s2)} .name .rt-sell,.stock-page .rt-sell{fill:var(--down);fill-opacity:.5} .name .rt-strong-sell,.stock-page .rt-strong-sell{fill:var(--down)}
.m-dash{fill:none;stroke:var(--dash-ink);stroke-width:1.3;stroke-dasharray:4 3}
.name .db-raised,.stock-page .db-raised{fill:var(--up)} .name .db-cut,.stock-page .db-cut{fill:var(--down)} .db-level{fill:var(--s3)} .db-partial{fill-opacity:.55}
.yl-yield{stroke:var(--ink)} .yl-ten{stroke:var(--s3)} .yl-yield-dot,.lg-swatch.yl-yield{fill:var(--ink);stroke:none} .yl-ten-dot,.lg-swatch.yl-ten{fill:var(--s3);stroke:none}
.mb-band,.lg-swatch.mb-band{fill:var(--s1)} .mb-line{stroke:var(--ink-2);stroke-width:1.6} .mb-dot,.lg-swatch.mb-line{fill:var(--ink-2);stroke:none} .mb-night,.lg-swatch.mb-night{fill:var(--ink)}
.pd-dot{fill:var(--s3)} .pd-own{fill:var(--ink);stroke:var(--surface);stroke-width:2} .pd-median{stroke:var(--soft);stroke-width:1.5}
/* the reactions against the typical earnings move, the long view, the ladder figure, the tranches' reward to risk and the
   chart's report and ex-dividend tags: a move by its sign in the rise or the fall hue, the plan's buys and sells in the
   level hues, and every other series a step of one neutral */
.name .rr-up,.stock-page .rr-up{fill:var(--up)} .name .rr-down,.stock-page .rr-down{fill:var(--down)} .rr-move.lg-swatch{fill:var(--ink-2)}
.rr-range,.lg-swatch.rr-range{fill:var(--s1)} .rr-past{stroke:var(--ink);stroke-width:1.2}
.lv-close{fill:none;stroke:var(--ink);stroke-width:1.6;stroke-linejoin:round} .lg-swatch.lv-close,.lv-dot{fill:var(--ink);stroke:none}
.lv-sup{fill:var(--sup-fill);stroke:var(--sup);stroke-width:1} .lv-res{fill:var(--res-fill);stroke:var(--res);stroke-width:1} .lv-rule{fill:var(--ink-2)}
.lf-head{font-size:11.5px;font-weight:700;letter-spacing:.08em;text-transform:uppercase} .lf-sell{fill:var(--res-ink)} .lf-buy{fill:var(--sup-ink)}
.lf-pill.lf-sup{fill:var(--sup-fill);stroke:var(--sup)} .lf-pill.lf-res{fill:var(--res-fill);stroke:var(--res)}
.lf-pill-t{font-size:11px;font-weight:600} .lf-sup .lf-pill-t{fill:var(--sup-ink)} .lf-res .lf-pill-t{fill:var(--res-ink)} .lf-use{font-weight:600}
.rk-bar{fill:var(--s3)} .rk-bar.rk-under{fill:var(--s2)} .rk-one{stroke:var(--soft);stroke-width:1.2;stroke-dasharray:4 3}
.ev-tag{fill:var(--surface);stroke:var(--ink-2);stroke-width:1} .ev-tag-t{font-size:9px;font-weight:700;fill:var(--ink)}
.typical-move,.long-view-basis,.long-view-levels,.plan-trail,.labels-cover,.moves-kept,.reactions-kept,.news-shown,.sb-news-size,.shares-sum{font-size:13.5px;color:var(--ink-2);margin:8px 0}
/* the calendar's timeline, the risks' two columns and the sources: results in ink, an ex-dividend date a neutral step,
   drawn hollow where estimated, and the Fed's and the CPI's dates in the caution hue */
.ct-dot{stroke:var(--surface);stroke-width:2} .ct-results{fill:var(--ink)} .ct-ex-dividend{fill:var(--s3)} .name .ct-fomc,.name .ct-cpi,.stock-page .ct-fomc,.stock-page .ct-cpi{fill:var(--warn)}
.ct-ex-dividend.ct-estimated{fill:var(--surface);stroke:var(--s3);stroke-width:2}
.calendar-past,.computed-line{font-size:13.5px;color:var(--ink-2);margin:8px 0}
.risk-cols .computed-line{font-weight:600;color:var(--ink)}
.moves-table td.cause-source{font-size:12.5px;color:var(--ink-2)}
@media (max-width:700px){ .lead-tiles{grid-template-columns:repeat(2,minmax(0,1fr))} .two-col{grid-template-columns:1fr} .lead-line{font-size:20px} }
table.risks-table td{vertical-align:top;padding-top:10px;padding-bottom:10px}
.written-section table.risks-table .prose{margin:0;max-width:none;font-size:14.5px}
nav.walk{display:grid;grid-template-columns:1fr auto 1fr;gap:12px;align-items:center;margin-top:24px;padding-top:16px;border-top:1px solid var(--ink)}
nav.walk a{text-decoration:none;display:flex;flex-direction:column;min-height:44px;justify-content:center;font:600 16px var(--serif)}
nav.walk a::before{font:12px var(--sans);color:var(--soft);letter-spacing:.08em;text-transform:uppercase}
nav.walk a[rel='prev']::before{content:"Previous on the list"}
nav.walk a[rel='next']{text-align:right;align-items:flex-end}
nav.walk a[rel='next']::before{content:"Next on the list"}
nav.walk .mid{font-size:12.5px;color:var(--soft);text-align:center}

/* history */
.history-table td.n{text-align:right;white-space:nowrap;font-variant-numeric:tabular-nums}
.history-table th.r{text-align:right}
.history-table .on{color:var(--soft);font-size:12px}
.history-table tr.cls td{font-weight:700;border-top:1px solid var(--hair-2)}
.history-table td.kind{padding-left:18px;color:var(--ink-2)}
.history-table td.says{font-size:13px;color:var(--ink-2)}
.history-table .lower{display:block;color:var(--soft);font-size:12px;white-space:normal}
.history h3.long-index{font-size:15px;margin:14px 0 6px}
.history p.named{color:var(--ink-2);font-size:13.5px}
.history details summary,.history p.read{cursor:pointer;color:var(--ink-2);font-size:13.5px}

/* the AI stock picker: its scoreboard's tiles, its chart of the four accounts with the random accounts' band, its pick cards and
   where it looked, every colour from the palette so both themes read it */
.judge-tiles{display:flex;flex-wrap:wrap;gap:10px;margin:0 0 10px}
.judge-tiles .tile{flex:1 1 150px;background:var(--plot);border:1px solid var(--hair);border-radius:6px;padding:8px 10px;font-size:13.5px;color:var(--ink-2)}
.judge-tiles .tile b{display:block;font-size:20px;color:var(--ink)}
.judge-tiles .tile span{display:block;font-size:12px;color:var(--soft)}
.judge-verdict{font-size:14px}
.judge-beside{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:0 18px;align-items:start}
@media (max-width:1000px){.judge-beside{grid-template-columns:minmax(0,1fr)}}
.judge-chart{width:100%;height:220px;background:var(--plot);border:1px solid var(--hair);border-radius:6px}
.judge-band{fill:var(--hair);opacity:.45}
.judge-zero{stroke:var(--hair-2);stroke-width:1}
.judge-line{fill:none;stroke-width:2;vector-effect:non-scaling-stroke}
.judge-line-0{stroke:var(--research)}
.judge-line-1{stroke:var(--accent)}
.judge-line-2{stroke:var(--soft);stroke-dasharray:5 4}
.judge-line-3{stroke:var(--sup)}
.judge-key{list-style:none;display:flex;flex-wrap:wrap;gap:6px 16px;padding:0;margin:8px 0 0;font-size:13px;color:var(--ink-2)}
.judge-key li::before{content:"";display:inline-block;width:14px;height:3px;margin-right:6px;vertical-align:middle;background:var(--soft)}
.judge-key .judge-key-0::before{background:var(--research)}
.judge-key .judge-key-1::before{background:var(--accent)}
.judge-key .judge-key-2::before{background:linear-gradient(90deg,var(--soft) 5px,transparent 5px 9px,var(--soft) 9px)}
.judge-key .judge-key-3::before{background:var(--sup)}
.home-idea.judge-card{border-left:4px solid var(--research)}
.judge-card .home-ticker a{color:var(--ink);text-decoration:none}
.ai-tag{display:inline-flex;align-items:center;gap:6px;font:600 12px var(--sans);border-radius:999px;padding:2px 10px;color:var(--research-ink);border:1px solid var(--research)}
.ai-note{display:inline-flex;font-size:12px;border-radius:999px;padding:2px 10px;border:1px solid var(--hair-2);color:var(--ink-2)}
.facts-h{font:600 11.5px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--soft);margin:10px 0 2px}
.ai-quote{margin:6px 0 4px;padding:8px 12px;border-left:3px solid var(--research);background:var(--surface);font-size:14.5px;color:var(--ink)}
.ai-quote small{display:block;color:var(--soft);font-size:12px;margin-top:2px}
.lm-h{margin:18px 0 6px;font-size:16px;color:var(--ink)}
.lm-p{margin:0 0 10px;font-size:14.5px;color:var(--ink-2);max-width:820px}
.pm-asks{margin:6px 0 0 18px;padding:0;font-size:14.5px}
.pm-asks li{margin:4px 0}
.pm-asks .on{display:block;font-size:13px;color:var(--soft)}
.pm-sum{margin:0 0 12px}
.pm-sum summary{cursor:pointer;font-weight:600;font-size:14.5px}
.lm-small{margin:8px 0 0;font-size:13px;color:var(--soft);max-width:820px}
.lm-table{width:100%;border-collapse:collapse;font-size:14px}
.lm-table th{text-align:left;font:600 12px var(--sans);color:var(--soft);padding:6px 8px;border-bottom:1px solid var(--hair-2);vertical-align:bottom}
.lm-table td{padding:8px;border-top:1px solid var(--hair);vertical-align:top;color:var(--ink)}
.lm-table .r{text-align:right}
.lm-table .num{font-variant-numeric:tabular-nums;white-space:nowrap}
.lm-narrow{max-width:640px}
.notebook-table .idea-line,.survivors-table .idea-line{display:block;margin-top:4px;font:12.5px ui-monospace,Consolas,monospace;color:var(--soft);overflow-wrap:anywhere}
.idea-box .idea-press{display:grid;gap:8px;max-width:640px;margin:0 0 8px}
.idea-box .idea-press label{font-weight:600}
.idea-box .idea-press textarea{width:100%;box-sizing:border-box;font:inherit;padding:8px;border:1px solid var(--hair);border-radius:6px;background:var(--surface);color:var(--ink)}
.idea-box .idea-press button{justify-self:start}
.idea-box-ideas{margin:12px 0 0;padding-left:22px}
.idea-box-ideas li{margin:0 0 14px}
.idea-box-ideas .idea-words{margin:2px 0 4px;font-weight:600}
.idea-box-ideas .idea-line{display:block;margin:4px 0 8px;font:12.5px ui-monospace,Consolas,monospace;color:var(--soft);overflow-wrap:anywhere}
.idea-box-ideas .idea-press{margin:0}
.lm-refused{margin:0 0 12px;padding:8px 12px;border:1px solid var(--warn);background:var(--warn-fill);border-radius:6px;font-size:14px;color:var(--ink)}
.lm-case{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,420px),1fr));gap:14px}
.lm-case > div{border:1px solid var(--hair);border-radius:8px;padding:10px 12px;background:var(--surface)}
.lm-case > .lm-wide{grid-column:1/-1}
.lm-case h4{margin:0 0 6px;font-size:14.5px;color:var(--ink)}
.lm-case p{margin:0 0 8px;font-size:14.5px;color:var(--ink)}
.lm-buttons{display:flex;flex-wrap:wrap;gap:10px;margin:12px 0 4px}
.lm-buttons button[disabled]{opacity:.55;cursor:not-allowed}
@media (max-width:600px){
 .tbl-wrap .lm-table{min-width:0}
 .lm-table thead{display:none}
 .lm-table,.lm-table tbody,.lm-table tr,.lm-table td{display:block;width:auto}
 .lm-table tr{border-top:1px solid var(--hair-2);padding:8px 0}
 .lm-table td{border:0;padding:3px 0}
 .lm-table td[data-h]::before{content:attr(data-h);display:block;font:600 11px var(--sans);letter-spacing:.06em;text-transform:uppercase;color:var(--soft)}
 .lm-table .r{text-align:left}
 .lm-table .num{white-space:normal}
}
/* a pick's card: its place, what it saw, and two tabs chosen by radio inputs, each fact in a table of aligned columns with
   its tenth among its index's stocks as ten cells, the plan as one ladder, and tonight's cards one at a time in a carousel
   whose chips and arrows are labels of its radio inputs; a phone drops the comparison column and keeps the bar */
.judge-ideas{display:grid;grid-template-columns:minmax(0,1fr);gap:12px;margin-top:6px}
.judge-rank{font:600 12px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--soft);margin:0 0 2px}
.judge-saw{margin:0;font-size:13.5px;color:var(--soft)}
.judge-card>.judge-tab,.judge-car>.judge-slide{position:absolute;opacity:0;width:0;height:0;pointer-events:none}
.judge-tabs{display:flex;flex-wrap:wrap;gap:6px;padding-bottom:8px;border-bottom:1px solid var(--hair-2)}
.judge-tabs label{font:600 13.5px var(--sans);border:1px solid var(--hair-2);background:var(--surface);color:var(--ink);border-radius:999px;padding:5px 12px;cursor:pointer}
.judge-tab[value=why]:checked~.judge-tabs label[data-tab=why],.judge-tab[value=plan]:checked~.judge-tabs label[data-tab=plan]{background:var(--ink);color:var(--surface);border-color:var(--ink)}
.judge-tab[value=why]:focus-visible~.judge-tabs label[data-tab=why],.judge-tab[value=plan]:focus-visible~.judge-tabs label[data-tab=plan]{outline:2px solid var(--research);outline-offset:2px}
.judge-tab[value=why]:checked~.judge-panel[data-tab=plan],.judge-tab[value=plan]:checked~.judge-panel[data-tab=why]{display:none}
.judge-facts{width:100%;border-collapse:collapse;table-layout:fixed;font-size:14px;margin:2px 0 4px}
.judge-facts col.l{width:42%} .judge-facts col.v{width:20%} .judge-facts col.b{width:128px}
.judge-facts td{padding:7px 6px;border-top:1px solid var(--hair);vertical-align:top;overflow-wrap:anywhere}
.judge-facts td.v{text-align:right;font-weight:600;font-variant-numeric:tabular-nums}
.judge-facts td.c{color:var(--soft);font-size:12.5px}
.judge-facts tr.why td{background:color-mix(in srgb,var(--research) 10%,transparent)} .judge-facts tr.why td.l{font-weight:600}
.tenth{display:flex;gap:2px;align-items:center;height:14px;margin-top:2px}
.tenth i{flex:1;height:10px;border-radius:2px;background:color-mix(in srgb,var(--ink) 16%,transparent)}
.tenth i.on{height:14px;background:var(--research)}
.tenth-cap{margin:2px 0 0;font-size:11.5px;color:var(--soft)}
.judge-panel .grp{font:600 12px var(--sans);color:var(--ink-2);margin:12px 0 2px}
/* From 24.33 the picker's own rules: each version a row that unfolds into five tabs, radio inputs and their labels */
.own-rules{list-style:none;margin:8px 0 0;padding:0;display:grid;gap:8px}
.own-rule>details{border:1px solid var(--hair-2);border-radius:8px;padding:8px 12px;background:var(--surface)}
.own-rule summary{cursor:pointer;display:flex;flex-wrap:wrap;gap:2px 10px;align-items:baseline;min-width:0}
.own-rule-h{font:600 14px var(--sans)} .own-rule-w{font-size:13.5px;color:var(--soft);overflow-wrap:anywhere;min-width:0}
.rule-tabs-box{margin-top:10px}
.rule-tabs-box>.rule-tab{position:absolute;opacity:0;width:0;height:0;pointer-events:none}
.rule-panel{display:none;padding-top:8px;font-size:14px;overflow-wrap:anywhere}
.rule-tab[value=choose]:checked~.rule-panel[data-tab=choose],.rule-tab[value=why]:checked~.rule-panel[data-tab=why],.rule-tab[value=did]:checked~.rule-panel[data-tab=did],.rule-tab[value=examples]:checked~.rule-panel[data-tab=examples],.rule-tab[value=changed]:checked~.rule-panel[data-tab=changed]{display:block}
.rule-tab[value=choose]:checked~.rule-tabs label[data-tab=choose],.rule-tab[value=why]:checked~.rule-tabs label[data-tab=why],.rule-tab[value=did]:checked~.rule-tabs label[data-tab=did],.rule-tab[value=examples]:checked~.rule-tabs label[data-tab=examples],.rule-tab[value=changed]:checked~.rule-tabs label[data-tab=changed]{background:var(--ink);color:var(--surface);border-color:var(--ink)}
.rule-line code{font-size:12.5px;overflow-wrap:anywhere;white-space:normal}
.stock-tabs{margin-top:12px}
.stock-tabs>.sp-tab{position:absolute;opacity:0;width:0;height:0;pointer-events:none}
.sp-tabs{display:flex;flex-wrap:wrap;gap:6px;margin:0 0 12px;border-bottom:1px solid var(--hair-2);padding-bottom:8px}
.sp-tabs label{cursor:pointer;font:600 13.5px var(--sans);padding:6px 12px;border:1px solid var(--hair-2);border-radius:999px;color:var(--ink-2);background:var(--surface)}
.sp-panel{display:none}
.sp-tab[value=plans]:focus-visible~.sp-tabs label[data-tab=plans],.sp-tab[value=chart]:focus-visible~.sp-tabs label[data-tab=chart],.sp-tab[value=business]:focus-visible~.sp-tabs label[data-tab=business],.sp-tab[value=analysts]:focus-visible~.sp-tabs label[data-tab=analysts],.sp-tab[value=value]:focus-visible~.sp-tabs label[data-tab=value],.sp-tab[value=news]:focus-visible~.sp-tabs label[data-tab=news]{outline:2px solid var(--research);outline-offset:2px}
.sp-tab[value=plans]:checked~.sp-panel[data-tab=plans],.sp-tab[value=chart]:checked~.sp-panel[data-tab=chart],.sp-tab[value=business]:checked~.sp-panel[data-tab=business],.sp-tab[value=analysts]:checked~.sp-panel[data-tab=analysts],.sp-tab[value=value]:checked~.sp-panel[data-tab=value],.sp-tab[value=news]:checked~.sp-panel[data-tab=news]{display:block}
.sp-tab[value=plans]:checked~.sp-tabs label[data-tab=plans],.sp-tab[value=chart]:checked~.sp-tabs label[data-tab=chart],.sp-tab[value=business]:checked~.sp-tabs label[data-tab=business],.sp-tab[value=analysts]:checked~.sp-tabs label[data-tab=analysts],.sp-tab[value=value]:checked~.sp-tabs label[data-tab=value],.sp-tab[value=news]:checked~.sp-tabs label[data-tab=news]{background:var(--ink);color:var(--surface);border-color:var(--ink)}.rule-did{width:100%;border-collapse:collapse;font-size:13.5px} .rule-did th,.rule-did td{padding:6px;border-top:1px solid var(--hair);text-align:left;vertical-align:top} .rule-did td.num{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}
.judge-rule{margin:4px 0 0;font-size:13.5px;color:var(--ink-2)}
details.all-facts{margin:10px 0 4px} details.all-facts summary{cursor:pointer;font-weight:600;font-size:14px}
.judge-ladder{border:1px solid var(--hair-2);border-radius:8px;padding:6px 12px;background:var(--page)}
.lad-row{display:grid;grid-template-columns:auto minmax(0,1fr) auto;gap:2px 10px;align-items:center;padding:7px 0;border-bottom:1px solid var(--hair);font-size:14px}
.lad-row b{font-variant-numeric:tabular-nums} .lad-row .stop{color:var(--down)} .lad-row .aim{color:var(--sup-ink)}
.lad-row .sale-note{grid-column:2 / -1;font-size:12.5px;color:var(--soft)} .lad-row .judge-case{display:block} .lad-row .judge-close{font-weight:400;font-size:12.5px;color:var(--soft)}
.lad-row .dot{width:10px;height:10px;border-radius:50%;background:var(--hair-2)} .lad-row .dot.tp{background:var(--up)} .lad-row .dot.lc{background:var(--ink-2)} .lad-row .dot.sl{background:var(--down)}
.judge-rr{display:flex;flex-direction:column;gap:4px;padding:8px 0 4px}
.count-line{margin:0;font-size:15px;color:var(--ink)} .count-note{margin:2px 0 10px;font-size:13px;color:var(--soft)}
.car-head{display:flex;flex-wrap:wrap;justify-content:space-between;align-items:center;gap:10px;margin:6px 0 10px}
.car-chips{display:flex;flex-wrap:wrap;gap:6px}
.car-chip{font:600 13px var(--sans);border:1px solid var(--hair-2);background:var(--surface);color:var(--ink);border-radius:999px;padding:5px 12px;cursor:pointer}
.car-chip span{font-weight:400;color:var(--soft);margin-left:6px} .car-chip.skip{border-style:dashed}
.car-nav{display:none;gap:8px;align-items:center;font-size:13px;color:var(--soft)}
.car-nav label{display:inline-flex;align-items:center;justify-content:center;width:36px;height:36px;border-radius:50%;border:1px solid var(--hair-2);background:var(--surface);color:var(--ink);font:600 16px var(--sans);cursor:pointer}
.judge-slides>.judge-card{display:none}
.judge-slide:nth-of-type(1):checked~.judge-slides>.judge-card:nth-child(1),.judge-slide:nth-of-type(2):checked~.judge-slides>.judge-card:nth-child(2),.judge-slide:nth-of-type(3):checked~.judge-slides>.judge-card:nth-child(3),.judge-slide:nth-of-type(4):checked~.judge-slides>.judge-card:nth-child(4),.judge-slide:nth-of-type(5):checked~.judge-slides>.judge-card:nth-child(5){display:flex}
.judge-slide:nth-of-type(1):checked~.car-head .car-navs>.car-nav:nth-child(1),.judge-slide:nth-of-type(2):checked~.car-head .car-navs>.car-nav:nth-child(2),.judge-slide:nth-of-type(3):checked~.car-head .car-navs>.car-nav:nth-child(3),.judge-slide:nth-of-type(4):checked~.car-head .car-navs>.car-nav:nth-child(4),.judge-slide:nth-of-type(5):checked~.car-head .car-navs>.car-nav:nth-child(5){display:flex}
.judge-slide:nth-of-type(1):checked~.car-head .car-chips>.car-chip:nth-child(1),.judge-slide:nth-of-type(2):checked~.car-head .car-chips>.car-chip:nth-child(2),.judge-slide:nth-of-type(3):checked~.car-head .car-chips>.car-chip:nth-child(3),.judge-slide:nth-of-type(4):checked~.car-head .car-chips>.car-chip:nth-child(4),.judge-slide:nth-of-type(5):checked~.car-head .car-chips>.car-chip:nth-child(5){background:color-mix(in srgb,var(--research) 14%,transparent);border-color:var(--research)}
/* Reached today: a small light the height of the capitals beside it, green, amber or dark, with a slight shine and nothing outside its own edge, brightening a few seconds when first lit */
.lamp{--c1:#b8ffbf;--c2:#22c55e;--c3:#0b5d2a;--rim:rgba(0,0,0,.3);position:relative;display:inline-block;width:var(--d,11px);height:var(--d,11px);border-radius:50%;flex:none;vertical-align:middle;background:radial-gradient(circle at 50% 38%,var(--c1) 0%,var(--c2) 45%,var(--c3) 100%);box-shadow:inset 0 0 0 1px var(--rim)}
.lamp::before{content:"";position:absolute;left:24%;top:12%;width:52%;height:34%;border-radius:50%;background:linear-gradient(rgba(255,255,255,.7),rgba(255,255,255,0))}
.lamp.amber{--c1:#ffe6a8;--c2:#f59e0b;--c3:#7a4a05}
.lamp.off{--c1:#5b636c;--c2:#353b42;--c3:#1d2126;--rim:#8a9098}
.lamp.pulse{animation:lamp-lit 1.6s ease-in-out 3}
@keyframes lamp-lit{50%{filter:brightness(1.35)}}
@media (prefers-reduced-motion:reduce){.lamp.pulse{animation:none}}
.reached{max-width:var(--column);margin:0 auto}
.reached .rt-h{margin:18px 0 4px}
.rt-status{display:flex;align-items:center;gap:10px;font-size:13px;color:var(--ink-2);margin:0 0 18px}
.rt-none{margin:12px 0 18px;color:var(--ink-2)}
.reached .grp{display:block;background:var(--surface);border:1px solid var(--up);border-radius:12px;overflow:hidden;margin-bottom:16px}
.reached .grp.warnline{border-color:var(--wait)}
.reached .grp.quiet{border-color:var(--hair)}
.reached .gh{display:grid;grid-template-columns:auto minmax(0,1fr) auto;gap:14px;align-items:center;padding:12px 16px;background:var(--up-fill)}
.reached .grp.warnline .gh{background:var(--wait-fill)}
.reached .grp.quiet .gh{background:transparent;cursor:pointer;list-style:none}
.reached .grp.quiet .gh::-webkit-details-marker{display:none}
.reached .gh b{display:block;font-size:16px;line-height:1.6}
.reached .gh .lamp{align-self:start;margin-top:calc((16px*1.6 - var(--d))/2)}
.reached .rt td:first-child::before{content:"";display:block;width:18px}
.reached .rt td b .lamp{position:absolute;left:-46px;top:50%;transform:translateY(-50%)}
.reached .gh span{font-size:12.5px;color:var(--ink-2)}
.reached .gh em{font-style:normal;font:700 13px var(--sans);border:1px solid var(--hair);border-radius:999px;padding:2px 10px;white-space:nowrap}
.reached .rt{width:100%;border-collapse:collapse;font-size:14px}
.reached .rt th,.reached .rt td{padding:10px 14px;border-top:1px solid var(--hair);text-align:left;vertical-align:middle}
.reached .rt th{font-size:12px;color:var(--ink-2);font-weight:600}
.reached .rt td b{display:block;position:relative}
.reached .rt td small{display:block;color:var(--ink-2);font-size:12px}
.reached .rt td small.rt-at-phone{display:none}
.reached .rt a{text-decoration:underline;color:var(--ink)}
.reached .rt tr.rt-news{border-top:0;padding-top:0}
.reached .rt tr.rt-news td{border-top:0;padding-top:0}
/* what the news before an order found, in one line wherever the order is drawn */
.order-news{margin:0;font-size:13px;line-height:1.5;color:var(--ink-2);overflow-wrap:anywhere}
.order-news[data-news='held']{color:var(--ink)}
.home-reached{display:flex;align-items:center;gap:8px;margin:8px 0 0;font-size:14px;color:var(--ink-2)}
.home-reached a{font-weight:600}
@media (max-width:700px){.reached .rt,.reached .rt tbody{display:block}.reached .rt thead{display:none}.reached .rt tr{display:grid;grid-template-columns:26px minmax(0,1fr);gap:3px 8px;padding:12px;border-top:1px solid var(--hair)}.reached .rt td{display:block;grid-column:2;padding:0;border:0}.reached .rt td:first-child{grid-column:1;grid-row:1}.reached .grp:not(.quiet) .rt td:nth-child(5){display:none}.reached .rt td b .lamp{left:-34px}.reached .rt td[data-filled]:not([data-filled='none']):not([data-fill-words])::before{content:'Order filled at '}.reached .grp:not(.quiet) .rt td:nth-child(6)::before{content:'Seen by '}.reached .rt td small.rt-at-phone{display:block}}
/* the one line on Tonight and Paper trading to the AI stock picker's own pages */
.picker-line{max-width:var(--column);margin:12px auto 0;padding:10px 14px;border:1px solid var(--hair);border-top:3px solid var(--research);border-radius:8px;background:var(--surface);font-size:14px;color:var(--ink-2);box-sizing:border-box}
.picker-line a{font-weight:600}
.odds{border:1px solid var(--hair);border-radius:8px;padding:10px 12px;margin:10px 0 0;background:var(--panel);display:flex;flex-direction:column;gap:7px;container-type:inline-size;min-width:0}
.odds .oh{font:600 11.5px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--soft)}
.odds .glance{display:flex;flex-direction:column;gap:6px}
.odds .glance>div{display:grid;grid-template-columns:170px minmax(0,1fr);gap:8px;align-items:center;font-size:12.5px;color:var(--ink-2)}
.odds .glance>div>*{min-width:0}
.odds .mbar{display:flex;min-height:18px;border-radius:4px;overflow:hidden;border:1px solid var(--hair)}
.odds .mbar .bw{background:var(--up-fill)}
.odds .mbar .bt{background:var(--hair-2)}
.odds .mbar .bl{background:var(--down-fill)}
.odds .mbar.soft{opacity:.7}
.odds .mbar-none{font-size:12.5px;color:var(--soft)}
.odds .vsub{margin:0;font-size:13px;color:var(--soft)}
.odds .exp{margin:0;font-size:13.5px}
small.dist{display:block;font-size:11.5px;color:var(--soft);font-weight:400}
.odds .rnote{margin:0;font-size:12px;line-height:1.45;color:var(--ink-2)}
b.probable-none,dd.probable-none{font-weight:500;color:var(--soft)}
.home-prices div:has(>small.dist){flex-wrap:wrap;row-gap:0}.home-prices div>small.dist{flex-basis:100%;text-align:right}
.home-prices div:has(>.aim-from){flex-wrap:wrap;row-gap:0}.home-prices div>.aim-from{flex-basis:100%}
.home-prices b.probable-none{flex:1 1 9em;text-align:right;font-size:13px}
.pp-plan dd.probable-none{font:600 15px/1.35 var(--sans)}
.lad-row small.dist{grid-column:2 / -1}.lad-row b.probable-none{grid-column:2 / -1;justify-self:start;font-size:13px}
.odds .mcap{display:block;font-size:12px}
.odds .mcap .bw{color:var(--up)}
.odds .mcap .bl{color:var(--down)}
@container (max-width:520px){.odds .glance>div{grid-template-columns:minmax(0,1fr);gap:3px}}
.judge-trades .ap-title,.picker-learns .ap-title{display:flex;justify-content:space-between;gap:16px;flex-wrap:wrap;align-items:flex-end;margin:16px 0 14px}
.judge-trades h1,.picker-learns h1{font:700 26px/1.2 var(--sans);margin:2px 0 0} .judge-trades .card h2,.picker-learns .card h2{font:700 19px/1.3 var(--sans);margin:0}
.picker-learns .card{margin-bottom:14px;border-top-color:var(--research)}
/* what the picker learns: how the four parts connect, the readings' shares as bars and a grid of two readings' fifths */
.ap-flow{display:flex;gap:8px;align-items:stretch;flex-wrap:wrap;margin:0 0 14px}
.ap-flow .fl{flex:1 1 200px;background:var(--surface);border:1px solid var(--hair);border-top:3px solid var(--hair-2);border-radius:8px;padding:10px 14px;font-size:13px;display:flex;flex-direction:column;gap:3px}
.ap-flow .fl b{font-size:14px} .ap-flow i{align-self:center;font-style:normal;color:var(--soft)}
.ap-flow .p{border-top-color:var(--fam-quality)} .ap-flow .a,.ap-flow .j{border-top-color:var(--research)} .ap-flow .c{border-top-color:var(--up)}
.imp{display:grid;gap:6px}
.imp div{display:grid;grid-template-columns:minmax(0,300px) 1fr 56px;gap:10px;align-items:center;font-size:13.5px}
.imp i{height:10px;background:var(--fam-quality);border-radius:3px;display:block}
.imp b{text-align:right}
.grid5{display:grid;grid-template-columns:110px repeat(5,minmax(0,1fr));gap:4px;font-size:13px}
.grid5 .gh{font:600 11.5px var(--sans);color:var(--soft);text-align:center;padding:4px}
.grid5 .rh{font:600 12px var(--sans);color:var(--soft);align-self:center}
.grid5 .c{border-radius:6px;padding:8px 4px;text-align:center;font-weight:700;border:1px solid var(--hair);min-width:0}
.grid5 .c small{display:block;font-weight:400;color:var(--soft);font-size:11px}
.grid5 .s1{background:color-mix(in srgb,var(--down) 32%,var(--surface))} .grid5 .s2{background:color-mix(in srgb,var(--down) 14%,var(--surface))}
.grid5 .s3{background:var(--surface)}
.grid5 .s4{background:color-mix(in srgb,var(--up) 14%,var(--surface))} .grid5 .s5{background:color-mix(in srgb,var(--up) 32%,var(--surface))}
.picker-rules{margin:0;padding-left:22px} .picker-rules li{margin:0 0 12px} .picker-rules p{margin:0 0 3px}
.picker-rules .pr-words{font-weight:600;color:var(--ink)} .picker-rules .pr-found,.picker-rules .pr-test{font-size:13.5px;color:var(--ink-2)}
.picker-rules .pr-timing{display:inline-block;font:600 12.5px var(--sans);color:var(--ink);background:var(--warn-fill);border-radius:4px;padding:1px 7px}
.ap-tiles .fit-said{margin:2px 0;font:600 15px/1.35 var(--sans);color:var(--ink)}
.ap-night .chips i.both{border:2px solid var(--research);padding:0 7px}
.ap-night .chips.beside em{font:600 11px var(--sans);font-style:normal;letter-spacing:.06em;text-transform:uppercase;color:var(--soft);align-self:center}
.ap-night .chips .none{font-size:12.5px;color:var(--soft)}
.partner-pick{padding:10px 0;border-top:1px solid var(--hair)} .partner-pick:first-child{border-top:0}
.partner-pick p{margin:0 0 5px} .partner-pick .lbl{font:600 11px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--soft)}
.judge-line-4{stroke:var(--fam-quality)} .judge-key .judge-key-4::before{background:var(--fam-quality)}
.ap-ver{display:flex;gap:6px;flex-wrap:wrap}
.ap-ver a{font:600 13px var(--sans);border:1px solid var(--hair-2);background:var(--surface);color:var(--ink);border-radius:999px;padding:5px 12px;text-decoration:none}
.ap-ver a.on{border:2px solid var(--research);padding:4px 11px}
.ap-tiles{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:10px;margin-bottom:14px}
.ap-tiles .t{background:var(--surface);border:1px solid var(--hair);border-top:3px solid var(--research);border-radius:8px;padding:12px 14px;display:flex;flex-direction:column;gap:3px;min-width:0}
.ap-tiles .k{font:600 11px var(--sans);letter-spacing:.1em;text-transform:uppercase;color:var(--soft)}
.ap-tiles b{font:700 20px var(--sans)} .ap-tiles .s{font-size:12.5px;color:var(--soft)}
.judge-trades .card{margin-bottom:14px;border-top-color:var(--research)}
.ap-tbl td small{display:block;color:var(--soft);font-size:12px} .ap-tbl td,.ap-tbl th{white-space:nowrap} .ap-tbl .why{font-size:13px}
.ap-tbl .up{color:var(--up)} .ap-tbl .dn{color:var(--down)}
.ap-tbl td.ap-named{white-space:normal;min-width:240px;font-size:12.5px;line-height:1.45}
.ap-tbl tr.st-total td{font-weight:600;border-top:1px solid var(--hair-2)}
.ap-notbought{margin-top:14px} .ap-notbought>summary{cursor:pointer;font-weight:600;color:var(--soft);padding:6px 0}
.ap-st{font:600 11.5px var(--sans);border-radius:999px;padding:1px 8px;margin-right:6px;border:1px solid} .ap-st.wait{color:var(--wait);border-color:var(--wait)} .ap-st.no{color:var(--soft);border-color:var(--hair-2)}
.ap-pager{display:flex;gap:8px;align-items:center;justify-content:flex-end;font-size:13px;color:var(--soft);margin:0 0 8px}
.ap-arrow{display:inline-flex;align-items:center;justify-content:center;width:36px;height:36px;border-radius:50%;border:1px solid var(--hair-2);background:var(--surface);color:var(--ink);font:600 16px var(--sans);text-decoration:none}
.ap-arrow.off{opacity:.35}
/* an account's page, the picker's and a shared one: its result in one line, how it got there, where its money is, and its trades a line each */
.pk-other{margin:0 0 14px;padding:10px 14px;border:1px solid var(--research);border-radius:8px;background:var(--surface);font-size:14.5px}
.judge-trades .statement tr.sel td{background:var(--page)}
.pk-line.sel{background:var(--page);box-shadow:inset 0 2px 0 var(--ink),inset 0 -2px 0 var(--ink)}
.pk-doing{display:grid;grid-template-columns:minmax(0,1.05fr) minmax(0,1fr);gap:22px 40px;margin-top:14px}
.shared-account .card h2.pk-verdict,.judge-trades .card h2.pk-verdict{font:600 32px/1.2 var(--serif);margin:4px 0 0;text-wrap:balance}
.pk-sub{margin:4px 0 0;color:var(--ink-2);font-size:14.5px}
.pk-tally{margin:0;display:grid;grid-template-columns:minmax(0,1fr) auto;font-size:15px}
.pk-tally>*{margin:0;padding:9px 0;border-bottom:1px solid var(--hair)}
.pk-tally dd{text-align:right;font-weight:600;font-variant-numeric:tabular-nums}
.pk-tally small{display:block;font-size:12.5px;color:var(--soft);font-weight:400}
.pk-tally .sum{border-top:1px solid var(--ink);border-bottom:0;font-weight:700;font-size:17px;margin-top:-1px;padding-top:11px}
.pk-h{font:600 14px var(--sans);margin:0 0 10px;color:var(--ink)}
.pk-bar{display:flex;gap:2px;height:26px;border-radius:6px;overflow:hidden}
.pk-bar i{display:block;background:var(--research)} .pk-bar i+i{background:var(--s2)}
.pk-where{display:grid;grid-template-columns:21px minmax(0,1fr) auto;gap:8px 0;margin:12px 0 0;font-size:14.5px;align-items:baseline}
.pk-where i{width:11px;height:11px;border-radius:3px;background:var(--research);align-self:center} .pk-where i.c{background:var(--s2)}
.pk-where b{font-variant-numeric:tabular-nums;text-align:right}
.pk-where .t{grid-column:1/3;border-top:1px solid var(--hair);padding-top:8px} .pk-where .t+b{border-top:1px solid var(--hair);padding-top:8px}
.pk-note{margin:10px 0 0;font-size:13px;color:var(--soft)}
.pk-against{margin-top:22px;padding-top:16px;border-top:1px solid var(--hair)}
.pk-against table{min-width:0;width:100%}
.pk-against .me td{font-weight:600}
.pk-line,.pk-cols,.pk-foot{display:grid;grid-template-columns:150px minmax(230px,1fr) 100px 100px 140px;gap:2px 22px}
.pk-line{padding:13px 0 11px;border-bottom:1px solid var(--hair);align-items:center;font-size:14.5px}
.pk-line small{display:block;font-size:12.5px;color:var(--soft);font-weight:400}
.pk-line .name-link{font:700 14px var(--sans);letter-spacing:.03em}
.pk-cols{font:600 11px var(--sans);letter-spacing:.1em;text-transform:uppercase;color:var(--soft);padding:6px 0 8px;border-bottom:1px solid var(--ink)}
.pk-cols span:nth-child(n+3){text-align:right}
.pk-n{text-align:right;font-variant-numeric:tabular-nums}
.pk-line .ot-track{height:52px}
.pk-res{font-weight:700;font-size:16px}
.pk-why b{font-weight:500}
.pk-more{grid-column:2/-1;margin:0;font-size:12.5px;line-height:1.5;color:var(--soft)}
.pk-more b{font-weight:600;color:var(--ink-2)}
.pk-foot{padding:9px 0;font-size:14.5px;font-weight:600;border-bottom:1px solid var(--hair)}
.pk-foot .pk-fl{grid-column:1/3}
.pk-foot.first{border-top:1px solid var(--ink);margin-top:-1px}
.pk-foot.plain{font-weight:400}
.pk-foot.sum{border-top:1px solid var(--ink);border-bottom:0;margin-top:-1px;font-size:16.5px;font-weight:700}
.shared-account [data-shared-list]+[data-shared-list] .pk-h{margin-top:22px}
/* everything running: the strategies down the side, one of them beside with its three indexes as boxes and its tests as a table whose rows stand as lines on a phone */
.everything-running .ap-title{margin:16px 0 14px} .er-sum{margin:2px 0 0;color:var(--ink-2);font-size:14px} .er-sum b{color:var(--ink)}
.er-lay{display:grid;grid-template-columns:230px minmax(0,1fr);gap:14px;align-items:start} .er-rail{display:grid;gap:6px}
.er-pick{display:flex;justify-content:space-between;gap:8px;align-items:baseline;border-radius:8px;border:1px solid var(--hair);border-left:4px solid var(--f);padding:9px 12px;font:14px var(--sans);background:var(--surface);color:var(--ink);text-decoration:none}
.er-pick span{font-size:12.5px;color:var(--soft);white-space:nowrap}
.er-pick[aria-current]{background:var(--hair);border-color:var(--ink-2);border-left-color:var(--f)} .er-pick[aria-current] span{color:var(--ink-2)}
.er-panel{background:var(--surface);border:1px solid var(--hair);border-top:3px solid var(--f);border-radius:8px;padding:14px;min-width:0}
.er-panel h2{font:700 19px/1.3 var(--sans);margin:0} .er-say{margin:2px 0 8px;color:var(--ink-2);font-size:14px;max-width:85ch}
.er-its{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;margin:0 0 10px}
.er-it{display:grid;gap:1px;border-radius:8px;border:1px solid var(--hair);background:var(--plot);color:var(--ink-2);font:13px/1.5 var(--sans);padding:8px 12px;text-decoration:none} .er-it b{color:var(--ink)}
.er-it[aria-current]{background:var(--surface);border:2px solid var(--ink);padding:7px 11px} .er-itn{font-size:14px} .er-itv{color:var(--soft)}
.er-table{border-collapse:collapse;width:100%;font-size:13.5px;line-height:1.45;font-variant-numeric:tabular-nums}
.er-table th{font:600 11.5px var(--sans);letter-spacing:.05em;text-transform:uppercase;color:var(--soft);text-align:left;padding:6px 10px 6px 0;border-bottom:1px solid var(--hair-2);vertical-align:bottom}
.er-table td{padding:8px 10px 8px 0;border-bottom:1px solid var(--hair);vertical-align:top;color:var(--ink-2);height:auto;text-align:left}
.er-table .r{text-align:right;white-space:nowrap} .er-table .nw{white-space:nowrap} .er-table .ch,.er-table .nm b{color:var(--ink)} .er-name{width:18%} .er-does{width:26%}
.er-table .nm a{color:var(--ink);font-weight:600} .er-table .nm small{display:block;color:var(--soft);font-size:12px} .er-none{margin:0;color:var(--soft)} .er-note{margin:8px 0 0;font-size:12.5px;color:var(--soft)}
.er-table tr:has(+ .er-past)>td{border-bottom:0} .er-half{display:grid;grid-template-columns:7.5em repeat(4,minmax(0,1fr));gap:2px 14px;padding:0 0 6px} .er-half b{color:var(--ink);font-weight:600} .er-made i{display:block;font-style:normal;font-size:12px;color:var(--soft)} .er-made b,.er-made small{display:block} .er-made small{font-size:12px;color:var(--soft)}
@media (max-width:900px){.er-lay{grid-template-columns:minmax(0,1fr)} .er-rail{grid-template-columns:1fr 1fr} .er-pick{flex-direction:column;gap:0}}
@media (max-width:760px){.er-it{padding:7px 8px} .er-it[aria-current]{padding:6px 7px} .er-it .er-itv,.er-it .er-itm{font-size:12px} .er-table thead{display:none} .er-table,.er-table tbody,.er-table tr,.er-table td{display:block}
 .er-table tr{padding:10px 0;border-bottom:1px solid var(--hair)} .er-table td,.er-table td.r{border:0;padding:1px 0;text-align:left;white-space:normal} .er-table td[data-l]::before{content:attr(data-l) ": ";color:var(--soft)}
 .er-table tr:has(+ .er-past){border-bottom:0;padding-bottom:4px} .er-table .er-past{padding-top:0} .er-half{grid-template-columns:repeat(2,minmax(0,1fr))} .er-half .er-years{grid-column:1/-1}}
/* the month's winners: the indexes as boxes beside the month, the seven counts as one row of small boxes that each open what they mean, the ten a line each and the year's months as a table whose rows stand as boxes on a phone */
.winners .card{margin-bottom:14px} .winners .ap-title{margin:16px 0 12px}
.w-pick{display:flex;flex-wrap:wrap;gap:12px 18px;justify-content:space-between;align-items:center;margin:0 0 12px}
.w-idx{display:grid;grid-template-columns:repeat(3,minmax(0,150px));gap:8px}
.w-idx a{display:grid;gap:1px;border-radius:8px;border:1px solid var(--hair);background:var(--surface);color:var(--ink);font:14px/1.4 var(--sans);padding:9px 13px;text-decoration:none}
.w-idx a span{font-size:12.5px;color:var(--soft)} .w-idx a[aria-current]{border:2px solid var(--ink);padding:8px 12px}
.w-when{display:flex;gap:8px;align-items:center}
.w-when select{min-height:42px;padding:0 12px;border:1px solid var(--hair-2);border-radius:8px;background:var(--surface);color:var(--ink);font:600 15px var(--sans)}
.w-boxes{display:grid;grid-template-columns:repeat(7,minmax(0,1fr));gap:8px;margin:0 0 12px}
.card-toggle.w-box{display:grid;gap:1px;justify-items:start;margin:0;padding:7px 12px;border-radius:8px;border:1px solid var(--hair);background:var(--surface);color:var(--ink);font:12.5px/1.35 var(--sans);text-align:left}
.w-box b{font:600 19px/1.2 var(--sans);font-variant-numeric:tabular-nums} .w-box span{color:var(--soft)} .w-box.got b{color:var(--up)}
.card-toggle.w-box[aria-expanded='true']{border-color:var(--ink);background:var(--plot)}
.w-means{margin:0 0 10px;padding:10px 14px;border:1px solid var(--hair);border-left:3px solid var(--ink);border-radius:8px;background:var(--surface);font-size:14px;line-height:1.5;color:var(--ink-2);max-width:none} .w-means b{color:var(--ink)}
.w-line,.w-cols{display:grid;grid-template-columns:200px 80px minmax(0,1fr) 100px;gap:4px 22px;align-items:center}
.w-cols{font:600 11px var(--sans);letter-spacing:.1em;text-transform:uppercase;color:var(--soft);padding:2px 0 8px;border-bottom:1px solid var(--ink)}
.w-cols span:nth-child(2),.w-cols span:nth-child(4),.w-rose,.w-made{text-align:right;font-variant-numeric:tabular-nums}
.w-line{padding:9px 0;border-bottom:1px solid var(--hair);font-size:14px;line-height:1.45} .w-line small{display:block;font-size:12.5px;color:var(--soft)}
.w-stock{display:flex;gap:12px;align-items:baseline;min-width:0} .w-no{color:var(--soft);font-weight:600;font-size:13px;min-width:16px;text-align:right}
.w-stock .name-link,.w-gone{font:700 14px var(--sans);letter-spacing:.03em} .w-what>b{display:block} .w-what>span{color:var(--ink-2)}
.w-l{display:none} .w-none{color:var(--soft);font-weight:400} .w-made{font-weight:600}
.w-year{width:100%} .list-table.w-year{min-width:0} .w-year td.r,.w-year th.r{text-align:right;font-variant-numeric:tabular-nums}
.w-year th[scope=row]{font:600 14px var(--sans);text-transform:none;letter-spacing:0;color:var(--ink);text-align:left;padding:8px 10px 8px 0;vertical-align:middle} .w-year tbody th[scope=row]{border-bottom:1px solid var(--hair)}
.w-year .me th,.w-year .me td{background:var(--page);font-weight:700} .w-year .w-has{color:var(--up);font-weight:700}
.w-year tfoot th[scope=row],.w-year tfoot td{border-bottom:0;border-top:1px solid var(--ink);font-weight:700;padding-top:9px;vertical-align:middle}
.w-read{margin:0;padding-left:20px;display:grid;gap:9px;font-size:14.5px;line-height:1.55;color:var(--ink-2)} .w-read b{color:var(--ink)}
@media (max-width:900px){.w-boxes{grid-template-columns:repeat(4,minmax(0,1fr))}}
@media (max-width:760px){.w-idx{grid-template-columns:repeat(3,minmax(0,1fr));width:100%} .w-idx a{padding:8px 9px} .w-idx a[aria-current]{padding:7px 8px} .w-when{width:100%} .w-when select{flex:1;min-width:0}
 .w-boxes{gap:6px} .card-toggle.w-box{padding:6px 8px;font-size:12px;align-content:start}
 .w-cols{display:none} .w-line{grid-template-columns:minmax(0,1fr) auto;gap:6px 14px;align-items:start} .w-what{grid-column:1/-1;grid-row:2} .w-made{grid-column:1/-1;grid-row:3;text-align:left} .w-l{display:inline;color:var(--soft);font-weight:400;font-size:12.5px;margin-right:8px}
 .w-year thead{display:none} .w-year,.w-year tbody,.w-year tfoot{display:block} .w-year tr{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:6px 8px;padding:11px 0;border-bottom:1px solid var(--hair)}
 .w-year th[scope=row],.w-year tfoot th[scope=row]{grid-column:1/-1;border:0;padding:0} .w-year td,.w-year tfoot td{border:0;height:auto;text-align:left;padding:0;font-weight:600} .w-year td.r{text-align:left}
 .w-year td::before{content:attr(data-l);display:block;font:400 12px/1.3 var(--sans);color:var(--soft)} .w-year .me{background:var(--page);box-shadow:inset 3px 0 0 var(--ink);padding-left:10px}}
/* the older versions page: its three choices in a row, a stack on a phone, and the version picked under a badge of its own */
.ov-row{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:14px}
.ov-row label{font:600 12.5px var(--sans);color:var(--soft);display:grid;gap:6px}
.ov-row select{min-height:42px;width:100%;padding:0 10px;border:1px solid var(--hair-2);border-radius:8px;background:var(--surface);color:var(--ink);font:500 15px var(--sans)}
.ov-row select:disabled{color:var(--soft)}
.ov-one{white-space:nowrap}
.ov-head{margin:26px 0 14px}
.ov-name{font:700 24px/1.25 var(--sans);margin:8px 0 0}
.ov-closed{border:1px solid var(--hair-2);background:var(--page);color:var(--ink-2);font-size:12.5px;padding:3px 11px}
.ov-fund{width:100%;min-width:0} .ov-fund .me td{font-weight:600}
.ov-down{margin:8px 0 0} .ov-down button{font:600 14px var(--sans);color:var(--ink);background:none;border:0;padding:0;text-decoration:underline;cursor:pointer}
.ov-part{margin-top:18px} .ov-part:first-of-type{margin-top:4px} .ov-part .pk-h{margin-bottom:4px} .ov-part p{margin:0 0 8px;font-size:15px;line-height:1.55;max-width:78ch}
.ov-test{margin:4px 0 12px}
.older-versions .card{margin-bottom:14px}
@media (max-width:760px){.ov-row{grid-template-columns:minmax(0,1fr)} .ov-name{font-size:21px}}
@media (max-width:860px){
 .pk-doing{grid-template-columns:minmax(0,1fr)}
 .shared-account .card h2.pk-verdict,.judge-trades .card h2.pk-verdict{font-size:26px}
 .pk-cols{display:none}
 .pk-line{grid-template-columns:repeat(3,minmax(0,1fr));gap:8px 12px;align-items:start}
 .pk-line .pk-stock,.pk-line .ot-track,.pk-line .pk-why,.pk-line .pk-more{grid-column:1/-1}
 .pk-line .pk-n{text-align:left}
 .pk-line .pk-n::before{content:attr(data-l);display:block;font:400 12px var(--sans);color:var(--soft)}
 .pk-foot{grid-template-columns:minmax(0,1fr) auto;gap:2px 12px}
 .pk-foot.first{grid-template-columns:minmax(0,1fr) auto auto}
 .pk-foot .pk-fl{grid-column:auto} .pk-foot .pk-n:nth-child(2),.pk-foot:not(.first) .pk-n:nth-child(4){display:none}
}
.stack td small{display:block}
@media (max-width:640px){ .stack{min-width:0!important} .stack thead{display:none} .stack tbody,.stack tr{display:block}
 .stack tr{padding:9px 0;border-bottom:1px solid var(--hair)}
 .stack tbody tr td{display:flex;justify-content:space-between;gap:14px;align-items:baseline;border:0;padding:2px 0;height:auto;min-height:0;line-height:1.45;text-align:right}
 .stack td::before{content:attr(data-l);color:var(--soft);font-size:13px;text-align:left;flex:none}
 .stack td .row-note,.stack td small{display:inline;margin-left:6px}
 .stack td .cell{min-width:0;white-space:normal}
 .stack tr.sel{background:var(--page);box-shadow:inset 0 2px 0 var(--ink),inset 0 -2px 0 var(--ink)} .stack tr.sel td{box-shadow:none}
 .stack tr.group-head td{display:block;text-align:left;white-space:normal}
}
.how{margin:0;padding-left:20px;max-width:78ch;font-size:14.5px} .how li{margin:7px 0}
.ap-night{border:1px solid var(--hair);border-radius:8px;margin:8px 0;background:var(--surface)}
.ap-night summary{display:flex;gap:14px;align-items:center;flex-wrap:wrap;padding:10px 12px;cursor:pointer}
.ap-night .d{font-weight:700;min-width:90px}
.ap-night .chips{display:inline-flex;gap:6px;flex-wrap:wrap}
.ap-night .chips i{font:600 12.5px var(--sans);font-style:normal;border:1px solid var(--hair-2);border-radius:999px;padding:1px 8px}
.ap-night .r{color:var(--soft);font-size:13px;margin-left:auto}
.ap-night>.judge-ideas{padding:0 12px 12px}
.ap-tiles.four{grid-template-columns:repeat(4,minmax(0,1fr))} .ap-tiles.six{grid-template-columns:repeat(6,minmax(0,1fr))} .ap-tiles.two{grid-template-columns:repeat(2,minmax(0,1fr))}
@media (max-width:760px){.ap-tiles.two{grid-template-columns:1fr}.ap-tiles.two .t:last-child{grid-column:auto}}
.ap-head{margin:4px 0 14px;font-size:13px}.ap-before{margin-top:14px}.ap-before summary{cursor:pointer;display:flex;flex-wrap:wrap;gap:4px 12px;align-items:baseline}.ap-before summary span{font-size:13px}
.ap-tiles .t.hl{border-top-color:var(--fam-quality)}
@media (max-width:1100px){.ap-tiles.six{grid-template-columns:repeat(3,minmax(0,1fr))}}
@media (max-width:760px){.ap-tiles,.ap-tiles.four,.ap-tiles.six{grid-template-columns:1fr 1fr}.ap-tiles .t:last-child{grid-column:auto}.ap-tiles:not(.four):not(.six) .t:last-child{grid-column:1/-1}.ap-night .r{margin-left:0}.imp div{grid-template-columns:1fr 56px}.imp i{grid-column:1/-1;order:3}.grid5{grid-template-columns:62px repeat(5,minmax(0,1fr));font-size:11px}.grid5 .gh{font-size:10px;padding:2px}.grid5 .c small{display:none}.ap-flow{flex-direction:column;gap:4px}.ap-flow .fl{flex:none}.ap-flow i{transform:rotate(90deg)}}
.idx-tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,220px),1fr));gap:10px}
.idx-tiles a{display:block;border:1px solid var(--hair-2);border-radius:8px;padding:10px 12px;background:var(--surface);color:var(--ink);text-decoration:none}
.idx-tiles a.on{border-color:var(--research);box-shadow:inset 0 0 0 1px var(--research)}
.idx-tiles b{display:block;margin:2px 0;font:600 18px var(--sans);font-variant-numeric:tabular-nums}
.idx-tiles span{display:block;font-size:12.5px;color:var(--soft)}
.idx-tiles .idx-version{color:var(--ink);font-weight:600}
.judge-fixed-rule{margin:12px 0 0}
.judge-others{margin:0;padding-left:20px}
.judge-others li{margin:8px 0;overflow-wrap:anywhere}
.judge-others-r{color:var(--ink-2)}
@media (max-width:640px){.judge-facts col.l{width:44%} .judge-facts col.v{width:34%} .judge-facts col.b{width:22%} .judge-facts col.c{width:0} .judge-facts td.c{display:none}}
.judge-version{font-size:13.5px;color:var(--ink-2)}
.judge-since{margin:8px 0;padding:7px 10px;border:1px solid var(--research);border-radius:6px;font-size:14px;color:var(--ink)}
.judge-apart{margin:16px 0 0;padding:12px 0 0;border-top:1px dashed var(--hair-2)}
.judge-apart-h{margin:0 0 8px;font-size:13.5px;color:var(--ink-2)}
.judge-apart .judge-line-0{stroke-dasharray:6 3}
.judge-looked{width:100%;border-collapse:collapse;font-size:13.5px}
.judge-looked td,.judge-looked th{padding:6px 8px;border-top:1px solid var(--hair);text-align:left;vertical-align:top}
.judge-home{font-size:14px;color:var(--ink-2)}

/* run */
.stage-table td.detail{font-size:12px;color:var(--ink-2);max-width:340px;overflow-wrap:anywhere}
.stage-table tr[data-outcome='failed'] td{font-weight:700}
.stage-table details summary{cursor:pointer;color:var(--soft)}
/* on a phone a step reads as a block: its name, its time and how long it took, its figures each named, then what it said */
@media (max-width:640px){.stage-table,.stage-table tbody{display:block}.stage-table thead{display:none}.stage-table tr{display:flex;flex-wrap:wrap;gap:2px 14px;padding:9px 0;border-bottom:1px solid var(--hair)}.stage-table td{border:0;padding:0}.stage-table td:nth-child(1),.stage-table td.detail,.stage-table tr.group-head>td{flex-basis:100%;max-width:none}.stage-table tr:not(.group-head)>td:nth-child(1){font-weight:600}.stage-table td:nth-child(4)::before{content:'Rows '}.stage-table td:nth-child(5)::before{content:'Model calls '}.stage-table td:nth-child(6)::before{content:'Requests '}.stage-table td:nth-child(7)::before{content:'Spend '}.stage-table td:nth-child(n+4):nth-child(-n+7)::before{color:var(--soft)}}
.total,.priced-calls{margin:12px 0 0;font-size:13.5px;color:var(--ink-2)}
.base-rate,.nights{margin:0 0 8px;font-size:13.5px}
.base-rate[data-pinned='true']{padding:8px 12px;background:var(--page);border-left:3px solid var(--ink)}
td.not-measured{font-size:12.5px;color:var(--ink-2)}
td.not-measured::before{content:"";display:inline-block;width:22px;height:10px;margin-right:6px;vertical-align:-1px;border:1.3px dashed var(--dash-ink);border-radius:2px}
.harness{display:block}
.harness p:first-child{font:600 20px var(--serif)}
.shadow-candidates p,.stale-and-failed p,.fell-back p,.refused-documents p{margin:0 0 8px}
.verdicts{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:0;border-top:1px solid var(--ink);margin:0}
.verdicts div{padding:12px 16px 12px 0;border-bottom:1px solid var(--hair)}
.verdicts dt{font:600 15px var(--serif)} .verdicts dd{margin:2px 0 0}
/* the rule page's cards off the verdict sums: on a narrow screen each row stacks, each cell under its column's name */
.list-table.sums-tbl{min-width:0}
.list-table.sums-tbl td{height:auto;padding-block:8px}
@media (max-width:700px){
 .list-table.sums-tbl th,.list-table.sums-tbl td{white-space:normal}
 .list-table.sums-halves,.list-table.sums-halves tbody,.list-table.sums-history,.list-table.sums-history tbody{display:block}
 .list-table.sums-halves thead,.list-table.sums-history thead{display:none}
 .list-table.sums-halves tr,.list-table.sums-history tr{display:block;padding:10px 0;border-bottom:1px solid var(--hair)}
 .list-table.sums-halves td,.list-table.sums-history td{display:block;border:0;padding:3px 0;text-align:left}
 .list-table.sums-halves td:first-child,.list-table.sums-history td:first-child{font-weight:600}
 .list-table.sums-tbl td::before{display:block;font:600 10.5px var(--sans);letter-spacing:.04em;text-transform:uppercase;color:var(--ink-2)}
 .list-table.sums-halves td[data-h]::before{content:attr(data-h)}
 .list-table.sums-history td:nth-child(2)::before{content:'Ran'}
 .list-table.sums-history td:nth-child(3)::before{content:'What changed going into it'}
 .list-table.sums-history td:nth-child(4)::before{content:'Why'}
}
/* the account with and without the news check: on a narrow screen a stock's row stacks, each cell under its heading */
.news-check h4{font:600 14.5px var(--sans);margin:18px 0 4px}
.news-more{margin:8px 0} .news-more>summary{cursor:pointer;font-size:13px;color:var(--ink-2)}
@media (max-width:700px){
 .list-table.news-list,.list-table.news-list tbody,.list-table.news-list tr,.list-table.news-list td{display:block;width:auto}
 .list-table.news-list thead{display:none}
 .list-table.news-list tr{padding:10px 0;border-bottom:1px solid var(--hair)}
 .list-table.news-list td{border:0;padding:3px 0;text-align:left}
 .list-table.news-list td[data-h]::before{content:attr(data-h)}
}
/* why the paper trades lost money: a group's causes set in beneath it, and no line of a cell wider than a reader's eye */
.worth-lines{margin:8px 0;padding-left:18px;font-size:14px;max-width:80ch} .worth-lines li{margin:4px 0}
.worth-page h4{font:600 14.5px var(--sans);margin:20px 0 4px}
.worth-tbl tr.worth-all td{font-weight:600;border-top:1px solid var(--hair-2)} .worth-tbl tr.worth-in td:first-child{padding-left:18px}
.worth-tbl .row-note{font-weight:400;max-width:44ch}
.list-table.worth-each{table-layout:fixed} .worth-each th:nth-child(1){width:26%} .worth-each th:nth-child(2),.worth-each th:nth-child(3){width:92px} .worth-each th:nth-child(4){width:210px}
.list-table.worth-each td.c-nm .co{max-width:none;white-space:normal}
@media (max-width:700px){
 .worth-each td.r .row-note{display:inline;margin-left:8px}
}
.verdicts .v{font:600 30px var(--serif);font-variant-numeric:tabular-nums;display:block}
.verdicts .x{font-size:12.5px;color:var(--soft);display:block;margin-top:2px}

/* marks */
svg text{font-family:var(--sans)}
.m-plot{fill:var(--plot)}
.m-band-sup{fill:var(--sup-fill)} .m-band-res{fill:var(--res-fill)}
.m-edge-sup{stroke:var(--sup);stroke-width:1} .m-edge-res{stroke:var(--res);stroke-width:1}
.m-wick{stroke:var(--ink);stroke-width:1}
.m-c-up{fill:var(--plot);stroke:var(--ink);stroke-width:1} .m-c-dn{fill:var(--ink);stroke:var(--ink);stroke-width:1}
.m-v-up{fill:var(--plot);stroke:var(--s3);stroke-width:.8} .m-v-dn{fill:var(--s3)}
.m-ma{fill:none;stroke-linejoin:round}
.m-ma-0{stroke:var(--s3);stroke-width:1} .m-ma-1{stroke:var(--ink-2);stroke-width:1.2} .m-ma-2{stroke:var(--s2);stroke-width:2.4}
.m-legend-t{font-size:10.5px;fill:var(--ink-2)}
.m-legend-sup{fill:var(--sup-ink)} .m-legend-res{fill:var(--res-ink)}
.m-tick-sup{fill:var(--sup-ink)} .m-tick-res{fill:var(--res-ink)}
.m-now{stroke:var(--ink);stroke-width:.8;opacity:.55}
.m-pick{stroke-width:1.2;fill:none} .m-pick-stop{stroke:var(--down)} .m-pick-target{stroke:var(--up)}
.m-tick-pick-stop{fill:var(--down)} .m-tick-pick-target{fill:var(--up)} .m-pick-beyond{font:500 11px var(--sans);fill:var(--ink-2)}
.m-tick{font-size:10.5px;fill:var(--soft);font-variant-numeric:tabular-nums}
.m-cap{font-size:11px;fill:var(--ink-2)}
.m-head{font-size:10.5px;font-weight:600;letter-spacing:.1em;fill:var(--ink)}
.m-axisline{stroke:var(--soft);stroke-width:1}
.m-nowtag{fill:var(--ink)} .m-nowtag-t{font-size:10.5px;font-weight:600;fill:var(--surface)}
.m-nowline{stroke:var(--ink);stroke-width:1.5}
.m-prof{fill:var(--s2)} .m-prof-shelf{fill:var(--s4)}
.m-evenrule{stroke:var(--soft);stroke-width:.8} .m-evenrule2{stroke:var(--ink);stroke-width:.8}
.m-sale{stroke:var(--res);stroke-width:3} .m-buy{fill:var(--sup)}
.m-zone-sup{fill:var(--sup-fill);stroke:var(--sup);stroke-width:1} .m-zone-res{fill:var(--res-fill);stroke:var(--res);stroke-width:1}
.m-row{font-size:12px;font-weight:600;fill:var(--ink)} .m-rownote{font-size:11px;fill:var(--ink-2)}
.m-stop{stroke:var(--ink-2);stroke-width:1} .m-inval{stroke:var(--ink);stroke-width:2.5}
.m-leader{stroke:var(--hair-2);stroke-width:1}
.m-neutral{fill:var(--s1)} .m-zero{stroke:var(--soft);stroke-width:1}
.m-mom{fill:none;stroke:var(--ink);stroke-width:1.4} .m-mom-2{fill:none;stroke:var(--ink-2);stroke-width:1.2;stroke-dasharray:4 3} .m-hist{fill:var(--s2)}
.m-last{fill:var(--ink)} .m-edge-rule{stroke:var(--s2);stroke-width:1}
.m-pane-h{font-size:13px;font-weight:600;fill:var(--ink)} .m-pane-c{font-size:12px;fill:var(--ink-2)}
.m-rule-t{font-size:10.5px;fill:var(--soft);font-variant-numeric:tabular-nums;paint-order:stroke;stroke:var(--plot);stroke-width:3px;stroke-linejoin:round}
/* A name's year, drawn beside its ticker in the peers table and the universe table while the pointer is over
   the cell or the ticker has focus. It is fixed to the window rather than to the table, whose box scrolls
   sideways and would cut it off, and the shell's script places it beside the cell it belongs to. */
.peers-table .peer-link{font-weight:700;letter-spacing:.02em}
.peers-table .same-industry{margin-left:6px}
.peer-pop{display:none;position:fixed;z-index:40;background:var(--surface);border:1px solid var(--hair-2);border-radius:8px;box-shadow:var(--shadow);padding:8px}
.peer:hover .peer-pop,.peer:focus-within .peer-pop,.universe-table td.c-nm:hover .peer-pop,.universe-table td.c-nm:focus-within .peer-pop{display:block}
.peer-pop svg{display:block;max-width:none}
/* What a word or a column's heading means, shown while the pointer is over it, while it has the focus or once it
   is tapped, fixed to the window and placed by the shell's script as a name's year is. It sets its own type,
   since a heading's capitals and tracking would otherwise carry into the sentence. */
.tipped{cursor:help}
.tipped .th-t,span.tipped{border-bottom:1px dotted var(--soft)}
.head-tip{display:none;position:fixed;z-index:40;width:max-content;max-width:320px;background:var(--surface);border:1px solid var(--hair-2);border-radius:8px;box-shadow:var(--shadow);padding:8px 10px;font:400 13px/1.45 var(--sans);letter-spacing:normal;text-transform:none;color:var(--ink);white-space:normal;text-align:left}
.tipped:hover .head-tip,.tipped:focus-within .head-tip,.tipped.open .head-tip,#meaning.open{display:block}
/* What the cards of a list share, said once above them in columns, its height held so the list itself stays near. */
.explained{margin:12px 0 16px;padding:12px 14px 4px;background:var(--page);border:1px solid var(--hair);border-radius:8px;max-width:none}
.explained-h{margin:0 0 8px;font-size:13px;font-weight:700;color:var(--ink)}
.explained-b{max-height:220px;overflow-y:auto}
.explained dl{margin:0;columns:290px;column-gap:28px;font-size:13px;line-height:1.45}
.explained dl>div{break-inside:avoid;margin:0 0 10px}
.explained dt{font-weight:600;color:var(--ink)}
.explained dd{margin:2px 0 0;color:var(--ink-2)}
.m-track{stroke:var(--s2);stroke-width:1}
.m-dist-sup{fill:var(--sup)} .m-dist-res{fill:var(--res)}
.m-link-sup{stroke:var(--sup);stroke-width:1.5;fill:none} .m-link-res{stroke:var(--res);stroke-width:1.5;fill:none}
.m-close{fill:var(--ink)}
.m-dnum{font-size:10.5px;fill:var(--ink-2);font-variant-numeric:tabular-nums}
.m-won{fill:var(--s4)} .m-lost{fill:var(--s2)} .m-resolved{fill:var(--s3)} .m-trk{fill:var(--s1)}
.m-list{fill:var(--s4)}
.m-absent{fill:none;stroke:var(--dash-ink);stroke-width:1.3;stroke-dasharray:5 4}
.m-absent-t{font-size:13px;font-weight:600;fill:var(--ink)} .m-absent-s{font-size:11px;fill:var(--ink-2)}
.m-mark{fill:var(--ink)} .m-mark-t{font-size:9.5px;font-weight:700;fill:var(--surface)}
.level-chart .m-legend-t,.level-chart .m-tick,.level-chart .m-nowtag-t,.level-chart .m-cap,.volume-profile .m-tick{font-size:15px}
.level-chart .m-mark-t{font-size:12px}
/* The chart page, from 19.11: the chart at the column's width above everything else, its interval links and its levels'
   toggle, the volume in the gain's and the loss's hue, a listing rule's lines, and the grid of figures in groups. */
.candle-chart .m-legend-t,.candle-chart .m-tick,.candle-chart .m-nowtag-t,.candle-chart .m-cap{font-size:15px}
.candle-chart .level-bands{display:none} .chart-fig.bands-on .candle-chart .level-bands{display:inline}
.chart-fig .candle-chart-levels{display:none} .chart-fig.bands-on .candle-chart-levels{display:inline} .chart-fig.bands-on .candle-chart-plain{display:none}
.chart-wrap{position:relative}
.chart-notes{list-style:none;margin:8px 0 0;padding:0;display:grid;gap:2px;font-size:14px;color:var(--ink-2)}
.candle-chart:focus{outline:none} .candle-chart:focus-visible{outline:2px solid var(--accent);outline-offset:2px}
.candle-chart .volume-pane,.candle-chart .chart-events,.candle-chart .chart-cross{pointer-events:none}
.chart-cross{display:none} .chart-cross.on{display:inline}
.chart-cross-line{stroke:var(--ink-2);stroke-width:1} .chart-cross-tag{fill:var(--accent)} .candle-chart .chart-cross-t{fill:var(--accent-ink)}
.chart-box{position:absolute;top:30px;z-index:5;width:max-content;max-width:min(300px,calc(100% - 8px));padding:8px 10px;background:var(--surface);border:1px solid var(--hair);border-radius:3px;box-shadow:var(--shadow);font-size:13px;font-variant-numeric:tabular-nums;pointer-events:none}
.chart-box-when{font-weight:600;margin-bottom:4px}
.chart-box dl{display:grid;grid-template-columns:auto auto;gap:1px 14px;margin:0}
.chart-box dt{color:var(--soft);font-weight:400} .chart-box dd{margin:0;text-align:right}
@media (max-width:640px){.chart-box{top:4px;font-size:12px;line-height:1.25;padding:5px 8px} .chart-box dl{grid-template-columns:auto auto auto auto;gap:0 10px} .chart-box dt:nth-of-type(n+5){grid-column:1 / 4} .chart-box dd:nth-of-type(n+5){grid-column:4}}
.candle-chart .vol-up{fill:var(--up)} .candle-chart .vol-down{fill:var(--down)} .candle-chart .vol-flat{fill:var(--muted)}
.plan-set:not(.on),.pick-faint:not(.on),.pick-faint.off,.pick-flag.off{display:none}
.sk-tabs .rule-link{border-radius:12px;text-align:left} .sk-tabs .rule-link small{display:block;font:400 12px/1.35 var(--sans);color:var(--ink-2)}
.pick-faint{opacity:.6} .pick-faint line{stroke-width:1.4}
.pick-flag{cursor:pointer} .pick-flag line{stroke:var(--ink-2);stroke-width:1.2} .pick-flag path{fill:var(--ink-2)} .pick-flag-t{font:11px var(--sans);fill:var(--ink-2);paint-order:stroke;stroke:var(--surface);stroke-width:3px}
.pick-flag[aria-pressed="true"] line{stroke:var(--ink)} .pick-flag[aria-pressed="true"] path,.pick-flag[aria-pressed="true"] .pick-flag-t{fill:var(--ink)}
.sk-trail{display:flex;justify-content:space-between;align-items:center;gap:8px 16px;flex-wrap:wrap;font-size:13.5px;margin:0 0 10px} .sk-trail .ld-pos{margin:0} .sk-trail .ld-pos[hidden]{display:none}
.sk-plans{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,320px),1fr));gap:12px}
.sk-plan{background:var(--plot);border:1px solid var(--hair);border-left:5px solid var(--hair-2);border-radius:8px;padding:12px 14px;cursor:pointer;min-width:0}
.sk-plan.on{outline:2px solid var(--ink);outline-offset:-1px}
.sk-plan h3{margin:6px 0 2px;font:600 16px var(--sans)} .sk-plan p{margin:0} .sk-placed,.sk-odds,.sk-words{font-size:13px;color:var(--ink-2)}
.sk-plan p.sk-note{margin-top:6px;font-size:13px;color:var(--ink);border-left:2px solid var(--hair-2);padding-left:8px}
.sk-sold-h{margin:16px 0 8px;font:600 14px var(--sans);color:var(--ink-2)}
.sk-state{display:inline-block;font:600 12px var(--sans);border:1px solid var(--hair-2);border-radius:6px;padding:2px 8px}
.sk-plan dl{display:grid;grid-template-columns:minmax(36%,1fr) fit-content(60%);gap:4px 12px;margin:8px 0;font-size:14px} .sk-plan dt{color:var(--ink-2)} .sk-plan dd{margin:0;text-align:right;font-variant-numeric:tabular-nums}
.sk-shown{font-size:13px;margin-top:6px} .sk-plan .ot-track{margin:10px 0 2px}
.sk-made{display:block} .sk-plan p.sk-row{margin-top:6px;font-size:13px;color:var(--ink-2)}
@media (max-width:700px){.qualified,.qualified tbody{display:block} .qualified thead{display:none} .qualified tr{display:grid;grid-template-columns:auto minmax(0,1fr) auto;gap:2px 10px;padding:8px 0;border-bottom:1px solid var(--hair)} .qualified td{border:0;padding:0;white-space:normal} .qualified td:nth-child(3){grid-column:1/-1;grid-row:2;color:var(--ink-2)}
 .list-table.qualified{min-width:0} .list-table.qualified td{height:auto} .qualified td:nth-child(2){grid-column:2/-1} .qualified td:nth-child(4){grid-column:1/-1;grid-row:3;text-align:left} .qualified tr.group-head td{grid-column:1/-1}}
.own-plan{margin:8px 0 0;padding-left:18px} .chart-flags-said{font-size:13px;margin:0 0 6px}
.candle-chart .plan-line{stroke-width:1.6} .candle-chart .plan-buy,.candle-chart .plan-target{stroke:var(--up)} .candle-chart .plan-stop{stroke:var(--down)}
.candle-chart .plan-tick-buy,.candle-chart .plan-tick-target{fill:var(--up)} .candle-chart .plan-tick-stop{fill:var(--down)}
.candle-chart .candle-hit{cursor:crosshair}
.chart-controls{display:flex;flex-wrap:wrap;align-items:center;gap:10px;margin:0 0 8px}
.chart-controls .intervals{display:flex;gap:4px}
.chart-controls .interval{padding:3px 10px;border:1px solid var(--hair);border-radius:4px;text-decoration:none}
.chart-controls .interval.on{background:var(--ink);color:var(--surface);border-color:var(--ink)}
.chart-reading{font-variant-numeric:tabular-nums;margin:4px 0 8px;min-height:1.4em}
.report-line{display:flex;flex-wrap:wrap;align-items:center;gap:10px;margin:8px 0 14px}
.report-line .open-report{display:inline-flex;align-items:center;text-decoration:none}
.report-standing{margin:0 0 14px}
.report-standing .rs-line{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin:0}
.report-standing .rs-why{color:var(--ink-2)}
.report-standing .rs-line+p{margin:6px 0 0;color:var(--soft);font-size:13px}
/* From 22.4 the chart page's brief read: its three panels side by side, one beneath another at a phone's width. */
.brief-summary{margin:0 0 12px;font-size:15px}
.brief-panels{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:14px}
.brief-panel h3{font-size:13px;margin:0 0 6px;text-transform:uppercase;letter-spacing:.04em;color:var(--ink-2)}
.brief-panel ul{margin:0;padding-left:18px}
.brief-panel li{margin:0 0 4px;overflow-wrap:anywhere}
.brief-chips{display:flex;flex-wrap:wrap;gap:6px;margin:12px 0 0}
.brief-chip{white-space:normal;max-width:100%}
.brief-watch{margin:10px 0 0}
.brief-foot{display:flex;flex-wrap:wrap;gap:8px;margin:10px 0 0;color:var(--soft);font-size:13px}
@media (max-width:760px){.brief-panels{grid-template-columns:1fr}}
/* From 22.8 the fundamentals card: each check a ticked, crossed or unscored sentence, and the lines not scored beneath. */
.fundamentals-summary{margin:0 0 10px;font-size:15px;font-weight:600}
.fundamentals-checks{list-style:none;margin:0;padding:0}
.fundamentals-checks li{display:flex;gap:8px;margin:0 0 5px;overflow-wrap:anywhere}
.fundamentals-checks li>span:last-child{min-width:0}
.fundamentals-checks .check-mark{flex:0 0 1.1em;font-weight:700;color:var(--soft)}
.fundamentals-checks li[data-answer='passed'] .check-mark{color:var(--up)}
.fundamentals-checks li[data-answer='failed'] .check-mark{color:var(--down)}
.fundamentals-awaited{margin:8px 0 0;color:var(--warn)}
.fundamentals-context-head{font-size:13px;margin:12px 0 6px;text-transform:uppercase;letter-spacing:.04em;color:var(--ink-2)}
.fundamentals-context{margin:0;padding-left:18px}
.fundamentals-context li{margin:0 0 4px;overflow-wrap:anywhere}
.fundamentals-foot{margin:10px 0 0;color:var(--soft);font-size:13px}
.chart-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:14px}
.grid-group h3{font-size:13px;margin:0 0 6px;text-transform:uppercase;letter-spacing:.04em;color:var(--ink-2)}
.grid-group dl{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1.25fr);gap:3px 10px;margin:0}
.grid-group dt{color:var(--ink-2)} .grid-group dd{margin:0;text-align:right;font-variant-numeric:tabular-nums}
/* From 20.12 the chart page's graphs beneath its chart: a print's estimate a hollow dot and its reported figure filled in
   the rise or the fall hue by its beat or its miss, the quarter to report next dashed, revenue a neutral bar beside net
   income in the rise or the fall hue by its sign with the net margin a line in ink, the price an ink dot against the
   analysts' mean target, and the analysts' ratings the report's own ramp. */
.chart-graphs{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,560px),1fr));gap:18px} .chart-graph:has(.firm-actions){grid-column:1/-1} .marking :is([data-table=jumps],[data-table=ends]) tr:not(.group-head) td:nth-child(4){min-width:205px}
.chart-graph h3{font-size:13px;margin:0 0 6px;text-transform:uppercase;letter-spacing:.04em;color:var(--ink-2)}
.chart-graph .fig+.fig{margin-top:10px}
.mark-note{font-size:13px;color:var(--soft);margin:6px 0 0}
.ed-estimate{fill:var(--surface);stroke:var(--ink-2);stroke-width:1.5}
.ed-actual,.lg-swatch.ed-actual{fill:var(--ink-2)} .chart-graphs .ed-actual-up{fill:var(--up)} .chart-graphs .ed-actual-down{fill:var(--down)}
.ed-next{fill:none;stroke:var(--dash-ink);stroke-width:1.5;stroke-dasharray:3 2}
.ed-result{font-size:11px;font-weight:600} .ed-result.flat{fill:var(--ink-2)}
.ib-revenue{fill:var(--s3)} .lg-swatch.ib-income{fill:var(--ink-2)} .chart-graphs .ib-income-up{fill:var(--up)} .chart-graphs .ib-income-down{fill:var(--down)}
.ib-margin{fill:none;stroke:var(--ink);stroke-width:2;stroke-linejoin:round} .ib-margin-dot,.lg-swatch.ib-margin{fill:var(--ink);stroke:none}
.tm-price{fill:var(--ink)} .tm-target{fill:var(--surface);stroke:var(--ink-2);stroke-width:2}
.tm-against{font-size:13px;font-weight:700}
.tr-range{fill:var(--s3);stroke:var(--ink-2);stroke-width:1} .tr-mean{fill:var(--ink)} .tr-median{fill:var(--surface);stroke:var(--ink);stroke-width:1.5}
.firm-actions .muted,.tipranks-ratings .muted{font-size:13px;margin:4px 0 6px}
.more-actions summary{cursor:pointer;font-size:13px;margin:6px 0}
.ratings-press{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin:0 0 8px}
.ratings-calls,.ratings-said,.ratings-wait{font-size:13px;color:var(--soft)}
.tr-article{display:block;font-size:12px}
.chart-graphs .rt-strong-buy{fill:var(--up)} .chart-graphs .rt-buy{fill:var(--up);fill-opacity:.5} .chart-graphs .rt-sell{fill:var(--down);fill-opacity:.5} .chart-graphs .rt-strong-sell{fill:var(--down)}
.route-times code{font-size:12.5px}
.m-barlab-in{font-size:11px;font-weight:600;fill:var(--surface);font-variant-numeric:tabular-nums} .m-barlab-out{font-size:11px;font-weight:600;fill:var(--ink);font-variant-numeric:tabular-nums}
.sw{display:inline-block;width:12px;height:10px;margin-right:6px;vertical-align:-1px}
.sw-sup{background:var(--sup-fill);border-top:1.5px solid var(--sup);border-bottom:1.5px solid var(--sup)}
.sw-res{background:var(--res-fill);border-top:1.5px solid var(--res);border-bottom:1.5px solid var(--res)}
tr.band[data-role='support'] td:first-child::before{content:"";display:inline-block;width:12px;height:10px;margin-right:6px;vertical-align:-1px;background:var(--sup-fill);border-top:1.5px solid var(--sup);border-bottom:1.5px solid var(--sup)}
tr.band[data-role='resistance'] td:first-child::before{content:"";display:inline-block;width:12px;height:10px;margin-right:6px;vertical-align:-1px;background:var(--res-fill);border-top:1.5px solid var(--res);border-bottom:1.5px solid var(--res)}
/* The Run page: the pictures on top, status in the blues, violet and red and never in a level's hue,
   and the tables folded beneath them. */
.run-pair{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:18px;align-items:start}
.run-pair>.card{margin:0}
.night-status .ns-head{display:flex;gap:18px;align-items:center}
.status-mark .sm-ring{stroke-width:2.5}
.status-mark .sm-glyph{fill:none;stroke-width:4;stroke-linecap:round;stroke-linejoin:round}
.night-status[data-tone='ok'] .sm-ring{fill:var(--stat-fill);stroke:var(--stat)} .night-status[data-tone='ok'] .sm-glyph{stroke:var(--stat)}
.night-status[data-tone='wait'] .sm-ring{fill:var(--wait-fill);stroke:var(--wait)} .night-status[data-tone='wait'] .sm-glyph{stroke:var(--wait)}
.night-status[data-tone='fail'] .sm-ring{fill:var(--fail-fill);stroke:var(--fail)} .night-status[data-tone='fail'] .sm-glyph{stroke:var(--fail)}
.night-status[data-tone='quiet'] .sm-ring{fill:var(--panel);stroke:var(--soft)} .night-status[data-tone='quiet'] .sm-glyph{stroke:var(--soft)}
.ns-headline{font:600 28px/1.2 var(--serif);margin:2px 0}
.night-status[data-tone='fail'] .ns-headline{color:var(--fail)}
.ns-said{color:var(--ink-2);margin:0;max-width:78ch}
.night-tries{margin:8px 0 0;padding-left:20px;color:var(--ink-2);max-width:78ch}
.night-tries li{margin:2px 0}
.night-notice-box{margin:0 0 14px}
.night-notice{border-radius:8px;padding:12px 14px;margin:0;border:1px solid var(--hair);border-top-width:3px;background:var(--panel)}
.night-notice[data-tone='ok']{border-color:var(--stat);background:var(--stat-fill)}
.night-notice[data-tone='wait']{border-color:var(--wait);background:var(--wait-fill)}
.night-notice[data-tone='fail']{border-color:var(--fail);background:var(--fail-fill)}
.night-control{margin:10px 0 0}
.night-said{color:var(--ink-2);margin:6px 0 0}
.ns-figures{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:10px;margin:16px 0}
.ns-figures .tile{background:var(--panel);border-radius:8px;padding:10px 14px}
.ns-figures .tile b{display:block;font-size:24px;font-variant-numeric:tabular-nums}
.ns-figures .tile span{color:var(--soft);font-size:13px}
.step-time .caption,.breadth-line-wrap .caption{font-size:13px;color:var(--soft);margin-bottom:4px}
.step-bar{width:100%;height:24px;display:block}
.step-bar .sb-ran{fill:var(--stat)} .step-bar .sb-ran-2{fill:var(--stat-2)}
.step-bar .sb-unreached{fill:none;stroke:var(--dash-ink);stroke-dasharray:4 3}
.step-bar .sb-stopped{fill:var(--fail-fill);stroke:var(--fail);stroke-width:2;stroke-dasharray:5 4}
.step-groups{list-style:none;margin:8px 0 0;padding:0;display:flex;flex-wrap:wrap;gap:4px 18px;font-size:13px;color:var(--ink-2)}
.market-picture .mp-label{font:600 22px/1.2 var(--serif);margin:0 0 6px}
.market-picture .mp-body{display:flex;flex-wrap:wrap;gap:18px;align-items:center}
.market-picture .mp-figures p{margin:0 0 8px;color:var(--ink-2)} .market-picture .mp-figures b{font-size:20px;color:var(--ink);margin-right:4px}
.market-picture .mp-rule{font-size:13px;color:var(--soft)}
.gauge{max-width:100%;height:auto}
.gauge .g-track{fill:none;stroke:var(--hair);stroke-width:18;stroke-linecap:round}
.gauge .g-value{fill:none;stroke:var(--stat);stroke-width:18;stroke-linecap:round}
.gauge .g-floor{stroke:var(--ink);stroke-width:2.5}
.gauge .g-figure{font-size:34px;font-weight:600;fill:var(--ink)} .gauge .g-none{font-size:18px;fill:var(--soft)}
.gauge .g-floor-text,.gauge .g-caption{font-size:12px;fill:var(--soft)}
.breadth-line{width:100%;height:70px;display:block}
.breadth-line .bl-floor{stroke:var(--soft);stroke-width:1;stroke-dasharray:4 4;vector-effect:non-scaling-stroke}
.breadth-line .bl-line{fill:none;stroke:var(--stat);stroke-width:2.5;stroke-linejoin:round;vector-effect:non-scaling-stroke}
.breadth-line .bl-last{fill:var(--stat)}
.funnel-bars{width:100%;height:auto;display:block}
.funnel-bars .fb-bar{fill:var(--stat)}
.funnel-bars .fb-words{font-size:13px;font-weight:600;fill:var(--ink)} .funnel-bars .fb-count{font-size:13px;fill:var(--ink-2);font-variant-numeric:tabular-nums}
.funnel-picture .fp-listed{margin:10px 0 0;display:flex;align-items:baseline;gap:8px;flex-wrap:wrap}
.funnel-picture .fp-listed b{font-size:30px}
.funnel-picture .fp-open{margin-left:auto;font-weight:600}
.run-detail{margin-top:26px}
.run-health-detail{margin:18px 0}
.run-detail>.lbl{margin-bottom:8px}
.run-detail details.fold{border-top:1px solid var(--hair);padding:8px 0}
.run-detail details.fold>summary{cursor:pointer;font-weight:600;min-height:32px;padding:4px 0}
.run-detail details.fold[open]>summary{margin-bottom:10px}
.run-pair+.run-pair{margin-top:18px}
.trades-picture .tp-body{display:flex;gap:20px;align-items:center;flex-wrap:wrap}
.trades-ring .tr-track{fill:none;stroke:var(--hair);stroke-width:10}
.trades-ring .tr-track.tr-unmet{stroke:var(--dash-ink);stroke-dasharray:6 6}
.trades-ring .tr-done{fill:none;stroke:var(--stat);stroke-width:10}
.trades-ring .tr-figure{font-size:26px;font-weight:600;fill:var(--ink)} .trades-ring .tr-caption{font-size:12px;fill:var(--soft)}
.tp-tiles,.rp-tiles,.wr-tiles{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;flex:1}
.wr-tiles{grid-template-columns:repeat(4,minmax(0,1fr))}
.trades-picture .tile,.research-picture .tile,.worry-picture .tile{background:var(--panel);border-radius:8px;padding:8px 12px}
.trades-picture .tile b,.research-picture .tile b,.worry-picture .tile b{display:block;font-size:22px;font-variant-numeric:tabular-nums}
.trades-picture .tile span,.research-picture .tile span,.worry-picture .tile span{color:var(--soft);font-size:13px}
.tp-rate,.fr-said{color:var(--ink-2)} .tp-open{margin:0;text-align:right;font-weight:600}
.fresh-bars,.pass-bars,.spend-bar{width:100%;height:auto;display:block}
.fresh-bars .fr-base{stroke:var(--hair-2);stroke-width:1}
.fresh-bars .fr-repeated{fill:var(--stat-2)} .fresh-bars .fr-new{fill:var(--stat)}
.fr-key{font-size:13px;color:var(--ink-2);display:flex;gap:6px 14px;flex-wrap:wrap;align-items:center}
.fr-key .sw-new{background:var(--stat)} .fr-key .sw-repeated{background:var(--stat-2)}
.research-picture .rp-spend{margin:0 0 6px}
.spend-bar .sp-track{fill:var(--hair)} .spend-bar .sp-spent{fill:var(--stat)}
.pass-bars .pb-bar{fill:var(--stat)} .pass-bars .pb-day{font-size:11px;fill:var(--soft)}
.worries{list-style:none;margin:0 0 12px;padding:0;display:grid;gap:8px}
.worries li{display:flex;gap:10px;align-items:flex-start}
.worry-mark{flex:none} .worry-mark path{fill:none;stroke-width:2.2;stroke-linecap:round;stroke-linejoin:round}
.worries li[data-state='held'] .worry-mark circle{fill:var(--stat-fill)} .worries li[data-state='held'] .worry-mark path{stroke:var(--stat)}
.worries li[data-state='failed'] .worry-mark circle{fill:var(--fail-fill)} .worries li[data-state='failed'] .worry-mark path{stroke:var(--fail)}
.worries li[data-state='failed'] .worry-why{color:var(--fail)}
.worries li[data-state='not read'] .worry-mark circle{fill:none;stroke:var(--dash-ink);stroke-dasharray:3 3} .worries li[data-state='not read'] .worry-mark path{stroke:var(--dash-ink)}
.run-pair+.card,.card+.run-pair{margin-top:18px}
.learning-picture .lp-clocks{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:28px}
.learning-picture .lp-head{font-weight:600;font-size:17px;margin:0 0 8px}
.lp-said,.lp-note{color:var(--ink-2);font-size:14px} .lp-note{color:var(--soft);font-size:13px}
.progress-bar{width:100%;max-width:380px;height:auto;display:block}
.progress-bar .pg-track{fill:var(--hair)} .progress-bar .pg-done{fill:var(--stat)}
.band-row{display:grid;grid-template-columns:170px minmax(0,1fr);gap:10px;align-items:center;font-size:14px}
.band-dot{width:100%;max-width:300px;height:auto}
.band-dot .bd-axis{stroke:var(--hair);stroke-width:2}
.band-dot .bd-band{fill:var(--stat-fill);stroke:var(--stat);stroke-width:1}
.band-dot .bd-band.bd-unmeasured{fill:none;stroke:var(--dash-ink);stroke-dasharray:4 3}
.band-dot .bd-dot{fill:var(--ink)}
.edge-line{width:100%;max-width:520px;height:auto;display:block}
.edge-line .el-track{stroke:var(--hair);stroke-width:6;stroke-linecap:round}
.edge-line .el-done{stroke:var(--stat);stroke-width:6;stroke-linecap:round}
.edge-line .el-today{fill:var(--stat)} .edge-line .el-check{fill:var(--surface);stroke:var(--wait);stroke-width:3}
.edge-line .el-text{font-size:12px;fill:var(--ink)} .edge-line .el-note{font-size:12px;fill:var(--soft)}
.versions-table td{vertical-align:middle}
.share-bar{vertical-align:middle} .share-bar .sh-track{fill:var(--hair)} .share-bar .sh-done{fill:var(--stat-2)}
.tag-wait{font-size:12px;color:var(--wait);border:1px dashed var(--wait);border-radius:12px;padding:2px 10px;white-space:nowrap}
.lp-open{text-align:right;font-weight:600;margin:10px 0 0}
.compare-picture .cp-choose{display:flex;flex-direction:column;gap:4px;max-width:360px;margin-bottom:10px}
.compare-picture select{font:inherit;min-height:44px;padding:6px 10px;border-radius:8px;border:1px solid var(--stat);background:var(--surface);color:var(--ink)}
.compare-picture .cp-changes{background:var(--panel);border-radius:8px;padding:10px 14px}
.compare-picture .cp-body{display:grid;grid-template-columns:300px minmax(0,1fr);gap:24px;align-items:center}
.overlap-rings{max-width:100%;height:auto}
.overlap-rings .or-live{fill:var(--stat-fill);stroke:var(--stat);stroke-width:2}
.overlap-rings .or-version{fill:var(--wait-fill);stroke:var(--wait);stroke-width:2}
.overlap-rings .or-count{font-size:26px;font-weight:600;fill:var(--ink)} .overlap-rings .or-name{font-size:12px;fill:var(--soft)}
.cp-groups{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:12px}
.cp-group{background:var(--panel);border-radius:10px;padding:10px 14px}
.cp-group .cp-heading{font-size:12px;letter-spacing:.08em;text-transform:uppercase;font-weight:600;margin:0 0 6px;color:var(--soft)}
.cp-group ul{list-style:none;margin:0;padding:0;display:grid;gap:6px}
.cp-group li a{font-weight:600} .cp-group .cp-why{display:block;font-size:13px;color:var(--ink-2)} .cp-none{color:var(--soft);font-size:13px;margin:0}
.cp-tiles{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px;margin-top:12px}
.compare-picture .tile,.checkpoint-picture .tile{background:var(--panel);border-radius:8px;padding:8px 12px}
.compare-picture .tile b{display:block;font-size:22px} .compare-picture .tile span{color:var(--soft);font-size:13px}
.checkpoint-picture .ck-key{font-size:13px;color:var(--ink-2);display:flex;flex-wrap:wrap;gap:6px 14px;align-items:center}
.ck-k{display:inline-block;width:12px;height:12px;border-radius:50%;vertical-align:-1px}
.ck-k-share{background:var(--stat)} .ck-k-even{width:3px;border-radius:0;background:var(--ink)} .ck-k-null{border:2px solid var(--soft)} .ck-k-luck{width:24px;border-radius:6px;background:var(--stat-fill)}
.ck-row{display:grid;grid-template-columns:220px minmax(0,1fr) minmax(0,1fr) auto;gap:14px;align-items:center;padding:10px 0;border-top:1px solid var(--hair)}
.ck-name{font-weight:600} .ck-words{color:var(--ink-2);font-size:14px} .ck-verdict{font-size:13px;font-weight:600}
.ck-scale{width:100%;height:auto;display:block}
.ck-scale .ck-axis{stroke:var(--hair);stroke-width:2} .ck-scale .ck-luck{fill:var(--stat-fill)} .ck-scale .ck-null{fill:none;stroke:var(--soft);stroke-width:2}
.ck-scale .ck-even{stroke:var(--ink);stroke-width:2.5} .ck-scale .ck-share{fill:var(--stat)}
.ck-locked{border:1.5px dashed var(--dash-ink);border-radius:8px;padding:4px 10px;color:var(--soft);font-size:13px;text-align:center}
.report-table td.rc{white-space:nowrap;font-weight:600}
.report-table td.rc small{display:block;font-weight:400;font-size:12px;color:var(--soft)}
.report-table td.rc-first{color:var(--stat)} .report-table td.rc-retry{color:var(--stat);font-style:italic} .report-table td.rc-out{color:var(--fail)} .report-table td.rc-earlier{color:var(--soft);font-weight:400}
.report-table small.both{color:var(--wait)!important}
.report-key,.both-sides{font-size:13px;color:var(--ink-2);margin:8px 0}
.report-why{margin:8px 0;padding-left:0;list-style:none;font-size:13px;color:var(--ink-2);display:grid;gap:4px}
.trial-list{list-style:none;margin:0;padding:0}
.trial{border-top:1px solid var(--hair);padding:10px 0}
.trial-head{margin:0 0 6px;font-weight:600}
.trial-sides,.trial-pair{display:grid;grid-auto-flow:column;grid-auto-columns:minmax(0,1fr);gap:16px}
.trial-side{margin:0;font-size:14px}
.trial-column h4{margin:6px 0;font-size:13px}
.trial-round{font-size:12px;color:var(--soft);margin:8px 0 2px}
.trial-draft p{margin:0 0 6px;font-size:14px}
@media (max-width:640px){ .trial-sides,.trial-pair{grid-auto-flow:row;grid-auto-columns:auto} }
@media (max-width:900px){ .run-pair{grid-template-columns:1fr} .ns-figures{grid-template-columns:repeat(2,minmax(0,1fr))} .wr-tiles{grid-template-columns:repeat(2,minmax(0,1fr))} .learning-picture .lp-clocks,.compare-picture .cp-body,.cp-groups,.cp-tiles{grid-template-columns:1fr} .ck-row{grid-template-columns:1fr} }

@media (max-width:640px){
 :root{--gutter:14px}
 .card.spined{grid-template-columns:1fr} .spine{border-right:0;border-bottom:1px solid var(--hair);padding:0 0 10px;margin-bottom:12px}
 .night,.selwrap,.plan-grid,.cases,.ops,dl.snapshot{grid-template-columns:1fr}
 .facts{grid-template-columns:repeat(2,minmax(0,1fr))}
 .verdicts{grid-template-columns:repeat(2,minmax(0,1fr))}
 .headline .big{font-size:56px}
 .card-line,.card-figures{grid-template-columns:1fr}
 .card-mark{justify-self:start}
 /* a figure keeps a width its words can be read at and scrolls sideways in its box, where shrunk to the screen its
    labels stood four pixels high; the chart and its profile are sized together by their own rule and the plan column
    is drawn narrower than this already */
 .fig>svg:not(.plan-column){min-width:560px}
}
/* the universe on a phone: each row a card of the name, the close, the trend and the distance picture, the other
   columns and the headings left to a wider screen */
@media (max-width:560px){
 .universe-table,.universe-table tbody{display:block}
 .universe-table tbody:first-child>tr:first-child{display:none}
 .universe-table tr{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:4px 12px;padding:10px 0;border-bottom:1px solid var(--hair)}
 .universe-table td{display:none;height:auto;padding:0;border:0}
 .universe-table td.c-nm{display:block}
 .universe-table td:nth-child(3){display:block;text-align:right}
 .universe-table td:nth-child(4){display:block;grid-column:1/-1;color:var(--ink-2);font-size:12.5px}
 .universe-table td:nth-child(5){display:block;grid-column:1/-1}
 .sector-tiles{grid-template-columns:repeat(2,minmax(0,1fr))}
}
@media print{ .mast,.export,form[method='post']{display:none} .card{box-shadow:none;break-inside:avoid} }
/* Home, from 22.16: every colour a token of this stylesheet */
.home-day h2{font-size:30px;line-height:1.2;max-width:820px}
.home-day .card-summary{font-size:17px;max-width:760px;margin-top:10px}
.home-signals{display:flex;flex-wrap:wrap;gap:10px;margin-top:16px}
.home-signal{flex:1 1 230px;display:flex;flex-direction:column;gap:4px;padding:12px 14px;border:1px solid var(--hair-2);border-radius:8px;background:var(--surface)}
.home-signal .st-label{display:flex;align-items:center;gap:8px}
.home-dot{width:10px;height:10px;border-radius:50%;flex:none;display:inline-block}
.home-dot.good{background:var(--up)} .home-dot.care{background:var(--warn)} .home-dot.bad{background:var(--down)}
.home-word{font:600 19px var(--sans)}
.home-word.good{color:var(--up)} .home-word.care{color:var(--warn)} .home-word.bad{color:var(--down)}
.home-meaning{font-size:14px;color:var(--ink-2);line-height:1.45}
.home-ideas{display:flex;flex-direction:column;gap:18px;margin-top:6px}
.home-idea{display:flex;flex-direction:column;gap:10px;padding:14px 16px;border:1px solid var(--hair-2);border-radius:8px;background:var(--surface);min-width:0}
/* Each setup's ideas under one header, from the operator's order of 2026-11-24 */
.idea-setup{display:flex;flex-direction:column;gap:10px}
.idea-setup-h{display:flex;flex-direction:column;gap:8px;padding:12px 16px;border:1px solid var(--hair-2);border-left-width:4px;border-radius:8px;background:var(--surface)}
.idea-setup-t{display:flex;flex-wrap:wrap;align-items:center;gap:6px 10px}
.idea-setup-n{font-size:13px;color:var(--ink-2)}
.idea-setup-h .home-why,.idea-setup-h .home-verdict,.idea-setup-h .home-why-not{margin:0}
.idea-setup-h .setup-record{margin:0}
.idea-setup-nav{justify-content:flex-end}
.wo-track>.home-idea{scroll-snap-align:start}
.rec-periods{display:grid;grid-template-columns:1fr 1fr;gap:8px;margin:2px 0}
.rec-period{display:flex;flex-direction:column;gap:2px;padding:6px 8px;border:1px solid var(--hair);border-radius:6px;background:var(--page)}
.rec-ph{font:600 12px var(--sans);color:var(--ink)}
.setup-record-short{margin:0;font-size:13px;line-height:1.45;color:var(--ink-2)}
.jump{background:none;border:0;padding:0;font:inherit;color:var(--accent);text-decoration:underline;cursor:pointer}
@media (max-width:600px){.rec-periods{grid-template-columns:1fr}}
/* setup switch: begin. Home's row of setup chips; every class it writes is selected here alone. */
.setup-switch{display:flex;flex-direction:column;gap:12px}
.setup-switch-bar{display:flex;flex-wrap:wrap;gap:8px;align-items:center}
.setup-switch-input{position:absolute;opacity:0;width:1px;height:1px;margin:0;pointer-events:none}
.setup-switch-chip{display:inline-flex;align-items:center;gap:8px;flex:none;white-space:nowrap;border:1px solid var(--hair-2);border-radius:999px;padding:7px 14px;font:600 14.5px var(--sans);color:var(--ink);background:var(--surface);cursor:pointer}
.setup-switch-count{font:700 12px var(--sans);border-radius:999px;padding:1px 7px;background:var(--plot);color:var(--ink)}
.setup-switch-input:checked+.setup-switch-chip{border-width:2px;padding:6px 13px;color:var(--ink)}
.setup-switch-input:checked+.setup-switch-chip[data-family='pullback']{background:var(--fam-pullback-tint);border-color:var(--fam-pullback)} .setup-switch-input:checked+.setup-switch-chip[data-family='breakout']{background:var(--fam-breakout-tint);border-color:var(--fam-breakout)}
.setup-switch-input:checked+.setup-switch-chip[data-family='drift']{background:var(--fam-drift-tint);border-color:var(--fam-drift)} .setup-switch-input:checked+.setup-switch-chip[data-family='fundamentals']{background:var(--fam-fundamentals-tint);border-color:var(--fam-fundamentals)}
.setup-switch-input:checked+.setup-switch-chip[data-family='heavyweight']{background:var(--fam-heavyweight-tint);border-color:var(--fam-heavyweight)} .setup-switch-input:checked+.setup-switch-chip[data-family='dip']{background:var(--fam-dip-tint);border-color:var(--fam-dip)}
.setup-switch-input:checked+.setup-switch-chip[data-family='quality']{background:var(--fam-quality-tint);border-color:var(--fam-quality)} .setup-switch-input:checked+.setup-switch-chip[data-family='improving']{background:var(--fam-improving-tint);border-color:var(--fam-improving)}
.setup-switch-input:focus-visible+.setup-switch-chip{outline:2px solid var(--ink);outline-offset:2px}
.setup-switch-hint{margin-left:auto;font:500 13px var(--sans);color:var(--soft)}
.setup-switch-panel[hidden]{display:none} .setup-switch-select{font:500 13px var(--sans);color:var(--ink);background:var(--surface);border:1px solid var(--hair-2);border-radius:6px;min-height:34px;max-width:100%;padding:0 10px} .range-choices .lm-p{margin:8px 0 0}
.setup-switch-panel{display:flex;flex-direction:column;gap:12px}
@media (max-width:600px){.setup-switch-bar{flex-wrap:nowrap;overflow-x:auto;padding-bottom:4px}.setup-switch-hint{display:none}}
/* setup switch: end */
.home-idea.fam-edge{border-left-width:4px}
.home-idea-h{display:flex;justify-content:space-between;align-items:flex-start;gap:10px}
.home-ticker{font:700 20px var(--sans)} .home-co{font-size:13.5px;color:var(--soft)}
.home-why{margin:0;font-size:15px;line-height:1.5}
.home-since{margin:0;padding:7px 10px;border:1px solid var(--hair-2);border-radius:6px;font-size:13.5px;line-height:1.45;color:var(--ink)}
.home-past-night{margin:0 0 10px;padding:8px 12px;border:1px solid var(--hair-2);border-radius:6px;font-size:14px;color:var(--ink)}
.home-prices{display:flex;flex-direction:column;gap:4px;font-size:14px;font-variant-numeric:tabular-nums}
.home-prices div{display:flex;justify-content:space-between;gap:12px}
.home-prices span{color:var(--ink-2)}
.home-prices .stop{color:var(--down)} .home-prices .aim{color:var(--sup-ink)}
.home-rr{display:flex;height:8px;border-radius:4px;overflow:hidden}
.home-rr .risk{background:var(--down-fill);border:1px solid var(--down)} .home-rr .reward{background:var(--up-fill);border:1px solid var(--up)}
.home-odds{font-size:14px;color:var(--ink-2)}
.entry-check{margin:0 0 14px;padding:12px 14px;border:1px solid var(--line);border-radius:8px} .entry-check h3{margin:0 0 6px} .entry-line,.entry-check .another-stops{margin:4px 0;font-size:14px}.entry-state{margin:8px 0 0;padding:6px 10px;border:1px dashed var(--soft);border-radius:6px;font-size:13px;color:var(--soft)} .entry-card-line{margin:6px 0;font-size:13px;color:var(--soft)} .set-before,.fetched-before,.older-overhead{margin:4px 0;font-size:13px;color:var(--soft)}
.home-noloss{font-weight:600;color:var(--ink)}
.setup-record{display:flex;flex-direction:column;gap:3px;margin:8px 0;padding:8px 10px;border:1px solid var(--hair-2);border-radius:6px;font-size:13.5px;line-height:1.45;color:var(--ink-2)} .home-idea .setup-record{margin:0}
.setup-record .rec-h{font:600 11.5px var(--sans);letter-spacing:.05em;text-transform:uppercase;color:var(--soft)} .setup-record .rec-sub{color:var(--soft);font-size:12.5px}
.setup-record b.made{color:var(--up)} .setup-record b.lost{color:var(--down)} .setup-record b.none{color:var(--soft)}
.home-cond{font-size:13.5px;color:var(--ink-2);line-height:1.45} .zone-wait{margin:6px 0;font-size:13.5px;color:var(--ink-2);line-height:1.45}
.home-prices div[data-sale]{flex-wrap:wrap} .home-prices div[data-sale=limit]:not(:has(>.sale-note,>small.dist)){flex-wrap:nowrap} .home-prices .sale-note{flex-basis:100%;font-size:12.5px;color:var(--soft)} .sale-parts{grid-column:1/-1;margin:6px 0 2px;font-size:13px;color:var(--ink-2)} .time-record{margin:6px 0;font-size:13.5px;color:var(--ink-2);line-height:1.45}
.home-watch{margin:18px 0 10px;padding:10px 14px;border:1px solid var(--hair-2);border-radius:8px;font-size:14.5px;line-height:1.5;color:var(--ink-2)} .home-watch b{color:var(--ink)}
.home-split{margin:6px 0 10px;font-size:14px;line-height:1.5;color:var(--ink-2)}
.home-verdict{margin:0;padding:7px 10px;border-radius:6px;font-size:13.5px;line-height:1.45;color:var(--ink)} .home-verdict[data-verdict=buy]{background:var(--up-fill)} .home-verdict[data-verdict=buy] b{color:var(--up)} .home-verdict[data-verdict=watch]{background:var(--down-fill)} .home-verdict[data-verdict=watch] b{color:var(--down)}
.home-idea.watched{border-style:dashed}
.home-alt{display:flex;flex-direction:column;gap:8px;padding:10px 12px;border:1px dashed var(--hair-2);border-radius:6px} .home-alt-h{margin:0;font-size:14px;line-height:1.5;color:var(--ink-2)} .home-alt-h b{color:var(--ink)} .home-alt-note,.home-alt-none{margin:0;font-size:13px;line-height:1.45;color:var(--soft)}
.home-why-not{margin:0;font-size:14px;line-height:1.5;color:var(--ink-2)} .home-why-not b,.home-idea.watched .home-why b{color:var(--ink)}
.home-note{margin:14px 0 0;padding:10px 14px;border-radius:8px;background:var(--warn-fill);font-size:14px;color:var(--ink)}
.home-results .home-rules-wrap{overflow-x:auto}
.home-results .home-rules{width:100%}
.home-results .home-rules .row-note{display:block}
@media (max-width:700px){
 .home-results .home-rules thead{display:none}
 .home-results .home-rules{display:block;min-width:0} .home-results .home-rules tbody{display:block}
 .home-results .home-rules tr{display:grid;grid-template-columns:1fr 1fr;gap:6px 14px;padding:10px 0;border-bottom:1px solid var(--hair)}
 .home-results .home-rules td{display:block;height:auto;border:0;padding:0;text-align:left}
 .home-results .home-rules td:first-child,.home-results .home-rules td[data-no-trades]{grid-column:1/-1}
 .home-results .home-rules td[data-h]::before{content:attr(data-h);display:block;font:600 11px var(--sans);letter-spacing:.06em;text-transform:uppercase;color:var(--soft)}
}
.home-results .home-early{margin:10px 0 0;color:var(--soft);font-size:14px}
.home-results .home-system{margin:12px 0 0;padding-top:12px;border-top:1px solid var(--hair);color:var(--ink-2);font-size:14px}
.home-learn{display:grid;grid-template-columns:repeat(auto-fill,minmax(220px,1fr));gap:12px}
.home-learn a{display:flex;flex-direction:column;gap:6px;padding:14px;border:1px solid var(--hair-2);border-radius:8px;background:var(--surface);text-decoration:none}
.home-learn b{font-size:15px} .home-learn span{font-size:14px;color:var(--ink-2);line-height:1.45}
.home-learn svg{width:100%;height:56px}
.home-learn .ln{fill:none;stroke-width:2.5;stroke-linejoin:round}
.home-learn .ln.pullback{stroke:var(--fam-pullback)} .home-learn .ln.breakout{stroke:var(--fam-breakout)} .home-learn .ln.drift{stroke:var(--fam-drift)}
.home-learn .lvl{stroke:var(--dash-ink);stroke-dasharray:4 4}
.home-learn .bar{fill:var(--fam-improving)}
.home-foot{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:12px;margin:24px 0 16px;padding-top:18px;border-top:1px solid var(--hair)}
.home-foot a.go{font:600 13.5px var(--sans);color:var(--accent-ink);background:var(--accent);border-radius:6px;padding:9px 14px;text-decoration:none}
.home-disclaimer{margin:0 0 40px;font-size:13px;color:var(--soft);line-height:1.5;max-width:820px}
@media (max-width:600px){.home-day h2{font-size:24px}}
/* The orders still waiting for their price on Home and Tonight, from the operator's answers of 2026-11-16 */
.wo{margin:16px 0 4px;min-width:0}
.wo-head{display:flex;justify-content:space-between;align-items:center;gap:10px;flex-wrap:wrap}
.wo-title{margin:0;font:600 16px var(--sans);color:var(--ink)}
.wo-nav{display:flex;align-items:center;gap:6px}
.wo-count{font-size:13px;color:var(--soft);font-variant-numeric:tabular-nums;margin-right:4px}
.wo-arrow{width:34px;height:34px;border:1px solid var(--hair-2);border-radius:50%;background:var(--surface);color:var(--ink);font-size:20px;line-height:1;cursor:pointer}
.wo-arrow:disabled{opacity:.4;cursor:default}
.wo-said{margin:4px 0 10px;font-size:14px;line-height:1.5;color:var(--ink-2)}
.wait-cash{margin:8px 0 12px;font-size:14px;line-height:1.5;color:var(--ink-2)} .wait-cash ul{margin:0;padding:0;list-style:none} .wait-cash p{margin:0;max-width:90ch} .wait-cash b{color:var(--ink)}
.wo-chips{display:flex;flex-wrap:wrap;gap:6px;margin:0 0 10px}
.wo-chip{font:600 12.5px var(--sans);padding:3px 9px;border:1px solid var(--hair-2);border-radius:12px;background:var(--surface);color:var(--ink);cursor:pointer;font-variant-numeric:tabular-nums}
.wo-chip span{font-weight:400;color:var(--ink-2);margin-left:5px}
.wo-chip.near{background:var(--wait-fill);border-color:var(--wait)}
.wo-chip.in-view{box-shadow:0 0 0 2px var(--accent)}
.wo-track{display:grid;grid-auto-flow:column;grid-auto-columns:calc((100% - 36px)/4);gap:12px;overflow-x:auto;scroll-snap-type:x mandatory;overscroll-behavior-x:contain;padding:2px 2px 8px;scrollbar-width:thin}
.wo-track:focus-visible{outline:2px solid var(--accent);outline-offset:2px}
.wo-track>.wo-card{scroll-snap-align:start}
.wo-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:12px}
.wo-odds{margin:0;font-size:13px;line-height:1.45;color:var(--ink-2)} .wo-odds[data-bought]{font-weight:600;color:var(--ink)}
.oc-none{margin:0;font-size:13.5px;color:var(--soft)}
.copy-field{font:inherit;color:inherit;background:transparent;border:0;border-bottom:1px dotted var(--ink-2);border-radius:0;padding:0;margin:0;cursor:pointer;overflow-wrap:anywhere}
.copy-field:hover{border-bottom-style:solid} .copy-field[data-copied]::after{content:" copied";color:var(--up)}
.oc-lede{margin:0 0 12px;color:var(--ink-2);font-size:13.5px} .oc-actions{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:0 0 14px} .oc-btn{font:600 13px var(--sans);color:var(--ink);background:transparent;border:1px solid var(--hair);border-radius:8px;padding:8px 14px;cursor:pointer} .oc-copied{font-size:12.5px;color:var(--up)}
.oc-tabs{display:flex;border-bottom:1px solid var(--hair);overflow-x:auto;margin:0 0 12px} .oc-tab{background:transparent;border:0;border-bottom:3px solid transparent;padding:10px 18px 9px;text-align:left;cursor:pointer;color:var(--ink-2);white-space:nowrap} .oc-tab.on{color:var(--ink);border-bottom-color:var(--ink)} .oc-tab-n{font:600 14px var(--sans)} .oc-tab small{display:block;font:400 12px var(--sans);color:var(--ink-2)} .oc-paper{font:600 10.5px var(--sans);border:1px dashed var(--hair);border-radius:999px;padding:0 6px;margin-left:6px}
.oc-chips{display:flex;gap:8px;flex-wrap:wrap;padding:12px 0} .oc-chip{background:transparent;border:1px solid var(--hair);border-radius:999px;padding:4px 12px;font:600 12.5px var(--sans);color:var(--ink-2);cursor:pointer} .oc-chip.on{color:var(--ink);border-color:var(--ink)}
.oc-strip{display:grid;grid-auto-flow:column;grid-auto-columns:minmax(0,1fr);border:1px solid var(--hair);border-radius:8px;margin:0 0 12px} .oc-n{padding:12px 14px;border-left:1px solid var(--hair)} .oc-n:first-child{border-left:0} .oc-n b{display:block;font-size:22px;font-family:var(--serif,inherit)} .oc-n span{font-size:13px;color:var(--ink-2)} .oc-n-new b,.oc-n-clear-again b{color:var(--up)} .oc-n-sold b,.oc-n-held-back b{color:var(--wait)}
.oc-group{display:flex;align-items:center;gap:10px;margin:14px 0 2px} .oc-group h3{margin:0;font-size:16px} .oc-count{font:700 12px var(--sans);border:1px solid var(--hair);border-radius:999px;padding:1px 9px} .oc-tag{font:700 11px var(--sans);border-radius:6px;padding:2px 8px;border:1px solid var(--hair)} .oc-group .oc-tag:first-child{background:var(--up-fill);color:var(--up);border-color:var(--up)} .oc-group .oc-tag.oc-tag-back:first-child{background:var(--wait-fill);color:var(--wait);border-color:var(--wait)} .oc-glede{margin:0 0 8px;color:var(--ink-2);font-size:13px}
.oc-tbl tr.oc-told td{border-bottom:0;padding-bottom:2px} .oc-tbl tr.oc-news td{padding-top:0}
.oc-tbl{width:100%;border-collapse:collapse;font-size:14px;margin-bottom:10px} .oc-tbl th{font-size:11.5px;letter-spacing:.04em;text-transform:uppercase;color:var(--ink-2);text-align:left;padding:8px 10px;border-bottom:1px solid var(--hair);font-weight:600} .oc-tbl th.r{text-align:right} .oc-tbl td{padding:10px;border-bottom:1px solid var(--hair);vertical-align:top} .oc-tbl td small{display:block;color:var(--ink-2);font-size:12px} .oc-tbl td.r{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap} .oc-order b{display:block} .oc-stock a{font-weight:700} .oc-stop{color:var(--down)} .oc-aim{color:var(--up)}
.oc-nones{display:flex;gap:18px;flex-wrap:wrap;margin:10px 0;color:var(--ink-2);font-size:13.5px} .oc-nones b{color:var(--ink)} .oc-nones[hidden],.oc-none[hidden],.oc-list[hidden]{display:none} .oc-could{padding:12px 0;border-top:1px solid var(--hair);color:var(--ink-2);font-size:14px} .oc-could>summary{cursor:pointer} .oc-could b{color:var(--ink)}
@media (max-width:700px){.oc-tabs{display:grid;grid-template-columns:1fr 1fr;overflow:visible} .oc-tab{white-space:normal;padding:10px 8px 9px} .oc-strip{grid-auto-flow:row;grid-template-columns:repeat(2,minmax(0,1fr))} .oc-tbl tr.oc-told{border-bottom:0;padding-bottom:4px} .oc-tbl tr.oc-news{padding-top:0} .oc-tbl tr.oc-news td::before{display:none} .oc-n:nth-child(odd){border-left:0} .oc-n{border-top:1px solid var(--hair)} .oc-n:first-child,.oc-n:nth-child(2){border-top:0} .oc-tbl thead{display:none} .oc-tbl,.oc-tbl tbody{display:block} .oc-tbl tr{display:grid;grid-template-columns:1fr 1fr;gap:6px 12px;padding:10px 0;border-bottom:1px solid var(--hair)} .oc-tbl td{border:0;padding:0;text-align:left!important;white-space:normal!important} .oc-tbl td.oc-stock,.oc-tbl td[colspan]{grid-column:1/-1} .oc-tbl td:not(.oc-stock)::before{content:attr(data-label);display:block;font:600 10.5px var(--sans);letter-spacing:.04em;text-transform:uppercase;color:var(--ink-2)}}
@media print{body *{visibility:hidden} .oc-card,.oc-card *{visibility:visible} .oc-card{position:absolute;left:0;top:0;width:100%} .oc-actions,.oc-tabs,.oc-chips{display:none} .oc-could{display:none}}
.wo-card{display:grid;grid-template-rows:subgrid;grid-row:span 14;row-gap:8px;align-items:start;position:relative;padding:14px 16px;border:1px solid var(--hair-2);border-radius:8px;background:var(--surface);min-width:0}
.wo-card.fam-edge{border-left-width:4px}
.wo-card[hidden],.wo-chip[hidden]{display:none}
.wo-card a.home-ticker{justify-self:start;text-decoration:none;color:var(--ink)}
.wo-badge{display:flex;flex-wrap:wrap;align-items:center;gap:4px 8px}
.wo-state{font-size:12px;font-weight:600;color:var(--wait)}
.wo-cond,.wo-box{margin:0;padding:8px 10px;border:1px solid var(--wait);border-radius:6px;background:var(--wait-fill);font-size:13.5px;line-height:1.45;color:var(--ink)}
.wo-bar-track{height:8px;border-radius:4px;background:var(--s1);overflow:hidden}
.wo-fill{height:8px;border-radius:4px;background:var(--wait)}
.wo-bar-labels{display:flex;justify-content:space-between;gap:8px;margin:4px 0 0;font-size:12.5px;color:var(--ink-2);font-variant-numeric:tabular-nums}
.wo-plan .buy{color:var(--ink)} .home-prices.wo-plan div[data-plan]{flex-wrap:wrap}
.wo-placed{margin:0;min-height:calc(2em * 1.45);font-size:13px;line-height:1.45;color:var(--ink-2)}
.wo-card .home-plan{align-self:end;justify-self:start}
/* When a screen answered from its drawing was drawn: one quiet line where nothing has changed since, a box while a newer one is drawn */
.page-earlier{margin:0 0 12px;padding:8px 12px;border:1px solid var(--hair-2);border-radius:6px;background:var(--surface);font-size:13.5px;line-height:1.45;color:var(--ink)}
.page-earlier.stands{margin:0 0 8px;padding:0;border:0;background:none;font-size:13px;color:var(--ink-2)}
/* What a press came to, beside its control while the page is drawn again */
.press-said{margin:6px 0 0;font-size:13.5px;line-height:1.45;color:var(--ink)} .press-said p{margin:0}
/* The stocks bought on the latest trading day, above the waiting orders, from the operator's correction of 2026-12-01 */
.bt-chips{display:flex;flex-wrap:wrap;gap:6px;margin:6px 0 10px}
.bt-chip{font:600 12.5px var(--sans);padding:3px 9px;border:1px solid var(--up);border-radius:12px;background:var(--up-fill);color:var(--ink);font-variant-numeric:tabular-nums}
.bt-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:12px;align-items:start}
.bt-card{display:flex;flex-direction:column;gap:8px;padding:14px 16px;border:1px solid var(--hair-2);border-radius:8px;background:var(--surface);min-width:0}
.bt-card.fam-edge{border-left-width:4px}
.bt-card a.home-ticker{align-self:flex-start;text-decoration:none;color:var(--ink)}
.bt-state{font-size:12px;font-weight:600;color:var(--up)}
.bt-box{margin:0;padding:8px 10px;border:1px solid var(--up);border-radius:6px;background:var(--up-fill);font-size:13.5px;line-height:1.45;font-weight:600;color:var(--ink);font-variant-numeric:tabular-nums}
.bt-money{margin:0;font-size:13px;line-height:1.45;color:var(--ink-2);font-variant-numeric:tabular-nums}
.bt-card .home-plan{align-self:flex-start}
/* A waiting order whose stock met the rules again, and the stocks met again while a bought trade holds them, from the operator's correction of 2026-11-23 */
.wo-again{display:inline-block;font:600 11px var(--sans);color:var(--accent);border:1px solid var(--accent);border-radius:999px;padding:0 7px;white-space:nowrap}
.wo-chip .wo-again{margin-left:6px}
/* An order the news holds back on the next morning it could buy: its badge, and the mark on its chip, its idea's card and its row on Plans */
.wo-state.wo-stopped{padding:1px 8px;border:1px solid var(--wait);border-radius:999px;background:var(--wait-fill)} .wo-again.wo-back,.r-again.r-back{color:var(--wait);border-color:var(--wait);background:var(--wait-fill)}
.wo-chip[data-held-back=true]{border-style:dashed} .wo-news{min-width:0} .home-marks{display:flex;flex-direction:column;align-items:flex-end;gap:4px}
.wo-again-line{margin:0;font-size:13.5px;line-height:1.45;color:var(--ink)}
.again-idea .home-idea-h,.also-held .home-idea-h{align-items:center} .again-line{margin:0;font-size:14px;line-height:1.5;color:var(--ink)}
.again-fold summary{cursor:pointer;font:600 13.5px var(--sans);color:var(--ink-2)} .again-fold .card-why{margin:8px 0 0}
.wo-card .card-why{margin:0}
.wo-card .card-why h5{margin:0 0 4px;font:600 11.5px var(--sans);letter-spacing:.1em;text-transform:uppercase;color:var(--soft)}
.held-rows{margin:16px 0 4px}
.held-rows h5{margin:0 0 6px;font:600 16px var(--sans);color:var(--ink)}
.held-list{list-style:none;margin:0;padding:0;border-top:1px solid var(--hair-2)}
.held-row{display:flex;flex-wrap:wrap;align-items:baseline;gap:4px 12px;padding:8px 0;border-bottom:1px solid var(--hair);font-size:14px;color:var(--ink-2)}
.held-row a.home-ticker{text-decoration:none;color:var(--ink);font-weight:600}
.held-row .held-label{color:var(--ink);font-weight:600}
.held-row .held-go{margin-left:auto}
@media (max-width:1100px){.wo-track{grid-auto-columns:calc((100% - 24px)/3)}}
@media (max-width:600px){.wo-track{grid-auto-columns:84%}.wo-placed{font-size:12px}}
/* waiting by setup: begin. Waiting to buy's row of setup chips and its cards' own rows; every class they write is selected here alone. */
.waiting-orders .wo-track,.waiting-orders .wo-grid{grid-template-rows:repeat(14,auto)}
.wo-card .odds .glance>div{grid-template-columns:1fr;gap:3px}
.wo-setup-bar{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin:2px 0 10px}
.wo-setup-input{position:absolute;opacity:0;width:1px;height:1px;margin:0;pointer-events:none}
.wo-setup-chip{display:inline-flex;align-items:center;gap:7px;flex:none;white-space:nowrap;border:1px solid var(--hair-2);border-radius:999px;padding:5px 12px;font:600 13.5px var(--sans);color:var(--ink);background:var(--surface);cursor:pointer}
.wo-setup-count{font:700 11.5px var(--sans);border-radius:999px;padding:1px 6px;background:var(--plot);color:var(--ink)}
.wo-setup-input:checked+.wo-setup-chip{border-width:2px;padding:4px 11px;color:var(--ink)}
.wo-setup-input:checked+.wo-setup-chip[data-setup='all']{background:var(--plot);border-color:var(--ink)}
.wo-setup-input:checked+.wo-setup-chip[data-family='pullback']{background:var(--fam-pullback-tint);border-color:var(--fam-pullback)} .wo-setup-input:checked+.wo-setup-chip[data-family='breakout']{background:var(--fam-breakout-tint);border-color:var(--fam-breakout)}
.wo-setup-input:checked+.wo-setup-chip[data-family='drift']{background:var(--fam-drift-tint);border-color:var(--fam-drift)} .wo-setup-input:checked+.wo-setup-chip[data-family='fundamentals']{background:var(--fam-fundamentals-tint);border-color:var(--fam-fundamentals)}
.wo-setup-input:checked+.wo-setup-chip[data-family='heavyweight']{background:var(--fam-heavyweight-tint);border-color:var(--fam-heavyweight)} .wo-setup-input:checked+.wo-setup-chip[data-family='dip']{background:var(--fam-dip-tint);border-color:var(--fam-dip)}
.wo-setup-input:checked+.wo-setup-chip[data-family='quality']{background:var(--fam-quality-tint);border-color:var(--fam-quality)} .wo-setup-input:checked+.wo-setup-chip[data-family='improving']{background:var(--fam-improving-tint);border-color:var(--fam-improving)}
.wo-setup-input:focus-visible+.wo-setup-chip{outline:2px solid var(--ink);outline-offset:2px}
.wo-co{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;min-width:0}
.wo-rev{min-width:0}
.wo-rev-chip{white-space:nowrap}
.wo-why{min-width:0}
.wo-fold>summary{cursor:pointer;font:600 13px var(--sans);line-height:1.45;color:var(--ink-2)}
.wo-panel{position:absolute;left:0;right:0;bottom:0;top:45%;overflow:auto;padding:10px 14px 12px;border-top:2px solid var(--hair-2);border-radius:0 0 8px 8px;background:var(--surface);z-index:2}
.wo-close{float:right;margin:0 0 6px 8px;font:600 12px var(--sans);padding:2px 9px;border:1px solid var(--hair-2);border-radius:6px;background:var(--surface);color:var(--ink);cursor:pointer}
.wo-none{margin:0;font-size:13px;line-height:1.45;color:var(--soft)}
@media (max-width:600px){.wo-setup-bar{flex-wrap:nowrap;overflow-x:auto;padding-bottom:4px}}
/* waiting by setup: end */
/* Paper trading by revisions */
.pick-bar{display:flex;flex-wrap:wrap;gap:14px 22px;align-items:flex-end;padding:12px 14px;border:1px solid var(--hair-2);border-top:3px solid var(--accent);border-radius:10px;background:var(--surface);margin:18px 0 0}
.pick-bar label{display:flex;flex-direction:column;gap:5px;font:600 11px var(--sans);letter-spacing:.1em;text-transform:uppercase;color:var(--soft)}
.pick-bar select{min-height:38px;padding:0 10px;border-radius:6px;border:1px solid var(--hair-2);background:var(--page);color:var(--ink);font:500 14px var(--sans);text-transform:none;letter-spacing:0;text-overflow:ellipsis}
.pick-bar label{flex:1 1 300px;min-width:0;max-width:520px}
.vstate{display:inline-flex;align-items:center;font:600 11.5px var(--sans);border-radius:999px;padding:2px 9px;white-space:nowrap}
.vstate.run{background:var(--up);color:var(--surface)}
.vtag{display:inline-flex;gap:6px;align-items:center;font-size:12.5px;color:var(--ink-2);border:1px solid var(--hair-2);border-radius:999px;padding:2px 10px;text-decoration:none;margin-top:4px}
.plan-box{display:grid;grid-template-columns:150px 1fr;gap:0;border:1px solid var(--hair-2);border-radius:8px;overflow:hidden;margin:14px 0 6px}
.plan-box>div{padding:9px 12px;border-top:1px solid var(--hair);font-size:14.5px;line-height:1.45}
.plan-box>div:nth-child(-n+2){border-top:0}
.plan-box .k{font-weight:600;color:var(--ink);background:var(--page)}
.plan-box .v{color:var(--ink-2)}
.plan-box .chg{background:color-mix(in srgb,var(--accent) 9%,var(--surface))}
.chg-tag{display:inline-block;margin-left:6px;font:600 11px var(--sans);color:var(--ink);text-transform:uppercase;letter-spacing:.06em}
.plan-foot{font-size:13.5px;color:var(--soft);margin:6px 0 0}
.tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:10px;margin:16px 0 6px}
.tiles div{border:1px solid var(--hair-2);border-radius:8px;padding:10px 12px;background:var(--surface)}
.tiles b{display:block;font:600 21px var(--sans);font-variant-numeric:tabular-nums;color:var(--ink)}
.tiles div>span{display:block;font-size:13px;color:var(--soft)}
/* Paper trading's four pages, from 24.57: the rules as links, each list a section or a fold with its count, and the cards */
.rule-links{display:flex;flex-wrap:wrap;gap:8px;margin:0 0 14px}
.rule-link{font:600 13.5px var(--sans);padding:6px 14px;border:1px solid var(--hair-2);border-radius:999px;background:var(--surface);color:var(--ink-2);text-decoration:none}
.rule-link[aria-current]{border-color:var(--ink);color:var(--ink)}
.rule-back{margin:0 0 12px;font-size:14px}
.rule-list{margin:20px 0 0;border-top:1px solid var(--hair);padding-top:14px}
.rule-list-h{display:flex;align-items:center;gap:10px;margin:0 0 2px}
.rule-list-h h3{margin:0;font-size:17px}
.rule-list .count{font:700 12.5px var(--sans);font-style:normal;font-variant-numeric:tabular-nums}
.rule-list-h .count{border:1px solid var(--hair-2);border-radius:999px;padding:1px 9px}
details.rule-list>summary{cursor:pointer;font-size:15px;color:var(--ink-2)}
details.rule-list>summary b{color:var(--ink)}
details.rule-list[open]>summary{margin:0 0 10px}
.paper-guide{margin:12px 0 0}
.running-line+.paper-span{margin-top:12px}
.setup-tiles a .fam-tag{display:inline-flex;align-items:center;gap:6px}
.setup-tiles a .fam-tag .fam-swatch{display:inline-block;flex:none}
.vbtn b{text-decoration:underline;text-underline-offset:3px}
.paper-began{stroke:var(--ink-2);stroke-width:1;stroke-dasharray:2 4}
.setup-tiles a .tile-quiet{margin-top:4px}
.setup-tiles a .tile-open{margin-top:8px;font-weight:600;color:var(--ink);text-decoration:underline}
.setup-tiles a .picker-name{font:600 14px var(--sans);color:var(--ink)}
.picker-tiles{grid-template-columns:repeat(auto-fill,minmax(220px,1fr))}
.not-placed{min-width:620px}
/* Accounts' open trades, the chips above choosing which rules' rows stand shown */
.on-chips .rule-link{display:inline-flex;align-items:center;gap:6px;cursor:pointer}
.on-chips .rule-link[aria-pressed='true']{border-color:var(--ink);color:var(--ink)}
.on-chips .fam-swatch{display:inline-block;flex:none}
.on-untaken{margin-top:10px}
.on-untaken>summary{cursor:pointer;font-size:14px;color:var(--ink-2)}
/* Accounts as a statement: the summary, the open and closed trades with their subtotals, a row that does not add up in red */
.statement{min-width:760px;font-variant-numeric:tabular-nums}
.statement .st-rule{display:inline-flex;align-items:center;gap:6px;font-weight:600;color:var(--ink)}
.statement tr[data-total] td,.statement tr.st-sub td{font-weight:600;border-top:1px solid var(--hair-2)}
.statement tr.st-group th{text-align:left;font:600 14px var(--sans);color:var(--ink);padding-top:14px}
.statement tr.st-group td{padding-top:14px;color:var(--ink-2)}
.statement tr.st-group .fam-swatch,.ls-row .fam-swatch{display:inline-block;margin-right:6px}
.statement tr.adds-no td{background:var(--down-fill);color:var(--down)}
.statement .adds-miss{display:block;font-size:12.5px;font-weight:600;color:var(--down);margin-top:2px;white-space:normal}
h3.st-h{margin:18px 0 6px;font:600 16px var(--sans);color:var(--ink)}
p.statement-check{margin:6px 0 4px;font-size:13px;color:var(--soft)}
.st-untaken{margin-top:8px}
p.sub-l{margin:0 0 8px;font-size:13.5px;color:var(--soft)}
.row-note{display:block;font-size:12.5px;color:var(--soft);margin-top:2px;white-space:normal}
.left-list{margin:6px 0 0;padding:0;list-style:none}
.left-list li{padding:8px 12px;border:1px solid var(--hair-2);border-left:4px solid var(--accent);border-radius:6px;margin:6px 0;font-size:14px;background:var(--surface)}
.left-list li.cx{border-left-color:var(--s3)} .left-list li.sd{border-left-color:var(--ink-2)}
.setup-tiles a{display:block;border:1px solid var(--hair-2);border-left:4px solid var(--hair-2);border-radius:8px;padding:10px 12px;color:var(--ink);text-decoration:none;background:var(--surface)}
.setup-tiles a b{display:block;font:600 19px var(--sans);font-variant-numeric:tabular-nums;margin:4px 0 2px}
.setup-tiles a span{display:block;font-size:12.5px;color:var(--soft)}
.setup-tiles a.revision-tile>b{font-size:24px;margin:4px 0 0}
.setup-tiles a.revision-tile .pt-fund{font-size:12.5px;color:var(--soft);font-variant-numeric:tabular-nums;margin:0 0 4px}
.setup-tiles a.revision-tile .pt-fund span,.setup-tiles a.revision-tile>b span{display:inline;font-size:inherit}
.setup-tiles a :is(span,b) [data-count-of],.judge-tiles .tile :is(span,b) [data-count-of],.idx-tiles :is(span,b) [data-count-of]{display:inline;font-size:inherit;color:inherit}
.running-line{margin:8px 0 0;font-size:14.5px;color:var(--ink-2)}
.running{display:flex;flex-wrap:wrap;align-items:center;gap:8px 16px;margin:0 0 4px;padding:12px 16px;border:2px solid var(--up);border-radius:10px;background:var(--up-fill)}
.running .big{font:600 19px var(--sans);color:var(--ink)}
.running .was{flex-basis:100%;font-size:13.5px;color:var(--ink-2)}
.rev-tile{display:block;font:600 13px var(--sans);color:var(--up);margin-top:2px}
.vbtn{cursor:pointer;display:inline-flex;gap:8px;align-items:baseline;color:var(--ink);text-decoration:none}
.vbtn:focus-visible{outline:2px solid var(--accent);outline-offset:2px}
.vtable{min-width:760px}
.vtable .vres{min-width:13.5em}
.vtable .vres .vres-line,.vtable .vres .row-note,.vtable .vres .too-few{display:block;white-space:nowrap}
.vtable .vpast{width:8.5em;max-width:9em;white-space:normal}
.vtable .vpast .pill{white-space:normal;display:inline-block;max-width:100%;border-radius:6px;line-height:1.35}
.pager{display:flex;flex-wrap:wrap;justify-content:space-between;align-items:center;gap:8px 16px;margin:8px 0 0;font-size:13px;color:var(--soft)}
.pager .pg{display:inline-flex;gap:10px;align-items:center}
.pager .pg b{color:var(--ink-2);font-weight:600}
.pager .pg-btn{font:500 13px var(--sans);padding:4px 10px;border-radius:6px;border:1px solid var(--hair-2);background:var(--surface);color:var(--ink);text-decoration:none}
.pager .pg-btn[aria-disabled='true']{opacity:.45}
.left-notes{margin:10px 0 0}
.left-notes .vtag{margin-left:8px}
.tag-stack{display:inline-flex;flex-direction:column;align-items:flex-end;gap:3px}
@media (max-width:640px){.plan-box{grid-template-columns:1fr}.plan-box>div:nth-child(2){border-top:0}.plan-box .k{border-top:1px solid var(--hair)}.pick-bar label{width:100%}}
/* Plans: six boxes in one row with the market check's the widest, the market prices in one card, every plan in one list beside the
   plan chosen, the setups one table row each, and the page's words in a fold. */
.tn{display:grid;gap:14px;min-width:0}
.tn>*{min-width:0}
.tn h2{font:700 19px/1.3 var(--sans);margin:0}
.tn-sub{margin:4px 0 0;color:var(--ink-2);font-size:14px;max-width:80ch}
.tn .pp-note{color:var(--soft);font-size:13px}
.tn-glance{display:grid;grid-template-columns:minmax(0,2.3fr);grid-auto-flow:column;grid-auto-columns:minmax(0,1fr);gap:12px}
.g-tile{display:flex;flex-direction:column;gap:4px;background:var(--surface);border:1px solid var(--hair);border-top:3px solid var(--accent);border-radius:8px;padding:10px 14px;color:var(--ink);text-decoration:none;text-align:left;font:inherit;cursor:pointer;min-width:0}
.g-tile:hover{border-color:var(--hair-2)}
.g-tile.g-ai{border-top-color:var(--research)}
.g-tile.g-two{padding:0;cursor:default}
.g-press{display:flex;flex-direction:column;gap:4px;padding:10px 14px 0;border:0;background:none;color:inherit;text-align:left;font:inherit;cursor:pointer;min-width:0}
.g-more{padding:0 14px 10px;font-size:13px;line-height:1.45}
.g-alone{grid-template-columns:minmax(0,320px);grid-auto-flow:row}
.g-k{font:600 11.5px var(--sans);letter-spacing:.09em;text-transform:uppercase;color:var(--soft)}
.g-v{font:700 22px/1.2 var(--sans)}
.g-v.small{font-size:17px;line-height:26px}
.g-wide .g-v{font-size:17px}
.g-v.healthy{color:var(--up)} .g-v.mixed{color:var(--wait)} .g-v.weak{color:var(--down)}
.g-s{font-size:13px;color:var(--ink-2);line-height:1.45;overflow-wrap:anywhere}
.g-gauge{position:relative;display:block;height:6px;border-radius:3px;background:var(--plot);border:1px solid var(--hair);margin:2px 0}
.g-gauge i{position:absolute;inset:0 auto 0 0;background:var(--up);border-radius:3px}
.g-gauge i.mixed{background:var(--wait)} .g-gauge i.weak{background:var(--down)}
.g-gauge b{position:absolute;top:-4px;bottom:-4px;width:2px;background:var(--ink)}
.card.tn-markets{margin:0;padding:10px 14px}
.tn-markets>.card-h,.tn-markets>.card-h>div,.tn-markets>.card-b,.tn-markets .card-summary{display:inline}
.tn-markets>.card-h .lbl{display:none}
.tn-markets>.card-h h2{display:inline;margin-right:6px;font:700 13px/1.6 var(--sans);color:var(--ink)}
.tn-markets .card-summary{font-size:13px;line-height:1.6;color:var(--ink-2)}
.pl-filter{display:flex;gap:8px;flex-wrap:wrap;margin:14px 0 12px}
.pl-filter button,.pl-filter a{text-decoration:none;font:600 13.5px var(--sans);color:var(--ink);background:var(--surface);border:1px solid var(--hair-2);border-radius:999px;padding:5px 12px;cursor:pointer}
.pl-list [hidden]{display:none}
.pl-list.all .pl-more{display:none}
.ld-pos{display:flex;gap:10px;align-items:center;justify-content:flex-end;flex-wrap:wrap;font-size:13px;color:var(--soft);margin:0 0 8px}
.ld-step{font:600 13px var(--sans);color:var(--ink);background:var(--surface);border:1px solid var(--hair-2);border-radius:6px;padding:4px 10px;text-decoration:none;white-space:nowrap}
.ld-step[aria-disabled]{opacity:.45}
.pl-filter button.on,.pl-filter a.on{border:2px solid var(--ink);background:var(--plot);padding:4px 11px}
.pl-filter button[disabled]{opacity:.5;cursor:default}
.pl-filter .n{font:700 11.5px var(--sans);background:var(--plot);border-radius:999px;padding:1px 6px;margin-left:4px}
.pl-grid{display:grid;grid-template-columns:minmax(0,400px) minmax(0,1fr);gap:18px;align-items:start}
.pl-list{border:1px solid var(--hair);border-radius:8px;overflow:hidden;max-height:calc(100vh - 140px);overflow-y:auto;position:sticky;top:80px}
.pl-g{font:600 11.5px var(--sans);letter-spacing:.08em;text-transform:uppercase;color:var(--soft);padding:10px 12px 6px;background:var(--panel);border-bottom:1px solid var(--hair)}
.pl-row{display:grid;grid-template-columns:minmax(0,1fr) auto;grid-template-areas:"t fig" "co fig" "fam fig";gap:0 10px;width:100%;text-align:left;background:var(--surface);border-bottom:1px solid var(--hair);border-left:4px solid transparent;padding:9px 12px;color:var(--ink);text-decoration:none;box-sizing:border-box}
.pl-row:hover{background:var(--plot)}
.pl-row.on{background:var(--plot);border-left-color:var(--ink)}
.pl-list:not(.all) .pl-row.pl-extra{display:none}
.r-t{grid-area:t;font:700 15px var(--sans)}
.r-co{grid-area:co;font-size:12.5px;color:var(--soft);white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.r-fam{grid-area:fam;font-size:12.5px;color:var(--ink-2);display:flex;align-items:center;gap:6px;flex-wrap:wrap}
.r-fig{grid-area:fig;align-self:center;text-align:right;font:700 14px var(--sans)}
.r-fig small{font:500 12px var(--sans);color:var(--soft)}
.r-again{font:600 11px var(--sans);border:1px solid var(--hair-2);border-radius:999px;padding:0 6px}
.pl-more{display:block;width:100%;text-align:left;padding:8px 12px;font:inherit;font-size:12.5px;color:var(--soft);background:var(--surface);border:0;border-bottom:1px solid var(--hair);cursor:pointer}
.pl-plan{background:var(--surface);border:1px solid var(--hair);border-left:5px solid var(--hair-2);border-radius:8px;padding:16px 20px 20px;min-width:0}
.pl-back{display:none}
.pp-h{display:flex;justify-content:space-between;gap:12px;flex-wrap:wrap}
.pp-h h3{margin:0;font:700 24px/1.2 var(--sans)}
.pp-co{font:500 15px var(--sans);color:var(--soft)}
.pp-meta{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin:6px 0 0}
.pp-fam{display:inline-flex;align-items:center;gap:6px;font:600 13px var(--sans)}
.pp-meta .vtag{margin:0;white-space:nowrap}
.pp-st{font:600 12.5px var(--sans);color:var(--warn);border:1px solid var(--warn);border-radius:999px;padding:1px 9px}
.pp-links{display:flex;gap:14px;font-size:13.5px;align-items:flex-start}
.pp-cond,.pp-none{margin:14px 0 0;padding:10px 14px;border:1px solid var(--warn);background:var(--warn-fill);border-radius:8px;font-size:14.5px}
.pp-none{border-style:dashed}
.pp-ladder{margin:16px 0 4px}
.lad{position:relative;height:86px;margin:0;--lad-in:30px}
.lad-bar{position:absolute;left:0;right:0;top:26px;height:6px;border-radius:3px;background:var(--plot);border:1px solid var(--hair)}
.lad-m{position:absolute;top:18px;transform:translateX(-50%);display:flex;flex-direction:column;align-items:center;font-size:12px;white-space:nowrap}
.lad-m i{order:1;width:3px;height:22px;margin:0 0 3px;background:var(--ink)}
.lad-m b{order:2;font-weight:600;color:var(--ink-2)}
.lad-m em{order:3;font-style:normal;font-weight:700}
.lad-m.stop i{background:var(--down)}.lad-m.stop em{color:var(--down)}
.lad-m.buy i{background:var(--sup-ink)}.lad-m.buy em{color:var(--sup-ink)}
.lad-m.tp i{background:var(--res-ink)}.lad-m.tp em{color:var(--res-ink)}
.lad-m.now{top:0;flex-direction:row;gap:4px;align-items:flex-end}
.lad-m.now i{position:absolute;left:50%;top:16px;height:22px;margin:0;transform:translateX(-50%);background:var(--soft)}
.lad-m.now b{font-weight:600}
.pp-ladder figcaption{font-size:13px;color:var(--ink-2);margin-top:2px}
.pp-plan{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:10px;margin:14px 0 0}
.pp-plan>div{border:1px solid var(--hair);border-radius:8px;padding:10px 12px;background:var(--panel);min-width:0}
.pp-plan dt{font-size:12.5px;color:var(--soft)}
.pp-plan dd{margin:2px 0;font:700 19px var(--sans)}
.pp-plan dd.stop{color:var(--down)}.pp-plan dd.target{color:var(--up)}
.pp-plan small{font-size:12px;color:var(--soft)}
.pp-why{margin:14px 0 0;font-size:14px}
.pp-why p{margin:0}
.pp-facts{display:block;margin-top:4px;color:var(--soft);font-size:13px}
.pp-tabs{display:flex;gap:4px;flex-wrap:wrap;margin:16px 0 0;border-bottom:1px solid var(--hair)}
.pp-tabs button{font:600 13.5px var(--sans);background:none;border:0;border-bottom:3px solid transparent;padding:8px 12px;color:var(--ink-2);cursor:pointer}
.pp-tabs button.on{color:var(--ink);border-bottom-color:var(--ink)}
.pp-panel{display:none;padding-top:12px;font-size:14px;min-height:190px;min-width:0;overflow-wrap:anywhere}
.pp-panel.on{display:block}
.pl-plan .decision-card{max-width:none}
.pp-panel .card-plan>h5,.pp-panel .card-plan>.plan-tiles,.pp-panel .card-plan>.wo-box,.pp-panel .card-plan>.zone-wait{display:none}
.pp-panel .tbl-wrap{max-width:100%}
.st-tbl{width:100%}
.st-tbl tr.st-row>td small{display:block;color:var(--soft);font-size:12px;margin-left:16px}
.st-tbl tr.st-row.on>td{background:var(--plot)}
.st-tbl tr.st-open>td{padding:0;background:none}
.st-panel{padding:12px 16px 16px;border-left:4px solid var(--hair-2);background:var(--panel);min-width:0}
.st-panel>section.card{margin:10px 0 0;min-width:0}
.st-panel .status-pill{white-space:normal;max-width:100%}
.st-panel>section.family-card{margin:0;min-width:0}
.st-panel>section.family-card>.card-summary{margin:0 0 10px}
.sp-rows{list-style:none;margin:0 0 12px;padding:0;border-top:1px solid var(--hair)}
.sp-rows>li{border-bottom:1px solid var(--hair)}
.sp-line{display:flex;flex-wrap:wrap;align-items:baseline;gap:4px 12px;padding:8px 6px;color:var(--ink);text-decoration:none;font-size:14px}
.sp-line:hover{background:var(--plot)}
.sp-t{font:600 14px var(--mono,monospace);min-width:4.5em}
.sp-co{color:var(--soft);min-width:10em;flex:0 1 14em;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.sp-why{flex:1 1 16em;min-width:0;color:var(--ink-2)}
.sp-p{font-variant-numeric:tabular-nums;white-space:nowrap}
.sp-h{margin:4px 0 6px;font:600 11.5px var(--sans);letter-spacing:.1em;text-transform:uppercase;color:var(--soft)}
.on-test{margin-top:14px;padding-top:12px;border-top:1px solid var(--rule)}
.tn-words>details>summary{cursor:pointer;list-style:none}
.tn-words>details>summary h2{display:inline}
@media (max-width:1240px){.tn-glance:not(.g-alone){grid-template-columns:repeat(5,minmax(0,1fr));grid-auto-flow:row} .tn-glance .g-wide{grid-column:1/-1}}
@media (max-width:800px){.tn-glance:not(.g-alone){grid-template-columns:repeat(2,minmax(0,1fr));gap:8px} .tn-glance:not(.g-alone) .g-ai{grid-column:1/-1}}
@media (max-width:760px){
  .pl-grid{grid-template-columns:minmax(0,1fr)}
  .pl-list{position:static;max-height:none}
  .tn-plans .pl-plan{display:none}
  .tn-plans.sheet .pl-plan.on{display:block;position:fixed;inset:0;z-index:30;overflow:auto;border-radius:0;padding:14px 16px 24px}
  .tn-plans.sheet .pl-back{display:block;font:600 14px var(--sans);background:none;border:0;color:var(--ink);padding:0 0 10px;cursor:pointer}
  .pp-plan{grid-template-columns:1fr 1fr}
  .lad{--lad-in:26px}
  .tn-setups>.card-b>.tbl-wrap{overflow:visible}
  .st-tbl{width:100%;min-width:0}
  .st-tbl,.st-tbl>tbody,.st-tbl>tbody>tr,.st-tbl>tbody>tr>td{display:block;height:auto}
  .st-tbl>tbody>tr[hidden],.st-tbl>thead{display:none}
  .st-tbl>tbody>tr.st-row{display:grid;grid-template-columns:minmax(0,1fr) auto;column-gap:10px;padding:10px 4px;border-bottom:1px solid var(--hair)}
  .st-tbl>tbody>tr.st-row>td{padding:2px 0;border:0;white-space:normal}
  .st-tbl>tbody>tr.st-row>td:nth-child(2),.st-tbl>tbody>tr.st-row>td:nth-child(4){display:none}
  .st-tbl>tbody>tr.st-row>td:last-child{grid-column:2;grid-row:1 / span 3;align-self:start}
  .st-panel{padding:10px 8px 12px}
  .sp-co{flex:1 1 auto;min-width:0}
  .sp-why{flex-basis:100%}
}
""";
}
