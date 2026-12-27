using System.Globalization;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.App.Tests.Tray;

public sealed class TrayIconLookTests
{
  private static readonly InterfaceTexts English = InterfaceTexts.For(InterfaceLanguage.English);

  /// <summary>Every flag of the engine with its text, so that a new flag without a text fails.</summary>
  private static Dictionary<AutoCorrectionObstacles, string> GetReasons(InterfaceTexts texts) => new()
  {
    [AutoCorrectionObstacles.TurnedOff] = texts.TrayTurnedOff,
    [AutoCorrectionObstacles.ForeignLayout] = texts.TrayForeignLayout,
    [AutoCorrectionObstacles.ApplicationMode] = texts.TrayApplicationMode,
    [AutoCorrectionObstacles.ElevatedWindow] = texts.TrayElevatedWindow,
    [AutoCorrectionObstacles.MissingLayout] = texts.TrayMissingLayout,
    [AutoCorrectionObstacles.MissingData] = texts.TrayMissingData,
    [AutoCorrectionObstacles.PasswordField] = texts.TrayPasswordField,
  };

  public static TheoryData<AutoCorrectionObstacles> AllObstacles =>
    [.. Enum.GetValues<AutoCorrectionObstacles>().Where(obstacle => obstacle != AutoCorrectionObstacles.None)];

  [Theory]
  [InlineData(FakeLayoutSystem.English, "En", nameof(TrayIconColor.English))]
  [InlineData(FakeLayoutSystem.Russian, "Ru", nameof(TrayIconColor.Russian))]
  [InlineData(FakeLayoutSystem.UsForRussian, "En", nameof(TrayIconColor.English))]
  [Trait("Requirement", "FR-70")]
  [Trait("Requirement", "FR-71")]
  public void From_WorkingLayoutWithoutObstacles_IsColored(int layout, string label, string color)
  {
    var state = States.Create(layout);

    var look = TrayIconLook.From(state);

    Assert.Equal(label, look.Label);
    Assert.Equal(color, look.Color.ToString());
    Assert.Equal($"Layout: {state.ActiveLayout!.Name}\nAutomatic correction works", look.Tooltip);
  }

  [Theory]
  [InlineData(FakeLayoutSystem.German, "De")]
  [InlineData(FakeLayoutSystem.Dvorak, "En")]
  [Trait("Requirement", "FR-70")]
  [Trait("Requirement", "FR-71")]
  public void From_ForeignLayout_IsGreyAlsoBeforeTheEngineKnows(int layout, string label)
  {
    var early = TrayIconLook.From(States.Create(layout));
    var late = TrayIconLook.From(States.Create(layout, AutoCorrectionObstacles.ForeignLayout));

    Assert.Equal((label, TrayIconColor.Grey), (early.Label, early.Color));
    Assert.EndsWith(English.TrayWorksNot(English.TrayForeignLayout), early.Tooltip, StringComparison.Ordinal);
    Assert.Equal(early, late);
  }

  [Theory]
  [MemberData(nameof(AllObstacles))]
  [Trait("Requirement", "FR-71")]
  [Trait("Requirement", "FR-72")]
  [Trait("Requirement", "FR-6")]
  [Trait("Requirement", "FR-76")]
  public void From_OneObstacle_IsGreyAndTheTooltipNamesIt(AutoCorrectionObstacles obstacle)
  {
    var look = TrayIconLook.From(States.Create(FakeLayoutSystem.Russian, obstacle));

    Assert.Equal(("Ru", TrayIconColor.Grey), (look.Label, look.Color));
    Assert.EndsWith(English.TrayWorksNot(GetReasons(English)[obstacle]), look.Tooltip, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "FR-71")]
  [Trait("Requirement", "FR-72")]
  public void From_NoHook_IsGreyAndTheTooltipNamesIt()
  {
    var look = TrayIconLook.From(States.Create(FakeLayoutSystem.English, isHookInstalled: false));

    Assert.Equal(TrayIconColor.Grey, look.Color);
    Assert.EndsWith(English.TrayWorksNot(English.TrayNoHook), look.Tooltip, StringComparison.Ordinal);
  }

  /// <summary>All 256 combinations with a long name of a layout, also the ones that cannot happen.</summary>
  [Theory]
  [InlineData(InterfaceLanguage.English)]
  [InlineData(InterfaceLanguage.Russian)]
  [Trait("Requirement", "FR-71")]
  [Trait("Requirement", "FR-72")]
  [Trait("Requirement", "FR-81")]
  public void From_AnyCombination_NamesAllReasonsThatHavePlace(InterfaceLanguage language)
  {
    var texts = InterfaceTexts.For(language);
    var reasons = GetReasons(texts);
    var state = States.Create(FakeLayoutSystem.English, language: language);
    var english = state.ActiveLayout!;
    var active = new InstalledLayout(english.Handle, english.Id, new('n', 60));
    for (var flags = 0; flags < 1 << reasons.Count; flags++)
    {
      foreach (var isHookInstalled in new[] { true, false })
      {
        var obstacles = (AutoCorrectionObstacles)flags;
        var look = TrayIconLook.From(
          state with { ActiveLayout = active, Obstacles = obstacles, IsHookInstalled = isHookInstalled });

        var isEffective = obstacles == AutoCorrectionObstacles.None && isHookInstalled;
        var expected = reasons.Where(text => obstacles.HasFlag(text.Key)).Select(text => text.Value).ToList();
        if (!isHookInstalled)
        {
          expected.Add(texts.TrayNoHook);
        }

        var missing = expected.Where(text => !look.Tooltip.Contains(text, StringComparison.Ordinal)).ToArray();
        Assert.Equal(isEffective ? TrayIconColor.English : TrayIconColor.Grey, look.Color);
        Assert.InRange(look.Tooltip.Length, 1, TrayIconLook.MaximumLength);
        Assert.StartsWith(texts.TrayLayout(new('n', 19)), look.Tooltip, StringComparison.Ordinal);
        Assert.Equal(missing.Length > 0, look.Tooltip.EndsWith('…'));
        if (expected.Count <= 3)
        {
          Assert.Empty(missing);
        }
      }
    }
  }

  [Fact]
  [Trait("Requirement", "FR-70")]
  public void From_NoWindowYet_IsGreyAndNamesNoForeignLayout()
  {
    var look = TrayIconLook.From(States.Create(null, AutoCorrectionObstacles.ForeignLayout));

    Assert.Equal(new(TrayIconLook.UnknownLabel, TrayIconColor.Grey, "Layout: not known yet"), look);
  }

  [Theory]
  [InlineData("de-DE", "De")]
  [InlineData("uk-UA", "Uk")]
  [InlineData("sr-Latn-RS", "Sr")]
  [InlineData("haw-US", "Ha")]
  [InlineData("", TrayIconLook.UnknownLabel)]
  [InlineData(null, TrayIconLook.UnknownLabel)]
  [Trait("Requirement", "FR-70")]
  public void GetCode_Language_HasACapitalAndASmallLetter(string? name, string expected) =>
    Assert.Equal(expected, TrayIconLook.GetCode(name is null ? null : CultureInfo.GetCultureInfo(name)));

  /// <summary>The texts of another language can be longer.</summary>
  [Fact]
  [Trait("Requirement", "FR-72")]
  [Trait("Requirement", "FR-81")]
  public void GetTooltip_LongTexts_KeepsTheFirstReasons()
  {
    var first = new string('a', 30);
    var name = new string('n', 100);

    var some = TrayIconLook.GetTooltip(English, name, [first, "second", new string('c', 60)]);
    var one = TrayIconLook.GetTooltip(English, name, [new string('a', 200), "second"]);

    Assert.EndsWith($"{first}, second, …", some, StringComparison.Ordinal);
    Assert.InRange(some.Length, 1, TrayIconLook.MaximumLength);
    Assert.Equal(TrayIconLook.MaximumLength, one.Length);
    Assert.EndsWith("a…", one, StringComparison.Ordinal);
  }
}
