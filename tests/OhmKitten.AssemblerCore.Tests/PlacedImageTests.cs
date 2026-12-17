using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.AssemblerCore.Tests;

public sealed class PlacedImageTests
{
    [Fact]
    public void ConstructorKeepsStartAddressAndBytes()
    {
        var image = new PlacedImage(new Address(0x3000), new byte[] { 0xAF, 0xC9 });

        Assert.Equal(new Address(0x3000), image.StartAddress);
        Assert.Equal(2, image.Length);
        Assert.Equal(new byte[] { 0xAF, 0xC9 }, image.Bytes.ToArray());
    }

    [Fact]
    public void ConstructorCopiesBytesDefensively()
    {
        var source = new byte[] { 0x01, 0x02 };
        var image = new PlacedImage(new Address(0x1000), source);
        source[0] = 0xFF;

        Assert.Equal(new byte[] { 0x01, 0x02 }, image.Bytes.ToArray());
    }

    [Fact]
    public void CopyBytesReturnsIndependentArray()
    {
        var image = new PlacedImage(new Address(0x1000), new byte[] { 0x01 });
        var copy = image.CopyBytes();
        copy[0] = 0xFF;

        Assert.Equal(new byte[] { 0x01 }, image.Bytes.ToArray());
    }

    [Fact]
    public void EmptyImageIsAllowed()
    {
        var image = new PlacedImage(new Address(0x4000), ReadOnlySpan<byte>.Empty);

        Assert.Equal(0, image.Length);
        Assert.Empty(image.Bytes.ToArray());
    }

    [Fact]
    public void FullAddressSpaceImageIsAllowed()
    {
        var image = new PlacedImage(new Address(0x0000), new byte[ushort.MaxValue + 1]);

        Assert.Equal(ushort.MaxValue + 1, image.Length);
    }

    [Fact]
    public void ImageEndingExactlyAtAddressSpaceEndIsAllowed()
    {
        var image = new PlacedImage(new Address(0xFFFF), new byte[] { 0xC9 });

        Assert.Equal(new Address(0xFFFF), image.StartAddress);
        Assert.Single(image.Bytes.ToArray());
    }

    [Fact]
    public void ImageExtendingBeyondAddressSpaceIsRejected()
    {
        Assert.Throws<ArgumentException>(() => new PlacedImage(new Address(0xFFFF), new byte[] { 0x01, 0x02 }));
    }

    [Fact]
    public void ImageLargerThanAddressSpaceIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlacedImage(new Address(0x0000), new byte[ushort.MaxValue + 2]));
    }
}
