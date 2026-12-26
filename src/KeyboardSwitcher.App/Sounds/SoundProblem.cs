namespace KeyboardSwitcher.App.Sounds;

/// <summary>Why a sound cannot be used. The log gets only this, because the path often has the name of the user (SEC-3).</summary>
public enum SoundProblem
{
  /// <summary>There is no such file.</summary>
  NotFound,

  /// <summary>The file cannot be read, for example without the right to do it.</summary>
  NotReadable,

  /// <summary>The file is on another computer (SEC-1).</summary>
  OnNetwork,

  /// <summary>The file is larger than <see cref="SoundFileReader.MaxSize"/>.</summary>
  TooLarge,

  /// <summary>The sound is longer than <see cref="WaveSound.MaxLength"/>.</summary>
  TooLong,

  /// <summary>The file is no WAV file, or it is damaged.</summary>
  Damaged,

  /// <summary>The WAV file has a compressed or unusual format.</summary>
  UnknownFormat,

  /// <summary>Windows did not play the sound, for example without an audio device.</summary>
  NotPlayed,
}
