using System.Security.Cryptography;
using System.Text;

namespace BenchCollect.Domain;

/// <summary>
/// The configuration identity: platform, CPU, socket count, memory, OS and the published
/// compiler statement. One implementation, so a row the loader writes and a row read back
/// cannot disagree. See D28.
/// </summary>
public static class ConfigurationHash
{
    private const char FieldSeparator = '\u001f';

    public static string Of(
        Guid platformId,
        Guid cpuId,
        int sockets,
        string? memory,
        string? os,
        string? compiler) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(
            FieldSeparator,
            platformId,
            cpuId,
            sockets,
            memory ?? string.Empty,
            os ?? string.Empty,
            compiler ?? string.Empty))));
}
