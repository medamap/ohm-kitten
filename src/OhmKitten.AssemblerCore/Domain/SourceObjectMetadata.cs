namespace OhmKitten.AssemblerCore.Domain;

/// <summary>Non-persistent descriptive metadata carried by a source object.</summary>
public sealed class SourceObjectMetadata
{
    public SourceObjectMetadata(
        string cpuId,
        string dialectId,
        string dialectVersion,
        string generatorVersion,
        string credits)
    {
        CpuId = RequireText(cpuId, nameof(cpuId));
        DialectId = RequireText(dialectId, nameof(dialectId));
        DialectVersion = RequireText(dialectVersion, nameof(dialectVersion));
        GeneratorVersion = RequireText(generatorVersion, nameof(generatorVersion));
        Credits = RequireText(credits, nameof(credits));
    }

    public string CpuId { get; }

    public string DialectId { get; }

    public string DialectVersion { get; }

    public string GeneratorVersion { get; }

    public string Credits { get; }

    private static string RequireText(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Metadata values must not be empty.", parameterName);
        }

        return value;
    }
}
