using System.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

public sealed class Lab12Wiring : ILab12Wiring
{
    public IReadOnlyList<Type> KindTypes => new Lab04Wiring().KindTypes;

    public IItem CreateOfKind(int kindIndex, int itemNumber) =>
        new Lab04Wiring().CreateOfKind(kindIndex, itemNumber);

    public Type LabelAttribute => typeof(ShowAttribute);

    public IReadOnlyList<DetailRow> Describe(object item) =>
        ObjectDescriber.Describe(item);

    public Type CheckAttribute => typeof(CheckAttribute);

    public IReadOnlyList<CheckResult> Run(Type fixture, Type marker) =>
        CheckRunner.Run(fixture, marker);

    public IReadOnlyList<CheckResult> RunAll(Assembly assembly, Type marker) =>
        CheckRunner.RunAll(assembly, marker);
}