# Application/Paging

The paging window shared by every list use case behind the API.

Surface: `Page<T>`, `PagingWindow`.

Invariants:

- The limit is clamped to 1–100, defaulting to 10.
- The offset defaults to 0; a negative offset throws before any reader is called.
- Every list projection returns `Page<T>` carrying the total under the caller's filters.

D46.
