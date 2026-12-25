using System.Runtime.CompilerServices;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>Keeps numbers of the settings inside their limits.</summary>
internal static class SettingRange
{
  public static int Check(int value, int minimum, int maximum, [CallerMemberName] string name = "")
  {
    ArgumentOutOfRangeException.ThrowIfLessThan(value, minimum, name);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(value, maximum, name);

    return value;
  }
}
