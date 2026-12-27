using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>
/// The drop-down list with the running programs in the real program, with the real keyboard and mouse. The unit tests
/// show no window, so only these tests prove the place of the list on the screen and that it never stays there alone.
/// </summary>
/// <remarks>
/// All tests are explicit, see the project file. The test window is the running program that is always in the list. The
/// messages of the failures do not tell which programs run.
/// </remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "2")]
public sealed class RunningProgramListTests(InputDesktop desktop) : LiveTest(desktop)
{
  /// <summary>A part of the name of the test window that no other program has.</summary>
  private const string PartOfName = "testwin";

  /// <summary>Rounding of the borders, in pixels.</summary>
  private const int Tolerance = 3;

  /// <summary>The largest distance between the field and the list, in pixels.</summary>
  private const int LargestGap = 8;

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-42")]
  public void Down_FieldHasTheKeyboard_OpensTheListAtTheFieldAndEscapeClosesOnlyTheList()
  {
    using var folder = new ProgramFolder(CreateSettings());
    var process = folder.StartAndWaitForMenu();
    using var page = new ProgramsPage(process, Desktop, English);

    var list = page.OpenList();

    // The list can get its size a moment after its rows.
    Assert.True(
      InputDesktop.WaitFor(() => IsAtField(page.ReadField(), list)),
      $"The list is not at the field. {DescribePlaces(page.ReadField(), list)}");
    Assert.True(page.HasFieldKeyboard, "The list took the keyboard from the field.");

    TestInput.Press(TestInput.Escape);

    page.AssertListGone(list, "Escape");
    Assert.True(page.HasFieldKeyboard, "The keyboard is not in the field after Escape.");
    Assert.True(page.IsOpen, "Escape closed the settings window too.");
    folder.Stop(process);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-42")]
  public void Type_PartOfTheNameOfARunningProgram_FindsItAndEnterAddsIt()
  {
    using var folder = new ProgramFolder(CreateSettings());
    var process = folder.StartAndWaitForMenu();
    using var page = new ProgramsPage(process, Desktop, English);
    page.ClickField();

    TestInput.Type(PartOfName);
    page.WaitForRows(1, "after a part of the name");
    TestInput.Type("q");
    page.WaitForRows(0, "after a letter that is not in the name");
    TestInput.Press(TestInput.Backspace);
    page.WaitForRows(1, "after the letter is deleted");
    var list = page.FindList();

    TestInput.Press(TestInput.Down);
    page.WaitForSelectedRow();
    Assert.True(page.HasFieldKeyboard, "The selection of a row took the keyboard from the field.");
    TestInput.Press(TestInput.Enter);

    page.AssertListGone(list, "Enter");

    // The last step of the program after it has added one.
    page.WaitForModeKeyboard();
    folder.Stop(process);
    Assert.True(
      folder.ReadSettings().Applications.Changed.Any(profile => profile.Process.Value == LiveProgram.TestWindow),
      "The selected program is not in the saved settings.");
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-42")]
  public void List_UserGoesElsewhere_Closes()
  {
    using var folder = new ProgramFolder(CreateSettings());
    var process = folder.StartAndWaitForMenu();
    using var page = new ProgramsPage(process, Desktop, English);

    var list = page.OpenList();
    TestInput.Press(TestInput.Tab);
    page.AssertListGone(list, "Tab");
    Assert.True(InputDesktop.WaitFor(() => !page.HasFieldKeyboard), "Tab did not leave the field.");

    list = page.OpenList();
    page.ClickAboveField();
    page.AssertListGone(list, "a click into the page");

    list = page.OpenList();
    TestInput.ClickTitle(Desktop.Window);
    Assert.True(InputDesktop.WaitFor(() => Desktop.HasForeground), "The test window does not come to the front.");
    page.AssertListGone(list, "another window came to the front");
    Assert.True(page.IsOpen, "The settings window did not stay open.");

    page.BringToFront();
    list = page.OpenList();
    page.Close();
    page.AssertListGone(list, "the settings window closed");
    folder.Stop(process);
  }

  /// <summary>The program must not change what the test types.</summary>
  private static string CreateSettings() => ProgramTests.CreateSettings(""" "isAutoCorrectionOn": false """);

  private static bool IsAtField(Rect field, nint list)
  {
    var place = GetPlace(list);
    var work = GetWorkArea(list);
    var below = place.Top - field.Bottom;
    var above = field.Top - place.Bottom;
    return Math.Abs(place.Left - field.Left) <= Tolerance
      && Math.Abs(place.Right - field.Right) <= Tolerance
      && (below is >= 0 and <= LargestGap || above is >= 0 and <= LargestGap)
      && place.Left >= work.Left
      && place.Top >= work.Top
      && place.Right <= work.Right
      && place.Bottom <= work.Bottom;
  }

  private static string DescribePlaces(Rect field, nint list)
  {
    var place = GetPlace(list);
    var work = GetWorkArea(list);
    return FormattableString.Invariant(
      $"Field: {field}. List: {Describe(place)}. Work area: {Describe(work)}. Open: {User32.IsWindowVisible(list)}.");

    static string Describe(User32.Area area) =>
      FormattableString.Invariant($"{area.Left},{area.Top},{area.Right - area.Left},{area.Bottom - area.Top}");
  }

  private static User32.Area GetPlace(nint window) => User32.GetWindowRect(window, out var place) ? place : default;

  private static User32.Area GetWorkArea(nint window)
  {
    var info = new User32.MonitorInfo { Size = (uint)Unsafe.SizeOf<User32.MonitorInfo>() };
    Assert.True(User32.GetMonitorInfo(User32.MonitorFromWindow(window, User32.NearestMonitor), ref info));
    return info.Work;
  }

  /// <summary>The section with the programs in the settings window, which has the foreground.</summary>
  private sealed class ProgramsPage : IDisposable
  {
    /// <summary>What stays visible of the test window: its title, for a click.</summary>
    private const int TitleHeight = 40;

    private static readonly InterfaceTexts Texts = InterfaceTexts.For(InterfaceLanguage.Automatic);

    private readonly Process _process;
    private readonly InputDesktop _desktop;
    private readonly User32.Area _oldPlace;
    private readonly nint _settings;
    private readonly nint[] _others;
    private readonly AutomationElement _field;

    public ProgramsPage(Process process, InputDesktop desktop, nint layout)
    {
      _process = process;
      _desktop = desktop;

      var menu = InterfaceCostTests.OpenMenu(process, InterfaceCostTests.WaitForIcon(process), out _);
      _settings = InterfaceCostTests.OpenSettings(process, menu, out _);

      // The test window is above all others and in the middle, so it would cover the page.
      _oldPlace = GetPlace(desktop.Window);
      Move(_oldPlace.Left, GetWorkArea(desktop.Window).Bottom - TitleHeight);
      try
      {
        BringToFront();
        User32.PostMessage(_settings, User32.LayoutRequestMessage, 0, layout);
        Assert.True(
          InputDesktop.WaitFor(() => new LayoutSystem().GetActive(_settings) == layout),
          "The settings window does not change its layout.");

        var section = Find(_settings, new AndCondition(
          new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
          new PropertyCondition(AutomationElement.NameProperty, Texts.ProgramsName)));
        ((SelectionItemPattern)section.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        _field = Find(_settings, new PropertyCondition(AutomationElement.AutomationIdProperty, "NameBox"));
        _others = FindVisible();
      }
      catch
      {
        Dispose();
        throw;
      }
    }

    public bool IsOpen => User32.IsWindowVisible(_settings);

    public bool HasFieldKeyboard =>
      User32.GetForegroundWindow() == _settings && _field.Current.HasKeyboardFocus;

    public Rect ReadField() => _field.Current.BoundingRectangle;

    /// <summary>Clicks on the title, because Windows can refuse the foreground to a window that opens.</summary>
    public void BringToFront()
    {
      TestInput.ClickTitle(_settings);
      Assert.True(
        InputDesktop.WaitFor(() => User32.GetForegroundWindow() == _settings), "The settings window is not in front.");
    }

    public void ClickField()
    {
      var field = ReadField();
      TestInput.Click(_settings, (int)field.Left + 20, (int)(field.Top + field.Bottom) / 2);
      Assert.True(InputDesktop.WaitFor(() => HasFieldKeyboard), "The field does not get the keyboard.");
    }

    /// <summary>Clicks on the explanation above the field, which does nothing with a click.</summary>
    public void ClickAboveField()
    {
      var field = ReadField();
      TestInput.Click(_settings, (int)(field.Left + field.Right) / 2, (int)field.Top - 15);
    }

    /// <summary>Opens the list with the keyboard and waits until it shows programs.</summary>
    /// <returns>The window of the list.</returns>
    public nint OpenList()
    {
      ClickField();
      Assert.True(FindList() == 0, "The list is open before the key.");
      TestInput.Press(TestInput.Down);
      Assert.True(InputDesktop.WaitFor(() => FindRows() is { Count: > 0 }), "The list does not open with programs.");
      return FindList();
    }

    /// <summary>Returns the window of the list, or zero if it is closed. All windows of WPF have its class.</summary>
    public nint FindList() => FindVisible().Except(_others).FirstOrDefault();

    /// <summary>Waits for a number of programs in the open list. The message without a hit is not a row.</summary>
    public void WaitForRows(int count, string step)
    {
      int? found = null;
      Assert.True(
        InputDesktop.WaitFor(() => (found = FindRows()?.Count) == count),
        $"Not {count} programs {step}, but {(found is null ? "no list" : $"{found}")}.");
    }

    public void WaitForSelectedRow() => Assert.True(
      InputDesktop.WaitFor(() => FindRows() is [var row]
        && ((SelectionItemPattern)row.GetCurrentPattern(SelectionItemPattern.Pattern)).Current.IsSelected),
      "The key Down does not select the program.");

    /// <summary>The field for the mode of the new program gets the keyboard.</summary>
    public void WaitForModeKeyboard()
    {
      var mode = Find(_settings, new PropertyCondition(AutomationElement.AutomationIdProperty, "ModeBox"));
      Assert.True(InputDesktop.WaitFor(() => mode.Current.HasKeyboardFocus), "The mode does not get the keyboard.");
    }

    /// <summary>Checks that neither this list nor another one is on the screen.</summary>
    public void AssertListGone(nint list, string cause) => Assert.True(
      InputDesktop.WaitFor(() => !User32.IsWindowVisible(list) && FindList() == 0), $"The list stays after: {cause}.");

    public void Close() => InterfaceCostTests.CloseSettings(_settings);

    public void Dispose()
    {
      // The other tests expect it in the middle. After a failure it can be gone.
      if (_desktop.IsOpen)
      {
        Move(_oldPlace.Left, _oldPlace.Top);
      }
    }

    private void Move(int x, int y) => User32.SetWindowPos(
      _desktop.Window, 0, x, y, 0, 0, User32.KeepSize | User32.KeepOrder | User32.KeepInactive);

    /// <summary>Returns the programs in the list, or null if it is closed.</summary>
    private IReadOnlyList<AutomationElement>? FindRows()
    {
      if (FindList() is not (not 0 and var list))
      {
        return null;
      }

      try
      {
        return
        [
          .. AutomationElement.FromHandle(list)
            .FindAll(
              TreeScope.Descendants,
              new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem))
            .Cast<AutomationElement>(),
        ];
      }
      catch (ElementNotAvailableException)
      {
        // It has closed meanwhile.
        return null;
      }
    }

    private nint[] FindVisible() =>
      [.. ProgramFolder.FindWindows(_process, "HwndWrapper[").Where(User32.IsWindowVisible)];

    private static AutomationElement Find(nint window, System.Windows.Automation.Condition condition)
    {
      AutomationElement? found = null;
      Assert.True(
        InputDesktop.WaitFor(
          () => (found = AutomationElement.FromHandle(window).FindFirst(TreeScope.Descendants, condition)) is not null),
        "The settings window does not have the expected element.");
      return found!;
    }
  }
}
