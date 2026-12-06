using BenchCollect.Application.LoadFixtures.Ports;

namespace BenchCollect.Application.LoadFixtures;

/// <summary>
/// Fixtures into Postgres. A submission either loads, is skipped (no quarter), or is
/// unmatched and recorded; nothing is invented.
/// </summary>
public sealed class LoadFixturesHandler(ISubmissionLoader loader)
{
    public async Task<LoadSummary> HandleAsync(
        IEnumerable<SubmissionArtefact> artefacts,
        CancellationToken cancellationToken = default)
    {
        var loaded = 0;
        var skipped = 0;
        var unmatched = 0;

        foreach (var artefact in artefacts)
        {
            switch (await loader.LoadAsync(artefact, cancellationToken))
            {
                case LoadOutcome.Loaded:
                    loaded++;
                    break;
                case LoadOutcome.Unmatched:
                    unmatched++;
                    skipped++;
                    break;
                default:
                    skipped++;
                    break;
            }
        }

        return new LoadSummary(Loaded: loaded, Skipped: skipped, Unmatched: unmatched);
    }
}
