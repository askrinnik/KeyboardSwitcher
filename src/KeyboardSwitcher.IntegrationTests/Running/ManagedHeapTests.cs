using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>A wrong value would hide a leak. This test needs no desktop, so it runs with the unit tests.</summary>
public sealed class ManagedHeapTests
{
  private const int Size = 64 * 1024 * 1024;

  private byte[]? _held;

  [Fact]
  [Trait("Requirement", "TST-2")]
  public void Collect_LargeObjectIsReleased_CountsOnlyWhatIsHeld()
  {
    // The other tests of this process need much less.
    using var self = Process.GetCurrentProcess();
    Hold();

    var held = ManagedHeap.Collect(self);
    Assert.NotNull(_held);
    _held = null;
    var released = ManagedHeap.Collect(self);

    Assert.InRange(held - released, Size * 3L / 4, Size * 5L / 4);
  }

  // Not inlined, so that no variable of the test keeps the object.
  [MethodImpl(MethodImplOptions.NoInlining)]
  private void Hold() => _held = new byte[Size];
}
