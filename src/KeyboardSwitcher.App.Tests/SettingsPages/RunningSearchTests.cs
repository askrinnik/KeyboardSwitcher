using System.Globalization;
using KeyboardSwitcher.App.SettingsPages;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The names are invented or the ones of very common programs.</summary>
[Trait("Requirement", "FR-42")]
public sealed class RunningSearchTests
{
  private static readonly RunningChoice VisualStudio = new("devenv", "Visual Studio");

  [Theory]
  [InlineData("studio")]
  [InlineData("STUDIO")]
  [InlineData("dev")]
  [InlineData("DevEnv")]
  [InlineData("visual st")]
  [InlineData("udi")]
  [InlineData("env")]
  [InlineData("  studio ")]
  [InlineData("devenv.exe")]
  [InlineData(@"C:\Tools\DEVENV.EXE")]
  [InlineData("")]
  public void Find_PartOfAName_FindsTheProgram(string text) => Assert.Equal([VisualStudio], Find([VisualStudio], text));

  [Theory]
  [InlineData("studia")]
  [InlineData("studio visual")]
  [InlineData("(devenv)")]
  [InlineData(".exe")]
  [InlineData(@"C:\Tools\paint.exe")]
  [InlineData("*")]
  public void Find_OtherText_FindsNothing(string text) => Assert.Empty(Find([VisualStudio], text));

  [Fact]
  public void Find_Hits_AreSortedByThePlaceAndThenByTheName()
  {
    RunningChoice[] programs =
    [
      new("p1", "Unnoted"),
      new("p2", "My Notes"),
      new("p3", "Notes"),
      new("p4", "Keynote and a Notebook"),
      new("p5", "Denoter"),
      new("p6", "Blue (note)"),
      new("notepad", "Editor"),
      new("p7", "Other"),
      new("my-note", "Zebra"),
    ];

    Assert.Equal(
      ["Editor", "Notes", "Blue (note)", "Keynote and a Notebook", "My Notes", "Zebra", "Denoter", "Unnoted"],
      Find(programs, "note").Select(program => program.Name));
  }

  [Fact]
  public void Find_SamePlace_IsSortedAsTheLanguageDoesIt()
  {
    RunningChoice[] programs = [new("p1", "Ёлка"), new("p2", "Жук"), new("p3", "Ель"), new("p4", "абак"), new("p5", "Яхта")];

    Assert.Equal(["абак", "Ёлка", "Ель", "Жук", "Яхта"], Find(programs, "").Select(program => program.Name));
    Assert.Equal(["Жук"], Find(programs, "ЖУ").Select(program => program.Name));
  }

  private static IReadOnlyList<RunningChoice> Find(RunningChoice[] programs, string text) =>
    RunningSearch.Find(programs, text, StringComparer.Create(CultureInfo.GetCultureInfo("ru"), ignoreCase: true));
}
