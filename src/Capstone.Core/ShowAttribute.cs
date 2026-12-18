namespace Capstone.Core;

[AttributeUsage(AttributeTargets.Property)]
public sealed class ShowAttribute(string label) : Attribute
{
    public string Label { get; } = label;
    public int Order { get; init; }
}