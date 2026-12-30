using System.Windows;
using System.Windows.Controls;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// The layout of a section with a list and the settings of its selected row. The last two children are the list and the
/// details, each child before them takes the whole width.
/// </summary>
/// <remarks>
/// <code>
/// enough width:                     narrow window or large texts:
/// +---------------------------+     +-----------------+
/// | above                     |     | above           |
/// +-----------+---------------+     | list            |
/// | list      | details       |     | details         |
/// +-----------+---------------+     +-----------------+
/// </code>
/// Side by side, both columns end at the bottom of the window and scroll on their own. One below the other, the details
/// have their whole height and the page scrolls. The styles LimitedList and Details adapt the content of the columns.
/// </remarks>
internal sealed class ListWithDetails : Panel
{
  /// <summary>
  /// Below it a column is too narrow for its texts. The width is the one before larger texts are applied, so they lead to
  /// the narrow layout too.
  /// </summary>
  internal const double SmallestSideBySide = 560;

  /// <summary>
  /// In a wider window the space stays at both sides. Both columns are then one and a half times as wide as in the limit of
  /// the other sections, and their lines are still easy to read. It is the width before larger texts are applied.
  /// </summary>
  public const double LargestWidth = 1080;

  /// <summary>In a lower window the page scrolls. Otherwise the list would show hardly more than one row.</summary>
  internal const double SmallestColumn = 300;

  /// <summary>The place for the scroll bar of the details, which is not inside of a frame.</summary>
  internal const double ScrollBarRoom = 12;

  /// <summary>Keeps the details away from their scroll bar.</summary>
  public static readonly Thickness DetailsMargin = new(0, 0, ScrollBarRoom, 0);

  private const double Gap = 8;
  private const double ListShare = 0.4;

  /// <summary>The height that the window has for a section. The page gives it, because its own content has no limit.</summary>
  public static readonly DependencyProperty RoomProperty = DependencyProperty.RegisterAttached(
    "Room",
    typeof(double),
    typeof(ListWithDetails),
    new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.Inherits, OnRoomChanged));

  private static readonly DependencyPropertyKey IsSideBySideKey = DependencyProperty.RegisterAttachedReadOnly(
    "IsSideBySide",
    typeof(bool),
    typeof(ListWithDetails),
    new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

  /// <summary>Whether the columns are next to each other. The styles of the content read it.</summary>
  public static readonly DependencyProperty IsSideBySideProperty = IsSideBySideKey.DependencyProperty;

  private double _columnHeight;

  public static double GetRoom(DependencyObject element) => (double)element.GetValue(RoomProperty);

  public static void SetRoom(DependencyObject element, double value) => element.SetValue(RoomProperty, value);

  public static bool GetIsSideBySide(DependencyObject element) => (bool)element.GetValue(IsSideBySideProperty);

  private UIElement List => InternalChildren[^2];

  internal UIElement Details => InternalChildren[^1];

  private IEnumerable<UIElement> Above => InternalChildren.Cast<UIElement>().SkipLast(2);

  protected override Size MeasureOverride(Size availableSize)
  {
    var width = availableSize.Width;
    var isSideBySide = width >= SmallestSideBySide;
    SetValue(IsSideBySideKey, isSideBySide);
    if (!isSideBySide)
    {
      double height = 0;
      foreach (UIElement child in InternalChildren)
      {
        child.Measure(new(width, double.PositiveInfinity));
        height += child.DesiredSize.Height;
      }

      return new(width, height);
    }

    double above = 0;
    foreach (var child in Above)
    {
      child.Measure(new(width - ScrollBarRoom, double.PositiveInfinity));
      above += child.DesiredSize.Height;
    }

    // Rounded down, because the page would get a scroll bar for a part of a pixel.
    _columnHeight = Math.Max(SmallestColumn, Math.Floor(GetRoom(this) - above));
    var listWidth = GetListWidth(width);
    List.Measure(new(listWidth, _columnHeight));
    Details.Measure(new(width - listWidth - Gap, _columnHeight - Gap));
    return new(width, above + _columnHeight);
  }

  protected override Size ArrangeOverride(Size finalSize)
  {
    var width = finalSize.Width;
    var isSideBySide = GetIsSideBySide(this);
    double top = 0;
    foreach (var child in isSideBySide ? Above : InternalChildren.Cast<UIElement>())
    {
      child.Arrange(new(0, top, isSideBySide ? width - ScrollBarRoom : width, child.DesiredSize.Height));
      top += child.DesiredSize.Height;
    }

    if (isSideBySide)
    {
      var listWidth = GetListWidth(width);
      List.Arrange(new(0, top, listWidth, _columnHeight));

      // The list is a group, whose margin at the bottom is this gap. The details end at the same line.
      Details.Arrange(new(listWidth + Gap, top, width - listWidth - Gap, _columnHeight - Gap));
    }

    return finalSize;
  }

  private static double GetListWidth(double width) => Math.Floor((width - Gap - ScrollBarRoom) * ListShare);

  private static void OnRoomChanged(DependencyObject element, DependencyPropertyChangedEventArgs e) =>
    (element as ListWithDetails)?.InvalidateMeasure();
}
