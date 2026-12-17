using OhmKitten.AssemblerCore.Domain;
using Xunit;

namespace OhmKitten.ObjectIO.Tests;

/// <summary>Deep structural comparison for round-trip assertions.</summary>
internal static class SourceObjectAssertions
{
    public static void Equal(SourceObject expected, SourceObject actual)
    {
        Assert.Equal(expected.Metadata.CpuId, actual.Metadata.CpuId);
        Assert.Equal(expected.Metadata.DialectId, actual.Metadata.DialectId);
        Assert.Equal(expected.Metadata.DialectVersion, actual.Metadata.DialectVersion);
        Assert.Equal(expected.Metadata.GeneratorVersion, actual.Metadata.GeneratorVersion);
        Assert.Equal(expected.Metadata.Credits, actual.Metadata.Credits);

        Assert.Equal(expected.Segments.Count, actual.Segments.Count);
        for (var index = 0; index < expected.Segments.Count; index++)
        {
            var left = expected.Segments[index];
            var right = actual.Segments[index];
            Assert.Equal(left.Id, right.Id);
            Assert.Equal(left.Placement.Kind, right.Placement.Kind);
            Assert.Equal(left.Placement.StartAddress, right.Placement.StartAddress);
            Assert.Equal(left.Placement.GroupName, right.Placement.GroupName);
            Assert.Equal(left.Placement.EntryLabel, right.Placement.EntryLabel);
            Assert.Equal(left.Placement.Alignment, right.Placement.Alignment);
            Assert.Equal(left.Bytes.ToArray(), right.Bytes.ToArray());
        }

        Assert.Equal(expected.PublicSymbols.Count, actual.PublicSymbols.Count);
        for (var index = 0; index < expected.PublicSymbols.Count; index++)
        {
            Assert.Equal(expected.PublicSymbols[index].Name, actual.PublicSymbols[index].Name);
            Assert.Equal(expected.PublicSymbols[index].Value, actual.PublicSymbols[index].Value);
        }

        Assert.Equal(expected.ExternalReferences.Count, actual.ExternalReferences.Count);
        for (var index = 0; index < expected.ExternalReferences.Count; index++)
        {
            Assert.Equal(expected.ExternalReferences[index].Name, actual.ExternalReferences[index].Name);
            Assert.Equal(expected.ExternalReferences[index].UseSites, actual.ExternalReferences[index].UseSites);
        }

        Assert.Equal(expected.Fixups.Count, actual.Fixups.Count);
        for (var index = 0; index < expected.Fixups.Count; index++)
        {
            var left = expected.Fixups[index];
            var right = actual.Fixups[index];
            Assert.Equal(left.Position, right.Position);
            Assert.Equal(left.Width, right.Width);
            Assert.Equal(left.Kind, right.Kind);
            Assert.Equal(left.ExpressionText, right.ExpressionText);
        }

        Assert.Equal(expected.SourceMap.Count, actual.SourceMap.Count);
        for (var index = 0; index < expected.SourceMap.Count; index++)
        {
            var left = expected.SourceMap[index];
            var right = actual.SourceMap[index];
            Assert.Equal(left.Position, right.Position);
            Assert.Equal(left.SourceLocation, right.SourceLocation);
        }
    }

    public static SourceObject WithDefaultedVersions(SourceObject source) => new(
        new SourceObjectMetadata(
            source.Metadata.CpuId,
            source.Metadata.DialectId,
            "unknown",
            "unknown",
            source.Metadata.Credits),
        source.Segments,
        source.PublicSymbols,
        source.ExternalReferences,
        source.Fixups,
        source.SourceMap);
}
