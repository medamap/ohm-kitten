using System.Reflection;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>Guards the design v1.0 §4.1 nature of the interpreter contracts: synchronous, IO-free signatures.</summary>
public sealed class ContractPurityTests
{
    [Theory]
    [InlineData(typeof(IPackStatementParser))]
    [InlineData(typeof(IPackEncoder))]
    [InlineData(typeof(IPackConditionLowering))]
    [InlineData(typeof(IEncoderPlugin))]
    [InlineData(typeof(ICaseAssembler))]
    [InlineData(typeof(ICpuPackLoader))]
    [InlineData(typeof(IPackVerifier))]
    public void ContractsArePublicInterfaces(Type contract)
    {
        Assert.True(contract.IsInterface);
        Assert.True(contract.IsPublic);
    }

    [Theory]
    [InlineData(typeof(IPackStatementParser))]
    [InlineData(typeof(IPackEncoder))]
    [InlineData(typeof(IPackConditionLowering))]
    [InlineData(typeof(IEncoderPlugin))]
    [InlineData(typeof(ICaseAssembler))]
    [InlineData(typeof(ICpuPackLoader))]
    [InlineData(typeof(IPackVerifier))]
    public void ContractsAreSynchronous(Type contract)
    {
        foreach (var method in contract.GetMethods())
        {
            Assert.False(
                typeof(Task).IsAssignableFrom(method.ReturnType),
                string.Concat(contract.Name, ".", method.Name, " must be synchronous."));
            foreach (var parameter in method.GetParameters())
            {
                Assert.False(
                    typeof(Task).IsAssignableFrom(parameter.ParameterType),
                    string.Concat(contract.Name, ".", method.Name, " must take no Task."));
            }
        }
    }

    [Theory]
    [InlineData(typeof(IPackStatementParser))]
    [InlineData(typeof(IPackEncoder))]
    [InlineData(typeof(IPackConditionLowering))]
    [InlineData(typeof(IEncoderPlugin))]
    [InlineData(typeof(ICaseAssembler))]
    [InlineData(typeof(ICpuPackLoader))]
    [InlineData(typeof(IPackVerifier))]
    public void ContractsCarryNoIoTypes(Type contract)
    {
        foreach (var method in contract.GetMethods())
        {
            Assert.False(IsIoType(method.ReturnType), ContractMessage(contract, method, method.ReturnType));
            foreach (var parameter in method.GetParameters())
            {
                Assert.False(IsIoType(parameter.ParameterType), ContractMessage(contract, method, parameter.ParameterType));
            }

            foreach (var property in contract.GetProperties())
            {
                Assert.False(IsIoType(property.PropertyType), string.Concat(contract.Name, " carries no IO."));
            }
        }
    }

    private static bool IsIoType(Type type) =>
        type == typeof(System.IO.Stream)
        || type == typeof(System.IO.TextReader)
        || type == typeof(System.IO.TextWriter);

    private static string ContractMessage(Type contract, MethodInfo method, Type type) =>
        string.Concat(contract.Name, ".", method.Name, " carries IO type ", type.Name, ".");
}
