# SPEC CPU 2026 fixtures

Hand-captured 2026-11-25 from `www.spec.org` with `BenchCollect/0.1`, one request at a
time with a 15-second gap. Every file has a `.url` sidecar naming its origin; the two
derived copies name their local source instead.

Eleven requests were made, nine of them planned: the first attempt at the two CSVs wrote to
a nested path that did not exist, so those two responses were discarded and fetched again.
Three further CSVs were taken on 2026-11-25 from `res2026q4`, the newest published results.

`robots.txt` publishes `Crawl-delay: 5` and disallows `/cgi-bin/`, `/includes/`, `/auto/`,
`/forums/`, `*.txt.rev*`, `/gwpg/*eadme.txt`, `/jhtest/` and one 2007 publication
directory. The quarter indexes and result files are allowed. Note the shape the parser must
survive: directives carry trailing `#` comments and tabs, and two lines are continuation
comments rather than directives.

## Files

| File | Origin | Bytes | SHA-256 |
|---|---|---|---|
| `robots.txt` | `https://www.spec.org/robots.txt` | 725 | `974c290e…8d361b` |
| `quarter-index-res2026q2.html` | `https://www.spec.org/cpu2026/results/res2026q2/` | 312 866 | `10b7493a…25b113` |
| `quarter-index-res2026q3.html` | `https://www.spec.org/cpu2026/results/res2026q3/` | 237 251 | `0931d846…7242a0e` |
| `quarter-index-res2026q4.html` | `https://www.spec.org/cpu2026/results/res2026q4/` | 321 121 | `aed8dcc8…312710` |
| `cpu2026-20260629-00323.csv` | `…/res2026q3/cpu2026-20260629-00323.csv` | 32 846 | `4ef5d0fc…dbce467` |
| `cpu2026-20260805-00416.csv` | `…/res2026q3/cpu2026-20260805-00416.csv` | 38 256 | `7663b4e3…56c8d7e` |
| `cpu2026-20261102-00865.csv` | `…/res2026q4/cpu2026-20261102-00865.csv` | 36 246 | `942b89d2…e942762` |
| `cpu2026-20261102-00866.csv` | `…/res2026q4/cpu2026-20261102-00866.csv` | 35 108 | `6d099a1f…41949a1` |
| `cpu2026-20261103-00870.csv` | `…/res2026q4/cpu2026-20261103-00870.csv` | 36 039 | `f544d4ed…fb36a9b` |
| `cpu2026-20260629-00323.malformed.csv` | derived from the 00323 CSV | — | — |

Full hashes are appended below so the abbreviated column stays readable.

## Counts observed in the indexes

| Quarter | CSV links | `docs/sources.md` audit (2026-11-16) |
|---|---|---|
| `res2026q2` | 289 | 289 |
| `res2026q3` | 210 | 210 |
| `res2026q4` | **302** | 265 |
| Total | **801** | 764 |

`res2026q4` is still publishing, so its count is a moving target. The hard count assertions
in D18 must therefore compare against these fixtures, not against a constant for the live
site.

## The five CSVs

- `00323`: `int_rate`, 4 copies, base-only (peak columns empty), 726 lines.
- `00416`: `int_rate`, 768 copies, base and peak, 819 lines.
- `00865`: `fp_speed`, 256 threads, base-only, 763 lines. Speed header uses `# Threads`
  and `Ratio`, not `# Copies` and `Rate`, and adds a `Selected Results Table` with `NR`
  markers.
- `00866`: `fp_rate`, 256 copies, base-only, 776 lines.
- `00870`: `int_rate`, 512 copies, base-only, 788 lines.

Together they cover the field shapes the parser must tolerate. All three newer samples are
the same machine — xFusion FusionServer 2158H V9, AMD EPYC 9976, AOCC 6.0.0 — so they add
suite and threading shapes, not a second vendor.

Between them they cover the field shapes the parser must tolerate.

## Gate: does the CSV carry everything the model needs?

Checked by hand on `00416`:

| Needed | Present |
|---|---|
| Values, base and peak, with per-iteration rows | `Full Results Table`, `Base Rate` / `Peak Rate` |
| Hardware disclosure | `Hardware Vendor`, `Hardware Model`, `CPU Name`, `Memory` (`1536 GB (24 x 64 GB 2Rx8 PC5-6400B-R)`) |
| Software disclosure | `OS`, kernel, `Compiler`, `Firmware`, `File System`, `Base Pointers` |
| Compiler flags | `Base Compiler Invocation`, `Base Portability Flags`, `Base Optimization Flags`, and per-benchmark flag rows |

Gate passes: the `.csv` alone is enough, so `.txt` and `.cfg` stay unfetched.

## Malformed fixture

`cpu2026-20260629-00323.malformed.csv` is the small CSV cut mid-row at line 41. It exists
to prove the parser fails loudly instead of emitting a short row.

## Hashes

```
4ef5d0fc8588352d8e2efea68bab0ee0e8c8e63b8cf716a7bcbae9d7adbce467  cpu2026-20260629-00323.csv
11db07f3323661eb0693f144fd2dbb8322f55eac1e0c4465a902f80850dd5624  cpu2026-20260629-00323.malformed.csv
7663b4e3716a90b391d33622212ad9aecacdb46e8c8fe4e0ca680fdba56c8d7e  cpu2026-20260805-00416.csv
942b89d23f7b95cdb363e74a3a8dbde939fa164c64b07ff47b33b12f5e942762  cpu2026-20261102-00865.csv
6d099a1f1a143ae5049f333a56a7d10caa9224d37f1bb104b401d154141949a1  cpu2026-20261102-00866.csv
f544d4edb83c9670a96eff69a68a7deea933c67975b9af94af34bcb4cfb36a9b  cpu2026-20261103-00870.csv
10b7493a1188df2cc7c6af577776ac38961b4331a66a531baa96a882b225b113  quarter-index-res2026q2.html
0931d846548f1d998c9951b9b2be143d3544772a84405fe0d70815ea67242a0e  quarter-index-res2026q3.html
aed8dcc8ff889fb9f839cd143df6f0921bf86b8b972ac71d83c5a7c0be312710  quarter-index-res2026q4.html
974c290eb0108bdd162056ec1ef715d8185ab0712fd03108b378c4d7908d361b  robots.txt
```
