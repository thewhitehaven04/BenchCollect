# UI kit

The primitives behind every screen: `web/src/components/ui/`. It is one of two library
layers; the other, `components/shared/`, is described in
[`docs/shared-components.md`](shared-components.md). The split is deliberate — the kit owns
tokens, variants and behaviour, the shared layer owns composition — and the edges are
enforced by `web/src/components/architecture.spec.ts`.

No byte figure is quoted here. D13 (`docs/decisions.md:277-287`) owns the budgets, and the
figure rule is the document's own **Rule** (`docs/decisions.md:1572-1573`): never quote a
number without naming the build, the externals and the compression.

## What the kit is

`web/src/components/ui/` holds two families over the token layer in `web/src/style.css`:

- copies of shadcn-vue primitives taken from the CLI (D12);
- hand-written markup wrappers for the shapes that need no behaviour.

`web/components.json` configures both: style `new-york`, `baseColor` neutral,
`cssVariables` true, icon library `lucide`, and aliases for `@/components`, `@/components/ui`,
`@/lib` and `@/lib/utils`. `web/README.md:31` records the folder's role and what it may
import.

A primitive owns tokens, variants and behaviour. It is never a screen recipe: it does not
know what a benchmark, a page or a filter is, and it never composes another layer's
component.

## Tokens and utilities

`web/src/style.css` is the whole token layer:

| Lines | Owns |
|---|---|
| 1 | `@import "tailwindcss"` |
| 3 | `@custom-variant dark (&:where(.dark, .dark *))` — binds the `dark:` variant to the `.dark` class, not the OS preference |
| 5-7 | `@theme` with the system `--font-sans` stack, so the app makes no third-party font request (D11) |
| 9-29 | `:root` — light tokens: background/foreground, card, popover, primary, secondary, muted, accent, destructive, border, input, ring, and `--radius` |
| 31-50 | `.dark` — dark tokens for the same names; `--radius` stays in `:root` only |
| 52-74 | `@theme inline` mapping every token to a Tailwind colour (`--color-*`) plus `--radius-sm`, `--radius-md` and `--radius-lg` |
| 76-82 | `@layer base` body background, colour and font family |

Rule: no primitive introduces a raw colour. Every colour comes through the `--color-*`
mapping, so one token change lands everywhere at once. Light and dark are both supported
(D50): `:root` holds the light tokens and `.dark` the dark ones, and `.dark` on the root
element selects the theme. The copied primitives' `dark:` utilities are gated on that class
rather than on the OS preference, so with no `.dark` class set the app renders light-only;
the control that sets the theme is not built.

**Verified.** The production build (`npm run build`) emits the token mapping and the `.dark`
block, and no `prefers-color-scheme` rule: the `dark:` utilities in the built CSS resolve
through the `.dark` class.

## Copied primitives

Copied from shadcn-vue over `reka-ui`. Every folder has an `index.ts` barrel, listed in the
Files column; `components/ui/` is the only component layer with barrels, so shared and
domain components are imported by file path.

| Primitive | Files | Variants | Subcomponents present |
|---|---|---|---|
| `button` | `button/Button.vue`, `button/index.ts` | `buttonVariants` cva — `variant`: `default`, `destructive`, `outline`, `secondary`, `ghost`, `link`; `size`: `default`, `xs`, `sm`, `lg`, `icon`, `icon-xs`, `icon-sm`, `icon-lg` | `Button` |
| `label` | `label/Label.vue`, `label/index.ts` | none | `Label` |
| `separator` | `separator/Separator.vue`, `separator/index.ts` | none | `Separator` |
| `select` | 7 `.vue` files, `select/index.ts` | no cva; `SelectTrigger` carries a `size` prop — `sm` or `default` | `Select`, `SelectTrigger`, `SelectValue`, `SelectContent`, `SelectItem`, `SelectScrollUpButton`, `SelectScrollDownButton` |
| `tabs` | 3 `.vue` files, `tabs/index.ts` | none | `Tabs`, `TabsList`, `TabsTrigger` |

Copy rule (D12, `decisions.md:262-274`): a component is copied the first time a screen needs
it, not in one batch. D12's prune rule — unused subcomponents of a copied component are
deleted — has been applied: `SelectGroup`, `SelectItemText`, `SelectLabel`, `SelectSeparator`
and `TabsContent` are gone, and the animation utilities on `SelectContent.vue` were pruned
under D50.

## Hand-written primitives

`table`, `card`, `badge` and `skeleton` are markup wrappers over the same tokens. They use
no `reka-ui`:

| Primitive | Subcomponents | Variants |
|---|---|---|
| `table` | `Table`, `THead`, `TBody`, `TR`, `TH`, `TD` | none |
| `card` | `Card`, `CardContent`, `CardFooter` | none |
| `badge` | `Badge` | `badgeVariants` cva — `variant`: `default`, `secondary`, `destructive`, `outline` |
| `skeleton` | `Skeleton` | none |

These four are the ones rule 6 scans lexically (`architecture.spec.ts:213-218`), so their
text carries no business vocabulary, not even in a comment (D12, `decisions.md:268-269`).

## What is not copied yet

D12 names dialog, dropdown-menu, input, popover, slider and tooltip alongside the copied
ones. None is in the tree today; each is copied on the first screen that needs it, under the
same rule as above (`decisions.md:264-266`).

Charts never become primitives. D10 (`decisions.md:189`) makes the chart layer a
hand-written D3 layer of its own — scales and layout from D3 submodules, DOM from Vue — and
`docs/stack.md:62-63` records the same split. It is described in
[`docs/shared-components.md`](shared-components.md).

## Import rules

The kit's edges are enforced by `web/src/components/architecture.spec.ts`:

- **Rule 4** (`:175-180`) — `components/ui/` may import only the packages the spec allows
  plus its own files; the allowlist lives in `web/src/components/architecture.spec.ts`, and
  the Layers table in `web/README.md:31` names them. A primitive therefore cannot import
  `components/shared/`, any other `lib/` module, or business code.
- **Rule 2** (`:161-169`) — the library (`lib/`, `components/ui/`, `components/shared/`)
  never imports `domain`, `data`, `components/domain` or `routes`.
- **Rule 6** (`:192-224`) — the lexical denylist over `lib/`, `components/shared/` and the
  four hand-written primitives; the word list lives in the spec and is not restated in the
  docs.
- **Rule 5** (`:182-190`) — `lib/` imports nothing of ours, so a primitive's only own-tree
  dependency is `@/lib/utils`.

Consequence: composition of primitives belongs in `components/shared/`, not in the kit. If
a primitive seems to need another primitive, or content whose shape varies, the composition
goes up a layer.

## Known gaps

Nothing is queued (D50): the `.dark` token block and the class-based `dark:` variant are in
`web/src/style.css`, the animation utilities are gone from `select/SelectContent.vue`, and the
unused select and tabs subcomponents are deleted. (d) is a decision, not a gap (R14).

**(d) The kit takes no spec file — ruled, not a gap (R14).** `components/ui/` contains no
`*.spec.ts` by decision: variant tables and markup wrappers restate tokens rather than pin
behaviour. A spec belongs to a convention or a failure path, and the two anchors live in
`components/shared/ValueText` (`ValueText.spec.ts`) and
`components/shared/PaginationControls` (`PaginationControls.spec.ts`).

## Open questions

Each item is a choice with the proposed default.

- **Which primitives the comparison screen will need** from the un-copied D12 list —
  default: copy on first need, one at a time.
- **The theme control** — the mechanism is in place: `.dark` on the root element selects the
  dark tokens (D50). The control that sets the class is app work and is not built.
