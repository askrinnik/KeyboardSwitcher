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
}
