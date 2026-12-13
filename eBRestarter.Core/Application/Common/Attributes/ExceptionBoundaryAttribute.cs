using System;

namespace eBRestarter.Application.Common.Attributes;

[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method |
    AttributeTargets.Constructor | AttributeTargets.Property,
    AllowMultiple = false,
    Inherited = false)]
public sealed class ExceptionBoundaryAttribute : Attribute
{
    public ExceptionBoundaryAttribute(ExceptionBoundaryKind kind)
    {
        Kind = kind;
    }

    public ExceptionBoundaryKind Kind { get; }

    public string? Justification { get; init; }
}
