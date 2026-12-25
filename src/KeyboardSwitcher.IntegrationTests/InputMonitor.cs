using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace KeyboardSwitcher.IntegrationTests;

internal enum HookMode
{
  Pass,
  Swallow,

  /// <summary>Swallows keys without the marker and keeps them for a replay.</summary>
  Hold,

  /// <summary>Plays the engine: passes keys until the boundary key, swallows it and holds all later keys.</summary>
  Engine,
}

/// <summary>A low-level keyboard hook and Raw Input on one thread, as in the program. It counts and stores no keys
/// except the test keys that it holds.</summary>
internal sealed class InputMonitor : IDisposable
{
  private readonly Lock _lock = new();
  private readonly nuint _marker;
  private readonly bool _useRawInput;
  private readonly HookProcedure _procedure;
  private readonly Thread _thread;
  private readonly ManualResetEventSlim _ready = new();
  private List<NativeInput> _held = [];
  private HookMode _mode;
  private uint _boundary;
  private bool _boundaryIsDown;
  private uint _threadId;
  private nint _hook;

  public InputMonitor(nuint marker, bool useRawInput = true)
  {
    _marker = marker;
    _useRawInput = useRawInput;
    _procedure = OnKey;
    _thread = new Thread(Run) { IsBackground = true };
    _thread.Start();
    _ready.Wait(3000);
  }

  /// <summary>Input that came from a device and not from <c>SendInput</c>: somebody uses the computer.</summary>
  public bool SawDeviceInput { get; private set; }

  public int Marked { get; private set; }

  public int MarkedNotInjected { get; private set; }

  public int Unmarked { get; private set; }

  public int UnicodePackets { get; private set; }

  public int RawKeys { get; private set; }

  public int RawKeysMarked { get; private set; }

  public int RawKeysWithDevice { get; private set; }

  public int RawButtons { get; private set; }

  public bool RawRegistered { get; private set; }

  /// <summary>Set when the boundary key arrived in the mode <see cref="HookMode.Engine"/>.</summary>
  public ManualResetEventSlim BoundaryArrived { get; } = new();

  public long BoundaryTime { get; private set; }

  public int HeldTotal { get; private set; }

  public bool HookInstalled => _hook != 0;

  public void SetMode(HookMode mode)
  {
    lock (_lock)
    {
      _mode = mode;
    }
  }

  public void WaitForBoundary(uint key)
  {
    lock (_lock)
    {
      _held = [];
      HeldTotal = 0;
      _boundary = key;
      _boundaryIsDown = false;
      BoundaryArrived.Reset();
      _mode = HookMode.Engine;
    }
  }

  /// <summary>Returns the held keys and lets new keys pass at once, before the held keys are sent.</summary>
  public NativeInput[] TakeHeldAndRelease()
  {
    lock (_lock)
    {
      _mode = HookMode.Pass;
      var result = _held.ToArray();
      _held = [];
      return result;
    }
  }

  /// <summary>Returns the held keys. If there are none, the hold ends in the same step.</summary>
  public NativeInput[] TakeHeldOrRelease()
  {
    lock (_lock)
    {
      if (_held.Count == 0)
      {
        _mode = HookMode.Pass;
        return [];
      }

      var result = _held.ToArray();
      _held = [];
      return result;
    }
  }

  public void ResetCounters() =>
    Marked = MarkedNotInjected = Unmarked = UnicodePackets = RawKeys = RawKeysMarked = RawKeysWithDevice = RawButtons = 0;

  public void Dispose()
  {
    _ = NativeMethods.PostThreadMessageW(_threadId, 0x0012, 0, 0);
    _thread.Join(3000);
    _ready.Dispose();
    BoundaryArrived.Dispose();
  }

  private void Run()
  {
    _threadId = NativeMethods.GetCurrentThreadId();
    var window = NativeMethods.CreateWindowExW(0, "STATIC", "probe", 0, 0, 0, 0, 0, -3, 0, 0, 0);
    RawInputDevice[] devices =
    [
      new() { UsagePage = 1, Usage = 6, Flags = 0x100, Target = window },
      new() { UsagePage = 1, Usage = 2, Flags = 0x100, Target = window },
    ];
    RawRegistered = _useRawInput && NativeMethods.RegisterRawInputDevices(devices, 2, (uint)Marshal.SizeOf<RawInputDevice>()) != 0;
    _hook = NativeMethods.SetWindowsHookExW(
      13, Marshal.GetFunctionPointerForDelegate(_procedure), NativeMethods.GetModuleHandleW(0), 0);
    _ready.Set();
    while (NativeMethods.GetMessageW(out var message, 0, 0, 0) > 0)
    {
      if (message.Id == 0x00FF)
      {
        OnRawInput(message.LParam);
      }

      NativeMethods.DispatchMessageW(ref message);
    }

    _ = NativeMethods.UnhookWindowsHookEx(_hook);
    if (!RawRegistered)
    {
      return;
    }

    foreach (ref var device in devices.AsSpan())
    {
      device.Flags = 1;
      device.Target = 0;
    }

    _ = NativeMethods.RegisterRawInputDevices(devices, 2, (uint)Marshal.SizeOf<RawInputDevice>());
  }

  private nint OnKey(int code, nint wParam, nint lParam)
  {
    if (code < 0)
    {
      return NativeMethods.CallNextHookEx(0, code, wParam, lParam);
    }

    var key = (uint)Marshal.ReadInt32(lParam);
    var scanCode = (uint)Marshal.ReadInt32(lParam, 4);
    var flags = (uint)Marshal.ReadInt32(lParam, 8);
    var marked = (nuint)Marshal.ReadIntPtr(lParam, 16) == _marker;
    var injected = (flags & 0x10) != 0;
    if (!injected)
    {
      SawDeviceInput = true;
    }

    if (marked)
    {
      Marked++;
      MarkedNotInjected += injected ? 0 : 1;
    }
    else
    {
      Unmarked++;
    }

    UnicodePackets += key == 0xE7 ? 1 : 0;
    lock (_lock)
    {
      // A key of the user always passes.
      if (injected && _mode == HookMode.Swallow)
      {
        return 1;
      }

      var isUp = (flags & 0x80) != 0;
      if (injected && !marked && _mode == HookMode.Engine && key == _boundary && !isUp)
      {
        _mode = HookMode.Hold;
        _boundaryIsDown = true;
        BoundaryTime = System.Diagnostics.Stopwatch.GetTimestamp();
        BoundaryArrived.Set();
        return 1;
      }

      if (injected && !marked && _mode == HookMode.Hold)
      {
        if (_boundaryIsDown && isUp && key == _boundary)
        {
          _boundaryIsDown = false;
          return 1;
        }

        HeldTotal++;
        _held.Add(new NativeInput
        {
          Type = 1,
          VirtualKey = (ushort)key,
          ScanCode = (ushort)scanCode,
          KeyFlags = isUp ? 2u : 0,
          KeyExtra = _marker,
        });
        return 1;
      }
    }

    return NativeMethods.CallNextHookEx(0, code, wParam, lParam);
  }

  private void OnRawInput(nint handle)
  {
    var data = new byte[256];
    var size = (uint)data.Length;
    var length = NativeMethods.GetRawInputData(handle, 0x10000003, data, ref size, 24);
    if (length is uint.MaxValue or < 40)
    {
      return;
    }

    var hasDevice = BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(8)) != 0;
    if (BinaryPrimitives.ReadUInt32LittleEndian(data) == 1)
    {
      RawKeys++;
      RawKeysWithDevice += hasDevice ? 1 : 0;
      RawKeysMarked += BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(36)) == (uint)_marker ? 1 : 0;
    }
    else if (BinaryPrimitives.ReadUInt32LittleEndian(data) == 0)
    {
      RawButtons += BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(28)) != 0 ? 1 : 0;
    }

    SawDeviceInput |= hasDevice;
  }
}
