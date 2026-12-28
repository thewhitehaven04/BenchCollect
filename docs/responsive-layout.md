# Responsive layout

Target design contract for how BenchCollect's current and planned screens adapt across
phones, tablets and desktop, and when a separate implementation is justified.

Status: this is a target contract, not a full description of built behaviour. Today the app
has the collection screen at `/benchmarks/:suite/:type`: its Results (observations) tab
renders the primary-only record list (`ObservationRecord`) on phone-family widths, while
desktop widths and the Summaries/aggregates tab keep the native table. The other screens
and the remaining separate presentations described here are planned and are not built yet.
Scope is in
[`scope.md`](scope.md), open work in [`plan.md`](plan.md), and the built frontend in
[`../web/README.md`](../web/README.md).

## Layout families

There are two layout families only: phone-family and desktop.

| Family       | Width                 | Covers                                                             |
| ------------ | --------------------- | ------------------------------------------------------------------ |
| phone-family | below 1200 CSS px     | phones and tablets                                                 |
| desktop      | 1200 CSS px and above | laptop and desktop displays, and large tablets reaching that width |

Width is measured on the actual browser layout viewport in CSS pixels. The 1200px threshold
deliberately leaves room for approximately 80px macOS side docks on laptop-class displays.

A tablet is a responsive variation of the phone composition, not a dedicated tablet layout.
Large tablets that reach desktop widths receive the desktop composition, so the desktop
composition must remain usable with touch.

Device pixel ratio affects sharpness, not which layout family applies: layout is not selected
from physical resolution. Input capability is a separate axis from width. Hover, keyboard and
touch decide how details are revealed, not which family is used.

## Implementation levels

### 1. Responsive by default — one implementation

One DOM and interaction model adapts with CSS, and container queries where useful. This level
covers:

- spacing, gutters, typography and page flow;
- button and select widths, wrapping and alignment;
- tab and filter-chip wrapping;
- pagination arrangement, while explicit pages and Previous/Next remain on both families;
- metric, summary and statistic grids;
- empty, error and informational panels;
- a search field expanding or collapsing within its existing header.

None of these get separate desktop and mobile components.

### 2. Shared behaviour, distinct presentations

Markup or interaction differs where the same feature genuinely needs it. Models, state,
actions and rules stay shared: formatting, ordering, filters, selection rules, URL state,
loading rules, actions and other domain behaviour. Presentations must not duplicate business
logic.

| Feature                           | Desktop composition                                                                             | Phone-family composition                                                                                             |
| --------------------------------- | ----------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------- |
| Collection results and aggregates | Native data table                                                                               | Records led by device and score, secondary information subordinate; no native data table as the primary presentation |
| Selection controls                | Table-oriented selection                                                                        | Touch-oriented selection on records                                                                                  |
| Selection actions                 | Toolbar or action area                                                                          | Persistent bottom action bar                                                                                         |
| Loading collection data           | Table skeleton                                                                                  | Record skeleton                                                                                                      |
| Collection search control         | Always inline in the header                                                                     | Expandable inline field with an active-query indicator                                                               |
| Row or marker details             | Hover and keyboard where available                                                              | Tap-to-reveal or pinned details on touch                                                                             |
| Comparison digital values         | Comparison table of exact digital values                                                        | Readable records of exact digital values                                                                             |
| Charts                            | Separate drawing and interaction; hover-oriented details where hover and keyboard are available | Separate drawing and interaction; tap-oriented details on touch                                                      |

Detail reveal follows the available input, not the layout family. Hover and keyboard reveal
details where they are available; touch uses tap-to-reveal or pinned details. This applies on
either composition: a large tablet that receives the desktop composition still uses
tap-to-reveal or pinned details, and the desktop chart details are hover-oriented only where
hover and keyboard are available.

### 3. Distinct screen compositions

Different screens or compositions are used where the task or information architecture
differs:

- **Landing search:** one responsive full-screen search screen shared by both families. It is
  the landing page experience.
- **Result detail:** a dedicated page on both families, reached from a result. Desktop uses
  the screen width for a richer composition; touch stacks the same information. There is no
  sidebar inspector — rejected because chart-rich detail needs width. Detail identity is route
  state.
- **Collection:** a desktop table composition versus a touch record-list composition,
  including family-specific search entry and selection controls.
- **Benchmark comparison:** its own screen, entered by selecting individual collection rows
  (up to 10) and choosing Compare.
- **Per-device benchmark aggregation:** its own device page, entered from result details.
- **Device dictionary:** a standalone searchable, selectable screen of devices.
- **Aggregation comparison:** its own screen, distinct from benchmark comparison, reached
  through the device dictionary; its selection cap is also 10 devices.

Benchmark comparison and aggregation comparison each use a Chart/Data switch on both layout
families. All selected items are shown together in either view. The Data view provides exact
digital values.

Comparison screens may reuse generic controls or presentation patterns, but they are not one
configurable workspace.

## Search

- The landing experience is full-screen search and is the same responsive composition on
  desktop and phones.
- Search is scoped to a benchmark. In a collection, the benchmark is the scope, not an
  ordinary filter.
- On desktop, the collection search field is permanently inline in the header.
- On phone-family, a search icon expands an inline field in place. Typing filters the records
  underneath live. Collapsing the field retains an active-query indicator. It is not a
  separate scoped full-screen search screen.
- The query is URL filter state; rotation and resizing preserve it.

## State and preservation

State that outlives one presentation lives above the structural switch: domain models,
fetching, filters, selection and open-detail identity.

- Filters and search live in URL state.
- Selection is scoped to the benchmark. Individual collection rows are selectable, with a
  maximum of 10. Selection survives pagination, other filter changes and rotation. It does
  not survive moving to another benchmark.
- Open detail is route state and survives resizing within the session.
- Only same-session orientation change and live resizing are preserved; cross-device
  persistence is not required.
- Structural switching must not be implemented by rendering both copies and hiding one with
  CSS. State must not be lost merely because the width crosses the 1200px threshold.

## When an own implementation is justified

An alternative implementation is justified when any of these is true:

1. Native semantics or interaction fit the device poorly — desktop table versus touch
   records.
2. The information hierarchy needs different elements — dense columns versus device-and-score
   first records.
3. Input capability differs — hover versus tap.
4. The task requires a different composition — chart-heavy desktop detail versus stacked touch
   detail.

An own implementation is not justified merely because widths, wrapping, spacing or column
counts change. Responsive CSS must never toggle duplicate hidden copies. The earlier idea of
horizontally panning native tables on phones is superseded by this contract.
