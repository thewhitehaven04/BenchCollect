# Infrastructure/Http

Implements `IArtefactFetcher`.

Surface: `HttpArtefactFetcher`.

Invariants:

- One GET, with an identifiable user agent and `If-None-Match` when the caller has an ETag.
- The HTTP status is mapped to `FetchOutcome` here, so the core never branches on a number.
- Transport exceptions (timeout, socket, DNS) propagate unchanged, so the caller sees the
  real cause.
- The body is read under the caller's token, so one budget covers headers and body.

It holds no retry, no pacing and no cache: those belong to the worker and the queue.
D2, D37.
