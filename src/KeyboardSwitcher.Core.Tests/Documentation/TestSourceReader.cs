using System.Text.RegularExpressions;

namespace KeyboardSwitcher.Core.Tests.Documentation;

/// <summary>
/// Reads the tests with their traits from a source file. The test projects do not know each other, so reflection would
/// see only one of them.
/// </summary>
/// <remarks>
/// It relies on the format that the build enforces: a class begins at the start of a line, and its members have an
/// indentation of two spaces.
/// </remarks>
internal static partial class TestSourceReader
{
  /// <summary>Returns the tests of a file.</summary>
  /// <param name="path">The path for the messages.</param>
  /// <param name="project">The name of the test project.</param>
  /// <param name="lines">The lines of the file.</param>
  /// <exception cref="InvalidDataException">A test is at a place that this reader does not understand.</exception>
  public static List<TestMethod> Read(string path, string project, IReadOnlyList<string> lines)
  {
    var tests = new List<TestMethod>();
    var className = "";
    var classAttributes = "";
    var attributes = "";
    var isInAttribute = false;
    for (var i = 0; i < lines.Count; i++)
    {
      var line = lines[i];
      if (isInAttribute || AttributeStart().IsMatch(line))
      {
        attributes += line;
        isInAttribute = !line.TrimEnd().EndsWith(']');
      }
      else if (NestedTest().IsMatch(line))
      {
        throw new InvalidDataException($"{path}:{i + 1}: Move this test to a class that is not nested.");
      }
      else if (Declaration().IsMatch(line))
      {
        if (ClassName().Match(line) is { Success: true } newClass)
        {
          (className, classAttributes) = (newClass.Groups[1].Value, attributes);
        }
        else if (Test().Match(attributes) is { Success: true } test)
        {
          var name = MethodName().Match(line);
          if (!name.Success)
          {
            throw new InvalidDataException($"{path}:{i + 1}: Write the name of the test in the first line of its declaration.");
          }

          var all = classAttributes + attributes;
          tests.Add(new(
            $"{path}:{i + 1}",
            className,
            name.Groups[1].Value,
            FindKind(project, all, test.Value),
            Requirement().Matches(all).Select(match => match.Groups[1].Value).ToHashSet()));
        }

        attributes = "";
      }
    }

    return tests;
  }

  private static TestKind FindKind(string project, string attributes, string test) =>
    project.EndsWith(".QualityTests", StringComparison.Ordinal) ? TestKind.Quality
    : attributes.Contains("""[Trait("Category", "Input")]""", StringComparison.Ordinal) ? TestKind.Input
    : test.Contains("Explicit = true", StringComparison.Ordinal) ? TestKind.OnDemand
    : TestKind.Unit;

  [GeneratedRegex(@"^(  )?\[[A-Za-z]")]
  private static partial Regex AttributeStart();

  [GeneratedRegex(@"^\s{3,}\[(Fact|Theory)\b")]
  private static partial Regex NestedTest();

  /// <summary>Not a comment, a brace or the content of a member.</summary>
  [GeneratedRegex(@"^(  )?[A-Za-z]")]
  private static partial Regex Declaration();

  [GeneratedRegex(@"^\w[\w ]* class (\w+)")]
  private static partial Regex ClassName();

  [GeneratedRegex(@"\[(Fact|Theory)\b[^\]]*\]")]
  private static partial Regex Test();

  [GeneratedRegex(@"(\w+)(<\w+>)?\(")]
  private static partial Regex MethodName();

  [GeneratedRegex("""Trait\("Requirement", "([^"]*)"\)""")]
  private static partial Regex Requirement();
}
