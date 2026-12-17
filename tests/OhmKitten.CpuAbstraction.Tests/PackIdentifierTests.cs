using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackIdentifierTests
{
    [Fact]
    public void BlankIdentifiersThrow()
    {
        Assert.Throws<ArgumentException>(() => new CpuPackId(string.Empty));
        Assert.Throws<ArgumentException>(() => new CpuPackId("  "));
        Assert.Throws<ArgumentException>(() => new CpuSubsetId(string.Empty));
        Assert.Throws<ArgumentException>(() => new CpuSubsetId("  "));
        Assert.Throws<ArgumentException>(() => new CpuRevisionId(string.Empty));
        Assert.Throws<ArgumentException>(() => new CpuRevisionId("  "));
    }

    [Fact]
    public void IdentifiersCompareOrdinally()
    {
        Assert.True(new CpuPackId("z80").Equals(new CpuPackId("z80")));
        Assert.False(new CpuPackId("z80").Equals(new CpuPackId("Z80")));
        Assert.True(new CpuPackId("z80") == new CpuPackId("z80"));
        Assert.True(new CpuPackId("z80") != new CpuPackId("z180"));
        Assert.True(new CpuPackId("z80").CompareTo(new CpuPackId("z180")) > 0);
        Assert.Equal("z80", new CpuPackId("z80").ToString());
        Assert.True(new CpuPackId("z80").IsValid);
        Assert.False(default(CpuPackId).IsValid);

        Assert.True(new CpuSubsetId("base") == new CpuSubsetId("base"));
        Assert.True(new CpuSubsetId("base") != new CpuSubsetId("derived"));
        Assert.True(new CpuSubsetId("base").CompareTo(new CpuSubsetId("derived")) < 0);
        Assert.False(default(CpuSubsetId).IsValid);

        Assert.True(new CpuRevisionId("rev-a") == new CpuRevisionId("rev-a"));
        Assert.True(new CpuRevisionId("rev-a") != new CpuRevisionId("rev-b"));
        Assert.False(default(CpuRevisionId).IsValid);
    }

    [Fact]
    public void FormatVersionIsOne()
    {
        Assert.Equal(1, CpuPackFormatVersion.Current);
    }
}
