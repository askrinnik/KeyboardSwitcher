using System.Reflection;

namespace KeyboardSwitcher.IntegrationTests;

/// <summary>
/// CI runs the input tests on three computers, each with the tests of one part. A test without a part would run on none
/// of them, and nobody would see that. These tests need no desktop, so they run with the unit tests.
/// </summary>
/// <remarks>
/// Give a new input test the part that takes the least time in CI. The mark is on the class, or on each method of a class
/// that is split.
/// </remarks>
public class PartTests
{
  private static readonly string[] Parts = ["1", "2", "3"];

  /// <summary>An explicit test counts too: without its category it would run nowhere.</summary>
  private static readonly MethodInfo[] InputTests =
  [
    .. typeof(PartTests).Assembly.GetTypes()
      .SelectMany(type => type.GetMethods())
      .Where(method => method.GetCustomAttribute<FactAttribute>() is { } fact
        && (fact.Explicit || GetTraits(method, "Category").Contains("Input"))),
  ];

  [Fact]
  [Trait("Requirement", "TST-2")]
  public void InputTests_All_HaveExactlyOnePart()
  {
    var wrong = InputTests
      .Where(method => GetTraits(method, "Part") is not [var part] || !Parts.Contains(part))
      .Select(Describe);

    Assert.Empty(wrong);
  }

  [Fact]
  [Trait("Requirement", "TST-2")]
  public void InputTests_All_AreExplicitAndHaveTheCategory()
  {
    var wrong = InputTests
      .Where(method => !method.GetCustomAttribute<FactAttribute>()!.Explicit
        || !GetTraits(method, "Category").Contains("Input"))
      .Select(Describe);

    Assert.Empty(wrong);
  }

  [Fact]
  [Trait("Requirement", "TST-2")]
  public void Parts_All_HaveTests() =>
    Assert.All(Parts, part => Assert.Contains(InputTests, method => GetTraits(method, "Part").Contains(part)));

  /// <summary>Returns the values from the method and from its class, like the filter of the tests sees them.</summary>
  private static string[] GetTraits(MethodInfo method, string name) =>
  [
    .. method.GetCustomAttributes<TraitAttribute>()
      .Concat(method.ReflectedType!.GetCustomAttributes<TraitAttribute>())
      .Where(trait => trait.Name == name)
      .Select(trait => trait.Value),
  ];

  private static string Describe(MethodInfo method) => $"{method.ReflectedType!.Name}.{method.Name}";
}
