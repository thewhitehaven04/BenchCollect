# `lib/use-layout-family`

Generic layout-family detection for responsive screens. It is library code: no business
vocabulary (rule 6) and no own-tree imports (rule 5). Consumers: routes that choose a
structural presentation by viewport width.

`DESKTOP_MEDIA_QUERY` is `(min-width: 1200px)`, matching `docs/responsive-layout.md`:
below 1200 CSS px is `phone-family`, at or above is `desktop`. `matches === true` maps to
`desktop`; otherwise the family is `phone-family`. The match is read synchronously on
setup, so the first render has the right family without a flash, and the listener is
removed when the owning effect scope is disposed. If `matchMedia` is unavailable the
family falls back to `desktop` (preserving the native table presentation).

`useLayoutFamily()` returns a computed `TLayoutFamily` ref. It is only a viewport check:
input capability is a separate axis and is not derived from width.

Files: `use-layout-family.ts`, pinned by `use-layout-family.spec.ts`.
