# Infrastructure/Postgres

Implements `IFrontierQueue` over `fetch_target` and `host_state`.

Surface: `PostgresFrontierQueue`.

Invariants:

- The claim is one statement: due host, permit, row via `for update skip locked`.
- A lease past its deadline is claimable again, on the database clock.
- Terminal writes are guarded by `claimed_by`, so a stale worker cannot overwrite a
  reclaimed row.
- A `429` blocks the host until the next 06:00 on the database clock and refunds the
  attempt on release.
- robots.txt and index pages are mutable: their hash and ETag track the last fetch.
- Enqueue is idempotent through the unique `url`.

D2, D37, D38, D42.
