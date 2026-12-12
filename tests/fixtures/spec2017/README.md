# SPEC CPU 2017 fixtures

Hand-captured 2026-12-12 from `www.spec.org` with `BenchCollect/0.1`, one request at a
time with a 15-second gap. Every file has a `.url` sidecar naming its origin.

The captured quarter is `res2026q3`, the newest 2017 result directory at capture time.
Six requests were made: the results root index `https://www.spec.org/cpu2017/results/`
(where the 39-quarter list was verified), one quarter index and four result CSVs.

## Files

| File | Origin | Bytes | SHA-256 |
|---|---|---|---|
| `quarter-index-res2026q3.html` | `https://www.spec.org/cpu2017/results/res2026q3/` | 230 346 | `a2b9d779…f8404fe8` |
| `cpu2017-20260811-51875.csv` | `…/res2026q3/cpu2017-20260811-51875.csv` | 43 775 | `5a68a9ad…7a0d22013` |
| `cpu2017-20260713-51717.csv` | `…/res2026q3/cpu2017-20260713-51717.csv` | 36 722 | `3857d4d6…eaf061557` |
| `cpu2017-20260907-51888.csv` | `…/res2026q3/cpu2017-20260907-51888.csv` | 52 752 | `d0d3f7c3…d97a9b44083` |
| `cpu2017-20260810-51860.csv` | `…/res2026q3/cpu2017-20260810-51860.csv` | 29 824 | `8b35c980…718adcbcd66` |

Full hashes are appended below so the abbreviated column stays readable.

## Counts observed in the index

`res2026q3` carries **213** `.csv` links, all named `cpu2017-*`. The hard count assertions
compare against this fixture, not against a constant for the live site.

## The four CSVs

- `51875`: `fp_rate`, 64 copies, base and peak. Cisco UCS XE130c M8, Intel Xeon 6543P-B,
  Intel oneAPI 2025.2 (C/C++ only).
- `51717`: `int_rate`, 64 copies, base and peak. Maginfra QR8218-T3, Intel Xeon 6517P,
  Intel oneAPI 2025.2 (C/C++ only).
- `51888`: `fp_rate`, 128 copies, base and peak. Maginfra QR8228-D3, AMD EPYC 9335,
  AOCC 5.0.0 (C/C++/Fortran).
- `51860`: `int_rate`, 32 copies, base only (peak `Not Run`). Lenovo ThinkSystem SR650 V4,
  Intel Xeon 6503P, Intel oneAPI 2026.0 (C/C++ only).

Together they cover one rate layout with peak `Not Run`, three compilers, and three vendors.

## The 2017 corpus

The suite's quarters span 39 directories, `res2017q2` through `res2026q4`, verified from
the root index on the same day. Only `res2026q3` was captured here; the rest are planned,
not fetched.

## Hashes

```
5a68a9ad94e465dcbefb4d16f83bed0e7fe11e654a866cfd1a15ab07a0d22013  cpu2017-20260811-51875.csv
3857d4d645312c75e845c377cdea8815294649224fe0760d7b89591eaf061557  cpu2017-20260713-51717.csv
d0d3f7c395625ce02a40e5023bc00ab86394b6a0d6968d0fffc64297a9b44083  cpu2017-20260907-51888.csv
8b35c980460a733a6e96ad93b6d0f662d6284b92e1e1455d2e719918adcbcd66  cpu2017-20260810-51860.csv
a2b9d779ac956375a7c5d549af14ba6f258de0ea197a44d0800f7872f8404fe8  quarter-index-res2026q3.html
```
