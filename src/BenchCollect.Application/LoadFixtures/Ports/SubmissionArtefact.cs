namespace BenchCollect.Application.LoadFixtures.Ports;

/// <summary>One captured submission: where it came from and the bytes that carry it.</summary>
public sealed record SubmissionArtefact(string ResultKey, string SourceUrl, byte[] Content);
