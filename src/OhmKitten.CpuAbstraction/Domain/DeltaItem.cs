namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One差分 item of a derived pack's delta (E3): a kind plus the kind's payload. Only the payload members of the item's kind are set.</summary>
public sealed class DeltaItem : IEquatable<DeltaItem>
{
    private DeltaItem(
        DeltaKind kind,
        InstructionDefinition? instruction,
        InstructionReference? target,
        RegisterDefinition? register,
        AddressingModeDefinition? mode,
        AssemblerStateVariable? stateVariable,
        StateTransition? transition,
        NotationOptimizationRule? optimizationRule,
        BranchRangeRule? branchRule,
        CpuDiagnosticDefinition? diagnostic,
        DialectMapping? dialectMapping,
        CpuSubsetId? subset,
        ConditionLoweringRule? loweringRule)
    {
        Kind = kind;
        Instruction = instruction;
        Target = target;
        Register = register;
        Mode = mode;
        StateVariable = stateVariable;
        Transition = transition;
        OptimizationRule = optimizationRule;
        BranchRule = branchRule;
        Diagnostic = diagnostic;
        DialectMapping = dialectMapping;
        Subset = subset;
        LoweringRule = loweringRule;
    }

    public DeltaKind Kind { get; }

    public InstructionDefinition? Instruction { get; }

    public InstructionReference? Target { get; }

    public RegisterDefinition? Register { get; }

    public AddressingModeDefinition? Mode { get; }

    public AssemblerStateVariable? StateVariable { get; }

    public StateTransition? Transition { get; }

    public NotationOptimizationRule? OptimizationRule { get; }

    public BranchRangeRule? BranchRule { get; }

    public CpuDiagnosticDefinition? Diagnostic { get; }

    public DialectMapping? DialectMapping { get; }

    public CpuSubsetId? Subset { get; }

    public ConditionLoweringRule? LoweringRule { get; }

    public bool IsValid =>
        Kind switch
        {
            DeltaKind.AddInstruction => Instruction is not null && Instruction.IsValid && Target is null,
            DeltaKind.RemoveInstruction => Target is not null && Target.Value.IsValid && Instruction is null,
            DeltaKind.OverrideInstruction => Target is not null && Target.Value.IsValid && Instruction is not null && Instruction.IsValid,
            DeltaKind.AddRegister => Register is not null && Register.IsValid,
            DeltaKind.AddMode => Mode is not null && Mode.IsValid,
            DeltaKind.AddStateVariable => StateVariable is not null && StateVariable.IsValid,
            DeltaKind.AddTransition => Transition is not null && Transition.IsValid,
            DeltaKind.AddOptimizationRule => OptimizationRule is not null && OptimizationRule.IsValid,
            DeltaKind.AddBranchRule => BranchRule is not null && BranchRule.IsValid,
            DeltaKind.AddDiagnostic => Diagnostic is not null && Diagnostic.IsValid,
            DeltaKind.AddDialectMapping => DialectMapping is not null && DialectMapping.IsValid,
            DeltaKind.AddSubset => Subset is not null && Subset.Value.IsValid,
            DeltaKind.AddLoweringRule => LoweringRule is not null && LoweringRule.IsValid,
            _ => false,
        };

    public static DeltaItem AddInstruction(InstructionDefinition instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return new DeltaItem(DeltaKind.AddInstruction, instruction, null, null, null, null, null, null, null, null, null, null, null);
    }

    public static DeltaItem RemoveInstruction(InstructionReference target) =>
        new(DeltaKind.RemoveInstruction, null, target, null, null, null, null, null, null, null, null, null, null);

    public static DeltaItem OverrideInstruction(InstructionReference target, InstructionDefinition instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return new DeltaItem(DeltaKind.OverrideInstruction, instruction, target, null, null, null, null, null, null, null, null, null, null);
    }

    public static DeltaItem AddRegister(RegisterDefinition register)
    {
        ArgumentNullException.ThrowIfNull(register);
        return new DeltaItem(DeltaKind.AddRegister, null, null, register, null, null, null, null, null, null, null, null, null);
    }

    public static DeltaItem AddMode(AddressingModeDefinition mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return new DeltaItem(DeltaKind.AddMode, null, null, null, mode, null, null, null, null, null, null, null, null);
    }

    public static DeltaItem AddStateVariable(AssemblerStateVariable stateVariable)
    {
        ArgumentNullException.ThrowIfNull(stateVariable);
        return new DeltaItem(DeltaKind.AddStateVariable, null, null, null, null, stateVariable, null, null, null, null, null, null, null);
    }

    public static DeltaItem AddTransition(StateTransition transition)
    {
        ArgumentNullException.ThrowIfNull(transition);
        return new DeltaItem(DeltaKind.AddTransition, null, null, null, null, null, transition, null, null, null, null, null, null);
    }

    public static DeltaItem AddOptimizationRule(NotationOptimizationRule optimizationRule)
    {
        ArgumentNullException.ThrowIfNull(optimizationRule);
        return new DeltaItem(DeltaKind.AddOptimizationRule, null, null, null, null, null, null, optimizationRule, null, null, null, null, null);
    }

    public static DeltaItem AddBranchRule(BranchRangeRule branchRule)
    {
        ArgumentNullException.ThrowIfNull(branchRule);
        return new DeltaItem(DeltaKind.AddBranchRule, null, null, null, null, null, null, null, branchRule, null, null, null, null);
    }

    public static DeltaItem AddDiagnostic(CpuDiagnosticDefinition diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return new DeltaItem(DeltaKind.AddDiagnostic, null, null, null, null, null, null, null, null, diagnostic, null, null, null);
    }

    public static DeltaItem AddDialectMapping(DialectMapping dialectMapping)
    {
        ArgumentNullException.ThrowIfNull(dialectMapping);
        return new DeltaItem(DeltaKind.AddDialectMapping, null, null, null, null, null, null, null, null, null, dialectMapping, null, null);
    }

    public static DeltaItem AddSubset(CpuSubsetId subset) =>
        new(DeltaKind.AddSubset, null, null, null, null, null, null, null, null, null, null, subset, null);

    public static DeltaItem AddLoweringRule(ConditionLoweringRule loweringRule)
    {
        ArgumentNullException.ThrowIfNull(loweringRule);
        return new DeltaItem(DeltaKind.AddLoweringRule, null, null, null, null, null, null, null, null, null, null, null, loweringRule);
    }

    public bool Equals(DeltaItem? other)
    {
        if (other is null || Kind != other.Kind)
        {
            return false;
        }

        return NullableEquals(Instruction, other.Instruction)
            && Nullable.Equals(Target, other.Target)
            && NullableEquals(Register, other.Register)
            && NullableEquals(Mode, other.Mode)
            && NullableEquals(StateVariable, other.StateVariable)
            && NullableEquals(Transition, other.Transition)
            && NullableEquals(OptimizationRule, other.OptimizationRule)
            && NullableEquals(BranchRule, other.BranchRule)
            && NullableEquals(Diagnostic, other.Diagnostic)
            && NullableEquals(DialectMapping, other.DialectMapping)
            && Nullable.Equals(Subset, other.Subset)
            && NullableEquals(LoweringRule, other.LoweringRule);
    }

    public override bool Equals(object? obj) => obj is DeltaItem other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        hash.Add(Instruction);
        hash.Add(Target);
        hash.Add(Register);
        hash.Add(Mode);
        hash.Add(StateVariable);
        hash.Add(Transition);
        hash.Add(OptimizationRule);
        hash.Add(BranchRule);
        hash.Add(Diagnostic);
        hash.Add(DialectMapping);
        hash.Add(Subset);
        hash.Add(LoweringRule);
        return hash.ToHashCode();
    }

    public static bool operator ==(DeltaItem? left, DeltaItem? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(DeltaItem? left, DeltaItem? right) => !(left == right);

    private static bool NullableEquals<T>(T? left, T? right)
        where T : class, IEquatable<T> =>
        left is null ? right is null : left.Equals(right);
}
