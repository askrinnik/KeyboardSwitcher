using System.Text.RegularExpressions;

namespace KeyboardSwitcher.Core.Tests.Documentation;

/// <summary>Compares <c>doc/test-cases.md</c> with the PRD, the tests and the list of the manual checks.</summary>
/// <remarks>
/// The first cell of a row tells what the row is:
/// <code>
/// | FR-10        | what is checked | automatic tests | steps by hand |
/// | CI-1         | why no test     | other proof     |
/// | 1            | criterion       | proof           | state         |
/// | `ClassTests` | what it checks  |
/// </code>
/// </remarks>
internal static partial class TestCaseList
{
  /// <summary>Returns what a developer has to change, or nothing.</summary>
  /// <param name="list">The lines of the list.</param>
  /// <param name="prd">The lines of the PRD.</param>
  /// <param name="checks">The lines of the list of the manual checks.</param>
  /// <param name="tests">All tests of the sources.</param>
  public static List<string> FindProblems(
    IReadOnlyList<string> list, IReadOnlyList<string> prd, IReadOnlyList<string> checks, IReadOnlyList<TestMethod> tests)
  {
    var rows = list
      .Where(line => line.StartsWith('|'))
      .Select(line => line.Trim('|', ' ').Split('|', StringSplitOptions.TrimEntries))
      .ToArray();
    var requirements = rows.Where(row => RequirementId().IsMatch(row[0])).ToArray();
    var criteria = rows.Where(row => Number().IsMatch(row[0])).ToArray();
    var known = FindRequirements(prd);

    return
    [
      .. CompareIds("requirement", known, requirements.Select(row => row[0])),
      .. CompareIds("acceptance criterion", FindCriteria(prd), criteria.Select(row => row[0])),
      .. tests.SelectMany(test => test.Requirements
        .Except(known)
        .Select(id => $"{test.Place}: The PRD has no requirement {id}. Correct the trait of {test.Name}.")),
      .. requirements.SelectMany(row => CheckTests(row, tests)),
      .. CheckTestsWithoutRequirement(rows.Select(row => row[0]).Where(cell => cell.StartsWith('`')), tests),
      .. criteria.SelectMany(row => CheckNames(row, tests)),
      .. requirements.Concat(criteria).SelectMany(row => CheckSteps(row, checks)),
    ];
  }

  /// <summary>Returns the text for the column with the automatic tests.</summary>
  public static string Describe(IEnumerable<TestMethod> tests) => string.Join(
    "<br>",
    tests.GroupBy(test => test.Kind).OrderBy(kind => kind.Key).Select(kind =>
    {
      var classes = kind.Select(test => $"`{test.ClassName}`").Distinct().Order(StringComparer.Ordinal);
      return $"{(kind.Key == TestKind.OnDemand ? "On demand" : kind.Key)}: {string.Join(", ", classes)}";
    }));

  private static HashSet<string> FindRequirements(IEnumerable<string> prd) =>
    [.. prd.Select(line => RequirementInPrd().Match(line)).Where(match => match.Success).Select(match => match.Groups[1].Value)];

  private static HashSet<string> FindCriteria(IEnumerable<string> prd) =>
  [
    .. prd
      .SkipWhile(line => !line.StartsWith("## 12.", StringComparison.Ordinal))
      .Skip(1)
      .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
      .Select(line => CriterionInPrd().Match(line))
      .Where(match => match.Success)
      .Select(match => match.Groups[1].Value),
  ];

  private static IEnumerable<string> CompareIds(string kind, HashSet<string> known, IEnumerable<string> listed)
  {
    var counts = listed.CountBy(id => id).ToDictionary();
    return
    [
      .. known.Where(id => !counts.ContainsKey(id)).Select(id => $"Add a row for the {kind} {id} of the PRD."),
      .. counts.Keys.Where(id => !known.Contains(id)).Select(id => $"Remove the row {id}. The PRD has no such {kind}."),
      .. counts.Where(count => count.Value > 1).Select(count => $"Keep only one row for the {kind} {count.Key}."),
    ];
  }

  private static IEnumerable<string> CheckTests(string[] row, IEnumerable<TestMethod> tests)
  {
    var expected = Describe(tests.Where(test => test.Requirements.Contains(row[0])));
    return (row.Length, expected) switch
    {
      (3, "") => [],
      (3, _) => [$"{row[0]} has tests now. Move it to a table with the column \"Automatic tests\" and write there: {expected}"],
      (4, "") => [$"{row[0]} has no test with its trait. Add a test, or move the row to \"Requirements without an automatic test\"."],
      (4, _) => row[2] == expected ? [] : [$"{row[0]}: Write in the column \"Automatic tests\": {expected}"],
      _ => [$"The row {row[0]} needs three or four columns, like the other rows of its table."],
    };
  }

  private static IEnumerable<string> CheckTestsWithoutRequirement(IEnumerable<string> listed, IEnumerable<TestMethod> tests)
  {
    var found = tests.Where(test => test.Requirements.Count == 0).Select(test => $"`{test.ClassName}`").ToHashSet();
    var classes = listed.ToHashSet();
    return
    [
      .. found.Except(classes).Select(name =>
        $"{name} has a test without the trait \"Requirement\". Add the trait. Only if no requirement fits, add the class to "
        + "\"Tests without a requirement\"."),
      .. classes.Except(found).Select(name =>
        $"Remove {name} from \"Tests without a requirement\". It does not exist, or all its tests have a requirement."),
    ];
  }

  /// <summary>Finds the tests that a criterion names, such as `ClassTests.Method_Condition_Result`.</summary>
  private static IEnumerable<string> CheckNames(string[] row, IReadOnlyList<TestMethod> tests) =>
    TestName().Matches(string.Join(' ', row))
      .Select(match => match.Groups[1].Value)
      .Where(name => !tests.Any(test => name == test.ClassName || name == $"{test.ClassName}.{test.Name}"))
      .Select(name => $"Criterion {row[0]}: There is no test {name}. Name the test that proves the criterion now.");

  private static IEnumerable<string> CheckSteps(string[] row, IReadOnlyList<string> checks) =>
    Step().Matches(string.Join(' ', row.Skip(2)))
      .Select(match => match.Value)
      .Where(step => !checks.Any(line => line.StartsWith($"| {step} |", StringComparison.Ordinal)))
      .Select(step => $"Row {row[0]}: doc/compatibility-checks.md has no step {step}.");

  [GeneratedRegex(@"^[A-Z]+-\d+$")]
  private static partial Regex RequirementId();

  [GeneratedRegex(@"^\d+$")]
  private static partial Regex Number();

  /// <summary>A requirement is a point with its id in bold, or a row of a table.</summary>
  [GeneratedRegex(@"^(?:- \*\*|\| )([A-Z]+-\d+)(?:\.| \|)")]
  private static partial Regex RequirementInPrd();

  [GeneratedRegex(@"^(\d+)\. ")]
  private static partial Regex CriterionInPrd();

  [GeneratedRegex(@"`(\w+Tests(?:\.\w+)?)`")]
  private static partial Regex TestName();

  /// <summary>One letter and a number, not the end of an id or of a name.</summary>
  [GeneratedRegex(@"(?<![\w`-])[A-Z]\d+\b")]
  private static partial Regex Step();
}
