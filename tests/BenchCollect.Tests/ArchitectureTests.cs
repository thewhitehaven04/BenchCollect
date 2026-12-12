using System.Reflection;
using BenchCollect.Api.Controllers;
using BenchCollect.Application.Observations;
using BenchCollect.Domain.Fetching;
using BenchCollect.Infrastructure.Postgres;

namespace BenchCollect.Tests;

public sealed class ArchitectureTests
{
    private static readonly string[] DisallowedReferencePrefixes =
        ["AngleSharp", "Dapper", "Npgsql", "Microsoft.AspNetCore"];

    [Fact]
    public void Assemblies_reference_only_the_layers_they_may()
    {
        AssertAllowed(typeof(FetchPoliteness).Assembly);
        AssertAllowed(typeof(ListSpecCpu2026ObservationsHandler).Assembly, "BenchCollect.Domain");
        AssertAllowed(typeof(PostgresFrontierQueue).Assembly, "BenchCollect.Application", "BenchCollect.Domain");
        AssertAllowed(
            typeof(HealthResponse).Assembly,
            "BenchCollect.Application",
            "BenchCollect.Domain",
            "BenchCollect.Infrastructure");
        AssertAllowed(
            typeof(BenchCollect.Ingest.Audit).Assembly,
            "BenchCollect.Application",
            "BenchCollect.Domain",
            "BenchCollect.Infrastructure");

        var domainReferences = typeof(FetchPoliteness).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!);
        Assert.DoesNotContain(domainReferences, name =>
            DisallowedReferencePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));
    }

    // Subset, not equality: Roslyn drops a reference no type uses, so an assembly may
    // carry fewer BenchCollect references than its project declares.
    private static void AssertAllowed(Assembly assembly, params string[] allowed)
    {
        var references = assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("BenchCollect.", StringComparison.Ordinal));

        Assert.All(references, name => Assert.Contains(name, allowed));
    }
}
