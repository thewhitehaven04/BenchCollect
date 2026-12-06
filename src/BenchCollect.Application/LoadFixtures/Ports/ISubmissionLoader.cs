namespace BenchCollect.Application.LoadFixtures.Ports;

public enum LoadOutcome
{
    Loaded,
    Skipped,
    Unmatched,
}

/// <summary>One captured submission translated into canonical rows.</summary>
public interface ISubmissionLoader
{
    Task<LoadOutcome> LoadAsync(SubmissionArtefact artefact, CancellationToken cancellationToken = default);
}
