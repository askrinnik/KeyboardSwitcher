namespace KeyboardSwitcher.Core.Tests.Documentation;

/// <summary>The list of the test cases in <c>doc/</c> must tell the truth about the tests.</summary>
public sealed class TestCaseListTests
{
  private static readonly string[] Prd =
    ["- **FR-1.** One", "| FR-2 | Two |", "- **CI-1.** Three", "## 12. Criteria", "1. First", "## 13. Risks", "2. No criterion"];

  private static readonly string[] Checks = ["| K1 | Do this |"];

  private static readonly string[] List =
  [
    "| Requirement | What is checked | Automatic tests | By hand |",
    "| FR-1 | One | Unit: `OneTests`, `TwoTests`<br>Input: `LiveTests` | K1 |",
    "| FR-2 | Two | Unit: `TwoTests` | - |",
    "| CI-1 | It is a rule for the server | ci.yml |",
    "| 1 | First | `OneTests.A`, step K1 | Proven |",
    "| `IconTests` | The icon of the program |",
  ];

  private static readonly TestMethod[] Tests =
  [
    Create("OneTests", "A", TestKind.Unit, "FR-1"),
    Create("TwoTests", "B", TestKind.Unit, "FR-1", "FR-2"),
    Create("LiveTests", "C", TestKind.Input, "FR-1"),
    Create("IconTests", "D", TestKind.Unit),
  ];

  [Fact]
  [Trait("Requirement", "TST-5")]
  public void FindProblems_ListOfTheRepository_FitsThePrdAndTheTests()
  {
    var problems = TestCaseList.FindProblems(
      RepositoryFiles.ReadLines("doc/test-cases.md"),
      RepositoryFiles.ReadLines("doc/PRD.md"),
      RepositoryFiles.ReadLines("doc/compatibility-checks.md"),
      RepositoryFiles.ReadTests());

    Assert.True(problems.Count == 0, $"Change doc/test-cases.md or the traits:\n{string.Join('\n', problems)}");
  }

  [Fact]
  [Trait("Requirement", "TST-5")]
  public void FindProblems_EverythingFits_FindsNothing() =>
    Assert.Empty(TestCaseList.FindProblems(List, Prd, Checks, Tests));

  /// <summary>Replaces a row of the list, or adds one.</summary>
  [Theory]
  [InlineData("| FR-2 |", "", "Add a row for the requirement FR-2 of the PRD.")]
  [InlineData("| 1 |", "", "Add a row for the acceptance criterion 1 of the PRD.")]
  [InlineData("", "| FR-9 | Nine | ci.yml |", "Remove the row FR-9. The PRD has no such requirement.")]
  [InlineData("", "| CI-1 | Again | ci.yml |", "Keep only one row for the requirement CI-1.")]
  [InlineData("| FR-2 |", "| FR-2 | Two | None |", "FR-2 has tests now. *: Unit: `TwoTests`")]
  [InlineData("| CI-1 |", "| CI-1 | Three | Unit: `OneTests` | - |", "CI-1 has no test with its trait. *")]
  [InlineData("| FR-2 |", "| FR-2 | Two | Input: `TwoTests` | - |", "FR-2: Write in the column *: Unit: `TwoTests`")]
  [InlineData("| FR-2 |", "| FR-2 | Two | Unit: `OldTests` | - |", "FR-2: Write in the column *: Unit: `TwoTests`")]
  [InlineData("| FR-2 |", "| FR-2 | Two | Unit: `TwoTests` | K9 |", "Row FR-2: doc/compatibility-checks.md has no step K9.")]
  [InlineData("| FR-2 |", "| FR-2 | Two |", "The row FR-2 needs three or four columns*")]
  [InlineData("| 1 |", "| 1 | First | `OneTests.Old` | Proven |", "Criterion 1: There is no test OneTests.Old.*")]
  [InlineData("| `IconTests` |", "", "`IconTests` has a test without the trait*")]
  [InlineData("", "| `OldTests` | Old |", "Remove `OldTests` from \"Tests without a requirement\".*")]
  [Trait("Requirement", "TST-5")]
  public void FindProblems_WrongRow_TellsWhatToChange(string oldRow, string newRow, string expected)
  {
    var list = List.Where(row => oldRow == "" || !row.StartsWith(oldRow, StringComparison.Ordinal)).Append(newRow);

    var problem = Assert.Single(TestCaseList.FindProblems([.. list], Prd, Checks, Tests));

    var parts = expected.Split('*');
    Assert.StartsWith(parts[0], problem, StringComparison.Ordinal);
    Assert.EndsWith(parts[^1], problem, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "TST-5")]
  public void FindProblems_UnknownRequirementInATrait_NamesTheTest()
  {
    TestMethod[] tests = [.. Tests, Create("OneTests", "E", TestKind.Unit, "FR-99")];

    var problem = Assert.Single(TestCaseList.FindProblems(List, Prd, Checks, tests));

    Assert.Equal("OneTests.cs:1: The PRD has no requirement FR-99. Correct the trait of E.", problem);
  }

  [Fact]
  [Trait("Requirement", "TST-5")]
  public void Read_SourceFile_FindsTestsKindsAndTraits()
  {
    string[] lines =
    [
      "/// <summary>A class with tests.</summary>",
      "[Trait(\"Requirement\", \"FR-1\")]",
      "public sealed class SomeTests(Desktop desktop) : LiveTest(desktop)",
      "{",
      "  [Fact]",
      "  public void First() => Run(() =>",
      "  {",
      "    [Local] void Inner() => First();",
      "  });",
      "",
      "  [Theory(Explicit = true)]",
      "  [InlineData(",
      "    \"text\")]",
      "  [Trait(\"Requirement\", \"FR-2\")]",
      "  // A comment.",
      "  public async Task Second<T>(string text)",
      "  {",
      "  }",
      "",
      "  [Trait(\"Requirement\", \"FR-3\")]",
      "  private static void Helper()",
      "  {",
      "  }",
      "",
      "  [Fact(Explicit = true)]",
      "  [Trait(\"Category\", \"Input\")]",
      "  public void Third()",
      "}",
    ];

    var tests = TestSourceReader.Read("Some.cs", "Some.Tests", lines);

    Assert.Equal(
      [
        ("Some.cs:6", "SomeTests", "First", TestKind.Unit, "FR-1"),
        ("Some.cs:16", "SomeTests", "Second", TestKind.OnDemand, "FR-1 FR-2"),
        ("Some.cs:27", "SomeTests", "Third", TestKind.Input, "FR-1"),
      ],
      tests.Select(test => (test.Place, test.ClassName, test.Name, test.Kind, string.Join(' ', test.Requirements.Order()))));
    Assert.All(TestSourceReader.Read("Some.cs", "Some.QualityTests", lines), test => Assert.Equal(TestKind.Quality, test.Kind));
  }

  /// <summary>Such a test would be missing in the list, and nobody would see that.</summary>
  [Fact]
  [Trait("Requirement", "TST-5")]
  public void Read_TestInANestedClass_Throws()
  {
    var error = Assert.Throws<InvalidDataException>(
      () => TestSourceReader.Read("Some.cs", "Some.Tests", ["public class Outer", "  public class Inner", "    [Fact]"]));

    Assert.Contains("Some.cs:3", error.Message, StringComparison.Ordinal);
  }

  private static TestMethod Create(string className, string name, TestKind kind, params string[] requirements) =>
    new($"{className}.cs:1", className, name, kind, requirements.ToHashSet());
}
