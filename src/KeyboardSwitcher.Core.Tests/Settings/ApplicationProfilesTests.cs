using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Tests.Settings;

public class ApplicationProfilesTests
{
  private static readonly ApplicationBehavior ManualOnly = new() { Mode = ApplicationMode.ManualOnly };

  [Theory]
  [InlineData("devenv")]
  [InlineData("Code")]
  [InlineData("rider64.exe")]
  [Trait("Requirement", "FR-41")]
  public void GetBehavior_KnownIde_IsCareful(string process)
  {
    var behavior = ApplicationProfiles.Default.GetBehavior(process);

    Assert.Equal(ApplicationMode.Careful, behavior.Mode);
    Assert.False(behavior.IsTerminal);
    Assert.True(behavior.IsSelectionHotkeyOn);
  }

  /// <summary>Visual Studio hangs after the request. Everywhere else the request is faster.</summary>
  [Fact]
  [Trait("Requirement", "FR-41")]
  [Trait("Requirement", "FR-43")]
  public void LayoutSwitch_BuiltInProfiles_IsTheShortcutOnlyInVisualStudio() => Assert.Equal(
    ["devenv"],
    BuiltInProfiles.All
      .Where(profile => profile.Behavior.LayoutSwitch == LayoutSwitchMethod.Shortcut)
      .Select(profile => profile.Process.Value));

  [Theory]
  [InlineData("WindowsTerminal")]
  [InlineData("CONHOST.EXE")]
  [InlineData("mintty")]
  [Trait("Requirement", "FR-15")]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-41")]
  public void GetBehavior_KnownTerminal_IsCarefulAndKeepsTheSelectionHotkey(string process)
  {
    var behavior = ApplicationProfiles.Default.GetBehavior(process);

    Assert.Equal(ApplicationMode.Careful, behavior.Mode);
    Assert.True(behavior.IsTerminal);
    Assert.False(behavior.IsSelectionHotkeyOn);
  }

  [Theory]
  [InlineData("notepad")]
  [InlineData("")]
  [InlineData(null)]
  [Trait("Requirement", "FR-41")]
  public void GetBehavior_NoProfile_IsNormal(string? process)
  {
    var behavior = ApplicationProfiles.Default.GetBehavior(process);

    Assert.Equal(ApplicationMode.Normal, behavior.Mode);
    Assert.True(behavior.IsSelectionHotkeyOn);
    Assert.Equal(TextInputMethod.Unicode, behavior.TextInput);
    Assert.Equal(0, behavior.TextDelayMilliseconds);
    Assert.Equal(LayoutSwitchMethod.Request, behavior.LayoutSwitch);
  }

  [Fact]
  [Trait("Requirement", "FR-40")]
  public void With_ChangedBuiltInProfile_ReplacesItAndIsStored()
  {
    var profiles = ApplicationProfiles.Default.With(new ApplicationProfile(CreateName("DEVENV"), ManualOnly));

    Assert.Equal(ManualOnly, profiles.GetBehavior("devenv"));
    Assert.Single(profiles.Changed);
    Assert.Equal(BuiltInProfiles.All.Length, profiles.All.Length);
    Assert.Equal(ApplicationMode.Careful, ApplicationProfiles.Default.GetBehavior("devenv").Mode);
  }

  [Fact]
  [Trait("Requirement", "FR-41")]
  public void With_SameAsTheBuiltInProfile_IsNotAChange()
  {
    var builtIn = BuiltInProfiles.All[0];
    var profiles = ApplicationProfiles.Default.With(builtIn with { Behavior = ManualOnly }).With(builtIn);

    Assert.Empty(profiles.Changed);
    Assert.Equal(builtIn.Behavior, profiles.GetBehavior(builtIn.Process.Value));
  }

  [Fact]
  [Trait("Requirement", "FR-41")]
  public void Without_BuiltInProfile_StaysRemovedUntilItIsAddedAgain()
  {
    var name = CreateName("devenv");
    var removed = ApplicationProfiles.Default.Without(name);
    var added = removed.With(new ApplicationProfile(name, ManualOnly));

    Assert.Equal(ApplicationBehavior.Standard, removed.GetBehavior("devenv"));
    Assert.Equal([name], removed.Removed);
    Assert.DoesNotContain(removed.All, profile => profile.Process.Equals(name));
    Assert.Equal(ManualOnly, added.GetBehavior("devenv"));
    Assert.Empty(added.Removed);
  }

  [Fact]
  [Trait("Requirement", "FR-40")]
  public void Without_ProfileOfTheUser_LeavesNoTrace()
  {
    var name = CreateName("notepad");
    var profiles = ApplicationProfiles.Default.With(new ApplicationProfile(name, ManualOnly)).Without(name);

    Assert.Empty(profiles.Changed);
    Assert.Empty(profiles.Removed);
  }

  [Theory]
  [InlineData("notepad", "notepad")]
  [InlineData(" Notepad.EXE ", "Notepad")]
  [InlineData("Code - Insiders", "Code - Insiders")]
  [InlineData("Блокнот.exe", "Блокнот")]
  [Trait("Requirement", "FR-42")]
  public void TryCreate_ProcessName_DropsTheExtension(string text, string expected) =>
    Assert.Equal(expected, CreateName(text).Value);

  [Theory]
  [InlineData(null)]
  [InlineData(" ")]
  [InlineData(".exe")]
  [InlineData(@"C:\Tools\app.exe")]
  [InlineData("tools/app")]
  [InlineData("a*")]
  [InlineData("a\0b")]
  [Trait("Requirement", "FR-42")]
  public void TryCreate_NotAProcessName_IsRefused(string? text) => Assert.False(ProcessName.TryCreate(text, out _));

  [Theory]
  [InlineData("notepad", "notepad")]
  [InlineData(@" C:\Tools\My app.EXE ", "My app")]
  [InlineData(@"""C:\Tools\app.exe""", "app")]
  [InlineData(@"""C:\Tools\app.exe"" --new ""C:\file""", "app")]
  [InlineData("C:/Tools/app.v2.exe", "app.v2")]
  [InlineData(@"\\server\share\app.exe", "app")]
  [Trait("Requirement", "FR-42")]
  public void TryCreateFromInput_NameOrPath_KeepsOnlyTheName(string text, string expected)
  {
    Assert.True(ProcessName.TryCreateFromInput(text, out var name));
    Assert.Equal(expected, name.Value);
  }

  [Theory]
  [InlineData(null)]
  [InlineData(" ")]
  [InlineData("\"")]
  [InlineData("\"\"")]
  [InlineData(@"C:\Tools\")]
  [InlineData("C:")]
  [InlineData("a|b")]
  [Trait("Requirement", "FR-42")]
  public void TryCreateFromInput_NoName_IsRefused(string? text) =>
    Assert.False(ProcessName.TryCreateFromInput(text, out _));

  [Theory]
  [InlineData(255, true)]
  [InlineData(256, false)]
  [Trait("Requirement", "FR-42")]
  public void TryCreateFromInput_Length_IsTheOneOfAFileName(int length, bool isName) =>
    Assert.Equal(isName, ProcessName.TryCreateFromInput(new('a', length), out _));

  [Fact]
  [Trait("Requirement", "FR-41")]
  public void Find_Process_IsItsBuiltInProfileOrNothing()
  {
    Assert.Equal("devenv", BuiltInProfiles.Find(CreateName("DEVENV"))?.Process.Value);
    Assert.Null(BuiltInProfiles.Find(CreateName("notepad")));
  }

  [Theory]
  [InlineData(-1)]
  [InlineData(ApplicationBehavior.MaxTextDelayMilliseconds + 1)]
  [Trait("Requirement", "FR-43")]
  public void TextDelay_OutsideTheLimits_IsRefused(int delay) =>
    Assert.Throws<ArgumentOutOfRangeException>(() => new ApplicationBehavior { TextDelayMilliseconds = delay });

  private static ProcessName CreateName(string text)
  {
    Assert.True(ProcessName.TryCreate(text, out var name));
    return name;
  }
}
