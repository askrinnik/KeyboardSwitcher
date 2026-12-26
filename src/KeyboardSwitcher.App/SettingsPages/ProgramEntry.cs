using CommunityToolkit.Mvvm.ComponentModel;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// A row in the list of the programs. It stays the same object as long as the program is in the list, so the row keeps
/// the selection and the focus when its values change.
/// </summary>
internal sealed class ProgramEntry(ApplicationProfile profile, InterfaceTexts texts) : ObservableObject
{
  private readonly ApplicationProfile? _builtIn = BuiltInProfiles.Find(profile.Process);
  private InterfaceTexts _texts = texts;

  public ProcessName Process => Profile.Process;

  public ApplicationBehavior Behavior => Profile.Behavior;

  public bool IsBuiltIn => _builtIn is not null;

  /// <summary>Whether it is a built-in program with other values than the built-in ones.</summary>
  public bool IsChanged => IsBuiltIn && _builtIn != Profile;

  public string Title => ProgramTitles.Combine(ProgramTitles.Find(Process.Value, _texts), Process.Value);

  /// <summary>Where the row comes from and its values.</summary>
  public string Summary
  {
    get
    {
      var origin = !IsBuiltIn ? _texts.ProgramsOwn
        : IsChanged ? _texts.ProgramsBuiltInChanged
        : _texts.ProgramsBuiltIn;
      var text = $"{origin} · {Describe(Behavior.Mode, _texts)} · {Describe(Behavior.TextInput, _texts)} · "
        + DescribeDelay(Behavior.TextDelayMilliseconds, _texts);

      // The usual method would only make each row longer.
      return Behavior.LayoutSwitch == LayoutSwitchMethod.Request ? text : $"{text} · {Describe(Behavior.LayoutSwitch, _texts)}";
    }
  }

  private ApplicationProfile Profile { get; set; } = profile;

  /// <summary>Shows other values or another language.</summary>
  public void Show(ApplicationProfile profile, InterfaceTexts texts)
  {
    if (Profile != profile || !ReferenceEquals(_texts, texts))
    {
      Profile = profile;
      _texts = texts;
      OnPropertyChanged("");
    }
  }

  /// <summary>A screen reader uses it as the name of the row.</summary>
  public override string ToString() => $"{Title}, {Summary}";

  internal static string Describe(ApplicationMode mode, InterfaceTexts texts) => mode switch
  {
    ApplicationMode.Careful => texts.ProgramsCareful,
    ApplicationMode.ManualOnly => texts.ProgramsManualOnly,
    ApplicationMode.Off => texts.ProgramsOff,
    _ => texts.ProgramsNormal,
  };

  internal static string Describe(TextInputMethod method, InterfaceTexts texts) =>
    method == TextInputMethod.KeyCodes ? texts.ProgramsKeyCodes : texts.ProgramsUnicode;

  internal static string Describe(LayoutSwitchMethod method, InterfaceTexts texts) =>
    method == LayoutSwitchMethod.Shortcut ? texts.ProgramsShortcut : texts.ProgramsRequest;

  internal static string DescribeDelay(int milliseconds, InterfaceTexts texts) =>
    milliseconds == 0 ? texts.ProgramsNoDelay : texts.ProgramsDelayTime(milliseconds);
}
