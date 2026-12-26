using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.App.Tests.Tray;

/// <summary>Makes states with the standard layouts and some others.</summary>
internal static class States
{
  private static readonly LayoutSettings Working = CreateSettings();

  /// <summary>Creates a state in which the hook works.</summary>
  /// <param name="active">The handle of the layout of the active window, or null if it is not known yet.</param>
  /// <param name="obstacles">What the engine reports.</param>
  /// <param name="isHookInstalled">Whether the program gets the keys.</param>
  /// <param name="language">The language of the texts. The one of Windows would depend on the computer.</param>
  public static ProgramState Create(
    int? active,
    AutoCorrectionObstacles obstacles = AutoCorrectionObstacles.None,
    bool isHookInstalled = true,
    InterfaceLanguage language = InterfaceLanguage.English)
  {
    var system = FakeLayoutSystem.With(
      FakeLayoutSystem.English,
      FakeLayoutSystem.Russian,
      FakeLayoutSystem.German,
      FakeLayoutSystem.Dvorak,
      FakeLayoutSystem.UsForRussian);
    var layouts = new LayoutReader(Working, new FakeTime(), system).Current;
    return new(
      AppSettings.Default with { InterfaceLanguage = language },
      layouts,
      active is { } handle ? layouts.Installed.Single(layout => layout.Handle == handle) : null,
      obstacles,
      isHookInstalled);
  }

  private static LayoutSettings CreateSettings()
  {
    Assert.True(LayoutId.TryCreate("00000419", out var russian));
    Assert.True(LayoutId.TryCreate("00000409", out var english));
    Assert.True(LayoutSettings.TryCreate(russian, english, out var settings));
    return settings;
  }
}
