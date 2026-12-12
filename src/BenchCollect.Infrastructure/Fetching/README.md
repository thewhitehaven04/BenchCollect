# Infrastructure/Fetching

Implements `IRobotsProvider` from the cached raw copy.

Surface: `CachedRobotsProvider`, `RobotsTextParser`.

Invariants:

- Never fetches robots.txt. It reads the cached artefact, once per host per run; a missing
  cache raises `RobotsUnavailableException` and tells the operator to plan first.
- Groups match by product token or `*`; all matching groups contribute rules.
- The crawl delay is the maximum over the matching groups.
- Comments, tabs and blank lines in the file are tolerated.

The parser returns Domain's `RobotsPolicy`; it makes no pacing decision of its own. D2, D38.
