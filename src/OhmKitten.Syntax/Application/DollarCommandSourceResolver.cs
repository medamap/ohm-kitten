using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class DollarCommandSourceResolver : IDollarCommandSourceResolver
{
    private const string CannotIncludeCode = "OHM-CMD-001";
    private const string CannotIncludeMessage = "Can't $INCLUDE!";
    private const string CannotChainMessage = "Can't $CHAIN!";

    public bool TryResolve(
        DollarCommandNode command,
        SourceResolutionContext context,
        ISourceStore store,
        SourceLocation location,
        out SourceResolutionResult? result)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(store);

        if (!location.IsValid)
        {
            throw new ArgumentException("A valid command location is required.", nameof(location));
        }

        result = null;

        if (command.Kind != DollarCommandKind.Include && command.Kind != DollarCommandKind.Chain)
        {
            return false;
        }

        var isInclude = command.Kind == DollarCommandKind.Include;
        var headMessage = isInclude ? CannotIncludeMessage : CannotChainMessage;

        if (command.OperandText.Length == 0)
        {
            result = Fail(headMessage, "a source name is required.");
            return true;
        }

        if (isInclude && context.Depth >= DollarCommandLimits.MaxIncludeNesting)
        {
            result = Fail(headMessage, "include nesting exceeds 4 levels.");
            return true;
        }

        if (!isInclude && context.Depth != 0)
        {
            result = Fail(headMessage, "$CHAIN is not allowed inside $INCLUDE.");
            return true;
        }

        if (!store.TryGetSource(command.OperandText, out var text) || text is null)
        {
            result = Fail(headMessage, string.Concat("the source '", command.OperandText, "' is not in the store."));
            return true;
        }

        result = SourceResolutionResult.FromText(text);
        return true;

        SourceResolutionResult Fail(string head, string detail) =>
            SourceResolutionResult.FromFailure(new[]
            {
                new Diagnostic(Code(CannotIncludeCode), location, string.Concat(head, ": ", detail))
            });
    }

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"The diagnostic code '{value}' is malformed.");
        }

        return code;
    }
}
