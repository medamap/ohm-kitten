using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// One line node paired with its provenance chain. Directly-read lines carry
/// the trivial chain (<see cref="LineProvenance.FromOrigin"/>); expanded
/// lines extend the incoming chain with their expansion frames instead of a
/// single span, so diagnostics and later stages resolve original positions.
/// </summary>
public sealed record ExpandedLineNode
{
    private ExpandedLineNode(LineNode line, LineProvenance provenance)
    {
        Line = line;
        Provenance = provenance;
    }

    /// <summary>The line node; always valid.</summary>
    public LineNode Line { get; }

    /// <summary>The position chain of this line; always valid.</summary>
    public LineProvenance Provenance { get; }

    /// <summary>Returns false for a missing pair; every constructed pair is valid.</summary>
    public bool IsValid =>
        Line is not null && Line.IsValid
        && Provenance is not null && Provenance.IsValid;

    /// <summary>Creates one expanded line from its parts.</summary>
    /// <param name="line">The line node; must not be null.</param>
    /// <param name="provenance">The position chain; must not be null.</param>
    public static ExpandedLineNode FromParts(LineNode line, LineProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (!line.IsValid)
        {
            throw new ArgumentException("An expanded line requires a valid line node.", nameof(line));
        }

        ArgumentNullException.ThrowIfNull(provenance);

        if (!provenance.IsValid)
        {
            throw new ArgumentException("An expanded line requires a valid provenance chain.", nameof(provenance));
        }

        return new ExpandedLineNode(line, provenance);
    }

    /// <summary>Wraps one directly-read line with its trivial chain.</summary>
    /// <param name="line">The line node; must not be null.</param>
    public static ExpandedLineNode FromDirectLine(LineNode line)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (!line.IsValid)
        {
            throw new ArgumentException("An expanded line requires a valid line node.", nameof(line));
        }

        return new ExpandedLineNode(line, LineProvenance.FromOrigin(line.Location));
    }
}
