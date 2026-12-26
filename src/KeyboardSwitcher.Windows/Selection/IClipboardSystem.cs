namespace KeyboardSwitcher.Windows.Selection;

/// <summary>
/// The clipboard of Windows. Tests replace it, because the content of the real one belongs to the user. All members
/// belong to one thread. Those that read, empty or write need an open clipboard.
/// </summary>
internal interface IClipboardSystem : IDisposable
{
  /// <summary>Makes the clipboard usable on the calling thread, which has to handle messages from now on.</summary>
  /// <exception cref="System.ComponentModel.Win32Exception">Windows gave no window.</exception>
  public void Start();

  /// <summary>A number that changes with every new content.</summary>
  public uint SequenceNumber { get; }

  /// <summary>Whether the content is the one of this program.</summary>
  public bool IsOwner { get; }

  /// <summary>Whether the content comes from the process of a window.</summary>
  public bool IsOwnedBy(nint window);

  /// <summary>Opens the clipboard for this program only.</summary>
  /// <returns>False if another program has it open.</returns>
  public bool TryOpen();

  public void Close();

  /// <summary>Returns the number of a format with a name, or zero.</summary>
  public uint Register(string name);

  /// <summary>Returns the formats in their order, also those that Windows makes from others.</summary>
  public IReadOnlyList<uint> GetFormats();

  /// <summary>Copies a format that is stored in memory. The owner may have to create it first, which can take time.</summary>
  /// <returns>Null if there is no such content, or if it is larger than the limit in bytes.</returns>
  public byte[]? Read(uint format, long maxSize);

  /// <summary>Deletes the content and makes this program the owner.</summary>
  public bool Empty();

  public bool Write(uint format, ReadOnlySpan<byte> data);

  /// <summary>
  /// Promises a text. It gets to the clipboard when somebody reads it, which <see cref="GetReader"/> tells then.
  /// </summary>
  public bool Offer(string text);

  /// <summary>Tells who read the promised text first.</summary>
  /// <param name="target">A window of the program that should read it.</param>
  public ClipboardReader GetReader(nint target);

  /// <summary>
  /// Answers the waiting questions of other programs and does not wait. While nobody calls it, a program that reads the
  /// promised text or replaces the content of this program stands still.
  /// </summary>
  public void HandleMessages();
}
