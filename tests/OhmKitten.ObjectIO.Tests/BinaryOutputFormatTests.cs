using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.ObjectIO.Infrastructure;
using Xunit;

namespace OhmKitten.ObjectIO.Tests;

public sealed class BinaryOutputFormatTests
{
    [Fact]
    public void RawFormatWritesImageBytesVerbatim()
    {
        var format = CreateFormat("raw");

        var bytes = format.Write(new PlacedImage(new Address(0x3000), new byte[] { 0xAF, 0xC9 }));

        Assert.Equal(new byte[] { 0xAF, 0xC9 }, bytes);
    }

    [Fact]
    public void RawFormatWritesEmptyImageAsEmpty()
    {
        var format = CreateFormat("raw");

        Assert.Empty(format.Write(new PlacedImage(new Address(0x3000), ReadOnlySpan<byte>.Empty)));
    }

    [Fact]
    public void RawFormatWritesFullAddressSpace()
    {
        var format = CreateFormat("raw");
        var body = new byte[ushort.MaxValue + 1];
        body[0] = 0x01;
        body[body.Length - 1] = 0xFF;

        var bytes = format.Write(new PlacedImage(new Address(0x0000), body));

        Assert.Equal(body.Length, bytes.Length);
        Assert.Equal(0x01, bytes[0]);
        Assert.Equal(0xFF, bytes[bytes.Length - 1]);
    }

    [Fact]
    public void RawFormatRejectsNullImage()
    {
        var format = CreateFormat("raw");

        Assert.Throws<ArgumentNullException>(() => format.Write(null!));
    }

    [Fact]
    public void SosObjFormatWrites18ByteHeaderFollowedByBody()
    {
        var format = CreateFormat("sos-obj");

        var bytes = format.Write(new PlacedImage(new Address(0x3000), new byte[] { 0xAF, 0xC9 }));

        Assert.Equal(20, bytes.Length);
        Assert.Equal(
            new byte[]
            {
                0x00, 0x30, // load address u16 LE
                0x02, 0x00, 0x00, 0x00, // body size u32 LE
                0x00, 0x30, // entry address u16 LE
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // reserved
                0xAF, 0xC9, // body
            },
            bytes);
    }

    [Fact]
    public void SosObjFormatWritesHeaderOnlyForEmptyImage()
    {
        var format = CreateFormat("sos-obj");

        var bytes = format.Write(new PlacedImage(new Address(0x4000), ReadOnlySpan<byte>.Empty));

        Assert.Equal(18, bytes.Length);
        Assert.Equal(new byte[] { 0x00, 0x40 }, bytes.Take(2).ToArray());
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x00 }, bytes.Skip(2).Take(4).ToArray());
        Assert.Equal(new byte[] { 0x00, 0x40 }, bytes.Skip(6).Take(2).ToArray());
        Assert.All(bytes.Skip(8), reserved => Assert.Equal(0, reserved));
    }

    [Fact]
    public void SosObjFormatEncodesFullAddressSpaceSize()
    {
        var format = CreateFormat("sos-obj");

        var bytes = format.Write(new PlacedImage(new Address(0x0000), new byte[ushort.MaxValue + 1]));

        Assert.Equal(18 + ushort.MaxValue + 1, bytes.Length);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x01, 0x00 }, bytes.Skip(2).Take(4).ToArray());
    }

    [Fact]
    public void SosObjFormatRejectsNullImage()
    {
        var format = CreateFormat("sos-obj");

        Assert.Throws<ArgumentNullException>(() => format.Write(null!));
    }

    [Fact]
    public void BinaryFormatsAreDeterministic()
    {
        var raw = CreateFormat("raw");
        var sos = CreateFormat("sos-obj");
        var image = new PlacedImage(new Address(0x1234), new byte[] { 0x01, 0x02, 0x03 });

        for (var round = 0; round < 25; round++)
        {
            Assert.Equal(new byte[] { 0x01, 0x02, 0x03 }, raw.Write(image));
            Assert.Equal(sos.Write(image), sos.Write(image));
        }
    }

    [Fact]
    public void RegisteredFormatsCarryDistinctIds()
    {
        using var provider = new ServiceCollection().AddObjectIO().BuildServiceProvider();
        var ids = provider.GetRequiredService<IEnumerable<IBinaryOutputFormat>>()
            .Select(format => format.FormatId)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(new[] { "raw", "sos-obj" }, ids);
    }

    private static IBinaryOutputFormat CreateFormat(string formatId)
    {
        using var provider = new ServiceCollection().AddObjectIO().BuildServiceProvider();
        var format = provider.GetRequiredService<IEnumerable<IBinaryOutputFormat>>()
            .Single(candidate => candidate.FormatId == formatId);
        return format;
    }
}
