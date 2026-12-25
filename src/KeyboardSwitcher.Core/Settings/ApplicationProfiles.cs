using System.Collections.Frozen;
using System.Collections.Immutable;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>
/// The application profiles: the built-in ones and the changes of the user. Only the changes are stored, so an update of
/// the program can add and improve built-in profiles without overwriting them.
/// </summary>
/// <remarks>
/// <code>
/// built-in profiles          part of the program
///   - removed names          stored
///   + profiles of the user   stored; a profile replaces the built-in one of the same process as a whole
///   = All
/// </code>
/// </remarks>
public sealed class ApplicationProfiles
{
  private readonly FrozenDictionary<ProcessName, ApplicationBehavior> _behaviors;

  private ApplicationProfiles(ImmutableArray<ApplicationProfile> changed, ImmutableArray<ProcessName> removed)
  {
    Changed = changed;
    Removed = removed;

    var hidden = changed.Select(profile => profile.Process).Concat(removed).ToHashSet();
    All =
    [
      .. BuiltInProfiles.All
        .Where(profile => !hidden.Contains(profile.Process))
        .Concat(changed)
        .OrderBy(profile => profile.Process.Value, StringComparer.OrdinalIgnoreCase),
    ];
    _behaviors = All.ToFrozenDictionary(profile => profile.Process, profile => profile.Behavior);
  }

  /// <summary>Only the built-in profiles.</summary>
  public static ApplicationProfiles Default { get; } = new([], []);

  /// <summary>The profiles that apply, sorted by name.</summary>
  public ImmutableArray<ApplicationProfile> All { get; }

  /// <summary>The profiles that the user added, and the changed built-in ones.</summary>
  public ImmutableArray<ApplicationProfile> Changed { get; }

  /// <summary>The built-in profiles that the user removed.</summary>
  public ImmutableArray<ProcessName> Removed { get; }

  /// <summary>Creates the profiles from the stored changes. The last profile of a process wins.</summary>
  /// <param name="changed">The profiles of the user.</param>
  /// <param name="removed">
  /// The removed built-in profiles. A name that this version does not know is kept for the version that knows it.
  /// </param>
  public static ApplicationProfiles Create(IEnumerable<ApplicationProfile> changed, IEnumerable<ProcessName> removed)
  {
    ArgumentNullException.ThrowIfNull(changed);
    ArgumentNullException.ThrowIfNull(removed);

    var last = changed.GroupBy(profile => profile.Process).Select(group => group.Last()).ToImmutableArray();
    return new ApplicationProfiles(last, [.. removed.Distinct().Except(last.Select(profile => profile.Process))]);
  }

  /// <summary>
  /// Returns the behaviour in a process, <see cref="ApplicationBehavior.Standard"/> if it has no profile or an unknown
  /// name.
  /// </summary>
  /// <param name="processName">
  /// The name with or without <c>.exe</c>. A window of the console host belongs to the program inside it, so the caller
  /// recognises it by the window class and gives <see cref="BuiltInProfiles.ConsoleHost"/> instead.
  /// </param>
  public ApplicationBehavior GetBehavior(string? processName) =>
    ProcessName.TryCreate(processName, out var name) && _behaviors.TryGetValue(name, out var behavior)
      ? behavior
      : ApplicationBehavior.Standard;

  /// <summary>
  /// Returns the profiles with a new or changed one. A profile that is equal to the built-in one is not a change, so it
  /// follows later versions of the program again.
  /// </summary>
  public ApplicationProfiles With(ApplicationProfile profile)
  {
    ArgumentNullException.ThrowIfNull(profile);

    var others = Changed.Where(changed => !changed.Process.Equals(profile.Process));
    return Create(
      BuiltInProfiles.All.Contains(profile) ? others : others.Append(profile),
      Removed.Where(name => !name.Equals(profile.Process)));
  }

  /// <summary>Returns the profiles without the one of a process.</summary>
  public ApplicationProfiles Without(ProcessName process)
  {
    ArgumentNullException.ThrowIfNull(process);

    var isBuiltIn = BuiltInProfiles.All.Any(profile => profile.Process.Equals(process));
    return Create(
      Changed.Where(changed => !changed.Process.Equals(process)),
      isBuiltIn ? Removed.Append(process) : Removed);
  }
}
