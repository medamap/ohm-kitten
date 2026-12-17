namespace OhmKitten.Common.Domain;

/// <summary>
/// One $INCLUDE step inside a <see cref="LineProvenance"/> chain: where the
/// include was requested and which named source it pulled in. The session
/// (which owns the source walk) attaches these; the macro expander preserves
/// incoming chains while appending expansion frames.
/// </summary>
public sealed record IncludeFrame
{
    private IncludeFrame(SourceLocation includeLocation, string includedSourceName)
    {
        IncludeLocation = includeLocation;
        IncludedSourceName = includedSourceName;
    }

    /// <summary>The position of the $INCLUDE directive that pulled the source in.</summary>
    public SourceLocation IncludeLocation { get; }

    /// <summary>The pulled-in source name; never empty.</summary>
    public string IncludedSourceName { get; }

    /// <summary>Returns false for a missing frame; every constructed frame is valid.</summary>
    public bool IsValid =>
        IncludeLocation.IsValid
        && IncludedSourceName is not null
        && IncludedSourceName.Length != 0;

    /// <summary>Creates one include frame from its already-separated parts.</summary>
    /// <param name="includeLocation">The $INCLUDE position; must be valid.</param>
    /// <param name="includedSourceName">The pulled-in source name; must not be empty.</param>
    public static IncludeFrame FromParts(SourceLocation includeLocation, string includedSourceName)
    {
        if (!includeLocation.IsValid)
        {
            throw new ArgumentException("An include frame requires a valid $INCLUDE location.", nameof(includeLocation));
        }

        if (includedSourceName is null || includedSourceName.Length == 0)
        {
            throw new ArgumentException("An include frame requires a non-empty source name.", nameof(includedSourceName));
        }

        return new IncludeFrame(includeLocation, includedSourceName);
    }
}
