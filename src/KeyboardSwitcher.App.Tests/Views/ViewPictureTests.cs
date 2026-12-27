using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Xunit.Sdk;

namespace KeyboardSwitcher.App.Tests.Views;

/// <summary>A check that finds nothing would hide the errors of all views.</summary>
public sealed class ViewPictureTests
{
  [Theory]
  [InlineData(400, 100, TextWrapping.NoWrap, false)]
  [InlineData(60, 100, TextWrapping.NoWrap, true)]
  [InlineData(60, 100, TextWrapping.Wrap, false)]
  [InlineData(60, 20, TextWrapping.Wrap, true)]
  [Trait("Requirement", "FR-82")]
  public void AssertNoCutTexts_Place_FindsACutText(double width, double height, TextWrapping wrapping, bool isCut) =>
    InterfaceThread.Run(() =>
    {
      var view = new Border { Child = new TextBlock { Text = "Several words in a line", TextWrapping = wrapping } };
      ViewPicture.Arrange(view, "Light", new(width, height));
      var picture = ViewPicture.Draw(view, 1);

      if (isCut)
      {
        Assert.Throws<EmptyException>(picture.AssertNoCutTexts);
      }
      else
      {
        picture.AssertNoCutTexts();
      }
    });

  /// <summary>Otherwise a test for closed windows would fail if its window is the first one with this theme.</summary>
  [Theory]
  [InlineData("Light")]
  [InlineData("Dark")]
  [InlineData("HC")]
  public void LoadTheme_FirstView_LeavesTheMemory(string theme) => InterfaceThread.Run(() =>
  {
    var (view, owner) = ShowAndForget(theme);

    ProcessMemory.Collect();

    Assert.False(view.IsAlive);
    GC.KeepAlive(owner);
  });

  // Not inlined, so that no variable of it keeps the view.
  [MethodImpl(MethodImplOptions.NoInlining)]
  private static (WeakReference View, FrameworkElement Owner) ShowAndForget(string theme)
  {
    var view = new Border { Child = new CheckBox { Content = "Text", IsChecked = true } };
    var owner = ViewPicture.LoadTheme(theme);

    // It can happen at any time, and it must not change which element is the first one of the theme.
    ProcessMemory.Collect();
    view.Resources.MergedDictionaries.Add(owner.Resources);
    view.Measure(new(100, 100));
    view.Arrange(new(0, 0, 100, 100));
    ViewPicture.Update(view);
    return (new(view), owner);
  }
}
