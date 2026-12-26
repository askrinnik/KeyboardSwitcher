using System.Runtime.InteropServices;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Selection;

/// <summary>The real Windows.</summary>
internal sealed class ClipboardSystem : IClipboardSystem
{
  private HiddenWindow? _window;
  private string? _text;
  private bool _isRead;
  private uint _readerProcess;

  public uint SequenceNumber => User32.GetClipboardSequenceNumber();

  public bool IsOwner => _window is not null && User32.GetClipboardOwner() == _window.Handle;

  public void Start() => _window ??= new(OnMessage, isMessageOnly: true);

  public bool IsOwnedBy(nint window) => GetProcess(User32.GetClipboardOwner()) is not 0 and var owner
    && owner == GetProcess(window);

  // Without a window the clipboard could be opened, but not written.
  public bool TryOpen() => _window is not null && User32.OpenClipboard(_window.Handle);

  public void Close() => User32.CloseClipboard();

  public uint Register(string name) => User32.RegisterClipboardFormat(name);

  public IReadOnlyList<uint> GetFormats()
  {
    var formats = new List<uint>();
    for (var format = User32.EnumClipboardFormats(0); format != 0; format = User32.EnumClipboardFormats(format))
    {
      formats.Add(format);
    }

    return formats;
  }

  public byte[]? Read(uint format, long maxSize)
  {
    var memory = User32.GetClipboardData(format);
    if (memory == 0
      || Kernel32.GlobalSize(memory) is var size && (size == 0 || size > (nuint)Math.Min(maxSize, Array.MaxLength))
      || Kernel32.GlobalLock(memory) is var source && source == 0)
    {
      return null;
    }

    try
    {
      var data = new byte[size];
      Marshal.Copy(source, data, 0, data.Length);
      return data;
    }
    finally
    {
      Kernel32.GlobalUnlock(memory);
    }
  }

  public bool Empty() => User32.EmptyClipboard();

  public unsafe bool Write(uint format, ReadOnlySpan<byte> data)
  {
    var memory = Kernel32.GlobalAlloc(Kernel32.MovableMemory, (nuint)data.Length);
    if (memory == 0)
    {
      return false;
    }

    var target = Kernel32.GlobalLock(memory);
    if (target != 0)
    {
      data.CopyTo(new((void*)target, data.Length));
      Kernel32.GlobalUnlock(memory);
      if (User32.SetClipboardData(format, memory) != 0)
      {
        return true;
      }
    }

    Kernel32.GlobalFree(memory);
    return false;
  }

  public bool Offer(string text)
  {
    _text = text;
    _isRead = false;

    // The result is zero also after a success, because there is no memory yet.
    User32.SetClipboardData(ClipboardFormats.UnicodeText, 0);
    return GetFormats().Contains(ClipboardFormats.UnicodeText);
  }

  public ClipboardReader GetReader(nint target) =>
    !_isRead ? ClipboardReader.None
    : _readerProcess != 0 && _readerProcess == GetProcess(target) ? ClipboardReader.Target
    : ClipboardReader.Other;

  public void HandleMessages()
  {
    // Messages that other threads send are handled inside of the call and are not returned.
    while (User32.PeekMessage(out var message, 0, 0, 0, User32.RemoveMessage))
    {
      User32.DispatchMessage(message);
    }
  }

  public void Dispose()
  {
    _window?.Dispose();
    _window = null;
    _text = null;
  }

  private static uint GetProcess(nint window)
  {
    var process = 0u;
    if (window != 0)
    {
      _ = User32.GetWindowThreadProcessId(window, out process);
    }

    return process;
  }

  private nint OnMessage(nint window, uint message, nint wParam, nint lParam)
  {
    switch (message)
    {
      case User32.RenderFormatMessage:
        if (wParam == (nint)ClipboardFormats.UnicodeText && _text is { } text)
        {
          _readerProcess = GetProcess(User32.GetOpenClipboardWindow());
          Write(ClipboardFormats.UnicodeText, MemoryMarshal.AsBytes($"{text}\0".AsSpan()));
          _isRead = true;
        }

        return 0;
      case User32.DestroyClipboardMessage:
        _text = null;
        return 0;
      default:
        return User32.DefWindowProc(window, message, wParam, lParam);
    }
  }
}
