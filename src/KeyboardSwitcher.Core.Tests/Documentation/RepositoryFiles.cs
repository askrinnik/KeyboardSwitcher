namespace KeyboardSwitcher.Core.Tests.Documentation;

/// <summary>Finds the files of the repository, because the tests run in a folder below it.</summary>
internal static class RepositoryFiles
{
  private static readonly string Root = FindRoot();

  /// <summary>Reads a text file.</summary>
  /// <param name="path">The path from the root of the repository.</param>
  public static string[] ReadLines(string path) => File.ReadAllLines(Path.Combine(Root, path));

  /// <summary>Reads the tests of all test projects.</summary>
  public static List<TestMethod> ReadTests() =>
  [
    .. Directory
      .EnumerateDirectories(Path.Combine(Root, "src"), "*Tests")
      .SelectMany(project => Directory
        .EnumerateFiles(project, "*.cs", SearchOption.AllDirectories)
        .Where(path => !IsOutput(Path.GetRelativePath(project, path)))
        .SelectMany(path => TestSourceReader.Read(
          Path.GetRelativePath(Root, path), Path.GetFileName(project), File.ReadAllLines(path)))),
  ];

  private static bool IsOutput(string path) => path.Split(Path.DirectorySeparatorChar)[0] is "bin" or "obj";

  private static string FindRoot()
  {
    for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
    {
      if (File.Exists(Path.Combine(folder.FullName, "src", "KeyboardSwitcher.slnx")))
      {
        return folder.FullName;
      }
    }

    throw new DirectoryNotFoundException("The tests do not run in a folder of the repository.");
  }
}
