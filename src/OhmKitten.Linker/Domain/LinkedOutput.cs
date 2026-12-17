using System.Collections.ObjectModel;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.Linker.Domain;

/// <summary>Placed link output: split images, resolved symbols, and the entry point.</summary>
public sealed class LinkedOutput
{
    private readonly ReadOnlyCollection<PlacedImage> _images;
    private readonly ReadOnlyDictionary<string, long> _symbols;

    public LinkedOutput(
        IEnumerable<PlacedImage> images,
        IReadOnlyDictionary<string, long> symbols,
        Address? entryPoint = null)
    {
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(symbols);

        var imageArray = images.ToArray();
        if (imageArray.Any(image => image is null))
        {
            throw new ArgumentException("Linked images must not contain null items.", nameof(images));
        }

        for (var index = 1; index < imageArray.Length; index++)
        {
            var previous = imageArray[index - 1];
            var current = imageArray[index];
            var previousEnd = (long)previous.StartAddress.Value + previous.Length;
            if ((long)current.StartAddress.Value < previousEnd)
            {
                throw new ArgumentException("Linked images must be ordered by address and must not overlap.", nameof(images));
            }
        }

        var orderedSymbols = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var pair in symbols)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
            {
                throw new ArgumentException("A linked symbol name must not be empty.", nameof(symbols));
            }

            orderedSymbols.Add(pair.Key, pair.Value);
        }

        _images = Array.AsReadOnly(imageArray);
        _symbols = new ReadOnlyDictionary<string, long>(orderedSymbols);
        EntryPoint = entryPoint;
    }

    /// <summary>Gap-free placed images in ascending address order; each gap is a split boundary.</summary>
    public IReadOnlyList<PlacedImage> Images => _images;

    /// <summary>
    /// Exported names (PUBLIC symbols and ORG LABEL entries) resolved to linked
    /// values: segment symbols as absolute addresses, absolute symbols as declared.
    /// </summary>
    public IReadOnlyDictionary<string, long> Symbols => _symbols;

    /// <summary>Resolved entry address. Only link mode d supplies one.</summary>
    public Address? EntryPoint { get; }
}
