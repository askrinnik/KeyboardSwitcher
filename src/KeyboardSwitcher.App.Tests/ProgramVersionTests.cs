namespace KeyboardSwitcher.App.Tests;

public class ProgramVersionTests
{
  [Theory]
  [InlineData("0.3.0+4dfff8363d7f", "0.3.0")]
  [InlineData("0.3.0", "0.3.0")]
  [InlineData("0.0.0-dev+4dfff8363d7f", "0.0.0-dev")]
  [Trait("Requirement", "FR-86")]
  public void RemoveCommit_VersionOfABuild_LeavesTheVersion(string version, string expected) =>
    Assert.Equal(expected, ProgramVersion.RemoveCommit(version));

  /// <summary>The tests have the version of a development build, or the one that a release was built with.</summary>
  [Fact]
  [Trait("Requirement", "FR-86")]
  public void Current_ThisBuild_HasThreeNumbersAndNoCommit() =>
    Assert.Matches(@"^\d+\.\d+\.\d+(-dev)?$", ProgramVersion.Current);
}
