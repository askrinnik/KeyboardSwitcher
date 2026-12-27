using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using KeyboardSwitcher.App.Texts;

namespace KeyboardSwitcher.App.Tests.Texts;

/// <summary>
/// The user guide has an English and a Russian version. In both, only texts of the interface are in quotation marks, so
/// each quoted text must be in the resources.
/// </summary>
public sealed partial class UserGuideTests
{
  private const string English = "user-guide.md";
  private const string Russian = "user-guide.ru.md";

  [Fact]
  [Trait("Requirement", "FR-81")]
  public void Headings_BothLanguages_HaveTheSameLevels()
  {
    var english = ReadSections(English).Select(section => section.Level).ToArray();

    Assert.NotEmpty(english);
    Assert.Equal(english, ReadSections(Russian).Select(section => section.Level));
  }

  [Fact]
  [Trait("Requirement", "FR-81")]
  public void Tables_BothLanguages_HaveTheSameRowsInEachSection()
  {
    var english = ReadSections(English).Select(section => CountTableRows(section.Lines)).ToArray();

    Assert.Contains(english, tables => tables.Length > 0);
    Assert.Equal(english, ReadSections(Russian).Select(section => CountTableRows(section.Lines)));
  }

  [Theory]
  [InlineData(English)]
  [InlineData(Russian)]
  [Trait("Requirement", "FR-81")]
  public void Links_ToFilesAndHeadings_HaveATarget(string guide)
  {
    var links = ReadSections(guide)
      .SelectMany(section => section.Lines)
      .SelectMany(line => Link().Matches(line))
      .Select(match => match.Groups["target"].Value)
      .Where(target => !target.StartsWith("https://", StringComparison.Ordinal))
      .ToArray();

    Assert.Contains(links, link => link.StartsWith('#'));
    Assert.All(links, link => Assert.True(HasTarget(guide, link), $"{guide}: {link}"));
  }

  [Theory]
  [InlineData(English, "")]
  [InlineData(Russian, "ru")]
  [Trait("Requirement", "FR-81")]
  public void QuotedNames_EachLanguage_AreTextsOfTheInterface(string guide, string culture)
  {
    var texts = ReadTexts(culture);
    var names = ReadSections(guide).SelectMany(FindQuotedNames).ToArray();

    Assert.NotEmpty(names);
    Assert.All(names, name => Assert.True(FindKeys(texts, name).Length > 0, $"{guide}: {name}"));
  }

  /// <summary>Finds a name that is correct in itself, but not the one that the other version tells about.</summary>
  [Fact]
  [Trait("Requirement", "FR-81")]
  public void QuotedNames_BothLanguages_AreTheSameInEachSection()
  {
    var english = ReadKeys(English, "");
    var russian = ReadKeys(Russian, "ru");

    Assert.Equal(english.Length, russian.Length);
    Assert.All(english.Zip(russian), section =>
    {
      AssertEachIsIn(section.First, section.Second);
      AssertEachIsIn(section.Second, section.First);
    });
  }

  /// <summary>Several resources can have the same text in one language, so one common key is enough.</summary>
  private static void AssertEachIsIn(string[][] names, string[][] others) =>
    Assert.All(names, keys => Assert.Contains(others, other => other.Intersect(keys).Any()));

  /// <summary>Returns the possible resource keys of each quoted name, by sections.</summary>
  private static string[][][] ReadKeys(string guide, string culture)
  {
    var texts = ReadTexts(culture);
    return [.. ReadSections(guide)
      .Select(section => FindQuotedNames(section).Select(name => FindKeys(texts, name)).ToArray())];
  }

  private static string[] FindKeys(Dictionary<string, string> texts, string name) =>
    [.. texts.Where(text => text.Value == name).Select(text => text.Key)];

  /// <summary>A name can go on in the next line. Text in backquotes is what the user types.</summary>
  private static IEnumerable<string> FindQuotedNames(Section section) =>
    QuotedName()
      .Matches(Code().Replace(string.Join(' ', section.Lines), ""))
      .Select(match => Normalize(match.Groups["name"].Value));

  /// <summary>In a sentence, a name stands without the mark at its end, for example the dots of a button.</summary>
  private static string Normalize(string text) => Spaces().Replace(text, " ").Trim().TrimEnd('…', '.', ':');

  private static Dictionary<string, string> ReadTexts(string culture) =>
    InterfaceTexts.Resources
      .GetResourceSet(CultureInfo.GetCultureInfo(culture), createIfNotExists: true, tryParents: false)!
      .Cast<DictionaryEntry>()
      .ToDictionary(entry => (string)entry.Key, entry => Normalize((string)entry.Value!));

  private static int[] CountTableRows(IEnumerable<string> lines)
  {
    var tables = new List<int>();
    var isInTable = false;
    foreach (var line in lines)
    {
      var isRow = line.StartsWith('|');
      if (isRow && !isInTable)
      {
        tables.Add(0);
      }

      if (isRow)
      {
        tables[^1]++;
      }

      isInTable = isRow;
    }

    return [.. tables];
  }

  private static bool HasTarget(string guide, string link)
  {
    var parts = link.Split('#', 2);
    var file = parts[0].Length == 0 ? guide : parts[0];
    return File.Exists(Path.Combine(FindDocuments(), file))
      && (parts.Length == 1 || FindAnchors(file).Contains(parts[1]));
  }

  /// <summary>Makes the anchors as GitHub does: a repeated heading gets a number.</summary>
  private static HashSet<string> FindAnchors(string file)
  {
    var anchors = new HashSet<string>(StringComparer.Ordinal);
    foreach (var section in ReadSections(file))
    {
      var anchor = NotInAnchor().Replace(section.Heading.ToLowerInvariant(), "").Replace(' ', '-');
      var unique = anchor;
      for (var number = 1; !anchors.Add(unique); number++)
      {
        unique = $"{anchor}-{number}";
      }
    }

    return anchors;
  }

  private static List<Section> ReadSections(string file)
  {
    var sections = new List<Section>();
    foreach (var line in File.ReadLines(Path.Combine(FindDocuments(), file)))
    {
      if (Heading().Match(line) is { Success: true } heading)
      {
        sections.Add(new(heading.Groups["level"].Length, heading.Groups["text"].Value, []));
      }
      else if (sections.Count > 0)
      {
        sections[^1].Lines.Add(line);
      }
    }

    return sections;
  }

  private static string FindDocuments()
  {
    var folder = new DirectoryInfo(AppContext.BaseDirectory);
    while (!File.Exists(Path.Combine(folder.FullName, "KeyboardSwitcher.slnx")))
    {
      folder = folder.Parent!;
    }

    return Path.Combine(folder.Parent!.FullName, "doc");
  }

  [GeneratedRegex("^(?<level>#{1,6}) (?<text>.+)$")]
  private static partial Regex Heading();

  [GeneratedRegex(@"\]\((?<target>[^)]+)\)")]
  private static partial Regex Link();

  [GeneratedRegex("\"(?<name>[^\"]+)\"|«(?<name>[^»]+)»")]
  private static partial Regex QuotedName();

  [GeneratedRegex("`[^`]*`")]
  private static partial Regex Code();

  [GeneratedRegex(@"\s+")]
  private static partial Regex Spaces();

  [GeneratedRegex(@"[^\p{L}\p{Nd} _-]")]
  private static partial Regex NotInAnchor();

  private sealed record Section(int Level, string Heading, List<string> Lines);
}
