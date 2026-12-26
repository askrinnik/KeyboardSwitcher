using System.Globalization;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.App.Tests.Tray;

public sealed class TrayIconLookTests
{
  /// <summary>Every flag of the engine with its text, so that a new flag without a text fails.</summary>
  private static readonly Dictionary<AutoCorrectionObstacles, string> Texts = new()
  {
    [AutoCorrectionObstacles.TurnedOff] = TrayTexts.TurnedOff,
    [AutoCorrectionObstacles.ForeignLayout] = TrayTexts.ForeignLayout,
    [AutoCorrectionObstacles.ApplicationMode] = TrayTexts.ApplicationMode,
    [AutoCorrectionObstacles.ElevatedWindow] = TrayTexts.ElevatedWindow,
    [AutoCorrectionObstacles.MissingLayout] = TrayTexts.MissingLayout,
    [AutoCorrectionObstacles.MissingData] = TrayTexts.MissingData,
    [AutoCorrectionObstacles.PasswordField] = TrayTexts.PasswordField,
  };

  public static TheoryData<AutoCorrectionObstacles> AllObstacles =>
    [.. Enum.GetValues<AutoCorrectionObstacles>().Where(obstacle => obstacle != AutoCorrectionObstacles.None)];

  [Theory]
  [InlineData(FakeLayoutSystem.English, "EN", nameof(TrayIconColor.English))]
  [InlineData(FakeLayoutSystem.Russian, "RU", nameof(TrayIconColor.Russian))]
  [InlineData(FakeLayoutSystem.UsForRussian, "EN", nameof(TrayIconColor.English))]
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
  [InlineData(FakeLayoutSystem.German, "DE")]
  [InlineData(FakeLayoutSystem.Dvorak, "EN")]
  [Trait("Requirement", "FR-70")]
  [Trait("Requirement", "FR-71")]
  public void From_ForeignLayout_IsGreyAlsoBeforeTheEngineKnows(int layout, string label)
  {
    var early = TrayIconLook.From(States.Create(layout));
    var late = TrayIconLook.From(States.Create(layout, AutoCorrectionObstacles.ForeignLayout));

    Assert.Equal((label, TrayIconColor.Grey), (early.Label, early.Color));
    Assert.EndsWith(TrayTexts.WorksNot + TrayTexts.ForeignLayout, early.Tooltip, StringComparison.Ordinal);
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

    Assert.Equal(("RU", TrayIconColor.Grey), (look.Label, look.Color));
    Assert.EndsWith(TrayTexts.WorksNot + Texts[obstacle], look.Tooltip, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "FR-71")]
  [Trait("Requirement", "FR-72")]
  public void From_NoHook_IsGreyAndTheTooltipNamesIt()
  {
    var look = TrayIconLook.From(States.Create(FakeLayoutSystem.English, isHookInstalled: false));

    Assert.Equal(TrayIconColor.Grey, look.Color);
    Assert.EndsWith(TrayTexts.WorksNot + TrayTexts.NoHook, look.Tooltip, StringComparison.Ordinal);
  }

  /// <summary>All 256 combinations, also the ones that cannot happen.</summary>
  [Fact]
  [Trait("Requirement", "FR-71")]
  [Trait("Requirement", "FR-72")]
  public void From_AnyCombination_NamesAllReasonsThatHavePlace()
  {
    for (var flags = 0; flags < 1 << Texts.Count; flags++)
    {
      foreach (var isHookInstalled in new[] { true, false })
      {
        var obstacles = (AutoCorrectionObstacles)flags;
        var look = TrayIconLook.From(States.Create(FakeLayoutSystem.English, obstacles, isHookInstalled));

        var isEffective = obstacles == AutoCorrectionObstacles.None && isHookInstalled;
        var expected = Texts.Where(text => obstacles.HasFlag(text.Key)).Select(text => text.Value).ToList();
        if (!isHookInstalled)
        {
          expected.Add(TrayTexts.NoHook);
        }

        var missing = expected.Where(text => !look.Tooltip.Contains(text, StringComparison.Ordinal)).ToArray();
        Assert.Equal(isEffective ? TrayIconColor.English : TrayIconColor.Grey, look.Color);
        Assert.InRange(look.Tooltip.Length, 1, TrayIconLook.MaximumLength);
        Assert.Equal(missing.Length > 0, look.Tooltip.EndsWith(TrayTexts.More, StringComparison.Ordinal));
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
  [InlineData("de-DE", "DE")]
  [InlineData("uk-UA", "UK")]
  [InlineData("sr-Latn-RS", "SR")]
  [InlineData("haw-US", "HA")]
  [InlineData("", TrayIconLook.UnknownLabel)]
  [InlineData(null, TrayIconLook.UnknownLabel)]
  [Trait("Requirement", "FR-70")]
  public void GetCode_Language_HasTwoCharacters(string? name, string expected) =>
    Assert.Equal(expected, TrayIconLook.GetCode(name is null ? null : CultureInfo.GetCultureInfo(name)));

  /// <summary>The texts of another language can be longer.</summary>
  [Fact]
  [Trait("Requirement", "FR-72")]
  [Trait("Requirement", "FR-81")]
  public void GetTooltip_LongTexts_KeepsTheFirstReasons()
  {
    var first = new string('a', 30);
    var name = new string('n', 100);

    var some = TrayIconLook.GetTooltip(name, [first, "second", new string('c', 60)]);
    var one = TrayIconLook.GetTooltip(name, [new string('a', 200), "second"]);

    Assert.EndsWith($"{first}, second, …", some, StringComparison.Ordinal);
    Assert.InRange(some.Length, 1, TrayIconLook.MaximumLength);
    Assert.Equal(TrayIconLook.MaximumLength, one.Length);
    Assert.EndsWith("a…", one, StringComparison.Ordinal);
  }
}
