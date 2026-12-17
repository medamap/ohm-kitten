using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace OhmKitten.Syntax.Application;

/// <summary>Registers the Syntax application services.</summary>
public static class SyntaxServiceCollectionExtensions
{
    /// <summary>Adds the Syntax expression evaluator, line parser, pseudo-instruction parser, $-command parser, $-command source resolver, scope-directive parser, macro expander, conditional filter, structured-statement parser, and structured-block validator to the service collection once.</summary>
    /// <param name="services">The service collection to update.</param>
    /// <returns>The same service collection for fluent composition.</returns>
    public static IServiceCollection AddSyntax(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IExpressionEvaluator, ExpressionEvaluator>();
        services.TryAddSingleton<IExpressionParser, ExpressionParser>();
        services.TryAddSingleton<ILineParser, LineParser>();
        services.TryAddSingleton<IPseudoInstructionParser, PseudoInstructionParser>();
        services.TryAddSingleton<IDollarCommandParser, DollarCommandParser>();
        services.TryAddSingleton<IDollarCommandSourceResolver, DollarCommandSourceResolver>();
        services.TryAddSingleton<IScopeDirectiveParser, ScopeDirectiveParser>();
        services.TryAddSingleton<IMacroExpander, MacroExpander>();
        services.TryAddSingleton<IConditionalFilter, ConditionalFilter>();
        services.TryAddSingleton<IStructuredStatementParser, StructuredStatementParser>();
        services.TryAddSingleton<IStructuredBlockValidator, StructuredBlockValidator>();
        return services;
    }
}
