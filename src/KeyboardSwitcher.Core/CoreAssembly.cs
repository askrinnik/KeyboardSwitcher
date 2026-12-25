using System.Reflection;

namespace KeyboardSwitcher.Core;

/// <summary>Gives other projects a stable reference to this assembly.</summary>
public static class CoreAssembly
{
    /// <summary>The assembly that holds the platform-independent logic.</summary>
    public static Assembly Instance => typeof(CoreAssembly).Assembly;
}
