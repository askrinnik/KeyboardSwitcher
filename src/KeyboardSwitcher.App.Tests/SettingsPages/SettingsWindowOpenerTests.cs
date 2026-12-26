using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class SettingsWindowOpenerTests
{
  private readonly List<FakeWindow> _windows = [];

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Open_Twice_BringsTheSameWindowToTheFront()
  {
    var opener = Create();

    opener.Open();
    opener.Open();

    Assert.Equal(2, Assert.Single(_windows).Requests);
  }

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Open_AfterClosing_CreatesANewWindow()
  {
    var opener = Create();
    opener.Close();
    opener.Open();

    opener.Close();
    opener.Open();

    Assert.Equal([1, 1], _windows.Select(window => window.Requests));
  }

  [Fact]
  [Trait("Requirement", "FR-50")]
  public void OpenRule_ClosedOrOpenWindow_ShowsTheRule()
  {
    var opener = Create();
    var rule = WordRuleSet.DefaultRules[0];

    opener.OpenRule(rule);
    opener.OpenRule(rule);

    var window = Assert.Single(_windows);
    Assert.Equal((2, 2), (window.Requests, window.Rules.Count));
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void OpenSection_ClosedOrOpenWindow_ShowsTheSection()
  {
    var opener = Create();
    Assert.False(opener.IsOpen);

    opener.OpenSection<WorkingLayoutsSection>();
    opener.OpenSection<RulesSection>();

    var window = Assert.Single(_windows);
    Assert.Equal([typeof(WorkingLayoutsSection), typeof(RulesSection)], window.Sections);
    Assert.True(opener.IsOpen);
    opener.Close();
    Assert.False(opener.IsOpen);
  }

  private SettingsWindowOpener Create() => new(() =>
  {
    var window = new FakeWindow();
    _windows.Add(window);
    return window;
  });

  private sealed class FakeWindow : ISettingsWindow
  {
    public event EventHandler? Closed;

    public int Requests { get; private set; }

    public void BringToFront() => Requests++;

    public List<WordRule> Rules { get; } = [];

    public void ShowRule(WordRule rule) => Rules.Add(rule);

    public List<Type> Sections { get; } = [];

    public void ShowSection(Type section) => Sections.Add(section);

    public void Close() => Closed?.Invoke(this, EventArgs.Empty);
  }
}
