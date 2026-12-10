using System.Reflection;

namespace Zebda.Application;

/// <summary>Anchor for assembly scanning (handlers, validators).</summary>
public static class AssemblyReference
{
    public static Assembly Assembly { get; } = typeof(AssemblyReference).Assembly;
}
