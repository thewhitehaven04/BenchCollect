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

### Consequences

- Search endpoints must not be used. Longest-match precedence makes the `Disallow`
  lines beat `Allow: /`.
- `/v7/cpu/search` is absent from the list while every earlier version's search path is
  present. Treat it as disallowed by intent until confirmed otherwise.
- Enumeration must therefore come from allowed listing or device pages, or from a
  curated chip list resolved against individual result pages. To be determined in
  phase 0; if no usable frame exists, coverage narrows to listing-page depth or we ask
  Geekbench for API access.
- Self-imposed rules, not site requirements: one request per host per five seconds,
  identifiable user agent, and no wholesale republishing of the result set. Nothing in
  `robots.txt` or the content signals proscribes redistribution; that caution comes from
  ordinary copyright and, in the EU, the sui generis database right on the compilation.
  Re-read the terms if the project ever publishes derived bulk data rather than
  per-chip views with links to origin.

### To confirm in phase 0

- Which non-search paths enumerate results per device in v7 and v6.
- Whether the v7 listing pages paginate, and by what parameter.
- Cloudflare behaviour under plain HTTP clients: expect challenges, do not circumvent.

## SPEC CPU 2026

Not yet audited.
