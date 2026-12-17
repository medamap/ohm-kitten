using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkedOutputTests
{
    [Fact]
    public void ImagesMustBeOrdered()
    {
        var low = new PlacedImage(new Address(0x100), new byte[] { 0x00 });
        var high = new PlacedImage(new Address(0x200), new byte[] { 0x00 });

        Assert.Throws<ArgumentException>(() => new LinkedOutput(new[] { high, low }, EmptySymbols()));
    }

    [Fact]
    public void ImagesMustNotOverlap()
    {
        var first = new PlacedImage(new Address(0x100), new byte[] { 0x00, 0x01 });
        var second = new PlacedImage(new Address(0x101), new byte[] { 0x02 });

        Assert.Throws<ArgumentException>(() => new LinkedOutput(new[] { first, second }, EmptySymbols()));
    }

    [Fact]
    public void AdjacentImagesAreAccepted()
    {
        var first = new PlacedImage(new Address(0x100), new byte[] { 0x00 });
        var second = new PlacedImage(new Address(0x101), new byte[] { 0x01 });

        var output = new LinkedOutput(new[] { first, second }, EmptySymbols());

        Assert.Equal(2, output.Images.Count);
    }

    [Fact]
    public void NullItemsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new LinkedOutput(new PlacedImage[] { null! }, EmptySymbols()));
        Assert.Throws<ArgumentNullException>(() => new LinkedOutput(null!, EmptySymbols()));
        Assert.Throws<ArgumentNullException>(() => new LinkedOutput(
            Array.Empty<PlacedImage>(), null!));
    }

    [Fact]
    public void BlankSymbolNamesAreRejected()
    {
        var symbols = new Dictionary<string, long> { [" "] = 0x100 };

        Assert.Throws<ArgumentException>(() => new LinkedOutput(Array.Empty<PlacedImage>(), symbols));
    }

    [Fact]
    public void SymbolsEnumerateInOrdinalOrder()
    {
        var symbols = new Dictionary<string, long>
        {
            ["b"] = 2,
            ["A"] = 1,
            ["a"] = 3,
        };

        var output = new LinkedOutput(Array.Empty<PlacedImage>(), symbols);

        Assert.Equal(new[] { "A", "a", "b" }, output.Symbols.Keys.ToArray());
        Assert.Equal(1, output.Symbols["A"]);
    }

    [Fact]
    public void EntryPointIsStored()
    {
        var output = new LinkedOutput(Array.Empty<PlacedImage>(), EmptySymbols(), new Address(0x300));

        Assert.Equal(new Address(0x300), output.EntryPoint);
    }

    [Fact]
    public void EntryPointDefaultsToNull()
    {
        var output = new LinkedOutput(Array.Empty<PlacedImage>(), EmptySymbols());

        Assert.Null(output.EntryPoint);
    }

    private static IReadOnlyDictionary<string, long> EmptySymbols() =>
        new Dictionary<string, long>();
}
