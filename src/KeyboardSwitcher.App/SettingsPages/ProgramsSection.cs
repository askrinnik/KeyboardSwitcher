using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The section "Programs": the mode and the methods of each program (FR-40 to FR-43).</summary>
/// <remarks>
/// <code>
/// name or path --> Add --> a row in Entries, selected
/// arrow, Down or a letter --> Running (the running programs that fit) --> a click or Enter --> Add
/// Entries (built-in and own ones) --> Selected --> Mode, IsTerminal, TextInput, LayoutSwitch, Delay --> at once saved
/// </code>
/// </remarks>
internal sealed class ProgramsSection : SettingsSection
{
  private const string ShortcutExtension = ".lnk";

  /// <summary>A reading that takes longer is shown as a message. Before that, the message would only flicker.</summary>
  private static readonly TimeSpan UnnoticedTime = TimeSpan.FromMilliseconds(300);

  /// <summary>Longer steps at the end, because there the difference matters less.</summary>
  private static readonly int[] Delays = [0, 10, 20, 30, 50, 100, 150, ApplicationBehavior.MaxTextDelayMilliseconds];

  private readonly string? _ownName;
  private readonly Func<IReadOnlyList<RunningProgram>> _readRunning;
  private readonly Action<Exception> _onError;

  // As a function, so that the message follows the language.
  private Func<InterfaceTexts, string>? _message;
  private ProgramEntry? _selected;

  // The current opening of the list of the running programs, or null while it is closed. A result for another one is late.
  private object? _opening;
  private RunningChoice[]? _running;
  private bool _isReadingSlow;

  // The user closed the list for this text, or the programs cannot be read. The next letter must not open it again.
  private bool _isUnwanted;

  /// <summary>Creates the section.</summary>
  /// <param name="changes">The settings.</param>
  /// <param name="ownName">The file name of this program, which never corrects text in its own windows.</param>
  /// <param name="readRunning">Lists the running programs. It is called on the thread pool, only when the user asks.</param>
  /// <param name="onError">Gets an unexpected error. The program goes on.</param>
  public ProgramsSection(
    SettingsChanges changes,
    string? ownName,
    Func<IReadOnlyList<RunningProgram>> readRunning,
    Action<Exception> onError)
    : base(changes)
  {
    _ownName = ownName;
    _readRunning = readRunning;
    _onError = onError;
    Add = new RelayCommand(AddProgram);
    Remove = new RelayCommand(RemoveSelected, () => CanRemove);
    Reset = new RelayCommand(ResetSelected, () => Selected is { IsChanged: true });
    DelayChoices = FindDelays(0);
    ShowEntries();
  }

  public override string Name => Texts.ProgramsName;

  public override string Icon => InterfaceIcons.Programs;

  public override bool HasColumns => true;

  /// <summary>The built-in and the own programs, sorted by the names that the user sees.</summary>
  public ObservableCollection<ProgramEntry> Entries { get; } = [];

  public ProgramEntry? Selected
  {
    get => _selected;
    set
    {
      // The list of the window has no selection for a moment when its items change.
      if (value is not null && value != _selected)
      {
        _selected = value;
        ShowSelected();
      }
    }
  }

  public bool HasSelected => Selected is not null;

  public IReadOnlyList<SettingChoice<ApplicationMode>> Modes { get; } =
  [
    CreateMode(ApplicationMode.Normal, texts => texts.ProgramsNormalHint),
    CreateMode(ApplicationMode.Careful, texts => texts.ProgramsCarefulHint),
    CreateMode(ApplicationMode.ManualOnly, texts => texts.ProgramsManualOnlyHint),
    CreateMode(ApplicationMode.Off, texts => texts.ProgramsOffHint),
  ];

  public SettingChoice<ApplicationMode>? Mode
  {
    get => Find(Modes, behavior => behavior.Mode);
    set => Change(value, behavior => behavior.Mode, (behavior, mode) => behavior with { Mode = mode });
  }

  /// <summary>
  /// Whether Enter runs a command in the selected program (FR-15). The hotkey for the selected text gets the default for
  /// the new value (FR-33), because the window has no other control for it. A value that somebody wrote into the settings
  /// file stays until the user changes the mark.
  /// </summary>
  public bool IsTerminal
  {
    get => Selected is { Behavior.IsTerminal: true };
    set
    {
      if (value != IsTerminal)
      {
        Change(behavior => behavior with { IsTerminal = value, IsSelectionHotkeyOn = !value });
      }
    }
  }

  public string TerminalHint => Texts.ProgramsTerminalHint(Changes.Settings.Hotkeys.ConvertSelection.Describe(Texts));

  public IReadOnlyList<SettingChoice<TextInputMethod>> TextInputs { get; } =
  [
    CreateTextInput(TextInputMethod.Unicode, texts => texts.ProgramsUnicodeHint),
    CreateTextInput(TextInputMethod.KeyCodes, texts => texts.ProgramsKeyCodesHint),
  ];

  public SettingChoice<TextInputMethod>? TextInput
  {
    get => Find(TextInputs, behavior => behavior.TextInput);
    set => Change(value, behavior => behavior.TextInput, (behavior, method) => behavior with { TextInput = method });
  }

  public IReadOnlyList<SettingChoice<LayoutSwitchMethod>> LayoutSwitches { get; } =
  [
    CreateLayoutSwitch(LayoutSwitchMethod.Request, texts => texts.ProgramsRequestHint),
    CreateLayoutSwitch(LayoutSwitchMethod.Shortcut, texts => texts.ProgramsShortcutHint),
  ];

  public SettingChoice<LayoutSwitchMethod>? LayoutSwitch
  {
    get => Find(LayoutSwitches, behavior => behavior.LayoutSwitch);
    set => Change(
      value, behavior => behavior.LayoutSwitch, (behavior, method) => behavior with { LayoutSwitch = method });
  }

  /// <summary>
  /// The possible pauses. Another one from the settings file is among them as long as it is chosen. It is the same list
  /// until something changes, because a new one closes an open list.
  /// </summary>
  public IReadOnlyList<SettingChoice<int>> DelayChoices { get; private set; }

  public SettingChoice<int>? Delay
  {
    get => Find(DelayChoices, behavior => behavior.TextDelayMilliseconds);
    set => Change(
      value,
      behavior => behavior.TextDelayMilliseconds,
      (behavior, delay) => behavior with { TextDelayMilliseconds = delay });
  }

  /// <summary>A built-in program would come back with the next version, so it can only be changed.</summary>
  public bool CanRemove => Selected is { IsBuiltIn: false };

  public bool IsBuiltIn => Selected is { IsBuiltIn: true };

  public IRelayCommand Remove { get; }

  public IRelayCommand Reset { get; }

  /// <summary>What the user types or pastes: the name of a program or the path of its file.</summary>
  public string NewName
  {
    get;
    set
    {
      if (field != value)
      {
        field = value;
        _isUnwanted &= !string.IsNullOrWhiteSpace(value);
        ShowMessage(null);
        ShowRunning();
      }
    }
  } = "";

  /// <summary>The same for the field in the window. A letter of the user also opens the list of the running programs.</summary>
  public string TypedName
  {
    get => NewName;
    set
    {
      NewName = value;
      if (!IsRunningOpen && !_isUnwanted && !string.IsNullOrWhiteSpace(value))
      {
        OpenRunning();
      }
    }
  }

  public IRelayCommand Add { get; }

  /// <summary>What happened to the new name, or an empty text.</summary>
  public string Message => _message?.Invoke(Texts) ?? "";

  public bool HasMessage => _message is not null;

  public bool IsError { get; private set; }

  /// <summary>Whether the user opened the list of the running programs.</summary>
  public bool IsRunningOpen => _opening is not null;

  /// <summary>Whether the open list has something to show: programs or a message.</summary>
  public bool IsRunningShown => IsRunningOpen && (_running is not null || _isReadingSlow);

  /// <summary>The running programs that fit to <see cref="NewName"/>, the best ones first. Empty while the list is closed.</summary>
  public IReadOnlyList<RunningChoice> Running { get; private set; } = [];

  public bool HasRunning => Running.Count > 0;

  /// <summary>Why the open list has no program, or an empty text.</summary>
  public string RunningMessage =>
    !IsRunningShown || HasRunning ? ""
    : _running is null ? Texts.ProgramsReading
    : _running is [] ? Texts.ProgramsNoRunning
    : Texts.ProgramsNoHit;

  public bool HasRunningMessage => RunningMessage.Length > 0;

  /// <summary>What a screen reader has to say about the open list, because the keyboard is not in it.</summary>
  public string RunningStatus => HasRunning ? Texts.ProgramsFound(Running.Count) : RunningMessage;

  /// <summary>The program that <see cref="Add"/> takes instead of the typed name. None is selected at the beginning.</summary>
  public RunningChoice? SelectedRunning
  {
    get;
    set
    {
      if (field != value)
      {
        field = value;
        OnPropertyChanged(nameof(SelectedRunning));
      }
    }
  }

  /// <summary>Moves the keyboard after an action whose control or row can be gone. The view sets it.</summary>
  internal Action<ProgramPart>? FocusWanted { get; set; }

  /// <summary>Called when the list of the running programs opens, closes or gets other programs. The view sets it.</summary>
  internal Action? RunningChanged { get; set; }

  /// <summary>The last reading of the running programs. It never fails.</summary>
  internal Task LastReading { get; private set; } = Task.CompletedTask;

  public override void Refresh()
  {
    ShowEntries();
    ShowSelected();
  }

  public override bool Finish()
  {
    CloseRunning();
    return true;
  }

  /// <summary>Reads the running programs and shows them. They are read again each time the list opens.</summary>
  public void OpenRunning() => LastReading = OpenRunningAsync();

  public void CloseRunning()
  {
    if (IsRunningOpen)
    {
      _opening = null;
      _running = null;
      _isReadingSlow = false;
      ShowRunning();
    }
  }

  /// <summary>Closes the list. It stays closed while the user goes on with this name.</summary>
  public void DismissRunning()
  {
    CloseRunning();
    _isUnwanted = !string.IsNullOrWhiteSpace(NewName);
  }

  /// <summary>Moves the selection. In front of the first program none is selected, and the typed name counts again.</summary>
  /// <param name="step">How far, down if it is positive.</param>
  public void MoveRunning(int step)
  {
    var current = Running.Index().Where(program => program.Item == SelectedRunning).Select(program => program.Index);
    var index = Math.Clamp(current.FirstOrDefault(-1) + step, -1, Running.Count - 1);
    SelectedRunning = index < 0 ? null : Running[index];
  }

  /// <summary>Adds a program of the list.</summary>
  public void TakeRunning(RunningChoice program)
  {
    SelectedRunning = program;
    AddProgram();
  }

  private static SettingChoice<ApplicationMode> CreateMode(ApplicationMode mode, Func<InterfaceTexts, string> getHint) =>
    new(mode, texts => ProgramEntry.Describe(mode, texts), getHint);

  private static SettingChoice<TextInputMethod> CreateTextInput(
    TextInputMethod method, Func<InterfaceTexts, string> getHint) =>
    new(method, texts => ProgramEntry.Describe(method, texts), getHint);

  private static SettingChoice<LayoutSwitchMethod> CreateLayoutSwitch(
    LayoutSwitchMethod method, Func<InterfaceTexts, string> getHint) =>
    new(method, texts => ProgramEntry.Describe(method, texts), getHint);

  private static SettingChoice<int>[] FindDelays(int chosen) =>
  [
    .. Delays.Append(chosen).Distinct().Order()
      .Select(delay => new SettingChoice<int>(delay, texts => ProgramEntry.DescribeDelay(delay, texts))),
  ];

  private SettingChoice<T>? Find<T>(IReadOnlyList<SettingChoice<T>> choices, Func<ApplicationBehavior, T> getValue)
    where T : struct =>
    Selected is { } entry
      ? choices.FirstOrDefault(choice => EqualityComparer<T>.Default.Equals(choice.Value, getValue(entry.Behavior)))
      : null;

  private void Change<T>(
    SettingChoice<T>? choice,
    Func<ApplicationBehavior, T> getValue,
    Func<ApplicationBehavior, T, ApplicationBehavior> change)
    where T : struct
  {
    if (choice is not null
      && Selected is { } entry
      && !EqualityComparer<T>.Default.Equals(choice.Value, getValue(entry.Behavior)))
    {
      Change(behavior => change(behavior, choice.Value));
    }
  }

  private void Change(Func<ApplicationBehavior, ApplicationBehavior> change)
  {
    if (Selected is not { } entry)
    {
      return;
    }

    Changes.Apply(settings =>
    {
      // The other values can be newer than the ones of the row.
      var profile = settings.Applications.All.FirstOrDefault(profile => profile.Process.Equals(entry.Process))
        ?? new(entry.Process, entry.Behavior);
      return settings with
      {
        Applications = settings.Applications.With(profile with { Behavior = change(profile.Behavior) }),
      };
    });
  }

  private void AddProgram()
  {
    var running = SelectedRunning;
    CloseRunning();

    // In the field too, so that both ways to add a program end in the same way.
    NewName = running?.ProcessName ?? NewName;
    if (!ProcessName.TryCreateFromInput(NewName, out var process))
    {
      Refuse(string.IsNullOrWhiteSpace(NewName) ? texts => texts.ProgramsNameEmpty : texts => texts.ProgramsNameInvalid);
      return;
    }

    if (process.Value.EndsWith(ShortcutExtension, StringComparison.OrdinalIgnoreCase))
    {
      Refuse(texts => texts.ProgramsNameShortcut);
      return;
    }

    if (ProcessName.TryCreate(_ownName, out var own) && own.Equals(process))
    {
      Refuse(texts => texts.ProgramsNameOwn);
      return;
    }

    if (FindEntry(process) is { } existing)
    {
      Selected = existing;
      Refuse(texts => texts.ProgramsNameTwice(existing.Title));
      return;
    }

    // A built-in program that is missing was removed in the settings file. It gets its own values again.
    var profile = BuiltInProfiles.Find(process) ?? new(process, ApplicationBehavior.Standard);
    Changes.Apply(settings => settings with { Applications = settings.Applications.With(profile) });
    ShowEntries();
    var added = FindEntry(process);
    Selected = added;
    NewName = "";
    ShowMessage(texts => texts.ProgramsAdded(added?.Title ?? process.Value));
    FocusWanted?.Invoke(ProgramPart.Mode);
  }

  private void Refuse(Func<InterfaceTexts, string> message)
  {
    ShowMessage(message, isError: true);
    FocusWanted?.Invoke(ProgramPart.NewName);
  }

  private void RemoveSelected()
  {
    if (Selected is { IsBuiltIn: false } entry)
    {
      ShowMessage(null);
      Changes.Apply(settings => settings with { Applications = settings.Applications.Without(entry.Process) });
      FocusWanted?.Invoke(ProgramPart.Row);
    }
  }

  private void ResetSelected()
  {
    if (Selected is { } entry && BuiltInProfiles.Find(entry.Process) is { } builtIn)
    {
      Changes.Apply(settings => settings with { Applications = settings.Applications.With(builtIn) });

      // The button is off now and cannot keep the keyboard.
      FocusWanted?.Invoke(ProgramPart.Row);
    }
  }

  private async Task OpenRunningAsync()
  {
    var opening = new object();
    _opening = opening;
    _running = null;
    _isReadingSlow = false;
    _isUnwanted = false;
    ShowMessage(null);
    ShowRunning();
    try
    {
      var reading = Task.Run(_readRunning);
      await ((Task)reading).WaitAsync(UnnoticedTime)
        .ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
      if (!reading.IsCompleted && _opening == opening)
      {
        _isReadingSlow = true;
        ShowRunning();
      }

      var programs = await reading;
      if (_opening == opening)
      {
        _running =
        [
          .. programs
            .Where(program => !program.Name.Equals(GetOwnName(), StringComparison.OrdinalIgnoreCase))
            .Select(program => new RunningChoice(
              program.Name, ProgramTitles.Find(program.Name, Texts) ?? program.Description ?? program.Name)),
        ];
        ShowRunning();
      }
    }
    catch (Exception exception)
    {
      _onError(exception);
      if (_opening == opening)
      {
        DismissRunning();
        ShowMessage(texts => texts.ProgramsRunningFailed, isError: true);
      }
    }
  }

  /// <summary>Looks for the programs that fit now.</summary>
  private void ShowRunning()
  {
    var running = _running is null ? [] : RunningSearch.Find(_running, NewName, CreateComparer());
    if (!running.SequenceEqual(Running))
    {
      Running = running;
    }

    SelectedRunning = null;
    OnPropertyChanged("");
    RunningChanged?.Invoke();
  }

  private string? GetOwnName() => ProcessName.TryCreate(_ownName, out var own) ? own.Value : null;

  private StringComparer CreateComparer() => StringComparer.Create(Texts.Culture, ignoreCase: true);

  private ProgramEntry? FindEntry(ProcessName process) => Entries.FirstOrDefault(entry => entry.Process.Equals(process));

  private void ShowMessage(Func<InterfaceTexts, string>? message, bool isError = false)
  {
    _message = message;
    IsError = isError;
    OnPropertyChanged("");
  }

  /// <summary>Changes only the rows that are different, so that the others keep the selection and the focus.</summary>
  private void ShowEntries()
  {
    var known = Entries.ToDictionary(entry => entry.Process);
    var wanted = new List<ProgramEntry>();
    foreach (var profile in Changes.Settings.Applications.All)
    {
      if (known.TryGetValue(profile.Process, out var entry))
      {
        entry.Show(profile, Texts);
      }

      wanted.Add(entry ?? new(profile, Texts));
    }

    wanted = [.. wanted.OrderBy(entry => entry.Title, CreateComparer())];
    var kept = wanted.ToHashSet();
    if (Selected is null || !kept.Contains(Selected))
    {
      // Before the row goes, because a list without a selection starts again at its begin.
      var index = Selected is null ? 0 : Entries.IndexOf(Selected);
      _selected = Entries.Skip(index).FirstOrDefault(kept.Contains)
        ?? Entries.Take(index).LastOrDefault(kept.Contains)
        ?? wanted.FirstOrDefault();
      ShowSelected();
    }

    for (var index = Entries.Count - 1; index >= 0; index--)
    {
      if (!kept.Contains(Entries[index]))
      {
        Entries.RemoveAt(index);
      }
    }

    for (var index = 0; index < wanted.Count; index++)
    {
      if (index < Entries.Count && Entries[index] == wanted[index])
      {
        continue;
      }

      if (known.ContainsValue(wanted[index]))
      {
        Entries.Move(Entries.IndexOf(wanted[index]), index);
      }
      else
      {
        Entries.Insert(index, wanted[index]);
      }
    }
  }

  private void ShowSelected()
  {
    var delay = Selected?.Behavior.TextDelayMilliseconds ?? 0;
    if (!DelayChoices.Select(choice => choice.Value).SequenceEqual(Delays.Append(delay).Distinct().Order()))
    {
      DelayChoices = FindDelays(delay);
    }

    foreach (var mode in Modes)
    {
      mode.Show(Texts);
    }

    foreach (var method in TextInputs)
    {
      method.Show(Texts);
    }

    foreach (var method in LayoutSwitches)
    {
      method.Show(Texts);
    }

    foreach (var choice in DelayChoices)
    {
      choice.Show(Texts);
    }

    OnPropertyChanged("");

    // Again, because the selection can only be found in the new items.
    OnPropertyChanged(nameof(Selected));
    OnPropertyChanged(nameof(Delay));
    Remove.NotifyCanExecuteChanged();
    Reset.NotifyCanExecuteChanged();
  }
}
