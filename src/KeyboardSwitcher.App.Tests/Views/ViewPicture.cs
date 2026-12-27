using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KeyboardSwitcher.Windows.Tests;

namespace KeyboardSwitcher.App.Tests.Views;

/// <summary>
/// A view that is drawn into a picture and never shown, with a theme and a scaling that the computer does not have. Only on
/// <see cref="InterfaceThread"/>.
/// </summary>
internal sealed class ViewPicture
{
  private const int BytesPerPixel = 4;

  // All views are on one thread, so they can share a loaded theme.
  private static readonly Dictionary<string, FrameworkElement> Themes = [];

  private readonly FrameworkElement _view;
  private readonly RenderTargetBitmap _picture;

  private ViewPicture(FrameworkElement view, RenderTargetBitmap picture)
  {
    _view = view;
    _picture = picture;
  }

  /// <summary>Gives a view one theme and its size.</summary>
  /// <param name="view">A new view.</param>
  /// <param name="theme">Light, Dark or HC, which is the high contrast.</param>
  /// <param name="size">The size in units of 1/96 inch, or null for the size that the view wants.</param>
  /// <param name="scale">
  /// The scaling of the monitor, 1 at 100%. WPF rounds the texts and the borders to whole pixels, so it changes their size.
  /// </param>
  public static void Arrange(FrameworkElement view, string theme, Size? size = null, double scale = 1)
  {
    VisualTreeHelper.SetRootDpi(view, new(scale, scale));
    if (!Themes.TryGetValue(theme, out var owner))
    {
      owner = LoadTheme(theme);
      Themes.Add(theme, owner);
    }

    view.Resources.MergedDictionaries.Add(owner.Resources);
    view.Measure(size ?? new(1000, 1000));
    view.Arrange(new(size ?? view.DesiredSize));
    Update(view);
  }

  /// <summary>Loads a theme that any number of views can share.</summary>
  /// <returns>
  /// An empty element with the theme as its resources. Keep it as long as the theme: some colours of the theme refer to
  /// other ones, and such a reference keeps the first element that uses the theme, together with its window. The theme
  /// itself does not keep this element. After a garbage collection the next view would take its place.
  /// </returns>
  internal static FrameworkElement LoadTheme(string theme) => new()
  {
    Resources = new()
    {
      Source = new($"pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.{theme}.xaml"),
    },
  };

  /// <summary>
  /// Gives the content of a window its size. The window itself is collapsed until it appears, and WPF does not arrange it.
  /// </summary>
  public static void ArrangeHidden(Window window, Size size)
  {
    window.ApplyTemplate();
    var content = (UIElement)VisualTreeHelper.GetChild(window, 0);
    content.Measure(size);
    content.Arrange(new(size));
    Update(window);
  }

  /// <summary>Lets the bindings and the layout finish.</summary>
  public static void Update(FrameworkElement view)
  {
    Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    view.UpdateLayout();
  }

  /// <summary>Runs the message loop until a task ends. Its rest can need this thread.</summary>
  public static void WaitFor(Task task)
  {
    var frame = new DispatcherFrame();
    task.WaitAsync(Guard.Time).ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
    Dispatcher.PushFrame(frame);
    task.GetAwaiter().GetResult();
  }

  /// <summary>Draws a view after <see cref="Arrange"/>.</summary>
  /// <param name="view">The view.</param>
  /// <param name="scale">1 at 100%, 2 at 200%.</param>
  public static ViewPicture Draw(FrameworkElement view, double scale)
  {
    var picture = new RenderTargetBitmap(
      (int)Math.Ceiling(view.ActualWidth * scale),
      (int)Math.Ceiling(view.ActualHeight * scale),
      96 * scale,
      96 * scale,
      PixelFormats.Pbgra32);
    picture.Render(view);
    return new(view, picture);
  }

  /// <summary>Checks the background, and that a colour of the picture is readable on it.</summary>
  public void AssertColors(bool isLight)
  {
    var pixels = new uint[_picture.PixelWidth * _picture.PixelHeight];
    _picture.CopyPixels(pixels, _picture.PixelWidth * BytesPerPixel, 0);

    // Not the transparent corners. The rounding of WPF can make a text in front of a colour 254.
    var colors = pixels.CountBy(pixel => pixel)
      .Where(pixel => pixel.Key >> 24 >= 254)
      .GroupBy(pixel => Color.FromRgb((byte)(pixel.Key >> 16), (byte)(pixel.Key >> 8), (byte)pixel.Key), pixel => pixel.Value)
      .ToDictionary(color => color.Key, color => color.Sum());

    // The background has most of the pixels.
    var background = colors.MaxBy(color => color.Value).Key;
    Assert.Equal(isLight, GetLight(background) > 0.5);

    // 4.5 is the limit of WCAG 2 for text.
    Assert.InRange(colors.Keys.Max(color => GetContrast(color, background)), 4.5, 21);
  }

  /// <summary>
  /// Returns how much a frame differs from what is around it, at the left side of an element in the middle of its height.
  /// </summary>
  public double GetFrameContrast(FrameworkElement element)
  {
    const int Reach = 3;
    var scale = _picture.DpiX / 96;
    var place = element.TransformToAncestor(_view).Transform(new(0, element.ActualHeight / 2));
    var pixels = new uint[2 * Reach];
    _picture.CopyPixels(
      new Int32Rect((int)(place.X * scale) - Reach, (int)(place.Y * scale), pixels.Length, 1),
      pixels,
      pixels.Length * BytesPerPixel,
      0);
    var colors = Array.ConvertAll(pixels, pixel => Color.FromRgb((byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel));

    // The frame has to differ from both sides.
    return colors.Max(color => Math.Min(GetContrast(color, colors[0]), GetContrast(color, colors[^1])));
  }

  /// <summary>
  /// Checks that each text has the place that it needs, and that nothing around it cuts it. What is below the visible part
  /// of a scrollable area is not cut.
  /// </summary>
  public void AssertNoCutTexts()
  {
    var texts = FindVisible<TextBlock>(_view).Where(text => !string.IsNullOrEmpty(text.Text)).ToArray();
    Assert.NotEmpty(texts);
    Assert.Empty(texts.Where(IsCut).Select(text => text.Text));
  }

  /// <summary>Returns the elements of a type that are not hidden or collapsed.</summary>
  public static IEnumerable<T> FindVisible<T>(DependencyObject parent)
    where T : UIElement
  {
    for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
    {
      var child = VisualTreeHelper.GetChild(parent, index);
      if (child is UIElement { Visibility: not Visibility.Visible })
      {
        continue;
      }

      if (child is T found)
      {
        yield return found;
      }

      foreach (var inner in FindVisible<T>(child))
      {
        yield return inner;
      }
    }
  }

  /// <summary>
  /// Writes some pictures into one file next to the tests, for a person who wants to look at them. It is no part of the
  /// repository.
  /// </summary>
  /// <returns>The path of the file.</returns>
  public static string Save(string name, IReadOnlyList<ViewPicture> pictures, int columns)
  {
    const int Gap = 16;
    var width = pictures.Max(picture => picture._picture.PixelWidth) + Gap;
    var drawing = new DrawingVisual();
    double height = 0;
    using (var context = drawing.RenderOpen())
    {
      foreach (var row in pictures.Chunk(columns))
      {
        for (var column = 0; column < row.Length; column++)
        {
          var picture = row[column]._picture;
          context.DrawImage(picture, new(column * width, height, picture.PixelWidth, picture.PixelHeight));
        }

        height += row.Max(picture => picture._picture.PixelHeight) + Gap;
      }
    }

    var sheet = new RenderTargetBitmap(width * columns, (int)height, 96, 96, PixelFormats.Pbgra32);
    sheet.Render(drawing);
    var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(sheet) } };
    var path = Path.Combine(Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "pictures")).FullName, name + ".png");
    using var file = File.Create(path);
    encoder.Save(file);
    return path;
  }

  private bool IsCut(TextBlock text)
  {
    var needed = new TextBlock
    {
      Text = text.Text,
      FontFamily = text.FontFamily,
      FontSize = text.FontSize,
      FontStretch = text.FontStretch,
      FontStyle = text.FontStyle,
      FontWeight = text.FontWeight,
      LineHeight = text.LineHeight,
      Padding = text.Padding,
      TextWrapping = text.TextWrapping,
    };
    needed.Measure(new(text.TextWrapping == TextWrapping.NoWrap ? double.PositiveInfinity : text.ActualWidth, double.PositiveInfinity));
    return needed.DesiredSize.Width > text.ActualWidth + 1
      || needed.DesiredSize.Height > text.ActualHeight + 1
      || IsClipped(text);
  }

  private bool IsClipped(TextBlock text)
  {
    var size = new Rect(0, 0, text.ActualWidth, text.ActualHeight);
    var isScrolled = false;
    for (var parent = VisualTreeHelper.GetParent(text);
      parent is UIElement element;
      parent = VisualTreeHelper.GetParent(parent))
    {
      isScrolled |= parent is ScrollContentPresenter;
      var area = VisualTreeHelper.GetClip(element)?.Bounds
        ?? (element == _view || element.ClipToBounds ? new Rect(element.RenderSize) : Rect.Empty);
      if (!area.IsEmpty)
      {
        var place = text.TransformToAncestor(element).TransformBounds(size);
        if (place.Left < area.Left - 1
          || place.Right > area.Right + 1
          || (!isScrolled && (place.Top < area.Top - 1 || place.Bottom > area.Bottom + 1)))
        {
          return true;
        }
      }

      if (element == _view)
      {
        break;
      }
    }

    return false;
  }

  /// <summary>The contrast of WCAG 2, from 1 to 21.</summary>
  public static double GetContrast(Color first, Color second)
  {
    var (one, two) = (GetLight(first) + 0.05, GetLight(second) + 0.05);
    return Math.Max(one, two) / Math.Min(one, two);
  }

  /// <summary>The relative luminance of WCAG 2.</summary>
  private static double GetLight(Color color) => (0.2126 * color.ScR) + (0.7152 * color.ScG) + (0.0722 * color.ScB);
}
