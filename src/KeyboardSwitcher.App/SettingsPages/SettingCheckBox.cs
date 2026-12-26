using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// A setting that is on or off, with a line that explains it. The content is the name, for the eyes and for a screen
/// reader. The look is in <c>SettingsStyles.xaml</c>.
/// </summary>
internal sealed class SettingCheckBox : CheckBox
{
  public static readonly DependencyProperty HintProperty = DependencyProperty.Register(
    nameof(Hint),
    typeof(string),
    typeof(SettingCheckBox),
    new("", (box, e) => AutomationProperties.SetHelpText(box, (string)e.NewValue)));

  public SettingCheckBox()
  {
    // WPF does not look for the style of a base class.
    SetResourceReference(StyleProperty, typeof(CheckBox));
    SetResourceReference(ContentTemplateProperty, "SettingWithHint");
  }

  public string Hint
  {
    get => (string)GetValue(HintProperty);
    set => SetValue(HintProperty, value);
  }
}
