# Infrastructure/Sources/Spec2017

SPEC CPU 2017 as a frontier source.

Surface: `Spec2017Layout`, `Spec2017Profile`, `Spec2017Source`.

Invariants:

- Root `https://www.spec.org/cpu2017/results/`, quarters `res{YYYYqN}/`, 39 of them
  (`res2017q2` … `res2026q4`).
- Result keys are `cpu2017-YYYYMMDD-NNNNN`, read through the `cpu2017-` prefix.
- Sort keys are suite-qualified because 2026 publishes the same unit names on the same
  host: `index:cpu2017:{unit}` and `result:cpu2017:{unit}:{key}`.
- All parsing, loading and identity SQL lives in `Sources/Spec/`; this folder carries facts
  only.

D42, D48.
