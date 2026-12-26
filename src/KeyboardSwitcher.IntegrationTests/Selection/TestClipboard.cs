using System.Runtime.InteropServices;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Selection;

namespace KeyboardSwitcher.IntegrationTests.Selection;

/// <summary>The real clipboard for the preparation and the checks of a test. It is never used on the computer of a user.</summary>
internal static class TestClipboard
{
  public const string Text = "";

  public static uint SequenceNumber => User32.GetClipboardSequenceNumber();

  public static byte[] Encode(string text) => MemoryMarshal.AsBytes($"{text}\0".AsSpan()).ToArray();

  /// <summary>Replaces the content.</summary>
  /// <param name="content">The formats by their names, or <see cref="Text"/>, or a number.</param>
  public static void Set(params (string Name, byte[] Data)[] content) => Use(clipboard =>
  {
    Assert.True(clipboard.Empty());
    Assert.All(content, item => Assert.True(clipboard.Write(FormatOf(clipboard, item.Name), item.Data)));
    return true;
  });

  /// <summary>Returns the start of a format with the wanted length, because Windows can make the memory longer.</summary>
  public static byte[]? Get(string name, int length) => Use(clipboard =>
    clipboard.Read(FormatOf(clipboard, name), long.MaxValue) is { } data ? data[..Math.Min(length, data.Length)] : null);

  public static bool HasText(string text)
  {
    var expected = Encode(text);
    return Get(Text, expected.Length) is { } data && data.SequenceEqual(expected);
  }

  private static uint FormatOf(ClipboardSystem clipboard, string name) =>
    name == Text ? ClipboardFormats.UnicodeText
    : uint.TryParse(name, out var number) ? number
    : clipboard.Register(name);

  /// <summary>
  /// The window lives only inside of the call: a program that copies later would wait for the answer of the last owner.
  /// </summary>
  private static T Use<T>(Func<ClipboardSystem, T> work)
  {
    InputDesktop.AssertAllowed();
    using var clipboard = new ClipboardSystem();
    clipboard.Start();
    Assert.True(InputDesktop.WaitFor(clipboard.TryOpen), "Another program blocks the clipboard.");
    try
    {
      return work(clipboard);
    }
    finally
    {
      clipboard.Close();
    }
  }
}
