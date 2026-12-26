namespace KeyboardSwitcher.App.Sounds;

/// <summary>The loudspeaker. Tests replace it, because no test may be heard.</summary>
internal interface ISoundPlayer
{
  /// <summary>Starts a sound and does not wait for its end. A sound that still plays is stopped.</summary>
  /// <returns>Whether Windows accepted the sound.</returns>
  public bool Play(WaveSound sound);

  /// <summary>Stops the sound that plays now.</summary>
  public void Stop();
}
