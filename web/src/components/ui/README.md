# UI kit — `components/ui/`

The primitives behind every screen. This is one of two library layers; the other,
[`components/shared/`](../shared/README.md), is data-agnostic presentation composed above
it. The split is deliberate: the kit owns tokens, variants and behaviour; the shared layer
owns composition. Edges are enforced by
[`components/architecture.spec.ts`](../architecture.spec.ts). Frontend hub:
[`web/README.md`](../../../README.md). Decisions: [`docs/decisions.md`](../../../../docs/decisions.md)
(D10–D12, D50).

## Responsibility

`components/ui/` holds two families over the token layer in `web/src/style.css`:

- copies of shadcn-vue primitives taken from the CLI (D12);
- hand-written markup wrappers for shapes that need no behaviour.

`web/components.json` configures both: style `new-york`, `baseColor` neutral,
`cssVariables` true, icon library `lucide`, and aliases for `@/components`, `@/components/ui`,
`@/lib` and `@/lib/utils`.

A primitive owns tokens, variants and behaviour. It is never a screen recipe: it does not
know what a benchmark, a page or a filter is, it carries no domain vocabulary, and it never
composes another layer's component. If a primitive seems to need another primitive, or
content whose shape varies, the composition belongs in `components/shared/`.

## Tokens and theme

`web/src/style.css` is the whole token layer: the Tailwind import, a class-bound `dark:`
variant (`@custom-variant dark (&:where(.dark, .dark *))`), an `@theme` block with the
system `--font-sans` stack (no third-party font request, D11), light tokens in `:root`,
dark tokens in `.dark`, `@theme inline` mapping every token to a Tailwind colour plus the
radius scale, and the base body styles.

Rule: **no primitive introduces a raw colour.** Every colour goes through the `--color-*`
mapping, so one token change lands everywhere at once. Both light and dark token sets
exist; the theme is selected by the `.dark` class on the root element, not by the OS
preference, so with no `.dark` class the app renders light-only. The control that sets the
class is app work and is not built. There is no `tw-animate-css` package: the animation
utilities on the copied select content are pruned (D50).

### Container geometry

Two container tiers keep corners and alignment consistent across pages:

- a **top-level container** is the first container level directly below the page;
- a **level-1 container** is a container directly inside a top-level container.

Top-level containers own `--container-inset` (0.5rem): it is the page inset/padding of a
surfaced top-level container, the basis of its outer radius `--radius-top`
(`calc(var(--radius) + var(--container-inset))`, 18px), and the vertical gap between
level-1 containers in the shared list (`RecordList`/`RecordSkeleton` use
`gap-[var(--container-inset)]`). Level-1 containers align to that content box and use
`--radius-level1` (the base `--radius`, 10px); their internal content padding stays the
standard card padding (`p-4`). The relation keeps nested corners concentric:
`--radius-top = --radius-level1 + --container-inset`. A borderless top-level container
still uses the token for its list gap and aligns to the page content box; the radius
relation applies when surfaces nest. `rounded-top` and `rounded-level1` are the Tailwind
utilities; `Card` and the phone record cards use `rounded-level1` (no literal radii).

## Copied primitives

Copied from shadcn-vue over `reka-ui`. Every folder has an `index.ts` barrel;
`components/ui/` is the only component layer with barrels, so shared and domain components
are imported by file path.

| Primitive   | Files                                           | Variants                                                                                                                                                                          | Subcomponents present                                                                                                     |
| ----------- | ----------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------- |
| `button`    | `button/Button.vue`, `button/index.ts`          | `buttonVariants` cva — `variant`: `default`, `destructive`, `outline`, `secondary`, `ghost`, `link`; `size`: `default`, `xs`, `sm`, `lg`, `icon`, `icon-xs`, `icon-sm`, `icon-lg` | `Button`                                                                                                                  |
| `label`     | `label/Label.vue`, `label/index.ts`             | none                                                                                                                                                                              | `Label`                                                                                                                   |
| `separator` | `separator/Separator.vue`, `separator/index.ts` | none                                                                                                                                                                              | `Separator`                                                                                                               |
| `select`    | seven `.vue` files, `select/index.ts`           | no cva; `SelectTrigger` carries a `size` prop — `sm` or `default`                                                                                                                 | `Select`, `SelectTrigger`, `SelectValue`, `SelectContent`, `SelectItem`, `SelectScrollUpButton`, `SelectScrollDownButton` |
| `tabs`      | three `.vue` files, `tabs/index.ts`             | none                                                                                                                                                                              | `Tabs`, `TabsList`, `TabsTrigger`                                                                                         |

Copy rule (D12): a component is copied the first time a screen needs it, not in one batch;
unused subcomponents of a copied component are deleted rather than kept for later.
`SelectGroup`, `SelectItemText`, `SelectLabel`, `SelectSeparator` and `TabsContent` are not
present.

## Hand-written primitives

`table`, `card`, `badge` and `skeleton` are markup wrappers over the same tokens. They use
no `reka-ui`:

| Primitive  | Subcomponents                               | Variants                                                                          |
| ---------- | ------------------------------------------- | --------------------------------------------------------------------------------- |
| `table`    | `Table`, `THead`, `TBody`, `TR`, `TH`, `TD` | none                                                                              |
| `card`     | `Card`, `CardContent`, `CardFooter`         | none                                                                              |
| `badge`    | `Badge`                                     | `badgeVariants` cva — `variant`: `default`, `secondary`, `destructive`, `outline` |
| `skeleton` | `Skeleton`                                  | none                                                                              |

These four are the ones the lexical rule scans, so their text carries no business
vocabulary, not even in a comment (D12).

## What is not copied yet

D12 names dialog, dropdown-menu, input, popover, slider and tooltip alongside the copied
ones. None is in the tree; each is copied on first need under the same rule. Charts never
become primitives: D10 makes the chart layer a hand-written D3 layer of its own, scales
and layout from D3 submodules and DOM from Vue, and it is not installed yet. Its boundary
is described in the [shared components contract](../shared/README.md#chart-boundary).

## Import constraints

Enforced by [`components/architecture.spec.ts`](../architecture.spec.ts); the spec is the
mechanical authority and the word list for the lexical rule lives there only.

- **Rule 4** — `components/ui/` may import only the spec's allowlist (`vue`, `reka-ui`,
  `class-variance-authority`, `@vueuse/core`, `@lucide/vue`, `@/lib/utils`) plus its own
  files. A primitive cannot import `components/shared/`, any other `lib/` module, or
  business code.
- **Rule 2** — the library (`lib/`, `components/ui/`, `components/shared/`) never imports
  `domain`, `data`, `components/domain` or `routes`.
- **Rule 6** — the lexical domain denylist over `lib/`, `components/shared/` and the four
  hand-written primitives.
- **Rule 5** — `lib/` imports nothing of ours (except `lib/utils.ts` reading its generated
  `cn-tables`), so a primitive's only own-tree dependency is `@/lib/utils`.

Consequence: composition of primitives belongs in `components/shared/`, not in the kit. A
primitive's own change stays inside its folder plus the token layer.

The kit has **no spec files by decision**: variant tables and markup wrappers restate
tokens rather than pin behaviour. A spec is written for a convention, boundary or failure
path; the anchors live with the shared components (`ValueText.spec.ts`,
`PaginationControls.spec.ts`).

## Adding or changing a primitive

1. If it is a new shape, first check whether it belongs in `components/shared/` instead —
   does it compose states, conventions or other primitives, or is it markup/variants over
   tokens with no composition? Only the latter is a `components/ui/` candidate.
2. Copy or write it in its own folder with an `index.ts` barrel, using tokens only. Remove
   subcomponents and utilities that nothing uses.
3. Keep imports inside the rule-4 allowlist plus its own files; do not import shared,
   domain, data or routes.
4. Run `npm run test:run` (includes the architecture spec) and `npm run check` in `web/`.
   If rule 4 or rule 6 would have to be widened, that is a recorded decision first, not a
   spec edit. Adding a dependency or CSS artefact needs a measured figure under the D13
   budget.

## Open items

- **Which primitives the comparison screen will need** from the un-copied D12 list —
  default: copy on first need, one at a time.
- **The theme control** — the mechanism is in place (`.dark` on the root element selects
  the dark tokens); the control that sets it is app work and is not built.
