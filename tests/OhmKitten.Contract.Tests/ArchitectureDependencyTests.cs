using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using OhmKitten.AssemblerCore.Presentation;
using OhmKitten.Common.Domain;
using OhmKitten.Composition;
using OhmKitten.Native;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Library.Domain;
using OhmKitten.Linker.Domain;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.Options.Domain;
using OhmKitten.Pure.Cli;
using OhmKitten.Symbols.Domain;
using OhmKitten.Syntax.Domain;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace OhmKitten.Contract.Tests;

public sealed class ArchitectureDependencyTests
{
    private static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(
            typeof(IAssemblerFacade).Assembly,
            typeof(Address).Assembly,
            typeof(AssembleOptions).Assembly,
            typeof(CpuPackId).Assembly,
            typeof(ExpressionNode).Assembly,
            typeof(ILibrarian).Assembly,
            typeof(ILinker).Assembly,
            typeof(ISourceObjectFormat).Assembly,
            typeof(SymbolTable).Assembly,
            typeof(ICpuPackRegistry).Assembly,
            typeof(NativeExports).Assembly,
            typeof(PureZ80CliApp).Assembly)
        .Build();

    private static readonly IObjectProvider<IType> DomainLayer = Types().That()
        .ResideInNamespace("OhmKitten.Common.Domain")
        .Or().ResideInNamespace("OhmKitten.AssemblerCore.Domain")
        .Or().ResideInNamespace("OhmKitten.CpuAbstraction.Domain")
        .Or().ResideInNamespace("OhmKitten.Library.Domain")
        .Or().ResideInNamespace("OhmKitten.Linker.Domain")
        .Or().ResideInNamespace("OhmKitten.ObjectIO.Domain")
        .Or().ResideInNamespace("OhmKitten.Options.Domain")
        .Or().ResideInNamespace("OhmKitten.Syntax.Domain")
        .Or().ResideInNamespace("OhmKitten.Symbols.Domain")
        .As("Domain layer");

    private static readonly IObjectProvider<IType> ApplicationLayer = Types().That()
        .ResideInNamespace("OhmKitten.AssemblerCore.Application")
        .Or().ResideInNamespace("OhmKitten.CpuAbstraction.Application")
        .Or().ResideInNamespace("OhmKitten.Library.Application")
        .Or().ResideInNamespace("OhmKitten.Linker.Application")
        .Or().ResideInNamespace("OhmKitten.Options.Application")
        .Or().ResideInNamespace("OhmKitten.Syntax.Application")
        .As("Application layer");

    private static readonly IObjectProvider<IType> InfrastructureLayer = Types().That()
        .ResideInNamespace("OhmKitten.AssemblerCore.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.Library.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.ObjectIO.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.Options.Infrastructure")
        .As("Infrastructure layer");

    private static readonly IObjectProvider<IType> PresentationLayer = Types().That()
        .ResideInNamespace("OhmKitten.AssemblerCore.Presentation")
        .As("Presentation layer");

    private static readonly IObjectProvider<IType> OuterLayers = Types().That()
        .ResideInNamespace("OhmKitten.AssemblerCore.Application")
        .Or().ResideInNamespace("OhmKitten.CpuAbstraction.Application")
        .Or().ResideInNamespace("OhmKitten.Library.Application")
        .Or().ResideInNamespace("OhmKitten.Linker.Application")
        .Or().ResideInNamespace("OhmKitten.Options.Application")
        .Or().ResideInNamespace("OhmKitten.Syntax.Application")
        .Or().ResideInNamespace("OhmKitten.AssemblerCore.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.Library.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.ObjectIO.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.Options.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.AssemblerCore.Presentation")
        .As("outer layers");

    private static readonly IObjectProvider<IType> InfrastructureAndPresentationLayers = Types().That()
        .ResideInNamespace("OhmKitten.AssemblerCore.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.Library.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.ObjectIO.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.Options.Infrastructure")
        .Or().ResideInNamespace("OhmKitten.AssemblerCore.Presentation")
        .As("infrastructure and presentation layers");

    private static readonly string[] ResponsibilityAssemblyNames =
    [
        typeof(AssembleOptions).Assembly.GetName().Name!,
        typeof(CpuPackId).Assembly.GetName().Name!,
        typeof(ExpressionNode).Assembly.GetName().Name!,
        typeof(ILibrarian).Assembly.GetName().Name!,
        typeof(ILinker).Assembly.GetName().Name!,
        typeof(NativeExports).Assembly.GetName().Name!,
        typeof(ISourceObjectFormat).Assembly.GetName().Name!,
        typeof(SymbolTable).Assembly.GetName().Name!
    ];

    [Fact]
    public void Domain_must_not_depend_on_outer_layers()
    {
        CheckRule(Types().That().Are(DomainLayer)
            .Should().NotDependOnAny(OuterLayers)
            .Because("dependencies must point inward from the Domain layer")
            .WithoutRequiringPositiveResults());
    }

    [Fact]
    public void Application_must_not_depend_on_infrastructure_or_presentation()
    {
        CheckRule(Types().That().Are(ApplicationLayer)
            .Should().NotDependOnAny(InfrastructureAndPresentationLayers)
            .Because("Application must not depend on outer adapters")
            .WithoutRequiringPositiveResults());
    }

    [Fact]
    public void Infrastructure_and_presentation_must_not_depend_on_each_other()
    {
        CheckRule(Types().That().Are(InfrastructureLayer)
            .Should().NotDependOnAny(PresentationLayer)
            .Because("Infrastructure and Presentation are separate outer adapters")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(PresentationLayer)
            .Should().NotDependOnAny(InfrastructureLayer)
            .Because("Infrastructure and Presentation are separate outer adapters")
            .WithoutRequiringPositiveResults());
    }

    [Fact]
    public void Shared_common_must_not_depend_on_product_assemblies()
    {
        var productAssemblies = Types().That()
            .ResideInAssembly(typeof(IAssemblerFacade).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(AssembleOptions).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(CpuPackId).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ExpressionNode).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ILibrarian).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ILinker).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ISourceObjectFormat).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(SymbolTable).Assembly.GetName().Name!)
            .As("product assemblies");

        CheckRule(Types().That().ResideInAssembly(typeof(Address).Assembly.GetName().Name!)
            .Should().NotDependOnAny(productAssemblies)
            .Because("shared Common is a dependency of product responsibilities, not their dependent")
            .WithoutRequiringPositiveResults());
    }

    [Fact]
    public void Core_options_syntax_symbols_cpu_objectio_linker_and_library_domain_models_must_remain_decoupled()
    {
        var coreDomain = Types().That().ResideInNamespace("OhmKitten.AssemblerCore.Domain").As("Core Domain");
        var libraryDomain = Types().That().ResideInNamespace("OhmKitten.Library.Domain").As("Library Domain");
        var linkerDomain = Types().That().ResideInNamespace("OhmKitten.Linker.Domain").As("Linker Domain");
        var objectioDomain = Types().That().ResideInNamespace("OhmKitten.ObjectIO.Domain").As("ObjectIO Domain");
        var cpuDomain = Types().That().ResideInNamespace("OhmKitten.CpuAbstraction.Domain").As("CpuAbstraction Domain");
        var optionsDomain = Types().That().ResideInNamespace("OhmKitten.Options.Domain").As("Options Domain");
        var syntaxDomain = Types().That().ResideInNamespace("OhmKitten.Syntax.Domain").As("Syntax Domain");
        var symbolsDomain = Types().That().ResideInNamespace("OhmKitten.Symbols.Domain").As("Symbols Domain");

        CheckRule(Types().That().Are(coreDomain)
            .Should().NotDependOnAny(optionsDomain)
            .Because("Core Domain must not depend on Options internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(coreDomain)
            .Should().NotDependOnAny(syntaxDomain)
            .Because("Core Domain must not depend on Syntax internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(coreDomain)
            .Should().NotDependOnAny(symbolsDomain)
            .Because("Core Domain must not depend on Symbols internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(optionsDomain)
            .Should().NotDependOnAny(coreDomain)
            .Because("Options Domain must not depend on Core internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(optionsDomain)
            .Should().NotDependOnAny(syntaxDomain)
            .Because("Options Domain must not depend on Syntax internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(optionsDomain)
            .Should().NotDependOnAny(symbolsDomain)
            .Because("Options Domain must not depend on Symbols internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(syntaxDomain)
            .Should().NotDependOnAny(coreDomain)
            .Because("Syntax Domain must not depend on Core internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(syntaxDomain)
            .Should().NotDependOnAny(optionsDomain)
            .Because("Syntax Domain must not depend on Options internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(syntaxDomain)
            .Should().NotDependOnAny(symbolsDomain)
            .Because("Syntax Domain must not depend on Symbols internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(symbolsDomain)
            .Should().NotDependOnAny(coreDomain)
            .Because("Symbols Domain must not depend on Core internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(symbolsDomain)
            .Should().NotDependOnAny(optionsDomain)
            .Because("Symbols Domain must not depend on Options internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(symbolsDomain)
            .Should().NotDependOnAny(syntaxDomain)
            .Because("Symbols Domain must not depend on Syntax internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(coreDomain)
            .Should().NotDependOnAny(cpuDomain)
            .Because("Core Domain must not depend on CpuAbstraction internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(optionsDomain)
            .Should().NotDependOnAny(cpuDomain)
            .Because("Options Domain must not depend on CpuAbstraction internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(syntaxDomain)
            .Should().NotDependOnAny(cpuDomain)
            .Because("Syntax Domain must not depend on CpuAbstraction internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(symbolsDomain)
            .Should().NotDependOnAny(cpuDomain)
            .Because("Symbols Domain must not depend on CpuAbstraction internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(cpuDomain)
            .Should().NotDependOnAny(coreDomain)
            .Because("CpuAbstraction Domain must not depend on Core internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(cpuDomain)
            .Should().NotDependOnAny(optionsDomain)
            .Because("CpuAbstraction Domain must not depend on Options internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(cpuDomain)
            .Should().NotDependOnAny(syntaxDomain)
            .Because("CpuAbstraction Domain must not depend on Syntax internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(cpuDomain)
            .Should().NotDependOnAny(symbolsDomain)
            .Because("CpuAbstraction Domain must not depend on Symbols internals")
            .WithoutRequiringPositiveResults());

        // ObjectIO serializes the Core-owned SourceObject model, so its Domain names the Core
        // contract by design (§2.2 coordination via the Core public contract, D1). Only the
        // reverse direction and the sibling pairs are forbidden here.
        CheckRule(Types().That().Are(coreDomain)
            .Should().NotDependOnAny(objectioDomain)
            .Because("Core Domain must not depend on ObjectIO internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(optionsDomain)
            .Should().NotDependOnAny(objectioDomain)
            .Because("Options Domain must not depend on ObjectIO internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(objectioDomain)
            .Should().NotDependOnAny(optionsDomain)
            .Because("ObjectIO Domain must not depend on Options internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(syntaxDomain)
            .Should().NotDependOnAny(objectioDomain)
            .Because("Syntax Domain must not depend on ObjectIO internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(objectioDomain)
            .Should().NotDependOnAny(syntaxDomain)
            .Because("ObjectIO Domain must not depend on Syntax internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(symbolsDomain)
            .Should().NotDependOnAny(objectioDomain)
            .Because("Symbols Domain must not depend on ObjectIO internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(objectioDomain)
            .Should().NotDependOnAny(symbolsDomain)
            .Because("ObjectIO Domain must not depend on Symbols internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(cpuDomain)
            .Should().NotDependOnAny(objectioDomain)
            .Because("CpuAbstraction Domain must not depend on ObjectIO internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(objectioDomain)
            .Should().NotDependOnAny(cpuDomain)
            .Because("ObjectIO Domain must not depend on CpuAbstraction internals")
            .WithoutRequiringPositiveResults());

        // The linker consumes the Core-owned SourceObject model, so its Domain names the Core
        // contract by design (same one-directional allowance as ObjectIO). Only the reverse
        // direction and the sibling pairs are forbidden here.
        CheckRule(Types().That().Are(coreDomain)
            .Should().NotDependOnAny(linkerDomain)
            .Because("Core Domain must not depend on Linker internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(optionsDomain)
            .Should().NotDependOnAny(linkerDomain)
            .Because("Options Domain must not depend on Linker internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(linkerDomain)
            .Should().NotDependOnAny(optionsDomain)
            .Because("Linker Domain must not depend on Options internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(syntaxDomain)
            .Should().NotDependOnAny(linkerDomain)
            .Because("Syntax Domain must not depend on Linker internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(linkerDomain)
            .Should().NotDependOnAny(syntaxDomain)
            .Because("Linker Domain must not depend on Syntax internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(symbolsDomain)
            .Should().NotDependOnAny(linkerDomain)
            .Because("Symbols Domain must not depend on Linker internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(linkerDomain)
            .Should().NotDependOnAny(symbolsDomain)
            .Because("Linker Domain must not depend on Symbols internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(cpuDomain)
            .Should().NotDependOnAny(linkerDomain)
            .Because("CpuAbstraction Domain must not depend on Linker internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(linkerDomain)
            .Should().NotDependOnAny(cpuDomain)
            .Because("Linker Domain must not depend on CpuAbstraction internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(objectioDomain)
            .Should().NotDependOnAny(linkerDomain)
            .Because("ObjectIO Domain must not depend on Linker internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(linkerDomain)
            .Should().NotDependOnAny(objectioDomain)
            .Because("Linker Domain must not depend on ObjectIO internals")
            .WithoutRequiringPositiveResults());

        // The librarian archives the Core-owned SourceObject model, so its Domain names the Core
        // contract by design (same one-directional allowance as ObjectIO and the linker). Only the
        // reverse direction and the sibling pairs are forbidden here.
        CheckRule(Types().That().Are(coreDomain)
            .Should().NotDependOnAny(libraryDomain)
            .Because("Core Domain must not depend on Library internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(optionsDomain)
            .Should().NotDependOnAny(libraryDomain)
            .Because("Options Domain must not depend on Library internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(libraryDomain)
            .Should().NotDependOnAny(optionsDomain)
            .Because("Library Domain must not depend on Options internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(syntaxDomain)
            .Should().NotDependOnAny(libraryDomain)
            .Because("Syntax Domain must not depend on Library internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(libraryDomain)
            .Should().NotDependOnAny(syntaxDomain)
            .Because("Library Domain must not depend on Syntax internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(symbolsDomain)
            .Should().NotDependOnAny(libraryDomain)
            .Because("Symbols Domain must not depend on Library internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(libraryDomain)
            .Should().NotDependOnAny(symbolsDomain)
            .Because("Library Domain must not depend on Symbols internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(cpuDomain)
            .Should().NotDependOnAny(libraryDomain)
            .Because("CpuAbstraction Domain must not depend on Library internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(libraryDomain)
            .Should().NotDependOnAny(cpuDomain)
            .Because("Library Domain must not depend on CpuAbstraction internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(objectioDomain)
            .Should().NotDependOnAny(libraryDomain)
            .Because("ObjectIO Domain must not depend on Library internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(libraryDomain)
            .Should().NotDependOnAny(objectioDomain)
            .Because("Library Domain must not depend on ObjectIO internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(linkerDomain)
            .Should().NotDependOnAny(libraryDomain)
            .Because("Linker Domain must not depend on Library internals")
            .WithoutRequiringPositiveResults());

        CheckRule(Types().That().Are(libraryDomain)
            .Should().NotDependOnAny(linkerDomain)
            .Because("Library Domain must not depend on Linker internals")
            .WithoutRequiringPositiveResults());
    }

    [Fact]
    public void Responsibility_assemblies_must_not_reference_siblings()
    {
        // Core is the public-contract hub, not a sibling responsibility: §8.1 allows its facade to accept AssembleOptions.
        // Register each additional responsibility assembly here; M1 adds Syntax and activates the Options/Syntax pair check.
        // M2 adds Symbols and activates the six directed pair checks across Options, Syntax, and Symbols.
        // M3 adds CpuAbstraction and activates the twelve directed pair checks across the four responsibilities.
        // OHM-0025 adds ObjectIO and activates the twenty directed pair checks across the five responsibilities.
        // OHM-0027 adds Linker and activates the thirty directed pair checks across the six responsibilities.
        // OHM-0028 adds Library and activates the forty-two directed pair checks across the seven responsibilities.
        Assert.NotEmpty(ResponsibilityAssemblyNames);

        foreach (var sourceAssembly in ResponsibilityAssemblyNames)
        {
            foreach (var targetAssembly in ResponsibilityAssemblyNames)
            {
                if (sourceAssembly == targetAssembly)
                {
                    continue;
                }

                CheckRule(Types().That().ResideInAssembly(sourceAssembly)
                    .Should().NotDependOnAny(Types().That().ResideInAssembly(targetAssembly))
                    .Because("responsibility assemblies must not reference sibling responsibilities")
                    .WithoutRequiringPositiveResults());
            }
        }
    }

    [Fact]
    public void Core_must_not_know_cpu_concrete()
    {
        // Addendum §2.2: the core never names CPU specifics. The sibling set above
        // excludes the Core hub and shared Common, so this rule covers them too:
        // nothing outside CpuAbstraction may depend on it.
        var cpuAssembly = Types().That()
            .ResideInAssembly(typeof(CpuPackId).Assembly.GetName().Name!)
            .As("CpuAbstraction assembly");

        var outsiders = Types().That()
            .ResideInAssembly(typeof(IAssemblerFacade).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(Address).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(AssembleOptions).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ExpressionNode).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ILibrarian).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ILinker).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ISourceObjectFormat).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(SymbolTable).Assembly.GetName().Name!)
            .As("assemblies outside CpuAbstraction");

        CheckRule(Types().That().Are(outsiders)
            .Should().NotDependOnAny(cpuAssembly)
            .Because("the core must not know CPU specifics")
            .WithoutRequiringPositiveResults());
    }

    [Fact]
    public void Responsibilities_core_and_common_must_not_depend_on_composition_root()
    {
        // OhmKitten.Composition is the composition root (design v1.0 §2.3), not a sibling
        // responsibility; it wires responsibilities together, so dependencies must point
        // inward from Composition, never back toward it.
        var compositionAssembly = Types().That()
            .ResideInAssembly(typeof(ICpuPackRegistry).Assembly.GetName().Name!)
            .As("Composition root assembly");

        var innerAssemblies = Types().That()
            .ResideInAssembly(typeof(IAssemblerFacade).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(Address).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(AssembleOptions).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(CpuPackId).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ExpressionNode).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ILibrarian).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ILinker).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ISourceObjectFormat).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(SymbolTable).Assembly.GetName().Name!)
            .As("inner core, common, and responsibility assemblies");

        CheckRule(Types().That().Are(innerAssemblies)
            .Should().NotDependOnAny(compositionAssembly)
            .Because("inner assemblies must never depend on the composition root")
            .WithoutRequiringPositiveResults());
    }

    [Fact]
    public void Inner_assemblies_and_composition_must_not_depend_on_cli_host()
    {
        // OhmKitten.Pure.Cli is an outer Presentation host (design v1.0 §2.3 / §8.3),
        // not a sibling responsibility; dependencies must point inward from the CLI host
        // toward Composition and inner assemblies, never back toward the CLI host.
        var cliAssembly = Types().That()
            .ResideInAssembly(typeof(PureZ80CliApp).Assembly.GetName().Name!)
            .As("PureZ80 CLI host assembly");

        var innerAndCompositionAssemblies = Types().That()
            .ResideInAssembly(typeof(IAssemblerFacade).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(Address).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(AssembleOptions).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(CpuPackId).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ExpressionNode).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ILibrarian).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ILinker).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ISourceObjectFormat).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(SymbolTable).Assembly.GetName().Name!)
            .Or().ResideInAssembly(typeof(ICpuPackRegistry).Assembly.GetName().Name!)
            .As("inner assemblies and composition root");

        CheckRule(Types().That().Are(innerAndCompositionAssemblies)
            .Should().NotDependOnAny(cliAssembly)
            .Because("inner assemblies and composition root must never depend on a CLI presentation host")
            .WithoutRequiringPositiveResults());
    }

    // M0 intentionally includes empty layers and forbidden edges may have zero instances; check absence of violations only.
    private static void CheckRule(IArchRule rule) => rule.Check(Architecture);
}
