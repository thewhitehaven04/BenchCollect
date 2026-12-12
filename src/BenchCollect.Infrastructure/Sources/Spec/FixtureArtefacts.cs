using BenchCollect.Application.LoadFixtures.Ports;

namespace BenchCollect.Infrastructure.Sources.Spec;

/// <summary>
/// The captured fixture corpus: one result CSV per submission, its URL in a `.csv.url`
/// sidecar and the result key in the file name. A malformed copy is test material, not an
/// input, and a file without a sidecar has no source URL to record.
/// </summary>
public sealed class FixtureArtefacts(string fixtureFilePrefix)
{
    public IReadOnlyList<SubmissionArtefact> Read(string directory) =>
        Directory.GetFiles(directory, $"{fixtureFilePrefix}*.csv")
            .Where(path => !path.EndsWith(".malformed.csv", StringComparison.Ordinal))
            .Where(path => File.Exists(Path.ChangeExtension(path, ".csv.url")))
            .OrderBy(path => path, StringComparer.Ordinal)
            .Select(path => new SubmissionArtefact(
                ResultKey: Path.GetFileNameWithoutExtension(path),
                SourceUrl: File.ReadAllText(Path.ChangeExtension(path, ".csv.url")).Trim(),
                Content: File.ReadAllBytes(path)))
            .ToArray();
}
