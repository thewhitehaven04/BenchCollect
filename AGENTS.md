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
