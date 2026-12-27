using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>Finds and checks the parts that the sections with a list and its details have in common.</summary>
internal static class SettingsParts
{
  public static ScrollViewer FindPage(DependencyObject view) => FindScrollViewer(view, "PageScroll");

  public static ScrollViewer FindDetails(DependencyObject view) => FindScrollViewer(view, "DetailsScroll");

  public static GroupBox[] FindGroups(DependencyObject view) => [.. ViewPicture.FindVisible<GroupBox>(view)];

  /// <summary>Returns the place of an element in one of its parents.</summary>
  public static Rect GetPlace(FrameworkElement element, Visual parent) =>
    element.TransformToAncestor(parent).TransformBounds(new(element.RenderSize));

  public static string GetName(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element).GetName();

  /// <summary>Returns the names in the order in which a screen reader finds them.</summary>
  public static IEnumerable<string> ReadNames(AutomationPeer peer) =>
    (peer.GetChildren() ?? []).SelectMany(ReadNames).Prepend(peer.GetName());

  /// <summary>Turns the wheel down by one step. Windows sends both events, first the one with the preview.</summary>
  public static void TurnWheel(UIElement element)
  {
    foreach (var step in new[] { UIElement.PreviewMouseWheelEvent, UIElement.MouseWheelEvent })
    {
      var turn = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = step };
      element.RaiseEvent(turn);
      if (turn.Handled)
      {
        return;
      }
    }
  }

  /// <summary>
  /// Checks that the key Tab goes through the controls in their order. WPF does not move the keyboard without a window, so
  /// this checks what the key follows: nothing around the controls changes the order.
  /// </summary>
  public static void AssertTabFollowsTheOrder(IEnumerable<Control> controls) => Assert.All(controls, control =>
  {
    // In a list the rows get the keyboard, and the key leaves the list after one of them.
    Assert.True(control is { IsEnabled: true, Focusable: true } && control.IsTabStop == control is not ListBox);
    Assert.True(control is not ListBox || KeyboardNavigation.GetTabNavigation(control) == KeyboardNavigationMode.Once);
    for (DependencyObject? part = control; part is not null; part = VisualTreeHelper.GetParent(part))
    {
      Assert.Equal(int.MaxValue, KeyboardNavigation.GetTabIndex(part));
      Assert.True(part == control || KeyboardNavigation.GetTabNavigation(part) == KeyboardNavigationMode.Continue);
    }
  });

  /// <summary>Checks all texts whose names begin with a word. The parameters of a text get a letter.</summary>
  public static void AssertNoPlaces(string beginOfTheName, InterfaceLanguage language, string places)
  {
    var texts = InterfaceTexts.For(language);
    string[] all =
    [
      .. typeof(InterfaceTexts).GetProperties()
        .Where(property => property.PropertyType == typeof(string) && IsWanted(property))
        .Select(property => (string)property.GetValue(texts)!),
      .. typeof(InterfaceTexts).GetMethods()
        .Where(method => !method.IsSpecialName && method.ReturnType == typeof(string) && IsWanted(method))
        .Select(method => (string)method.Invoke(
          texts, [.. method.GetParameters().Select(parameter => parameter.ParameterType == typeof(int) ? (object)1 : "a")])!),
    ];

    Assert.True(all.Length > 20);
    Assert.All(all, text => Assert.DoesNotMatch($@"(?i)\b({places})\b", text));

    bool IsWanted(MemberInfo member) => member.Name.StartsWith(beginOfTheName, StringComparison.Ordinal);
  }

  private static ScrollViewer FindScrollViewer(DependencyObject view, string name) =>
    ViewPicture.FindVisible<ScrollViewer>(view).Single(viewer => viewer.Name == name);
}
