namespace KeyboardSwitcher.App.Sounds;

/// <summary>What happened when the user tried a sound.</summary>
/// <param name="FileProblem">Why the file of the user was not used, or null. The sound of the program was played then.</param>
/// <param name="IsOwnMissing">Whether there was nothing to play, because the sound of the program is missing too.</param>
/// <param name="IsNotPlayed">Whether Windows refused the sound.</param>
internal sealed record SoundTrial(SoundProblem? FileProblem = null, bool IsOwnMissing = false, bool IsNotPlayed = false);
