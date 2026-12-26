using System.ComponentModel;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class WorkingLayoutsSectionTests
{
  [Fact]
  [Trait("Requirement", "FR-1")]
  [Trait("Requirement", "FR-84")]
  public async Task Selected_OtherLayout_ChangesOnlyThisLanguage()
  {
    var desk = new SettingsDesk(
      installed: [FakeLayoutSystem.Dvorak, FakeLayoutSystem.English, FakeLayoutSystem.Russian, FakeLayoutSystem.Japanese]);
    var section = Create(desk);
    var before = desk.Saved;
    Assert.Equal(["Russian"], section.Russian.Choices.Select(choice => choice.Name));
    Assert.Equal(["United States-Dvorak", "US"], section.English.Choices.Select(choice => choice.Name));
    Assert.Equal(("Russian", "US"), (section.Russian.Selected?.Name, section.English.Selected?.Name));

    section.English.Selected = section.English.Choices[0];
    await desk.Changes.LastChange;

    Assert.Equal(SettingsDesk.DvorakId, desk.Saved.Layouts.English?.Value);
    Assert.Equal(before with { Layouts = desk.Saved.Layouts }, desk.Saved);
    Assert.Equal(before.Layouts.Russian, desk.Saved.Layouts.Russian);
    Assert.Equal(("United States-Dvorak", ""), (section.English.Selected?.ToString(), section.English.Note));
  }

  /// <summary>The user sees which layout is missing, and nothing takes its place.</summary>
  [Fact]
  [Trait("Requirement", "FR-6")]
  public async Task Refresh_ChosenLayoutRemovedWhileTheWindowIsOpen_StaysAsMissingUntilTheUserActs()
  {
    var desk = new SettingsDesk(
      installed: [FakeLayoutSystem.Russian, FakeLayoutSystem.English, FakeLayoutSystem.Dvorak]);
    var section = Create(desk);
    using var model = new SettingsModel(desk.Changes, [section]);
    Assert.False(section.English.HasNote);

    desk.Layouts.Installed.Remove(FakeLayoutSystem.English);
    desk.RefreshLayouts();

    Assert.Equal("US (not installed)", section.English.Selected?.Name);
    Assert.Equal(section.Texts.LayoutsNotInstalled, section.English.Note);
    Assert.Equal(["US (not installed)", "United States-Dvorak"], section.English.Choices.Select(choice => choice.Name));
    Assert.Equal(SettingsDesk.EnglishId, desk.Saved.Layouts.English?.Value);
    Assert.False(section.Russian.HasNote);

    // At once, before the program has read the layouts again.
    section.English.Selected = section.English.Choices[1];
    Assert.Equal(("United States-Dvorak", ""), (Assert.Single(section.English.Choices).Name, section.English.Note));
    await desk.Changes.LastChange;

    desk.Layouts.Installed.Add(FakeLayoutSystem.English);
    desk.RefreshLayouts();
    Assert.Equal(2, section.English.Choices.Count);
    Assert.Equal("United States-Dvorak", section.English.Selected?.Name);
  }

  [Fact]
  [Trait("Requirement", "FR-2")]
  public void Note_SeveralLayoutsOrNone_TellsWhatToDo()
  {
    var several = Create(new(null, null, installed: [FakeLayoutSystem.English, FakeLayoutSystem.Dvorak]));
    Assert.Equal((null, several.Texts.LayoutsChoose), (several.English.Selected, several.English.Note));
    Assert.Equal((false, several.Texts.LayoutsNone), (several.Russian.HasChoices, several.Russian.Note));

    // The program does not take a layout of another language itself, but the user can.
    var other = Create(new(null, null, installed: [FakeLayoutSystem.Russian, FakeLayoutSystem.German]));
    Assert.Equal((null, other.Texts.LayoutsChoose), (other.English.Selected, other.English.Note));
    Assert.Equal("German", Assert.Single(other.English.Choices).Name);
    Assert.Equal(("Russian", ""), (other.Russian.Selected?.Name, other.Russian.Note));
  }

  [Fact]
  [Trait("Requirement", "FR-1")]
  public void Refresh_NothingChanged_KeepsTheListAndIgnoresAnEmptySelection()
  {
    var desk = new SettingsDesk();
    var section = Create(desk);
    var choices = section.Russian.Choices;

    desk.RefreshLayouts();
    section.Refresh();
    section.Russian.Selected = null;

    Assert.Same(choices, section.Russian.Choices);
    Assert.True(desk.Changes.LastChange.IsCompleted);
    Assert.Equal(SettingsDesk.RussianId, desk.Saved.Layouts.Russian?.Value);
  }

  [Fact]
  [Trait("Requirement", "FR-2")]
  public void OpenLanguagePage_Used_OpensItAndAFailureIsNoErrorOfTheProgram()
  {
    var opened = 0;
    var errors = new List<Exception>();
    var changes = new SettingsDesk().Changes;

    new WorkingLayoutsSection(changes, () => opened++, errors.Add).OpenLanguagePage.Execute(null);
    new WorkingLayoutsSection(changes, () => throw new Win32Exception(), errors.Add).OpenLanguagePage.Execute(null);

    Assert.Equal(1, opened);
    Assert.IsType<Win32Exception>(Assert.Single(errors));
  }

  private static WorkingLayoutsSection Create(SettingsDesk desk) => new(desk.Changes, () => { }, error => throw error);
}
