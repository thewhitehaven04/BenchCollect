# BenchCollect — local agent instructions

Applies to this repository only. Where it disagrees with `~/.config/opencode/AGENTS.md`,
this file wins. Everything not mentioned here follows the global file.

## Branches

BenchCollect is a pet project with no issue tracker, so the global branch naming rule does
not apply here:

- **No `<prefix>/<TASK-ID>` pattern.** There is no task ID to put in a branch name.
- A branch, when one is wanted, gets a short descriptive name: `schema-init`,
  `spec-parser`, `curation`.
- Working directly on `master` is acceptable.
- **No Jira key is needed before a push**, because there is no Jira task behind this work.

The rest of the global git rules still hold: `master` is never renamed, and nothing is
pushed without an explicit instruction.

## Features: one branch, one workspace

Every feature is self-contained:

- **One branch**, short and descriptive: `frontier-queue`, `spec-parser`, `curation`. Orca
  may prefix the branch with the operator name on creation; rename it to the bare feature
  name if it does, because the branch becomes the merge subject.
- **One Orca worktree**, created for that branch, and all feature work happens there, not in
  the main checkout:

  ```
  orca worktree create --name <feature> --no-parent
  git branch -m <feature>          # if Orca prefixed the branch
  ```

- The main checkout stays on `master` and is not edited while a feature is open.
- A feature branch lives until its boundary. At the boundary: tests pass, the branch is
  merged into `master`, and the worktree is removed.
- Do not stack features on one branch. If a second feature starts before the first closes,
  it gets its own branch and worktree.
- `wip:` commits stay allowed for preserving work inside the feature branch; they are
  squashed or superseded before the merge.

## Commits

Still never commit automatically; the global rule stands. When a commit is asked for, cut
one at a meaningful boundary, not per edit:

- a feature as a whole;
- a feature's MVP, when it works end to end;
- a new self-sufficient service or library, once it stands on its own.

Minor fixes, refactors, renames, doc tweaks and partially wired code wait inside the working
tree until the next boundary. A commit that only renames a type or adjusts a comment is the
spam this rule exists to prevent.

Two exceptions:

- A failing build or failing test suite is never committed as part of a boundary; fix it or
  leave the work uncommitted.
- If a change must be preserved before the boundary (risky experiment, handoff), commit it
  with a `wip:` prefix and say so in the message; the boundary commit later squashes or
  supersedes it.

## Type naming

Hand-written type aliases carry a `T` prefix and hand-written interfaces an `I` prefix, across
`web/src` including specs. Generated code (`web/src/api/generated/**`, `lib/cn-tables.ts`) and
names vendored from packages are excluded; classes, functions, constants, components and files
keep their plain names.

## Learnings

Learnings apply to backend tasks only. A frontend feature or MVP boundary needs no learnings
question or entry; a reusable frontend pattern belongs in the owning web area or module
README (`web/README.md` or a colocated README under `web/src/`) or the owning `docs/` page,
if it is worth writing down at all.

A learnings entry is a **generic, reusable pattern**, not a project fact:

- backend development: concurrency, idempotency, leases, ownership, transactions, error
  handling, API contracts;
- data engineering and pipelines: ingestion, cursors, dedupe, backfills, provenance, raw
  caches, quality gates, scheduling;
- operations and tooling where the lesson transfers to another project: build systems,
  database driver behaviour, test-runner configuration.

Not learnings: what BenchCollect decided, what changed this week, schema notes, or anything
already true in the owning docs. Project facts live in the owning project, area or module
docs — the root `README.md`, `docs/backend/README.md`, `web/README.md` and the colocated
module READMEs; `docs/decisions.md` owns rationale and status.
The one exception is a project fact that contradicted a reusable assumption; then the
learning is the assumption, and the project is the evidence.

The file lives outside the repository, because it is personal:
`~/Documents/notes/benchcollect-learnings.md`.

At the end of every backend feature or MVP boundary, before calling it done:

1. Ask what we learned, in one question, and ask for a short description from the user.
2. Restate it as a rule in one or two sentences and show what would be written.
3. Write it to the file only when the user confirms the wording, or corrects it.
4. If the user has nothing, ask once whether to record "nothing new" and move on.

Do not declare the boundary complete, and do not proceed to the next feature, until the
user confirms the entry or explicitly bypasses it (`skip learnings`, `no learnings today`).
A bypass applies to that boundary only.

Never invent a learning, and never promote a one-off fix into a rule without evidence from
this repository.
