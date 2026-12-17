namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Resolution port to symbol management. The evaluator only sees this port and
/// never touches a concrete symbol table; the Symbols responsibility (or the
/// session adapter over it) supplies the implementation.
/// </summary>
public interface ISymbolResolver
{
    /// <summary>
    /// Resolves one symbol reference by its exact name text.
    /// Returns an unresolved value for a not-currently-known name (a forward
    /// reference), never a placeholder value. The name is passed through
    /// unchanged; casing and normalization rules belong to the implementation.
    /// </summary>
    /// <param name="name">The exact reference text; never null or empty.</param>
    /// <returns>A resolved, unresolved, or error value.</returns>
    ExpressionValue ResolveSymbol(string name);
}
