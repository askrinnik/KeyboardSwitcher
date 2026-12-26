using System.Runtime.InteropServices;

namespace KeyboardSwitcher.App.Sounds;

/// <summary>Plays with <c>PlaySound</c> of Windows. Only one thread may use it.</summary>
/// <remarks>
/// <c>PlaySound</c> has only one sound at a time for the process, starts at once from memory, and opens the default device
/// each time, so a changed device or a remote session needs no code here. The class of .NET with the same name uses it too,
/// but does not fix the memory while the sound plays. WASAPI would need much more code for the same result, and
/// <c>MediaPlayer</c> needs a thread with a message loop and starts later.
/// </remarks>
internal sealed partial class SoundPlayer : ISoundPlayer
{
  private const uint Async = 0x1;
  private const uint NoDefault = 0x2;
  private const uint Memory = 0x4;

  // Windows reads the memory while the sound plays, and maybe still for a moment after the next one replaced it.
  private WaveSound? _current;
  private WaveSound? _previous;

  public bool Play(WaveSound sound)
  {
    if (sound != _current)
    {
      (_previous, _current) = (_current, sound);
    }

    var isPlaying = PlaySound(sound.Address, 0, Async | NoDefault | Memory);
    GC.KeepAlive(_previous);
    return isPlaying;
  }

  public void Stop() => PlaySound(0, 0, 0);

  [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool PlaySound(nint sound, nint module, uint flags);
}
