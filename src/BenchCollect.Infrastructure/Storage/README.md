# Infrastructure/Storage

Implements `IArtefactStore`.

Surface: `ArtefactKeys`, `FileArtefactStore`.

Invariants:

- A key is the host plus the last two URL segments.
- The backend is a local directory; the key is object-store shaped, not a local path.
- Different bytes under an existing key fail instead of overwriting, so the raw cache is
  write-once.

The key scheme is shared with the loader, which is why it lives beside the store rather
than inside it. D33, D38.
