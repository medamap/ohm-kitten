using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackEndiannessTests
{
    [Fact]
    public void PresetsAreValid()
    {
        Assert.True(PackEndianness.LittleEndian.IsValid);
        Assert.True(PackEndianness.BigEndian.IsValid);
        Assert.NotEqual(PackEndianness.LittleEndian, PackEndianness.BigEndian);
    }

    [Fact]
    public void LittleEndianExpandsIdentity()
    {
        var expanded32 = PackEndianness.LittleEndian.Expand32();
        Assert.Equal(new[] { 0, 1, 2, 3 }, expanded32);

        var expanded64 = PackEndianness.LittleEndian.Expand64();
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6, 7 }, expanded64);
    }

    [Fact]
    public void BigEndianExpandsReversed()
    {
        Assert.Equal(new[] { 1, 0 }, PackEndianness.BigEndian.ByteOrder16);
        Assert.Equal(new[] { 3, 2, 1, 0 }, PackEndianness.BigEndian.Expand32());
        Assert.Equal(new[] { 7, 6, 5, 4, 3, 2, 1, 0 }, PackEndianness.BigEndian.Expand64());
    }

    [Fact]
    public void MiddleEndianWordSwapIsExpressible()
    {
        var middle = new PackEndianness(
            new[] { 0, 1 },
            new[] { 1, 0 },
            new[] { 0, 1 },
            new[] { 0, 1, 2, 3 },
            new[] { 0, 1 });

        Assert.True(middle.IsValid);
        Assert.Equal(new[] { 2, 3, 0, 1 }, middle.Expand32());
    }

    [Theory]
    [InlineData(new[] { 0, 0 })]
    [InlineData(new[] { 0, 2 })]
    [InlineData(new[] { 0 })]
    [InlineData(new[] { 0, 1, 2 })]
    public void BrokenOrdersAreInvalid(int[] byteOrder16)
    {
        var broken = new PackEndianness(
            byteOrder16,
            new[] { 0, 1 },
            new[] { 0, 1 },
            new[] { 0, 1, 2, 3 },
            new[] { 0, 1 });

        Assert.False(broken.IsValid);
    }

    [Fact]
    public void BrokenWordOrderExpandsEmpty()
    {
        var broken = new PackEndianness(
            new[] { 0, 1 },
            new[] { 0, 0 },
            new[] { 0, 1 },
            new[] { 0, 1, 2, 3 },
            new[] { 0, 1 });

        Assert.False(broken.IsValid);
        Assert.Empty(broken.Expand32());
    }

    [Fact]
    public void NullOrdersThrow()
    {
        Assert.Throws<ArgumentNullException>(() => new PackEndianness(
            null!,
            new[] { 0, 1 },
            new[] { 0, 1 },
            new[] { 0, 1, 2, 3 },
            new[] { 0, 1 }));
    }
}
