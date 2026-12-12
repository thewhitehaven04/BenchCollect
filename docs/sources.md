# Sources

Per-source access notes. Record what is permitted, what the URL shapes are, and what
the request budget is. Facts verified by hand; date each check.

## Geekbench

Checked 2026-11-16.

### robots.txt, `browser.geekbench.com`

Cloudflare-managed block for `*`: `Allow: /`, `Content-Signal: search=yes,ai-train=no,
use=reference`. Roughly thirty AI-training crawlers are disallowed; none of them is us.

Site block for `*` disallows search endpoints only:

```
Disallow: /geekbench2/search
Disallow: /v4/cpu/search
Disallow: /v4/compute/search
Disallow: /v5/cpu/search
Disallow: /v5/compute/search
Disallow: /v6/cpu/search
Disallow: /v6/compute/search
Disallow: /v6/gpu/search
Disallow: /search
```

No `Crawl-delay` directive. `geekbench.com` has no search disallows; it is the marketing
host and is not a data source.

### Listing surface, observed

Captured 2026-11-16 from a real browser session, before the challenge dropped it.

| Element | Shape |
|---|---|
| Latest results | `/v7/cpu`, 30 result links per page |
| Pagination | `/v7/cpu?page=N`, links to page 100 present |
| Sort variants | `/v7/cpu/singlecore`, `/v7/cpu/multicore` |
| Result page | `/v7/cpu/<id>`, IDs are sequential integers (896723 and downward at audit time) |
| Row fields | System, chip with clock and core count, platform, upload date, single and multi score |
| Device charts | `/processor-benchmarks`, `/android-benchmarks`, `/ios-benchmarks`, `/mac-benchmarks` |
| Search | `/search` and `/v7/*/search`, disallowed by robots.txt and unused |

Sequential IDs mean enumeration does not depend on search. It does depend on the listing
pages for chip attribution, since IDs carry no chip information.

### Challenge behaviour, observed

- First navigation to `/v7/cpu` passed after the browser ran the challenge bundle.
- A second navigation, same browser and IP, was challenged again and did not resolve.
  The tab session was then lost and the browser reported no page.
- Conclusion: the bot score sits near the boundary. Success is probabilistic per
  navigation, and a challenge can terminate a run rather than merely delay it.
- `/session/new` is challenged as well, so authorisation sits behind the wall rather
  than in front of it. A Geekbench account session cannot bypass `cf_clearance`.
- Headed Chrome driven over CDP fails: `navigator.webdriver` is `true`, which the score
  reads. Passing would require suppressing automation flags, i.e. fingerprint forgery,
  which the policy excludes.
- Not attempted, and not to be attempted: entering account credentials through
  automation, patching navigator properties, stealth plugins, proxy rotation.
  Remaining non-forging option: the operator drives their own Chrome, clears the
  challenge manually, and the collector attaches to that cleared session at human pace.
  Grey, occasional batches only, never a scheduled job.

### Operator decision

Browser-driven collection is explicitly permitted by the project owner, with these limits:
human pace, one page at a time, no parallel tabs, no challenge-solving services, no proxy
rotation, no TLS or header forgery beyond using a stock browser, and no visits to paths
disallowed by `robots.txt`. A challenge that does not pass on its own stops the run; it is
never retried in a loop and never solved by automation.

Design consequence: the browser transport is a last-resort source, collected in small
sampled batches, and the project must work with SPEC alone if Geekbench batches fail.

### Plain HTTP client, blocked

Checked 2026-11-16 with a plain HTTP client and an identifying user agent.

| Request | Result |
|---|---|
| `GET /v7/cpu` | `403`, `cf-mitigated: challenge`, "Just a moment..." interstitial |
| `GET /v7/cpu/1` | `403` |
| `GET /robots.txt` | `200` (Cloudflare always exposes robots.txt) |

The zone is behind a Cloudflare managed challenge: a JavaScript challenge that needs a
real browser bundle to solve. This is not a rate limit and not a header or user-agent
check, so politeness settings cannot fix it.

Automated collection by a plain client would require circumvention: TLS fingerprint
spoofing, or a browser patched to hide its automation. Both are excluded by policy.

**Status:** the operator permits browser-driven collection, but every automated attempt
so far has been blocked — plain client, headed Chrome over CDP, and logged-out session
pages alike. The remaining non-forging option needs a human-cleared browser session and
yields occasional batches, not a scheduled crawl. Until that is proven, Geekbench is
treated as unavailable and SPEC carries the project.

### Consequences

- Search endpoints must not be used. Longest-match precedence makes the `Disallow`
  lines beat `Allow: /`.
- `/v7/cpu/search` is absent from the list while every earlier version's search path is
  present. Treat it as disallowed by intent until confirmed otherwise.
- Enumeration must therefore come from allowed listing or device pages, or from a
  curated chip list resolved against individual result pages. To be determined in
  phase 0; if no usable frame exists, coverage narrows to listing-page depth or we ask
  Geekbench for API access.
- Self-imposed rules, not site requirements: one request per host per fifteen seconds,
  identifiable user agent, and no wholesale republishing of the result set. Nothing in
  `robots.txt` or the content signals proscribes redistribution; that caution comes from
  ordinary copyright and, in the EU, the sui generis database right on the compilation.
  Re-read the terms if the project ever publishes derived bulk data rather than
  per-chip views with links to origin.

### To confirm in phase 0

- Whether any sanctioned access exists: Geekbench licensed data or a Browser API. Enquire
  before closing the source permanently.
- Whether a small, human-captured snapshot is acceptable as reference rows. It would not
  be a crawl, and it would not be fresh.

## SPEC CPU 2026

Audited 2026-11-16. Host: `www.spec.org`, plain Apache, no bot protection, HTTP 200 for all
static paths.

### robots.txt

```
User-agent: *
Crawl-delay: 5
Disallow: /cgi-bin/
Disallow: /includes/
Disallow: /auto/
Disallow: *.txt.rev*
Disallow: /gwpg/*eadme.txt
Disallow: /jhtest/
Disallow: /cpu2006/publications/SIGARCH-2007-03/
Disallow: /forums/
```

Consequences:

- **`/cgi-bin/` is disallowed** — the `osgresults` query CGI is explicitly "not intended for
  non-interactive use". The collector must not use it, even though it accepts a plain form
  POST and offers `format=csvdump`. It was probed during the audit before this file was
  read; it is off limits from here on.
- `Crawl-delay: 5` is published; with the project's 50% headroom that is **7.5 seconds**,
  under the **15-second floor**, so the floor governs on this host.
- The static results tree is allowed, and that is the whole ingestion path.

### Allowed structure

| Path | Content |
|---|---|
| `/cpu2026/results/` | Quarter index: `res2026q2`, `res2026q3`, `res2026q4` |
| `/cpu2026/results/res2026qN/` | One row per published result, linking `.csv`, `.txt`, `.cfg`, `.html`, `.pdf`, `.ps` |
| `.../<id>.csv` | Full results table: benchmark, base and peak threads, run time, ratio, selected flag, iteration rows, hardware and software disclosure, compiler flags |
| `.../<id>.txt` | Summary table plus hardware and software disclosure: CPU name, memory population, compiler and category, OS, BIOS settings, environment variables |
| `.../<id>.cfg` | Full run configuration, ~80 KB: compiler name and version, flags, harness invocation |

Result file names are `cpu2026-YYYYMMDD-NNNNN.{csv,txt,cfg,html,pdf,ps}`, one per published
result, immutable once published.

### Counts, observed

Rechecked 2026-11-25 from the captured indexes in `tests/fixtures/spec2026/`. `res2026q4`
is still publishing, so its number grows until the quarter closes.

| Quarter | Results, 2026-11-16 | Results, 2026-11-25 |
|---|---|---|
| `res2026q2` | 289 | 289 |
| `res2026q3` | 210 | 210 |
| `res2026q4` | 265 | 302 |
| **Total** | **764** | **801** |

### Budget

| Item | Requests |
|---|---|
| `robots.txt` | 1 |
| Quarter indexes | 3 |
| Per result: `.csv` only | 801 |
| **Total** | **805** |

Everything the canonical model needs is in the `.csv`: metrics, the hardware and software
disclosure (CPU name, memory population, OS), and compiler flags. `.txt` and `.cfg` are
therefore not fetched. At the 15-second floor that is about **3 hours 21 minutes**, one
evening rather than an overnight run.

Earlier versions of this budget fetched `.csv` and `.cfg` together, 1 532 requests and
~6 h 23 min. The reduction is a source fact, not a policy change: the flags turned out to be
in the CSV. If a future field is only in `.txt` or `.cfg`, adding that file costs one
request per result and a revised budget.

The 801-result count is a snapshot: the quarter is open, so the number to assert against is
the one in the captured fixture indexes, not a constant.

### Parsing consequence

The primary path is delimited data, not HTML: one `.csv` per result carrying numbers,
configuration and compiler flags. AngleSharp is needed only for the quarter index pages,
which are small and rarely change. The earlier plan of scraping HTML result tables is
withdrawn — strictly more work and more fragile.

## SPEC CPU 2017

Audited 2026-11-16 and captured 2026-12-12. Same host and the same `robots.txt` as 2026:
`Crawl-delay: 5`, the static tree allowed, `/cgi-bin/` disallowed. The 15-second floor
governs.

### Allowed structure

| Path | Content |
|---|---|
| `/cpu2017/results/` | Results root index: the published quarter directories |
| `/cpu2017/results/res{YYYYqN}/` | One row per published result, linking the result's files |
| `.../cpu2017-YYYYMMDD-NNNNN.csv` | Full results table, selected results and hardware/software disclosure |

Quarter URLs are `res{YYYYqN}/`; the corpus spans 39 directories, `res2017q2` through
`res2026q4`. Result file names are `cpu2017-YYYYMMDD-NNNNN.{csv,txt,cfg,html,pdf,ps}`, one
`.csv` per published result and no `.csv` shared between results.

### Counts, observed

The captured `res2026q3` index (2026-12-12) carries **213** `.csv` links. The other 38
quarter indexes were verified in the root index the same day but not captured, so their
counts are unknown.

### The CSV

Same sections and machine-disclosure keys as the 2026 CSV: a title row, `Full Results
Table`, `Selected Results Table`, aggregate rows and the hardware/software disclosure. Two
differences matter to the parser: the aggregate codes read `SPECrate2017_*` /
`SPECspeed2017_*`, and the compiler disclosure may name several toolchains separated by `;`,
one per language clause. The 2017 disclosure has no `Compiler Category` line.

### Budget

| Item | Requests |
|---|---|
| `robots.txt` | 1 |
| Quarter indexes | 39 |
| Per result: `.csv` only | ~8 000 |
| **Total** | **~8 040** |

At the 15-second floor that is about **33 hours**, so the first 2017 ingest spans several
overnight runs. The estimate assumes the 213-results-per-quarter rate seen in `res2026q3`;
it is not a published constant.

### Unverified

- Speed results: no speed CSV was captured, so the speed vocabulary is unseeded. A speed
  result loads its aggregate and machine, but contributes no subtest rows; its `6xx` codes
  stay unknown to the loader and are skipped until a speed result is captured and the codes
  seeded.
- The other 38 quarter indexes: not fetched or counted.
