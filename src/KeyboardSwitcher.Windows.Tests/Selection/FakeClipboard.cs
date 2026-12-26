using System.Runtime.InteropServices;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Selection;
using KeyboardSwitcher.Windows.Tests.Replacement;

namespace KeyboardSwitcher.Windows.Tests.Selection;

/// <summary>
/// A clipboard and the programs that use it. Like the real one it refuses every use that Windows does not allow, and a
/// program that waits for the promised text goes on only when messages are handled.
/// </summary>
internal sealed class FakeClipboard(FakeTime time) : IClipboardSystem
{
  public const uint Text = 13;

  private const byte C = 0x43;
  private const byte V = 0x56;

  private readonly List<string> _names = [];
  private readonly List<(long At, Action Work)> _later = [];
  private readonly List<(uint Format, byte[] Data)> _content = [];
  private string? _offered;
  private bool _isOpen;
  private Party _reader;

  /// <summary>Who wrote the content.</summary>
  public enum Party
  {
    Nobody,
    User,
    Program,
    ThisProgram,
    Another,
  }

  public Party Owner { get; private set; }

  /// <summary>What is selected in the program, or null.</summary>
  public string? Selected { get; set; }

  /// <summary>Formats that the program writes in addition to the text.</summary>
  public List<(string Name, byte[] Data)> CopiedFormats { get; } = [];

  /// <summary>How many milliseconds the program needs for Ctrl+C and Ctrl+V.</summary>
  public int CopyTime { get; set; }

  /// <summary>Null means that it never reads the clipboard.</summary>
  public int? PasteTime { get; set; } = 1;

  /// <summary>Whether a clipboard manager reads every new content at once.</summary>
  public bool IsWatched { get; set; }

  /// <summary>What the program has pasted.</summary>
  public List<string> Pasted { get; } = [];

  /// <summary>The names of the formats that were next to the pasted text.</summary>
  public List<string> FormatsAtPaste { get; } = [];

  /// <summary>The time until another program has the clipboard open.</summary>
  public long LockedUntil { get; set; }

  /// <summary>How long the owner needs to create one format.</summary>
  public int ReadTime { get; set; }

  public Action OnRead { get; set; } = () => { };

  public int Openings { get; private set; }

  public bool IsDisposed { get; private set; }

  public Exception? StartError { get; init; }

  public uint SequenceNumber { get; private set; } = 7;

  public bool IsOwner => Owner == Party.ThisProgram;

  public string? CurrentText => Find(Text) is { } data ? Decode(data) : _offered;

  /// <summary>The names or numbers of the formats, in their order.</summary>
  public string[] Formats => [.. _content.Select(item => NameOf(item.Format))];

  public static byte[] Encode(string text) => MemoryMarshal.AsBytes($"{text}\0".AsSpan()).ToArray();

  public byte[]? Find(string name) => Find(Register(name));

  /// <summary>Somebody replaces the content.</summary>
  public void Set(Party owner, params (uint Format, byte[] Data)[] content)
  {
    _content.Clear();
    _content.AddRange(content);
    _offered = null;
    Owner = owner;
    SequenceNumber++;
  }

  public void PressControlKey(byte virtualKey)
  {
    if (virtualKey == C && Selected is { } text)
    {
      Later(CopyTime, () => Set(
        Party.Program, [.. CopiedFormats.Select(item => (Register(item.Name), item.Data)), (Text, Encode(text))]));
    }

    if (virtualKey == V && PasteTime is { } duration)
    {
      Later(duration, () =>
      {
        FormatsAtPaste.AddRange(Formats);
        Pasted.Add(CurrentText ?? "");
        _reader = _reader == Party.Nobody ? Party.Program : _reader;
      });
    }
  }

  public void Later(int milliseconds, Action work) =>
    _later.Add((time.GetTimestamp() + (milliseconds * TimeSpan.TicksPerMillisecond), work));

  public void Start()
  {
    if (StartError is not null)
    {
      throw StartError;
    }
  }

  public bool IsOwnedBy(nint window) => window == FakeProgram.Window && Owner == Party.Program;

  public bool TryOpen()
  {
    Assert.False(_isOpen);
    _isOpen = time.GetTimestamp() >= LockedUntil;
    Openings += _isOpen ? 1 : 0;
    return _isOpen;
  }

  public void Close()
  {
    Assert.True(_isOpen);
    _isOpen = false;
    if (IsWatched && _offered is not null && _reader == Party.Nobody)
    {
      _reader = Party.Another;
    }
  }

  public uint Register(string name)
  {
    if (!_names.Contains(name))
    {
      _names.Add(name);
    }

    return 0xC000 + (uint)_names.IndexOf(name);
  }

  public IReadOnlyList<uint> GetFormats()
  {
    Assert.True(_isOpen);
    return [.. _content.Select(item => item.Format)];
  }

  public byte[]? Read(uint format, long maxSize)
  {
    Assert.True(_isOpen);
    OnRead();
    time.Advance(ReadTime);
    return Find(format) is { } data && data.Length <= maxSize ? [.. data] : null;
  }

  public bool Empty()
  {
    Assert.True(_isOpen);
    Set(Party.ThisProgram);
    return true;
  }

  public bool Write(uint format, ReadOnlySpan<byte> data)
  {
    Assert.True(_isOpen && IsOwner);
    _content.Add((format, data.ToArray()));
    SequenceNumber++;
    return true;
  }

  public bool Offer(string text)
  {
    Assert.True(_isOpen && IsOwner);
    _offered = text;
    _reader = Party.Nobody;
    return true;
  }

  public ClipboardReader GetReader(nint target) => _reader switch
  {
    Party.Nobody => ClipboardReader.None,
    Party.Program => ClipboardReader.Target,
    _ => ClipboardReader.Other,
  };

  public void HandleMessages()
  {
    Assert.False(_isOpen);
    foreach (var item in _later.Where(item => item.At <= time.GetTimestamp()).ToArray())
    {
      _later.Remove(item);
      item.Work();
    }
  }

  public void Dispose() => IsDisposed = true;

  private static string Decode(byte[] data) => MemoryMarshal.Cast<byte, char>(data).TrimEnd('\0').ToString();

  private byte[]? Find(uint format) => _content.Find(item => item.Format == format).Data;

  private string NameOf(uint format) => format >= 0xC000 ? _names[(int)(format - 0xC000)] : $"{format}";
}
